using System.Linq;
using NUnit.Framework;
using PlanetDiscover.Core.VaelMora;
using PlanetDiscover.Presentation.VaelMora;
using UnityEngine;

namespace PlanetDiscover.Tests.VaelMora
{
    /// <summary>Mapa da fase 3 com a arte do Mayke (feat/phase3-map): plano de set dressing, âncoras das arenas e portão de teste.</summary>
    public class VaelMoraMapPlanTests
    {
        [Test]
        public void Plan_IsDeterministic_AndUsesOnlyKnownPiecesAndChunks()
        {
            var a = VaelMoraMapPlan.Build(); var b = VaelMoraMapPlan.Build();
            Assert.AreEqual(a.Count, b.Count);
            Assert.Greater(a.Count, 150, "mapa ralo demais");
            for (int i = 0; i < a.Count; i++)
            {
                Assert.AreEqual(a[i].Piece, b[i].Piece); Assert.AreEqual(a[i].Pos.X, b[i].Pos.X, 1e-4f);
                Assert.IsNotNull(VaelMoraMapPlan.GetPiece(a[i].Piece), a[i].Piece);
                Assert.IsNotNull(VaelMoraMapPlan.GetChunk(a[i].Chunk), a[i].Chunk);
            }
        }

        [Test]
        public void SolidPieces_StayOnDryLand_AndOffTheGoldenPaths()
        {
            foreach (var p in VaelMoraMapPlan.Placements)
            {
                if (p.Collider != VmPieceCollider.Box && p.Collider != VmPieceCollider.Trunk) continue;
                Assert.IsFalse(VaelMoraLayout.IsAcidWater(p.Pos), $"{p.Piece} no ácido em {p.Pos}");
                Assert.IsFalse(VaelMoraLayout.ClearingChasm.Contains(p.Pos), $"{p.Piece} na ravina em {p.Pos}");
                Assert.Greater(VaelMoraMapPlan.DistanceToGoldenPaths(p.Pos), 3.5f, $"{p.Piece} bloqueia caminho principal em {p.Pos}");
            }
        }

        [Test]
        public void EveryPlacement_IsInsideItsStreamingChunk()
        {
            foreach (var p in VaelMoraMapPlan.Placements)
            {
                var c = VaelMoraMapPlan.GetChunk(p.Chunk);
                Assert.LessOrEqual(VmVec2.Distance(p.Pos, c.Center), c.Radius + 6f, $"{p.Piece} fora do chunk {p.Chunk} em {p.Pos}");
            }
            Assert.Greater(VaelMoraMapPlan.StreamOutRadius, VaelMoraMapPlan.StreamInRadius, "histerese do streaming");
        }

        [Test]
        public void MainBridges_AndRootBridge_UseMaykeArt()
        {
            foreach (var id in new[] { "ponte_norte", "ponte_sul", "ponte_leste", "ponte_oeste", "ponte_raizes_clareira" })
            {
                var r = VaelMoraLayout.GetRoute(id);
                var mid = new VmVec2((r.Shape.A.X + r.Shape.B.X) / 2f, (r.Shape.A.Z + r.Shape.B.Z) / 2f);
                Assert.IsTrue(VaelMoraMapPlan.Placements.Any(p => (p.Collider == VmPieceCollider.WalkableMesh || p.Collider == VmPieceCollider.WalkableArch) && VmVec2.Distance(p.Pos, mid) < 1f), id);
            }
        }

        [Test]
        public void Anchors_CoverEveryBossAreaEntrance()
        {
            foreach (var id in new[] { "Entrance_ClareiraArvore", "Entrance_CovilSerpente", "Entrance_AbismoGlob", "Entrance_ArenaVael", "Entrance_TemploPendulo" })
                Assert.IsTrue(VaelMoraMapPlan.Anchors.Any(a => a.Id == id), id);
            var tree = VaelMoraMapPlan.Anchors.First(a => a.Id == "Entrance_ClareiraArvore");
            Assert.Less(VmVec2.Distance(tree.Pos, VaelMoraLayout.GiantTreeArena), 35f);
            var glob = VaelMoraMapPlan.Anchors.First(a => a.Id == "Entrance_AbismoGlob");
            Assert.Less(VmVec2.Distance(glob.Pos, VaelMoraLayout.AbyssDivePoint), 1f);
        }

        [Test]
        public void SlotArt_PointsToRegisteredSlots_AndKnownPieces()
        {
            foreach (var kv in VaelMoraMapPlan.SlotArt)
            {
                Assert.IsNotNull(VaelMoraAssetSlots.Get(kv.Key), kv.Key);
                Assert.IsNotNull(VaelMoraMapPlan.GetPiece(kv.Value), kv.Value);
            }
        }

        [Test]
        public void TempleDressing_IsVisualOnly_SoThePastPresentPuzzleKeepsItsColliders()
        {
            Assert.IsTrue(VaelMoraMapPlan.Placements.Where(p => p.Chunk == "templo").All(p => p.Collider == VmPieceCollider.None));
            Assert.IsTrue(VaelMoraMapPlan.Placements.Any(p => p.Layer == VmTimeLayerMask.Passado));
            Assert.IsTrue(VaelMoraMapPlan.Placements.Any(p => p.Layer == VmTimeLayerMask.Presente));
        }

        [Test]
        public void TestGate_StillOffInPlayerBuilds()
        {
            Assert.IsFalse(VaelMoraFeatureRules.Resolve(false, new[] { "game.exe" }, null));
            Assert.IsTrue(VaelMoraFeatureRules.Resolve(false, new[] { "-vaelmora" }, null));
        }

        [Test]
        public void ArtOverride_KeepsMaykeMaterials()
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube); go.name = "ART_teste";
            var before = go.GetComponent<Renderer>().sharedMaterial;
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            VaelMoraVisuals.OverrideMaterials(go, m);
            Assert.AreSame(before, go.GetComponent<Renderer>().sharedMaterial);
            go.name = "PH_teste"; VaelMoraVisuals.OverrideMaterials(go, m);
            Assert.AreSame(m, go.GetComponent<Renderer>().sharedMaterial);
            Object.DestroyImmediate(go); Object.DestroyImmediate(m);
        }

        [Test]
        public void SerpentArena_IsCompletelyDry_AndCentralIsland_HasNo40cmTerrainBump()
        {
            var al = VaelMoraLayout.SerpentAltar;
            for (int deg = 0; deg < 360; deg += 15)
            {
                float rad = deg * Mathf.Deg2Rad;
                foreach (float r in new[] { 0f, 9f, 18f, 20f, 34f })
                {
                    var p = new VmVec2(al.X + Mathf.Cos(rad) * r, al.Z + Mathf.Sin(rad) * r);
                    Assert.IsFalse(VaelMoraLayout.IsAcidWater(p, false), $"Rio de ácido invadiu o Covil em r={r}, ang={deg}° ({p})");
                }
            }
            Assert.IsTrue(VaelMoraLayout.IsInsideSerpentSanctuary(al));
            Assert.AreEqual(0f, VaelMoraWorldBuilder.TerrainHeight(al.X, al.Z), 0.02f, "Piso do Santuário Gigante da Serpente deve ser 100% plano em y=0");
            Assert.AreEqual(0f, VaelMoraWorldBuilder.TerrainHeight(VaelMoraLayout.SerpentBodyBase.X, VaelMoraLayout.SerpentBodyBase.Z), 0.02f, "Terraço do trono da Serpente deve ser plano em y=0");

            // Santuário Gigante da Serpente: 4 bastiões de canto 90° (vm_serpent_altar) + altar gêmeo real (vm_serpent_wall_corner) no centro + muralhas
            var covilPieces = VaelMoraMapPlan.Placements.Where(p => p.Chunk == "covil").ToList();
            Assert.GreaterOrEqual(covilPieces.Count(p => p.Piece == "vm_serpent_altar"), 4, "Santuário deve possuir 4 bastiões de canto 90°.");
            Assert.IsTrue(covilPieces.Any(p => p.Piece == "vm_serpent_wall_corner" && VmVec2.Distance(p.Pos, al) < 0.5f), "Altar circular gêmeo real deve coroar o Altar de Julgamento.");
            Assert.GreaterOrEqual(covilPieces.Count(p => p.Piece == "vm_serpent_pillar"), 12, "Colunata monumental da catedral deve possuir pelo menos 12 pilares.");

            var center = VaelMoraLayout.Center;
            for (int deg = 0; deg < 360; deg += 30)
            {
                float rad = deg * Mathf.Deg2Rad;
                foreach (float r in new[] { 0f, 6f, 12f, 14.5f })
                {
                    float h = VaelMoraWorldBuilder.TerrainHeight(center.X + Mathf.Cos(rad) * r, center.Z + Mathf.Sin(rad) * r);
                    Assert.LessOrEqual(h, 0.25f, $"Terreno na ilha central passou acima da plataforma (+0,30 m) em r={r}, ang={deg}°: h={h}");
                }
            }

            foreach (var id in new[] { "vm_debris_09", "vm_debris_11", "vm_debris_12", "vm_debris_13", "vm_debris_14", "vm_debris_16",
                                       "vm_serpent_altar", "vm_serpent_pillar", "vm_serpent_wall_straight", "vm_serpent_wall_corner",
                                       "vm_serpent_skull", "vm_serpent_ribs", "vm_gate_lock_tree", "vm_gate_lock_serpent", "vm_gate_lock_glob" })
                Assert.IsNotNull(VaelMoraMapPlan.GetPiece(id), "Peça não registrada: " + id);

            // Constrói o mundo e garante que a Grande Caverna + piso pavimentado + arcos + god rays + braseiros + selo 3D existem
            var worldRoot = new GameObject("VM_SerpentSanctuaryAudit");
            try
            {
                var w = VaelMoraWorldBuilder.Build(worldRoot.transform);
                var arch = VaelMoraMapDresser.FindDeep(w.SurfaceRoot, "SerpentSanctuary_Architecture");
                Assert.IsNotNull(arch, "Arquitetura pavimentada do Santuário Gigante da Serpente deve existir.");
                Assert.IsNotNull(arch.Find("Sanctuary_HallFloor_Plinth")?.GetComponent<BoxCollider>(), "Piso principal caminhável do salão deve existir.");
                Assert.IsNotNull(arch.Find("Sanctuary_ThroneDais_Plinth")?.GetComponent<BoxCollider>(), "Terraço do trono da Serpente deve existir.");
                Assert.IsNotNull(arch.Find("Sanctuary_ProcessionalCarpet"), "Passadeira processional deve existir.");
                Assert.IsNotNull(arch.Find("Sanctuary_Brazier_9"), "Os 10 braseiros cerimoniais do santuário devem existir.");

                var cavern = arch.Find("SerpentCavern_GreatGrotto");
                Assert.IsNotNull(cavern, "Grande Caverna rochosa envolvendo o Covil da Serpente deve existir.");
                var innerVault = cavern.Find("SerpentCavern_InnerVault");
                var outerMountain = cavern.Find("SerpentCavern_OuterMountain");
                var southFacade = cavern.Find("SerpentCavern_SouthMountainFacade");
                Assert.IsNotNull(innerVault?.GetComponent<MeshFilter>()?.sharedMesh);
                Assert.Greater(innerVault.GetComponent<MeshFilter>().sharedMesh.triangles.Length, 1000, "Abóbada interna da caverna deve ter malha detalhada.");
                Assert.IsNull(innerVault.GetComponent<Collider>(), "Teto/abóbada da caverna não deve bloquear raycasts de câmera ou ProbeGround.");
                Assert.IsNotNull(outerMountain?.GetComponent<MeshFilter>()?.sharedMesh);
                Assert.IsNotNull(southFacade?.GetComponent<MeshFilter>()?.sharedMesh);
                Assert.IsNotNull(cavern.Find("Cavern_SouthPortalArch"), "Arco de pedra esculpida da entrada sul deve existir.");
                Assert.IsNotNull(cavern.Find("Cavern_WestPortalArch"), "Arco de pedra do túnel oeste deve existir.");
                Assert.IsNotNull(cavern.Find("Cavern_GodRays/Cavern_GodRay_0_0"), "Feixes volumétricos da claraboia devem existir.");
                Assert.IsNotNull(cavern.Find("Cavern_GodRays/Cavern_SunbeamDust_FX"), "Partículas de poeira luminosa da claraboia devem existir.");
                Assert.IsNotNull(cavern.Find("Cavern_Stalactites/Stalactite_0"), "Estalactites no teto da caverna devem existir.");
                Assert.IsNotNull(cavern.Find("Cavern_SkylightSpotLight"), "Luz solar direcional da claraboia deve existir.");

                var altarTalk = VaelMoraMapDresser.FindDeep(w.SurfaceRoot, "Altar_Talk");
                Assert.IsNotNull(altarTalk);
                Assert.IsTrue(altarTalk.GetComponentsInChildren<Renderer>(true).Any(r => r.enabled), "Altar_Talk deve possuir visual 3D renderizável (INTERACTABLE_VISUAL_GUARD).");
            }
            finally
            {
                Object.DestroyImmediate(worldRoot);
            }
        }

        [Test]
        public void SerpentCavern_ArrivalTriggersVideoImmediatelyBeforeCombat_AndPlaysOnlyOnce()
        {
            Assert.IsTrue(BossVideoHook.Exists(BossVideoHook.SerpentIntro), "Video_Serpent_Intro.mp4 deve existir em StreamingAssets/Videos/Bosses.");
            var go = new GameObject("VM_SerpentArrivalVideoTest");
            try
            {
                var ctrl = go.AddComponent<VaelMoraSceneRuntimeController>();
                ctrl.AutoInitialize = false;
                var outside = new Vector3(250f, 0f, 60f);
                var insidePortal = new Vector3(VaelMoraLayout.SerpentAltar.X, 0f, VaelMoraLayout.SerpentAltar.Z - 26f);

                Assert.IsFalse(ctrl.ShouldTriggerSerpentArrivalVideo(outside), "Fora da caverna não deve disparar o vídeo da Serpente.");
                Assert.IsTrue(ctrl.ShouldTriggerSerpentArrivalVideo(insidePortal), "Ao entrar na caverna da Serpente deve disparar o vídeo imediatamente (antes do combate).");
                Assert.IsTrue(ctrl.TryTriggerSerpentArrivalIntro(insidePortal), "Primeira entrada na caverna deve disparar o vídeo.");
                Assert.IsTrue(ctrl.Progress.SeenDialogueIds.Contains(VaelMoraSceneRuntimeController.SerpentIntroVideoSeenId));
                Assert.IsNotNull(ctrl.BossVideo);
                Assert.IsTrue(ctrl.BossVideo.Playing, "BossVideoHook deve iniciar reprodução imediata na chegada.");
                Assert.IsFalse(ctrl.TryTriggerSerpentArrivalIntro(insidePortal), "Vídeo de chegada não deve repetir após já ter sido exibido.");
            }
            finally
            {
                var hook = Object.FindFirstObjectByType<BossVideoHook>();
                if (hook != null) Object.DestroyImmediate(hook.gameObject);
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void LandingShip_CrashedShipAnu_AlwaysHasPbrTexturesAndNeverRendersWhite()
        {
            Assert.IsNotNull(Resources.Load<Texture2D>("Textures/KharDun/crashed_ship_anu_albedo"), "crashed_ship_anu_albedo ausente");
            Assert.IsNotNull(Resources.Load<Texture2D>("Textures/KharDun/crashed_ship_anu_normal"), "crashed_ship_anu_normal ausente");
            Assert.IsNotNull(Resources.Load<Texture2D>("Textures/KharDun/crashed_ship_anu_metallic_smoothness"), "crashed_ship_anu_metallic_smoothness ausente");

            var mat = Resources.Load<Material>("Materials/KharDun/Prop_crashed_ship_anu");
            Assert.IsNotNull(mat, "Prop_crashed_ship_anu.mat ausente");
            Assert.IsNotNull(mat.GetTexture("_BaseMap") ?? mat.GetTexture("_MainTex"), "Prop_crashed_ship_anu sem BaseMap");
            Assert.IsNotNull(mat.GetTexture("_BumpMap"), "Prop_crashed_ship_anu sem NormalMap");
            Assert.IsNotNull(mat.GetTexture("_MetallicGlossMap"), "Prop_crashed_ship_anu sem MetallicGlossMap");

            var root = new GameObject("TestShipParent");
            try
            {
                var ship = VaelMoraVisuals.InstantiateSlot("nave_exploracao_pousada", root.transform, out _);
                Assert.IsNotNull(ship, "Slot nave_exploracao_pousada retornou null");
                var renderers = ship.GetComponentsInChildren<Renderer>(true);
                Assert.Greater(renderers.Length, 0, "Nave sem renderers");
                foreach (var r in renderers)
                {
                    foreach (var sm in r.sharedMaterials)
                    {
                        Assert.IsNotNull(sm, $"Material nulo em {r.name}");
                        var tex = (sm.HasProperty("_BaseMap") ? sm.GetTexture("_BaseMap") : null)
                                  ?? (sm.HasProperty("_MainTex") ? sm.GetTexture("_MainTex") : null);
                        Assert.IsNotNull(tex, $"Nave {r.name} renderizaria branca (sem textura)!");
                    }
                }
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }
    }
}
