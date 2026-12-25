using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Characters;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;

namespace PlanetDiscover.Core.Story
{
    /// <summary>
    /// Regras puras (PlanetDiscover.Core, noEngineReferences) da troca de personagem controlado na Party via [TAB]:
    /// - Rotaciona o próximo membro VIVO da party para o índice 0 (`PlayerSquad[0]`, líder controlado),
    ///   empurrando o anterior para o fim da fila (em 2 personagens: Kael ↔ Valerius; em 3–5: ciclo circular A → B → C → A).
    /// - Resolve o retrato canônico (cutout / full) de qualquer membro da party (Avatar Customizado M01..F07,
    ///   Aliado Canônico Kael/Aelira, Valerius Korr, demais Heróis Lendários ou Classes Arcanas) para o cartão
    ///   principal no topo-esquerdo e para a barra lateral.
    /// - Calcula a curva parabólica suave do "Espírito da Câmera" voando do personagem anterior até o próximo.
    /// </summary>
    public static class PartyLeaderSwitchRules
    {
        public const float CameraSpiritGlideDurationSeconds = 0.42f;
        public const float CameraSpiritArcLiftMeters = 0.65f;
        public const float CameraSpiritZoomDipMeters = 1.45f;
        public const float PossessionArrivalRingDurationSeconds = 0.55f;

        /// <summary>Identifica se a unidade é o Aliado Canônico do Slot PT 2 (Kael ou Aelira).</summary>
        public static bool IsCanonicalAllyUnit(CombatUnitState unit, out bool allyIsFemale)
        {
            allyIsFemale = false;
            if (unit == null) return false;
            string uid = (unit.UnitId ?? string.Empty).Trim();
            bool isKaelId = string.Equals(uid, AvatarCustomizationData.CanonicalAllyUnitIdKael, StringComparison.OrdinalIgnoreCase);
            bool isAeliraId = string.Equals(uid, AvatarCustomizationData.CanonicalAllyUnitIdAelira, StringComparison.OrdinalIgnoreCase);
            if (!unit.IsCanonicalAlly && !isKaelId && !isAeliraId)
                return false;

            if (isAeliraId)
            {
                allyIsFemale = true;
                return true;
            }
            if (isKaelId)
            {
                allyIsFemale = false;
                return true;
            }

            string nm = (unit.Name ?? string.Empty).Trim();
            if (nm.IndexOf("aelira", StringComparison.OrdinalIgnoreCase) >= 0)
                allyIsFemale = true;
            else if (nm.IndexOf("kael", StringComparison.OrdinalIgnoreCase) >= 0)
                allyIsFemale = false;
            else if (!string.IsNullOrEmpty(unit.BodyPresetId) && unit.BodyPresetId.StartsWith("F", StringComparison.OrdinalIgnoreCase))
                allyIsFemale = true;
            return true;
        }

        /// <summary>
        /// Resolve o gênero efetivo de uma unidade específica da party sem deixar o gênero do
        /// protagonista/sessão (Journey.HeroIsFemale) vazar para aliados canônicos (Kael/Aelira) ou
        /// avatares customizados com preset próprio.
        /// </summary>
        public static bool ResolveUnitIsFemale(CombatUnitState unit, bool fallbackHeroIsFemale)
        {
            if (unit == null) return fallbackHeroIsFemale;
            if (IsCanonicalAllyUnit(unit, out bool allyFemale))
                return allyFemale;

            string preset = (unit.BodyPresetId ?? string.Empty).Trim();
            if (preset.StartsWith("F", StringComparison.OrdinalIgnoreCase))
                return true;
            if (preset.StartsWith("M", StringComparison.OrdinalIgnoreCase))
                return false;

            if (IsProtagonistUnit(unit))
            {
                string nm = (unit.Name ?? string.Empty).Trim();
                if (nm.IndexOf("aelira", StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
                if (nm.IndexOf("kael", StringComparison.OrdinalIgnoreCase) >= 0)
                    return false;
            }

            return fallbackHeroIsFemale;
        }

        /// <summary>
        /// Determina se a unidade pertence ao protagonista/avatar principal do jogador (Slot PT 1),
        /// diferenciando-o de Aliados Canônicos (PT 2: Kael/Aelira) e companheiros Lendários (Valerius Korr, Angelica Solis, etc.).
        /// </summary>
        public static bool IsProtagonistUnit(CombatUnitState unit)
        {
            if (unit == null) return false;
            if (IsCanonicalAllyUnit(unit, out _))
                return false;

            string uid = (unit.UnitId ?? string.Empty).Trim().ToLowerInvariant();
            if (uid == AvatarCustomizationData.AvatarLeaderUnitId)
                return true;

            if (!string.IsNullOrWhiteSpace(unit.BaseLineageId))
            {
                if (ClassSkillBarAndCooldownSystem.IsProtagonistClassName(unit.BaseLineageId))
                    return true;
                if (AetherChroniclesCatalog.GetLegendary(unit.BaseLineageId) != null)
                    return false;
                if (string.Equals(unit.BaseLineageId, SkillTreeSystem.CloneSoldierBaseLineageId, StringComparison.OrdinalIgnoreCase))
                    return false;
            }
            if (uid == "hero_lead" || uid == "hero_captain" || uid == "hero_main" || uid == "hero" || uid == "hero_01" || uid == "hero_player" || uid == "party_leader")
                return true;
            if (uid.StartsWith("party_", StringComparison.Ordinal) || uid.StartsWith("leg_", StringComparison.Ordinal))
                return false;
            if (string.Equals(uid, PartyCompanionIds.ValeriusKorr, StringComparison.OrdinalIgnoreCase))
                return false;
            if (!string.IsNullOrWhiteSpace(unit.ArcanaClassId) &&
                AetherChroniclesCatalog.GetLegendary(unit.ArcanaClassId) != null)
                return false;
            if (ClassSkillBarAndCooldownSystem.IsProtagonistClassName(unit.ArcanaClassId))
                return true;
            return false;
        }

        /// <summary>
        /// Rotaciona o próximo membro vivo da party para o índice 0 (`PlayerSquad[0]`).
        /// Retorna false se houver menos de 2 membros ou se nenhum outro membro estiver vivo.
        /// </summary>
        public static bool TryCycleNextAliveLeader(
            IList<CombatUnitState> playerSquad,
            out CombatUnitState previousLeader,
            out CombatUnitState newLeader,
            out int previousIndexOfNewLeader)
        {
            previousLeader = null;
            newLeader = null;
            previousIndexOfNewLeader = -1;

            if (playerSquad == null || playerSquad.Count < 2)
                return false;

            int nextAliveIdx = -1;
            for (int i = 1; i < playerSquad.Count; i++)
            {
                var cand = playerSquad[i];
                if (cand != null && !cand.IsDowned && cand.CurrentHp > 0)
                {
                    nextAliveIdx = i;
                    break;
                }
            }

            if (nextAliveIdx < 1)
                return false;

            previousLeader = playerSquad[0];
            newLeader = playerSquad[nextAliveIdx];
            previousIndexOfNewLeader = nextAliveIdx;

            // Rotação circular preservando a ordem exata da party (A -> B -> C -> A; em 2 membros: A <-> B)
            var rotated = new List<CombatUnitState>(playerSquad.Count);
            for (int offset = 0; offset < playerSquad.Count; offset++)
            {
                rotated.Add(playerSquad[(nextAliveIdx + offset) % playerSquad.Count]);
            }

            for (int i = 0; i < rotated.Count; i++)
                playerSquad[i] = rotated[i];

            SurvivalNeedsSystem.TransferLeaderNeedsOnSwap(previousLeader, newLeader);
            return true;
        }

        /// <summary>
        /// Card da IA do Grupo: promove o membro <paramref name="target"/> (vivo) a líder controlado (índice 0),
        /// girando a fila como o [TAB] faria (a ordem relativa dos demais é preservada). Já líder ou caído = false.
        /// </summary>
        public static bool TryPromoteAliveLeader(IList<CombatUnitState> playerSquad, CombatUnitState target, out CombatUnitState previousLeader)
        {
            previousLeader = null;
            if (playerSquad == null || playerSquad.Count < 2 || target == null)
                return false;
            int idx = -1;
            for (int i = 1; i < playerSquad.Count; i++)
                if (ReferenceEquals(playerSquad[i], target)) { idx = i; break; }
            if (idx < 1 || target.IsDowned || target.CurrentHp <= 0)
                return false;

            previousLeader = playerSquad[0];
            var rotated = new List<CombatUnitState>(playerSquad.Count);
            for (int offset = 0; offset < playerSquad.Count; offset++)
                rotated.Add(playerSquad[(idx + offset) % playerSquad.Count]);
            for (int i = 0; i < rotated.Count; i++)
                playerSquad[i] = rotated[i];

            SurvivalNeedsSystem.TransferLeaderNeedsOnSwap(previousLeader, target);
            return true;
        }

        /// <summary>Todos os companheiros de IA (todos os membros vivos ou não da party exceto o líder controlado), na ordem da fila.</summary>
        public static List<CombatUnitState> CompanionUnits(IList<CombatUnitState> playerSquad)
        {
            var list = new List<CombatUnitState>();
            if (playerSquad == null) return list;
            for (int i = 1; i < playerSquad.Count; i++)
                if (playerSquad[i] != null) list.Add(playerSquad[i]);
            return list;
        }

        private static bool MatchesAnyUnitId(CombatUnitState unit, string idA, string idB, string idC)
        {
            if (unit == null || string.IsNullOrEmpty(unit.UnitId)) return false;
            return (!string.IsNullOrEmpty(idA) && string.Equals(unit.UnitId, idA, StringComparison.OrdinalIgnoreCase))
                || (!string.IsNullOrEmpty(idB) && string.Equals(unit.UnitId, idB, StringComparison.OrdinalIgnoreCase))
                || (!string.IsNullOrEmpty(idC) && string.Equals(unit.UnitId, idC, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// Escolhe o próximo membro ativo de <paramref name="playerSquad"/> que ainda não possui corpo 3D em cena
        /// (ignora os UnitIds já ocupados por herói, parceiro ou acompanhante extra):
        /// 1) Prioriza qualquer aliado canônico ativo (Kael/Aelira — permanente, legado ou sazonal);
        /// 2) Em seguida o protagonista/Avatar customizado (ex.: save carregado com Kael ou Valerius como líder);
        /// 3) Por fim o primeiro outro membro ativo sem corpo.
        /// </summary>
        public static CombatUnitState ResolveMissingWorldBodyUnit(
            IList<CombatUnitState> playerSquad,
            string heroUnitId,
            string partnerUnitId,
            string extraUnitId)
        {
            if (playerSquad == null || playerSquad.Count == 0) return null;

            for (int i = 0; i < playerSquad.Count; i++)
            {
                var u = playerSquad[i];
                if (u == null || string.IsNullOrEmpty(u.UnitId)) continue;
                if (MatchesAnyUnitId(u, heroUnitId, partnerUnitId, extraUnitId)) continue;
                if (IsCanonicalAllyUnit(u, out _)) return u;
            }

            for (int i = 0; i < playerSquad.Count; i++)
            {
                var u = playerSquad[i];
                if (u == null || string.IsNullOrEmpty(u.UnitId)) continue;
                if (MatchesAnyUnitId(u, heroUnitId, partnerUnitId, extraUnitId)) continue;
                if (IsProtagonistUnit(u)) return u;
            }

            for (int i = 0; i < playerSquad.Count; i++)
            {
                var u = playerSquad[i];
                if (u == null || string.IsNullOrEmpty(u.UnitId)) continue;
                if (MatchesAnyUnitId(u, heroUnitId, partnerUnitId, extraUnitId)) continue;
                return u;
            }

            return null;
        }

        /// <summary>True se a unidade identificada por <paramref name="unitId"/> ainda existe no elenco ativo ou na Reserva.</summary>
        public static bool IsUnitInRoster(string unitId, IList<CombatUnitState> playerSquad, IList<CombatUnitState> reserveSquad)
        {
            if (string.IsNullOrEmpty(unitId)) return false;
            if (playerSquad != null)
            {
                for (int i = 0; i < playerSquad.Count; i++)
                {
                    var u = playerSquad[i];
                    if (u != null && string.Equals(u.UnitId, unitId, StringComparison.OrdinalIgnoreCase))
                        return true;
                }
            }
            if (reserveSquad != null)
            {
                for (int i = 0; i < reserveSquad.Count; i++)
                {
                    var u = reserveSquad[i];
                    if (u != null && string.Equals(u.UnitId, unitId, StringComparison.OrdinalIgnoreCase))
                        return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Resolve a chave de retrato canônica para o cartão principal (topo-esquerdo) ou barra lateral da party,
        /// garantindo que:
        /// 1) O Aliado Canônico (PT 2: Kael / Aelira) use SEMPRE seu retrato oficial próprio;
        /// 2) O Avatar Customizado (PT 1: hero_avatar) use SEMPRE a silhueta/retrato do corpo escolhido (M01..F07);
        /// 3) Protagonistas legados usem o retrato escolhido em Journey.HeroPortraitId;
        /// 4) Companheiros Lendários (Valerius Korr, Angelica, etc.) carreguem sua foto oficial real.
        /// </summary>
        public static string ResolvePortraitKeyForUnit(
            CombatUnitState unit,
            string protagonistPortraitId,
            bool heroIsFemale)
        {
            if (unit == null)
                return CharacterPortraitCatalog.SanitizePortraitId(protagonistPortraitId, heroIsFemale);

            // 1. Aliado Canônico (Slot PT 2: Kael ou Aelira) — retrato oficial próprio independente do Avatar PT 1
            if (IsCanonicalAllyUnit(unit, out bool allyFemale))
            {
                return "char_portrait_" + (allyFemale
                    ? CharacterPortraitCatalog.DefaultFemalePortraitId
                    : CharacterPortraitCatalog.DefaultMalePortraitId);
            }

            // 2. Avatar Customizado (Slot PT 1: hero_avatar) — SEMPRE usa o retrato do corpo escolhido (M01..F07)
            if (string.Equals(unit.UnitId, AvatarCustomizationData.AvatarLeaderUnitId, StringComparison.OrdinalIgnoreCase))
            {
                if (CharacterPortraitCatalog.TryExtractAvatarPresetId(unit.BodyPresetId, out string unitPreset))
                    return CharacterPortraitCatalog.AvatarPortraitPrefix + unitPreset;
                if (CharacterPortraitCatalog.TryExtractAvatarPresetId(protagonistPortraitId, out string sessPreset))
                    return CharacterPortraitCatalog.AvatarPortraitPrefix + sessPreset;
                return CharacterPortraitCatalog.AvatarPortraitIdForPreset(unit.BodyPresetId, heroIsFemale);
            }

            if (IsProtagonistUnit(unit))
            {
                // Se o jogador usa um Avatar customizado (avatar_M/F), nunca vaza esse retrato para um Kael/Aelira legado fora do slot hero_avatar
                if (CharacterPortraitCatalog.TryExtractAvatarPresetId(protagonistPortraitId, out string avatarPreset))
                {
                    string nm = (unit.Name ?? string.Empty).Trim();
                    if (nm.IndexOf("kael", StringComparison.OrdinalIgnoreCase) >= 0)
                        return "char_portrait_" + CharacterPortraitCatalog.DefaultMalePortraitId;
                    if (nm.IndexOf("aelira", StringComparison.OrdinalIgnoreCase) >= 0)
                        return "char_portrait_" + CharacterPortraitCatalog.DefaultFemalePortraitId;
                    return CharacterPortraitCatalog.AvatarPortraitPrefix + avatarPreset;
                }
                return CharacterPortraitCatalog.SanitizePortraitId(protagonistPortraitId, heroIsFemale);
            }

            string lineageOrClass = !string.IsNullOrWhiteSpace(unit.BaseLineageId)
                ? unit.BaseLineageId
                : unit.ArcanaClassId;

            string resolved = CharacterPortraitCatalog.ResolveForPartyMember(
                isLeader: false,
                memberId: unit.UnitId,
                unitId: unit.UnitId,
                displayName: unit.Name,
                classId: lineageOrClass);

            return !string.IsNullOrWhiteSpace(resolved)
                ? resolved
                : CharacterPortraitCatalog.SanitizePortraitId(protagonistPortraitId, heroIsFemale);
        }

        /// <summary>
        /// Papel curto (ícone da barra lateral: tank / healer / mage / dps) para qualquer unidade da party.
        /// </summary>
        public static string ResolveRoleIconForUnit(CombatUnitState unit)
        {
            if (unit == null) return "dps";
            if (IsProtagonistUnit(unit)) return "dps";

            string id = ((unit.UnitId ?? "") + " " + (unit.ArcanaClassId ?? "") + " " + (unit.Name ?? "")).ToLowerInvariant();
            if (id.Contains("valerius") || id.Contains("grao_arquiteto") || id.Contains("vanguarda") || id.Contains("paladina"))
                return "tank";
            if (id.Contains("angelica") || id.Contains("selene") || id.Contains("luminar") || id.Contains("bio_alquimista"))
                return "healer";
            if (id.Contains("nyra") || id.Contains("lucien") || id.Contains("arcanista") || id.Contains("oraculo") || id.Contains("arconte_eter"))
                return "mage";
            return "dps";
        }

        /// <summary>
        /// Avalia a trajetória suave do "Espírito da Câmera" entre dois pontos (EaseOutCubic + arco sutil).
        /// </summary>
        public static void EvaluateSpiritGlide(
            float normalizedTime,
            out float easedProgress,
            out float arcLiftMeters,
            out float zoomDipMeters)
        {
            float t = normalizedTime < 0f ? 0f : (normalizedTime > 1f ? 1f : normalizedTime);
            float inv = 1f - t;
            easedProgress = 1f - inv * inv * inv;
            float bell = (float)Math.Sin(t * Math.PI);
            arcLiftMeters = CameraSpiritArcLiftMeters * bell;
            zoomDipMeters = CameraSpiritZoomDipMeters * bell;
        }
    }
}
