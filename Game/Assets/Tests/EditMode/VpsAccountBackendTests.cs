using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using PlanetDiscover.Backend;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>VPS falsa em memória atrás de <see cref="IVpsHttpTransport"/> (sem rede).</summary>
    internal sealed class FakeVpsTransport : IVpsHttpTransport
    {
        [Serializable] private sealed class Body
        {
            public string email; public string login; public string username; public string password; public bool remember30d;
            public string currentPassword; public string newPassword; public int baseVersion = -1;
            public VpsSaveDataDto data; public bool all;
        }

        private sealed class Acc { public string Id; public string Username; public string Password; public string Email; }
        private sealed class Sess { public string AccId; public bool Remember; }
        private sealed class Save { public string Content; public int Version; public string UpdatedAt; }

        public bool Offline;
        public int FailNextRequests;
        public bool FailNextRegisterAfterCommit;
        public readonly List<VpsHttpRequest> Requests = new List<VpsHttpRequest>();
        private readonly Dictionary<string, Acc> _accounts = new Dictionary<string, Acc>();
        private readonly Dictionary<string, Sess> _sessions = new Dictionary<string, Sess>();
        private readonly Dictionary<string, Save> _saves = new Dictionary<string, Save>();
        private int _seq;
        public DateTime Now = new DateTime(2026, 11, 29, 15, 0, 0, DateTimeKind.Utc);

        public int SessionCount => _sessions.Count;
        public bool IsTokenValid(string t) => t != null && _sessions.ContainsKey(t);
        public bool LastRefreshRemember;
        public int SetEmailCalls;
        public string ServerEmail(string user) => _accounts[user.ToLowerInvariant()].Email;

        public void SeedAccount(string user, string pass, string email = null) =>
            _accounts[user.ToLowerInvariant()] = new Acc { Id = "vps_" + (++_seq), Username = user, Password = pass, Email = email?.Trim().ToLowerInvariant() };

        public void SeedSave(string user, string slot, string content, int version, DateTime updatedUtc)
        {
            var a = _accounts[user.ToLowerInvariant()];
            _saves[a.Id + "|" + slot] = new Save { Content = content, Version = version, UpdatedAt = updatedUtc.ToString("o") };
        }

        public string ServerSaveContent(string user, string slot)
        {
            var a = _accounts[user.ToLowerInvariant()];
            return _saves.TryGetValue(a.Id + "|" + slot, out var s) ? s.Content : null;
        }

        public int ServerSaveVersion(string user, string slot)
        {
            var a = _accounts[user.ToLowerInvariant()];
            return _saves.TryGetValue(a.Id + "|" + slot, out var s) ? s.Version : 0;
        }

        /// <summary>Quando true, SendAsync só responde em <see cref="Pump"/> (prova que nada bloqueia).</summary>
        public bool DeferAsync;
        public int BlockingCalls;
        public int LastTimeoutSeconds;
        private readonly Queue<Action> _deferred = new Queue<Action>();
        public int PendingAsync => _deferred.Count;

        public VpsHttpResponse SendBlocking(VpsHttpRequest r, int timeoutSeconds)
        {
            BlockingCalls++;
            LastTimeoutSeconds = timeoutSeconds;
            return Handle(r);
        }

        public void SendAsync(VpsHttpRequest r, int timeoutSeconds, Action<VpsHttpResponse> onDone)
        {
            LastTimeoutSeconds = timeoutSeconds;
            if (!DeferAsync) { onDone?.Invoke(Handle(r)); return; }
            _deferred.Enqueue(() => onDone?.Invoke(Handle(r)));
        }

        /// <summary>Entrega as respostas pendentes (inclusive as que elas mesmas disparam).</summary>
        public int Pump(int max = 100)
        {
            int n = 0;
            while (_deferred.Count > 0 && n < max) { _deferred.Dequeue()(); n++; }
            return n;
        }

        private static VpsHttpResponse J(int status, object dto) => new VpsHttpResponse { Status = status, Body = JsonUtility.ToJson(dto) };

        private string Issue(string accId, bool remember)
        {
            string t = "tok_" + Guid.NewGuid().ToString("N");
            _sessions[t] = new Sess { AccId = accId, Remember = remember };
            return t;
        }

        private VpsAuthResponseDto AuthOk(Acc a, string token, bool remember) => new VpsAuthResponseDto
        {
            ok = true, token = token, remember = remember,
            expiresAt = Now.AddDays(remember ? 30 : 0.5).ToString("o"),
            account = new VpsAccountDto { accountId = a.Id, username = a.Username, displayName = a.Username, email = a.Email }
        };

        private VpsHttpResponse Handle(VpsHttpRequest r)
        {
            Requests.Add(r);
            if (Offline) return new VpsHttpResponse { Status = 0, Error = "offline" };
            if (FailNextRequests > 0)
            {
                FailNextRequests--;
                return new VpsHttpResponse { Status = 0, Error = "timeout" };
            }
            string path = new Uri(r.Url).AbsolutePath;
            var b = string.IsNullOrEmpty(r.JsonBody) ? new Body() : JsonUtility.FromJson<Body>(r.JsonBody);

            if (path == "/api/account/register")
            {
                string norm = (b.username ?? "").Trim().ToLowerInvariant();
                string em = (b.email ?? "").Trim().ToLowerInvariant();
                if (em.Length == 0) return J(400, new VpsAuthResponseDto { ok = false, code = "email_required", error = AccountInputRules.EmailRequiredMessage });
                if (_accounts.Values.Any(x => x.Email == em))
                    return J(409, new VpsAuthResponseDto { ok = false, code = "email_taken", error = "Este e-mail já tem uma conta. Use a aba ENTRAR." });
                if (_accounts.ContainsKey(norm)) return J(409, new VpsAuthResponseDto { ok = false, code = "username_taken", error = "já existe" });
                SeedAccount(b.username.Trim(), b.password, em);
                var a = _accounts[norm];
                if (FailNextRegisterAfterCommit)
                {
                    FailNextRegisterAfterCommit = false;
                    return new VpsHttpResponse { Status = 0, Error = "timeout-after-commit" };
                }
                return J(201, AuthOk(a, Issue(a.Id, b.remember30d), b.remember30d));
            }
            if (path == "/api/account/login")
            {
                string id = (string.IsNullOrEmpty(b.login) ? b.username : b.login ?? "").Trim().ToLowerInvariant();
                Acc a = id.Contains("@") ? _accounts.Values.FirstOrDefault(x => x.Email == id) : (_accounts.TryGetValue(id, out var byUser) ? byUser : null);
                if (a == null || a.Password != b.password)
                    return J(401, new VpsAuthResponseDto { ok = false, code = "invalid_credentials", error = "Login ou senha incorretos." });
                return J(200, AuthOk(a, Issue(a.Id, b.remember30d), b.remember30d));
            }

            if (r.BearerToken == null || !_sessions.TryGetValue(r.BearerToken, out var sess))
                return J(401, new VpsAuthResponseDto { ok = false, code = "invalid_session" });
            var acc = _accounts.Values.First(x => x.Id == sess.AccId);

            switch (path)
            {
                case "/api/account/session":
                    return J(200, AuthOk(acc, null, sess.Remember));
                case "/api/account/session/refresh":
                    _sessions.Remove(r.BearerToken);
                    LastRefreshRemember = b.remember30d;
                    return J(200, AuthOk(acc, Issue(acc.Id, b.remember30d), b.remember30d));
                case "/api/account/email":
                {
                    if (!string.IsNullOrEmpty(acc.Email)) return J(409, new VpsAuthResponseDto { ok = false, code = "email_already_set", error = "Esta conta já tem e-mail." });
                    string em = (b.email ?? "").Trim().ToLowerInvariant();
                    if (em.Length == 0) return J(400, new VpsAuthResponseDto { ok = false, code = "email_required", error = AccountInputRules.EmailRequiredMessage });
                    if (_accounts.Values.Any(x => x.Email == em))
                        return J(409, new VpsAuthResponseDto { ok = false, code = "email_taken", error = "Este e-mail já tem uma conta. Use a aba ENTRAR." });
                    acc.Email = em;
                    SetEmailCalls++;
                    return J(200, AuthOk(acc, null, sess.Remember));
                }
                case "/api/account/logout":
                    _sessions.Remove(r.BearerToken);
                    return J(200, new VpsAuthResponseDto { ok = true });
                case "/api/account/change-password":
                    if (b.currentPassword != acc.Password) return J(401, new VpsAuthResponseDto { ok = false, code = "invalid_credentials" });
                    acc.Password = b.newPassword;
                    foreach (var k in _sessions.Where(kv => kv.Value.AccId == acc.Id).Select(kv => kv.Key).ToList()) _sessions.Remove(k);
                    return J(200, AuthOk(acc, Issue(acc.Id, b.remember30d), b.remember30d));
                case "/api/account/saves":
                {
                    var resp = new VpsSaveResponseDto { ok = true };
                    foreach (var kv in _saves.Where(kv => kv.Key.StartsWith(acc.Id + "|")))
                        resp.saves.Add(new VpsSaveSummaryDto { slot = kv.Key.Substring(acc.Id.Length + 1), version = kv.Value.Version, updatedAt = kv.Value.UpdatedAt });
                    return J(200, resp);
                }
            }

            if (path.StartsWith("/api/account/saves/"))
            {
                string slot = Uri.UnescapeDataString(path.Substring("/api/account/saves/".Length));
                string key = acc.Id + "|" + slot;
                _saves.TryGetValue(key, out var cur);
                if (r.Method == "GET")
                {
                    if (cur == null) return J(404, new VpsSaveResponseDto { ok = false, code = "not_found" });
                    return J(200, new VpsSaveResponseDto { ok = true, slot = slot, version = cur.Version, updatedAt = cur.UpdatedAt,
                        data = new VpsSaveDataDto { format = "pd-raw-v1", content = cur.Content } });
                }
                if (r.Method == "PUT")
                {
                    int curV = cur?.Version ?? 0;
                    if (b.baseVersion != curV)
                        return J(409, new VpsSaveResponseDto { ok = false, code = "version_conflict", serverVersion = curV, serverUpdatedAt = cur?.UpdatedAt });
                    Now = Now.AddSeconds(1);
                    _saves[key] = new Save { Content = b.data.content, Version = curV + 1, UpdatedAt = Now.ToString("o") };
                    return J(200, new VpsSaveResponseDto { ok = true, slot = slot, version = curV + 1, updatedAt = Now.ToString("o") });
                }
                if (r.Method == "DELETE")
                {
                    if (cur == null) return J(404, new VpsSaveResponseDto { ok = false });
                    if (cur.Version != b.baseVersion) return J(409, new VpsSaveResponseDto { ok = false, serverVersion = cur.Version });
                    _saves.Remove(key);
                    return J(200, new VpsSaveResponseDto { ok = true });
                }
            }
            return J(404, new VpsAuthResponseDto { ok = false, code = "not_found" });
        }
    }

    public class VpsAccountBackendTests
    {
        private string _dir;
        private DateTime _now;
        private FakeVpsTransport _http;
        private LocalAccountDatabaseService _db;
        private LocalEncryptedAuthSessionStore _store;
        private VpsAccountBackend _backend;
        private PersistentAuthSession _session;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "pd_vpsacc_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            _now = new DateTime(2026, 11, 29, 15, 0, 0, DateTimeKind.Utc);
            LocalAccountDatabaseService.ClearActiveSessionForTests();
            _http = new FakeVpsTransport();
            Build();
        }

        private void Build()
        {
            _db = new LocalAccountDatabaseService(_dir);
            _store = new LocalEncryptedAuthSessionStore(_dir);
            _backend = new VpsAccountBackend(new LocalAccountAuthProvider(_db), _store,
                new VpsAccountApiClient("http://fake-vps:4180", _http), () => _now);
            _session = new PersistentAuthSession(_store, _backend, () => _now);
        }

        [TearDown]
        public void TearDown()
        {
            _backend?.SaveSync.Detach();
            LocalAccountDatabaseService.ClearActiveSessionForTests();
            try { if (Directory.Exists(_dir)) Directory.Delete(_dir, true); } catch { }
        }

        private string SessionFileText()
        {
            string p = Path.Combine(_dir, LocalAccountDatabaseService.DbRootFolderName, LocalEncryptedAuthSessionStore.SessionFileName);
            return File.Exists(p) ? File.ReadAllText(p) : null;
        }

        [Test]
        public void ImplementsFacadeInterfaces()
        {
            Assert.IsInstanceOf<IAccountBackend>(_backend);
            Assert.IsInstanceOf<IAccountSessionLifecycle>(_backend);
            Assert.AreSame(_backend, _session.Auth);
        }

        [Test]
        public void Register_CreatesAccountOnVps_AndLocalMirror()
        {
            Assert.IsTrue(_session.Register("kael@teste.com", "Kael", "segredo123", "segredo123", out var acc, out string msg), msg);
            Assert.IsTrue(_backend.IsOnline);
            StringAssert.StartsWith("vps_", acc.RemoteAccountId);
            Assert.AreEqual(acc.AccountId, LocalAccountDatabaseService.ActiveLoggedInAccount.AccountId);
            Assert.IsTrue(_db.VerifyLocalPassword("kael", "segredo123"), "espelho offline usa a mesma senha");
            Assert.AreEqual("kael@teste.com", acc.Email);
            Assert.IsFalse(_session.Register("outro@teste.com", "KAEL", "outra1234", "outra1234", out _, out msg));
        }

        [Test]
        public void Register_RejectsShortPassword_AndMismatch()
        {
            Assert.IsFalse(_session.Register("vega@teste.com", "vega", "12345", "12345", out _, out _));
            Assert.IsFalse(_session.Register("vega@teste.com", "vega", "segredo123", "segredo124", out _, out string msg));
            Assert.AreEqual(LocalAccountDatabaseService.PasswordMismatchMessage, msg);
            Assert.AreEqual(0, _http.Requests.Count, "validação local antes de chamar a VPS");
        }

        [Test]
        public void Login_WrongPassword_Fails()
        {
            _http.SeedAccount("kael", "segredo123");
            Assert.IsFalse(_session.Login("kael", "errada99", out _, out string msg));
            StringAssert.Contains("incorretos", msg);
        }

        [Test]
        public void Remember_StoresVpsTokenEncrypted_NeverPassword()
        {
            _http.SeedAccount("kael", "segredo123");
            Assert.IsTrue(_session.Login("kael", "segredo123", out var acc, out _));
            _session.Remember(acc);

            Assert.IsTrue(_http.LastRefreshRemember, "sessão promovida a 30 dias no servidor");
            Assert.IsTrue(_store.TryLoad(out var cred));
            StringAssert.StartsWith(VpsAccountBackend.TokenPrefix, cred.Token);
            Assert.IsTrue(_http.IsTokenValid(cred.Token.Substring(VpsAccountBackend.TokenPrefix.Length)));
            Assert.IsTrue(cred.TryGetExpiresAtUtc(out var exp));
            Assert.That((exp - _now).TotalDays, Is.EqualTo(30).Within(0.01));
            string file = SessionFileText();
            Assert.IsFalse(file.Contains("segredo123"));
            Assert.IsFalse(file.Contains(cred.Token), "arquivo do cofre é criptografado");
        }

        [Test]
        public void Resume_ValidatesTokenOnVps()
        {
            _http.SeedAccount("kael", "segredo123");
            _session.Login("kael", "segredo123", out var acc, out _);
            _session.Remember(acc);

            LocalAccountDatabaseService.ClearActiveSessionForTests();
            Build(); // novo boot do jogo
            Assert.IsTrue(_session.TryResume(out var resumed, out string msg), msg);
            Assert.AreEqual(acc.AccountId, resumed.AccountId);
            Assert.IsTrue(_backend.IsOnline);
            Assert.AreEqual("/api/account/session", new Uri(_http.Requests.Last().Url).AbsolutePath);
        }

        [Test]
        public void Resume_RevokedOnServer_ClearsStore()
        {
            _http.SeedAccount("kael", "segredo123");
            _session.Login("kael", "segredo123", out var acc, out _);
            _session.Remember(acc);
            _store.TryLoad(out var cred);
            // outro PC trocou a senha → servidor revogou tudo
            _http.SendBlocking(new VpsHttpRequest { Method = "POST", Url = "http://fake-vps:4180/api/account/logout",
                BearerToken = cred.Token.Substring(VpsAccountBackend.TokenPrefix.Length), JsonBody = "{}" }, 1);

            Build();
            Assert.IsFalse(_session.TryResume(out _, out _));
            Assert.IsFalse(_store.TryLoad(out _));
        }

        [Test]
        public void Resume_Offline_UsesLocalMirror_UntilExpiry()
        {
            _http.SeedAccount("kael", "segredo123");
            _session.Login("kael", "segredo123", out var acc, out _);
            _session.Remember(acc);
            _http.Offline = true;
            Build();
            Assert.IsTrue(_session.TryResume(out var resumed, out string msg), msg);
            Assert.AreEqual(acc.AccountId, resumed.AccountId);

            _now = _now.AddDays(31);
            Build();
            Assert.IsFalse(_session.TryResume(out _, out _), "30 dias vencidos");
        }

        [Test]
        public void Login_Offline_FallsBackToLocalMirror()
        {
            _http.SeedAccount("kael", "segredo123");
            Assert.IsTrue(_session.Login("kael", "segredo123", out _, out _));
            _backend.SignOut();
            _http.Offline = true;
            Assert.IsTrue(_session.Login("kael", "segredo123", out var acc, out string msg), msg);
            StringAssert.Contains("offline", msg);
            Assert.IsFalse(_backend.IsOnline);
            Assert.IsFalse(_session.Login("ninguem", "segredo123", out _, out _));
            Assert.IsFalse(_session.Login("kael", "errada99", out _, out _));
        }

        [Test]
        public void Login_LocalOnlyAccount_EntersLocally_AndAsksForEmailAccount()
        {
            Assert.IsTrue(_db.RegisterAccount("antigo", "senhaantiga", "senhaantiga", out _, out _));
            Assert.IsTrue(_session.Login("antigo", "senhaantiga", out var acc, out string msg), msg);
            Assert.AreEqual(VpsAccountBackend.LocalOnlyAccountMessage, msg);
            Assert.IsFalse(_backend.IsOnline);
            Assert.IsTrue(string.IsNullOrEmpty(acc.RemoteAccountId));
            Assert.IsFalse(_http.Requests.Any(r => r.Url.EndsWith("/api/account/register")), "sem e-mail não cria conta na VPS");
        }

        // ------------------------- e-mail obrigatório no cadastro -------------------------

        [Test]
        public void Register_WithoutEmail_IsRefusedLocally_BeforeNetwork()
        {
            Assert.IsFalse(_session.Register("Kael", "segredo123", "segredo123", out _, out string msg));
            Assert.AreEqual(AccountInputRules.EmailRequiredMessage, msg);
            Assert.IsFalse(_session.Register("cabelo2@gmail", "Kael", "segredo123", "segredo123", out _, out msg));
            Assert.AreEqual(AccountInputRules.EmailInvalidMessage, msg);
            Assert.IsFalse(_session.Register("cabelo2@gmail.com", "cabelo2@gmail.com", "segredo123", "segredo123", out _, out msg));
            Assert.AreEqual(AccountInputRules.UsernameInvalidMessage, msg, "e-mail no campo usuário: erro exato");
            Assert.AreEqual(0, _http.Requests.Count);
        }

        [Test]
        public void Register_SendsEmail_AndLoginWorksByEmailOrUsername()
        {
            Assert.IsTrue(_session.Register(" Cabelo2@Gmail.com ", "Filhote", "segredo123", "segredo123", out var acc, out string msg), msg);
            StringAssert.Contains("\"email\":\"cabelo2@gmail.com\"", _http.Requests.Last().JsonBody);
            _backend.SignOut();
            Assert.IsTrue(_session.Login("CABELO2@gmail.com", "segredo123", out var byEmail, out msg), msg);
            Assert.AreEqual("Filhote", byEmail.Username, "espelho local usa o usuário da VPS, não o e-mail digitado");
            Assert.AreEqual(acc.AccountId, byEmail.AccountId);
            _backend.SignOut();
            Assert.IsTrue(_session.Login("filhote", "segredo123", out var byUser, out msg), msg);
            Assert.AreEqual(acc.AccountId, byUser.AccountId);
            Assert.IsNull(_db.FindAccountByUsername("cabelo2@gmail.com"), "nenhuma conta local com o e-mail como usuário");
        }

        [Test]
        public void Register_ShowsRealServerError_EmailTaken()
        {
            _http.SeedAccount("kael", "segredo123", "kael@teste.com");
            Assert.IsFalse(_session.Register("KAEL@teste.com", "outro", "segredo123", "segredo123", out _, out string msg));
            Assert.AreEqual("Este e-mail já tem uma conta. Use a aba ENTRAR.", msg);
        }

        [Test]
        public void Register_Offline_IsRefused_NoLocalOnlyAccount()
        {
            _http.Offline = true;
            Assert.IsFalse(_session.Register("nova@teste.com", "nova", "segredo123", "segredo123", out _, out string msg));
            Assert.AreEqual(VpsAccountBackend.RegisterNeedsInternetMessage, msg);
            Assert.IsNull(_db.FindAccountByUsername("nova"));
        }

        [Test]
        public void LoginOffline_ByEmail_UsesLocalMirror()
        {
            _http.SeedAccount("kael", "segredo123", "kael@teste.com");
            Assert.IsTrue(_session.Login("kael", "segredo123", out _, out _));
            _backend.SignOut();
            _http.Offline = true;
            Assert.IsTrue(_session.Login("Kael@Teste.com", "segredo123", out var acc, out string msg), msg);
            Assert.AreEqual("kael", acc.Username);
        }

        // ------------------------- conta antiga sem e-mail -------------------------

        [Test]
        public void LegacyAccount_NeedsEmail_UntilSetOnce()
        {
            _http.SeedAccount("cabelo", "segredo123");
            Assert.IsTrue(_session.Login("cabelo", "segredo123", out _, out string msg), msg);
            Assert.IsTrue(_backend.NeedsEmail);

            Assert.IsFalse(_backend.SetEmail("cabelo2@gmail", out msg));
            Assert.AreEqual(AccountInputRules.EmailInvalidMessage, msg);
            Assert.AreEqual(0, _http.SetEmailCalls, "validação no cliente antes da rede");

            Assert.IsTrue(_backend.SetEmail(" Cabelo2@Gmail.com ", out msg), msg);
            Assert.AreEqual(VpsAccountBackend.EmailSavedMessage, msg);
            Assert.IsFalse(_backend.NeedsEmail);
            Assert.AreEqual("cabelo2@gmail.com", _http.ServerEmail("cabelo"));
            Assert.AreEqual("cabelo2@gmail.com", _db.FindAccountByUsername("cabelo").Email);

            _backend.SignOut();
            Assert.IsTrue(_session.Login("cabelo2@gmail.com", "segredo123", out _, out msg), msg);
            Assert.IsFalse(_backend.NeedsEmail, "não pede mais depois de salvo");
        }

        [Test]
        public void NeedsEmail_False_WithEmail_OrOffline()
        {
            _http.SeedAccount("kael", "segredo123", "kael@teste.com");
            Assert.IsTrue(_session.Login("kael", "segredo123", out _, out _));
            Assert.IsFalse(_backend.NeedsEmail);
            _http.SeedAccount("velho", "segredo123");
            Assert.IsTrue(_session.Login("velho", "segredo123", out _, out _));
            _backend.SignOut();
            _http.Offline = true;
            Assert.IsTrue(_session.Login("velho", "segredo123", out _, out _));
            Assert.IsFalse(_backend.NeedsEmail, "offline não pede (não daria para salvar)");
            Assert.IsFalse(_backend.SetEmail("velho@teste.com", out string msg));
            Assert.AreEqual(VpsAccountBackend.SetEmailOfflineMessage, msg);
        }

        [Test]
        public void SetEmail_ShowsRealServerError_Taken()
        {
            _http.SeedAccount("dono", "segredo123", "dono@teste.com");
            _http.SeedAccount("cabelo", "segredo123");
            Assert.IsTrue(_session.Login("cabelo", "segredo123", out _, out _));
            Assert.IsFalse(_backend.SetEmail("DONO@teste.com", out string msg));
            Assert.AreEqual("Este e-mail já tem uma conta. Use a aba ENTRAR.", msg);
            Assert.IsTrue(_backend.NeedsEmail);
        }

        [Test]
        public void Resume_LegacyAccount_StillNeedsEmail()
        {
            _http.SeedAccount("cabelo", "segredo123");
            _session.Login("cabelo", "segredo123", out var acc, out _);
            _session.Remember(acc);
            Build();
            Assert.IsTrue(_session.TryResume(out _, out string msg), msg);
            Assert.IsTrue(_backend.NeedsEmail);
        }

        [Test]
        public void AccountInputRules_MatchServerRules()
        {
            Assert.IsNull(AccountInputRules.ValidateEmail("cabelo2@gmail.com"));
            Assert.IsNull(AccountInputRules.ValidateEmail("  A.B+c@sub.exemplo.com.br "));
            Assert.AreEqual(AccountInputRules.EmailRequiredMessage, AccountInputRules.ValidateEmail("   "));
            foreach (var bad in new[] { "cabelo2@gmail", "cabelo2gmail.com", "a@b@c.com", "a b@c.com", "@gmail.com" })
                Assert.AreEqual(AccountInputRules.EmailInvalidMessage, AccountInputRules.ValidateEmail(bad), bad);
            foreach (var ok in new[] { "Kael", "Filhote de Cabelo", "ação_1.x-y", "abc" })
                Assert.IsNull(AccountInputRules.ValidateUsername(ok), ok);
            foreach (var bad in new[] { "ab", "cabelo2@gmail.com", "nome!", new string('a', 25) })
                Assert.AreEqual(AccountInputRules.UsernameInvalidMessage, AccountInputRules.ValidateUsername(bad), bad);
            Assert.AreEqual(AccountInputRules.PasswordInvalidMessage, AccountInputRules.ValidatePassword("12345"));
            Assert.IsNull(AccountInputRules.ValidatePassword("123456"));
        }

        [Test]
        public void ChangePassword_RevokesAllSessions_AndUpdatesMirror()
        {
            _http.SeedAccount("kael", "segredo123");
            _session.Login("kael", "segredo123", out var acc, out _);
            _session.Remember(acc);
            Assert.IsTrue(_session.ChangePassword("kael", "segredo123", "novaSenha9", "novaSenha9", out _, out string msg), msg);
            Assert.IsFalse(_store.TryLoad(out _), "auto-login apagado");
            Assert.AreEqual(1, _http.SessionCount, "só a nova sessão de jogo sobrou");
            Assert.IsTrue(_db.VerifyLocalPassword("kael", "novaSenha9"));
            Assert.IsFalse(_session.ChangePassword("kael", "errada", "outra12345", "outra12345", out _, out _));
        }

        [Test]
        public void Forget_RevokesStoredVpsToken_SignOutEndsPlaySession()
        {
            _http.SeedAccount("kael", "segredo123");
            _session.Login("kael", "segredo123", out var acc, out _);
            _session.Remember(acc);
            _session.SignOut(acc.AccountId);
            Assert.IsFalse(_store.TryLoad(out _));
            Assert.IsFalse(_backend.IsOnline);
            Assert.AreEqual(0, _http.SessionCount);
        }

        [Test]
        public void UncheckedRemember_RevokesOldStoredToken_KeepsPlaySession()
        {
            _http.SeedAccount("kael", "segredo123");
            _session.Login("kael", "segredo123", out var acc, out _);
            _session.Remember(acc);
            _store.TryLoad(out var old);
            Build();
            _session.Login("kael", "segredo123", out acc, out _);
            _session.Forget(acc.AccountId);
            Assert.IsFalse(_http.IsTokenValid(old.Token.Substring(VpsAccountBackend.TokenPrefix.Length)));
            Assert.IsTrue(_backend.IsOnline);
        }

        // ------------------------- saves -------------------------

        private LocalJsonSaveRepository LoginAndRepo(string user = "kael")
        {
            Assert.IsTrue(_session.Login(user, "segredo123", out var acc, out string msg), msg);
            return _session.CreateSaveRepositoryForAccount(acc);
        }

        [Test]
        public void SaveWrite_UploadsToVps_WithVersion()
        {
            _http.SeedAccount("kael", "segredo123");
            var repo = LoginAndRepo();
            repo.WriteCheckpointEnvelope("checkpoint_slot_1", "ENVELOPE-A");
            Assert.AreEqual("CHK1:ENVELOPE-A", _http.ServerSaveContent("kael", "checkpoint_slot_1"));
            Assert.AreEqual(1, _http.ServerSaveVersion("kael", "checkpoint_slot_1"));

            // outra instância (troca de cena) para a mesma pasta continua sincronizando
            var other = new LocalJsonSaveRepository(repo.BaseDirectory);
            other.WriteCheckpointEnvelope("checkpoint_slot_1", "ENVELOPE-B");
            Assert.AreEqual(2, _http.ServerSaveVersion("kael", "checkpoint_slot_1"));
            Assert.AreEqual("CHK1:ENVELOPE-B", _http.ServerSaveContent("kael", "checkpoint_slot_1"));
        }

        [Test]
        public void SaveWrite_ConflictOnServer_LocalJustSavedWins()
        {
            _http.SeedAccount("kael", "segredo123");
            var repo = LoginAndRepo();
            repo.WriteCheckpointEnvelope("checkpoint_slot_1", "A");
            _http.SeedSave("kael", "checkpoint_slot_1", "CHK1:OUTRO-PC", 5, _http.Now);
            repo.WriteCheckpointEnvelope("checkpoint_slot_1", "B");
            Assert.AreEqual("CHK1:B", _http.ServerSaveContent("kael", "checkpoint_slot_1"));
            Assert.AreEqual(6, _http.ServerSaveVersion("kael", "checkpoint_slot_1"));
        }

        [Test]
        public void Login_DownloadsCloudSaves_IntoLocalCache()
        {
            _http.SeedAccount("kael", "segredo123");
            _http.SeedSave("kael", "save_slot_2", "ENC1:DA-NUVEM", 3, _http.Now);
            var repo = LoginAndRepo();
            Assert.AreEqual("ENC1:DA-NUVEM", repo.ReadRawSlot("save_slot_2"));
            Assert.AreEqual(3, _backend.SaveSync.GetSyncedVersion("save_slot_2"));
            Assert.AreEqual(3, _http.ServerSaveVersion("kael", "save_slot_2"), "download não ecoa upload");
        }

        [Test]
        public void Login_UploadsLocalOnlySaves()
        {
            _http.SeedAccount("kael", "segredo123");
            Assert.IsTrue(_db.RegisterAccount("kael", "segredo123", "segredo123", out var local, out _));
            string dir = _db.GetUserSaveDirectory(local);
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "save_slot_1.json"), "ENC1:OFFLINE");
            File.WriteAllText(Path.Combine(dir, "input_bindings.json"), "{}");
            LoginAndRepo();
            Assert.AreEqual("ENC1:OFFLINE", _http.ServerSaveContent("kael", "save_slot_1"));
            Assert.IsNull(_http.ServerSaveContent("kael", "input_bindings"), "só slots de save sobem");
        }

        [Test]
        public void Conflict_ServerNewer_KeepsLocalBackup()
        {
            _http.SeedAccount("kael", "segredo123");
            Assert.IsTrue(_db.RegisterAccount("kael", "segredo123", "segredo123", out var local, out _));
            string dir = _db.GetUserSaveDirectory(local);
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, "save_slot_1.json");
            File.WriteAllText(path, "ENC1:VELHO-LOCAL");
            File.SetLastWriteTimeUtc(path, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc));
            _http.SeedSave("kael", "save_slot_1", "ENC1:NOVO-NUVEM", 4, new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc));

            var repo = LoginAndRepo();
            Assert.AreEqual("ENC1:NOVO-NUVEM", repo.ReadRawSlot("save_slot_1"));
            Assert.AreEqual(1, Directory.GetFiles(dir, "save_slot_1.json.conflict-*.bak").Length);
        }

        [Test]
        public void Conflict_LocalNewer_Uploads()
        {
            _http.SeedAccount("kael", "segredo123");
            Assert.IsTrue(_db.RegisterAccount("kael", "segredo123", "segredo123", out var local, out _));
            string dir = _db.GetUserSaveDirectory(local);
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "save_slot_1.json"), "ENC1:NOVO-LOCAL");
            _http.SeedSave("kael", "save_slot_1", "ENC1:VELHO-NUVEM", 2, new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc));
            LoginAndRepo();
            Assert.AreEqual("ENC1:NOVO-LOCAL", _http.ServerSaveContent("kael", "save_slot_1"));
            Assert.AreEqual(3, _http.ServerSaveVersion("kael", "save_slot_1"));
        }

        [Test]
        public void OfflineSave_IsFlushedOnQuit()
        {
            _http.SeedAccount("kael", "segredo123");
            var repo = LoginAndRepo();
            _http.Offline = true;
            repo.WriteCheckpointEnvelope("checkpoint_slot_1", "SEM-REDE");
            Assert.IsNull(_http.ServerSaveContent("kael", "checkpoint_slot_1"));
            _http.Offline = false;
            Assert.AreEqual(1, _backend.SaveSync.FlushBlocking(1));
            Assert.AreEqual("CHK1:SEM-REDE", _http.ServerSaveContent("kael", "checkpoint_slot_1"));
            Assert.AreEqual(0, _backend.SaveSync.FlushBlocking(1), "nada pendente");
        }

        [Test]
        public void DeleteSlot_DeletesOnVps()
        {
            _http.SeedAccount("kael", "segredo123");
            _http.SeedSave("kael", "save_slot_3", "ENC1:X", 1, _http.Now);
            var repo = LoginAndRepo();
            Assert.IsTrue(repo.DeleteSlot(3));
            Assert.IsNull(_http.ServerSaveContent("kael", "save_slot_3"));
        }

        [Test]
        public void SyncableSlotFilter()
        {
            Assert.IsTrue(VpsSaveSync.IsSyncableSlot("save_slot_1"));
            Assert.IsTrue(VpsSaveSync.IsSyncableSlot("boss_autocheckpoint"));
            Assert.IsTrue(VpsSaveSync.IsSyncableSlot("checkpoint_slot_1"));
            Assert.IsFalse(VpsSaveSync.IsSyncableSlot("vps_sync_state"));
            Assert.IsFalse(VpsSaveSync.IsSyncableSlot("../etc"));
        }

        [Test]
        public void Login_RequestBody_NeverLogsOrStoresPassword_InSyncState()
        {
            _http.SeedAccount("kael", "segredo123");
            var repo = LoginAndRepo();
            repo.WriteCheckpointEnvelope("checkpoint_slot_1", "A");
            string state = File.ReadAllText(Path.Combine(repo.BaseDirectory, VpsSaveSync.StateFileName));
            Assert.IsFalse(state.Contains("segredo123"));
            Assert.IsFalse(state.Contains("tok_"));
            string accounts = File.ReadAllText(Path.Combine(_dir, LocalAccountDatabaseService.DbRootFolderName, LocalAccountDatabaseService.AccountsDbFileName));
            Assert.IsFalse(accounts.Contains("segredo123"));
            Assert.IsFalse(accounts.Contains("tok_"));
        }
        // ------------------------- assíncrono (sem congelar) -------------------------

        [Test]
        public void AuthTimeout_IsFifteenSeconds()
        {
            Assert.AreEqual(15, VpsAccountApiClient.AuthTimeoutSeconds);
            _http.SeedAccount("kael", "segredo123");
            _session.LoginAsync("kael", "segredo123", _ => { });
            Assert.AreEqual(15, _http.LastTimeoutSeconds);
        }

        [Test]
        public void LoginAsync_TransientNetworkTimeout_RetriesOnceAndSucceeds()
        {
            _http.SeedAccount("kael", "segredo123", "kael@teste.com");
            _http.FailNextRequests = 1;
            _http.DeferAsync = true;
            AuthResult result = null;
            _session.LoginAsync("kael@teste.com", "segredo123", r => result = r);
            _http.Pump();
            Assert.IsNotNull(result);
            Assert.IsTrue(result.Ok, result.Message);
            Assert.IsTrue(_backend.IsOnline, "retry automático deve concluir login online");
            Assert.AreEqual(2, _http.Requests.Count);
        }

        [Test]
        public void RegisterAsync_TimeoutAfterServerCommitted_RecoversViaLogin()
        {
            _http.FailNextRegisterAfterCommit = true;
            _http.DeferAsync = true;
            AuthResult result = null;
            _session.RegisterAsync("novo@teste.com", "novo123", "segredo123", "segredo123", r => result = r);
            _http.Pump();
            Assert.IsNotNull(result);
            Assert.IsTrue(result.Ok, result.Message);
            Assert.IsTrue(_backend.IsOnline, "deve recuperar a conta recém-criada via login após 499/timeout");
            Assert.AreEqual("novo123", result.Account.Username);
            Assert.AreEqual("novo@teste.com", result.Account.Email);
        }

        [Test]
        public void BackendEndpointConfig_UpgradesLegacyInsecureHttpFallbackToHttps()
        {
            Assert.AreEqual(
                BackendEndpointConfig.DefaultProductionApiUrl,
                BackendEndpointConfig.UpgradeLegacyInsecureDefault(BackendEndpointConfig.FallbackHttpApiUrl));
            Assert.AreEqual(
                "https://custom.exemplo.com",
                BackendEndpointConfig.UpgradeLegacyInsecureDefault("https://custom.exemplo.com"));
        }

        [Test]
        public void LoginAsync_NeverBlocks_CallbackAfterResponse()
        {
            _http.SeedAccount("kael", "segredo123");
            _http.DeferAsync = true;
            AuthResult result = null;
            _session.LoginAsync("kael", "segredo123", r => result = r);
            Assert.IsNull(result, "retorna antes da resposta da VPS");
            Assert.AreEqual(0, _http.BlockingCalls);
            Assert.AreEqual(1, _http.PendingAsync);
            _http.Pump();
            Assert.IsNotNull(result);
            Assert.IsTrue(result.Ok, result.Message);
            Assert.IsTrue(_backend.IsOnline);
        }

        [Test]
        public void RegisterAsync_AndRememberAsync_StoreVpsToken()
        {
            _http.DeferAsync = true;
            AuthResult result = null;
            _session.RegisterAsync("nova@teste.com", "nova", "segredo123", "segredo123", r => result = r);
            _http.Pump();
            Assert.IsTrue(result.Ok, result.Message);
            bool remembered = false;
            _session.RememberAsync(result.Account, () => remembered = true);
            Assert.IsFalse(remembered);
            _http.Pump();
            Assert.IsTrue(remembered);
            Assert.IsTrue(_store.TryLoad(out var cred));
            StringAssert.StartsWith(VpsAccountBackend.TokenPrefix, cred.Token);
            Assert.IsTrue(_http.LastRefreshRemember);
            Assert.AreEqual(0, _http.BlockingCalls);
        }

        [Test]
        public void TryResumeAsync_ValidatesWithoutBlocking_AndRevokedClearsStore()
        {
            _http.SeedAccount("kael", "segredo123");
            _session.Login("kael", "segredo123", out var acc, out _);
            _session.Remember(acc);
            Build();
            _http.DeferAsync = true;
            int blockingBefore = _http.BlockingCalls;
            AuthResult result = null;
            _session.TryResumeAsync(r => result = r);
            Assert.IsNull(result);
            _http.Pump();
            Assert.IsTrue(result.Ok, result.Message);
            Assert.AreEqual(acc.AccountId, result.Account.AccountId);
            Assert.AreEqual(blockingBefore, _http.BlockingCalls);

            // revogado no servidor → falha e o cofre é apagado
            _store.TryLoad(out var cred);
            _http.DeferAsync = false;
            _http.SendBlocking(new VpsHttpRequest { Method = "POST", Url = "http://fake-vps:4180/api/account/logout",
                BearerToken = cred.Token.Substring(VpsAccountBackend.TokenPrefix.Length), JsonBody = "{}" }, 1);
            Build();
            _http.DeferAsync = true;
            result = null;
            _session.TryResumeAsync(r => result = r);
            _http.Pump();
            Assert.IsFalse(result.Ok);
            Assert.IsFalse(_store.TryLoad(out _));
        }

        [Test]
        public void LoginAsync_Offline_FallsBackToLocalMirror()
        {
            _http.SeedAccount("kael", "segredo123");
            Assert.IsTrue(_session.Login("kael", "segredo123", out _, out _));
            _backend.SignOut();
            _http.Offline = true;
            _http.DeferAsync = true;
            AuthResult result = null;
            _session.LoginAsync("kael", "segredo123", r => result = r);
            _http.Pump();
            Assert.IsTrue(result.Ok, result.Message);
            StringAssert.Contains("offline", result.Message);
        }

        [Test]
        public void FacadeAsync_WrapsLocalBackend_Immediately()
        {
            var local = new PersistentAuthSession(new LocalEncryptedAuthSessionStore(_dir),
                new LocalAccountAuthProvider(new LocalAccountDatabaseService(_dir)), () => _now);
            AuthResult r1 = null, r2 = null, r3 = null;
            local.RegisterAsync("solo", "abcd1", "abcd1", r => r1 = r);
            Assert.IsTrue(r1.Ok, r1.Message);
            local.RememberAsync(r1.Account);
            local.LoginAsync("solo", "abcd1", r => r2 = r);
            Assert.IsTrue(r2.Ok);
            local.TryResumeAsync(r => r3 = r);
            Assert.IsTrue(r3.Ok, r3.Message);
        }

        [Test]
        public void SignOut_FlushesPendingSaves_Async_ThenLogsOut()
        {
            _http.SeedAccount("kael", "segredo123");
            var repo = LoginAndRepo();
            _http.Offline = true;
            repo.WriteCheckpointEnvelope("checkpoint_slot_1", "PENDENTE");
            _http.Offline = false;
            _http.DeferAsync = true;
            int blockingBefore = _http.BlockingCalls;
            _session.SignOut();
            Assert.IsFalse(_backend.IsOnline);
            Assert.IsNull(_http.ServerSaveContent("kael", "checkpoint_slot_1"), "nada enviado de forma bloqueante");
            _http.Pump();
            Assert.AreEqual("CHK1:PENDENTE", _http.ServerSaveContent("kael", "checkpoint_slot_1"));
            Assert.AreEqual(0, _http.SessionCount, "sessão encerrada no servidor depois do envio");
            Assert.AreEqual(blockingBefore, _http.BlockingCalls);
        }
    }

    public class LoginPanelAsyncAuthTests
    {
        private string _dir;
        private GameObject _host;
        private FakeVpsTransport _http;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "pd_vpsui_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            LocalAccountDatabaseService.ClearActiveSessionForTests();
            _http = new FakeVpsTransport { DeferAsync = true };
            _host = new GameObject("pd_login_async_test");
        }

        [TearDown]
        public void TearDown()
        {
            if (_host != null) UnityEngine.Object.DestroyImmediate(_host);
            LocalAccountDatabaseService.ClearActiveSessionForTests();
            try { if (Directory.Exists(_dir)) Directory.Delete(_dir, true); } catch { }
        }

        private (PlanetDiscover.Presentation.UI.UIThemeAndPanelManager, PlanetDiscover.Presentation.UI.LoginAndMainMenuPanel) Build()
        {
            var mgr = _host.AddComponent<PlanetDiscover.Presentation.UI.UIThemeAndPanelManager>();
            mgr.EnsureInitialized();
            var login = _host.AddComponent<PlanetDiscover.Presentation.UI.LoginAndMainMenuPanel>();
            login.Initialize(mgr, _dir);
            var db = new LocalAccountDatabaseService(_dir);
            var backend = new VpsAccountBackend(new LocalAccountAuthProvider(db), new LocalEncryptedAuthSessionStore(_dir),
                new VpsAccountApiClient("https://fake-vps", _http));
            login.UseAccountBackendForTests(backend, _dir);
            mgr.OpenExclusive(PlanetDiscover.Presentation.UI.ExclusivePanelId.Login);
            return (mgr, login);
        }

        [Test]
        public void Submit_ShowsConnectingSpinner_UntilResponse_ThenEntersMenu()
        {
            _http.SeedAccount("kael", "segredo123");
            var (mgr, login) = Build();
            AuthResult result = null;
            login.SubmitAuthAsync("kael", "segredo123", null, register: false, onFinished: r => result = r);

            Assert.IsNull(result, "UI não espera a VPS");
            Assert.IsTrue(login.IsAuthInFlight);
            Assert.IsTrue(login.IsConnectingVisible, "card mostra Conectando…");
            var spinner = UnityEngine.UIElements.UQueryExtensions.Q(mgr.Root, "login_connecting_spinner");
            Assert.IsNotNull(spinner, "spinner dentro do card de login");
            var status = UnityEngine.UIElements.UQueryExtensions.Q<UnityEngine.UIElements.Label>(mgr.Root, "login_connecting_status");
            StringAssert.StartsWith("Conectando", status.text);
            var switchBtn = UnityEngine.UIElements.UQueryExtensions.Q(mgr.Root, "login_switch_account_btn");
            Assert.AreEqual(UnityEngine.UIElements.DisplayStyle.None, switchBtn.style.display.value);
            Assert.AreEqual(PlanetDiscover.Presentation.UI.ExclusivePanelId.Login, mgr.ActivePanel);

            _http.Pump();
            Assert.IsTrue(result.Ok, result.Message);
            Assert.IsFalse(login.IsAuthInFlight);
            Assert.IsFalse(login.IsConnectingVisible);
            Assert.AreEqual(PlanetDiscover.Presentation.UI.ExclusivePanelId.MainMenu, mgr.ActivePanel);
        }

        [Test]
        public void Register_InvalidEmail_ShowsExactErrorInline_WithoutNetwork()
        {
            var (mgr, login) = Build();
            login.SetAuthMode(true);
            var userLabel = UnityEngine.UIElements.UQueryExtensions.Q<UnityEngine.UIElements.Label>(
                UnityEngine.UIElements.UQueryExtensions.Q(mgr.Root, "user_row"));
            Assert.AreEqual(PlanetDiscover.Presentation.UI.LoginAndMainMenuPanel.RegisterUsernameLabel, userLabel.text);
            var emailRow = UnityEngine.UIElements.UQueryExtensions.Q(mgr.Root, "email_row");
            Assert.AreEqual(UnityEngine.UIElements.DisplayStyle.Flex, emailRow.style.display.value);

            AuthResult result = null;
            login.SubmitAuthAsync("Filhote", "segredo123", "segredo123", register: true, onFinished: r => result = r, email: "cabelo2@gmail");
            Assert.IsNotNull(result, "erro na hora, sem esperar a rede");
            Assert.AreEqual(AccountInputRules.EmailInvalidMessage, result.Message);
            Assert.IsFalse(login.IsConnectingVisible);
            Assert.AreEqual(0, _http.Requests.Count);

            login.SubmitAuthAsync("Filhote", "segredo123", "segredo123", register: true, onFinished: r => result = r, email: "cabelo2@gmail.com");
            _http.Pump();
            Assert.IsTrue(result.Ok, result.Message);
            Assert.AreEqual(PlanetDiscover.Presentation.UI.ExclusivePanelId.MainMenu, mgr.ActivePanel);
        }

        [Test]
        public void LoginTab_LabelsEmailOrUsername_AndHidesEmailRow()
        {
            var (mgr, login) = Build();
            login.SetAuthMode(false);
            var userLabel = UnityEngine.UIElements.UQueryExtensions.Q<UnityEngine.UIElements.Label>(
                UnityEngine.UIElements.UQueryExtensions.Q(mgr.Root, "user_row"));
            Assert.AreEqual(PlanetDiscover.Presentation.UI.LoginAndMainMenuPanel.LoginIdentifierLabel, userLabel.text);
            Assert.AreEqual(UnityEngine.UIElements.DisplayStyle.None,
                UnityEngine.UIElements.UQueryExtensions.Q(mgr.Root, "email_row").style.display.value);
        }

        private void LoginAndPump(PlanetDiscover.Presentation.UI.LoginAndMainMenuPanel login, string user)
        {
            AuthResult result = null;
            login.SubmitAuthAsync(user, "segredo123", null, register: false, onFinished: r => result = r);
            _http.Pump();
            Assert.IsNotNull(result);
            Assert.IsTrue(result.Ok, result.Message);
        }

        [Test]
        public void EmailPrompt_AfterLogin_WithoutEmail_ReappearsUntilSaved()
        {
            _http.SeedAccount("cabelo", "segredo123");
            var (mgr, login) = Build();
            LoginAndPump(login, "cabelo");
            Assert.IsTrue(login.IsEmailPromptVisible, "conta sem e-mail: pede o e-mail");
            var msg = UnityEngine.UIElements.UQueryExtensions.Q<UnityEngine.UIElements.Label>(mgr.Root, "email_prompt_message");
            Assert.AreEqual(PlanetDiscover.Presentation.UI.LoginAndMainMenuPanel.EmailPromptMessage, msg.text);
            Assert.IsNotNull(UnityEngine.UIElements.UQueryExtensions.Q(mgr.Root, "email_prompt_save_btn"));
            Assert.IsNotNull(UnityEngine.UIElements.UQueryExtensions.Q(mgr.Root, "email_prompt_later_btn"));

            login.DismissEmailPrompt(); // DEPOIS
            Assert.IsFalse(login.IsEmailPromptVisible);
            LoginAndPump(login, "cabelo");
            Assert.IsTrue(login.IsEmailPromptVisible, "volta no próximo login até salvar");

            AuthResult saved = null;
            login.SubmitEmailPrompt("cabelo2@gmail", r => saved = r);
            Assert.AreEqual(AccountInputRules.EmailInvalidMessage, saved.Message, "erro exato na hora");
            Assert.AreEqual(0, _http.SetEmailCalls);
            Assert.IsTrue(login.IsEmailPromptVisible);

            login.SubmitEmailPrompt("cabelo2@gmail.com", r => saved = r);
            _http.Pump();
            Assert.IsTrue(saved.Ok, saved.Message);
            Assert.IsFalse(login.IsEmailPromptVisible);
            Assert.AreEqual("cabelo2@gmail.com", _http.ServerEmail("cabelo"));

            LoginAndPump(login, "cabelo");
            Assert.IsFalse(login.IsEmailPromptVisible, "não aparece mais depois de salvo");
        }

        [Test]
        public void EmailPrompt_NotShown_ForAccountWithEmail()
        {
            _http.SeedAccount("kael", "segredo123", "kael@teste.com");
            var (mgr, login) = Build();
            LoginAndPump(login, "kael");
            Assert.IsFalse(login.IsEmailPromptVisible);
        }

        [Test]
        public void Submit_WrongPassword_HidesSpinner_StaysOnLogin()
        {
            _http.SeedAccount("kael", "segredo123");
            var (mgr, login) = Build();
            AuthResult result = null;
            login.SubmitAuthAsync("kael", "errada99", null, register: false, onFinished: r => result = r);
            Assert.IsTrue(login.IsConnectingVisible);
            _http.Pump();
            Assert.IsFalse(result.Ok);
            Assert.IsFalse(login.IsConnectingVisible);
            Assert.AreEqual(PlanetDiscover.Presentation.UI.ExclusivePanelId.Login, mgr.ActivePanel);
        }
    }
}
