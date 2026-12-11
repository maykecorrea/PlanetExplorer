using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.ShipAlive;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    public sealed class MotherShipAliveFxTests
    {
        // ---------- cursor sumindo na Nave ----------
        [Test]
        public void Cursor_StaysVisible_AfterLeavingCombat_WhenOverlayHidOsCursor()
        {
            // Saiu do combate (SoftwareCursorDesired=false), o overlay tinha escondido o cursor do SO e não há UI registrada:
            // antes a regra devolvia false e a tela ficava sem cursor nenhum.
            Assert.IsTrue(CelestialManaCursorOverlay.ShouldShowOverlay(false, false, true, CursorLockMode.None, false, false));
        }

        [Test]
        public void Cursor_ModalOrShipDesire_AlwaysShowsOverlay()
        {
            Assert.IsTrue(CelestialManaCursorOverlay.ShouldShowOverlay(false, false, false, CursorLockMode.None, true, false));
            Assert.IsTrue(CelestialManaCursorOverlay.ShouldShowOverlay(false, false, false, CursorLockMode.Locked, false, true));
        }

        [Test]
        public void Cursor_LockedOnPurpose_IsRespected()
        {
            Assert.IsFalse(CelestialManaCursorOverlay.ShouldShowOverlay(false, false, true, CursorLockMode.Locked, false, false));
            Assert.IsFalse(CelestialManaCursorOverlay.ShouldRestoreOsCursor(CursorLockMode.Locked));
            Assert.IsTrue(CelestialManaCursorOverlay.ShouldRestoreOsCursor(CursorLockMode.None));
            Assert.IsTrue(CelestialManaCursorOverlay.ShouldRestoreOsCursor(CursorLockMode.Confined));
        }

        // ---------- qualidade ----------
        [Test]
        public void Tier_LowOnLowSpecOrMobileQuality()
        {
            Assert.AreEqual(ShipAliveTier.Low, ShipAliveKit.ResolveTier(true, 1, 2));
            Assert.AreEqual(ShipAliveTier.Low, ShipAliveKit.ResolveTier(false, 0, 2));
            Assert.AreEqual(ShipAliveTier.High, ShipAliveKit.ResolveTier(false, 1, 2));
            Assert.AreEqual(ShipAliveTier.High, ShipAliveKit.ResolveTier(false, 0, 1));
        }

        // ---------- checkpoint tombado ----------
        [Test]
        public void Checkpoint_LyingDetection()
        {
            Assert.IsTrue(MotherShipAliveFx.IsLyingDown(new Vector3(0.55f, 0.55f, 0.66f)), "medida real do bug (altura no Z)");
            Assert.IsFalse(MotherShipAliveFx.IsLyingDown(new Vector3(0.83f, 1.0f, 0.83f)));
        }

        [Test]
        public void Checkpoint_FixStandsUpright_GroundedAndCentered()
        {
            var socket = new GameObject("Socket_Test");
            socket.transform.position = new Vector3(0f, 0.232f, 12.5f);
            var model = GameObject.CreatePrimitive(PrimitiveType.Cube);
            model.transform.SetParent(socket.transform, false);
            // simula o FBX deitado: altura no eixo Z, base no pivô e topo em -Z
            model.transform.localScale = new Vector3(0.55f, 0.55f, 0.66f);
            model.transform.localPosition = new Vector3(0f, 0.275f, -0.33f);
            Assert.IsTrue(MotherShipAliveFx.FixCheckpointUpright(model, 1.0f));
            var b = model.GetComponent<Renderer>().bounds;
            Assert.AreEqual(1.0f, b.size.y, 0.02f);
            Assert.Greater(b.size.y, b.size.z);
            Assert.AreEqual(0.232f, b.min.y, 0.01f);
            Assert.AreEqual(12.5f, b.center.z, 0.01f);
            Assert.IsFalse(MotherShipAliveFx.FixCheckpointUpright(model, 1.0f), "idempotente");
            Object.DestroyImmediate(socket);
        }

        // ---------- holomapa ----------
        [Test]
        public void Hologram_MapsEveryGalaxyPlanetInsideTheDisc()
        {
            var g = new StarGalaxySystem();
            float maxR = 0f;
            foreach (var p in g.Planets) maxR = Mathf.Max(maxR, new Vector2(p.StarX, p.StarZ).magnitude, Mathf.Abs(p.StarY));
            Assert.GreaterOrEqual(g.Planets.Count, 10);
            foreach (var p in g.Planets)
            {
                var l = StarMapHologramFx.MapStarToLocal(p.StarX, p.StarY, p.StarZ, maxR);
                Assert.LessOrEqual(new Vector2(l.x, l.z).magnitude, StarMapHologramFx.MapRadius + 1e-3f, p.Name);
            }
            Assert.AreEqual("Khar-Dûn", StarMapHologramFx.ShortName("Khar-Dûn (Cap. I)"));
        }

        [Test]
        public void Reactor_UpperCrystalsPulseAfterLower()
        {
            // energia sobe: o pico do cacho de cima vem depois do de baixo
            float bestLower = 0, bestUpper = 0, tLower = 0, tUpper = 0;
            for (float t = 0f; t < 3.0f; t += 0.01f)
            {
                float lo = ReactorEnergyFx.CrystalPulse(t, false), up = ReactorEnergyFx.CrystalPulse(t, true);
                if (lo > bestLower) { bestLower = lo; tLower = t; }
                if (up > bestUpper) { bestUpper = up; tUpper = t; }
            }
            Assert.Greater(tUpper, tLower);
        }

        // ---------- tripulação ----------
        [Test]
        public void Crew_OnlyRecruitedAndNeverTheControlledOne()
        {
            var all = MotherShipCrewStationCatalog.All();
            var vis = MotherShipCrewStationCatalog.SelectVisible(all, s => s.MemberId == "party_valerius" || s.MemberId == "party_dante",
                "grao_arquiteto_lamina", "Models/Characters/Legendaries/Legendary_02_ValeriusKorr", dwarfPresent: false);
            Assert.AreEqual(1, vis.Count);
            Assert.AreEqual("party_dante", vis[0].MemberId);
            var withDwarf = MotherShipCrewStationCatalog.SelectVisible(all, s => false, null, null, dwarfPresent: true);
            Assert.IsTrue(withDwarf.TrueForAll(s => s.IsDwarfFamily));
            Assert.Greater(withDwarf.Count, 0);
        }

        [Test]
        public void Crew_EveryStationResolvesToWalkableSpotAwayFromInteractions()
        {
            var occupied = new Dictionary<MotherShipDeckLevel, List<Vector2>>();
            foreach (var s in MotherShipCrewStationCatalog.All())
            {
                var nav = MotherShipInteriorGridData.GetNavBounds(s.Deck);
                var keep = new List<Vector2>();
                foreach (var so in MotherShipInteriorGridData.GetAllSockets())
                    if (so.Deck == s.Deck && so.Category != "Prop3D" && so.Category != "NPC") keep.Add(new Vector2(so.X, so.Z));
                if (!occupied.TryGetValue(s.Deck, out var others)) occupied[s.Deck] = others = new List<Vector2>();
                Assert.IsTrue(CrewStationResolver.TryResolve(nav, s.DesiredXZ, keep, others, out var xz), s.MemberId);
                Assert.IsTrue(nav.IsWorldPointWalkable(xz.x, xz.y, out _, CrewStationResolver.AgentRadius), s.MemberId);
                foreach (var k in keep) Assert.GreaterOrEqual((k - xz).magnitude, CrewStationResolver.MinClearanceFromInteractables - 1e-3f, s.MemberId);
                Assert.LessOrEqual((xz - s.DesiredXZ).magnitude, 1.6f, s.MemberId);
                if (s.Deck == MotherShipDeckLevel.Level1_Cockpit)
                    Assert.GreaterOrEqual((xz - new Vector2(StarMapHologramFx.TableCenter.x, StarMapHologramFx.TableCenter.z)).magnitude,
                        StarMapHologramFx.CrewExclusionRadius - 1e-3f, s.MemberId + " fora do volume do holomapa");
                others.Add(xz);
                Assert.IsFalse(string.IsNullOrEmpty(s.IdleClip), s.MemberId);
            }
        }

        [Test]
        public void Blockers_CrewAndCheckpoint_BlockHeroButNeverSealPathsOrDoors()
        {
            MotherShipRuntimeBlockers.ClearOwnerPrefix(MotherShipCrewDirector.BlockerOwnerPrefix);
            try
            {
                var occupied = new Dictionary<MotherShipDeckLevel, List<Vector3>>();
                var occ2 = new Dictionary<MotherShipDeckLevel, List<Vector2>>();
                foreach (var s in MotherShipCrewStationCatalog.All())
                {
                    var nav = MotherShipInteriorGridData.GetNavBounds(s.Deck);
                    var keep = new List<Vector2>();
                    foreach (var so in MotherShipInteriorGridData.GetAllSockets())
                        if (so.Deck == s.Deck && so.Category != "Prop3D" && so.Category != "NPC") keep.Add(new Vector2(so.X, so.Z));
                    if (!occ2.TryGetValue(s.Deck, out var others)) occ2[s.Deck] = others = new List<Vector2>();
                    Assert.IsTrue(CrewStationResolver.TryResolve(nav, s.DesiredXZ, keep, others, out var xz), s.MemberId);
                    others.Add(xz);
                    if (!occupied.TryGetValue(s.Deck, out var pts)) occupied[s.Deck] = pts = new List<Vector3>();
                    pts.Add(new Vector3(xz.x, 0f, xz.y));
                }
                foreach (var so in MotherShipInteriorGridData.GetAllSockets())
                    if (so.SocketId == "Socket_L2_ShipCheckpoint")
                        occupied[so.Deck].Add(new Vector3(so.X, 0f, so.Z));

                foreach (var kv in occupied)
                {
                    var nav = MotherShipInteriorGridData.GetNavBounds(kv.Key);
                    CrewStationResolver.ValidatePathsStayOpen(nav, MotherShipCrewDirector.PathSeeds(kv.Key), kv.Value,
                        CrewStationResolver.CheckpointBlockerHalfSize, out int sealedCells, out int seedsLost);
                    Assert.AreEqual(0, sealedCells, "células isoladas no " + kv.Key);
                    Assert.AreEqual(0, seedsLost, "portas/spawns sem acesso no " + kv.Key);
                    // com o bloqueio registrado, o ponto do tripulante deixa de ser caminhável (herói e pet contornam)
                    foreach (var p in kv.Value)
                    {
                        MotherShipRuntimeBlockers.AddWorldDisc(kv.Key, nav.OffsetX, MotherShipCrewDirector.BlockerOwnerPrefix + "test", p.x, p.z, CrewStationResolver.CrewBlockerHalfSize);
                        Assert.IsFalse(nav.IsWorldPointWalkable(p.x, p.z, out _, MotherShipNavigationRules.DefaultAgentRadius), "ponto bloqueado " + p);
                        Assert.IsFalse(nav.IsWorldPointWalkable(p.x + 0.4f, p.z, out _, MotherShipNavigationRules.DefaultAgentRadius), "herói não encosta " + p);
                    }
                }
            }
            finally { MotherShipRuntimeBlockers.ClearOwnerPrefix(MotherShipCrewDirector.BlockerOwnerPrefix); }
            Assert.AreEqual(0, MotherShipRuntimeBlockers.Count(MotherShipDeckLevel.Level2_EngineRoom));
        }

        [Test]
        public void Hologram_IsLargeAndTiltedTowardTheBridgeCamera()
        {
            Assert.GreaterOrEqual(StarMapHologramFx.MapRadius, 1.55f);
            Assert.LessOrEqual(StarMapHologramFx.MapRadius, 1.85f);
            Assert.Greater(StarMapHologramFx.TiltDegrees, 10f);
            Assert.Less(StarMapHologramFx.TiltDegrees, 26f);
            Assert.Greater(StarMapHologramFx.CrewExclusionRadius, StarMapHologramFx.MapRadius);
        }

        [Test]
        public void Hologram_LayoutLabels_NoOverlaps_HidesOnlyInnerNonCurrent()
        {
            var pos = new List<Vector3> {
                new Vector3(0.1f, 0f, 0.05f),
                new Vector3(1.2f, 0.1f, 0.2f),
                new Vector3(1.15f, 0f, 0.35f),
                new Vector3(-1.3f, 0f, 0.4f),
                new Vector3(0.2f, 0f, -1.4f),
            };
            var cur = new List<bool> { true, false, false, false, false };
            var names = new List<string> { "Terra Nova", "Aetherion", "Oceania Prime", "Santuario", "Fenda" };
            StarMapHologramFx.LayoutLabels(pos, cur, names, 1.7f, out var lab, out var vis);
            Assert.IsTrue(vis[0], "planeta atual sempre visível");
            Assert.IsFalse(vis[0] && false);
            int shown = 0;
            for (int i = 0; i < pos.Count; i++)
            {
                float r = new Vector2(pos[i].x, pos[i].z).magnitude;
                if (cur[i] || r >= 1.7f * StarMapHologramFx.InnerLabelHideFraction) Assert.IsTrue(vis[i], names[i]);
                else Assert.IsFalse(vis[i], names[i]);
                if (vis[i]) shown++;
            }
            Assert.GreaterOrEqual(shown, 4);
            for (int i = 0; i < pos.Count; i++)
                for (int j = i + 1; j < pos.Count; j++)
                {
                    if (!vis[i] || !vis[j]) continue;
                    Vector3 d = lab[j] - lab[i]; d.y *= 0.45f;
                    Assert.GreaterOrEqual(d.magnitude, StarMapHologramFx.MinLabelSeparation * 0.85f, names[i] + " vs " + names[j]);
                }
        }

        [Test]
        public void Indicators_OnlySmallEmissiveParts()
        {
            Assert.IsTrue(ShipConsolesAndTrimFx.IsIndicatorCandidate(new Vector3(0.2f, 0.1f, 0.05f), true, 1f, "mothership_deck1_cockpit_mat_40"));
            Assert.IsFalse(ShipConsolesAndTrimFx.IsIndicatorCandidate(new Vector3(8f, 0.1f, 0.05f), true, 1f, "x"));
            Assert.IsFalse(ShipConsolesAndTrimFx.IsIndicatorCandidate(new Vector3(0.2f, 0.1f, 0.05f), false, 1f, "x"));
            Assert.IsFalse(ShipConsolesAndTrimFx.IsIndicatorCandidate(new Vector3(0.2f, 0.4f, 0.2f), true, 1f, "mothership_deck2_engineroom_mat_29"));
        }

        [Test]
        public void ShipCheckpoint_PositionedInsideDeck2CameraView_AndHas3DAsset()
        {
            MotherShipSocketDefinition cp = null;
            foreach (var s in MotherShipInteriorGridData.GetAllSockets())
            {
                if (s != null && s.SocketId == "Socket_L2_ShipCheckpoint") { cp = s; break; }
            }
            Assert.IsNotNull(cp, "Socket_L2_ShipCheckpoint ausente em MotherShipInteriorGridData");
            Assert.IsFalse(string.IsNullOrEmpty(cp.ResourcePath), "Checkpoint da Nave precisa de ResourcePath 3D");
            Assert.IsNotNull(Resources.Load<GameObject>(cp.ResourcePath), "Modelo 3D do Checkpoint ausente em Resources/" + cp.ResourcePath);
            // Z <= 10.2m garante que a base do monumento apareça acima da barra de HUD na câmera fixa do Deck 2 (antes Z=12.5 ficava fora da tela/atrás da HUD).
            Assert.LessOrEqual(cp.Z, 10.2f, "Checkpoint muito perto da câmera (Z>10.2 fica escondido atrás da barra de HUD)");
            Assert.GreaterOrEqual(cp.Z, 7.5f, "Checkpoint não deve invadir o Reator/Turbinas");
            Assert.GreaterOrEqual(MotherShipAliveFx.CheckpointUprightHeight, 1.80f);
        }

        [Test]
        public void ShipCheckpoint_FixUpright_NeverTeleportsWhenInitiallyInactive_AndRuntimeRestores3DModel()
        {
            var socket = new GameObject("Socket_TestInactiveCP");
            socket.transform.position = new Vector3(0f, 0.232f, 8.60f);
            var model = GameObject.CreatePrimitive(PrimitiveType.Cube);
            model.transform.SetParent(socket.transform, false);
            model.transform.localScale = new Vector3(0.55f, 0.55f, 0.66f);
            model.transform.localPosition = new Vector3(0f, 0.275f, -0.33f);
            // Simula renderer desabilitado e GO inativo (onde Renderer.bounds retornaria (0,0,0)!)
            model.GetComponent<MeshRenderer>().enabled = false;
            model.SetActive(false);

            var ctrlGo = new GameObject("TestCheckpointRecoveryCtrl");
            try
            {
                Assert.IsTrue(MotherShipAliveFx.FixCheckpointUpright(model, MotherShipAliveFx.CheckpointUprightHeight));
                Assert.IsTrue(model.activeSelf, "FixCheckpointUpright deve reativar o modelo 3D.");
                Assert.IsTrue(model.GetComponent<MeshRenderer>().enabled, "FixCheckpointUpright deve reabilitar MeshRenderer.");
                Assert.IsTrue(MotherShipAliveFx.TryComputeWorldBounds(model, out var b));
                Assert.AreEqual(MotherShipAliveFx.CheckpointUprightHeight, b.size.y, 0.03f, "Altura final deve ser 1.85m.");
                Assert.AreEqual(0.232f, b.min.y, 0.02f, "Base deve apoiar exatamente no chão do Deck 2.");
                Assert.AreEqual(8.60f, b.center.z, 0.05f, "Checkpoint jamais pode teleportar para fora do socket (ex.: Z=18.4 atrás da câmera).");
                Assert.IsFalse(MotherShipAliveFx.FixCheckpointUpright(model, MotherShipAliveFx.CheckpointUprightHeight), "Chamada repetida deve ser idempotente.");

                // Testa recuperação completa pelo MotherShipInteriorRuntimeController quando o modelo 3D sumiu
                var ctrl = ctrlGo.AddComponent<MotherShipInteriorRuntimeController>();
                ctrl.EnsureShipCheckpointVisualReady();
                var recoveredSocket = GameObject.Find("Socket_L2_ShipCheckpoint");
                var recoveredModel = GameObject.Find(MotherShipAliveFx.CheckpointModelName);
                Assert.IsNotNull(recoveredSocket, "EnsureShipCheckpointVisualReady deve garantir Socket_L2_ShipCheckpoint ativo.");
                Assert.IsNotNull(recoveredModel, "EnsureShipCheckpointVisualReady deve restaurar Socket_L2_ShipCheckpoint_Model3D.");
                Assert.IsTrue(MotherShipAliveFx.TryComputeWorldBounds(recoveredModel, out var rb));
                Assert.GreaterOrEqual(rb.size.y, 1.70f, "Checkpoint restaurado deve ter altura visível (~1.85m).");
                Assert.AreEqual(8.60f, rb.center.z, 0.15f, "Checkpoint restaurado deve estar centralizado em Z=8.60 acima da HUD.");
                Assert.AreEqual(0.232f, rb.min.y, 0.05f, "Checkpoint restaurado deve ficar apoiado no piso do Deck 2.");
            }
            finally
            {
                var createdSock = GameObject.Find("Socket_L2_ShipCheckpoint");
                if (createdSock != null) Object.DestroyImmediate(createdSock);
                Object.DestroyImmediate(ctrlGo);
                Object.DestroyImmediate(socket);
            }
        }

        [Test]
        public void ShipCheckpoint_OrbEnergyFx_AlignsConcentricallyWithAetherSphereCenter()
        {
            // Verifica que o centro do efeito da orb (aura + anéis + luz) coincide com o centro geométrico da esfera Aether do FBX (~82,87% da altura), não mais deslocado abaixo em 72%.
            Vector3 baseCenter = new Vector3(0f, 0.232f, 8.60f);
            float h = MotherShipAliveFx.CheckpointUprightHeight;
            Vector3 orbPos = MotherShipAliveFx.ResolveCheckpointOrbWorldPosition(null, baseCenter, h, out float auraDiam);
            float expectedY = baseCenter.y + h * MotherShipAliveFx.CheckpointOrbHeightFraction;
            Assert.AreEqual(expectedY, orbPos.y, 0.005f, "Orb FX deve alinhar no centro vertical real da esfera Aether do monólito.");
            Assert.Greater(orbPos.y, baseCenter.y + h * 0.80f, "Orb FX não pode ficar deslocado abaixo da esfera do FBX (era 0.72×H).");
            Assert.GreaterOrEqual(auraDiam, h * 0.31f, "Casca de energia deve envolver toda a esfera Aether (0.2924×H) sem cortar.");

            // Verifica também a medição dinâmica direta quando há um submesh legível com material Aether
            var mockRoot = new GameObject("MockCheckpointAether");
            var mockOrb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Material aetherMat = null;
            try
            {
                mockOrb.transform.SetParent(mockRoot.transform, false);
                Vector3 customCenter = new Vector3(0f, baseCenter.y + 1.54f, 8.60f);
                mockOrb.transform.position = customCenter;
                mockOrb.transform.localScale = Vector3.one * 0.54f;
                var mr = mockOrb.GetComponent<MeshRenderer>();
                var shader = mr.sharedMaterial != null ? mr.sharedMaterial.shader : (Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard") ?? Shader.Find("Sprites/Default"));
                aetherMat = new Material(shader) { name = "PD_ShipCP_MAT Aether | radiant teal" };
                mr.sharedMaterial = aetherMat;

                Vector3 dynamicPos = MotherShipAliveFx.ResolveCheckpointOrbWorldPosition(mockRoot, baseCenter, h, out float dynamicDiam);
                Assert.AreEqual(customCenter.y, dynamicPos.y, 0.01f, "Resolução dinâmica deve centralizar exatamente no submesh Aether.");
                Assert.Greater(dynamicDiam, 0.54f * 1.08f, "Casca dinâmica deve envolver a esfera medida com folga concêntrica.");
            }
            finally
            {
                if (aetherMat != null) Object.DestroyImmediate(aetherMat);
                Object.DestroyImmediate(mockRoot);
            }
        }

        [Test]
        public void ProceduralMeshes_HaveWhiteVertexColors_ForD3D11Safety()
        {
            var meshes = new[]
            {
                ShipAliveKit.FlatQuad(2f, 2f, "TQuad"),
                ShipAliveKit.UprightQuad(1f, 1f, "TUQuad"),
                ShipAliveKit.Cylinder(0.2f, 0.8f, 1.0f, 16, "TCyl"),
                ShipAliveKit.Octahedron(0.1f, "TOct"),
                ShipAliveKit.Sphere()
            };
            foreach (var m in meshes)
            {
                Assert.IsNotNull(m);
                Assert.AreEqual(m.vertexCount, m.colors32.Length, m.name + " precisa de stream COLOR completo");
                Assert.AreEqual(255, m.colors32[0].r, m.name);
                Assert.AreEqual(255, m.colors32[0].g, m.name);
                Assert.AreEqual(255, m.colors32[0].b, m.name);
                Assert.AreEqual(255, m.colors32[0].a, m.name);
            }
        }

        [Test]
        public void SpaceWindow_MatchesOnlyBridgeGlassMaterials_AndProjectsCentered()
        {
            Assert.IsTrue(BridgeSpaceWindowVideoFx.IsSpaceWindowMaterialName("mothership_deck1_cockpit_mat_01"));
            Assert.IsTrue(BridgeSpaceWindowVideoFx.IsSpaceWindowMaterialName("mothership_deck1_cockpit_mat_01 (Instance)"));
            Assert.IsTrue(BridgeSpaceWindowVideoFx.IsSpaceWindowMaterialName("mothership_deck1_cockpit_mat_36"));
            Assert.IsFalse(BridgeSpaceWindowVideoFx.IsSpaceWindowMaterialName("mothership_deck1_cockpit_mat_00"));
            Assert.IsFalse(BridgeSpaceWindowVideoFx.IsSpaceWindowMaterialName("mothership_deck2_engineroom_mat_01"));

            // Janela voltada para a câmera da Ponte em (-31.4, 2, 9): esquerda = +X (-26), direita = -X (-34)
            var pts = new List<Vector3>
            {
                new Vector3(-26f, 1f, -4f),
                new Vector3(-34f, 1f, -4f),
                new Vector3(-26f, 4f, -4f),
                new Vector3(-34f, 4f, -4f),
            };
            BridgeSpaceWindowVideoFx.ComputeWindowProjectionBasis(
                pts, new Vector3(-31.4f, 2f, 9f), 16f / 9f,
                out var origin, out var rightScaled, out var upScaled);

            Assert.AreEqual(-30f, origin.x, 0.05f);
            Assert.AreEqual(2.5f, origin.y, 0.05f);
            // Ponto na borda direita da tela (-34) deve ter U > 0.5; topo (y=4) deve ter V > 0.5
            float uRight = Vector3.Dot(new Vector3(-34f, 2.5f, -4f) - origin, rightScaled) * 0.5f + 0.5f;
            float uLeft = Vector3.Dot(new Vector3(-26f, 2.5f, -4f) - origin, rightScaled) * 0.5f + 0.5f;
            float vTop = Vector3.Dot(new Vector3(-30f, 4f, -4f) - origin, upScaled) * 0.5f + 0.5f;
            Assert.Greater(uRight, 0.8f);
            Assert.Less(uLeft, 0.2f);
            Assert.Greater(vTop, 0.7f);
        }

        [Test]
        public void Hologram_BuildsAllTexturedPlanets_Rings_Moons_Hyperlanes_AndTicksCleanly()
        {
            var host = new GameObject("TestDeck1HoloHost");
            try
            {
                // Mesmo com galaxy == null deve popular todos os 11 planetas oficiais com texturas 2K
                var holo = new StarMapHologramFx(host.transform, galaxy: null, ShipAliveTier.High);
                Assert.IsNotNull(holo.Root);
                Assert.GreaterOrEqual(holo.Planets.Count, 11, "Holograma AAA deve exibir todos os planetas da galáxia.");
                Assert.AreEqual(holo.Planets.Count, holo.TexturedPlanetCount, "Cada planeta do holograma deve carregar sua textura 2K em Resources/Textures/Planets.");
                Assert.GreaterOrEqual(holo.RingedPlanetCount, 3, "Planetas cristalinos/áridos/gigantes devem exibir anéis estilo Saturno.");
                Assert.GreaterOrEqual(holo.MoonCount, 4, "Planetas maiores e o planeta atual devem exibir luas orbitais.");
                Assert.GreaterOrEqual(holo.HyperlaneCount, 2, "Rotas de dobra parabólicas (hyperlanes) devem conectar o planeta atual.");

                // Verifica objetos centrais (estrela, coroa, anel de acreção, retículo de bússola)
                Assert.IsNotNull(holo.Root.transform.Find("Holo_Tilt/Holo_Spin/Holo_CoreStar"));
                Assert.IsNotNull(holo.Root.transform.Find("Holo_Tilt/Holo_Spin/Holo_CoreCorona"));
                Assert.IsNotNull(holo.Root.transform.Find("Holo_Tilt/Holo_Spin/Holo_CoreAccretionRing"));
                Assert.IsNotNull(holo.Root.transform.Find("Holo_Tilt/Holo_Spin/Holo_CompassTick_0"));

                // Verifica rotação própria dos planetas e órbita das luas em Tick
                Quaternion rotBefore = holo.Planets[0].Body.localRotation;
                Assert.DoesNotThrow(() => holo.Tick(1.25f, new Vector3(-31.4f, 2.0f, 9.0f)));
                Quaternion rotAfter = holo.Planets[0].Body.localRotation;
                Assert.Greater(Quaternion.Angle(rotBefore, rotAfter), 1f, "Planetas do holograma devem girar em torno do próprio eixo.");
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void SpaceWindow_ResolvesLoopingCosmosVideoCandidates_AndShaderSupportsGoldTrimMask()
        {
            var candidates = BridgeSpaceWindowVideoFx.ResolveVideoCandidates(Application.streamingAssetsPath);
            Assert.GreaterOrEqual(candidates.Count, 2,
                "Deve resolver mothership_bridge_space_bg.mp4 (URI + caminho bruto) e fallback loading_cosmic_map.mp4 em StreamingAssets.");
            Assert.IsTrue(candidates[0].Contains("mothership_bridge_space_bg.mp4"),
                "Vídeo principal do cosmos da Ponte deve ser o primeiro candidato.");

            var sh = ShipAliveKit.LoadShader(ShipAliveKit.SpaceWindowShaderPath, "PlanetDiscover/ShipAlive/SpaceWindow");
            Assert.IsNotNull(sh, "Shader PlanetDiscover/ShipAlive/SpaceWindow precisa existir em Resources.");
            var mat = new Material(sh);
            try
            {
                Assert.IsTrue(mat.HasProperty("_VideoTex"));
                Assert.IsTrue(mat.HasProperty("_VideoBlend"));
                Assert.IsTrue(mat.HasProperty("_PreserveGoldTrim"));
                Assert.IsTrue(mat.HasProperty("_StarOverlay"));
            }
            finally
            {
                Object.DestroyImmediate(mat);
            }
        }
    }
}
