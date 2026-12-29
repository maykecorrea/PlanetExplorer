using PlanetDiscover.Core;
using PlanetDiscover.Core.VaelMora;
using PlanetDiscover.Presentation.UI;
using UnityEngine;

namespace PlanetDiscover.Presentation.VaelMora
{
    /// <summary>
    /// Boss final da Fase 3 — Vael (VAEL_DESIGN.md) na arena greybox atual. Quando a arena de feat/phase3-arena entrar,
    /// ela expõe IVaelArena (ArenaRings, NicheCrystals, MandalaFloor, BossSpawn) e este código a usa no lugar do proxy.
    /// </summary>
    public sealed partial class VaelMoraSceneRuntimeController : IVaelBossHost
    {
        public VaelBossPresenter Vael { get; private set; }
        private bool _vaelBegun;

        Vector3 IVaelBossHost.HeroFeet => _hero != null ? _hero.position - Vector3.up * _heroFoot : Vector3.zero;
        bool IVaelBossHost.HeroInvulnerable => _invulnT > 0f;
        void IVaelBossHost.DamageHero(float perThousand, Vector3 from) => DamageHero(Hazard(perThousand), from);
        Camera IVaelBossHost.Camera => _cam;
        GameLanguage IVaelBossHost.Language => Lang;

        /// <summary>Movimento do herói sob Dilatação Temporal (−40%) e estase (câmera lenta extrema).</summary>
        private float VaelMoveScale => Vael != null && !Vael.Defeated ? Vael.HeroMoveMultiplier * Vael.HeroTimeScale : 1f;

        private IVaelArena FindVaelArena()
        {
            // arena final (feat/phase3-arena): adaptador VaelArenaRig → IVaelArena com os 4 nichos ativos
            var adapted = VaelArenaRigAdapter.Attach(World.ArenaRig);
            if (adapted != null) return adapted;
            foreach (var mb in World.Root.GetComponentsInChildren<MonoBehaviour>(true)) if (mb is IVaelArena a && !(mb is VaelArenaProxy)) return a;
            var proxy = VaelArenaProxy.Build(World.GuardianArenaRoot, World.GuardianArenaCenter, VaelMoraWorldBuilder.ArenaRadius - 2f);
            proxy.BossSpawn.localPosition = new Vector3(0f, 0.6f, 0f); // estrado central da greybox
            return proxy;
        }

        /// <summary>Cria o Vael se o modelo existir (senão a luta greybox do Guardião continua igual).</summary>
        private bool TryBeginVael(PlanetDiscover.Core.VaelMora.CrystalGuardianFightModifiers mods = null)
        {
            if (Resources.Load<GameObject>(VaelMoraCrystalGuardianBoss.ModelResourcePath) == null && Resources.Load<GameObject>(VaelMoraCrystalGuardianBoss.PrefabResourcePath) == null) return false;
            if (World.CrystalGuardian != null) World.CrystalGuardian.gameObject.SetActive(false);
            if (Vael != null)
            {   // queda na luta → respawn no vestíbulo reinicia o boss: o anterior (presenter, câmera, HUD e modelo) sai de cena
                Vael.OnDefeated -= OnArenaGuardianDefeated;
                Vael.Cam?.Deactivate();
                if (Vael.Model != null) Destroy(Vael.Model.gameObject);
                Destroy(Vael.gameObject);
                Vael = null;
            }
            Vael = VaelBossPresenter.Create(FindVaelArena(), this, World.GuardianArenaRoot, mods: mods ?? Progress?.BuildCrystalGuardianModifiers());
            Vael.OnRootHealPulse = frac =>
            {
                if (_heroHp <= 0f) return;
                float heal = HeroMaxHp * Mathf.Clamp01(frac);
                _heroHp = Mathf.Min(HeroMaxHp, _heroHp + heal);
                if (_heroUnit != null) _heroUnit.CurrentHp = Mathf.RoundToInt(_heroHp);
                _hud?.Toast(LocalizationCatalog.T("Raízes Ancestrais restauram sua energia!", "Ancestral Roots restore your energy!", Lang), 1.8f);
            };
            Vael.OnDefeated += OnArenaGuardianDefeated;
            _vaelBegun = false;
            return true;
        }

        private void TickVael(float dt, Vector3 feet)
        {
            if (Vael == null) return;
            float dist = Vector3.Distance(Flat(feet), Flat(World.GuardianArenaCenter));
            if (!_vaelBegun && !Vael.Defeated && (Progress == null || !Progress.VaelDefeated)
                && dist < VaelMoraWorldBuilder.ArenaPillarRing + 10f)
            {
                if (BossBuffWarningModalOverlay.IsAnyOpen) return;
                if (!BossVideoBlocking && !CutsceneVideoOverlayController.AnyPlaying
                    && BossBuffWarningModalOverlay.TryShowForBoss(
                        Session,
                        "vm_boss_vael",
                        fallbackDisplayName: LocalizationCatalog.T("Vael, Guardião do Cristal", "Vael, Crystal Guardian", Lang),
                        fallbackLevel: VaelMoraCombatRules.CrystalGuardianLevel,
                        isFinalBoss: true,
                        unitId: _heroUnit?.UnitId,
                        isBossDefeated: false))
                    return;
            }
            if (!_vaelBegun && dist < VaelMoraWorldBuilder.ArenaPillarRing + 6f)
            { _vaelBegun = true; HideOtherBossHuds("vael"); Vael.Begin(); SealArena(true); } // sem checkpoint: a passagem sul fecha até a vitória/queda
            if (_vaelBegun) Vael.Tick(dt);
        }

        private void NotifyVaelDash(Vector3 pos, Vector3 wish)
        {
            if (Vael != null && _vaelBegun && wish.sqrMagnitude > 0.01f) Vael.NotifyDash(pos + wish.normalized * 14f * 0.3f);
        }

        // ---- depuração
        public void DebugBeginVael() { if (Vael != null && !_vaelBegun) { _vaelBegun = true; HideOtherBossHuds("vael"); Vael.Begin(); SealArena(true); } }
    }
}
