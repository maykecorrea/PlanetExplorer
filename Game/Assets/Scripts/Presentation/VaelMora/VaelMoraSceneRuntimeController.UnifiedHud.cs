using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Navigation;
using PlanetDiscover.Core.VaelMora;
using PlanetDiscover.Presentation.Input;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.VaelMora
{
    /// <summary>
    /// Fonte de minimapa para o planeta Vael-Mora (500×500 m) no mesmo componente oficial
    /// <see cref="KharDunHudMinimap"/> usado em Khar-Dûn — garantindo 100% de paridade UI/UX em solo.
    /// </summary>
    internal sealed class VaelMoraMinimapSceneSource : IKharDunMinimapSource
    {
        private readonly VaelMoraSceneRuntimeController _ctrl;
        private readonly WalkGridNavGraph _nav;

        public VaelMoraMinimapSceneSource(VaelMoraSceneRuntimeController ctrl)
        {
            _ctrl = ctrl;
            const int cells = 100;
            const float tileMeters = VaelMoraLayout.Size / cells; // 5.0 m por célula
            _nav = new WalkGridNavGraph(
                cells,
                cells,
                tileMeters,
                0.5f,
                walkable: (gx, gy) =>
                {
                    float wx = (gx + 0.5f) * tileMeters;
                    float wz = ((cells - 1) - gy + 0.5f) * tileMeters;
                    var p = new VmVec2(wx, wz);
                    if (!VaelMoraLayout.IsInsideMap(p)) return false;
                    if (VaelMoraLayout.IsAcidWater(p, eastShortcutOpen: true)) return false;
                    if (VaelMoraLayout.IsChasm(p)) return false;
                    return true;
                },
                elevationSteps: (gx, gy) =>
                {
                    float wx = (gx + 0.5f) * tileMeters;
                    float wz = ((cells - 1) - gy + 0.5f) * tileMeters;
                    var p = new VmVec2(wx, wz);
                    if (VmVec2.Distance(p, VaelMoraLayout.TempleHallCenter) <= VaelMoraLayout.TempleHallRadius) return 2;
                    if (VmVec2.Distance(p, VaelMoraLayout.Center) <= VaelMoraLayout.GateIslandRadius) return 1;
                    return 0;
                });
        }

        public WalkGridNavGraph Nav => _nav;

        public string ZoneTitle
        {
            get
            {
                if (_ctrl == null || _ctrl.Hero == null) return "VAEL-MORA";
                var z = VaelMoraLayout.ZoneAt(new VmVec2(_ctrl.Hero.position.x, _ctrl.Hero.position.z));
                foreach (var def in VaelMoraLayout.Zones)
                {
                    if (def.Zone == z)
                        return LocalizationCatalog.T(def.NamePt, def.NameEn, GameSettingsManager.CurrentLanguage).ToUpperInvariant();
                }
                return "VAEL-MORA";
            }
        }

        public bool IsCave => _ctrl != null && _ctrl.Mode == VmMode.Abyss;
        public Transform Hero => _ctrl != null ? _ctrl.Hero : null;
        public Transform Partner => _ctrl != null ? _ctrl.Valerius : null;
        public float CameraYawDegrees => _ctrl != null && Camera.main != null ? Camera.main.transform.eulerAngles.y : 0f;

        public void CollectMarkers(List<KharDunHudMinimap.Marker> into)
        {
            if (into == null || _ctrl == null) return;

            // Base / Ponto de descanso na Margem dos Destroços
            into.Add(new KharDunHudMinimap.Marker
            {
                Kind = KharDunHudMinimap.MarkerKind.Base,
                WorldX = VaelMoraLayout.RestPoint.X,
                WorldZ = VaelMoraLayout.RestPoint.Z,
                Label = "BASE"
            });

            // Companheira Aurelia
            if (_ctrl.Aurelia != null)
            {
                into.Add(new KharDunHudMinimap.Marker
                {
                    Kind = KharDunHudMinimap.MarkerKind.Ally,
                    WorldX = _ctrl.Aurelia.position.x,
                    WorldZ = _ctrl.Aurelia.position.z
                });
            }

            // Bosses principais de Vael-Mora (Clareira, Serpente, Abismo)
            into.Add(new KharDunHudMinimap.Marker
            {
                Kind = KharDunHudMinimap.MarkerKind.Boss,
                WorldX = VaelMoraLayout.GiantTreeArena.X,
                WorldZ = VaelMoraLayout.GiantTreeArena.Z
            });
            into.Add(new KharDunHudMinimap.Marker
            {
                Kind = KharDunHudMinimap.MarkerKind.Boss,
                WorldX = VaelMoraLayout.SerpentAltar.X,
                WorldZ = VaelMoraLayout.SerpentAltar.Z
            });
            into.Add(new KharDunHudMinimap.Marker
            {
                Kind = KharDunHudMinimap.MarkerKind.Exit,
                WorldX = VaelMoraLayout.AbyssDivePoint.X,
                WorldZ = VaelMoraLayout.AbyssDivePoint.Z
            });

            // Templo do Pêndulo / Portão de Luz (missão)
            into.Add(new KharDunHudMinimap.Marker
            {
                Kind = KharDunHudMinimap.MarkerKind.Mission,
                WorldX = VaelMoraLayout.Center.X,
                WorldZ = VaelMoraLayout.Center.Z,
                Label = LocalizationCatalog.T("PORTÃO DE LUZ", "GATE OF LIGHT", GameSettingsManager.CurrentLanguage)
            });
        }
    }

    public sealed partial class VaelMoraSceneRuntimeController
    {
        private Canvas _unifiedHudCanvas;
        private CompactSceneVitalsAndClassBarHud _unifiedCompactHud;
        private KharDunHudMinimap _vmMinimap;
        private VaelMoraMinimapSceneSource _vmMinimapSource;
        private HudSideItemsDock _vmItemsDock;
        private SaveSlotsModalPanel _vmSaveSlots;
        private bool _unifiedHudBuilt;

        private void EnsureUnifiedGroundHud()
        {
            if (_unifiedHudBuilt) return;
            _unifiedHudBuilt = true;

            if (Session == null)
                Session = KharDunSceneRuntimeController.SharedPhase1Session ?? new GameSession();
            KharDunSceneRuntimeController.SharedPhase1Session = Session;

            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var cGo = new GameObject("VaelMoraUnifiedHudCanvas");
            cGo.transform.SetParent(transform, false);
            _unifiedHudCanvas = cGo.AddComponent<Canvas>();
            _unifiedHudCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _unifiedHudCanvas.sortingOrder = 100;
            if (cGo.GetComponent<GraphicRaycaster>() == null) cGo.AddComponent<GraphicRaycaster>();
            var scaler = cGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            // 1) Cartão do Herói + Party (topo-esquerdo) + Barras Líquidas de HP/MP/EXP + 8 Skills da Classe (rodapé)
            _unifiedCompactHud = gameObject.GetComponent<CompactSceneVitalsAndClassBarHud>()
                              ?? gameObject.AddComponent<CompactSceneVitalsAndClassBarHud>();
            _unifiedCompactHud.Initialize(cGo.transform, Session, font, showSkillSlots: true);

            // 2) Trilho Direito Completo: Minimapa + Feed de Saque + Dock Lateral de Itens/Poções
            LootFeedOverlay.Ensure();
            LootFeedOverlay.ConfigureRightColumn(LootFeedLayout.Top, LootFeedLayout.DefaultBottomReserve);
            LowHpBloodOverlay.Ensure().BindSession(Session);

            _vmMinimapSource = new VaelMoraMinimapSceneSource(this);
            _vmMinimap = KharDunHudMinimap.Build(cGo.transform, font, _vmMinimapSource);
            _vmItemsDock = HudSideItemsDock.Build(cGo.transform, font, Session, BuildVaelMoraShortcutHost, msg => _hud?.Toast(msg, 3f));

            // 3) Modais completos do jogo ([I] Ficha/Inventário, [K] Skills, [B] Bestiário, [ESC] Config, [F5] Save)
            if (_vmSaveSlots == null)
                _vmSaveSlots = gameObject.GetComponent<SaveSlotsModalPanel>() ?? gameObject.AddComponent<SaveSlotsModalPanel>();
            GameplayUiRuntime.Ensure(gameObject, Session);
            var menu = FindFirstObjectByType<HudShortcutsMenu>();
            menu?.SetHostFactory(BuildVaelMoraShortcutHost);

            // Oculta a barrinha verde provisória e textos soltos/cortados do VaelMoraHud legado
            _hud?.EnableUnifiedHudMode();
        }

        private GameplayShortcutHost BuildVaelMoraShortcutHost()
        {
            var ui = GameplayUiRuntime.Ensure(gameObject, Session);
            return ui.BuildHost(
                Session,
                "",
                toggleMap: () => _vmMinimap?.CycleMode(),
                quickSave: () =>
                {
                    if (Session == null) return;
                    if (_vmSaveSlots == null) _vmSaveSlots = gameObject.AddComponent<SaveSlotsModalPanel>();
                    _vmSaveSlots.Open(Session, "Vael-Mora · Save Rápido");
                },
                cycleMinimap: () => _vmMinimap?.CycleMode());
        }

        private void TickUnifiedGroundHud()
        {
            if (!_unifiedHudBuilt) return;

            // Sincroniza o HP do combate de Vael-Mora com o herói da Session para as barras líquidas do HUD
            var hero = (Session?.PlayerSquad != null && Session.PlayerSquad.Count > 0) ? Session.PlayerSquad[0] : null;
            if (hero != null && hero.MaxHp > 0)
            {
                float ratio = Mathf.Clamp01(_heroHp / 1000f);
                int syncedHp = Mathf.Clamp(Mathf.RoundToInt(hero.MaxHp * ratio), 0, hero.MaxHp);
                if (hero.CurrentHp != syncedHp)
                    hero.CurrentHp = syncedHp;
            }

            // Atalho [N] alterna Minimapa (Canto -> Expandido -> Oculto) igual em Khar-Dûn
            if (!UIInputBlocker.AreGameplayKeysBlocked)
            {
                var kb = Keyboard.current;
                if (kb != null && kb.nKey.wasPressedThisFrame)
                    _vmMinimap?.CycleMode();
            }
        }
    }
}
