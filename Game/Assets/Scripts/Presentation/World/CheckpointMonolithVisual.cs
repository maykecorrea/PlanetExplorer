using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Monólito de Checkpoint (visual 3D do Socket_Checkpoint_*). Dois estados:
    /// - INATIVO: cristal adormecido (emissão fraca), runas quase apagadas, luz baixa, poucas faíscas, lascas lentas.
    /// - ATIVADO: acende (rampa de ~1,2 s com clarão), pulso de respiração no cristal/runas/luz, círculo do chão gira,
    ///   lascas orbitam mais rápido, partículas sobem.
    /// Tudo via MaterialPropertyBlock (o material compartilhado nunca é alterado).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CheckpointMonolithVisual : MonoBehaviour, IWorldInteractable
    {
        public const string PrefabResourcePath = "Prefabs/World/PD_CheckpointMonolith";
        public const string InstanceName = "PD_CheckpointMonolith";
        /// <summary>Raio (m) sem capim/vegetação GPU em volta da base (KharDunZoneAVegetation respeita).</summary>
        public const float VegetationKeepOutRadius = 1.45f;

        [Header("Partes")]
        public Renderer CrystalRenderer;
        public Renderer[] ShardRenderers;
        public Renderer RuneRenderer;
        public Renderer RuneCircleRenderer;
        public Light GlowLight;
        public ParticleSystem Motes;
        public Transform CrystalPivot;
        public Transform ShardOrbit;

        [Header("Cores")]
        [ColorUsage(false, true)] public Color RuneColor = new Color(0.25f, 0.85f, 1.6f, 1f);
        public Color LightColor = new Color(0.36f, 0.86f, 1.0f, 1f);

        [Header("Estado")]
        [SerializeField] private bool _activated;

        private MaterialPropertyBlock _mpb;
        private PlanetDiscover.Presentation.Vfx.EtherealAssetMistAuraController _etherealMist;
        private float _level;       // 0 = inativo, 1 = ativado (rampa)
        private float _flash;       // clarão da ativação (decai)
        private float _time;
        private float _orbitAngle;
        private float _crystalYaw;

        private static readonly int IdEmission = Shader.PropertyToID("_EmissionStrength");
        private static readonly int IdRim = Shader.PropertyToID("_RimStrength");
        private static readonly int IdPulseAmount = Shader.PropertyToID("_PulseAmount");
        private static readonly int IdAlpha = Shader.PropertyToID("_Alpha");
        private static readonly int IdEmissionPower = Shader.PropertyToID("_EmissionPower");
        private static readonly int IdSpin = Shader.PropertyToID("_SpinSpeed");

        public bool IsActivated => _activated;
        public float Level01 => _level;
        public float VisualSearchRadiusMeters => 0f; // o visual é ele mesmo
        public PlanetDiscover.Presentation.Vfx.EtherealAssetMistAuraController EtherealMist => _etherealMist;

        // valores dos dois estados (públicos para testes / capturas)
        public static float CrystalEmission(float level, float pulse01) => Mathf.Lerp(0.32f, 1.45f + 0.45f * pulse01, level);
        public static float RuneIntensity(float level, float pulse01) => Mathf.Lerp(0.35f, 4.2f + 1.6f * pulse01, level);
        public static float LightIntensity(float level, float pulse01) => Mathf.Lerp(0.9f, 6.0f + 1.5f * pulse01, level);
        public static float CircleAlpha(float level) => Mathf.Lerp(0.16f, 0.95f, level);

        private void Awake()
        {
            _level = _activated ? 1f : 0f;
            EnsureEtherealMist();
            Apply(0f);
        }

        private void OnEnable()
        {
            EnsureEtherealMist();
            Apply(0f);
        }

        private void EnsureEtherealMist()
        {
            if (_etherealMist != null) return;
            _etherealMist = PlanetDiscover.Presentation.Vfx.EtherealAssetMistAuraController.Attach(
                gameObject,
                PlanetDiscover.Core.World.EtherealMistTheme.MonolithSanctuary,
                scaleMultiplier: 1.08f,
                initialIntensity01: Mathf.Lerp(0.45f, 1.00f, _level));
        }

        /// <summary>Liga/desliga. <paramref name="instant"/> = sem rampa (ex.: carregar save com checkpoint já ativado).</summary>
        public void SetActivated(bool on, bool instant)
        {
            bool rising = on && !_activated;
            _activated = on;
            if (instant) { _level = on ? 1f : 0f; _flash = 0f; }
            else if (rising)
            {
                _flash = 1f;
                if (Motes != null) Motes.Emit(48);
            }
            Apply(0f);
        }

        private void Update() => Tick(Time.deltaTime);

        /// <summary>Avança a animação (capturas em batchmode chamam direto).</summary>
        public void StepForCapture(float dt) => Tick(dt);

        private void Tick(float dt)
        {
            float target = _activated ? 1f : 0f;
            _level = Mathf.MoveTowards(_level, target, dt / 1.2f);
            _flash = Mathf.MoveTowards(_flash, 0f, dt / 0.9f);
            _time += dt;
            Apply(dt);
        }

        private void Apply(float dt)
        {
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            float pulse = 0.5f + 0.5f * Mathf.Sin(_time * 2.1f);
            float flashK = _flash * _flash;

            // movimento: cristal flutua e gira devagar; lascas orbitam
            float bobAmp = Mathf.Lerp(0.025f, 0.07f, _level);
            if (CrystalPivot != null)
            {
                _crystalYaw += dt * Mathf.Lerp(6f, 22f, _level);
                CrystalPivot.localPosition = new Vector3(0f, CheckpointMonolithMeshes.CrystalPivotY + Mathf.Sin(_time * 1.3f) * bobAmp + 0.06f * _level, 0f);
                CrystalPivot.localRotation = Quaternion.Euler(0f, _crystalYaw, 0f);
            }
            if (ShardOrbit != null)
            {
                _orbitAngle += dt * Mathf.Lerp(10f, 55f, _level);
                ShardOrbit.localRotation = Quaternion.Euler(0f, _orbitAngle, 0f);
                ShardOrbit.localPosition = new Vector3(0f, CheckpointMonolithMeshes.CrystalPivotY - 0.15f + Mathf.Sin(_time * 0.9f + 1f) * 0.05f, 0f);
            }

            if (CrystalRenderer != null)
            {
                CrystalRenderer.GetPropertyBlock(_mpb);
                _mpb.SetFloat(IdEmission, CrystalEmission(_level, pulse) + flashK * 2.2f);
                _mpb.SetFloat(IdRim, Mathf.Lerp(0.55f, 1.25f, _level) + flashK);
                _mpb.SetFloat(IdPulseAmount, Mathf.Lerp(0.10f, 0.28f, _level));
                CrystalRenderer.SetPropertyBlock(_mpb);
            }
            if (ShardRenderers != null)
                foreach (var r in ShardRenderers)
                {
                    if (r == null) continue;
                    r.GetPropertyBlock(_mpb);
                    _mpb.SetFloat(IdEmission, CrystalEmission(_level, 1f - pulse) * 1.1f + flashK * 2f);
                    _mpb.SetFloat(IdRim, Mathf.Lerp(0.5f, 1.3f, _level));
                    r.SetPropertyBlock(_mpb);
                }
            if (RuneRenderer != null)
            {
                RuneRenderer.GetPropertyBlock(_mpb);
                _mpb.SetFloat(IdEmission, RuneIntensity(_level, pulse) + flashK * 6f);
                RuneRenderer.SetPropertyBlock(_mpb);
            }
            if (RuneCircleRenderer != null)
            {
                RuneCircleRenderer.GetPropertyBlock(_mpb);
                _mpb.SetFloat(IdAlpha, Mathf.Clamp01(CircleAlpha(_level) + flashK * 0.3f));
                _mpb.SetFloat(IdEmissionPower, Mathf.Lerp(1.0f, 2.1f, _level) + flashK * 2.5f);
                _mpb.SetFloat(IdSpin, Mathf.Lerp(0.04f, 0.22f, _level));
                RuneCircleRenderer.SetPropertyBlock(_mpb);
            }
            if (GlowLight != null)
            {
                GlowLight.color = LightColor;
                GlowLight.intensity = LightIntensity(_level, pulse) + flashK * 5f;
                GlowLight.range = Mathf.Lerp(5f, 10f, _level) + flashK * 3f;
            }
            if (Motes != null)
            {
                var em = Motes.emission;
                em.rateOverTime = Mathf.Lerp(1.5f, 12f, _level);
                if (dt > 0f && !Application.isPlaying) Motes.Simulate(dt, true, false, false);
            }
            if (_etherealMist != null)
            {
                _etherealMist.SetIntensity(Mathf.Lerp(0.45f, 1.00f, _level));
                if (dt > 0f && !Application.isPlaying) _etherealMist.StepSimulation(dt);
            }
        }

        /// <summary>Acha o monólito sob um socket (ou nele).</summary>
        public static CheckpointMonolithVisual FindOn(Transform socket) =>
            socket == null ? null : socket.GetComponentInChildren<CheckpointMonolithVisual>(true);
    }
}
