using System;
using System.Collections.Generic;
using System.Text;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Core.World;
using UnityEngine;

namespace PlanetDiscover.Presentation.ShipAlive
{
    /// <summary>
    /// Posiciona a tripulação recrutada nos postos da Nave-Mãe (MotherShipCrewStationCatalog), com idle, olhar,
    /// aterramento real, respeito à máscara caminhável e [F] Conversar (fala curta).
    /// </summary>
    public sealed class MotherShipCrewDirector
    {
        public sealed class PlacedCrew
        {
            public CrewStation Station;
            public GameObject Actor;
            public Vector2 ResolvedXZ;
            public bool Resolved;
            public float GroundDelta;
            public float YawDegrees;
        }

        private readonly GameObject _root;
        private readonly List<PlacedCrew> _placed = new List<PlacedCrew>();
        public IReadOnlyList<PlacedCrew> Placed => _placed;
        public GameObject Root => _root;

        public static float TargetHeightFor(CrewStation s)
        {
            if (s.IsDwarfFamily) return 1.32f;
            switch (s.MemberId)
            {
                case "party_valerius": return HeroRuntimeSpawnAndLocomotion.DefaultPartnerHeightMeters;
                case "party_angelica":
                case "party_rhea":
                case "party_nyra":
                case "party_selene": return HeroRuntimeSpawnAndLocomotion.DefaultFemaleHeightMeters;
                default: return HeroRuntimeSpawnAndLocomotion.DefaultMaleHeightMeters;
            }
        }

        public static bool IsRecruited(GameSession session, CrewStation s)
        {
            if (session == null || s == null || s.IsDwarfFamily) return false;

            // 1. Recrutamento real na História Principal (MainStory.RecruitedLegendaryIds)
            var recruitedLegendaries = session.MainStory != null ? session.MainStory.RecruitedLegendaryIds : null;
            if (recruitedLegendaries != null && !string.IsNullOrEmpty(s.ProfileId))
            {
                for (int i = 0; i < recruitedLegendaries.Count; i++)
                {
                    string rid = recruitedLegendaries[i];
                    if (string.IsNullOrEmpty(rid)) continue;
                    if (string.Equals(rid, s.ProfileId, StringComparison.OrdinalIgnoreCase))
                        return true;
                    // Os gêmeos Selene/Noxian são recrutados juntos sob o id "gemeos_anomalia"
                    if (string.Equals(rid, "gemeos_anomalia", StringComparison.OrdinalIgnoreCase)
                        && (string.Equals(s.ProfileId, "gemea_celeste", StringComparison.OrdinalIgnoreCase)
                            || string.Equals(s.ProfileId, "gemeo_abissal", StringComparison.OrdinalIgnoreCase)))
                        return true;
                }
            }

            // 2. Valerius Korr recrutado no Capítulo I (Khar-Dûn)
            if (string.Equals(s.MemberId, "party_valerius", StringComparison.OrdinalIgnoreCase)
                && session.Chapter01Trilogy != null
                && (session.Chapter01Trilogy.ValeriusKorrRecruited
                    || session.Chapter01Trilogy.IsPartyMember(PartyCompanionIds.ValeriusKorr)))
            {
                return true;
            }

            // 3. Unidade realmente presente no grupo da campanha (PlayerSquad / ReserveSquad — nunca o mock de arena session.Party!)
            if (IsInCampaignSquad(session.PlayerSquad, s) || IsInCampaignSquad(session.ReserveSquad, s))
                return true;

            return false;
        }

        private static bool IsInCampaignSquad(List<PlanetDiscover.Core.Combat.CombatUnitState> squad, CrewStation s)
        {
            if (squad == null || s == null) return false;
            for (int i = 0; i < squad.Count; i++)
            {
                var u = squad[i];
                if (u == null) continue;
                if (!string.IsNullOrEmpty(s.MemberId) && string.Equals(u.UnitId, s.MemberId, StringComparison.OrdinalIgnoreCase))
                    return true;
                if (!string.IsNullOrEmpty(s.ProfileId) && string.Equals(u.ArcanaClassId, s.ProfileId, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        public MotherShipCrewDirector(Transform parent, GameSession session, MotherShipInteriorRuntimeController ctrl, bool forceAll, StringBuilder log)
        {
            _root = new GameObject("ShipAlive_CrewStations");
            _root.transform.SetParent(parent, false);

            string controlledProfile = GameSettingsManager.ActiveCharacterProfileOverrideId;
            string controlledModel = GameSettingsManager.GetHeroModelResourcePath();
            bool dwarfPresent = forceAll || (session?.KoorDwarfMerchant != null && session.KoorDwarfMerchant.IsPresentInShipEngineRoom);
            var visible = MotherShipCrewStationCatalog.SelectVisible(MotherShipCrewStationCatalog.All(),
                s => forceAll || IsRecruited(session, s), forceAll ? null : controlledProfile, forceAll ? null : controlledModel, dwarfPresent);

            var occupied = new Dictionary<MotherShipDeckLevel, List<Vector2>>();
            foreach (var s in visible)
            {
                var nav = MotherShipInteriorGridData.GetNavBounds(s.Deck);
                var keepClear = KeepClearPoints(s.Deck);
                if (!occupied.TryGetValue(s.Deck, out var others)) { others = new List<Vector2>(); occupied[s.Deck] = others; }
                bool ok = CrewStationResolver.TryResolve(nav, s.DesiredXZ, keepClear, others, out var xz);
                var placed = new PlacedCrew { Station = s, ResolvedXZ = xz, Resolved = ok };
                if (!ok)
                {
                    log?.AppendLine($"CREW {s.MemberId} SEM POSTO VÁLIDO perto de {s.DesiredXZ} — não instanciado");
                    _placed.Add(placed);
                    continue;
                }
                others.Add(xz);
                placed.YawDegrees = MotherShipCrewStationCatalog.YawToward(xz, s.LookAtXZ);
                placed.Actor = SpawnActor(s, xz, placed.YawDegrees, nav.DefaultFloorY, out float delta);
                placed.GroundDelta = delta;
                _placed.Add(placed);
                if (placed.Actor != null && ctrl != null && !string.IsNullOrEmpty(s.TalkLine))
                {
                    ctrl.RegisterCrewTalkSpot("Crew_" + s.MemberId, s.Deck, new Vector3(xz.x, nav.DefaultFloorY, xz.y),
                        $"Conversar com {s.DisplayName}", s.DisplayName, s.TalkLine);
                }
                log?.AppendLine($"CREW {s.MemberId} deck={s.Deck} posto='{s.StationName}' desejado={s.DesiredXZ} resolvido={xz} yaw={placed.YawDegrees:F0} idle='{s.IdleClip}' chao={delta:F3} ator={(placed.Actor != null ? placed.Actor.name : "null")}");
            }
            RegisterBlockers(log);
        }

        public const string BlockerOwnerPrefix = "ShipAlive:";

        /// <summary>Seeds para validar caminhos: todos os sockets que não são props (spawn, elevador, triggers, interações) do deck.</summary>
        public static List<Vector3> PathSeeds(MotherShipDeckLevel deck)
        {
            var pts = new List<Vector3>();
            foreach (var sk in MotherShipInteriorGridData.GetAllSockets())
                if (sk.Deck == deck && sk.Category != "Prop3D") pts.Add(new Vector3(sk.X, 0f, sk.Z));
            return pts;
        }

        /// <summary>Registra a colisão (caixa ~cápsula) de cada tripulante na máscara de caminhada do deck; valida antes que nada fica preso.</summary>
        private void RegisterBlockers(StringBuilder log, IList<Vector3> extraWorld = null)
        {
            foreach (MotherShipDeckLevel deck in System.Enum.GetValues(typeof(MotherShipDeckLevel)))
            {
                var pts = new List<Vector3>();
                foreach (var pc in _placed) if (pc.Resolved && pc.Actor != null && pc.Station.Deck == deck) pts.Add(new Vector3(pc.ResolvedXZ.x, 0f, pc.ResolvedXZ.y));
                if (pts.Count == 0) continue;
                var nav = MotherShipInteriorGridData.GetNavBounds(deck);
                var samples = new List<Vector3>();
                CrewStationResolver.ValidatePathsStayOpen(nav, PathSeeds(deck), pts, CrewStationResolver.CrewBlockerHalfSize, out int sealedCells, out int seedsLost, 0.2f, samples);
                log?.AppendLine($"CREW blockers deck={deck} n={pts.Count} celulasIsoladas={sealedCells} sementesPerdidas={seedsLost} amostras=[{string.Join(" ", samples.ConvertAll(v => $"({v.x:F1},{v.z:F1})"))}]");
                foreach (var pt in pts)
                    MotherShipRuntimeBlockers.AddWorldDisc(deck, nav.OffsetX, BlockerOwnerPrefix + "crew", pt.x, pt.z, CrewStationResolver.CrewBlockerHalfSize);
            }
        }

        private static List<Vector2> KeepClearPoints(MotherShipDeckLevel deck)
        {
            var pts = new List<Vector2>();
            foreach (var s in MotherShipInteriorGridData.GetAllSockets())
            {
                if (s.Deck != deck) continue;
                if (s.Category == "Prop3D" || s.Category == "NPC") continue; // os props têm a própria colisão na máscara
                pts.Add(new Vector2(s.X, s.Z));
            }
            return pts;
        }

        private GameObject SpawnActor(CrewStation s, Vector2 xz, float yaw, float floorY, out float groundDelta)
        {
            groundDelta = 0f;
            var prefab = Resources.Load<GameObject>(s.ModelResourcePath);
            if (prefab == null) return null;
            var go = UnityEngine.Object.Instantiate(prefab, _root.transform);
            go.name = "Crew_" + s.MemberId;
            go.transform.position = new Vector3(xz.x, floorY, xz.y);
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = Vector3.one;
            AAAVisualMaterialUpgrader.UpgradeInstantiatedModel(go, s.ModelResourcePath);
            // NPCs de Khar-Dûn (família do Anão) vêm sem textura no FBX: aplica o PBR dedicado como o resto do jogo faz.
            KharDunMonsterVisuals.ApplyKharDunMonsterTexturesIfUntextured(go, s.ModelResourcePath);
            var staleLod = go.GetComponent<LODGroup>();
            if (staleLod != null) UnityEngine.Object.DestroyImmediate(staleLod);
            HeroRuntimeSpawnAndLocomotion.PrepareCharacterRenderersAndAnimator(go);
            HeroRuntimeSpawnAndLocomotion.ScaleUprightToTargetHeight(go.transform, TargetHeightFor(s));

            HeroAnimationController anim;
            if (!string.IsNullOrEmpty(s.ProfileId))
                anim = HeroRuntimeSpawnAndLocomotion.ConfigureExistingPartnerActor(go.transform, s.ProfileId, floorY, out _);
            else
                anim = HeroRuntimeSpawnAndLocomotion.AttachAmbientHumanoidAnimation(go, HeroMotionState.IdleOrStop, 0.3f, false, "npc_koor_dwarf_merchant");
            if (anim != null)
            {
                anim.UseUnscaledTime = false;
                float phaseOffset = 0.25f + Mathf.Abs(s.MemberId.GetHashCode() % 97) * 0.05f;
                // Usa o idle oficial da personalidade do personagem (ex.: Valerius Korr em pé com a lâmina, não agachado em guarda de combate).
                bool playedPersonality = !string.IsNullOrEmpty(s.ProfileId)
                    && anim.PlayPersonalityIdle(s.ProfileId, fullLayer: true, initialPoseSeconds: phaseOffset);
                if (!playedPersonality)
                    anim.PlayMenuShowcaseIdle(s.IdleClip, initialPoseSeconds: phaseOffset);
            }
            var animator = go.GetComponentInChildren<Animator>(true);
            if (animator != null) animator.Update(0f);
            // aterra os pés no piso do deck na pose do idle
            float foot = HeroRuntimeSpawnAndLocomotion.ComputeFootOffsetY(go.transform);
            go.transform.position = new Vector3(xz.x, floorY + foot, xz.y);
            groundDelta = HeroRuntimeSpawnAndLocomotion.ComputeGroundFootDelta(go.transform, floorY);
            return go;
        }
    }
}
