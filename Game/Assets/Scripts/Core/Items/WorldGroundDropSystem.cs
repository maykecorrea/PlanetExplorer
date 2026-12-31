using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.Items
{
    /// <summary>
    /// Visibilidade/permissão atual de coleta de um item dropado fisicamente no chão.
    /// </summary>
    public enum GroundDropVisibilityMode
    {
        /// <summary>Somente o dono (instância privada OU janela de proteção de dono ativa em zona compartilhada).</summary>
        OwnerOnly = 0,
        /// <summary>Qualquer jogador presente na zona online compartilhada (após expirar a proteção de dono).</summary>
        Public = 1
    }

    /// <summary>
    /// Origem do drop físico no chão.
    /// </summary>
    public enum GroundDropSourceKind
    {
        PlayerDiscard = 0,
        MonsterLoot = 1,
        Overflow = 2
    }

    /// <summary>
    /// Política aplicada aos drops de um jogador quando ele sai de uma zona online compartilhada
    /// enquanto ainda há outros jogadores presentes na mesma instância.
    /// </summary>
    public enum SharedZoneLeavePolicy
    {
        /// <summary>
        /// Padrão MMO: mantém os drops dos demais jogadores intactos; libera imediatamente a trava de dono
        /// dos drops abandonados por quem saiu (ficam coletáveis até o TTL); se a zona ficar vazia (0 jogadores),
        /// limpa 100% dos drops imediatamente.
        /// </summary>
        ReleaseOwnerLockAndWipeWhenEmpty = 0,

        /// <summary>
        /// Remove imediatamente apenas os drops pertencentes ao jogador que saiu, mantendo os drops dos demais
        /// jogadores; se a zona ficar vazia, limpa 100% da zona.
        /// </summary>
        ClearOwnerDropsImmediately = 1
    }

    /// <summary>
    /// Motivo estruturado de falha ao tentar coletar (claim) um item do chão.
    /// </summary>
    public enum GroundDropClaimFailure
    {
        None = 0,
        InvalidRequest = 1,
        NotFound = 2,
        AlreadyClaimed = 3,
        Expired = 4,
        ZoneCleared = 5,
        OwnerProtected = 6,
        OutOfRange = 7,
        InventoryRejected = 8
    }

    /// <summary>
    /// Coordenada 3D pura (sem dependência de UnityEngine) para posições de drops no mundo.
    /// </summary>
    [Serializable]
    public readonly struct WorldDropPosition
    {
        public readonly float X;
        public readonly float Y;
        public readonly float Z;

        public WorldDropPosition(float x, float y, float z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        public float FlatDistanceTo(WorldDropPosition other)
        {
            float dx = X - other.X;
            float dz = Z - other.Z;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }

        public float DistanceTo(WorldDropPosition other)
        {
            float dx = X - other.X;
            float dy = Y - other.Y;
            float dz = Z - other.Z;
            return (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
        }
    }

    /// <summary>
    /// Registro autoritativo de um item ou pilha descartada/dropada fisicamente no chão de uma zona/mapa.
    /// Projetado para funcionar de forma idêntica no modo offline (instância privada local) e no modo
    /// online multiplayer (sincronizado com o servidor autoritativo em <c>/api/world/zones/*</c>).
    /// </summary>
    [Serializable]
    public sealed class GroundDropRecord
    {
        public string DropId = string.Empty;
        public string IdempotencyKey = string.Empty;
        public string ZoneInstanceId = string.Empty;
        public string SceneName = string.Empty;
        public bool IsPrivateInstance = true;
        public string OwnerAccountId = string.Empty;
        public string OwnerDisplayName = string.Empty;
        public string ItemId = string.Empty;
        public int Quantity = 1;
        public ItemQuality Quality = ItemQuality.Normal;
        public EquipmentRarityTier RarityTier = EquipmentRarityTier.Normal;
        public GroundDropSourceKind Source = GroundDropSourceKind.PlayerDiscard;
        public WorldDropPosition Position;

        public double CreatedAtUnixSeconds;
        public double OwnerProtectionSeconds = WorldGroundDropZoneRules.DefaultOwnerProtectionSeconds;
        /// <summary>
        /// Tempo máximo no chão em segundos. Valores &lt;= 0 indicam persistência enquanto o jogador
        /// permanecer no mapa privado/offline (sempre limpo ao sair do mapa).
        /// </summary>
        public double MaxTtlSeconds = WorldGroundDropZoneRules.DefaultSharedZoneMaxTtlSeconds;

        public bool OwnerDepartedZone;
        public bool IsClaimed;
        public string ClaimedByAccountId = string.Empty;
        public double ClaimedAtUnixSeconds;
        public long ZoneRevision;

        public double OwnerProtectedUntilUnixSeconds =>
            OwnerDepartedZone || OwnerProtectionSeconds <= 0.0
                ? CreatedAtUnixSeconds
                : CreatedAtUnixSeconds + OwnerProtectionSeconds;

        public double ExpiresAtUnixSeconds =>
            MaxTtlSeconds > 0.0 ? CreatedAtUnixSeconds + MaxTtlSeconds : double.PositiveInfinity;

        public bool IsExpired(double nowUnixSeconds)
        {
            return MaxTtlSeconds > 0.0 && nowUnixSeconds >= CreatedAtUnixSeconds + MaxTtlSeconds;
        }

        public double GetRemainingOwnerProtectionSeconds(double nowUnixSeconds)
        {
            if (IsPrivateInstance)
                return double.PositiveInfinity;
            if (OwnerDepartedZone || OwnerProtectionSeconds <= 0.0)
                return 0.0;
            double rem = (CreatedAtUnixSeconds + OwnerProtectionSeconds) - nowUnixSeconds;
            return rem > 0.0 ? rem : 0.0;
        }

        public GroundDropVisibilityMode GetCurrentVisibility(double nowUnixSeconds)
        {
            if (IsPrivateInstance)
                return GroundDropVisibilityMode.OwnerOnly;
            return GetRemainingOwnerProtectionSeconds(nowUnixSeconds) > 0.0
                ? GroundDropVisibilityMode.OwnerOnly
                : GroundDropVisibilityMode.Public;
        }

        public bool IsOwner(string accountId)
        {
            if (string.IsNullOrWhiteSpace(OwnerAccountId) || string.IsNullOrWhiteSpace(accountId))
                return false;
            return string.Equals(OwnerAccountId.Trim(), accountId.Trim(), StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Avalia se a conta <paramref name="claimerAccountId"/> pode coletar este drop no instante <paramref name="nowUnixSeconds"/>.
        /// </summary>
        public bool CanBePickedUpBy(
            string claimerAccountId,
            double nowUnixSeconds,
            out GroundDropClaimFailure failureReason,
            out double remainingProtectionSeconds)
        {
            remainingProtectionSeconds = 0.0;

            if (IsClaimed)
            {
                failureReason = GroundDropClaimFailure.AlreadyClaimed;
                return false;
            }

            if (IsExpired(nowUnixSeconds))
            {
                failureReason = GroundDropClaimFailure.Expired;
                return false;
            }

            if (string.IsNullOrWhiteSpace(claimerAccountId))
            {
                failureReason = GroundDropClaimFailure.InvalidRequest;
                return false;
            }

            if (IsOwner(claimerAccountId))
            {
                failureReason = GroundDropClaimFailure.None;
                return true;
            }

            if (IsPrivateInstance)
            {
                failureReason = GroundDropClaimFailure.OwnerProtected;
                remainingProtectionSeconds = double.PositiveInfinity;
                return false;
            }

            double rem = GetRemainingOwnerProtectionSeconds(nowUnixSeconds);
            if (rem > 0.0)
            {
                failureReason = GroundDropClaimFailure.OwnerProtected;
                remainingProtectionSeconds = rem;
                return false;
            }

            failureReason = GroundDropClaimFailure.None;
            return true;
        }

        public GroundDropRecord Clone()
        {
            return new GroundDropRecord
            {
                DropId = DropId,
                IdempotencyKey = IdempotencyKey,
                ZoneInstanceId = ZoneInstanceId,
                SceneName = SceneName,
                IsPrivateInstance = IsPrivateInstance,
                OwnerAccountId = OwnerAccountId,
                OwnerDisplayName = OwnerDisplayName,
                ItemId = ItemId,
                Quantity = Quantity,
                Quality = Quality,
                RarityTier = RarityTier,
                Source = Source,
                Position = Position,
                CreatedAtUnixSeconds = CreatedAtUnixSeconds,
                OwnerProtectionSeconds = OwnerProtectionSeconds,
                MaxTtlSeconds = MaxTtlSeconds,
                OwnerDepartedZone = OwnerDepartedZone,
                IsClaimed = IsClaimed,
                ClaimedByAccountId = ClaimedByAccountId,
                ClaimedAtUnixSeconds = ClaimedAtUnixSeconds,
                ZoneRevision = ZoneRevision
            };
        }
    }

    public sealed class GroundDropCreateRequest
    {
        public string DropId;
        public string IdempotencyKey;
        public string ZoneInstanceId;
        public string SceneName;
        public bool IsPrivateInstance = true;
        public string OwnerAccountId;
        public string OwnerDisplayName;
        public string ItemId;
        public int Quantity = 1;
        public ItemQuality Quality = ItemQuality.Normal;
        public EquipmentRarityTier? RarityTierOverride;
        public GroundDropSourceKind Source = GroundDropSourceKind.PlayerDiscard;
        public WorldDropPosition Position;
        public double? OwnerProtectionSecondsOverride;
        public double? MaxTtlSecondsOverride;
    }

    public sealed class GroundDropCreateResult
    {
        public bool Ok;
        public bool WasIdempotentReplay;
        public string ErrorCode = string.Empty;
        public string Message = string.Empty;
        public GroundDropRecord Drop;
        public int EvictedCount;
    }

    public sealed class GroundDropClaimResult
    {
        public bool Ok;
        public GroundDropClaimFailure Failure = GroundDropClaimFailure.None;
        public double RemainingProtectionSeconds;
        public InventoryRejectReason InventoryRejectReason = InventoryRejectReason.None;
        public string Message = string.Empty;
        public GroundDropRecord Drop;
    }

    public sealed class ZoneLeaveCleanupResult
    {
        public string ZoneInstanceId = string.Empty;
        public string LeavingAccountId = string.Empty;
        public bool WasPrivateInstance;
        public bool ZoneFullyCleared;
        public int ClearedDropCount;
        public int ReleasedOwnershipCount;
        public int RemainingActivePlayers;
        public List<string> ClearedDropIds = new List<string>();
        public List<string> ReleasedDropIds = new List<string>();
    }

    /// <summary>
    /// Regras puras (zero UnityEngine) de zonas, espalhamento de descarte, validação de proteção e formatação
    /// de prompts do sistema de itens descartados no chão.
    /// </summary>
    public static class WorldGroundDropZoneRules
    {
        public const double DefaultOwnerProtectionSeconds = 45.0;
        public const double DefaultSharedZoneMaxTtlSeconds = 300.0;
        public const double OfflinePrivateStayUntilExitTtlSeconds = 0.0;
        public const int DefaultMaxDropsPerZone = 96;
        public const int DefaultMaxDropsPerPlayerPerZone = 24;
        public const float DefaultInteractRangeMeters = 3.2f;
        public const float DefaultClickPickupRangeMeters = 4.8f;
        public const float MaxAuthoritativeClaimRangeMeters = 8.0f;

        private static readonly HashSet<string> SharedPublicSceneNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Scene_AureaNexo"
        };

        /// <summary>
        /// Define se uma cena opera como zona pública compartilhada no modo online (ex.: Capital Orbital Áurea-Nexo)
        /// ou como instância privada do jogador/grupo (Khar-Dûn, Nave-Mãe, Hangar, Vael-Mora, Terra Nova, Sonhos).
        /// </summary>
        public static bool IsSharedPublicScene(string sceneName)
        {
            if (string.IsNullOrWhiteSpace(sceneName)) return false;
            return SharedPublicSceneNames.Contains(sceneName.Trim());
        }

        public static string SanitizeToken(string raw, string fallback)
        {
            if (string.IsNullOrWhiteSpace(raw)) return fallback;
            var chars = new char[Math.Min(raw.Length, 48)];
            int len = 0;
            for (int i = 0; i < raw.Length && len < chars.Length; i++)
            {
                char c = raw[i];
                if ((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '_' || c == '-')
                    chars[len++] = c;
                else if (c == ' ' || c == ':' || c == '/')
                    chars[len++] = '_';
            }
            return len > 0 ? new string(chars, 0, len) : fallback;
        }

        /// <summary>
        /// Gera um <c>ZoneInstanceId</c> determinístico e seguro para URL/servidor:
        /// - Privada/Solo: <c>priv:{accountId}:{sceneName}</c>
        /// - Online compartilhada: <c>pub:{sceneName}:{channelId}</c>
        /// </summary>
        public static string BuildZoneInstanceId(
            string sceneName,
            string accountId,
            bool isPrivateInstance,
            string channelId = "ch1")
        {
            string cleanScene = SanitizeToken(sceneName, "UnknownScene");
            if (isPrivateInstance)
            {
                string cleanAcc = SanitizeToken(accountId, "local_player");
                return $"priv:{cleanAcc}:{cleanScene}";
            }
            string cleanChannel = SanitizeToken(channelId, "ch1");
            return $"pub:{cleanScene}:{cleanChannel}";
        }

        /// <summary>
        /// Verifica se um item pode ser descartado no chão (bloqueia itens históricos/story-bound e Pets).
        /// </summary>
        public static bool CanDiscardItemToGround(string itemId, out string refusalMessage, bool pt = true)
        {
            if (string.IsNullOrWhiteSpace(itemId))
            {
                refusalMessage = pt ? "Item inválido para descarte." : "Invalid item for discard.";
                return false;
            }

            string cleanId = itemId.Trim();
            ItemDefinition def = ItemCatalog.Get(cleanId) ?? ItemCatalog.Get(cleanId.ToLowerInvariant());
            if (def != null && !HistoricalItemRules.CanDiscard(def))
            {
                refusalMessage = HistoricalItemRules.DiscardRefusal(def, pt);
                return false;
            }

            if (def == null && (HistoricalItemRules.IsProtected(cleanId) || HistoricalItemRules.IsProtected(cleanId.ToLowerInvariant())))
            {
                refusalMessage = pt
                    ? "Este item é protegido e não pode ser descartado."
                    : "This item is protected and cannot be discarded.";
                return false;
            }

            refusalMessage = string.Empty;
            return true;
        }

        /// <summary>
        /// Calcula o deslocamento de pouso à frente do herói com pequeno leque em ângulo áureo para
        /// que múltiplos itens descartados em sequência caiam lado a lado no chão sem se sobrepor.
        /// </summary>
        public static DropScatterOffset ComputeHeroDiscardLandingOffset(float heroForwardX, float heroForwardZ, int dropSequence)
        {
            float len = (float)Math.Sqrt(heroForwardX * heroForwardX + heroForwardZ * heroForwardZ);
            float fx = len > 0.001f ? heroForwardX / len : 0f;
            float fz = len > 0.001f ? heroForwardZ / len : 1f;

            // Leque alternado à frente do herói: 0°, +34°, -34°, +68°, -68°, etc.
            int seq = Math.Max(0, dropSequence);
            int ring = seq / 7;
            int slot = seq % 7;
            float fanSign = (slot % 2 == 1) ? 1f : -1f;
            int step = (slot + 1) / 2;
            float angleDeg = slot == 0 ? 0f : fanSign * (step * 34f);
            float rad = angleDeg * (float)(Math.PI / 180.0);

            float cos = (float)Math.Cos(rad);
            float sin = (float)Math.Sin(rad);
            float dx = fx * cos - fz * sin;
            float dz = fx * sin + fz * cos;

            float dist = 1.25f + Math.Min(ring, 3) * 0.42f + (step * 0.08f);
            float arcPeak = 0.92f + (slot % 3) * 0.14f;
            float travel = 0.38f + (slot % 3) * 0.05f;
            return new DropScatterOffset(dx * dist, dz * dist, arcPeak, travel);
        }

        public static string FormatPickupPrompt(
            string itemName,
            int quantity,
            bool isOwnerLockedForViewer,
            int remainingLockSeconds,
            GameLanguage lang)
        {
            string cleanName = string.IsNullOrWhiteSpace(itemName) ? "Item" : itemName.Trim();
            string qtySuffix = quantity > 1 ? $" ×{quantity}" : string.Empty;

            if (isOwnerLockedForViewer)
            {
                if (remainingLockSeconds <= 0)
                {
                    return lang == GameLanguage.EN
                        ? $"Private drop — {cleanName}{qtySuffix}"
                        : $"Item privado — {cleanName}{qtySuffix}";
                }
                return lang == GameLanguage.EN
                    ? $"Protected ({remainingLockSeconds}s) — {cleanName}{qtySuffix}"
                    : $"Protegido ({remainingLockSeconds}s) — {cleanName}{qtySuffix}";
            }

            return lang == GameLanguage.EN
                ? $"Pick up {cleanName}{qtySuffix}"
                : $"Pegar {cleanName}{qtySuffix}";
        }
    }

    /// <summary>
    /// Motor puro C# (zero UnityEngine) de gerenciamento de itens descartados fisicamente no chão por zona/mapa.
    /// Garante:
    /// - Registro por <c>ZoneInstanceId</c> com separação entre instância privada e zona online compartilhada;
    /// - Identidade única por GUID (<see cref="GroundDropRecord.DropId"/>) e idempotência (<see cref="GroundDropRecord.IdempotencyKey"/>);
    /// - Proteção de dono configurável (<see cref="GroundDropRecord.OwnerProtectionSeconds"/>, padrão 45s em zona compartilhada);
    /// - Expiração por TTL (<see cref="GroundDropRecord.MaxTtlSeconds"/>);
    /// - Coleta atômica anti-dupe single-winner via <see cref="TryClaimDrop"/> com lock sincronizado e tombstones;
    /// - Limpeza automática ao sair do mapa (<see cref="ClearZoneDrops"/> e <see cref="HandlePlayerLeaveZone"/>).
    /// </summary>
    public sealed class WorldGroundDropSystem
    {
        private sealed class ZoneBucket
        {
            public readonly string ZoneInstanceId;
            public bool IsPrivateInstance;
            public long Revision;
            public readonly List<GroundDropRecord> ActiveDrops = new List<GroundDropRecord>(16);
            public readonly Dictionary<string, GroundDropRecord> ClaimedTombstones =
                new Dictionary<string, GroundDropRecord>(StringComparer.OrdinalIgnoreCase);
            public readonly HashSet<string> ActivePlayers =
                new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            public ZoneBucket(string zoneId, bool isPrivate)
            {
                ZoneInstanceId = zoneId;
                IsPrivateInstance = isPrivate;
            }
        }

        private readonly object _syncRoot = new object();
        private readonly Dictionary<string, ZoneBucket> _zones =
            new Dictionary<string, ZoneBucket>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, (string ZoneId, string DropId)> _idempotencyIndex =
            new Dictionary<string, (string, string)>(StringComparer.Ordinal);

        public int MaxDropsPerZone { get; set; } = WorldGroundDropZoneRules.DefaultMaxDropsPerZone;
        public int MaxDropsPerPlayerPerZone { get; set; } = WorldGroundDropZoneRules.DefaultMaxDropsPerPlayerPerZone;
        public SharedZoneLeavePolicy SharedLeavePolicy { get; set; } = SharedZoneLeavePolicy.ReleaseOwnerLockAndWipeWhenEmpty;

        private ZoneBucket GetOrCreateBucketLocked(string zoneId, bool isPrivate)
        {
            if (!_zones.TryGetValue(zoneId, out var bucket))
            {
                bucket = new ZoneBucket(zoneId, isPrivate);
                _zones[zoneId] = bucket;
            }
            return bucket;
        }

        public void RegisterPlayerInZone(string zoneInstanceId, string accountId, bool isPrivateInstance = true)
        {
            if (string.IsNullOrWhiteSpace(zoneInstanceId) || string.IsNullOrWhiteSpace(accountId)) return;
            lock (_syncRoot)
            {
                var bucket = GetOrCreateBucketLocked(zoneInstanceId.Trim(), isPrivateInstance);
                bucket.ActivePlayers.Add(accountId.Trim());
            }
        }

        public int GetActivePlayerCount(string zoneInstanceId)
        {
            if (string.IsNullOrWhiteSpace(zoneInstanceId)) return 0;
            lock (_syncRoot)
            {
                return _zones.TryGetValue(zoneInstanceId.Trim(), out var bucket) ? bucket.ActivePlayers.Count : 0;
            }
        }

        public long GetZoneRevision(string zoneInstanceId)
        {
            if (string.IsNullOrWhiteSpace(zoneInstanceId)) return 0;
            lock (_syncRoot)
            {
                return _zones.TryGetValue(zoneInstanceId.Trim(), out var bucket) ? bucket.Revision : 0;
            }
        }

        /// <summary>
        /// Registra um novo item/pilha no chão da zona especificada (idempotente por <c>IdempotencyKey</c>).
        /// </summary>
        public GroundDropCreateResult TryCreateDrop(GroundDropCreateRequest request, double nowUnixSeconds)
        {
            if (request == null)
                return new GroundDropCreateResult { Ok = false, ErrorCode = "invalid_request", Message = "Requisição nula." };

            if (string.IsNullOrWhiteSpace(request.ZoneInstanceId))
                return new GroundDropCreateResult { Ok = false, ErrorCode = "invalid_zone", Message = "ZoneInstanceId obrigatório." };

            if (string.IsNullOrWhiteSpace(request.OwnerAccountId))
                return new GroundDropCreateResult { Ok = false, ErrorCode = "invalid_owner", Message = "OwnerAccountId obrigatório." };

            if (request.Quantity <= 0)
                return new GroundDropCreateResult { Ok = false, ErrorCode = "invalid_quantity", Message = "Quantidade deve ser maior que zero." };

            if (!WorldGroundDropZoneRules.CanDiscardItemToGround(request.ItemId, out string refusal, pt: true))
                return new GroundDropCreateResult { Ok = false, ErrorCode = "item_protected", Message = refusal };

            string zoneId = request.ZoneInstanceId.Trim();
            string ownerId = request.OwnerAccountId.Trim();
            string itemId = request.ItemId.Trim();
            string idemKey = string.IsNullOrWhiteSpace(request.IdempotencyKey) ? string.Empty : request.IdempotencyKey.Trim();

            lock (_syncRoot)
            {
                // 1) Replay idempotente: evita duplicação em retries de rede!
                if (!string.IsNullOrEmpty(idemKey) && _idempotencyIndex.TryGetValue(idemKey, out var existingRef))
                {
                    var existing = FindDropLocked(existingRef.ZoneId, existingRef.DropId, includeTombstones: true);
                    if (existing != null)
                    {
                        return new GroundDropCreateResult
                        {
                            Ok = true,
                            WasIdempotentReplay = true,
                            Drop = existing.Clone(),
                            Message = "Drop já registrado (idempotente)."
                        };
                    }
                }

                var bucket = GetOrCreateBucketLocked(zoneId, request.IsPrivateInstance);
                bucket.IsPrivateInstance = request.IsPrivateInstance;
                bucket.ActivePlayers.Add(ownerId);

                int evicted = PurgeExpiredLocked(bucket, nowUnixSeconds);

                // 2) Teto anti-flood por jogador na zona
                int maxPerPlayer = Math.Max(1, MaxDropsPerPlayerPerZone);
                while (CountOwnerDropsLocked(bucket, ownerId) >= maxPerPlayer)
                {
                    if (!EvictOldestOwnerDropLocked(bucket, ownerId))
                        break;
                    evicted++;
                }

                // 3) Teto anti-flood global da zona
                int maxPerZone = Math.Max(1, MaxDropsPerZone);
                while (bucket.ActiveDrops.Count >= maxPerZone)
                {
                    bucket.ActiveDrops.RemoveAt(0);
                    evicted++;
                }

                ItemDefinition def = ItemCatalog.Get(itemId) ?? ItemCatalog.Get(itemId.ToLowerInvariant());
                EquipmentRarityTier rarity = request.RarityTierOverride
                    ?? (def != null ? def.RarityTier : EquipmentRarityTier.Normal);

                double ownerProt = request.OwnerProtectionSecondsOverride
                    ?? (request.IsPrivateInstance ? 0.0 : WorldGroundDropZoneRules.DefaultOwnerProtectionSeconds);
                if (ownerProt < 0.0) ownerProt = 0.0;

                double maxTtl = request.MaxTtlSecondsOverride
                    ?? (request.IsPrivateInstance
                        ? WorldGroundDropZoneRules.OfflinePrivateStayUntilExitTtlSeconds
                        : WorldGroundDropZoneRules.DefaultSharedZoneMaxTtlSeconds);
                if (maxTtl < 0.0) maxTtl = 0.0;

                string dropId = !string.IsNullOrWhiteSpace(request.DropId)
                    ? request.DropId.Trim()
                    : Guid.NewGuid().ToString("D");

                bucket.Revision++;
                var record = new GroundDropRecord
                {
                    DropId = dropId,
                    IdempotencyKey = idemKey,
                    ZoneInstanceId = zoneId,
                    SceneName = string.IsNullOrWhiteSpace(request.SceneName) ? zoneId : request.SceneName.Trim(),
                    IsPrivateInstance = request.IsPrivateInstance,
                    OwnerAccountId = ownerId,
                    OwnerDisplayName = string.IsNullOrWhiteSpace(request.OwnerDisplayName) ? ownerId : request.OwnerDisplayName.Trim(),
                    ItemId = itemId,
                    Quantity = request.Quantity,
                    Quality = request.Quality,
                    RarityTier = rarity,
                    Source = request.Source,
                    Position = request.Position,
                    CreatedAtUnixSeconds = nowUnixSeconds,
                    OwnerProtectionSeconds = ownerProt,
                    MaxTtlSeconds = maxTtl,
                    OwnerDepartedZone = false,
                    IsClaimed = false,
                    ZoneRevision = bucket.Revision
                };

                bucket.ActiveDrops.Add(record);
                if (!string.IsNullOrEmpty(idemKey))
                    _idempotencyIndex[idemKey] = (zoneId, dropId);

                return new GroundDropCreateResult
                {
                    Ok = true,
                    WasIdempotentReplay = false,
                    Drop = record.Clone(),
                    EvictedCount = evicted
                };
            }
        }

        /// <summary>
        /// Claim atômico anti-dupe (single-winner): garante sob lock que no máximo UM jogador consegue
        /// resgatar um <paramref name="dropId"/>. Tentativas concorrentes ou repetidas recebem
        /// <see cref="GroundDropClaimFailure.AlreadyClaimed"/>.
        /// </summary>
        public GroundDropClaimResult TryClaimDrop(
            string zoneInstanceId,
            string dropId,
            string claimerAccountId,
            double nowUnixSeconds,
            WorldDropPosition? claimerPosition = null,
            float? maxRangeMeters = null)
        {
            if (string.IsNullOrWhiteSpace(zoneInstanceId) || string.IsNullOrWhiteSpace(dropId) || string.IsNullOrWhiteSpace(claimerAccountId))
            {
                return new GroundDropClaimResult
                {
                    Ok = false,
                    Failure = GroundDropClaimFailure.InvalidRequest,
                    Message = "Parâmetros inválidos para coleta do chão."
                };
            }

            string zoneId = zoneInstanceId.Trim();
            string cleanDropId = dropId.Trim();
            string claimer = claimerAccountId.Trim();

            lock (_syncRoot)
            {
                if (!_zones.TryGetValue(zoneId, out var bucket))
                {
                    return new GroundDropClaimResult
                    {
                        Ok = false,
                        Failure = GroundDropClaimFailure.NotFound,
                        Message = "Zona ou item não encontrado no chão."
                    };
                }

                // Se já está nos tombstones de claimed -> resposta anti-dupe explícita!
                if (bucket.ClaimedTombstones.TryGetValue(cleanDropId, out var claimedRecord))
                {
                    return new GroundDropClaimResult
                    {
                        Ok = false,
                        Failure = GroundDropClaimFailure.AlreadyClaimed,
                        Drop = claimedRecord.Clone(),
                        Message = "Este item já foi coletado."
                    };
                }

                int idx = FindActiveIndexLocked(bucket, cleanDropId);
                if (idx < 0)
                {
                    return new GroundDropClaimResult
                    {
                        Ok = false,
                        Failure = GroundDropClaimFailure.NotFound,
                        Message = "Item não está mais no chão."
                    };
                }

                GroundDropRecord drop = bucket.ActiveDrops[idx];

                if (drop.IsExpired(nowUnixSeconds))
                {
                    bucket.ActiveDrops.RemoveAt(idx);
                    bucket.Revision++;
                    return new GroundDropClaimResult
                    {
                        Ok = false,
                        Failure = GroundDropClaimFailure.Expired,
                        Message = "O item expirou e desapareceu do chão."
                    };
                }

                if (!drop.CanBePickedUpBy(claimer, nowUnixSeconds, out GroundDropClaimFailure fail, out double remProt))
                {
                    string lockMsg = double.IsInfinity(remProt)
                        ? "Este item pertence a uma instância privada de outro jogador."
                        : $"Item protegido pelo dono por mais {Math.Ceiling(remProt)}s.";
                    return new GroundDropClaimResult
                    {
                        Ok = false,
                        Failure = fail,
                        RemainingProtectionSeconds = remProt,
                        Message = lockMsg
                    };
                }

                if (claimerPosition.HasValue && maxRangeMeters.HasValue && maxRangeMeters.Value > 0f)
                {
                    float dist = claimerPosition.Value.FlatDistanceTo(drop.Position);
                    if (dist > maxRangeMeters.Value + 0.05f)
                    {
                        return new GroundDropClaimResult
                        {
                            Ok = false,
                            Failure = GroundDropClaimFailure.OutOfRange,
                            Message = "Aproxime-se mais para pegar este item."
                        };
                    }
                }

                // Commit atômico single-winner
                drop.IsClaimed = true;
                drop.ClaimedByAccountId = claimer;
                drop.ClaimedAtUnixSeconds = nowUnixSeconds;
                bucket.Revision++;
                drop.ZoneRevision = bucket.Revision;

                bucket.ActiveDrops.RemoveAt(idx);
                bucket.ClaimedTombstones[cleanDropId] = drop;
                TrimTombstonesLocked(bucket);

                return new GroundDropClaimResult
                {
                    Ok = true,
                    Failure = GroundDropClaimFailure.None,
                    Drop = drop.Clone()
                };
            }
        }

        /// <summary>
        /// Transação atômica pura C#: remove o item/pilha do <see cref="InventorySystem"/> e cria o drop no chão.
        /// Se o registro falhar por qualquer motivo, devolve o item ao inventário (zero perda, zero duplicação).
        /// </summary>
        public GroundDropCreateResult TryDiscardFromInventory(
            InventorySystem inventory,
            GroundDropCreateRequest request,
            double nowUnixSeconds)
        {
            if (inventory == null || request == null)
                return new GroundDropCreateResult { Ok = false, ErrorCode = "invalid_request", Message = "Inventário ou requisição inválida." };

            if (!WorldGroundDropZoneRules.CanDiscardItemToGround(request.ItemId, out string refusal, pt: true))
                return new GroundDropCreateResult { Ok = false, ErrorCode = "item_protected", Message = refusal };

            if (request.Quantity <= 0 || inventory.GetCount(request.ItemId, request.Quality) < request.Quantity)
                return new GroundDropCreateResult { Ok = false, ErrorCode = "insufficient_quantity", Message = "Quantidade insuficiente na mochila." };

            if (!inventory.RemoveItem(request.ItemId, request.Quantity, request.Quality))
                return new GroundDropCreateResult { Ok = false, ErrorCode = "remove_failed", Message = "Não foi possível remover o item da mochila." };

            GroundDropCreateResult created = TryCreateDrop(request, nowUnixSeconds);
            if (!created.Ok)
            {
                // Rollback seguro para nunca perder item
                inventory.TryAddItemWithReason(request.ItemId, request.Quantity, out _, request.Quality);
                return created;
            }

            return created;
        }

        /// <summary>
        /// Transação atômica pura C# de coleta do chão para o <see cref="InventorySystem"/>:
        /// verifica dono/TTL/alcance e só consome (claim) o drop se o inventário aceitar o item/peso/slots.
        /// Se a bolsa estiver cheia ou acima do peso, o item permanece seguro no chão!
        /// </summary>
        public GroundDropClaimResult TryPickupToInventory(
            InventorySystem inventory,
            string zoneInstanceId,
            string dropId,
            string claimerAccountId,
            double nowUnixSeconds,
            WorldDropPosition? claimerPosition = null,
            float? maxRangeMeters = null)
        {
            if (inventory == null)
            {
                return new GroundDropClaimResult
                {
                    Ok = false,
                    Failure = GroundDropClaimFailure.InvalidRequest,
                    Message = "Inventário indisponível."
                };
            }

            if (string.IsNullOrWhiteSpace(zoneInstanceId) || string.IsNullOrWhiteSpace(dropId) || string.IsNullOrWhiteSpace(claimerAccountId))
            {
                return new GroundDropClaimResult
                {
                    Ok = false,
                    Failure = GroundDropClaimFailure.InvalidRequest,
                    Message = "Parâmetros inválidos para coleta."
                };
            }

            string zoneId = zoneInstanceId.Trim();
            string cleanDropId = dropId.Trim();
            string claimer = claimerAccountId.Trim();

            lock (_syncRoot)
            {
                if (!_zones.TryGetValue(zoneId, out var bucket))
                    return new GroundDropClaimResult { Ok = false, Failure = GroundDropClaimFailure.NotFound, Message = "Item não encontrado." };

                if (bucket.ClaimedTombstones.ContainsKey(cleanDropId))
                    return new GroundDropClaimResult { Ok = false, Failure = GroundDropClaimFailure.AlreadyClaimed, Message = "Este item já foi coletado." };

                int idx = FindActiveIndexLocked(bucket, cleanDropId);
                if (idx < 0)
                    return new GroundDropClaimResult { Ok = false, Failure = GroundDropClaimFailure.NotFound, Message = "Item não está mais no chão." };

                GroundDropRecord drop = bucket.ActiveDrops[idx];

                if (drop.IsExpired(nowUnixSeconds))
                {
                    bucket.ActiveDrops.RemoveAt(idx);
                    bucket.Revision++;
                    return new GroundDropClaimResult { Ok = false, Failure = GroundDropClaimFailure.Expired, Message = "O item expirou." };
                }

                if (!drop.CanBePickedUpBy(claimer, nowUnixSeconds, out GroundDropClaimFailure fail, out double remProt))
                {
                    return new GroundDropClaimResult
                    {
                        Ok = false,
                        Failure = fail,
                        RemainingProtectionSeconds = remProt,
                        Message = double.IsInfinity(remProt)
                            ? "Item pertencente a instância privada de outro jogador."
                            : $"Item protegido por mais {Math.Ceiling(remProt)}s."
                    };
                }

                if (claimerPosition.HasValue && maxRangeMeters.HasValue && maxRangeMeters.Value > 0f)
                {
                    if (claimerPosition.Value.FlatDistanceTo(drop.Position) > maxRangeMeters.Value + 0.05f)
                    {
                        return new GroundDropClaimResult
                        {
                            Ok = false,
                            Failure = GroundDropClaimFailure.OutOfRange,
                            Message = "Aproxime-se mais para pegar este item."
                        };
                    }
                }

                if (!inventory.TryAddItemWithReason(drop.ItemId, drop.Quantity, out InventoryRejectReason rejectReason, drop.Quality))
                {
                    return new GroundDropClaimResult
                    {
                        Ok = false,
                        Failure = GroundDropClaimFailure.InventoryRejected,
                        InventoryRejectReason = rejectReason,
                        Drop = drop.Clone(),
                        Message = rejectReason == InventoryRejectReason.WeightExceeded
                            ? "Peso máximo excedido! O item permaneceu no chão."
                            : "Inventário cheio! O item permaneceu no chão."
                    };
                }

                drop.IsClaimed = true;
                drop.ClaimedByAccountId = claimer;
                drop.ClaimedAtUnixSeconds = nowUnixSeconds;
                bucket.Revision++;
                drop.ZoneRevision = bucket.Revision;

                bucket.ActiveDrops.RemoveAt(idx);
                bucket.ClaimedTombstones[cleanDropId] = drop;
                TrimTombstonesLocked(bucket);

                return new GroundDropClaimResult
                {
                    Ok = true,
                    Failure = GroundDropClaimFailure.None,
                    Drop = drop.Clone()
                };
            }
        }

        /// <summary>
        /// Limpa imediatamente TODOS os itens do chão de uma zona/mapa.
        /// </summary>
        public int ClearZoneDrops(string zoneInstanceId)
        {
            if (string.IsNullOrWhiteSpace(zoneInstanceId)) return 0;
            string zoneId = zoneInstanceId.Trim();

            lock (_syncRoot)
            {
                if (!_zones.TryGetValue(zoneId, out var bucket))
                    return 0;

                int cleared = bucket.ActiveDrops.Count;
                for (int i = 0; i < bucket.ActiveDrops.Count; i++)
                {
                    string idem = bucket.ActiveDrops[i].IdempotencyKey;
                    if (!string.IsNullOrEmpty(idem))
                        _idempotencyIndex.Remove(idem);
                }
                bucket.ActiveDrops.Clear();
                bucket.Revision++;
                return cleared;
            }
        }

        /// <summary>
        /// Regras oficiais de saída de mapa (Offline/Privado vs Online Compartilhado):
        /// - Instância privada/solo: limpa 100% dos itens da zona imediatamente.
        /// - Zona online compartilhada:
        ///   - Remove o jogador da presença da zona;
        ///   - Se a zona ficar sem nenhum jogador (0 presentes), limpa 100% dos itens imediatamente;
        ///   - Se ainda houver outros jogadores na zona, preserva os drops dos demais e aplica
        ///     <see cref="SharedLeavePolicy"/> aos drops de quem saiu (padrão: libera trava de dono).
        /// </summary>
        public ZoneLeaveCleanupResult HandlePlayerLeaveZone(
            string zoneInstanceId,
            string leavingAccountId,
            double nowUnixSeconds)
        {
            var result = new ZoneLeaveCleanupResult
            {
                ZoneInstanceId = zoneInstanceId?.Trim() ?? string.Empty,
                LeavingAccountId = leavingAccountId?.Trim() ?? string.Empty
            };

            if (string.IsNullOrWhiteSpace(result.ZoneInstanceId))
                return result;

            lock (_syncRoot)
            {
                if (!_zones.TryGetValue(result.ZoneInstanceId, out var bucket))
                    return result;

                PurgeExpiredLocked(bucket, nowUnixSeconds);

                result.WasPrivateInstance = bucket.IsPrivateInstance;
                if (!string.IsNullOrEmpty(result.LeavingAccountId))
                    bucket.ActivePlayers.Remove(result.LeavingAccountId);

                result.RemainingActivePlayers = bucket.ActivePlayers.Count;

                // Caso 1: Instância privada OU último jogador deixou uma zona pública compartilhada -> limpa tudo!
                if (bucket.IsPrivateInstance || bucket.ActivePlayers.Count == 0)
                {
                    for (int i = 0; i < bucket.ActiveDrops.Count; i++)
                    {
                        var d = bucket.ActiveDrops[i];
                        result.ClearedDropIds.Add(d.DropId);
                        if (!string.IsNullOrEmpty(d.IdempotencyKey))
                            _idempotencyIndex.Remove(d.IdempotencyKey);
                    }
                    result.ClearedDropCount = bucket.ActiveDrops.Count;
                    bucket.ActiveDrops.Clear();
                    bucket.Revision++;
                    result.ZoneFullyCleared = true;
                    return result;
                }

                // Caso 2: Zona online compartilhada ainda com outros jogadores presentes
                bool anyChanged = false;
                if (SharedLeavePolicy == SharedZoneLeavePolicy.ClearOwnerDropsImmediately)
                {
                    for (int i = bucket.ActiveDrops.Count - 1; i >= 0; i--)
                    {
                        var d = bucket.ActiveDrops[i];
                        if (!d.IsOwner(result.LeavingAccountId)) continue;
                        result.ClearedDropIds.Add(d.DropId);
                        if (!string.IsNullOrEmpty(d.IdempotencyKey))
                            _idempotencyIndex.Remove(d.IdempotencyKey);
                        bucket.ActiveDrops.RemoveAt(i);
                        anyChanged = true;
                    }
                    result.ClearedDropCount = result.ClearedDropIds.Count;
                }
                else
                {
                    for (int i = 0; i < bucket.ActiveDrops.Count; i++)
                    {
                        var d = bucket.ActiveDrops[i];
                        if (!d.IsOwner(result.LeavingAccountId)) continue;
                        if (!d.OwnerDepartedZone)
                        {
                            d.OwnerDepartedZone = true;
                            result.ReleasedDropIds.Add(d.DropId);
                            anyChanged = true;
                        }
                    }
                    result.ReleasedOwnershipCount = result.ReleasedDropIds.Count;
                }

                if (anyChanged)
                    bucket.Revision++;

                return result;
            }
        }

        /// <summary>
        /// Remove drops cujo <see cref="GroundDropRecord.MaxTtlSeconds"/> já venceu.
        /// </summary>
        public int PurgeExpiredDrops(double nowUnixSeconds, string zoneInstanceId = null)
        {
            lock (_syncRoot)
            {
                if (!string.IsNullOrWhiteSpace(zoneInstanceId))
                {
                    return _zones.TryGetValue(zoneInstanceId.Trim(), out var single)
                        ? PurgeExpiredLocked(single, nowUnixSeconds)
                        : 0;
                }

                int total = 0;
                foreach (var kv in _zones)
                    total += PurgeExpiredLocked(kv.Value, nowUnixSeconds);
                return total;
            }
        }

        /// <summary>
        /// Retorna um snapshot imutável (clonado) dos drops ativos e não expirados na zona.
        /// Em instâncias privadas, se <paramref name="viewerAccountId"/> for informado e não for o dono,
        /// os drops privados de outros jogadores não são expostos.
        /// </summary>
        public List<GroundDropRecord> GetActiveDrops(
            string zoneInstanceId,
            double nowUnixSeconds,
            string viewerAccountId = null)
        {
            var output = new List<GroundDropRecord>();
            if (string.IsNullOrWhiteSpace(zoneInstanceId))
                return output;

            lock (_syncRoot)
            {
                if (!_zones.TryGetValue(zoneInstanceId.Trim(), out var bucket))
                    return output;

                PurgeExpiredLocked(bucket, nowUnixSeconds);

                for (int i = 0; i < bucket.ActiveDrops.Count; i++)
                {
                    var d = bucket.ActiveDrops[i];
                    if (d.IsClaimed || d.IsExpired(nowUnixSeconds)) continue;
                    if (d.IsPrivateInstance && !string.IsNullOrWhiteSpace(viewerAccountId) && !d.IsOwner(viewerAccountId))
                        continue;
                    output.Add(d.Clone());
                }
            }
            return output;
        }

        public GroundDropRecord GetDrop(string zoneInstanceId, string dropId)
        {
            if (string.IsNullOrWhiteSpace(zoneInstanceId) || string.IsNullOrWhiteSpace(dropId))
                return null;
            lock (_syncRoot)
            {
                return FindDropLocked(zoneInstanceId.Trim(), dropId.Trim(), includeTombstones: false)?.Clone();
            }
        }

        /// <summary>
        /// Reconcilia o estado local da zona com um snapshot autoritativo recebido do servidor online.
        /// </summary>
        public void ApplyServerSnapshot(
            string zoneInstanceId,
            bool isPrivateInstance,
            long serverRevision,
            IList<GroundDropRecord> authoritativeDrops)
        {
            if (string.IsNullOrWhiteSpace(zoneInstanceId)) return;
            string zoneId = zoneInstanceId.Trim();

            lock (_syncRoot)
            {
                var bucket = GetOrCreateBucketLocked(zoneId, isPrivateInstance);
                bucket.IsPrivateInstance = isPrivateInstance;
                bucket.ActiveDrops.Clear();
                if (authoritativeDrops != null)
                {
                    for (int i = 0; i < authoritativeDrops.Count; i++)
                    {
                        var src = authoritativeDrops[i];
                        if (src == null || src.IsClaimed || string.IsNullOrWhiteSpace(src.DropId)) continue;
                        var copy = src.Clone();
                        copy.ZoneInstanceId = zoneId;
                        bucket.ActiveDrops.Add(copy);
                    }
                }
                if (serverRevision > bucket.Revision)
                    bucket.Revision = serverRevision;
            }
        }

        private static int FindActiveIndexLocked(ZoneBucket bucket, string dropId)
        {
            for (int i = 0; i < bucket.ActiveDrops.Count; i++)
            {
                if (string.Equals(bucket.ActiveDrops[i].DropId, dropId, StringComparison.OrdinalIgnoreCase))
                    return i;
            }
            return -1;
        }

        private GroundDropRecord FindDropLocked(string zoneId, string dropId, bool includeTombstones)
        {
            if (!_zones.TryGetValue(zoneId, out var bucket))
                return null;
            int idx = FindActiveIndexLocked(bucket, dropId);
            if (idx >= 0) return bucket.ActiveDrops[idx];
            if (includeTombstones && bucket.ClaimedTombstones.TryGetValue(dropId, out var t))
                return t;
            return null;
        }

        private int PurgeExpiredLocked(ZoneBucket bucket, double nowUnixSeconds)
        {
            int removed = 0;
            for (int i = bucket.ActiveDrops.Count - 1; i >= 0; i--)
            {
                if (bucket.ActiveDrops[i].IsExpired(nowUnixSeconds))
                {
                    string idem = bucket.ActiveDrops[i].IdempotencyKey;
                    if (!string.IsNullOrEmpty(idem))
                        _idempotencyIndex.Remove(idem);
                    bucket.ActiveDrops.RemoveAt(i);
                    removed++;
                }
            }
            if (removed > 0)
                bucket.Revision++;
            return removed;
        }

        private static int CountOwnerDropsLocked(ZoneBucket bucket, string ownerId)
        {
            int count = 0;
            for (int i = 0; i < bucket.ActiveDrops.Count; i++)
            {
                if (bucket.ActiveDrops[i].IsOwner(ownerId))
                    count++;
            }
            return count;
        }

        private bool EvictOldestOwnerDropLocked(ZoneBucket bucket, string ownerId)
        {
            for (int i = 0; i < bucket.ActiveDrops.Count; i++)
            {
                if (bucket.ActiveDrops[i].IsOwner(ownerId))
                {
                    string idem = bucket.ActiveDrops[i].IdempotencyKey;
                    if (!string.IsNullOrEmpty(idem))
                        _idempotencyIndex.Remove(idem);
                    bucket.ActiveDrops.RemoveAt(i);
                    return true;
                }
            }
            return false;
        }

        private static void TrimTombstonesLocked(ZoneBucket bucket)
        {
            const int MaxTombstones = 256;
            if (bucket.ClaimedTombstones.Count <= MaxTombstones) return;
            string oldestKey = null;
            double oldestTime = double.MaxValue;
            foreach (var kv in bucket.ClaimedTombstones)
            {
                if (kv.Value.ClaimedAtUnixSeconds < oldestTime)
                {
                    oldestTime = kv.Value.ClaimedAtUnixSeconds;
                    oldestKey = kv.Key;
                }
            }
            if (oldestKey != null)
                bucket.ClaimedTombstones.Remove(oldestKey);
        }
    }
}
