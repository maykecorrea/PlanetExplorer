using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using PlanetDiscover.Core.Security;
using UnityEngine;

namespace PlanetDiscover.Backend
{
    [Serializable]
    public class LocalAccountRecord
    {
        public string AccountId;
        public string Username;
        public string NormalizedUsername;
        public string DisplayName;
        public string PasswordSaltHex;
        public string PasswordHashHex;
        public string UserSaveFolderName;
        public string CreatedAtIso;
        public string LastLoginIso;
        /// <summary>HMAC do token de sessão persistente. Nunca o token em claro, nunca a senha.</summary>
        public string PersistentLoginTokenHashHex;
        /// <summary>Id da conta no banco da VPS (vazio = conta só local, ainda não vinculada).</summary>
        public string RemoteAccountId;
        /// <summary>E-mail da conta na VPS (identidade estável; vazio em contas antigas/locais).</summary>
        public string Email;
    }

    [Serializable]
    public class LocalAccountsDatabaseFile
    {
        public int SchemaVersion = 1;
        public List<LocalAccountRecord> Accounts = new List<LocalAccountRecord>();
    }

    /// <summary>
    /// Banco de Dados Local de Contas Vinculadas ao Login & Senha (SEM exigência de Key por enquanto):
    /// - Armazena contas em `<baseDir>/PlanetDiscoverDB/accounts_db.json` com senha hasheada em PBKDF2-SHA256 com salt único.
    /// - Isola 100% dos saves, checkpoints, inventário, heróis, cristais e progresso dentro da pasta dedicada da conta:
    ///   `<baseDir>/PlanetDiscoverDB/users/<login>/save_slot_1..4.json` + `boss_autocheckpoint.json`.
    /// - Compartilha o usuário autenticado entre cenas (`PlanetDiscover` → `Scene_KharDun_CenarioA/B/C` → `Scene_MotherShip_Base`).
    /// </summary>
    public sealed class LocalAccountDatabaseService
    {
        public const string DbRootFolderName = "PlanetDiscoverDB";
        public const string AccountsDbFileName = "accounts_db.json";
        public const string UsersSubfolderName = "users";

        private readonly string _dbRootDir;
        private readonly string _accountsFilePath;
        private readonly string _usersRootDir;
        private LocalAccountsDatabaseFile _cache;

        public static LocalAccountRecord ActiveLoggedInAccount { get; private set; }
        public static string ActiveUserSaveDirectory { get; private set; }

        public string DatabaseRootDirectory => _dbRootDir;

        public LocalAccountDatabaseService(string customBaseDirectory = null)
        {
            string baseDir = string.IsNullOrEmpty(customBaseDirectory)
                ? Application.persistentDataPath
                : customBaseDirectory;
            _dbRootDir = Path.Combine(baseDir, DbRootFolderName);
            _accountsFilePath = Path.Combine(_dbRootDir, AccountsDbFileName);
            _usersRootDir = Path.Combine(_dbRootDir, UsersSubfolderName);
        }

        public static void LogoutActiveSession()
        {
            ActiveLoggedInAccount = null;
            ActiveUserSaveDirectory = null;
        }

        public static void ClearActiveSessionForTests()
        {
            LogoutActiveSession();
        }

        public static string NormalizeUsername(string raw)
        {
            return string.IsNullOrWhiteSpace(raw) ? string.Empty : raw.Trim().ToLowerInvariant();
        }

        public static string BuildSafeFolderSlug(string normalizedUsername)
        {
            if (string.IsNullOrEmpty(normalizedUsername))
                return "guest";

            var sb = new StringBuilder(normalizedUsername.Length);
            for (int i = 0; i < normalizedUsername.Length; i++)
            {
                char c = normalizedUsername[i];
                if ((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '_' || c == '-')
                    sb.Append(c);
                else
                    sb.Append('_');
            }
            string slug = sb.ToString().Trim('_');
            return string.IsNullOrEmpty(slug) ? "player" : slug;
        }

        public string GetUserSaveDirectory(LocalAccountRecord account)
        {
            if (account == null) return _usersRootDir;
            string folder = string.IsNullOrEmpty(account.UserSaveFolderName)
                ? BuildSafeFolderSlug(account.NormalizedUsername)
                : account.UserSaveFolderName;
            return Path.Combine(_usersRootDir, folder);
        }

        public bool AccountExists(string username)
        {
            string norm = NormalizeUsername(username);
            if (string.IsNullOrEmpty(norm)) return false;
            var db = LoadDb();
            for (int i = 0; i < db.Accounts.Count; i++)
            {
                if (string.Equals(db.Accounts[i].NormalizedUsername, norm, StringComparison.Ordinal))
                    return true;
            }
            return false;
        }

        public const string PasswordMismatchMessage = "As senhas não conferem. Verifique a confirmação de senha.";

        public bool RegisterAccount(
            string username,
            string password,
            string confirmPassword,
            out LocalAccountRecord createdAccount,
            out string statusMessage)
        {
            createdAccount = null;
            string cleanUser = (username ?? string.Empty).Trim();
            string norm = NormalizeUsername(cleanUser);

            if (cleanUser.Length < 3 || cleanUser.Length > 24)
            {
                statusMessage = "Login inválido: use entre 3 e 24 caracteres.";
                return false;
            }
            if (string.IsNullOrEmpty(password) || password.Length < 4)
            {
                statusMessage = "Senha muito curta: digite pelo menos 4 caracteres.";
                return false;
            }
            if (confirmPassword != null && !string.Equals(password, confirmPassword, StringComparison.Ordinal))
            {
                statusMessage = PasswordMismatchMessage;
                return false;
            }

            var db = LoadDb();
            for (int i = 0; i < db.Accounts.Count; i++)
            {
                if (string.Equals(db.Accounts[i].NormalizedUsername, norm, StringComparison.Ordinal))
                {
                    statusMessage = $"O login '{cleanUser}' já existe no banco! Use a aba ENTRAR.";
                    return false;
                }
            }

            string saltHex = GenerateSaltHex();
            string hashHex = ComputePasswordHashHex(password, saltHex);
            string slug = BuildSafeFolderSlug(norm);
            string accountId = "acc_" + ComputeShortSha256Hex(norm).Substring(0, 12);
            string nowIso = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ");

            createdAccount = new LocalAccountRecord
            {
                AccountId = accountId,
                Username = cleanUser,
                NormalizedUsername = norm,
                DisplayName = cleanUser,
                PasswordSaltHex = saltHex,
                PasswordHashHex = hashHex,
                UserSaveFolderName = slug,
                CreatedAtIso = nowIso,
                LastLoginIso = nowIso
            };

            db.Accounts.Add(createdAccount);
            SaveDb(db);

            string userDir = GetUserSaveDirectory(createdAccount);
            Directory.CreateDirectory(userDir);
            SetActiveLoggedInAccount(createdAccount, userDir);

            statusMessage = $"Conta '{cleanUser}' criada com sucesso! BD exclusivo vinculado ao seu login.";
            return true;
        }

        public bool LoginAccount(
            string username,
            string password,
            out LocalAccountRecord loggedAccount,
            out string statusMessage)
        {
            loggedAccount = null;
            string cleanUser = (username ?? string.Empty).Trim();
            string norm = NormalizeUsername(cleanUser);

            if (string.IsNullOrEmpty(norm) || string.IsNullOrEmpty(password))
            {
                statusMessage = "Informe seu Login e Senha para entrar.";
                return false;
            }

            var db = LoadDb();
            LocalAccountRecord found = null;
            for (int i = 0; i < db.Accounts.Count; i++)
            {
                if (string.Equals(db.Accounts[i].NormalizedUsername, norm, StringComparison.Ordinal))
                {
                    found = db.Accounts[i];
                    break;
                }
            }

            if (found == null)
            {
                statusMessage = $"Conta '{cleanUser}' não encontrada. Clique em CRIAR CONTA para se cadastrar.";
                return false;
            }

            string attemptHash = ComputePasswordHashHex(password, found.PasswordSaltHex);
            if (!ConstantTimeEquals(attemptHash, found.PasswordHashHex))
            {
                statusMessage = "Senha incorreta. Tente novamente.";
                return false;
            }

            found.LastLoginIso = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ");
            SaveDb(db);

            string userDir = GetUserSaveDirectory(found);
            Directory.CreateDirectory(userDir);
            SetActiveLoggedInAccount(found, userDir);

            loggedAccount = found;
            statusMessage = $"Bem-vindo de volta, {found.Username}! Banco de dados carregado.";
            return true;
        }

        public LocalJsonSaveRepository CreateSaveRepositoryForAccount(LocalAccountRecord account)
        {
            string dir = GetUserSaveDirectory(account);
            Directory.CreateDirectory(dir);
            return new LocalJsonSaveRepository(dir);
        }

        private static void SetActiveLoggedInAccount(LocalAccountRecord account, string userDir)
        {
            ActiveLoggedInAccount = account;
            ActiveUserSaveDirectory = userDir;
        }

        private LocalAccountsDatabaseFile LoadDb()
        {
            if (_cache != null) return _cache;
            if (File.Exists(_accountsFilePath))
            {
                try
                {
                    string json = File.ReadAllText(_accountsFilePath, Encoding.UTF8);
                    var loaded = JsonUtility.FromJson<LocalAccountsDatabaseFile>(json);
                    if (loaded != null)
                    {
                        if (loaded.Accounts == null) loaded.Accounts = new List<LocalAccountRecord>();
                        _cache = loaded;
                        return _cache;
                    }
                }
                catch
                {
                    // Se o arquivo estiver corrompido, inicia estrutura limpa
                }
            }
            _cache = new LocalAccountsDatabaseFile();
            return _cache;
        }

        private void SaveDb(LocalAccountsDatabaseFile db)
        {
            Directory.CreateDirectory(_dbRootDir);
            Directory.CreateDirectory(_usersRootDir);
            string json = JsonUtility.ToJson(db, true);
            File.WriteAllText(_accountsFilePath, json, Encoding.UTF8);
            _cache = db;
        }

        public LocalAccountRecord FindAccountById(string accountId)
        {
            if (string.IsNullOrEmpty(accountId)) return null;
            var db = LoadDb();
            for (int i = 0; i < db.Accounts.Count; i++)
            {
                if (string.Equals(db.Accounts[i].AccountId, accountId, StringComparison.Ordinal))
                    return db.Accounts[i];
            }
            return null;
        }

        // =====================================================================
        // ESPELHO LOCAL DA CONTA DA VPS (cache offline + pasta de saves)
        // =====================================================================

        public LocalAccountRecord FindAccountByUsername(string username)
        {
            string norm = NormalizeUsername(username);
            if (string.IsNullOrEmpty(norm)) return null;
            var db = LoadDb();
            for (int i = 0; i < db.Accounts.Count; i++)
            {
                if (string.Equals(db.Accounts[i].NormalizedUsername, norm, StringComparison.Ordinal))
                    return db.Accounts[i];
            }
            return null;
        }

        /// <summary>Confere a senha contra o hash local, sem logar a conta.</summary>
        public bool VerifyLocalPassword(string username, string password)
        {
            var found = FindAccountByUsername(username);
            if (found == null || string.IsNullOrEmpty(password)) return false;
            return ConstantTimeEquals(ComputePasswordHashHex(password, found.PasswordSaltHex), found.PasswordHashHex);
        }

        /// <summary>
        /// Depois de um login/cadastro aceito pela VPS: cria ou atualiza o espelho local
        /// (mesmo AccountId determinístico pelo login, hash PBKDF2 da senha para jogar offline)
        /// e ativa a conta. A senha em claro nunca é gravada.
        /// </summary>
        /// <summary>Conta espelhada da VPS com este e-mail (sem diferenciar maiúsculas), ou null.</summary>
        public LocalAccountRecord FindAccountByEmail(string email)
        {
            string norm = AccountInputRules.NormalizeEmail(email);
            if (string.IsNullOrEmpty(norm)) return null;
            var db = LoadDb();
            for (int i = 0; i < db.Accounts.Count; i++)
            {
                if (string.Equals(AccountInputRules.NormalizeEmail(db.Accounts[i].Email), norm, StringComparison.Ordinal))
                    return db.Accounts[i];
            }
            return null;
        }

        public LocalAccountRecord UpsertRemoteMirrorAccount(string username, string password, string remoteAccountId, string displayName = null, string email = null)
        {
            string cleanUser = (username ?? string.Empty).Trim();
            string norm = NormalizeUsername(cleanUser);
            if (string.IsNullOrEmpty(norm))
                throw new ArgumentException("Login vazio.", nameof(username));

            var db = LoadDb();
            LocalAccountRecord found = null;
            for (int i = 0; i < db.Accounts.Count; i++)
            {
                if (string.Equals(db.Accounts[i].NormalizedUsername, norm, StringComparison.Ordinal))
                {
                    found = db.Accounts[i];
                    break;
                }
            }

            string nowIso = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ");
            if (found == null)
            {
                found = new LocalAccountRecord
                {
                    AccountId = "acc_" + ComputeShortSha256Hex(norm).Substring(0, 12),
                    Username = cleanUser,
                    NormalizedUsername = norm,
                    DisplayName = string.IsNullOrWhiteSpace(displayName) ? cleanUser : displayName.Trim(),
                    UserSaveFolderName = BuildSafeFolderSlug(norm),
                    CreatedAtIso = nowIso
                };
                db.Accounts.Add(found);
            }

            if (!string.IsNullOrEmpty(password) &&
                !ConstantTimeEquals(ComputePasswordHashHex(password, found.PasswordSaltHex), found.PasswordHashHex))
            {
                string saltHex = GenerateSaltHex();
                found.PasswordSaltHex = saltHex;
                found.PasswordHashHex = ComputePasswordHashHex(password, saltHex);
            }
            if (!string.IsNullOrEmpty(remoteAccountId))
                found.RemoteAccountId = remoteAccountId;
            if (!string.IsNullOrWhiteSpace(email))
                found.Email = AccountInputRules.NormalizeEmail(email);
            found.LastLoginIso = nowIso;
            SaveDb(db);

            string userDir = GetUserSaveDirectory(found);
            Directory.CreateDirectory(userDir);
            SetActiveLoggedInAccount(found, userDir);
            return found;
        }

        /// <summary>Ativa uma conta já validada (ex.: sessão de 30 dias aceita pela VPS).</summary>
        public void ActivateAccount(LocalAccountRecord account)
        {
            if (account == null) throw new ArgumentNullException(nameof(account));
            var found = FindAccountById(account.AccountId) ?? account;
            found.LastLoginIso = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ");
            SaveDb(LoadDb());
            string userDir = GetUserSaveDirectory(found);
            Directory.CreateDirectory(userDir);
            SetActiveLoggedInAccount(found, userDir);
        }

        public const string PersistentTokenHashContext = "AUTO-LOGIN-TOKEN-HASH";

        /// <summary>
        /// Emite um token aleatório de 32 bytes, guarda só o HMAC na conta e devolve
        /// a credencial (token em claro só neste retorno, nunca no JSON de contas).
        /// </summary>
        public AuthSessionCredential IssuePersistentLoginToken(LocalAccountRecord account, TimeSpan lifetime, DateTime nowUtc)
        {
            if (account == null)
                throw new ArgumentNullException(nameof(account));
            if (lifetime <= TimeSpan.Zero)
                throw new ArgumentOutOfRangeException(nameof(lifetime));

            var bytes = new byte[32];
            using (var rng = RandomNumberGenerator.Create())
                rng.GetBytes(bytes);
            string tokenHex = BytesToHex(bytes);
            string hashHex = CryptoVault.ComputeHmacSha256Hex(tokenHex, PersistentTokenHashContext);

            var db = LoadDb();
            LocalAccountRecord stored = null;
            for (int i = 0; i < db.Accounts.Count; i++)
            {
                if (string.Equals(db.Accounts[i].AccountId, account.AccountId, StringComparison.Ordinal))
                {
                    stored = db.Accounts[i];
                    break;
                }
            }
            if (stored == null)
                throw new InvalidOperationException("Conta não encontrada no banco local para emitir sessão persistente.");

            stored.PersistentLoginTokenHashHex = hashHex;
            account.PersistentLoginTokenHashHex = hashHex;
            SaveDb(db);

            DateTime expires = (nowUtc.Kind == DateTimeKind.Utc ? nowUtc : nowUtc.ToUniversalTime()).Add(lifetime);
            return new AuthSessionCredential
            {
                AccountId = stored.AccountId,
                DisplayName = string.IsNullOrEmpty(stored.DisplayName) ? stored.Username : stored.DisplayName,
                Token = tokenHex,
                ExpiresAtIso = expires.ToString("yyyy-MM-ddTHH:mm:ssZ")
            };
        }

        public bool TryLoginWithPersistentToken(
            AuthSessionCredential credential,
            out LocalAccountRecord loggedAccount,
            out string statusMessage)
        {
            loggedAccount = null;
            if (credential == null || string.IsNullOrEmpty(credential.AccountId) || string.IsNullOrEmpty(credential.Token))
            {
                statusMessage = "Sessão inválida.";
                return false;
            }

            var found = FindAccountById(credential.AccountId);
            if (found == null)
            {
                statusMessage = "Conta da sessão não encontrada.";
                return false;
            }
            if (string.IsNullOrEmpty(found.PersistentLoginTokenHashHex))
            {
                statusMessage = "Sessão revogada.";
                return false;
            }

            string attemptHash = CryptoVault.ComputeHmacSha256Hex(credential.Token, PersistentTokenHashContext);
            if (!ConstantTimeEquals(attemptHash, found.PersistentLoginTokenHashHex))
            {
                statusMessage = "Sessão inválida.";
                return false;
            }

            found.LastLoginIso = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ");
            SaveDb(LoadDb());

            string userDir = GetUserSaveDirectory(found);
            Directory.CreateDirectory(userDir);
            SetActiveLoggedInAccount(found, userDir);

            loggedAccount = found;
            statusMessage = $"Bem-vindo de volta, {found.Username}! Banco de dados carregado.";
            return true;
        }

        public void ClearPersistentLoginToken(string accountId)
        {
            var found = FindAccountById(accountId);
            if (found == null) return;
            found.PersistentLoginTokenHashHex = null;
            SaveDb(LoadDb());
        }

        public bool ChangePassword(
            string username,
            string currentPassword,
            string newPassword,
            string confirmNewPassword,
            out LocalAccountRecord account,
            out string statusMessage)
        {
            account = null;
            string cleanUser = (username ?? string.Empty).Trim();
            string norm = NormalizeUsername(cleanUser);
            if (string.IsNullOrEmpty(norm) || string.IsNullOrEmpty(currentPassword))
            {
                statusMessage = "Informe seu Login e a senha atual.";
                return false;
            }
            if (string.IsNullOrEmpty(newPassword) || newPassword.Length < 4)
            {
                statusMessage = "Senha muito curta: digite pelo menos 4 caracteres.";
                return false;
            }
            if (confirmNewPassword != null && !string.Equals(newPassword, confirmNewPassword, StringComparison.Ordinal))
            {
                statusMessage = PasswordMismatchMessage;
                return false;
            }

            var db = LoadDb();
            LocalAccountRecord found = null;
            for (int i = 0; i < db.Accounts.Count; i++)
            {
                if (string.Equals(db.Accounts[i].NormalizedUsername, norm, StringComparison.Ordinal))
                {
                    found = db.Accounts[i];
                    break;
                }
            }
            if (found == null)
            {
                statusMessage = $"Conta '{cleanUser}' não encontrada.";
                return false;
            }

            string attemptHash = ComputePasswordHashHex(currentPassword, found.PasswordSaltHex);
            if (!ConstantTimeEquals(attemptHash, found.PasswordHashHex))
            {
                statusMessage = "Senha atual incorreta.";
                return false;
            }

            string saltHex = GenerateSaltHex();
            found.PasswordSaltHex = saltHex;
            found.PasswordHashHex = ComputePasswordHashHex(newPassword, saltHex);
            found.PersistentLoginTokenHashHex = null;
            SaveDb(db);

            account = found;
            statusMessage = "Senha alterada. A sessão automática foi encerrada.";
            return true;
        }

        public LocalAccountRecord FindAccountByEmailOrUsername(string identifier)
        {
            string clean = (identifier ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(clean)) return null;
            var byEmail = FindAccountByEmail(clean);
            if (byEmail != null) return byEmail;
            string norm = NormalizeUsername(clean);
            var db = LoadDb();
            for (int i = 0; i < db.Accounts.Count; i++)
            {
                if (string.Equals(db.Accounts[i].NormalizedUsername, norm, StringComparison.Ordinal))
                    return db.Accounts[i];
            }
            return null;
        }

        public bool ForceResetLocalPassword(string emailOrUsername, string newPassword, out string statusMessage)
        {
            if (string.IsNullOrEmpty(newPassword) || newPassword.Length < 4)
            {
                statusMessage = "Senha muito curta: digite pelo menos 4 caracteres.";
                return false;
            }
            var db = LoadDb();
            var found = FindAccountByEmailOrUsername(emailOrUsername);
            if (found == null)
            {
                statusMessage = "Conta local não encontrada para atualizar a senha.";
                return false;
            }
            string saltHex = GenerateSaltHex();
            found.PasswordSaltHex = saltHex;
            found.PasswordHashHex = ComputePasswordHashHex(newPassword, saltHex);
            found.PersistentLoginTokenHashHex = null;
            SaveDb(db);
            statusMessage = "Senha redefinida com sucesso! Você já pode entrar com sua nova senha.";
            return true;
        }

        private static string GenerateSaltHex()
        {
            var bytes = new byte[16];
            using (var rng = RandomNumberGenerator.Create())
                rng.GetBytes(bytes);
            return BytesToHex(bytes);
        }

        private static string ComputePasswordHashHex(string password, string saltHex)
        {
            byte[] saltBytes = Encoding.UTF8.GetBytes((saltHex ?? string.Empty) + "|PLANET_DISCOVER_AUTH_V1");
            using (var pbkdf2 = new Rfc2898DeriveBytes(password ?? string.Empty, saltBytes, 10000, HashAlgorithmName.SHA256))
            {
                return BytesToHex(pbkdf2.GetBytes(32));
            }
        }

        private static string ComputeShortSha256Hex(string input)
        {
            using (var sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(input ?? string.Empty));
                return BytesToHex(hash);
            }
        }

        private static string BytesToHex(byte[] bytes)
        {
            var sb = new StringBuilder(bytes.Length * 2);
            for (int i = 0; i < bytes.Length; i++)
                sb.Append(bytes[i].ToString("x2"));
            return sb.ToString();
        }

        private static bool ConstantTimeEquals(string a, string b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            int diff = 0;
            for (int i = 0; i < a.Length; i++)
                diff |= a[i] ^ b[i];
            return diff == 0;
        }
    }
}
