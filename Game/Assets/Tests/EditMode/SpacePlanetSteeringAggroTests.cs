using NUnit.Framework;
using PlanetDiscover.Core.Cosmos;

namespace PlanetDiscover.Tests
{
    /// <summary>Terra Nova no espaço: colisão sólida anti-tunelamento, direção do mouse suave e aggro das guardiãs orbitais.</summary>
    public class SpacePlanetSteeringAggroTests
    {
        [Test]
        public void KeepOut_StopsShipInsidePlanet()
        {
            var pos = new CosmicVec3(100f, 0f, 0f);
            var vel = new CosmicVec3(-50f, 0f, 0f);
            bool hit = SpacePlanetKeepOutRules.ResolveSegment(CosmicVec3.Zero, 700f, new CosmicVec3(760f, 0f, 0f), ref pos, ref vel, CosmicVec3.Zero, out float impact);
            Assert.IsTrue(hit);
            Assert.GreaterOrEqual(pos.Magnitude, 700f);
            Assert.Greater(vel.X, 0f, "deve rebater para fora");
            Assert.Greater(impact, 0f);
        }

        [Test]
        public void KeepOut_StopsTunnelingThroughPlanet_AtWarpSpeed()
        {
            // Fora de um lado -> fora do outro lado no mesmo substep (dobra): tem que parar na entrada.
            var prev = new CosmicVec3(-3000f, 0f, 0f);
            var pos = new CosmicVec3(3000f, 0f, 0f);
            var vel = new CosmicVec3(300000f, 0f, 0f);
            bool hit = SpacePlanetKeepOutRules.ResolveSegment(CosmicVec3.Zero, 700f, prev, ref pos, ref vel, CosmicVec3.Zero, out _);
            Assert.IsTrue(hit);
            Assert.Less(pos.X, 0f, "para no lado de entrada");
            Assert.GreaterOrEqual(pos.Magnitude, 700f);
        }

        [Test]
        public void KeepOut_IgnoresPassOutside()
        {
            var pos = new CosmicVec3(3000f, 900f, 0f);
            var vel = new CosmicVec3(80f, 0f, 0f);
            bool hit = SpacePlanetKeepOutRules.ResolveSegment(CosmicVec3.Zero, 700f, new CosmicVec3(-3000f, 900f, 0f), ref pos, ref vel, CosmicVec3.Zero, out _);
            Assert.IsFalse(hit);
        }

        [Test]
        public void Steering_IsFrameRateIndependent_AndSofterThanBefore()
        {
            // Mesmo movimento físico do mouse (600 px/s): 10 px a 60 fps vs 5 px a 120 fps.
            float a = SpaceShipSteeringRules.Deflection(10f, 1f / 60f, 1f);
            float b = SpaceShipSteeringRules.Deflection(5f, 1f / 120f, 1f);
            Assert.AreEqual(a, b, 1e-4f);
            // Antes: 10 px/frame * 0.085 = 0.85 de deflexão. Agora bem menor.
            Assert.Less(a, 0.6f);
            Assert.Greater(a, 0.1f);
            Assert.AreEqual(-a, SpaceShipSteeringRules.Deflection(-10f, 1f / 60f, 1f), 1e-5f);
        }

        [Test]
        public void GuardAggro_EngagesInsideAlert_LeashesOutside()
        {
            Assert.IsTrue(SpaceGuardAggroRules.ShouldEngage(false, 358f, 450f, false, 0f, 0f), "jogador na órbita de acoplagem");
            Assert.IsFalse(SpaceGuardAggroRules.ShouldEngage(false, 1800f, 450f, false, 0f, 0f), "longe do planeta");
            Assert.IsFalse(SpaceGuardAggroRules.ShouldEngage(false, 358f, 450f, false, 0f, 3f), "graça de spawn");
            Assert.IsTrue(SpaceGuardAggroRules.ShouldEngage(true, 1900f, 800f, false, 0f, 0f), "histerese da trela");
            Assert.IsFalse(SpaceGuardAggroRules.ShouldEngage(true, 2200f, 800f, false, 0f, 0f), "saiu da trela");
            Assert.IsFalse(SpaceGuardAggroRules.ShouldEngage(true, 358f, 450f, true, 0f, 0f), "dobra derruba");
        }

        [Test]
        public void ShipSensitivity_ScalesTurnAgility_AndPhysicsResponse()
        {
            float low = SpaceShipSteeringRules.TurnAgilityMultiplier(0.5f);
            float mid = SpaceShipSteeringRules.TurnAgilityMultiplier(1.0f);
            float high = SpaceShipSteeringRules.TurnAgilityMultiplier(2.5f);
            Assert.Less(low, mid);
            Assert.Less(mid, high);
            Assert.AreEqual(1.0f, mid, 1e-4f);

            var slowShip = new SpaceFlightPhysicsWorld();
            var agileShip = new SpaceFlightPhysicsWorld();
            slowShip.Ship.TurnSensitivityScale = 0.5f;
            agileShip.Ship.TurnSensitivityScale = 2.5f;
            var turnInput = new SpaceFlightControlInput { Yaw = 0.8f };

            for (int i = 0; i < 12; i++)
            {
                slowShip.Step(turnInput, 1f / 60f);
                agileShip.Step(turnInput, 1f / 60f);
            }

            Assert.Greater(agileShip.Ship.LocalAngularVelocity.Y, slowShip.Ship.LocalAngularVelocity.Y * 1.35f,
                "sensibilidade mais alta deve deixar a nave visivelmente mais ágil no giro");
        }

        [Test]
        public void ShiftFreeCursor_InCombat_NeverMisfiresOrSticksLock()
        {
            bool latch = false;
            bool suppressFire = false;

            // 1. Voo normal em combate: cursor travado e disparo pelo mouse permitido.
            SpaceShipSteeringRules.ResolveFlightCursorState(
                readLiveInput: true, shiftHeld: false, altHeld: false, textInputFocused: false,
                expandedMapOpen: false, uiPointerRequired: false,
                leftMouseHeld: false, leftMousePressedThisFrame: false,
                ref latch, ref suppressFire, out bool wantLock, out bool allowFire);
            Assert.IsTrue(wantLock);
            Assert.IsTrue(allowFire);

            // 2. Jogador segura SHIFT em combate: libera a setinha e bloqueia disparo pelo mouse.
            SpaceShipSteeringRules.ResolveFlightCursorState(
                readLiveInput: true, shiftHeld: true, altHeld: false, textInputFocused: false,
                expandedMapOpen: false, uiPointerRequired: false,
                leftMouseHeld: false, leftMousePressedThisFrame: false,
                ref latch, ref suppressFire, out wantLock, out allowFire);
            Assert.IsFalse(wantLock);
            Assert.IsFalse(allowFire);

            // 3. Clique esquerdo com SHIFT pressionado (ex.: clicando no HUD/Mapa/Mira IA): trava latch e suprime tiro.
            SpaceShipSteeringRules.ResolveFlightCursorState(
                readLiveInput: true, shiftHeld: true, altHeld: false, textInputFocused: false,
                expandedMapOpen: false, uiPointerRequired: false,
                leftMouseHeld: true, leftMousePressedThisFrame: true,
                ref latch, ref suppressFire, out wantLock, out allowFire);
            Assert.IsFalse(wantLock);
            Assert.IsFalse(allowFire);
            Assert.IsTrue(latch);

            // 4. Jogador solta SHIFT 1 frame ANTES de soltar o clique: cursor permanece livre e NUNCA dispara o laser!
            SpaceShipSteeringRules.ResolveFlightCursorState(
                readLiveInput: true, shiftHeld: false, altHeld: false, textInputFocused: false,
                expandedMapOpen: false, uiPointerRequired: false,
                leftMouseHeld: true, leftMousePressedThisFrame: false,
                ref latch, ref suppressFire, out wantLock, out allowFire);
            Assert.IsFalse(wantLock, "não pode re-travar o cursor no meio do clique solto");
            Assert.IsFalse(allowFire, "não pode disparar laser por acidente ao soltar SHIFT antes do botão do mouse");

            // 5. Solta o botão esquerdo: volta ao modo jato travado sem disparar; próximo clique volta a disparar normalmente.
            SpaceShipSteeringRules.ResolveFlightCursorState(
                readLiveInput: true, shiftHeld: false, altHeld: false, textInputFocused: false,
                expandedMapOpen: false, uiPointerRequired: false,
                leftMouseHeld: false, leftMousePressedThisFrame: false,
                ref latch, ref suppressFire, out wantLock, out allowFire);
            Assert.IsTrue(wantLock);
            Assert.IsTrue(allowFire);
            Assert.IsFalse(latch);
            Assert.IsFalse(suppressFire);
        }

        [Test]
        public void TextInputFocused_AlwaysFreesFlightCursor_AndSuppressesWeaponFire()
        {
            bool latch = false;
            bool suppressFire = false;

            SpaceShipSteeringRules.ResolveFlightCursorState(
                readLiveInput: true, shiftHeld: false, altHeld: false, textInputFocused: true,
                expandedMapOpen: false, uiPointerRequired: false,
                leftMouseHeld: false, leftMousePressedThisFrame: false,
                ref latch, ref suppressFire, out bool wantLock, out bool allowFire);

            Assert.IsFalse(wantLock, "Com o chat ou busca focado, o cursor precisa ficar livre para clicar em minimizar/enviar.");
            Assert.IsFalse(allowFire, "Com o chat focado, clicar no botão minimizar nunca pode disparar armas da nave.");
        }
    }
}
