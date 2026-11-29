using PlanetDiscover.Core.Monsters;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Material PBR (URP Lit) do Boss Colosso Caranguejo Cósmico.
    /// O BOSS.glb de origem não traz textura nenhuma (só baseColor cinza 0,5) e o import usava o PISO de rocha
    /// (ground_pbr_03_crystal_vein_bedrock, tiling 2×) tingido de violeta — por isso parecia uma pedra escura do cenário.
    /// Agora: carapaça quitinosa (mat_alien_chitin albedo + normal) tingida obsidiana-violeta, brilho de cristal nas
    /// frestas (emissão violeta pelo próprio albedo) e metal/suavidade de carapaça.
    /// </summary>
    public static class KharDunCrabMaterials
    {
        public const string BossAlbedoResource = "Textures/PBR/mat_alien_chitin";
        public const string BossNormalResource = "Textures/PBR/mat_alien_chitin_normal";
        public const string BossMaterialName = "Mat_Boss_CosmicCrab_Carapace";
        public static readonly Color BossBaseColor = new Color(0.62f, 0.50f, 0.78f, 1f);
        public static readonly Color BossEmissionColor = new Color(0.55f, 0.16f, 0.95f) * 0.55f;
        public static readonly Vector2 BossTiling = new Vector2(3f, 3f);
        public const float BossMetallic = 0.35f;
        public const float BossSmoothness = 0.62f;

        private static Material _bossShared;

        public static Material GetOrCreateBossMaterial()
        {
            if (_bossShared != null) return _bossShared;
            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (sh == null) return null;
            var alb = Resources.Load<Texture2D>(BossAlbedoResource);
            var nrm = Resources.Load<Texture2D>(BossNormalResource);

            var m = new Material(sh) { name = BossMaterialName, enableInstancing = true };
            if (alb != null)
            {
                if (m.HasProperty("_BaseMap")) { m.SetTexture("_BaseMap", alb); m.SetTextureScale("_BaseMap", BossTiling); }
                if (m.HasProperty("_MainTex")) { m.SetTexture("_MainTex", alb); m.SetTextureScale("_MainTex", BossTiling); }
            }
            if (nrm != null && m.HasProperty("_BumpMap"))
            {
                m.SetTexture("_BumpMap", nrm);
                m.SetTextureScale("_BumpMap", BossTiling);
                if (m.HasProperty("_BumpScale")) m.SetFloat("_BumpScale", 1.0f);
                m.EnableKeyword("_NORMALMAP");
            }
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", BossBaseColor);
            if (m.HasProperty("_Color")) m.SetColor("_Color", BossBaseColor);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", BossMetallic);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", BossSmoothness);
            if (m.HasProperty("_EmissionColor"))
            {
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                if (alb != null && m.HasProperty("_EmissionMap")) { m.SetTexture("_EmissionMap", alb); m.SetTextureScale("_EmissionMap", BossTiling); }
                m.SetColor("_EmissionColor", BossEmissionColor);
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
