using System.Collections.Generic;
using System.IO;
using System.Text;
using PlanetDiscover.Core.Dream;
using PlanetDiscover.Presentation.Dream;
using UnityEditor;
using UnityEngine;

namespace PlanetDiscover.Editor
{
    /// <summary>
    /// Import padrão da arte do Mayke em <c>Assets/Resources/DreamAssets/</c> (ver Game/Docs/DREAM_WORLD_ASSETS_NEEDED.md):
    /// modelos com escala 1 = metros, eixos convertidos (Y-up/Z-forward), Read/Write ligado (o mundo faz static batching em
    /// runtime), sem câmeras/luzes/animação, materiais embutidos importados; texturas com mipmaps e limite por pasta.
    /// Menu <c>Planet Discover/Dream/Validar arte do Mundo dos Sonhos</c>: lista slots preenchidos e confere dimensões.
    /// </summary>
    public sealed class DreamAssetsImporter : AssetPostprocessor
    {
        public const string Folder = "Assets/Resources/" + DreamAssetSlots.Root + "/";

        private static bool Ours(string path) => path.Replace('\\', '/').StartsWith(Folder);

        private void OnPreprocessModel()
        {
            if (!Ours(assetPath)) return;
            var mi = (ModelImporter)assetImporter;
            mi.globalScale = 1f; mi.useFileScale = true;
            mi.bakeAxisConversion = true;
            mi.isReadable = true;
            mi.importCameras = false; mi.importLights = false; mi.importVisibility = true;
            mi.importBlendShapes = false;
            bool animated = assetPath.Contains("/VFX/") || Path.GetFileNameWithoutExtension(assetPath).EndsWith("_Anim");
            mi.importAnimation = animated;
            if (!animated) mi.animationType = ModelImporterAnimationType.None;
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            mi.meshCompression = ModelImporterMeshCompression.Off;
            mi.generateSecondaryUV = false;
            mi.addCollider = false; // o mundo gera colisores (ou use um filho "Collider" com MeshCollider)
        }

        private void OnPreprocessTexture()
        {
            if (!Ours(assetPath)) return;
            var ti = (TextureImporter)assetImporter;
            string lower = assetPath.ToLowerInvariant();
            ti.mipmapEnabled = true;
            ti.streamingMipmaps = true;
            bool normal = lower.Contains("_normal") || lower.Contains("_nrm") || lower.EndsWith("_n.png") || lower.EndsWith("_n.tga");
            bool linearData = normal || lower.Contains("_mask") || lower.Contains("_orm") || lower.Contains("_rough") || lower.Contains("_ao");
            if (normal) ti.textureType = TextureImporterType.NormalMap;
            ti.sRGBTexture = !linearData;
            ti.maxTextureSize = lower.Contains("/sky/") ? 4096 : lower.Contains("/vfx/") ? 512 : 2048;
            if (lower.Contains("/sky/") && (lower.Contains("cube") || lower.Contains("pano"))) ti.textureShape = TextureImporterShape.TextureCube;
        }

        [MenuItem("Planet Discover/Dream/Validar arte do Mundo dos Sonhos")]
        public static void ValidateMenu() => Debug.Log(Validate());

        /// <summary>Relatório: por fase, quais slots têm arte e se as dimensões batem com o placeholder (±35%).</summary>
        public static string Validate()
        {
            var sb = new StringBuilder("[DreamAssets] validação\n");
            var kit = Resources.Load<GameObject>(DreamKit.ResourcePath);
            var ph = new Dictionary<string, Bounds>();
            if (kit != null)
                foreach (var mf in kit.GetComponentsInChildren<MeshFilter>(true))
                    if (mf.sharedMesh != null && mf.name.EndsWith("_LOD0")) ph[mf.name.Substring(0, mf.name.Length - 5)] = mf.sharedMesh.bounds;
            foreach (DreamTier tier in System.Enum.GetValues(typeof(DreamTier)))
            {
                int filled = 0;
                foreach (var slot in DreamAssetSlots.ModelSlots)
                {
                    foreach (var path in DreamAssetSlots.Candidates("Models", slot, tier))
                    {
                        var go = Resources.Load<GameObject>(path);
                        if (go == null) continue;
                        filled++;
                        var b = RendererBounds(go);
                        string check = "";
                        if (ph.TryGetValue(slot, out var pb))
                        {
                            var r = new Vector3(b.size.x / Mathf.Max(1e-3f, pb.size.x), b.size.y / Mathf.Max(1e-3f, pb.size.y), b.size.z / Mathf.Max(1e-3f, pb.size.z));
                            bool ok = Mathf.Abs(r.x - 1) < 0.35f && Mathf.Abs(r.y - 1) < 0.35f && Mathf.Abs(r.z - 1) < 0.35f;
                            check = ok ? "ok" : $"ATENÇÃO tamanho {b.size} vs placeholder {pb.size}";
                        }
                        sb.AppendLine($"  {tier,-9} {slot,-16} ← {path} [{check}]");
                        break;
                    }
                }
                foreach (var slot in DreamAssetSlots.PropSlots)
                    foreach (var path in DreamAssetSlots.Candidates("Models", "Prop_" + slot, tier))
                        if (Resources.Load<GameObject>(path) != null) { filled++; sb.AppendLine($"  {tier,-9} Prop_{slot,-11} ← {path}"); break; }
                foreach (var slot in DreamAssetSlots.MaterialSlots)
                    foreach (var path in DreamAssetSlots.Candidates("Materials", slot, tier))
                        if (Resources.Load<Material>(path) != null) { filled++; sb.AppendLine($"  {tier,-9} Mat {slot,-14} ← {path}"); break; }
                foreach (var slot in DreamAssetSlots.VfxSlots)
                    foreach (var path in DreamAssetSlots.Candidates("VFX", slot, tier))
                    {
                        var go = Resources.Load<GameObject>(path);
                        if (go == null) continue;
                        filled++;
                        sb.AppendLine($"  {tier,-9} VFX {slot,-14} ← {path}" + (go.GetComponentInChildren<ParticleSystem>(true) == null ? " [ATENÇÃO: sem ParticleSystem]" : ""));
                        break;
                    }
                var sky = Resources.Load<Material>($"{DreamAssetSlots.Root}/Sky/{DreamAssetSlots.TierFolder(tier)}") ?? Resources.Load<Material>($"{DreamAssetSlots.Root}/Sky/Default");
                if (sky != null) { filled++; sb.AppendLine($"  {tier,-9} Sky ← {sky.name}"); }
                sb.AppendLine($"  {tier}: {filled} slots com arte do Mayke (o resto usa placeholder)");
            }
            return sb.ToString();
        }

        private static Bounds RendererBounds(GameObject go)
        {
            var b = new Bounds(); bool has = false;
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                var mb = mf.sharedMesh.bounds;
                var nb = new Bounds(go.transform.InverseTransformPoint(mf.transform.TransformPoint(mb.center)), Vector3.Scale(mb.size, mf.transform.lossyScale));
                if (!has) { b = nb; has = true; } else b.Encapsulate(nb);
            }
            return b;
        }
    }
}
