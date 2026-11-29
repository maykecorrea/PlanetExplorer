using System;
using System.IO;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Presentation;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    public sealed class TreasureChestOpenModelTests
    {
        [Test]
        public void OpenChestModelAssets_ExistForCommon_AndAreNotInventedForSuper()
        {
            string resRoot = Path.Combine(Application.dataPath, "Resources");
            Assert.IsTrue(
                File.Exists(Path.Combine(resRoot, "Models", "Props", "treasure_chest_anu_open.fbx")),
                "Modelo 3D do baú comum ABERTO deve existir em Resources/Models/Props/.");
            Assert.IsTrue(
                File.Exists(Path.Combine(resRoot, "Models", "KharDun", "treasure_chest_anu_open.fbx")),
                "Cópia KharDun do modelo aberto deve existir (o fechado também é carregado de lá).");
            Assert.IsTrue(
                File.Exists(Path.Combine(resRoot, "Textures", "Props", "treasure_chest_anu_open_albedo.png")),
                "Albedo PBR do baú aberto deve existir.");
            Assert.IsTrue(
                File.Exists(Path.Combine(resRoot, "Textures", "Props", "treasure_chest_anu_open_normal.png")),
                "Normal map PBR do baú aberto deve existir.");
            Assert.IsTrue(
                File.Exists(Path.Combine(resRoot, "Textures", "Props", "treasure_chest_anu_open_mask.png")),
                "Máscara Metallic/Smoothness (URP) do baú aberto deve existir.");

            Assert.IsFalse(
                File.Exists(Path.Combine(resRoot, "Models", "Props", "super_treasure_chest_anu_open.fbx")),
                "Não inventar um modelo aberto para o Super Baú.");
            Assert.IsFalse(
                File.Exists(Path.Combine(resRoot, "Models", "KharDun", "super_treasure_chest_anu_open.fbx")),
                "Não inventar um modelo aberto para o Super Baú (cópia KharDun).");

            Assert.IsTrue(TreasureChestCatalog.HasDedicatedOpenWorldModel(TreasureChestKind.Common));
            Assert.IsFalse(TreasureChestCatalog.HasDedicatedOpenWorldModel(TreasureChestKind.Super));
            Assert.AreEqual("treasure_chest_anu_open", TreasureChestCatalog.CommonOpenChestModelName);
        }

        [Test]
        public void WorldController_RegistersOpenChestResourcePaths()
        {
            Assert.Contains("Models/Props/treasure_chest_anu_open", TreasureChestWorldController.OpenChestResourcePaths);
            Assert.Contains("Models/KharDun/treasure_chest_anu_open", TreasureChestWorldController.OpenChestResourcePaths);
        }

        [Test]
        public void SetOpenedVisual_SwapsCommonOpenModel_AndLeavesSuperOnClosedMesh()
        {
            var go = new GameObject("CommonChest");
            var closed = new GameObject("CommonChestMesh");
            closed.transform.SetParent(go.transform, false);
            var open = new GameObject("CommonChestMeshOpen");
            open.transform.SetParent(go.transform, false);
            var inter = go.AddComponent<TreasureChestInteractable3D>();
            inter.Configure("chest_test_common", TreasureChestKind.Common, "Baú", go.transform, null, null, null);
            inter.BindModelRoots(closed.transform, open.transform);

            inter.SetOpenedVisual(false);
            Assert.IsTrue(closed.activeSelf);
            Assert.IsFalse(open.activeSelf);
            Assert.IsTrue(inter.CanShowInteractPrompt);
            Assert.IsFalse(inter.IsOpened);

            inter.SetOpenedVisual(true);
            Assert.IsFalse(closed.activeSelf, "Baú comum aberto deve esconder o modelo fechado.");
            Assert.IsTrue(open.activeSelf, "Baú comum aberto deve mostrar o modelo aberto.");
            Assert.IsFalse(inter.CanShowInteractPrompt, "Prompt de interação deve sumir no baú aberto.");
            Assert.IsTrue(inter.IsOpened);

            var superGo = new GameObject("SuperChest");
            var superMesh = new GameObject("SuperChestMesh");
            superMesh.transform.SetParent(superGo.transform, false);
            var super = superGo.AddComponent<TreasureChestInteractable3D>();
            super.Configure("chest_test_super", TreasureChestKind.Super, "Super Baú", superGo.transform, null, null, null);
            super.BindModelRoots(superMesh.transform, null);
            super.SetOpenedVisual(true);
            Assert.IsTrue(superMesh.activeSelf, "Super Baú mantém o mesh atual; não há modelo aberto inventado.");
            Assert.IsFalse(super.CanShowInteractPrompt);
            Assert.IsTrue(super.IsOpened);

            UnityEngine.Object.DestroyImmediate(go);
            UnityEngine.Object.DestroyImmediate(superGo);
        }

        [Test]
        public void OpenedChest_PersistsInSaveState_AndIsSkippedByNearestUnopenedAndPrompt()
        {
            const string chestId = "chest_khardun_01_wreckage";
            var session = new GameSession(42);
            Assert.IsFalse(session.TreasureChests.IsOpened(chestId));

            var openRes = session.TryOpenTreasureChest(chestId, out var loot);
            Assert.IsTrue(openRes.Ok, openRes.Message);
            Assert.IsNotNull(loot);
            Assert.IsTrue(session.TreasureChests.IsOpened(chestId));

            var node = TreasureChestCatalog.FindChestNodeById(chestId, "planet_khardun", session.TreasureChests);
            Assert.IsNotNull(node);
            var nearest = TreasureChestCatalog.FindNearestUnopenedChest(
                "planet_khardun", session.TreasureChests, node.WorldX, node.WorldZ, 10f);
            Assert.IsTrue(nearest == null || !string.Equals(nearest.ChestId, chestId, StringComparison.OrdinalIgnoreCase),
                "FindNearestUnopenedChest não pode devolver um baú já aberto (prompt/E).");

            // Persistência: restaura o estado do save numa sessão nova (cópia via listas, não a mesma instância).
            var saved = session.TreasureChests;
            var loadedState = new TreasureChestProgressState
            {
                TotalChestsOpened = saved.TotalChestsOpened,
                TotalSuperChestsOpened = saved.TotalSuperChestsOpened,
                OpenedChestIds = saved.OpenedChestIds != null
                    ? new System.Collections.Generic.List<string>(saved.OpenedChestIds)
                    : new System.Collections.Generic.List<string>()
            };
            var fresh = new GameSession(99);
            fresh.RestoreTreasureChestState(loadedState);
            Assert.IsTrue(fresh.TreasureChests.IsOpened(chestId),
                "Ao carregar o save, o baú deve continuar aberto (modelo aberto no load).");
        }

        [Test]
        public void ColliderStaysOnRoot_WhenModelsAreSwapped()
        {
            var go = new GameObject("ChestRoot");
            var col = go.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.56f, 0f);
            col.size = new Vector3(1.35f, 1.18f, 1.05f);
            var closed = new GameObject("CommonChestMesh");
            closed.transform.SetParent(go.transform, false);
            var open = new GameObject("CommonChestMeshOpen");
            open.transform.SetParent(go.transform, false);
            var inter = go.AddComponent<TreasureChestInteractable3D>();
            inter.Configure("chest_col", TreasureChestKind.Common, "Baú", go.transform, null, null, null);
            inter.BindModelRoots(closed.transform, open.transform);
            inter.SetOpenedVisual(true);

            var after = go.GetComponent<BoxCollider>();
            Assert.IsNotNull(after);
            Assert.IsTrue(after.enabled);
            Assert.AreEqual(col.size, after.size);
            Assert.AreEqual(col.center, after.center);
            Assert.IsNull(closed.GetComponent<Collider>(), "Swap não deve depender de collider no mesh filho.");

            UnityEngine.Object.DestroyImmediate(go);
        }
    }
}
