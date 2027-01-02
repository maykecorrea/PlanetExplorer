using System;
using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Story;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    public sealed class TreasureChestFacingTests
    {
        [Test]
        public void SyntheticDeadEndPocket_FacesTheApproachCorridor()
        {
            // Corredor vindo do sul para um bolso sem saída no norte (como o Baú Norte do Cenário C).
            const int w = 9, h = 11;
            var walk = new bool[w, h];
            for (int y = 3; y <= 10; y++)
            for (int x = 3; x <= 5; x++)
                walk[x, y] = true;
            for (int y = 1; y <= 3; y++)
            for (int x = 2; x <= 6; x++)
                walk[x, y] = true;

            float yaw = TreasureChestApproachFacing.ComputeYawDegrees(walk, w, h, 4, 2);
            Assert.IsTrue(TreasureChestApproachFacing.YawMatches(yaw, 180f),
                "A frente deve olhar para o sul (o corredor de chegada), yaw 180. Foi " + yaw);
        }

        [Test]
        public void SyntheticSideAlcoveOffNorthSouthCorridor_PrefersCameraFacingWalkableSide()
        {
            // Alcova com chão andável ao sul/leste e norte: não pode virar de costas para a câmera (yaw 0).
            const int w = 10, h = 16;
            var walk = new bool[w, h];
            for (int y = 1; y <= 14; y++)
            for (int x = 2; x <= 4; x++)
                walk[x, y] = true;
            for (int y = 11; y <= 13; y++)
            for (int x = 2; x <= 7; x++)
                walk[x, y] = true;

            float yaw = TreasureChestApproachFacing.ComputeYawDegrees(walk, w, h, 5, 12);
            Assert.IsTrue(TreasureChestApproachFacing.YawMatches(yaw, 180f),
                "Com chão andável ao sul, a frente deve olhar para o sul/câmera (yaw 180), nunca invertido. Foi " + yaw);
            Assert.IsTrue(TreasureChestApproachFacing.IsCameraFacingYaw(yaw));
        }

        [Test]
        public void SyntheticTightNorthOnlyPocket_FallsBackToNorthInsteadOfFacingWall()
        {
            // Bolso encostado na parede sul e leste (só o norte é andável): nunca olha para parede.
            const int w = 7, h = 9;
            var walk = new bool[w, h];
            for (int y = 1; y <= 6; y++)
                walk[3, y] = true;

            float yaw = TreasureChestApproachFacing.ComputeYawDegrees(walk, w, h, 3, 6);
            Assert.IsTrue(TreasureChestApproachFacing.YawMatches(yaw, 0f),
                "Sem vizinho sul/leste andável, deve cair no único lado aberto (norte, yaw 0). Foi " + yaw);
        }

        [Test]
        public void AllKharDunPlacedChests_FaceWalkableCameraSide()
        {
            var failures = new List<string>();

            var a = KharDunCenarioAGridData.Build();
            foreach (var s in a.Sockets)
            {
                if (s.Category != KharDunSocketCategory.Chest) continue;
                float want = TreasureChestApproachFacing.ComputeYawDegrees(
                    a.Walkable, KharDunCenarioAGridData.Width, KharDunCenarioAGridData.Height, s.GridX, s.GridY);
                if (!TreasureChestApproachFacing.YawMatches(s.YawDegrees, want))
                    failures.Add($"A {s.Name} @({s.GridX},{s.GridY}) yaw={s.YawDegrees} esperado={want} ({s.Notes})");
                if (!TreasureChestApproachFacing.IsCameraFacingYaw(s.YawDegrees))
                    failures.Add($"A {s.Name} @({s.GridX},{s.GridY}) yaw={s.YawDegrees} está invertido/de costas para a câmera.");
                AssertApproachIsWalkable(failures, a.Walkable, KharDunCenarioAGridData.Width, KharDunCenarioAGridData.Height,
                    s.GridX, s.GridY, s.YawDegrees, s.Name);
            }

            var c = KharDunCenarioCGridData.Build();
            foreach (var s in c.Sockets)
            {
                if (s.Category != KharDunCenarioCSocketCategory.TreasureChest) continue;
                float want = TreasureChestApproachFacing.ComputeYawDegrees(
                    c.Walkable, KharDunCenarioCGridData.Width, KharDunCenarioCGridData.Height, s.GridX, s.GridY);
                if (!TreasureChestApproachFacing.YawMatches(s.YawDegrees, want))
                    failures.Add($"C {s.Name} @({s.GridX},{s.GridY}) yaw={s.YawDegrees} esperado={want} ({s.Notes})");
                if (!TreasureChestApproachFacing.IsCameraFacingYaw(s.YawDegrees))
                    failures.Add($"C {s.Name} @({s.GridX},{s.GridY}) yaw={s.YawDegrees} está invertido/de costas para a câmera.");
                AssertApproachIsWalkable(failures, c.Walkable, KharDunCenarioCGridData.Width, KharDunCenarioCGridData.Height,
                    s.GridX, s.GridY, s.YawDegrees, s.Name);
            }

            Assert.IsEmpty(failures, "Baús invertidos ou de cara para a parede:\n" + string.Join("\n", failures));
        }

        [Test]
        public void CenarioC_BothNorthAndSouthChests_FaceSouthCamera()
        {
            var c = KharDunCenarioCGridData.Build();
            var north = c.Sockets.Find(s => s.Name == "Socket_Chest_C_North");
            var south = c.Sockets.Find(s => s.Name == "Socket_Chest_C_South");
            Assert.IsNotNull(north);
            Assert.IsNotNull(south);
            Assert.IsTrue(TreasureChestApproachFacing.YawMatches(north.YawDegrees, 180f),
                "Baú Norte deve olhar para o sul/câmera, yaw 180. Foi " + north.YawDegrees);
            Assert.IsTrue(TreasureChestApproachFacing.YawMatches(south.YawDegrees, 180f),
                "Baú Sul deve olhar para o sul/câmera (nunca invertido para o norte), yaw 180. Foi " + south.YawDegrees);
        }

        [Test]
        public void FrontDirection_IdentityYawPointsAlongPlusZ()
        {
            Vector3 f = PlanetDiscover.Presentation.TreasureChestFacingTransforms.FrontDirection(0f);
            Assert.That(f.x, Is.EqualTo(0f).Within(1e-5f));
            Assert.That(f.y, Is.EqualTo(0f).Within(1e-5f));
            Assert.That(f.z, Is.EqualTo(1f).Within(1e-5f));

            Vector3 south = PlanetDiscover.Presentation.TreasureChestFacingTransforms.FrontDirection(180f);
            Assert.That(south.x, Is.EqualTo(0f).Within(1e-5f));
            Assert.That(south.y, Is.EqualTo(0f).Within(1e-5f));
            Assert.That(south.z, Is.EqualTo(-1f).Within(1e-5f));

            Assert.IsTrue(TreasureChestApproachFacing.IsCameraFacingYaw(180f),
                "Socket yaw 180° (frente visual para -Z sul) deve encarar a câmera.");
            Assert.IsFalse(TreasureChestApproachFacing.IsCameraFacingYaw(0f),
                "Socket yaw 0° (frente visual para +Z norte) fica de costas para a câmera.");
            Assert.AreEqual(180f, TreasureChestApproachFacing.ModelFrontYawOffsetDegrees,
                "Evidência chest_zoom.png: com bakeAxisConversion=1 o fecho âmbar do FBX aponta para -Z local; offset 180° alinha o fecho ao +Z do socket.");

            var socket = new GameObject("ChestSocketTest");
            var model = new GameObject("ChestModelTest");
            try
            {
                model.transform.SetParent(socket.transform, false);
                PlanetDiscover.Presentation.TreasureChestFacingTransforms.Orient(socket.transform, model.transform, 180f);
                Assert.That(Quaternion.Angle(socket.transform.rotation, Quaternion.Euler(0f, 180f, 0f)), Is.LessThan(0.01f));
                Assert.That(Quaternion.Angle(model.transform.localRotation, Quaternion.Euler(0f, 180f, 0f)), Is.LessThan(0.01f));
                Assert.That(Quaternion.Angle(model.transform.rotation, Quaternion.identity), Is.LessThan(0.01f),
                    "Socket yaw 180° + offset local 180° deixa o modelo em rotação mundial 0° (fecho âmbar voltado para -Z sul).");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(socket);
            }
        }

        [Test]
        public void CenarioB_HasNoTreasureChestsToOrient()
        {
            var b = KharDunCenarioBGridData.Build();
            int n = 0;
            foreach (var s in b.Sockets)
            {
                string name = s.Name ?? "";
                if (name.IndexOf("Chest", StringComparison.OrdinalIgnoreCase) >= 0) n++;
            }
            Assert.AreEqual(0, n, "Cenário B não tem baú; se passar a ter, o auto-yaw tem que entrar no dresser.");
        }

        private static void AssertApproachIsWalkable(
            List<string> failures, bool[,] walkable, int w, int h, int gx, int gy, float yaw, string name)
        {
            Vector3 front = PlanetDiscover.Presentation.TreasureChestFacingTransforms.FrontDirection(yaw);
            int fx = gx + (int)Math.Round(front.x);
            // Grid Y cresce para o sul; world +Z (norte) é -gridY.
            int fy = gy - (int)Math.Round(front.z);
            if (fx < 0 || fy < 0 || fx >= w || fy >= h || !walkable[fx, fy])
                failures.Add($"{name}: frente yaw={yaw} cai em tile não-andável ({fx},{fy}) — baú de cara para a parede.");
        }
    }
}
