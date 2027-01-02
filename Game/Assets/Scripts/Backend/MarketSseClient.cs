using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using UnityEngine;
#if !UNITY_SERVER
using UnityEngine.Networking;
#endif

namespace PlanetDiscover.Backend
{
    /// <summary>
    /// Parsed Global Market Server-Sent Event frame from <c>GET /api/market/stream</c>.
    /// </summary>
    [Serializable]
    public sealed class MarketSseEvent
    {
        public long EventId;
        public long NotificationId;
        public string EventType = string.Empty;
        public string RawData = string.Empty;
        public string PayloadJson = "{}";
        public long CreatedAtUnixMs;
    }

    /// <summary>
    /// Incremental Server-Sent Events (SSE) parser safe across arbitrary UTF-8 byte chunk boundaries.
    /// Shared by <see cref="MarketSseClient"/> and EditMode unit tests.
    /// </summary>
    public sealed class MarketSseFrameParser
    {
        private readonly Decoder _utf8Decoder = Encoding.UTF8.GetDecoder();
        private readonly StringBuilder _lineBuffer = new StringBuilder(256);
        private readonly StringBuilder _dataBuffer = new StringBuilder(256);
        private char[] _charScratch = new char[1024];

        private bool _pendingCr;
        private bool _hasData;
        private long _currentId;
        private string _currentEvent = string.Empty;

        public long LastEventId { get; private set; }

        public void Reset(long lastEventId = 0L)
        {
            _utf8Decoder.Reset();
            _lineBuffer.Length = 0;
            _dataBuffer.Length = 0;
            _pendingCr = false;
            _hasData = false;
            _currentId = 0L;
            _currentEvent = string.Empty;
            LastEventId = Math.Max(0L, lastEventId);
        }

        public void FeedBytes(
            byte[] data,
            int length,
            Action<MarketSseEvent> onEvent,
            Action<string> onComment = null)
        {
            if (data == null || length <= 0)
                return;

            int safeLen = Math.Min(length, data.Length);
            int maxChars = Encoding.UTF8.GetMaxCharCount(safeLen);
            if (_charScratch.Length < maxChars)
                _charScratch = new char[maxChars];

            int charsDecoded = _utf8Decoder.GetChars(data, 0, safeLen, _charScratch, 0, false);
            for (int i = 0; i < charsDecoded; i++)
                FeedChar(_charScratch[i], onEvent, onComment);
        }

        public void FeedText(
            string text,
            Action<MarketSseEvent> onEvent,
            Action<string> onComment = null)
        {
            if (string.IsNullOrEmpty(text))
                return;

            for (int i = 0; i < text.Length; i++)
                FeedChar(text[i], onEvent, onComment);
        }

        public void Flush(Action<MarketSseEvent> onEvent, Action<string> onComment = null)
        {
            if (_lineBuffer.Length > 0)
                ProcessLine(_lineBuffer.ToString(), onEvent, onComment);
            _lineBuffer.Length = 0;
            DispatchEvent(onEvent);
        }

        private void FeedChar(char c, Action<MarketSseEvent> onEvent, Action<string> onComment)
        {
            if (_pendingCr)
            {
                _pendingCr = false;
                if (c == '\n')
                    return;
            }

            if (c == '\r')
            {
                _pendingCr = true;
                string line = _lineBuffer.ToString();
                _lineBuffer.Length = 0;
                ProcessLine(line, onEvent, onComment);
                return;
            }

            if (c == '\n')
            {
                string line = _lineBuffer.ToString();
                _lineBuffer.Length = 0;
                ProcessLine(line, onEvent, onComment);
                return;
            }

            _lineBuffer.Append(c);
        }

        private void ProcessLine(string line, Action<MarketSseEvent> onEvent, Action<string> onComment)
        {
            if (line.Length == 0)
            {
                DispatchEvent(onEvent);
                return;
            }

            if (line[0] == ':')
            {
                string comment = line.Length > 1 && line[1] == ' ' ? line.Substring(2) : line.Substring(1);
                onComment?.Invoke(comment);
                return;
            }

            int colon = line.IndexOf(':');
            string field;
            string value;
            if (colon < 0)
            {
                field = line;
                value = string.Empty;
            }
            else
            {
                field = line.Substring(0, colon);
                value = line.Substring(colon + 1);
                if (value.Length > 0 && value[0] == ' ')
                    value = value.Substring(1);
            }

            if (string.Equals(field, "id", StringComparison.Ordinal))
            {
                if (value.IndexOf('\0') < 0 &&
                    long.TryParse(value.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out long parsedId) &&
                    parsedId >= 0L)
                {
                    _currentId = parsedId;
                }
            }
            else if (string.Equals(field, "event", StringComparison.Ordinal))
            {
                _currentEvent = value.Trim();
            }
            else if (string.Equals(field, "data", StringComparison.Ordinal))
            {
                if (_hasData)
                    _dataBuffer.Append('\n');
                _dataBuffer.Append(value);
                _hasData = true;
            }
        }

        private void DispatchEvent(Action<MarketSseEvent> onEvent)
        {
            if (!_hasData)
            {
                _currentEvent = string.Empty;
                return;
            }

            string rawData = _dataBuffer.ToString();
            _dataBuffer.Length = 0;
            _hasData = false;

            long frameId = _currentId;
            string frameEvent = _currentEvent;
            _currentEvent = string.Empty;

            ParseDataEnvelope(
                rawData,
                out long notificationId,
                out long jsonEventId,
                out string jsonKind,
                out string payloadJson,
                out long createdAtUnixMs);

            long effectiveEventId = frameId > 0L ? frameId : jsonEventId;
            if (effectiveEventId > LastEventId)
                LastEventId = effectiveEventId;

            string effectiveKind = !string.IsNullOrEmpty(frameEvent) ? frameEvent : jsonKind;
            onEvent?.Invoke(new MarketSseEvent
            {
                EventId = effectiveEventId,
                NotificationId = notificationId,
                EventType = effectiveKind ?? string.Empty,
                RawData = rawData,
                PayloadJson = string.IsNullOrWhiteSpace(payloadJson) ? "{}" : payloadJson,
                CreatedAtUnixMs = createdAtUnixMs
            });
        }

        /// <summary>
        /// Extracts flat envelope fields and raw nested <c>payload</c> JSON substring
        /// from Server/global_market.mjs SSE data frames without relying on Dictionary deserialization.
        /// </summary>
        public static void ParseDataEnvelope(
            string rawData,
            out long notificationId,
            out long eventId,
            out string kind,
            out string payloadJson,
            out long createdAtUnixMs)
        {
            notificationId = 0L;
            eventId = 0L;
            kind = string.Empty;
            payloadJson = "{}";
            createdAtUnixMs = 0L;

            if (string.IsNullOrWhiteSpace(rawData))
                return;

            string trimmed = rawData.Trim();
            if (trimmed.Length < 2 || trimmed[0] != '{')
                return;

            if (TryExtractRawJsonValue(trimmed, "id", out string idRaw))
                long.TryParse(idRaw, NumberStyles.Integer, CultureInfo.InvariantCulture, out notificationId);
            if (TryExtractRawJsonValue(trimmed, "eventId", out string evIdRaw))
                long.TryParse(evIdRaw, NumberStyles.Integer, CultureInfo.InvariantCulture, out eventId);
            if (TryExtractRawJsonValue(trimmed, "createdAt", out string createdRaw))
                long.TryParse(createdRaw, NumberStyles.Integer, CultureInfo.InvariantCulture, out createdAtUnixMs);
            if (TryExtractRawJsonString(trimmed, "kind", out string kindVal))
                kind = kindVal ?? string.Empty;
            if (TryExtractRawJsonValue(trimmed, "payload", out string payloadRaw) && !string.IsNullOrWhiteSpace(payloadRaw))
                payloadJson = payloadRaw;
        }

        private static bool TryExtractRawJsonValue(string json, string propertyName, out string rawValue)
        {
            rawValue = null;
            int valueStart = FindTopLevelPropertyValueStart(json, propertyName);
            if (valueStart < 0 || valueStart >= json.Length)
                return false;

            char first = json[valueStart];
            if (first == '{' || first == '[')
            {
                int depth = 0;
                bool inString = false;
                bool escaped = false;
                for (int i = valueStart; i < json.Length; i++)
                {
                    char c = json[i];
                    if (inString)
                    {
                        if (escaped) escaped = false;
                        else if (c == '\\') escaped = true;
                        else if (c == '"') inString = false;
                        continue;
                    }

                    if (c == '"') inString = true;
                    else if (c == '{' || c == '[') depth++;
                    else if (c == '}' || c == ']')
                    {
                        depth--;
                        if (depth == 0)
                        {
                            rawValue = json.Substring(valueStart, i - valueStart + 1);
                            return true;
                        }
                    }
                }
                return false;
            }

            if (first == '"')
            {
                int end = ScanJsonStringEnd(json, valueStart);
                if (end < 0)
                    return false;
                rawValue = json.Substring(valueStart, end - valueStart + 1);
                return true;
            }

            int pos = valueStart;
            while (pos < json.Length && json[pos] != ',' && json[pos] != '}' && json[pos] != ']' && !char.IsWhiteSpace(json[pos]))
                pos++;
            if (pos <= valueStart)
                return false;

            rawValue = json.Substring(valueStart, pos - valueStart);
            return true;
        }

        private static bool TryExtractRawJsonString(string json, string propertyName, out string value)
        {
            value = null;
            int valueStart = FindTopLevelPropertyValueStart(json, propertyName);
            if (valueStart < 0 || valueStart >= json.Length || json[valueStart] != '"')
                return false;

            int end = ScanJsonStringEnd(json, valueStart);
            if (end < 0)
                return false;

            string inner = json.Substring(valueStart + 1, end - valueStart - 1);
            if (inner.IndexOf('\\') < 0)
            {
                value = inner;
                return true;
            }

            var sb = new StringBuilder(inner.Length);
            for (int i = 0; i < inner.Length; i++)
            {
                char c = inner[i];
                if (c == '\\' && i + 1 < inner.Length)
                {
                    char next = inner[++i];
                    switch (next)
                    {
                        case '"': sb.Append('"'); break;
                        case '\\': sb.Append('\\'); break;
                        case '/': sb.Append('/'); break;
                        case 'b': sb.Append('\b'); break;
                        case 'f': sb.Append('\f'); break;
                        case 'n': sb.Append('\n'); break;
                        case 'r': sb.Append('\r'); break;
                        case 't': sb.Append('\t'); break;
                        case 'u':
                            if (i + 4 < inner.Length &&
                                ushort.TryParse(inner.Substring(i + 1, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out ushort code))
                            {
                                sb.Append((char)code);
                                i += 4;
                            }
                            break;
                        default:
                            sb.Append(next);
                            break;
                    }
                }
                else
                {
                    sb.Append(c);
                }
            }

            value = sb.ToString();
            return true;
        }

        private static int FindTopLevelPropertyValueStart(string json, string propertyName)
        {
            if (string.IsNullOrEmpty(json) || string.IsNullOrEmpty(propertyName))
                return -1;

            int depth = 0;
            bool inString = false;
            bool escaped = false;
            int i = 0;
            while (i < json.Length)
            {
                char c = json[i];
                if (inString)
                {
                    if (escaped) escaped = false;
                    else if (c == '\\') escaped = true;
                    else if (c == '"') inString = false;
                    i++;
                    continue;
                }

                if (c == '{' || c == '[')
                {
                    depth++;
                    i++;
                    continue;
                }

                if (c == '}' || c == ']')
                {
                    depth--;
                    i++;
                    continue;
                }

                if (depth == 1 && c == '"')
                {
                    int keyEnd = ScanJsonStringEnd(json, i);
                    if (keyEnd < 0)
                        return -1;

                    int keyLen = keyEnd - i - 1;
                    bool match = keyLen == propertyName.Length &&
                                 string.CompareOrdinal(json, i + 1, propertyName, 0, keyLen) == 0;
                    int pos = keyEnd + 1;
                    while (pos < json.Length && char.IsWhiteSpace(json[pos]))
                        pos++;

                    if (match && pos < json.Length && json[pos] == ':')
                    {
                        pos++;
                        while (pos < json.Length && char.IsWhiteSpace(json[pos]))
                            pos++;
                        return pos;
                    }

                    i = keyEnd + 1;
                    continue;
                }

                if (c == '"')
                    inString = true;
                i++;
            }

            return -1;
        }

        private static int ScanJsonStringEnd(string json, int quoteIndex)
        {
            bool escaped = false;
            for (int i = quoteIndex + 1; i < json.Length; i++)
            {
                char c = json[i];
                if (escaped)
                {
                    escaped = false;
                    continue;
                }
                if (c == '\\')
                {
                    escaped = true;
                    continue;
                }
                if (c == '"')
                    return i;
            }
            return -1;
        }
    }

    /// <summary>
    /// Pure <c>UnityWebRequest</c> Server-Sent Events client for <c>GET /api/market/stream</c>.
    /// Parses <c>id:</c>/<c>event:</c>/<c>data:</c> frames across chunk boundaries via a custom
    /// <c>DownloadHandlerScript</c>, marshals events through a thread-safe queue drained on the
    /// main thread inside <see cref="Tick"/>, reconnects with exponential backoff, and exposes
    /// <see cref="ShouldPollFallback"/> for automatic HTTP polling fallback.
    /// </summary>
    public sealed class MarketSseClient : IDisposable
    {
        public const float DefaultBaseBackoffSeconds = 2f;
        public const float DefaultMaxBackoffSeconds = 60f;
        public const float DefaultStreamLimitMinBackoffSeconds = 30f;
        public const float DefaultPollingFallbackIntervalSeconds = 20f;
        public const float DefaultStaleConnectionTimeoutSeconds = 65f;
        public const int MaxQueuedEvents = 256;

        private readonly object _sync = new object();
        private readonly Queue<MarketSseEvent> _pendingEvents = new Queue<MarketSseEvent>(32);
        private readonly MarketSseFrameParser _parser = new MarketSseFrameParser();
        private readonly Stopwatch _clock = Stopwatch.StartNew();

        private string _baseUrl = string.Empty;
        private string _bearerToken = string.Empty;
        private bool _useTokenQueryFallback;
        private bool _isRunning;
        private bool _isLiveConnected;
        private bool _pendingConnectedSignal;
        private bool _authRejected;
        private bool _disposed;
        private int _consecutiveFailures;
        private int _lastHttpStatus;
        private bool _hitStreamLimit;
        private float _reconnectTimerSeconds;
        private float _pollTimerSeconds;
        private double _lastActivityTimeSec;
        private double _lastTickClockSec;

#if !UNITY_SERVER
        private UnityWebRequest _activeRequest;
        private UnityWebRequestAsyncOperation _activeOperation;
        private SseDownloadHandler _activeHandler;
#endif

        public bool IsRunning => _isRunning;
        public bool IsLiveSseConnected => _isLiveConnected;
        public bool ShouldPollFallback => !_isLiveConnected;
        public long LastEventId => _parser.LastEventId;
        public int ConsecutiveFailures => _consecutiveFailures;
        public int LastHttpStatus => _lastHttpStatus;
        public bool HitStreamLimit => _hitStreamLimit;
        public bool AuthRejected => _authRejected;

        public event Action<MarketSseEvent> OnEventReceived;
        public event Action<bool> OnConnectionStateChanged;
        public event Action OnPollFallbackRequested;

        public void Start(
            string baseUrl,
            string bearerToken,
            long initialLastEventId = 0L,
            bool useTokenQueryFallback = false)
        {
            if (_disposed)
                return;

            string cleanBase = string.IsNullOrWhiteSpace(baseUrl) ? string.Empty : baseUrl.Trim().TrimEnd('/');
            string cleanToken = string.IsNullOrWhiteSpace(bearerToken) ? string.Empty : bearerToken.Trim();
            if (string.IsNullOrEmpty(cleanBase) || string.IsNullOrEmpty(cleanToken))
            {
                Stop();
                return;
            }

            StopInternal(resetLastEventId: false);

            _baseUrl = cleanBase;
            _bearerToken = cleanToken;
            _useTokenQueryFallback = useTokenQueryFallback;
            _authRejected = false;
            _hitStreamLimit = false;
            _consecutiveFailures = 0;
            _lastHttpStatus = 0;
            _reconnectTimerSeconds = 0f;
            _pollTimerSeconds = 0f;
            _lastTickClockSec = _clock.Elapsed.TotalSeconds;
            _lastActivityTimeSec = _lastTickClockSec;

            lock (_sync)
            {
                _pendingEvents.Clear();
                _pendingConnectedSignal = false;
                _parser.Reset(initialLastEventId);
            }

            _isRunning = true;
#if !UNITY_SERVER
            if (Application.isPlaying)
                BeginConnect();
#endif
        }

        public void UpdateToken(string bearerToken)
        {
            if (_disposed)
                return;

            string cleanToken = string.IsNullOrWhiteSpace(bearerToken) ? string.Empty : bearerToken.Trim();
            if (string.Equals(_bearerToken, cleanToken, StringComparison.Ordinal))
                return;

            _bearerToken = cleanToken;
            if (string.IsNullOrEmpty(_bearerToken))
            {
                Stop();
                return;
            }

            if (_isRunning)
            {
                _authRejected = false;
                _consecutiveFailures = 0;
                _reconnectTimerSeconds = 0f;
                AbortActiveRequest();
                SetLiveConnected(false);
#if !UNITY_SERVER
                if (Application.isPlaying)
                    BeginConnect();
#endif
            }
        }

        public void Stop()
        {
            StopInternal(resetLastEventId: false);
        }

        public void Dispose()
        {
            if (_disposed)
                return;
            _disposed = true;
            StopInternal(resetLastEventId: false);
        }

        public void Tick(float deltaTime = -1f)
        {
            if (_disposed)
                return;

            double nowSec = _clock.Elapsed.TotalSeconds;
            float dt;
            if (deltaTime >= 0f)
            {
                dt = deltaTime;
            }
            else
            {
                dt = (float)Math.Max(0.0, nowSec - _lastTickClockSec);
            }
            _lastTickClockSec = nowSec;

            List<MarketSseEvent> drained = null;
            bool becameLive = false;
            lock (_sync)
            {
                if (_pendingConnectedSignal)
                {
                    _pendingConnectedSignal = false;
                    becameLive = true;
                    _lastActivityTimeSec = nowSec;
                }

                if (_pendingEvents.Count > 0)
                {
                    drained = new List<MarketSseEvent>(_pendingEvents.Count);
                    while (_pendingEvents.Count > 0)
                        drained.Add(_pendingEvents.Dequeue());
                    _lastActivityTimeSec = nowSec;
                }
            }

            if (becameLive && _isRunning)
            {
                _consecutiveFailures = 0;
                _hitStreamLimit = false;
                _lastHttpStatus = 200;
                SetLiveConnected(true);
            }

            if (drained != null)
            {
                for (int i = 0; i < drained.Count; i++)
                    OnEventReceived?.Invoke(drained[i]);
            }

            if (!_isRunning)
                return;

#if !UNITY_SERVER
            if (Application.isPlaying)
            {
                if (_activeRequest != null)
                {
                    if (!_isLiveConnected &&
                        _activeRequest.responseCode == 200 &&
                        !_activeRequest.isDone)
                    {
                        _consecutiveFailures = 0;
                        _hitStreamLimit = false;
                        _lastHttpStatus = 200;
                        _lastActivityTimeSec = nowSec;
                        SetLiveConnected(true);
                    }

                    if (_activeOperation != null && _activeOperation.isDone)
                    {
                        HandleActiveRequestCompleted();
                    }
                    else if (_isLiveConnected &&
                             nowSec - _lastActivityTimeSec >= DefaultStaleConnectionTimeoutSeconds)
                    {
                        AbortActiveRequest();
                        ScheduleReconnect(wasStreamLimit: false);
                    }
                }
                else if (!_authRejected)
                {
                    _reconnectTimerSeconds -= dt;
                    if (_reconnectTimerSeconds <= 0f)
                        BeginConnect();
                }
            }
#endif

            if (!_isLiveConnected && _isRunning)
            {
                _pollTimerSeconds += dt;
                if (_pollTimerSeconds >= DefaultPollingFallbackIntervalSeconds)
                {
                    _pollTimerSeconds = 0f;
                    OnPollFallbackRequested?.Invoke();
                }
            }
            else
            {
                _pollTimerSeconds = 0f;
            }
        }

        public static float ComputeBackoffSeconds(int failureCount, bool isStreamLimit)
        {
            int exponent = Math.Max(0, Math.Min(6, failureCount - 1));
            float backoff = DefaultBaseBackoffSeconds * (1 << exponent);
            if (backoff > DefaultMaxBackoffSeconds)
                backoff = DefaultMaxBackoffSeconds;
            if (isStreamLimit && backoff < DefaultStreamLimitMinBackoffSeconds)
                backoff = DefaultStreamLimitMinBackoffSeconds;
            return backoff;
        }

        private void StopInternal(bool resetLastEventId)
        {
            _isRunning = false;
            _authRejected = false;
            _reconnectTimerSeconds = 0f;
            _pollTimerSeconds = 0f;
            AbortActiveRequest();

            lock (_sync)
            {
                _pendingEvents.Clear();
                _pendingConnectedSignal = false;
                if (resetLastEventId)
                    _parser.Reset(0L);
            }

            SetLiveConnected(false);
        }

        private void SetLiveConnected(bool connected)
        {
            if (_isLiveConnected == connected)
                return;
            _isLiveConnected = connected;
            OnConnectionStateChanged?.Invoke(connected);
        }

        private void EnqueueEventFromHandler(MarketSseEvent ev)
        {
            if (ev == null)
                return;

            lock (_sync)
            {
                _pendingConnectedSignal = true;
                while (_pendingEvents.Count >= MaxQueuedEvents)
                    _pendingEvents.Dequeue();
                _pendingEvents.Enqueue(ev);
            }
        }

        private void OnCommentFromHandler(string comment)
        {
            lock (_sync)
            {
                _pendingConnectedSignal = true;
            }
        }

        private void AbortActiveRequest()
        {
#if !UNITY_SERVER
            if (_activeHandler != null)
            {
                _activeHandler.MarkStopped();
                _activeHandler = null;
            }

            if (_activeRequest != null)
            {
                try { _activeRequest.Abort(); } catch { /* best-effort abort on SSE teardown/reconnect */ }
                try { _activeRequest.Dispose(); } catch { /* best-effort dispose on SSE teardown/reconnect */ }
                _activeRequest = null;
            }

            _activeOperation = null;
#endif
        }

#if !UNITY_SERVER
        private void BeginConnect()
        {
            if (_disposed || !_isRunning || string.IsNullOrEmpty(_baseUrl) || string.IsNullOrEmpty(_bearerToken))
                return;

            AbortActiveRequest();

            string url = _baseUrl + "/api/market/stream";
            if (_useTokenQueryFallback)
                url += "?token=" + Uri.EscapeDataString(_bearerToken);

            try
            {
                var req = new UnityWebRequest(url, UnityWebRequest.kHttpVerbGET);
                var handler = new SseDownloadHandler(this);
                req.downloadHandler = handler;
                req.disposeDownloadHandlerOnDispose = true;
                req.SetRequestHeader("Accept", "text/event-stream");
                req.SetRequestHeader("Cache-Control", "no-cache");
                if (!_useTokenQueryFallback)
                    req.SetRequestHeader("Authorization", "Bearer " + _bearerToken);

                long lastId;
                lock (_sync)
                {
                    lastId = _parser.LastEventId;
                    _parser.Reset(lastId);
                }
                if (lastId > 0L)
                    req.SetRequestHeader("Last-Event-ID", lastId.ToString(CultureInfo.InvariantCulture));

                req.timeout = 0;
                _activeHandler = handler;
                _activeRequest = req;
                _lastActivityTimeSec = _clock.Elapsed.TotalSeconds;
                _activeOperation = req.SendWebRequest();
            }
            catch (Exception)
            {
                AbortActiveRequest();
                ScheduleReconnect(wasStreamLimit: false);
            }
        }

        private void HandleActiveRequestCompleted()
        {
            int status = 0;
            bool wasStreamLimit = false;
            try
            {
                status = (int)_activeRequest.responseCode;
                _lastHttpStatus = status;
                if (status == 429)
                    wasStreamLimit = true;
            }
            catch
            {
                status = 0;
            }

            AbortActiveRequest();

            if (status == 401)
            {
                _authRejected = true;
                _hitStreamLimit = false;
                SetLiveConnected(false);
                return;
            }

            ScheduleReconnect(wasStreamLimit);
        }
#endif

        private void ScheduleReconnect(bool wasStreamLimit)
        {
            _consecutiveFailures++;
            _hitStreamLimit = wasStreamLimit;
            _reconnectTimerSeconds = ComputeBackoffSeconds(_consecutiveFailures, wasStreamLimit);
            SetLiveConnected(false);
        }

#if !UNITY_SERVER
        private sealed class SseDownloadHandler : DownloadHandlerScript
        {
            private readonly MarketSseClient _owner;
            private volatile bool _stopped;

            public SseDownloadHandler(MarketSseClient owner)
                : base(new byte[4096])
            {
                _owner = owner;
            }

            public void MarkStopped()
            {
                _stopped = true;
            }

#if UNITY_5_3_OR_NEWER
            protected override bool ReceiveData(byte[] data, int dataLength)
#else
            // Offline NuGet UnityEngine.Modules 2021.3.33 publicizes DownloadHandler virtuals;
            // real Unity (2021.3 and 6.7) defines them protected.
            public override bool ReceiveData(byte[] data, int dataLength)
#endif
            {
                if (_stopped || _owner == null || _owner._disposed)
                    return false;

                if (data == null || dataLength <= 0)
                    return true;

                lock (_owner._sync)
                {
                    _owner._parser.FeedBytes(
                        data,
                        dataLength,
                        _owner.EnqueueEventFromHandler,
                        _owner.OnCommentFromHandler);
                }
                return true;
            }

#if UNITY_5_3_OR_NEWER
            protected override void CompleteContent()
#else
            public override void CompleteContent()
#endif
            {
                if (_stopped || _owner == null || _owner._disposed)
                    return;

                lock (_owner._sync)
                {
                    _owner._parser.Flush(
                        _owner.EnqueueEventFromHandler,
                        _owner.OnCommentFromHandler);
                }
            }
        }
#endif
    }
}
