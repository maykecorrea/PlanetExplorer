using System.Collections.Generic;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.VaelMora;
using PlanetDiscover.Presentation.Environment;
using PlanetDiscover.Presentation.Input;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PlanetDiscover.Presentation.VaelMora
{
    /// <summary>
    /// Abismo Submerso: mergulho (portão de imunidade), labirinto 2.5D com Aquatic2D, aliados por migalhas, slimes 2D,
    /// correntes termais, parede de cristal, baús, Âncora de Luz, câmara do Slime Cósmico. Áudio LP 750 Hz, volume local, cáusticas por light cookie.
    /// </summary>
    public sealed partial class VaelMoraSceneRuntimeController
    {
        public readonly Aquatic2DLocomotion _swim = new Aquatic2DLocomotion();
        private readonly AquaticBreadcrumbTrail _trail = new AquaticBreadcrumbTrail();
        public float SwimX { get; private set; }
        public float SwimY { get; private set; }
        public const float SwimRadius = 0.6f;
        public const float AureliaTrailDelay = 0.4f, ValeriusTrailDelay = 0.8f;
        public const float AureliaZ = 1.1f, ValeriusZ = -0.9f;

        public sealed class AbyssSlime { public Slime2DBrain Brain; public int DepthLevelBonus; public GameObject Go; public TextMesh Label; public GameObject Cloud; public readonly List<GameObject> ShardGos = new List<GameObject>(); public VaelMoraMobRig Rig; public Transform Visual; public float DeathT, Facing = 1f; public SlimeAiState LastState; }
        public readonly List<AbyssSlime> AbyssSlimes = new List<AbyssSlime>();
        private float _diveT;
        private bool _inBossChamber, _slimeIntroDone;
        private float _swimInvulnT, _slimeAtkCd = 4f, _slimeWaveT = -1f, _returnT = -1f;
        private GameObject _slimeWaveFx, _camParticles;
        private ParticleSystem _swimTrailPs;
        private Light _caustA, _caustB;
        private Volume _abyssVolume;
        private VaelMoraInteractable _abyssFocus;
        private string _abyssPromptText;
        private Vector3 _abyssPromptWorldPos;
        private bool _abyssPromptIsReturn;
        private int _abyssPromptCrystalIndex = -1;
        private bool _abyssControlsHintShown;
        private float _acidDotAccum, _acidDotCd;
        private float _ax, _ay; // âncora ativa (local)
        private bool _anchorSet;

        private Vector3 LabToWorld(float x, float y, float z = 0f) => World.LabyrinthOrigin + new Vector3(x, y, z);

        private void SetupAbyssPresentation()
        {
            // Ensure Phase 2 Drive AAA aquatic dressing is applied (strictly idempotent)
            VaelMoraAbyssRealisticDresser.EnsureDressed(World);

            // Volume local do labirinto (Pass 2 + ACES/SplitToning AAA): clareza esmeralda-turquesa que preserva coral, bronze e relevo esculpido
            var vgo = new GameObject("Abyss_LocalVolume");
            vgo.transform.SetParent(World.LabyrinthRoot, false);
            float w = VaelMoraAbyssLabyrinth.Width * VaelMoraAbyssLabyrinth.CellSize, h = VaelMoraAbyssLabyrinth.Height * VaelMoraAbyssLabyrinth.CellSize;
            vgo.transform.localPosition = new Vector3(w * 0.5f + 30f, -h * 0.5f, -10f);
            var box = vgo.AddComponent<BoxCollider>(); box.isTrigger = true; box.size = new Vector3(w + 120f, h + 80f, 120f);
            _abyssVolume = vgo.AddComponent<Volume>();
            _abyssVolume.isGlobal = false; _abyssVolume.blendDistance = 4f; _abyssVolume.priority = 10f;
            var prof = ScriptableObject.CreateInstance<VolumeProfile>();
            var tm = prof.Add<Tonemapping>(true); tm.mode.value = TonemappingMode.ACES;
            var ca = prof.Add<ColorAdjustments>(true); ca.colorFilter.value = Color.Lerp(Color.white, Hex("B8F5E8"), 0.36f); ca.contrast.value = 10f; ca.saturation.value = 9f;
            var st = prof.Add<SplitToning>(true); st.shadows.value = EnchantedLookRules.SplitTone(Hex("0D2636")); st.highlights.value = EnchantedLookRules.SplitTone(Hex("7CFBE0")); st.balance.value = -6f;
            var vg = prof.Add<Vignette>(true); vg.color.value = Hex("02171A"); vg.intensity.value = 0.20f;
            var dof = prof.Add<DepthOfField>(true); dof.mode.value = DepthOfFieldMode.Bokeh; dof.focusDistance.value = 18f;
            var bl = prof.Add<Bloom>(true); bl.threshold.value = EnchantedLookRules.BloomThresholdMin; bl.intensity.value = EnchantedLookRules.BloomIntensityMax * GameSettingsManager.BloomIntensityScale; bl.scatter.value = EnchantedLookRules.CaveBloomScatter;
            _abyssVolume.sharedProfile = prof;
            var camData = _cam.GetUniversalAdditionalCameraData();
            if (camData != null) camData.renderPostProcessing = true;

            // Feixes subaquáticos diagonais, mantos de névoa bioluminescente e esporos profundos
            CavernAtmosphereVfxController.BuildForVaelMoraAbyss(World.LabyrinthRoot, w, h);

            // Confinador da câmera lateral
            var conf = new GameObject("Abyss_CameraConfiner"); conf.transform.SetParent(World.LabyrinthRoot, false);
            conf.transform.localPosition = new Vector3(w * 0.5f + 25f, -h * 0.5f, -16f);
            var cbox = conf.AddComponent<BoxCollider>(); cbox.isTrigger = true; cbox.size = new Vector3(w + 70f, h + 40f, 40f);
            var cf = _vSide.gameObject.AddComponent<Unity.Cinemachine.CinemachineConfiner3D>(); cf.BoundingVolume = cbox;

            // Cáusticas: Decal Renderer Feature mexeria no renderer compartilhado por outras cenas → light cookie (2 camadas voronoi)
            _caustA = CausticLight("Abyss_Caustics_A", 1, 14f, 1.8f);
            _caustB = CausticLight("Abyss_Caustics_B", 2, 9f, 1.2f);
            // Leitura no nível do chão (diorama aquático): contraluz (rim) vindo do fundo, bounce suave bioluminescente e luz que segue o herói
            var rimGo = new GameObject("Abyss_RimLight"); rimGo.transform.SetParent(World.LabyrinthRoot, false);
            rimGo.transform.rotation = Quaternion.Euler(22f, 175f, 0f); // do fundo (+Z) para a câmera: contorna silhuetas e relevos do templo
            _abyssRim = rimGo.AddComponent<Light>(); _abyssRim.type = LightType.Directional; _abyssRim.color = Hex("88FFE4"); _abyssRim.intensity = 1.65f; _abyssRim.shadows = LightShadows.None; _abyssRim.enabled = false;
            var bounceGo = new GameObject("Abyss_BounceFill"); bounceGo.transform.SetParent(World.LabyrinthRoot, false);
            bounceGo.transform.rotation = Quaternion.Euler(35f, -24f, 0f); // fill frontal suave para esculpir cantos e bronzes sem achatar
            _abyssBounce = bounceGo.AddComponent<Light>(); _abyssBounce.type = LightType.Directional; _abyssBounce.color = Hex("6AD4C6"); _abyssBounce.intensity = 0.52f; _abyssBounce.shadows = LightShadows.None; _abyssBounce.enabled = false;
            var hlGo = new GameObject("Abyss_HeroLight"); hlGo.transform.SetParent(World.LabyrinthRoot, false);
            _abyssHeroLight = hlGo.AddComponent<Light>(); _abyssHeroLight.type = LightType.Point; _abyssHeroLight.range = 15f; _abyssHeroLight.intensity = 3.4f; _abyssHeroLight.color = Hex("C8FFF2"); _abyssHeroLight.shadows = LightShadows.None; _abyssHeroLight.enabled = false;

            // partículas presas à câmera (bolhas/esporos subindo)
            _camParticles = new GameObject("FX_CameraBubblesSpores");
            _camParticles.transform.SetParent(_cam.transform, false); _camParticles.transform.localPosition = new Vector3(0f, -2f, 8f);
            var ps = _camParticles.AddComponent<ParticleSystem>();
            var main = ps.main; main.startLifetime = 5f; main.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 1.1f); main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.16f);
            main.startColor = new Color(0.75f, 1f, 0.9f, 0.55f); main.maxParticles = 300; main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission; em.rateOverTime = 45f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(26f, 2f, 10f);
            var vel = ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World; vel.x = new ParticleSystem.MinMaxCurve(0f, 0f); vel.y = new ParticleSystem.MinMaxCurve(0.6f, 1.4f); vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
            var col = ps.colorOverLifetime; col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0.85f, 0.75f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;
            var camPsr = _camParticles.GetComponent<ParticleSystemRenderer>();
            camPsr.sharedMaterial = VaelMoraVisuals.SoftParticle("cam_bubbles", Color.white, softness: 0.65f, bubbleStyle: true);
            camPsr.shadowCastingMode = ShadowCastingMode.Off; camPsr.receiveShadows = false;
            _camParticles.SetActive(false);

            // slimes do labirinto (IA 2D, sem navmesh) — nível escalado pela profundidade no labirinto (+0..+3)
            foreach (var sp in World.GetComponentsInChildren<VaelMoraMobSpawn>(true))
            {
                if (sp.Where != VmMobSpawnKind.Abyss) continue;
                var lp = sp.transform.position - World.LabyrinthOrigin;
                int depthBonus = sp.DepthLevelBonus > 0
                    ? sp.DepthLevelBonus
                    : PlanetDiscover.Core.Combat.MapDepthLevelRules.ComputeVaelMoraAbyssDepthBonusFromLocalPos(lp.x, lp.y);
                var brain = Slime2DBrain.Create(sp.Kind, lp.x, lp.y, sp.Kind == VaelMoraMobKind.SlimeDivisorMeduso ? 4f : sp.Kind == VaelMoraMobKind.CriaturaDaFossa ? 5f : 6f);
                brain.MaxHp = brain.Hp = MobMaxHp(VaelMoraMobCatalog.Get(sp.Kind), depthBonus); // vida pela curva real + profundidade
                AddAbyssSlime(brain, depthBonus);
            }
        }

        private static Color Hex(string h) { ColorUtility.TryParseHtmlString("#" + h, out var c); return c; }

        private Light CausticLight(string name, int seed, float size, float intensity)
        {
            var go = new GameObject(name); go.transform.SetParent(World.LabyrinthRoot, false);
            go.transform.rotation = Quaternion.Euler(80f, 10f * seed, 0f);
            var l = go.AddComponent<Light>(); l.type = LightType.Directional; l.color = Hex("00F0A8"); l.intensity = intensity; l.shadows = LightShadows.None;
            l.cookie = VoronoiCookie(seed, 2.2f + seed * 0.4f);
            var add = l.GetUniversalAdditionalLightData();
            if (add != null) add.lightCookieSize = new Vector2(size, size);
            l.enabled = false;
            World.PlaceholderLog.Add(name + ": light cookie procedural (fallback do decal URP)");
            return l;
        }

        /// <summary>Cookie de cáusticas: voronoi tileável (distância à borda das células), potência 2,2–3.</summary>
        public static Texture2D VoronoiCookie(int seed, float power)
        {
            const int n = 128, cells = 6;
            var rng = new System.Random(seed * 977);
            var pts = new Vector2[cells * cells];
            for (int i = 0; i < pts.Length; i++) pts[i] = new Vector2((i % cells + (float)rng.NextDouble()) / cells, (i / cells + (float)rng.NextDouble()) / cells);
            var tex = new Texture2D(n, n, TextureFormat.R8, false) { wrapMode = TextureWrapMode.Repeat, name = "VM_CausticCookie_" + seed };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    var uv = new Vector2((x + 0.5f) / n, (y + 0.5f) / n);
                    float d1 = 9f, d2 = 9f;
                    foreach (var p in pts)
                        for (int oy = -1; oy <= 1; oy++) for (int ox = -1; ox <= 1; ox++)
                        {
                            float d = (uv - (p + new Vector2(ox, oy))).magnitude;
                            if (d < d1) { d2 = d1; d1 = d; } else if (d < d2) d2 = d;
                        }
                    float edge = Mathf.Clamp01(1f - (d2 - d1) * cells * 1.6f);
                    float v = Mathf.Pow(edge, power);
                    tex.SetPixel(x, y, new Color(v, v, v, v));
                }
            tex.Apply();
            return tex;
        }

        private AbyssSlime AddAbyssSlime(Slime2DBrain b, int depthLevelBonus = 0)
        {
            // raiz = posição da IA 2D; filho = visual (arte do Mayke com rig, pé ~meia célula abaixo do centro; ou procedural)
            var go = new GameObject("AbyssMob_" + b.Kind); go.transform.SetParent(World.LabyrinthRoot, false);
            go.transform.position = LabToWorld(b.X, b.Y);
            var vis = CreateMobVisual(b.Kind, go.transform, out var rig);
            if (rig != null && b.Kind == VaelMoraMobKind.CriaturaDaFossa) AddFossaLight(go.transform);
            if (rig != null) { if (b.Kind != VaelMoraMobKind.CriaturaDaFossa) rig.ExtraEmission = new Color(0.55f, 0.62f, 0.58f, 1f); var lp = vis.transform.localPosition; lp.y += b.Kind == VaelMoraMobKind.SlimeEspinhoCristal ? -0.6f : -1.2f; vis.transform.localPosition = lp; }
            else vis.transform.localPosition = Vector3.zero;
            var s = new AbyssSlime { Brain = b, DepthLevelBonus = depthLevelBonus, Go = go, Label = MakeLabel(go.transform, rig != null ? MobHeight(b.Kind) - 0.8f : 1.6f), Rig = rig, Visual = vis.transform };
            AbyssSlimes.Add(s);
            return s;
        }

        // ---------------------------------------------------------------- mergulho
        private void TryDive()
        {
            if (!Progress.CanDiveIntoAbyss) { _audio?.Play(_audio.AcidHiss); Die(Ui("vaelmora.ui.acid_death")); return; }
            Mode = VmMode.DiveTransition; _diveT = 0f;
            _abyssLookYaw = 0f; _abyssLookPitch = 0f;
            if (_vSide != null) _vSide.Lens.Dutch = 0f;
            if (_vBoss != null) _vBoss.Lens.Dutch = 0f;
            if (_sideTarget != null && _hero != null) _sideTarget.position = _hero.position;
            if (_vSide != null) _vSide.Lens.FieldOfView = 34f;
            SetActiveCam(_vSide); // blend ~1 s (CinemachineBrain.DefaultBlend)
            _hud?.Toast(Ui("vaelmora.ui.diving"), 1.5f);
        }

        private void TickDiveTransition(float dt)
        {
            _diveT += dt;
            if (_hero != null) _hero.position += Vector3.down * 2.2f * dt;
            _hud?.SetUnderwater(Mathf.Clamp01(_diveT));
            if (_diveT >= 1f)
            {
                VaelMoraAbyssLabyrinth.EntrancePoint(out float ex, out float ey);
                EnterAbyssAt(ex, ey);
                _hud?.Banner(Ui("vaelmora.ui.abyss_title"), 2.5f);
            }
        }

        private Light _sunLight, _abyssRim, _abyssBounce, _abyssHeroLight;

        /// <summary>
        /// Iluminação do labirinto (diorama aquático AAA): sol quase apagado, névoa esmeralda-turquesa límpida,
        /// ambiente de profundidade em três tons, cáusticas nítidas, luz-chave suave, contraluz do fundo, bounce frontal e luzes bioluminescentes.
        /// </summary>
        private void SetAbyssLighting(bool on)
        {
            if (_caustA != null) { _caustA.enabled = on; _caustA.intensity = on ? 2.8f : 1.8f; }
            if (_caustB != null) { _caustB.enabled = on; _caustB.intensity = on ? 1.85f : 1.2f; }
            var kl = World != null && World.LabyrinthRoot != null ? World.LabyrinthRoot.Find("Abyss_KeyLight") : null;
            if (kl != null)
            {
                var l = kl.GetComponent<Light>();
                if (l != null)
                {
                    l.enabled = on;
                    l.color = new Color(0.60f, 0.96f, 0.90f);
                    l.intensity = 0.92f;
                }
            }
            if (_abyssRim != null) _abyssRim.enabled = on;
            if (_abyssBounce != null) _abyssBounce.enabled = on;
            if (_abyssHeroLight != null) _abyssHeroLight.enabled = on;
            if (World != null && World.LabyrinthRoot != null)
            {
                var pulses = World.LabyrinthRoot.GetComponentsInChildren<AbyssBiolumPulse>(true);
                for (int i = 0; i < pulses.Length; i++)
                {
                    if (pulses[i] != null && pulses[i].TargetLight != null)
                        pulses[i].TargetLight.enabled = on;
                }
            }
            if (_sunLight != null) _sunLight.intensity = on ? 0.14f : 1.25f;
            RenderSettings.fog = true;
            if (on)
            {
                RenderSettings.ambientSkyColor = new Color(0.14f, 0.30f, 0.32f);
                RenderSettings.ambientEquatorColor = new Color(0.07f, 0.16f, 0.18f);
                RenderSettings.ambientGroundColor = new Color(0.03f, 0.06f, 0.08f);
                RenderSettings.fogColor = Hex("082E32"); RenderSettings.fogStartDistance = 16f; RenderSettings.fogEndDistance = 115f;
            }
            else
            {
                RenderSettings.ambientSkyColor = new Color(0.55f, 0.72f, 0.66f);
                RenderSettings.ambientEquatorColor = new Color(0.36f, 0.48f, 0.40f);
                RenderSettings.ambientGroundColor = new Color(0.16f, 0.2f, 0.16f);
                RenderSettings.fogColor = new Color(0.55f, 0.70f, 0.60f); RenderSettings.fogStartDistance = 120f; RenderSettings.fogEndDistance = 920f;
            }
        }

        private void ApplyAbyssWallBrokenVisuals()
        {
            if (World == null) return;
            if (World.AbyssWallPieces != null)
                for (int i = 0; i < World.AbyssWallPieces.Count; i++)
                    if (World.AbyssWallPieces[i] != null) World.AbyssWallPieces[i].SetActive(false);
            if (World.AbyssSecretFog != null) World.AbyssSecretFog.SetActive(false);
        }

        private void EnsureSwimTrailBubbles(bool active)
        {
            if (_hero == null) return;
            if (_swimTrailPs == null && active)
            {
                var go = new GameObject("FX_SwimTrailBubbles");
                go.transform.SetParent(_hero, false);
                go.transform.localPosition = new Vector3(0f, 0.75f, -0.25f);
                _swimTrailPs = go.AddComponent<ParticleSystem>();
                var main = _swimTrailPs.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.8f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.45f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.13f);
                main.startColor = new Color(0.80f, 1f, 0.94f, 0.62f);
                main.maxParticles = 120;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                var em = _swimTrailPs.emission;
                em.rateOverTime = 4f;
                var sh = _swimTrailPs.shape;
                sh.shapeType = ParticleSystemShapeType.Sphere;
                sh.radius = 0.35f;
                var vel = _swimTrailPs.velocityOverLifetime;
                vel.enabled = true;
                vel.space = ParticleSystemSimulationSpace.World;
                vel.x = new ParticleSystem.MinMaxCurve(0f, 0f);
                vel.y = new ParticleSystem.MinMaxCurve(0.55f, 1.25f);
                vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
                var col = _swimTrailPs.colorOverLifetime;
                col.enabled = true;
                var grad = new Gradient();
                grad.SetKeys(
                    new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                    new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0f, 1f) });
                col.color = grad;
                var r = go.GetComponent<ParticleSystemRenderer>();
                r.sharedMaterial = VaelMoraVisuals.SoftParticle("swim_trail_bubbles", Color.white, softness: 0.65f, bubbleStyle: true);
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            if (_swimTrailPs != null)
            {
                _swimTrailPs.gameObject.SetActive(active);
                if (active) _swimTrailPs.Play();
                else _swimTrailPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }

        private void ClearAbyssTransientState()
        {
            _abyssLookYaw = 0f;
            _abyssLookPitch = 0f;
            if (_vSide != null) _vSide.Lens.Dutch = 0f;
            if (_vBoss != null) _vBoss.Lens.Dutch = 0f;
            _swimInvulnT = 0f;
            _slimeWaveT = -1f;
            _returnT = -1f;
            _acidDotAccum = 0f;
            _acidDotCd = 0f;
            _abyssFocus = null;
            _abyssPromptText = null;
            _abyssPromptIsReturn = false;
            _abyssPromptCrystalIndex = -1;
            if (_slimeWaveFx != null) _slimeWaveFx.SetActive(false);
        }

        private void EnterAbyssAt(float x, float y)
        {
            ClearAbyssTransientState();
            _inBossChamber = false;
            if (Progress.AbyssWallBroken) { AbyssWall.ForceBreak(); ApplyAbyssWallBrokenVisuals(); }
            SwimX = x; SwimY = y; _swim.VelX = _swim.VelY = 0f; _swim.YawDegrees = 90f;
            for (int i = 0; i < 60; i++) _trail.Record(0.02f, x, y);
            Mode = VmMode.Abyss;
            _audio?.SetUnderwater(true);
            _hud?.SetUnderwater(1f);
            if (_camParticles != null) _camParticles.SetActive(true);
            EnsureSwimTrailBubbles(true);
            SetSwimPoseWeight(1f);
            SetAbyssLighting(true);
            if (_sideTarget != null) _sideTarget.position = LabToWorld(x, y);
            if (_vSide != null) _vSide.PreviousStateIsValid = false;
            SetActiveCam(_vSide);
            PlaceSwimmers(0f);
            _petController?.SetVisible(false);
            if (!_abyssControlsHintShown && _hud != null)
            {
                _abyssControlsHintShown = true;
                _hud.Toast(Ui("vaelmora.ui.abyss_controls"), 5.5f);
            }
        }

        /// <summary>Capturas/testes: simula o grupo nadando de (x,y) com velocidade (vx,vy) por n passos e aplica a pose de nado.</summary>
        public void DebugSwimPartyAt(float x, float y, float vx, float vy, int steps = 30, float dt = 1f / 30f)
        {
            Mode = VmMode.Abyss;
            SetSwimPoseWeight(1f);
            _swim.YawDegrees = vx >= 0f ? 90f : -90f;
            for (int i = 0; i < steps; i++)
            {
                x += vx * dt; y += vy * dt;
                SwimX = x; SwimY = y; _swim.VelX = vx; _swim.VelY = vy;
                _trail.Record(dt, x, y);
                PlaceSwimmers(dt);
            }
            foreach (var l in new[] { _heroSwimPose, _aurSwimPose, _valSwimPose }) if (l != null) l.ApplyPose();
        }

        /// <summary>Somente para capturas em edit mode: liga/desliga o visual submerso sem mover o herói.</summary>
        public void DebugAbyssLook(bool on)
        {
            SetAbyssLighting(on);
            if (_hud != null) _hud.SetUnderwater(on ? 1f : 0f);
        }

        private void ReturnToSurface()
        {
            EndGlobCombat();
            ClearAbyssTransientState();
            Mode = VmMode.Surface; _inBossChamber = false;
            _audio?.SetUnderwater(false); _hud?.SetUnderwater(0f); if (_camParticles != null) _camParticles.SetActive(false);
            _hud?.SetProgress(-1f, null);
            EnsureSwimTrailBubbles(false);
            SetSwimPoseWeight(0f);
            SetAbyssLighting(false);
            _cavernAtmoBlend = -1f;
            var d = VaelMoraLayout.AbyssDivePoint;
            var p = new Vector3(d.X - 6f, 0.5f, d.Z - 3f);
            _hero.rotation = Quaternion.Euler(0f, 225f, 0f);
            _hero.position = p + Vector3.up * _heroFoot; PlaceOnGround(_hero, _heroFoot);
            _vy = 0f; _valVy = 0f; _aurVy = 0f;
            if (IsAureliaInParty && _aurelia != null)
            {
                _aurelia.rotation = Quaternion.identity;
                _aurelia.position = p + new Vector3(-2f, _aurFoot, -2f);
                PlaceOnGround(_aurelia, _aurFoot);
            }
            if (IsValeriusActiveInParty && _valerius != null)
            {
                _valerius.rotation = Quaternion.identity;
                _valerius.position = p + new Vector3(2f, _valFoot, -2f);
                PlaceOnGround(_valerius, _valFoot);
            }
            _petController?.NotifyHeroTeleported();
            UpdatePetCompanion(0f, visible: true);
            _camPivot.position = _hero.position;
            _vSurface.PreviousStateIsValid = false;
            SetActiveCam(_vSurface);
            _respawn = _hero.position;
        }

        private void RespawnInAbyss()
        {
            EndGlobCombat();
            ClearAbyssTransientState();
            float x, y;
            if (_anchorSet) { x = _ax; y = _ay; } else VaelMoraAbyssLabyrinth.EntrancePoint(out x, out y);
            if (_inBossChamber) { VaelMoraAbyssLabyrinth.BossExitPoint(out x, out y); x -= 2f; _inBossChamber = false; }
            Mode = VmMode.Abyss;
            SwimX = x; SwimY = y; _swim.VelX = _swim.VelY = 0f; _swim.YawDegrees = 90f;
            _swimInvulnT = 1.5f;
            for (int i = 0; i < 60; i++) _trail.Record(0.02f, x, y);
            _audio?.SetUnderwater(true);
            _hud?.SetUnderwater(1f);
            _hud?.SetProgress(-1f, null);
            if (_camParticles != null) _camParticles.SetActive(true);
            EnsureSwimTrailBubbles(true);
            SetSwimPoseWeight(1f);
            SetAbyssLighting(true);
            if (_sideTarget != null) _sideTarget.position = LabToWorld(x, y);
            if (_vSide != null) _vSide.PreviousStateIsValid = false;
            SetActiveCam(_vSide);
            PlaceSwimmers(0f);
            _petController?.SetVisible(false);
        }

        // ---------------------------------------------------------------- loop submerso
        private void TickAbyss(float dt)
        {
            float t = Time.time;
            if (_vSide != null) _vSide.Lens.Dutch = _inBossChamber ? 0f : Mathf.Sin(t * 0.7f) * 0.35f; // ondulação de tela bem sutil
            if (_vBoss != null) _vBoss.Lens.Dutch = _inBossChamber ? Mathf.Sin(t * 0.5f) * 0.18f : 0f;
            if (_caustA != null) { var a = _caustA.GetUniversalAdditionalLightData(); if (a != null) a.lightCookieOffset = new Vector2(t * 0.35f, t * 0.12f); }
            if (_caustB != null) { var b = _caustB.GetUniversalAdditionalLightData(); if (b != null) b.lightCookieOffset = new Vector2(-t * 0.22f, t * 0.27f); }
            if (dt <= 0f) { PlaceSwimmers(0f); return; }

            bool inputBlocked = UIInputBlocker.AreGameplayKeysBlocked || IsVaelMoraMenuOpen;
            if (!IsVaelMoraMenuOpen)
            {
                // Órbita/olhar global padrão com Ctrl/botão direito também no Abismo e Câmara do Boss
                Vector2 abyssOrbit = CameraOrbitInput.Poll().OrbitDelta;
                if (abyssOrbit.sqrMagnitude > 0f)
                {
                    _abyssLookYaw = Mathf.Clamp(_abyssLookYaw + abyssOrbit.x * CameraOrbitRules.YawDegreesPerPixel, -42f, 42f);
                    _abyssLookPitch = Mathf.Clamp(_abyssLookPitch - abyssOrbit.y * CameraOrbitRules.PitchDegreesPerPixel, -24f, 28f);
                }
            }
            else
            {
                CameraOrbitInput.Poll();
            }
            var activeAbyssCam = _inBossChamber ? _vBoss : _vSide;
            if (activeAbyssCam != null)
            {
                Quaternion wantRot = Quaternion.Euler(_abyssLookPitch, _abyssLookYaw, 0f);
                activeAbyssCam.transform.rotation = Quaternion.Slerp(activeAbyssCam.transform.rotation, wantRot, CameraOrbitRules.DampingFactor(dt));

                if (!IsVaelMoraMenuOpen && !UIInputBlocker.IsWorldPointerBlocked)
                {
                    float zoomDelta = DesktopInputRouter.GetCameraZoomDelta(dt);
                    if (Mathf.Abs(zoomDelta) > 0.001f)
                    {
                        var pc = activeAbyssCam.GetComponent<Unity.Cinemachine.CinemachinePositionComposer>();
                        if (pc != null)
                        {
                            float minD = _inBossChamber ? 10f : 5f;
                            float maxD = _inBossChamber ? 65f : 45f;
                            pc.CameraDistance = CameraOrbitRules.ApplyZoom(pc.CameraDistance, zoomDelta, minD, maxD);
                        }
                    }
                }
            }
            Vector2 mv = DebugMove ?? (inputBlocked ? Vector2.zero : DesktopInputRouter.GetMoveVector());
            // Aceita tanto Alt (SprintDodge) quanto Shift (Sprint) para braçada responsiva com i-frames
            bool stroke = !inputBlocked && (GameInputBindings.WasPressed(GameInputAction.SprintDodge) || GameInputBindings.WasPressed(GameInputAction.Sprint));
            if (stroke) { _swimInvulnT = 0.25f; _audio?.Play(_audio.SwimStroke, 0.6f, Random.Range(0.9f, 1.1f)); EmitBubbles(); }
            _swimInvulnT -= dt; _invulnT -= dt;
            VaelMoraAbyssLabyrinth.CurrentForceAt(SwimX, SwimY, out float fx, out float fy);
            int strokesBefore = _swim.StrokeCount;
            _swim.Tick(dt, mv.x, mv.y, stroke, fx, fy);
            if (_swim.StrokeCount != strokesBefore && !stroke) _audio?.Play(_audio.SwimStroke, 0.35f);
            // Limite de segurança contra empurrões extremos (Vórtice/Expel do Glob) + sub-passos para não atravessar paredes
            const float maxAllowedVel = 18f;
            float curSpd = _swim.Speed;
            if (curSpd > maxAllowedVel) { float sk = maxAllowedVel / curSpd; _swim.VelX *= sk; _swim.VelY *= sk; }
            MoveSwimmerWithSubsteps(dt);
            if (_swimTrailPs != null)
            {
                var em = _swimTrailPs.emission;
                em.rateOverTime = _swim.BubbleRate * 1.4f;
            }
            _trail.Record(dt, SwimX, SwimY);
            PlaceSwimmers(dt);
            if (_sideTarget != null) _sideTarget.position = LabToWorld(SwimX, SwimY);

            // entrou ou saiu da câmara do boss?
            VaelMoraAbyssLabyrinth.BossExitPoint(out float bxp, out float byp);
            if (!_inBossChamber && SwimX > bxp + 3f)
            {
                _inBossChamber = true;
                _abyssLookYaw = 0f; _abyssLookPitch = 0f;
                if (_vSide != null) _vSide.Lens.Dutch = 0f;
                SetActiveCam(_vBoss);
                _audio?.Play(_audio.SlimeBass, 0.72f);
                if (!_slimeIntroDone && !Slime.IsResolved)
                {
                    _slimeIntroDone = true;
                    PlayScene(VaelMoraDialogueCatalog.Cena5Slime, false, () =>
                    {
                        _hud?.Toast(Ui("vaelmora.ui.slime_hint"), 5f);
                        if (!Slime.IsResolved && !BossVideoBlocking && !CutsceneVideoOverlayController.AnyPlaying && !BossBuffWarningModalOverlay.IsAnyOpen)
                        {
                            BossBuffWarningModalOverlay.TryShowForBoss(
                                Session,
                                "vm_boss_glob",
                                fallbackDisplayName: LocalizationCatalog.T("Glob, o Grande Comedor", "Glob, the Great Devourer", Lang),
                                fallbackLevel: VaelMoraCombatRules.SlimeLevel,
                                isFinalBoss: false,
                                unitId: _heroUnit?.UnitId,
                                isBossDefeated: false);
                        }
                    });
                    return;
                }
            }
            else if (_inBossChamber && SwimX < bxp - 1f)
            {
                _inBossChamber = false;
                _abyssLookYaw = 0f; _abyssLookPitch = 0f;
                _globDashWarnT = 0f;
                _globHud?.Show(false);
                _hud?.SetProgress(-1f, null);
                SetAbyssLighting(true);
                SetActiveCam(_vSide);
            }

            if (_inBossChamber && !Slime.IsResolved && GlobCombat == null)
            {
                if (BossBuffWarningModalOverlay.IsAnyOpen) return;
                if (!BossVideoBlocking && !CutsceneVideoOverlayController.AnyPlaying
                    && BossBuffWarningModalOverlay.TryShowForBoss(
                        Session,
                        "vm_boss_glob",
                        fallbackDisplayName: LocalizationCatalog.T("Glob, o Grande Comedor", "Glob, the Great Devourer", Lang),
                        fallbackLevel: VaelMoraCombatRules.SlimeLevel,
                        isFinalBoss: false,
                        unitId: _heroUnit?.UnitId,
                        isBossDefeated: false))
                    return;
            }

            TickAbyssCombat(dt);
            TickAbyssSlimes(dt);
            if (_inBossChamber) TickSlimeGuardian(dt);
            UpdateAbyssFocus();
            if (!UIInputBlocker.AreConfirmKeysBlocked && !IsVaelMoraMenuOpen && GameInputBindings.WasPressed(GameInputAction.Interact))
            {
                if (TryTriggerAbyssFocusedInteract()) return;
            }
            if (!UIInputBlocker.AreConfirmKeysBlocked && !IsVaelMoraMenuOpen && GameInputBindings.WasPressed(GameInputAction.Potion))
                DrinkPotion();
            _hud?.SetZone(_inBossChamber ? LocalizationCatalog.T("Abismo do Glob", "Glob's Abyss", Lang) : LocalizationCatalog.T("Labirinto do Abismo Ácido", "Acid Abyss Labyrinth", Lang));
            _lastZoneLabel = null;
            _bannerZone = VaelMoraZone.AbismoSubmerso; _heroMovingForBanter = _swim.Speed > 0.5f; _acidImmuneContact = true;
            _hud?.SetObjective(Slime.IsResolved ? Ui("vaelmora.obj.return_surface") : Ui("vaelmora.obj.slime"));
            if (_returnT >= 0f) { _returnT -= dt; if (_returnT < 0f) ReturnToSurface(); }
        }

        private void MoveSwimmerWithSubsteps(float dt)
        {
            float dx = _swim.VelX * dt;
            float dy = _swim.VelY * dt;
            float maxDelta = Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy));
            int steps = Mathf.Clamp(Mathf.CeilToInt(maxDelta / (SwimRadius * 0.65f)), 1, 8);
            float sx = dx / steps, sy = dy / steps;
            bool anyBx = false, anyBy = false;
            for (int i = 0; i < steps; i++)
            {
                float nx = SwimX + sx;
                bool bx = SolidAt(nx, SwimY);
                if (!bx) SwimX = nx; else anyBx = true;

                float ny = SwimY + sy;
                bool by = SolidAt(SwimX, ny);
                if (!by) SwimY = ny; else anyBy = true;
            }
            if (anyBx || anyBy) _swim.OnBlocked(anyBx, anyBy);
        }

        /// <summary>Filtra apenas colisores estruturais (rochas, parede quebrável, túneis e plataformas do Glob).
        /// Ignora baús, âncoras, cristais decorativos/ressonantes e VFX para nunca prender o nadador.</summary>
        private bool IsSolidAbyssWallCollider(Collider c)
        {
            if (c == null || c.isTrigger || World == null || World.LabyrinthRoot == null) return false;
            if (!c.transform.IsChildOf(World.LabyrinthRoot)) return false;
            if (c.GetComponentInParent<VaelMoraInteractable>() != null) return false;
            if (World.CosmicSlime != null && c.transform.IsChildOf(World.CosmicSlime)) return false;
            string n = c.gameObject.name;
            if (n.StartsWith("PROC_labirinto_parede_cristal") || n.StartsWith("ART_labirinto_parede_cristal")
                || n.StartsWith("PROC_bau_reliquia") || n.StartsWith("ART_bau_reliquia")
                || n.StartsWith("PROC_labirinto_ancora_de_luz") || n.StartsWith("ART_labirinto_ancora_de_luz")
                || n.StartsWith("PROC_abismo_cristal_ressonante") || n.StartsWith("ART_abismo_cristal_ressonante")
                || n.StartsWith("FX_"))
                return false;
            return true;
        }

        public bool SolidAt(float x, float y)
        {
            var p = LabToWorld(x, y);
            var cols = Physics.OverlapSphere(p, SwimRadius, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            foreach (var c in cols) if (IsSolidAbyssWallCollider(c)) return true;
            return false;
        }

        private VaelMoraSwimPoseLayer _heroSwimPose, _aurSwimPose, _valSwimPose;
        public VaelMoraSwimPoseLayer HeroSwimPose => _heroSwimPose;

        private void EnsureSwimPoseLayers()
        {
            if (_heroSwimPose == null && _hero != null) _heroSwimPose = VaelMoraSwimPoseLayer.Attach(_hero);
            if (_aurSwimPose == null && _aurelia != null) _aurSwimPose = VaelMoraSwimPoseLayer.Attach(_aurelia);
            if (_valSwimPose == null && _valerius != null) _valSwimPose = VaelMoraSwimPoseLayer.Attach(_valerius);
        }

        private void SetSwimPoseWeight(float w)
        {
            EnsureSwimPoseLayers();
            foreach (var l in new[] { _heroSwimPose, _aurSwimPose, _valSwimPose }) if (l != null) { l.Weight = w; l.Frozen = false; }
        }

        private void PlaceSwimmers(float dt)
        {
            if (_abyssHeroLight != null) _abyssHeroLight.transform.position = LabToWorld(SwimX, SwimY) + new Vector3(0f, 1.8f, -3.5f);
            EnsureSwimPoseLayers();
            float pitch = SwimStrokeCycle.BodyPitchDegrees(_swim.VelX * FacingSignX(), _swim.VelY, Aquatic2DParams.MaxSpeed);
            var rot = Quaternion.Euler(0f, _swim.YawDegrees, 0f) * Quaternion.Euler(pitch, 0f, 0f);
            var center = LabToWorld(SwimX, SwimY);
            _hero.rotation = rot;
            _hero.position = center - rot * Vector3.up * 0.9f;
            // controlador real toca o idle (braços/pernas são sobrescritos pela camada de nado)
            _heroAnim?.SetExplorationLocomotion(0f, false, center.y, Mathf.Max(dt, 1e-4f));
            if (_heroSwimPose != null) { _heroSwimPose.Intensity = Mathf.Clamp01(_swim.Speed / Aquatic2DParams.MaxSpeed); _heroSwimPose.Frozen = TacticalPaused; _heroSwimPose.Advance(dt); }
            if (IsAureliaActiveInParty && IsVaelMoraAllyAlive(AureliaUnit, _aurAnim)) PlaceAlly(_aurelia, _aurAnim, _aurSwimPose, AureliaTrailDelay, AureliaZ, dt);
            if (IsValeriusActiveInParty && IsVaelMoraAllyAlive(ValeriusUnit, _valAnim)) PlaceAlly(_valerius, _valAnim, _valSwimPose, ValeriusTrailDelay, ValeriusZ, dt);
        }

        /// <summary>O yaw ±90° já vira o corpo; a inclinação usa a velocidade no sentido do olhar.</summary>
        private float FacingSignX() => _swim.YawDegrees >= 0f ? 1f : -1f;

        private void PlaceAlly(Transform a, HeroAnimationController anim, VaelMoraSwimPoseLayer pose, float delay, float z, float dt)
        {
            if (a == null) return;
            if (!_trail.Sample(delay, out float x, out float y)) { x = SwimX; y = SwimY; }
            var target = LabToWorld(x, y, z);
            var prev = a.position + a.rotation * Vector3.up * 0.9f;
            var vel = dt > 0f ? (target - prev) / dt : Vector3.zero;
            float curYaw = a.eulerAngles.y;
            float desiredYaw = Mathf.Abs(vel.x) > 0.2f ? (vel.x > 0f ? 90f : -90f) : curYaw;
            float yaw = dt > 0f ? Mathf.MoveTowardsAngle(curYaw, desiredYaw, 540f * dt) : desiredYaw;
            float sign = Mathf.Repeat(yaw + 180f, 360f) - 180f >= 0f ? 1f : -1f;
            float pitch = SwimStrokeCycle.BodyPitchDegrees(vel.x * sign, vel.y, Aquatic2DParams.MaxSpeed);
            var rot = Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(pitch, 0f, 0f);
            a.rotation = rot; a.position = target - rot * Vector3.up * 0.9f;
            anim?.SetExplorationLocomotion(0f, false, target.y, Mathf.Max(dt, 1e-4f));
            if (pose != null) { pose.Intensity = Mathf.Clamp01(vel.magnitude / Aquatic2DParams.MaxSpeed); pose.Frozen = TacticalPaused; pose.Advance(dt); }
        }

        private void EmitBubbles(Vector3? worldOverride = null, Color? tint = null, int count = 18)
        {
            var go = new GameObject("FX_SwimBubbles"); go.transform.position = worldOverride ?? LabToWorld(SwimX, SwimY);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main; main.startLifetime = 1.2f; main.startSpeed = new ParticleSystem.MinMaxCurve(1f, 3f); main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.18f);
            main.startColor = tint ?? new Color(0.85f, 1f, 0.95f, 0.8f); main.loop = false; main.duration = 0.2f; main.stopAction = ParticleSystemStopAction.Destroy;
            var em = ps.emission; em.rateOverTime = 0f; em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)Mathf.Clamp(count, 4, 60)) });
            var col = ps.colorOverLifetime; col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = VaelMoraVisuals.SoftParticle("bubble_burst", Color.white, softness: 0.65f, bubbleStyle: true);
            r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            ps.Play();
        }

        // ---------------------------------------------------------------- combate submerso (mesmos tempos; impactos mais graves)
        private static float AbyssMobBodyRadius(VaelMoraMobKind kind)
        {
            switch (kind)
            {
                case VaelMoraMobKind.SlimeDivisorMeduso:
                case VaelMoraMobKind.CriaturaDaFossa:
                    return 1.3f;
                case VaelMoraMobKind.SlimeAcidoComum:
                case VaelMoraMobKind.SlimeEspinhoCristal:
                    return 0.8f;
                case VaelMoraMobKind.SlimeMiniDivisor:
                    return 0.65f;
                default:
                    return Mathf.Max(0.6f, VaelMoraMobPlacement.BodyRadius(kind));
            }
        }

        private void TickAbyssCombat(float dt)
        {
            _atkCd -= dt;
            TryBeginHeroAttack(dt);
            if (_atkImpactT < 0f) return;
            _atkImpactT -= dt;
            if (_atkImpactT >= 0f) return;
            float face = _swim.FacingSign, reach = CurrentReach(_atkHeavy ? 3.2f : 2.7f);
            var wepProfile = ResolveHeroBasicWeaponProfile();
            if (wepProfile != null && wepProfile.IsRanged)
                reach = Mathf.Max(reach, wepProfile.ReachMeters * 0.85f);
            bool around = _curHalfAngle >= 179f;
            bool hit = false;
            foreach (var s in AbyssSlimes)
            {
                var b = s.Brain;
                if (b.State == SlimeAiState.Morto) continue;
                float bodyR = AbyssMobBodyRadius(b.Kind);
                float effReach = reach + bodyR;
                float dx = b.X - SwimX, dy = b.Y - SwimY;
                if ((!around && dx * face < -(0.6f + bodyR * 0.5f)) || dx * dx + dy * dy > effReach * effReach) continue;
                int dealt = b.TakeDamage(HeroHitOnMob(VaelMoraMobCatalog.Get(b.Kind), s.DepthLevelBonus));
                if (dealt > 0)
                {
                    FloatingDamageNumberSystem.Spawn(LabToWorld(b.X, b.Y, -0.8f) + Vector3.up * 1.1f, dealt, DamagePopupKind.Physical, _lastHitWasCrit);
                    if (b.State != SlimeAiState.Morto) s.Rig?.PlayHit();
                }
                hit = true;
            }
            // Coletor Dourado (Jackpot) no abismo: mesmo alcance/direção do golpe (em volta se skill circular).
            if (_hero != null)
            {
                Vector3 abyssFeet = _hero.position;
                if (TryDamageJackpotFromHero(j =>
                    {
                        Vector3 d = j.WorldPosition - abyssFeet;
                        if (d.magnitude > reach + JackpotBodyRadius + 1.0f) return false;
                        return around || d.x * face >= -0.6f;
                    }, _curPower, _atkHeavy))
                    hit = true;
            }
            // parede de cristal rachada: só golpe pesado/stagger/explosão
            if (!AbyssWall.Broken && World != null && World.AbyssWallPieces != null)
                foreach (var piece in World.AbyssWallPieces)
                {
                    if (piece == null) continue;
                    var lp = piece.transform.localPosition;
                    if (Mathf.Abs(lp.x - SwimX) < reach + 2f && Mathf.Abs(lp.y - SwimY) < 3f)
                    {
                        bool counted = AbyssWall.Hit(_atkHeavy ? BreakableCrystalWall.HitKind.Pesado : BreakableCrystalWall.HitKind.Leve);
                        _hud?.Toast(counted ? string.Format(Ui("vaelmora.ui.wall_hit"), AbyssWall.Hits, BreakableCrystalWall.HitsToBreak) : Ui("vaelmora.ui.wall"), 1.6f);
                        EmitBubbles(piece.transform.position, new Color(0.55f, 0.95f, 1f, 0.85f), counted ? 24 : 10);
                        if (AbyssWall.Broken) BreakAbyssWall();
                        hit = true;
                        break;
                    }
                }
            // cristais ressonantes / núcleo do Slime (e Rei Glob Forma 1 e 12x)
            if (_inBossChamber && !Slime.IsResolved)
            {
                for (int i = 0; i < World.SlimeChamberCrystals.Count; i++)
                {
                    var cp = World.SlimeChamberCrystals[i].position - World.LabyrinthOrigin;
                    if ((new Vector2(cp.x, cp.y) - new Vector2(SwimX, SwimY)).magnitude > reach + 1.5f) continue;
                    if (Slime.Phase == GuardianPhase.MissaoDePaz)
                        StrikeResonantCrystal(i);
                    hit = true;
                }
                int globRaw = HeroHitOn(VaelMoraCombatRules.SlimeLevel, VaelMoraCombatRules.SlimeDef);
                if (Slime.Phase == GuardianPhase.Combate && GlobCombat != null)
                {
                    if (StrikeGlob(reach, globRaw)) hit = true;
                    goto glob_done;
                }
                if (World.CosmicSlime != null)
                {
                    var sc = World.CosmicSlime.position - World.LabyrinthOrigin;
                    if ((new Vector2(sc.x, sc.y) - new Vector2(SwimX, SwimY)).magnitude < reach + 5.0f)
                    {
                        bool wasPeace = Slime.Phase != GuardianPhase.Combate;
                        if (wasPeace) Slime.StartCombat();
                        if (GlobCombat == null) BeginGlobCombat();
                        Vector2 hitArena = new Vector2(sc.x, sc.y) - GlobCenterLab;
                        ApplyGlobHit(globRaw, hitArena);
                        if (wasPeace)
                        {
                            _hud?.Banner(Ui("vaelmora.ui.slime_angry"), 2.5f);
                            ShowBossCombatSubtitle(VaelMoraDialogueCatalog.Cena5GlobGanancia12xLine, 5.5f);
                            _slimeAtkCd = 2f;
                        }
                        if (GlobCombat != null && GlobCombat.Defeated)
                        {
                            Slime.ApplyDamageToBody(1 << 24);
                            EndGlobCombat();
                            if (Slime.IsResolved) OnSlimeResolved();
                        }
                        hit = true;
                    }
                }
            }
            glob_done:
            if (hit)
            {
                _audio?.Play(_audio.DeepImpact, _atkHeavy ? 1f : 0.7f, _atkHeavy ? 0.75f : 0.9f);
                if (_atkHeavy) _swim.OnHeavyHitLanded(); // knockback aquático: o atacante recua
            }
        }

        private void StrikeResonantCrystal(int i)
        {
            if (i < 0 || i >= World.SlimeChamberCrystals.Count || Slime.Phase != GuardianPhase.MissaoDePaz) return;
            bool ok = Slime.StrikeCrystal(i);
            _hud?.Toast(ok ? Ui("vaelmora.ui.crystal_stable") : (Slime.IsCrystalStable(i) ? "" : Ui("vaelmora.ui.crystal_offphase")), 1.4f);
            if (ok)
            {
                OverrideCrystalStable(i);
                _audio?.Play(_audio.Chime, 0.65f, 1.2f);
                EmitBubbles(World.SlimeChamberCrystals[i].position, new Color(0.32f, 0.96f, 1f, 0.9f), 26);
            }
            else if (!Slime.IsCrystalStable(i))
            {
                _audio?.Play(_audio.Deny, 0.45f, 1.0f);
            }
            if (Slime.IsResolved) OnSlimeResolved();
        }

        private void BreakAbyssWall()
        {
            Progress.AbyssWallBroken = true;
            ApplyAbyssWallBrokenVisuals();
            SaveVaelMoraProgressToSession();
            _audio?.Play(_audio.DeepImpact, 1f, 0.6f);
            _hud?.Toast(Ui("vaelmora.ui.wall_broken"), 3f);
        }

        private void TickAbyssSlimes(float dt)
        {
            System.Func<float, float, float, float, bool> los = (x0, y0, x1, y1) =>
            {
                var a = LabToWorld(x0, y0); var b = LabToWorld(x1, y1);
                var delta = b - a;
                float dist = delta.magnitude;
                if (dist <= 0.01f) return true;
                int n = Physics.RaycastNonAlloc(a, delta / dist, _hits, dist, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < n; i++) if (IsSolidAbyssWallCollider(_hits[i].collider)) return false;
                return true;
            };
            System.Func<float, float, float, float, bool> blocked = (x, y, dx, dy) => SolidAt(x + dx * 0.9f, y + dy * 0.9f);
            System.Func<float, float, bool> safe = InAnyAnchorAura;
            var spawned = new List<(Slime2DBrain brain, int depthBonus)>();
            bool inAnyAcidCloud = false;
            foreach (var s in AbyssSlimes)
            {
                var b = s.Brain;
                var was = b.State;
                b.Tick(dt, SwimX, SwimY, los, blocked, safe);
                if (b.SpawnedMinis.Count > 0)
                {
                    for (int mIdx = 0; mIdx < b.SpawnedMinis.Count; mIdx++)
                        spawned.Add((b.SpawnedMinis[mIdx], s.DepthLevelBonus));
                    b.SpawnedMinis.Clear();
                }
                s.Go.transform.position = LabToWorld(b.X, b.Y);
                if (s.Rig != null) AnimateAbyssMob(s, was, dt);
                else
                {
                    bool alive = b.State != SlimeAiState.Morto;
                    s.Go.SetActive(alive);
                    if (!alive && s.Label != null) s.Label.text = "";
                    if (b.State == SlimeAiState.Telegrafando || b.State == SlimeAiState.Contraindo) s.Go.transform.localScale = Vector3.one * (1f + 0.15f * Mathf.Sin(Time.time * 30f));
                    else s.Go.transform.localScale = Vector3.one;
                }
                var def = VaelMoraMobCatalog.Get(b.Kind);
                if (b.State != SlimeAiState.Morto)
                {
                    float dx = b.X - SwimX, dy = b.Y - SwimY, d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (d < 1.3f && _swimInvulnT <= 0f)
                    {
                        DamageHero(MobHitOnHero(def, b.State == SlimeAiState.Investida ? 1.8f : 1f, s.DepthLevelBonus), LabToWorld(b.X, b.Y));
                        _swim.ApplyKnockback(-dx / Mathf.Max(d, 0.1f) * 5f, -dy / Mathf.Max(d, 0.1f) * 5f);
                    }
                    if (s.Label != null)
                    {
                        int effLv = EffectiveMobLevel(def, s.DepthLevelBonus);
                        s.Label.text = d < 12f ? $"{LocalizationCatalog.T(def.NamePt, def.NameEn, Lang)} · Nv.{effLv}  {b.Hp}/{b.MaxHp}" : "";
                        if (_cam != null) s.Label.transform.rotation = _cam.transform.rotation;
                    }
                }
                // nuvem ácida (Ácido Comum ao morrer, ~2,5 s): respeita AcidCloudRules (imunidade da Pele de Névoa = 0 dano)
                if (b.AcidCloudRemaining > 0f)
                {
                    if (s.Cloud == null) s.Cloud = VaelMoraVisuals.Prim(PrimitiveType.Sphere, "FX_AcidCloud", World.LabyrinthRoot, new Vector3(b.X, b.Y, 0f), Vector3.one * 4f, VaelMoraVisuals.Transparent("acid_cloud", new Color(0.32f, 0.96f, 0.36f, 0.34f), new Color(0.18f, 0.85f, 0.24f)), false);
                    s.Cloud.SetActive(true);
                    float pulse = 3.8f + 0.35f * Mathf.Sin(Time.time * 5.5f);
                    s.Cloud.transform.localPosition = new Vector3(b.X, b.Y, 0f);
                    s.Cloud.transform.localScale = new Vector3(pulse, pulse, 2.2f);
                    if ((new Vector2(b.X, b.Y) - new Vector2(SwimX, SwimY)).sqrMagnitude < 4f) inAnyAcidCloud = true;
                }
                else if (s.Cloud != null) s.Cloud.SetActive(false);
                // estilhaços (Espinho-Cristal): arcos de ANU bloqueiam
                while (s.ShardGos.Count < b.Shards.Count) s.ShardGos.Add(VaelMoraVisuals.Prim(PrimitiveType.Cube, "FX_CrystalShard", World.LabyrinthRoot, Vector3.zero, new Vector3(0.68f, 0.14f, 0.14f), VaelMoraVisuals.Crystal("shard", new Color(0.55f, 0.92f, 1f), new Color(0.75f, 1.5f, 2f)), false));
                for (int i = 0; i < s.ShardGos.Count; i++)
                {
                    bool on = i < b.Shards.Count;
                    s.ShardGos[i].SetActive(on);
                    if (!on) continue;
                    var sh = b.Shards[i];
                    s.ShardGos[i].transform.localPosition = new Vector3(sh.X, sh.Y, 0f);
                    s.ShardGos[i].transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(sh.Vy, sh.Vx) * Mathf.Rad2Deg);
                    if (ShardBlocked(sh.X, sh.Y)) { sh.Dead = true; continue; }
                    if ((new Vector2(sh.X, sh.Y) - new Vector2(SwimX, SwimY)).sqrMagnitude < 0.6f && _swimInvulnT <= 0f) { sh.Dead = true; DamageHero(MobHitOnHero(def, 1.4f, s.DepthLevelBonus), LabToWorld(sh.X, sh.Y)); }
                }
            }
            if (inAnyAcidCloud)
            {
                float dps = AcidCloudRules.DamagePerSecondFor(Progress.HasAcidImmunity);
                if (dps > 0f && !DebugGodMode && _swimInvulnT <= 0f)
                {
                    _acidDotAccum += Hazard(dps) * dt;
                    _acidDotCd -= dt;
                    if (_acidDotCd <= 0f && _acidDotAccum >= 1f)
                    {
                        float dmg = _acidDotAccum;
                        _acidDotAccum = 0f;
                        _acidDotCd = 0.45f;
                        DamageHero(dmg, LabToWorld(SwimX, SwimY));
                    }
                }
            }
            else
            {
                _acidDotAccum = 0f;
                _acidDotCd = 0f;
            }
            foreach (var m in spawned) AddAbyssSlime(m.brain, m.depthBonus);
        }

        /// <summary>Estados da IA 2D → rig: patrulha anda, telegrafia = preparo do ataque, investida = golpe, contração = dano, morto = morte animada.</summary>
        private void AnimateAbyssMob(AbyssSlime s, SlimeAiState was, float dt)
        {
            var b = s.Brain;
            if (b.State == SlimeAiState.Morto)
            {
                if (was != SlimeAiState.Morto || s.DeathT == 0f)
                {
                    if (s.DeathT == 0f)
                    {
                        s.Rig.PlayDeath();
                        if (Application.isPlaying && s.Go != null)
                        {
                            PlanetDiscover.Presentation.Vfx.EnemyBloodFluidVfxController.EnsureForScene(gameObject.scene)
                                .TriggerDeathFluidExplosionByArchetype(
                                    s.Go.transform.position, 1.3f,
                                    PlanetDiscover.Core.Combat.EnemyBloodArchetype.CrystalAndAlien,
                                    isBoss: false, isElite: false, hitDirection: Vector3.up);
                        }
                    }
                }
                s.DeathT += dt;
                if (s.Label != null) s.Label.text = "";
                s.Go.SetActive(s.DeathT < VaelMoraMobRig.DeathSeconds);
                return;
            }
            s.Go.SetActive(true);
            if (b.State == SlimeAiState.Telegrafando && was != SlimeAiState.Telegrafando)
                s.Rig.PlayAttack(b.Kind == VaelMoraMobKind.SlimeEspinhoCristal ? Slime2DBrain.SpineTelegraph : Slime2DBrain.DashTelegraph);
            if (b.State == SlimeAiState.Contraindo && was != SlimeAiState.Contraindo) s.Rig.PlayHit();
            float speed = Mathf.Sqrt(b.Vx * b.Vx + b.Vy * b.Vy);
            s.Rig.SetMove(b.State == SlimeAiState.Patrulha || b.State == SlimeAiState.Investida ? Mathf.Min(speed, 6f) : 0f);
            // de perfil para a câmera lateral, levemente virado para ela; na telegrafia encara o herói
            if (b.State == SlimeAiState.Telegrafando) s.Facing = Mathf.Sign(SwimX - b.X + 0.001f);
            else if (Mathf.Abs(b.Vx) > 0.1f) s.Facing = Mathf.Sign(b.Vx);
            var want = Quaternion.Euler(0f, s.Facing > 0f ? 90f + 25f : -90f - 25f, 0f);
            s.Visual.localRotation = Quaternion.Slerp(s.Visual.localRotation, want, 1f - Mathf.Exp(-8f * dt));
        }

        private bool ShardBlocked(float x, float y)
        {
            var cols = Physics.OverlapSphere(LabToWorld(x, y), 0.25f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
            foreach (var c in cols)
            {
                if (c == null || !c.transform.IsChildOf(World.LabyrinthRoot)) continue;
                if (c.isTrigger) { if (c.name == "ArchCover_ShardBlocker") return true; continue; }
                if (IsSolidAbyssWallCollider(c)) return true;
            }
            return false;
        }

        private List<Vector2> _anchorCells;

        private bool InAnyAnchorAura(float x, float y)
        {
            if (_anchorCells == null)
            {
                _anchorCells = new List<Vector2>();
                foreach (var m in VaelMoraAbyssLabyrinth.Markers())
                    if (m.Kind == AbyssMarkerKind.AncoraDeLuz) { VaelMoraAbyssLabyrinth.CellCenter(m.Col, m.Row, out float ax, out float ay); _anchorCells.Add(new Vector2(ax, ay)); }
            }
            foreach (var a in _anchorCells) if (LightAnchorRules.InSafeAura(a.x, a.y, x, y)) return true;
            return false;
        }

        private void UpdateAbyssFocus()
        {
            if (_interactables.Count == 0 && World != null) _interactables.AddRange(World.GetComponentsInChildren<VaelMoraInteractable>(true));
            var hp = LabToWorld(SwimX, SwimY);
            VaelMoraInteractable best = null; float bestD = float.MaxValue;
            foreach (var it in _interactables)
            {
                if (it == null || !it.gameObject.activeInHierarchy || World == null || World.LabyrinthRoot == null || !it.transform.IsChildOf(World.LabyrinthRoot)) continue;
                if (it.Kind == VmInteractKind.SlimeCrystal) continue;
                float d = Vector2.Distance(new Vector2(hp.x, hp.y), new Vector2(it.transform.position.x, it.transform.position.y + 1.9f));
                if (d < Mathf.Min(it.Radius, 3.2f) && d < bestD) { best = it; bestD = d; }
            }
            if (best != null && best.Kind == VmInteractKind.AbyssChest && best.Id == VaelMoraAbyssLabyrinth.Chests[2].Id && !AbyssWall.Broken) best = null;
            _abyssFocus = best;
            _abyssPromptIsReturn = false;
            _abyssPromptCrystalIndex = -1;
            string prompt = best != null ? PromptFor(best) : null;
            Vector3 promptPos = best != null ? best.transform.position + Vector3.up * 2.2f : hp + Vector3.up * 2.0f;

            if (string.IsNullOrEmpty(prompt))
            {
                VaelMoraAbyssLabyrinth.EntrancePoint(out float enx, out float eny);
                if ((new Vector2(enx, eny) - new Vector2(SwimX, SwimY)).magnitude < 3.2f)
                {
                    _abyssPromptIsReturn = true;
                    prompt = "[F] " + Ui("vaelmora.ui.surface_return");
                    promptPos = LabToWorld(enx, eny) + Vector3.up * 1.9f;
                }
                else if (_inBossChamber && Slime.Phase == GuardianPhase.MissaoDePaz && World != null)
                {
                    float bestCrysD = float.MaxValue;
                    for (int i = 0; i < World.SlimeChamberCrystals.Count; i++)
                    {
                        if (Slime.IsCrystalStable(i)) continue;
                        var cPos = World.SlimeChamberCrystals[i].position;
                        float d = Vector2.Distance(new Vector2(hp.x, hp.y), new Vector2(cPos.x, cPos.y));
                        if (d < 4.6f && d < bestCrysD) { bestCrysD = d; _abyssPromptCrystalIndex = i; promptPos = cPos + Vector3.up * 2.0f; }
                    }
                    if (_abyssPromptCrystalIndex >= 0)
                        prompt = Ui("vaelmora.ui.slime_crystal_prompt");
                    else
                    {
                        prompt = null;
                        promptPos = hp + Vector3.up * 2.2f;
                    }
                }
            }

            _abyssPromptText = prompt;
            _abyssPromptWorldPos = promptPos;
            _hud?.ShowPrompt(prompt);
        }

        private bool TryTriggerAbyssFocusedInteract()
        {
            if (_abyssFocus != null)
            {
                HandleInteract(_abyssFocus);
                return false;
            }
            if (_abyssPromptIsReturn)
            {
                ReturnToSurface();
                return true;
            }
            if (_abyssPromptCrystalIndex >= 0 && _inBossChamber && Slime.Phase == GuardianPhase.MissaoDePaz)
            {
                StrikeResonantCrystal(_abyssPromptCrystalIndex);
                return false;
            }
            return false;
        }

        private void UseAnchor(VaelMoraInteractable it)
        {
            _heroHp = HeroMaxHp; _potions = Mathf.Max(_potions, 3);
            if (Session?.PlayerSquad != null)
            {
                foreach (var u in Session.PlayerSquad)
                {
                    if (u == null || u.IsPermanentlyDead) continue;
                    u.IsDowned = false;
                    u.DownedRoundsRemaining = 0;
                    u.Statuses?.Clear();
                    u.CurrentHp = u.MaxHp;
                    u.CurrentMp = u.MaxMp;
                }
                if (_heroUnit != null)
                {
                    _lastSyncedSessionHp = _heroUnit.CurrentHp;
                    _lastSyncedSessionMaxHp = _heroUnit.MaxHp;
                }
            }
            var lp = it.transform.position - World.LabyrinthOrigin;
            _ax = lp.x; _ay = lp.y + 1.9f; _anchorSet = true;
            Progress.LastAnchorId = it.Id;
            SaveVaelMoraProgressToSession();
            Session?.RememberCheckpointSnapshot("VaelMora_AbyssAnchor_" + it.Id);
            EmitBubbles(it.transform.position + Vector3.up * 1.4f, new Color(1f, 0.88f, 0.45f, 0.9f), 22);
            _hud?.Toast(Ui("vaelmora.ui.anchor"), 3f);
            _audio?.Play(_audio.Chime, 0.6f);
        }

        // ---------------------------------------------------------------- Glob, o Grande Comedor
        private void OverrideCrystalStable(int i) =>
            VaelMoraVisuals.OverrideMaterials(World.SlimeChamberCrystals[i].gameObject, VaelMoraVisuals.Crystal("reson_stable", new Color(0.1f, 0.4f, 0.5f), new Color(0.3f, 1.6f, 2f)));

        private void TickSlimeGuardian(float dt)
        {
            Slime.Tick(dt);
            if (World.CosmicSlime == null || Slime.IsResolved) return;
            if (Slime.Phase == GuardianPhase.Combate) { TickGlobKing(dt); SyncGlobProjectiles(); return; } // Rei Glob (GUARDIANS_DESIGN §3)
            float pulse = Slime.InStableWindow ? 0.92f : 1.08f;
            World.CosmicSlime.localScale = Vector3.Lerp(World.CosmicSlime.localScale, new Vector3(10f, 8f, 8f) * pulse, 1f - Mathf.Exp(-10f * dt));
            var gm = GlobModel;
            if (gm != null && !gm.IsDead)
            {
                float yaw = 180f + Mathf.Clamp((GL.x - (World.CosmicSlime.localPosition.x)) * 1.4f, -12f, 12f);
                gm.transform.localRotation = Quaternion.Slerp(gm.transform.localRotation, Quaternion.Euler(0f, yaw, 0f), 1f - Mathf.Exp(-4f * dt));
            }
            for (int i = 0; i < World.SlimeChamberCrystals.Count; i++)
            {
                float targetScale = Slime.IsCrystalStable(i) ? 1f : (Slime.InStableWindow ? 1f : 1.15f);
                World.SlimeChamberCrystals[i].localScale = Vector3.Lerp(World.SlimeChamberCrystals[i].localScale, Vector3.one * targetScale, 1f - Mathf.Exp(-10f * dt));
            }
            _hud?.SetProgress(Slime.StableCount / (float)CosmicSlimeEncounter.CrystalCount, Ui("vaelmora.ui.crystals_stable"));
        }

        private void OnSlimeResolved()
        {
            if (!Slime.CommitTo(Progress)) return;
            if (_slimeWaveFx != null) _slimeWaveFx.SetActive(false);
            EndGlobCombat();
            SaveVaelMoraProgressToSession();
            _hud?.SetProgress(-1f, null);
            System.Action finish = () => { _hud?.Banner(Ui("vaelmora.ui.key3"), 3f); _returnT = 4f; _hud?.Toast(Ui("vaelmora.ui.bubble_return"), 4f); RefreshWorldFromProgress(); };
            if (Slime.Outcome == GuardianOutcome.ConvencidoEmPaz)
            {
                if (World.CosmicSlime != null)
                    VaelMoraVisuals.OverrideMaterials(World.CosmicSlime.gameObject, VaelMoraVisuals.Fresnel("slime_calm", new Color(0.3f, 0.9f, 1f), 0.7f));
                System.Action banquetDialogue = () => PlayScene(VaelMoraDialogueCatalog.Cena5Slime, true, finish);
                // Banquete (rota pacífica): vídeo da entrega dos itens ao Glob antes das falas de desfecho. Derrota em combate não usa este vídeo.
                if (Application.isPlaying && BossVideoHook.Exists(BossVideoHook.GlobDelivery))
                    PlayBossVideo(BossVideoHook.GlobDelivery, LocalizationCatalog.T("GLOB, O GRANDE COMEDOR", "GLOB, THE GREAT DEVOURER", Lang), null, banquetDialogue);
                else banquetDialogue();
            }
            else
            {
                if (World.CosmicSlime != null) World.CosmicSlime.gameObject.SetActive(false);
                PlayLines(VaelMoraDialogueCatalog.Cena5GlobDerrotaLines, finish);
            }
        }
    }

    internal static class VmLightExt
    {
        public static void SetEnabled(this Light l, bool on) { if (l != null) l.enabled = on; }
    }
}
