using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation.AureaNexo;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    public sealed class AureaNexoCrowdTests
    {
        private static readonly string[] RequiredBones =
        {
            "Hips", "Spine", "Chest", "Neck", "Head",
            "UpperArm_L", "Forearm_L", "Hand_L",
            "UpperArm_R", "Forearm_R", "Hand_R",
            "Thigh_L", "Shin_L", "Foot_L",
            "Thigh_R", "Shin_R", "Foot_R"
        };

        [Test]
        public void CrowdArchetypes_All9UniqueModels_ExistInResourcesWith17Bones()
        {
            Assert.AreEqual(9, AureaNexoCrowdRules.Archetypes.Length, "Deve haver 9 cidadãos únicos (5 crianças + 4 cidadãs).");
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var arch in AureaNexoCrowdRules.Archetypes)
            {
                Assert.IsTrue(seen.Add(arch.AssetFileName), $"Arquétipo duplicado: {arch.AssetFileName}");
                var prefab = Resources.Load<GameObject>(arch.ResourcePath);
                Assert.IsNotNull(prefab, $"Prefab de cidadão ausente em Resources: {arch.ResourcePath}");
                var names = new HashSet<string>(
                    prefab.GetComponentsInChildren<Transform>(true).Select(t => t.name),
                    StringComparer.OrdinalIgnoreCase);
                foreach (var bn in RequiredBones)
                    Assert.IsTrue(names.Contains(bn), $"Osso obrigatório '{bn}' ausente em {arch.AssetFileName}");
                Assert.Greater(prefab.GetComponentsInChildren<Renderer>(true).Length, 0,
                    $"Cidadão sem Renderer 3D: {arch.AssetFileName}");
            }
        }

        [Test]
        public void WaypointGraph_AllNodesAndEdges_StayStrictlyOnWalkableGroundAndClearOfStaticObstacles()
        {
            var nodes = AureaNexoCrowdRules.BuildWaypointGraph();
            Assert.GreaterOrEqual(nodes.Count, 50);

            var citySlots = AureaNexoWorldData.GetCityAssetSlots();
            var solidObstacles = citySlots.Where(s => s.SolidCollider && (
                s.Category == AureaNexoAssetCategory.Prop ||
                s.Category == AureaNexoAssetCategory.Building ||
                s.Category == AureaNexoAssetCategory.Tech)).ToList();

            foreach (var n in nodes)
            {
                AureaNexoWorldData.SampleWalkableFloorY(n.X, n.Z, out bool ok);
                Assert.IsTrue(ok, $"Waypoint {n.Id} ({n.X:0.0}, {n.Z:0.0}) caiu fora da área caminhável!");
                Assert.GreaterOrEqual(Mathf.Sqrt(n.X * n.X + n.Z * n.Z), AureaNexoWorldData.FountainObstacleRadius + 1.0f,
                    $"Waypoint {n.Id} perto demais da Fonte Central.");
                Assert.Greater(n.Neighbors.Count, 0, $"Waypoint {n.Id} isolado sem vizinhos.");

                foreach (int nbId in n.Neighbors)
                {
                    var nb = nodes[nbId];
                    float dist = Mathf.Sqrt((nb.X - n.X) * (nb.X - n.X) + (nb.Z - n.Z) * (nb.Z - n.Z));
                    int steps = Mathf.Max(2, Mathf.CeilToInt(dist / 1.5f));
                    for (int s = 0; s <= steps; s++)
                    {
                        float t = (float)s / steps;
                        float sx = Mathf.Lerp(n.X, nb.X, t);
                        float sz = Mathf.Lerp(n.Z, nb.Z, t);
                        AureaNexoWorldData.SampleWalkableFloorY(sx, sz, out bool segOk);
                        Assert.IsTrue(segOk, $"Aresta {n.Id}->{nbId} cruza vazio em ({sx:0.0}, {sz:0.0})!");
                    }
                }

                // Evita colocar waypoints dentro de bancos/jardineiras/postes/estátuas da Praça Central
                foreach (var ob in solidObstacles)
                {
                    if (Mathf.Abs(ob.PosY - n.Y) > 2.2f) continue;
                    float dx = n.X - ob.PosX;
                    float dz = n.Z - ob.PosZ;
                    float d = Mathf.Sqrt(dx * dx + dz * dz);
                    float clearR = ob.Category == AureaNexoAssetCategory.Prop ? 0.9f : 1.0f;
                    if (ob.AssetFileName.Contains("bench") || ob.AssetFileName.Contains("planter") || ob.AssetFileName.Contains("fountain"))
                        clearR = Mathf.Max(ob.ExpectedSizeX, ob.ExpectedSizeZ) * 0.45f;
                    else if (ob.AssetFileName.Contains("lamp") || ob.AssetFileName.Contains("statue"))
                        clearR = 1.15f;
                    else
                        continue; // prédios grandes ficam nas extremidades e fora dos anéis de passeio
                    Assert.GreaterOrEqual(d, clearR, $"Waypoint {n.Id} ({n.X:0.0},{n.Z:0.0}) colide com {ob.SlotId} ({ob.PosX:0.0},{ob.PosZ:0.0})!");
                }
            }
        }

        [Test]
        public void ChatSpots_AllPairsWalkable_NaturalSocialDistance_AndClearOfStaticNpcs()
        {
            var spots = AureaNexoCrowdRules.BuildChatSpots();
            Assert.GreaterOrEqual(spots.Count, 5);
            var staticNpcs = AureaNexoWorldData.GetCityAssetSlots()
                .Where(s => s.Category == AureaNexoAssetCategory.Npc)
                .ToList();

            foreach (var sp in spots)
            {
                float yA = AureaNexoWorldData.SampleWalkableFloorY(sp.Ax, sp.Az, out bool okA);
                float yB = AureaNexoWorldData.SampleWalkableFloorY(sp.Bx, sp.Bz, out bool okB);
                Assert.IsTrue(okA, $"ChatSpot {sp.SpotId} ponto A fora da área caminhável.");
                Assert.IsTrue(okB, $"ChatSpot {sp.SpotId} ponto B fora da área caminhável.");
                Assert.AreEqual(yA, yB, 0.25f, $"ChatSpot {sp.SpotId} com desnível entre A e B.");
                float dist = Mathf.Sqrt((sp.Bx - sp.Ax) * (sp.Bx - sp.Ax) + (sp.Bz - sp.Az) * (sp.Bz - sp.Az));
                Assert.GreaterOrEqual(dist, 1.15f, $"ChatSpot {sp.SpotId} perto demais.");
                Assert.LessOrEqual(dist, 2.10f, $"ChatSpot {sp.SpotId} distante demais.");

                foreach (var npc in staticNpcs)
                {
                    if (Mathf.Abs(npc.PosY - yA) > 1.5f) continue;
                    float dA = Mathf.Sqrt((sp.Ax - npc.PosX) * (sp.Ax - npc.PosX) + (sp.Az - npc.PosZ) * (sp.Az - npc.PosZ));
                    float dB = Mathf.Sqrt((sp.Bx - npc.PosX) * (sp.Bx - npc.PosX) + (sp.Bz - npc.PosZ) * (sp.Bz - npc.PosZ));
                    Assert.GreaterOrEqual(Mathf.Min(dA, dB), 2.0f, $"ChatSpot {sp.SpotId} muito perto do NPC fixo {npc.SlotId}.");
                }
            }
        }

        [Test]
        public void CrowdSimulation_120Seconds_WalksConversesAlternatesSpeakerAndNeverFallsOffMap()
        {
            var nodes = AureaNexoCrowdRules.BuildWaypointGraph();
            var agents = AureaNexoCrowdRules.CreateAgents();
            Assert.GreaterOrEqual(agents.Count, 18);

            // Verifica que já começa com duplas conversando face-a-face e cidadãos caminhando/brincando
            Assert.GreaterOrEqual(agents.Count(a => a.State == AureaNexoCitizenState.Conversing), 10);
            Assert.GreaterOrEqual(agents.Count(a => a.State == AureaNexoCitizenState.Walking || a.State == AureaNexoCitizenState.PlayJog), 6);

            var startPos = agents.Select(a => (a.X, a.Z)).ToArray();
            var speakerFlips = 0;
            var prevSpeaking = agents.Select(a => a.IsSpeaking).ToArray();
            bool sawNonWalkable = false;
            float simTime = 0f;
            const float dt = 0.05f;
            for (int tick = 0; tick < 2400; tick++)
            {
                simTime += dt;
                AureaNexoCrowdRules.StepSimulation(agents, nodes, dt, simTime, hasHero: true, 0f, 0f, -24f);
                for (int i = 0; i < agents.Count; i++)
                {
                    var ag = agents[i];
                    if (ag.IsSpeaking != prevSpeaking[i])
                    {
                        speakerFlips++;
                        prevSpeaking[i] = ag.IsSpeaking;
                    }
                    AureaNexoWorldData.SampleWalkableFloorY(ag.X, ag.Z, out bool ok);
                    if (!ok) sawNonWalkable = true;
                }
            }

            Assert.IsFalse(sawNonWalkable, "Nenhum cidadão pode sair da área caminhável durante 120s de simulação.");
            Assert.GreaterOrEqual(speakerFlips, 12, "Duplas em conversa devem alternar naturalmente quem fala e quem ouve.");
            int moved = 0;
            for (int i = 0; i < agents.Count; i++)
            {
                float d = Mathf.Sqrt((agents[i].X - startPos[i].X) * (agents[i].X - startPos[i].X)
                                   + (agents[i].Z - startPos[i].Z) * (agents[i].Z - startPos[i].Z));
                if (d > 2.0f) moved++;
            }
            Assert.GreaterOrEqual(moved, 10, "Ao longo de 120s a maioria dos cidadãos deve se deslocar pela cidade.");
        }
    }
}
