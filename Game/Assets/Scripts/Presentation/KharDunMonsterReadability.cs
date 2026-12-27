using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Leitura dos monstros na caverna (Mayke 06/12: "tá muito escuro os bichos").
    /// Os albedos dos monstros de Khar-Dûn são quase pretos (média linear 0,01–0,06): nenhuma luz de cenário razoável
    /// acende isso sem estourar o chão. Duas correções só de runtime (os .mat/FBX salvos não mudam):
    /// 1) Piso de albedo: cópia do material com _BaseColor × k para a média do albedo chegar a
    ///    <see cref="TargetAlbedoLuminance"/> (k ≤ <see cref="MaxAlbedoLift"/>; multiplicativo, então o detalhe da textura fica).
    ///    Isso também sobe a resposta à luz ambiente (o "mínimo" no escuro) e às pontuais de cristal/fogo.
    /// 2) Contorno (fresnel) sutil e frio por cima (shader PlanetDiscover/Monster/RimShell, aditivo, abaixo do limiar
    ///    do bloom), mais forte em cima: a silhueta lê no chão escuro sem acender a cena.
    /// Arma do monstro e chefes (Caranguejo da Gênese) ficam de fora. Idempotente.
    /// API ESTÁVEL (reaproveitável por fix/crust-colossus e outros chefes): <see cref="Apply"/>(GameObject) — chame depois de
    /// instanciar o monstro; o emissivo forte (olhos/fissuras/coração) é preservado e o piso de albedo pula materiais emissivos.
    /// Não renomear/alterar assinatura de Apply, TargetAlbedoLuminance, MaxAlbedoLift, RimMaterialResource, RimCopyName.
    /// </summary>
    public static class KharDunMonsterReadability
    {
        public const float TargetAlbedoLuminance = 0.085f;
        public const float MaxAlbedoLift = 3.2f;
        public const string RimMaterialResource = "Materials/Monsters/Mat_MonsterRimShell";
        public const string RimCopyName = "PD_MonsterRim";

        private static readonly Dictionary<Material, Material> Lifted = new Dictionary<Material, Material>();
        private static readonly Dictionary<Texture, float> TexLum = new Dictionary<Texture, float>();
        private static Material _rim;
        private static bool _rimLoaded;

        /// <summary>Fator de piso do albedo (puro): 1 se já é claro o bastante; nunca passa de <see cref="MaxAlbedoLift"/>.</summary>
        public static float AlbedoLiftFor(float albedoLuminance)
        {
            if (albedoLuminance <= 1e-4f) return MaxAlbedoLift;
            return Mathf.Clamp(TargetAlbedoLuminance / albedoLuminance, 1f, MaxAlbedoLift);
        }

        public static Material RimMaterial
        {
            get
            {
                if (!_rimLoaded) { _rimLoaded = true; _rim = Resources.Load<Material>(RimMaterialResource); }
                return _rim;
            }
        }

        /// <summary>Aplica piso de albedo + contorno em todos os renderers do corpo do monstro.</summary>
        public static void Apply(GameObject monster)
        {
            if (monster == null) return;
            foreach (var r in monster.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null || r is ParticleSystemRenderer || r is LineRenderer || r is TrailRenderer) continue;
                if (IsWeaponOrFx(r.transform, monster.transform)) continue;
                if (r.name == RimCopyName) continue;
                if (!(r is SkinnedMeshRenderer) && !(r is MeshRenderer)) continue;
                LiftAlbedo(r);
                AddRim(r);
            }
        }

        private static bool IsWeaponOrFx(Transform t, Transform root)
        {
            for (var p = t; p != null && p != root.parent; p = p.parent)
            {
                string n = p.name;
                if (n.StartsWith("MonsterWeapon", System.StringComparison.Ordinal) || n.StartsWith("wpn_", System.StringComparison.Ordinal)
                    || n.StartsWith("EquippedWeapon", System.StringComparison.Ordinal) || n.IndexOf("Telegraph", System.StringComparison.Ordinal) >= 0
                    || n.IndexOf("Ring", System.StringComparison.Ordinal) >= 0 || n.IndexOf("Shadow", System.StringComparison.Ordinal) >= 0)
                    return true;
            }
            return false;
        }

        private static void LiftAlbedo(Renderer r)
        {
            var mats = r.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < mats.Length; i++)
            {
                var m = mats[i];
                if (m == null || m == RimMaterial || !m.HasProperty("_BaseColor")) continue;
                if (Lifted.ContainsValue(m)) continue; // já é cópia nossa
                if (!Lifted.TryGetValue(m, out var lifted))
                {
                    Color bc = m.GetColor("_BaseColor");
                    Texture tex = m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : null;
                    float lum = (tex != null ? TextureLuminance(tex) : 1f) * (0.2126f * bc.r + 0.7152f * bc.g + 0.0722f * bc.b);
                    // emissivo forte (veios de magma) não precisa de piso
                    bool hot = m.IsKeywordEnabled("_EMISSION") && m.HasProperty("_EmissionColor") && m.GetColor("_EmissionColor").maxColorComponent > 0.5f;
                    float k = hot ? 1f : AlbedoLiftFor(lum);
                    if (m.HasProperty("_Metallic") && m.GetFloat("_Metallic") > 0.5f && !m.IsKeywordEnabled("_METALLICSPECGLOSSMAP"))
                        k = Mathf.Min(k, 1.8f);
                    if (k <= 1.01f) lifted = m;
                    else
                    {
                        lifted = new Material(m) { name = m.name + "_PisoLeitura" };
                        lifted.SetColor("_BaseColor", new Color(bc.r * k, bc.g * k, bc.b * k, bc.a));
                        lifted.DisableKeyword("LOD_FADE_CROSSFADE");
                        lifted.DisableKeyword("_ALPHATEST_ON");
                        lifted.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
                        if (lifted.HasProperty("_AlphaClip")) lifted.SetFloat("_AlphaClip", 0f);
                        if (lifted.HasProperty("_AlphaToMask")) lifted.SetFloat("_AlphaToMask", 0f);
                        if (lifted.HasProperty("_Surface")) lifted.SetFloat("_Surface", 0f);
                    }
                    Lifted[m] = lifted;
                }
                if (lifted != m) { mats[i] = lifted; changed = true; }
            }
            if (changed) r.sharedMaterials = mats;
        }

        // ------------------------------------------------------------------ contorno do herói (AAA Fase 1, item 3)
        public const string HeroRimMaterialName = "PD_HeroRim_Runtime";
        private static Material _heroRim;

        /// <summary>
        /// Contorno do herói (sem piso de albedo: o herói já é claro). Mesmo shader do contorno dos monstros, cor própria
        /// (âmbar no entardecer da Zona A). Idempotente; arma e anéis/sombras ficam de fora.
        /// </summary>
        public static void ApplyHeroRim(GameObject hero, Color color, float strength = 0.32f)
        {
            if (hero == null || RimMaterial == null) return;
            if (_heroRim == null)
            {
                _heroRim = new Material(RimMaterial) { name = HeroRimMaterialName };
            }
            if (_heroRim.HasProperty("_RimColor")) _heroRim.SetColor("_RimColor", color);
            if (_heroRim.HasProperty("_RimStrength")) _heroRim.SetFloat("_RimStrength", strength);
            if (_heroRim.HasProperty("_RimPower")) _heroRim.SetFloat("_RimPower", 3.0f);
            foreach (var r in hero.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null || r is ParticleSystemRenderer || r is LineRenderer || r is TrailRenderer) continue;
                if (IsWeaponOrFx(r.transform, hero.transform)) continue;
                if (r.name == RimCopyName) continue;
                if (!(r is SkinnedMeshRenderer) && !(r is MeshRenderer)) continue;
                AddRim(r, _heroRim);
            }
        }

        private static void AddRim(Renderer r) => AddRim(r, RimMaterial);

        private static void AddRim(Renderer r, Material rim)
        {
            if (rim == null) return;
            var mats = r.sharedMaterials;
            foreach (var m in mats) if (m == rim) return;
            Mesh mesh = r is SkinnedMeshRenderer sk ? sk.sharedMesh : r.GetComponent<MeshFilter>()?.sharedMesh;
            if (mesh == null) return;
            // Sempre usa cópia filha separada (Opaque e Transparent em renderers distintos; segue Source.enabled via MonsterRimFollow)
            if (r.transform.Find(RimCopyName) != null) return;
            var go = new GameObject(RimCopyName);
            go.layer = r.gameObject.layer;
            go.transform.SetParent(r.transform, false);
            Renderer copy;
            if (r is SkinnedMeshRenderer src)
            {
                var smr = go.AddComponent<SkinnedMeshRenderer>();
                smr.sharedMesh = src.sharedMesh;
                smr.bones = src.bones;
                smr.rootBone = src.rootBone;
                smr.updateWhenOffscreen = src.updateWhenOffscreen;
                smr.localBounds = src.localBounds;
                copy = smr;
            }
            else
            {
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                copy = go.AddComponent<MeshRenderer>();
            }
            var rims = new Material[Mathf.Max(1, mesh.subMeshCount)];
            for (int i = 0; i < rims.Length; i++) rims[i] = rim;
            copy.sharedMaterials = rims;
            copy.shadowCastingMode = ShadowCastingMode.Off;
            copy.receiveShadows = false;
            copy.lightProbeUsage = LightProbeUsage.Off;
            copy.reflectionProbeUsage = ReflectionProbeUsage.Off;
            copy.enabled = r.enabled && !r.forceRenderingOff;
            go.AddComponent<MonsterRimFollow>().Source = r;
        }

        /// <summary>Luminância linear média da textura (cache). GPU: blit 16×16 + leitura (texturas de import não são legíveis).</summary>
        public static float TextureLuminance(Texture tex)
        {
            if (tex == null) return 1f;
            if (TexLum.TryGetValue(tex, out float v)) return v;
            v = 0.5f;
            RenderTexture rt = null;
            var prev = RenderTexture.active;
            try
            {
                rt = RenderTexture.GetTemporary(16, 16, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
                Graphics.Blit(tex, rt);
                RenderTexture.active = rt;
                var t2 = new Texture2D(16, 16, TextureFormat.RGBA32, false, true);
                t2.ReadPixels(new Rect(0, 0, 16, 16), 0, 0);
                t2.Apply(false);
                var px = t2.GetPixels();
                double s = 0;
                for (int i = 0; i < px.Length; i++) s += 0.2126f * px[i].r + 0.7152f * px[i].g + 0.0722f * px[i].b;
                v = (float)(s / px.Length);
                if (Application.isPlaying) Object.Destroy(t2); else Object.DestroyImmediate(t2);
            }
            catch { v = 0.5f; }
            finally
            {
                RenderTexture.active = prev;
                if (rt != null) RenderTexture.ReleaseTemporary(rt);
            }
            TexLum[tex] = v;
            return v;
        }
    }

    /// <summary>A cópia de contorno acompanha o renderer original (morte/esconder/fade por enabled).</summary>
    [DisallowMultipleComponent]
    public sealed class MonsterRimFollow : MonoBehaviour
    {
        public Renderer Source;
        private Renderer _self;

        private void Awake() { _self = GetComponent<Renderer>(); }

        private void LateUpdate()
        {
            if (_self == null) return;
            if (Source == null) { Destroy(gameObject); return; }
            bool on = Source.enabled && !Source.forceRenderingOff;
            if (_self.enabled != on) _self.enabled = on;
        }
    }
}
