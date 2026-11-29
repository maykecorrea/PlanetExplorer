using System;
using System.IO;
using System.Text;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Security;

namespace PlanetDiscover.Tests.EditMode
{
    public class PersistentAuthSessionTests
    {
        private string _dir;
        private DateTime _now;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "pd_autologin_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            _now = new DateTime(2026, 11, 29, 15, 0, 0, DateTimeKind.Utc);
            LocalAccountDatabaseService.ClearActiveSessionForTests();
        }

        [TearDown]
        public void TearDown()
        {
            LocalAccountDatabaseService.ClearActiveSessionForTests();
            try { if (Directory.Exists(_dir)) Directory.Delete(_dir, true); } catch { }
        }

        private PersistentAuthSession CreateSession()
        {
            var db = new LocalAccountDatabaseService(_dir);
            return new PersistentAuthSession(
                new LocalEncryptedAuthSessionStore(_dir),
                new LocalAccountAuthProvider(db),
                () => _now);
        }

        private static LocalAccountRecord Register(
            PersistentAuthSession session,
            string user = "kael",
            string password = "senha-forte")
        {
            Assert.IsTrue(session.Auth.Register(user, password, password, out var account, out string msg), msg);
            Assert.IsNotNull(account);
            return account;
        }

        private string SessionFilePath =>
            Path.Combine(_dir, LocalAccountDatabaseService.DbRootFolderName, LocalEncryptedAuthSessionStore.SessionFileName);

        private string AccountsFilePath =>
            Path.Combine(_dir, LocalAccountDatabaseService.DbRootFolderName, LocalAccountDatabaseService.AccountsDbFileName);

        [Test]
        public void Interfaces_AreImplementedByLocalTypes()
        {
            var db = new LocalAccountDatabaseService(_dir);
            IAuthSessionStore store = new LocalEncryptedAuthSessionStore(_dir);
            IAccountAuthProvider auth = new LocalAccountAuthProvider(db);
            Assert.IsNotNull(store);
            Assert.IsNotNull(auth);
        }

        [Test]
        public void Create_StoresEncryptedToken_NeverWritesPassword()
        {
            const string password = "senha-secreta-xyz";
            var session = CreateSession();
            var account = Register(session, "filhote", password);

            session.Remember(account);

            Assert.IsTrue(File.Exists(SessionFilePath), "arquivo da sessão deveria existir");
            string envelope = File.ReadAllText(SessionFilePath, Encoding.UTF8);
            Assert.IsFalse(envelope.TrimStart().StartsWith("{", StringComparison.Ordinal), "sessão não pode ir em JSON claro");
            StringAssert.DoesNotContain(password, envelope);

            string accountsJson = File.ReadAllText(AccountsFilePath, Encoding.UTF8);
            StringAssert.DoesNotContain(password, accountsJson);

            Assert.IsTrue(session.Store.TryLoad(out var cred));
            Assert.AreEqual(account.AccountId, cred.AccountId);
            Assert.AreEqual(64, cred.Token.Length);
            Assert.IsFalse(accountsJson.Contains(cred.Token), "o token em claro não pode ir no banco de contas");
            StringAssert.DoesNotContain(cred.Token, envelope);

            var stored = session.Auth.FindAccountById(account.AccountId);
            Assert.IsFalse(string.IsNullOrEmpty(stored.PersistentLoginTokenHashHex));
            Assert.AreNotEqual(cred.Token, stored.PersistentLoginTokenHashHex);
            Assert.AreEqual(
                CryptoVault.ComputeHmacSha256Hex(cred.Token, LocalAccountDatabaseService.PersistentTokenHashContext),
                stored.PersistentLoginTokenHashHex);

            Assert.IsTrue(cred.TryGetExpiresAtUtc(out DateTime expires));
            Assert.AreEqual(_now.AddDays(PersistentAuthSession.DurationDays), expires);
        }

        [Test]
        public void Validate_ResumesSameAccount()
        {
            var session = CreateSession();
            var account = Register(session);
            session.Remember(account);
            LocalAccountDatabaseService.ClearActiveSessionForTests();

            Assert.IsTrue(session.TryResume(out var resumed, out string msg), msg);
            Assert.AreEqual(account.AccountId, resumed.AccountId);
            Assert.AreEqual(account.Username, resumed.Username);
            Assert.AreEqual(account.AccountId, LocalAccountDatabaseService.ActiveLoggedInAccount.AccountId);
        }

        [Test]
        public void Expiry_After30Days_ClearsAndFails()
        {
            var session = CreateSession();
            var account = Register(session);
            session.Remember(account);
            Assert.IsTrue(File.Exists(SessionFilePath));

            _now = _now.AddDays(PersistentAuthSession.DurationDays).AddSeconds(1);
            LocalAccountDatabaseService.ClearActiveSessionForTests();

            Assert.IsFalse(session.TryResume(out var resumed, out string msg));
            Assert.IsNull(resumed);
            StringAssert.Contains("expirada", msg);
            Assert.IsFalse(File.Exists(SessionFilePath));
            Assert.IsTrue(string.IsNullOrEmpty(session.Auth.FindAccountById(account.AccountId).PersistentLoginTokenHashHex));
            Assert.IsNull(LocalAccountDatabaseService.ActiveLoggedInAccount);
        }

        [Test]
        public void Tamper_ClearsAndFails()
        {
            var session = CreateSession();
            var account = Register(session);
            session.Remember(account);

            string envelope = File.ReadAllText(SessionFilePath, Encoding.UTF8);
            Assert.Greater(envelope.Length, 8);
            int mid = envelope.Length / 2;
            char flip = envelope[mid] == 'A' ? 'B' : 'A';
            string tampered = envelope.Substring(0, mid) + flip + envelope.Substring(mid + 1);
            File.WriteAllText(SessionFilePath, tampered, Encoding.UTF8);

            LocalAccountDatabaseService.ClearActiveSessionForTests();
            Assert.IsFalse(session.TryResume(out var resumed, out _));
            Assert.IsNull(resumed);
            Assert.IsFalse(File.Exists(SessionFilePath), "envelope adulterado deve ser apagado");
            Assert.IsNull(LocalAccountDatabaseService.ActiveLoggedInAccount);
        }

        [Test]
        public void Logout_ClearsTokenAndHash()
        {
            var session = CreateSession();
            var account = Register(session);
            session.Remember(account);
            Assert.IsTrue(File.Exists(SessionFilePath));

            session.Forget(account.AccountId);

            Assert.IsFalse(File.Exists(SessionFilePath));
            Assert.IsTrue(string.IsNullOrEmpty(session.Auth.FindAccountById(account.AccountId).PersistentLoginTokenHashHex));

            LocalAccountDatabaseService.ClearActiveSessionForTests();
            Assert.IsFalse(session.TryResume(out var resumed, out _));
            Assert.IsNull(resumed);
        }

        [Test]
        public void ChangePassword_InvalidatesSession()
        {
            const string oldPass = "senha-antiga";
            const string newPass = "senha-nova-ok";
            var session = CreateSession();
            var account = Register(session, "valerius", oldPass);
            session.Remember(account);

            Assert.IsTrue(session.ChangePassword("valerius", oldPass, newPass, newPass, out var updated, out string msg), msg);
            Assert.IsNotNull(updated);
            Assert.IsFalse(File.Exists(SessionFilePath));
            Assert.IsTrue(string.IsNullOrEmpty(session.Auth.FindAccountById(account.AccountId).PersistentLoginTokenHashHex));

            LocalAccountDatabaseService.ClearActiveSessionForTests();
            Assert.IsFalse(session.TryResume(out _, out _));
            Assert.IsFalse(session.Auth.Login("valerius", oldPass, out _, out _));
            Assert.IsTrue(session.Auth.Login("valerius", newPass, out var logged, out string loginMsg), loginMsg);
            Assert.AreEqual(account.AccountId, logged.AccountId);
        }
    }
}
