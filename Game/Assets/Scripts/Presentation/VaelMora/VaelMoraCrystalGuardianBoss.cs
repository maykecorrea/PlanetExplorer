using PlanetDiscover.Core.VaelMora;
using UnityEngine;

namespace PlanetDiscover.Presentation.VaelMora
{
    /// <summary>
    /// Boss final da Fase 3 — Guardião do Cristal (modelo 3D do Mayke: 3 cabeças, 6 braços, cajado).
    /// Rig genérico Legacy (Animation) com clipes: Intro, Idle, Walk, Attack_Chuva, Attack_Feixe, Attack_Onda,
    /// Attack_Varredura, Cast, Hit, Stagger, Death. Escala: 17 m (VAEL_DESIGN.md, ~10× o herói).
    /// Hook de spawn para a arena: <see cref="Spawn"/> (ou <see cref="AttachTo"/> sobre o placeholder da arena greybox).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class VaelMoraCrystalGuardianBoss : MonoBehaviour
    {
        public const string PrefabResourcePath = "Prefabs/VaelMora/boss_guardiao_cristal";
        public const string ModelResourcePath = "Models/VaelMora/boss_guardiao_cristal";
        public const string TextureFolder = "Textures/VaelMora/Boss/";
        /// <summary>Design final do Mayke (VAEL_DESIGN.md): 16–18 m, ~10× o Portador; jogador mal alcança a canela.</summary>
        public const float TargetHeight = 17f, MinHeight = 16f, MaxHeight = 18f;
        /// <summary>Altura do modelo em repouso no FBX (m, pés em y=0).</summary>
        public const float RestHeightMeters = 1.895f;
        public static float TargetHeightMeters => TargetHeight;
        public static float HeroRatio => TargetHeight / HeroRuntimeSpawnAndLocomotion.DefaultMaleHeightMeters;
        public static float WorldScale => TargetHeightMeters / RestHeightMeters;

        public const string Intro = "Intro", Idle = "Idle", Walk = "Walk", Cast = "Cast", Hit = "Hit", Stagger = "Stagger", Death = "Death";
        public const string AttackChuva = "Attack_Chuva", AttackFeixe = "Attack_Feixe", AttackOnda = "Attack_Onda", AttackVarredura = "Attack_Varredura";
        public const string AttackSentenca = "Attack_Sentenca", AttackEstase = "Attack_Estase", Kneel = "Kneel", Bow = "Bow";
        public static readonly string[] AllClips = { Intro, Idle, Walk, AttackChuva, AttackFeixe, AttackOnda, AttackVarredura, AttackSentenca, AttackEstase, Cast, Hit, Stagger, Kneel, Bow, Death };

        /// <summary>Clipe de cada golpe do Vael (VaelBossFight).</summary>
        public static string ClipFor(VaelSkill s)
        {
            switch (s)
            {
                case VaelSkill.Porrada: return AttackChuva;          // os braços descem na porrada (perto)
                case VaelSkill.Cajado: return AttackFeixe;           // cajado aponta e dispara (longe)
                case VaelSkill.EcoDoPassado: return AttackVarredura; // arco amplo do cajado
                case VaelSkill.SentencaDoFuturo: return AttackSentenca;
                case VaelSkill.PenduloDaMandala: return AttackOnda;  // crava o cajado no centro
                case VaelSkill.MaosDosNichos: return Cast;           // 4 braços em cruz, canaliza
                case VaelSkill.EstaseDasCostelas: return AttackEstase;
                case VaelSkill.Especial: return Cast;
                default: return Idle;
            }
        }

        /// <summary>Segundos do clipe até o golpe acertar, por skill (o clipe é alinhado ao tempo da mecânica).</summary>
        public static float SkillImpactSeconds(VaelSkill s)
        {
            switch (s)
            {
                case VaelSkill.Porrada: return VaelBossFight.PorradaWindup;
                case VaelSkill.Cajado: return VaelBossFight.CajadoWindup;
                case VaelSkill.EcoDoPassado: return VaelBossFight.EcoWindup;
                case VaelSkill.SentencaDoFuturo: return 0.6f; // braços apontam e travam o 1º círculo em TickSentenca
                case VaelSkill.PenduloDaMandala: return VaelBossFight.PendulumPlant;
                case VaelSkill.EstaseDasCostelas: return VaelBossFight.StasisWindup;
                default: return 0f;
            }
        }

        /// <summary>Toca o clipe da skill com velocidade tal que o frame de impacto coincida com a mecânica.</summary>
        public void PlaySkill(VaelSkill s)
        {
            var clip = ClipFor(s);
            float impact = ImpactSeconds(clip), want = SkillImpactSeconds(s);
            float speed = impact > 0f && want > 0f ? Mathf.Clamp(impact / want, 0.6f, 1.8f) : 1f;
            if (s == VaelSkill.MaosDosNichos || s == VaelSkill.Especial) { Play(Cast, 0.25f); _castUntil = Time.time + (s == VaelSkill.Especial ? 9.5f : VaelBossFight.NicheWindup + VaelBossFight.BeamSeconds); return; }
            Play(clip, 0.15f, speed);
        }
        public void PlayKneel() => Play(Kneel, 0.1f);
        public void PlayBow() => Play(Bow, 0.2f);

        /// <summary>Frame (30 fps) em que cada golpe acerta — o clipe é acelerado para o impacto cair no fim do telegraph.</summary>
        public static float ImpactSeconds(string clip)
        {
            switch (clip)
            {
                case AttackChuva: return 39f / 30f;
                case AttackFeixe: return 40f / 30f;
                case AttackOnda: return 38f / 30f;
                case AttackVarredura: return 24f / 30f;
                case AttackSentenca: return 30f / 30f;
                case AttackEstase: return 45f / 30f;
                default: return 0f;
            }
        }

        public static string ClipFor(CrystalGuardianAttack a)
        {
            switch (a)
            {
                case CrystalGuardianAttack.ChuvaDeCristais: return AttackChuva;
                case CrystalGuardianAttack.FeixePrismatico: return AttackFeixe;
                default: return AttackOnda;
            }
        }

        /// <summary>Velocidade do clipe para o impacto coincidir com o fim do telegraph (limitada para não deformar o peso).</summary>
        public static float SpeedForTelegraph(string clip, float telegraphSeconds)
        {
            float impact = ImpactSeconds(clip);
            if (impact <= 0f || telegraphSeconds <= 0.05f) return 1f;
            return Mathf.Clamp(impact / telegraphSeconds, 0.6f, 1.6f);
        }

        public Animation Anim { get; private set; }
        public bool IsDead { get; private set; }
        public string Current { get; private set; }

        /// <summary>Hook da arena: instancia o boss (prefab → FBX) já em escala, pés no chão local, e toca a entrada se pedido.</summary>
        public static VaelMoraCrystalGuardianBoss Spawn(Transform parent, Vector3 localPosition, Quaternion localRotation, bool playIntro = false)
        {
            var prefab = Resources.Load<GameObject>(PrefabResourcePath);
            bool fromPrefab = prefab != null;
            if (!fromPrefab) prefab = Resources.Load<GameObject>(ModelResourcePath);
            if (prefab == null) return null;
            var go = Instantiate(prefab, parent, false);
            go.name = "Boss_GuardiaoDoCristal";
            go.transform.localPosition = localPosition;
            go.transform.localRotation = localRotation;
            float parentScale = parent != null ? parent.lossyScale.y : 1f;
            go.transform.localScale = Vector3.one * (WorldScale / Mathf.Max(1e-4f, parentScale));
            if (!fromPrefab) ApplyMaterial(go);
            var boss = go.GetComponent<VaelMoraCrystalGuardianBoss>(); if (boss == null) boss = go.AddComponent<VaelMoraCrystalGuardianBoss>();
            boss.Init();
            if (playIntro) boss.PlayIntro();
            return boss;
        }

        /// <summary>Substitui o visual do placeholder procedural (PH_GuardiaoDoCristal) mantendo colisor, fragmentos, escudo e luz.</summary>
        public static VaelMoraCrystalGuardianBoss AttachTo(Transform placeholder)
        {
            if (placeholder == null) return null;
            var existing = placeholder.GetComponentInChildren<VaelMoraCrystalGuardianBoss>(true);
            if (existing != null) return existing;
            var boss = Spawn(placeholder, Vector3.zero, Quaternion.identity);
            if (boss == null) return null;
            foreach (var n in new[] { "Core", "Torso", "Head", "ArmL", "ArmR", "BladeL", "BladeR" })
            {
                var t = placeholder.Find(n);
                if (t != null && t.TryGetComponent<Renderer>(out var r)) r.enabled = false;
            }
            var shield = placeholder.Find("Shield");
            if (shield != null) { shield.localPosition = new Vector3(0f, TargetHeightMeters * 0.5f, 0f); shield.localScale = Vector3.one * TargetHeightMeters * 1.3f; }
            var shards = placeholder.Find("Shards");
            if (shards != null) shards.localPosition = new Vector3(0f, TargetHeightMeters * 0.62f, 0f);
            return boss;
        }

        /// <summary>Material PBR URP Lit do boss (albedo, normal assado do high-poly, metálico/suavidade e emissão do coração).</summary>
        public static Material BuildMaterial()
        {
            var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var m = new Material(sh) { name = "boss_guardiao_cristal" };
            var albedo = Resources.Load<Texture2D>(TextureFolder + "boss_guardiao_cristal_albedo");
            var normal = Resources.Load<Texture2D>(TextureFolder + "boss_guardiao_cristal_normal");
            var mask = Resources.Load<Texture2D>(TextureFolder + "boss_guardiao_cristal_metalsmooth");
            var emis = Resources.Load<Texture2D>(TextureFolder + "boss_guardiao_cristal_emission");
            if (albedo != null) { m.SetTexture("_BaseMap", albedo); m.SetTexture("_MainTex", albedo); }
            m.SetColor("_BaseColor", Color.white);
            if (normal != null) { m.SetTexture("_BumpMap", normal); m.SetFloat("_BumpScale", 1f); m.EnableKeyword("_NORMALMAP"); }
            if (mask != null) { m.SetTexture("_MetallicGlossMap", mask); m.SetFloat("_Smoothness", 1f); m.SetFloat("_Metallic", 1f); m.EnableKeyword("_METALLICSPECGLOSSMAP"); }
            else { m.SetFloat("_Smoothness", 0.35f); m.SetFloat("_Metallic", 0f); }
            if (emis != null)
            {
                m.SetTexture("_EmissionMap", emis); m.SetColor("_EmissionColor", new Color(2.2f, 1.1f, 0.35f));
                m.EnableKeyword("_EMISSION"); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            return m;
        }

        public static void ApplyMaterial(GameObject go, Material m = null)
        {
            m = m ?? BuildMaterial();
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = m;
                r.sharedMaterials = mats;
            }
        }

        public void Init()
        {
            if (Anim != null) return;
            Anim = GetComponent<Animation>(); if (Anim == null) Anim = GetComponentInChildren<Animation>(true);
            foreach (var smr in GetComponentsInChildren<SkinnedMeshRenderer>(true)) smr.updateWhenOffscreen = true;
            if (Anim == null) return;
            Anim.playAutomatically = false;
            Anim.cullingType = AnimationCullingType.AlwaysAnimate;
            SetWrap(Idle, WrapMode.Loop); SetWrap(Walk, WrapMode.Loop); SetWrap(Cast, WrapMode.Loop); SetWrap(Death, WrapMode.ClampForever);
            foreach (var c in new[] { Intro, AttackChuva, AttackFeixe, AttackOnda, AttackVarredura, AttackSentenca, AttackEstase, Hit, Stagger, Kneel, Bow }) SetWrap(c, WrapMode.Once);
            Play(Idle, 0f);
        }

        private void SetWrap(string clip, WrapMode w) { var s = Anim[clip]; if (s != null) s.wrapMode = w; }

        public bool HasClip(string clip) => Anim != null && Anim[clip] != null;

        public void Play(string clip, float fade = 0.2f, float speed = 1f)
        {
            if (Anim == null || IsDead || !HasClip(clip)) return;
            var s = Anim[clip]; s.speed = speed; s.time = 0f;
            if (fade <= 0f) Anim.Play(clip); else Anim.CrossFade(clip, fade);
            Current = clip;
        }

        public void PlayIntro() => Play(Intro, 0.1f);
        public void PlayAttack(CrystalGuardianAttack a, float telegraphSeconds) { var c = ClipFor(a); Play(c, 0.15f, SpeedForTelegraph(c, telegraphSeconds)); }
        public void PlayMelee() => Play(AttackVarredura, 0.12f);
        /// <summary>Canalização (escudo refeito / fase 2) por alguns segundos e volta ao Idle.</summary>
        public void PlayCast(float seconds = 2.2f) { Play(Cast, 0.25f); _castUntil = Time.time + seconds; }
        private float _castUntil;
        public void PlayStagger() => Play(Stagger, 0.08f);
        /// <summary>Reação leve: não interrompe golpe, entrada nem stagger (golpes de chefe têm super-armor).</summary>
        public void PlayHit()
        {
            if (Current == Idle || Current == Walk || Current == Cast || Current == null) Play(Hit, 0.06f);
        }
        public void PlayDeath() { if (IsDead) return; Play(Death, 0.15f); IsDead = true; }

        private void Update()
        {
            if (Anim == null || IsDead || Current == null) return;
            if (Current == Cast && Time.time >= _castUntil) { Play(Idle, 0.35f); return; }
            var s = Anim[Current];
            if (s != null && s.wrapMode == WrapMode.Once && (!Anim.IsPlaying(Current) || s.normalizedTime >= 0.98f)) Play(Idle, 0.3f);
        }
    }
}
