using System;
using System.IO;
using System.Text;
using PlanetDiscover.Core.Security;
using UnityEngine;

namespace PlanetDiscover.Backend
{
    /// <summary>
    /// Store local: envelope AES-256-CBC + HMAC-SHA256 (CryptoVault) em
    /// <c>&lt;baseDir&gt;/PlanetDiscoverDB/auto_login_session.enc</c>.
    /// </summary>
    public sealed class LocalEncryptedAuthSessionStore : IAuthSessionStore
    {
        public const string SessionFileName = "auto_login_session.enc";
        public const string VaultContext = "AUTO-LOGIN-SESSION-V1";

        private readonly string _filePath;

        public LocalEncryptedAuthSessionStore(string customBaseDirectory = null)
        {
            string baseDir = string.IsNullOrEmpty(customBaseDirectory)
                ? Application.persistentDataPath
                : customBaseDirectory;
            string root = Path.Combine(baseDir, LocalAccountDatabaseService.DbRootFolderName);
            _filePath = Path.Combine(root, SessionFileName);
        }

        public string SessionFilePath => _filePath;

        public void Save(AuthSessionCredential credential)
        {
            if (credential == null)
                throw new ArgumentNullException(nameof(credential));

            string json = JsonUtility.ToJson(credential);
            string envelope = CryptoVault.EncryptAndSignPayload(json, VaultContext);
            string dir = Path.GetDirectoryName(_filePath);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);
            File.WriteAllText(_filePath, envelope, Encoding.UTF8);
        }

        public bool TryLoad(out AuthSessionCredential credential)
        {
            credential = null;
            if (!File.Exists(_filePath))
                return false;

            string envelope;
            try
            {
                envelope = File.ReadAllText(_filePath, Encoding.UTF8);
            }
            catch
            {
                Clear();
                return false;
            }

            if (!CryptoVault.VerifyAndDecryptPayload(envelope, out string json, VaultContext) ||
                string.IsNullOrWhiteSpace(json))
            {
                Clear();
                return false;
            }

            try
            {
                var loaded = JsonUtility.FromJson<AuthSessionCredential>(json);
                if (loaded == null ||
                    string.IsNullOrEmpty(loaded.AccountId) ||
                    string.IsNullOrEmpty(loaded.Token))
                {
                    Clear();
                    return false;
                }

                credential = loaded;
                return true;
            }
            catch
            {
                Clear();
                return false;
            }
        }

        public void Clear()
        {
            try
            {
                if (File.Exists(_filePath))
                    File.Delete(_filePath);
            }
            catch
            {
                // Arquivo ausente ou travado: o próximo TryLoad trata como inexistente.
            }
        }
    }
}
