using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation.Environment;
using PlanetDiscover.Presentation.Vfx;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    public sealed partial class KharDunWorldCombatController
    {
        private sealed partial class WorldEnemy
        {
            public KharDunCustomMonsterAnimator CustomAnim;
            public MonsterCombatProfile CustomProfile;
            public float CustomSkillCd = 4.0f;
            public float CustomSkill2Cd = 9.0f;
            public float CustomSkillTelegraphTimer = -1f;
            public MonsterSkillSpec PendingCustomSkill;
            public Vector3 PendingSkillTargetPos;
        }

        /// <summary>
        /// Garante que o ambiente dos biomas da 1ª fase (Oásis, Pedreira, Pináculos, Obelisco, Esporos),
        /// todos os novos monstros enviados pelo Mayke e o General Dragão de 3 Cabeças Lv. 7 na Pedreira
        /// sejam instanciados com seus FBX rigados e texturas PBR.
        /// </summary>
        private void EnsurePhase1CustomMonstersAndBiomesSpawned(GameObject socketsRoot)
        {
            if (_scene == null || _scene.SceneKind != KharDunSceneKind.CenarioA_CrateraDaNave || socketsRoot == null)
                return;

            var gridA = KharDunCenarioAGridData.Build();
            if (gridA != null)
            {
                if (KharDunPhase1BiomeEnvironmentBuilder.EnsureBuiltForCurrentScene(gridA))
                    _scene.RefreshPropNavigationBlocks();
            }

            // 1. Garante o socket + modelo do General Dragão de 3 Cabeças (Lv. 7) na Pedreira
            EnsureGeneralDragonQuarrySpawned(socketsRoot, gridA);

            // 1b. Garante em runtime os sockets de packs comuns da Zona A (caso a cena ainda não tenha sido re-assada)
            EnsureZoneACommonPackSocketsPresent(socketsRoot, gridA);

            // 2. Instancia modelos rigados para todos os sockets da Zona A cujo asset pertença ao MonsterSkillCatalog
            var existing = CollectEnemyVisualCandidates();
            foreach (Transform socket in socketsRoot.transform)
            {
                if (socket == null) continue;
                string suggested = _scene.ResolveSocketAssetId(socket.name);
                if (!MonsterSkillCatalog.TryGetProfile(suggested, out var profile) || !profile.IsPhase1) continue;
                if (profile.AssetId == MonsterSkillCatalog.GeneralDragonAssetId) continue;

                var prefab = Resources.Load<GameObject>(profile.ModelResourcePath);
                if (prefab == null) continue;

                Vector2 s2 = new Vector2(socket.position.x, socket.position.z);
                // Sockets de encontro da Cena A ficam a >= 4,53 m entre si; 3,6 m remove todos os
                // placeholders assados colados no mesmo socket sem afetar nenhum socket vizinho.
                const float ReplaceRadius = 3.6f;
                string socketSuffix = "_" + socket.name;
                bool alreadySpawned = false;
                for (int i = 0; i < existing.Length; i++)
                {
                    var t = existing[i];
                    if (t == null || _scene.IsHeroOrPartner(t)) continue;
                    float d = Vector2.Distance(new Vector2(t.position.x, t.position.z), s2);
                    if (d >= ReplaceRadius) continue;

                    bool isExactSocketMatch = t.name.EndsWith(socketSuffix, System.StringComparison.OrdinalIgnoreCase);
                    bool isLegacySameSpot = t.name.IndexOf("_Socket_", System.StringComparison.OrdinalIgnoreCase) < 0 && d < 1.8f;
                    if ((isExactSocketMatch || isLegacySameSpot) &&
                        t.name.IndexOf(profile.AssetId, System.StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        alreadySpawned = true;
                        continue;
                    }

                    // Nunca desativa mini-boss estratégico, inimigo já registrado/customizado
                    // ou visual instanciado para outro socket vizinho.
                    if (t.name.IndexOf("StrategicMiniBoss_", System.StringComparison.OrdinalIgnoreCase) >= 0) continue;
                    if (t.GetComponent<KharDunCustomMonsterAnimator>() != null) continue;
                    if (t.name.IndexOf("_Socket_", System.StringComparison.OrdinalIgnoreCase) >= 0 &&
                        !t.name.EndsWith(socketSuffix, System.StringComparison.OrdinalIgnoreCase))
                        continue;

                    bool isRegistered = false;
                    for (int j = 0; j < _enemies.Count; j++)
                    {
                        if (_enemies[j] != null && _enemies[j].T == t) { isRegistered = true; break; }
                    }
                    if (isRegistered) continue;

                    if (t.gameObject.activeSelf)
                        t.gameObject.SetActive(false);
                }
                if (alreadySpawned) continue;

                var inst = Instantiate(prefab, socket.position, socket.rotation);
                inst.name = profile.AssetId + "_" + socket.name;
                KharDunMonsterVisuals.ApplyKharDunMonsterTexturesIfUntextured(inst, profile.ModelResourcePath);
                HeroRuntimeSpawnAndLocomotion.ScaleUprightToTargetHeight(inst.transform, profile.TargetHeightMeters);
            }
        }

        private static void EnsureZoneACommonPackSocketsPresent(GameObject socketsRoot, KharDunCenarioAGridData gridA)
        {
            if (gridA == null || socketsRoot == null) return;

            var existingNames = new System.Collections.Generic.HashSet<string>(System.StringComparer.Ordinal);
            foreach (Transform child in socketsRoot.transform)
            {
                if (child != null && !string.IsNullOrEmpty(child.name))
                    existingNames.Add(child.name);
            }

            foreach (var s in gridA.Sockets)
            {
                if (s == null || s.Category != KharDunSocketCategory.EncounterEnemy || string.IsNullOrEmpty(s.Name))
                    continue;
                if (!s.Name.StartsWith(KharDunCenarioAGridData.ZoneAPackPrefix, System.StringComparison.Ordinal))
                    continue;
                if (!existingNames.Add(s.Name))
                    continue;

                float wx = KharDunCenarioAGridData.GridToWorldX(s.GridX);
                float wz = KharDunCenarioAGridData.GridToWorldZ(s.GridY);
                float wy = KharDunPhase1BiomeEnvironmentBuilder.SampleUnifiedGroundY(gridA, wx, wz);

                var go = new GameObject(s.Name);
                go.transform.SetParent(socketsRoot.transform, false);
                go.transform.position = new Vector3(wx, wy, wz);
                go.transform.rotation = Quaternion.Euler(0f, s.YawDegrees, 0f);
            }
        }

        private void EnsureGeneralDragonQuarrySpawned(GameObject socketsRoot, KharDunCenarioAGridData gridA)
        {
            Transform dragonSock = socketsRoot.transform.Find(MonsterSkillCatalog.GeneralDragonSocketName);
            if (dragonSock == null)
            {
                var def = gridA?.Sockets.Find(s => s.Name == MonsterSkillCatalog.GeneralDragonSocketName);
                int gx = def != null ? def.GridX : 53;
                int gy = def != null ? def.GridY : 37;
                float yaw = def != null ? def.YawDegrees : 270f;
                var go = new GameObject(MonsterSkillCatalog.GeneralDragonSocketName);
                go.transform.SetParent(socketsRoot.transform, false);
                go.transform.position = new Vector3(
                    KharDunCenarioAGridData.GridToWorldX(gx),
                    gridA != null ? gridA.GetWorldYAt(gx, gy) : 0.9f,
                    KharDunCenarioAGridData.GridToWorldZ(gy));
                go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                dragonSock = go.transform;
            }

            // Desativa qualquer malha estática assada na cena próxima ao socket da Pedreira para evitar duplicata ou estátua congelada;
            // o spawn vivo oficial acontece em SpawnStrategicMiniBossesIfCenarioA().
            Vector2 s2 = new Vector2(dragonSock.position.x, dragonSock.position.z);
            foreach (var r in FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (r == null) continue;
                for (Transform t = r.transform; t != null; t = t.parent)
                {
                    if (t.name.IndexOf("StrategicMiniBoss_", System.StringComparison.OrdinalIgnoreCase) >= 0)
                        break;
                    if (t.name.IndexOf(MonsterSkillCatalog.GeneralDragonAssetId, System.StringComparison.OrdinalIgnoreCase) >= 0 &&
                        Vector2.Distance(new Vector2(t.position.x, t.position.z), s2) < 9.0f)
                    {
                        t.gameObject.SetActive(false);
                        break;
                    }
                }
            }
        }

        private static void BindCustomMonsterProfile(WorldEnemy e, string visualName, string species, string suggestedAsset)
        {
            if (e == null) return;
            if (!MonsterSkillCatalog.TryGetProfile(suggestedAsset, out var p) &&
                !MonsterSkillCatalog.TryGetProfile(species, out p) &&
                !MonsterSkillCatalog.TryGetProfile(visualName, out p))
                return;

            e.CustomProfile = p;
            e.Name = p.DisplayName;
            e.SpeciesId = p.SpeciesId;
            e.MoveSpeed = p.MoveSpeed;
            e.AttackRange = Mathf.Max(2.5f, p.NormalHitRangeMeters);
            e.CustomSkillCd = p.PrimarySkill != null ? p.PrimarySkill.CooldownSeconds * 0.5f : 5f;
            e.CustomSkill2Cd = p.SecondarySkill != null ? p.SecondarySkill.CooldownSeconds * 0.65f : 10f;

            // General Dragão de 3 Cabeças (Lv. 7): status de General bem forte!
            if (p.IsGeneral && p.AssetId == MonsterSkillCatalog.GeneralDragonAssetId)
            {
                e.Level = PlanetDiscover.Core.Combat.MapDepthLevelRules.CenarioAGeneralDragonLevel;
                e.Rank = MonsterCombatRank.General;
                e.MaxHp = Mathf.Max(e.MaxHp, Mathf.RoundToInt(1650f * ProgressionBalanceCurve.MonsterHpScaleMultiplier));
                e.Hp = e.MaxHp;
                e.Atk = Mathf.Max(e.Atk, 68);
                e.Def = Mathf.Max(e.Def, 32);
            }
        }

        private static void ClearPendingCustomSkill(WorldEnemy e)
        {
            if (e == null) return;
            e.PendingCustomSkill = null;
            e.CustomSkillTelegraphTimer = -1f;
            e.PendingSkillTargetPos = Vector3.zero;
        }

        private static void CancelCustomMonsterSkill(WorldEnemy e)
        {
            if (e == null) return;
            ClearPendingCustomSkill(e);
            MonsterSkillVfxChoreographyController.CancelOwnerIfActive(e.T);
        }

        /// <summary>
        /// Executa a lógica real de skills dos monstros (1 skill para comuns, 2 skills para Generais) com
        /// telegrafia no chão, animação real de skill + coreografia corporal/ossos, VFX direcional e dano em área.
        /// Retorna true quando o monstro está telegrafando ou lançando sua skill neste frame.
        /// </summary>
        private bool TickCustomMonsterSkill(WorldEnemy e, Vector3 targetPos, float distToTarget, bool targetPartner, float dt)
        {
            if (e == null || e.T == null) return false;
            var profile = e.CustomProfile;
            if (profile == null || profile.PrimarySkill == null) return false;

            if (e.CustomSkillCd > 0f) e.CustomSkillCd = Mathf.Max(0f, e.CustomSkillCd - dt);
            if (profile.SecondarySkill != null && e.CustomSkill2Cd > 0f)
                e.CustomSkill2Cd = Mathf.Max(0f, e.CustomSkill2Cd - dt);

            if (IsCrowdControlled(e))
            {
                if (e.PendingCustomSkill != null) CancelCustomMonsterSkill(e);
                return false;
            }

            // Se já está telegrafando uma skill, aguarda o tempo de telegrafia e dispara o impacto
            if (e.PendingCustomSkill != null)
            {
                bool isSelfCentered = KharDunCustomMonsterClipRules.ResolveVfxDelivery(e.PendingCustomSkill) == MonsterSkillVfxDelivery.SelfShieldWard;
                if (!isSelfCentered && SafeAreaBlocksDamage(targetPartner))
                {
                    CancelCustomMonsterSkill(e);
                    return false;
                }

                FaceTowards(e, e.PendingSkillTargetPos, dt);
                e.CustomSkillTelegraphTimer -= dt;
                if (e.CustomSkillTelegraphTimer <= 0f)
                {
                    var skill = e.PendingCustomSkill;
                    Vector3 impactPos = e.PendingSkillTargetPos;
                    // Limpa apenas o estado pendente para preservar a fase de impacto do VFX recém-concluído
                    ClearPendingCustomSkill(e);
                    ResolveCustomMonsterSkillImpact(e, skill, impactPos, targetPartner);
                }
                return true;
            }

            if (e.AttackImpactTimer >= 0f) return false;

            // General prioriza Skill 2 quando pronta e em alcance; senão Skill 1
            MonsterSkillSpec chosen = null;
            bool isSecond = false;
            if (profile.SecondarySkill != null && e.CustomSkill2Cd <= 0f && distToTarget <= profile.SecondarySkill.RangeMeters)
            {
                chosen = profile.SecondarySkill;
                isSecond = true;
            }
            else if (e.CustomSkillCd <= 0f && distToTarget <= profile.PrimarySkill.RangeMeters)
            {
                chosen = profile.PrimarySkill;
            }

            if (chosen == null) return false;

            var delivery = KharDunCustomMonsterClipRules.ResolveVfxDelivery(chosen);
            bool isPureSelfDefense = delivery == MonsterSkillVfxDelivery.SelfShieldWard && chosen.DamageMultiplier <= 0f;
            Vector3 monsterGround = GroundAt(e);

            // Trava contra skills ofensivas através de paredes, desníveis altos ou contra alvo protegido em Área Segura
            if (!isPureSelfDefense)
            {
                Transform targetTransform = ResolveMonsterSkillTargetTransform(targetPos, targetPartner, out bool targetIsExtraAlly);
                bool inSafeArea = targetIsExtraAlly
                    ? (_safeAreaEnabled && SafeAreaRules.BlocksIncomingDamage(IsInSafeArea(targetPos)))
                    : SafeAreaBlocksDamage(targetPartner);
                Vector3 alignedTargetPos = targetIsExtraAlly && _scene != null
                    ? new Vector3(targetPos.x, targetPos.y - _scene.ExtraAllyFootOffsetY, targetPos.z)
                    : targetPos;
                if (inSafeArea) return false;
                if (Mathf.Abs(monsterGround.y - alignedTargetPos.y) > 3.5f) return false;
                if (!HasDirectAttackLineOfSight(e, monsterGround, alignedTargetPos, targetTransform)) return false;
            }

            e.PendingCustomSkill = chosen;
            e.PendingSkillTargetPos = targetPos;
            float telegraph = Mathf.Max(0.35f, chosen.TelegraphSeconds);
            e.CustomSkillTelegraphTimer = telegraph;
            if (isSecond) e.CustomSkill2Cd = chosen.CooldownSeconds;
            else e.CustomSkillCd = chosen.CooldownSeconds;
            e.AttackCd = Mathf.Max(e.AttackCd, telegraph + 0.55f);

            // Dispara coreografia VFX direcional AAA + animação real de Skill/Skill2 + movimento corporal por espécie!
            MonsterSkillVfxChoreographyController.Trigger(chosen, monsterGround, targetPos, e.Height, e.T);
            if (e.CustomAnim != null)
            {
                e.CustomAnim.CombatAlert = true;
                e.CustomAnim.PlaySkill(isSecond, telegraph);
            }
            else
                e.Crab?.PlayAttack();
            return true;
        }

        private Transform ResolveMonsterSkillTargetTransform(Vector3 targetPos, bool targetPartner, out bool isExtraAlly)
        {
            isExtraAlly = false;
            if (_scene == null) return null;
            if (targetPartner) return _scene.PartnerTransform;
            var extra = _scene.ExtraAllyTransform;
            var hero = _scene.HeroTransform;
            if (extra != null && extra.gameObject.activeInHierarchy)
            {
                float dExtra = FlatDist(targetPos, extra.position);
                float dHero = hero != null ? FlatDist(targetPos, hero.position) : float.MaxValue;
                if (dExtra <= 0.35f && dExtra < dHero)
                {
                    isExtraAlly = true;
                    return extra;
                }
            }
            return hero;
        }

        private void ResolveCustomMonsterSkillImpact(WorldEnemy e, MonsterSkillSpec skill, Vector3 impactPos, bool targetPartner)
        {
            if (e == null || skill == null || !IsAlive(e)) return;
            if (skill.DamageMultiplier <= 0f) return;

            var delivery = KharDunCustomMonsterClipRules.ResolveVfxDelivery(skill);
            bool isSelfCentered = delivery == MonsterSkillVfxDelivery.SelfShieldWard;
            bool checkLosFromMonster = isSelfCentered
                || delivery == MonsterSkillVfxDelivery.DirectionalBreathJet
                || delivery == MonsterSkillVfxDelivery.DashSlashTrail
                || delivery == MonsterSkillVfxDelivery.ProjectileVolley;

            float aoe = Mathf.Max(1.8f, skill.AoeRadiusMeters);
            int rawDmg = Mathf.Max(6, Mathf.RoundToInt(e.Atk * skill.DamageMultiplier));

            // Aplica dano ao Herói se ele não desviou da área telegrafada e não se escondeu atrás de obstáculo
            var heroAtImpact = Hero;
            var partner = PartnerUnit;
            Vector3 monsterGround = GroundAt(e);
            Vector3 fromPos = e.T != null ? e.T.position : impactPos;
            Vector3 areaCenter = isSelfCentered ? monsterGround : impactPos;
            Vector3 losOrigin = checkLosFromMonster ? monsterGround : impactPos;

            if (_heroDeathTimer <= 0f && heroAtImpact != null && !heroAtImpact.IsDowned && heroAtImpact.CurrentHp > 0)
            {
                Vector3 heroPos = HeroPos;
                float dHero = FlatDist(heroPos, areaCenter);
                Transform heroTransform = _scene != null ? _scene.HeroTransform : null;
                if (dHero <= aoe
                    && Mathf.Abs(heroPos.y - areaCenter.y) <= 3.0f
                    && HasClearAttackLineOfSight(losOrigin, heroPos, e.T, heroTransform))
                {
                    int finalDmg = Mathf.Max(4, rawDmg - Mathf.RoundToInt(heroAtImpact.EffectiveDef * 0.45f));
                    _incomingMonsterHit = null;
                    ApplyDamageToParty(heroAtImpact, isPartner: false, finalDmg, fromPos, hitStop: false, element: PlanetDiscover.Core.Combat.ElementType.Physical);
                }
            }

            // Aplica dano ao Parceiro se estiver na área da skill (evita duplo hit caso o líder tenha morrido e trocado de corpo no mesmo impacto)
            if (partner != null && !ReferenceEquals(partner, Hero) && !partner.IsDowned && partner.CurrentHp > 0 && _scene != null && _scene.PartnerTransform != null)
            {
                Transform partnerTransform = _scene.PartnerTransform;
                Vector3 partnerPos = partnerTransform.position;
                Vector3 partnerFeet = new Vector3(partnerPos.x, partnerPos.y - _scene.PartnerFootOffsetY, partnerPos.z);
                float dPart = FlatDist(partnerPos, areaCenter);
                if (dPart <= aoe
                    && Mathf.Abs(partnerFeet.y - areaCenter.y) <= 3.0f
                    && HasClearAttackLineOfSight(losOrigin, partnerFeet, e.T, partnerTransform))
                {
                    int finalDmg = Mathf.Max(4, rawDmg - Mathf.RoundToInt(partner.EffectiveDef * 0.45f));
                    _incomingMonsterHit = null;
                    ApplyDamageToParty(partner, isPartner: true, finalDmg, fromPos, hitStop: false, element: PlanetDiscover.Core.Combat.ElementType.Physical);
                }
            }

            // Aplica dano ao 3º membro (ExtraAlly) se estiver na área e em linha de visão livre
            var extraUnit = _scene != null ? _scene.ExtraAllyUnit : null;
            Transform extraTransform = _scene != null ? _scene.ExtraAllyTransform : null;
            if (extraUnit != null
                && !ReferenceEquals(extraUnit, Hero)
                && !ReferenceEquals(extraUnit, partner)
                && !extraUnit.IsDowned
                && extraUnit.CurrentHp > 0
                && extraTransform != null
                && extraTransform.gameObject.activeInHierarchy)
            {
                Vector3 extraPos = extraTransform.position;
                Vector3 extraFeet = new Vector3(extraPos.x, extraPos.y - _scene.ExtraAllyFootOffsetY, extraPos.z);
                float dExtra = FlatDist(extraPos, areaCenter);
                if (dExtra <= aoe
                    && Mathf.Abs(extraFeet.y - areaCenter.y) <= 3.0f
                    && HasClearAttackLineOfSight(losOrigin, extraFeet, e.T, extraTransform))
                {
                    int finalDmg = Mathf.Max(4, rawDmg - Mathf.RoundToInt(extraUnit.EffectiveDef * 0.45f));
                    _incomingMonsterHit = null;
                    ApplyDamageToParty(extraUnit, isPartner: false, finalDmg, fromPos, hitStop: false, element: PlanetDiscover.Core.Combat.ElementType.Physical);
                }
            }
        }
    }
}
