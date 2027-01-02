using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Navigation;
using PlanetDiscover.Core.Story;
using UnityEngine;

namespace PlanetDiscover.Presentation.Party
{
    /// <summary>
    /// Serviço único de acompanhantes: em toda troca de mapa, teleporte, load de save, saída de cutscene
    /// ou respawn, coloca o pet e o parceiro ao lado do herói num ponto navegável. Na Nave-Mãe o parceiro
    /// fica no posto fixo (<see cref="PlanetDiscover.Presentation.ShipAlive.MotherShipCrewDirector"/>);
    /// ao sair da nave o destino chama <see cref="KharDunSceneRuntimeController.NotifyCompanionsHeroRelocated"/>.
    /// </summary>
    public static class CompanionEscortService
    {
        public static readonly string[] KnownPartnerActorNames =
        {
            PartyCompanionDirector.ValeriusSceneNpcName,
            "Preview_Korr_Partner_B",
            "Preview_Korr_C",
            HeroRuntimeSpawnAndLocomotion.RuntimeValeriusPartnerName
        };

        public static Transform FindExistingPartnerActor(Transform alreadyAdopted)
        {
            if (alreadyAdopted != null) return alreadyAdopted;
            for (int i = 0; i < KnownPartnerActorNames.Length; i++)
            {
                var go = GameObject.Find(KnownPartnerActorNames[i]);
                if (go != null) return go.transform;
            }

            // Placeholders desativados (ex.: NPC do morro escondido após o recrutamento) — Find não os vê.
            var all = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < all.Length; i++)
            {
                var t = all[i];
                if (t == null) continue;
                for (int n = 0; n < KnownPartnerActorNames.Length; n++)
                {
                    if (!string.Equals(t.name, KnownPartnerActorNames[n], StringComparison.Ordinal)) continue;
                    if (!t.gameObject.activeInHierarchy) t.gameObject.SetActive(true);
                    return t;
                }
            }
            return null;
        }

        public static void ReleaseStationaryPoses(Transform actor)
        {
            if (actor == null) return;
            var kneel = actor.GetComponent<KneelingBladePoseDriver>()
                        ?? actor.GetComponentInChildren<KneelingBladePoseDriver>(true);
            if (kneel != null && kneel.IsReady) kneel.Release(destroyBlade: true);
            var lotus = actor.GetComponent<MeditationPoseDriver>()
                        ?? actor.GetComponentInChildren<MeditationPoseDriver>(true);
            lotus?.Release();
        }

        private static readonly List<NavPoint> PathBuffer = new List<NavPoint>(64);

        public static bool HasNavigablePath(WalkGridNavGraph nav, float fromX, float fromZ, float toX, float toZ)
        {
            if (nav == null) return true;
            if (!nav.WorldToCell(fromX, fromZ, out int ax, out int ay) ||
                !nav.WorldToCell(toX, toZ, out int bx, out int by))
                return false;
            if (nav.HasClearSegment(ax, ay, bx, by)) return true;
            PathBuffer.Clear();
            return nav.FindPathWorld(fromX, fromZ, toX, toZ, PathBuffer) && PathBuffer.Count > 0;
        }

        /// <summary>
        /// Coloca o parceiro atrás do herói, no chão andável mais próximo (nunca dentro de parede).
        /// </summary>
        public static bool PlacePartnerBesideHero(
            Transform hero,
            Transform partner,
            float partnerFootOffsetY,
            HeroRuntimeSpawnAndLocomotion.WalkableQuery walkable,
            Func<Vector3, float, float> sampleGroundY)
        {
            if (hero == null || partner == null) return false;
            CompanionEscortRules.ComputeEscortSlot(
                hero.position.x, hero.position.z, hero.forward.x, hero.forward.z, out float sx, out float sz);
            Vector3 desired = new Vector3(sx, hero.position.y, sz);
            Vector3 valid = desired;
            float gridY = hero.position.y;
            if (walkable != null)
                HeroRuntimeSpawnAndLocomotion.SnapToNearestWalkable(desired, walkable, out valid, out gridY);
            float y = sampleGroundY != null ? sampleGroundY(valid, gridY) : gridY;
            partner.position = new Vector3(valid.x, y + partnerFootOffsetY, valid.z);
            Vector3 face = hero.position - partner.position;
            face.y = 0f;
            if (face.sqrMagnitude > 0.0001f)
                partner.rotation = Quaternion.LookRotation(face.normalized, Vector3.up);
            return true;
        }

        /// <summary>
        /// Instancia qualquer membro ativo da party (Kael/Aelira, Avatar customizado, Valerius ou outro aliado)
        /// como ator 3D de mundo, aplicando modelo, perfil, altura, armadura modular (quando aplicável) e arma real equipada.
        /// </summary>
        public static GameObject SpawnRuntimeSquadMember(
            PlanetDiscover.Core.Combat.CombatUnitState unit,
            PlanetDiscover.Core.Characters.AvatarCustomizationData avatar,
            PlanetDiscover.Core.Items.WeaponEnchantProgressState weaponEnchants,
            bool fallbackHeroIsFemale,
            Vector3 position,
            float yawDegrees,
            Transform parent,
            float fallbackGroundY,
            out float footOffsetY,
            Transform ignoreOther = null)
        {
            footOffsetY = 0f;
            if (unit == null) return null;

            bool isCanonicalAlly = PartyLeaderSwitchRules.IsCanonicalAllyUnit(unit, out bool allyFemale);
            bool isMainHero = PartyLeaderSwitchRules.IsProtagonistUnit(unit);
            bool isCustomAvatar = CharacterActionProfileCatalog.IsCustomAvatarUnit(unit, avatar, isMainHero);
            bool isValerius = (!string.IsNullOrEmpty(unit.UnitId) && unit.UnitId.IndexOf("valerius", StringComparison.OrdinalIgnoreCase) >= 0)
                || string.Equals(unit.BaseLineageId, PartyCompanionIds.ValeriusLegendaryId, StringComparison.OrdinalIgnoreCase)
                || string.Equals(unit.ArcanaClassId, PartyCompanionIds.ValeriusLegendaryId, StringComparison.OrdinalIgnoreCase);

            CharacterActionProfileCatalog.ResolveStageModelAndProfileForUnit(
                unit, avatar, isMainHero: isMainHero, isFemaleHero: isCanonicalAlly ? allyFemale : fallbackHeroIsFemale,
                out string model, out string profile);

            bool unitIsFemale;
            float targetHeight;
            string objectName;
            if (isCanonicalAlly)
            {
                unitIsFemale = allyFemale;
                targetHeight = unitIsFemale ? HeroRuntimeSpawnAndLocomotion.DefaultFemaleHeightMeters : HeroRuntimeSpawnAndLocomotion.DefaultMaleHeightMeters;
                objectName = HeroRuntimeSpawnAndLocomotion.RuntimeProtagonistPartnerName;
            }
            else if (isCustomAvatar)
            {
                string preset = !string.IsNullOrWhiteSpace(unit.BodyPresetId)
                    ? unit.BodyPresetId
                    : (avatar != null ? avatar.BodyPresetId : null);
                unitIsFemale = !string.IsNullOrEmpty(preset)
                    ? preset.StartsWith("F", StringComparison.OrdinalIgnoreCase)
                    : (avatar != null ? avatar.IsFemale : fallbackHeroIsFemale);
                targetHeight = unitIsFemale ? 1.72f : 1.82f;
                objectName = HeroRuntimeSpawnAndLocomotion.RuntimeAvatarPartnerName;
            }
            else if (isValerius)
            {
                unitIsFemale = false;
                targetHeight = HeroRuntimeSpawnAndLocomotion.DefaultPartnerHeightMeters;
                objectName = HeroRuntimeSpawnAndLocomotion.RuntimeValeriusPartnerName;
            }
            else
            {
                unitIsFemale = CharacterIdlePersonalityCatalog.IsFemaleCharacterId(profile)
                    || CharacterIdlePersonalityCatalog.IsFemaleCharacterId(model);
                targetHeight = unitIsFemale ? HeroRuntimeSpawnAndLocomotion.DefaultFemaleHeightMeters : HeroRuntimeSpawnAndLocomotion.DefaultMaleHeightMeters;
                objectName = "Runtime_Partner_" + (string.IsNullOrWhiteSpace(unit.UnitId) ? "Ally" : unit.UnitId);
            }

            var go = HeroRuntimeSpawnAndLocomotion.SpawnRuntimePartnerActor(
                model,
                objectName,
                position,
                yawDegrees,
                parent,
                profile,
                fallbackGroundY,
                out footOffsetY,
                ignoreOther,
                targetHeight);
            if (go == null) return null;

            if (isCustomAvatar)
            {
                HeroRuntimeSpawnAndLocomotion.SyncModularAvatarEquipment(
                    go, unit, avatar, sourceModelResourcePath: model);
            }

            var wpn = go.GetComponent<CharacterWeaponAttachmentController>()
                ?? go.AddComponent<CharacterWeaponAttachmentController>();
            wpn.ApplyLoadoutForUnit(unit, profile, weaponEnchants);
            wpn.AllowAutoHolster = true;

            footOffsetY = HeroRuntimeSpawnAndLocomotion.ComputeFootOffsetY(go.transform);
            float groundY = HeroRuntimeSpawnAndLocomotion.SampleGroundY(go.transform.position, fallbackGroundY, go.transform, ignoreOther);
            go.transform.position = new Vector3(go.transform.position.x, groundY + footOffsetY, go.transform.position.z);
            return go;
        }

        /// <summary>
        /// Instancia o protagonista oficial (Kael/Aelira) como ator de mundo, com o modelo/perfil canônico dele
        /// (Hero_Male_Base/Hero_Female_Base + hero_prince_anu/hero_princess_anu).
        /// </summary>
        public static GameObject SpawnRuntimeProtagonist(
            PlanetDiscover.Core.Combat.CombatUnitState unit,
            PlanetDiscover.Core.Characters.AvatarCustomizationData avatar,
            Vector3 position,
            float yawDegrees,
            Transform parent,
            float fallbackGroundY,
            out float footOffsetY,
            Transform ignoreOther = null)
        {
            PartyLeaderSwitchRules.IsCanonicalAllyUnit(unit, out bool female);
            return SpawnRuntimeSquadMember(unit, avatar, null, female, position, yawDegrees, parent, fallbackGroundY, out footOffsetY, ignoreOther);
        }

        public static GameObject SpawnRuntimeValerius(
            Vector3 position,
            float yawDegrees,
            Transform parent,
            float fallbackGroundY,
            out float footOffsetY,
            Transform ignoreOther = null)
        {
            return HeroRuntimeSpawnAndLocomotion.SpawnRuntimePartnerActor(
                HeroRuntimeSpawnAndLocomotion.ValeriusModelResourcePath,
                HeroRuntimeSpawnAndLocomotion.RuntimeValeriusPartnerName,
                position,
                yawDegrees,
                parent,
                PartyCompanionIds.ValeriusLegendaryId,
                fallbackGroundY,
                out footOffsetY,
                ignoreOther);
        }
    }
}
