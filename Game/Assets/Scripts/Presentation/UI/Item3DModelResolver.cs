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
        public readonly bool IsProceduralMock;
        public readonly Item3DMockShape MockShape;
        public readonly ItemDefinition ItemDef;

        /// <summary>True para qualquer item com modelo 3D real OU mock 3D procedural.</summary>
        public bool IsValid => Prefab != null || IsProceduralMock;

        /// <summary>True somente quando existe um arquivo 3D definitivo (.fbx/.glb/.prefab) em Resources/.</summary>
        public bool HasRealAsset => Prefab != null && !IsProceduralMock;

        public ResolvedItem3DModel(
            string itemId,
            string resourcePath,
            string assetKey,
            GameObject prefab,
            bool isProceduralMock = false,
            Item3DMockShape mockShape = Item3DMockShape.GenericCrate,
            ItemDefinition itemDef = null)
        {
            ItemId = itemId ?? "";
            ResourcePath = resourcePath ?? "";
            AssetKey = assetKey ?? "";
            Prefab = prefab;
            IsProceduralMock = isProceduralMock;
            MockShape = mockShape;
            ItemDef = itemDef;
        }
    }

    /// <summary>
    /// Resolvedor central com cache para modelos 3D de TODOS os itens do jogo (armas, escudos, armaduras,
    /// joias, poções, alimentos, recursos, sementes, peças da nave, pets, cristais e relíquias).
    ///
    /// Ordem automática de busca em <c>Resources/</c> (basta soltar o <c>.fbx/.glb/.prefab</c> na pasta e ele já
    /// substitui o mock automaticamente, tanto na UI quanto nos drops 3D no chão):
    /// 1) <see cref="ItemDefinition.ResourceModelPath"/> (quando preenchido no catálogo)
    /// 2) <c>Models/Items/&lt;ItemId&gt;</c> (pasta oficial para todos os novos itens 3D)
    /// 3) <c>Models/Equipment/&lt;ItemId&gt;</c>
    /// 4) <c>Models/Weapons/&lt;ItemId&gt;</c>
    /// 5) <c>Models/Consumables/&lt;ItemId&gt;</c>
    /// 6) <c>Models/Pets/&lt;ItemId&gt;</c> / <c>Models/Crystals/&lt;ItemId&gt;</c> / <c>Models/Currency/&lt;ItemId&gt;</c>
    /// 7) Caminhos equivalentes usando <see cref="ItemDefinition.VisualAssetId"/> (quando preenchido)
    /// 8) Fallback universal 3D Mock procedural (<see cref="Item3DMockFactory"/>) para todo item registrado no <see cref="ItemCatalog"/>
    ///    que ainda não possuir arquivo 3D definitivo — garantindo 100% dos itens em 3D!
    /// </summary>
    public static class Item3DModelResolver
    {
        private static readonly Dictionary<string, ResolvedItem3DModel> Cache =
            new Dictionary<string, ResolvedItem3DModel>(StringComparer.OrdinalIgnoreCase);

        public static void ClearCache()
        {
            Cache.Clear();
            Item3DMockFactory.ClearCaches();
        }

        public static bool Has3DModel(string itemId) => TryResolve(itemId, out _);

        public static bool Has3DModel(ItemDefinition def) => TryResolve(def, out _);

        public static bool HasReal3DAsset(string itemId) => TryResolve(itemId, out var r) && r.HasRealAsset;

        public static bool HasReal3DAsset(ItemDefinition def) => TryResolve(def, out var r) && r.HasRealAsset;

        /// <summary>
        /// Política oficial de vitrine 3D na UI (Hover Tooltip, Menu de Contexto, Loja, Forja, Tela Cheia):
        /// SOMENTE Armas (incluindo Escudo e Arma Oculta), Armaduras em geral (Peitoral, Cabeça,
        /// Braço, Antebraço, Luvas, Pernas/Caneleiras e Botas) e Pets possuem visualização 3D na UI.
        ///
        /// Itens comuns, Anéis, Colares, Acessórios/Relíquias, Poções, Comidas, Sementes, Minérios,
        /// Materiais, Mochilas e Peças de Nave usam exclusivamente sua arte 2D nítida na UI
        /// (enquanto drops físicos no mundo continuam com 3D via <see cref="InstantiateItemVisual"/>).
        /// </summary>
        public static bool IsEligibleForUi3DPreview(ItemDefinition def)
        {
            if (def == null) return false;
            if (def.Category != ItemCategory.Equipment) return false;

            switch (def.EquipSlot)
            {
                case EquipmentSlot.Weapon:
                case EquipmentSlot.Shield:
                case EquipmentSlot.HiddenWeapon:
                case EquipmentSlot.Armor:
                case EquipmentSlot.Headpiece:
                case EquipmentSlot.Arm:
                case EquipmentSlot.Forearm:
                case EquipmentSlot.Gloves:
                case EquipmentSlot.LegShinKnee:
                case EquipmentSlot.Feet:
                case EquipmentSlot.Pet:
                    return true;
                default:
                    return false;
            }
        }

        public static bool IsEligibleForUi3DPreview(string itemId)
        {
            if (string.IsNullOrWhiteSpace(itemId)) return false;
            var def = ItemCatalog.Get(itemId);
            if (def != null) return IsEligibleForUi3DPreview(def);

            string id = itemId.Trim().ToLowerInvariant();
            return id.StartsWith("pet_", StringComparison.Ordinal)
                || id.StartsWith("w1m_", StringComparison.Ordinal)
                || id.StartsWith("w2m_", StringComparison.Ordinal)
                || id.StartsWith("w1l_", StringComparison.Ordinal)
                || id.StartsWith("w2l_", StringComparison.Ordinal)
                || id.StartsWith("esc_", StringComparison.Ordinal)
                || id.StartsWith("arm_", StringComparison.Ordinal)
                || id.StartsWith("elm_", StringComparison.Ordinal)
                || id.StartsWith("luv_", StringComparison.Ordinal)
                || id.StartsWith("cal_", StringComparison.Ordinal)
                || id.StartsWith("bot_", StringComparison.Ordinal);
        }

        public static bool HasUi3DPreview(ItemDefinition def) =>
            IsEligibleForUi3DPreview(def) && TryResolve(def, out _);

        public static bool HasUi3DPreview(string itemId) =>
            IsEligibleForUi3DPreview(itemId) && TryResolve(itemId, out _);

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

        /// <summary>
        /// Instancia o modelo 3D pronto (ativo real OU mock 3D procedural) de qualquer item sob <paramref name="parent"/>.
        /// Remove colisores/rigidbodies internos para uso seguro tanto em vitrines de UI quanto em drops 3D no mundo.
        /// </summary>
        public static GameObject InstantiateItemVisual(
            ItemDefinition def,
            string fallbackItemId,
            Transform parent,
            out ResolvedItem3DModel resolved)
        {
            bool ok = def != null
                ? TryResolve(def, out resolved)
                : TryResolve(fallbackItemId, out resolved);

            if (!ok)
            {
                // Mesmo se chamado com ID desconhecido no mundo, garante um mock 3D visível (nunca nulo/invisível!)
                string safeId = !string.IsNullOrWhiteSpace(fallbackItemId) ? fallbackItemId.Trim() : "unknown_item";
                Item3DMockShape fallbackShape = Item3DMockCatalog.ResolveMockShape(def, safeId);
                resolved = new ResolvedItem3DModel(safeId, "", safeId, null, isProceduralMock: true, mockShape: fallbackShape, itemDef: def);
                return Item3DMockFactory.CreateItemMock(def, safeId, parent);
            }

            if (resolved.Prefab != null)
            {
                var inst = UnityEngine.Object.Instantiate(resolved.Prefab, parent);
                inst.name = "Item3D_" + resolved.ItemId;
                inst.transform.localPosition = Vector3.zero;
                inst.transform.localRotation = resolved.Prefab.transform.localRotation;
                inst.transform.localScale = Vector3.one;
                Item3DMockFactory.StripPhysicsComponents(inst);
                return inst;
            }

            return Item3DMockFactory.CreateItemMock(resolved.ItemDef ?? def, resolved.ItemId, parent);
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
            {
                // Se anteriormente foi cacheado sem ItemDefinition (null) e agora o chamador passou um def real, reavalia
                if (resolved.IsValid || def == null)
                    return resolved.IsValid;
            }

            var candidates = BuildCandidatePaths(def, id);
            for (int i = 0; i < candidates.Count; i++)
            {
                string path = candidates[i];
                if (string.IsNullOrEmpty(path)) continue;
                var prefab = Resources.Load<GameObject>(path);
                if (prefab != null)
                {
                    resolved = new ResolvedItem3DModel(
                        id,
                        path,
                        ExtractAssetKey(path),
                        prefab,
                        isProceduralMock: false,
                        mockShape: Item3DMockCatalog.ResolveMockShape(def, id),
                        itemDef: def);
                    Cache[id] = resolved;
                    return true;
                }
            }

            // Todo item válido do catálogo (ou ItemDefinition explícito) recebe automaticamente um Mock 3D procedural!
            if (def != null)
            {
                Item3DMockShape shape = Item3DMockCatalog.ResolveMockShape(def, id);
                resolved = new ResolvedItem3DModel(
                    id,
                    "ProceduralMock/" + shape,
                    id,
                    null,
                    isProceduralMock: true,
                    mockShape: shape,
                    itemDef: def);
                Cache[id] = resolved;
                return true;
            }

            // ID inexistente fora do catálogo e sem arquivo em Resources
            resolved = new ResolvedItem3DModel(id, "", "", null, isProceduralMock: false);
            Cache[id] = resolved;
            return false;
        }

        public static List<string> BuildCandidatePaths(ItemDefinition def, string itemId)
        {
            var list = new List<string>(12);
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
                Add("Models/Pets/" + cleanId);
                Add("Models/Crystals/" + cleanId);
                Add("Models/Currency/" + cleanId);
                Add("Models/Gems/" + cleanId);
                Add("Models/Blueprints/" + cleanId);

                string asciiId = StripDiacritics(cleanId);
                if (!string.Equals(asciiId, cleanId, StringComparison.OrdinalIgnoreCase))
                {
                    Add("Models/Items/" + asciiId);
                    Add("Models/Equipment/" + asciiId);
                    Add("Models/Weapons/" + asciiId);
                    Add("Models/Consumables/" + asciiId);
                    Add("Models/Pets/" + asciiId);
                    Add("Models/Crystals/" + asciiId);
                    Add("Models/Currency/" + asciiId);
                    Add("Models/Gems/" + asciiId);
                    Add("Models/Blueprints/" + asciiId);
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
                    Add("Models/Pets/" + vis);
                    Add("Models/Crystals/" + vis);
                    Add("Models/Currency/" + vis);
                    Add("Models/Gems/" + vis);
                    Add("Models/Blueprints/" + vis);
                }
            }

            // Fallback canônico para modelos 3D REAIS de armas/escudos (nunca exibir mock de caixas cinzas quando há FBX real!)
            if (def != null && (def.EquipSlot == EquipmentSlot.Weapon || def.EquipSlot == EquipmentSlot.Shield || def.EquipSlot == EquipmentSlot.HiddenWeapon))
            {
                string realWeaponFallback = CharacterWeaponAttachmentController.ResolveFallbackModelPathForWeaponKind(def);
                if (!string.IsNullOrEmpty(realWeaponFallback))
                    Add(realWeaponFallback);

                if (def.EquipSlot == EquipmentSlot.Shield || def.WeaponKind == WeaponKind.Shield)
                {
                    Add("Models/Weapons/esc_t2_escudo_safira");
                    Add("Models/Weapons/esc_t1_broquel_titanio");
                    Add("Models/Weapons/eq_t4_escudo_lendario");
                }
                else if (def.EquipSlot == EquipmentSlot.HiddenWeapon || def.WeaponKind == WeaponKind.HiddenBlade)
                {
                    Add("Models/Weapons/w1m_t1_adaga_obsidiana");
                    Add("Models/Weapons/w1m_t2_adaga_ametista");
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
