using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PlanetDiscover.Backend;
using UnityEngine;
using UnityEngine.TestTools;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Build 0512 sai sem deploy da VPS: o servidor ao vivo não tem /api/gems/* nem o validador de manifesto.
    /// O cliente nunca pode depender disso — validação oficial é local (GemSocketRules) e o save nunca é bloqueado.
    /// </summary>
    public sealed class GemSocketsLegacyServerTests
    {
        private sealed class ScriptedTransport : IVpsHttpTransport
        {
            public readonly List<VpsHttpRequest> Requests = new List<VpsHttpRequest>();
            public Func<VpsHttpRequest, int, VpsHttpResponse> Respond;
            public VpsHttpResponse SendBlocking(VpsHttpRequest r, int t) { Requests.Add(r); return Respond(r, Requests.Count); }
            public void SendAsync(VpsHttpRequest r, int t, Action<VpsHttpResponse> done) { Requests.Add(r); done?.Invoke(Respond(r, Requests.Count)); }
        }

        private const string RawSaveWithHero = "{\"Squad\":[{\"UnitId\":\"hero_kael\",\"Name\":\"Kael\",\"Level\":20}],\"ReserveSquad\":[]}";
        private const string OkBody = "{\"ok\":true,\"slot\":\"slot1\",\"version\":3}";

        [Test]
        public void LegacyServer_AcceptsSaveWithManifest_NoGemRoutesCalled()
        {
            var http = new ScriptedTransport { Respond = (r, n) => r.Url.Contains("/api/gems/")
                ? new VpsHttpResponse { Status = 404, Body = "{\"ok\":false}" }
                : new VpsHttpResponse { Status = 200, Body = OkBody } };
            var api = new VpsAccountApiClient("http://legacy-vps:4180", http);

            VpsResult<VpsSaveResponseDto> res = null;
            api.PutSaveAsync("tok", "slot1", RawSaveWithHero, 2, r => res = r);

            Assert.IsNotNull(res);
            Assert.IsTrue(res.Ok);
            Assert.AreEqual(1, http.Requests.Count);
            Assert.IsFalse(http.Requests.Any(r => r.Url.Contains("/api/gems/")), "cliente não deve depender de /api/gems/*");
            StringAssert.Contains("\"gems\"", http.Requests[0].JsonBody);
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void ServerRejectsManifest_RetriesOnceInLegacyFormat_SaveNotBlocked()
        {
            var http = new ScriptedTransport { Respond = (r, n) => r.JsonBody.Contains("\"gems\"")
                ? new VpsHttpResponse { Status = 422, Body = "{\"ok\":false,\"code\":\"invalid_gem_sockets\"}" }
                : new VpsHttpResponse { Status = 200, Body = OkBody } };
            var api = new VpsAccountApiClient("http://vps:4180", http);

            VpsResult<VpsSaveResponseDto> res = null;
            api.PutSaveAsync("tok", "slot1", RawSaveWithHero, 2, r => res = r);
            Assert.IsTrue(res != null && res.Ok, "save tem que passar no formato legado");
            Assert.AreEqual(2, http.Requests.Count);
            StringAssert.DoesNotContain("\"gems\"", http.Requests[1].JsonBody);

            http.Requests.Clear();
            var blocking = api.PutSaveBlocking("tok", "slot1", RawSaveWithHero, 3, 5);
            Assert.IsTrue(blocking.Ok);
            Assert.AreEqual(2, http.Requests.Count);
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void NetworkFailure_NoRetryLoop_FallsBackOffline()
        {
            var http = new ScriptedTransport { Respond = (r, n) => new VpsHttpResponse { Status = 0, Error = "connection refused" } };
            var api = new VpsAccountApiClient("http://down-vps:4180", http);

            VpsResult<VpsSaveResponseDto> res = null;
            api.PutSaveAsync("tok", "slot1", RawSaveWithHero, 2, r => res = r);
            Assert.IsNotNull(res);
            Assert.IsTrue(res.ShouldFallbackOffline);
            Assert.AreEqual(1, http.Requests.Count);
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void UnreadableSave_SendsLegacyBodyWithoutGemsField()
        {
            var http = new ScriptedTransport { Respond = (r, n) => new VpsHttpResponse { Status = 200, Body = OkBody } };
            var api = new VpsAccountApiClient("http://vps:4180", http);
            var res = api.PutSaveBlocking("tok", "slot1", "ENC1:not-a-valid-payload", 1, 5);
            Assert.IsTrue(res.Ok);
            Assert.AreEqual(1, http.Requests.Count);
            StringAssert.DoesNotContain("\"gems\"", http.Requests[0].JsonBody);
        }
    }
}
