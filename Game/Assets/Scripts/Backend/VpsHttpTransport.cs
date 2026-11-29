using System;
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
            if (request.JsonBody != null)
            {
                req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(request.JsonBody));
                req.SetRequestHeader("Content-Type", "application/json");
            }
            req.downloadHandler = new DownloadHandlerBuffer();
            req.SetRequestHeader("Accept", "application/json");
            if (!string.IsNullOrEmpty(request.BearerToken))
                req.SetRequestHeader("Authorization", "Bearer " + request.BearerToken);
            req.timeout = Math.Max(1, timeoutSeconds);
            return req;
        }

        private static VpsHttpResponse ToResponse(UnityWebRequest req)
        {
            int status = (int)req.responseCode;
            if (req.result == UnityWebRequest.Result.ConnectionError || status <= 0)
                return new VpsHttpResponse { Status = 0, Error = req.error ?? "sem conexão" };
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
                    long limitMs = (Math.Max(1, timeoutSeconds) + 1) * 1000L;
                    while (!op.isDone)
                    {
                        if (sw.ElapsedMilliseconds > limitMs)
                        {
                            req.Abort();
                            return new VpsHttpResponse { Status = 0, Error = "timeout" };
                        }
                        Thread.Sleep(10);
                    }
                    return ToResponse(req);
                }
            }
            catch (Exception ex)
            {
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
                onDone?.Invoke(new VpsHttpResponse { Status = 0, Error = ex.GetType().Name });
                return;
            }

            var op = req.SendWebRequest();
            op.completed += _ =>
            {
                VpsHttpResponse resp;
                try { resp = ToResponse(req); }
                catch (Exception ex) { resp = new VpsHttpResponse { Status = 0, Error = ex.GetType().Name }; }
                finally { req.Dispose(); }
                onDone?.Invoke(resp);
            };
        }
    }
}
