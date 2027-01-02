using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using PlanetDiscover.Core.PvP;

namespace PlanetDiscover.Backend
{
    /// <summary>
    /// Desktop WebSocket client for realtime PvP (<c>/ws/pvp</c>) using <see cref="ClientWebSocket"/>.
    /// Marshals incoming envelopes and connection transitions through thread-safe queues drained
    /// on the main thread inside <see cref="Tick"/>, reconnects with exponential backoff
    /// (1.5s..30s, halted on HTTP 401 or explicit <see cref="Disconnect"/>), sends heartbeat pings
    /// every 25s, and exposes <see cref="ShouldPollFallback"/> for clean HTTP polling fallback.
    /// </summary>
    public sealed class PvPWebSocketClient : IDisposable
    {
        public const float MinReconnectBackoffSeconds = 1.5f;
        public const float MaxReconnectBackoffSeconds = 30f;
        public const int MaxQueuedEnvelopes = 512;
        public const int MaxQueuedStateChanges = 32;
        public const int MaxDrainPerTick = 128;

        private const int ReceiveBufferBytes = 4096;
        private const int GracefulCloseTimeoutMs = 1500;

        private readonly object _stateLock = new object();
        private readonly ConcurrentQueue<PvPWsServerEnvelope> _incomingEnvelopes = new ConcurrentQueue<PvPWsServerEnvelope>();
        private readonly ConcurrentQueue<bool> _pendingStateChanges = new ConcurrentQueue<bool>();
        private readonly SemaphoreSlim _sendLock = new SemaphoreSlim(1, 1);
        private readonly Stopwatch _clock = Stopwatch.StartNew();

        private string _apiBaseUrl = string.Empty;
        private string _authToken = string.Empty;
        private string _currentEndpointUrl = string.Empty;
        private string _lastError = string.Empty;

        private string _subscribedMatchId = string.Empty;
        private string _subscribedPlayerId = string.Empty;
#if !UNITY_SERVER && !UNITY_WEBGL
        private bool _hasSubscription;
#endif
        private int _lastSeq;

        private volatile bool _isConnected;
        private volatile bool _isConnecting;
        private volatile bool _running;
        private volatile bool _explicitDisconnect;
        private volatile bool _authRejected;
        private volatile bool _disposed;
        private volatile int _consecutiveFailures;
        private volatile int _queuedEnvelopeCount;
        private volatile int _queuedStateCount;

        private long _connectionGeneration;
        private float _heartbeatTimerSeconds;
        private float _fallbackPollTimerSeconds;
        private double _lastTickClockSeconds;

#if !UNITY_SERVER && !UNITY_WEBGL
        private CancellationTokenSource _connectionCts;
        private ClientWebSocket _activeSocket;
        private bool _useTokenQueryFallback;
#endif

        public bool IsConnected => _isConnected;
        public bool IsConnecting => _isConnecting;
        public bool IsRunning => _running;
        public bool AuthRejected => _authRejected;
        public bool ShouldPollFallback => !_isConnected;
        public int ConsecutiveFailures => _consecutiveFailures;

        public int LastSeq
        {
            get
            {
                lock (_stateLock)
                    return _lastSeq;
            }
        }

        public string LastError
        {
            get
            {
                lock (_stateLock)
                    return _lastError;
            }
        }

        public string CurrentEndpointUrl
        {
            get
            {
                lock (_stateLock)
                    return _currentEndpointUrl;
            }
        }

        public event Action<PvPWsServerEnvelope> OnEnvelopeReceived;
        public event Action<bool> OnConnectionStateChanged;
        public event Action OnPollFallbackRequested;

        public static float ComputeBackoffSeconds(int failureCount)
        {
            if (failureCount <= 1)
                return MinReconnectBackoffSeconds;

            int exponent = Math.Min(failureCount - 1, 10);
            double candidate = MinReconnectBackoffSeconds * Math.Pow(2.0, exponent);
            if (candidate > MaxReconnectBackoffSeconds)
                return MaxReconnectBackoffSeconds;
            if (candidate < MinReconnectBackoffSeconds)
                return MinReconnectBackoffSeconds;
            return (float)candidate;
        }

        /// <summary>
        /// Starts the asynchronous WebSocket connection loop. Must be called from the main thread
        /// when relying on default <see cref="BackendEndpointConfig.ResolveApiBaseUrl"/> resolution.
        /// </summary>
        public void Connect(string apiBaseUrl = null, string authToken = null)
        {
            if (_disposed)
                return;

            string resolvedBase = !string.IsNullOrWhiteSpace(apiBaseUrl)
                ? apiBaseUrl.Trim()
                : BackendEndpointConfig.ResolveApiBaseUrl();

            string resolvedToken = authToken != null
                ? authToken.Trim()
                : ResolveActivePlayToken();

            string endpointNoToken = PvPRealtimeProtocol.BuildWebSocketUrl(resolvedBase, null);
            if (string.IsNullOrEmpty(endpointNoToken))
            {
                lock (_stateLock)
                    _lastError = "Invalid WebSocket base URL.";
                DisconnectInternal(explicitStop: false);
                return;
            }

#if !UNITY_SERVER && !UNITY_WEBGL
            CancellationTokenSource newCts;
#endif
            long generation;

            StopSocketLoop(explicitStop: false);

            lock (_stateLock)
            {
                _apiBaseUrl = resolvedBase;
                _authToken = resolvedToken;
                _currentEndpointUrl = endpointNoToken;
                _lastError = string.Empty;
                _authRejected = false;
                _explicitDisconnect = false;
                _consecutiveFailures = 0;
                _heartbeatTimerSeconds = 0f;
                _fallbackPollTimerSeconds = 0f;
                _lastTickClockSeconds = _clock.Elapsed.TotalSeconds;
                _running = true;
                generation = ++_connectionGeneration;
#if !UNITY_SERVER && !UNITY_WEBGL
                _useTokenQueryFallback = false;
                newCts = new CancellationTokenSource();
                _connectionCts = newCts;
#endif
            }

#if !UNITY_SERVER && !UNITY_WEBGL
            CancellationToken token = newCts.Token;
            _ = Task.Run(() => RunConnectionLoopAsync(generation, resolvedBase, resolvedToken, token));
#endif
        }

        public void UpdateAuthToken(string authToken)
        {
            if (_disposed)
                return;

            string cleanToken = authToken != null ? authToken.Trim() : string.Empty;
            string currentBase;
            bool wasRunning;
            bool wasAuthRejected;

            lock (_stateLock)
            {
                if (string.Equals(_authToken, cleanToken, StringComparison.Ordinal))
                    return;

                _authToken = cleanToken;
                currentBase = _apiBaseUrl;
                wasRunning = _running;
                wasAuthRejected = _authRejected;
                _authRejected = false;
            }

            if ((wasRunning || wasAuthRejected) && !string.IsNullOrEmpty(currentBase))
            {
                if (string.IsNullOrEmpty(cleanToken))
                    Disconnect();
                else
                    Connect(currentBase, cleanToken);
            }
        }

        public void Disconnect()
        {
            DisconnectInternal(explicitStop: true);
        }

        /// <summary>
        /// Drains queued connection transitions and server envelopes on the main thread,
        /// triggers heartbeat pings while connected, and emits fallback poll requests while offline.
        /// </summary>
        public void Tick(float deltaTime)
        {
            if (_disposed)
                return;

            double nowSec = _clock.Elapsed.TotalSeconds;
            float dt;
            if (deltaTime >= 0f && !float.IsNaN(deltaTime) && !float.IsInfinity(deltaTime))
            {
                dt = deltaTime;
            }
            else
            {
                dt = (float)Math.Max(0.0, nowSec - _lastTickClockSeconds);
            }
            _lastTickClockSeconds = nowSec;

            DrainStateChanges();
            DrainIncomingEnvelopes();

            if (!_running)
                return;

            if (_isConnected)
            {
                _fallbackPollTimerSeconds = 0f;
                _heartbeatTimerSeconds += dt;
                if (_heartbeatTimerSeconds >= PvPRealtimeProtocol.HeartbeatIntervalSeconds)
                {
                    _heartbeatTimerSeconds = 0f;
                    SendPing();
                }
            }
            else
            {
                _heartbeatTimerSeconds = 0f;
                if (!_explicitDisconnect && !_authRejected)
                {
                    _fallbackPollTimerSeconds += dt;
                    if (_fallbackPollTimerSeconds >= PvPRealtimeProtocol.FallbackPollIntervalSeconds)
                    {
                        _fallbackPollTimerSeconds = 0f;
                        OnPollFallbackRequested?.Invoke();
                    }
                }
            }
        }

        public bool Subscribe(string matchId, string playerId, int sinceSeq = 0)
        {
            if (_disposed || string.IsNullOrWhiteSpace(matchId))
                return false;

            string cleanMatchId = matchId.Trim();
            string cleanPlayerId = playerId != null ? playerId.Trim() : string.Empty;
            int safeSeq = Math.Max(0, sinceSeq);

            lock (_stateLock)
            {
#if !UNITY_SERVER && !UNITY_WEBGL
                _hasSubscription = true;
#endif
                _subscribedMatchId = cleanMatchId;
                _subscribedPlayerId = cleanPlayerId;
                _lastSeq = safeSeq;
            }

            if (!_isConnected)
                return false;

            string json = PvPRealtimeProtocol.SerializeSubscribe(cleanMatchId, cleanPlayerId, safeSeq);
            return TrySendRawJson(json);
        }

        public bool Unsubscribe(string matchId = null)
        {
            if (_disposed)
                return false;

            string targetMatchId;
            string targetPlayerId;

            lock (_stateLock)
            {
                targetMatchId = !string.IsNullOrWhiteSpace(matchId) ? matchId.Trim() : _subscribedMatchId;
                targetPlayerId = _subscribedPlayerId;
                if (string.IsNullOrEmpty(matchId) || string.Equals(targetMatchId, _subscribedMatchId, StringComparison.Ordinal))
                {
#if !UNITY_SERVER && !UNITY_WEBGL
                    _hasSubscription = false;
#endif
                    _subscribedMatchId = string.Empty;
                    _subscribedPlayerId = string.Empty;
                    _lastSeq = 0;
                }
            }

            if (string.IsNullOrEmpty(targetMatchId) || !_isConnected)
                return false;

            string json = PvPRealtimeProtocol.SerializeUnsubscribe(targetMatchId, targetPlayerId);
            return TrySendRawJson(json);
        }

        public bool SendAction(string matchId, string playerId, string action, string payloadJson = null)
        {
            if (_disposed ||
                string.IsNullOrWhiteSpace(matchId) ||
                string.IsNullOrWhiteSpace(playerId) ||
                string.IsNullOrWhiteSpace(action))
            {
                return false;
            }

            if (!_isConnected)
                return false;

            string json = PvPRealtimeProtocol.SerializeAction(
                matchId.Trim(),
                playerId.Trim(),
                action.Trim(),
                payloadJson);

            return TrySendRawJson(json);
        }

        public bool SendPing()
        {
            if (_disposed || !_isConnected)
                return false;

            string json = PvPRealtimeProtocol.SerializePing();
            return TrySendRawJson(json);
        }

        public void Dispose()
        {
            if (_disposed)
                return;

            _disposed = true;
            DisconnectInternal(explicitStop: true);
            try
            {
                _sendLock.Dispose();
            }
            catch
            {
                // Ignored during teardown.
            }
        }

        private void DisconnectInternal(bool explicitStop)
        {
            StopSocketLoop(explicitStop);
        }

        private void StopSocketLoop(bool explicitStop)
        {
            bool notifyDisconnected = false;

#if !UNITY_SERVER && !UNITY_WEBGL
            CancellationTokenSource ctsToCancel;
            ClientWebSocket socketToClose;
#endif

            lock (_stateLock)
            {
                _connectionGeneration++;
                if (explicitStop)
                    _explicitDisconnect = true;

                _running = false;
                _isConnecting = false;
                _heartbeatTimerSeconds = 0f;
                _fallbackPollTimerSeconds = 0f;

                if (_isConnected)
                {
                    _isConnected = false;
                    notifyDisconnected = true;
                }

#if !UNITY_SERVER && !UNITY_WEBGL
                ctsToCancel = _connectionCts;
                _connectionCts = null;
                socketToClose = _activeSocket;
                _activeSocket = null;
#endif
            }

            if (notifyDisconnected)
                EnqueueStateChange(false);

#if !UNITY_SERVER && !UNITY_WEBGL
            if (ctsToCancel != null)
            {
                try { ctsToCancel.Cancel(); }
                catch { /* best-effort CTS cancel during teardown */ }
            }

            if (socketToClose != null)
            {
                _ = CloseAndDisposeSocketAsync(socketToClose);
            }

            if (ctsToCancel != null)
            {
                try { ctsToCancel.Dispose(); }
                catch { /* best-effort CTS dispose during teardown */ }
            }
#endif
        }

        private bool TrySendRawJson(string json)
        {
            if (!PvPRealtimeProtocol.ValidatePayloadSize(json))
            {
                SetLastError("Outbound WebSocket payload exceeded maximum byte limit.");
                return false;
            }

#if !UNITY_SERVER && !UNITY_WEBGL
            ClientWebSocket socket;
            CancellationToken token;
            long generation;

            lock (_stateLock)
            {
                socket = _activeSocket;
                if (socket == null || socket.State != WebSocketState.Open || _connectionCts == null || _connectionCts.IsCancellationRequested)
                    return false;
                token = _connectionCts.Token;
                generation = _connectionGeneration;
            }

            byte[] bytes = Encoding.UTF8.GetBytes(json);
            _ = SendBytesAsync(generation, socket, bytes, token);
            return true;
#else
            return false;
#endif
        }

        private void DrainStateChanges()
        {
            int drained = 0;
            while (drained < MaxQueuedStateChanges && _pendingStateChanges.TryDequeue(out bool connected))
            {
                Interlocked.Decrement(ref _queuedStateCount);
                drained++;
                OnConnectionStateChanged?.Invoke(connected);
            }
        }

        private void DrainIncomingEnvelopes()
        {
            int drained = 0;
            while (drained < MaxDrainPerTick && _incomingEnvelopes.TryDequeue(out PvPWsServerEnvelope envelope))
            {
                Interlocked.Decrement(ref _queuedEnvelopeCount);
                drained++;
                if (envelope == null)
                    continue;

                if (envelope.seq > 0)
                {
                    lock (_stateLock)
                    {
                        if (envelope.seq > _lastSeq)
                            _lastSeq = envelope.seq;
                    }
                }

                OnEnvelopeReceived?.Invoke(envelope);
            }
        }

        private void EnqueueStateChange(bool connected)
        {
            while (_queuedStateCount >= MaxQueuedStateChanges && _pendingStateChanges.TryDequeue(out _))
                Interlocked.Decrement(ref _queuedStateCount);

            _pendingStateChanges.Enqueue(connected);
            Interlocked.Increment(ref _queuedStateCount);
        }

        private void EnqueueEnvelope(PvPWsServerEnvelope envelope)
        {
            if (envelope == null)
                return;

            while (_queuedEnvelopeCount >= MaxQueuedEnvelopes && _incomingEnvelopes.TryDequeue(out _))
                Interlocked.Decrement(ref _queuedEnvelopeCount);

            _incomingEnvelopes.Enqueue(envelope);
            Interlocked.Increment(ref _queuedEnvelopeCount);
        }

        private void SetLastError(string message)
        {
            lock (_stateLock)
                _lastError = message ?? string.Empty;
        }

        private bool IsGenerationCurrent(long generation)
        {
            lock (_stateLock)
                return !_disposed && _running && _connectionGeneration == generation;
        }

        private static string ResolveActivePlayToken()
        {
            try
            {
                var backend = VpsAccountBackend.ActiveBackend;
                if (backend != null && !string.IsNullOrWhiteSpace(backend.ActivePlayToken))
                    return backend.ActivePlayToken.Trim();
            }
            catch
            {
                // Ignored when backend singleton is not initialized.
            }
            return string.Empty;
        }

#if !UNITY_SERVER && !UNITY_WEBGL
        private enum ReceiveExitReason
        {
            Disconnected = 0,
            AuthRejectedByClose = 1,
            AuthRejectedByEnvelope = 2
        }

        private async Task RunConnectionLoopAsync(
            long generation,
            string apiBaseUrl,
            string authToken,
            CancellationToken ct)
        {
            while (!ct.IsCancellationRequested && IsGenerationCurrent(generation))
            {
                ClientWebSocket socket = null;
                bool connectedDuringAttempt = false;
                bool authFailure = false;
                bool authEnvelopeAlreadyQueued = false;

                try
                {
                    bool useQueryFallback;
                    lock (_stateLock)
                    {
                        if (!IsGenerationCurrentLocked(generation))
                            return;
                        _isConnecting = true;
                        useQueryFallback = _useTokenQueryFallback;
                    }

                    socket = await ConnectSocketAsync(generation, apiBaseUrl, authToken, useQueryFallback, ct).ConfigureAwait(false);
                    if (socket == null)
                    {
                        if (!IsGenerationCurrent(generation) || ct.IsCancellationRequested)
                            return;
                        throw new WebSocketException("WebSocket connection aborted before open.");
                    }

                    string resubscribeJson = null;
                    lock (_stateLock)
                    {
                        if (!IsGenerationCurrentLocked(generation))
                        {
                            _ = CloseAndDisposeSocketAsync(socket);
                            socket = null;
                            return;
                        }

                        _activeSocket = socket;
                        _isConnecting = false;
                        _isConnected = true;
                        _consecutiveFailures = 0;
                        _heartbeatTimerSeconds = 0f;
                        _fallbackPollTimerSeconds = 0f;
                        _lastError = string.Empty;
                        connectedDuringAttempt = true;

                        if (_hasSubscription && !string.IsNullOrEmpty(_subscribedMatchId))
                        {
                            resubscribeJson = PvPRealtimeProtocol.SerializeSubscribe(
                                _subscribedMatchId,
                                _subscribedPlayerId,
                                _lastSeq);
                        }
                    }

                    EnqueueStateChange(true);

                    if (!string.IsNullOrEmpty(resubscribeJson))
                    {
                        byte[] bytes = Encoding.UTF8.GetBytes(resubscribeJson);
                        await SendBytesAsync(generation, socket, bytes, ct).ConfigureAwait(false);
                    }

                    ReceiveExitReason exitReason = await ReceiveLoopAsync(generation, socket, ct).ConfigureAwait(false);
                    authFailure = exitReason != ReceiveExitReason.Disconnected;
                    authEnvelopeAlreadyQueued = exitReason == ReceiveExitReason.AuthRejectedByEnvelope;
                }
                catch (OperationCanceledException)
                {
                    return;
                }
                catch (Exception ex)
                {
                    if (!IsGenerationCurrent(generation) || ct.IsCancellationRequested)
                        return;

                    authFailure = IsAuthException(ex);
                    SetLastError(authFailure ? "WebSocket authentication rejected (HTTP 401)." : ex.Message);
                }
                finally
                {
                    bool emitDisconnected = false;
                    lock (_stateLock)
                    {
                        if (_activeSocket == socket)
                            _activeSocket = null;

                        if (_connectionGeneration == generation)
                        {
                            _isConnecting = false;
                            if (_isConnected || connectedDuringAttempt)
                            {
                                _isConnected = false;
                                emitDisconnected = true;
                            }
                        }
                    }

                    if (socket != null)
                    {
                        try { socket.Dispose(); }
                        catch { /* best-effort socket dispose; may already be disposed by CloseAndDisposeSocketAsync */ }
                    }

                    if (emitDisconnected)
                        EnqueueStateChange(false);
                }

                if (!IsGenerationCurrent(generation) || ct.IsCancellationRequested)
                    return;

                if (authFailure)
                {
                    lock (_stateLock)
                    {
                        if (_connectionGeneration == generation)
                        {
                            _authRejected = true;
                            _running = false;
                            _isConnecting = false;
                            _lastError = "WebSocket authentication rejected (HTTP 401).";
                        }
                    }

                    if (!authEnvelopeAlreadyQueued)
                    {
                        EnqueueEnvelope(new PvPWsServerEnvelope
                        {
                            type = PvPRealtimeProtocol.TypeError,
                            code = "unauthorized",
                            message = "WebSocket authentication rejected (HTTP 401)."
                        });
                    }
                    return;
                }

                int failures;
                lock (_stateLock)
                {
                    if (!IsGenerationCurrentLocked(generation))
                        return;
                    _consecutiveFailures++;
                    failures = _consecutiveFailures;
                }

                float backoffSeconds = ComputeBackoffSeconds(failures);
                int delayMs = Math.Max(100, (int)Math.Round(backoffSeconds * 1000f));

                try
                {
                    await Task.Delay(delayMs, ct).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    return;
                }
            }
        }

        private async Task<ClientWebSocket> ConnectSocketAsync(
            long generation,
            string apiBaseUrl,
            string authToken,
            bool useQueryFallback,
            CancellationToken ct)
        {
            bool hasToken = !string.IsNullOrEmpty(authToken);
            bool headerUnsupported = false;

            if (hasToken && !useQueryFallback)
            {
                string headerUrl = PvPRealtimeProtocol.BuildWebSocketUrl(apiBaseUrl, null);
                var headerSocket = new ClientWebSocket();
                try
                {
                    headerSocket.Options.KeepAliveInterval = TimeSpan.FromSeconds(PvPRealtimeProtocol.HeartbeatIntervalSeconds);
                    headerSocket.Options.SetRequestHeader("Authorization", "Bearer " + authToken);
                }
                catch (Exception ex) when (ex is PlatformNotSupportedException || ex is NotSupportedException || ex is ArgumentException)
                {
                    headerUnsupported = true;
                    try { headerSocket.Dispose(); } catch { /* best-effort dispose before query-token fallback */ }
                    lock (_stateLock)
                    {
                        if (_connectionGeneration == generation)
                            _useTokenQueryFallback = true;
                    }
                }

                if (!headerUnsupported)
                {
                    try
                    {
                        await headerSocket.ConnectAsync(new Uri(headerUrl), ct).ConfigureAwait(false);
                        return headerSocket;
                    }
                    catch
                    {
                        try { headerSocket.Dispose(); } catch { /* best-effort dispose before rethrowing connect failure */ }
                        throw;
                    }
                }
            }

            string fallbackUrl = PvPRealtimeProtocol.BuildWebSocketUrl(apiBaseUrl, hasToken ? authToken : null);
            var querySocket = new ClientWebSocket();
            try
            {
                querySocket.Options.KeepAliveInterval = TimeSpan.FromSeconds(PvPRealtimeProtocol.HeartbeatIntervalSeconds);
                await querySocket.ConnectAsync(new Uri(fallbackUrl), ct).ConfigureAwait(false);
                return querySocket;
            }
            catch
            {
                try { querySocket.Dispose(); } catch { /* best-effort dispose before rethrowing connect failure */ }
                throw;
            }
        }

        private async Task<ReceiveExitReason> ReceiveLoopAsync(long generation, ClientWebSocket socket, CancellationToken ct)
        {
            var receiveBuffer = new byte[ReceiveBufferBytes];
            using (var messageStream = new MemoryStream(ReceiveBufferBytes))
            {
                while (!ct.IsCancellationRequested &&
                       IsGenerationCurrent(generation) &&
                       socket.State == WebSocketState.Open)
                {
                    messageStream.SetLength(0);
                    bool messageTooLarge = false;
                    WebSocketReceiveResult result;

                    do
                    {
                        var segment = new ArraySegment<byte>(receiveBuffer);
                        result = await socket.ReceiveAsync(segment, ct).ConfigureAwait(false);

                        if (result.MessageType == WebSocketMessageType.Close)
                        {
                            bool closeAuthFailure = IsAuthClose(socket.CloseStatus, socket.CloseStatusDescription);
                            if (socket.State == WebSocketState.CloseReceived)
                            {
                                try
                                {
                                    await socket.CloseOutputAsync(
                                        WebSocketCloseStatus.NormalClosure,
                                        "ack",
                                        CancellationToken.None).ConfigureAwait(false);
                                }
                                catch
                                {
                                    // Ignored during remote close handshake.
                                }
                            }
                            return closeAuthFailure
                                ? ReceiveExitReason.AuthRejectedByClose
                                : ReceiveExitReason.Disconnected;
                        }

                        if (result.Count > 0)
                        {
                            if (messageStream.Length + result.Count > PvPRealtimeProtocol.MaxPayloadBytes)
                            {
                                messageTooLarge = true;
                            }
                            else if (!messageTooLarge)
                            {
                                messageStream.Write(receiveBuffer, 0, result.Count);
                            }
                        }
                    }
                    while (!result.EndOfMessage && !ct.IsCancellationRequested);

                    if (messageTooLarge)
                    {
                        EnqueueEnvelope(new PvPWsServerEnvelope
                        {
                            type = PvPRealtimeProtocol.TypeError,
                            code = "payload_too_large",
                            message = "Inbound WebSocket message exceeded maximum byte limit."
                        });
                        continue;
                    }

                    if (result.MessageType != WebSocketMessageType.Text || messageStream.Length == 0)
                        continue;

                    string rawText = Encoding.UTF8.GetString(messageStream.GetBuffer(), 0, (int)messageStream.Length);
                    if (PvPRealtimeProtocol.TryParseServerEnvelope(rawText, out PvPWsServerEnvelope envelope))
                    {
                        EnqueueEnvelope(envelope);
                        if (IsAuthErrorEnvelope(envelope))
                            return ReceiveExitReason.AuthRejectedByEnvelope;
                    }
                    else
                    {
                        EnqueueEnvelope(new PvPWsServerEnvelope
                        {
                            type = PvPRealtimeProtocol.TypeError,
                            code = "invalid_envelope",
                            message = "Unable to parse WebSocket JSON envelope.",
                            rawJson = rawText
                        });
                    }
                }
            }

            return ReceiveExitReason.Disconnected;
        }

        private async Task SendBytesAsync(long generation, ClientWebSocket socket, byte[] bytes, CancellationToken ct)
        {
            if (socket == null || bytes == null || bytes.Length == 0)
                return;

            bool lockAcquired = false;
            try
            {
                await _sendLock.WaitAsync(ct).ConfigureAwait(false);
                lockAcquired = true;

                if (!IsGenerationCurrent(generation) || socket.State != WebSocketState.Open || ct.IsCancellationRequested)
                    return;

                var segment = new ArraySegment<byte>(bytes);
                await socket.SendAsync(segment, WebSocketMessageType.Text, true, ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                // Expected during disconnect.
            }
            catch (ObjectDisposedException)
            {
                // Expected during teardown.
            }
            catch (Exception ex)
            {
                if (IsGenerationCurrent(generation))
                    SetLastError(ex.Message);
            }
            finally
            {
                if (lockAcquired)
                {
                    try { _sendLock.Release(); }
                    catch (ObjectDisposedException) { /* _sendLock disposed during shutdown */ }
                }
            }
        }

        private static async Task CloseAndDisposeSocketAsync(ClientWebSocket socket)
        {
            if (socket == null)
                return;

            try
            {
                if (socket.State == WebSocketState.Open || socket.State == WebSocketState.CloseReceived)
                {
                    using (var closeCts = new CancellationTokenSource(GracefulCloseTimeoutMs))
                    {
                        await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "client_disconnect", closeCts.Token)
                            .ConfigureAwait(false);
                    }
                }
                else
                {
                    socket.Abort();
                }
            }
            catch
            {
                try { socket.Abort(); } catch { /* best-effort abort after CloseOutputAsync failed */ }
            }
            finally
            {
                try { socket.Dispose(); } catch { /* best-effort socket dispose at end of cleanup */ }
            }
        }

        private bool IsGenerationCurrentLocked(long generation)
        {
            return !_disposed && _running && _connectionGeneration == generation;
        }

        private static bool IsAuthException(Exception ex)
        {
            Exception current = ex;
            while (current != null)
            {
                if (current is WebException webEx &&
                    webEx.Response is HttpWebResponse httpResponse &&
                    httpResponse.StatusCode == HttpStatusCode.Unauthorized)
                {
                    return true;
                }

                if (ContainsAuthFailureToken(current.Message))
                    return true;

                current = current.InnerException;
            }
            return false;
        }

        private static bool IsAuthClose(WebSocketCloseStatus? closeStatus, string closeDescription)
        {
            if (closeStatus.HasValue)
            {
                int code = (int)closeStatus.Value;
                if (code == 4401 || code == 4001)
                    return true;
            }

            return ContainsAuthFailureToken(closeDescription);
        }

        private static bool IsAuthErrorEnvelope(PvPWsServerEnvelope envelope)
        {
            if (envelope == null)
                return false;
            if (PvPRealtimeProtocol.ParseServerEnvelopeType(envelope.type) != PvPWsServerMessageType.Error)
                return false;

            string code = envelope.code ?? string.Empty;
            if (string.Equals(code, "401", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(code, "unauthorized", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(code, "auth_required", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(code, "invalid_token", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(code, "session_expired", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(code, "token_expired", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            return false;
        }

        private static bool ContainsAuthFailureToken(string text)
        {
            if (string.IsNullOrEmpty(text))
                return false;

            if (text.IndexOf("unauthorized", StringComparison.OrdinalIgnoreCase) >= 0)
                return true;

            int idx = text.IndexOf("401", StringComparison.Ordinal);
            while (idx >= 0)
            {
                bool leftOk = idx == 0 || !char.IsDigit(text[idx - 1]);
                int end = idx + 3;
                bool rightOk = end >= text.Length || !char.IsDigit(text[end]);
                if (leftOk && rightOk)
                    return true;

                idx = text.IndexOf("401", idx + 3, StringComparison.Ordinal);
            }

            return false;
        }
#endif
    }
}
