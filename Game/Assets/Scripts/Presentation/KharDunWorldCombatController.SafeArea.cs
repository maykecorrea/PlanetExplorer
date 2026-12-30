using System;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Monsters;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Área Segura da base (t673u). Em volta da nave/spawn inicial: monstros não entram e desistem de quem entra (leash →
    /// voltam à casa e regeneram), não nascem dentro (casas afastadas ao configurar), o herói não toma dano, sai do combate
    /// engajado (liga <see cref="EngagedCombatSafeAreaCheck"/>) e recupera HP/MP devagar. Regras puras: <see cref="SafeAreaRules"/>.
    /// </summary>
    public sealed partial class KharDunWorldCombatController
    {
        private bool _safeAreaEnabled;
        private Vector3 _safeAreaCenter;
        private float _safeAreaRadius;
        private bool _heroInSafeArea;
        private float _safeHpAcc, _safeMpAcc;
        private float _safePartnerHpAcc, _safePartnerMpAcc;
        private float _safeExtraHpAcc, _safeExtraMpAcc;

        public bool SafeAreaEnabled => _safeAreaEnabled;
        public bool IsHeroInSafeArea => _safeAreaEnabled && _heroInSafeArea;
        public Vector3 SafeAreaCenter => _safeAreaCenter;
        public float SafeAreaRadius => _safeAreaRadius;
        /// <summary>Herói entrou (true) ou saiu (false) da área segura.</summary>
        public event Action<bool> SafeAreaChanged;

        public void ConfigureSafeArea(Vector3 center, float radius)
        {
            _safeAreaEnabled = radius > 0.5f;
            _safeAreaCenter = center;
            _safeAreaRadius = radius;
            _heroInSafeArea = false;
            _safeHpAcc = _safeMpAcc = 0f;
            _safePartnerHpAcc = _safePartnerMpAcc = 0f;
            _safeExtraHpAcc = _safeExtraMpAcc = 0f;
            EngagedCombatSafeAreaCheck = () => IsHeroInSafeArea;
            if (_safeAreaEnabled) EnforceSpawnsOutsideSafeArea();
        }

        private bool IsInSafeArea(Vector3 p)
            => _safeAreaEnabled && SafeAreaRules.IsInside(p.x, p.z, _safeAreaCenter.x, _safeAreaCenter.z, _safeAreaRadius);

        private bool IsPartnerInSafeArea()
        {
            if (!_safeAreaEnabled || _scene == null) return false;
            var pt = _scene.PartnerTransform;
            return pt != null && pt.gameObject.activeInHierarchy && IsInSafeArea(pt.position);
        }

        private bool IsExtraAllyInSafeArea()
        {
            if (!_safeAreaEnabled || _scene == null) return false;
            var et = _scene.ExtraAllyTransform;
            return et != null && et.gameObject.activeInHierarchy && IsInSafeArea(et.position);
        }

        /// <summary>Dano em herói/parceiro que está dentro da área segura é ignorado (chamado em ApplyDamageToParty).</summary>
        private bool SafeAreaBlocksDamage(bool isPartner)
        {
            if (!_safeAreaEnabled || _scene == null) return false;
            var t = isPartner ? _scene.PartnerTransform : _scene.HeroTransform;
            if (t == null) return false;
            return SafeAreaRules.BlocksIncomingDamage(IsInSafeArea(t.position));
        }

        /// <summary>Casas de monstros dentro da área vão para fora (raio + folga) e o monstro é reposicionado.</summary>
        private void EnforceSpawnsOutsideSafeArea()
        {
            var nav = Nav;
            Transform hero = _scene != null ? _scene.HeroTransform : null;
            Transform partner = _scene != null ? _scene.PartnerTransform : null;
            Transform extraAlly = _scene != null ? _scene.ExtraAllyTransform : null;
            for (int i = 0; i < _enemies.Count; i++)
            {
                var e = _enemies[i];
                if (e == null || e.T == null || e.IsBoss || e.IsGenesisNode || e.IsJackpotGoblin) continue;
                if (!SafeAreaRules.TryPushOutside(e.Home.x, e.Home.z, _safeAreaCenter.x, _safeAreaCenter.z,
                        _safeAreaRadius, SafeAreaRules.SpawnClearanceMeters, out float nx, out float nz)) continue;

                GetEnemyBodyCapsule(e, out float bodyR, out float bodyH);
                int gx = 0, gy = 0;
                bool inGrid = nav != null && nav.WorldToCell(nx, nz, out gx, out gy);
                float gridY = inGrid ? nav.CellWorldY(gx, gy) : e.GroundY;
                float candY = HeroRuntimeSpawnAndLocomotion.SampleGroundY(new Vector3(nx, gridY, nz), gridY, e.T, hero, 0.6f);
                bool gridOk = nav == null || (inGrid && nav.IsWalkable(gx, gy) && nav.CanMoveWorld(e.Home.x, e.Home.z, nx, nz));
                bool clearOk = !CharacterCollisionSweep.IsBlockedAt(
                    new Vector3(nx, candY, nz), candY, bodyR, bodyH,
                    CharacterCollisionSweep.DefaultMaxStepUpMeters, e.T, hero, partner, extraAlly);

                float finalX = nx, finalZ = nz, finalGy = candY;
                if (!gridOk || !clearOk)
                {
                    if (!TryFindClearSpawnPosition(e.T, nx, nz, candY, bodyR, bodyH, out finalX, out finalZ, out finalGy,
                            (cx, cz) => IsInSafeArea(new Vector3(cx, 0f, cz))))
                    {
                        Debug.LogWarning($"[KharDunWorldCombatController] SafeArea push blocked for '{e.Id}' near ({nx:F2}, {nz:F2}); leaving spawn unchanged.");
                        continue;
                    }
                }
                e.Home = new Vector3(finalX, finalGy + e.FootOffsetY, finalZ);
                SetEnemyGroundPos(e, finalX, finalZ);
            }
        }

        private void TickSafeArea(float dt)
        {
            if (!_safeAreaEnabled || _scene == null) return;
            Vector3 hp = HeroPos;
            float dist = Mathf.Sqrt((hp.x - _safeAreaCenter.x) * (hp.x - _safeAreaCenter.x) + (hp.z - _safeAreaCenter.z) * (hp.z - _safeAreaCenter.z));
            bool inside = SafeAreaRules.NextHeroInside(_heroInSafeArea, dist, _safeAreaRadius);
            if (inside != _heroInSafeArea)
            {
                _heroInSafeArea = inside;
                if (inside) CancelAutoRetarget();
                FloatingDamageNumberSystem.Spawn(hp + Vector3.up * 2.4f, 0, DamagePopupKind.Status, false, false,
                    inside ? LocalizationCatalog.T("Área segura", "Safe area") : LocalizationCatalog.T("Fora da área segura", "Leaving safe area"));
                SafeAreaChanged?.Invoke(inside);
            }

            // Leash: quem caça o herói/aliados dentro da área (ou quem entrou nela) desiste e volta para casa (regenera ao chegar).
            for (int i = 0; i < _enemies.Count; i++)
            {
                var e = _enemies[i];
                if (e == null || e.T == null || e.IsBoss || e.IsGenesisNode || e.IsJackpotGoblin) continue;
                bool hunting = e.State == EnemyState.Chase || e.State == EnemyState.Attack;
                if (!hunting) continue;
                bool targetInSafe = _heroInSafeArea
                    || (e.AttackTargetKind == EnemyPriorityTargetKind.Partner && IsPartnerInSafeArea())
                    || (e.AttackTargetKind == EnemyPriorityTargetKind.ExtraAlly && IsExtraAllyInSafeArea());
                if (!SafeAreaRules.ShouldLeashEnemy(targetInSafe, IsInSafeArea(e.T.position), true)) continue;
                e.AttackImpactTimer = -1f;
                e.WolfPendingBarrage = false;
                if (e.IsStrategicMiniBoss) AbortStrategicMiniBossCast(e, clearDefend: true);
                else CancelCustomMonsterSkill(e);
                e.Enmity.ResetEnmity(HeroUnitId);
                e.Enmity.ResetEnmity(PartnerUnitId);
                e.Enmity.ResetEnmity(ExtraAllyThreatId);
                e.AttackTargetKind = EnemyPriorityTargetKind.None;
                e.AttackOnPartner = false;
                BeginReturn(e);
            }

            // Regeneração leve do grupo dentro da área, fora de combate.
            if (!_engagedCombat)
            {
                if (_heroInSafeArea)
                    RegenUnitInSafeArea(Hero, ref _safeHpAcc, ref _safeMpAcc, dt);
                if (IsPartnerInSafeArea())
                    RegenUnitInSafeArea(PartnerUnit, ref _safePartnerHpAcc, ref _safePartnerMpAcc, dt);
                var extra = _scene.ExtraAllyUnit;
                if (extra != null && !ReferenceEquals(extra, Hero) && !ReferenceEquals(extra, PartnerUnit) && IsExtraAllyInSafeArea())
                    RegenUnitInSafeArea(extra, ref _safeExtraHpAcc, ref _safeExtraMpAcc, dt);
            }
        }

        private static void RegenUnitInSafeArea(CombatUnitState unit, ref float hpAcc, ref float mpAcc, float dt)
        {
            if (unit == null || unit.IsDowned || unit.CurrentHp <= 0) return;
            if (unit.CurrentHp < unit.MaxHp)
                unit.CurrentHp = Mathf.Min(unit.MaxHp, unit.CurrentHp + SafeAreaRules.ConsumeRegen(ref hpAcc, unit.MaxHp, SafeAreaRules.HpRegenFractionPerSecond, dt));
            if (unit.CurrentMp < unit.MaxMp)
                unit.CurrentMp = Mathf.Min(unit.MaxMp, unit.CurrentMp + SafeAreaRules.ConsumeRegen(ref mpAcc, unit.MaxMp, SafeAreaRules.MpRegenFractionPerSecond, dt));
        }
    }
}
