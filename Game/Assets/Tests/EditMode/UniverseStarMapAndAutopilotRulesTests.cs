using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Core.Cosmos;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>Regras puras do Mapa do Universo holográfico + Piloto Automático da Nave-Mãe (t732u/t729u/t723u).</summary>
    public sealed class UniverseStarMapAndAutopilotRulesTests
    {
        [Test]
        public void WorldToMap_AndBack_RoundTrips_NorthIsUp()
        {
            var p = UniverseStarMapRules.WorldToMap(1200f, 800f, 200f, -100f, 0.02f, 300f, 300f);
            Assert.AreEqual(150f + 1000f * 0.02f, p.X, 0.001f);
            Assert.AreEqual(150f - 900f * 0.02f, p.Y, 0.001f, "+Z (norte) precisa subir no mapa");
            UniverseStarMapRules.MapToWorld(p.X, p.Y, 200f, -100f, 0.02f, 300f, 300f, out float wx, out float wz);
            Assert.AreEqual(1200f, wx, 0.01f);
            Assert.AreEqual(800f, wz, 0.01f);
        }

        [Test]
        public void ZoomAroundCursor_KeepsWorldPointUnderCursor_AndClamps()
        {
            float panX = 0f, panZ = 0f, fit = 0.01f;
            UniverseStarMapRules.MapToWorld(220f, 90f, panX, panZ, fit * 1f, 300f, 300f, out float wx0, out float wz0);
            float z = UniverseStarMapRules.ZoomAroundCursor(1f, 2f, fit, 220f, 90f, 300f, 300f, ref panX, ref panZ);
            Assert.AreEqual(2f, z, 0.0001f);
            UniverseStarMapRules.MapToWorld(220f, 90f, panX, panZ, fit * z, 300f, 300f, out float wx1, out float wz1);
            Assert.AreEqual(wx0, wx1, 0.05f);
            Assert.AreEqual(wz0, wz1, 0.05f);

            Assert.AreEqual(UniverseStarMapRules.MinZoom, UniverseStarMapRules.ClampZoom(0.2f));
            Assert.AreEqual(UniverseStarMapRules.MaxZoom, UniverseStarMapRules.ClampZoom(999f));
            Assert.AreEqual(UniverseStarMapRules.MinZoom, UniverseStarMapRules.ClampZoom(float.NaN));
        }

        [Test]
        public void ClampPan_AtZoomOne_ReturnsToSun_AndLimitsWhenZoomed()
        {
            float px = 5000f, pz = 5000f;
            UniverseStarMapRules.ClampPan(ref px, ref pz, 20000f, 1f);
            Assert.AreEqual(0f, px, 0.001f);
            Assert.AreEqual(0f, pz, 0.001f);

            px = 30000f; pz = 0f;
            UniverseStarMapRules.ClampPan(ref px, ref pz, 20000f, 4f);
            Assert.AreEqual(15000f, px, 0.5f, "Com zoom 4x o pan para em extent*(1-1/zoom)");
        }

        [Test]
        public void FitScale_AndSystemExtent_FrameWholeSystem()
        {
            var pts = new List<CosmicVec3> { new CosmicVec3(3000f, 0f, 4000f), new CosmicVec3(-20000f, 50f, 0f) };
            float ext = UniverseStarMapRules.ComputeSystemExtent(pts, 0.05f);
            Assert.AreEqual(21000f, ext, 0.5f);
            float s = UniverseStarMapRules.ComputeFitScale(ext, 300f, 280f, 10f);
            Assert.AreEqual((140f - 10f) / 21000f, s, 1e-7f, "Usa o menor lado do painel");
        }

        [Test]
        public void HitTest_PicksNearestWithinTouchRadius_OrNone()
        {
            var pts = new List<StarMapPoint> { new StarMapPoint(10f, 10f), new StarMapPoint(30f, 10f), new StarMapPoint(200f, 200f) };
            var radii = new List<float> { 3f, 3f, 12f };
            Assert.AreEqual(1, UniverseStarMapRules.HitTest(pts, radii, 26f, 11f));
            Assert.AreEqual(2, UniverseStarMapRules.HitTest(pts, radii, 214f, 200f), "Planeta grande tem área de toque maior");
            Assert.AreEqual(-1, UniverseStarMapRules.HitTest(pts, radii, 100f, 100f));
        }

        [Test]
        public void ChapterLabel_DistanceAndEta_Formatting()
        {
            Assert.AreEqual("Ferrum-IX", UniverseStarMapRules.SplitChapterLabel("Ferrum-IX (Cap. III)", out string ch));
            Assert.AreEqual("CAP. III", ch);
            Assert.AreEqual("Kharak Duna / Miragem", UniverseStarMapRules.SplitChapterLabel("Kharak Duna / Miragem", out string none));
            Assert.AreEqual("", none);

            Assert.AreEqual("945 m", UniverseStarMapRules.FormatDistance(945.2f, false));
            Assert.AreEqual("7,43 km", UniverseStarMapRules.FormatDistance(7430f, false));
            Assert.AreEqual("7.43 km", UniverseStarMapRules.FormatDistance(7430f, true));

            Assert.AreEqual("8 s", UniverseStarMapRules.FormatEta(7.2f));
            Assert.AreEqual("1 min 26 s", UniverseStarMapRules.FormatEta(86f));
            Assert.AreEqual("12 min", UniverseStarMapRules.FormatEta(725f));
            Assert.AreEqual("--", UniverseStarMapRules.FormatEta(float.PositiveInfinity));
        }

        [Test]
        public void Heading_AndCursorRule_ShiftOrAltOrExpandedMapFreesCursor()
        {
            Assert.AreEqual(0f, UniverseStarMapRules.HeadingDegreesXZ(new CosmicVec3(0f, 0f, 1f)), 0.01f);
            Assert.AreEqual(90f, UniverseStarMapRules.HeadingDegreesXZ(new CosmicVec3(1f, 0f, 0f)), 0.01f);
            Assert.AreEqual(270f, UniverseStarMapRules.HeadingDegreesXZ(new CosmicVec3(-1f, 0f, 0f)), 0.01f);

            Assert.IsFalse(UniverseStarMapRules.ShouldFreeFlightCursor(false, false, false, false), "Voo normal trava o mouse");
            Assert.IsTrue(UniverseStarMapRules.ShouldFreeFlightCursor(true, false, false, false), "SHIFT libera o cursor");
            Assert.IsTrue(UniverseStarMapRules.ShouldFreeFlightCursor(false, true, false, false), "ALT continua liberando");
            Assert.IsTrue(UniverseStarMapRules.ShouldFreeFlightCursor(false, false, true, false), "Mapa expandido libera");
            Assert.IsTrue(UniverseStarMapRules.ShouldFreeFlightCursor(false, false, false, true));
        }

        [Test]
        public void Heading_NoObstacle_PointsStraightAtTarget_ObstacleBehindIgnored()
        {
            var ship = new CosmicVec3(0f, 0f, 0f);
            var target = new CosmicVec3(0f, 0f, 5000f);
            var behind = new List<AutopilotObstacle> { new AutopilotObstacle(new CosmicVec3(0f, 0f, -800f), 400f) };
            var h = SpaceAutopilotRules.ComputeDesiredHeading(ship, target, behind, 2000f);
            Assert.AreEqual(1f, h.Z, 1e-4f);
            Assert.AreEqual(0f, h.X, 1e-4f);
        }

        [Test]
        public void Heading_ObstacleOnPath_DeflectsSidewaysButStillProgresses()
        {
            var ship = new CosmicVec3(0f, 0f, 0f);
            var target = new CosmicVec3(0f, 0f, 6000f);
            var obs = new List<AutopilotObstacle> { new AutopilotObstacle(new CosmicVec3(60f, 0f, 1500f), 500f) };
            var h = SpaceAutopilotRules.ComputeDesiredHeading(ship, target, obs, 3000f);
            Assert.Less(h.X, -0.15f, "Obstáculo levemente à direita: desvia para a esquerda");
            Assert.Greater(h.Z, 0.2f, "Continua avançando rumo ao alvo");
        }

        [Test]
        public void Heading_InsideClearance_PushesOutward()
        {
            var ship = new CosmicVec3(100f, 0f, 0f);
            var target = new CosmicVec3(-5000f, 0f, 0f); // alvo do outro lado do planeta
            var obs = new List<AutopilotObstacle> { new AutopilotObstacle(new CosmicVec3(0f, 0f, 0f), 400f) };
            var h = SpaceAutopilotRules.ComputeDesiredHeading(ship, target, obs, 2000f);
            Assert.Greater(h.X, -0.5f, "Dentro da esfera de segurança, sair pesa mais que mergulhar rumo ao alvo");
        }

        [Test]
        public void SteeringInput_Signs_MatchEngineConventions()
        {
            var q = CosmicQuat.Identity;
            var right = SpaceAutopilotRules.ComputeSteeringInput(q, CosmicVec3.Zero, CosmicVec3.Zero, new CosmicVec3(1f, 0f, 1f));
            Assert.Greater(right.Yaw, 0.3f, "Alvo à direita = Yaw +");
            var up = SpaceAutopilotRules.ComputeSteeringInput(q, CosmicVec3.Zero, CosmicVec3.Zero, new CosmicVec3(0f, 1f, 1f));
            Assert.Less(up.Pitch, -0.3f, "Alvo acima = nariz para cima (Pitch -)");
            var ahead = SpaceAutopilotRules.ComputeSteeringInput(q, CosmicVec3.Zero, CosmicVec3.Zero, new CosmicVec3(0f, 0f, 1f));
            Assert.AreEqual(1f, ahead.ThrottleForward, 1e-4f);
            Assert.AreEqual(0f, ahead.Yaw, 1e-4f);
            Assert.IsFalse(ahead.Afterburner, "Piloto automático nunca usa turbo");
            Assert.IsFalse(ahead.Brake);
            var back = SpaceAutopilotRules.ComputeSteeringInput(q, CosmicVec3.Zero, CosmicVec3.Zero, new CosmicVec3(0f, 0f, -1f));
            Assert.AreEqual(0f, back.ThrottleForward, 1e-4f, "Sem empuxo enquanto vira para trás");
            var drift = SpaceAutopilotRules.ComputeSteeringInput(q, CosmicVec3.Zero, new CosmicVec3(20f, 0f, 80f), new CosmicVec3(0f, 0f, 1f));
            Assert.Less(drift.StrafeRight, 0f, "RCS corta a deriva lateral");
        }

        [Test]
        public void SteeringInput_InEnginePhysics_TurnsNoseTowardTarget()
        {
            var world = new SpaceFlightPhysicsWorld(new StarGalaxySystem(7742), 7742);
            world.Ship.Position = new CosmicVec3(45000f, 0f, 0f);
            world.Ship.Velocity = CosmicVec3.Zero;
            world.Ship.Orientation = CosmicQuat.Identity;
            var desired = new CosmicVec3(1f, 0.3f, -0.4f).Normalized;
            for (int i = 0; i < 300; i++)
            {
                var input = SpaceAutopilotRules.ComputeSteeringInput(world.Ship.Orientation, world.Ship.LocalAngularVelocity, CosmicVec3.Zero, desired);
                input.ThrottleForward = 0f; input.StrafeRight = 0f; input.StrafeUp = 0f;
                world.Step(input, 0.02f);
            }
            float dot = CosmicQuat.Dot(world.Ship.Orientation.Forward, desired);
            Assert.Greater(dot, 0.97f, "Em 6 s a lei de controle alinha o nariz com o rumo");
        }

        [Test]
        public void ManualInput_CancelsAutopilot_SmallNoiseDoesNot()
        {
            Assert.IsFalse(SpaceAutopilotRules.ShouldCancelForManualInput(default, 0.1f));
            Assert.IsTrue(SpaceAutopilotRules.ShouldCancelForManualInput(new SpaceFlightControlInput { ThrottleForward = 1f }, 0f));
            Assert.IsTrue(SpaceAutopilotRules.ShouldCancelForManualInput(new SpaceFlightControlInput { Roll = -1f }, 0f));
            Assert.IsTrue(SpaceAutopilotRules.ShouldCancelForManualInput(new SpaceFlightControlInput { Brake = true }, 0f));
            Assert.IsTrue(SpaceAutopilotRules.ShouldCancelForManualInput(default, 0.8f), "Mouse forte assume o controle");
            Assert.IsFalse(SpaceAutopilotRules.ShouldCancelForManualInput(new SpaceFlightControlInput { Afterburner = true }, 0f));
        }

        [Test]
        public void Arrival_AndEta_Rules()
        {
            float arrive = SpaceAutopilotRules.ComputeArrivalRadius(1000f, 650f);
            Assert.AreEqual(960f, arrive, 0.01f);
            Assert.IsTrue(SpaceAutopilotRules.HasArrived(950f, arrive));
            Assert.IsFalse(SpaceAutopilotRules.HasArrived(1200f, arrive));
            Assert.Greater(SpaceAutopilotRules.ComputeArrivalRadius(0f, 200f), 200f, "Sem raio de acoplagem usa superfície + altitude padrão");

            Assert.AreEqual(10f, SpaceAutopilotRules.EstimateEtaSeconds(850f, 0f, 85f), 0.01f, "Parado: ETA no cruzeiro de 85 m/s");
            Assert.AreEqual(1f, SpaceAutopilotRules.EstimateEtaSeconds(1000f, 1000f, 85f), 0.01f, "Em dobra usa a velocidade real");
            Assert.AreEqual(0f, SpaceAutopilotRules.EstimateEtaSeconds(-5f, 0f, 85f), 0.01f);
        }

        [Test]
        public void Autopilot_FullFlight_InEnginePhysics_ReachesPlanetOrbitWithoutCrashing()
        {
            var world = new SpaceFlightPhysicsWorld(new StarGalaxySystem(7742), 7742);
            CelestialBodyPhysicsState target = world.GetBody("planet_khardun");
            Assert.IsNotNull(target);
            CelestialBodyPhysicsState start = world.GetBody(PlanetConquestManager.RecommendedFirstBasePlanetId);
            world.SpawnShipNearPlanet(start.BodyId);

            var obstacles = new List<AutopilotObstacle>();
            float arrive = SpaceAutopilotRules.ComputeArrivalRadius(target.DockingOrbitRadius, target.SurfaceRadius);
            bool arrived = false;
            float minSurfaceGap = float.MaxValue;
            float dt = 0.05f;
            for (int i = 0; i < 6000 && !arrived; i++) // até 300 s simulados
            {
                obstacles.Clear();
                for (int b = 0; b < world.Bodies.Count; b++)
                {
                    var body = world.Bodies[b];
                    if (body == target) continue;
                    float r = body.IsStar ? System.Math.Max(body.AtmosphereRadius, body.SurfaceRadius * 1.6f) + 400f
                        : SpaceAutopilotRules.PlanetClearance(body.SurfaceRadius, body.AtmosphereRadius);
                    obstacles.Add(new AutopilotObstacle(body.Position, r));
                    if (!body.IsStar)
                        minSurfaceGap = System.Math.Min(minSurfaceGap, CosmicVec3.Distance(world.Ship.Position, body.Position) - body.SurfaceRadius);
                }
                var heading = SpaceAutopilotRules.ComputeDesiredHeading(world.Ship.Position, target.Position, obstacles, 1500f);
                var input = SpaceAutopilotRules.ComputeSteeringInput(world.Ship.Orientation, world.Ship.LocalAngularVelocity, world.Ship.Velocity - target.Velocity * 0.5f, heading);
                world.Step(input, dt);
                arrived = SpaceAutopilotRules.HasArrived(CosmicVec3.Distance(world.Ship.Position, target.Position), arrive);
            }
            Assert.IsTrue(arrived, "O piloto automático precisa chegar na órbita de acoplagem de Khar-Dûn");
            Assert.Greater(minSurfaceGap, 0f, "Nunca atravessa a superfície de outro planeta");
        }

        [Test]
        public void PlanetEntry_SpaceBodyIds_OpenRealScenes()
        {
            Assert.IsTrue(TerraNovaOrbitalEntryRules.IsPlayableSurfacePlanetId("planet_khardun"),
                "Khar-Dûn do Voo Espacial (planet_khardun) precisa abrir a cena real, não o mock 'Em breve'.");
            Assert.IsTrue(TerraNovaOrbitalEntryRules.IsPlayableSurfacePlanetId("planet_oceania"),
                "Oceania Prime (Vael-Mora) precisa abrir a cena real quando liberada.");
            Assert.IsTrue(TerraNovaOrbitalEntryRules.IsKharDunPlanetId("planet_khardun"));
            Assert.IsFalse(TerraNovaOrbitalEntryRules.IsKharDunPlanetId("planet_duna"));
            Assert.IsTrue(TerraNovaOrbitalEntryRules.IsPlayableSurfacePlanetId("planet_ferrum"),
                "Ferrum-IX (3ª Fase · Cap. III) agora abre a cena oficial Scene_FerrumIX.");
            Assert.IsTrue(TerraNovaOrbitalEntryRules.IsFerrumPlanetId("planet_ferrum"));
            Assert.IsTrue(TerraNovaOrbitalEntryRules.IsPlayableSurfacePlanetId("planet_cristal"),
                "Nó-Zero (4ª Fase · Cap. IV) agora abre a cena oficial Scene_NoZero.");
            Assert.IsTrue(TerraNovaOrbitalEntryRules.IsNoZeroPlanetId("planet_cristal"));
            Assert.IsTrue(TerraNovaOrbitalEntryRules.IsNoZeroPlanetId("planet_no_zero"));
            Assert.IsTrue(TerraNovaOrbitalEntryRules.IsPlayableSurfacePlanetId("planet_duna"),
                "Miragem de Vidro (5ª Fase · Cap. V) agora abre a cena oficial Scene_MiragemDeVidro.");
            Assert.IsTrue(TerraNovaOrbitalEntryRules.IsMiragemPlanetId("planet_duna"));
            Assert.IsTrue(TerraNovaOrbitalEntryRules.IsMiragemPlanetId("planet_miragem_vidro"));
            Assert.IsTrue(TerraNovaOrbitalEntryRules.IsPlayableSurfacePlanetId("planet_vyr"),
                "Selva Venenosa de Vyr (6ª Fase · Cap. VI) agora abre a cena oficial Scene_SelvaVyr.");
            Assert.IsTrue(TerraNovaOrbitalEntryRules.IsSelvaVyrPlanetId("planet_vyr"));
            Assert.IsTrue(TerraNovaOrbitalEntryRules.IsSelvaVyrPlanetId("planet_selva_vyr"));
            Assert.IsTrue(TerraNovaOrbitalEntryRules.IsPlayableSurfacePlanetId("planet_fenda"),
                "Fenda dos Destroços (Cap. VII) agora possui cena de superfície jogável dedicada.");
            Assert.IsTrue(TerraNovaOrbitalEntryRules.IsPlayableSurfacePlanetId("planet_eclipse"),
                "Eclipse Perpétuo agora possui cena de superfície jogável dedicada.");
            Assert.IsTrue(TerraNovaOrbitalEntryRules.IsPlayableSurfacePlanetId("planet_mar_nevoa"),
                "Mar de Névoa agora possui cena de superfície jogável dedicada.");
            Assert.IsTrue(TerraNovaOrbitalEntryRules.IsPlayableSurfacePlanetId("planet_anu_core"),
                "Núcleo de ANU agora possui cena de superfície jogável dedicada.");
            Assert.IsTrue(TerraNovaOrbitalEntryRules.IsPlayableSurfacePlanetId("planet_porto_livre"),
                "Porto Livre agora possui cena de superfície jogável dedicada.");
            Assert.IsFalse(TerraNovaOrbitalEntryRules.IsPlayableSurfacePlanetId("planet_inexistente_test"),
                "Planeta inexistente não deve ser tratado como superfície jogável.");
        }

        [Test]
        public void ExpandedStarMap_DoubleClickResolution_WorksWithUnreliableClickCountAndFocusShift()
        {
            // 1. Mesmo com PointerUpEvent.clickCount == 1 (New Input System / CapturePointer), 2 cliques rápidos no mesmo planeta ativam viagem.
            string hitSame = UniverseStarMapRules.ResolveExpandedLeftClickDoubleClickTarget(
                hitBodyId: "planet_oceania", eventClickCount: 1, clickX: 420f, clickY: 260f, nowSeconds: 10.22f,
                lastBodyId: "planet_oceania", lastClickX: 420f, lastClickY: 260f, lastClickTimeSeconds: 10.00f);
            Assert.AreEqual("planet_oceania", hitSame);

            // 2. Se o foco deslocou o planeta para longe do cursor entre o 1º e 2º clique (hitBodyId == null), proximidade + janela ainda ativam!
            string afterFocusSlide = UniverseStarMapRules.ResolveExpandedLeftClickDoubleClickTarget(
                hitBodyId: null, eventClickCount: 1, clickX: 428f, clickY: 266f, nowSeconds: 10.35f,
                lastBodyId: "planet_oceania", lastClickX: 420f, lastClickY: 260f, lastClickTimeSeconds: 10.00f);
            Assert.AreEqual("planet_oceania", afterFocusSlide);

            // 3. Clique rápido nativo (clickCount >= 2) ativa imediatamente.
            string nativeDouble = UniverseStarMapRules.ResolveExpandedLeftClickDoubleClickTarget(
                hitBodyId: "planet_khardun", eventClickCount: 2, clickX: 100f, clickY: 100f, nowSeconds: 20f,
                lastBodyId: null, lastClickX: 0f, lastClickY: 0f, lastClickTimeSeconds: 0f);
            Assert.AreEqual("planet_khardun", nativeDouble);

            // 4. Fora da janela temporal (> 0.50s) ou longe do clique anterior não dispara viagem acidental.
            string tooSlow = UniverseStarMapRules.ResolveExpandedLeftClickDoubleClickTarget(
                hitBodyId: "planet_oceania", eventClickCount: 1, clickX: 420f, clickY: 260f, nowSeconds: 11.00f,
                lastBodyId: "planet_oceania", lastClickX: 420f, lastClickY: 260f, lastClickTimeSeconds: 10.00f);
            Assert.IsNull(tooSlow);

            string tooFar = UniverseStarMapRules.ResolveExpandedLeftClickDoubleClickTarget(
                hitBodyId: null, eventClickCount: 1, clickX: 520f, clickY: 260f, nowSeconds: 10.20f,
                lastBodyId: "planet_oceania", lastClickX: 420f, lastClickY: 260f, lastClickTimeSeconds: 10.00f);
            Assert.IsNull(tooFar);
        }

        [Test]
        public void Autopilot_EngageGraceWindow_IgnoresMouseJitterButHonorsExplicitKeyboardInput()
        {
            Assert.IsFalse(SpaceAutopilotRules.ShouldCancelForManualInput(default, 0.95f, ignoreMouseDuringGrace: true),
                "Pico residual de mouse ao fechar o Mapa do Universo não pode cancelar o piloto automático recém-ligado.");
            Assert.IsTrue(SpaceAutopilotRules.ShouldCancelForManualInput(new SpaceFlightControlInput { ThrottleForward = 1f }, 0f, ignoreMouseDuringGrace: true),
                "Comando explícito de teclado (W/S/A/D/X) sempre devolve controle ao piloto mesmo durante a janela de graça.");
            Assert.IsTrue(SpaceAutopilotRules.ShouldCancelForManualInput(default, 0.95f, ignoreMouseDuringGrace: false),
                "Após a janela de graça, movimento forte do mouse volta a assumir o controle.");
        }
    }
}
