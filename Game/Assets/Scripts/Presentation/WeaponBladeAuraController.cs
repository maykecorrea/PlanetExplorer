using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation
{
    public enum WeaponEnchantGlowTier
    {
        None = 0,         // +0..+1 : Aço puro / Preta (SEM brilho na lâmina!)
        Awakened = 1,     // +2..+4 : Meio Colorida (primeiro despertar ciano/suave)
        Vibrant = 2,      // +5..+7 : Colorida Viva (aura forte em toda a lâmina + faíscas leves)
        Transcendent = 3  // +8..+11: Muito Fodona / Divina (brilho máximo + anel rúnico permanente + partículas cósmicas!)
    }

    public struct WeaponEnchantGlowProfile
    {
        public int EnhanceLevel;
        public WeaponEnchantGlowTier Tier;
        public bool IsGlowVisible;
        public float BaseEmission;
        public float BaseAlpha;
        public float SheathWidthMultiplier;
        public bool HasPermanentHiltRing;
        public bool HasBladeParticles;
        public float ParticleRate;
        public Color TintOverride;
        public float TintBlendWeight;
        public string ShortLabelPt;
    }

    /// <summary>
    /// Controlador Oficial de Aura Viva da Espada / Arma 3D Conectado ao Encantamento (+0 → +11):
    /// - +0 e +1 : Lâmina limpa (SEM aura/brilho — aço puro/escuro).
    /// - +2 → +4 : Meio Colorida — desperta aura luminosa suave abraçando a lâmina.
    /// - +5 → +7 : Colorida Viva — brilho vibrante + aura mais larga + faíscas subindo pela lâmina.
    /// - +8 → +11: Transcendental ("MT Fodona") — brilho máximo incandescente + anel rúnico permanente na guarda + partículas cósmicas!
    /// - Mede automaticamente o Bounds real de cada uma das 23 armas 3D calibradas.
    /// </summary>
    public sealed class WeaponBladeAuraController : MonoBehaviour
    {
        public const int MinGlowEnhanceLevel = 2;

        private GameObject _sheathObj;
        private MeshRenderer _sheathMr;
        private MaterialPropertyBlock _sheathMpb;

        private GameObject _combatRingObj;
        private MeshRenderer _combatRingMr;
        private MaterialPropertyBlock _combatRingMpb;

        private ParticleSystem _bladeParticles;

        private Color _baseAuraColor = new Color(0.32f, 0.86f, 1.00f, 0.88f);
        private Color _weaponAuraColor = new Color(0.32f, 0.86f, 1.00f, 0.88f);
        private int _destinyCount;
        private Color _destinyTint = Color.white;
        private Color _combatAccentColor = new Color(1.00f, 0.72f, 0.22f, 0.94f);
        private Vector3 _baseSheathScale = new Vector3(0.16f, 0.60f, 0.16f);
        private int _enhanceLevel;
        private WeaponEnchantGlowProfile _profile;
        private float _combatFlareTimer;
        private float _combatFlareDuration = 0.45f;
        private float _clock;

        private static Texture2D _softMoteTex;
        private static Shader _moteShader;

        private static readonly int PropNoiseTex = Shader.PropertyToID("_NoiseTex");
        private static readonly int PropMainTex = Shader.PropertyToID("_MainTex");
        private static readonly int PropColor = Shader.PropertyToID("_Color");
        private static readonly int PropRimColor = Shader.PropertyToID("_RimColor");
        private static readonly int PropAccentColor = Shader.PropertyToID("_AccentColor");
        private static readonly int PropEmission = Shader.PropertyToID("_EmissionPower");
        private static readonly int PropAlpha = Shader.PropertyToID("_Alpha");

        public bool IsConfigured => _sheathObj != null;
        public int CurrentEnhanceLevel => _enhanceLevel;
        public WeaponEnchantGlowProfile CurrentGlowProfile => _profile;
        public bool IsAuraCurrentlyVisible => _sheathObj != null && _sheathObj.activeSelf && _profile.IsGlowVisible;
        public bool IsPermanentHiltRingVisible => _combatRingObj != null && _combatRingObj.activeSelf && _profile.HasPermanentHiltRing;
        public bool IsCombatFlareActive => _combatFlareTimer > 0f;
        public Color ActiveAuraColor => _baseAuraColor;
        /// <summary>Quantos Cristais do Destino ressoam nesta lâmina (0..7).</summary>
        public int DestinyResonanceCount => _destinyCount;

        /// <summary>
        /// Cristais do Destino engastados na Espada do Destino: tingem a aura com a cor média dos cristais ativos e
        /// acendem o brilho mesmo sem encantamento (1 cristal ≈ +2 … 7 cristais ≈ +8 Transcendental).
        /// </summary>
        public void ApplyDestinyResonance(Color tint, int activeCount)
        {
            _destinyCount = Mathf.Clamp(activeCount, 0, 7);
            _destinyTint = tint;
            _baseAuraColor = ResolveDestinyAuraColor(_weaponAuraColor, _destinyTint, _destinyCount);
            SetEnhanceLevel(_enhanceLevel);
        }

        public static Color ResolveDestinyAuraColor(Color weaponColor, Color crystalTint, int activeCount)
        {
            if (activeCount <= 0) return weaponColor;
            float w = Mathf.Clamp01(0.35f + 0.08f * activeCount);
            var c = Color.Lerp(weaponColor, new Color(crystalTint.r, crystalTint.g, crystalTint.b, weaponColor.a), w);
            c.a = Mathf.Max(weaponColor.a, 0.88f);
            return c;
        }

        public static int ResolveGlowLevel(int enhanceLevel, int destinyCount)
            => Mathf.Clamp(Mathf.Max(enhanceLevel, destinyCount > 0 ? 1 + Mathf.Clamp(destinyCount, 0, 7) : 0), 0, 17);

        /// <summary>
        /// Tabela oficial progressiva de brilho da lâmina por nível de encantamento/maestria (+0 → +17).
        /// Começa a brilhar estritamente a partir do +2!
        /// </summary>
        public static WeaponEnchantGlowProfile EvaluateEnchantGlowProfile(int enhanceLevel)
        {
            int lv = Mathf.Clamp(enhanceLevel, 0, 17);
            if (lv < MinGlowEnhanceLevel)
            {
                return new WeaponEnchantGlowProfile
                {
                    EnhanceLevel = lv,
                    Tier = WeaponEnchantGlowTier.None,
                    IsGlowVisible = false,
                    BaseEmission = 0f,
                    BaseAlpha = 0f,
                    SheathWidthMultiplier = 1.0f,
                    HasPermanentHiltRing = false,
                    HasBladeParticles = false,
                    ParticleRate = 0f,
                    TintOverride = Color.clear,
                    TintBlendWeight = 0f,
                    ShortLabelPt = "Aço Puro (Sem Brilho)"
                };
            }

            if (lv <= 4)
            {
                // +2..+4: Meio Colorida (Despertar sutil ciano/gélido)
                float t = (lv - 2) / 2f; // 0..1
                return new WeaponEnchantGlowProfile
                {
                    EnhanceLevel = lv,
                    Tier = WeaponEnchantGlowTier.Awakened,
                    IsGlowVisible = true,
                    BaseEmission = Mathf.Lerp(0.95f, 1.55f, t),
                    BaseAlpha = Mathf.Lerp(0.36f, 0.58f, t),
                    SheathWidthMultiplier = Mathf.Lerp(1.02f, 1.14f, t),
                    HasPermanentHiltRing = false,
                    HasBladeParticles = false,
                    ParticleRate = 0f,
                    TintOverride = new Color(0.36f, 0.86f, 1.00f, 1f),
                    TintBlendWeight = 0.28f,
                    ShortLabelPt = $"Meio Colorida (+{lv} · Despertar)"
                };
            }

            if (lv <= 7)
            {
                // +5..+7: Colorida Viva (Aura vibrante + faíscas leves)
                float t = (lv - 5) / 2f;
                return new WeaponEnchantGlowProfile
                {
                    EnhanceLevel = lv,
                    Tier = WeaponEnchantGlowTier.Vibrant,
                    IsGlowVisible = true,
                    BaseEmission = Mathf.Lerp(1.95f, 2.75f, t),
                    BaseAlpha = Mathf.Lerp(0.68f, 0.84f, t),
                    SheathWidthMultiplier = Mathf.Lerp(1.22f, 1.38f, t),
                    HasPermanentHiltRing = false,
                    HasBladeParticles = true,
                    ParticleRate = Mathf.Lerp(8f, 16f, t),
                    TintOverride = new Color(0.54f, 0.62f, 1.00f, 1f),
                    TintBlendWeight = 0.35f,
                    ShortLabelPt = $"Colorida Viva (+{lv} · Ressonância)"
                };
            }

            // +8..+17: Transcendental & Suprema Cósmica (brilho máximo + anel rúnico permanente + partículas cósmicas!)
            float hi = Mathf.Clamp01((lv - 8) / 3f); // 0 (+8) .. 1 (+11)
            float supra = lv > 11 ? Mathf.Clamp01((lv - 11) / 6f) : 0f; // 0 (+11) .. 1 (+17)
            return new WeaponEnchantGlowProfile
            {
                EnhanceLevel = lv,
                Tier = WeaponEnchantGlowTier.Transcendent,
                IsGlowVisible = true,
                BaseEmission = Mathf.Lerp(3.20f, 4.65f, hi) + supra * 1.15f,
                BaseAlpha = Mathf.Lerp(0.88f, 1.00f, hi),
                SheathWidthMultiplier = Mathf.Lerp(1.48f, 1.78f, hi) + supra * 0.20f,
                HasPermanentHiltRing = true,
                HasBladeParticles = true,
                ParticleRate = Mathf.Lerp(22f, 42f, hi) + supra * 18f,
                TintOverride = lv >= 14
                    ? new Color(1.00f, 0.94f, 0.64f, 1f)
                    : (lv >= 10 ? new Color(1.00f, 0.84f, 0.34f, 1f) : new Color(0.96f, 0.42f, 0.92f, 1f)),
                TintBlendWeight = lv >= 14 ? 0.62f : (lv >= 10 ? 0.52f : 0.40f),
                ShortLabelPt = lv >= 14
                    ? $"Suprema Cósmica (+{lv} ✦)"
                    : (lv >= 10 ? $"Divina Transcendental (+{lv} ★)" : $"Lendária Incandescente (+{lv})")
            };
        }

        public void ConfigureForWeapon(Transform weaponRoot, string weaponResourcePath, int initialEnhanceLevel = 0)
        {
            if (weaponRoot == null) return;
            _baseAuraColor = ResolveWeaponAuraColor(weaponResourcePath);
            _weaponAuraColor = _baseAuraColor;
            _destinyCount = 0;
            _combatAccentColor = ResolveWeaponCombatRingColor(weaponResourcePath);

            Vector3 bladeBase = new Vector3(0f, 0.16f, 0f);
            Vector3 bladeTip = new Vector3(0f, 1.08f, 0f);
            float bladeWidth = 0.14f;

            var filters = weaponRoot.GetComponentsInChildren<MeshFilter>(true);
            float minY = float.MaxValue, maxY = float.MinValue;
            float minX = float.MaxValue, maxX = float.MinValue;
            float minZ = float.MaxValue, maxZ = float.MinValue;
            bool found = false;
            Matrix4x4 invRoot = weaponRoot.worldToLocalMatrix;

            for (int i = 0; i < filters.Length; i++)
            {
                var mf = filters[i];
                if (mf == null || mf.sharedMesh == null) continue;
                var b = mf.sharedMesh.bounds;
                Matrix4x4 toRoot = invRoot * mf.transform.localToWorldMatrix;
                for (int sx = -1; sx <= 1; sx += 2)
                for (int sy = -1; sy <= 1; sy += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    Vector3 p = toRoot.MultiplyPoint3x4(new Vector3(b.center.x + sx * b.extents.x, b.center.y + sy * b.extents.y, b.center.z + sz * b.extents.z));
                    if (p.y < minY) minY = p.y; if (p.y > maxY) maxY = p.y;
                    if (p.x < minX) minX = p.x; if (p.x > maxX) maxX = p.x;
                    if (p.z < minZ) minZ = p.z; if (p.z > maxZ) maxZ = p.z;
                    found = true;
                }
            }

            if (found && (maxY - minY) > 0.12f)
            {
                float cx = (minX + maxX) * 0.5f;
                float cz = (minZ + maxZ) * 0.5f;
                bladeBase = new Vector3(cx, Mathf.Lerp(minY, maxY, 0.20f), cz);
                bladeTip = new Vector3(cx, maxY + 0.04f, cz);
                bladeWidth = Mathf.Clamp(Mathf.Max(maxX - minX, maxZ - minZ) * 0.65f, 0.08f, 0.28f);
            }

            float bladeLen = Mathf.Max(0.28f, Vector3.Distance(bladeBase, bladeTip));
            Vector3 bladeMid = (bladeBase + bladeTip) * 0.5f;

            // 1. Bainha Cristalina Viva envolvendo toda a lâmina (ativa a partir de +2!)
            if (_sheathObj != null) SafeDestroy(_sheathObj);
            _sheathObj = new GameObject("WeaponBladeAuraSheath");
            _sheathObj.transform.SetParent(weaponRoot, false);
            _sheathObj.transform.localPosition = bladeBase;
            _sheathObj.transform.localRotation = Quaternion.identity;
            _baseSheathScale = new Vector3(bladeWidth * 1.12f, bladeLen * 0.58f, bladeWidth * 1.12f);

            var smf = _sheathObj.AddComponent<MeshFilter>();
            smf.sharedMesh = VfxObjectPoolAndLibrary.GetMesh(VfxMeshKind.ShardSpike);
            if (smf.sharedMesh == null)
            {
                var tmp = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                smf.sharedMesh = tmp.GetComponent<MeshFilter>().sharedMesh;
                SafeDestroy(tmp);
                _sheathObj.transform.localPosition = bladeMid;
                _baseSheathScale = new Vector3(bladeWidth, bladeLen * 0.50f, bladeWidth);
            }
            else VfxMeshBasis.ApplyCorrection(_sheathObj.transform, VfxMeshKind.ShardSpike);
            _sheathObj.transform.localScale = _baseSheathScale;

            _sheathMr = _sheathObj.AddComponent<MeshRenderer>();
            _sheathMr.sharedMaterial = VfxObjectPoolAndLibrary.GetTemplateMaterial(VfxShaderKind.EnergyFresnel);
            _sheathMr.shadowCastingMode = ShadowCastingMode.Off;
            _sheathMr.receiveShadows = false;
            _sheathMpb = new MaterialPropertyBlock();

            // 2. Anel Rúnico Giratório na Empunhadura (permanente a partir de +8; inflama em combate a partir de +2!)
            if (_combatRingObj != null) SafeDestroy(_combatRingObj);
            _combatRingObj = new GameObject("WeaponCombatHiltAuraRing");
            _combatRingObj.transform.SetParent(weaponRoot, false);
            _combatRingObj.transform.localPosition = bladeBase + new Vector3(0f, bladeLen * 0.14f, 0f);
            _combatRingObj.transform.localRotation = Quaternion.identity;
            VfxMeshBasis.ApplyCorrection(_combatRingObj.transform, VfxMeshKind.GroundDisc);
            _combatRingObj.transform.localScale = Vector3.one * Mathf.Clamp(bladeLen * 0.48f, 0.30f, 0.72f);

            var rmf = _combatRingObj.AddComponent<MeshFilter>();
            rmf.sharedMesh = VfxObjectPoolAndLibrary.GetMesh(VfxMeshKind.GroundDisc);
            _combatRingMr = _combatRingObj.AddComponent<MeshRenderer>();
            _combatRingMr.sharedMaterial = VfxObjectPoolAndLibrary.GetTemplateMaterial(VfxShaderKind.GroundRuneDecal);
            _combatRingMr.shadowCastingMode = ShadowCastingMode.Off;
            _combatRingMr.receiveShadows = false;
            _combatRingMpb = new MaterialPropertyBlock();

            // 3. Partículas Cósmicas ao longo da lâmina (ativam a partir de +5 e ficam intensas em +8..+11!)
            if (_bladeParticles != null) SafeDestroy(_bladeParticles.gameObject);
            var pGo = new GameObject("WeaponEnchantBladeMotes");
            pGo.transform.SetParent(weaponRoot, false);
            pGo.transform.localPosition = bladeMid;
            pGo.transform.localRotation = Quaternion.identity;
            _bladeParticles = pGo.AddComponent<ParticleSystem>();
            var main = _bladeParticles.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.75f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.85f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.11f);
            main.maxParticles = 48;
            var shape = _bladeParticles.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(bladeWidth * 1.3f, bladeLen * 0.82f, bladeWidth * 1.3f);
            var colLife = _bladeParticles.colorOverLifetime;
            colLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.9f, 0.2f), new GradientAlphaKey(0f, 1f) });
            colLife.color = new ParticleSystem.MinMaxGradient(grad);
            var psr = pGo.GetComponent<ParticleSystemRenderer>();
            psr.shadowCastingMode = ShadowCastingMode.Off;
            psr.receiveShadows = false;
            psr.sharedMaterial = VfxObjectPoolAndLibrary.GetMicroParticleMaterial(0)
                ?? SkillWorldVfx.MaterialFor(GetSoftMoteTexture(), additive: true);

            SetEnhanceLevel(initialEnhanceLevel);
        }

        /// <summary>
        /// Atualiza o brilho da espada ao vivo conforme o nível de encantamento (+0..+11).
        /// +0 e +1 ficam SEM brilho; a partir do +2 a aura acende e cresce até +11!
        /// </summary>
        public void SetEnhanceLevel(int enhanceLevel)
        {
            _enhanceLevel = Mathf.Clamp(enhanceLevel, 0, 11);
            _profile = EvaluateEnchantGlowProfile(ResolveGlowLevel(_enhanceLevel, _destinyCount));

            if (_sheathObj != null)
            {
                _sheathObj.SetActive(_profile.IsGlowVisible);
                _sheathObj.transform.localScale = new Vector3(
                    _baseSheathScale.x * _profile.SheathWidthMultiplier,
                    _baseSheathScale.y,
                    _baseSheathScale.z * _profile.SheathWidthMultiplier);
            }

            if (_combatRingObj != null)
                _combatRingObj.SetActive(_profile.HasPermanentHiltRing || (_profile.IsGlowVisible && _combatFlareTimer > 0f));

            if (_bladeParticles != null)
            {
                var em = _bladeParticles.emission;
                em.rateOverTime = _profile.ParticleRate;
                var main = _bladeParticles.main;
                Color effCol = ResolveEffectiveEnchantColor();
                main.startColor = new ParticleSystem.MinMaxGradient(effCol, Color.white);
                if (_profile.HasBladeParticles)
                {
                    if (!_bladeParticles.isPlaying) _bladeParticles.Play();
                }
                else
                {
                    _bladeParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                }
            }

            ApplyAuraMaterialState(flareFactor: _combatFlareTimer > 0f ? 1f : 0f);
        }

        /// <summary>
        /// Inflama a aura da espada durante ataques/skills — respeitando a regra de começar a brilhar a partir do +2!
        /// </summary>
        public void TriggerCombatAuraFlare(float durationSeconds = 0.52f, Color? overrideColor = null)
        {
            if (!_profile.IsGlowVisible) return; // +0 e +1 permanecem sem aura luminosa!
            _combatFlareDuration = Mathf.Max(0.18f, durationSeconds);
            _combatFlareTimer = _combatFlareDuration;
            if (overrideColor.HasValue)
                _combatAccentColor = overrideColor.Value;
            if (_combatRingObj != null) _combatRingObj.SetActive(true);
            ApplyAuraMaterialState(flareFactor: 1f);
        }

        public static Color ResolveWeaponAuraColor(string resourcePath)
        {
            if (string.IsNullOrEmpty(resourcePath)) return new Color(0.32f, 0.86f, 1.00f, 0.86f);
            string low = resourcePath.ToLowerInvariant();
            if (low.Contains("void") || low.Contains("abissal") || low.Contains("inquisidor") ||
                low.Contains("katana_prisma") || low.Contains("grimorio_singular") || low.Contains("arco_nebula"))
                return new Color(0.76f, 0.28f, 1.00f, 0.90f);
            if (low.Contains("paladina") || low.Contains("solar") || low.Contains("grao_arquiteto") || low.Contains("pistola_pulso"))
                return new Color(1.00f, 0.78f, 0.28f, 0.88f);
            if (low.Contains("mercenario") || low.Contains("corsario") || low.Contains("lanca") || low.Contains("machado_orbital"))
                return new Color(1.00f, 0.38f, 0.18f, 0.88f);
            if (low.Contains("hibrida") || low.Contains("ampulheta") || low.Contains("lamina_titanio") ||
                low.Contains("arco_composto") || low.Contains("cajado_eter") || low.Contains("machado_plasma"))
                return new Color(0.22f, 0.95f, 0.76f, 0.88f);
            if (low.Contains("sabre_foton") || low.Contains("orbe_safira"))
                return new Color(0.24f, 0.62f, 1.00f, 0.90f);
            if (low.Contains("pistolas_quanticas") || low.Contains("rifle_pulso"))
                return new Color(0.26f, 0.94f, 1.00f, 0.90f);
            return new Color(0.30f, 0.86f, 1.00f, 0.88f);
        }

        private static Color ResolveWeaponCombatRingColor(string resourcePath)
        {
            if (!string.IsNullOrEmpty(resourcePath) && resourcePath.ToLowerInvariant().Contains("void"))
                return new Color(0.95f, 0.18f, 0.36f, 0.95f);
            return new Color(1.00f, 0.72f, 0.20f, 0.95f);
        }

        private Color ResolveEffectiveEnchantColor()
        {
            if (_profile.TintBlendWeight <= 0.001f) return _baseAuraColor;
            return Color.Lerp(_baseAuraColor, _profile.TintOverride, _profile.TintBlendWeight);
        }

        private void Update()
        {
            if (_sheathMr == null || !_profile.IsGlowVisible) return;
            float dt = Time.deltaTime;
            _clock += dt;

            float flare = 0f;
            if (_combatFlareTimer > 0f)
            {
                _combatFlareTimer = Mathf.Max(0f, _combatFlareTimer - dt);
                flare = Mathf.Clamp01(_combatFlareTimer / Mathf.Max(0.1f, _combatFlareDuration));
                if (_combatRingObj != null && _combatFlareTimer <= 0f && !_profile.HasPermanentHiltRing)
                    _combatRingObj.SetActive(false);
            }

            if (_combatRingObj != null && _combatRingObj.activeSelf)
            {
                float spinSpeed = _profile.HasPermanentHiltRing ? (115f + flare * 200f) : 260f;
                _combatRingObj.transform.Rotate(0f, spinSpeed * dt, 0f, Space.Self);
            }

            ApplyAuraMaterialState(flare);
        }

        private void ApplyAuraMaterialState(float flareFactor)
        {
            if (_sheathMr == null || _sheathMpb == null || !_profile.IsGlowVisible) return;
            var caustics = VfxObjectPoolAndLibrary.GetTexture(VfxTextureKind.CausticsFine)
                        ?? VfxObjectPoolAndLibrary.GetTexture(VfxTextureKind.VoronoiEnergy);
            float breath = 0.88f + 0.14f * Mathf.Sin(_clock * (3.6f + _enhanceLevel * 0.25f));
            Color enchantCol = ResolveEffectiveEnchantColor();
            Color col = Color.Lerp(enchantCol, _combatAccentColor, flareFactor * 0.32f);
            Color rim = new Color(col.r * 2.2f + 0.7f, col.g * 2.2f + 0.7f, col.b * 2.4f + 0.8f, 1f);

            float emission = (_profile.BaseEmission + flareFactor * (1.25f + _enhanceLevel * 0.14f)) * breath;
            emission = EnchantedLookRules.MagicEmissionPower(col, emission); // aura encantada floresce acima do limiar 1,10
            float alpha = Mathf.Clamp01(_profile.BaseAlpha + flareFactor * 0.22f);

            _sheathMpb.Clear();
            if (caustics != null) _sheathMpb.SetTexture(PropNoiseTex, caustics);
            _sheathMpb.SetColor(PropColor, col);
            _sheathMpb.SetColor(PropRimColor, rim);
            _sheathMpb.SetFloat(PropEmission, emission);
            _sheathMpb.SetFloat(PropAlpha, alpha);
            _sheathMr.SetPropertyBlock(_sheathMpb);

            if (_combatRingMr != null && _combatRingObj != null && _combatRingObj.activeSelf)
            {
                var ringTex = Resources.Load<Texture2D>("Textures/VFX/vfx_vortex_swirl")
                           ?? VfxObjectPoolAndLibrary.GetTexture(VfxTextureKind.AnuCircle);
                float ringFactor = _profile.HasPermanentHiltRing ? Mathf.Max(0.72f, flareFactor) : flareFactor;
                _combatRingMpb.Clear();
                if (ringTex != null) _combatRingMpb.SetTexture(PropMainTex, ringTex);
                if (caustics != null) _combatRingMpb.SetTexture(PropNoiseTex, caustics);
                _combatRingMpb.SetColor(PropColor, _profile.HasPermanentHiltRing ? enchantCol : _combatAccentColor);
                _combatRingMpb.SetColor(PropAccentColor, new Color(2.8f, 2.4f, 1.4f, 1f));
                _combatRingMpb.SetFloat(PropEmission, (2.2f + _enhanceLevel * 0.18f) * ringFactor);
                _combatRingMpb.SetFloat(PropAlpha, Mathf.Clamp01(ringFactor * 0.92f));
                _combatRingMr.SetPropertyBlock(_combatRingMpb);
            }
        }

        private static Shader GetMoteShader()
        {
            if (_moteShader == null)
                _moteShader = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Universal Render Pipeline/Unlit");
            return _moteShader;
        }

        private static Texture2D GetSoftMoteTexture()
        {
            if (_softMoteTex != null) return _softMoteTex;
            const int sz = 64;
            _softMoteTex = new Texture2D(sz, sz, TextureFormat.RGBA32, false)
            {
                name = "WeaponBladeSoftMotePremult",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var px = new Color[sz * sz];
            for (int y = 0; y < sz; y++)
            {
                float ny = ((y + 0.5f) / sz) * 2f - 1f;
                for (int x = 0; x < sz; x++)
                {
                    float nx = ((x + 0.5f) / sz) * 2f - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    float a = r >= 0.96f ? 0f : Mathf.Clamp01(1f - r);
                    float v = a * a;
                    px[y * sz + x] = new Color(v, v, v, v);
                }
            }
            _softMoteTex.SetPixels(px);
            _softMoteTex.Apply(false, false);
            return _softMoteTex;
        }

        private void OnDestroy()
        {
            if (_sheathObj != null) SafeDestroy(_sheathObj);
            if (_combatRingObj != null) SafeDestroy(_combatRingObj);
            if (_bladeParticles != null) SafeDestroy(_bladeParticles.gameObject);
        }

        private static void SafeDestroy(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }
    }
}
