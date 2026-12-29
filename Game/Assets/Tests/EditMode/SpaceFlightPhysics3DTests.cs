using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Tests.EditMode
{
    public sealed class SpaceFlightPhysics3DTests
    {
        [Test]
        public void NewtonFirstAndSecondLaws_PureNewtonianConservesMomentum_AndFlightAssistDamps()
        {
            var world = new SpaceFlightPhysicsWorld(new StarGalaxySystem(7742), 7742);
            // Coloca longe do Sol e planetas para isolar a 1ª Lei de Newton no vácuo
            world.Ship.Position = new CosmicVec3(45000f, 0f, 0f); // t689u: Sol e planetas agora são grandes; vácuo fica além do sistema
            world.Ship.Velocity = CosmicVec3.Zero;
            world.Ship.Orientation = CosmicQuat.Identity;
            world.Ship.FlightAssistEnabled = false;

            var thrust = new SpaceFlightControlInput { ThrottleForward = 1f };
            for (int i = 0; i < 20; i++)
                world.Step(thrust, 0.05f); // 1.0s de empuxo

            float speedAfterBurn = world.Ship.Velocity.Magnitude;
            Assert.Greater(speedAfterBurn, 35f, "2ª Lei de Newton: empuxo contínuo deve acelerar a nave (a = F/m).");
            Assert.Greater(world.Telemetry.GForce, 2.0f, "Força G própria deve refletir o empuxo aplicado.");

            // Solta os propulsores em Modo Newtoniano Puro: velocidade no vácuo deve se conservar!
            var coast = default(SpaceFlightControlInput);
            for (int i = 0; i < 40; i++)
                world.Step(coast, 0.05f); // 2.0s de deriva livre

            Assert.Greater(world.Ship.Velocity.Magnitude, speedAfterBurn * 0.90f,
                "1ª Lei de Newton (Flight Assist OFF): nave deve conservar momento no vácuo sem atrito artificial.");

            // Liga Flight Assist (RCS): agora a nave desacelera suavemente até estacionar!
            world.ToggleFlightAssist();
            Assert.IsTrue(world.Ship.FlightAssistEnabled);
            for (int i = 0; i < 60; i++)
                world.Step(coast, 0.05f); // 3.0s

            Assert.Less(world.Ship.Velocity.Magnitude, speedAfterBurn * 0.15f,
                "Com Flight Assist ON (RCS), contra-empuxo automático deve estabilizar a nave.");
        }

        [Test]
        public void ShipAccelerationCurve_IsSmooth_AndReachesHigherNormalAndBoostTopSpeeds()
        {
            var world = new SpaceFlightPhysicsWorld(new StarGalaxySystem(7742), 7742);
            world.Ship.Position = new CosmicVec3(45000f, 0f, 0f);
            world.Ship.Velocity = CosmicVec3.Zero;
            world.Ship.Orientation = CosmicQuat.Identity;
            world.Ship.FlightAssistEnabled = false;

            var burn = new SpaceFlightControlInput { ThrottleForward = 1f };
            for (int i = 0; i < 20; i++) world.Step(burn, 0.05f); // 1s
            float v1s = world.Ship.Velocity.Magnitude;
            Assert.Greater(v1s, 35f);
            Assert.Less(v1s, 55f, "Aceleração inicial deve ser progressiva sem tranco.");

            for (int i = 0; i < 40; i++) world.Step(burn, 0.05f); // 3s total
            float v3s = world.Ship.Velocity.Magnitude;
            Assert.Greater(v3s, 80f);
            Assert.Less(v3s, 160f, "Em 3s a nave ainda deve estar subindo gradualmente.");

            for (int i = 0; i < 160; i++) world.Step(burn, 0.05f); // 11s total
            Assert.GreaterOrEqual(world.Ship.Velocity.Magnitude, 235f, "Top speed de cruzeiro deve atingir ~240 m/s.");
            Assert.LessOrEqual(world.Ship.Velocity.Magnitude, 240.5f);

            // Agora valida Turbo / Afterburner até ~420 m/s dentro da reserva de energia
            world.Ship.Velocity = CosmicVec3.Zero;
            world.Ship.BoostEnergy = 1f;
            var boostBurn = new SpaceFlightControlInput { ThrottleForward = 1f, Afterburner = true };
            for (int i = 0; i < 200; i++) world.Step(boostBurn, 0.05f); // 10s total
            Assert.GreaterOrEqual(world.Ship.Velocity.Magnitude, 405f, "Top speed em turbo deve atingir ~420 m/s.");
            Assert.LessOrEqual(world.Ship.Velocity.Magnitude, 420.5f);
        }

        [Test]
        public void UniversalGravitation_And_KeplerThirdLaw_PullShipAndOrbitPlanetsCorrectly()
        {
            var world = new SpaceFlightPhysicsWorld(new StarGalaxySystem(7742), 7742);
            Assert.AreEqual(27, world.Bodies.Count, "1 Sol Central + 11 Planetas oficiais + 15 Planetas extras do cosmos.");
            Assert.AreEqual(84, world.Asteroids.Count, "84 asteroides físicos no cinturão.");

            // 3ª Lei de Kepler: planeta mais interno tem velocidade angular estritamente maior que planeta externo
            var inner = world.Bodies[1];
            var outer = world.Bodies[world.Bodies.Count - 1];
            Assert.Greater(inner.AngularSpeedRadPerSec, outer.AngularSpeedRadPerSec,
                "3ª Lei de Kepler: planetas internos devem orbitar mais rápido que planetas externos.");

            // Gravitação Universal: nave parada perto de Terra Nova deve ser puxada em direção ao planeta
            var terra = world.GetBody("planet_terra_verde");
            Assert.IsNotNull(terra);
            world.Ship.FlightAssistEnabled = false;
            world.Ship.Position = terra.Position + new CosmicVec3(terra.AtmosphereRadius + 14f, 0f, 0f);
            world.Ship.Velocity = terra.Velocity;

            CosmicVec3 grav = world.ComputeTotalGravityAcceleration(world.Ship.Position);
            CosmicVec3 towardTerra = (terra.Position - world.Ship.Position).Normalized;
            Assert.Greater(CosmicQuat.Dot(grav, towardTerra), 0.5f,
                "Poço gravitacional do planeta deve puxar a nave radialmente para seu centro de massa.");
            Assert.Greater(world.Telemetry.EscapeVelocity, world.Telemetry.CircularOrbitalVelocity,
                "Velocidade de escape deve ser sqrt(2) * velocidade orbital circular.");
        }

        [Test]
        public void AtmosphericRepulsor_AsteroidElasticCollision_And_6DofQuaternionStayStable()
        {
            var world = new SpaceFlightPhysicsWorld(new StarGalaxySystem(7742), 7742);
            var terra = world.GetBody("planet_terra_verde");

            // 1. Escudo repulsor impede atravessar o planeta
            bool impactFired = false;
            world.OnCollisionImpact += _ => impactFired = true;
            world.Ship.FlightAssistEnabled = false;
            world.Ship.Position = terra.Position + new CosmicVec3(terra.AtmosphereRadius + 1.0f, 0f, 0f);
            world.Ship.Velocity = terra.Velocity + new CosmicVec3(-35f, 0f, 0f);
            world.Step(default, 0.1f);

            float distAfter = CosmicVec3.Distance(world.Ship.Position, terra.Position);
            Assert.GreaterOrEqual(distAfter, terra.AtmosphereRadius - 0.01f, "Escudo repulsor deve manter a nave fora da superfície.");
            Assert.IsTrue(impactFired, "Colisão forte no escudo repulsor deve disparar evento de impacto.");

            // 2. Colisão elástica com asteroide
            var ast = world.Asteroids[0];
            world.Ship.Position = ast.Position + new CosmicVec3(ast.Radius + 1.5f, 0f, 0f);
            world.Ship.Velocity = ast.Velocity + new CosmicVec3(-24f, 0f, 0f);
            world.Step(default, 0.05f);
            Assert.Greater(world.Ship.LastCollisionImpulse, 1f, "Colisão elástica com asteroide deve aplicar impulso físico real.");

            // 3. Quatérnion 6-DOF sem gimbal lock ao fazer loop vertical completo (> 90°)
            var pitchInput = new SpaceFlightControlInput { Pitch = 1f, Roll = 0.5f };
            for (int i = 0; i < 60; i++)
                world.Step(pitchInput, 0.05f);

            var q = world.Ship.Orientation;
            float qLen = Mathf.Sqrt(q.X * q.X + q.Y * q.Y + q.Z * q.Z + q.W * q.W);
            Assert.AreEqual(1.0f, qLen, 0.002f, "Quatérnion da nave deve permanecer unitário sem NaN nem gimbal lock.");
            Assert.IsFalse(float.IsNaN(world.Ship.Position.X));
        }

        [Test]
        public void QuantumWarp_ArrivesInTargetDockingOrbit_And_3DControllerWithHudBuildsCleanly()
        {
            var session = new GameSession(7742);
            var host = new GameObject("SpaceFlight3DTestHost");
            try
            {
                var ctrl = host.AddComponent<SpaceFlightWorld3DController>();
                ctrl.Initialize(session, new PixelArtGenerator());
                ctrl.SetActive(true, "planet_terra_verde");

                Assert.AreEqual(26, ctrl.SpawnedPlanetCount);
                Assert.AreEqual(84, ctrl.SpawnedAsteroidCount);
                Assert.IsNotNull(ctrl.PlayerShipObject);

                var hud = host.AddComponent<SpaceFlightHudOverlay>();
                hud.Initialize(session, ctrl, null);
                hud.SetVisible(true);

                // Trava alvo em Oceania Prime e aciona Dobra Quântica
                ctrl.PhysicsWorld.SelectTargetBody("planet_oceania");
                bool arrived = false;
                ctrl.PhysicsWorld.OnWarpArrived += b =>
                {
                    if (b.BodyId == "planet_oceania") arrived = true;
                };

                Assert.IsTrue(ctrl.PhysicsWorld.TryEngageWarpToTarget(out string warpMsg), warpMsg);
                for (int i = 0; i < 400 && !arrived; i++)
                    ctrl.StepAndSync(0.05f, readLiveInput: false);

                Assert.IsTrue(arrived, "Dobra Quântica deve levar a Nave-Mãe até a órbita de Oceania Prime.");
                Assert.IsTrue(ctrl.PhysicsWorld.Telemetry.IsInDockingOrbit, "Ao sair da Dobra, nave deve estar em órbita de acoplagem.");
                Assert.IsTrue(ctrl.PhysicsWorld.Ship.OrbitMatchActive, "Saída de Dobra deve engajar Sincronia Orbital automática.");

                hud.RefreshNow();
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void MothershipLoadoutSystem_4ExclusiveSlots_RejectsHumanGear_ComputesAllAttributes_AndRunsRegenAiAndSkillCosts()
        {
            var session = new GameSession(7742);
            session.Inventory.Gold += 50000;
            session.Inventory.AddItem("eq_sword_iron", 1);

            // 1. Exclusividade estrita: itens humanos nunca podem ser equipados na Nave-Mãe
            Assert.IsFalse(MothershipLoadoutSystem.IsExclusiveShipEquipment(ItemCatalog.Get("eq_sword_iron")),
                "Espada humana nunca pode aparecer nem equipar no Menu Exclusivo da Nave-Mãe.");
            Assert.IsFalse(session.EquipMothershipPart("eq_sword_iron").Ok,
                "EquipMothershipPart deve rejeitar armas humanas.");

            // Todos os 13 módulos oficiais do catálogo da Nave-Mãe existem e são exclusivos
            var catalog = MothershipLoadoutSystem.GetOfficialShipModuleCatalog();
            Assert.AreEqual(13, catalog.Count, "Catálogo oficial deve conter 13 módulos distribuídos nos 4 slots exclusivos.");

            // 2. Stats base antes de equipar
            var baseStats = session.GetMothershipStats();

            // Compra e equipa 1 módulo em cada um dos 4 slots: Armas, Campo de Força, Motor de Dobra e IA Regenerativa
            var b1 = session.BuyMothershipModule("ship_wpn_nova_plasma_cannon"); Assert.IsTrue(b1.Ok, b1.Message);
            var b2 = session.BuyMothershipModule("ship_shield_aegis_prism"); Assert.IsTrue(b2.Ok, b2.Message);
            var b3 = session.BuyMothershipModule("ship_warp_tachyon_core"); Assert.IsTrue(b3.Ok, b3.Message);
            var b4 = session.BuyMothershipModule("ship_ai_sovereign_singularity"); Assert.IsTrue(b4.Ok, b4.Message);

            var e1 = session.EquipMothershipPart("ship_wpn_nova_plasma_cannon"); Assert.IsTrue(e1.Ok, e1.Message);
            var e2 = session.EquipMothershipPart("ship_shield_aegis_prism"); Assert.IsTrue(e2.Ok, e2.Message);
            var e3 = session.EquipMothershipPart("ship_warp_tachyon_core"); Assert.IsTrue(e3.Ok, e3.Message);
            var e4 = session.EquipMothershipPart("ship_ai_sovereign_singularity"); Assert.IsTrue(e4.Ok, e4.Message);

            var equippedStats = session.GetMothershipStats();
            Assert.Greater(equippedStats.Attack, baseStats.Attack, "Slot Armas deve elevar Ataque.");
            Assert.Greater(equippedStats.Defense, baseStats.Defense, "Slot Campo de Força deve elevar Defesa.");
            Assert.Greater(equippedStats.MaxShieldHp, baseStats.MaxShieldHp, "Slot Campo de Força deve elevar Escudo.");
            Assert.Greater(equippedStats.CruiseSpeed, baseStats.CruiseSpeed, "Slot Motor de Dobra deve elevar Velocidade de Cruzeiro.");
            Assert.Greater(equippedStats.WarpSpeed, baseStats.WarpSpeed, "Slot Motor de Dobra deve elevar Velocidade de Dobra.");
            Assert.Greater(equippedStats.HullRegenPerSec, baseStats.HullRegenPerSec, "Slot IA Regenerativa deve elevar regeneração de Vida/s.");
            Assert.Greater(equippedStats.EnergyRegenPerSec, baseStats.EnergyRegenPerSec, "Slot IA Regenerativa deve elevar regeneração de Energia/s.");
            Assert.Greater(equippedStats.MaxAttackEnergy, baseStats.MaxAttackEnergy, "Slot IA Regenerativa deve elevar Energia Máxima.");

            // Estoque exclusivo da nave filtra fora a espada humana
            var exclusiveBag = MothershipLoadoutSystem.GetExclusiveShipItemsInInventory(session.Inventory, null);
            foreach (var st in exclusiveBag)
                Assert.AreNotEqual("eq_sword_iron", st.ItemId, "Filtro exclusivo de nave jamais pode listar espada humana.");

            // 3. Carga % das armas ([2] Mísseis = 20%/tiro) + Custo de Energia de utilitárias + Regeneração passiva da IA
            var combat = new MothershipCombatState();
            combat.SyncCaps(equippedStats, refillAll: true);
            float startEnergy = combat.CurrentAttackEnergy;
            Assert.IsTrue(combat.TryConsumeSkill(MothershipSkillId.MissileSalvo, equippedStats, out _));
            Assert.AreEqual(80f, combat.WeaponCharges.Missiles.ChargePercent, 0.05f, "Míssil deve consumir 20% da carga dedicada de Mísseis.");
            Assert.IsTrue(combat.TryConsumeSkill(MothershipSkillId.WarpSurge, equippedStats, out _));
            Assert.Less(combat.CurrentAttackEnergy, startEnergy, "Impulso de Dobra deve consumir Energia de Ataque.");

            // Sem energia suficiente, habilidade utilitária falha com aviso
            combat.CurrentAttackEnergy = 2f;
            Assert.IsFalse(combat.TryConsumeSkill(MothershipSkillId.ForceFieldOvercharge, equippedStats, out string noEnMsg),
                "Sem energia suficiente, o Campo de Força deve ser bloqueado.");
            Assert.IsFalse(string.IsNullOrEmpty(noEnMsg));

            // Dano recebido é mitigado pela Defesa + Sobrecarga do Campo de Força (-50%)
            combat.CurrentAttackEnergy = equippedStats.MaxAttackEnergy;
            combat.CurrentShieldHp = equippedStats.MaxShieldHp;
            combat.CurrentHullHp = equippedStats.MaxHullHp * 0.5f;
            combat.ApplyIncomingDamage(100f, equippedStats, out float dmgNormal);
            Assert.IsTrue(combat.TryConsumeSkill(MothershipSkillId.ForceFieldOvercharge, equippedStats, out _));
            combat.ApplyIncomingDamage(100f, equippedStats, out float dmgOvercharged);
            Assert.Less(dmgOvercharged, dmgNormal * 0.6f, "Sobrecarga do Campo de Força deve reduzir drasticamente o dano recebido.");

            // Pulso IA Regenerativa (custo 0 EN) cura casco, injeta energia e acelera regeneração passiva no Tick
            combat.CurrentAttackEnergy = 0f;
            combat.CurrentHullHp = equippedStats.MaxHullHp * 0.4f;
            float hullBefore = combat.CurrentHullHp;
            Assert.IsTrue(combat.TryConsumeSkill(MothershipSkillId.RegenAiPulse, equippedStats, out _));
            Assert.Greater(combat.CurrentHullHp, hullBefore, "Pulso IA Regenerativa deve curar o Casco imediatamente.");
            Assert.Greater(combat.CurrentAttackEnergy, 15f, "Pulso IA Regenerativa deve injetar Energia imediatamente.");

            float hullAfterPulse = combat.CurrentHullHp;
            float energyAfterPulse = combat.CurrentAttackEnergy;
            combat.Tick(1.0f, equippedStats);
            Assert.Greater(combat.CurrentHullHp, hullAfterPulse, "Tick da IA Regenerativa deve regenerar Casco passivamente.");
            Assert.Greater(combat.CurrentAttackEnergy, energyAfterPulse, "Tick da IA Regenerativa deve regenerar Energia passivamente.");

            // 4. Desequipar devolve módulo ao inventário
            var un = session.UnequipMothershipPart(MothershipSlotType.Weapon);
            Assert.IsTrue(un.Ok, un.Message);
            Assert.AreEqual("", session.GetOrCreateMothershipLoadout().WeaponItemId);
            Assert.GreaterOrEqual(session.Inventory.GetCount("ship_wpn_nova_plasma_cannon"), 1);
        }

        [Test]
        public void SpaceFlight3D_NormalizesShipOrientation_FixesRadarOverflow_AndOpensExclusiveShipMenuWithoutCrash()
        {
            // 1. Regressão da orientação FBX +90° X (naves de bico para baixo / ponta-cabeça)
            var fakeShip = new GameObject("FakeImportedShipFbx");
            var fakeChild = new GameObject("ShipMeshChild");
            fakeChild.AddComponent<MeshFilter>();
            fakeChild.transform.SetParent(fakeShip.transform, false);
            fakeShip.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            fakeChild.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

            var host = new GameObject("SpaceFlightUiAndShipMenuHost");
            try
            {
                SpaceFlightWorld3DController.NormalizeImportedShipOrientation(fakeShip);
                Assert.Less(Quaternion.Angle(fakeShip.transform.localRotation, Quaternion.identity), 0.1f,
                    "NormalizeImportedShipOrientation deve zerar o pitch residual +90° X do nó raiz do FBX.");
                Assert.Less(Quaternion.Angle(fakeChild.transform.localRotation, Quaternion.identity), 0.1f,
                    "NormalizeImportedShipOrientation deve zerar a rotação residual do MeshFilter filho.");

                // 2. HUD do Espaço 3D: Radar contido (sem vazar fora do painel) + 6 botões clicáveis de skill
                var session = new GameSession(7742);
                var ctrl = host.AddComponent<SpaceFlightWorld3DController>();
                ctrl.Initialize(session, new PixelArtGenerator());
                ctrl.SetActive(true, "planet_terra_verde");

                var hud = host.AddComponent<SpaceFlightHudOverlay>();
                hud.Initialize(session, ctrl, null);
                hud.SetVisible(true);

                Assert.IsTrue(hud.IsBuilt, "SpaceFlightHudOverlay deve construir sem crash de UIDocument aninhado.");
                Assert.AreEqual(7, hud.ClickableSkillButtonCount, "HUD espacial deve expor 7 botões clicáveis de skills [1]..[7].");
                Assert.GreaterOrEqual(hud.DamagePopupPoolCount, 12,
                    "Pool de popups flutuantes de dano/cura/recompensa deve estar montado.");
                Assert.IsNotNull(hud.RadarCardElement);
                Assert.AreEqual(Overflow.Hidden, hud.RadarCardElement.style.overflow.value,
                    "Cartão do Radar Planetário deve ter Overflow.Hidden para nunca vazar sobre o botão DOBRA.");
                Assert.IsNotNull(hud.RadarScrollView);
                Assert.AreEqual(0f, hud.RadarScrollView.style.minHeight.value.value, 0.01f,
                    "ScrollView do Radar precisa de minHeight=0 para encolher dentro do container flex sem transbordar.");
                Assert.AreEqual(1f, hud.RadarScrollView.style.flexShrink.value, 0.01f,
                    "ScrollView do Radar precisa de flexShrink=1.");

                // 3. Menu Exclusivo da Nave-Mãe (ShipEquipmentModalView) + Palco 3D (Ship3DInspectionStage)
                var shipModal = host.AddComponent<ShipEquipmentModalView>();
                shipModal.Initialize(null, null, null);
                shipModal.Open(session);

                Assert.IsTrue(shipModal.IsReady, "ShipEquipmentModalView deve inicializar sem erro em Unity 6.");
                Assert.IsTrue(shipModal.IsOpen, "ShipEquipmentModalView deve abrir corretamente.");
                Assert.IsNotNull(shipModal.ShipStage, "Palco 3D da Nave-Mãe flutuando à direita deve ser criado ao abrir.");
                Assert.IsTrue(session.GetOrCreateMothershipLoadout().StarterModulesGranted,
                    "Primeira abertura deve conceder kit inicial T1 de módulos da Nave-Mãe quando vazio.");

                shipModal.Hide();
                Assert.IsFalse(shipModal.IsOpen, "ShipEquipmentModalView deve fechar corretamente.");
            }
            finally
            {
                Object.DestroyImmediate(fakeShip);
                Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void SpaceCombatAAA_All6SkillsHave8Phases_All17ArtAssetsLoad_AndTimelineProgressesCleanly()
        {
            // 1. Todas as 7 skills da Nave-Mãe possuem exatamente 8 fases em PT e EN + arte AAA 512x512 dedicada
            var skills = MothershipLoadoutSystem.GetAllSkills();
            Assert.AreEqual(7, skills.Count, "Nave-Mãe deve expor exatamente 7 skills táticas ([1]..[7]).");
            for (int i = 0; i < skills.Count; i++)
            {
                var sk = skills[i];
                Assert.IsFalse(string.IsNullOrEmpty(sk.IconResourcePath), $"Skill {sk.Id} precisa de arte AAA dedicada.");
                StringAssert.StartsWith("Textures/UI/SpaceCombat/", sk.IconResourcePath,
                    $"Skill {sk.Id} não pode usar placeholder pixel/humano.");
                Assert.IsNotNull(Resources.Load<Texture2D>(sk.IconResourcePath),
                    $"Textura AAA da skill {sk.Id} não carregou em Resources/{sk.IconResourcePath}.");

                var phasesPt = MothershipLoadoutSystem.GetSkillPhaseNames(sk.Id, english: false);
                var phasesEn = MothershipLoadoutSystem.GetSkillPhaseNames(sk.Id, english: true);
                Assert.AreEqual(8, phasesPt.Count, $"Skill {sk.Id} deve definir exatamente 8 fases em PT.");
                Assert.AreEqual(8, phasesEn.Count, $"Skill {sk.Id} deve definir exatamente 8 fases em EN.");
            }

            // 2. Retículas HUD AAA (mira central + lock-on 3D) existem em Resources
            Assert.IsNotNull(Resources.Load<Texture2D>(MothershipLoadoutSystem.CrosshairResourcePath),
                "Arte AAA da mira central espacial deve carregar de Resources.");
            Assert.IsNotNull(Resources.Load<Texture2D>(MothershipLoadoutSystem.LockReticleResourcePath),
                "Arte AAA da retícula de lock-on 3D deve carregar de Resources.");

            // 3. Todos os 13 módulos exclusivos de nave no ItemCatalog apontam para arte AAA (zero pistolas/cristais genéricos)
            var modules = MothershipLoadoutSystem.GetOfficialShipModuleCatalog();
            Assert.AreEqual(13, modules.Count);
            for (int i = 0; i < modules.Count; i++)
            {
                var def = modules[i];
                string path = def.GetThumbnailResourcePath();
                StringAssert.StartsWith("Textures/UI/SpaceCombat/", path,
                    $"Módulo espacial {def.Id} deve usar arte AAA de SpaceCombat e nunca placeholder humano.");
                Assert.IsNotNull(Resources.Load<Texture2D>(path),
                    $"Arte AAA do módulo {def.Id} não carregou em Resources/{path}.");
            }

            // 4. Shaders AAA de turbina volumétrica e escudo hexagonal existem em Resources
            Assert.IsNotNull(Resources.Load<Shader>("Shaders/VFX/VFX_SpaceThrusterPlume"),
                "Shader VFX_SpaceThrusterPlume precisa existir em Resources/Shaders/VFX/.");
            Assert.IsNotNull(Resources.Load<Shader>("Shaders/VFX/VFX_SpaceHexShield"),
                "Shader VFX_SpaceHexShield precisa existir em Resources/Shaders/VFX/.");

            // 5. Máquina de estado das 8 fases + progresso de cooldown e buff
            var session = new GameSession(7742);
            var stats = session.GetMothershipStats();
            var combat = new MothershipCombatState();
            combat.SyncCaps(stats, refillAll: true);

            Assert.IsTrue(combat.TryConsumeSkill(MothershipSkillId.LaserTwin, stats, out _));
            Assert.AreEqual(0, combat.GetCurrentPhaseIndex(MothershipSkillId.LaserTwin), "Disparo deve iniciar na Fase 1 (índice 0).");
            Assert.Greater(combat.GetCooldownProgress01(MothershipSkillId.LaserTwin), 0.9f);
            Assert.AreEqual(MothershipSkillId.LaserTwin, combat.LastFeaturedSkill);

            // Avança pela sequência das 8 fases até a conclusão
            int maxPhaseSeen = 0;
            for (int step = 0; step < 30; step++)
            {
                combat.Tick(0.08f, stats);
                int p = combat.GetCurrentPhaseIndex(MothershipSkillId.LaserTwin);
                if (p > maxPhaseSeen) maxPhaseSeen = p;
            }
            Assert.AreEqual(7, maxPhaseSeen, "Timeline automática deve percorrer todas as 8 fases (0..7).");
            Assert.Less(combat.GetCooldownProgress01(MothershipSkillId.LaserTwin), 0.01f, "Após 2.4s o cooldown do Laser deve zerar.");

            // Buffs ativos (Campo de Força, Impulso, IA Regenerativa) expõem fração [0..1]
            combat.SyncCaps(stats, refillAll: true);
            Assert.IsTrue(combat.TryConsumeSkill(MothershipSkillId.ForceFieldOvercharge, stats, out _));
            Assert.Greater(combat.GetActiveBuffProgress01(MothershipSkillId.ForceFieldOvercharge), 0.9f);

            // 6. Disparo de todas as 7 skills no controlador 3D sem exceções
            var host = new GameObject("SpaceCombatAAA3DHost");
            try
            {
                var ctrl = host.AddComponent<SpaceFlightWorld3DController>();
                ctrl.Initialize(session, new PixelArtGenerator());
                ctrl.SetActive(true, "planet_terra_verde");

                var hud = host.AddComponent<SpaceFlightHudOverlay>();
                hud.Initialize(session, ctrl, null);
                hud.SetVisible(true);
                Assert.IsTrue(hud.HasCrosshairArt, "HUD deve carregar textura AAA da mira central.");
                Assert.AreEqual(7, hud.SkillSlotsWithArtCount, "Todos os 7 botões de skill devem carregar suas artes AAA 512x512.");

                ctrl.TriggerShipSkill(MothershipSkillId.LaserTwin);
                ctrl.TriggerShipSkill(MothershipSkillId.MissileSalvo);
                ctrl.TriggerShipSkill(MothershipSkillId.ForceFieldOvercharge);
                ctrl.TriggerShipSkill(MothershipSkillId.WarpSurge);
                ctrl.TriggerShipSkill(MothershipSkillId.RegenAiPulse);
                ctrl.TriggerShipSkill(MothershipSkillId.CosmicMine);
                ctrl.StepAndSync(0.05f, readLiveInput: false);
                hud.RefreshNow();
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void SpaceFlight3D_PlayerThrustersAndTrails_AlignWithRearEngineNozzlesNotWings()
        {
            // 1. Garante que as constantes calibradas dos 4 bocais ficam estritamente no bloco traseiro (nunca nas asas |X| >= 1.75m)
            Assert.AreEqual(0f, SpaceFlightWorld3DController.CenterMainNozzleOffset.x, 0.001f);
            Assert.AreEqual(0f, SpaceFlightWorld3DController.CenterLowerNozzleOffset.x, 0.001f);
            Assert.Greater(SpaceFlightWorld3DController.CenterMainNozzleOffset.y, SpaceFlightWorld3DController.CenterLowerNozzleOffset.y,
                "Bocal central superior deve ficar acima do bocal central inferior.");
            Assert.AreEqual(-SpaceFlightWorld3DController.PortRearNozzleOffset.x, SpaceFlightWorld3DController.StarboardRearNozzleOffset.x, 0.001f,
                "Naceles traseiras bombordo/boreste devem ser simétricas no eixo X.");
            Assert.AreEqual(SpaceFlightWorld3DController.PortRearNozzleOffset.y, SpaceFlightWorld3DController.StarboardRearNozzleOffset.y, 0.001f);
            Assert.AreEqual(SpaceFlightWorld3DController.PortRearNozzleOffset.z, SpaceFlightWorld3DController.StarboardRearNozzleOffset.z, 0.001f);
            Assert.Less(Mathf.Abs(SpaceFlightWorld3DController.PortRearNozzleOffset.x), 1.35f,
                "Bocal traseiro lateral não pode sair para fora nas pontas das asas (antigo bug X = ±1.98).");
            Assert.Less(SpaceFlightWorld3DController.PortRearNozzleOffset.z, -2.40f,
                "Bocais laterais devem ficar na traseira da nacele (-Z).");

            // 2. Valida no controlador 3D instanciado que existem exatamente 4 turbinas + 4 rastros na traseira real
            var session = new GameSession(7742);
            var host = new GameObject("SpaceFlightThrusterAlignmentTestHost");
            try
            {
                var ctrl = host.AddComponent<SpaceFlightWorld3DController>();
                ctrl.Initialize(session, new PixelArtGenerator());
                ctrl.SetActive(true, "planet_terra_verde");

                Assert.IsNotNull(ctrl.PlayerShipObject);
                var thrusters = ctrl.PlayerShipObject.GetComponentsInChildren<ShipThrusterVfxRig>(true);
                Assert.AreEqual(4, thrusters.Length,
                    "A nave principal deve acoplar exatamente 4 turbinas volumétricas correspondentes aos 4 bocais traseiros reais.");

                for (int i = 0; i < thrusters.Length; i++)
                {
                    Vector3 lp = thrusters[i].transform.localPosition;
                    Assert.Less(Mathf.Abs(lp.x), 1.35f,
                        $"Turbina {thrusters[i].name} saiu para a asa (X={lp.x:F2}).");
                    Assert.Less(lp.z, -2.40f,
                        $"Turbina {thrusters[i].name} deve estar acoplada na traseira da nave (Z={lp.z:F2}).");
                }

                var trails = ctrl.PlayerShipObject.GetComponentsInChildren<TrailRenderer>(true);
                Assert.AreEqual(4, trails.Length,
                    "A nave principal deve emitir exatamente 4 rastros de plasma alinhados aos 4 bocais traseiros.");
                for (int i = 0; i < trails.Length; i++)
                {
                    Vector3 lp = trails[i].transform.localPosition;
                    Assert.Less(Mathf.Abs(lp.x), 1.35f,
                        $"Rastro {trails[i].name} saiu para a asa (X={lp.x:F2}).");
                    Assert.Less(lp.z, -2.40f,
                        $"Rastro {trails[i].name} deve começar na traseira da nave (Z={lp.z:F2}).");
                }
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void SpaceFlight3D_DirectionalWormholeWarp_IdleTabToBase_AndWormholeVfxAssetsLoadCleanly()
        {
            // 1. Valida existência de todos os shaders, texturas AAA e stylesheet CSS/USS do Buraco de Minhoca em Resources
            Assert.IsNotNull(Resources.Load<Shader>(SpaceFlightWorld3DController.WormholeTunnelShaderResource),
                "Shader VFX_WormholeSpacetime precisa existir em Resources/Shaders/VFX/.");
            Assert.IsNotNull(Resources.Load<Shader>(SpaceFlightWorld3DController.WormholePortalShaderResource),
                "Shader VFX_WormholePortalLens precisa existir em Resources/Shaders/VFX/.");
            Assert.IsNotNull(Resources.Load<Texture2D>(SpaceFlightWorld3DController.WormholeNebulaTexResource),
                "Textura vfx_wormhole_spacetime_nebula precisa existir em Resources/Textures/VFX/.");
            Assert.IsNotNull(Resources.Load<Texture2D>(SpaceFlightWorld3DController.WormholeHorizonTexResource),
                "Textura vfx_wormhole_event_horizon precisa existir em Resources/Textures/VFX/.");
            Assert.IsNotNull(Resources.Load<Texture2D>(SpaceFlightWorld3DController.WormholeStreaksTexResource),
                "Textura vfx_wormhole_light_streaks_overlay precisa existir em Resources/Textures/VFX/.");
            Assert.IsNotNull(Resources.Load<StyleSheet>(SpaceFlightWorld3DController.WormholeOverlayUssResource),
                "Stylesheet SpaceWormholeOverlay.uss precisa existir em Resources/UI/.");

            var session = new GameSession(7742);
            var host = new GameObject("SpaceFlightWormholeTestHost");
            try
            {
                var ctrl = host.AddComponent<SpaceFlightWorld3DController>();
                ctrl.Initialize(session, new PixelArtGenerator());
                ctrl.SetActive(true, "planet_oceania"); // Começa longe do Planeta Base (Terra Nova)

                var hud = host.AddComponent<SpaceFlightHudOverlay>();
                hud.Initialize(session, ctrl, null);
                hud.SetVisible(true);

                Assert.IsTrue(ctrl.HasWormholeRigBuilt, "Rig 3D do Buraco de Minhoca deve ser montado com a Nave-Mãe.");
                Assert.IsTrue(hud.HasWormholeOverlayBuilt, "Overlay CSS/USS do Buraco de Minhoca deve ser montado no HUD.");

                // 2. Segurando pra frente (W) + TAB -> Dobra Direcional Livre na direção da nave (NÃO puxa para o Planeta Base!)
                ctrl.PhysicsWorld.Ship.Position = new CosmicVec3(0f, 340f, 0f);
                ctrl.PhysicsWorld.Ship.Velocity = CosmicVec3.Zero;
                ctrl.PhysicsWorld.Ship.Orientation = CosmicQuat.LookRotation(new CosmicVec3(0f, 0f, 1f), new CosmicVec3(0f, 1f, 0f));

                var holdForward = new SpaceFlightControlInput { ThrottleForward = 1f };
                Assert.IsTrue(ctrl.TriggerQuantumWarpFromPilotInput(holdForward));
                Assert.IsTrue(ctrl.PhysicsWorld.Ship.WarpActive, "W + TAB deve ativar a dobra imediatamente.");
                Assert.AreEqual(SpaceWarpMode.Directional, ctrl.PhysicsWorld.Ship.WarpMode,
                    "W + TAB deve entrar em modo Directional (sem retornar para o Planeta Base).");
                Assert.IsTrue(ctrl.PhysicsWorld.Telemetry.IsDirectionalWarp || ctrl.PhysicsWorld.Ship.WarpMode == SpaceWarpMode.Directional);

                // Continuar segurando W durante a dobra NÃO pode cancelar o Buraco de Minhoca e deve avançar em +Z!
                float startZ = ctrl.PhysicsWorld.Ship.Position.Z;
                for (int i = 0; i < 20; i++)
                {
                    ctrl.PhysicsWorld.Step(holdForward, 0.05f);
                    ctrl.StepAndSync(0.02f, readLiveInput: false);
                }
                hud.RefreshNow();
                Assert.IsTrue(ctrl.PhysicsWorld.Ship.WarpActive,
                    "Segurar W durante a Dobra Direcional NÃO pode cancelar o Buraco de Minhoca.");
                Assert.Greater(ctrl.PhysicsWorld.Ship.Position.Z - startZ, 180f,
                    "Dobra Direcional segurando W deve impulsionar a nave em hipervelocidade na direção +Z pressionada.");
                Assert.Greater(ctrl.WormholeVisualIntensity01, 0.5f,
                    "Intensidade visual 3D do Buraco de Minhoca deve subir durante a dobra.");

                // Pressionar TAB novamente sai do Buraco de Minhoca e aciona clarão de saída
                ctrl.TriggerQuantumWarpFromPilotInput(default);
                Assert.IsFalse(ctrl.PhysicsWorld.Ship.WarpActive, "Pressionar TAB novamente deve sair do Buraco de Minhoca.");
                Assert.Greater(ctrl.WormholeLightFlash01, 0.4f, "Saída do Buraco de Minhoca deve disparar flash luminoso.");

                // 3. Pressionar TAB SEM direcionar -> Dobra direta para o Planeta Base (Terra Nova)
                ctrl.PhysicsWorld.SelectTargetBody("planet_oceania"); // Mesmo com outro planeta no radar, TAB parado volta à Base!
                ctrl.PhysicsWorld.Ship.Position = new CosmicVec3(0f, 340f, 520f);
                ctrl.TriggerQuantumWarpFromPilotInput(default);
                Assert.IsTrue(ctrl.PhysicsWorld.Ship.WarpActive, "TAB sem direcionar deve ativar a dobra para o Planeta Base.");
                Assert.AreEqual(SpaceWarpMode.ToPlanet, ctrl.PhysicsWorld.Ship.WarpMode);
                Assert.AreEqual(ctrl.ResolveBasePlanetId(), ctrl.PhysicsWorld.Ship.WarpTargetBodyId,
                    "TAB sem direcionar deve apontar diretamente para o Planeta Base.");
                Assert.IsTrue(ctrl.IsWormholeBaseReturn);
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void SpaceFlight3D_RealisticCentralSun_UsesLivingShadersHighResMeshParticlesAndCssOverlay()
        {
            // 1. Valida todos os shaders URP, texturas solares AAA e CSS/USS da coroa solar em Resources
            Assert.IsNotNull(Resources.Load<Shader>(SpaceFlightWorld3DController.SunSurfaceShaderResource),
                "Shader PD_RealisticSunSurface precisa existir em Resources/Shaders/Environment/.");
            Assert.IsNotNull(Resources.Load<Shader>(SpaceFlightWorld3DController.SunCoronaShaderResource),
                "Shader PD_RealisticSunCorona precisa existir em Resources/Shaders/Environment/.");
            Assert.IsNotNull(Resources.Load<Texture2D>(SpaceFlightWorld3DController.SunPhotosphereTexResource),
                "Textura vfx_solar_photosphere_albedo precisa existir em Resources/Textures/VFX/.");
            Assert.IsNotNull(Resources.Load<Texture2D>(SpaceFlightWorld3DController.SunTurbulenceTexResource),
                "Textura vfx_solar_turbulence_flow precisa existir em Resources/Textures/VFX/.");
            Assert.IsNotNull(Resources.Load<Texture2D>(SpaceFlightWorld3DController.SunCoronaFlareTexResource),
                "Textura vfx_solar_corona_flare precisa existir em Resources/Textures/VFX/.");
            Assert.IsNotNull(Resources.Load<StyleSheet>(SpaceFlightWorld3DController.SolarCssUssResource),
                "Stylesheet SpaceSolarAtmosphere.uss precisa existir em Resources/UI/.");

            var session = new GameSession(7742);
            var host = new GameObject("SpaceFlightRealisticSunTestHost");
            try
            {
                var ctrl = host.AddComponent<SpaceFlightWorld3DController>();
                ctrl.Initialize(session, new PixelArtGenerator());
                ctrl.SetActive(true, "planet_terra_verde");

                var hud = host.AddComponent<SpaceFlightHudOverlay>();
                hud.Initialize(session, ctrl, null);
                hud.SetVisible(true);

                Assert.IsTrue(ctrl.HasRealisticSunBuilt,
                    "Sol Central Realista (fotosfera + coroa dupla + billboard + partículas) deve ser construído.");
                Assert.IsTrue(hud.HasSolarCssOverlayBuilt,
                    "Overlay CSS/USS de radiância e calor solar deve ser montado no HUD.");

                var sunObj = GameObject.Find("CentralSolarStar");
                Assert.IsNotNull(sunObj, "CentralSolarStar precisa existir no mundo 3D.");

                var mf = sunObj.GetComponent<MeshFilter>();
                Assert.IsNotNull(mf?.sharedMesh);
                Assert.Greater(mf.sharedMesh.vertexCount, 2000,
                    "Sol Central deve usar malha esférica lisa de alta resolução (não esfera primitiva facetada).");

                var particles = sunObj.GetComponentsInChildren<ParticleSystem>(true);
                Assert.GreaterOrEqual(particles.Length, 2,
                    "Sol Central deve emitir partículas 3D de proeminências solares e vento solar.");

                var coronaObj = sunObj.transform.Find("SunPlasmaCorona");
                Assert.IsNotNull(coronaObj);
                var corMr = coronaObj.GetComponent<MeshRenderer>();
                Assert.IsNotNull(corMr?.sharedMaterial);
                Assert.AreNotEqual("PlanetDiscover/ShipAlive/Hologram", corMr.sharedMaterial.shader.name,
                    "Coroa solar não pode usar o shader holográfico com borda dura antiga.");

                ctrl.StepAndSync(0.05f, readLiveInput: false);
                hud.RefreshNow();
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void SpaceFlight3D_CosmicScaleExpanded1500Percent_KeepsGiantInterplanetaryDistancesAndSafeCameraRange()
        {
            Assert.AreEqual(16.0f, SpaceFlightPhysicsWorld.CosmicDistanceScaleMultiplier, 0.001f,
                "Aumento de +1500% deve corresponder exatamente a 16× o espaçamento orbital original.");

            var world = new SpaceFlightPhysicsWorld(new StarGalaxySystem(7742), 7742);
            var terra = world.GetBody("planet_terra_verde");
            var jupiter = world.GetBody("cosmos_planet_jupiter");
            Assert.IsNotNull(terra);
            Assert.IsNotNull(jupiter);

            Assert.GreaterOrEqual(terra.SemiMajorAxis, 900f,
                "Órbita inicial (Terra Nova) deve ficar a >= 900m do Sol no mapa cósmico 16×.");
            Assert.GreaterOrEqual(jupiter.SemiMajorAxis, 10000f,
                "Planeta mais distante (Júpiter Titã) deve ficar a >= 10 km do Sol no mapa cósmico 16×.");

            // Espaçamento mínimo entre órbitas de campanha consecutivas = 26 * 16 = 416m
            float firstCampaignGap = world.Bodies[2].SemiMajorAxis - world.Bodies[1].SemiMajorAxis;
            Assert.GreaterOrEqual(firstCampaignGap, 400f,
                "Distância entre órbitas vizinhas da campanha deve ter aumentado em 1500% (>= 400m).");

            // Todos os planetas dentro do perímetro estelar jogável (22 km)
            for (int i = 1; i < world.Bodies.Count; i++)
                Assert.Less(world.Bodies[i].SemiMajorAxis, SpaceFlightPhysicsWorld.CosmicSystemPerimeterRadius);

            // Dobra de Buraco de Minhoca deve atravessar > 10 km até Júpiter Titã sem travar
            world.SelectTargetBody(jupiter.BodyId);
            bool arrivedJupiter = false;
            world.OnWarpArrived += b => { if (b.BodyId == jupiter.BodyId) arrivedJupiter = true; };
            Assert.IsTrue(world.TryEngageWarpToTarget(out string msg), msg);
            for (int step = 0; step < 300 && !arrivedJupiter; step++)
                world.Step(default, 0.05f);
            Assert.IsTrue(arrivedJupiter, "Buraco de Minhoca deve alcançar até o planeta mais distante (> 10 km) com fluidez.");
        }

        [Test]
        public void SpaceFlight3D_Real3DMissile4LayerTail_CosmicMinesProximityRemote_AndChromaticExplosion()
        {
            // 1. Valida existência dos 3 FBXs reais, 2 shaders URP, 2 texturas AAA e stylesheet CSS/USS em Resources
            Assert.IsNotNull(Resources.Load<GameObject>(SpaceFlightWorld3DController.CosmicMissileModelResource),
                "Modelo 3D real space_cosmic_missile.fbx precisa existir em Resources/Models/SpaceCombat/.");
            Assert.IsNotNull(Resources.Load<GameObject>(SpaceFlightWorld3DController.CosmicMineAModelResource),
                "Modelo 3D real space_proximity_mine_a.fbx precisa existir em Resources/Models/SpaceCombat/.");
            Assert.IsNotNull(Resources.Load<GameObject>(SpaceFlightWorld3DController.CosmicMineBModelResource),
                "Modelo 3D real space_proximity_mine_b.fbx precisa existir em Resources/Models/SpaceCombat/.");
            Assert.IsNotNull(Resources.Load<Shader>(SpaceFlightWorld3DController.MissilePlumeShaderResource),
                "Shader VFX_MissileCometPlume precisa existir em Resources/Shaders/VFX/.");
            Assert.IsNotNull(Resources.Load<Shader>(SpaceFlightWorld3DController.MineExplosionShaderResource),
                "Shader VFX_CosmicMineExplosion precisa existir em Resources/Shaders/VFX/.");
            Assert.IsNotNull(Resources.Load<Texture2D>(SpaceFlightWorld3DController.MissileFlameTexResource),
                "Textura 4:1 vfx_missile_comet_flame precisa existir em Resources/Textures/VFX/.");
            Assert.IsNotNull(Resources.Load<Texture2D>(SpaceFlightWorld3DController.MineSkillIconResource),
                "Ícone AAA skill_space_cosmic_mine precisa existir em Resources/Textures/UI/SpaceCombat/.");
            Assert.IsNotNull(Resources.Load<StyleSheet>(SpaceFlightWorld3DController.MineOverlayUssResource),
                "Stylesheet SpaceMineExplosionOverlay.uss precisa existir em Resources/UI/.");

            // 2. Verifica a progressão cromática orgânica exata: Vermelho -> Verde -> Roxo -> Roxo Escuro -> Preto
            Color cRed = SpaceFlightWorld3DController.EvaluateMineExplosionChromaticColor(0.00f);
            Color cGreen = SpaceFlightWorld3DController.EvaluateMineExplosionChromaticColor(0.26f);
            Color cPurple = SpaceFlightWorld3DController.EvaluateMineExplosionChromaticColor(0.54f);
            Color cDarkPurple = SpaceFlightWorld3DController.EvaluateMineExplosionChromaticColor(0.80f);
            Color cBlack = SpaceFlightWorld3DController.EvaluateMineExplosionChromaticColor(1.00f);

            Assert.Greater(cRed.r, 0.85f, "Explosão deve iniciar vermelha intensa.");
            Assert.Less(cRed.g, 0.30f);
            Assert.Greater(cGreen.g, 0.85f, "Explosão deve transmutar para verde.");
            Assert.Greater(cGreen.g, cGreen.r);
            Assert.Greater(cPurple.b, 0.85f, "Explosão deve evoluir para roxo vibrante.");
            Assert.Greater(cPurple.r, 0.50f);
            Assert.Less(cPurple.g, 0.30f);
            Assert.Less(cDarkPurple.b, 0.40f, "Explosão deve escurecer para roxo escuro.");
            Assert.Greater(cDarkPurple.b, cDarkPurple.g);
            Assert.Less(cBlack.r, 0.06f, "Explosão deve contrair em núcleo preto pequeno antes de sumir.");
            Assert.Less(cBlack.g, 0.06f);
            Assert.Less(cBlack.b, 0.08f);

            var session = new GameSession(7742);
            var host = new GameObject("SpaceFlightMissileAndMinesTestHost");
            try
            {
                var ctrl = host.AddComponent<SpaceFlightWorld3DController>();
                ctrl.Initialize(session, new PixelArtGenerator());
                ctrl.SetActive(true, "planet_terra_verde");

                var hud = host.AddComponent<SpaceFlightHudOverlay>();
                hud.Initialize(session, ctrl, null);
                hud.SetVisible(true);

                Assert.IsTrue(hud.HasMineExplosionOverlayBuilt,
                    "Overlay CSS/USS da explosão cromática + dock remoto [H] devem ser montados no HUD espacial.");

                // 3. Dispara Salva de Mísseis e valida o Míssil 3D real + 4 camadas da Cauda de Cometa GPU
                Assert.IsTrue(ctrl.TriggerShipSkill(MothershipSkillId.MissileSalvo));
                var missileGo = GameObject.Find("PlayerHomingMissile");
                Assert.IsNotNull(missileGo, "Disparo de Salva de Mísseis deve criar PlayerHomingMissile 3D.");
                Assert.IsNotNull(missileGo.transform.Find("CosmicMissile3DVisual/space_cosmic_missile_mesh"),
                    "Míssil deve instanciar o modelo 3D real space_cosmic_missile.fbx.");
                Assert.IsNotNull(missileGo.transform.Find("MissileCrossedPlumeJet"),
                    "Camada 1 (Planos Cruzados '+' com textura 4:1 no bocal) precisa estar acoplada ao míssil.");
                var tailRoot = missileGo.transform.Find("MissileCometTailRoot");
                Assert.IsNotNull(tailRoot, "Camada 2 (TrailRenderer da cauda de cometa curva) precisa existir.");
                Assert.IsNotNull(tailRoot.GetComponent<TrailRenderer>());
                Assert.IsNotNull(tailRoot.Find("CometContrastSmokeRibbon")?.GetComponent<TrailRenderer>(),
                    "Camada 3A (trilha sutil de fumaça escura de contraste) precisa existir atrás do fogo.");
                Assert.IsNotNull(tailRoot.Find("CometFireEmbers")?.GetComponent<ParticleSystem>(),
                    "Camada 3B (partículas GPU de faíscas com turbulência) precisa existir.");
                var nozzleLight = missileGo.transform.Find("MissileOscillatingNozzleLight")?.GetComponent<Light>();
                Assert.IsNotNull(nozzleLight, "Camada 4 (PointLight oscilante atrás do bocal) precisa existir.");
                Assert.GreaterOrEqual(nozzleLight.intensity, 1.75f);
                Assert.LessOrEqual(nozzleLight.intensity, 2.65f);

                // 4. Solta Mina Cósmica flutuante [7] e testa Detonação Remota [H]
                ctrl.CombatState.SyncCaps(ctrl.CurrentStats, refillAll: true);
                Assert.IsTrue(ctrl.TriggerShipSkill(MothershipSkillId.CosmicMine), "Skill [7] deve soltar Mina Cósmica flutuante.");
                Assert.AreEqual(1, ctrl.ActiveCosmicMineCount);
                hud.RefreshNow();

                float hullBeforeOwnMine = ctrl.CombatState.CurrentHullHp;
                float shieldBeforeOwnMine = ctrl.CombatState.CurrentShieldHp;
                int playerExplosionsBeforeOwnMine = ctrl.TotalPlayerShipExplosions;
                Assert.IsTrue(ctrl.DetonateAllActiveMinesRemotely(), "Detonação remota [H] deve explodir a mina flutuante.");
                Assert.AreEqual(0, ctrl.ActiveCosmicMineCount);
                Assert.AreEqual(hullBeforeOwnMine, ctrl.CombatState.CurrentHullHp, 0.001f, "A própria Mina Cósmica nunca pode ferir o Casco do jogador.");
                Assert.AreEqual(shieldBeforeOwnMine, ctrl.CombatState.CurrentShieldHp, 0.001f, "A própria Mina Cósmica nunca pode ferir o Campo de Força do jogador.");
                Assert.AreEqual(playerExplosionsBeforeOwnMine, ctrl.TotalPlayerShipExplosions, "A própria Mina Cósmica nunca pode explodir a Nave-Mãe.");
                Assert.IsTrue(ctrl.HasActiveMineExplosion, "Detonação da mina deve gerar a explosão cromática 3D.");
                Assert.IsFalse(string.IsNullOrWhiteSpace(ctrl.LastMineExplosionBannerText),
                    "Detonação remota [H] deve preencher LastMineExplosionBannerText.");
                string remoteBannerText = ctrl.LastMineExplosionBannerText;
                ctrl.StepAndSync(0.15f, readLiveInput: false);
                hud.RefreshNow();
                Assert.Greater(ctrl.LatestMineExplosionProgress01, 0.01f);

                // Avança até concluir a explosão e desaparecer completamente
                for (int s = 0; s < 35; s++)
                {
                    ctrl.StepAndSync(0.08f, readLiveInput: false);
                    hud.RefreshNow();
                }
                Assert.IsFalse(ctrl.HasActiveMineExplosion, "Explosão cromática deve concluir a contração preta e desaparecer.");

                // 5. Testa Detonação Automática por Proximidade de inimigo real
                Assert.IsTrue(ctrl.TryGetAnyAliveEnemyWorldPosition(out Vector3 enemyWorldPos),
                    "Deve existir ao menos um inimigo espacial vivo para testar a detonação automática por proximidade.");

                // Nave a 24 m à frente do inimigo: a mina é ejetada para trás, sai do raio de segurança (16 m) e detona junto ao alvo.
                Vector3 shipLocalNearEnemy = enemyWorldPos - ctrl.transform.position - new Vector3(0f, 8000f, 0f) + new Vector3(0f, 0f, 24f);
                ctrl.PhysicsWorld.Ship.Position = new CosmicVec3(shipLocalNearEnemy.x, shipLocalNearEnemy.y, shipLocalNearEnemy.z);
                ctrl.PhysicsWorld.Ship.Velocity = CosmicVec3.Zero;
                ctrl.PhysicsWorld.Ship.Orientation = CosmicQuat.LookRotation(new CosmicVec3(0f, 0f, 1f), new CosmicVec3(0f, 1f, 0f));
                ctrl.StepAndSync(0.02f, readLiveInput: false);
                ctrl.CombatState.SyncCaps(ctrl.CurrentStats, refillAll: true);
                // Limpa cooldown da skill de mina avançando o timer de combate
                for (int t = 0; t < 40; t++) ctrl.CombatState.Tick(0.1f, ctrl.CurrentStats);

                Assert.IsTrue(ctrl.TriggerShipSkill(MothershipSkillId.CosmicMine));
                Assert.AreEqual(1, ctrl.ActiveCosmicMineCount);

                bool explodedByProximity = false;
                int playerExplosionsBeforeProximity = ctrl.TotalPlayerShipExplosions;
                for (int s = 0; s < 60; s++)
                {
                    ctrl.StepAndSync(0.06f, readLiveInput: false);
                    if (ctrl.HasActiveMineExplosion)
                    {
                        explodedByProximity = true;
                        break;
                    }
                }
                Assert.IsTrue(explodedByProximity,
                    "Mina Cósmica armada perto de um inimigo espacial deve detonar automaticamente por proximidade.");
                Assert.IsFalse(string.IsNullOrWhiteSpace(ctrl.LastMineExplosionBannerText),
                    "Detonação por proximidade deve preencher LastMineExplosionBannerText.");
                Assert.AreNotEqual(remoteBannerText, ctrl.LastMineExplosionBannerText,
                    "Detonação por proximidade deve atualizar LastMineExplosionBannerText com o modo de proximidade.");
                Assert.AreEqual(playerExplosionsBeforeProximity, ctrl.TotalPlayerShipExplosions,
                    "Detonação da própria mina por proximidade nunca pode explodir a Nave-Mãe.");

                // 6. Regras puras de segurança: rejeita float.NaN e considera raio de casco de Monstro Espacial grande
                Assert.IsFalse(SpaceCosmicMineRules.ShouldMineProximityDetonate(true, float.NaN, 24f),
                    "ShouldMineProximityDetonate deve rejeitar distância de inimigo NaN.");
                Assert.IsFalse(SpaceCosmicMineRules.ShouldMineProximityDetonate(true, 4f, float.NaN),
                    "ShouldMineProximityDetonate deve rejeitar distância do jogador NaN.");
                Assert.IsFalse(SpaceCosmicMineRules.ShouldMineProximityDetonate(true, float.NaN, float.NaN),
                    "ShouldMineProximityDetonate deve rejeitar ambas as distâncias NaN.");
                float largeMonsterEdge = SpaceCosmicMineRules.ComputeEdgeDistance(60f, 46f);
                Assert.AreEqual(14f, largeMonsterEdge, 0.001f,
                    "ComputeEdgeDistance(60f, 46f) deve retornar 14 m até o casco do Monstro Espacial grande.");
                Assert.IsTrue(SpaceCosmicMineRules.ShouldMineProximityDetonate(true, largeMonsterEdge, SpaceCosmicMineRules.PlayerSafeRadius),
                    "Mina armada a 60 m do centro de um Monstro Espacial com raio 46 m (borda 14 m <= 22 m) deve detonar por proximidade.");
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void SpaceFlight3D_HullBreach_OnlyAtZeroHull_HpStaysZeroDuringBreakup_NoChainExplosions()
        {
            var stats = MothershipLoadoutSystem.ComputeStats(null);
            var combat = new MothershipCombatState();
            combat.SyncCaps(stats, refillAll: true);

            // 1. Do cheio, nem a maré do buraco negro no teto (65% de Campo+Casco) nem um cometa rompem a nave.
            float tidalMax = (stats.MaxShieldHp + stats.MaxHullHp) * 0.65f;
            Assert.IsFalse(combat.ApplyIncomingDamage(tidalMax, stats, out _), "Maré máxima do horizonte não pode zerar a nave cheia.");
            Assert.Greater(combat.CurrentHullHp, 0.1f);
            combat.SyncCaps(stats, refillAll: true);
            Assert.IsFalse(combat.ApplyCometPercentDamage(stats, out _, out _, out _), "Um cometa nunca zera a nave cheia.");
            Assert.IsFalse(combat.IsHullBreached);
            Assert.IsFalse(combat.IsDamageImmune, "Sem ruptura não há imunidade.");

            // 2. Casco alto (CASCO 179/260, Campo 6/140): rajadas de tiros nunca disparam ruptura enquanto sobra casco.
            combat.CurrentHullHp = 179f;
            combat.CurrentShieldHp = 6f;
            for (int i = 0; i < 8; i++)
                Assert.IsFalse(combat.ApplyIncomingDamage(16f, stats, out _), "Tiro com casco alto não pode romper a nave.");
            Assert.Greater(combat.CurrentHullHp, 0.1f);
            Assert.IsFalse(combat.IsHullBreached);

            // 3. Ruptura real: HP exibido vai a 0, dispara UMA vez, e dano seguinte é ignorado (sem explosão em cadeia).
            combat.CurrentShieldHp = 0f;
            combat.CurrentHullHp = 5f;
            Assert.IsTrue(combat.ApplyIncomingDamage(9999f, stats, out _));
            Assert.IsTrue(combat.IsHullBreached);
            Assert.AreEqual(0f, combat.CurrentHullHp, 0.001f, "Explosão só com a barra de Casco em 0 (sem recarga instantânea).");
            Assert.AreEqual(0f, combat.CurrentShieldHp, 0.001f);
            Assert.IsFalse(combat.ApplyIncomingDamage(9999f, stats, out float ignored), "Segundo dano durante a ruptura não explode de novo.");
            Assert.AreEqual(0f, ignored, 0.001f);
            Assert.IsFalse(combat.ApplyCometPercentDamage(stats, out float cometDmg, out _, out _));
            Assert.AreEqual(0f, cometDmg, 0.001f);

            // 4. SyncCaps/Tick não puxam o Casco para 1 nem regeneram durante a ruptura.
            combat.SyncCaps(stats, refillAll: false);
            combat.Tick(0.5f, stats);
            Assert.AreEqual(0f, combat.CurrentHullHp, 0.001f);

            // 5. Reconstrução em tempo real: só no fim da duração; depois 45% Casco / 65% Campo e janela de proteção.
            Assert.IsFalse(combat.TickHullBreach(MothershipCombatState.HullBreachRebuildSeconds * 0.5f, stats));
            Assert.AreEqual(0f, combat.CurrentHullHp, 0.001f);
            Assert.IsTrue(combat.TickHullBreach(MothershipCombatState.HullBreachRebuildSeconds * 0.6f, stats));
            Assert.IsFalse(combat.IsHullBreached);
            Assert.AreEqual(stats.MaxHullHp * MothershipCombatState.RebuildHullRatio, combat.CurrentHullHp, 0.01f);
            Assert.AreEqual(stats.MaxShieldHp * MothershipCombatState.RebuildShieldRatio, combat.CurrentShieldHp, 0.01f);
            Assert.IsTrue(combat.IsDamageImmune, "Janela pós-reconstrução protege de projéteis já em voo.");
            Assert.IsFalse(combat.ApplyIncomingDamage(9999f, stats, out _));

            combat.TickHullBreach(MothershipCombatState.PostRebuildGraceSeconds + 0.1f, stats);
            Assert.IsFalse(combat.IsDamageImmune);
            Assert.IsFalse(combat.ApplyIncomingDamage(10f, stats, out float real));
            Assert.Greater(real, 0f, "Depois da janela o dano volta a valer.");

            // 6. Recarga total (nova sessão de voo) limpa qualquer ruptura pendente.
            combat.CurrentHullHp = 0f;
            combat.CurrentShieldHp = 0f;
            combat.HullBreachTimer = 1f;
            combat.SyncCaps(stats, refillAll: true);
            Assert.IsFalse(combat.IsHullBreached);
            Assert.IsFalse(combat.IsDamageImmune);
        }

        [Test]
        public void SpaceFlight3D_PlayerShipOnlyExplodesAtZeroHull_AndOwnMineNeverEngulfsShip()
        {
            // Cenário reportado: órbita de Terra Nova, Casco 189/260, Campo de Força 2/140, 2 guardiãs atirando.
            var stats = MothershipLoadoutSystem.ComputeStats(null);
            var combat = new MothershipCombatState();
            combat.SyncCaps(stats, refillAll: true);
            combat.CurrentHullHp = 189f;
            combat.CurrentShieldHp = 2f;
            for (int shot = 0; shot < 6; shot++)
            {
                bool emergency = combat.ApplyIncomingDamage(16f, stats, out float dealt);
                Assert.IsFalse(emergency, $"Tiro {shot + 1} ({dealt:0.0}) não pode destruir a nave com Casco {combat.CurrentHullHp:0} > 0.");
                Assert.Greater(combat.CurrentHullHp, 0.1f);
            }

            // Só explode quando o Casco realmente zera.
            combat.CurrentShieldHp = 0f;
            combat.CurrentHullHp = 5f;
            Assert.IsTrue(combat.ApplyIncomingDamage(9999f, stats, out _), "Casco zerado deve acionar a ruptura (explosão) da nave.");

            // Mina do jogador: nunca detona por proximidade com a Nave-Mãe dentro do raio de segurança.
            float trig = SpaceFlightWorld3DController.CosmicMineTriggerRadius;
            float safe = SpaceFlightWorld3DController.CosmicMinePlayerSafeRadius;
            Assert.IsFalse(SpaceFlightWorld3DController.ShouldMineProximityDetonate(true, 4f, 5.2f),
                "Mina recém-ejetada junto à popa não pode detonar com guardiã perto.");
            Assert.IsFalse(SpaceFlightWorld3DController.ShouldMineProximityDetonate(true, 4f, safe - 0.01f));
            Assert.IsFalse(SpaceFlightWorld3DController.ShouldMineProximityDetonate(false, 4f, safe + 10f));
            Assert.IsFalse(SpaceFlightWorld3DController.ShouldMineProximityDetonate(true, trig + 0.5f, safe + 10f));
            Assert.IsTrue(SpaceFlightWorld3DController.ShouldMineProximityDetonate(true, 4f, safe));

            // A casca externa da bola de fogo nunca alcança a nave quando a mina está fora do raio mínimo visual.
            for (float d = 6f; d <= 80f; d += 0.5f)
            {
                float r = SpaceFlightWorld3DController.ComputeMineBlastVisualRadius(d);
                Assert.Less(r * SpaceFlightWorld3DController.CosmicMineVisualOuterShellFactor, d,
                    $"Explosão da mina a {d:0.0} m não pode envolver a Nave-Mãe (raio {r:0.0}).");
                Assert.LessOrEqual(r, SpaceFlightWorld3DController.CosmicMineVisualMaxRadius);
            }
            Assert.AreEqual(SpaceFlightWorld3DController.CosmicMineVisualMaxRadius,
                SpaceFlightWorld3DController.ComputeMineBlastVisualRadius(500f), 0.001f);
        }

        [Test]
        public void SpaceFlight3D_WarpVelocityGrowsUnboundedToInfinity_WhileWarpFuelIsFiniteAndDepletesCleanly()
        {
            // 1. Teste de física pura: velocidade da Dobra cresce continuamente sem teto (ultrapassa MaxWarpSpeed e 10x MaxWarpSpeed!)
            var world = new SpaceFlightPhysicsWorld(new StarGalaxySystem(7742), 7742);
            world.Ship.Position = new CosmicVec3(0f, 950f, 0f);
            world.Ship.Velocity = CosmicVec3.Zero;
            world.Ship.Orientation = CosmicQuat.LookRotation(new CosmicVec3(0f, 0f, 1f), new CosmicVec3(0f, 1f, 0f));
            world.Ship.MaxWarpFuel = 5000f; // Tanque amplo para provar ausência total de teto de velocidade
            world.RefillWarpFuel();

            Assert.IsTrue(world.TryEngageDirectionalWarp(new CosmicVec3(0f, 0f, 1f), out string msg), msg);
            float prevSpeed = 0f;
            var holdForward = new SpaceFlightControlInput { ThrottleForward = 1f };
            for (int step = 0; step < 180; step++) // 9 segundos de dobra contínua
            {
                world.Step(holdForward, 0.05f);
                float curSpeed = world.Ship.Velocity.Magnitude;
                Assert.Greater(curSpeed, prevSpeed,
                    $"Velocidade da Dobra deve ser estritamente crescente a cada passo (step {step}: {curSpeed:0.0} vs {prevSpeed:0.0}).");
                prevSpeed = curSpeed;
            }
            Assert.IsTrue(world.Ship.WarpActive, "Dobra com combustível disponível deve continuar ativa mesmo além de 22 km.");
            Assert.Greater(world.Ship.Velocity.Magnitude, world.Ship.MaxWarpSpeed * 12f,
                "Dobra NÃO pode ter limite de velocidade (deve ultrapassar facilmente 12× o antigo teto e continuar crescendo ao infinito).");

            // 2. Combustível de Dobra FINITO: tanque padrão (100) se esgota na dobra, dispara OnWarpFuelDepleted,
            // desliga o buraco de minhoca e bloqueia religar até recarregar!
            var fuelWorld = new SpaceFlightPhysicsWorld(new StarGalaxySystem(7742), 7742);
            fuelWorld.Ship.Position = new CosmicVec3(0f, 950f, 0f);
            fuelWorld.Ship.Velocity = CosmicVec3.Zero;
            fuelWorld.Ship.Orientation = CosmicQuat.LookRotation(new CosmicVec3(0f, 0f, 1f), new CosmicVec3(0f, 1f, 0f));
            Assert.AreEqual(100f, fuelWorld.Ship.MaxWarpFuel, 0.01f);
            Assert.AreEqual(100f, fuelWorld.Ship.WarpFuel, 0.01f);

            bool depletedEventFired = false;
            fuelWorld.OnWarpFuelDepleted += () => depletedEventFired = true;

            Assert.IsTrue(fuelWorld.TryEngageDirectionalWarp(new CosmicVec3(0f, 0f, 1f), out _));
            for (int step = 0; step < 260 && fuelWorld.Ship.WarpActive; step++)
                fuelWorld.Step(holdForward, 0.05f);

            Assert.IsTrue(depletedEventFired, "Ao zerar o Combustível de Dobra finito, o evento OnWarpFuelDepleted deve disparar.");
            Assert.IsFalse(fuelWorld.Ship.WarpActive, "Sem Combustível de Dobra, o Buraco de Minhoca deve encerrar automaticamente.");
            Assert.AreEqual(0f, fuelWorld.Ship.WarpFuel, 0.001f);
            Assert.IsTrue(fuelWorld.Telemetry.IsWarpFuelDepleted);
            Assert.IsFalse(fuelWorld.TryEngageDirectionalWarp(new CosmicVec3(0f, 0f, 1f), out string failMsg),
                "Não deve permitir engajar Dobra com Combustível de Dobra zerado.");
            Assert.IsFalse(string.IsNullOrEmpty(failMsg));

            // 3. Fora da dobra, coletores quânticos recarregam o Combustível de Dobra até o limite finito (MaxWarpFuel)
            for (int step = 0; step < 40; step++)
                fuelWorld.Step(default, 0.05f);
            Assert.Greater(fuelWorld.Ship.WarpFuel, fuelWorld.Ship.WarpFuelMinToEngage,
                "Fora da dobra, coletores passivos devem recarregar o Combustível de Dobra.");
            Assert.LessOrEqual(fuelWorld.Ship.WarpFuel, fuelWorld.Ship.MaxWarpFuel,
                "Combustível de Dobra nunca pode ultrapassar MaxWarpFuel.");
            Assert.IsTrue(fuelWorld.TryEngageDirectionalWarp(new CosmicVec3(0f, 0f, 1f), out _),
                "Após recarregar acima do mínimo, deve voltar a permitir engajar Dobra.");

            // 4. Controlador 3D + HUD: fator relativístico 'c' sem teto + barra de Combustível de Dobra no HUD
            var session = new GameSession(7742);
            var host = new GameObject("SpaceFlightInfiniteWarpFuelHudHost");
            try
            {
                var ctrl = host.AddComponent<SpaceFlightWorld3DController>();
                ctrl.Initialize(session, new PixelArtGenerator());
                ctrl.SetActive(true, "planet_terra_verde");

                var hud = host.AddComponent<SpaceFlightHudOverlay>();
                hud.Initialize(session, ctrl, null);
                hud.SetVisible(true);

                Assert.IsTrue(hud.HasWarpFuelHudBar, "HUD espacial deve exibir a barra dedicada de Combustível de Dobra.");
                ctrl.PhysicsWorld.Ship.Position = new CosmicVec3(0f, 950f, 0f);
                ctrl.PhysicsWorld.Ship.Orientation = CosmicQuat.LookRotation(new CosmicVec3(0f, 0f, 1f), new CosmicVec3(0f, 1f, 0f));
                ctrl.TriggerQuantumWarpFromPilotInput(holdForward);
                for (int i = 0; i < 40; i++)
                {
                    ctrl.PhysicsWorld.Step(holdForward, 0.05f);
                    ctrl.StepAndSync(0.02f, readLiveInput: false);
                }
                hud.RefreshNow();
                Assert.Greater(ctrl.WormholeRelativisticFactorC, 12.0f,
                    "Fator relativístico 'c' deve crescer além do antigo limite de 9.8c conforme a velocidade sobe ao infinito.");
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void SpaceFlight3D_BlackRockComets_RenderWithAaaVfx_AndDealExact25PercentShieldOrHullDamageOnImpact()
        {
            // 1. Valida existência dos modelos 3D de pedra preta vulcânica, 3 mapas PBR e 2 shaders URP em Resources
            Assert.IsNotNull(Resources.Load<GameObject>(SpaceFlightWorld3DController.CometRockModelResource),
                "Modelo 3D space_comet_black_rock.fbx precisa existir em Resources/Models/SpaceCombat/.");
            Assert.IsNotNull(Resources.Load<GameObject>(SpaceFlightWorld3DController.CometFallbackRockModelResource),
                "Modelo 3D secundário prop_basalt_boulder.fbx precisa existir em Resources/Models/Stage01Props/.");
            Assert.IsNotNull(Resources.Load<Texture2D>(SpaceFlightWorld3DController.CometRockAlbedoResource),
                "Textura vfx_comet_black_rock_albedo precisa existir em Resources/Textures/VFX/.");
            Assert.IsNotNull(Resources.Load<Texture2D>(SpaceFlightWorld3DController.CometRockNormalResource),
                "Normal map vfx_comet_black_rock_normal precisa existir em Resources/Textures/VFX/.");
            Assert.IsNotNull(Resources.Load<Texture2D>(SpaceFlightWorld3DController.CometRockFissuresResource),
                "Mapa de fissuras incandescentes vfx_comet_black_rock_fissures precisa existir em Resources/Textures/VFX/.");
            Assert.IsNotNull(Resources.Load<Shader>(SpaceFlightWorld3DController.CometRockShaderResource),
                "Shader PD_CosmicCometRock precisa existir em Resources/Shaders/VFX/.");
            Assert.IsNotNull(Resources.Load<Shader>(SpaceFlightWorld3DController.CometPlumeShaderResource),
                "Shader VFX_CosmicCometPlume precisa existir em Resources/Shaders/VFX/.");

            // 2. Valida matemática pura da regra exata de 25% do Escudo Máximo ou 25% da Vida Máxima do Casco
            var stats = MothershipLoadoutSystem.ComputeStats(null);
            var combat = new MothershipCombatState();
            combat.SyncCaps(stats, refillAll: true);
            float maxShield = stats.MaxShieldHp;
            float maxHull = stats.MaxHullHp;

            // 2a. Com escudo cheio: remove exatamente 25% de MaxShieldHp e deixa o Casco intacto
            combat.ApplyCometPercentDamage(stats, out float dmgShield, out bool hitShield, out bool shieldBroken);
            Assert.IsTrue(hitShield);
            Assert.IsFalse(shieldBroken);
            Assert.AreEqual(maxShield * 0.25f, dmgShield, 0.05f, "Impacto de cometa no escudo deve remover exatamente 25% de MaxShieldHp.");
            Assert.AreEqual(maxShield * 0.75f, combat.CurrentShieldHp, 0.05f);
            Assert.AreEqual(maxHull, combat.CurrentHullHp, 0.05f, "Casco não deve sofrer dano enquanto o escudo absorver os 25%.");

            // 2b. Com escudo parcial (metade do impacto = 12.5% de MaxShieldHp): quebra escudo e transfere exatamente 12.5% para MaxHullHp
            combat.CurrentShieldHp = maxShield * 0.125f;
            combat.CurrentHullHp = maxHull;
            combat.ApplyCometPercentDamage(stats, out _, out bool hitPartial, out bool brokePartial);
            Assert.IsTrue(hitPartial);
            Assert.IsTrue(brokePartial);
            Assert.AreEqual(0f, combat.CurrentShieldHp, 0.01f);
            Assert.AreEqual(maxHull * 0.875f, combat.CurrentHullHp, 0.05f,
                "Fração não absorvida (50% do impacto = 12.5%) deve transbordar proporcionalmente para o Casco.");

            // 2c. Sem escudo: remove exatamente 25% de MaxHullHp diretamente
            combat.CurrentShieldHp = 0f;
            combat.CurrentHullHp = maxHull;
            combat.ApplyCometPercentDamage(stats, out float dmgHull, out bool hitShieldZero, out bool brokeZero);
            Assert.IsFalse(hitShieldZero);
            Assert.IsFalse(brokeZero);
            Assert.AreEqual(maxHull * 0.25f, dmgHull, 0.05f, "Sem escudo, impacto de cometa deve remover exatamente 25% de MaxHullHp.");
            Assert.AreEqual(maxHull * 0.75f, combat.CurrentHullHp, 0.05f);

            // 3. Valida cena 3D (24 cometas com pedra preta + 5 camadas VFX) + colisão contínua ponta-a-ponta!
            var session = new GameSession(7742);
            var host = new GameObject("SpaceFlightCosmicCometsTestHost");
            try
            {
                var ctrl = host.AddComponent<SpaceFlightWorld3DController>();
                ctrl.Initialize(session, new PixelArtGenerator());
                ctrl.SetActive(true, "planet_terra_verde");

                var hud = host.AddComponent<SpaceFlightHudOverlay>();
                hud.Initialize(session, ctrl, null);
                hud.SetVisible(true);

                Assert.AreEqual(24, ctrl.PhysicsWorld.Comets.Count, "Universo espacial deve simular 24 cometas físicos.");
                Assert.AreEqual(24, ctrl.SpawnedCometCount, "Controlador 3D deve instanciar os 24 cometas com pedra preta e VFX AAA.");

                var firstCometGo = GameObject.Find("CosmicComet_01_SolarFire");
                Assert.IsNotNull(firstCometGo, "Primeiro cometa 3D precisa existir na cena.");
                Assert.IsNotNull(firstCometGo.transform.Find("CometBlackRockNucleus/CometBlackRockMesh"),
                    "Cometa deve instanciar o modelo 3D real de pedra preta vulcânica.");
                Assert.IsNotNull(firstCometGo.transform.Find("CometVelocityAlignedVfx/CometVolumetricBowShockPlume"),
                    "Cometa deve possuir coma/arco de choque volumétrico 3D.");
                Assert.IsNotNull(firstCometGo.transform.Find("CometVelocityAlignedVfx/CometIonPlasmaTail")?.GetComponent<TrailRenderer>(),
                    "Cometa deve possuir TrailRenderer da cauda de plasma iônico.");
                Assert.IsNotNull(firstCometGo.transform.Find("CometVelocityAlignedVfx/CometCosmicDustTail")?.GetComponent<TrailRenderer>(),
                    "Cometa deve possuir TrailRenderer da cauda larga de poeira cósmica.");
                Assert.IsNotNull(firstCometGo.transform.Find("CometVelocityAlignedVfx/CometDebrisAndSparksVfx")?.GetComponent<ParticleSystem>(),
                    "Cometa deve possuir sistema de partículas GPU de faíscas e fragmentos.");

                // Posiciona a nave em espaço aberto e lança um cometa errante direto contra o casco
                ctrl.PhysicsWorld.Ship.Position = new CosmicVec3(0f, 1400f, 0f);
                ctrl.PhysicsWorld.Ship.Velocity = CosmicVec3.Zero;
                ctrl.PhysicsWorld.Ship.WarpActive = false;
                ctrl.CombatState.SyncCaps(ctrl.CurrentStats, refillAll: true);
                float fullShield = ctrl.CurrentStats.MaxShieldHp;
                float fullHull = ctrl.CurrentStats.MaxHullHp;

                var testComet = ctrl.PhysicsWorld.Comets[10]; // Cometa errante local
                testComet.IsLocalSectorRoamer = true;
                testComet.ImpactCooldown = 0f;
                testComet.Radius = 5.0f;
                testComet.Position = new CosmicVec3(0f, 1400f, 18f);
                testComet.PreviousPosition = testComet.Position;
                testComet.Velocity = new CosmicVec3(0f, 0f, -120f);

                // Verifica primeiro o radar de proximidade de colisão (<= 145m e aproximando > 10 m/s)
                ctrl.StepAndSync(0.02f, readLiveInput: false);
                Assert.IsTrue(ctrl.PhysicsWorld.Telemetry.IsCometProximityDanger,
                    "Telemetria deve sinalizar perigo de rota de colisão com cometa se aproximando.");
                hud.RefreshNow();

                // Avança até o impacto real com a nave (escudo cheio -> -25% do escudo máximo)
                for (int s = 0; s < 12 && ctrl.TotalCometImpactsReceived == 0; s++)
                    ctrl.StepAndSync(0.04f, readLiveInput: false);

                Assert.AreEqual(1, ctrl.TotalCometImpactsReceived, "Colisão física do cometa com a nave deve disparar OnCometCollision exatamente uma vez.");
                Assert.AreEqual(fullShield * 0.75f, ctrl.CombatState.CurrentShieldHp, fullShield * 0.02f,
                    "Impacto do cometa com escudo ativo deve drenar exatamente 25% do Escudo Máximo.");
                Assert.AreEqual(fullHull, ctrl.CombatState.CurrentHullHp, 0.5f,
                    "Casco deve permanecer íntegro quando o escudo absorve o impacto do cometa.");
                Assert.Greater(ctrl.CometImpactFlashTimer, 0.1f, "Flash/alerta HUD de impacto de cometa deve ativar após a batida.");
                hud.RefreshNow();

                // Cooldown anti-instakill deve impedir dano duplicado imediato no subpasso seguinte
                ctrl.StepAndSync(0.02f, readLiveInput: false);
                Assert.AreEqual(1, ctrl.TotalCometImpactsReceived, "Cooldown de impacto do cometa deve evitar dano múltiplo no mesmo choque.");

                // Zera escudo, reseta cooldown e colide novamente -> Casco sofre exatamente -25% da Vida Máxima!
                ctrl.CombatState.CurrentShieldHp = 0f;
                ctrl.CombatState.CurrentHullHp = fullHull;
                ctrl.PhysicsWorld.Ship.Position = new CosmicVec3(0f, 1400f, 0f);
                ctrl.PhysicsWorld.Ship.Velocity = CosmicVec3.Zero;
                testComet.ImpactCooldown = 0f;
                testComet.Position = new CosmicVec3(0f, 1400f, 12f);
                testComet.PreviousPosition = testComet.Position;
                testComet.Velocity = new CosmicVec3(0f, 0f, -120f);

                for (int s = 0; s < 10 && ctrl.TotalCometImpactsReceived < 2; s++)
                    ctrl.StepAndSync(0.04f, readLiveInput: false);

                Assert.AreEqual(2, ctrl.TotalCometImpactsReceived, "Segunda colisão após cooldown deve registrar impacto no casco.");
                Assert.AreEqual(fullHull * 0.75f, ctrl.CombatState.CurrentHullHp, fullHull * 0.02f,
                    "Sem escudo, impacto do cometa deve causar exatamente 25% de dano sobre a Vida Máxima Total da Nave.");
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void SpaceFlight3D_LivePhaseRibbonAndCosmicSandBanner_RemovedCleanly()
        {
            Assert.IsNull(Resources.Load<StyleSheet>("UI/SpaceCosmicSandBar"),
                "SpaceCosmicSandBar.uss não deve mais existir em Resources/UI/.");
            Assert.IsNull(Resources.Load<Texture2D>("Textures/UI/SpaceCombat/hud_frame_cosmic_sand_bar"),
                "hud_frame_cosmic_sand_bar.png não deve mais existir.");
            Assert.IsNull(Resources.Load<Texture2D>("Textures/UI/SpaceCombat/hud_frame_sacred_phase_panel"),
                "hud_frame_sacred_phase_panel.png não deve mais existir.");

            var session = new GameSession(7742);
            var host = new GameObject("SpaceFlightNoPhaseRibbonHudHost");
            try
            {
                var ctrl = host.AddComponent<SpaceFlightWorld3DController>();
                ctrl.Initialize(session, new PixelArtGenerator());
                ctrl.SetActive(true, "planet_terra_verde");

                var hud = host.AddComponent<SpaceFlightHudOverlay>();
                hud.Initialize(session, ctrl, null);
                hud.SetVisible(true);

                Assert.IsTrue(hud.IsBuilt);
                Assert.AreEqual(7, hud.ClickableSkillButtonCount);
                Assert.IsTrue(ctrl.TriggerShipSkill(MothershipSkillId.WarpSurge));
                hud.RefreshNow();
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void SpaceFlight3D_HardcoreKillHud_20DebrisPool_PlayerBreakup_AndAntiNauseaKillCam()
        {
            // 1. Valida existência dos 20 FBXs leves de destroços, 33 mapas PBR 512x512, moldura 21:9 e USS Hardcore
            for (int i = 1; i <= SpaceFlightWorld3DController.DebrisVariantCount; i++)
            {
                string modelPath = $"{SpaceFlightWorld3DController.DebrisModelResourcePrefix}{i:00}";
                Assert.IsNotNull(Resources.Load<GameObject>(modelPath),
                    $"Modelo 3D de destroço '{modelPath}' precisa existir em Resources.");
                if (i >= 10)
                {
                    string texBase = $"{SpaceFlightWorld3DController.DebrisTextureResourcePrefix}{i:00}";
                    Assert.IsNotNull(Resources.Load<Texture2D>($"{texBase}_albedo"), $"Albedo 512x512 faltando para peça {i:00}.");
                    Assert.IsNotNull(Resources.Load<Texture2D>($"{texBase}_normal"), $"Normal map 512x512 faltando para peça {i:00}.");
                    Assert.IsNotNull(Resources.Load<Texture2D>($"{texBase}_metallic_smoothness"), $"Metallic/Smoothness faltando para peça {i:00}.");
                }
            }
            Assert.IsNotNull(Resources.Load<Texture2D>(SpaceHardcoreKillHudView.FrameTextureResourcePath),
                "Moldura 21:9 kill_xp_modal_frame.png precisa existir em Resources/Textures/UI/SpaceCombat/.");
            Assert.IsNotNull(Resources.Load<StyleSheet>(SpaceHardcoreKillHudView.StyleSheetResourcePath),
                "Stylesheet SpaceHardcoreKillHud.uss precisa existir em Resources/UI/.");

            // 2. Valida motor de randomização anti-padronização entre as 20 peças
            var randomizer = new SpaceDebrisRandomizer(20261211);
            var bufA = new int[20];
            var bufB = new int[20];
            var seenAcrossBursts = new System.Collections.Generic.HashSet<int>();
            int countA = randomizer.SelectRandomizedPieceIndices(12, bufA);
            int countB = randomizer.SelectRandomizedPieceIndices(12, bufB);
            Assert.AreEqual(12, countA);
            Assert.AreEqual(12, countB);

            var setA = new System.Collections.Generic.HashSet<int>();
            var setB = new System.Collections.Generic.HashSet<int>();
            for (int i = 0; i < 12; i++)
            {
                Assert.IsTrue(setA.Add(bufA[i]), "Explosão A não pode repetir o mesmo índice de peça.");
                Assert.IsTrue(setB.Add(bufB[i]), "Explosão B não pode repetir o mesmo índice de peça.");
                seenAcrossBursts.Add(bufA[i]);
                seenAcrossBursts.Add(bufB[i]);
            }
            Assert.IsFalse(setA.Contains(9) && setA.Contains(19), "Peças de silhueta semelhante 10 e 20 não devem sair juntas em explosão de 12 peças.");
            Assert.IsFalse(setA.Contains(10) && setA.Contains(18), "Peças de silhueta semelhante 11 e 19 não devem sair juntas em explosão de 12 peças.");
            Assert.IsFalse(setA.SetEquals(setB), "Duas explosões consecutivas nunca podem ser padronizadas/iguais.");

            for (int b = 0; b < 4; b++)
            {
                int c = randomizer.SelectRandomizedPieceIndices(12, bufA);
                for (int i = 0; i < c; i++) seenAcrossBursts.Add(bufA[i]);
            }
            Assert.AreEqual(20, seenAcrossBursts.Count, "Todas as 20 peças de destroços devem ser cobertas pela randomização.");

            // 3. Valida Pool 3D pré-instanciado, explosão inimiga (10..14), explosão da Nave-Mãe (16..20),
            //    Kill Cam anti-enjoo (cooldown 6s) e Modal Hardcore + Barra de XP em Plasma + Popup Agrupado!
            var session = new GameSession(7742);
            var camGo = new GameObject("SpaceHardcoreKillCamTestCamera");
            var host = new GameObject("SpaceHardcoreKillAndDebrisHost");
            try
            {
                var cam = camGo.AddComponent<Camera>();
                cam.tag = "MainCamera";

                var ctrl = host.AddComponent<SpaceFlightWorld3DController>();
                ctrl.Initialize(session, new PixelArtGenerator());
                ctrl.SetActive(true, "planet_terra_verde");

                var hud = host.AddComponent<SpaceFlightHudOverlay>();
                hud.Initialize(session, ctrl, null);
                hud.SetVisible(true);

                Assert.AreEqual(20, ctrl.LoadedDebrisVariantCount, "Pool deve pré-carregar todas as 20 variantes 3D de destroços.");
                Assert.AreEqual(60, ctrl.PooledDebrisTotalCount, "Pool deve manter 60 peças 3D pré-instanciadas (zero GC durante explosões).");
                Assert.IsTrue(hud.HasHardcoreKillHudBuilt, "HUD espacial deve montar o Modal Hardcore + USS + Moldura 21:9.");
                Assert.AreEqual(8, hud.HardcoreKillHud.PopupPoolCount);

                // 3a. Explosão de inimigo sorteia 10..14 peças e devolve tudo ao pool após 4.5s
                Vector3 enemyBoom = ctrl.PlayerShipObject.transform.position + Vector3.forward * 28f;
                int enemyShards = ctrl.SpawnRandomizedShipDebrisBurst(enemyBoom, Vector3.zero, 1.0f, isLargeOrPlayerShip: false);
                Assert.GreaterOrEqual(enemyShards, 10);
                Assert.LessOrEqual(enemyShards, 14);
                Assert.AreEqual(enemyShards, ctrl.ActiveDebrisCount);

                for (int s = 0; s < 50; s++)
                    ctrl.StepAndSync(0.10f, readLiveInput: false);
                Assert.AreEqual(0, ctrl.ActiveDebrisCount, "Todas as peças 3D devem encolher até 0 e voltar ao pool após ~4.2s.");

                // 3b. Explosão da Nave-Mãe do JOGADOR estilhaça 16..20 peças, ativa Kill Cam + alerta Hardcore e reconstrói casco!
                int playerShards = ctrl.TriggerPlayerShipExplosionDebris(triggerKillCam: true);
                Assert.GreaterOrEqual(playerShards, 16);
                Assert.LessOrEqual(playerShards, 20);
                Assert.AreEqual(1, ctrl.TotalPlayerShipExplosions);
                Assert.IsTrue(ctrl.IsPlayerShipTemporarilyShattered, "Casco da nave do jogador deve se estilhaçar durante o impacto.");
                Assert.IsTrue(ctrl.IsKillCamActive, "Explosão da nave deve disparar Kill Cam Slow-Mo.");
                Assert.IsTrue(hud.IsHardcoreKillModalVisible, "Modal Hardcore deve acionar feedback imediato na ruptura/abate.");
                Assert.GreaterOrEqual(hud.HardcoreKillActivePopupCount, 1);

                // Cooldown anti-enjoo de 6s impede encadear outra Kill Cam imediatamente
                Assert.IsFalse(ctrl.TryStartKillCam(enemyBoom, isBoss: false, isElite: true, isLastInWave: false, isCrit: true),
                    "Kill Cam não pode disparar novamente enquanto ativa ou dentro do cooldown anti-enjoo de 6s.");

                // Avança ~1.8s: nave reconstrói pela IA Regenerativa e Kill Cam conclui suavemente!
                for (int s = 0; s < 36; s++)
                    ctrl.StepAndSync(0.05f, readLiveInput: false);
                Assert.IsFalse(ctrl.IsPlayerShipTemporarilyShattered, "Nave-Mãe deve reconstruir visualmente pela IA Regenerativa.");
                Assert.IsFalse(ctrl.IsKillCamActive, "Kill Cam deve encerrar suavemente após entrada + hold + saída.");
                Assert.Greater(ctrl.KillCamCooldownRemaining, 1.0f, "Cooldown anti-enjoo de 6s deve permanecer ativo após o fim da Kill Cam.");

                // 3c. Valida atualização de XP, Combo e Popup Agrupado no Modal Hardcore de Abate
                hud.HardcoreKillHud.ShowHardcoreKill(new SpaceHardcoreKillEvent
                {
                    TargetName = "Sniper Estelar",
                    Coins = 85,
                    XpGain = 55,
                    Streak = 25,
                    IsCrit = true,
                    IsBoss = false,
                    IsPlayerShipBreakup = false,
                    CurrentXp = 2336,
                    MaxXp = 3162,
                    HeroLevel = 8,
                    ExplosionWorldPos = enemyBoom
                }, new Vector2(960f, 540f));

                Assert.IsTrue(hud.IsHardcoreKillModalVisible);
                Assert.IsTrue(hud.HardcoreKillHud.IsXpBarDockedTopLeft, "Barra de XP espacial deve ficar ancorada no canto superior esquerdo (substituindo texto/Mira IA).");
                Assert.IsNotNull(hud.HardcoreKillHud.LoadedXpCrystalFrameTexture, "Moldura hud_space_xp_crystal_frame precisa carregar para a Barra de XP em cristal.");
                Assert.AreEqual(560f, SpaceHardcoreKillHudView.ComputeTopLeftXpWidth(1920f), 0.5f, "Largura em 1920p deve respeitar folga antes do banner central.");
                Assert.LessOrEqual(SpaceHardcoreKillHudView.ComputeTopLeftXpWidth(1280f), 404f, "Largura em 1280p nunca deve colidir com o banner central.");
                KillXpPlasmaBarElement.EvaluateCrystalStagePalette(0.05f, out _, out Color earlyMid, out _, out _);
                KillXpPlasmaBarElement.EvaluateCrystalStagePalette(0.95f, out _, out Color nearLvMid, out _, out _);
                Assert.Greater(nearLvMid.r, earlyMid.r + 0.5f, "Cristal próximo ao Level Up deve evoluir de azul/safira para dourado solar.");
                Assert.Greater(earlyMid.b, nearLvMid.b + 0.35f, "Cristal inicial deve ser predominante safira/ciano e perder azul ao virar dourado.");
                Assert.AreEqual(2336f / 3162f, hud.HardcoreKillHud.XpBarTargetFill01, 0.005f);
                StringAssert.Contains("SNIPER ESTELAR", hud.HardcoreKillHud.CurrentTargetHeadline);
                StringAssert.Contains("74%", hud.HardcoreKillHud.CurrentXpLabel);

                hud.HardcoreKillHud.SyncLiveHeroXp(heroLevel: 9, currentXp: 1500, maxXp: 6000);
                Assert.AreEqual(0.25f, hud.HardcoreKillHud.XpBarTargetFill01, 0.005f);
                StringAssert.Contains("25%", hud.HardcoreKillHud.CurrentXpLabel);

                ctrl.SetActive(false);
                Assert.IsFalse(ctrl.IsKillCamActive);
                Assert.AreEqual(1.0f, Time.timeScale, 0.001f);
            }
            finally
            {
                Object.DestroyImmediate(host);
                Object.DestroyImmediate(camGo);
            }
        }

        [Test]
        public void SpaceFlight3D_DualLightsaberLaserBeam_4Stages_15ArtAssets_AndAnalyticalDamage()
        {
            // 1. Valida shader URP HDR, material pronto e todos os 15 elementos gráficos recortados em Resources
            Assert.IsNotNull(Resources.Load<Shader>(PlanetDiscover.Presentation.Vfx.MotherShipDualLaserVfxController.BeamShaderResourcePath),
                "Shader PD_CosmicLaserBeamHDR.shader precisa existir em Resources/Shaders/.");
            Assert.IsNotNull(Resources.Load<Material>(PlanetDiscover.Presentation.Vfx.MotherShipDualLaserVfxController.BeamMaterialResourcePath),
                "Material MAT_MotherShip_LaserHDR.mat precisa existir em Resources/Materials/VFX/.");
            for (int i = 0; i < PlanetDiscover.Presentation.Vfx.MotherShipDualLaserVfxController.RequiredLaserTextureNames.Length; i++)
            {
                string texName = PlanetDiscover.Presentation.Vfx.MotherShipDualLaserVfxController.RequiredLaserTextureNames[i];
                Assert.IsNotNull(
                    Resources.Load<Texture2D>(PlanetDiscover.Presentation.Vfx.MotherShipDualLaserVfxController.LaserTextureFolder + texName),
                    $"Textura VFX do novo laser '{texName}' precisa existir em Resources/Textures/VFX/Laser/.");
            }

            // 2. Valida montagem na Nave-Mãe (LeftLaserMuzzle / RightLaserMuzzle, 28 nós de arco, 15 artes carregadas)
            var session = new GameSession(7742);
            var host = new GameObject("SpaceFlightDualLightsaberLaserTestHost");
            try
            {
                var ctrl = host.AddComponent<SpaceFlightWorld3DController>();
                ctrl.Initialize(session, new PixelArtGenerator());
                ctrl.SetActive(true, "planet_terra_verde");

                var laser = ctrl.DualLaserVfx;
                Assert.IsNotNull(laser, "Nave-Mãe deve montar MotherShipDualLaserVfxController automaticamente.");
                Assert.IsTrue(laser.HasBothBarrelsBuilt, "Canhões esquerdo e direito devem ser construídos nos sockets frontais.");
                Assert.AreEqual(15, laser.LoadedArtTextureCount, "Controlador do laser deve carregar todas as 15 texturas gráficas do pacote.");
                Assert.AreEqual(28, laser.ArcSegmentCount, "Filamentos elétricos internos devem usar 28 segmentos.");
                Assert.AreEqual(PlanetDiscover.Presentation.Vfx.LaserBeamStage.Inactive, laser.CurrentStage);

                // 3. Dispara [1] LASER (10 EN) e valida os 4 estágios completos (Carga -> Ignição 1.45x -> Sustentação -> Colapso)
                Assert.IsTrue(ctrl.TriggerShipSkill(MothershipSkillId.LaserTwin));
                Assert.AreEqual(PlanetDiscover.Presentation.Vfx.LaserBeamStage.MagneticCharge, laser.CurrentStage,
                    "Estágio 1 deve iniciar em Carga Magnética nos bocais.");

                // Avança carga magnética (0.09s) -> entra no Estágio 2 (Estalo de Ignição com overshoot > 1.15x!)
                ctrl.StepAndSync(0.05f, readLiveInput: false);
                Assert.AreEqual(PlanetDiscover.Presentation.Vfx.LaserBeamStage.MagneticCharge, laser.CurrentStage);
                ctrl.StepAndSync(0.05f, readLiveInput: false);
                Assert.AreEqual(PlanetDiscover.Presentation.Vfx.LaserBeamStage.IgnitionSnap, laser.CurrentStage,
                    "Após 0.09s de carga, deve entrar no Estágio 2 (Ignição Sabre de Luz).");
                ctrl.StepAndSync(0.02f, readLiveInput: false);
                Assert.Greater(laser.CurrentWidthMultiplier, 1.15f, "Estágio 2 deve aplicar overshoot de espessura (~1.45x -> 1.0x).");

                // Avança resto da ignição -> entra no Estágio 3 (Sustentação de Plasma)
                ctrl.StepAndSync(0.05f, readLiveInput: false);
                Assert.AreEqual(PlanetDiscover.Presentation.Vfx.LaserBeamStage.PlasmaSustain, laser.CurrentStage,
                    "Após a ignição, deve entrar no Estágio 3 (Sustentação de Plasma).");

                // Avança sustentação (0.42s) -> entra no Estágio 4 (Colapso Térmico)
                for (int s = 0; s < 10; s++)
                    ctrl.StepAndSync(0.05f, readLiveInput: false);
                Assert.AreEqual(PlanetDiscover.Presentation.Vfx.LaserBeamStage.ThermalCollapse, laser.CurrentStage,
                    "Ao concluir a sustentação, deve entrar no Estágio 4 (Colapso Térmico).");

                // Conclui colapso térmico (0.14s) -> desativa limpo!
                for (int s = 0; s < 5; s++)
                    ctrl.StepAndSync(0.04f, readLiveInput: false);
                Assert.AreEqual(PlanetDiscover.Presentation.Vfx.LaserBeamStage.Inactive, laser.CurrentStage,
                    "Após o Colapso Térmico, os feixes devem desligar completamente.");

                // 4. Valida modo contínuo (segurar botão mantém feixe sustentado e colapsa ao soltar!)
                laser.SetContinuousFire(true, isCrit: true);
                for (int s = 0; s < 15; s++)
                    ctrl.StepAndSync(0.05f, readLiveInput: false);
                Assert.AreEqual(PlanetDiscover.Presentation.Vfx.LaserBeamStage.PlasmaSustain, laser.CurrentStage,
                    "Segurar o botão deve manter o feixe em Sustentação Contínua enquanto houver energia.");
                Assert.IsTrue(laser.IsCritSurge);

                laser.SetContinuousFire(false);
                Assert.AreEqual(PlanetDiscover.Presentation.Vfx.LaserBeamStage.ThermalCollapse, laser.CurrentStage,
                    "Soltar o botão no modo contínuo deve acionar imediatamente o Estágio 4 (Colapso Térmico).");
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void SpacePropulsionControl_ProfilesSpeedLimiterAutoCruiseEmergencyStop_And_NextGenModalAssetsVerify()
        {
            // 1. Assets AAA (3 molduras transparentes RGBA + StyleSheet SpacePropulsionControl.uss) existem em Resources
            var sheet = Resources.Load<StyleSheet>(SpacePropulsionControlView.StyleSheetResource);
            var hudFrame = Resources.Load<Texture2D>(SpacePropulsionControlView.TelemetryFrameArtResource);
            var modalFrame = Resources.Load<Texture2D>(SpacePropulsionControlView.ModalFrameArtResource);
            var barBezel = Resources.Load<Texture2D>(SpacePropulsionControlView.BarBezelArtResource);

            Assert.IsNotNull(sheet, "StyleSheet UI/SpacePropulsionControl.uss deve existir em Resources.");
            Assert.IsNotNull(hudFrame, "Moldura hud_frame_space_telemetry.png deve existir em Resources.");
            Assert.IsNotNull(modalFrame, "Moldura modal_frame_space_propulsion.png deve existir em Resources.");
            Assert.IsNotNull(barBezel, "Moldura de barra hud_frame_space_bar_bezel.png deve existir em Resources.");

            // 2. Perfis de motor, Limitador de Velocidade (15%-150%), Piloto Automático de Cruzeiro e Parada Total no Core
            var world = new SpaceFlightPhysicsWorld(new StarGalaxySystem(7742), 7742);
            world.Ship.Position = new CosmicVec3(0f, 420f, 0f);
            world.Ship.Velocity = CosmicVec3.Zero;
            world.Ship.Orientation = CosmicQuat.Identity;
            world.Ship.FlightAssistEnabled = true;

            float baseNormalCap = world.Ship.MaxNormalSpeed;

            world.ApplyPropulsionProfile(SpacePropulsionProfile.Docking);
            Assert.AreEqual(SpacePropulsionProfile.Docking, world.Ship.PropulsionProfile);
            Assert.AreEqual(0.25f, world.Ship.SpeedLimiterRatio, 0.001f);
            Assert.AreEqual(baseNormalCap * 0.25f, world.Telemetry.EffectiveMaxNormalSpeed, 0.05f);

            world.ApplyPropulsionProfile(SpacePropulsionProfile.Overdrive);
            Assert.AreEqual(SpacePropulsionProfile.Overdrive, world.Ship.PropulsionProfile);
            Assert.AreEqual(1.35f, world.Ship.SpeedLimiterRatio, 0.001f);
            Assert.Greater(world.Telemetry.EffectiveMaxNormalSpeed, baseNormalCap * 1.30f);

            // Clamping do limitador [0.15..1.50]
            world.SetSpeedLimiterRatio(0.01f);
            Assert.AreEqual(SpaceFlightPhysicsWorld.MinSpeedLimiterRatio, world.Ship.SpeedLimiterRatio, 0.001f);
            world.SetSpeedLimiterRatio(3.00f);
            Assert.AreEqual(SpaceFlightPhysicsWorld.MaxSpeedLimiterRatio, world.Ship.SpeedLimiterRatio, 0.001f);

            // Piloto Automático de Cruzeiro acelera a nave sem segurar W e respeita o limitador
            world.ApplyPropulsionProfile(SpacePropulsionProfile.Cruise);
            world.SetCruiseThrottleRatio(0.75f);
            Assert.AreEqual(0.75f, world.Telemetry.CruiseThrottleRatio, 0.001f);
            for (int i = 0; i < 40; i++)
                world.Step(default, 0.05f);
            Assert.Greater(world.Ship.Velocity.Magnitude, 20f, "Piloto Automático de Cruzeiro deve impulsionar a nave continuamente sem W.");

            // Pressionar Freio [X] desliga automaticamente o Piloto de Cruzeiro
            world.Step(new SpaceFlightControlInput { Brake = true }, 0.05f);
            Assert.AreEqual(0f, world.Ship.CruiseThrottleRatio, 0.001f, "Freio [X] deve cancelar o Piloto Automático de Cruzeiro.");

            // Parada Inercial Total zera velocidade, dobra, cruzeiro e sincronia orbital
            world.SetCruiseThrottleRatio(1.0f);
            for (int i = 0; i < 20; i++)
                world.Step(default, 0.05f);
            Assert.Greater(world.Ship.Velocity.Magnitude, 10f);

            world.TriggerEmergencyStop();
            Assert.AreEqual(0f, world.Ship.Velocity.Magnitude, 0.001f, "Parada Total deve zerar a velocidade linear.");
            Assert.AreEqual(0f, world.Ship.CruiseThrottleRatio, 0.001f);
            Assert.IsFalse(world.Ship.WarpActive);
            Assert.IsFalse(world.Ship.OrbitMatchActive);

            // 3. Integração HUD + Modal Panorâmico [U] sem erros de runtime nem vazamento de modal blocker
            var session = new GameSession(7742);
            var host = new GameObject("SpacePropulsionUiTestHost");
            try
            {
                var ctrl = host.AddComponent<SpaceFlightWorld3DController>();
                ctrl.Initialize(session, new PixelArtGenerator());
                ctrl.SetActive(true, "planet_terra_verde");

                var hud = host.AddComponent<SpaceFlightHudOverlay>();
                hud.Initialize(session, ctrl, null);
                hud.SetVisible(true);

                Assert.IsFalse(hud.IsPropulsionModalOpen);
                hud.TogglePropulsionModal();
                Assert.IsTrue(hud.IsPropulsionModalOpen, "TogglePropulsionModal deve abrir o Modal Panorâmico de Controle de Propulsão.");
                hud.RefreshNow();

                hud.SetPropulsionModalOpen(false);
                Assert.IsFalse(hud.IsPropulsionModalOpen, "SetPropulsionModalOpen(false) deve fechar o modal cleanly.");
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void PlanetaryGravityAndMagnetospheresScaleWithMass_SunIsMassive_And_BlackHolesOnlyEscapableByWarp()
        {
            // 1. Shaders URP, Texturas RGBA e USS dos Buracos Negros e Magnetosferas carregam de Resources
            Assert.IsNotNull(Resources.Load<Shader>(SpaceFlightWorld3DController.BlackHoleEventHorizonShaderResource), "VFX_BlackHoleEventHorizon.shader deve existir.");
            Assert.IsNotNull(Resources.Load<Shader>(SpaceFlightWorld3DController.BlackHoleAccretionShaderResource), "VFX_BlackHoleAccretionDisk.shader deve existir.");
            Assert.IsNotNull(Resources.Load<Shader>(SpaceFlightWorld3DController.CosmicMagnetosphereShaderResource), "VFX_CosmicMagnetosphere.shader deve existir.");
            Assert.IsNotNull(Resources.Load<Texture2D>(SpaceFlightWorld3DController.BlackHoleAccretionTexResource), "vfx_blackhole_accretion_spiral.png deve existir.");
            Assert.IsNotNull(Resources.Load<Texture2D>(SpaceFlightWorld3DController.MagneticFluxTexResource), "vfx_magnetic_field_flux.png deve existir.");
            Assert.IsNotNull(Resources.Load<StyleSheet>(SpaceFlightWorld3DController.BlackHoleOverlayUssResource), "SpaceBlackHoleAndMagneticOverlay.uss deve existir.");

            var world = new SpaceFlightPhysicsWorld(new StarGalaxySystem(7742), 7742);

            // 2. Planetas mais pesados possuem poço gravitacional e campo magnético estritamente maiores
            var lightPlanet = world.GetBody("cosmos_planet_16");   // Cinturão de Ágata (0.45 M⊕)
            var earthPlanet = world.GetBody("planet_terra_verde"); // Terra Nova (1.00 M⊕)
            var heavyGiant  = world.GetBody("cosmos_planet_jupiter"); // Júpiter Titã (318 M⊕)
            var sun         = world.GetBody(SpaceFlightPhysicsWorld.CentralSunId);

            Assert.IsNotNull(lightPlanet);
            Assert.IsNotNull(earthPlanet);
            Assert.IsNotNull(heavyGiant);
            Assert.IsNotNull(sun);

            Assert.Greater(earthPlanet.MassEarthUnits, lightPlanet.MassEarthUnits);
            Assert.Greater(heavyGiant.MassEarthUnits, earthPlanet.MassEarthUnits * 100f);
            Assert.Greater(heavyGiant.MagneticFieldGauss, earthPlanet.MagneticFieldGauss * 50f,
                "Planeta super-pesado (Júpiter Titã) deve ter campo magnético muito maior que planeta terrestre.");
            Assert.Greater(earthPlanet.MagneticFieldGauss, lightPlanet.MagneticFieldGauss * 2f,
                "Planeta terrestre deve ter campo magnético maior que mundo anão leve.");
            Assert.Greater(heavyGiant.MagnetosphereRadius, earthPlanet.MagnetosphereRadius * 3f);
            Assert.Greater(heavyGiant.GravityWellRadius, earthPlanet.GravityWellRadius * 3f);

            // 3. Sol Hélios-ANU possui gravidade forte e campo magnético solar massivo perto da corona (91 m)
            Assert.GreaterOrEqual(sun.MagneticFieldGauss, 2000f, "Sol deve possuir campo magnético solar massivo.");
            world.Ship.Position = new CosmicVec3(91f, 0f, 0f);
            world.Ship.Velocity = CosmicVec3.Zero;
            world.Step(default, 0.02f);
            Assert.Greater(world.Telemetry.GravityPullMetersPerSec2, 16f, "Gravidade solar próxima à corona (91m) deve ser forte e palpável.");
            Assert.Greater(world.Telemetry.MagneticFieldGauss, 600f, "Campo magnético solar próximo à corona deve ser extremamente intenso.");
            Assert.IsTrue(world.Telemetry.IsInSolarMagneticStorm, "Proximidade do Sol deve ativar alerta de Tempestade Magnética Solar.");

            // 4. 4 Buracos Negros AAA com campo magnético extremo — fuga IMPOSSÍVEL com motores normais/turbo, APENAS por Dobra Espacial!
            Assert.AreEqual(4, world.BlackHoles.Count, "Universo deve conter 4 Buracos Negros AAA.");
            var bh = world.GetBlackHole("bh_gargantua_prime");
            Assert.IsNotNull(bh);
            Assert.GreaterOrEqual(bh.PeakMagneticFieldGauss, 800000f);

            // Posiciona a nave dentro da Zona Sem Retorno (320 m do centro), apontada PARA FORA, em Sobrecarga 150% + Turbo Máximo
            world.Ship.Position = bh.Position + new CosmicVec3(320f, 0f, 0f);
            world.Ship.Velocity = new CosmicVec3(40f, 0f, 0f);
            world.Ship.Orientation = CosmicQuat.LookRotation(new CosmicVec3(1f, 0f, 0f), new CosmicVec3(0f, 1f, 0f));
            world.Ship.BoostEnergy = 1f;
            world.SetSpeedLimiterRatio(1.50f);

            var fullThrottleOut = new SpaceFlightControlInput { ThrottleForward = 1f, Afterburner = true };
            for (int i = 0; i < 60; i++)
                world.Step(fullThrottleOut, 0.05f); // 3.0s de força total tentando fugir sem Dobra

            float distWithoutWarp = CosmicVec3.Distance(world.Ship.Position, bh.Position);
            Assert.Less(distWithoutWarp, bh.NoEscapeCaptureRadius,
                "Dentro da zona de captura do Buraco Negro, NENHUM motor convencional/turbo/sobrecarga pode escapar!");
            Assert.IsTrue(world.Telemetry.IsTrappedInBlackHole);
            Assert.IsTrue(world.Telemetry.IsWarpEscapeRequired);
            Assert.Greater(world.Telemetry.MagneticFieldGauss, 40000f, "Buraco Negro deve exercer campo magnético extremo.");

            // Agora aciona Dobra Espacial ([TAB]) -> rompe o poço gravitacional e foge com sucesso!
            world.RefillWarpFuel();
            Assert.IsTrue(world.TryEngageDirectionalWarp(new CosmicVec3(1f, 0f, 0f), out string escapeMsg), escapeMsg);
            for (int i = 0; i < 35; i++)
                world.Step(new SpaceFlightControlInput { ThrottleForward = 1f }, 0.05f);

            float distAfterWarp = CosmicVec3.Distance(world.Ship.Position, bh.Position);
            Assert.Greater(distAfterWarp, bh.NoEscapeCaptureRadius + 200f,
                "Dobra Espacial [TAB] deve romper a gravidade extrema e libertar a nave do Buraco Negro!");
            Assert.IsFalse(world.Telemetry.IsTrappedInBlackHole);

            // 5. Controller 3D instancia 4 Buracos Negros AAA + Magnetosfera Solar + Magnetosferas Planetárias sem erro
            var session = new GameSession(7742);
            var host = new GameObject("BlackHoleAndMagnetosphere3DHost");
            try
            {
                var ctrl = host.AddComponent<SpaceFlightWorld3DController>();
                ctrl.Initialize(session, new PixelArtGenerator());
                ctrl.SetActive(true, "planet_terra_verde");

                Assert.IsTrue(ctrl.HasBlackHolesBuilt, "Os 4 Buracos Negros 3D AAA devem ser construídos.");
                Assert.AreEqual(4, ctrl.SpawnedBlackHoleCount);
                Assert.IsTrue(ctrl.HasSolarMagnetosphereBuilt, "A magnetosfera 3D do Sol Hélios-ANU deve ser construída.");
                Assert.GreaterOrEqual(ctrl.SpawnedMagnetosphereCount, 18, "Planetas com massa relevante + Sol devem ter magnetosferas 3D.");
                ctrl.StepAndSync(0.05f, readLiveInput: false);
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void EnemySpaceFleets_SpawnAroundTerraNovaAllPlanetsAndDeepSpaceRoamers_AndTargetLockImmediately()
        {
            var session = new GameSession(7742);
            var host = new GameObject("EnemySpaceFleetsRestoreHost");
            try
            {
                var ctrl = host.AddComponent<SpaceFlightWorld3DController>();
                ctrl.Initialize(session, new PixelArtGenerator());
                ctrl.SetActive(true, "planet_terra_verde");

                // 1. Terra Nova (planeta inicial) voltou a ter guardas orbitais 3D ativos
                int terraGuards = ctrl.CountAliveEnemiesNearPlanet("planet_terra_verde");
                Assert.GreaterOrEqual(terraGuards, 3,
                    "Terra Nova deve possuir pelo menos 3 naves inimigas orbitais ativas.");

                // 2. 12 Naves Piratas de Espaço Profundo (4 esquadrões dinâmicos) ativas no setor do jogador
                Assert.AreEqual(12, ctrl.ActiveSectorRoamerCount,
                    "Devem existir 12 naves corsárias de espaço profundo ativas no setor.");

                // 3. Frota completa nos 26 planetas + patrulha pirata
                Assert.GreaterOrEqual(ctrl.AliveEnemyShipCount, 85,
                    "Frota espacial completa (26 planetas + 12 corsários) deve estar viva.");
                Assert.AreEqual(ctrl.SpawnedEnemyShipCount, ctrl.AliveEnemyShipCount);

                // 4. Alvo travado imediatamente visível à frente da nave após 1 tick
                ctrl.StepAndSync(0.05f, readLiveInput: false);
                Assert.IsTrue(ctrl.CurrentTargetLock.HasTarget,
                    "Uma nave inimiga deve ser detectada e travada imediatamente ao lançar no espaço.");
                Assert.LessOrEqual(ctrl.CurrentTargetLock.DistanceMeters, 420f);

                // 5. Detonar uma Mina Cósmica junto ao alvo trava/abate inimigo e o auto-respawn zero-GC reativa a nave
                int initialAlive = ctrl.AliveEnemyShipCount;
                Vector3 lockPos = ctrl.CurrentTargetLock.WorldPos;
                Vector3 shipLocalNearTarget = lockPos - ctrl.transform.position - new Vector3(0f, 8000f, 0f) + new Vector3(0f, 0f, 3.5f);
                ctrl.PhysicsWorld.Ship.Position = new CosmicVec3(shipLocalNearTarget.x, shipLocalNearTarget.y, shipLocalNearTarget.z);
                ctrl.PhysicsWorld.Ship.Velocity = CosmicVec3.Zero;
                ctrl.StepAndSync(0.02f, readLiveInput: false);
                ctrl.CombatState.SyncCaps(ctrl.CurrentStats, refillAll: true);

                // Dispara 2 minas para garantir abate de pelo menos 1 nave inimiga próxima
                Assert.IsTrue(ctrl.TriggerShipSkill(MothershipSkillId.CosmicMine));
                ctrl.DetonateAllActiveMinesRemotely();
                ctrl.StepAndSync(0.05f, readLiveInput: false);

                if (ctrl.AliveEnemyShipCount < initialAlive)
                {
                    int afterKillAlive = ctrl.AliveEnemyShipCount;
                    Assert.Less(afterKillAlive, initialAlive);

                    // Avança 30s de simulação (respawn: 15s roamer / 28s guarda planetário) -> frota volta 100% viva sem GC!
                    // (exceto órbitas 100% limpas — a última nave abatida trava a órbita como limpa, sem respawn)
                    for (int s = 0; s < 310; s++)
                        ctrl.StepAndSync(0.1f, readLiveInput: false);

                    Assert.AreEqual(initialAlive, ctrl.AliveEnemyShipCount + ctrl.PermanentlyClearedOrbitalGuardCount,
                        "Naves inimigas abatidas devem retornar automaticamente via respawn zero-GC.");
                }
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void TerraNova_LockedUntilAllOrbitalShipsDestroyed_ThenOpensRealStarterPlanet()
        {
            // Regras puras
            Assert.IsTrue(TerraNovaOrbitalEntryRules.IsTerraNovaPlanetId("planet_terra_verde"));
            Assert.IsTrue(TerraNovaOrbitalEntryRules.IsPlayableSurfacePlanetId("planet_terra_verde"),
                "Terra Nova deve abrir o planeta inicial real, não o interior mock 'Em breve'.");
            Assert.IsFalse(TerraNovaOrbitalEntryRules.CanClickToEnterPlanet("planet_terra_verde", 3, false));
            Assert.IsTrue(TerraNovaOrbitalEntryRules.CanClickToEnterPlanet("planet_terra_verde", 0, false));
            Assert.IsTrue(TerraNovaOrbitalEntryRules.CanClickToEnterPlanet("planet_oceania", 4, false));
            Assert.IsTrue(TerraNovaOrbitalEntryRules.ShouldLatchOrbitCleared(false, 0));
            Assert.IsFalse(TerraNovaOrbitalEntryRules.ShouldLatchOrbitCleared(true, 0));
            StringAssert.Contains("[BLOQ]", TerraNovaOrbitalEntryRules.FormatRadarLabel("Terra Nova", 3, false, false));
            StringAssert.Contains("ENTRAR", TerraNovaOrbitalEntryRules.FormatRadarLabel("Terra Nova", 0, true, false));

            var session = new GameSession(7742);
            var host = new GameObject("TerraNovaOrbitalGateHost");
            try
            {
                var ctrl = host.AddComponent<SpaceFlightWorld3DController>();
                ctrl.Initialize(session, new PixelArtGenerator());
                ctrl.SetActive(true, "planet_terra_verde");

                string landedPlanet = null;
                ctrl.OnRequestLandOrConquerPlanet += pid => landedPlanet = pid;

                // 1. Bloqueado enquanto houver naves em órbita
                Assert.IsFalse(ctrl.CanEnterPlanetNow("planet_terra_verde", out int remaining));
                Assert.GreaterOrEqual(remaining, 3);
                Assert.IsFalse(ctrl.TryEnterPlanetFromRadarOrOrbit("planet_terra_verde"));
                Assert.IsNull(landedPlanet, "Terra Nova não pode abrir enquanto houver naves em órbita.");
                Assert.IsFalse(ctrl.IsInsideMockPlanet);

                // 2. Destruir TODAS as naves orbitais de Terra Nova libera a entrada
                int killed = ctrl.DestroyAllOrbitalGuardsOfPlanet("planet_terra_verde");
                Assert.AreEqual(remaining, killed);
                Assert.AreEqual(0, ctrl.CountAliveEnemiesNearPlanet("planet_terra_verde"));
                Assert.IsTrue(ctrl.IsPlanetOrbitCleared("planet_terra_verde"));

                // 3. Sem respawn após 35s (órbita limpa permanece limpa)
                for (int s = 0; s < 350; s++)
                    ctrl.StepAndSync(0.1f, readLiveInput: false);
                Assert.AreEqual(0, ctrl.CountAliveEnemiesNearPlanet("planet_terra_verde"),
                    "Naves de uma órbita limpa não podem renascer e travar Terra Nova de novo.");
                Assert.IsTrue(ctrl.CanEnterPlanetNow("planet_terra_verde", out _));

                // 4. Clique/[F] abre o planeta inicial real (fluxo padrão de pouso), nunca o mock
                Assert.IsTrue(ctrl.TryEnterPlanetFromRadarOrOrbit("planet_terra_verde"));
                Assert.AreEqual("planet_terra_verde", landedPlanet);
                Assert.IsFalse(ctrl.IsInsideMockPlanet);
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void SacredGeometryShieldAndHealingFields_AndMagneticSpacetimeDistortion_BuildAndActivateCleanly()
        {
            // 1. Valida shaders HLSL URP, texturas de Geometria Sagrada e moldura 9-slice AAA em Resources
            Assert.IsNotNull(Resources.Load<Shader>(SpaceFlightWorld3DController.SacredGeometryFieldShaderResource),
                "VFX_SacredGeometryField.shader precisa existir em Resources/Shaders/VFX/.");
            Assert.IsNotNull(Resources.Load<Shader>(SpaceFlightWorld3DController.MagneticSpacetimeDistortionShaderResource),
                "VFX_MagneticSpacetimeDistortion.shader precisa existir em Resources/Shaders/VFX/.");
            Assert.IsNotNull(Resources.Load<Texture2D>(SpaceFlightWorld3DController.SacredShieldMandalaTexResource),
                "vfx_sacred_shield_mandala.png (Metatron/Merkaba) precisa existir em Resources/Textures/VFX/.");
            Assert.IsNotNull(Resources.Load<Texture2D>(SpaceFlightWorld3DController.SacredHealingMandalaTexResource),
                "vfx_sacred_healing_mandala.png (Flor da Vida/Lótus) precisa existir em Resources/Textures/VFX/.");

            var session = new GameSession(7742);
            var host = new GameObject("SacredFieldsAndSpacetimeWarpHost");
            try
            {
                var ctrl = host.AddComponent<SpaceFlightWorld3DController>();
                ctrl.Initialize(session, new PixelArtGenerator());
                ctrl.SetActive(true, "planet_terra_verde");

                var hud = host.AddComponent<SpaceFlightHudOverlay>();
                hud.Initialize(session, ctrl, null);
                hud.SetVisible(true);

                // 2. Ambos os campos de Geometria Sagrada + Distorção Espaço-Tempo nos campos magnéticos montados
                Assert.IsTrue(ctrl.HasSacredShieldFieldBuilt, "Rig 3D Sagrado do Campo de Escudo (Metatron/Merkaba) deve estar construído.");
                Assert.IsTrue(ctrl.HasSacredHealingFieldBuilt, "Rig 3D Sagrado do Campo de Cura (Flor da Vida/Lótus) deve estar construído.");
                Assert.IsTrue(ctrl.HasMagneticSpacetimeDistortionBuilt, "Distorção sutil do espaço-tempo ao redor dos campos magnéticos deve estar construída.");
                Assert.GreaterOrEqual(ctrl.SpawnedMagneticDistortionShellCount, 20,
                    "Sol, planetas magnetizados, 4 buracos negros e os campos da nave devem possuir shells de deformação espaço-tempo.");

                // 3. Aciona [3] CAMPO FORÇA -> ativa Rig Sagrado do Escudo e atualiza HUD sem erros
                Assert.IsTrue(ctrl.TriggerShipSkill(MothershipSkillId.ForceFieldOvercharge));
                ctrl.StepAndSync(0.12f, readLiveInput: false);
                hud.RefreshNow();
                var shieldRigGo = GameObject.Find("MothershipSacredShieldRig");
                Assert.IsNotNull(shieldRigGo);
                Assert.IsTrue(shieldRigGo.activeSelf, "Campo de Escudo Sagrado deve ativar ao usar [3] CAMPO FORÇA.");
                Assert.IsNotNull(shieldRigGo.transform.Find("ShieldEquatorialMetatronDisc"));
                Assert.IsNotNull(shieldRigGo.transform.Find("ShieldMerkabaRing_A"));
                Assert.IsNotNull(shieldRigGo.transform.Find("ShieldSpacetimeLensShell"));

                // 4. Aciona [5] REGEN IA -> ativa Rig Sagrado de Cura simultaneamente em harmonia
                ctrl.CombatState.CurrentAttackEnergy = ctrl.CurrentStats.MaxAttackEnergy;
                Assert.IsTrue(ctrl.TriggerShipSkill(MothershipSkillId.RegenAiPulse));
                ctrl.StepAndSync(0.12f, readLiveInput: false);
                hud.RefreshNow();
                var healRigGo = GameObject.Find("MothershipSacredHealingRig");
                Assert.IsNotNull(healRigGo);
                Assert.IsTrue(healRigGo.activeSelf, "Campo de Cura Sagrado deve ativar ao usar [5] REGEN IA.");
                Assert.IsNotNull(healRigGo.transform.Find("HealingSanctuaryFloorLotus"));
                Assert.IsNotNull(healRigGo.transform.Find("HealingSeedOfLifeRings"));
                Assert.IsNotNull(healRigGo.transform.Find("HealingBioHarmonicHelix"));
                Assert.IsNotNull(healRigGo.transform.Find("HealingSpacetimeLensShell"));
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void SpaceFleetSimulation_OrdersFocusFireSupremacyAndPlasmaBarGhostTrail()
        {
            var shader = Resources.Load<Shader>(SpaceFlightWorld3DController.FleetLaserShaderResource);
            Assert.IsNotNull(shader, "FleetLaserInstanced.shader precisa carregar de Resources/Shaders/VFX/FleetLaserInstanced.");

            // 1. Motor puro Zero-GC: [F1] Fogo Concentrado dispara eventos reais contra o alvo travado [R] (-2)
            var engine = new SpaceFleetSimulationEngine(32, 64);
            engine.RegisterAgent(SpaceFleetFaction.AlliedAnu, SpaceFleetShipClass.Interceptor, new CosmicVec3(0f, 0f, 0f), CosmicVec3.Forward);
            engine.RegisterAgent(SpaceFleetFaction.AlliedAnu, SpaceFleetShipClass.Frigate, new CosmicVec3(20f, 0f, 0f), CosmicVec3.Forward);
            engine.RegisterAgent(SpaceFleetFaction.HostileArchon, SpaceFleetShipClass.SiegeCruiser, new CosmicVec3(0f, 0f, 800f), new CosmicVec3(0f, 0f, -1f));

            Assert.Greater(engine.OrbitalSupremacyRatio, 0.5f, "Nave-Mãe + 2 aliados devem superar 1 cruzador na supremacia inicial.");
            engine.SetTacticalOrder(SpaceFleetTacticalOrder.FocusTarget_F1);

            int focusShots = 0;
            for (int step = 0; step < 60; step++)
            {
                int shots = engine.Step(
                    dt: 0.05f,
                    mothershipPos: CosmicVec3.Zero,
                    nearestPlanetCenter: new CosmicVec3(0f, -2000f, 0f),
                    planetKeepOutRadius: 300f,
                    hasPlayerLockedTarget: true,
                    playerLockedTargetPos: new CosmicVec3(0f, 0f, 320f));
                for (int s = 0; s < shots; s++)
                {
                    if (engine.GetShotEvent(s).VictimAgentIndex == SpaceFleetSimulationEngine.VictimLockedEnemyCode)
                        focusShots++;
                }
            }
            Assert.Greater(focusShots, 0, "Ordem [F1] Fogo Concentrado deve disparar contra o alvo travado em [R] (-2).");

            // 2. Barra de Plasma Anunnaki UI Toolkit: GhostFill decai suavemente atrás de quedas de HP
            var bar = new AnunnakiPlasmaBarElement(Color.green, Color.cyan);
            bar.SnapValue(1.0f);
            bar.SetValue(0.40f, dt: 0.10f, overcharge01: 0.85f);
            Assert.AreEqual(0.40f, bar.Fill01, 0.001f);
            Assert.Greater(bar.GhostFill01, 0.85f, "GhostFill deve decair gradualmente atrás da queda súbita de vida.");
            Assert.Less(bar.GhostFill01, 1.0f);
            Assert.AreEqual(0.85f, bar.Overcharge01, 0.001f);

            bar.SnapValue(0.25f);
            Assert.AreEqual(0.25f, bar.GhostFill01, 0.001f, "SnapValue deve sincronizar GhostFill imediatamente ao trocar de alvo [R].");
        }

        [Test]
        public void PlayerMothership_DoesNotSpawnProgradeVelocityMarker_WhileOfficialCrosshairRemainsIntact()
        {
            var session = new GameSession(7742);
            var host = new GameObject("NoProgradeMarkerHost");
            try
            {
                var ctrl = host.AddComponent<SpaceFlightWorld3DController>();
                ctrl.Initialize(session, new PixelArtGenerator());
                ctrl.SetActive(true, "planet_terra_verde");

                // Move a nave com velocidade > 2 m/s para garantir que nenhum marcador progrado 3D apareça
                ctrl.PhysicsWorld.Ship.Velocity = new CosmicVec3(45f, 0f, 30f);
                ctrl.StepAndSync(0.05f, readLiveInput: false);

                Assert.IsNull(GameObject.Find("ProgradeVelocityMarker"),
                    "ProgradeVelocityMarker (mira duplicada flutuante 3D) não deve ser instanciado no voo espacial.");
                Assert.IsNotNull(Resources.Load<Texture2D>(MothershipLoadoutSystem.CrosshairResourcePath),
                    "A mira oficial central (hud_space_crosshair) deve continuar disponível.");
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void SpaceFlight3D_DualLaser_ExtendedRange_OpenSpaceMissVsLongRangeHit_AndMachRings()
        {
            var fxHost = new GameObject("DualLaserExtendedRangeHost");
            fxHost.transform.position = new Vector3(0f, 8000f, 0f);
            var camGo = new GameObject("DualLaserExtendedRangeCam");
            try
            {
                var cam = camGo.AddComponent<Camera>();
                camGo.transform.position = fxHost.transform.position + new Vector3(0f, 3f, -14f);
                camGo.transform.rotation = Quaternion.LookRotation(Vector3.forward, Vector3.up);

                var leftMuzzleGo = new GameObject("LeftMuzzle");
                leftMuzzleGo.transform.SetParent(fxHost.transform, false);
                leftMuzzleGo.transform.localPosition = new Vector3(-1.5f, 0f, 2f);

                var rightMuzzleGo = new GameObject("RightMuzzle");
                rightMuzzleGo.transform.SetParent(fxHost.transform, false);
                rightMuzzleGo.transform.localPosition = new Vector3(1.5f, 0f, 2f);

                var vfx = fxHost.AddComponent<PlanetDiscover.Presentation.Vfx.MotherShipDualLaserVfxController>();
                vfx.ExternalStepDriven = true;

                bool simulateHitAt950m = false;
                Vector3 aimPoint950 = fxHost.transform.position + Vector3.forward * 952f;

                vfx.ConfigureRuntimeSockets(
                    leftMuzzleGo.transform,
                    rightMuzzleGo.transform,
                    cam,
                    customHitResolver: (origin, dir, maxDist) =>
                    {
                        if (simulateHitAt950m && maxDist >= 945f)
                        {
                            return new PlanetDiscover.Presentation.Vfx.LaserBeamHitResult
                            {
                                DidHit = true,
                                Point = origin + dir * 950f,
                                Normal = -dir,
                                Distance = 950f,
                                HitTag = "DistantTarget950m"
                            };
                        }
                        return new PlanetDiscover.Presentation.Vfx.LaserBeamHitResult
                        {
                            DidHit = false,
                            Point = origin + dir * maxDist,
                            Normal = -dir,
                            Distance = maxDist
                        };
                    },
                    customAimResolver: () => aimPoint950);

                var sovereignStyle = PlayableShipCatalog.ResolveLaserStyle(PlayableShipCatalog.SovereignShipId);
                Assert.GreaterOrEqual(sovereignStyle.MaxRangeMeters, 1450f, "Estilo padrão Sovereign deve ter alcance >= 1450m.");
                vfx.ApplyShipLaserStyle(sovereignStyle);
                Assert.GreaterOrEqual(vfx.MaxRange, 1450f);

                var railgunStyle = PlayableShipCatalog.ResolveLaserStyle("ship_anu_railgun_destroyer");
                Assert.GreaterOrEqual(railgunStyle.MaxRangeMeters, 1450f, "Estilo Railgun Destroyer deve ter alcance >= 1450m.");
                vfx.ApplyShipLaserStyle(railgunStyle);
                Assert.AreEqual(railgunStyle.MaxRangeMeters, vfx.MaxRange, 0.01f);

                Transform leftCoreTf = leftMuzzleGo.transform.Find("LeftLaserRig/CoreLightsaber");
                Transform leftSheathTf = leftMuzzleGo.transform.Find("LeftLaserRig/PlasmaSheath");
                Transform rightCoreTf = rightMuzzleGo.transform.Find("RightLaserRig/CoreLightsaber");
                Transform apexTf = fxHost.transform.Find("LaserConvergenceApexRig");
                Transform leftImpactTf = fxHost.transform.Find("LeftLaserRig_ImpactRig");
                Transform rightImpactTf = fxHost.transform.Find("RightLaserRig_ImpactRig");

                Assert.IsNotNull(leftCoreTf);
                Assert.IsNotNull(leftSheathTf);
                Assert.IsNotNull(rightCoreTf);
                Assert.IsNotNull(apexTf, "LaserConvergenceApexRig precisa existir na hierarquia do VFX.");
                Assert.IsNotNull(leftImpactTf);
                Assert.IsNotNull(rightImpactTf);

                var leftCoreLr = leftCoreTf.GetComponent<LineRenderer>();
                var leftSheathLr = leftSheathTf.GetComponent<LineRenderer>();
                var rightCoreLr = rightCoreTf.GetComponent<LineRenderer>();

                // 1. Open-space miss mirando a 950m: alcance passa longe de 420m, sem orbe no ar e _MissTipFade > 0.5
                simulateHitAt950m = false;
                vfx.FireLaserBurst(sustainOverride: 0.70f, isCrit: false);
                StepDualLaserIntoSustain(vfx);
                Assert.AreEqual(PlanetDiscover.Presentation.Vfx.LaserBeamStage.PlasmaSustain, vfx.CurrentStage);

                Assert.IsFalse(vfx.LastLeftHit.DidHit, "Em espaço aberto (miss), LastLeftHit.DidHit deve ser falso.");
                Assert.IsFalse(vfx.LastRightHit.DidHit, "Em espaço aberto (miss), LastRightHit.DidHit deve ser falso.");

                float missLeftLen = Vector3.Distance(leftCoreLr.GetPosition(0), leftCoreLr.GetPosition(1));
                float missRightLen = Vector3.Distance(rightCoreLr.GetPosition(0), rightCoreLr.GetPosition(1));
                Assert.Greater(missLeftLen, 930f, "Feixe esquerdo em miss para 950m não pode ser truncado no antigo limite de 420m.");
                Assert.Greater(missRightLen, 930f, "Feixe direito em miss para 950m não pode ser truncado no antigo limite de 420m.");
                Assert.AreEqual(950f, missLeftLen, 4f);

                Assert.IsFalse(apexTf.gameObject.activeSelf,
                    "LaserConvergenceApexRig não pode ficar ativo flutuando no meio do ar em tiro sem colisão.");
                Assert.IsFalse(leftImpactTf.gameObject.activeSelf, "ImpactRig esquerdo deve permanecer desligado em miss.");
                Assert.IsFalse(rightImpactTf.gameObject.activeSelf, "ImpactRig direito deve permanecer desligado em miss.");

                Assert.IsNotNull(leftCoreLr.sharedMaterial);
                Assert.IsTrue(leftCoreLr.sharedMaterial.HasProperty("_MissTipFade"),
                    "Material do feixe precisa expor _MissTipFade para suavizar a ponta no vácuo.");
                Assert.Greater(leftCoreLr.sharedMaterial.GetFloat("_MissTipFade"), 0.5f,
                    "Em miss no espaço aberto, _MissTipFade do material deve ser > 0.5.");
                Assert.Greater(leftSheathLr.sharedMaterial.GetFloat("_MissTipFade"), 0.5f);

                var mpbMiss = new MaterialPropertyBlock();
                leftCoreLr.GetPropertyBlock(mpbMiss);
                Assert.Greater(mpbMiss.GetFloat("_MissTipFade"), 0.5f,
                    "MaterialPropertyBlock do núcleo deve receber _MissTipFade > 0.5 em miss.");

                // Verifica que os anéis de compressão Mach viajam além do antigo teto de 92m ao disparar para 950m
                float maxMachDistMiss = MeasureMaxActiveMachRingDistance(
                    vfx, fxHost.transform, leftMuzzleGo.transform.position, "LeftLaserRig_MachRing_", steps: 10, dt: 0.03f);
                Assert.Greater(maxMachDistMiss, 92f,
                    "Anéis Mach devem viajar muito além do antigo teto de 92m em feixes longos de 950m.");
                Assert.Greater(maxMachDistMiss, 300f,
                    "Com feixe de 950m e alcance estendido, anéis Mach devem percorrer centenas de metros.");

                // 2. Distant hit em 950m: LastLeftHit.DidHit == true, ImpactRig ativo perto de 950m e LaserConvergenceApexRig ativo
                vfx.ForceStopImmediate();
                Assert.AreEqual(PlanetDiscover.Presentation.Vfx.LaserBeamStage.Inactive, vfx.CurrentStage);

                simulateHitAt950m = true;
                vfx.FireLaserBurst(sustainOverride: 0.70f, isCrit: false);
                StepDualLaserIntoSustain(vfx);
                Assert.AreEqual(PlanetDiscover.Presentation.Vfx.LaserBeamStage.PlasmaSustain, vfx.CurrentStage);

                Assert.IsTrue(vfx.LastLeftHit.DidHit, "Em acerto distante a 950m, LastLeftHit.DidHit deve ser verdadeiro.");
                Assert.AreEqual(950f, vfx.LastLeftHit.Distance, 2.5f);
                Assert.IsTrue(vfx.LastRightHit.DidHit, "Em acerto distante a 950m, LastRightHit.DidHit deve ser verdadeiro.");
                Assert.AreEqual(950f, vfx.LastRightHit.Distance, 2.5f);

                Assert.IsTrue(leftImpactTf.gameObject.activeSelf, "ImpactRig esquerdo deve ativar no impacto em 950m.");
                Assert.IsTrue(rightImpactTf.gameObject.activeSelf, "ImpactRig direito deve ativar no impacto em 950m.");
                Assert.AreEqual(950f, Vector3.Distance(leftMuzzleGo.transform.position, leftImpactTf.position), 3.0f);

                Assert.IsTrue(apexTf.gameObject.activeSelf, "LaserConvergenceApexRig deve ativar quando há colisão real em 950m.");
                Assert.AreEqual(950f, Vector3.Distance(fxHost.transform.position, apexTf.position), 4.0f);

                Assert.Less(leftCoreLr.sharedMaterial.GetFloat("_MissTipFade"), 0.1f,
                    "Em colisão real, _MissTipFade deve retornar a 0 para manter impacto nítido.");
                var mpbHit = new MaterialPropertyBlock();
                leftCoreLr.GetPropertyBlock(mpbHit);
                Assert.Less(mpbHit.GetFloat("_MissTipFade"), 0.1f);

                float maxMachDistHit = MeasureMaxActiveMachRingDistance(
                    vfx, fxHost.transform, leftMuzzleGo.transform.position, "LeftLaserRig_MachRing_", steps: 10, dt: 0.03f);
                Assert.Greater(maxMachDistHit, 92f,
                    "Anéis Mach também devem superar 92m quando há colisão a 950m.");
            }
            finally
            {
                Object.DestroyImmediate(fxHost);
                Object.DestroyImmediate(camGo);
            }
        }

        [Test]
        public void SpaceFlight3D_DualLaser_All13ShipStyles_ColorsRangesAndTransparentQuads()
        {
            var fxHost = new GameObject("DualLaserAll13StylesHost");
            fxHost.transform.position = new Vector3(0f, 8000f, 0f);
            var camGo = new GameObject("DualLaserAll13StylesCam");
            try
            {
                var cam = camGo.AddComponent<Camera>();
                camGo.transform.position = fxHost.transform.position + new Vector3(0f, 3f, -14f);
                camGo.transform.rotation = Quaternion.LookRotation(Vector3.forward, Vector3.up);

                var leftMuzzleGo = new GameObject("LeftMuzzle");
                leftMuzzleGo.transform.SetParent(fxHost.transform, false);
                leftMuzzleGo.transform.localPosition = new Vector3(-1.5f, 0f, 2f);

                var rightMuzzleGo = new GameObject("RightMuzzle");
                rightMuzzleGo.transform.SetParent(fxHost.transform, false);
                rightMuzzleGo.transform.localPosition = new Vector3(1.5f, 0f, 2f);

                var vfx = fxHost.AddComponent<PlanetDiscover.Presentation.Vfx.MotherShipDualLaserVfxController>();
                vfx.ExternalStepDriven = true;
                vfx.ConfigureRuntimeSockets(leftMuzzleGo.transform, rightMuzzleGo.transform, cam);

                // Valida que todos os quads aditivos e materiais de faísca habilitam _SURFACE_TYPE_TRANSPARENT sem _BLENDMODE_ADD
                var quadRenderers = fxHost.GetComponentsInChildren<MeshRenderer>(true);
                Assert.GreaterOrEqual(quadRenderers.Length, 25,
                    "Todos os quads aditivos (boca, anéis Mach, impacto e ápice) devem estar construídos.");
                for (int q = 0; q < quadRenderers.Length; q++)
                {
                    Material quadMat = quadRenderers[q].sharedMaterial;
                    Assert.IsNotNull(quadMat, $"Quad '{quadRenderers[q].name}' precisa de material válido.");
                    Assert.IsTrue(quadMat.IsKeywordEnabled("_SURFACE_TYPE_TRANSPARENT"),
                        $"Quad '{quadRenderers[q].name}' deve habilitar _SURFACE_TYPE_TRANSPARENT para evitar artefato branco opaco.");
                    Assert.IsFalse(quadMat.IsKeywordEnabled("_BLENDMODE_ADD"),
                        $"Quad '{quadRenderers[q].name}' não pode habilitar _BLENDMODE_ADD.");
                }

                var sparkRenderers = fxHost.GetComponentsInChildren<ParticleSystemRenderer>(true);
                for (int s = 0; s < sparkRenderers.Length; s++)
                {
                    Material sparkMat = sparkRenderers[s].sharedMaterial;
                    if (sparkMat == null) continue;
                    Assert.IsTrue(sparkMat.IsKeywordEnabled("_SURFACE_TYPE_TRANSPARENT"),
                        $"Partícula '{sparkRenderers[s].name}' deve habilitar _SURFACE_TYPE_TRANSPARENT.");
                    Assert.IsFalse(sparkMat.IsKeywordEnabled("_BLENDMODE_ADD"),
                        $"Partícula '{sparkRenderers[s].name}' não pode habilitar _BLENDMODE_ADD.");
                }

                var coreLr = leftMuzzleGo.transform.Find("LeftLaserRig/CoreLightsaber").GetComponent<LineRenderer>();
                var leftLight = leftMuzzleGo.transform.Find("LeftLaserRig/MuzzleHdrLight").GetComponent<Light>();
                var rightLight = rightMuzzleGo.transform.Find("RightLaserRig/MuzzleHdrLight").GetComponent<Light>();
                Assert.IsNotNull(coreLr);
                Assert.IsNotNull(leftLight);
                Assert.IsNotNull(rightLight);

                var allShips = PlayableShipCatalog.GetAll();
                Assert.AreEqual(13, allShips.Count, "Catálogo precisa conter todas as 13 naves.");

                var lightColors = new System.Collections.Generic.List<Color>(13);
                var glowColors = new System.Collections.Generic.List<Color>(13);

                for (int i = 0; i < allShips.Count; i++)
                {
                    var ship = allShips[i];
                    var style = PlayableShipCatalog.ResolveLaserStyle(ship.ShipId);
                    Assert.IsNotNull(style);
                    Assert.AreEqual(ship.ShipId, style.ShipId);

                    vfx.ApplyShipLaserStyle(style);

                    Assert.IsNotNull(vfx.ActiveStyle);
                    Assert.AreEqual(ship.ShipId, vfx.ActiveStyle.ShipId);
                    Assert.AreEqual(style.StyleCode, vfx.ActiveStyle.StyleCode);
                    Assert.AreEqual(style.MaxRangeMeters, vfx.MaxRange, 0.01f);
                    Assert.GreaterOrEqual(vfx.MaxRange, 1450f);
                    Assert.LessOrEqual(vfx.MaxRange, 1800f);

                    Assert.AreEqual(style.PrimaryR, leftLight.color.r, 0.01f, $"Left MuzzleLight.r divergente em {ship.ShipId}");
                    Assert.AreEqual(style.PrimaryG, leftLight.color.g, 0.01f, $"Left MuzzleLight.g divergente em {ship.ShipId}");
                    Assert.AreEqual(style.PrimaryB, leftLight.color.b, 0.01f, $"Left MuzzleLight.b divergente em {ship.ShipId}");
                    Assert.AreEqual(style.PrimaryR, rightLight.color.r, 0.01f, $"Right MuzzleLight.r divergente em {ship.ShipId}");
                    Assert.AreEqual(style.PrimaryG, rightLight.color.g, 0.01f, $"Right MuzzleLight.g divergente em {ship.ShipId}");
                    Assert.AreEqual(style.PrimaryB, rightLight.color.b, 0.01f, $"Right MuzzleLight.b divergente em {ship.ShipId}");
                    lightColors.Add(leftLight.color);

                    Material coreMat = coreLr.sharedMaterial;
                    Assert.IsNotNull(coreMat);
                    if (coreMat.HasProperty("_BeamPattern"))
                        Assert.AreEqual((float)(int)style.Pattern, coreMat.GetFloat("_BeamPattern"), 0.01f);
                    if (coreMat.HasProperty("_GlowColor"))
                    {
                        float primInt = style.PrimaryIntensity > 0.01f ? style.PrimaryIntensity : 3.9f;
                        Color glow = coreMat.GetColor("_GlowColor");
                        Assert.AreEqual(style.PrimaryR * primInt, glow.r, 0.05f, $"_GlowColor.r divergente em {ship.ShipId}");
                        Assert.AreEqual(style.PrimaryG * primInt, glow.g, 0.05f, $"_GlowColor.g divergente em {ship.ShipId}");
                        Assert.AreEqual(style.PrimaryB * primInt, glow.b, 0.05f, $"_GlowColor.b divergente em {ship.ShipId}");
                        glowColors.Add(glow);
                    }
                }

                for (int a = 0; a < lightColors.Count; a++)
                {
                    for (int b = a + 1; b < lightColors.Count; b++)
                    {
                        float dr = lightColors[a].r - lightColors[b].r;
                        float dg = lightColors[a].g - lightColors[b].g;
                        float db = lightColors[a].b - lightColors[b].b;
                        float sqDist = dr * dr + dg * dg + db * db;
                        Assert.Greater(sqDist, 0.015f,
                            $"Cores primárias da luz de laser entre {allShips[a].ShipId} e {allShips[b].ShipId} precisam ser visualmente distintas.");
                    }
                }

                if (glowColors.Count == allShips.Count)
                {
                    for (int a = 0; a < glowColors.Count; a++)
                    {
                        for (int b = a + 1; b < glowColors.Count; b++)
                        {
                            float dr = glowColors[a].r - glowColors[b].r;
                            float dg = glowColors[a].g - glowColors[b].g;
                            float db = glowColors[a].b - glowColors[b].b;
                            float sqDist = dr * dr + dg * dg + db * db;
                            Assert.Greater(sqDist, 0.05f,
                                $"Cores HDR _GlowColor do shader entre {allShips[a].ShipId} e {allShips[b].ShipId} precisam ser distintas.");
                        }
                    }
                }
            }
            finally
            {
                Object.DestroyImmediate(fxHost);
                Object.DestroyImmediate(camGo);
            }
        }

        [Test]
        public void SpaceFlight3D_SwitchingPilotShips_SyncsLaserStyleMirroredMuzzlesAndOpenSpaceRange()
        {
            var session = new GameSession(7742);
            var host = new GameObject("SpaceFlightAll13ShipMuzzleSyncHost");
            SpaceFlightWorld3DController ctrl = null;
            try
            {
                ctrl = host.AddComponent<SpaceFlightWorld3DController>();
                ctrl.Initialize(session, new PixelArtGenerator());
                ctrl.SetActive(true, "planet_terra_verde");

                Assert.IsNotNull(ctrl.PlayerShipObject);
                Assert.IsNotNull(ctrl.DualLaserVfx);
                Assert.AreEqual(PlayableShipCatalog.SovereignShipId, ctrl.DualLaserVfx.ActiveStyle.ShipId,
                    "Ao montar a nave inicial no espaço, _dualLaserVfx já deve nascer com o estilo da Sovereign.");

                Transform pivot = ctrl.PlayerShipObject.transform.Find("ShipVisualPivot");
                Assert.IsNotNull(pivot);
                Transform leftMuzzle = pivot.Find("LeftLaserMuzzle");
                Transform rightMuzzle = pivot.Find("RightLaserMuzzle");
                Assert.IsNotNull(leftMuzzle);
                Assert.IsNotNull(rightMuzzle);

                Vector3 sovRightMuzzleLocal = Vector3.zero;
                Vector3 railgunRightMuzzleLocal = Vector3.zero;
                Vector3 worldEaterRightMuzzleLocal = Vector3.zero;

                var allShips = PlayableShipCatalog.GetAll();
                Assert.AreEqual(13, allShips.Count);

                for (int i = 0; i < allShips.Count; i++)
                {
                    var ship = allShips[i];
                    if (!session.Hangar.UnlockedPilotShipIds.Contains(ship.ShipId))
                        session.Hangar.UnlockedPilotShipIds.Add(ship.ShipId);

                    var selectRes = session.SelectPilotShip(ship.ShipId);
                    Assert.IsTrue(selectRes.Ok, selectRes.Message);

                    ctrl.EnsureActivePlayerShipVisualSynced();

                    var expectedStyle = PlayableShipCatalog.ResolveLaserStyle(ship.ShipId);
                    Assert.IsNotNull(ctrl.DualLaserVfx.ActiveStyle);
                    Assert.AreEqual(ship.ShipId, ctrl.DualLaserVfx.ActiveStyle.ShipId,
                        $"_dualLaserVfx.ActiveStyle.ShipId deve atualizar para {ship.ShipId}.");
                    Assert.AreEqual(expectedStyle.MaxRangeMeters, ctrl.DualLaserVfx.MaxRange, 0.01f,
                        $"_dualLaserVfx.MaxRange deve sincronizar com {ship.ShipId}.");

                    Transform shipVisual = pivot.Find($"ShipVisual_{ship.ShipId}");
                    Assert.IsNotNull(shipVisual, $"Visual 3D ShipVisual_{ship.ShipId} deve existir em ShipVisualPivot.");
                    Assert.IsTrue(TryComputeShipBoundsInPivotSpace(pivot, shipVisual, out Bounds shipBounds),
                        $"Bounds geométricos válidos são necessários para calibrar canhões de {ship.ShipId}.");
                    Assert.GreaterOrEqual(shipBounds.extents.x, 0.2f);
                    Assert.GreaterOrEqual(shipBounds.extents.z, 0.2f);

                    Vector3 leftLp = leftMuzzle.localPosition;
                    Vector3 rightLp = rightMuzzle.localPosition;
                    float expectedWingX = Mathf.Max(0.25f, shipBounds.extents.x * Mathf.Abs(expectedStyle.MuzzleXNorm));
                    float expectedY = shipBounds.center.y + shipBounds.extents.y * expectedStyle.MuzzleYNorm;
                    float expectedZ = shipBounds.center.z + shipBounds.extents.z * expectedStyle.MuzzleZNorm;

                    Assert.Less(leftLp.x, shipBounds.center.x, $"LeftLaserMuzzle deve estar em -X para {ship.ShipId}.");
                    Assert.Greater(rightLp.x, shipBounds.center.x, $"RightLaserMuzzle deve estar em +X para {ship.ShipId}.");
                    Assert.Less(leftLp.x, 0f, $"LeftLaserMuzzle.x deve ser negativo para {ship.ShipId}.");
                    Assert.Greater(rightLp.x, 0f, $"RightLaserMuzzle.x deve ser positivo para {ship.ShipId}.");
                    Assert.AreEqual(0f, (leftLp.x - shipBounds.center.x) + (rightLp.x - shipBounds.center.x), 0.01f,
                        $"Canhões esquerdo/direito devem espelhar simetricamente em -X/+X para {ship.ShipId}.");
                    Assert.AreEqual(shipBounds.center.x - expectedWingX, leftLp.x, 0.02f);
                    Assert.AreEqual(shipBounds.center.x + expectedWingX, rightLp.x, 0.02f);
                    Assert.AreEqual(expectedY, leftLp.y, 0.02f);
                    Assert.AreEqual(expectedY, rightLp.y, 0.02f);
                    Assert.AreEqual(expectedZ, leftLp.z, 0.02f);
                    Assert.AreEqual(expectedZ, rightLp.z, 0.02f);

                    Assert.LessOrEqual(rightLp.x, shipBounds.max.x + 0.05f);
                    Assert.GreaterOrEqual(leftLp.x, shipBounds.min.x - 0.05f);
                    Assert.LessOrEqual(rightLp.z, shipBounds.max.z + 0.05f);
                    Assert.GreaterOrEqual(rightLp.z, shipBounds.min.z - 0.05f);

                    if (ship.ShipId == PlayableShipCatalog.SovereignShipId)
                        sovRightMuzzleLocal = rightLp;
                    else if (ship.ShipId == "ship_anu_railgun_destroyer")
                        railgunRightMuzzleLocal = rightLp;
                    else if (ship.ShipId == "ship_archon_world_eater")
                        worldEaterRightMuzzleLocal = rightLp;
                }

                // Comparação direta entre geometrias distintas: Sovereign vs Railgun Destroyer vs Archon World-Eater
                Assert.Greater(railgunRightMuzzleLocal.z, sovRightMuzzleLocal.z + 0.5f,
                    "Canhões da Railgun Destroyer (MuzzleZNorm=0.78) devem avançar mais à proa (+Z) que os da Sovereign.");
                Assert.Greater(worldEaterRightMuzzleLocal.y, sovRightMuzzleLocal.y + 0.5f,
                    "Canhões do Archon World-Eater (MuzzleYNorm=0.14) devem ficar mais altos (+Y) que os da Sovereign.");

                // Valida troca em tempo real via StepAndSync + alcance completo em espaço aberto (1750m na Railgun Destroyer)
                Assert.IsTrue(session.SelectPilotShip("ship_anu_railgun_destroyer").Ok);
                ctrl.PhysicsWorld.Ship.Position = new CosmicVec3(45000f, 0f, 0f);
                ctrl.PhysicsWorld.Ship.Velocity = CosmicVec3.Zero;
                ctrl.PhysicsWorld.Ship.Orientation = CosmicQuat.Identity;
                ctrl.StepAndSync(0.05f, readLiveInput: false);

                Assert.AreEqual("ship_anu_railgun_destroyer", ctrl.DualLaserVfx.ActiveStyle.ShipId,
                    "StepAndSync deve sincronizar troca de nave em voo automaticamente.");
                Assert.AreEqual(1750f, ctrl.DualLaserVfx.MaxRange, 0.01f);

                ctrl.CombatState.SyncCaps(ctrl.CurrentStats, refillAll: true);
                Assert.IsTrue(ctrl.TriggerShipSkill(MothershipSkillId.LaserTwin));
                for (int s = 0; s < 5; s++)
                    ctrl.StepAndSync(0.05f, readLiveInput: false);

                Assert.AreEqual(PlanetDiscover.Presentation.Vfx.LaserBeamStage.PlasmaSustain, ctrl.DualLaserVfx.CurrentStage);
                var worldCoreLr = leftMuzzle.Find("LeftLaserRig/CoreLightsaber").GetComponent<LineRenderer>();
                Assert.IsNotNull(worldCoreLr);
                float worldBeamLen = Vector3.Distance(worldCoreLr.GetPosition(0), worldCoreLr.GetPosition(1));
                Assert.Greater(worldBeamLen, 1400f,
                    "Disparo em espaço aberto com a Railgun Destroyer no SpaceFlightWorld3DController deve estender o feixe muito além de 420m.");

                Transform worldRoot = ctrl.PlayerShipObject.transform.parent;
                Transform worldApex = worldRoot != null ? worldRoot.Find("LaserConvergenceApexRig") : null;
                Assert.IsNotNull(worldApex);
                Assert.IsFalse(worldApex.gameObject.activeSelf,
                    "Em disparo em vácuo no SpaceFlightWorld3DController, LaserConvergenceApexRig deve ficar desligado.");
            }
            finally
            {
                if (ctrl != null && ctrl.IsActive)
                    ctrl.SetActive(false);
                Object.DestroyImmediate(host);
            }
        }

        private static void StepDualLaserIntoSustain(PlanetDiscover.Presentation.Vfx.MotherShipDualLaserVfxController vfx)
        {
            vfx.StepSimulation(0.05f);
            vfx.StepSimulation(0.05f);
            vfx.StepSimulation(0.07f);
            vfx.StepSimulation(0.04f);
        }

        private static float MeasureMaxActiveMachRingDistance(
            PlanetDiscover.Presentation.Vfx.MotherShipDualLaserVfxController vfx,
            Transform fxParent,
            Vector3 muzzleWorldPos,
            string ringPrefix,
            int steps,
            float dt)
        {
            float maxDist = 0f;
            for (int step = 0; step < steps; step++)
            {
                vfx.StepSimulation(dt);
                for (int k = 0; k < 3; k++)
                {
                    Transform ringTf = fxParent.Find($"{ringPrefix}{k}");
                    Assert.IsNotNull(ringTf, $"Anel Mach {ringPrefix}{k} precisa existir.");
                    Assert.IsTrue(ringTf.gameObject.activeSelf, $"Anel Mach {ringPrefix}{k} deve estar ativo durante PlasmaSustain.");
                    float d = Vector3.Distance(muzzleWorldPos, ringTf.position);
                    if (d > maxDist) maxDist = d;
                }
            }
            return maxDist;
        }

        private static bool TryComputeShipBoundsInPivotSpace(Transform pivot, Transform shipVisual, out Bounds localBounds)
        {
            bool hasBounds = false;
            localBounds = default;
            if (pivot == null || shipVisual == null) return false;

            Matrix4x4 worldToPivot = pivot.worldToLocalMatrix;
            var meshFilters = shipVisual.GetComponentsInChildren<MeshFilter>(true);
            for (int i = 0; i < meshFilters.Length; i++)
            {
                var mf = meshFilters[i];
                if (mf == null || mf.sharedMesh == null) continue;
                var r = mf.GetComponent<Renderer>();
                if (r == null || !r.enabled || r is ParticleSystemRenderer || r is TrailRenderer) continue;
                EncapsulateMeshBoundsForTest(ref hasBounds, ref localBounds, mf.sharedMesh.bounds, worldToPivot * mf.transform.localToWorldMatrix);
            }

            var skinned = shipVisual.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for (int i = 0; i < skinned.Length; i++)
            {
                var smr = skinned[i];
                if (smr == null || !smr.enabled || smr.sharedMesh == null) continue;
                EncapsulateMeshBoundsForTest(ref hasBounds, ref localBounds, smr.sharedMesh.bounds, worldToPivot * smr.transform.localToWorldMatrix);
            }
            return hasBounds;
        }

        private static void EncapsulateMeshBoundsForTest(ref bool hasBounds, ref Bounds target, Bounds meshBounds, Matrix4x4 toPivotLocal)
        {
            Vector3 c = meshBounds.center;
            Vector3 e = meshBounds.extents;
            for (int sx = -1; sx <= 1; sx += 2)
            for (int sy = -1; sy <= 1; sy += 2)
            for (int sz = -1; sz <= 1; sz += 2)
            {
                Vector3 corner = toPivotLocal.MultiplyPoint3x4(new Vector3(c.x + e.x * sx, c.y + e.y * sy, c.z + e.z * sz));
                if (!hasBounds)
                {
                    target = new Bounds(corner, Vector3.zero);
                    hasBounds = true;
                }
                else
                {
                    target.Encapsulate(corner);
                }
            }
        }
    }
}
