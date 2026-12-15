using System;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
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
            EngagedCombatSafeAreaCheck = () => IsHeroInSafeArea;
            if (_safeAreaEnabled) EnforceSpawnsOutsideSafeArea();
        }

        private bool IsInSafeArea(Vector3 p)
            => _safeAreaEnabled && SafeAreaRules.IsInside(p.x, p.z, _safeAreaCenter.x, _safeAreaCenter.z, _safeAreaRadius);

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
            for (int i = 0; i < _enemies.Count; i++)
            {
                var e = _enemies[i];
                if (e == null || e.T == null || e.IsBoss) continue;
                if (!SafeAreaRules.TryPushOutside(e.Home.x, e.Home.z, _safeAreaCenter.x, _safeAreaCenter.z,
                        _safeAreaRadius, SafeAreaRules.SpawnClearanceMeters, out float nx, out float nz)) continue;
                e.Home = new Vector3(nx, e.Home.y, nz);
                SetEnemyGroundPos(e, nx, nz);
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

            // Leash: quem caça o herói dentro da área (ou quem entrou nela) desiste e volta para casa (regenera ao chegar).
            for (int i = 0; i < _enemies.Count; i++)
            {
                var e = _enemies[i];
                if (e == null || e.T == null || e.IsBoss || e.IsGenesisNode) continue;
                bool hunting = e.State == EnemyState.Chase || e.State == EnemyState.Attack;
                if (!hunting) continue;
                if (!SafeAreaRules.ShouldLeashEnemy(_heroInSafeArea, IsInSafeArea(e.T.position), true)) continue;
                e.AttackImpactTimer = -1f;
                e.Enmity.ResetEnmity(HeroUnitId);
                e.Enmity.ResetEnmity(PartnerUnitId);
                BeginReturn(e);
            }

            // Regeneração leve do herói dentro da área, fora de combate.
            var hero = Hero;
            if (_heroInSafeArea && hero != null && !hero.IsDowned && hero.CurrentHp > 0 && !_engagedCombat)
            {
                if (hero.CurrentHp < hero.MaxHp)
                    hero.CurrentHp = Mathf.Min(hero.MaxHp, hero.CurrentHp + SafeAreaRules.ConsumeRegen(ref _safeHpAcc, hero.MaxHp, SafeAreaRules.HpRegenFractionPerSecond, dt));
                if (hero.CurrentMp < hero.MaxMp)
                    hero.CurrentMp = Mathf.Min(hero.MaxMp, hero.CurrentMp + SafeAreaRules.ConsumeRegen(ref _safeMpAcc, hero.MaxMp, SafeAreaRules.MpRegenFractionPerSecond, dt));
            }
        }
    }
}
