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
            public string username; public string password; public bool remember30d;
            public string currentPassword; public string newPassword; public int baseVersion = -1;
            public VpsSaveDataDto data; public bool all;
        }

        private sealed class Acc { public string Id; public string Username; public string Password; }
        private sealed class Sess { public string AccId; public bool Remember; }
        private sealed class Save { public string Content; public int Version; public string UpdatedAt; }

        public bool Offline;
        public readonly List<VpsHttpRequest> Requests = new List<VpsHttpRequest>();
        private readonly Dictionary<string, Acc> _accounts = new Dictionary<string, Acc>();
        private readonly Dictionary<string, Sess> _sessions = new Dictionary<string, Sess>();
        private readonly Dictionary<string, Save> _saves = new Dictionary<string, Save>();
        private int _seq;
        public DateTime Now = new DateTime(2026, 11, 29, 15, 0, 0, DateTimeKind.Utc);

        public int SessionCount => _sessions.Count;
        public bool IsTokenValid(string t) => t != null && _sessions.ContainsKey(t);
        public bool LastRefreshRemember;

        public void SeedAccount(string user, string pass) =>
            _accounts[user.ToLowerInvariant()] = new Acc { Id = "vps_" + (++_seq), Username = user, Password = pass };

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

        public VpsHttpResponse SendBlocking(VpsHttpRequest r, int timeoutSeconds) => Handle(r);
        public void SendAsync(VpsHttpRequest r, int timeoutSeconds, Action<VpsHttpResponse> onDone) => onDone?.Invoke(Handle(r));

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
            account = new VpsAccountDto { accountId = a.Id, username = a.Username, displayName = a.Username }
        };

        private VpsHttpResponse Handle(VpsHttpRequest r)
        {
            Requests.Add(r);
            if (Offline) return new VpsHttpResponse { Status = 0, Error = "offline" };
            string path = new Uri(r.Url).AbsolutePath;
            var b = string.IsNullOrEmpty(r.JsonBody) ? new Body() : JsonUtility.FromJson<Body>(r.JsonBody);

            if (path == "/api/account/register")
            {
                string norm = (b.username ?? "").Trim().ToLowerInvariant();
                if (_accounts.ContainsKey(norm)) return J(409, new VpsAuthResponseDto { ok = false, code = "username_taken", error = "já existe" });
                SeedAccount(b.username.Trim(), b.password);
                var a = _accounts[norm];
                return J(201, AuthOk(a, Issue(a.Id, b.remember30d), b.remember30d));
            }
            if (path == "/api/account/login")
            {
                string norm = (b.username ?? "").Trim().ToLowerInvariant();
                if (!_accounts.TryGetValue(norm, out var a) || a.Password != b.password)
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
            Assert.IsTrue(_session.Register("Kael", "segredo123", "segredo123", out var acc, out string msg), msg);
            Assert.IsTrue(_backend.IsOnline);
            StringAssert.StartsWith("vps_", acc.RemoteAccountId);
            Assert.AreEqual(acc.AccountId, LocalAccountDatabaseService.ActiveLoggedInAccount.AccountId);
            Assert.IsTrue(_db.VerifyLocalPassword("kael", "segredo123"), "espelho offline usa a mesma senha");
            Assert.IsFalse(_session.Register("KAEL", "outra1234", "outra1234", out _, out msg));
        }

        [Test]
        public void Register_RejectsShortPassword_AndMismatch()
        {
            Assert.IsFalse(_session.Register("vega", "12345", "12345", out _, out _));
            Assert.IsFalse(_session.Register("vega", "segredo123", "segredo124", out _, out string msg));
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
        public void Login_LocalOnlyAccount_MigratesToVps()
        {
            Assert.IsTrue(_db.RegisterAccount("antigo", "senhaantiga", "senhaantiga", out _, out _));
            Assert.IsTrue(_session.Login("antigo", "senhaantiga", out var acc, out string msg), msg);
            Assert.IsTrue(_backend.IsOnline);
            Assert.IsFalse(string.IsNullOrEmpty(acc.RemoteAccountId));
            Assert.IsTrue(_http.Requests.Any(r => r.Url.EndsWith("/api/account/register")));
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
    }
}
