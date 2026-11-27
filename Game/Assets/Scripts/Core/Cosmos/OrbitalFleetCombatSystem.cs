using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Base;
using PlanetDiscover.Core.Items;

namespace PlanetDiscover.Core.Cosmos
{
    public enum CombatShipRole
    {
        InfantryFighter = 0,   // Infantaria (Estilo Caça): vence Tanque (Bombardeiro)
        TankBomber = 1,        // Tanque (Estilo Bombardeiro): vence Longo Alcance (Arqueiro)
        LongRangeArtillery = 2 // Longo Alcance (Estilo Arqueiro): vence Infantaria (Caça)
    }

    public enum OrbitalBattlePhase
    {
        None = 0,
        MarshalBriefing = 1, // Marechal configura as naves antes da batalha começar
        Simulating3D = 2,    // Batalha autônoma rolando em tempo real 3D (ou pode pular pro resultado)
        Finished = 3         // Resultado final (Vitória ou Derrota)
    }

    public enum OrbitalVfxKind
    {
        LaserBolt = 0,   // Infantaria / Caça
        HeavyBomb = 1,   // Tanque / Bombardeiro
        RailMissile = 2  // Longo Alcance / Artilharia
    }

    public enum HangarShipLaunchStage
    {
        IgnitingInsideFactory = 0,
        AscendingThroughHatch = 1,
        CruisingToPad = 2,
        VerticalSpaceXLanding = 3,
        DockedOnPad = 4
    }

    [Serializable]
    public class HangarShipInstance
    {
        public string ShipId;
        public string Name;
        public CombatShipRole Role;
        public int UpgradeTier = 1; // 1 = Base, 2 = Veterana (Visual Upgrade), 3 = Elite (Visual Upgrade Max)
        public bool AssignedToMarshalFleet = true;

        // Equipamentos da Nave (Slots próprios)
        public string EquippedWeaponId;
        public string EquippedArmorId;
        public string EquippedModuleId;

        public int BattlesWon;
        public bool IsDestroyed;

        public const float FullLaunchSequenceDuration = 5.2f;
        public const float LaunchCutoffCompleteTime = 5.8f;

        // Pátio de Pouso do Hangar (crescimento 0.1 -> 0.3 -> 0.7 -> 1.0, saída pela escotilha e pouso vertical SpaceX)
        public int PadSlotIndex = -1;
        public float PadGrowthTimer = LaunchCutoffCompleteTime; // 0..5.2s lançamento/pouso, 5.2..5.8s corte de turbina
        public bool IsVerticalSpaceXLanding = true;

        public int RequiredPadSquares =>
            Role == CombatShipRole.InfantryFighter ? 1 : 3; // Caça=1 quadrado, Pesada=3 quadrados, Longa=3 quadrados

        public HangarShipLaunchStage LaunchStage
        {
            get
            {
                if (PadGrowthTimer < 0.55f) return HangarShipLaunchStage.IgnitingInsideFactory;
                if (PadGrowthTimer < 2.15f) return HangarShipLaunchStage.AscendingThroughHatch;
                if (PadGrowthTimer < 3.45f) return HangarShipLaunchStage.CruisingToPad;
                if (PadGrowthTimer < FullLaunchSequenceDuration) return HangarShipLaunchStage.VerticalSpaceXLanding;
                return HangarShipLaunchStage.DockedOnPad;
            }
        }

        public float CurrentVisualScale
        {
            get
            {
                if (PadGrowthTimer <= 0f) return 0.1f;
                if (PadGrowthTimer < 1f) return 0.1f + (0.3f - 0.1f) * PadGrowthTimer;
                if (PadGrowthTimer < 2f) return 0.3f + (0.7f - 0.3f) * (PadGrowthTimer - 1f);
                if (PadGrowthTimer < 3f) return 0.7f + (1.0f - 0.7f) * (PadGrowthTimer - 2f);
                return 1.0f;
            }
        }

        public bool IsLaunchingFromHatch => PadGrowthTimer < FullLaunchSequenceDuration;

        /// <summary>
        /// 0 = escotilha fechada, 1 = escotilha totalmente aberta enquanto a nave sai voando do teto.
        /// </summary>
        public float HatchOpenAmount
        {
            get
            {
                if (PadGrowthTimer >= 3.15f) return 0f;
                if (PadGrowthTimer < 0.50f) return Smooth01(PadGrowthTimer / 0.50f);
                if (PadGrowthTimer <= 2.30f) return 1f;
                return Smooth01(1f - (PadGrowthTimer - 2.30f) / 0.85f);
            }
        }

        /// <summary>
        /// 0 = dentro/acima da escotilha do prédio, 1 = alinhada exatamente sobre o pad do pátio.
        /// </summary>
        public float PadTransitionProgress
        {
            get
            {
                if (PadGrowthTimer <= 2.00f) return 0f;
                if (PadGrowthTimer >= 3.45f) return 1f;
                return Smooth01((PadGrowthTimer - 2.00f) / 1.45f);
            }
        }

        public float LandingAltitudeY
        {
            get
            {
                if (PadGrowthTimer >= FullLaunchSequenceDuration) return 0f;
                if (PadGrowthTimer < 0.55f)
                {
                    // Dentro do poço de montagem sob a escotilha abrindo
                    float u = Smooth01(PadGrowthTimer / 0.55f);
                    return 0.25f + u * 0.55f;
                }
                if (PadGrowthTimer < 2.15f)
                {
                    // Sobe atravessando a escotilha aberta até altitude segura de voo
                    float up = Smooth01((PadGrowthTimer - 0.55f) / 1.60f);
                    return 0.80f + up * 3.90f; // 0.8 -> 4.7
                }
                if (PadGrowthTimer < 3.45f)
                {
                    // Arco suave de transferência sobre o pátio até alinhar acima do pad
                    float u = (PadGrowthTimer - 2.15f) / 1.30f;
                    float arc = (float)Math.Sin(u * Math.PI) * 0.65f;
                    return 4.70f - u * 0.45f + arc;
                }
                // Descida vertical SpaceX com desaceleração suave no toque
                float d = Math.Max(0f, Math.Min(1f, (PadGrowthTimer - 3.45f) / (FullLaunchSequenceDuration - 3.45f)));
                float eased = 1f - (1f - d) * (1f - d); // desaceleração suave ao tocar o solo
                return (1f - eased) * 4.25f;
            }
        }

        /// <summary>
        /// Potência normalizada da turbina (0 = desligada, 1 = potência nominal, 1.35 = pico retro-frenagem SpaceX).
        /// </summary>
        public float ThrusterThrottle
        {
            get
            {
                if (PadGrowthTimer >= LaunchCutoffCompleteTime) return 0f;
                if (PadGrowthTimer < 0.55f) return 0.45f + Smooth01(PadGrowthTimer / 0.55f) * 0.50f;
                if (PadGrowthTimer < 2.15f) return 1.18f;
                if (PadGrowthTimer < 3.45f) return 0.78f;
                if (PadGrowthTimer < FullLaunchSequenceDuration)
                {
                    float u = (PadGrowthTimer - 3.45f) / (FullLaunchSequenceDuration - 3.45f);
                    // Pico de retro-propulsão SpaceX perto da frenagem final
                    return 1.00f + (float)Math.Sin(u * Math.PI) * 0.35f;
                }
                // Cutoff suave pós-pouso
                float cool = (PadGrowthTimer - FullLaunchSequenceDuration) / (LaunchCutoffCompleteTime - FullLaunchSequenceDuration);
                return Math.Max(0f, 1f - Smooth01(cool));
            }
        }

        /// <summary>
        /// Intensidade do anel de poeira/fumaça no chão do pad (ground effect) durante o pouso vertical SpaceX.
        /// </summary>
        public float GroundWashIntensity
        {
            get
            {
                if (ThrusterThrottle <= 0.05f || PadTransitionProgress < 0.75f) return 0f;
                float alt = LandingAltitudeY;
                if (alt >= 3.2f) return 0f;
                float proximity = 1f - (alt / 3.2f);
                return Math.Max(0f, Math.Min(1f, proximity * ThrusterThrottle));
            }
        }

        private static float Smooth01(float x)
        {
            if (x <= 0f) return 0f;
            if (x >= 1f) return 1f;
            return x * x * (3f - 2f * x);
        }

        public string VisualModelId
        {
            get
            {
                bool upgraded = UpgradeTier >= 2;
                switch (Role)
                {
                    case CombatShipRole.InfantryFighter:
                        return upgraded ? "ship_interceptor_upg" : "ship_interceptor_t1";
                    case CombatShipRole.TankBomber:
                        return upgraded ? "ship_bomber_upg" : "ship_bomber_t1";
                    case CombatShipRole.LongRangeArtillery:
                    default:
                        return upgraded ? "ship_artillery_upg" : "ship_artillery_t1";
                }
            }
        }

        public int MaxHp
        {
            get
            {
                int baseHp = Role == CombatShipRole.TankBomber ? 260 :
                             Role == CombatShipRole.InfantryFighter ? 145 : 120;
                int tierBonus = (UpgradeTier - 1) * (Role == CombatShipRole.TankBomber ? 95 : 55);
                int armBonus = ItemCatalog.Get(EquippedArmorId)?.BonusMaxHp ?? 0;
                return baseHp + tierBonus + armBonus;
            }
        }

        public int AttackPower
        {
            get
            {
                int baseAtk = Role == CombatShipRole.TankBomber ? 30 :
                              Role == CombatShipRole.LongRangeArtillery ? 34 : 26;
                int tierBonus = (UpgradeTier - 1) * 12;
                int wpnBonus = ItemCatalog.Get(EquippedWeaponId)?.BonusAtk ?? 0;
                int modBonus = ItemCatalog.Get(EquippedModuleId)?.BonusAtk ?? 0;
                return baseAtk + tierBonus + wpnBonus + modBonus;
            }
        }

        public int DefensePower
        {
            get
            {
                int baseDef = Role == CombatShipRole.TankBomber ? 18 :
                              Role == CombatShipRole.InfantryFighter ? 10 : 7;
                int tierBonus = (UpgradeTier - 1) * 6;
                int armBonus = ItemCatalog.Get(EquippedArmorId)?.BonusDef ?? 0;
                return baseDef + tierBonus + armBonus;
            }
        }

        public int Speed
        {
            get
            {
                int baseSpd = Role == CombatShipRole.InfantryFighter ? 18 :
                              Role == CombatShipRole.LongRangeArtillery ? 12 : 9;
                int tierBonus = (UpgradeTier - 1) * 2;
                int wpnSpd = ItemCatalog.Get(EquippedWeaponId)?.BonusSpeed ?? 0;
                int modSpd = ItemCatalog.Get(EquippedModuleId)?.BonusSpeed ?? 0;
                return baseSpd + tierBonus + wpnSpd + modSpd;
            }
        }

        public float CritChance
        {
            get
            {
                float baseCrit = Role == CombatShipRole.LongRangeArtillery ? 0.18f :
                                 Role == CombatShipRole.InfantryFighter ? 0.14f : 0.10f;
                float wpnCrit = ItemCatalog.Get(EquippedWeaponId)?.BonusCritChance ?? 0f;
                float modCrit = ItemCatalog.Get(EquippedModuleId)?.BonusCritChance ?? 0f;
                return Math.Min(0.65f, baseCrit + wpnCrit + modCrit);
            }
        }

        public float HitAccuracy
        {
            get
            {
                float baseAcc = Role == CombatShipRole.LongRangeArtillery ? 0.94f : 0.88f;
                float wpnAcc = ItemCatalog.Get(EquippedWeaponId)?.BonusHitChance ?? 0f;
                float modAcc = ItemCatalog.Get(EquippedModuleId)?.BonusHitChance ?? 0f;
                return Math.Min(1.0f, baseAcc + wpnAcc + modAcc);
            }
        }
    }

    [Serializable]
    public class HangarShipOrder
    {
        public string OrderId;
        public CombatShipRole Role;
        public string ShipName;
        public float TotalSeconds;
        public float RemainingSeconds;
    }

    public class OrbitalCombatShipActor
    {
        public string ActorId;
        public string SourceShipId;
        public string Name;
        public bool IsPlayerFleet;
        public CombatShipRole Role;
        public int UpgradeTier;
        public string VisualModelId;
        public int MaxHp;
        public int CurrentHp;
        public int AttackPower;
        public int DefensePower;
        public int Speed;
        public float CritChance;
        public float HitAccuracy;
        public float AttackCooldown;

        // Coordenadas 3D para simulação visual da batalha orbital
        public float PosX;
        public float PosY;
        public float PosZ;
        public bool IsAlive => CurrentHp > 0;
    }

    public class OrbitalShotEvent
    {
        public string AttackerActorId;
        public string TargetActorId;
        public OrbitalVfxKind VfxKind;
        public int Damage;
        public bool Hit;
        public bool IsCritical;
        public bool HasTriangleAdvantage;
        public bool TargetDestroyed;
    }

    public class OrbitalBattleSimulation
    {
        public string TargetPlanetId;
        public string TargetPlanetName;
        public OrbitalBattlePhase Phase = OrbitalBattlePhase.None;
        public bool PlayerVictory;
        public int FuelSpent;
        public List<OrbitalCombatShipActor> Actors = new List<OrbitalCombatShipActor>();
        public List<OrbitalShotEvent> RecentShotEvents = new List<OrbitalShotEvent>();
        public List<string> BattleLogs = new List<string>();
        public float ElapsedSeconds;
        public int TotalEnemyShips;
        public int EnemiesDestroyed;
        public int PlayerShipsLost;

        private readonly Random _rng;

        public OrbitalBattleSimulation(Random rng = null)
        {
            _rng = rng ?? new Random(9012);
        }

        /// <summary>
        /// Regra do Triângulo Tático de Naves:
        /// Infantaria (Caça) > Tanque (Bombardeiro) > Longo Alcance (Arqueiro) > Infantaria (Caça).
        /// </summary>
        public static float GetRoleTriangleMultiplier(CombatShipRole attacker, CombatShipRole defender)
        {
            if (attacker == CombatShipRole.InfantryFighter && defender == CombatShipRole.TankBomber)
                return 1.65f;
            if (attacker == CombatShipRole.TankBomber && defender == CombatShipRole.LongRangeArtillery)
                return 1.65f;
            if (attacker == CombatShipRole.LongRangeArtillery && defender == CombatShipRole.InfantryFighter)
                return 1.65f;

            // Desvantagem oposta
            if (defender == CombatShipRole.InfantryFighter && attacker == CombatShipRole.TankBomber)
                return 0.65f;
            if (defender == CombatShipRole.TankBomber && attacker == CombatShipRole.LongRangeArtillery)
                return 0.65f;
            if (defender == CombatShipRole.LongRangeArtillery && attacker == CombatShipRole.InfantryFighter)
                return 0.65f;

            return 1.0f;
        }

        public static string GetRoleDisplayName(CombatShipRole role)
        {
            switch (role)
            {
                case CombatShipRole.InfantryFighter: return "Caça (Infantaria)";
                case CombatShipRole.TankBomber: return "Bombardeiro (Tanque)";
                case CombatShipRole.LongRangeArtillery: return "Artilharia (Longo Alcance)";
                default: return role.ToString();
            }
        }

        public void PrepareBriefing(PlanetNode targetPlanet, IList<HangarShipInstance> marshalShips, int fuelSpent)
        {
            TargetPlanetId = targetPlanet.PlanetId;
            TargetPlanetName = targetPlanet.Name;
            FuelSpent = fuelSpent;
            Phase = OrbitalBattlePhase.MarshalBriefing;
            PlayerVictory = false;
            ElapsedSeconds = 0f;
            Actors.Clear();
            RecentShotEvents.Clear();
            BattleLogs.Clear();

            // 1. Posiciona esquadrão configurado pelo Marechal à esquerda (-X)
            int pIdx = 0;
            foreach (var ship in marshalShips)
            {
                if (ship == null || ship.IsDestroyed || !ship.AssignedToMarshalFleet) continue;
                float laneZ = (pIdx - 1) * 3.2f;
                float xBase = ship.Role == CombatShipRole.InfantryFighter ? -5.5f :
                              ship.Role == CombatShipRole.TankBomber ? -7.5f : -10.5f;
                Actors.Add(new OrbitalCombatShipActor
                {
                    ActorId = $"p_{ship.ShipId}",
                    SourceShipId = ship.ShipId,
                    Name = ship.Name,
                    IsPlayerFleet = true,
                    Role = ship.Role,
                    UpgradeTier = ship.UpgradeTier,
                    VisualModelId = ship.VisualModelId,
                    MaxHp = ship.MaxHp,
                    CurrentHp = ship.MaxHp,
                    AttackPower = ship.AttackPower,
                    DefensePower = ship.DefensePower,
                    Speed = ship.Speed,
                    CritChance = ship.CritChance,
                    HitAccuracy = ship.HitAccuracy,
                    AttackCooldown = 0.6f + pIdx * 0.25f,
                    PosX = xBase,
                    PosY = (pIdx % 2 == 0 ? 0.6f : -0.5f),
                    PosZ = laneZ
                });
                pIdx++;
            }

            // 2. Gera frota defensora do planeta colonizado à direita (+X) conforme raridade/perigo
            int enemyCount = targetPlanet.Rarity == PlanetRarity.Legendary ? 5 :
                             targetPlanet.Rarity == PlanetRarity.Rare ? 3 : 2;
            int enemyTier = targetPlanet.Rarity == PlanetRarity.Legendary ? 3 :
                            targetPlanet.Rarity == PlanetRarity.Rare ? 2 : 1;

            TotalEnemyShips = enemyCount;
            CombatShipRole[] enemyRoles = { CombatShipRole.InfantryFighter, CombatShipRole.TankBomber, CombatShipRole.LongRangeArtillery };
            for (int i = 0; i < enemyCount; i++)
            {
                var role = enemyRoles[(i + targetPlanet.DangerLevel) % enemyRoles.Length];
                var template = new HangarShipInstance
                {
                    ShipId = $"enemy_tpl_{i}",
                    Name = $"{targetPlanet.ControllingFaction} {GetRoleDisplayName(role)} #{i + 1}",
                    Role = role,
                    UpgradeTier = enemyTier
                };
                float laneZ = (i - (enemyCount - 1) * 0.5f) * 3.0f;
                float xBase = role == CombatShipRole.InfantryFighter ? 5.5f :
                              role == CombatShipRole.TankBomber ? 7.5f : 10.5f;
                Actors.Add(new OrbitalCombatShipActor
                {
                    ActorId = $"e_{i + 1}",
                    SourceShipId = null,
                    Name = template.Name,
                    IsPlayerFleet = false,
                    Role = role,
                    UpgradeTier = enemyTier,
                    VisualModelId = template.VisualModelId,
                    MaxHp = template.MaxHp,
                    CurrentHp = template.MaxHp,
                    AttackPower = template.AttackPower,
                    DefensePower = template.DefensePower,
                    Speed = template.Speed,
                    CritChance = template.CritChance,
                    HitAccuracy = template.HitAccuracy,
                    AttackCooldown = 0.9f + i * 0.25f,
                    PosX = xBase,
                    PosY = (i % 2 == 0 ? -0.4f : 0.7f),
                    PosZ = laneZ
                });
            }

            BattleLogs.Add($"MARECHAL: Frota pronta na órbita de {targetPlanet.Name} ({pIdx} aliadas vs {enemyCount} inimigas). Configure e inicie ou pule para o resultado!");
        }

        public bool StartSimulation()
        {
            if (Phase != OrbitalBattlePhase.MarshalBriefing) return false;
            bool hasPlayer = Actors.Exists(a => a.IsPlayerFleet && a.IsAlive);
            if (!hasPlayer)
            {
                Phase = OrbitalBattlePhase.Finished;
                PlayerVictory = false;
                BattleLogs.Add("Nenhuma nave configurada pelo Marechal! Derrota orbital imediata.");
                return true;
            }
            Phase = OrbitalBattlePhase.Simulating3D;
            BattleLogs.Add("Combate Orbital Autônomo iniciado!");
            return true;
        }

        public void Tick(float deltaSeconds)
        {
            if (Phase != OrbitalBattlePhase.Simulating3D || deltaSeconds <= 0f) return;

            ElapsedSeconds += deltaSeconds;
            RecentShotEvents.Clear();

            foreach (var actor in Actors)
            {
                if (!actor.IsAlive) continue;

                var target = PickTargetFor(actor);
                if (target == null) continue;

                // Movimento orbital autônomo em 3D (caças avançam rápido, artilharia mantém distância)
                float preferredDist = actor.Role == CombatShipRole.InfantryFighter ? 3.5f :
                                      actor.Role == CombatShipRole.TankBomber ? 5.2f : 9.0f;
                float dx = target.PosX - actor.PosX;
                float dz = target.PosZ - actor.PosZ;
                float dist = (float)Math.Sqrt(dx * dx + dz * dz);
                if (dist > preferredDist && dist > 0.01f)
                {
                    float moveStep = (actor.Speed * 0.16f) * deltaSeconds;
                    actor.PosX += (dx / dist) * moveStep;
                    actor.PosZ += (dz / dist) * moveStep;
                }
                else
                {
                    // Órbita lateral leve durante dogfight
                    float strafe = actor.IsPlayerFleet ? 0.55f : -0.55f;
                    actor.PosY = (float)Math.Sin(ElapsedSeconds * 2.1f + actor.PosZ) * 0.65f;
                    actor.PosZ += strafe * (float)Math.Cos(ElapsedSeconds * 1.3f) * deltaSeconds;
                }

                actor.AttackCooldown -= deltaSeconds;
                if (actor.AttackCooldown <= 0f)
                {
                    float fireInterval = Math.Max(0.55f, 2.6f - actor.Speed * 0.08f);
                    actor.AttackCooldown = fireInterval;
                    ExecuteAutonomousShot(actor, target);
                }
            }

            CheckEndCondition();
        }

        /// <summary>
        /// Opção de pular a animação 3D e ir direto para o resultado completo da batalha autônoma.
        /// </summary>
        public void ResolveInstant()
        {
            if (Phase == OrbitalBattlePhase.MarshalBriefing)
                StartSimulation();

            int safety = 0;
            while (Phase == OrbitalBattlePhase.Simulating3D && safety < 2000)
            {
                Tick(0.25f);
                safety++;
            }
        }

        private OrbitalCombatShipActor PickTargetFor(OrbitalCombatShipActor attacker)
        {
            OrbitalCombatShipActor best = null;
            float bestScore = float.NegativeInfinity;

            foreach (var cand in Actors)
            {
                if (!cand.IsAlive || cand.IsPlayerFleet == attacker.IsPlayerFleet) continue;

                float tri = GetRoleTriangleMultiplier(attacker.Role, cand.Role);
                float dx = cand.PosX - attacker.PosX;
                float dz = cand.PosZ - attacker.PosZ;
                float dist = (float)Math.Sqrt(dx * dx + dz * dz);
                float score = tri * 50f - dist * 2f + (1f - (float)cand.CurrentHp / cand.MaxHp) * 20f;
                if (score > bestScore)
                {
                    bestScore = score;
                    best = cand;
                }
            }
            return best;
        }

        private void ExecuteAutonomousShot(OrbitalCombatShipActor attacker, OrbitalCombatShipActor target)
        {
            var vfx = attacker.Role == CombatShipRole.InfantryFighter ? OrbitalVfxKind.LaserBolt :
                      attacker.Role == CombatShipRole.TankBomber ? OrbitalVfxKind.HeavyBomb : OrbitalVfxKind.RailMissile;

            bool hit = _rng.NextDouble() <= attacker.HitAccuracy;
            if (!hit)
            {
                RecentShotEvents.Add(new OrbitalShotEvent
                {
                    AttackerActorId = attacker.ActorId,
                    TargetActorId = target.ActorId,
                    VfxKind = vfx,
                    Hit = false
                });
                return;
            }

            float triMult = GetRoleTriangleMultiplier(attacker.Role, target.Role);
            bool isCrit = _rng.NextDouble() <= attacker.CritChance;
            float critMult = isCrit ? 1.50f : 1.0f;

            float raw = Math.Max(8f, attacker.AttackPower * 1.35f - target.DefensePower * 0.55f);
            int finalDmg = Math.Max(5, (int)Math.Round(raw * triMult * critMult));
            target.CurrentHp = Math.Max(0, target.CurrentHp - finalDmg);

            bool destroyed = !target.IsAlive;
            if (destroyed)
            {
                if (target.IsPlayerFleet) PlayerShipsLost++;
                else EnemiesDestroyed++;
                BattleLogs.Add($"[ÓRBITA] {attacker.Name} destruiu {target.Name}!");
            }

            RecentShotEvents.Add(new OrbitalShotEvent
            {
                AttackerActorId = attacker.ActorId,
                TargetActorId = target.ActorId,
                VfxKind = vfx,
                Damage = finalDmg,
                Hit = true,
                IsCritical = isCrit,
                HasTriangleAdvantage = triMult > 1.1f,
                TargetDestroyed = destroyed
            });
        }

        private void CheckEndCondition()
        {
            bool anyPlayerAlive = Actors.Exists(a => a.IsPlayerFleet && a.IsAlive);
            bool anyEnemyAlive = Actors.Exists(a => !a.IsPlayerFleet && a.IsAlive);

            if (!anyEnemyAlive)
            {
                Phase = OrbitalBattlePhase.Finished;
                PlayerVictory = true;
                BattleLogs.Add($"VITÓRIA ORBITAL em {TargetPlanetName}! A órbita foi limpa ({EnemiesDestroyed}/{TotalEnemyShips} inimigas abatidas). Pouso liberado!");
            }
            else if (!anyPlayerAlive)
            {
                Phase = OrbitalBattlePhase.Finished;
                PlayerVictory = false;
                BattleLogs.Add($"DERROTA ORBITAL em {TargetPlanetName}! Frota recuou sem conseguir descer em terra.");
            }
        }
    }

    /// <summary>
    /// Hangar Espacial: local único onde o jogador cria as 3 naves de combate
    /// (Caça Infantaria, Bombardeiro Tanque, Artilharia Longo Alcance), faz Upgrades (Tier 1 -> 2 -> 3)
    /// e equipa Equipamentos de Nave antes de enviar como Marechal.
    /// </summary>
    [Serializable]
    public class HangarFleetManager
    {
        public int HangarLevel = 1;
        public List<HangarShipInstance> CombatShips = new List<HangarShipInstance>();
        public List<HangarShipOrder> ProductionQueue = new List<HangarShipOrder>();

        public HangarFleetManager()
        {
            // Esquadrão inicial do Marechal: 1 Caça (1 quad.), 1 Bombardeiro (3 quad.), 1 Artilharia (3 quad.) = 7 quadrados
            CombatShips.Add(new HangarShipInstance
            {
                ShipId = "cship_starter_1",
                Name = "Caça Falcão I",
                Role = CombatShipRole.InfantryFighter,
                UpgradeTier = 1,
                AssignedToMarshalFleet = true,
                PadSlotIndex = 0,
                PadGrowthTimer = HangarShipInstance.LaunchCutoffCompleteTime
            });
            CombatShips.Add(new HangarShipInstance
            {
                ShipId = "cship_starter_2",
                Name = "Bombardeiro Bastião I",
                Role = CombatShipRole.TankBomber,
                UpgradeTier = 1,
                AssignedToMarshalFleet = true,
                PadSlotIndex = 1,
                PadGrowthTimer = HangarShipInstance.LaunchCutoffCompleteTime
            });
            CombatShips.Add(new HangarShipInstance
            {
                ShipId = "cship_starter_3",
                Name = "Artilharia Sagitário I",
                Role = CombatShipRole.LongRangeArtillery,
                UpgradeTier = 1,
                AssignedToMarshalFleet = true,
                PadSlotIndex = 2,
                PadGrowthTimer = HangarShipInstance.LaunchCutoffCompleteTime
            });
        }

        public int AssignFreePadSlotIndex()
        {
            var used = new HashSet<int>();
            foreach (var s in CombatShips)
            {
                if (!s.IsDestroyed && s.PadSlotIndex >= 0)
                    used.Add(s.PadSlotIndex);
            }
            for (int i = 0; i < MaxShipCapacity; i++)
            {
                if (!used.Contains(i)) return i;
            }
            return CombatShips.Count % MaxShipCapacity;
        }

        public const int MaxShipCapacity = 10;
        public int MaxPadSquares => HangarLevel == 1 ? 10 : HangarLevel == 2 ? 20 : 30;

        public int ActiveShipCount
        {
            get
            {
                int c = 0;
                foreach (var s in CombatShips) if (!s.IsDestroyed) c++;
                return c;
            }
        }

        public int UsedPadSquares
        {
            get
            {
                int sum = 0;
                foreach (var s in CombatShips)
                {
                    if (!s.IsDestroyed) sum += s.RequiredPadSquares;
                }
                foreach (var q in ProductionQueue)
                {
                    sum += q.Role == CombatShipRole.InfantryFighter ? 1 : 3;
                }
                return sum;
            }
        }

        public bool UpgradeHangarFloor(string currentPlanetId, ResourceMineSystem resources, InventorySystem inv, out string reason)
        {
            if (!BarracksAndFleetSystem.CanConstructBuildingsOnPlanet(currentPlanetId))
            {
                reason = "O Hangar só pode ser evoluído na Base Principal (Terra Nova)!";
                return false;
            }
            if (HangarLevel >= 3)
            {
                reason = "O Hangar já atingiu o 3º Andar (Nível Máximo)!";
                return false;
            }
            int gold = 450 * HangarLevel;
            int met = 18 * HangarLevel;
            int org = 8 * HangarLevel;
            int min = 14 * HangarLevel;
            if (inv.Gold < gold || resources.Metals < met || resources.OrganicMatter < org || resources.Minerals < min)
            {
                reason = $"Para subir ao {HangarLevel + 1}º Andar do Hangar requer: {gold:N0} Soberanos, {met} Metais, {org} Mat. Orgânica, {min} Minerais.";
                return false;
            }
            inv.Gold -= gold;
            resources.ConsumeResource(PlanetResourceType.Metals, met, inv);
            resources.ConsumeResource(PlanetResourceType.OrganicMatter, org, inv);
            resources.ConsumeResource(PlanetResourceType.Minerals, min, inv);
            HangarLevel++;
            reason = $"HANGAR EVOLUÍDO PARA O {HangarLevel}º ANDAR! Novo layout radical e capacidade ampliada para {MaxPadSquares} quadrados no pátio!";
            return true;
        }

        public static (int metals, int organic, int minerals, int gold, float buildSeconds, string label) GetCombatShipBuildCost(CombatShipRole role)
        {
            switch (role)
            {
                case CombatShipRole.InfantryFighter:
                    return (16, 4, 8, 280, 75f, "Caça (Infantaria) — Vence Tanque");
                case CombatShipRole.TankBomber:
                    return (26, 4, 12, 400, 100f, "Bombardeiro (Tanque) — Vence Longo Alcance");
                case CombatShipRole.LongRangeArtillery:
                default:
                    return (18, 6, 16, 360, 90f, "Artilharia (Longo Alcance) — Vence Infantaria");
            }
        }

        public static (int metals, int organic, int minerals, int gold) GetShipUpgradeCost(int currentTier)
        {
            int mult = currentTier;
            return (14 * mult, 4 * mult, 10 * mult, 320 * mult);
        }

        public bool QueueBuildCombatShip(
            CombatShipRole role,
            string currentPlanetId,
            ResourceMineSystem resources,
            InventorySystem inv,
            out string reason)
        {
            if (!BarracksAndFleetSystem.CanConstructBuildingsOnPlanet(currentPlanetId))
            {
                reason = "O Hangar de Construção e Upgrade de Naves funciona apenas na Base Principal (Terra Nova)!";
                return false;
            }

            if (ActiveShipCount + ProductionQueue.Count >= MaxShipCapacity)
            {
                reason = $"Hangar lotado! Capacidade máxima de {MaxShipCapacity} naves atingida ({ActiveShipCount}/{MaxShipCapacity}).";
                return false;
            }

            int neededSquares = role == CombatShipRole.InfantryFighter ? 1 : 3;
            if (UsedPadSquares + neededSquares > MaxPadSquares)
            {
                reason = $"Pátio do Hangar ({HangarLevel}º Andar) lotado! Requer {neededSquares} quadrado(s) livre(s) ({UsedPadSquares}/{MaxPadSquares} em uso). Suba de andar!";
                return false;
            }

            var (metals, organic, minerals, gold, seconds, label) = GetCombatShipBuildCost(role);
            if (inv.Gold < gold)
            {
                reason = $"Soberanos insuficientes ({gold:N0} Soberanos necessários para {label}).";
                return false;
            }
            if (resources.Metals < metals || resources.OrganicMatter < organic || resources.Minerals < minerals)
            {
                reason = $"Recursos insuficientes no Hangar: {metals} Metais, {organic} Mat. Orgânica, {minerals} Minerais.";
                return false;
            }

            inv.Gold -= gold;
            resources.ConsumeResource(PlanetResourceType.Metals, metals, inv);
            resources.ConsumeResource(PlanetResourceType.OrganicMatter, organic, inv);
            resources.ConsumeResource(PlanetResourceType.Minerals, minerals, inv);

            float speedFactor = Math.Max(0.5f, 1.0f - (HangarLevel - 1) * 0.10f);
            int idx = CombatShips.Count + ProductionQueue.Count + 1;
            string prefix = role == CombatShipRole.InfantryFighter ? "Caça" :
                            role == CombatShipRole.TankBomber ? "Bombardeiro" : "Artilharia";
            var order = new HangarShipOrder
            {
                OrderId = $"hord_{Guid.NewGuid().ToString("N").Substring(0, 6)}",
                Role = role,
                ShipName = $"{prefix} #{idx}",
                TotalSeconds = seconds * speedFactor,
                RemainingSeconds = seconds * speedFactor
            };
            ProductionQueue.Add(order);
            reason = $"Hangar: {order.ShipName} em construção ({order.RemainingSeconds:0}s em tempo real)!";
            return true;
        }

        public List<HangarShipInstance> TickProduction(float deltaSeconds, out List<string> logs)
        {
            logs = new List<string>();
            var finished = new List<HangarShipInstance>();
            if (deltaSeconds <= 0f) return finished;

            // Avança animação de saída pela escotilha, crescimento (0.1 -> 0.3 -> 0.7 -> 1.0), pouso vertical SpaceX e corte da turbina
            foreach (var ship in CombatShips)
            {
                if (!ship.IsDestroyed && ship.PadGrowthTimer < HangarShipInstance.LaunchCutoffCompleteTime)
                {
                    ship.PadGrowthTimer = Math.Min(HangarShipInstance.LaunchCutoffCompleteTime, ship.PadGrowthTimer + deltaSeconds);
                }
            }

            if (ProductionQueue.Count == 0) return finished;

            var ord = ProductionQueue[0];
            ord.RemainingSeconds -= deltaSeconds;
            if (ord.RemainingSeconds <= 0f)
            {
                ProductionQueue.RemoveAt(0);
                int slotIdx = AssignFreePadSlotIndex();
                var ship = new HangarShipInstance
                {
                    ShipId = $"cship_{Guid.NewGuid().ToString("N").Substring(0, 6)}",
                    Name = ord.ShipName,
                    Role = ord.Role,
                    UpgradeTier = 1,
                    AssignedToMarshalFleet = true,
                    PadSlotIndex = slotIdx,
                    PadGrowthTimer = 0f, // Nasce dentro da fábrica (0.1x), sai voando pela escotilha do telhado, cresce até 1.0x e pousa SpaceX!
                    IsVerticalSpaceXLanding = true
                };
                CombatShips.Add(ship);
                finished.Add(ship);
                logs.Add($"HANGAR: {ship.Name} ({OrbitalBattleSimulation.GetRoleDisplayName(ship.Role)}) abriu a escotilha do teto, decolou com turbinas ligadas (0.1x -> 1.0x) e pousou no Pad #{slotIdx + 1}!");
            }
            return finished;
        }

        public bool UpgradeShip(
            string shipId,
            string currentPlanetId,
            ResourceMineSystem resources,
            InventorySystem inv,
            out string reason)
        {
            if (!BarracksAndFleetSystem.CanConstructBuildingsOnPlanet(currentPlanetId))
            {
                reason = "Upgrades de Nave só podem ser feitos no Hangar da Base Principal (Terra Nova)!";
                return false;
            }

            var ship = CombatShips.Find(s => s.ShipId == shipId && !s.IsDestroyed);
            if (ship == null)
            {
                reason = "Nave não encontrada no Hangar.";
                return false;
            }
            if (ship.UpgradeTier >= 3)
            {
                reason = $"{ship.Name} já está no Tier máximo (Tier 3)!";
                return false;
            }

            var (metals, organic, minerals, gold) = GetShipUpgradeCost(ship.UpgradeTier);
            if (inv.Gold < gold)
            {
                reason = $"Soberanos insuficientes ({gold:N0} Soberanos necessários para upgrade).";
                return false;
            }
            if (resources.Metals < metals || resources.OrganicMatter < organic || resources.Minerals < minerals)
            {
                reason = $"Faltam recursos para upgrade no Hangar: {metals} Metais, {organic} Mat. Orgânica, {minerals} Minerais.";
                return false;
            }

            inv.Gold -= gold;
            resources.ConsumeResource(PlanetResourceType.Metals, metals, inv);
            resources.ConsumeResource(PlanetResourceType.OrganicMatter, organic, inv);
            resources.ConsumeResource(PlanetResourceType.Minerals, minerals, inv);

            ship.UpgradeTier++;
            HangarLevel = Math.Max(HangarLevel, ship.UpgradeTier);
            reason = $"HANGAR UPGRADE: {ship.Name} evoluiu para Tier {ship.UpgradeTier} (Novo modelo 3D: {ship.VisualModelId} | HP {ship.MaxHp} | ATK {ship.AttackPower})!";
            return true;
        }

        public bool EquipShipPart(string shipId, string itemId, InventorySystem inv, out string reason)
        {
            var ship = CombatShips.Find(s => s.ShipId == shipId && !s.IsDestroyed);
            if (ship == null)
            {
                reason = "Nave não encontrada no Hangar.";
                return false;
            }

            var def = ItemCatalog.Get(itemId);
            if (def == null || (def.EquipSlot != EquipmentSlot.ShipWeapon &&
                                def.EquipSlot != EquipmentSlot.ShipArmor &&
                                def.EquipSlot != EquipmentSlot.ShipModule))
            {
                reason = "Este item não é um equipamento de nave.";
                return false;
            }

            if (!inv.RemoveItem(itemId, 1))
            {
                reason = $"Você não possui {def.Name} no inventário.";
                return false;
            }

            string prev = null;
            if (def.EquipSlot == EquipmentSlot.ShipWeapon)
            {
                prev = ship.EquippedWeaponId;
                ship.EquippedWeaponId = itemId;
            }
            else if (def.EquipSlot == EquipmentSlot.ShipArmor)
            {
                prev = ship.EquippedArmorId;
                ship.EquippedArmorId = itemId;
            }
            else
            {
                prev = ship.EquippedModuleId;
                ship.EquippedModuleId = itemId;
            }

            if (!string.IsNullOrEmpty(prev))
                inv.AddItem(prev, 1);

            reason = $"{def.Name} equipado em {ship.Name}!";
            return true;
        }

        public bool ToggleMarshalAssignment(string shipId, out string reason)
        {
            var ship = CombatShips.Find(s => s.ShipId == shipId && !s.IsDestroyed);
            if (ship == null)
            {
                reason = "Nave não encontrada.";
                return false;
            }
            ship.AssignedToMarshalFleet = !ship.AssignedToMarshalFleet;
            reason = ship.AssignedToMarshalFleet
                ? $"{ship.Name} adicionada à Frota de Combate do Marechal."
                : $"{ship.Name} recolhida ao Hangar (Reserva).";
            return true;
        }
    }
}
