using System;
using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.UI;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Regressões da rodada de correções visuais (05/12): colisão da parede da Nave-Mãe (herói + pet), pedestal da
    /// Seleção de Classe, moldura/largura do modal de item.
    /// </summary>
    public class FixVisual0512Tests
    {
        private static readonly (MotherShipDeckLevel deck, string res)[] Decks =
        {
            (MotherShipDeckLevel.Level1_Cockpit, "Models/Ship/mothership_deck1_cockpit"),
            (MotherShipDeckLevel.Level2_EngineRoom, "Models/Ship/mothership_deck2_engineroom"),
            (MotherShipDeckLevel.Level3_CrewQuarters, "Models/Ship/mothership_deck3_quarters"),
        };

        private static GameObject SpawnRoomWithColliders(MotherShipDeckLevel deck, string res)
        {
            var prefab = Resources.Load<GameObject>(res);
            Assert.IsNotNull(prefab, "Sala 3D ausente: " + res);
            var nav = MotherShipInteriorGridData.GetNavBounds(deck);
            var inst = UnityEngine.Object.Instantiate(prefab);
            inst.transform.position = new Vector3(nav.OffsetX, 0f, 0f);
            inst.transform.rotation = Quaternion.identity;
            foreach (var mf in inst.GetComponentsInChildren<MeshFilter>(true))
                if (mf.sharedMesh != null && mf.gameObject.GetComponent<Collider>() == null)
                    mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
            Physics.SyncTransforms();
            return inst;
        }

        private static bool Overlaps(Vector3 world, float floorY)
        {
            Vector3 a = new Vector3(world.x, floorY + 0.30f + 0.30f, world.z);
            Vector3 b = new Vector3(world.x, floorY + 1.60f, world.z);
            return Physics.CheckCapsule(a, b, 0.30f, ~0, QueryTriggerInteraction.Ignore);
        }

        private static float RealFloorY(Vector3 world, float navY)
        {
            return Physics.Raycast(new Vector3(world.x, navY + 1.3f, world.z), Vector3.down, out var h, 2.2f, ~0, QueryTriggerInteraction.Ignore)
                ? h.point.y : navY;
        }

        private static void EquipPastor(GameSession session)
        {
            var hero = session.PlayerSquad[0];
            EquipmentManager.UnequipSlot(hero, EquipmentSlot.Pet, session.Inventory, out _);
            Assert.IsTrue(EquipmentManager.EquipItem(hero, "pet_partoralemao", session.Inventory, out _));
        }

        [Test]
        public void MotherShipWalkMask_ExistsForAllDecks_AndHeroSpawnsAndElevatorsAreWalkable()
        {
            foreach (var d in Decks)
            {
                var mask = MotherShipWalkMasks.Get(d.deck);
                Assert.IsNotNull(mask, $"Máscara de caminhada assada ausente para {d.deck}. Rode Tools/Planet Discover/Nave-Mãe/Assar máscara.");
                Assert.Greater(mask.CountWalkable(), 3000, $"Máscara de {d.deck} praticamente vazia.");
                var nav = MotherShipInteriorGridData.GetNavBounds(d.deck);
                foreach (var s in MotherShipInteriorGridData.GetAllSockets())
                {
                    if (s.Deck != d.deck) continue;
                    if (s.Category != "Spawn" && s.Category != "Elevator") continue;
                    Assert.IsTrue(MotherShipNavigationRules.ResolveClickDestinationWalkable(nav, s.X, s.Z,
                            MotherShipNavigationRules.DefaultAgentRadius, out _, out _, out _),
                        $"{s.SocketId} deve ter ponto caminhável por perto.");
                }
            }
        }

        [Test]
        public void MotherShipHero_RandomWalksAlongEveryWall_NeverEnterSolidGeometry_AllDecks()
        {
            foreach (var d in Decks)
            {
                var room = SpawnRoomWithColliders(d.deck, d.res);
                try
                {
                    var nav = MotherShipInteriorGridData.GetNavBounds(d.deck);
                    var rng = new System.Random(1234 + (int)d.deck);
                    int checkedPoints = 0, violations = 0;
                    string firstBad = null;
                    for (int walk = 0; walk < 24; walk++)
                    {
                        // começa num ponto caminhável conhecido: o spawn do deck
                        Vector3 start = default;
                        foreach (var s in MotherShipInteriorGridData.GetAllSockets())
                            if (s.Deck == d.deck && s.Category == "Spawn") start = new Vector3(s.X, 0f, s.Z);
                        Assert.IsTrue(MotherShipNavigationRules.ResolveClickDestinationWalkable(nav, start.x, start.z,
                            MotherShipNavigationRules.DefaultAgentRadius, out float cx, out float cz, out _));
                        float px = cx, pz = cz;
                        float ang = (float)(rng.NextDouble() * Math.PI * 2);
                        for (int i = 0; i < 700; i++)
                        {
                            if (i % 40 == 0) ang = (float)(rng.NextDouble() * Math.PI * 2);   // empurra contra paredes em várias direções
                            float dx = Mathf.Cos(ang) * 0.12f, dz = Mathf.Sin(ang) * 0.12f;
                            if (MotherShipNavigationRules.ComputeSmartSlideStep(nav, px, pz, dx, dz,
                                    MotherShipNavigationRules.DefaultAgentRadius, out float nx, out float nz, out float navY))
                            { px = nx; pz = nz; }
                            var w = new Vector3(px, 0f, pz);
                            float fy = RealFloorY(w, nav.ResolveFloorY(px - nav.OffsetX, pz));
                            checkedPoints++;
                            if (Overlaps(w, fy)) { violations++; firstBad ??= $"{d.deck} local=({px - nav.OffsetX:0.00},{pz:0.00})"; }
                        }
                    }
                    Assert.AreEqual(0, violations, $"Herói entrou em geometria sólida em {violations}/{checkedPoints} pontos. Primeiro: {firstBad}");
                }
                finally { UnityEngine.Object.DestroyImmediate(room); }
            }
        }

        [Test]
        public void MotherShipPet_FollowsHeroPushedIntoEveryWall_NeverLeavesWalkableArea_AllDecks()
        {
            foreach (var d in Decks)
            {
                var nav = MotherShipInteriorGridData.GetNavBounds(d.deck);
                var hostGo = new GameObject("TestPetHost");
                var heroGo = new GameObject("TestPetHero");
                try
                {
                    var session = new GameSession(7771);
                    EquipPastor(session);
                    var pets = hostGo.AddComponent<PetCompanionController>();
                    pets.EnsureRoot(hostGo.transform);
                    pets.WalkableConstraint = p => nav.IsWorldPointWalkable(p.x, p.z, out _, MotherShipNavigationRules.DefaultAgentRadius);

                    Vector3 start = default;
                    foreach (var s in MotherShipInteriorGridData.GetAllSockets())
                        if (s.Deck == d.deck && s.Category == "Spawn") start = new Vector3(s.X, 0f, s.Z);
                    Assert.IsTrue(MotherShipNavigationRules.ResolveClickDestinationWalkable(nav, start.x, start.z,
                        MotherShipNavigationRules.DefaultAgentRadius, out float cx, out float cz, out _));
                    float px = cx, pz = cz;
                    heroGo.transform.position = new Vector3(px, 0.2f, pz);
                    const float dt = 1f / 30f;
                    pets.UpdateLiveForActor(session, heroGo.transform, _ => 0.2f, dt, visible: true);
                    pets.NotifyHeroTeleported();

                    var rng = new System.Random(99 + (int)d.deck);
                    float ang = 0f; int petOutside = 0, samples = 0; string firstBad = null;
                    for (int i = 0; i < 2400; i++)
                    {
                        if (i % 60 == 0) ang = (float)(rng.NextDouble() * Math.PI * 2);
                        float dx = Mathf.Cos(ang) * 6.2f * dt, dz = Mathf.Sin(ang) * 6.2f * dt;   // corrida do herói
                        if (MotherShipNavigationRules.ComputeSmartSlideStep(nav, px, pz, dx, dz,
                                MotherShipNavigationRules.DefaultAgentRadius, out float nx, out float nz, out _))
                        {
                            var fwd = new Vector3(nx - px, 0f, nz - pz);
                            px = nx; pz = nz;
                            heroGo.transform.position = new Vector3(px, 0.2f, pz);
                            if (fwd.sqrMagnitude > 1e-8f) heroGo.transform.rotation = Quaternion.LookRotation(fwd.normalized, Vector3.up);
                        }
                        pets.UpdateLiveForActor(session, heroGo.transform, _ => 0.2f, dt, visible: true);
                        if (pets.ActivePetObject == null) continue;
                        var pp = pets.ActivePetObject.transform.position;
                        samples++;
                        if (!nav.IsWorldPointWalkable(pp.x, pp.z, out _, MotherShipNavigationRules.DefaultAgentRadius))
                        { petOutside++; firstBad ??= $"{d.deck} pet=({pp.x - nav.OffsetX:0.00},{pp.z:0.00}) hero=({px - nav.OffsetX:0.00},{pz:0.00})"; }
                    }
                    Assert.Greater(samples, 2000);
                    Assert.AreEqual(0, petOutside, $"Pet saiu da área caminhável (atravessou parede) em {petOutside}/{samples} quadros. Primeiro: {firstBad}");
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(heroGo);
                    UnityEngine.Object.DestroyImmediate(hostGo);
                }
            }
        }

        /// <summary>Quanto o ponto está "dentro" da zona bloqueada da máscara (distância ao ponto caminhável mais próximo).
        /// A máscara é erodida 0,35 m: profundidade d ⇒ a geometria sólida real está a ≈ 0,35 − d do ponto.</summary>
        private static float DepthInsideBlocked(MotherShipDeckNavBounds nav, Vector3 q)
        {
            Func<float, float, bool> w = (x, z) => nav.IsWorldPointWalkable(x, z, out _, MotherShipNavigationRules.DefaultAgentRadius);
            if (w(q.x, q.z)) return 0f;
            for (int ring = 1; ring <= 20; ring++)
            {
                float r = ring * 0.03f;
                for (int k = 0; k < 24; k++)
                {
                    float a = k * Mathf.PI * 2f / 24f;
                    if (w(q.x + Mathf.Cos(a) * r, q.z + Mathf.Sin(a) * r)) return r;
                }
            }
            return 0.6f;
        }

        [Test]
        public void MotherShipPet_Deck3CaptainDoorCorridor_BodyNeverClipsWalls_MovesSmoothly()
        {
            // Hero percorre o corredor rente à fileira de portas das cabines (Captain's Quarters em local x=-3.8, z=3.0),
            // para, volta e faz curvas. O corpo inteiro do pet (focinho/rabo) nunca pode estar a menos de ~5 cm da
            // geometria sólida, nunca pode ter teleporte, giro brusco nem sobrepor o herói.
            var nav = MotherShipInteriorGridData.GetNavBounds(MotherShipDeckLevel.Level3_CrewQuarters);
            var hostGo = new GameObject("TestPetHost3");
            var heroGo = new GameObject("TestPetHero3");
            try
            {
                var session = new GameSession(7771);
                EquipPastor(session);
                var pets = hostGo.AddComponent<PetCompanionController>();
                pets.EnsureRoot(hostGo.transform);
                pets.WalkableConstraint = p => nav.IsWorldPointWalkable(p.x, p.z, out _, MotherShipNavigationRules.DefaultAgentRadius);
                float half = PetCompanionController.FootprintHalfLength(PetCompanionController.Roster[0]);

                // waypoints locais (x,z): encosta nas portas, anda ao longo delas, volta e atravessa o corredor
                var way = new[] { new Vector2(-3.4f, 6.5f), new Vector2(-3.4f, 3.0f), new Vector2(-3.4f, -1.5f), new Vector2(-3.4f, 3.0f), new Vector2(-1.0f, 3.0f), new Vector2(-3.4f, 3.0f), new Vector2(-3.4f, 6.5f) };
                float px = way[0].x + nav.OffsetX, pz = way[0].y;
                Assert.IsTrue(MotherShipNavigationRules.ResolveClickDestinationWalkable(nav, px, pz, MotherShipNavigationRules.DefaultAgentRadius, out px, out pz, out _));
                heroGo.transform.position = new Vector3(px, 0.2f, pz);
                const float dt = 1f / 30f;
                pets.UpdateLiveForActor(session, heroGo.transform, _ => 0.2f, dt, visible: true);
                pets.NotifyHeroTeleported();

                int wi = 1, bad = 0, frames = 0, overlapHero = 0, farAtStop = 0; float worstFar = 0f; float maxStep = 0f, maxYawRate = 0f, maxDepth = 0f; string firstBad = null;
                Vector3 prev = Vector3.zero; float prevYaw = 0f; bool havePrev = false; int stopFrames = 0;
                for (int i = 0; i < 2600 && wi < way.Length; i++)
                {
                    Vector2 goal = way[wi];
                    Vector2 cur = new Vector2(px - nav.OffsetX, pz);
                    Vector2 to = goal - cur;
                    if (to.magnitude < 0.12f)
                    {
                        if (stopFrames == 44) { float dd = Vector2.Distance(new Vector2(prev.x, prev.z), new Vector2(px, pz)); worstFar = Mathf.Max(worstFar, dd); if (dd > 4.5f) farAtStop++; }
                        if (stopFrames++ < 45) goto Tick;   // para ~1,5 s (como ao usar [F])
                        stopFrames = 0; wi++; continue;
                    }
                    Vector2 step = to.normalized * 4.2f * dt;
                    if (MotherShipNavigationRules.ComputeSmartSlideStep(nav, px, pz, step.x, step.y, MotherShipNavigationRules.DefaultAgentRadius, out float nx, out float nz, out _))
                    {
                        var fwd = new Vector3(nx - px, 0f, nz - pz); px = nx; pz = nz;
                        heroGo.transform.position = new Vector3(px, 0.2f, pz);
                        if (fwd.sqrMagnitude > 1e-8f) heroGo.transform.rotation = Quaternion.LookRotation(fwd.normalized, Vector3.up);
                    }
                Tick:
                    pets.UpdateLiveForActor(session, heroGo.transform, _ => 0.2f, dt, visible: true);
                    var po = pets.ActivePetObject.transform; var pp = po.position; float yaw = po.eulerAngles.y;
                    frames++;
                    float r = yaw * Mathf.Deg2Rad; var f = new Vector3(Mathf.Sin(r), 0f, Mathf.Cos(r)) * half;
                    float depth = Mathf.Max(DepthInsideBlocked(nav, pp), Mathf.Max(DepthInsideBlocked(nav, pp + f), DepthInsideBlocked(nav, pp - f)));
                    maxDepth = Mathf.Max(maxDepth, depth);
                    if (depth > 0.30f) { bad++; firstBad ??= $"frame {i} pet=({pp.x - nav.OffsetX:0.00},{pp.z:0.00}) yaw={yaw:0} depth={depth:0.00}"; }
                    if (Vector2.Distance(new Vector2(pp.x, pp.z), new Vector2(px, pz)) < 0.45f) overlapHero++;
                    if (havePrev)
                    {
                        maxStep = Mathf.Max(maxStep, Vector3.Distance(pp, prev));
                        if (i > 5) maxYawRate = Mathf.Max(maxYawRate, Mathf.Abs(Mathf.DeltaAngle(prevYaw, yaw)) / dt);
                    }
                    prev = pp; prevYaw = yaw; havePrev = true;
                }
                Assert.Greater(frames, 300);
                Assert.AreEqual(0, bad, $"Corpo do pet dentro de parede/porta em {bad}/{frames} quadros (prof. máx {maxDepth:0.00} m). Primeiro: {firstBad}");
                Assert.AreEqual(0, farAtStop, $"Pet ficou travado/longe do herói ao parar (pior {worstFar:0.0} m).");
                Assert.AreEqual(0, overlapHero, "Pet sobrepôs o herói.");
                Assert.Less(maxStep, 9.5f * dt + 0.05f, "Pet teleportou/deslizou rápido demais num quadro.");
                Assert.Less(maxYawRate, 720f, "Giro do pet brusco demais (>720°/s).");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(heroGo);
                UnityEngine.Object.DestroyImmediate(hostGo);
            }
        }

        [Test]
        public void PetCompanion_PickSteerDirection_GoesAroundObstacleInsteadOfStopping()
        {
            // Bloco sólido à frente (x∈[-0.5,0.5], z∈[1,2]); quer ir para +Z — deve desviar para um dos lados, nunca entrar.
            Func<Vector3, float, bool> body = (p, yaw) => !(p.x > -0.5f && p.x < 0.5f && p.z > 1f && p.z < 2f);
            float bias = 0f;
            var d = PetCompanionController.PickSteerDirection(body, new Vector3(0f, 0f, 0.3f), Vector3.forward, 1.2f, ref bias, out float off);
            Assert.Greater(d.magnitude, 0.9f);
            Assert.Greater(Mathf.Abs(off), 20f, "Devia desviar do bloco.");
            Assert.AreNotEqual(0f, bias);
            var free = PetCompanionController.PickSteerDirection(body, new Vector3(3f, 0f, 0f), Vector3.forward, 1.2f, ref bias, out float off2);
            Assert.AreEqual(0f, off2);
            Assert.AreEqual(Vector3.forward, free);
            var boxed = PetCompanionController.PickSteerDirection((p, y) => false, Vector3.zero, Vector3.forward, 1f, ref bias, out _);
            Assert.AreEqual(Vector3.zero, boxed);
        }

        [Test]
        public void PetCompanion_WithoutConstraint_StillWalksIntoWall_ProvingTheConstraintIsWhatFixesIt()
        {
            // Controle negativo: sem WalkableConstraint (mundo aberto) o desvio lateral continua livre -> o pet vai
            // para o lado do herói mesmo "dentro" de uma parede imaginária em x=0. Com a restrição, nunca.
            var session = new GameSession(7771);
            EquipPastor(session);
            Func<Vector3, bool> leftOfWall = p => p.x <= 0f;
            Func<Vector3, bool> rightOfWall = p => p.x >= 0f;   // parede espelhada: o desvio lateral cai em uma das duas
            int insideWall = RunPetAlongImaginaryWall(session, null, leftOfWall, -0.35f)
                             + RunPetAlongImaginaryWall(session, null, rightOfWall, 0.35f);
            int insideWallConstrained = RunPetAlongImaginaryWall(session, leftOfWall, leftOfWall, -0.35f)
                                        + RunPetAlongImaginaryWall(session, rightOfWall, rightOfWall, 0.35f);
            Assert.Greater(insideWall, 50, "Controle: sem restrição o pet deveria atravessar a parede imaginária.");
            Assert.AreEqual(0, insideWallConstrained, "Com restrição o pet nunca pode passar da parede.");
        }

        private static int RunPetAlongImaginaryWall(GameSession session, Func<Vector3, bool> constraint, Func<Vector3, bool> leftOfWall, float heroX)
        {
            var hostGo = new GameObject("TestPetHost2");
            var heroGo = new GameObject("TestPetHero2");
            try
            {
                var pets = hostGo.AddComponent<PetCompanionController>();
                pets.EnsureRoot(hostGo.transform);
                pets.WalkableConstraint = constraint;
                // herói colado à "parede" x=0 (centro em x=-0.35), andando para -Z com o pet com desvio lateral +0.75 (direita = -X? depende do forward)
                heroGo.transform.position = new Vector3(heroX, 0f, 0f);
                heroGo.transform.rotation = Quaternion.LookRotation(Vector3.back, Vector3.up);
                const float dt = 1f / 30f;
                pets.UpdateLiveForActor(session, heroGo.transform, _ => 0f, dt, visible: true);
                pets.NotifyHeroTeleported();
                int inside = 0;
                for (int i = 0; i < 400; i++)
                {
                    heroGo.transform.position += Vector3.back * (4f * dt);
                    pets.UpdateLiveForActor(session, heroGo.transform, _ => 0f, dt, visible: true);
                    var pp = pets.ActivePetObject.transform.position;
                    if (i > 60 && !leftOfWall(pp)) inside++;
                }
                return inside;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(heroGo);
                UnityEngine.Object.DestroyImmediate(hostGo);
            }
        }

        [Test]
        public void PetCompanion_ResolveWalkablePoint_And_ConstrainPetStep_ArePure()
        {
            Func<Vector3, bool> half = p => p.x <= 1f;
            var r = PetCompanionController.ResolveWalkablePoint(half, new Vector3(0f, 0f, 0f), new Vector3(3f, 0f, 0f));
            Assert.AreEqual(1f, r.x, 0.01f);
            Assert.IsTrue(half(r));
            var stepped = PetCompanionController.ConstrainPetStep(half, new Vector3(0.95f, 0f, 0f), new Vector3(0.2f, 0f, 0.1f), out var mask);
            Assert.IsTrue(half(stepped));
            Assert.AreEqual(0f, mask.x, 0.001f, "Deslizou só em Z: componente X da velocidade zerada.");
            Assert.AreEqual(0.1f, stepped.z, 0.001f);
            var free = PetCompanionController.ConstrainPetStep(null, Vector3.zero, Vector3.one, out _);
            Assert.AreEqual(Vector3.one, free);
        }

        [Test]
        public void ClassSelectionStage_PedestalTopDiscCenter_IsExactlyAtHeroFeet_AndDiscIsWiderThanHero()
        {
            // Centro do disco superior do pedestal (fração do topo do RT) == FeetViewportFromTop
            float topCenter = (SplitCharacterModalPanel.ProfessionStagePedestalTopPct
                               + SplitCharacterModalPanel.ProfessionPedestalTexTopCenterY * SplitCharacterModalPanel.ProfessionStagePedestalHeightPct) / 100f;
            Assert.AreEqual(Hero3DInspectionStage.FeetViewportFromTop, topCenter, 0.002f);

            // Largura do disco superior (0,60 da textura) vs largura do herói (~0,30 da altura do corpo em pé)
            float discWidthFracOfStage = 0.60f * SplitCharacterModalPanel.ProfessionStagePedestalWidthPct / 100f;
            float heroHeightFracOfStageHeight = Hero3DInspectionStage.FeetViewportFromTop - Hero3DInspectionStage.HeadViewportFromTop;
            float heroWidthFracOfStageWidth = 0.30f * heroHeightFracOfStageHeight / (1024f / 1280f) * (1f); // largura(px)=0,30*altura(px)
            heroWidthFracOfStageWidth = 0.30f * heroHeightFracOfStageHeight * (1280f / 1024f);
            Assert.Greater(discWidthFracOfStage, heroWidthFracOfStageWidth * 1.7f, "O disco do pedestal precisa ser bem mais largo que a postura do herói.");

            // Caixa do palco: mesmo aspecto do RT em qualquer host, dentro do host
            foreach (var host in new[] { new Vector2(640, 560), new Vector2(380, 900), new Vector2(1200, 300), new Vector2(520, 520) })
            {
                var box = SplitCharacterModalPanel.ComputeProfessionStageBox(host.x, host.y);
                Assert.AreEqual(1024f / 1280f, box.width / box.height, 0.001f);
                Assert.LessOrEqual(box.xMax, host.x + 0.01f);
                Assert.GreaterOrEqual(box.x, -0.01f);
                Assert.LessOrEqual(box.yMax, host.y + 0.01f);
            }
        }

        [Test]
        public void ItemContextMenu_WidthAndMaxHeight_AreResponsive_AndNeverExceedScreen()
        {
            Assert.GreaterOrEqual(SplitCharacterModalPanel.ItemContextMenuWidthFor(1920f), 480f);
            Assert.LessOrEqual(SplitCharacterModalPanel.ItemContextMenuWidthFor(1920f), 580f);
            Assert.AreEqual(400f, SplitCharacterModalPanel.ItemContextMenuWidthFor(900f), 0.01f);
            Assert.AreEqual(580f, SplitCharacterModalPanel.ItemContextMenuWidthFor(4000f), 0.01f);
            foreach (float h in new[] { 540f, 720f, 1080f, 1440f })
                Assert.LessOrEqual(SplitCharacterModalPanel.ItemContextMenuMaxHeightFor(h), Mathf.Max(260f, h));
            Assert.Less(SplitCharacterModalPanel.ItemContextMenuMaxHeightFor(1080f), 1080f);
        }

        [Test]
        public void MotherShipDeck3_NoInvisibleWallInCorridor_WalksStraightToFarDoorAndInteracts()
        {
            MotherShipWalkMasks.ClearCache();
            var nav = MotherShipInteriorGridData.GetNavBounds(MotherShipDeckLevel.Level3_CrewQuarters);
            var elevator = MotherShipInteriorGridData.GetAllSockets().Find(s => s.SocketId == "Socket_L3_Elevator");
            Assert.IsNotNull(elevator, "Socket_L3_Elevator deve existir no Deck 3.");

            // Nenhuma parede invisível (chanfro de piso) deve travar a caminhada reta no corredor até a porta do fundo
            float[] lanesLocalX = { -3.0f, -2.42f, -2.0f, -1.5f, -1.0f, 0.0f };
            foreach (float laneX in lanesLocalX)
            {
                float px = nav.OffsetX + laneX;
                float pz = 5.50f;
                Assert.IsTrue(nav.IsWorldPointWalkable(px, pz, out _, MotherShipNavigationRules.DefaultAgentRadius),
                    $"Início da faixa x={laneX:0.00} deve ser caminhável.");
                for (int step = 0; step < 300 && pz > -11.30f; step++)
                {
                    Assert.IsTrue(
                        MotherShipNavigationRules.ComputeSmartSlideStep(
                            nav, px, pz, 0f, -0.09f, MotherShipNavigationRules.DefaultAgentRadius,
                            out float nx, out float nz, out _),
                        $"Parede invisível bloqueando corredor do Deck 3 na faixa x={laneX:0.00} em z={pz:0.00}!");
                    Assert.Less(nz, pz - 0.01f, $"Progresso travado no corredor do Deck 3 em ({nx - nav.OffsetX:0.00}, {nz:0.00}).");
                    px = nx;
                    pz = nz;
                }
                Assert.LessOrEqual(pz, -11.20f, $"Faixa x={laneX:0.00} não alcançou o fundo do corredor (parou em z={pz:0.00}).");
            }

            // Clique/aproximação direta na porta do elevador ao fundo deve resolver colado na porta
            Assert.IsTrue(
                MotherShipNavigationRules.ResolveClickDestinationWalkable(
                    nav, elevator.X, elevator.Z, MotherShipNavigationRules.DefaultAgentRadius,
                    out float appX, out float appZ, out _),
                "Destino de aproximação da porta ao fundo (Socket_L3_Elevator) deve ser caminhável.");
            float distToDoor = Vector2.Distance(new Vector2(appX, appZ), new Vector2(elevator.X, elevator.Z));
            Assert.LessOrEqual(distToDoor, 0.35f,
                $"Ponto caminhável mais próximo da porta ao fundo ficou longe demais ({distToDoor:0.00}m).");

            // Ao chegar junto à porta do fundo, o controlador reconhece Socket_L3_Elevator e interage com [F]
            var camGo = new GameObject("TestDeck3DoorCam");
            var cam = camGo.AddComponent<Camera>();
            var ctrlGo = new GameObject("TestDeck3DoorCtrl");
            var ctrl = ctrlGo.AddComponent<MotherShipInteriorRuntimeController>();
            ctrl.ShipCamera = cam;
            try
            {
                var session = new GameSession();
                session.EnterMotherShipDeck(MotherShipDeckLevel.Level3_CrewQuarters);
                ctrl.InitializeMotherShipRuntime(session, createHud: false);
                Assert.IsNotNull(ctrl.HeroTransform);
                ctrl.HeroTransform.position = new Vector3(appX, ctrl.CurrentHeroGroundY, appZ);
                Assert.IsTrue(ctrl.TryInteractNearestForTest(), "Pressionar [F] diante da porta ao fundo do Deck 3 deve interagir.");
                Assert.AreEqual("Socket_L3_Elevator", ctrl.ActiveNearestInteractableId,
                    "A porta ao fundo do Deck 3 deve ativar Socket_L3_Elevator.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(ctrlGo);
                UnityEngine.Object.DestroyImmediate(camGo);
            }
        }
    }
}
