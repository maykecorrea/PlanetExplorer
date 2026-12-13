using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using PlanetDiscover.Core.Cosmos;

namespace PlanetDiscover.Core.Security
{
    /// <summary>
    /// Proteção de Memória RAM contra Cheat Engine / Memory Scanners:
    /// Armazena inteiros críticos (Pó de Cristal, Moedas, Nível, HP, MP, TP) mascarados com XOR dinâmico
    /// + Hash de integridade sombreado. Qualquer alteração direta na memória RAM dispara detecção de fraude.
    /// </summary>
    [Serializable]
    public struct ObscuredInt
    {
        private int _cryptoKey;
        private int _obscuredValue;
        private int _shadowChecksum;

        public static event Action<int, int> OnMemoryTamperDetected;

        public ObscuredInt(int initialValue)
        {
            _cryptoKey = GenerateRuntimeKey();
            _obscuredValue = initialValue ^ _cryptoKey;
            _shadowChecksum = ComputeChecksum(initialValue, _cryptoKey);
        }

        public int Value
        {
            get
            {
                if (_cryptoKey == 0)
                {
                    _cryptoKey = GenerateRuntimeKey();
                    _obscuredValue = 0 ^ _cryptoKey;
                    _shadowChecksum = ComputeChecksum(0, _cryptoKey);
                }

                int decoded = _obscuredValue ^ _cryptoKey;
                int expectedChecksum = ComputeChecksum(decoded, _cryptoKey);
                if (expectedChecksum != _shadowChecksum)
                {
                    OnMemoryTamperDetected?.Invoke(decoded, _shadowChecksum);
                    throw new SecurityException("Fraude de memória RAM detectada (Cheat Engine / Memory Tampering bloqueado).");
                }
                return decoded;
            }
            set
            {
                _cryptoKey = GenerateRuntimeKey();
                _obscuredValue = value ^ _cryptoKey;
                _shadowChecksum = ComputeChecksum(value, _cryptoKey);
            }
        }

        public void RandomizeCryptoKey()
        {
            int current = Value;
            _cryptoKey = GenerateRuntimeKey();
            _obscuredValue = current ^ _cryptoKey;
            _shadowChecksum = ComputeChecksum(current, _cryptoKey);
        }

        private static int GenerateRuntimeKey()
        {
            byte[] buf = new byte[4];
            using (var rng = RandomNumberGenerator.Create())
            {
                rng.GetBytes(buf);
            }
            int k = BitConverter.ToInt32(buf, 0);
            return k == 0 ? 0x5A3C9E71 : k;
        }

        private static int ComputeChecksum(int plain, int key)
        {
            unchecked
            {
                int h = (int)2166136261;
                h = (h ^ plain) * 16777619;
                h = (h ^ key) * 16777619;
                h ^= 0x3F8B41D7;
                return h;
            }
        }

        public static implicit operator int(ObscuredInt o) => o.Value;
        public static implicit operator ObscuredInt(int v) => new ObscuredInt(v);
    }

    public sealed class SecurityException : Exception
    {
        public SecurityException(string message) : base(message) { }
    }

    /// <summary>
    /// Cofre Criptográfico Oficial (AES-256-CBC + HMAC-SHA256 + PBKDF2-SHA256):
    /// Garante que senhas, Keys de Ativação, pacotes de rede e snapshots de Checkpoint sejam 100% criptografados
    /// e assinados digitalmente contra adulteração.
    /// </summary>
    public static class CryptoVault
    {
        private const string MasterDomainPepper = "ANU-COSMIC-SOVEREIGN-VAULT-2026-FFXI-119-KEY";
        private const int Pbkdf2Iterations = 15000;

        public static string HashPasswordWithSalt(string plainPassword, out string saltHex)
        {
            if (string.IsNullOrEmpty(plainPassword))
                throw new ArgumentException("Senha não pode ser vazia.");

            byte[] salt = new byte[16];
            using (var rng = RandomNumberGenerator.Create())
            {
                rng.GetBytes(salt);
            }
            saltHex = BytesToHex(salt);
            return ComputePbkdf2Hex(plainPassword, salt);
        }

        public static bool VerifyPasswordConstantTime(string plainPassword, string saltHex, string expectedHashHex)
        {
            if (string.IsNullOrEmpty(plainPassword) || string.IsNullOrEmpty(saltHex) || string.IsNullOrEmpty(expectedHashHex))
                return false;

            byte[] salt = HexToBytes(saltHex);
            string computedHex = ComputePbkdf2Hex(plainPassword, salt);
            return ConstantTimeEquals(computedHex, expectedHashHex);
        }

        public static string EncryptAndSignPayload(string plainText, string contextSecret = "")
        {
            if (plainText == null) plainText = string.Empty;

            byte[] aesKey = DeriveKey256(MasterDomainPepper + "|AES|" + contextSecret);
            byte[] hmacKey = DeriveKey256(MasterDomainPepper + "|HMAC|" + contextSecret);

            byte[] iv = new byte[16];
            using (var rng = RandomNumberGenerator.Create())
            {
                rng.GetBytes(iv);
            }

            byte[] cipherBytes;
            using (var aes = Aes.Create())
            {
                aes.KeySize = 256;
                aes.BlockSize = 128;
                aes.Mode = CipherMode.CBC;
                aes.Padding = PaddingMode.PKCS7;
                aes.Key = aesKey;
                aes.IV = iv;

                using (var encryptor = aes.CreateEncryptor())
                {
                    byte[] plainBytes = Encoding.UTF8.GetBytes(plainText);
                    cipherBytes = encryptor.TransformFinalBlock(plainBytes, 0, plainBytes.Length);
                }
            }

            string ivB64 = Convert.ToBase64String(iv);
            string cipherB64 = Convert.ToBase64String(cipherBytes);
            string dataToSign = ivB64 + "." + cipherB64;

            string sigHex;
            using (var hmac = new HMACSHA256(hmacKey))
            {
                byte[] sig = hmac.ComputeHash(Encoding.UTF8.GetBytes(dataToSign));
                sigHex = BytesToHex(sig);
            }

            return dataToSign + "." + sigHex;
        }

        public static bool VerifyAndDecryptPayload(string encryptedEnvelope, out string plainText, string contextSecret = "")
        {
            plainText = null;
            if (string.IsNullOrWhiteSpace(encryptedEnvelope)) return false;

            string[] parts = encryptedEnvelope.Split('.');
            if (parts.Length != 3) return false;

            string ivB64 = parts[0];
            string cipherB64 = parts[1];
            string providedSigHex = parts[2];

            byte[] aesKey = DeriveKey256(MasterDomainPepper + "|AES|" + contextSecret);
            byte[] hmacKey = DeriveKey256(MasterDomainPepper + "|HMAC|" + contextSecret);

            string dataToVerify = ivB64 + "." + cipherB64;
            string expectedSigHex;
            using (var hmac = new HMACSHA256(hmacKey))
            {
                expectedSigHex = BytesToHex(hmac.ComputeHash(Encoding.UTF8.GetBytes(dataToVerify)));
            }

            if (!ConstantTimeEquals(providedSigHex, expectedSigHex))
                return false; // Envelope adulterado!

            try
            {
                byte[] iv = Convert.FromBase64String(ivB64);
                byte[] cipherBytes = Convert.FromBase64String(cipherB64);

                using (var aes = Aes.Create())
                {
                    aes.KeySize = 256;
                    aes.BlockSize = 128;
                    aes.Mode = CipherMode.CBC;
                    aes.Padding = PaddingMode.PKCS7;
                    aes.Key = aesKey;
                    aes.IV = iv;

                    using (var decryptor = aes.CreateDecryptor())
                    {
                        byte[] plainBytes = decryptor.TransformFinalBlock(cipherBytes, 0, cipherBytes.Length);
                        plainText = Encoding.UTF8.GetString(plainBytes);
                        return true;
                    }
                }
            }
            catch
            {
                return false;
            }
        }

        public static string ComputeHmacSha256Hex(string input, string secret = "")
        {
            byte[] key = DeriveKey256(MasterDomainPepper + "|KEYSIGN|" + secret);
            using (var hmac = new HMACSHA256(key))
            {
                return BytesToHex(hmac.ComputeHash(Encoding.UTF8.GetBytes(input ?? string.Empty)));
            }
        }

        public static bool ConstantTimeEquals(string a, string b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            int diff = 0;
            for (int i = 0; i < a.Length; i++)
            {
                diff |= a[i] ^ b[i];
            }
            return diff == 0;
        }

        private static string ComputePbkdf2Hex(string password, byte[] salt)
        {
            using (var pbkdf2 = new Rfc2898DeriveBytes(password + MasterDomainPepper, salt, Pbkdf2Iterations, HashAlgorithmName.SHA256))
            {
                return BytesToHex(pbkdf2.GetBytes(32));
            }
        }

        private static byte[] DeriveKey256(string seed)
        {
            using (var sha = SHA256.Create())
            {
                return sha.ComputeHash(Encoding.UTF8.GetBytes(seed));
            }
        }

        public static string BytesToHex(byte[] bytes)
        {
            var sb = new StringBuilder(bytes.Length * 2);
            for (int i = 0; i < bytes.Length; i++)
                sb.Append(bytes[i].ToString("x2"));
            return sb.ToString();
        }

        public static byte[] HexToBytes(string hex)
        {
            int len = hex.Length / 2;
            byte[] bytes = new byte[len];
            for (int i = 0; i < len; i++)
                bytes[i] = Convert.ToByte(hex.Substring(i * 2, 2), 16);
            return bytes;
        }
    }

    /// <summary>
    /// Autoridade de Login, Senha e Key de Ativação Criptografada (formato ANU-XXXX-XXXX-XXXX-XXXX).
    /// Blinda o acesso ao jogo exigindo Key assinada criptograficamente com HMAC-SHA256 e armazenada em AES-256.
    /// </summary>
    public sealed class ActivationKeyAuthority
    {
        [Serializable]
        public sealed class EncryptedAccountRecord
        {
            public string AccountId;
            public string Username;
            public string PasswordSaltHex;
            public string PasswordHashHex;
            public string EncryptedActivationKeyEnvelope; // AES-256 + HMAC-SHA256
            public string ActivationKeyFingerprintHash;
            public bool IsActivated;
            public bool IsBannedForHacking;
            public int TamperStrikes;
            public long LastPacketSequence;
        }

        private readonly Dictionary<string, EncryptedAccountRecord> _accountsByUsername =
            new Dictionary<string, EncryptedAccountRecord>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _usedKeyFingerprints = new HashSet<string>();

        /// <summary>
        /// Gera uma Key de Ativação oficial assinada criptograficamente: ANU-{EDITION}-{SERIAL}-{SIG1}-{SIG2}.
        /// O falsificador não consegue gerar uma key válida sem o segredo HMAC do servidor.
        /// </summary>
        public static string GenerateOfficialActivationKey(string editionCode = "SOVR", int serialNumber = 1001)
        {
            string ed = (editionCode ?? "SOVR").ToUpperInvariant().PadRight(4, 'X').Substring(0, 4);
            string ser = (serialNumber % 10000).ToString("D4");
            string payload = $"ANU-{ed}-{ser}";
            string fullHmac = CryptoVault.ComputeHmacSha256Hex(payload, "ACTIVATION-AUTHORITY-V1").ToUpperInvariant();
            string sig1 = fullHmac.Substring(0, 4);
            string sig2 = fullHmac.Substring(4, 4);
            return $"{payload}-{sig1}-{sig2}";
        }

        public static bool VerifyActivationKeyCryptographicSignature(string activationKey)
        {
            if (string.IsNullOrWhiteSpace(activationKey)) return false;
            string clean = activationKey.Trim().ToUpperInvariant();
            string[] parts = clean.Split('-');
            // Formato: ANU-EEEE-SSSS-GGGG-HHHH (5 blocos)
            if (parts.Length != 5 || parts[0] != "ANU") return false;
            if (parts[1].Length != 4 || parts[2].Length != 4 || parts[3].Length != 4 || parts[4].Length != 4)
                return false;

            string payload = $"{parts[0]}-{parts[1]}-{parts[2]}";
            string fullHmac = CryptoVault.ComputeHmacSha256Hex(payload, "ACTIVATION-AUTHORITY-V1").ToUpperInvariant();
            string expectedSig1 = fullHmac.Substring(0, 4);
            string expectedSig2 = fullHmac.Substring(4, 4);

            return CryptoVault.ConstantTimeEquals(parts[3], expectedSig1)
                && CryptoVault.ConstantTimeEquals(parts[4], expectedSig2);
        }

        public bool RegisterAndActivateAccount(
            string username,
            string password,
            string activationKey,
            out EncryptedAccountRecord createdAccount,
            out string statusMessage)
        {
            createdAccount = null;
            if (string.IsNullOrWhiteSpace(username) || username.Trim().Length < 3)
            {
                statusMessage = "Nome de usuário inválido (mínimo 3 caracteres).";
                return false;
            }
            if (string.IsNullOrWhiteSpace(password) || password.Length < 6)
            {
                statusMessage = "Senha inválida (mínimo 6 caracteres).";
                return false;
            }
            if (!VerifyActivationKeyCryptographicSignature(activationKey))
            {
                statusMessage = "Key de Ativação inválida ou assinatura criptográfica falsificada!";
                return false;
            }

            string cleanUser = username.Trim();
            if (_accountsByUsername.ContainsKey(cleanUser))
            {
                statusMessage = "Este usuário já está registrado.";
                return false;
            }

            string keyFingerprint = CryptoVault.ComputeHmacSha256Hex(activationKey.Trim().ToUpperInvariant(), "KEY-FINGERPRINT");
            if (_usedKeyFingerprints.Contains(keyFingerprint))
            {
                statusMessage = "Esta Key de Ativação já foi utilizada e vinculada a outra conta!";
                return false;
            }

            string passwordHash = CryptoVault.HashPasswordWithSalt(password, out string saltHex);
            string encryptedKeyEnvelope = CryptoVault.EncryptAndSignPayload(activationKey.Trim().ToUpperInvariant(), cleanUser);

            var record = new EncryptedAccountRecord
            {
                AccountId = "acc_" + CryptoVault.ComputeHmacSha256Hex(cleanUser, "ID").Substring(0, 12),
                Username = cleanUser,
                PasswordSaltHex = saltHex,
                PasswordHashHex = passwordHash,
                EncryptedActivationKeyEnvelope = encryptedKeyEnvelope,
                ActivationKeyFingerprintHash = keyFingerprint,
                IsActivated = true,
                IsBannedForHacking = false,
                TamperStrikes = 0,
                LastPacketSequence = 0
            };

            _accountsByUsername[cleanUser] = record;
            _usedKeyFingerprints.Add(keyFingerprint);
            createdAccount = record;
            statusMessage = "Conta registrada e Key de Ativação criptografada com sucesso (AES-256 + HMAC-SHA256)!";
            return true;
        }

        public bool AuthenticateLogin(
            string username,
            string password,
            string activationKey,
            out string sessionToken,
            out string statusMessage)
        {
            sessionToken = null;
            if (string.IsNullOrWhiteSpace(username) || !_accountsByUsername.TryGetValue(username.Trim(), out var acc))
            {
                statusMessage = "Credenciais inválidas.";
                return false;
            }

            if (acc.IsBannedForHacking)
            {
                statusMessage = "Conta bloqueada pelo escudo Anti-Cheat por tentativa de violação.";
                return false;
            }

            if (!CryptoVault.VerifyPasswordConstantTime(password, acc.PasswordSaltHex, acc.PasswordHashHex))
            {
                statusMessage = "Credenciais inválidas.";
                return false;
            }

            // Verifica se a Key criptografada no banco permanece íntegra e corresponde à conta
            if (!CryptoVault.VerifyAndDecryptPayload(acc.EncryptedActivationKeyEnvelope, out string decryptedStoredKey, acc.Username))
            {
                statusMessage = "Erro crítico: Envelope criptográfico da Key foi adulterado!";
                return false;
            }

            if (!string.IsNullOrWhiteSpace(activationKey))
            {
                string cleanInputKey = activationKey.Trim().ToUpperInvariant();
                if (!CryptoVault.ConstantTimeEquals(cleanInputKey, decryptedStoredKey))
                {
                    statusMessage = "A Key de Ativação informada não pertence a esta conta!";
                    return false;
                }
            }

            string tokenPayload = $"{acc.AccountId}|{acc.Username}|{DateTime.UtcNow.Ticks}";
            sessionToken = CryptoVault.EncryptAndSignPayload(tokenPayload, "SESSION-TOKEN");
            statusMessage = "Login autenticado e blindado com sucesso!";
            return true;
        }
    }

    /// <summary>
    /// Nó 3D de um Disco de Checkpoint de Anu espalhado pelos mundos do jogo.
    /// O jogador SÓ pode salvar o progresso ao encontrar e pisar em um Disco de Checkpoint.
    /// Se morrer em combate ou exploração, o jogo descarta o progresso não salvo e renasce no último Disco de Checkpoint!
    /// </summary>
    [Serializable]
    public sealed class CheckpointDiscNode
    {
        public string DiscId;
        public string DiscName;
        public string PlanetId;
        public CosmicVec3 Position3D;
        public float ActivationRadius = 3.2f;
        public string ResourceModelPath = "Models/Props/checkpoint_disc_anu";
        public bool IsDiscovered;
    }

    public sealed class CheckpointDiscSaveSystem
    {
        public List<CheckpointDiscNode> Discs { get; } = new List<CheckpointDiscNode>();
        public string LastActivatedDiscId { get; private set; }
        public string LastEncryptedCheckpointEnvelope { get; private set; }
        public string LastActivatedCampaignId { get; private set; }
        public int MonotonicSaveVersion { get; private set; }

        public event Action<CheckpointDiscNode, int> OnCheckpointDiscSaved;
        public event Action<CheckpointDiscNode> OnPlayerRespawnedAtCheckpoint;

        public CheckpointDiscSaveSystem()
        {
            RegisterDefaultWorldCheckpointDiscs();
        }

        /// <summary>
        /// Limpa o envelope de checkpoint em memória ao iniciar Nova Campanha, carregar outro slot ou trocar de conta,
        /// impedindo que o cofre restaure um checkpoint de outro jogo!
        /// </summary>
        public void ResetTransientCheckpointState()
        {
            LastActivatedDiscId = null;
            LastEncryptedCheckpointEnvelope = null;
            LastActivatedCampaignId = null;
            MonotonicSaveVersion = 0;
        }

        public void BindLastActivatedCampaignId(string campaignId)
        {
            LastActivatedCampaignId = string.IsNullOrWhiteSpace(campaignId) ? null : campaignId.Trim();
        }

        private void RegisterDefaultWorldCheckpointDiscs()
        {
            Discs.Clear();
            Discs.Add(new CheckpointDiscNode
            {
                DiscId = "disc_01_terra_nova_citadel",
                DiscName = "Disco de Checkpoint — Cidadela de Terra Nova",
                PlanetId = "planet_01_terra_nova",
                Position3D = new CosmicVec3(0f, 0f, 0f),
                ActivationRadius = 3.5f,
                IsDiscovered = true
            });

            Discs.Add(new CheckpointDiscNode
            {
                DiscId = "disc_02_terra_nova_wilds",
                DiscName = "Disco de Checkpoint — Vale Bioluminescente",
                PlanetId = "planet_01_terra_nova",
                Position3D = new CosmicVec3(28f, 0f, 16f),
                ActivationRadius = 3.2f
            });

            Discs.Add(new CheckpointDiscNode
            {
                DiscId = "disc_03_aetherion_sanctuary",
                DiscName = "Disco de Checkpoint — Santuário de Aetherion",
                PlanetId = "planet_02_aetherion",
                Position3D = new CosmicVec3(12f, 0f, -8f),
                ActivationRadius = 3.2f
            });

            Discs.Add(new CheckpointDiscNode
            {
                DiscId = "disc_04_pyros_caldera",
                DiscName = "Disco de Checkpoint — Bigorna de Pyros IV",
                PlanetId = "planet_03_pyros_iv",
                Position3D = new CosmicVec3(-18f, 0f, 22f),
                ActivationRadius = 3.2f
            });

            // Planetas jogáveis oficiais de StarGalaxySystem ("planet_terra_verde" alinhado ao Socket_Checkpoint_Anu 10.40m / 1.60 = 6.5, 7.20m / 1.60 = 4.5)
            Discs.Add(new CheckpointDiscNode
            {
                DiscId = "disc_terra_verde_anu",
                DiscName = "Disco de Checkpoint — Santuário de ANU (Terra Verde)",
                PlanetId = "planet_terra_verde",
                Position3D = new CosmicVec3(6.5f, 0f, 4.5f),
                ActivationRadius = 3.5f,
                IsDiscovered = true
            });

            Discs.Add(new CheckpointDiscNode
            {
                DiscId = "disc_terra_verde_wilds",
                DiscName = "Disco de Checkpoint — Fronteira Selvagem (Terra Verde)",
                PlanetId = "planet_terra_verde",
                Position3D = new CosmicVec3(28f, 0f, 16f),
                ActivationRadius = 3.2f
            });

            Discs.Add(new CheckpointDiscNode
            {
                DiscId = "disc_oceania_harbor",
                DiscName = "Disco de Checkpoint — Porto de Oceania Prime",
                PlanetId = "planet_oceania",
                Position3D = new CosmicVec3(8f, 0f, -6f),
                ActivationRadius = 3.2f
            });

            Discs.Add(new CheckpointDiscNode
            {
                DiscId = "disc_cristal_sanctuary",
                DiscName = "Disco de Checkpoint — Santuário de Cristal",
                PlanetId = "planet_cristal",
                Position3D = new CosmicVec3(12f, 0f, -8f),
                ActivationRadius = 3.2f
            });

            Discs.Add(new CheckpointDiscNode
            {
                DiscId = "disc_vulcan_caldera",
                DiscName = "Disco de Checkpoint — Caldeira de Vulcan",
                PlanetId = "planet_vulcan",
                Position3D = new CosmicVec3(-18f, 0f, 22f),
                ActivationRadius = 3.2f
            });

            Discs.Add(new CheckpointDiscNode
            {
                DiscId = "disc_duna_oasis",
                DiscName = "Disco de Checkpoint — Oásis de Kharak Duna",
                PlanetId = "planet_duna",
                Position3D = new CosmicVec3(-14f, 0f, -14f),
                ActivationRadius = 3.2f
            });
        }

        public CheckpointDiscNode GetDefaultDiscForPlanet(string planetId)
        {
            if (!string.IsNullOrEmpty(planetId))
            {
                for (int i = 0; i < Discs.Count; i++)
                {
                    if (string.Equals(Discs[i].PlanetId, planetId, StringComparison.OrdinalIgnoreCase))
                        return Discs[i];
                }
            }
            return Discs.Count > 0 ? Discs[0] : null;
        }

        public CheckpointDiscNode FindNearestActiveDisc(string planetId, CosmicVec3 playerPosition)
        {
            for (int i = 0; i < Discs.Count; i++)
            {
                var disc = Discs[i];
                if (!string.Equals(disc.PlanetId, planetId, StringComparison.OrdinalIgnoreCase))
                    continue;

                float dist = CosmicVec3.Distance(playerPosition, disc.Position3D);
                if (dist <= disc.ActivationRadius)
                    return disc;
            }
            return null;
        }

        /// <summary>
        /// REGRA RÍGIDA DE CHECKPOINT:
        /// O jogo bloqueia qualquer tentativa de salvar fora de um Disco de Checkpoint.
        /// Ao pisar no Disco de Checkpoint, criptografa o estado em AES-256 + assina com HMAC-SHA256.
        /// </summary>
        public bool TrySaveProgressAtCheckpointDisc(
            string currentPlanetId,
            CosmicVec3 playerPosition,
            string plainGameStateJson,
            string accountId,
            out CheckpointDiscNode activatedDisc,
            out string encryptedEnvelope,
            out string bannerMessage)
        {
            encryptedEnvelope = null;
            activatedDisc = FindNearestActiveDisc(currentPlanetId, playerPosition);

            if (activatedDisc == null)
            {
                bannerMessage = "BLOQUEADO: Você só pode salvar o progresso ao encontrar e pisar em um Disco de Checkpoint!";
                return false;
            }

            activatedDisc.IsDiscovered = true;
            if (MonotonicSaveVersion < int.MaxValue)
                MonotonicSaveVersion++;

            string resolvedAccount = string.IsNullOrWhiteSpace(accountId) ? "DEFAULT_ACC" : accountId;
            string wrappedPayload = $"{MonotonicSaveVersion}|{activatedDisc.DiscId}|{activatedDisc.PlanetId}|{plainGameStateJson}";
            encryptedEnvelope = CryptoVault.EncryptAndSignPayload(wrappedPayload, resolvedAccount);

            LastActivatedDiscId = activatedDisc.DiscId;
            LastEncryptedCheckpointEnvelope = encryptedEnvelope;
            bannerMessage = $"CHECK POINT SAVED — {activatedDisc.DiscName} (Save Criptografado v{MonotonicSaveVersion})";

            OnCheckpointDiscSaved?.Invoke(activatedDisc, MonotonicSaveVersion);
            return true;
        }

        public CheckpointDiscNode RestoreLoadedCheckpoint(
            string accountId,
            string discId,
            string planetId,
            long saveVersion,
            string encryptedEnvelope)
        {
            if (string.IsNullOrWhiteSpace(encryptedEnvelope)) return null;

            string resolvedAccount = string.IsNullOrWhiteSpace(accountId) ? "DEFAULT_ACC" : accountId;
            if (!CryptoVault.VerifyAndDecryptPayload(encryptedEnvelope, out string unwrapped, resolvedAccount) ||
                string.IsNullOrWhiteSpace(unwrapped))
            {
                return null;
            }

            string[] parts = unwrapped.Split(new[] { '|' }, 4);
            if (parts.Length != 4 ||
                !long.TryParse(parts[0], out long payloadVersion) ||
                !string.Equals(parts[1], discId, StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(parts[2], planetId, StringComparison.OrdinalIgnoreCase) ||
                string.IsNullOrWhiteSpace(parts[3]))
            {
                return null;
            }

            var node = Discs.Find(d =>
                string.Equals(d.DiscId, discId, StringComparison.OrdinalIgnoreCase) &&
                (string.IsNullOrEmpty(planetId) || string.Equals(d.PlanetId, planetId, StringComparison.OrdinalIgnoreCase)))
                ?? Discs.Find(d => string.Equals(d.DiscId, discId, StringComparison.OrdinalIgnoreCase));
            if (node == null) return null;

            long effectiveVersion = Math.Max(saveVersion, payloadVersion);
            int clampedVersion = (int)Math.Min(Math.Max(0L, effectiveVersion), int.MaxValue - 1L);

            LastActivatedDiscId = node.DiscId;
            LastEncryptedCheckpointEnvelope = encryptedEnvelope;
            MonotonicSaveVersion = Math.Max(MonotonicSaveVersion, clampedVersion);
            node.IsDiscovered = true;
            return node;
        }

        /// <summary>
        /// Ao morrer, descarta qualquer progresso não salvo, valida a assinatura HMAC-SHA256 do último Checkpoint
        /// e retorna o jogador exatamente para a posição e estado do último Disco de Checkpoint ativado.
        /// </summary>
        public bool RespawnAtLastCheckpointOnDeath(
            string accountId,
            out CheckpointDiscNode respawnDisc,
            out CosmicVec3 respawnPosition,
            out string restoredGameStateJson,
            out string statusMessage)
        {
            return RespawnAtLastCheckpointOnDeath(
                accountId,
                null,
                out respawnDisc,
                out respawnPosition,
                out restoredGameStateJson,
                out statusMessage);
        }

        public bool RespawnAtLastCheckpointOnDeath(
            string accountId,
            string currentPlanetId,
            out CheckpointDiscNode respawnDisc,
            out CosmicVec3 respawnPosition,
            out string restoredGameStateJson,
            out string statusMessage,
            string expectedCampaignId = null)
        {
            respawnDisc = null;
            respawnPosition = CosmicVec3.Zero;
            restoredGameStateJson = null;

            bool campaignMismatch = !string.IsNullOrWhiteSpace(expectedCampaignId)
                && !string.IsNullOrWhiteSpace(LastActivatedCampaignId)
                && !string.Equals(expectedCampaignId.Trim(), LastActivatedCampaignId.Trim(), StringComparison.OrdinalIgnoreCase);

            if (campaignMismatch || string.IsNullOrEmpty(LastEncryptedCheckpointEnvelope) || string.IsNullOrEmpty(LastActivatedDiscId))
            {
                // Fallback para o Disco Inicial do planeta atual (ou Base Principal) se morreu antes de tocar no primeiro disco
                // ou se o envelope em memória pertencia a outra campanha (jamais puxa checkpoint de outro jogo!)
                respawnDisc = GetDefaultDiscForPlanet(currentPlanetId);
                respawnPosition = respawnDisc != null ? respawnDisc.Position3D : CosmicVec3.Zero;
                statusMessage = "Você morreu! Retornando ao Disco de Checkpoint Inicial da Base Principal.";
                OnPlayerRespawnedAtCheckpoint?.Invoke(respawnDisc);
                return true;
            }

            string resolvedAccount = string.IsNullOrWhiteSpace(accountId) ? "DEFAULT_ACC" : accountId;
            if (!CryptoVault.VerifyAndDecryptPayload(LastEncryptedCheckpointEnvelope, out string unwrapped, resolvedAccount))
            {
                statusMessage = "ALERTA ANTI-CHEAT: O arquivo de Checkpoint foi adulterado externamente (HMAC inválido)!";
                return false;
            }

            int idx1 = unwrapped.IndexOf('|');
            int idx2 = unwrapped.IndexOf('|', idx1 + 1);
            int idx3 = unwrapped.IndexOf('|', idx2 + 1);
            if (idx1 < 0 || idx2 < 0 || idx3 < 0)
            {
                statusMessage = "Formato de Checkpoint corrompido.";
                return false;
            }

            string savedDiscId = unwrapped.Substring(idx1 + 1, idx2 - idx1 - 1);
            restoredGameStateJson = unwrapped.Substring(idx3 + 1);

            respawnDisc = Discs.Find(d => string.Equals(d.DiscId, savedDiscId, StringComparison.OrdinalIgnoreCase))
                ?? GetDefaultDiscForPlanet(currentPlanetId)
                ?? (Discs.Count > 0 ? Discs[0] : null);
            respawnPosition = respawnDisc != null ? respawnDisc.Position3D : CosmicVec3.Zero;
            string discName = respawnDisc != null ? respawnDisc.DiscName : "Checkpoint";
            statusMessage = $"Você morreu! Progresso restaurado no último Disco de Checkpoint: {discName}.";

            OnPlayerRespawnedAtCheckpoint?.Invoke(respawnDisc);
            return true;
        }
    }

    /// <summary>
    /// Auditor Anti-Hacking em Tempo Real:
    /// Bloqueia Speedhack, Teleporte ilegal, Injeção de Pó de Cristal/Moedas, Nível > 100/119 e Replay de Pacotes.
    /// </summary>
    public sealed class AntiCheatRuntimeAuditor
    {
        public int TamperStrikes { get; private set; }
        public long LastValidatedPacketSeq { get; private set; }

        public bool ValidatePacketSequenceAndAntiReplay(long packetSequence, long timestampUtcMs, long currentUtcMs, out string reason)
        {
            if (packetSequence <= LastValidatedPacketSeq)
            {
                TamperStrikes++;
                reason = $"Replay Attack bloqueado: sequência {packetSequence} <= {LastValidatedPacketSeq}.";
                return false;
            }

            long driftMs = Math.Abs(currentUtcMs - timestampUtcMs);
            if (driftMs > 120000) // Janela máxima de 120s
            {
                TamperStrikes++;
                reason = "Pacote expirado ou timestamp falsificado.";
                return false;
            }

            LastValidatedPacketSeq = packetSequence;
            reason = "OK";
            return true;
        }

        public bool ValidateMovementStepAntiSpeedhack(CosmicVec3 fromPos, CosmicVec3 toPos, float deltaTime, float maxAllowedSpeed, out string reason)
        {
            if (deltaTime <= 0.0001f)
            {
                reason = "Delta time inválido.";
                return false;
            }

            float dist = CosmicVec3.Distance(fromPos, toPos);
            float maxDist = (maxAllowedSpeed * 1.35f) * deltaTime + 0.5f; // margem de tolerância de frame
            if (dist > maxDist)
            {
                TamperStrikes++;
                reason = $"Speedhack / Teleporte ilegal bloqueado ({dist:0.0}m em {deltaTime:0.00}s > limite {maxDist:0.0}m).";
                return false;
            }

            reason = "OK";
            return true;
        }

        public bool ValidateProgressionAndCurrencyBounds(
            int characterLevel,
            int itemLevel,
            int classLevel,
            bool isLegendaryArchetype,
            bool hasSupremeDeityActive,
            int crystalDustDelta,
            int maxSingleBattleCrystalDust,
            out string reason)
        {
            if (characterLevel < 1 || characterLevel > 99 || itemLevel > 119 || classLevel < 1 || classLevel > 100)
            {
                TamperStrikes++;
                reason = "Hack de Nível detectado (fora dos limites 1..99 / iLv 119 / Classe 1..100).";
                return false;
            }

            if (isLegendaryArchetype && hasSupremeDeityActive)
            {
                TamperStrikes++;
                reason = "Violação de regra: Arquétipos Lendários não podem ativar Suprema Divindade!";
                return false;
            }

            if (!isLegendaryArchetype && hasSupremeDeityActive && classLevel < 100)
            {
                TamperStrikes++;
                reason = "Violação de regra: Suprema Divindade exige Classe Nível 100!";
                return false;
            }

            if (crystalDustDelta > maxSingleBattleCrystalDust)
            {
                TamperStrikes++;
                reason = $"Injeção ilegal de Pó de Cristal bloqueada (+{crystalDustDelta} excede teto +{maxSingleBattleCrystalDust}).";
                return false;
            }

            reason = "OK";
            return true;
        }
    }
}
