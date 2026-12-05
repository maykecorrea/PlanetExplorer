using System.Collections.Generic;
using System.Text;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.World;
using UnityEngine;

namespace PlanetDiscover.Presentation.ShipAlive
{
    /// <summary>
    /// Instalador e relógio da "Nave Viva" (Nave-Mãe): reator de cristais com energia fluindo, mapa holográfico 3D real
    /// na Ponte, telas/indicadores/anéis de luz vivos, tripulação nos postos e correção do Checkpoint tombado.
    /// Fica no mesmo GameObject do MotherShipInteriorRuntimeController. Qualidade: PC = completo; Mobile/modo leve = reduzido.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MotherShipAliveFx : MonoBehaviour
    {
        public const string CheckpointModelName = "Socket_L2_ShipCheckpoint_Model3D";
        public const float CheckpointUprightHeight = 1.0f;

        private MotherShipInteriorRuntimeController _ctrl;
        private ReactorEnergyFx _reactor;
        private StarMapHologramFx _holo;
        private ShipConsolesAndTrimFx _consoles;
        private MotherShipCrewDirector _crew;
        private GameObject _fxRoot;
        private bool _built;
        private readonly StringBuilder _log = new StringBuilder();

        public ShipAliveTier Tier { get; private set; } = ShipAliveTier.High;
        public ReactorEnergyFx Reactor => _reactor;
        public StarMapHologramFx Hologram => _holo;
        public ShipConsolesAndTrimFx Consoles => _consoles;
        public MotherShipCrewDirector Crew => _crew;

        private static float? _captureTime;
        private static MotherShipAliveFx _last;

        public static MotherShipAliveFx Install(MotherShipInteriorRuntimeController ctrl, GameSession session, bool forceAllCrew = false)
        {
            if (ctrl == null) return null;
            var fx = ctrl.GetComponent<MotherShipAliveFx>() ?? ctrl.gameObject.AddComponent<MotherShipAliveFx>();
            fx.Build(ctrl, session, forceAllCrew);
            return fx;
        }

        /// <summary>Para o harness de captura em batch (EditMode): instala com todos os tripulantes visíveis.</summary>
        public static string InstallForCapture(MotherShipInteriorRuntimeController ctrl)
        {
            var fx = Install(ctrl, new GameSession(), forceAllCrew: true);
            return fx != null ? fx._log.ToString() : "null";
        }

        public static void SetCaptureTime(float t)
        {
            _captureTime = t;
            Shader.SetGlobalFloat(ShipAliveKit.ShipTimeId, t);
            if (_last != null)
            {
                _last.TickAll(t);
                _last._reactor?.SimulateForCapture(t);
            }
        }

        public static string DescribeForCapture() => _last != null ? _last._log.ToString() : "";

        private void Build(MotherShipInteriorRuntimeController ctrl, GameSession session, bool forceAllCrew)
        {
            if (_built) return;
            _built = true;
            _last = this;
            MotherShipRuntimeBlockers.ClearOwnerPrefix(MotherShipCrewDirector.BlockerOwnerPrefix);
            _ctrl = ctrl;
            Tier = ShipAliveKit.ResolveTier(PerformanceProfile.IsLowSpec, QualitySettings.GetQualityLevel(), QualitySettings.names.Length);
            _log.AppendLine($"ShipAlive tier={Tier} quality={QualitySettings.GetQualityLevel()}/{QualitySettings.names.Length} lowSpec={PerformanceProfile.IsLowSpec}");

            var deck1 = GameObject.Find("Deck1_Cockpit_Bridge");
            var deck2 = GameObject.Find("Deck2_EngineRoom_And_DwarfBay");
            var deck3 = GameObject.Find("Deck3_Kitchen_And_CrewQuarters");
            var room1 = GameObject.Find("mothership_deck1_cockpit_Room3D");
            var room2 = GameObject.Find("mothership_deck2_engineroom_Room3D");
            var room3 = GameObject.Find("mothership_deck3_quarters_Room3D");
            _fxRoot = new GameObject("MotherShip_AliveFx");

            try { _reactor = new ReactorEnergyFx(deck2 != null ? deck2.transform : _fxRoot.transform, room2, Tier); _log.AppendLine($"reactor ok crystalsMPB={_reactor.CrystalRendererCount} {_reactor.CrystalDiagnostics}"); }
            catch (System.Exception ex) { Debug.LogWarning("[ShipAlive] reator: " + ex); }
            try
            {
                _holo = new StarMapHologramFx(deck1 != null ? deck1.transform : _fxRoot.transform, session?.Galaxy, Tier);
                _log.AppendLine($"hologram ok planets={_holo.Planets.Count} current={_holo.CurrentPlanetId}");
            }
            catch (System.Exception ex) { Debug.LogWarning("[ShipAlive] holomapa: " + ex); }
            try
            {
                _consoles = new ShipConsolesAndTrimFx(_fxRoot.transform, new[] { room1, room2, room3 }, Tier);
                _log.AppendLine($"consoles ok screens={_consoles.ScreenCount} indicators={_consoles.IndicatorCount}");
            }
            catch (System.Exception ex) { Debug.LogWarning("[ShipAlive] consoles: " + ex); }

            var cp = GameObject.Find(CheckpointModelName);
            if (cp != null)
            {
                bool changed = FixCheckpointUpright(cp, CheckpointUprightHeight);
                var b = Bounds(cp);
                _log.AppendLine($"checkpoint fixed={changed} rot={cp.transform.localEulerAngles} size={b.size} minY={b.min.y:F3}");
                AddCheckpointBaseGlow(cp, deck2 != null ? deck2.transform : _fxRoot.transform);
            }

            try { _crew = new MotherShipCrewDirector(_fxRoot.transform, session, ctrl, forceAllCrew, _log); }
            catch (System.Exception ex) { Debug.LogWarning("[ShipAlive] tripulação: " + ex); _log.AppendLine("crew FAIL " + ex.Message); }

            if (cp != null) RegisterCheckpointBlocker(cp);

            TickAll(_captureTime ?? Time.time);
        }

        /// <summary>Base do checkpoint vira obstáculo na máscara de caminhada (herói e pet contornam); valida junto com a tripulação do deck 2.</summary>
        private void RegisterCheckpointBlocker(GameObject cp)
        {
            var b = Bounds(cp);
            const MotherShipDeckLevel deck = MotherShipDeckLevel.Level2_EngineRoom;
            var nav = MotherShipInteriorGridData.GetNavBounds(deck);
            var pts = new System.Collections.Generic.List<Vector3>();
            if (_crew != null)
                foreach (var pc in _crew.Placed) if (pc.Resolved && pc.Actor != null && pc.Station.Deck == deck) pts.Add(new Vector3(pc.ResolvedXZ.x, 0f, pc.ResolvedXZ.y));
            pts.Add(new Vector3(b.center.x, 0f, b.center.z));
            CrewStationResolver.ValidatePathsStayOpen(nav, MotherShipCrewDirector.PathSeeds(deck), pts, CrewStationResolver.CheckpointBlockerHalfSize, out int sealedCells, out int seedsLost);
            _log.AppendLine($"checkpoint blocker at=({b.center.x:F2},{b.center.z:F2}) deck2+tripulação celulasIsoladas={sealedCells} sementesPerdidas={seedsLost}");
            MotherShipRuntimeBlockers.AddWorldDisc(deck, nav.OffsetX, MotherShipCrewDirector.BlockerOwnerPrefix + "checkpoint", b.center.x, b.center.z, CrewStationResolver.CheckpointBlockerHalfSize);
        }

        // ---------------- Checkpoint tombado ----------------

        /// <summary>Pura: o modelo está deitado se a maior dimensão não é a vertical (pilar octogonal em pé tem Y maior).</summary>
        public static bool IsLyingDown(Vector3 size)
        {
            return size.z > size.y * 1.08f || size.x > size.y * 1.08f;
        }

        /// <summary>
        /// O FBX base_checkpoint_anu (bakeAxisConversion) chega com o eixo de altura em Z (topo com o orbe em -Z):
        /// gira +90° em X para ficar em pé, reescala para a altura final e apoia a base no chão do socket.
        /// Idempotente.
        /// </summary>
        public static bool FixCheckpointUpright(GameObject model, float targetHeight)
        {
            if (model == null) return false;
            bool changed = false;
            var b = Bounds(model);
            if (IsLyingDown(b.size))
            {
                model.transform.localRotation = Quaternion.Euler(90f, 0f, 0f) * model.transform.localRotation;
                changed = true;
                b = Bounds(model);
            }
            if (b.size.y > 0.01f && Mathf.Abs(b.size.y - targetHeight) > 0.02f)
            {
                model.transform.localScale *= targetHeight / b.size.y;
                changed = true;
                b = Bounds(model);
            }
            var parent = model.transform.parent;
            float groundY = parent != null ? parent.position.y : 0f;
            Vector3 centerOffset = new Vector3(parent != null ? parent.position.x - b.center.x : 0f, groundY - b.min.y, parent != null ? parent.position.z - b.center.z : 0f);
            if (centerOffset.sqrMagnitude > 1e-6f) { model.transform.position += centerOffset; changed = true; }
            return changed;
        }

        private static void AddCheckpointBaseGlow(GameObject cp, Transform parent)
        {
            var b = Bounds(cp);
            var mat = ShipAliveKit.Energy("Checkpoint_BaseRings", new Color(0.2f, 1.2f, 2.0f, 1f), new Color(2.6f, 1.8f, 0.6f, 1f), 2f, speed: 0.35f, sharp: 2.5f, baseLevel: 0.45f, alpha: 0.9f);
            mat.SetVector("_Rings", new Vector4(0.62f, 0.78f, 0f, 0f));
            mat.SetFloat("_RingWidth", 0.03f);
            mat.SetFloat("_Comets", 2f);
            float size = Mathf.Max(b.size.x, b.size.z) * 1.9f;
            ShipAliveKit.MeshObject("Checkpoint_BaseRings", parent, ShipAliveKit.FlatQuad(size, size, "CheckpointRings"), mat, new Vector3(b.center.x, b.min.y + 0.008f, b.center.z));
        }

        private static Bounds Bounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>(true);
            if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
            var b = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
            return b;
        }

        // ---------------- relógio ----------------

        private void Update()
        {
            if (!_built) return;
            float t = _captureTime ?? Time.time;
            TickAll(t);
        }

        private void TickAll(float t)
        {
            Shader.SetGlobalFloat(ShipAliveKit.ShipTimeId, t);
            var deck = _ctrl != null ? _ctrl.ActiveDeck : MotherShipDeckLevel.Level2_EngineRoom;
            bool capture = _captureTime.HasValue;
            _reactor?.Tick(t, capture || deck == MotherShipDeckLevel.Level2_EngineRoom);
            if (_holo != null && (capture || deck == MotherShipDeckLevel.Level1_Cockpit))
                _holo.Tick(t, ResolveCameraPos());
            _consoles?.Tick(t);
        }

        private Vector3 ResolveCameraPos()
        {
            if (_ctrl != null && _ctrl.ShipCamera != null && Application.isPlaying) return _ctrl.ShipCamera.transform.position;
            if (_ctrl != null && _ctrl.Deck1CameraPos != null) return _ctrl.Deck1CameraPos.position;
            var cam = Camera.main;
            return cam != null ? cam.transform.position : new Vector3(-31.4f, 2f, 9f);
        }

        private void OnDestroy()
        {
            _reactor?.RestoreCrystalMaterials();
            MotherShipRuntimeBlockers.ClearOwnerPrefix(MotherShipCrewDirector.BlockerOwnerPrefix);
            if (_last == this) _last = null;
        }
    }
}
