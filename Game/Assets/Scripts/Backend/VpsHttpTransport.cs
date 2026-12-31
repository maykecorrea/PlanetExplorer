using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using System.Threading;
using UnityEngine.Networking;

namespace PlanetDiscover.Backend
{
    /// <summary>Pedido HTTP neutro (testável sem rede).</summary>
    public sealed class VpsHttpRequest
    {
        public string Method = "GET";
        public string Url;
        public string BearerToken;
        public string JsonBody;
        /// <summary>Headers HTTP customizados opcionais (ex.: Idempotency-Key, x-internal-key).</summary>
        public Dictionary<string, string> Headers;
    }

    public sealed class VpsHttpResponse
    {
        /// <summary>0 quando não houve resposta do servidor (offline, DNS, timeout).</summary>
        public int Status;
        public string Body;
        public string Error;

        public bool IsNetworkFailure => Status == 0;
        public bool IsServerError => Status >= 500;
        /// <summary>Servidor inalcançável ou quebrado: o cliente pode cair para o modo offline.</summary>
        public bool ShouldFallbackOffline => IsNetworkFailure || IsServerError;
    }

    /// <summary>
    /// Camada de transporte da API de contas da VPS. A implementação real usa
    /// UnityWebRequest; os testes EditMode usam um mock em memória.
    /// </summary>
    public interface IVpsHttpTransport
    {
        /// <summary>Bloqueia até a resposta ou o timeout. Usado só no login/cadastro/retomada.</summary>
        VpsHttpResponse SendBlocking(VpsHttpRequest request, int timeoutSeconds);

        /// <summary>Não bloqueia; o callback roda na thread principal quando a resposta chega.</summary>
        void SendAsync(VpsHttpRequest request, int timeoutSeconds, Action<VpsHttpResponse> onDone);
    }

    public sealed class UnityWebRequestVpsTransport : IVpsHttpTransport
    {
        private static UnityWebRequest Build(VpsHttpRequest request, int timeoutSeconds)
        {
            var req = new UnityWebRequest(request.Url, request.Method ?? "GET");
            bool hasContentType = false;
            if (request.JsonBody != null)
            {
                req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(request.JsonBody));
                req.SetRequestHeader("Content-Type", "application/json");
                hasContentType = true;
            }
            req.downloadHandler = new DownloadHandlerBuffer();
            req.SetRequestHeader("Accept", "application/json");
            bool hasAuthorization = false;
            if (!string.IsNullOrEmpty(request.BearerToken))
            {
                req.SetRequestHeader("Authorization", "Bearer " + request.BearerToken);
                hasAuthorization = true;
            }
            ApplyCustomHeaders(req, request, hasAuthorization, hasContentType);
            req.timeout = Math.Max(1, timeoutSeconds);
            return req;
        }

        private static void ApplyCustomHeaders(UnityWebRequest req, VpsHttpRequest request, bool hasAuthorization, bool hasContentType)
        {
            if (request.Headers == null)
                return;

            foreach (var kv in request.Headers)
            {
                if (string.IsNullOrWhiteSpace(kv.Key) || string.IsNullOrWhiteSpace(kv.Value))
                    continue;

                string key = kv.Key.Trim();
                string value = kv.Value.Trim();

                if (key.IndexOf('\r') >= 0 || key.IndexOf('\n') >= 0 || key.IndexOf('\0') >= 0 || key.IndexOf(':') >= 0)
                    continue;
                if (value.IndexOf('\r') >= 0 || value.IndexOf('\n') >= 0 || value.IndexOf('\0') >= 0)
                    continue;

                // Nao sobrescreve headers gerenciados pelos campos dedicados ou pelo transporte.
                if (hasAuthorization && string.Equals(key, "Authorization", StringComparison.OrdinalIgnoreCase))
                    continue;
                if (hasContentType && string.Equals(key, "Content-Type", StringComparison.OrdinalIgnoreCase))
                    continue;
                if (string.Equals(key, "Host", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(key, "Content-Length", StringComparison.OrdinalIgnoreCase))
                    continue;

                try
                {
                    req.SetRequestHeader(key, value);
                }
                catch (ArgumentException ex)
                {
                    UnityEngine.Debug.LogWarning($"[VPS] Header HTTP invalido ignorado ('{key}'): {ex.Message}");
                }
            }
        }

        private static string SafeEndpointPath(string url)
        {
            if (string.IsNullOrEmpty(url)) return "(vazio)";
            try
            {
                var uri = new Uri(url);
                return $"{uri.Scheme}://{uri.Host}{uri.AbsolutePath}";
            }
            catch
            {
                return "(url-invalida)";
            }
        }

        private static VpsHttpResponse ToResponse(UnityWebRequest req, VpsHttpRequest original)
        {
            int status = (int)req.responseCode;
            if (req.result == UnityWebRequest.Result.ConnectionError || status <= 0)
            {
                string err = req.error ?? "sem conexão";
                UnityEngine.Debug.LogWarning($"[VPS] {original?.Method ?? "GET"} {SafeEndpointPath(original?.Url)} falhou sem resposta (Status=0): {err}");
                return new VpsHttpResponse { Status = 0, Error = err };
            }
            if (status >= 500)
                UnityEngine.Debug.LogWarning($"[VPS] {original?.Method ?? "GET"} {SafeEndpointPath(original?.Url)} retornou HTTP {status}: {req.error ?? "erro interno"}");
            return new VpsHttpResponse
            {
                Status = status,
                Body = req.downloadHandler != null ? req.downloadHandler.text : null,
                Error = req.result == UnityWebRequest.Result.Success ? null : req.error
            };
        }

        public VpsHttpResponse SendBlocking(VpsHttpRequest request, int timeoutSeconds)
        {
            try
            {
                using (var req = Build(request, timeoutSeconds))
                {
                    var op = req.SendWebRequest();
                    var sw = Stopwatch.StartNew();
                    long limitMs = Math.Max(1, timeoutSeconds) * 1000L + 250;
                    while (!op.isDone)
                    {
                        if (sw.ElapsedMilliseconds > limitMs)
                        {
                            req.Abort();
                            UnityEngine.Debug.LogWarning($"[VPS] {request?.Method ?? "GET"} {SafeEndpointPath(request?.Url)} excedeu timeout de {timeoutSeconds}s.");
                            return new VpsHttpResponse { Status = 0, Error = "timeout" };
                        }
                        Thread.Sleep(10);
                    }
                    return ToResponse(req, request);
                }
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogWarning($"[VPS] {request?.Method ?? "GET"} {SafeEndpointPath(request?.Url)} exceção de transporte: {ex.GetType().Name} — {ex.Message}");
                return new VpsHttpResponse { Status = 0, Error = ex.GetType().Name };
            }
        }

        public void SendAsync(VpsHttpRequest request, int timeoutSeconds, Action<VpsHttpResponse> onDone)
        {
            UnityWebRequest req;
            try
            {
                req = Build(request, timeoutSeconds);
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogWarning($"[VPS] {request?.Method ?? "GET"} {SafeEndpointPath(request?.Url)} falhou ao montar requisição: {ex.GetType().Name} — {ex.Message}");
                onDone?.Invoke(new VpsHttpResponse { Status = 0, Error = ex.GetType().Name });
                return;
            }

            var op = req.SendWebRequest();
            op.completed += _ =>
            {
                VpsHttpResponse resp;
                try { resp = ToResponse(req, request); }
                catch (Exception ex) { resp = new VpsHttpResponse { Status = 0, Error = ex.GetType().Name }; }
                finally { req.Dispose(); }
                onDone?.Invoke(resp);
            };
        }
    }
}
