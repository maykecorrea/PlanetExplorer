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
    }
}
