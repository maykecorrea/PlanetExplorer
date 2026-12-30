using System;
using System.Collections.Generic;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation.Audio;
using PlanetDiscover.Presentation.Combat;
using PlanetDiscover.Presentation.UI;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Lógica exclusiva em tempo real (3D) de TODAS as 21 habilidades da Raiz do Clone (Sol, Vazio e Eterno):
    /// - O Caminho do Sol: Cura com luz solar + limpeza de debuffs, Coroa Solar flamejante 10s (aura de dano/Queimadura),
    ///   Julgamento Radiante híbrido (Cone ofensivo + Cegueira + Cura de luz na party) e Supernova Central AoE gigante (5 ondas + Stun/Burn + Cura/Regen).
    /// - O Caminho do Vazio: Invocação 3D real de Espectro do Vazio (persegue e conjura poderes sombrios autonomamente por 12s),
    ///   Névoa Pestilenta (Veneno + Presságio + zona tóxica 4.5s), Maldição do Abismo (triplo debuff + 15% dreno de vida),
    ///   Chuva de Meteoros Sombrios 3D, Buraco Negro Gravitacional 3D (puxa fisicamente os monstros para o centro + pulsos) e
    ///   Eclipse Supremo AoE (Buraco Negro colossal + Meteoros + 2 Espectros + Veneno/Presságio/Stun).
    /// - O Caminho do Eterno: Pulso de Aceleração (Haste + reduz 4s de recarga de todas as skills!), Campo de Desaceleração (Slow → Stop),
    ///   Dobra da Realidade (teleporte espacial + Pós-Imagem explosiva na origem!), Fratura do Espaço-Tempo (feixe + Eco Temporal retardado ×2!),
    ///   Reversão Quântica (+35% HP, +25% MP, limpa debuffs, Protect + Haste) e Colapso da Realidade Eterna AoE (Stop global + 5 ondas ×2 + Haste + -6s recarga!).
    /// </summary>
    public sealed partial class KharDunWorldCombatController
    {
        private sealed class ActiveVoidSpecter
        {
            public Vector3 Pos;
            public float Remaining;
            public float AttackCd;
            public float PowerMult;
            public int ShotCount;
            public bool IsAscended;
            public ClonePathWorldEffectsController.VoidSpecterVisualHandle Visual;
        }

        private sealed class ActiveBlackHoleVortex
        {
            public Vector3 Center;
            public float Radius;
            public float PullSpeed;
            public float Remaining;
            public float PulseTimer;
            public float PowerMult;
            public string SkillId;
            public bool IsUltimate;
        }

        private sealed class ActiveToxicMistZone
        {
            public Vector3 Center;
            public float Radius;
            public float Remaining;
            public float TickTimer;
            public float PowerMult;
        }

        private readonly List<ActiveVoidSpecter> _voidSpecters = new List<ActiveVoidSpecter>(4);
        private readonly List<ActiveBlackHoleVortex> _blackHoles = new List<ActiveBlackHoleVortex>(3);
        private readonly List<ActiveToxicMistZone> _toxicMistZones = new List<ActiveToxicMistZone>(3);
        private VoidSpecterSummonDirector _voidSpecterDirector;
        private VoidSpecterHostAdapter _voidSpecterAdapter;
        private readonly Dictionary<WorldEnemy, int> _voidSpecterTargetIds = new Dictionary<WorldEnemy, int>(32);
        private readonly Dictionary<int, WorldEnemy> _voidSpecterTargetsById = new Dictionary<int, WorldEnemy>(32);
        private readonly List<int> _voidSpecterPruneIds = new List<int>(16);
        private readonly List<WorldEnemy> _voidSpecterSplashBuffer = new List<WorldEnemy>(16);
        private int _nextVoidSpecterTargetId = 1;
        private float _solarCrownRemaining;
        private float _solarCrownTickTimer;
        private float _solarCrownPowerMult = 1.38f;
        private int _lastReportedVoidSpecterCount;

        // =========================================================================
        // 1. SUPORTES EXCLUSIVOS (Sol: Alvorada/Coroa | Vazio: Espectro | Eterno: Aceleração/Reversão)
        // =========================================================================
        /// <summary>Retorna true se a skill de suporte da Raiz do Clone consumiu toda a lógica exclusiva.</summary>
        private void TriggerVanguardAegisFortressRich(Vector3 center, float radiusMeters)
        {
            var allies = new List<PlanetDiscover.Presentation.Vfx.VanguardSkillsChoreographyController.AegisUnitBindInfo>(4);
            if (_scene != null && _scene.PartnerTransform != null && FlatDist(center, _scene.PartnerTransform.position) <= 14.0f)
                allies.Add(new PlanetDiscover.Presentation.Vfx.VanguardSkillsChoreographyController.AegisUnitBindInfo(_scene.PartnerTransform, _scene.PartnerTransform.position));
            if (_scene != null && _scene.ExtraAllyTransform != null && FlatDist(center, _scene.ExtraAllyTransform.position) <= 14.0f)
                allies.Add(new PlanetDiscover.Presentation.Vfx.VanguardSkillsChoreographyController.AegisUnitBindInfo(_scene.ExtraAllyTransform, _scene.ExtraAllyTransform.position));

            var taunted = new List<PlanetDiscover.Presentation.Vfx.VanguardSkillsChoreographyController.AegisUnitBindInfo>(12);
            for (int ei = -1; ei < _enemies.Count; ei++)
            {
                var foe = ei < 0 ? _boss : _enemies[ei];
                if (!IsAlive(foe) || IsCharmedEnemy(foe)) continue;
                Vector3 ep = EnemyPos(foe);
                if (FlatDist(center, ep) <= radiusMeters + 1.2f)
                    taunted.Add(new PlanetDiscover.Presentation.Vfx.VanguardSkillsChoreographyController.AegisUnitBindInfo(foe.T, ep));
            }

            PlanetDiscover.Presentation.Vfx.VanguardSkillsChoreographyController.TriggerAegisFortress(
                center, radiusMeters, _scene != null ? _scene.CurrentHeroGroundY : center.y,
                _scene != null ? _scene.HeroTransform : null, allies, taunted);
        }

        private List<PlanetDiscover.Presentation.Vfx.VoidPathSkillsChoreographyController.VoidAffectedEnemy> CollectVoidAffectedEnemies(Vector3 center, float radiusMeters)
        {
            var list = new List<PlanetDiscover.Presentation.Vfx.VoidPathSkillsChoreographyController.VoidAffectedEnemy>(12);
            for (int ei = -1; ei < _enemies.Count; ei++)
            {
                var foe = ei < 0 ? _boss : _enemies[ei];
                if (!IsAlive(foe) || IsCharmedEnemy(foe)) continue;
                Vector3 ep = EnemyPos(foe);
                if (FlatDist(center, ep) <= radiusMeters)
                    list.Add(new PlanetDiscover.Presentation.Vfx.VoidPathSkillsChoreographyController.VoidAffectedEnemy(foe.T, ep));
            }
            return list;
        }

        private void ForEachActiveSquadAllyInRange(float radiusMeters, bool includeHero, Action<CombatUnitState, Transform> action)
        {
            if (action == null) return;
            Vector3 hp = HeroPos;
            var visited = new List<CombatUnitState>(4);

            void TryVisit(CombatUnitState u, Transform tr)
            {
                if (u == null || u.IsDowned || u.CurrentHp <= 0) return;
                for (int i = 0; i < visited.Count; i++)
                    if (ReferenceEquals(visited[i], u)) return;
                if (!ReferenceEquals(u, Hero))
                {
                    if (tr == null || !tr.gameObject.activeInHierarchy) return;
                    if (Vector3.Distance(tr.position, hp) >= radiusMeters) return;
                }
                visited.Add(u);
                action(u, tr);
            }

            if (includeHero)
                TryVisit(Hero, _scene != null ? _scene.HeroTransform : null);
            TryVisit(PartnerUnit, _scene != null ? _scene.PartnerTransform : null);
            if (_scene != null)
                TryVisit(_scene.ExtraAllyUnit, _scene.ExtraAllyTransform);
        }

        private bool TryApplyClonePathSupportSkill(ClassSkillBarSlotData s)
        {
            if (s == null || string.IsNullOrEmpty(s.SkillId))
                return false;

            if (string.Equals(s.SkillId, PlanetDiscover.Presentation.Vfx.VanguardSkillsChoreographyController.AegisFortressId, StringComparison.OrdinalIgnoreCase))
            {
                TriggerVanguardAegisFortressRich(HeroPos, 6.2f);
                return false; // mantém ApplySupportSkillStatuses (Protect + Shell) e toast padrão
            }

            if (!ClonePathCatalog.IsClonePathSkill(s.SkillId))
                return false;

            var hero = Hero;
            if (hero == null || _heroDeathTimer > 0f) return true;
            string sid = s.SkillId.ToLowerInvariant();

            switch (sid)
            {
                case ClonePathCatalog.SolBencaoAlvorada:
                {
                    ApplySupportSkillStatuses(s);
                    int heal = Mathf.Max(1, Mathf.RoundToInt(hero.MaxHp * 0.32f * HeroHealPower(s)));
                    float regenSec = MapStatusRules.ResolveDurationSeconds(s.SkillId, StatusEffectType.Regen);
                    ForEachActiveSquadAllyInRange(PartyStatusRadiusMeters, includeHero: true, (ally, tr) =>
                    {
                        RemoveNegativeStatuses(ally);
                        HealUnit(ally, heal, tr);
                        if (!ReferenceEquals(ally, hero) && !ReferenceEquals(ally, PartnerUnit) && ally.Statuses != null && regenSec > 0f)
                        {
                            MapStatusRules.ApplyOrRefresh(ally.Statuses, StatusEffectType.Regen, regenSec);
                            BindStatusVfx(tr, ally);
                            if (tr != null) StatusPopup(tr.position, StatusEffectType.Regen, 2.0f);
                        }
                    });
                    SkillWorldVfx.Impact(HeroPos + Vector3.up * 0.5f, _scene.CurrentHeroGroundY, new Color(1f, 0.94f, 0.52f), new Color(0.38f, 1f, 0.72f), 1.45f, 3.6f, 1f);
                    _scene.Toast($"✦ Bênção da Alvorada: +{heal} HP · Regen · Purificado!");
                    return true;
                }

                case ClonePathCatalog.SolMantoSolar:
                {
                    ApplySupportSkillStatuses(s); // Protect (-33% dano)
                    _solarCrownRemaining = 10f;
                    _solarCrownTickTimer = 0.25f;
                    _solarCrownPowerMult = Mathf.Max(1.0f, s.PowerMultiplier);
                    PlanetDiscover.Presentation.Vfx.HeroSignatureSkillVfx.TryPlayPartySolarCrown(
                        _scene.HeroTransform,
                        _scene.PartnerTransform,
                        _scene.ExtraAllyTransform);
                    if (_scene.HeroTransform != null)
                        FloatingDamageNumberSystem.Spawn(_scene.HeroTransform.position + Vector3.up * 2.15f, 0, DamagePopupKind.Status, false, false, "✦ COROA SOLAR (10s)");
                    _scene.Toast("✦ Manto da Coroa Solar: Protect + Coroa de Fogo na Party (10s)!");
                    return true;
                }

                case ClonePathCatalog.VazInvocarEspectro:
                {
                    Vector3 heroFeet = GetVoidSpecterHeroFeetPos();
                    Vector3 fwd = GetVoidSpecterHeroForward();
                    Vector3 spawnPos = ResolveWalkableSpecterSpawnPos(heroFeet, heroFeet + fwd * 1.8f);
                    float duration = VoidSpecterSummonRules.ResolveDurationForUnit(hero, s.SkillId);
                    float effPower = VoidSpecterSummonRules.ComputeEffectivePowerMultiplier(hero, s.PowerMultiplier, s.SkillId);
                    bool isAscended = hero.IsSkillTranscended(s.SkillId);

                    PlanetDiscover.Presentation.Vfx.VoidPathSkillsChoreographyController.Trigger(
                        ClonePathCatalog.VazInvocarEspectro, heroFeet, spawnPos, spawnPos.y, _scene.HeroTransform);
                    PlanetDiscover.Presentation.Vfx.SkillMultiStageChoreographyDirector.TriggerSkillChoreography(
                        ClonePathCatalog.VazInvocarEspectro, heroFeet, spawnPos, spawnPos.y, isAscended);

                    SpawnVoidSpecterEntity(spawnPos, duration, effPower, isAscended, triggerPortalChoreography: false, playSpawnSfx: true);

                    GameLanguage lang = Session != null ? Session.ActiveLanguage : GameSettingsManager.CurrentLanguage;
                    _scene.Toast(LocalizationCatalog.T(
                        $"Espectro do Vazio invocado por {duration:0}s!",
                        $"Void Specter summoned for {duration:0}s!",
                        lang));
                    return true;
                }

                case ClonePathCatalog.EtePulsoAceleracao:
                {
                    ApplySupportSkillStatuses(s); // Haste (+50% velocidade)
                    RefundOtherHeroCooldowns(hero, s.SkillId, 4.0f);
                    if (_scene.HeroTransform != null)
                        FloatingDamageNumberSystem.Spawn(_scene.HeroTransform.position + Vector3.up * 2.2f, 0, DamagePopupKind.Status, true, false, "✦ -4s RECARGA!");
                    PlanetDiscover.Presentation.Vfx.TemporalSkillsChoreographyController.Trigger(
                        ClonePathCatalog.EtePulsoAceleracao, HeroPos, HeroPos, _scene.CurrentHeroGroundY, _scene.HeroTransform);
                    _scene.Toast("✦ Pulso de Aceleração: Haste + -4s nas recargas!");
                    return true;
                }

                case ClonePathCatalog.EteReversaoQuantica:
                {
                    RemoveNegativeStatuses(hero);
                    ApplyPartyStatus(s.SkillId, StatusEffectType.Haste);
                    ApplyPartyStatus(s.SkillId, StatusEffectType.Protect);
                    int healHp = Mathf.Max(1, Mathf.RoundToInt(hero.MaxHp * 0.35f * HeroHealPower(s)));
                    int restoreMp = Mathf.Max(5, Mathf.RoundToInt(hero.MaxMp * 0.25f));
                    HealUnit(hero, healHp, _scene.HeroTransform);
                    hero.CurrentMp = Math.Min(hero.MaxMp, hero.CurrentMp + restoreMp);
                    float hasteSec = MapStatusRules.ResolveDurationSeconds(s.SkillId, StatusEffectType.Haste);
                    float protectSec = MapStatusRules.ResolveDurationSeconds(s.SkillId, StatusEffectType.Protect);
                    int allyHeal = Mathf.Max(1, healHp / 2);
                    ForEachActiveSquadAllyInRange(PartyStatusRadiusMeters, includeHero: false, (ally, tr) =>
                    {
                        RemoveNegativeStatuses(ally);
                        HealUnit(ally, allyHeal, tr);
                        if (!ReferenceEquals(ally, PartnerUnit) && ally.Statuses != null)
                        {
                            if (hasteSec > 0f) MapStatusRules.ApplyOrRefresh(ally.Statuses, StatusEffectType.Haste, hasteSec);
                            if (protectSec > 0f) MapStatusRules.ApplyOrRefresh(ally.Statuses, StatusEffectType.Protect, protectSec);
                            BindStatusVfx(tr, ally);
                            if (tr != null) StatusPopup(tr.position, StatusEffectType.Haste, 2.0f);
                        }
                    });
                    if (Application.isPlaying)
                        PlanetDiscover.Presentation.Vfx.TemporalSkillsChoreographyController.Trigger(
                            ClonePathCatalog.EteReversaoQuantica, HeroPos, HeroPos, _scene.CurrentHeroGroundY, _scene.HeroTransform);
                    if (_scene.HeroTransform != null)
                        FloatingDamageNumberSystem.Spawn(_scene.HeroTransform.position + Vector3.up * 2.25f, 0, DamagePopupKind.Status, true, false, $"✦ +{restoreMp} MP · REVERSÃO!");
                    _scene.Toast($"✦ Reversão Quântica: +{healHp} HP · +{restoreMp} MP · Protect & Haste!");
                    return true;
                }
            }

            return false;
        }

        // =========================================================================
        // 2. GANCHOS DE CONJURAÇÃO OFENSIVA & ULTIMATES AoE (TODOS OS 3 CAMINHOS)
        // =========================================================================
        private void OnClonePathOffensiveCastStarted(ClassSkillBarSlotData s, SkillDeliverySpec d, Vector3 casterPos, Vector3 targetOrCenter, Vector3 forwardDir, float impactDelay)
        {
            if (s == null || string.IsNullOrEmpty(s.SkillId))
                return;

            // Coreografia AAA exclusiva da árvore Vanguarda (Vanguard)
            if (PlanetDiscover.Presentation.Vfx.VanguardSkillsChoreographyController.IsVanguardChoreographySkill(s.SkillId))
            {
                if (string.Equals(s.SkillId, PlanetDiscover.Presentation.Vfx.VanguardSkillsChoreographyController.SeismicCataclysmId, StringComparison.OrdinalIgnoreCase))
                {
                    Vector3 center = targetOrCenter;
                    float rad = d != null && d.RadiusMeters > 0f ? d.RadiusMeters : 5.2f;
                    var knocked = new List<PlanetDiscover.Presentation.Vfx.VanguardSkillsChoreographyController.SeismicKnockbackEnemy>(12);
                    var hitFoes = new List<WorldEnemy>(12);
                    var hitDirs = new List<Vector3>(12);

                    for (int ei = -1; ei < _enemies.Count; ei++)
                    {
                        var foe = ei < 0 ? _boss : _enemies[ei];
                        if (!IsAlive(foe) || IsCharmedEnemy(foe)) continue;
                        Vector3 ep = EnemyPos(foe);
                        if (FlatDist(center, ep) <= rad + 0.55f)
                        {
                            Vector3 away = new Vector3(ep.x - center.x, 0f, ep.z - center.z);
                            if (away.sqrMagnitude < 0.0001f)
                                away = forwardDir.sqrMagnitude > 0.0001f ? new Vector3(forwardDir.x, 0f, forwardDir.z) : Vector3.forward;
                            away.Normalize();
                            float pushDist = foe.IsBoss ? 0.85f : (foe.Rank == PlanetDiscover.Core.Monsters.MonsterCombatRank.General ? 1.55f : 2.35f);
                            knocked.Add(new PlanetDiscover.Presentation.Vfx.VanguardSkillsChoreographyController.SeismicKnockbackEnemy(
                                foe.T, ep, away, pushDist));
                            hitFoes.Add(foe);
                            hitDirs.Add(away);
                        }
                    }

                    PlanetDiscover.Presentation.Vfx.VanguardSkillsChoreographyController.TriggerSeismicCataclysm(
                        casterPos, center, rad, _scene.CurrentHeroGroundY, _scene.HeroTransform, knocked);

                    float kbDelay = Mathf.Max(0.05f, impactDelay);
                    _pendingHits.Add(new PendingHit
                    {
                        Timer = kbDelay,
                        Apply = () =>
                        {
                            if (_heroDeathTimer > 0f) return;
                            HD2DCameraRig.TriggerGlobalMicroShake(0.36f, 0.22f);
                            for (int i = 0; i < hitFoes.Count; i++)
                            {
                                var foe = hitFoes[i];
                                if (!IsAlive(foe) || foe.IsBoss) continue;
                                float impulse = foe.Rank == PlanetDiscover.Core.Monsters.MonsterCombatRank.General ? 1.15f : 2.10f;
                                foe.Knockback += hitDirs[i] * impulse;
                            }
                        }
                    });
                }
                else if (string.Equals(s.SkillId, PlanetDiscover.Presentation.Vfx.VanguardSkillsChoreographyController.AegisFortressId, StringComparison.OrdinalIgnoreCase))
                {
                    float rad = d != null && d.RadiusMeters > 0f ? d.RadiusMeters : 6.2f;
                    TriggerVanguardAegisFortressRich(targetOrCenter, rad);
                }
                else
                {
                    PlanetDiscover.Presentation.Vfx.VanguardSkillsChoreographyController.Trigger(
                        s.SkillId, casterPos, targetOrCenter, _scene != null ? _scene.CurrentHeroGroundY : casterPos.y,
                        _scene != null ? _scene.HeroTransform : null);
                }
                return;
            }

            if (!ClonePathCatalog.IsClonePathSkill(s.SkillId))
                return;

            string sid = s.SkillId.ToLowerInvariant();
            float delay = Mathf.Max(0.05f, impactDelay);

            switch (sid)
            {
                case ClonePathCatalog.SolJulgamentoRadiante:
                {
                    // Híbrida ofensiva + cura solar na party no instante do impacto do cone!
                    var slot = s;
                    _pendingHits.Add(new PendingHit
                    {
                        Timer = delay,
                        Apply = () =>
                        {
                            var hero = Hero;
                            if (hero == null || _heroDeathTimer > 0f) return;
                            int heal = Mathf.Max(1, Mathf.RoundToInt(hero.MaxHp * 0.18f * HeroHealPower(slot)));
                            ForEachActiveSquadAllyInRange(PartyStatusRadiusMeters, includeHero: true, (ally, tr) => HealUnit(ally, heal, tr));
                        }
                    });
                    break;
                }

                case ClonePathCatalog.SolSupernovaEterna:
                {
                    // ULTIMATE AoE SOL: Domo Supernova 7.2m + Cura de Luz + Regen na Party + Queimadura extra!
                    var slot = s;
                    Vector3 center = targetOrCenter;
                    float rad = d != null && d.RadiusMeters > 0f ? d.RadiusMeters : 7.2f;
                    _scene.Toast("SUPERNOVA DO SOL CENTRAL LIBERADA!");
                    _pendingHits.Add(new PendingHit
                    {
                        Timer = delay,
                        Apply = () =>
                        {
                            if (_heroDeathTimer > 0f) return;
                            ClonePathWorldEffectsController.SpawnSupernovaDomeVisual(center, rad);
                            HD2DCameraRig.TriggerGlobalMicroShake(0.56f, 0.36f);
                            var hero = Hero;
                            if (hero != null)
                            {
                                int heal = Mathf.Max(1, Mathf.RoundToInt(hero.MaxHp * 0.28f * HeroHealPower(slot)));
                                ApplyPartyStatus(slot.SkillId, StatusEffectType.Regen);
                                float regenSec = MapStatusRules.ResolveDurationSeconds(slot.SkillId, StatusEffectType.Regen);
                                ForEachActiveSquadAllyInRange(PartyStatusRadiusMeters, includeHero: true, (ally, tr) =>
                                {
                                    HealUnit(ally, heal, tr);
                                    if (!ReferenceEquals(ally, hero) && !ReferenceEquals(ally, PartnerUnit) && ally.Statuses != null && regenSec > 0f)
                                    {
                                        MapStatusRules.ApplyOrRefresh(ally.Statuses, StatusEffectType.Regen, regenSec);
                                        BindStatusVfx(tr, ally);
                                        if (tr != null) StatusPopup(tr.position, StatusEffectType.Regen, 2.0f);
                                    }
                                });
                            }
                        }
                    });
                    break;
                }

                case ClonePathCatalog.VazNevoaVenenosa:
                {
                    // Zona tóxica persistente de 4.5s no ponto mirado!
                    Vector3 center = targetOrCenter;
                    float rad = d != null && d.RadiusMeters > 0f ? d.RadiusMeters : 4.0f;
                    float pwr = Mathf.Max(0.4f, s.PowerMultiplier * 0.34f);
                    float groundY = _scene != null ? _scene.CurrentHeroGroundY : center.y;
                    var affected = CollectVoidAffectedEnemies(center, rad + 1.2f);
                    PlanetDiscover.Presentation.Vfx.VoidPathSkillsChoreographyController.TriggerPlagueMist(
                        casterPos, center, rad, groundY, affected);
                    _pendingHits.Add(new PendingHit
                    {
                        Timer = delay,
                        Apply = () =>
                        {
                            if (_heroDeathTimer > 0f) return;
                            _toxicMistZones.Add(new ActiveToxicMistZone
                            {
                                Center = center,
                                Radius = rad,
                                Remaining = 4.5f,
                                TickTimer = 1.1f,
                                PowerMult = pwr
                            });
                        }
                    });
                    break;
                }

                case ClonePathCatalog.VazMaldicaoAbissal:
                {
                    float rad = d != null && d.RadiusMeters > 0f ? d.RadiusMeters : 4.4f;
                    float groundY = _scene != null ? _scene.CurrentHeroGroundY : targetOrCenter.y;
                    var cursedEnemies = CollectVoidAffectedEnemies(targetOrCenter, rad + 1.2f);
                    PlanetDiscover.Presentation.Vfx.VoidPathSkillsChoreographyController.TriggerAbyssalCurse(
                        casterPos, targetOrCenter, rad, groundY, _scene?.HeroTransform, cursedEnemies);
                    break;
                }

                case ClonePathCatalog.VazChuvaMeteoros:
                {
                    // Coreografia e ondas de meteoros pertencem exclusivamente ao VoidPathSkillsChoreographyController.
                    Vector3 center = targetOrCenter;
                    float rad = d != null && d.RadiusMeters > 0f ? d.RadiusMeters : 4.8f;
                    float groundY = _scene != null ? _scene.CurrentHeroGroundY : center.y;
                    PlanetDiscover.Presentation.Vfx.VoidPathSkillsChoreographyController.TriggerDarkMeteorRain(
                        casterPos, center, rad, groundY);
                    break;
                }

                case ClonePathCatalog.VazBuracoNegro:
                {
                    // Vórtice Gravitacional 3D por 4.2s puxando inimigos para o centro!
                    Vector3 center = targetOrCenter;
                    float rad = d != null && d.RadiusMeters > 0f ? d.RadiusMeters : 5.6f;
                    float pwr = Mathf.Max(0.55f, s.PowerMultiplier * 0.36f);
                    float groundY = _scene != null ? _scene.CurrentHeroGroundY : center.y;
                    PlanetDiscover.Presentation.Vfx.VoidPathSkillsChoreographyController.Trigger(
                        ClonePathCatalog.VazBuracoNegro, casterPos, targetOrCenter, groundY, _scene?.HeroTransform);
                    _pendingHits.Add(new PendingHit
                    {
                        Timer = delay,
                        Apply = () =>
                        {
                            if (_heroDeathTimer > 0f) return;
                            SpawnBlackHoleVortex(center, rad, 4.2f, pullSpeed: 4.8f, pwr, ClonePathCatalog.VazBuracoNegro, isUltimate: false);
                        }
                    });
                    break;
                }

                case ClonePathCatalog.VazColapsoApocalipse:
                {
                    // ULTIMATE AoE VAZIO: VFX de meteoros, singularidade e NotifyVoidEclipseMeteor pertencem ao VoidPathSkillsChoreographyController.
                    Vector3 center = targetOrCenter;
                    float rad = d != null && d.RadiusMeters > 0f ? d.RadiusMeters : 7.5f;
                    float pwr = Mathf.Max(0.8f, s.PowerMultiplier * 0.35f);
                    float groundY = _scene != null ? _scene.CurrentHeroGroundY : center.y;
                    var affectedEnemies = CollectVoidAffectedEnemies(center, rad + 1.2f);
                    PlanetDiscover.Presentation.Vfx.VoidPathSkillsChoreographyController.TriggerSupremeEclipse(
                        casterPos, center, rad, groundY, _scene?.HeroTransform, affectedEnemies);
                    _scene.Toast("ECLIPSE DO BURACO NEGRO SUPREMO!");
                    _pendingHits.Add(new PendingHit
                    {
                        Timer = delay,
                        Apply = () =>
                        {
                            if (_heroDeathTimer > 0f) return;
                            HD2DCameraRig.TriggerGlobalMicroShake(0.60f, 0.42f);
                            SpawnBlackHoleVortex(center, rad, 5.0f, pullSpeed: 6.4f, pwr, ClonePathCatalog.VazColapsoApocalipse, isUltimate: true);
                            bool ultAscended = Hero != null && (Hero.IsSkillTranscended(ClonePathCatalog.VazColapsoApocalipse) || Hero.IsSkillTranscended(ClonePathCatalog.VazInvocarEspectro));
                            float ultDur = VoidSpecterSummonRules.ResolveDurationSeconds(ultAscended);
                            float ultPower = VoidSpecterSummonRules.ComputeEffectivePowerMultiplier(Hero, 1.35f, ClonePathCatalog.VazInvocarEspectro);
                            Vector3 rightPos = ResolveWalkableSpecterSpawnPos(center, center + Vector3.right * 1.9f);
                            Vector3 leftPos = ResolveWalkableSpecterSpawnPos(center, center - Vector3.right * 1.9f);
                            SpawnVoidSpecterEntity(rightPos, ultDur, ultPower, ultAscended, triggerPortalChoreography: false, playSpawnSfx: false);
                            SpawnVoidSpecterEntity(leftPos, ultDur, ultPower, ultAscended, triggerPortalChoreography: false, playSpawnSfx: false);
                        }
                    });
                    break;
                }

                case ClonePathCatalog.EteCampoEstase:
                {
                    Vector3 center = targetOrCenter;
                    float rad = d != null && d.RadiusMeters > 0f ? d.RadiusMeters : 4.0f;
                    _pendingHits.Add(new PendingHit
                    {
                        Timer = delay,
                        Apply = () =>
                        {
                            if (_heroDeathTimer > 0f) return;
                            PlanetDiscover.Presentation.Vfx.TemporalSkillsChoreographyController.Trigger(
                                ClonePathCatalog.EteCampoEstase, HeroPos, center, center.y, null);
                        }
                    });
                    break;
                }

                case ClonePathCatalog.EteDobraRealidade:
                {
                    // Pós-Imagem espacial na origem que explode em área 0.38s após a dobra!
                    Vector3 originPos = new Vector3(casterPos.x, _scene.CurrentHeroGroundY, casterPos.z);
                    float rad = d != null && d.RadiusMeters > 0f ? d.RadiusMeters : 3.2f;
                    var slot = s;
                    PlanetDiscover.Presentation.Vfx.TemporalSkillsChoreographyController.Trigger(
                        ClonePathCatalog.EteDobraRealidade, originPos, targetOrCenter, targetOrCenter.y, null);
                    _pendingHits.Add(new PendingHit
                    {
                        Timer = delay + 0.32f,
                        Apply = () =>
                        {
                            if (_heroDeathTimer > 0f) return;
                            SkillWorldVfx.Impact(originPos + Vector3.up * 0.5f, originPos.y, new Color(0.42f, 0.94f, 1f), new Color(0.76f, 0.48f, 1f), 1.45f, rad, 1f);
                            CollectSkillCandidates();
                            SkillDeliveryRules.ResolveAreaHits(originPos, rad, _skillPos, _skillBody, SkillLineClear, _skillHits);
                            if (_skillHits.Count > 0)
                            {
                                var hitList = new List<WorldEnemy>(_skillHits.Count);
                                foreach (int idx in _skillHits) hitList.Add(_skillCands[idx]);
                                _suppressSkillFeedback = true;
                                try
                                {
                                    foreach (var foe in hitList)
                                    {
                                        if (!IsAlive(foe)) continue;
                                        PerformHeroStrike(foe, slot.PowerMultiplier * 0.72f, true, ElementType.Cosmic, false, slot.SkillId);
                                    }
                                }
                                finally { _suppressSkillFeedback = false; }
                            }
                        }
                    });
                    break;
                }

                case ClonePathCatalog.EteFraturaEspaco:
                {
                    // Eco Temporal Retardado (0.65s depois na mesma linha, com dano dobrado em Slow/Stop!)
                    var slot = s;
                    var spec = d;
                    Vector3 lineOrigin = new Vector3(casterPos.x, _scene.CurrentHeroGroundY, casterPos.z);
                    Vector3 lineDir = forwardDir.sqrMagnitude > 0.001f ? forwardDir.normalized : Vector3.forward;
                    float corridorRange = spec != null && spec.RangeMeters > 0.5f ? spec.RangeMeters : 7.0f;
                    PlanetDiscover.Presentation.Vfx.TemporalSkillsChoreographyController.Trigger(
                        ClonePathCatalog.EteFraturaEspaco, lineOrigin, lineOrigin + lineDir * corridorRange, lineOrigin.y, null);
                    _pendingHits.Add(new PendingHit
                    {
                        Timer = delay + 0.65f,
                        Apply = () =>
                        {
                            if (_heroDeathTimer > 0f) return;
                            Vector3 end = ClampPointToClearLine(lineOrigin, lineOrigin + lineDir * spec.RangeMeters);
                            float len = SkillDeliveryRules.FlatDistance(lineOrigin, end);
                            ShowLineTelegraph(slot.SkillId, lineOrigin, end, spec.HalfWidthMeters, 0.24f, true);
                            SkillWorldVfx.Impact((lineOrigin + end) * 0.5f + Vector3.up * 0.6f, lineOrigin.y, new Color(0.76f, 0.46f, 1f), new Color(0.32f, 0.94f, 1f), 1.45f, 2.2f, 0.9f);
                            CollectSkillCandidates();
                            SkillDeliveryRules.ResolveLineHits(lineOrigin, lineDir, len, spec.HalfWidthMeters, _skillPos, _skillBody, SkillLineClear, _skillHits);
                            if (_skillHits.Count > 0)
                            {
                                var hitList = new List<WorldEnemy>(_skillHits.Count);
                                foreach (int idx in _skillHits) hitList.Add(_skillCands[idx]);
                                _suppressSkillFeedback = true;
                                try
                                {
                                    foreach (var foe in hitList)
                                    {
                                        if (!IsAlive(foe)) continue;
                                        var foeStatus = EnemyStatus(foe, false);
                                        if (foeStatus != null && (MapStatusRules.Has(foeStatus.Statuses, StatusEffectType.Slow) || MapStatusRules.Has(foeStatus.Statuses, StatusEffectType.Stop)))
                                            PlanetDiscover.Presentation.Vfx.TemporalSkillsChoreographyController.PlayStasisShatterSynergy(EnemyPos(foe));
                                        float mult = SkillPowerAgainst(slot, foe) * 0.65f;
                                        PerformHeroStrike(foe, mult, true, ElementType.Cosmic, false, slot.SkillId);
                                    }
                                }
                                finally { _suppressSkillFeedback = false; }
                            }
                        }
                    });
                    break;
                }

                case ClonePathCatalog.EteJuizoEternidade:
                {
                    // ULTIMATE AoE ETERNO — Colapso Eterno da Realidade:
                    // Coreografia AAA em 4 Atos (Eclipse + Stop 3.5s/5.0s + 5 Ondas + Quebra Estase 2x + Kit Screen-Space + Haste 5s + -6s CD!)
                    var slot = s;
                    Vector3 center = targetOrCenter;
                    float rad = d != null && d.RadiusMeters > 0f ? d.RadiusMeters : 7.5f;
                    _scene.Toast("✦ COLAPSO ETERNO DA REALIDADE!");

                    // Coleta todos os inimigos vivos dentro do raio da Ultimate + flag de Estase (Slow/Stop)
                    var collapseTargets = new List<PlanetDiscover.Presentation.Vfx.TemporalSkillsChoreographyController.CollapseAffectedEnemy>(12);
                    for (int ei = -1; ei < _enemies.Count; ei++)
                    {
                        var foe = ei < 0 ? _boss : _enemies[ei];
                        if (!IsAlive(foe) || IsCharmedEnemy(foe)) continue;
                        Vector3 ep = EnemyPos(foe);
                        if (FlatDist(center, ep) <= rad + 0.6f)
                        {
                            var st = EnemyStatus(foe, false);
                            bool inStasis = st != null && (MapStatusRules.Has(st.Statuses, StatusEffectType.Slow) || MapStatusRules.Has(st.Statuses, StatusEffectType.Stop));
                            collapseTargets.Add(new PlanetDiscover.Presentation.Vfx.TemporalSkillsChoreographyController.CollapseAffectedEnemy(
                                foe.T, ep, inStasis, inStasis ? 5.0f : 3.5f));
                        }
                    }

                    PlanetDiscover.Presentation.Vfx.TemporalSkillsChoreographyController.TriggerEternalCollapse(
                        casterPos, center, rad, _scene.CurrentHeroGroundY, _scene.HeroTransform, collapseTargets);

                    _pendingHits.Add(new PendingHit
                    {
                        Timer = delay,
                        Apply = () =>
                        {
                            if (_heroDeathTimer > 0f) return;
                            HD2DCameraRig.TriggerGlobalMicroShake(0.58f, 0.38f);
                            var hero = Hero;
                            if (hero != null)
                            {
                                ApplyPartyStatus(slot.SkillId, StatusEffectType.Haste);
                                RefundOtherHeroCooldowns(hero, slot.SkillId, 6.0f);
                                if (_scene.HeroTransform != null)
                                    FloatingDamageNumberSystem.Spawn(_scene.HeroTransform.position + Vector3.up * 2.3f, 0, DamagePopupKind.Status, true, false, "✦ HASTE · -6s CD!");
                            }
                        }
                    });
                    break;
                }
            }
        }

        // =========================================================================
        // 3. EFEITOS SECUNDÁRIOS POR ACERTO (Multi-Debuffs, Siphon de Vida, Burn extra)
        // =========================================================================
        private void OnClonePathEnemyHitEffects(string skillId, WorldEnemy e, int dealtDamage)
        {
            if (string.IsNullOrEmpty(skillId) || e == null || !IsAlive(e) || !ClonePathCatalog.IsClonePathSkill(skillId))
                return;

            string sid = skillId.ToLowerInvariant();
            var rank = RankOf(e);

            switch (sid)
            {
                case ClonePathCatalog.SolSupernovaEterna:
                {
                    // Além de Stun, garante Queimadura Solar em todos atingidos!
                    float burnSec = MapStatusRules.ResolveDurationFor(skillId, StatusEffectType.Burn, rank);
                    if (burnSec > 0f)
                    {
                        var u = EnemyStatus(e, true);
                        MapStatusRules.ApplyOrRefresh(u.Statuses, StatusEffectType.Burn, burnSec);
                    }
                    break;
                }

                case ClonePathCatalog.VazNevoaVenenosa:
                {
                    // Além de Poison, aplica Presságio (-25% DEF Física/Mágica)!
                    float omenSec = MapStatusRules.ResolveDurationFor(skillId, StatusEffectType.Pressagio, rank);
                    if (omenSec > 0f)
                    {
                        var u = EnemyStatus(e, true);
                        MapStatusRules.ApplyOrRefresh(u.Statuses, StatusEffectType.Pressagio, omenSec);
                    }
                    break;
                }

                case ClonePathCatalog.VazMaldicaoAbissal:
                {
                    // Triplo debuff (Presságio já é o principal + Slow + Blind) + Dreno de 15% da vida para o herói!
                    var u = EnemyStatus(e, true);
                    float slowSec = MapStatusRules.ResolveDurationFor(skillId, StatusEffectType.Slow, rank);
                    if (slowSec > 0f) MapStatusRules.ApplyOrRefresh(u.Statuses, StatusEffectType.Slow, slowSec);
                    float blindSec = MapStatusRules.ResolveDurationFor(skillId, StatusEffectType.Blind, rank);
                    if (blindSec > 0f) MapStatusRules.ApplyOrRefresh(u.Statuses, StatusEffectType.Blind, blindSec);

                    if (dealtDamage > 0 && Hero != null && !Hero.IsDowned && Hero.CurrentHp < Hero.MaxHp)
                    {
                        int drain = Mathf.Max(1, Mathf.RoundToInt(dealtDamage * 0.15f));
                        HealUnit(Hero, drain, _scene.HeroTransform);
                    }
                    break;
                }

                case ClonePathCatalog.VazColapsoApocalipse:
                {
                    // Ultimate Vazio: além de Stun, aplica Poison + Presságio em toda a horda!
                    var u = EnemyStatus(e, true);
                    float pSec = MapStatusRules.ResolveDurationFor(skillId, StatusEffectType.Poison, rank);
                    if (pSec > 0f) MapStatusRules.ApplyOrRefresh(u.Statuses, StatusEffectType.Poison, pSec);
                    float oSec = MapStatusRules.ResolveDurationFor(skillId, StatusEffectType.Pressagio, rank);
                    if (oSec > 0f) MapStatusRules.ApplyOrRefresh(u.Statuses, StatusEffectType.Pressagio, oSec);
                    break;
                }
            }
        }

        // =========================================================================
        // 4. TICK EM TEMPO REAL (Coroa Solar, Espectros do Vazio, Buracos Negros, Névoa)
        // =========================================================================
        private void TickClonePathEffects(float dt)
        {
            if (dt <= 0f || _heroDeathTimer > 0f) return;

            // A) Coroa Solar Flamejante (sol_manto_solar)
            if (_solarCrownRemaining > 0f)
            {
                _solarCrownRemaining -= dt;
                _solarCrownTickTimer -= dt;
                if (_solarCrownTickTimer <= 0f)
                {
                    _solarCrownTickTimer = 1.9f;
                    TickSolarCrownAuraPulse();
                }
            }

            // B) Espectros do Vazio Invocados (vaz_invocar_espectro / vaz_colapso_apocalipse) via VoidSpecterSummonDirector
            var director = _voidSpecterDirector;
            if (director != null)
            {
                director.Tick(dt, EnsureVoidSpecterAdapter());
                int activeCount = director.ActiveCount;
                if (activeCount > 0 || _lastReportedVoidSpecterCount > 0)
                {
                    _lastReportedVoidSpecterCount = activeCount;
                    PlanetDiscover.Presentation.UI.CompactSceneVitalsAndClassBarHud.NotifyVoidSpecterActive(
                        activeCount, director.MaxRemainingSeconds);
                }
            }
            else if (_voidSpecters.Count > 0 || _lastReportedVoidSpecterCount > 0)
            {
                float maxVoidSpecterRemaining = 0f;
                for (int i = _voidSpecters.Count - 1; i >= 0; i--)
                {
                    var sp = _voidSpecters[i];
                    sp.Remaining -= dt;
                    if (sp.Remaining <= 0f)
                    {
                        PlanetDiscover.Presentation.Vfx.VoidPathSkillsChoreographyController.PlaySpecterDismiss(sp.Pos);
                        sp.Visual?.Destroy();
                        _voidSpecters.RemoveAt(i);
                        continue;
                    }
                    if (sp.Remaining > maxVoidSpecterRemaining)
                        maxVoidSpecterRemaining = sp.Remaining;
                    TickVoidSpecter(sp, dt);
                }
                _lastReportedVoidSpecterCount = _voidSpecters.Count;
                PlanetDiscover.Presentation.UI.CompactSceneVitalsAndClassBarHud.NotifyVoidSpecterActive(
                    _voidSpecters.Count, maxVoidSpecterRemaining);
            }
            int activeSpecterCount = director != null ? director.ActiveCount : _voidSpecters.Count;
            if (activeSpecterCount == 0 && (_voidSpecterTargetIds.Count > 0 || _voidSpecterTargetsById.Count > 0))
            {
                _voidSpecterTargetIds.Clear();
                _voidSpecterTargetsById.Clear();
                _nextVoidSpecterTargetId = 1;
            }

            // C) Buracos Negros Gravitacionais (vaz_buraco_negro / vaz_colapso_apocalipse)
            for (int i = _blackHoles.Count - 1; i >= 0; i--)
            {
                var bh = _blackHoles[i];
                bh.Remaining -= dt;
                if (bh.Remaining <= 0f)
                {
                    _blackHoles.RemoveAt(i);
                    continue;
                }
                TickBlackHoleVortex(bh, dt);
            }

            // D) Zonas de Névoa Pestilenta (vaz_nevoa_venenosa)
            for (int i = _toxicMistZones.Count - 1; i >= 0; i--)
            {
                var tz = _toxicMistZones[i];
                tz.Remaining -= dt;
                if (tz.Remaining <= 0f)
                {
                    _toxicMistZones.RemoveAt(i);
                    continue;
                }
                tz.TickTimer -= dt;
                if (tz.TickTimer <= 0f)
                {
                    tz.TickTimer = 1.45f;
                    TickToxicMistZone(tz);
                }
            }
        }

        private void ResetClonePathEffectsOnHeroDeath()
        {
            PlanetDiscover.Presentation.Vfx.HeroSignatureSkillVfx.StopAll();
            _solarCrownRemaining = 0f;
            _solarCrownTickTimer = 0f;
            if (_voidSpecterDirector != null)
                _voidSpecterDirector.ClearAll(false);
            for (int i = _voidSpecters.Count - 1; i >= 0; i--)
                _voidSpecters[i].Visual?.Destroy();
            _voidSpecters.Clear();
            _voidSpecterTargetIds.Clear();
            _voidSpecterTargetsById.Clear();
            _nextVoidSpecterTargetId = 1;
            _lastReportedVoidSpecterCount = 0;
            PlanetDiscover.Presentation.UI.CompactSceneVitalsAndClassBarHud.NotifyVoidSpecterActive(0, 0f);
            _blackHoles.Clear();
            _toxicMistZones.Clear();
        }

        private void SpawnVoidSpecterEntity(
            Vector3 groundPos,
            float duration,
            float powerMult,
            bool isAscended = false,
            bool triggerPortalChoreography = false,
            bool playSpawnSfx = true)
        {
            var director = EnsureVoidSpecterDirector();
            if (director != null)
            {
                director.SpawnSpecter(
                    groundPos,
                    duration,
                    powerMult,
                    isAscended,
                    EnsureVoidSpecterAdapter(),
                    triggerPortalChoreography,
                    playSpawnSfx);
                return;
            }

            if (playSpawnSfx)
                SfxEventRouter.TryPlayBestRef(SfxSkillResolver.SummonSpawnRefs(ClonePathCatalog.VazInvocarEspectro), groundPos);

            // Limite de 3 espectros simultâneos para performance zero-GC
            while (_voidSpecters.Count >= VoidSpecterSummonRules.MaxSimultaneousSpecters)
            {
                PlanetDiscover.Presentation.Vfx.VoidPathSkillsChoreographyController.PlaySpecterDismiss(_voidSpecters[0].Pos);
                _voidSpecters[0].Visual?.Destroy();
                _voidSpecters.RemoveAt(0);
            }
            var vis = ClonePathWorldEffectsController.SpawnVoidSpecterVisual(groundPos);
            _voidSpecters.Add(new ActiveVoidSpecter
            {
                Pos = groundPos,
                Remaining = VoidSpecterSummonRules.ResolveDurationSeconds(isAscended, duration),
                AttackCd = VoidSpecterSummonRules.InitialAttackDelaySeconds,
                PowerMult = powerMult,
                ShotCount = 0,
                IsAscended = isAscended,
                Visual = vis
            });
            SkillWorldVfx.Impact(groundPos + Vector3.up * 0.9f, groundPos.y, new Color(0.68f, 0.24f, 1f), new Color(0.35f, 0.98f, 0.55f), 1.15f, 1.8f, 0.85f);
        }

        private VoidSpecterSummonDirector EnsureVoidSpecterDirector()
        {
            if (!Application.isPlaying) return null;
            if (_voidSpecterDirector == null)
                _voidSpecterDirector = VoidSpecterSummonDirector.EnsureForScene(gameObject.scene);
            return _voidSpecterDirector;
        }

        private VoidSpecterHostAdapter EnsureVoidSpecterAdapter()
        {
            if (_voidSpecterAdapter != null) return _voidSpecterAdapter;
            _voidSpecterAdapter = new VoidSpecterHostAdapter
            {
                GetHeroFeetPos = GetVoidSpecterHeroFeetPos,
                GetHeroForward = GetVoidSpecterHeroForward,
                SampleGroundY = SampleVoidSpecterGroundY,
                HasLineClear = SkillLineClear,
                IsPausedOrDead = IsVoidSpecterPausedOrDead,
                GetHeroUnit = () => Hero,
                CollectTargets = CollectVoidSpecterTargets,
                ResolveLiveTargetPos = ResolveVoidSpecterLiveTargetPos,
                OnBoltImpact = OnVoidSpecterBoltImpact
            };
            return _voidSpecterAdapter;
        }

        private Vector3 GetVoidSpecterHeroFeetPos()
        {
            Vector3 p = HeroPos;
            if (_scene != null) p.y = _scene.CurrentHeroGroundY;
            return p;
        }

        private Vector3 GetVoidSpecterHeroForward()
        {
            Vector3 f = _scene != null && _scene.HeroTransform != null ? _scene.HeroTransform.forward : Vector3.forward;
            f.y = 0f;
            return f.sqrMagnitude > 0.0001f ? f.normalized : Vector3.forward;
        }

        private float SampleVoidSpecterGroundY(Vector3 worldPos)
        {
            float fallbackY = _scene != null ? _scene.CurrentHeroGroundY : worldPos.y;
            var nav = Nav;
            float gridY = (nav != null && nav.WorldToCell(worldPos.x, worldPos.z, out int gx, out int gy))
                ? nav.CellWorldY(gx, gy)
                : fallbackY;
            if (_scene != null)
            {
                return HeroRuntimeSpawnAndLocomotion.SampleGroundY(
                    new Vector3(worldPos.x, gridY, worldPos.z),
                    gridY,
                    null,
                    _scene.HeroTransform,
                    0.8f);
            }
            return gridY;
        }

        private Vector3 ResolveWalkableSpecterSpawnPos(Vector3 origin, Vector3 desiredPos)
        {
            Vector3 clamped = ClampPointToClearLine(origin, desiredPos);
            var nav = Nav;
            if (nav != null && (!nav.WorldToCell(clamped.x, clamped.z, out int cx, out int cy) || !nav.IsWalkable(cx, cy)))
            {
                if (_scene != null && HeroRuntimeSpawnAndLocomotion.SnapToNearestWalkable(clamped, _scene.IsWorldPointStandable, out Vector3 snapped, out _)
                    && GridLineClear(origin, snapped))
                    clamped = snapped;
                else
                    clamped = origin;
            }
            clamped.y = SampleVoidSpecterGroundY(clamped);
            return clamped;
        }

        private bool IsVoidSpecterPausedOrDead()
        {
            return _scene == null
                || Hero == null
                || _heroDeathTimer > 0f
                || Hero.IsDowned
                || Hero.CurrentHp <= 0
                || MenuOpenState.IsAnyFullMenuOpen;
        }

        private void PruneDeadVoidSpecterTargets()
        {
            if (_voidSpecterTargetsById.Count == 0 && _voidSpecterTargetIds.Count == 0)
                return;
            _voidSpecterPruneIds.Clear();
            foreach (var kv in _voidSpecterTargetsById)
            {
                var e = kv.Value;
                if (e == null || !IsAlive(e) || e.T == null)
                    _voidSpecterPruneIds.Add(kv.Key);
            }
            for (int i = 0; i < _voidSpecterPruneIds.Count; i++)
            {
                int id = _voidSpecterPruneIds[i];
                if (_voidSpecterTargetsById.TryGetValue(id, out var dead))
                {
                    if (dead != null)
                        _voidSpecterTargetIds.Remove(dead);
                    _voidSpecterTargetsById.Remove(id);
                }
            }
            _voidSpecterPruneIds.Clear();
        }

        private void RemoveVoidSpecterTargetId(WorldEnemy e)
        {
            if (e != null && _voidSpecterTargetIds.TryGetValue(e, out int id))
            {
                _voidSpecterTargetIds.Remove(e);
                _voidSpecterTargetsById.Remove(id);
            }
        }

        private int GetOrAssignVoidSpecterTargetId(WorldEnemy e)
        {
            if (_voidSpecterTargetIds.TryGetValue(e, out int existing))
                return existing;
            int id = _nextVoidSpecterTargetId++;
            _voidSpecterTargetIds[e] = id;
            _voidSpecterTargetsById[id] = e;
            return id;
        }

        private void CollectVoidSpecterTargets(List<VoidSpecterTargetProxy> into)
        {
            PruneDeadVoidSpecterTargets();
            for (int i = -1; i < _enemies.Count; i++)
            {
                var e = i < 0 ? _boss : _enemies[i];
                if (!IsAlive(e) || IsCharmedEnemy(e) || e.T == null) continue;
                if (e.IsBoss && (!_bossEngaged || e.Boss == null || e.Boss.Brain == null || e.Boss.Brain.IsVanishedInSpecial)) continue;
                if (e.IsJackpotGoblin && (e.JackpotActor == null || !e.JackpotActor.IsTargetable)) continue;
                into.Add(new VoidSpecterTargetProxy
                {
                    Id = GetOrAssignVoidSpecterTargetId(e),
                    Payload = e,
                    Position = GroundAt(e),
                    BodyRadius = TargetBodyRadius(e),
                    IsBoss = e.IsBoss
                });
            }
        }

        private Vector3? ResolveVoidSpecterLiveTargetPos(int id)
        {
            if (!_voidSpecterTargetsById.TryGetValue(id, out var e) || e == null || !IsAlive(e) || e.T == null)
            {
                if (e != null) _voidSpecterTargetIds.Remove(e);
                _voidSpecterTargetsById.Remove(id);
                return null;
            }
            if (e.IsBoss && (!_bossEngaged || e.Boss == null || e.Boss.Brain == null || e.Boss.Brain.IsVanishedInSpecial))
                return null;
            if (e.IsJackpotGoblin && (e.JackpotActor == null || !e.JackpotActor.IsTargetable))
                return null;
            return GroundAt(e);
        }

        private void OnVoidSpecterBoltImpact(
            VoidSpecterTargetProxy proxy,
            float boltPowerMult,
            bool isOvercharge,
            int shotNumber,
            Vector3 specterPos,
            Vector3 impactPos)
        {
            if (_heroDeathTimer > 0f || Hero == null || Hero.IsDowned || Hero.CurrentHp <= 0)
                return;

            WorldEnemy target = proxy.Payload as WorldEnemy;
            if (target == null && proxy.Id != 0)
                _voidSpecterTargetsById.TryGetValue(proxy.Id, out target);

            ApplyVoidSpecterBoltDamage(target, boltPowerMult, isOvercharge, specterPos, impactPos);
        }

        private void ApplyVoidSpecterBoltDamage(WorldEnemy target, float boltPowerMult, bool isOvercharge, Vector3 specterPos, Vector3 impactPos)
        {
            var hero = Hero;
            if (hero == null || hero.IsDowned || hero.CurrentHp <= 0 || _heroDeathTimer > 0f)
                return;

            bool primaryAlive = target != null && IsAlive(target) && !IsEmerging(target) && IsTargetable(target)
                && (!target.IsBoss || (_bossEngaged && target.Boss != null && target.Boss.Brain != null && !target.Boss.Brain.IsVanishedInSpecial))
                && (!target.IsJackpotGoblin || (target.JackpotActor != null && target.JackpotActor.IsTargetable));
            if (!primaryAlive && !isOvercharge)
                return;

            if (primaryAlive)
            {
                ApplySingleVoidSpecterBoltHit(
                    target, hero, boltPowerMult, damageScale: 1f, originPos: specterPos, isOvercharge: isOvercharge, showOverchargeTag: isOvercharge);
            }

            if (isOvercharge && _heroDeathTimer <= 0f && !hero.IsDowned && hero.CurrentHp > 0)
            {
                _voidSpecterSplashBuffer.Clear();
                float splashR = VoidSpecterSummonRules.BoltSplashRadiusMeters;
                Transform primaryTf = target != null ? target.T : null;
                Transform ignoreA = primaryTf != null ? primaryTf : (_scene != null ? _scene.HeroTransform : null);

                for (int i = -1; i < _enemies.Count; i++)
                {
                    var other = i < 0 ? _boss : _enemies[i];
                    if (other == null || ReferenceEquals(other, target) || !IsAlive(other) || IsCharmedEnemy(other) || IsEmerging(other) || !IsTargetable(other) || other.T == null)
                        continue;
                    if (other.IsBoss && (!_bossEngaged || other.Boss == null || other.Boss.Brain == null || other.Boss.Brain.IsVanishedInSpecial))
                        continue;
                    if (other.IsJackpotGoblin && (other.JackpotActor == null || !other.JackpotActor.IsTargetable))
                        continue;

                    Vector3 otherPos = GroundAt(other);
                    Vector3 delta = otherPos - impactPos;
                    if (Mathf.Abs(delta.y) > 3.5f)
                        continue;
                    delta.y = 0f;
                    float maxDist = splashR + TargetBodyRadius(other);
                    if (delta.sqrMagnitude > maxDist * maxDist)
                        continue;
                    if (!HasClearAttackLineOfSightForTarget(impactPos, other, ignoreA))
                        continue;

                    _voidSpecterSplashBuffer.Add(other);
                }

                for (int i = 0; i < _voidSpecterSplashBuffer.Count; i++)
                {
                    if (_heroDeathTimer > 0f || hero.IsDowned || hero.CurrentHp <= 0)
                        break;
                    var other = _voidSpecterSplashBuffer[i];
                    if (!IsAlive(other)) continue;
                    ApplySingleVoidSpecterBoltHit(
                        other, hero, boltPowerMult, damageScale: 0.55f, originPos: impactPos, isOvercharge: true, showOverchargeTag: false);
                }
                _voidSpecterSplashBuffer.Clear();
            }
        }

        private void ApplySingleVoidSpecterBoltHit(
            WorldEnemy target,
            CombatUnitState hero,
            float boltPowerMult,
            float damageScale,
            Vector3 originPos,
            bool isOvercharge,
            bool showOverchargeTag)
        {
            if (target == null || !IsAlive(target) || IsEmerging(target) || !IsTargetable(target))
                return;
            if (target.IsBoss && (!_bossEngaged || target.Boss == null || target.Boss.Brain == null || target.Boss.Brain.IsVanishedInSpecial))
                return;
            if (target.IsJackpotGoblin && (target.JackpotActor == null || !target.JackpotActor.IsTargetable))
                return;

            Vector3 ep = EnemyPos(target);
            float originY = originPos.y;
            float eY = target.IsBoss ? _bossGroundY : target.GroundY;
            float heightMult = TacticalTerrainRules.ComputeHeightAdvantageMultiplier(originY, eY);
            RelativeArc arc = TacticalTerrainRules.ComputeArc(originPos.x, originPos.z, ep.x, ep.z, target.T != null ? target.T.eulerAngles.y : 0f);
            float arcMult = TacticalTerrainRules.RollArcMultiplier(arc, hero.Dexterity, Session?.Rng);

            float power = Mathf.Max(0.15f, boltPowerMult) * damageScale;
            power *= AetherChroniclesCatalog.ComputePassiveDamageDealtMultiplier(hero);
            power *= MapStatusRules.MagicPowerMultiplier(hero.Statuses);
            var formProfile = Session != null ? Session.ActivePartyFormationProfile : null;
            if (formProfile != null)
                power *= formProfile.MagicalDamageMult;

            float critChance = Mathf.Clamp01(ResolveHeroCritChance(hero, arc) + ResolvePassiveCritBonus(hero) + (formProfile != null ? formProfile.CritChanceBonus : 0f));
            bool crit = UnityEngine.Random.value < critChance;
            int offense = ResolveHeroOffenseStat(hero, ElementType.Dark, forceMagicStat: true);

            int dealt;
            WetElementalModifierResult wetMod = WetElementalModifierResult.Neutral;
            if (target.IsBoss)
            {
                var brain = target.Boss.Brain;
                var bu = EnemyStatus(target, false);
                float defMult = bu != null
                    ? MapStatusRules.MagicDefenseMultiplierForRank(bu.Statuses, StatusTargetRank.Boss)
                    : 1f;
                int effDef = Math.Max(0, (int)Math.Round(brain.DefensePower * defMult));
                int raw = CombatEarlyGameBalanceSystem.ComputeBalancedEarlyHitDamage(hero.Level, brain.Level, offense, effDef, crit, arcMult, power);
                raw = WetEnvironmentElementalRules.ApplyToDamage(raw, ElementType.Dark, ClonePathCatalog.VazInvocarEspectro, WorldWeatherCombatContext.EffectiveWetness01, out wetMod);
                dealt = brain.TakeDamage(raw, originY, eY, ResolveHeroBossZone());
                target.Hp = brain.CurrentHp;
                _bossEngaged = true;
            }
            else if (target.IsJackpotGoblin && target.JackpotActor != null)
            {
                dealt = CombatEarlyGameBalanceSystem.ComputeBalancedEarlyHitDamage(hero.Level, target.Level, offense, target.Def, crit, heightMult * arcMult, power);
                dealt = WetEnvironmentElementalRules.ApplyToDamage(dealt, ElementType.Dark, ClonePathCatalog.VazInvocarEspectro, WorldWeatherCombatContext.EffectiveWetness01, out wetMod);
                dealt = target.JackpotActor.ApplyDamage(dealt, crit);
                target.Hp = Mathf.Max(0, Mathf.RoundToInt(target.JackpotActor.Hp));
                if (target.Hp <= 0 || !target.JackpotActor.IsTargetable)
                {
                    target.State = EnemyState.Dead;
                    if (_target == target) _target = null;
                    RemoveVoidSpecterTargetId(target);
                }
            }
            else
            {
                dealt = CombatEarlyGameBalanceSystem.ComputeBalancedEarlyHitDamage(hero.Level, target.Level, offense, target.Def, crit, heightMult * arcMult, power);
                dealt = WetEnvironmentElementalRules.ApplyToDamage(dealt, ElementType.Dark, ClonePathCatalog.VazInvocarEspectro, WorldWeatherCombatContext.EffectiveWetness01, out wetMod);
                if (target.IsStrategicMiniBoss)
                    ApplyStrategicMiniBossDamageMitigation(target, ref dealt, crit, isSkill: true);
                target.Hp = Mathf.Max(0, target.Hp - dealt);
                // Dano do Espectro invocado nunca chama BreakHeroInvisible() e nunca reflete no Heroi (StrategicMiniBoss Reflect).
                if (target.Hp > 0)
                {
                    if (target.AttackImpactTimer < 0f) target.Anim?.TriggerTimedHitReact(originPos);
                    target.Crab?.PlayHit();
                    target.Wolf?.PlayHit();
                    target.CustomAnim?.PlayHit();
                    float push = (isOvercharge ? 0.34f : 0.16f) + (crit ? 0.12f : 0f);
                    if (target.Rank == MonsterCombatRank.General) push *= 0.5f;
                    if (target.IsStrategicMiniBoss) push *= 0.4f;
                    Vector3 away = new Vector3(ep.x - originPos.x, 0f, ep.z - originPos.z);
                    if (away.sqrMagnitude > 0.0001f) target.Knockback += away.normalized * push;
                }
            }

            RegisterEnemyDamageAggro(target, EnemyPriorityTargetKind.Hero, originPos, dealt);

            Vector3 popAt = ep + Vector3.up * Mathf.Min(target.Height, 3.2f);
            FloatingDamageNumberSystem.Spawn(
                popAt,
                dealt,
                FloatingDamageNumberSystem.ResolveKindFromHit(ClonePathCatalog.VazInvocarEspectro, ElementType.Dark, forceMagicStat: true),
                crit,
                attackArc: arc);

            if (showOverchargeTag)
            {
                GameLanguage lang = Session != null ? Session.ActiveLanguage : GameSettingsManager.CurrentLanguage;
                FloatingDamageNumberSystem.Spawn(
                    popAt + Vector3.up * 0.72f,
                    0,
                    DamagePopupKind.Status,
                    false,
                    false,
                    LocalizationCatalog.T("SOBRECARGA DO VAZIO", "VOID OVERCHARGE", lang));
            }
            if (wetMod.IsModified && !string.IsNullOrEmpty(wetMod.ShortTagPt))
            {
                FloatingDamageNumberSystem.Spawn(
                    popAt + Vector3.up * 1.15f,
                    0,
                    wetMod.Affinity == WetElementalAffinity.Boosted ? DamagePopupKind.Lightning : DamagePopupKind.Fire,
                    false,
                    false,
                    wetMod.ShortTagPt);
            }

            var bloodArch = ResolveEnemyBloodArchetype(target);
            VisceralCombatImpactController.PlayStaggeredHitSequence(
                ep,
                originPos,
                ElementType.Dark,
                crit,
                spawnBlood: !target.IsBoss,
                intensity: isOvercharge ? 1.28f : 1.05f,
                bloodArchetype: bloodArch);
            if (target.Hp > 0 && Application.isPlaying)
            {
                PlanetDiscover.Presentation.Vfx.EnemyBloodFluidVfxController.EnsureForScene(gameObject.scene).TriggerHitFluidSpray(
                    ep, target.Height, target.SpeciesId, target.Name, ep - originPos, crit,
                    targetKey: target.T != null ? Unity67IdCompat.LegacyInstanceId(target.T) : 0,
                    groundYSampler: (pt, defY) => SampleFluidFloorY(pt, target.IsBoss ? _bossGroundY : target.GroundY),
                    assetHint: target.T != null ? target.T.name : null);
            }
            if (target.T != null)
                TargetHitFlash.Flash(target.T, crit ? TargetHitFlash.EnemyCritColor : TargetHitFlash.EnemyHitColor, (crit || isOvercharge) ? 0.11f : 0.08f);
            if (dealt > 0 && target == _headerShownEnemy && _targetHeader != null)
                _targetHeader.TriggerHitFeedback(dealt, crit);

            RecordChronoEchoDamage(target, dealt, ClonePathCatalog.VazInvocarEspectro);
            if (target.Hp > 0 && IsAlive(target))
                ApplyExplicitEnemyStatus(target, StatusEffectType.Poison, ClonePathCatalog.VazInvocarEspectro, showImmunePopup: false);

            if (target.Hp <= 0)
            {
                RemoveVoidSpecterTargetId(target);
                OnEnemyKilled(target);
            }
        }

        private void SpawnBlackHoleVortex(Vector3 center, float radius, float duration, float pullSpeed, float powerMult, string skillId, bool isUltimate)
        {
            // Visual de singularidade pertence exclusivamente ao VoidPathSkillsChoreographyController.
            _blackHoles.Add(new ActiveBlackHoleVortex
            {
                Center = center,
                Radius = radius,
                PullSpeed = pullSpeed,
                Remaining = duration,
                PulseTimer = 0.75f,
                PowerMult = powerMult,
                SkillId = skillId,
                IsUltimate = isUltimate
            });
        }

        private void TickSolarCrownAuraPulse()
        {
            Vector3 hp = HeroPos;
            const float radius = 3.6f;
            CollectSkillCandidates();
            SkillDeliveryRules.ResolveAreaHits(hp, radius, _skillPos, _skillBody, SkillLineClear, _skillHits);
            if (_skillHits.Count == 0) return;
            SkillWorldVfx.GroundShockwave(new Vector3(hp.x, _scene.CurrentHeroGroundY + 0.08f, hp.z), radius, new Color(1f, 0.78f, 0.18f), new Color(1f, 0.42f, 0.10f), 0.35f);
            var hit = new List<WorldEnemy>(_skillHits.Count);
            foreach (int idx in _skillHits) hit.Add(_skillCands[idx]);
            foreach (var foe in hit)
            {
                if (!IsAlive(foe)) continue;
                int dmg = ComputeSkillTotalDamage(foe, _solarCrownPowerMult * 0.38f, ElementType.Fire, out bool crit, out RelativeArc arc);
                ApplyHeroDamagePart(foe, dmg, crit, arc, ElementType.Fire, true, ClonePathCatalog.SolMantoSolar, 0);
                if (IsAlive(foe))
                {
                    float burnSec = MapStatusRules.ResolveDurationFor(ClonePathCatalog.SolMantoSolar, StatusEffectType.Burn, RankOf(foe));
                    if (burnSec > 0f) MapStatusRules.ApplyOrRefresh(EnemyStatus(foe, true).Statuses, StatusEffectType.Burn, burnSec);
                }
            }
        }

        private void TickVoidSpecter(ActiveVoidSpecter sp, float dt)
        {
            // Fallback local para EditMode / modo nao-PlayMode quando VoidSpecterSummonDirector nao e instanciado
            WorldEnemy target = null;
            float bestDist = VoidSpecterSummonRules.SearchRadiusMeters;
            for (int i = -1; i < _enemies.Count; i++)
            {
                var e = i < 0 ? _boss : _enemies[i];
                if (!IsAlive(e) || IsCharmedEnemy(e)) continue;
                if (e.IsBoss && (!_bossEngaged || (e.Boss != null && e.Boss.Brain != null && e.Boss.Brain.IsVanishedInSpecial))) continue;
                float d = FlatDist(sp.Pos, EnemyPos(e));
                if (d < bestDist) { bestDist = d; target = e; }
            }

            Vector3 desiredPos = HeroPos + new Vector3(Mathf.Cos(Time.time * 1.9f) * VoidSpecterSummonRules.FollowOrbitRadiusMeters, 0f, Mathf.Sin(Time.time * 1.9f) * VoidSpecterSummonRules.FollowOrbitRadiusMeters);
            Vector3 lookAt = HeroPos + GetVoidSpecterHeroForward();

            if (target != null)
            {
                Vector3 tp = EnemyPos(target);
                lookAt = tp;
                float preferred = VoidSpecterSummonRules.PreferredCastRangeMeters + TargetBodyRadius(target);
                if (bestDist > preferred)
                {
                    Vector3 to = tp - sp.Pos; to.y = 0f;
                    sp.Pos += to.normalized * Mathf.Min(bestDist - preferred * 0.85f, VoidSpecterSummonRules.ChaseSpeedMetersPerSecond * dt);
                }
                else
                {
                    sp.AttackCd -= dt;
                    if (sp.AttackCd <= 0f)
                    {
                        sp.AttackCd = VoidSpecterSummonRules.PowerCastIntervalSeconds;
                        sp.ShotCount += 1;
                        bool isOvercharge = VoidSpecterSummonRules.IsOverchargeShot(sp.ShotCount);
                        float boltPower = VoidSpecterSummonRules.ComputeBoltPowerMultiplier(sp.PowerMult, sp.ShotCount, sp.IsAscended);
                        sp.Visual?.TriggerPowerCast(tp + Vector3.up * 0.95f);
                        PlanetDiscover.Presentation.Vfx.VoidPathSkillsChoreographyController.PlaySpecterStrike(tp);
                        ApplyVoidSpecterBoltDamage(target, boltPower, isOvercharge, sp.Pos, GroundAt(target));
                        SkillWorldVfx.Impact(tp + Vector3.up * 0.9f, tp.y, new Color(0.72f, 0.24f, 1f), new Color(0.36f, 0.96f, 0.52f), isOvercharge ? 1.25f : 0.95f, 1.3f, 0.8f);
                    }
                }
            }
            else
            {
                Vector3 toHero = desiredPos - sp.Pos; toHero.y = 0f;
                if (toHero.magnitude > 0.35f)
                    sp.Pos += toHero.normalized * Mathf.Min(toHero.magnitude, VoidSpecterSummonRules.FollowSpeedMetersPerSecond * dt);
            }

            sp.Pos.y = SampleVoidSpecterGroundY(sp.Pos);
            sp.Visual?.Update(sp.Pos, lookAt, dt);
        }

        private void TickBlackHoleVortex(ActiveBlackHoleVortex bh, float dt)
        {
            // 1. Atração gravitacional real: puxa todos os monstros comuns/generais vivos em direção ao centro (respeitando GridCanMove!)
            for (int i = 0; i < _enemies.Count; i++)
            {
                var e = _enemies[i];
                if (!IsAlive(e) || e.IsBoss || e.T == null || IsCharmedEnemy(e)) continue;
                Vector3 ep = e.T.position;
                Vector3 toCenter = new Vector3(bh.Center.x - ep.x, 0f, bh.Center.z - ep.z);
                float dist = toCenter.magnitude;
                if (dist > bh.Radius || dist < 0.65f) continue;

                float pullFactor = Mathf.Lerp(1.25f, 0.45f, dist / Mathf.Max(0.1f, bh.Radius));
                float step = Mathf.Min(dist - 0.55f, bh.PullSpeed * pullFactor * dt);
                if (step <= 0.001f) continue;

                Vector3 nextPos = ep + toCenter.normalized * step;
                if (!GridCanMove(ep.x, ep.z, nextPos.x, nextPos.z)) continue;
                float nx = nextPos.x, nz = nextPos.z;
                ApplyPropCollisionSlide(e, ep.x, ep.z, ref nx, ref nz);
                if (Mathf.Abs(nx - ep.x) <= 1e-4f && Mathf.Abs(nz - ep.z) <= 1e-4f) continue;
                if (!GridCanMove(ep.x, ep.z, nx, nz)) continue;
                SetEnemyGroundPos(e, nx, nz);
                SyncSteerAgent(e);
            }

            // 2. Pulso periódico de dano gravitacional + Slow
            bh.PulseTimer -= dt;
            if (bh.PulseTimer > 0f) return;
            bh.PulseTimer = bh.IsUltimate ? 0.80f : 0.90f;

            SkillWorldVfx.GroundShockwave(new Vector3(bh.Center.x, bh.Center.y + 0.1f, bh.Center.z), bh.Radius * 0.82f, new Color(0.76f, 0.22f, 1f), new Color(1f, 0.34f, 0.78f), 0.32f);
            CollectSkillCandidates();
            SkillDeliveryRules.ResolveAreaHits(bh.Center, bh.Radius, _skillPos, _skillBody, SkillLineClear, _skillHits);
            if (_skillHits.Count == 0) return;

            var hit = new List<WorldEnemy>(_skillHits.Count);
            foreach (int idx in _skillHits) hit.Add(_skillCands[idx]);
            foreach (var foe in hit)
            {
                if (!IsAlive(foe)) continue;
                int dmg = ComputeSkillTotalDamage(foe, bh.PowerMult, ElementType.Dark, out bool crit, out RelativeArc arc);
                ApplyHeroDamagePart(foe, dmg, crit, arc, ElementType.Dark, false, bh.SkillId, 0);
                if (IsAlive(foe))
                {
                    float slowSec = MapStatusRules.ResolveDurationFor(bh.SkillId, StatusEffectType.Slow, RankOf(foe));
                    if (slowSec > 0f) MapStatusRules.ApplyOrRefresh(EnemyStatus(foe, true).Statuses, StatusEffectType.Slow, slowSec);
                }
            }
        }

        private void TickToxicMistZone(ActiveToxicMistZone tz)
        {
            PlanetDiscover.Presentation.Vfx.VoidPathSkillsChoreographyController.PlayPlagueMistTickPulse(tz.Center, tz.Radius);
            SkillWorldVfx.GroundShockwave(new Vector3(tz.Center.x, tz.Center.y + 0.08f, tz.Center.z), tz.Radius * 0.85f, new Color(0.32f, 0.96f, 0.46f), new Color(0.62f, 0.22f, 0.94f), 0.40f);
            CollectSkillCandidates();
            SkillDeliveryRules.ResolveAreaHits(tz.Center, tz.Radius, _skillPos, _skillBody, SkillLineClear, _skillHits);
            if (_skillHits.Count == 0) return;

            var hit = new List<WorldEnemy>(_skillHits.Count);
            foreach (int idx in _skillHits) hit.Add(_skillCands[idx]);
            foreach (var foe in hit)
            {
                if (!IsAlive(foe)) continue;
                int dmg = ComputeSkillTotalDamage(foe, tz.PowerMult, ElementType.Dark, out bool crit, out RelativeArc arc);
                // Presságio já é reaplicado em OnClonePathEnemyHitEffects via ApplyHeroDamagePart(..., k: 0).
                ApplyHeroDamagePart(foe, dmg, crit, arc, ElementType.Dark, false, ClonePathCatalog.VazNevoaVenenosa, 0);
                if (IsAlive(foe))
                {
                    var u = EnemyStatus(foe, true);
                    float pSec = MapStatusRules.ResolveDurationFor(ClonePathCatalog.VazNevoaVenenosa, StatusEffectType.Poison, RankOf(foe));
                    if (pSec > 0f) MapStatusRules.ApplyOrRefresh(u.Statuses, StatusEffectType.Poison, pSec);
                }
            }
        }

        private static void RefundOtherHeroCooldowns(CombatUnitState hero, string excludedSkillId, float refundSeconds)
        {
            if (hero?.SkillCooldowns == null || refundSeconds <= 0f) return;
            for (int i = hero.SkillCooldowns.Count - 1; i >= 0; i--)
            {
                var cd = hero.SkillCooldowns[i];
                if (cd == null || string.Equals(cd.SkillId, excludedSkillId, StringComparison.OrdinalIgnoreCase))
                    continue;
                cd.RemainingSeconds -= refundSeconds;
                if (cd.RemainingSeconds <= 0.01f)
                    hero.SkillCooldowns.RemoveAt(i);
            }
        }
    }
}
