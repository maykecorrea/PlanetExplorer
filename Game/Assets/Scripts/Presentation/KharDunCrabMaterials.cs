using PlanetDiscover.Core.Monsters;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Material PBR AAA (URP Lit) do Boss Colosso Caranguejo Cósmico das Espadas:
    /// Usa o conjunto dedicado 2K PBR assado sobre o UV real do FBX (`boss_colosso_caranguejo_cosmico_albedo`,
    /// `_normal` e `_emissive`): carapaça e pernas em basalto vulcânico obsidiana com AO profundo,
    /// espadas de aço forjado/enferrujado cravadas nas costas + estandarte carmesim, e emissão seletiva
    /// APENAS nos cristais ametista-magenta, pinças cósmicas estreladas e olhos brilhantes!
    /// </summary>
    public static class KharDunCrabMaterials
    {
        public const string BossAlbedoResource = "Textures/KharDun/boss_colosso_caranguejo_cosmico_albedo";
        public const string BossNormalResource = "Textures/KharDun/boss_colosso_caranguejo_cosmico_normal";
        public const string BossEmissiveResource = "Textures/KharDun/boss_colosso_caranguejo_cosmico_emissive";
        public const string FallbackAlbedoResource = "Textures/PBR/mat_alien_chitin";
        public const string FallbackNormalResource = "Textures/PBR/mat_alien_chitin_normal";
        public const string BossMaterialName = "Mat_Boss_CosmicCrab_Carapace";
        public static readonly Color BossBaseColor = Color.white;
        public static readonly Color BossEmissionColor = new Color(1.55f, 1.35f, 1.65f, 1f);
        public static readonly Vector2 BossTiling = Vector2.one;
        public const float BossMetallic = 0.24f;
        public const float BossSmoothness = 0.54f;

        private static Material _bossShared;

        public static Material GetOrCreateBossMaterial()
        {
            if (_bossShared != null) return _bossShared;
            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (sh == null) return null;

            var alb = Resources.Load<Texture2D>(BossAlbedoResource);
            var nrm = Resources.Load<Texture2D>(BossNormalResource);
            var em = Resources.Load<Texture2D>(BossEmissiveResource);
            bool hasDedicatedPbr = alb != null;

            if (!hasDedicatedPbr)
            {
                alb = Resources.Load<Texture2D>(FallbackAlbedoResource);
                nrm = Resources.Load<Texture2D>(FallbackNormalResource);
            }

            Vector2 tiling = hasDedicatedPbr ? BossTiling : new Vector2(2f, 2f);
            Color baseCol = hasDedicatedPbr ? BossBaseColor : new Color(0.24f, 0.22f, 0.28f, 1f);

            var m = new Material(sh) { name = BossMaterialName, enableInstancing = true };
            if (alb != null)
            {
                if (m.HasProperty("_BaseMap")) { m.SetTexture("_BaseMap", alb); m.SetTextureScale("_BaseMap", tiling); }
                if (m.HasProperty("_MainTex")) { m.SetTexture("_MainTex", alb); m.SetTextureScale("_MainTex", tiling); }
            }
            if (nrm != null && m.HasProperty("_BumpMap"))
            {
                m.SetTexture("_BumpMap", nrm);
                m.SetTextureScale("_BumpMap", tiling);
                if (m.HasProperty("_BumpScale")) m.SetFloat("_BumpScale", hasDedicatedPbr ? 1.25f : 1.0f);
                m.EnableKeyword("_NORMALMAP");
            }
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", baseCol);
            if (m.HasProperty("_Color")) m.SetColor("_Color", baseCol);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", BossMetallic);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", BossSmoothness);
            if (m.HasProperty("_EmissionColor"))
            {
                if (em != null)
                {
                    m.EnableKeyword("_EMISSION");
                    m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                    if (m.HasProperty("_EmissionMap")) { m.SetTexture("_EmissionMap", em); m.SetTextureScale("_EmissionMap", BossTiling); }
                    m.SetColor("_EmissionColor", BossEmissionColor);
                }
                else
                {
                    m.DisableKeyword("_EMISSION");
                    m.SetColor("_EmissionColor", Color.black);
                }
            }
            _bossShared = m;
            return m;
        }

        /// <summary>Aplica a carapaça em TODOS os renderers do Boss (substitui o material de piso de rocha, mesmo "texturizado").</summary>
        public static int ApplyBossMaterial(GameObject boss)
        {
            if (boss == null) return 0;
            var mat = GetOrCreateBossMaterial();
            if (mat == null) return 0;
            int n = 0;
            foreach (var r in boss.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null || r is ParticleSystemRenderer || r is LineRenderer) continue;
                if (r.gameObject.name.StartsWith("BossSpecial") || r.gameObject.name.StartsWith("CosmicLight") || r.gameObject.name.StartsWith("BlastArea")) continue;
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = mat;
                r.sharedMaterials = mats.Length > 0 ? mats : new[] { mat };
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                r.receiveShadows = true;
                n++;
            }
            return n;
        }

        /// <summary>O material usa textura de rocha do piso (o bug antigo)?</summary>
        public static bool UsesFloorRockTexture(Material m)
        {
            if (m == null) return false;
            Texture t = m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : (m.HasProperty("_MainTex") ? m.GetTexture("_MainTex") : null);
            return t != null && (t.name.Contains("ground_") || t.name.Contains("bedrock"));
        }

        internal static bool IsBoss(GameObject go) => go != null && KharDunCrabRules.IsBossCrabName(go.name);
    }
}
