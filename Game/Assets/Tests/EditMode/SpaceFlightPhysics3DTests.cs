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
            world.Ship.Position = new CosmicVec3(0f, 380f, 0f);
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

            // 3. Custo de Energia por ataque + Regeneração passiva da IA + Mitigação de Defesa/Escudo
            var combat = new MothershipCombatState();
            combat.SyncCaps(equippedStats, refillAll: true);
            float startEnergy = combat.CurrentAttackEnergy;
            Assert.IsTrue(combat.TryConsumeSkill(MothershipSkillId.MissileSalvo, equippedStats, out _));
            Assert.Less(combat.CurrentAttackEnergy, startEnergy, "Salva de Mísseis deve consumir Energia de Ataque.");

            // Sem energia suficiente, ataque falha com aviso
            combat.CurrentAttackEnergy = 2f;
            Assert.IsFalse(combat.TryConsumeSkill(MothershipSkillId.LaserTwin, equippedStats, out string noEnMsg),
                "Sem energia suficiente, o disparo deve ser bloqueado.");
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
                Assert.AreEqual(6, hud.ClickableSkillButtonCount, "HUD espacial deve expor 6 botões clicáveis de skills [1]..[6/TAB].");
                Assert.AreEqual(MothershipLoadoutSystem.PhasesPerSkill, hud.PhaseRibbonSegmentCount,
                    "Faixa ao vivo das fases da skill no HUD deve ter exatamente 8 segmentos.");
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
            // 1. Todas as 6 skills da Nave-Mãe possuem exatamente 8 fases em PT e EN + arte AAA 512x512 dedicada
            var skills = MothershipLoadoutSystem.GetAllSkills();
            Assert.AreEqual(6, skills.Count, "Nave-Mãe deve expor exatamente 6 skills táticas.");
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

            // 6. Disparo de todas as 6 skills no controlador 3D sem exceções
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
                Assert.AreEqual(6, hud.SkillSlotsWithArtCount, "Todos os 6 botões de skill devem carregar suas artes AAA 512x512.");

                ctrl.TriggerShipSkill(MothershipSkillId.LaserTwin);
                ctrl.TriggerShipSkill(MothershipSkillId.MissileSalvo);
                ctrl.TriggerShipSkill(MothershipSkillId.ForceFieldOvercharge);
                ctrl.TriggerShipSkill(MothershipSkillId.WarpSurge);
                ctrl.TriggerShipSkill(MothershipSkillId.RegenAiPulse);
                ctrl.StepAndSync(0.05f, readLiveInput: false);
                hud.RefreshNow();
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }
    }
}
