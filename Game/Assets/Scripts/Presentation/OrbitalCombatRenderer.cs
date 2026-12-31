using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Presentation.Input;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation
{
    public sealed class OrbitalShipClickTag : MonoBehaviour
    {
        public string ActorId;
        public bool IsPlayerFleet;
        public bool IsBossPart;
        public OrbitalBossPartKind BossPartKind;
    }

    internal sealed class BossPartVisualRig
    {
        public GameObject ShieldGenNode;
        public GameObject TurretsNode;
        public GameObject CoreNode;
        public bool ShieldWasAlive = true;
        public bool TurretsWereAlive = true;
    }

    internal class OrbitalProjectileVfx
    {
        public GameObject Go;
        public Vector3 StartPos;
        public Vector3 EndPos;
        public float Elapsed;
        public float Duration;
    }

    internal class OrbitalExplosionVfx
    {
        public GameObject Go;
        public float Elapsed;
        public float Duration;
        public float MaxScale = 2.25f;
    }

    /// <summary>
    /// Renderizador 3D do Combate Cósmico Tático:
    /// - Nave-Mãe (Gota d'Água) + Esquadras Aliadas/Inimigas + Boss Orbital (3 partes) + Sifão Quântico
    /// - Apagão Iônico: oculta barras inimigas no 3D; leitura visual real por faíscas de dano no casco + esfera de carga no canhão!
    /// - Visão do Marechal (0.25x): linhas vetoriais táticas acesas entre naves e alvos + retícula dourada no alvo focado!
    /// - VFX 3D de todos os eventos (Espelho de Fase, Poço Gravitacional, Erupção Solar, Névoa Cristalina) e skills ([1..4]).
    /// </summary>
    public class OrbitalCombatRenderer : MonoBehaviour
    {
        private PixelArtGenerator _art;
        private Material _litTemplate;
        private Material _transparentTemplate;
        private Material _lineMat;
        private Transform _root;

        private readonly Dictionary<string, GameObject> _shipObjects = new Dictionary<string, GameObject>();
        private readonly Dictionary<string, GameObject> _hpBarRoots = new Dictionary<string, GameObject>();
        private readonly Dictionary<string, Transform> _hpBarFills = new Dictionary<string, Transform>();
        private readonly Dictionary<string, Transform> _shieldBarFills = new Dictionary<string, Transform>();
        private readonly Dictionary<string, GameObject> _shieldDomes = new Dictionary<string, GameObject>();
        private readonly Dictionary<string, GameObject> _damageSparks = new Dictionary<string, GameObject>();
        private readonly Dictionary<string, GameObject> _specialChargeOrbs = new Dictionary<string, GameObject>();
        private readonly Dictionary<string, List<ShipThrusterVfxRig>> _shipThrusters = new Dictionary<string, List<ShipThrusterVfxRig>>();
        private readonly Dictionary<string, bool> _shipThrusterOverdrive = new Dictionary<string, bool>();
        private readonly Dictionary<string, float> _shipThrusterPhases = new Dictionary<string, float>();
        private readonly Dictionary<string, LineRenderer> _tacticalVectorLines = new Dictionary<string, LineRenderer>();
        private readonly Dictionary<string, BossPartVisualRig> _bossPartRigs = new Dictionary<string, BossPartVisualRig>();

        private readonly List<OrbitalProjectileVfx> _projectiles = new List<OrbitalProjectileVfx>();
        private readonly List<OrbitalExplosionVfx> _explosions = new List<OrbitalExplosionVfx>();
        private readonly List<Material> _runtimeMaterials = new List<Material>();
        private static Mesh _sharedUnitQuadMesh;
        private static Mesh _sharedFallbackOctaMesh;

        private GameObject _targetPlanetSphere;
        private GameObject _focusReticleRing;
        private GameObject _phaseMirrorWall;
        private GameObject _gravityWellVortex;
        private GameObject _crystalMistPocket;
        private GameObject _solarEruptionWave;
        private string _builtPlanetId;
        private float _lastTimeScale = 1.0f;

        // Arremate 2: Áudio do Diretor de Órbita (telegrafia 3.5s) + Zumbido Grave dos Motores em 0.25x
        private AudioSource _engineHumSource;
        private AudioSource _eventSfxSource;
        private readonly Dictionary<OrbitalDynamicEventKind, AudioClip> _eventClips = new Dictionary<OrbitalDynamicEventKind, AudioClip>();
        private OrbitalDynamicEventKind _lastTelegraphedEventKind = OrbitalDynamicEventKind.None;
        private int _lastTelegraphedEventCount = -1;

        // Arremate 4: Câmera Orbital Livre + Zoom no Combate Cósmico (ideal para inspecionar no Apagão Iônico!)
        private float _camYawDeg;
        private float _camPitchDeg = 24f;
        private float _camDistance = 24f;
        private float _camTargetYawDeg;
        private float _camTargetPitchDeg = 24f;
        private float _camTargetDistance = 24f;
        public float TacticalCameraDistance => _camDistance;
        public float TacticalCameraYaw => _camYawDeg;
        public float EngineHumPitch => _engineHumSource != null ? _engineHumSource.pitch : 1.0f;

        public void Initialize(PixelArtGenerator art)
        {
            _art = art;
            _litTemplate = Resources.Load<Material>("HD2D_LitTemplate");
            _transparentTemplate = Resources.Load<Material>("HD2D_TransparentTemplate");
            if (_litTemplate == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                _litTemplate = new Material(shader);
            }
            if (_transparentTemplate == null) _transparentTemplate = _litTemplate;
            _lineMat = new Material(Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit"));

            _root = new GameObject("OrbitalCombatRoot").transform;
            _root.SetParent(transform, false);
            _root.gameObject.SetActive(false);

            EnsureAudioSources();
        }

        private void OnDestroy()
        {
            ClearArena();
            if (_lineMat != null)
            {
                SafeDestroy(_lineMat);
                _lineMat = null;
            }
        }

        public void SetVisible(bool visible)
        {
            if (_root != null) _root.gameObject.SetActive(visible);
            if (_engineHumSource != null)
            {
                if (visible && Application.isPlaying)
                {
                    if (!_engineHumSource.isPlaying) _engineHumSource.Play();
                }
                else if (_engineHumSource.isPlaying)
                {
                    _engineHumSource.Stop();
                }
            }
            if (visible)
            {
                _camTargetYawDeg = 0f;
                _camTargetPitchDeg = 24f;
                _camTargetDistance = 24f;
            }
        }

        /// <summary>
        /// Arremate 4: Órbita suave (Botão Direito + Mouse ou Setas) + Zoom (Scroll) durante o Combate Cósmico.
        /// Essencial para aproximar e ler fumaça/faíscas de dano e carga de canhão no Apagão Iônico!
        /// </summary>
        public void UpdateTacticalCamera(float unscaledDt)
        {
            if (_root == null || !_root.gameObject.activeSelf) return;
            var cam = Camera.main;
            if (cam == null) return;

            var mouse = Mouse.current;
            Vector2 orbit = CameraOrbitInput.Poll().OrbitDelta;
            if (orbit.sqrMagnitude > 0f)
            {
                _camTargetYawDeg = CameraOrbitRules.ApplyYaw(_camTargetYawDeg, orbit.x);
                _camTargetPitchDeg = CameraOrbitRules.ApplyPitch(_camTargetPitchDeg, orbit.y, -45f, 85f);
            }
            if (mouse != null && !UIInputBlocker.IsWorldPointerBlocked && !UIInputBlocker.IsModalOpen)
            {
                float scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f)
                    _camTargetDistance = Mathf.Clamp(_camTargetDistance - scroll * 0.024f, 4f, 85f);
            }

            var kb = Keyboard.current;
            if (kb != null && !UIInputBlocker.IsModalOpen)
            {
                if (kb.leftArrowKey.isPressed) _camTargetYawDeg -= 75f * unscaledDt;
                if (kb.rightArrowKey.isPressed) _camTargetYawDeg += 75f * unscaledDt;
                if (kb.upArrowKey.isPressed) _camTargetPitchDeg = Mathf.Clamp(_camTargetPitchDeg + 50f * unscaledDt, -45f, 85f);
                if (kb.downArrowKey.isPressed) _camTargetPitchDeg = Mathf.Clamp(_camTargetPitchDeg - 50f * unscaledDt, -45f, 85f);
            }

            float k = Mathf.Clamp01(unscaledDt * 9f);
            _camYawDeg = Mathf.Lerp(_camYawDeg, _camTargetYawDeg, k);
            _camPitchDeg = Mathf.Lerp(_camPitchDeg, _camTargetPitchDeg, k);
            _camDistance = Mathf.Lerp(_camDistance, _camTargetDistance, k);

            Vector3 pivot = new Vector3(0f, 1.5f, 0f);
            Quaternion rot = Quaternion.Euler(_camPitchDeg, _camYawDeg, 0f);
            Vector3 offset = rot * new Vector3(0f, 0f, -_camDistance);
            cam.transform.position = pivot + offset;
            cam.transform.LookAt(pivot, Vector3.up);
        }

        public void BuildOrSync(OrbitalBattleSimulation battle, PlanetNode targetPlanet)
        {
            if (_root == null || battle == null) return;
            _lastTimeScale = battle.EffectiveTimeScale;

            if (_builtPlanetId != battle.TargetPlanetId)
            {
                ClearArena();
                _builtPlanetId = battle.TargetPlanetId;
                BuildBackdrop(targetPlanet);
                BuildDynamicEventProps();
            }

            bool blackout = battle.IsTelemetryBlackoutActive;
            bool slowMo = battle.TacticalSlowMoActive;

            foreach (var actor in battle.Actors)
            {
                if (!actor.IsAlive)
                {
                    if (_shipObjects.TryGetValue(actor.ActorId, out var deadGo) && deadGo != null && deadGo.activeSelf)
                    {
                        SpawnExplosion(deadGo.transform.position, actor.IsPlayerFleet ? new Color(0.3f, 0.85f, 1f) : new Color(1f, 0.45f, 0.15f), actor.IsOrbitalBoss ? 4.5f : 2.25f);
                        deadGo.SetActive(false);
                    }
                    if (_tacticalVectorLines.TryGetValue(actor.ActorId, out var deadLine) && deadLine != null)
                        deadLine.enabled = false;
                    if (_shipThrusters.TryGetValue(actor.ActorId, out var deadRigs) && deadRigs != null)
                    {
                        float nowDead = Time.time;
                        for (int ri = 0; ri < deadRigs.Count; ri++)
                        {
                            if (deadRigs[ri] != null)
                                deadRigs[ri].ApplyState(0f, 0f, deadRigs[ri].transform.position, nowDead, 0f);
                        }
                    }
                    _shipThrusterOverdrive[actor.ActorId] = false;
                    continue;
                }

                if (!_shipObjects.TryGetValue(actor.ActorId, out var shipGo) || shipGo == null)
                {
                    shipGo = CreateShipVisual(actor);
                    _shipObjects[actor.ActorId] = shipGo;
                }

                shipGo.SetActive(true);
                _shipThrusterOverdrive[actor.ActorId] = actor.OverdriveTimer > 0f;
                Vector3 targetPos = new Vector3(actor.PosX, actor.PosY + 1.2f, actor.PosZ);
                shipGo.transform.position = Vector3.Lerp(shipGo.transform.position, targetPos, 0.35f);

                // Durante Apagão Iônico de Telemetria, esconde barras de HP/Escudo INIMIGAS (leitura pura pelo 3D!)
                bool showBars = actor.IsPlayerFleet || !blackout;
                if (_hpBarRoots.TryGetValue(actor.ActorId, out var barRoot) && barRoot != null)
                    barRoot.SetActive(showBars);

                if (showBars)
                {
                    if (_hpBarFills.TryGetValue(actor.ActorId, out var fillTr) && fillTr != null)
                    {
                        float w = Mathf.Max(0.02f, 1.35f * actor.HpRatio);
                        fillTr.localScale = new Vector3(w, 0.08f, 1f);
                        fillTr.localPosition = new Vector3(-(1.35f - w) * 0.5f, 0f, -0.01f);
                    }
                    if (_shieldBarFills.TryGetValue(actor.ActorId, out var shTr) && shTr != null)
                    {
                        float sw = actor.ShieldRatio > 0.01f ? Mathf.Max(0.02f, 1.35f * actor.ShieldRatio) : 0f;
                        shTr.gameObject.SetActive(sw > 0f);
                        if (sw > 0f)
                        {
                            shTr.localScale = new Vector3(sw, 0.055f, 1f);
                            shTr.localPosition = new Vector3(-(1.35f - sw) * 0.5f, 0.095f, -0.01f);
                        }
                    }
                }

                // Domo de Escudo Quântico [2]
                if (_shieldDomes.TryGetValue(actor.ActorId, out var dome) && dome != null)
                {
                    dome.SetActive(actor.ShieldDomeTimer > 0f);
                    if (dome.activeSelf)
                        dome.transform.Rotate(0f, 35f * Time.deltaTime, 0f, Space.Self);
                }

                // Dano 3D visível no casco (faíscas/fumaça abaixo de 55% HP — essencial durante o Apagão Iônico!)
                if (_damageSparks.TryGetValue(actor.ActorId, out var spark) && spark != null)
                {
                    bool damaged = actor.HpRatio < 0.55f;
                    spark.SetActive(damaged);
                    if (damaged)
                    {
                        float pulse = 0.25f + (1f - actor.HpRatio) * 0.65f + Mathf.PingPong(Time.time * 6f, 0.25f);
                        spark.transform.localScale = Vector3.one * pulse;
                    }
                }

                // Brilho crescente de carga do Especial no canhão inimigo (legível no 3D durante Apagão Iônico!)
                if (_specialChargeOrbs.TryGetValue(actor.ActorId, out var chargeOrb) && chargeOrb != null)
                {
                    bool charging = actor.SpecialChargeProgress > 0.12f;
                    chargeOrb.SetActive(charging);
                    if (charging)
                    {
                        float s = 0.25f + actor.SpecialChargeProgress * 1.45f;
                        chargeOrb.transform.localScale = Vector3.one * s;
                    }
                }
            }

            // Retícula dourada no alvo focado manualmente
            SyncFocusReticle(battle);

            // Linhas vetoriais táticas acendem na Câmera Lenta Tática (Visão do Marechal 0.25x)!
            SyncTacticalVectorLines(battle, slowMo);

            // Eventos Dinâmicos 3D (Espelho de Fase, Poço Gravitacional, Névoa Cristalina, Erupção Solar)
            SyncDynamicEventVisuals(battle);

            // Arremate 3: Sincroniza os 3 Módulos Luminosos 3D do Boss Orbital (e explode cada parte individualmente!)
            SyncBossPartModules(battle);

            // Arremate 2: Áudio de telegrafia do Diretor de Órbita + Pitch Grave em 0.25x (Visão do Marechal)
            SyncTacticalAudio(battle);

            // Dispara projéteis e vigas visuais 3D para cada evento recente de combate
            foreach (var shot in battle.RecentShotEvents)
            {
                if (_shipObjects.TryGetValue(shot.AttackerActorId, out var atkGo) &&
                    _shipObjects.TryGetValue(shot.TargetActorId, out var tgtGo))
                {
                    if (shot.IsSolarCannonBeam)
                        SpawnBeamVfx(atkGo.transform.position, tgtGo.transform.position, shot.IsReflectedMirrorShot ? new Color(1f, 0.22f, 0.36f) : new Color(1f, 0.84f, 0.25f));
                    else if (shot.IsEmpWave)
                        SpawnExplosion(atkGo.transform.position, new Color(0.24f, 0.86f, 1f), 7.5f);
                    else
                        SpawnShotVfx(atkGo.transform.position, tgtGo.transform.position, shot.VfxKind);

                    if (shot.TargetDestroyed)
                        SpawnExplosion(tgtGo.transform.position, new Color(1f, 0.55f, 0.12f), 2.4f);
                }
            }
        }

        private void SyncFocusReticle(OrbitalBattleSimulation battle)
        {
            if (_focusReticleRing == null) return;
            if (!string.IsNullOrEmpty(battle.ManualFocusTargetActorId) &&
                _shipObjects.TryGetValue(battle.ManualFocusTargetActorId, out var focusGo) &&
                focusGo != null && focusGo.activeSelf)
            {
                _focusReticleRing.SetActive(true);
                _focusReticleRing.transform.position = focusGo.transform.position;
                _focusReticleRing.transform.Rotate(0f, 75f * Time.unscaledDeltaTime, 0f, Space.Self);
            }
            else
            {
                _focusReticleRing.SetActive(false);
            }
        }

        private void SyncTacticalVectorLines(OrbitalBattleSimulation battle, bool slowMo)
        {
            foreach (var actor in battle.Actors)
            {
                if (!_tacticalVectorLines.TryGetValue(actor.ActorId, out var lr) || lr == null) continue;
                GameObject aGo = null;
                GameObject tGo = null;
                bool show = slowMo && actor.IsAlive && actor.IsPlayerFleet &&
                            !string.IsNullOrEmpty(actor.CurrentTargetActorId) &&
                            _shipObjects.TryGetValue(actor.ActorId, out aGo) && aGo != null && aGo.activeSelf &&
                            _shipObjects.TryGetValue(actor.CurrentTargetActorId, out tGo) && tGo != null && tGo.activeSelf;
                lr.enabled = show;
                if (show)
                {
                    lr.SetPosition(0, aGo.transform.position);
                    lr.SetPosition(1, tGo.transform.position);
                    bool isManual = string.Equals(actor.CurrentTargetActorId, battle.ManualFocusTargetActorId, StringComparison.OrdinalIgnoreCase);
                    Color c = isManual ? new Color(1f, 0.84f, 0.24f, 0.88f) : new Color(0.22f, 0.88f, 1f, 0.52f);
                    lr.startColor = c;
                    lr.endColor = c;
                }
            }
        }

        private void SyncDynamicEventVisuals(OrbitalBattleSimulation battle)
        {
            var ev = battle.EventDirector.CurrentEvent;
            bool isTele = ev.Stage == OrbitalEventStage.Telegraphing;
            bool isActive = ev.Stage == OrbitalEventStage.Active;

            if (_phaseMirrorWall != null)
            {
                bool show = (isTele || isActive) && ev.Kind == OrbitalDynamicEventKind.PhaseMirrorCloud;
                _phaseMirrorWall.SetActive(show);
                if (show)
                {
                    _phaseMirrorWall.transform.position = new Vector3(ev.WorldX, 1.4f, 0f);
                    float thickness = isActive ? 0.35f : 0.12f;
                    _phaseMirrorWall.transform.localScale = new Vector3(thickness, 5.5f, 15.5f);
                }
            }

            if (_gravityWellVortex != null)
            {
                bool show = (isTele || isActive) && ev.Kind == OrbitalDynamicEventKind.ErraticGravityWell;
                _gravityWellVortex.SetActive(show);
                if (show)
                {
                    _gravityWellVortex.transform.position = new Vector3(ev.WorldX, 1.2f, ev.WorldZ);
                    float sc = isActive ? (2.2f + Mathf.Sin(Time.time * 5f) * 0.35f) : 1.0f;
                    _gravityWellVortex.transform.localScale = Vector3.one * sc;
                    _gravityWellVortex.transform.Rotate(25f * Time.deltaTime, 90f * Time.deltaTime, 0f, Space.Self);
                }
            }

            if (_crystalMistPocket != null)
            {
                bool show = (isTele || isActive) && ev.Kind == OrbitalDynamicEventKind.AetherionCrystalMist;
                _crystalMistPocket.SetActive(show);
                if (show)
                    _crystalMistPocket.transform.Rotate(0f, 18f * Time.deltaTime, 0f, Space.Self);
            }

            if (_solarEruptionWave != null)
            {
                bool show = (isTele || isActive) && ev.Kind == OrbitalDynamicEventKind.PyrosSolarEruption;
                _solarEruptionWave.SetActive(show);
                if (show)
                {
                    float sc = isActive ? (12f + ev.StageTimer * 16f) : (2.5f + ev.TelegraphProgress01 * 4f);
                    _solarEruptionWave.transform.localScale = new Vector3(sc, sc * 0.35f, sc);
                }
            }
        }

        private void BuildDynamicEventProps()
        {
            // Retícula de Foco de Alvo
            _focusReticleRing = new GameObject("FocusTargetReticleRing");
            _focusReticleRing.transform.SetParent(_root, false);
            var lr = _focusReticleRing.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.loop = true;
            lr.widthMultiplier = 0.10f;
            lr.material = _lineMat;
            Color gold = new Color(1.00f, 0.84f, 0.24f, 0.96f);
            lr.startColor = gold;
            lr.endColor = gold;
            const int segs = 32;
            lr.positionCount = segs;
            for (int i = 0; i < segs; i++)
            {
                float a = (i / (float)segs) * Mathf.PI * 2f;
                lr.SetPosition(i, new Vector3(Mathf.Cos(a) * 1.45f, 0f, Mathf.Sin(a) * 1.45f));
            }
            _focusReticleRing.SetActive(false);

            // Membrana Espelho de Fase (AAA SpaceProps)
            _phaseMirrorWall = InstantiateSpaceProp("Models/SpaceProps/space_phase_mirror_wall", "PhaseMirrorCloudWall", _root);
            var mMat = CreateTransparentUrpMaterial(new Color(0.35f, 0.92f, 1.00f, 0.32f), new Color(0.55f, 1.25f, 1.50f), additive: true);
            ApplyMaterialToAllRenderers(_phaseMirrorWall, mMat, castShadows: false, receiveShadows: false);
            _phaseMirrorWall.SetActive(false);

            // Micro-Singularidade Poço Gravitacional Errático (AAA SpaceProps)
            _gravityWellVortex = InstantiateSpaceProp("Models/SpaceProps/space_gravity_well_core", "ErraticGravityWellVortex", _root);
            var gMat = CreateTransparentUrpMaterial(new Color(0.58f, 0.14f, 0.96f, 0.45f), new Color(0.95f, 0.25f, 1.65f), additive: true);
            ApplyMaterialToAllRenderers(_gravityWellVortex, gMat, castShadows: false, receiveShadows: false);
            _gravityWellVortex.SetActive(false);

            // Névoa Cristalina (Aetherion — AAA SpaceProps)
            _crystalMistPocket = InstantiateSpaceProp("Models/SpaceProps/space_crystal_mist_emitter", "AetherionCrystalMistPocket", _root);
            _crystalMistPocket.transform.position = new Vector3(0f, 1.2f, 0f);
            _crystalMistPocket.transform.localScale = new Vector3(14f, 5f, 12f);
            var cMat = CreateTransparentUrpMaterial(new Color(0.24f, 0.94f, 0.96f, 0.16f), new Color(0.28f, 0.95f, 1.10f), additive: true);
            ApplyMaterialToAllRenderers(_crystalMistPocket, cMat, castShadows: false, receiveShadows: false);
            _crystalMistPocket.SetActive(false);

            // Erupção Solar (Pyros IV — AAA SpaceProps)
            _solarEruptionWave = InstantiateSpaceProp("Models/SpaceProps/space_solar_eruption_core", "PyrosSolarEruptionWave", _root);
            _solarEruptionWave.transform.position = new Vector3(0f, -1.5f, 12f);
            var sMat = CreateTransparentUrpMaterial(new Color(1.00f, 0.56f, 0.14f, 0.26f), new Color(1.65f, 0.78f, 0.18f), additive: true);
            ApplyMaterialToAllRenderers(_solarEruptionWave, sMat, castShadows: false, receiveShadows: false);
            _solarEruptionWave.SetActive(false);
        }

        private void BuildBackdrop(PlanetNode planet)
        {
            if (planet != null && _art != null)
            {
                _targetPlanetSphere = InstantiateSpaceProp("Models/SpaceProps/space_target_planet_beacon", "OrbitalTargetPlanet", _root);
                _targetPlanetSphere.transform.position = new Vector3(0f, -3.5f, 19f);
                _targetPlanetSphere.transform.localScale = Vector3.one * 11.5f;
                var pMat = CreateLitUrpMaterial(Color.white, null, _art.GetPlanetSphereTexture(planet.Biome, planet.SurfaceSeed));
                var goldBeaconMat = CreateLitUrpMaterial(new Color(0.90f, 0.74f, 0.30f, 1f), new Color(0.32f, 0.85f, 1.00f) * 0.65f);
                ApplyTargetPlanetMaterials(_targetPlanetSphere, pMat, goldBeaconMat);
            }

            var rng = new System.Random(4242);
            var starMat = CreateLitUrpMaterial(Color.white, new Color(1.4f, 1.6f, 2.2f));
            starMat.enableInstancing = true;
            for (int i = 0; i < 65; i++)
            {
                var dot = InstantiateSpaceProp("Models/SpaceProps/space_starmap_node", $"OrbitalStarNode_{i}", _root);
                dot.transform.position = new Vector3((float)(rng.NextDouble() * 52 - 26), (float)(rng.NextDouble() * 20 - 6), (float)(rng.NextDouble() * 26 + 8));
                dot.transform.localScale = Vector3.one * (0.10f + (float)rng.NextDouble() * 0.14f);
                ApplyMaterialToAllRenderers(dot, starMat, castShadows: false, receiveShadows: false);
            }
        }

        private GameObject CreateShipVisual(OrbitalCombatShipActor actor)
        {
            var container = new GameObject($"OrbitalShip_{actor.ActorId}");
            container.transform.SetParent(_root, false);
            container.transform.position = new Vector3(actor.PosX, actor.PosY + 1.2f, actor.PosZ);

            // Collider leve para clique direto em 3D (Foco de Alvo em Câmera Lenta ou tempo real!)
            if (!actor.IsPlayerFleet)
            {
                var col = container.AddComponent<SphereCollider>();
                col.radius = actor.IsOrbitalBoss ? 2.4f : 1.35f;
                var tag = container.AddComponent<OrbitalShipClickTag>();
                tag.ActorId = actor.ActorId;
                tag.IsPlayerFleet = false;
            }

            GameObject model;
            float yaw = actor.IsPlayerFleet ? 90f : -90f;
            Quaternion facingRot = Quaternion.Euler(0f, yaw, 0f);
            string thrusterShipKey = null;
            float thrusterFitRadius = 1.0f;
            bool useExplicitFitBounds = false;
            bool skipThrusters = actor.IsQuantumSiphon;

            bool isLegacyPlayerFleetShip = actor.IsPlayerFleet && !actor.IsFlagship && !actor.IsQuantumSiphon
                && (string.IsNullOrEmpty(actor.VisualModelId)
                    || !actor.VisualModelId.StartsWith("Enemies/", StringComparison.OrdinalIgnoreCase));
            if (isLegacyPlayerFleetShip)
            {
                var shipDef = PlayableShipVisualHelper.ResolveLegacyFleetVisualShip(actor.VisualModelId, actor.Role);
                float radius = actor.Role == CombatShipRole.TankBomber ? 1.15f
                             : actor.Role == CombatShipRole.LongRangeArtillery ? 1.05f
                             : 0.92f;
                model = PlayableShipVisualHelper.InstantiateFittedShip(
                    shipDef,
                    container.transform,
                    targetRadius: radius,
                    lockedHologram: false,
                    disableShadows: false);
                model.transform.localPosition = Vector3.zero;
                model.transform.localRotation = facingRot;
                StripCollidersRecursive(model);
                thrusterShipKey = shipDef != null ? shipDef.ShipId : null;
                thrusterFitRadius = radius;
                useExplicitFitBounds = true;
            }
            else
            {
                string path = actor.IsQuantumSiphon
                    ? "Models/SpaceProps/space_quantum_siphon"
                    : actor.IsFlagship
                        ? "Models/Buildings/mothership_droplet_flight"
                        : $"Models/Ships/{actor.VisualModelId}";
                var prefab = Resources.Load<GameObject>(path);
                bool usedFallbackProp = false;
                bool usedTurretFallback = false;
                string fallbackPath = null;
                if (prefab == null)
                {
                    fallbackPath = actor.IsPlayerFleet
                        ? "Models/Ships/ship_cosmic_base"
                        : "Models/Ships/Enemies/enemy_void_interceptor";
                    prefab = Resources.Load<GameObject>(fallbackPath);
                    if (prefab == null)
                    {
                        prefab = Resources.Load<GameObject>("Models/SpaceProps/space_orbital_turret");
                        usedTurretFallback = prefab != null;
                    }
                    usedFallbackProp = true;
                }

                if (prefab != null)
                {
                    model = Instantiate(prefab, container.transform);
                    model.transform.localPosition = Vector3.zero;
                    bool isBakedSpaceModel = actor.IsFlagship
                        || actor.IsQuantumSiphon
                        || usedFallbackProp
                        || (!string.IsNullOrEmpty(actor.VisualModelId)
                            && actor.VisualModelId.StartsWith("Enemies/", StringComparison.OrdinalIgnoreCase));
                    model.transform.localRotation = isBakedSpaceModel
                        ? Quaternion.Euler(0f, yaw, 0f)
                        : Quaternion.Euler(-90f, yaw, 0f);
                    float sc = actor.IsFlagship ? 0.95f
                             : actor.IsOrbitalBoss ? 1.35f
                             : actor.IsQuantumSiphon ? 1.15f
                             : actor.Role == CombatShipRole.TankBomber ? 0.65f : 0.55f;
                    model.transform.localScale = Vector3.one * sc;
                    StripCollidersRecursive(model);
                    if (actor.IsQuantumSiphon)
                    {
                        Color siphonCol = new Color(0.84f, 0.26f, 1.00f);
                        var sMat = CreateLitUrpMaterial(siphonCol, siphonCol * 1.6f);
                        ApplyMaterialToAllRenderers(model, sMat, castShadows: true, receiveShadows: true);
                    }
                    else
                    {
                        EnsureModelUrpSafeMaterials(model, path);
                        if (usedTurretFallback)
                            skipThrusters = true;
                        else if (actor.IsFlagship)
                            thrusterShipKey = "mothership_droplet_flight";
                        else if (usedFallbackProp)
                            thrusterShipKey = fallbackPath;
                        else
                            thrusterShipKey = actor.VisualModelId;
                    }
                }
                else
                {
                    model = CreateProceduralFallbackMeshObject($"ShipFallback_{actor.ActorId}", container.transform);
                    model.transform.localScale = actor.IsFlagship ? new Vector3(2.4f, 0.9f, 1.5f)
                        : actor.IsOrbitalBoss ? new Vector3(3.2f, 1.2f, 2.2f)
                        : actor.IsQuantumSiphon ? Vector3.one * 0.95f
                        : actor.Role == CombatShipRole.TankBomber ? new Vector3(1.5f, 0.55f, 1.2f)
                        : actor.Role == CombatShipRole.LongRangeArtillery ? new Vector3(1.9f, 0.35f, 0.7f)
                        : new Vector3(1.2f, 0.30f, 0.9f);
                    Color col = actor.IsQuantumSiphon ? new Color(0.84f, 0.26f, 1.00f)
                              : actor.IsPlayerFleet ? new Color(0.25f, 0.72f, 1f)
                              : new Color(0.95f, 0.32f, 0.25f);
                    var mMat = CreateLitUrpMaterial(col, actor.IsQuantumSiphon ? (Color?)(col * 1.6f) : null);
                    ApplyMaterialToAllRenderers(model, mMat, castShadows: true, receiveShadows: true);
                    thrusterShipKey = actor.IsFlagship
                        ? "mothership_droplet_flight"
                        : actor.IsOrbitalBoss
                            ? "enemy_leviathan_dreadnought"
                            : actor.IsPlayerFleet
                                ? PlayableShipVisualHelper.ResolveLegacyFleetVisualShip(actor.VisualModelId, actor.Role)?.ShipId
                                : "enemy_void_interceptor";
                }
            }

            // Barra de HP + Escudo acima da nave (oculta automaticamente em inimigos no Apagão Iônico!)
            var bg = CreateUnitQuadObject("HpBarRoot", container.transform);
            bg.transform.localPosition = new Vector3(0f, actor.IsOrbitalBoss || actor.IsFlagship ? 1.85f : 1.25f, 0f);
            bg.transform.localScale = new Vector3(1.4f, 0.11f, 1f);
            var bgMat = CreateTransparentUrpMaterial(new Color(0.05f, 0.05f, 0.08f, 0.85f), null, additive: false);
            ApplyMaterialToAllRenderers(bg, bgMat, castShadows: false, receiveShadows: false);
            _hpBarRoots[actor.ActorId] = bg;

            var fg = CreateUnitQuadObject("HpBarFill", bg.transform);
            fg.transform.localPosition = new Vector3(0f, 0f, -0.01f);
            fg.transform.localScale = new Vector3(1.35f, 0.08f, 1f);
            Color hpCol = actor.IsFlagship ? new Color(1.00f, 0.84f, 0.24f)
                        : actor.IsPlayerFleet ? new Color(0.2f, 0.95f, 0.4f)
                        : actor.IsQuantumSiphon ? new Color(0.84f, 0.30f, 1.00f)
                        : new Color(0.98f, 0.28f, 0.25f);
            var fgMat = CreateTransparentUrpMaterial(hpCol, hpCol, additive: false);
            ApplyMaterialToAllRenderers(fg, fgMat, castShadows: false, receiveShadows: false);
            _hpBarFills[actor.ActorId] = fg.transform;

            var shFg = CreateUnitQuadObject("ShieldBarFill", bg.transform);
            shFg.transform.localPosition = new Vector3(0f, 0.095f, -0.01f);
            shFg.transform.localScale = new Vector3(1.35f, 0.055f, 1f);
            Color shCol = new Color(0.24f, 0.88f, 1.00f);
            var shMat = CreateTransparentUrpMaterial(shCol, shCol, additive: false);
            ApplyMaterialToAllRenderers(shFg, shMat, castShadows: false, receiveShadows: false);
            _shieldBarFills[actor.ActorId] = shFg.transform;

            // Domo de Escudo Quântico [2] (AAA SpaceProps)
            var dome = InstantiateSpaceProp("Models/SpaceProps/space_skill_aegis_dome", "QuantumShieldDome", container.transform);
            dome.transform.localScale = Vector3.one * (actor.IsFlagship ? 3.2f : 2.1f);
            var domeMat = CreateTransparentUrpMaterial(new Color(0.22f, 0.90f, 1.00f, 0.24f), new Color(0.32f, 1.15f, 1.45f), additive: true);
            ApplyMaterialToAllRenderers(dome, domeMat, castShadows: false, receiveShadows: false);
            dome.SetActive(false);
            _shieldDomes[actor.ActorId] = dome;

            // Faísca 3D de Dano no Casco (<55% HP — legível mesmo no Apagão Iônico!)
            var spark = InstantiateSpaceProp("Models/SpaceProps/space_solar_eruption_core", "HullDamageSpark3D", container.transform);
            spark.transform.localPosition = new Vector3(0f, 0.35f, 0f);
            var spMat = CreateTransparentUrpMaterial(new Color(1.00f, 0.42f, 0.12f, 0.78f), new Color(1.8f, 0.65f, 0.14f), additive: true);
            ApplyMaterialToAllRenderers(spark, spMat, castShadows: false, receiveShadows: false);
            spark.SetActive(false);
            _damageSparks[actor.ActorId] = spark;

            // Esfera de Carga de Especial no canhão 3D (legível mesmo no Apagão Iônico!)
            var chargeOrb = InstantiateSpaceProp("Models/SpaceProps/space_quantum_siphon", "SpecialChargeOrb3D", container.transform);
            chargeOrb.transform.localPosition = new Vector3(actor.IsPlayerFleet ? 1.4f : -1.6f, 0.2f, 0f);
            var chMat = CreateTransparentUrpMaterial(new Color(1.00f, 0.18f, 0.56f, 0.85f), new Color(2.2f, 0.28f, 0.85f), additive: true);
            ApplyMaterialToAllRenderers(chargeOrb, chMat, castShadows: false, receiveShadows: false);
            chargeOrb.SetActive(false);
            _specialChargeOrbs[actor.ActorId] = chargeOrb;

            // Linha vetorial tática (Visão do Marechal 0.25x)
            if (actor.IsPlayerFleet)
            {
                var vlGo = new GameObject($"TacticalVector_{actor.ActorId}");
                vlGo.transform.SetParent(_root, false);
                var vlr = vlGo.AddComponent<LineRenderer>();
                vlr.useWorldSpace = true;
                vlr.positionCount = 2;
                vlr.widthMultiplier = 0.06f;
                vlr.material = _lineMat;
                vlr.enabled = false;
                _tacticalVectorLines[actor.ActorId] = vlr;
            }

            // Arremate 3: 3 Módulos Brilhantes 3D nas Partes Destrutíveis do Boss Orbital (clicáveis no 3D!)
            if (actor.IsOrbitalBoss && actor.BossParts != null && actor.BossParts.HasBossParts)
            {
                var rig = new BossPartVisualRig
                {
                    ShieldGenNode = CreateBossPartNode(container.transform, actor.ActorId, OrbitalBossPartKind.ShieldGenerator,
                        new Vector3(0f, 1.05f, 0f), new Vector3(0.75f, 0.55f, 0.75f), new Color(0.20f, 0.92f, 1.00f)),
                    TurretsNode = CreateBossPartNode(container.transform, actor.ActorId, OrbitalBossPartKind.Turrets,
                        new Vector3(-1.05f, 0.15f, 0.95f), new Vector3(0.65f, 0.45f, 1.45f), new Color(1.00f, 0.52f, 0.14f)),
                    CoreNode = CreateBossPartNode(container.transform, actor.ActorId, OrbitalBossPartKind.Core,
                        new Vector3(0.15f, 0.25f, 0f), new Vector3(0.82f, 0.82f, 0.82f), new Color(1.00f, 0.22f, 0.68f))
                };
                _bossPartRigs[actor.ActorId] = rig;
            }

            // Turbinas VFX exatas por bocal usando ShipNozzleProfileCatalog + paleta real da nave
            if (!skipThrusters)
            {
                DestroyActorThrusters(actor.ActorId);

                Vector3 facingCenter = Vector3.zero;
                float maxExtent = thrusterFitRadius;
                if (!useExplicitFitBounds)
                {
                    if (!TryComputeBoundsInFacingFrame(model, container.transform, facingRot, out facingCenter, out maxExtent))
                    {
                        facingCenter = Vector3.zero;
                        maxExtent = actor.IsFlagship || actor.IsOrbitalBoss ? 1.45f : (actor.Role == CombatShipRole.TankBomber ? 0.95f : 0.85f);
                    }
                }

                var profile = ShipNozzleProfileCatalog.Get(thrusterShipKey);
                var palette = profile.Palette ?? ShipNozzleProfileCatalog.ResolvePalette(thrusterShipKey);
                Color idColor = new Color(palette.LightColor.R, palette.LightColor.G, palette.LightColor.B, 1f);
                Color coreHdr = new Color(palette.CoreHdr.R, palette.CoreHdr.G, palette.CoreHdr.B, 1f);
                Color outerHdr = new Color(palette.OuterHdr.R, palette.OuterHdr.G, palette.OuterHdr.B, 1f);
                Color wakeHdr = new Color(palette.WakeHdr.R, palette.WakeHdr.G, palette.WakeHdr.B, 1f);
                Color machHdr = new Color(palette.MachHdr.R, palette.MachHdr.G, palette.MachHdr.B, 1f);
                Color overColor = NormalizePeakColor(machHdr);

                float phase = ((actor.ActorId ?? string.Empty).GetHashCode() & 0x7FFF) * 0.017f;
                float initThrottle = 0.88f + Mathf.Sin(Time.time * 2.2f + phase) * 0.12f;
                float now = Time.time;

                var rigs = new List<ShipThrusterVfxRig>(profile.Nozzles.Count);
                for (int ni = 0; ni < profile.Nozzles.Count; ni++)
                {
                    var spec = profile.Nozzles[ni];
                    Vector3 posInFacing = facingCenter + new Vector3(spec.NormalizedLipPos.X, spec.NormalizedLipPos.Y, spec.NormalizedLipPos.Z) * maxExtent;
                    Vector3 dirInFacing = new Vector3(spec.LocalExhaustDir.X, spec.LocalExhaustDir.Y, spec.LocalExhaustDir.Z);
                    if (dirInFacing.sqrMagnitude < 0.0001f) dirInFacing = Vector3.back;

                    Vector3 localNozzleOffset = facingRot * posInFacing;
                    Vector3 localExhaustDir = (facingRot * dirInFacing).normalized;

                    float desiredScale = Mathf.Clamp((spec.InnerLipRadiusFrac * maxExtent) / 0.30f, 0.08f, 2.20f);
                    if (spec.IsSecondaryVernier)
                        desiredScale = Mathf.Max(0.07f, desiredScale * 0.96f);
                    float attachScale = Mathf.Max(0.25f, desiredScale);

                    var rig = ShipThrusterVfxRig.AttachToWithPalette(
                        container.transform,
                        idColor,
                        coreHdr,
                        outerHdr,
                        wakeHdr,
                        machHdr,
                        overColor,
                        localNozzleOffset: localNozzleOffset,
                        localExhaustDirection: localExhaustDir,
                        scale: attachScale,
                        enableGroundWash: false);

                    if (desiredScale < 0.25f)
                        rig.transform.localScale = Vector3.one * (desiredScale / 0.25f);

                    rig.ApplyState(initThrottle, 0f, rig.transform.position, now, 0f);
                    rigs.Add(rig);
                }

                _shipThrusters[actor.ActorId] = rigs;
                _shipThrusterPhases[actor.ActorId] = phase;
                _shipThrusterOverdrive[actor.ActorId] = actor.OverdriveTimer > 0f;
            }

            return container;
        }

        private void SpawnBeamVfx(Vector3 start, Vector3 end, Color col)
        {
            var go = InstantiateSpaceProp("Models/SpaceProps/space_starmap_route_pylon", "OrbitalBeamVfx", _root);
            Vector3 mid = (start + end) * 0.5f;
            float len = Vector3.Distance(start, end);
            go.transform.position = mid;
            go.transform.LookAt(end);
            go.transform.localScale = new Vector3(0.38f, 0.38f, Mathf.Max(0.5f, len));
            var mat = CreateLitUrpMaterial(col, col * 2.2f);
            ApplyMaterialToAllRenderers(go, mat, castShadows: false, receiveShadows: false);
            _explosions.Add(new OrbitalExplosionVfx { Go = go, Elapsed = 0f, Duration = 0.48f, MaxScale = 0f });
        }

        private void SpawnShotVfx(Vector3 start, Vector3 end, OrbitalVfxKind kind)
        {
            string propPath = kind == OrbitalVfxKind.HeavyBomb
                ? "Models/SpaceProps/space_orbital_bomb"
                : "Models/SpaceProps/space_skill_torpedo";
            var go = InstantiateSpaceProp(propPath, $"OrbitalShot_{kind}", _root);
            go.transform.position = start;
            go.transform.LookAt(end);
            go.transform.localScale = kind == OrbitalVfxKind.HeavyBomb
                ? new Vector3(0.36f, 0.36f, 0.36f)
                : kind == OrbitalVfxKind.RailMissile
                    ? new Vector3(0.28f, 0.28f, 0.78f)
                    : new Vector3(0.22f, 0.22f, 0.58f);

            Color col = kind == OrbitalVfxKind.HeavyBomb ? new Color(1f, 0.55f, 0.10f) :
                        kind == OrbitalVfxKind.RailMissile ? new Color(0.85f, 0.35f, 1.0f) :
                        new Color(0.20f, 0.95f, 1.0f);

            var mat = CreateLitUrpMaterial(col, col * 1.55f);
            ApplyMaterialToAllRenderers(go, mat, castShadows: false, receiveShadows: false);

            _projectiles.Add(new OrbitalProjectileVfx
            {
                Go = go,
                StartPos = start,
                EndPos = end,
                Elapsed = 0f,
                Duration = kind == OrbitalVfxKind.HeavyBomb ? 0.45f : 0.25f
            });
        }

        private void SpawnExplosion(Vector3 pos, Color col, float maxScale = 2.25f)
        {
            var go = InstantiateSpaceProp("Models/SpaceProps/space_solar_eruption_core", "OrbitalExplosionVfx", _root);
            go.transform.position = pos;
            go.transform.localScale = Vector3.one * 0.35f;

            var mat = CreateTransparentUrpMaterial(col, col * 1.65f, additive: true);
            ApplyMaterialToAllRenderers(go, mat, castShadows: false, receiveShadows: false);

            _explosions.Add(new OrbitalExplosionVfx { Go = go, Elapsed = 0f, Duration = 0.55f, MaxScale = maxScale });
        }

        private void Update()
        {
            if (_root == null || !_root.gameObject.activeSelf) return;

            float dt = Time.deltaTime * _lastTimeScale;
            if (_targetPlanetSphere != null)
                _targetPlanetSphere.transform.Rotate(Vector3.up, 8f * dt, Space.Self);

            float now = Time.time;
            foreach (var kv in _shipThrusters)
            {
                var rigs = kv.Value;
                if (rigs == null || rigs.Count == 0) continue;
                float phase = _shipThrusterPhases.TryGetValue(kv.Key, out var ph) ? ph : 0f;
                bool overdrive = _shipThrusterOverdrive.TryGetValue(kv.Key, out var ov) && ov;
                float pulse = Mathf.Sin(now * (overdrive ? 4.8f : 2.3f) + phase) * (overdrive ? 0.14f : 0.10f)
                            + Mathf.Sin(now * 5.7f + phase * 1.9f) * 0.04f;
                float throttle = Mathf.Clamp((overdrive ? 1.24f : 0.88f) + pulse, 0.62f, 1.50f);
                float boostBlend = overdrive ? Mathf.Clamp01(0.55f + Mathf.Sin(now * 4.2f + phase) * 0.15f) : 0f;
                for (int ri = 0; ri < rigs.Count; ri++)
                {
                    var rig = rigs[ri];
                    if (rig != null && rig.gameObject.activeInHierarchy)
                        rig.ApplyState(throttle, 0f, rig.transform.position, now, boostBlend);
                }
            }

            for (int i = _projectiles.Count - 1; i >= 0; i--)
            {
                var p = _projectiles[i];
                p.Elapsed += dt;
                float t = Mathf.Clamp01(p.Elapsed / p.Duration);
                if (p.Go != null) p.Go.transform.position = Vector3.Lerp(p.StartPos, p.EndPos, t);
                if (t >= 1f)
                {
                    if (p.Go != null) SafeDestroy(p.Go);
                    _projectiles.RemoveAt(i);
                }
            }

            for (int i = _explosions.Count - 1; i >= 0; i--)
            {
                var e = _explosions[i];
                e.Elapsed += dt;
                float t = Mathf.Clamp01(e.Elapsed / e.Duration);
                if (e.Go != null && e.MaxScale > 0.01f)
                    e.Go.transform.localScale = Vector3.one * Mathf.Lerp(0.35f, e.MaxScale, t);
                if (t >= 1f)
                {
                    if (e.Go != null) SafeDestroy(e.Go);
                    _explosions.RemoveAt(i);
                }
            }
        }

        private void ClearArena()
        {
            if (_root == null) return;
            foreach (var kv in _shipThrusters)
            {
                var rigs = kv.Value;
                if (rigs == null) continue;
                for (int ri = 0; ri < rigs.Count; ri++)
                {
                    if (rigs[ri] != null)
                        SafeDestroy(rigs[ri].gameObject);
                }
                rigs.Clear();
            }
            for (int i = _root.childCount - 1; i >= 0; i--)
                SafeDestroy(_root.GetChild(i).gameObject);
            _shipObjects.Clear();
            _hpBarRoots.Clear();
            _hpBarFills.Clear();
            _shieldBarFills.Clear();
            _shieldDomes.Clear();
            _damageSparks.Clear();
            _specialChargeOrbs.Clear();
            _shipThrusters.Clear();
            _shipThrusterOverdrive.Clear();
            _shipThrusterPhases.Clear();
            _tacticalVectorLines.Clear();
            _bossPartRigs.Clear();
            _projectiles.Clear();
            _explosions.Clear();
            _targetPlanetSphere = null;
            _focusReticleRing = null;
            _phaseMirrorWall = null;
            _gravityWellVortex = null;
            _crystalMistPocket = null;
            _solarEruptionWave = null;
            _lastTelegraphedEventKind = OrbitalDynamicEventKind.None;
            _lastTelegraphedEventCount = -1;
            for (int i = 0; i < _runtimeMaterials.Count; i++)
                SafeDestroy(_runtimeMaterials[i]);
            _runtimeMaterials.Clear();
        }

        private void DestroyActorThrusters(string actorId)
        {
            if (string.IsNullOrEmpty(actorId)) return;
            if (_shipThrusters.TryGetValue(actorId, out var existing) && existing != null)
            {
                for (int i = 0; i < existing.Count; i++)
                {
                    if (existing[i] != null)
                        SafeDestroy(existing[i].gameObject);
                }
                existing.Clear();
            }
            _shipThrusters.Remove(actorId);
            _shipThrusterOverdrive.Remove(actorId);
            _shipThrusterPhases.Remove(actorId);
        }

        private static bool TryComputeBoundsInFacingFrame(
            GameObject model,
            Transform container,
            Quaternion facingRot,
            out Vector3 centerInFacing,
            out float maxExtent)
        {
            centerInFacing = Vector3.zero;
            maxExtent = 1.0f;
            if (model == null || container == null) return false;

            Matrix4x4 worldToFacing = Matrix4x4.Rotate(facingRot).inverse * container.worldToLocalMatrix;
            bool hasBounds = false;
            Bounds bounds = default;

            var meshFilters = model.GetComponentsInChildren<MeshFilter>(true);
            for (int i = 0; i < meshFilters.Length; i++)
            {
                var mf = meshFilters[i];
                if (mf == null || mf.sharedMesh == null) continue;
                EncapsulateMeshBounds(ref hasBounds, ref bounds, mf.sharedMesh.bounds, worldToFacing * mf.transform.localToWorldMatrix);
            }

            var skinned = model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for (int i = 0; i < skinned.Length; i++)
            {
                var smr = skinned[i];
                if (smr == null || smr.sharedMesh == null) continue;
                EncapsulateMeshBounds(ref hasBounds, ref bounds, smr.sharedMesh.bounds, worldToFacing * smr.transform.localToWorldMatrix);
            }

            if (!hasBounds) return false;
            float ext = Mathf.Max(bounds.extents.x, Mathf.Max(bounds.extents.y, bounds.extents.z));
            if (ext <= 0.0001f) return false;

            centerInFacing = bounds.center;
            maxExtent = ext;
            return true;
        }

        private static void EncapsulateMeshBounds(ref bool hasBounds, ref Bounds target, Bounds meshBounds, Matrix4x4 toFacing)
        {
            Vector3 c = meshBounds.center;
            Vector3 e = meshBounds.extents;
            for (int sx = -1; sx <= 1; sx += 2)
            for (int sy = -1; sy <= 1; sy += 2)
            for (int sz = -1; sz <= 1; sz += 2)
            {
                Vector3 p = toFacing.MultiplyPoint3x4(new Vector3(c.x + e.x * sx, c.y + e.y * sy, c.z + e.z * sz));
                if (!hasBounds) { target = new Bounds(p, Vector3.zero); hasBounds = true; }
                else target.Encapsulate(p);
            }
        }

        private static Color NormalizePeakColor(Color col)
        {
            float peak = Mathf.Max(col.r, Mathf.Max(col.g, col.b));
            if (peak > 1f)
                return new Color(col.r / peak, col.g / peak, col.b / peak, 1f);
            return new Color(col.r, col.g, col.b, 1f);
        }

        private GameObject CreateBossPartNode(
            Transform parent,
            string bossActorId,
            OrbitalBossPartKind kind,
            Vector3 localPos,
            Vector3 localScale,
            Color color)
        {
            string propPath = kind == OrbitalBossPartKind.Turrets
                ? "Models/SpaceProps/space_orbital_turret"
                : kind == OrbitalBossPartKind.ShieldGenerator
                    ? "Models/SpaceProps/space_skill_field_emitter"
                    : "Models/SpaceProps/space_gravity_well_core";
            var go = InstantiateSpaceProp(propPath, $"BossPart_{kind}", parent);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;

            var sc = go.AddComponent<SphereCollider>();
            sc.radius = 0.85f;

            var tag = go.AddComponent<OrbitalShipClickTag>();
            tag.ActorId = bossActorId;
            tag.IsPlayerFleet = false;
            tag.IsBossPart = true;
            tag.BossPartKind = kind;

            var mat = CreateLitUrpMaterial(color, color * 1.9f);
            ApplyMaterialToAllRenderers(go, mat, castShadows: true, receiveShadows: false);
            return go;
        }

        private GameObject InstantiateSpaceProp(string resourcePath, string objName, Transform parent)
        {
            var prefab = Resources.Load<GameObject>(resourcePath)
                ?? Resources.Load<GameObject>("Models/SpaceProps/space_starmap_node");
            GameObject go;
            if (prefab != null)
            {
                go = Instantiate(prefab, parent);
                go.name = objName;
                go.transform.localPosition = Vector3.zero;
                go.transform.localRotation = Quaternion.identity;
                go.transform.localScale = Vector3.one;
                StripCollidersRecursive(go);
            }
            else
            {
                go = CreateProceduralFallbackMeshObject(objName, parent);
            }
            return go;
        }

        private static GameObject CreateUnitQuadObject(string objName, Transform parent)
        {
            var go = new GameObject(objName);
            go.transform.SetParent(parent, false);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = GetOrCreateUnitQuadMesh();
            go.AddComponent<MeshRenderer>();
            return go;
        }

        private static GameObject CreateProceduralFallbackMeshObject(string objName, Transform parent)
        {
            var go = new GameObject(objName);
            go.transform.SetParent(parent, false);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = GetOrCreateFallbackOctaMesh();
            go.AddComponent<MeshRenderer>();
            return go;
        }

        private static Mesh GetOrCreateUnitQuadMesh()
        {
            if (_sharedUnitQuadMesh != null) return _sharedUnitQuadMesh;
            var mesh = new Mesh { name = "Orbital_UnitQuadMesh" };
            mesh.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f),
                new Vector3(0.5f, -0.5f, 0f),
                new Vector3(0.5f, 0.5f, 0f),
                new Vector3(-0.5f, 0.5f, 0f)
            };
            mesh.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
            mesh.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(1f, 1f),
                new Vector2(0f, 1f)
            };
            mesh.colors32 = new[]
            {
                new Color32(255, 255, 255, 255),
                new Color32(255, 255, 255, 255),
                new Color32(255, 255, 255, 255),
                new Color32(255, 255, 255, 255)
            };
            mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            mesh.RecalculateBounds();
            _sharedUnitQuadMesh = mesh;
            return _sharedUnitQuadMesh;
        }

        private static Mesh GetOrCreateFallbackOctaMesh()
        {
            if (_sharedFallbackOctaMesh != null) return _sharedFallbackOctaMesh;
            var mesh = new Mesh { name = "Orbital_FallbackOctaMesh" };
            mesh.vertices = new[]
            {
                new Vector3(0f, 0.5f, 0f),
                new Vector3(0.5f, 0f, 0f),
                new Vector3(0f, 0f, 0.5f),
                new Vector3(-0.5f, 0f, 0f),
                new Vector3(0f, 0f, -0.5f),
                new Vector3(0f, -0.5f, 0f)
            };
            mesh.triangles = new[]
            {
                0, 1, 2, 0, 2, 3, 0, 3, 4, 0, 4, 1,
                5, 2, 1, 5, 3, 2, 5, 4, 3, 5, 1, 4
            };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            _sharedFallbackOctaMesh = mesh;
            return _sharedFallbackOctaMesh;
        }

        private Material CreateLitUrpMaterial(Color baseCol, Color? emission = null, Texture baseMap = null)
        {
            var mat = _litTemplate != null
                ? new Material(_litTemplate)
                : new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Universal Render Pipeline/Unlit"));
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseCol);
            mat.color = baseCol;
            if (baseMap != null && mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", baseMap);
            if (emission.HasValue)
            {
                mat.EnableKeyword("_EMISSION");
                if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", emission.Value);
            }
            _runtimeMaterials.Add(mat);
            return mat;
        }

        private Material CreateTransparentUrpMaterial(Color baseCol, Color? emission, bool additive)
        {
            var mat = _transparentTemplate != null
                ? new Material(_transparentTemplate)
                : new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Universal Render Pipeline/Unlit"));
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseCol);
            mat.color = baseCol;
            if (emission.HasValue)
            {
                mat.EnableKeyword("_EMISSION");
                if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", emission.Value);
            }
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", additive ? 2f : 0f);
            if (mat.HasProperty("_SrcBlend")) mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetInt("_DstBlend", (int)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            if (mat.HasProperty("_ZWrite")) mat.SetInt("_ZWrite", 0);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.renderQueue = (int)RenderQueue.Transparent + (additive ? 10 : 0);
            _runtimeMaterials.Add(mat);
            return mat;
        }

        private static void StripCollidersRecursive(GameObject root)
        {
            if (root == null) return;
            var cols = root.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++)
                if (cols[i] != null) SafeDestroy(cols[i]);
        }

        private static void ApplyMaterialToAllRenderers(GameObject root, Material mat, bool castShadows, bool receiveShadows)
        {
            if (root == null || mat == null) return;
            var renderers = root.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null) continue;
                int count = r.sharedMaterials != null && r.sharedMaterials.Length > 0 ? r.sharedMaterials.Length : 1;
                var mats = new Material[count];
                for (int m = 0; m < count; m++) mats[m] = mat;
                r.sharedMaterials = mats;
                r.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                r.receiveShadows = receiveShadows;
            }
        }

        private static void ApplyTargetPlanetMaterials(GameObject root, Material planetMat, Material beaconMat)
        {
            if (root == null || planetMat == null) return;
            var renderers = root.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null) continue;
                var src = r.sharedMaterials;
                int count = src != null && src.Length > 0 ? src.Length : 1;
                var mats = new Material[count];
                for (int m = 0; m < count; m++)
                {
                    string mn = (src != null && m < src.Length && src[m] != null ? src[m].name : "").ToLowerInvariant();
                    bool isPlanetSlot = m == 0 || mn.Contains("planet") || mn.Contains("surface");
                    mats[m] = isPlanetSlot ? planetMat : (beaconMat ?? planetMat);
                }
                r.sharedMaterials = mats;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
        }

        private static void EnsureModelUrpSafeMaterials(GameObject root, string hint)
        {
            if (root == null) return;
            bool needsUpgrade = false;
            var renderers = root.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length && !needsUpgrade; i++)
            {
                var mats = renderers[i] != null ? renderers[i].sharedMaterials : null;
                if (mats == null || mats.Length == 0) { needsUpgrade = true; break; }
                for (int m = 0; m < mats.Length; m++)
                {
                    if (mats[m] == null || mats[m].shader == null || !mats[m].shader.isSupported ||
                        mats[m].shader.name.IndexOf("Error", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        needsUpgrade = true;
                        break;
                    }
                }
            }
            if (needsUpgrade)
                AAAVisualMaterialUpgrader.UpgradeInstantiatedModel(root, hint);
        }

        private void SyncBossPartModules(OrbitalBattleSimulation battle)
        {
            foreach (var actor in battle.Actors)
            {
                if (!actor.IsOrbitalBoss || actor.BossParts == null || !actor.BossParts.HasBossParts) continue;
                if (!_bossPartRigs.TryGetValue(actor.ActorId, out var rig) || rig == null) continue;

                var bp = actor.BossParts;
                if (rig.ShieldGenNode != null)
                {
                    if (rig.ShieldWasAlive && !bp.IsShieldGenAlive)
                    {
                        rig.ShieldWasAlive = false;
                        SpawnExplosion(rig.ShieldGenNode.transform.position, new Color(0.24f, 0.92f, 1.00f), 3.1f);
                    }
                    rig.ShieldGenNode.SetActive(bp.IsShieldGenAlive);
                    if (bp.IsShieldGenAlive)
                    {
                        float p = bp.TargetedPart == OrbitalBossPartKind.ShieldGenerator ? 1.25f : 0.95f;
                        rig.ShieldGenNode.transform.localScale = new Vector3(0.75f, 0.55f, 0.75f) * (p + Mathf.Sin(Time.time * 6f) * 0.08f);
                    }
                }

                if (rig.TurretsNode != null)
                {
                    if (rig.TurretsWereAlive && !bp.AreTurretsAlive)
                    {
                        rig.TurretsWereAlive = false;
                        SpawnExplosion(rig.TurretsNode.transform.position, new Color(1.00f, 0.55f, 0.14f), 3.1f);
                    }
                    rig.TurretsNode.SetActive(bp.AreTurretsAlive);
                    if (bp.AreTurretsAlive)
                    {
                        float p = bp.TargetedPart == OrbitalBossPartKind.Turrets ? 1.25f : 0.95f;
                        rig.TurretsNode.transform.localScale = new Vector3(0.65f, 0.45f, 1.45f) * (p + Mathf.Sin(Time.time * 6f) * 0.08f);
                    }
                }

                if (rig.CoreNode != null)
                {
                    rig.CoreNode.SetActive(actor.IsAlive);
                    float coreScale = bp.IsCoreExposed ? (1.12f + Mathf.Sin(Time.time * 9f) * 0.16f) : 0.65f;
                    rig.CoreNode.transform.localScale = Vector3.one * coreScale;
                }
            }
        }

        private void EnsureAudioSources()
        {
            if (_engineHumSource == null)
            {
                var humGo = new GameObject("OrbitalEngineHumAudio");
                humGo.transform.SetParent(transform, false);
                _engineHumSource = humGo.AddComponent<AudioSource>();
                _engineHumSource.loop = true;
                _engineHumSource.playOnAwake = false;
                _engineHumSource.spatialBlend = 0f;
                _engineHumSource.clip = CreateProceduralEngineHumClip();
                GameSettingsManager.RegisterAmbientSource(_engineHumSource);
            }

            if (_eventSfxSource == null)
            {
                var sfxGo = new GameObject("OrbitalEventWarningAudio");
                sfxGo.transform.SetParent(transform, false);
                _eventSfxSource = sfxGo.AddComponent<AudioSource>();
                _eventSfxSource.loop = false;
                _eventSfxSource.playOnAwake = false;
                _eventSfxSource.spatialBlend = 0f;
            }
        }

        private void SyncTacticalAudio(OrbitalBattleSimulation battle)
        {
            EnsureAudioSources();

            // Zumbido grave dos motores em Câmera Lenta Tática (0.25x -> pitch 0.56)
            if (_engineHumSource != null)
            {
                float targetPitch = battle.TacticalSlowMoActive ? 0.56f : 1.00f;
                _engineHumSource.pitch = Mathf.Lerp(_engineHumSource.pitch, targetPitch, Mathf.Clamp01(Time.unscaledDeltaTime * 7f));
                float sfxVol = GameSettingsManager.AmbientVolume;
                _engineHumSource.volume = (battle.Phase == OrbitalBattlePhase.Simulating3D ? 0.22f : 0.08f) * sfxVol;
                if (Application.isPlaying && _root != null && _root.gameObject.activeSelf && !_engineHumSource.isPlaying)
                    _engineHumSource.Play();
            }

            // Disparo automático do SFX distinto nos 3.5s de telegrafia de cada evento do Diretor de Órbita
            var ev = battle.EventDirector.CurrentEvent;
            if (ev.Stage == OrbitalEventStage.Telegraphing && ev.Kind != OrbitalDynamicEventKind.None)
            {
                if (_lastTelegraphedEventKind != ev.Kind || _lastTelegraphedEventCount != battle.EventDirector.EventsTriggeredCount)
                {
                    _lastTelegraphedEventKind = ev.Kind;
                    _lastTelegraphedEventCount = battle.EventDirector.EventsTriggeredCount;
                    PlayOrbitalEventWarningSfx(ev.Kind, ev.AudioCueId);
                }
            }
        }

        private void PlayOrbitalEventWarningSfx(OrbitalDynamicEventKind kind, string cueId)
        {
            if (_eventSfxSource == null || !Application.isPlaying) return;
            AudioClip clip = !string.IsNullOrEmpty(cueId) ? Resources.Load<AudioClip>($"Audio/SFX/{cueId}") : null;
            if (clip == null)
            {
                if (!_eventClips.TryGetValue(kind, out clip) || clip == null)
                {
                    clip = CreateProceduralEventWarningClip(kind);
                    _eventClips[kind] = clip;
                }
            }
            if (clip != null)
                _eventSfxSource.PlayOneShot(clip, 0.58f * GameSettingsManager.SfxVolume);
        }

        private static AudioClip CreateProceduralEngineHumClip()
        {
            const int sr = 22050;
            const int samples = sr * 2;
            var data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)sr;
                float s = Mathf.Sin(2f * Mathf.PI * 58f * t) * 0.45f
                        + Mathf.Sin(2f * Mathf.PI * 116f * t) * 0.22f
                        + Mathf.Sin(2f * Mathf.PI * 87f * t) * 0.14f;
                data[i] = s * 0.45f;
            }
            var clip = AudioClip.Create("OrbitalEngineHum_Proc", samples, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateProceduralEventWarningClip(OrbitalDynamicEventKind kind)
        {
            const int sr = 22050;
            int samples = (int)(sr * 0.85f);
            var data = new float[samples];
            var rng = new System.Random((int)kind * 7919);

            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)sr;
                float env = Mathf.Sin(Mathf.Clamp01(i / (float)samples) * Mathf.PI);
                float sample = 0f;
                switch (kind)
                {
                    case OrbitalDynamicEventKind.IonicTelemetryBlackout:
                        // Estática de rádio + queda de frequência
                        float noise = (float)(rng.NextDouble() * 2.0 - 1.0) * 0.55f;
                        float drop = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(540f, 110f, t / 0.85f) * t) * 0.35f;
                        sample = (noise + drop) * env;
                        break;
                    case OrbitalDynamicEventKind.QuantumSiphon:
                        // Pulso duplo de alarme grave-agudo
                        float gate = ((int)(t * 8f) % 2 == 0) ? 1f : 0.15f;
                        sample = Mathf.Sin(2f * Mathf.PI * 680f * t) * gate * env * 0.65f;
                        break;
                    case OrbitalDynamicEventKind.PhaseMirrorCloud:
                        // Brilho cristalino ascendente
                        sample = (Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(520f, 1280f, t / 0.85f) * t) * 0.45f
                                + Mathf.Sin(2f * Mathf.PI * 960f * t) * 0.25f) * env;
                        break;
                    case OrbitalDynamicEventKind.ErraticGravityWell:
                        // Sub-grave pulsante de singularidade
                        sample = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(95f, 48f, t / 0.85f) * t) * (0.6f + 0.4f * Mathf.Sin(2f * Mathf.PI * 6f * t)) * env;
                        break;
                    case OrbitalDynamicEventKind.PyrosSolarEruption:
                        // Sirene solar ascendente
                        sample = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(260f, 740f, Mathf.PingPong(t * 2.4f, 1f)) * t) * env * 0.65f;
                        break;
                    default:
                        // Acorde cristalino (Aetherion)
                        sample = (Mathf.Sin(2f * Mathf.PI * 523f * t) + Mathf.Sin(2f * Mathf.PI * 659f * t) + Mathf.Sin(2f * Mathf.PI * 784f * t)) * 0.22f * env;
                        break;
                }
                data[i] = Mathf.Clamp(sample, -0.95f, 0.95f);
            }
            var clip = AudioClip.Create($"OrbitalEvent_{kind}_Proc", samples, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static void SafeDestroy(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }
    }
}
