using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PlanetDiscover.Core.Items;
using UnityEditor;
using UnityEngine;

namespace PlanetDiscover.Editor
{
    /// <summary>
    /// Exporta o catálogo de engaste (36 gemas + itens com encaixes) para Server/catalog/gem_socket_catalog.json,
    /// usado pela VPS (Server/gem_sockets.mjs) para validar o manifesto de gemas do save.
    /// Batch: -executeMethod PlanetDiscover.Editor.GemSocketCatalogExporter.ExportBatch
    /// O teste EditMode GemSocketRulesTests.ServerCatalogJson_MatchesUnityCatalog falha se o JSON ficar desatualizado.
    /// </summary>
    public static class GemSocketCatalogExporter
    {
        [Serializable]
        public sealed class GemRow
        {
            public string id; public string family; public int tier; public string name;
            public int atk, mag, def, mdef, str, @int, dex, sta, speed, maxHp, maxMp;
            public float crit, hit, aspd, elemRes, debuffRes;
        }

        [Serializable] public sealed class ItemRow { public string id; public string slot; public int gemSlots; public bool unique; }

        [Serializable]
        public sealed class CatalogDto
        {
            public int version = 1;
            public string generatedBy = "GemSocketCatalogExporter (Unity)";
            public int maxSocketsPerItem = GemSocketManager.MaxSocketsPerItem;
            public List<int> uniqueWeaponUnlockLevels = new List<int>();
            public List<GemRow> gems = new List<GemRow>();
            public List<ItemRow> items = new List<ItemRow>();
        }

        public static string DefaultOutputPath =>
            Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "Server", "catalog", "gem_socket_catalog.json"));

        public static CatalogDto BuildCatalog()
        {
            ItemCatalog.EnsureAllSkillNecklacesLoaded(); // colares de skill são criados sob demanda
            var dto = new CatalogDto();
            for (int i = 0; i < GemSocketManager.MaxSocketsPerItem; i++)
                dto.uniqueWeaponUnlockLevels.Add(GemSocketManager.GetNextUnlockLevelForUniqueWeaponSocket(i));

            foreach (var d in ItemCatalog.All.Where(x => x != null).OrderBy(x => x.Id, StringComparer.Ordinal).ToList())
            {
                if (GemSocketManager.TryParseGemId(d.Id, out var fam, out int tier))
                {
                    dto.gems.Add(new GemRow
                    {
                        id = d.Id, family = GemSocketCatalog.GetFamilySlug(fam), tier = tier, name = d.Name,
                        atk = d.BonusAtk, mag = d.BonusMag, def = d.BonusDef, mdef = d.BonusMDef, str = d.BonusStr, @int = d.BonusInt,
                        dex = d.BonusDex, sta = d.BonusSta, speed = d.BonusSpeed, maxHp = d.BonusMaxHp, maxMp = d.BonusMaxMp,
                        crit = d.BonusCritChance, hit = d.BonusHitChance, aspd = d.BonusAttackSpeedPercent,
                        elemRes = d.BonusElementalResistPercent, debuffRes = d.BonusDebuffResistPercent
                    });
                    continue;
                }
                bool unique = UniqueWeaponScalingSystem.IsDynamicUniqueWeapon(d);
                if (d.Category == ItemCategory.Equipment && (d.GemSlots > 0 || unique))
                    dto.items.Add(new ItemRow { id = d.Id, slot = d.EquipSlot.ToString(), gemSlots = Math.Max(0, Math.Min(GemSocketManager.MaxSocketsPerItem, d.GemSlots)), unique = unique });
            }
            return dto;
        }

        [MenuItem("Planet Discover/Gemas/Exportar catálogo de engaste para o servidor")]
        public static void Export()
        {
            string path = DefaultOutputPath;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var dto = BuildCatalog();
            File.WriteAllText(path, JsonUtility.ToJson(dto, true) + "\n");
            Debug.Log($"[GemCatalog] {dto.gems.Count} gemas + {dto.items.Count} itens com encaixe → {path}");
        }

        public static void ExportBatch()
        {
            int code = 0;
            try { Export(); }
            catch (Exception ex) { Debug.LogError("[GemCatalog] FAIL " + ex); code = 1; }
            if (Application.isBatchMode) EditorApplication.Exit(code);
        }
    }
}
