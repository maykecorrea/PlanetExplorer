using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Items;
using UnityEngine;

namespace PlanetDiscover.Presentation.UI
{
    public readonly struct ResolvedItem3DModel
    {
        public readonly string ItemId;
        public readonly string ResourcePath;
        public readonly string AssetKey;
        public readonly GameObject Prefab;

        public bool IsValid => Prefab != null;

        public ResolvedItem3DModel(string itemId, string resourcePath, string assetKey, GameObject prefab)
        {
            ItemId = itemId ?? "";
            ResourcePath = resourcePath ?? "";
            AssetKey = assetKey ?? "";
            Prefab = prefab;
        }
    }

    /// <summary>
    /// Resolvedor central com cache para modelos 3D de TODOS os itens do jogo (armas, escudos, armaduras,
    /// poções, alimentos, recursos, sementes, peças da nave e relíquias).
    ///
    /// Ordem automática de busca em <c>Resources/</c> (basta soltar o <c>.fbx/.glb/.prefab</c> na pasta e ele já abre em 3D):
    /// 1) <see cref="ItemDefinition.ResourceModelPath"/> (quando preenchido no catálogo)
    /// 2) <c>Models/Items/&lt;ItemId&gt;</c> (pasta oficial para todos os novos itens 3D)
    /// 3) <c>Models/Equipment/&lt;ItemId&gt;</c>
    /// 4) <c>Models/Weapons/&lt;ItemId&gt;</c>
    /// 5) <c>Models/Consumables/&lt;ItemId&gt;</c>
    /// 6) Caminhos equivalentes usando <see cref="ItemDefinition.VisualAssetId"/> (quando preenchido)
    ///
    /// Quando o item ainda não tiver modelo 3D, retorna <c>false</c> para manter automaticamente a imagem 2D.
    /// </summary>
    public static class Item3DModelResolver
    {
        private static readonly Dictionary<string, ResolvedItem3DModel> Cache =
            new Dictionary<string, ResolvedItem3DModel>(StringComparer.OrdinalIgnoreCase);

        public static void ClearCache() => Cache.Clear();

        public static bool Has3DModel(string itemId) => TryResolve(itemId, out _);

        public static bool Has3DModel(ItemDefinition def) => TryResolve(def, out _);

        public static bool TryResolve(string itemId, out ResolvedItem3DModel resolved)
        {
            resolved = default;
            if (string.IsNullOrWhiteSpace(itemId)) return false;
            return TryResolve(ItemCatalog.Get(itemId), itemId, out resolved);
        }

        public static bool TryResolve(ItemDefinition def, out ResolvedItem3DModel resolved)
        {
            resolved = default;
            if (def == null) return false;
            return TryResolve(def, def.Id, out resolved);
        }

        private static bool TryResolve(ItemDefinition def, string fallbackId, out ResolvedItem3DModel resolved)
        {
            string id = def != null && !string.IsNullOrWhiteSpace(def.Id) ? def.Id.Trim() : (fallbackId ?? "").Trim();
            if (string.IsNullOrEmpty(id))
            {
                resolved = default;
                return false;
            }

            if (Cache.TryGetValue(id, out resolved))
                return resolved.IsValid;

            var candidates = BuildCandidatePaths(def, id);
            for (int i = 0; i < candidates.Count; i++)
            {
                string path = candidates[i];
                if (string.IsNullOrEmpty(path)) continue;
                var prefab = Resources.Load<GameObject>(path);
                if (prefab != null)
                {
                    resolved = new ResolvedItem3DModel(id, path, ExtractAssetKey(path), prefab);
                    Cache[id] = resolved;
                    return true;
                }
            }

            // Cache negativo evita consultas repetidas a Resources.Load a cada frame de hover
            resolved = new ResolvedItem3DModel(id, "", "", null);
            Cache[id] = resolved;
            return false;
        }

        public static List<string> BuildCandidatePaths(ItemDefinition def, string itemId)
        {
            var list = new List<string>(8);
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            void Add(string raw)
            {
                string p = NormalizeResourcePath(raw);
                if (!string.IsNullOrEmpty(p) && seen.Add(p))
                    list.Add(p);
            }

            if (def != null && !string.IsNullOrWhiteSpace(def.ResourceModelPath))
                Add(def.ResourceModelPath);

            if (!string.IsNullOrWhiteSpace(itemId))
            {
                string cleanId = itemId.Trim();
                Add("Models/Items/" + cleanId);
                Add("Models/Equipment/" + cleanId);
                Add("Models/Weapons/" + cleanId);
                Add("Models/Consumables/" + cleanId);

                string asciiId = StripDiacritics(cleanId);
                if (!string.Equals(asciiId, cleanId, StringComparison.OrdinalIgnoreCase))
                {
                    Add("Models/Items/" + asciiId);
                    Add("Models/Equipment/" + asciiId);
                    Add("Models/Weapons/" + asciiId);
                    Add("Models/Consumables/" + asciiId);
                }
            }

            if (def != null && !string.IsNullOrWhiteSpace(def.VisualAssetId))
            {
                string vis = def.VisualAssetId.Trim();
                if (vis.Contains("/"))
                {
                    Add(vis);
                }
                else
                {
                    Add("Models/Items/" + vis);
                    Add("Models/Equipment/" + vis);
                    Add("Models/Weapons/" + vis);
                    Add("Models/Consumables/" + vis);
                }
            }

            return list;
        }

        public static string StripDiacritics(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            string normalized = text.Normalize(System.Text.NormalizationForm.FormD);
            var sb = new System.Text.StringBuilder(normalized.Length);
            for (int i = 0; i < normalized.Length; i++)
            {
                var cat = System.Globalization.CharUnicodeInfo.GetUnicodeCategory(normalized[i]);
                if (cat != System.Globalization.UnicodeCategory.NonSpacingMark)
                    sb.Append(normalized[i]);
            }
            return sb.ToString().Normalize(System.Text.NormalizationForm.FormC);
        }

        public static string NormalizeResourcePath(string rawPath)
        {
            if (string.IsNullOrWhiteSpace(rawPath)) return "";
            string p = rawPath.Trim().Replace('\\', '/');
            if (p.StartsWith("Resources/", StringComparison.OrdinalIgnoreCase))
                p = p.Substring("Resources/".Length);
            if (p.StartsWith("Assets/Resources/", StringComparison.OrdinalIgnoreCase))
                p = p.Substring("Assets/Resources/".Length);
            string[] exts = { ".fbx", ".glb", ".gltf", ".obj", ".prefab" };
            for (int i = 0; i < exts.Length; i++)
            {
                if (p.EndsWith(exts[i], StringComparison.OrdinalIgnoreCase))
                {
                    p = p.Substring(0, p.Length - exts[i].Length);
                    break;
                }
            }
            return p.Trim('/');
        }

        public static string ExtractAssetKey(string normalizedPath)
        {
            if (string.IsNullOrEmpty(normalizedPath)) return "";
            int slash = normalizedPath.LastIndexOf('/');
            return slash >= 0 ? normalizedPath.Substring(slash + 1) : normalizedPath;
        }
    }
}
