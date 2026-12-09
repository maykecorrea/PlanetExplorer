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
        private readonly Dictionary<string, ShipThrusterVfxRig> _shipThrusters = new Dictionary<string, ShipThrusterVfxRig>();
        private readonly Dictionary<string, LineRenderer> _tacticalVectorLines = new Dictionary<string, LineRenderer>();
        private readonly Dictionary<string, BossPartVisualRig> _bossPartRigs = new Dictionary<string, BossPartVisualRig>();

        private readonly List<OrbitalProjectileVfx> _projectiles = new List<OrbitalProjectileVfx>();
        private readonly List<OrbitalExplosionVfx> _explosions = new List<OrbitalExplosionVfx>();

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
                    continue;
                }

                if (!_shipObjects.TryGetValue(actor.ActorId, out var shipGo) || shipGo == null)
                {
                    shipGo = CreateShipVisual(actor);
                    _shipObjects[actor.ActorId] = shipGo;
                }

                shipGo.SetActive(true);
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

            // Membrana Espelho de Fase
            _phaseMirrorWall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _phaseMirrorWall.name = "PhaseMirrorCloudWall";
            SafeDestroy(_phaseMirrorWall.GetComponent<Collider>());
            _phaseMirrorWall.transform.SetParent(_root, false);
            var mMat = new Material(_transparentTemplate);
            mMat.SetColor("_BaseColor", new Color(0.35f, 0.92f, 1.00f, 0.32f));
            mMat.EnableKeyword("_EMISSION");
            mMat.SetColor("_EmissionColor", new Color(0.55f, 1.25f, 1.50f));
            _phaseMirrorWall.GetComponent<MeshRenderer>().sharedMaterial = mMat;
            _phaseMirrorWall.SetActive(false);

            // Micro-Singularidade Poço Gravitacional Errático
            _gravityWellVortex = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            _gravityWellVortex.name = "ErraticGravityWellVortex";
            SafeDestroy(_gravityWellVortex.GetComponent<Collider>());
            _gravityWellVortex.transform.SetParent(_root, false);
            var gMat = new Material(_transparentTemplate);
            gMat.SetColor("_BaseColor", new Color(0.58f, 0.14f, 0.96f, 0.45f));
            gMat.EnableKeyword("_EMISSION");
            gMat.SetColor("_EmissionColor", new Color(0.95f, 0.25f, 1.65f));
            _gravityWellVortex.GetComponent<MeshRenderer>().sharedMaterial = gMat;
            _gravityWellVortex.SetActive(false);

            // Névoa Cristalina (Aetherion)
            _crystalMistPocket = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            _crystalMistPocket.name = "AetherionCrystalMistPocket";
            SafeDestroy(_crystalMistPocket.GetComponent<Collider>());
            _crystalMistPocket.transform.SetParent(_root, false);
            _crystalMistPocket.transform.position = new Vector3(0f, 1.2f, 0f);
            _crystalMistPocket.transform.localScale = new Vector3(14f, 5f, 12f);
            var cMat = new Material(_transparentTemplate);
            cMat.SetColor("_BaseColor", new Color(0.24f, 0.94f, 0.96f, 0.16f));
            cMat.EnableKeyword("_EMISSION");
            cMat.SetColor("_EmissionColor", new Color(0.28f, 0.95f, 1.10f));
            _crystalMistPocket.GetComponent<MeshRenderer>().sharedMaterial = cMat;
            _crystalMistPocket.SetActive(false);

            // Erupção Solar (Pyros IV)
            _solarEruptionWave = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            _solarEruptionWave.name = "PyrosSolarEruptionWave";
            SafeDestroy(_solarEruptionWave.GetComponent<Collider>());
            _solarEruptionWave.transform.SetParent(_root, false);
            _solarEruptionWave.transform.position = new Vector3(0f, -1.5f, 12f);
            var sMat = new Material(_transparentTemplate);
            sMat.SetColor("_BaseColor", new Color(1.00f, 0.56f, 0.14f, 0.26f));
            sMat.EnableKeyword("_EMISSION");
            sMat.SetColor("_EmissionColor", new Color(1.65f, 0.78f, 0.18f));
            _solarEruptionWave.GetComponent<MeshRenderer>().sharedMaterial = sMat;
            _solarEruptionWave.SetActive(false);
        }

        private void BuildBackdrop(PlanetNode planet)
        {
            if (planet != null && _art != null)
            {
                _targetPlanetSphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                _targetPlanetSphere.name = "OrbitalTargetPlanet";
                SafeDestroy(_targetPlanetSphere.GetComponent<Collider>());
                _targetPlanetSphere.transform.SetParent(_root, false);
                _targetPlanetSphere.transform.position = new Vector3(0f, -3.5f, 19f);
                _targetPlanetSphere.transform.localScale = Vector3.one * 11.5f;
                var pMat = new Material(_litTemplate);
                pMat.SetTexture("_BaseMap", _art.GetPlanetSphereTexture(planet.Biome, planet.SurfaceSeed));
                pMat.SetColor("_BaseColor", Color.white);
                _targetPlanetSphere.GetComponent<MeshRenderer>().sharedMaterial = pMat;
            }

            var rng = new System.Random(4242);
            var starMat = new Material(_litTemplate);
            starMat.SetColor("_BaseColor", Color.white);
            starMat.EnableKeyword("_EMISSION");
            starMat.SetColor("_EmissionColor", new Color(1.4f, 1.6f, 2.2f));
            for (int i = 0; i < 65; i++)
            {
                var dot = GameObject.CreatePrimitive(PrimitiveType.Quad);
                SafeDestroy(dot.GetComponent<Collider>());
                dot.transform.SetParent(_root, false);
                dot.transform.position = new Vector3((float)(rng.NextDouble() * 52 - 26), (float)(rng.NextDouble() * 20 - 6), (float)(rng.NextDouble() * 26 + 8));
                dot.transform.localScale = Vector3.one * (0.10f + (float)rng.NextDouble() * 0.14f);
                dot.GetComponent<MeshRenderer>().sharedMaterial = starMat;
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

            string path = actor.IsFlagship
                ? "Models/Buildings/mothership_droplet_flight"
                : $"Models/Ships/{actor.VisualModelId}";
            var prefab = Resources.Load<GameObject>(path);
            GameObject model;
            if (prefab != null)
            {
                model = Instantiate(prefab, container.transform);
                model.transform.localPosition = Vector3.zero;
                float yaw = actor.IsPlayerFleet ? 90f : -90f;
                model.transform.localRotation = actor.IsFlagship
                    ? Quaternion.Euler(0f, 90f, 0f)
                    : Quaternion.Euler(-90f, yaw, 0f);
                float sc = actor.IsFlagship ? 0.95f
                         : actor.IsOrbitalBoss ? 1.35f
                         : actor.IsQuantumSiphon ? 0.48f
                         : actor.Role == CombatShipRole.TankBomber ? 0.65f : 0.55f;
                model.transform.localScale = Vector3.one * sc;
                foreach (var c in model.GetComponentsInChildren<Collider>(true)) SafeDestroy(c);
            }
            else
            {
                model = GameObject.CreatePrimitive(actor.IsQuantumSiphon ? PrimitiveType.Sphere : PrimitiveType.Cube);
                SafeDestroy(model.GetComponent<Collider>());
                model.transform.SetParent(container.transform, false);
                model.transform.localScale = actor.IsFlagship ? new Vector3(2.4f, 0.9f, 1.5f)
                    : actor.IsOrbitalBoss ? new Vector3(3.2f, 1.2f, 2.2f)
                    : actor.IsQuantumSiphon ? Vector3.one * 0.95f
                    : actor.Role == CombatShipRole.TankBomber ? new Vector3(1.5f, 0.55f, 1.2f)
                    : actor.Role == CombatShipRole.LongRangeArtillery ? new Vector3(1.9f, 0.35f, 0.7f)
                    : new Vector3(1.2f, 0.30f, 0.9f);
                var mMat = new Material(_litTemplate);
                Color col = actor.IsQuantumSiphon ? new Color(0.84f, 0.26f, 1.00f)
                          : actor.IsPlayerFleet ? new Color(0.25f, 0.72f, 1f)
                          : new Color(0.95f, 0.32f, 0.25f);
                mMat.SetColor("_BaseColor", col);
                if (actor.IsQuantumSiphon)
                {
                    mMat.EnableKeyword("_EMISSION");
                    mMat.SetColor("_EmissionColor", col * 1.6f);
                }
                model.GetComponent<MeshRenderer>().sharedMaterial = mMat;
            }

            // Barra de HP + Escudo acima da nave (oculta automaticamente em inimigos no Apagão Iônico!)
            var bg = GameObject.CreatePrimitive(PrimitiveType.Quad);
            bg.name = "HpBarRoot";
            SafeDestroy(bg.GetComponent<Collider>());
            bg.transform.SetParent(container.transform, false);
            bg.transform.localPosition = new Vector3(0f, actor.IsOrbitalBoss || actor.IsFlagship ? 1.85f : 1.25f, 0f);
            bg.transform.localScale = new Vector3(1.4f, 0.11f, 1f);
            var bgMat = new Material(_transparentTemplate);
            bgMat.SetColor("_BaseColor", new Color(0.05f, 0.05f, 0.08f, 0.85f));
            bg.GetComponent<MeshRenderer>().sharedMaterial = bgMat;
            _hpBarRoots[actor.ActorId] = bg;

            var fg = GameObject.CreatePrimitive(PrimitiveType.Quad);
            SafeDestroy(fg.GetComponent<Collider>());
            fg.transform.SetParent(bg.transform, false);
            fg.transform.localPosition = new Vector3(0f, 0f, -0.01f);
            fg.transform.localScale = new Vector3(1.35f, 0.08f, 1f);
            var fgMat = new Material(_transparentTemplate);
            Color hpCol = actor.IsFlagship ? new Color(1.00f, 0.84f, 0.24f)
                        : actor.IsPlayerFleet ? new Color(0.2f, 0.95f, 0.4f)
                        : actor.IsQuantumSiphon ? new Color(0.84f, 0.30f, 1.00f)
                        : new Color(0.98f, 0.28f, 0.25f);
            fgMat.SetColor("_BaseColor", hpCol);
            fgMat.EnableKeyword("_EMISSION");
            fgMat.SetColor("_EmissionColor", hpCol);
            fg.GetComponent<MeshRenderer>().sharedMaterial = fgMat;
            _hpBarFills[actor.ActorId] = fg.transform;

            var shFg = GameObject.CreatePrimitive(PrimitiveType.Quad);
            SafeDestroy(shFg.GetComponent<Collider>());
            shFg.transform.SetParent(bg.transform, false);
            shFg.transform.localPosition = new Vector3(0f, 0.095f, -0.01f);
            shFg.transform.localScale = new Vector3(1.35f, 0.055f, 1f);
            var shMat = new Material(_transparentTemplate);
            Color shCol = new Color(0.24f, 0.88f, 1.00f);
            shMat.SetColor("_BaseColor", shCol);
            shMat.EnableKeyword("_EMISSION");
            shMat.SetColor("_EmissionColor", shCol);
            shFg.GetComponent<MeshRenderer>().sharedMaterial = shMat;
            _shieldBarFills[actor.ActorId] = shFg.transform;

            // Domo de Escudo Quântico [2]
            var dome = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            dome.name = "QuantumShieldDome";
            SafeDestroy(dome.GetComponent<Collider>());
            dome.transform.SetParent(container.transform, false);
            dome.transform.localScale = Vector3.one * (actor.IsFlagship ? 3.2f : 2.1f);
            var domeMat = new Material(_transparentTemplate);
            domeMat.SetColor("_BaseColor", new Color(0.22f, 0.90f, 1.00f, 0.24f));
            domeMat.EnableKeyword("_EMISSION");
            domeMat.SetColor("_EmissionColor", new Color(0.32f, 1.15f, 1.45f));
            dome.GetComponent<MeshRenderer>().sharedMaterial = domeMat;
            dome.SetActive(false);
            _shieldDomes[actor.ActorId] = dome;

            // Faísca 3D de Dano no Casco (<55% HP — legível mesmo no Apagão Iônico!)
            var spark = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            spark.name = "HullDamageSpark3D";
            SafeDestroy(spark.GetComponent<Collider>());
            spark.transform.SetParent(container.transform, false);
            spark.transform.localPosition = new Vector3(0f, 0.35f, 0f);
            var spMat = new Material(_transparentTemplate);
            spMat.SetColor("_BaseColor", new Color(1.00f, 0.42f, 0.12f, 0.78f));
            spMat.EnableKeyword("_EMISSION");
            spMat.SetColor("_EmissionColor", new Color(1.8f, 0.65f, 0.14f));
            spark.GetComponent<MeshRenderer>().sharedMaterial = spMat;
            spark.SetActive(false);
            _damageSparks[actor.ActorId] = spark;

            // Esfera de Carga de Especial no canhão 3D (legível mesmo no Apagão Iônico!)
            var chargeOrb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            chargeOrb.name = "SpecialChargeOrb3D";
            SafeDestroy(chargeOrb.GetComponent<Collider>());
            chargeOrb.transform.SetParent(container.transform, false);
            chargeOrb.transform.localPosition = new Vector3(actor.IsPlayerFleet ? 1.4f : -1.6f, 0.2f, 0f);
            var chMat = new Material(_transparentTemplate);
            chMat.SetColor("_BaseColor", new Color(1.00f, 0.18f, 0.56f, 0.85f));
            chMat.EnableKeyword("_EMISSION");
            chMat.SetColor("_EmissionColor", new Color(2.2f, 0.28f, 0.85f));
            chargeOrb.GetComponent<MeshRenderer>().sharedMaterial = chMat;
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

            // Turbina VFX AAA na cauda
            if (!actor.IsQuantumSiphon)
            {
                Vector3 rearDir = actor.IsPlayerFleet ? Vector3.left : Vector3.right;
                float rearDist = actor.IsFlagship || actor.IsOrbitalBoss ? 1.45f : (actor.Role == CombatShipRole.TankBomber ? 0.95f : 0.85f);
                var thruster = ShipThrusterVfxRig.AttachTo(
                    container.transform,
                    actor.Role,
                    localNozzleOffset: rearDir * rearDist,
                    localExhaustDirection: rearDir,
                    scale: actor.IsFlagship || actor.IsOrbitalBoss ? 1.45f : (actor.Role == CombatShipRole.TankBomber ? 1.10f : 0.88f),
                    enableGroundWash: false);
                _shipThrusters[actor.ActorId] = thruster;
            }

            return container;
        }

        private void SpawnBeamVfx(Vector3 start, Vector3 end, Color col)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            SafeDestroy(go.GetComponent<Collider>());
            go.transform.SetParent(_root, false);
            Vector3 mid = (start + end) * 0.5f;
            float len = Vector3.Distance(start, end);
            go.transform.position = mid;
            go.transform.LookAt(end);
            go.transform.localScale = new Vector3(0.38f, 0.38f, Mathf.Max(0.5f, len));
            var mat = new Material(_litTemplate);
            mat.SetColor("_BaseColor", col);
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", col * 2.2f);
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            _explosions.Add(new OrbitalExplosionVfx { Go = go, Elapsed = 0f, Duration = 0.48f, MaxScale = 0f });
        }

        private void SpawnShotVfx(Vector3 start, Vector3 end, OrbitalVfxKind kind)
        {
            var go = GameObject.CreatePrimitive(kind == OrbitalVfxKind.HeavyBomb ? PrimitiveType.Sphere : PrimitiveType.Cube);
            SafeDestroy(go.GetComponent<Collider>());
            go.transform.SetParent(_root, false);
            go.transform.position = start;
            go.transform.LookAt(end);
            go.transform.localScale = kind == OrbitalVfxKind.HeavyBomb
                ? new Vector3(0.28f, 0.28f, 0.28f)
                : kind == OrbitalVfxKind.RailMissile
                    ? new Vector3(0.10f, 0.10f, 0.75f)
                    : new Vector3(0.07f, 0.07f, 0.55f);

            Color col = kind == OrbitalVfxKind.HeavyBomb ? new Color(1f, 0.55f, 0.10f) :
                        kind == OrbitalVfxKind.RailMissile ? new Color(0.85f, 0.35f, 1.0f) :
                        new Color(0.20f, 0.95f, 1.0f);

            var mat = new Material(_litTemplate);
            mat.SetColor("_BaseColor", col);
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", col * 1.55f);
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;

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
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            SafeDestroy(go.GetComponent<Collider>());
            go.transform.SetParent(_root, false);
            go.transform.position = pos;
            go.transform.localScale = Vector3.one * 0.35f;

            var mat = new Material(_transparentTemplate);
            mat.SetColor("_BaseColor", col);
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", col * 1.65f);
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;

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
                if (kv.Value != null && kv.Value.gameObject.activeInHierarchy)
                    kv.Value.ApplyState(0.95f, 0f, kv.Value.transform.position, now);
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
        }

        private GameObject CreateBossPartNode(
            Transform parent,
            string bossActorId,
            OrbitalBossPartKind kind,
            Vector3 localPos,
            Vector3 localScale,
            Color color)
        {
            var go = GameObject.CreatePrimitive(kind == OrbitalBossPartKind.Turrets ? PrimitiveType.Cube : PrimitiveType.Sphere);
            go.name = $"BossPart_{kind}";
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;

            var col = go.GetComponent<Collider>();
            if (col != null) SafeDestroy(col);
            var sc = go.AddComponent<SphereCollider>();
            sc.radius = 0.85f;

            var tag = go.AddComponent<OrbitalShipClickTag>();
            tag.ActorId = bossActorId;
            tag.IsPlayerFleet = false;
            tag.IsBossPart = true;
            tag.BossPartKind = kind;

            var mat = new Material(_litTemplate);
            mat.SetColor("_BaseColor", color);
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", color * 1.9f);
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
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
                float sfxVol = GameSettingsManager.SfxVolume;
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
