using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;

namespace PlanetDiscover.Core.Story
{
    /// <summary>
    /// Regras puras (PlanetDiscover.Core, noEngineReferences) da troca de personagem controlado na Party via [TAB]:
    /// - Rotaciona o próximo membro VIVO da party para o índice 0 (`PlayerSquad[0]`, líder controlado),
    ///   empurrando o anterior para o fim da fila (em 2 personagens: Kael ↔ Valerius; em 3–5: ciclo circular A → B → C → A).
    /// - Resolve o retrato canônico (cutout / full) de qualquer membro da party (Protagonista, Valerius Korr,
    ///   demais Heróis Lendários ou Classes Arcanas) para o cartão principal no topo-esquerdo e para a barra lateral.
    /// - Calcula a curva parabólica suave do "Espírito da Câmera" voando do personagem anterior até o próximo.
    /// </summary>
    public static class PartyLeaderSwitchRules
    {
        public const float CameraSpiritGlideDurationSeconds = 0.42f;
        public const float CameraSpiritArcLiftMeters = 0.65f;
        public const float CameraSpiritZoomDipMeters = 1.45f;
        public const float PossessionArrivalRingDurationSeconds = 0.55f;

        /// <summary>
        /// Determina se a unidade pertence ao protagonista principal (Kael / Aelira), diferenciando-o de
        /// companheiros Lendários (Valerius Korr, Angelica Solis, Dante Ferros, etc.).
        /// </summary>
        public static bool IsProtagonistUnit(CombatUnitState unit)
        {
            if (unit == null) return false;
            if (!string.IsNullOrWhiteSpace(unit.BaseLineageId))
            {
                if (ClassSkillBarAndCooldownSystem.IsProtagonistClassName(unit.BaseLineageId))
                    return true;
                if (AetherChroniclesCatalog.GetLegendary(unit.BaseLineageId) != null)
                    return false;
                if (string.Equals(unit.BaseLineageId, SkillTreeSystem.CloneSoldierBaseLineageId, StringComparison.OrdinalIgnoreCase))
                    return false;
            }
            string uid = (unit.UnitId ?? string.Empty).Trim().ToLowerInvariant();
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

            return true;
        }

        /// <summary>
        /// Resolve a chave de retrato canônica para o cartão principal (topo-esquerdo) ou barra lateral da party,
        /// garantindo que o Protagonista use o retrato escolhido pelo jogador e companheiros (como Valerius Korr)
        /// carreguem automaticamente sua foto oficial real.
        /// </summary>
        public static string ResolvePortraitKeyForUnit(
            CombatUnitState unit,
            string protagonistPortraitId,
            bool heroIsFemale)
        {
            if (unit == null || IsProtagonistUnit(unit))
                return CharacterPortraitCatalog.SanitizePortraitId(protagonistPortraitId, heroIsFemale);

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
