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
    /// Ferramentas da arte do Mayke em <c>Assets/Resources/DreamAssets/</c> (ver Game/Docs/DREAM_WORLD_ASSETS_NEEDED.md):
    /// <c>Planet Discover/Dream/Aplicar import padrão…</c> (modelos em metros, Y-up, Read/Write; texturas com mip/limites),
    /// <c>Planet Discover/Dream/Validar arte…</c> (slots preenchidos por fase + conferência de tamanho vs placeholder) e
    /// <c>DumpPlaceholderReport</c> (batch) que gera a tabela de placeholders.
    /// </summary>
    public static class DreamAssetsImporter
    {
        // Não é AssetPostprocessor de propósito: um OnPreprocessTexture/Model novo faz o Unity reimportar TODAS as
        // texturas/modelos do projeto. Aqui as regras são aplicadas só nos arquivos de DreamAssets, sob demanda.
        public const string Folder = "Assets/Resources/" + DreamAssetSlots.Root;

        [MenuItem("Planet Discover/Dream/Aplicar import padrão na arte do Mundo dos Sonhos")]
        public static void ApplyImportSettingsMenu() => Debug.Log(ApplyImportSettings());

        /// <summary>Aplica o import padrão a tudo em Assets/Resources/DreamAssets e reimporta só o que mudou.</summary>
        public static string ApplyImportSettings()
        {
            if (!AssetDatabase.IsValidFolder(Folder)) return "[DreamAssets] pasta " + Folder + " ainda não existe — nada a fazer.";
            int models = 0, textures = 0;
            foreach (var guid in AssetDatabase.FindAssets("", new[] { Folder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var imp = AssetImporter.GetAtPath(path);
                if (imp is ModelImporter mi) { if (ConfigureModel(mi, path)) { mi.SaveAndReimport(); models++; } }
                else if (imp is TextureImporter ti) { if (ConfigureTexture(ti, path)) { ti.SaveAndReimport(); textures++; } }
            }
            return $"[DreamAssets] import padrão aplicado: {models} modelos, {textures} texturas reimportados.";
        }

        /// <summary>Modelos: 1 unidade = 1 m, eixos convertidos (Y-up/Z-forward), Read/Write ligado (o mundo faz static
        /// batching em runtime), sem câmeras/luzes, animação só em VFX ou *_Anim, materiais embutidos importados.</summary>
        public static bool ConfigureModel(ModelImporter mi, string path)
        {
            bool animated = path.Contains("/VFX/") || Path.GetFileNameWithoutExtension(path).EndsWith("_Anim");
            bool changed = false;
            void Set<T>(T cur, T want, System.Action<T> apply) { if (!Equals(cur, want)) { apply(want); changed = true; } }
            Set(mi.globalScale, 1f, v => mi.globalScale = v);
            Set(mi.useFileScale, true, v => mi.useFileScale = v);
            Set(mi.bakeAxisConversion, true, v => mi.bakeAxisConversion = v);
            Set(mi.isReadable, true, v => mi.isReadable = v);
            Set(mi.importCameras, false, v => mi.importCameras = v);
            Set(mi.importLights, false, v => mi.importLights = v);
            Set(mi.importBlendShapes, false, v => mi.importBlendShapes = v);
            Set(mi.importAnimation, animated, v => mi.importAnimation = v);
            if (!animated) Set(mi.animationType, ModelImporterAnimationType.None, v => mi.animationType = v);
            Set(mi.materialImportMode, ModelImporterMaterialImportMode.ImportStandard, v => mi.materialImportMode = v);
            Set(mi.meshCompression, ModelImporterMeshCompression.Off, v => mi.meshCompression = v);
            Set(mi.addCollider, false, v => mi.addCollider = v);
            return changed;
        }

        /// <summary>Texturas: mipmaps + streaming; _normal/_n = normal map; máscaras (_orm/_mask/_rough/_ao) lineares;
        /// limite 2048 (props), 4096 (Sky/), 512 (VFX/).</summary>
        public static bool ConfigureTexture(TextureImporter ti, string path)
        {
            string lower = path.ToLowerInvariant();
            bool normal = lower.Contains("_normal") || lower.Contains("_nrm") || lower.EndsWith("_n.png") || lower.EndsWith("_n.tga");
            bool linearData = normal || lower.Contains("_mask") || lower.Contains("_orm") || lower.Contains("_rough") || lower.Contains("_ao");
            int max = lower.Contains("/sky/") ? 4096 : lower.Contains("/vfx/") ? 512 : 2048;
            bool changed = false;
            void Set<T>(T cur, T want, System.Action<T> apply) { if (!Equals(cur, want)) { apply(want); changed = true; } }
            Set(ti.mipmapEnabled, true, v => ti.mipmapEnabled = v);
            Set(ti.streamingMipmaps, true, v => ti.streamingMipmaps = v);
            if (normal) Set(ti.textureType, TextureImporterType.NormalMap, v => ti.textureType = v);
            Set(ti.sRGBTexture, !linearData, v => ti.sRGBTexture = v);
            Set(ti.maxTextureSize, max, v => ti.maxTextureSize = v);
            if (lower.Contains("/sky/") && (lower.Contains("cube") || lower.Contains("pano"))) Set(ti.textureShape, TextureImporterShape.TextureCube, v => ti.textureShape = v);
            return changed;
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

        /// <summary>Batch: monta o mundo em cada fase e grava, por slot, quantas instâncias, bounds locais do placeholder,
        /// escalas de mundo, triângulos e se está ativo na fase → base do DREAM_WORLD_ASSETS_NEEDED.md.
        /// Saída: $PD_DREAM_CAPS/placeholder_slots.txt (ou Temp/).</summary>
        public static void DumpPlaceholderReport()
        {
            var sb = new StringBuilder();
            DreamBudget.RunSync(DreamKit.Load());
            foreach (DreamTier tier in System.Enum.GetValues(typeof(DreamTier)))
            {
                var root = new GameObject("SlotDump");
                var w = DreamWorldBuilder.Build(root.transform, tier, tier == DreamTier.Pesadelo ? 7 : 3);
                sb.AppendLine($"## {tier}");
                var rows = new SortedDictionary<string, List<Transform>>();
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                {
                    string n = t.name; int us = n.LastIndexOf('_');
                    string b = us > 0 && int.TryParse(n.Substring(us + 1), out _) ? n.Substring(0, us) : n;
                    string key = null;
                    if (System.Array.IndexOf(DreamAssetSlots.PropSlots, b) >= 0 && t.GetComponent<MeshFilter>() != null) key = "Prop_" + b;
                    else if (t.name == "LOD0" && t.parent != null)
                    {
                        var mf = t.GetComponent<MeshFilter>();
                        if (mf != null && mf.sharedMesh != null) { var mn = mf.sharedMesh.name; key = mn.EndsWith("_LOD0") ? mn.Substring(0, mn.Length - 5) : mn; }
                    }
                    if (key == null) continue;
                    if (!rows.TryGetValue(key, out var l)) rows[key] = l = new List<Transform>();
                    l.Add(t);
                }
                foreach (var kv in rows)
                {
                    var t0 = kv.Value[0]; var mf = t0.GetComponent<MeshFilter>(); var m = mf.sharedMesh;
                    Vector3 smin = Vector3.one * 1e9f, smax = Vector3.zero; int active = 0;
                    foreach (var t in kv.Value)
                    {
                        var ls = t.name == "LOD0" ? t.parent.lossyScale : t.lossyScale; ls = new Vector3(Mathf.Abs(ls.x), Mathf.Abs(ls.y), Mathf.Abs(ls.z));
                        smin = Vector3.Min(smin, ls); smax = Vector3.Max(smax, ls);
                        if (t.gameObject.activeInHierarchy) active++;
                    }
                    var pv = m.bounds; 
                    sb.AppendLine($"{kv.Key}\tinst={kv.Value.Count}\tativos={active}\tlocal_min={pv.min:F2}\tlocal_max={pv.max:F2}\tescala_mundo={smin:F2}..{smax:F2}\ttris={m.triangles.Length / 3}\tex={t0.parent?.name}/{t0.name}");
                }
                Object.DestroyImmediate(root); DreamMaterials.ReleaseAll();
            }
            string dir = System.Environment.GetEnvironmentVariable("PD_DREAM_CAPS"); if (string.IsNullOrEmpty(dir)) dir = "Temp";
            File.WriteAllText(Path.Combine(dir, "placeholder_slots.txt"), sb.ToString());
            Debug.Log("[DreamAssets] placeholder_slots.txt gravado em " + dir);
            if (Application.isBatchMode) EditorApplication.Exit(0);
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
