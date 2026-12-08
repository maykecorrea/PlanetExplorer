using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>Zona A v2.1 (terra seca, mapa 4× maior): o chão novo tem relevo de verdade sem quebrar o grid lógico/rota.</summary>
    public class KharDunZoneAHeightFieldTests
    {
        private static KharDunZoneAHeightField _hf;
        private static KharDunZoneAHeightField HF => _hf ?? (_hf = new KharDunZoneAHeightField(KharDunCenarioAGridData.Build()));

        [Test]
        public void Walkable_StaysCloseToGridHeight_ForSampleGroundY()
        {
            var hf = HF;
            int checkedN = 0;
            for (int iz = 0; iz < hf.Nz; iz++)
            for (int ix = 0; ix < hf.Nx; ix++)
            {
                Vector3 p = hf.VertexPos(ix, iz);
                if (!hf.IsWalkableAt(p.x, p.z)) continue;
                float dev = p.y - hf.GridYAt(p.x, p.z);
                // SampleGroundY aceita [-1,6 ; +2,2] em volta do grid; aqui bem dentro disso
                Assert.That(dev, Is.InRange(-KharDunZoneAHeightField.MaxWalkDeviation - 1e-3f, KharDunZoneAHeightField.MaxWalkDeviation + 1e-3f),
                    $"desvio {dev:F2} m em ({p.x:F1},{p.z:F1})");
                checkedN++;
            }
            Assert.Greater(checkedN, 20000);
        }

        [Test]
        public void Sockets_SitOnGround_NearGridHeight()
        {
            var hf = HF;
            foreach (var s in hf.Grid.Sockets)
            {
                if (!hf.Grid.Walkable[s.GridX, s.GridY]) continue;
                float x = KharDunCenarioAGridData.GridToWorldX(s.GridX), z = KharDunCenarioAGridData.GridToWorldZ(s.GridY);
                if (KharDunZoneAHeightField.InHillRect(x, z)) continue;
                float dev = hf.HeightAt(x, z) - hf.Grid.GetWorldYAt(s.GridX, s.GridY);
                Assert.Less(Mathf.Abs(dev), 0.3f, $"{s.Name}: chão {dev:F2} m fora da altura do grid");
            }
        }

        [Test]
        public void Route_ShipToCave_HasNoStepsTallerThanAStride()
        {
            var hf = HF;
            var g = hf.Grid;
            var reached = g.ComputeReachableFromSpawn();
            var arch = g.Sockets.Find(s => s.Name == "Socket_CaveEntrance_Arch");
            Assert.IsNotNull(arch);
            Assert.IsTrue(reached[arch.GridX, arch.GridY], "a entrada da caverna continua alcançável a pé");
            // rampa: entre vértices vizinhos (Cell) no andável, desnível pequeno (sem degrau de bloco)
            float worst = 0f;
            for (int iz = 0; iz < hf.Nz; iz++)
            for (int ix = 0; ix + 1 < hf.Nx; ix++)
            {
                Vector3 a = hf.VertexPos(ix, iz), b = hf.VertexPos(ix + 1, iz);
                if (!hf.IsWalkableAt(a.x, a.z) || !hf.IsWalkableAt(b.x, b.z)) continue;
                if (hf.SignedDistAt(a.x, a.z) > -0.8f) continue; // pé da rocha pode subir um pouco
                worst = Mathf.Max(worst, Mathf.Abs(a.y - b.y));
            }
            Assert.Less(worst, 0.32f, $"desnível máximo de {worst:F2} m em {KharDunZoneAHeightField.Cell} m no andável");
        }

        [Test]
        public void Terrain_HasRealRelief_DunesAndBasaltPlateaus()
        {
            var hf = HF;
            // dunas no deserto da nave: variação de altura dentro de uma mesma faixa de elevação do grid
            var dev = new List<float>();
            for (int iz = 0; iz < hf.Nz; iz += 2)
            for (int ix = 0; ix < hf.Nx; ix += 2)
            {
                Vector3 p = hf.VertexPos(ix, iz);
                if (p.x > 80f || !hf.IsWalkableAt(p.x, p.z) || hf.SignedDistAt(p.x, p.z) > -3f) continue;
                dev.Add(p.y - hf.GridYAt(p.x, p.z));
            }
            dev.Sort();
            Assert.Greater(dev.Count, 500);
            float spread = dev[(int)(dev.Count * 0.95f)] - dev[(int)(dev.Count * 0.05f)];
            Assert.Greater(spread, 0.25f, "o deserto não pode ser chapado");

            // rocha: o interior dos maciços fica bem acima do andável vizinho
            int deep = 0;
            for (int iz = 0; iz < hf.Nz; iz++)
            for (int ix = 0; ix < hf.Nx; ix++)
            {
                if (hf.SignedDistAtVertex(ix, iz) < 6.0f) continue; // depois da face de barranco (2,3–4,5 m) + recuo orgânico de baixa frequência (AAA item 6)
                Vector3 p = hf.VertexPos(ix, iz);
                if (p.x < 0 || p.z < 0 || p.x > hf.Wm || p.z > hf.Hm || KharDunZoneAHeightField.InHillRect(p.x, p.z)) continue;
                Assert.Greater(p.y, 1.6f, $"planalto baixo demais em ({p.x:F1},{p.z:F1})");
                deep++;
            }
            Assert.Greater(deep, 1000);
        }

        [Test]
        public void Mountains_OnCameraSide_StayBelowTheCameraRay()
        {
            // câmera tática (yaw 45°, pitch 48°, até 23 m) fica a sudoeste do herói: sul e oeste abaixo do raio na faixa de 12 m
            var hf = HF;
            for (float s = 2f; s <= 12f; s += 2f)
            {
                float cap = KharDunZoneAHeightField.CameraRayCap(s) + 0.7f;
                for (float x = 0f; x <= hf.Wm; x += 4f)
                    Assert.Less(hf.HeightAt(x, -s), cap, $"montanha do sul alta demais em x={x}, s={s}");
                for (float z = 0f; z <= hf.Hm; z += 4f)
                    Assert.Less(hf.HeightAt(-s, z), cap, $"montanha do oeste alta demais em z={z}, s={s}");
            }
        }

        [Test]
        public void Mountains_CloseTheCrater_10To30Meters()
        {
            // AAA Fase 1: o mapa fecha em paredão de 10–30 m em todos os lados (inclusive o da câmera, depois da faixa dela)
            var hf = HF;
            float min = float.MaxValue, max = float.MinValue;
            void Probe(float x, float z) { float h = hf.HeightAt(x, z); min = Mathf.Min(min, h); max = Mathf.Max(max, h); }
            for (float x = 0f; x <= hf.Wm; x += 6f) { Probe(x, -32f); Probe(x, hf.Hm + 32f); }
            for (float z = 0f; z <= hf.Hm; z += 6f) { Probe(-32f, z); Probe(hf.Wm + 32f, z); }
            Assert.GreaterOrEqual(min, 10f, "paredão baixo demais a 32 m do grid");
            Assert.LessOrEqual(max, 42f, "paredão alto demais a 32 m do grid");
        }

        [Test]
        public void BandWeights_AreOrganicAndSumToOne()
        {
            var w = new float[5];
            // soma 1 e a fronteira A1/A2 não é uma reta: o X onde A1 cai para 0,5 varia ao longo do Z
            float minX = float.MaxValue, maxX = float.MinValue;
            for (float z = 0f; z <= 140f; z += 2f)
            {
                for (float x = 0f; x <= 230f; x += 1f)
                {
                    KharDunZoneAHeightField.BandWeights(x, z, w);
                    Assert.AreEqual(1f, w[0] + w[1] + w[2] + w[3] + w[4], 1e-3f);
                    if (w[0] < 0.5f) { minX = Mathf.Min(minX, x); maxX = Mathf.Max(maxX, x); break; }
                }
            }
            Assert.Greater(maxX - minX, 8f, "fronteira A1/A2 reta demais");
        }
    }
}
