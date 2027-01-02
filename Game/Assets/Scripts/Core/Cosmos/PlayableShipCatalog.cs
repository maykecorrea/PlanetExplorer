using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Base;
using PlanetDiscover.Core.Items;

namespace PlanetDiscover.Core.Cosmos
{
    public enum PlayableShipClass
    {
        LightFighter = 0,
        CosmicFlagship = 1,
        Interceptor = 2,
        HeavyBomber = 3,
        RailArtillery = 4,
        SupportFrigate = 5,
        MissileCruiser = 6,
        Battlecruiser = 7,
        SiegeDreadnought = 8,
        PlanetaryCapital = 9
    }

    public enum ShipFaction
    {
        AnuAlliance = 0,
        ArchonArmada = 1
    }

    public enum ShipModelOrientationMode
    {
        /// <summary>FBX já em espaço Unity Y-up/+Z-frente após zerar rotação local (ex.: hangar_starfighter_light, ship_cosmic_base).</summary>
        NormalizeIdentity = 0,
        /// <summary>FBX Blender Z-up com nariz em -Y local: rotacionar (-90, 0, 0) alinha nariz em +Z e dorso em +Y.</summary>
        RotateNeg90X = 1
    }

    public sealed class PlayableShipDefinition
    {
        public string ShipId;
        public string Callsign;
        public string NamePt;
        public string NameEn;
        public string RoleTagPt;
        public string RoleTagEn;
        public string BriefingPt;
        public string BriefingEn;
        public PlayableShipClass ShipClass;
        public ShipFaction Faction = ShipFaction.AnuAlliance;
        public EquipmentRarityTier Rarity;
        public int Tier; // 1..5
        public bool UnlockedByDefault;

        // Modelo 3D + texturas/materiais reais em Resources/
        public string ModelResourcePath;
        public string PbrTexturePrefix; // ex.: "Textures/Hangar/hangar_prop_starfighter" ou "Textures/Ships/Armada/..." (vazio = multi-material URP)
        public string PortraitResourcePath = ""; // ex.: "Textures/UI/Ships/ship_anu_solar_interceptor"
        public ShipModelOrientationMode OrientationMode;
        public float StageTargetRadius = 1.95f;
        public float FlightVisualRadius = 3.25f;
        public float HangarPadScaleMeters = 4.65f;

        // Trava opcional do Modo História Cósmico (vazio = liberada diretamente por recursos)
        public string RequiredCosmicStoryActId = "";
        public string RequiredCosmicStoryActLabelPt = "";
        public string RequiredCosmicStoryActLabelEn = "";

        // Paleta de assinatura (Luz Rim Ace Combat + Acento HUD + Propulsores)
        public float AccentR;
        public float AccentG;
        public float AccentB;

        // Custos de construção/desbloqueio direto no Hangar (0 se UnlockedByDefault)
        public int UnlockSovereigns;
        public int UnlockMetals;
        public int UnlockMinerals;
        /// <summary>Mantido em 0 por compatibilidade de API/testes; Matéria Orgânica é exclusiva de tropas vivas.</summary>
        public int UnlockOrganic;
        public CombatShipRole? LinkedFleetRole;
        public int LinkedFleetMinTier;

        // Modificadores reais de desempenho aplicados no Espaço 3D + MothershipLoadoutSystem
        public float AttackMult = 1.0f;
        public float DefenseMult = 1.0f;
        public float HullHpMult = 1.0f;
        public float ShieldMult = 1.0f;
        public float EnergyMult = 1.0f;
        public float SpeedMult = 1.0f;
        public float AgilityMult = 1.0f;
        public float WarpMult = 1.0f;
        public float RegenMult = 1.0f;
        public float BonusCritChance;

        // Barras de telemetria estilo Ace Combat (0..100)
        public int RatingSpeed;
        public int RatingMobility;
        public int RatingFirepower;
        public int RatingArmor;
        public int RatingShield;
        public int RatingWarp;
    }

    public enum ShipPrimaryLaserPattern
    {
        TwinIonSaber = 0,
        RapidPulseStreaks = 1,
        SolarFlareStream = 2,
        HarmonicHelix = 3,
        RailgunNeedleShock = 4,
        ThermalBurstTurbulent = 5,
        VoltaicChainStorm = 6
    }

    public sealed class PlayableShipLaserStyle
    {
        public string ShipId;
        public string StyleCode;
        public ShipPrimaryLaserPattern Pattern;

        public float CoreR;
        public float CoreG;
        public float CoreB;
        public float CoreIntensity;

        public float PrimaryR;
        public float PrimaryG;
        public float PrimaryB;
        public float PrimaryIntensity;

        public float SecondaryR;
        public float SecondaryG;
        public float SecondaryB;
        public float SecondaryIntensity;

        public float ArcR;
        public float ArcG;
        public float ArcB;

        public float CritR;
        public float CritG;
        public float CritB;

        public float MuzzleFlareScale;
        public float CoreWidth;
        public float SheathWidth;
        public float ArcWidth;
        public float ArcRadius;
        public float BridgeArcWidth;

        public float BeamSharpness;
        public float Turbulence;
        public float NoiseScrollSpeed;
        public float InternalArcStrength;
        public float SegmentFreq;
        public float HelixFreq;
        public float PulseSpeed;
        public float MachRingFrequency;
        public float MaxRangeMeters;

        public float MuzzleXNorm;
        public float MuzzleYNorm;
        public float MuzzleZNorm;
    }

    public struct PlayableShipActionResult
    {
        public bool Ok;
        public string ShipId;
        public string Message;
    }

    /// <summary>
    /// Catálogo oficial de Naves Pilotáveis 3D do Hangar (Seleção Full-Screen estilo Ace Combat AAA).
    /// 100% puro (Core), sem dependência de UnityEngine:
    /// - Define 13 chassi/naves AAA reais (2 clássicas + 6 Aliança ANU + 5 Armada Arconte) mapeadas para FBXs 3D em <c>Resources/Models/</c> e portraits 3D em <c>Resources/Textures/UI/Ships/</c>.
    /// - Controla desbloqueio (iniciais prontas para voo + desbloqueáveis por recursos/frota/Modo História Cósmico),
    ///   seleção persistida em <see cref="HangarFleetManager.SelectedPilotShipId"/> e modificadores reais
    ///   de combate/agilidade no Espaço 3D.
    /// </summary>
    public static class PlayableShipCatalog
    {
        public const string SovereignShipId = "ship_sovereign_cosmic";
        public const string FalconShipId = "ship_falcon_light";
        public const string DefaultShipId = SovereignShipId;

        private static readonly List<PlayableShipDefinition> Catalog = BuildCatalog();
        private static readonly Dictionary<string, PlayableShipDefinition> ById = BuildIndex(Catalog);
        private static readonly List<PlayableShipLaserStyle> LaserStyles = BuildLaserStyles();
        private static readonly Dictionary<string, PlayableShipLaserStyle> LaserStylesById = BuildLaserStyleIndex(LaserStyles);

        public static IReadOnlyList<PlayableShipDefinition> GetAll() => Catalog;

        public static IReadOnlyList<PlayableShipLaserStyle> GetAllLaserStyles() => LaserStyles;

        public static PlayableShipLaserStyle ResolveLaserStyle(string shipId)
        {
            if (string.IsNullOrWhiteSpace(shipId))
                return LaserStylesById[DefaultShipId];
            return LaserStylesById.TryGetValue(shipId.Trim(), out var style) ? style : LaserStylesById[DefaultShipId];
        }

        public static PlayableShipDefinition Get(string shipId)
        {
            if (string.IsNullOrWhiteSpace(shipId))
                return ById[DefaultShipId];
            return ById.TryGetValue(shipId.Trim(), out var def) ? def : ById[DefaultShipId];
        }

        public static PlayableShipDefinition TryGetExact(string shipId)
        {
            if (string.IsNullOrWhiteSpace(shipId)) return null;
            return ById.TryGetValue(shipId.Trim(), out var def) ? def : null;
        }

        public static void EnsureInitialized(HangarFleetManager hangar)
        {
            if (hangar == null) return;
            if (hangar.UnlockedPilotShipIds == null)
                hangar.UnlockedPilotShipIds = new List<string>();

            for (int i = 0; i < Catalog.Count; i++)
            {
                var def = Catalog[i];
                if (def.UnlockedByDefault && !ContainsIgnoreCase(hangar.UnlockedPilotShipIds, def.ShipId))
                    hangar.UnlockedPilotShipIds.Add(def.ShipId);
            }

            // Se o jogador já construiu naves equivalentes na frota orbital do Hangar, desbloqueia o chassi automaticamente!
            if (hangar.CombatShips != null)
            {
                for (int i = 0; i < hangar.CombatShips.Count; i++)
                {
                    var s = hangar.CombatShips[i];
                    if (s == null || s.IsDestroyed) continue;
                    for (int k = 0; k < Catalog.Count; k++)
                    {
                        var def = Catalog[k];
                        if (def.LinkedFleetRole.HasValue && def.LinkedFleetRole.Value == s.Role && s.UpgradeTier >= def.LinkedFleetMinTier)
                        {
                            if (!ContainsIgnoreCase(hangar.UnlockedPilotShipIds, def.ShipId))
                                hangar.UnlockedPilotShipIds.Add(def.ShipId);
                        }
                    }
                }
            }

            // Migração automática de saves legados que caíram no XF-01 Falcon como padrão antigo: devolve a Nave-Mãe ANU principal!
            if (!hangar.HasExplicitPilotShipSelection
                && string.Equals(hangar.SelectedPilotShipId, FalconShipId, StringComparison.OrdinalIgnoreCase))
            {
                hangar.SelectedPilotShipId = SovereignShipId;
            }

            if (string.IsNullOrWhiteSpace(hangar.SelectedPilotShipId) || TryGetExact(hangar.SelectedPilotShipId) == null)
                hangar.SelectedPilotShipId = DefaultShipId;

            var selectedDef = TryGetExact(hangar.SelectedPilotShipId);
            if (selectedDef == null || (!selectedDef.UnlockedByDefault && !ContainsIgnoreCase(hangar.UnlockedPilotShipIds, selectedDef.ShipId)))
                hangar.SelectedPilotShipId = DefaultShipId;
        }

        public static PlayableShipDefinition GetActiveShip(HangarFleetManager hangar)
        {
            EnsureInitialized(hangar);
            return Get(hangar != null ? hangar.SelectedPilotShipId : DefaultShipId);
        }

        public static bool IsUnlocked(HangarFleetManager hangar, string shipId)
        {
            var def = TryGetExact(shipId);
            if (def == null) return false;
            if (def.UnlockedByDefault) return true;
            if (hangar == null) return false;
            EnsureInitialized(hangar);
            return ContainsIgnoreCase(hangar.UnlockedPilotShipIds, def.ShipId);
        }

        public static int GetUnlockedCount(HangarFleetManager hangar)
        {
            EnsureInitialized(hangar);
            int count = 0;
            for (int i = 0; i < Catalog.Count; i++)
                if (IsUnlocked(hangar, Catalog[i].ShipId)) count++;
            return count;
        }

        public static bool CanAffordUnlock(PlayableShipDefinition def, ResourceMineSystem resources, InventorySystem inv)
        {
            if (def == null || def.UnlockedByDefault) return true;
            if (resources == null || inv == null) return false;
            return inv.Gold >= def.UnlockSovereigns
                && ShipForgeBlueprintSystem.ReadMaterialCount(PlanetResourceType.Metals, resources, inv) >= def.UnlockMetals
                && ShipForgeBlueprintSystem.ReadMaterialCount(PlanetResourceType.Minerals, resources, inv) >= def.UnlockMinerals;
        }

        public static PlayableShipActionResult TrySelectShip(HangarFleetManager hangar, string shipId)
        {
            var def = TryGetExact(shipId);
            if (def == null || hangar == null)
            {
                return new PlayableShipActionResult
                {
                    Ok = false,
                    ShipId = shipId ?? "",
                    Message = LocalizationCatalog.T("Aeronave não encontrada no registro do Hangar.", "Aircraft not found in Hangar registry.")
                };
            }

            EnsureInitialized(hangar);
            if (!IsUnlocked(hangar, def.ShipId))
            {
                return new PlayableShipActionResult
                {
                    Ok = false,
                    ShipId = def.ShipId,
                    Message = LocalizationCatalog.T(
                        $"{def.Callsign} ({def.NamePt}) ainda está bloqueada. Construa-a no Hangar primeiro.",
                        $"{def.Callsign} ({def.NameEn}) is still locked. Build it in the Hangar first.")
                };
            }

            hangar.SelectedPilotShipId = def.ShipId;
            hangar.HasExplicitPilotShipSelection = true;
            return new PlayableShipActionResult
            {
                Ok = true,
                ShipId = def.ShipId,
                Message = LocalizationCatalog.T(
                    $"NAVE ATIVA SELECIONADA: {def.Callsign} · {def.NamePt} pronta na pista de lançamento!",
                    $"ACTIVE AIRCRAFT SELECTED: {def.Callsign} · {def.NameEn} ready on launch pad!")
            };
        }

        public static PlayableShipActionResult TryUnlockShip(
            HangarFleetManager hangar,
            ResourceMineSystem resources,
            InventorySystem inv,
            string shipId,
            bool autoSelect = true,
            CosmicStoryCampaignProgressState storyProgress = null)
        {
            var def = TryGetExact(shipId);
            if (def == null || hangar == null || resources == null || inv == null)
            {
                return new PlayableShipActionResult
                {
                    Ok = false,
                    ShipId = shipId ?? "",
                    Message = LocalizationCatalog.T("Dados inválidos para construção de nave.", "Invalid data for ship construction.")
                };
            }

            EnsureInitialized(hangar);
            if (IsUnlocked(hangar, def.ShipId))
            {
                if (autoSelect)
                {
                    hangar.SelectedPilotShipId = def.ShipId;
                    hangar.HasExplicitPilotShipSelection = true;
                }
                return new PlayableShipActionResult
                {
                    Ok = true,
                    ShipId = def.ShipId,
                    Message = LocalizationCatalog.T(
                        $"{def.Callsign} já estava no Hangar e foi equipada!",
                        $"{def.Callsign} was already unlocked and is now equipped!")
                };
            }

            if (!string.IsNullOrEmpty(def.RequiredCosmicStoryActId)
                && (storyProgress == null || !storyProgress.IsActCompleted(def.RequiredCosmicStoryActId)))
            {
                return new PlayableShipActionResult
                {
                    Ok = false,
                    ShipId = def.ShipId,
                    Message = LocalizationCatalog.T(
                        $"Chassi trancado! Complete {def.RequiredCosmicStoryActLabelPt} no Modo História Cósmico para liberar {def.NamePt}.",
                        $"Chassis locked! Complete {def.RequiredCosmicStoryActLabelEn} in Cosmic Story Mode to unlock {def.NameEn}.")
                };
            }

            if (!CanAffordUnlock(def, resources, inv))
            {
                return new PlayableShipActionResult
                {
                    Ok = false,
                    ShipId = def.ShipId,
                    Message = LocalizationCatalog.T(
                        $"Recursos insuficientes para {def.Callsign}: requer {def.UnlockSovereigns:N0} SOB, {def.UnlockMetals} Metais e {def.UnlockMinerals} Minerais.",
                        $"Insufficient resources for {def.Callsign}: requires {def.UnlockSovereigns:N0} SOB, {def.UnlockMetals} Metals and {def.UnlockMinerals} Minerals.")
                };
            }

            inv.Gold -= def.UnlockSovereigns;
            if (def.UnlockMetals > 0) ShipForgeBlueprintSystem.ConsumeMaterial(PlanetResourceType.Metals, def.UnlockMetals, resources, inv);
            if (def.UnlockMinerals > 0) ShipForgeBlueprintSystem.ConsumeMaterial(PlanetResourceType.Minerals, def.UnlockMinerals, resources, inv);

            hangar.UnlockedPilotShipIds.Add(def.ShipId);
            if (autoSelect)
            {
                hangar.SelectedPilotShipId = def.ShipId;
                hangar.HasExplicitPilotShipSelection = true;
            }

            return new PlayableShipActionResult
            {
                Ok = true,
                ShipId = def.ShipId,
                Message = LocalizationCatalog.T(
                    $"NOVA NAVE COMISSIONADA: {def.Callsign} · {def.NamePt} liberada e equipada para decolagem!",
                    $"NEW AIRCRAFT COMMISSIONED: {def.Callsign} · {def.NameEn} unlocked and ready for takeoff!")
            };
        }

        /// <summary>Aplica os modificadores reais do chassi selecionado sobre os stats computados dos 4 módulos da nave.</summary>
        public static MothershipComputedStats ApplyHullModifiers(MothershipComputedStats baseStats, PlayableShipDefinition hull)
        {
            if (hull == null) return baseStats;

            float atkTotal = baseStats.Attack * hull.AttackMult;
            float defTotal = baseStats.Defense * hull.DefenseMult;
            float hullHp = baseStats.MaxHullHp * hull.HullHpMult;
            float shieldHp = baseStats.MaxShieldHp * hull.ShieldMult;
            float maxEn = baseStats.MaxAttackEnergy * hull.EnergyMult;
            float cruise = baseStats.CruiseSpeed * hull.SpeedMult;
            float boost = baseStats.BoostSpeed * hull.SpeedMult;
            float warp = baseStats.WarpSpeed * hull.WarpMult;
            float fuelScale = 0.5f + 0.5f * hull.WarpMult;
            float fuel = baseStats.MaxWarpFuel * fuelScale;
            float hullRegen = baseStats.HullRegenPerSec * hull.RegenMult;
            float shdRegen = baseStats.ShieldRegenPerSec * hull.ShieldMult;
            float enRegen = baseStats.EnergyRegenPerSec * hull.EnergyMult;
            float crit = Math.Min(0.85f, baseStats.CritChance + hull.BonusCritChance);

            return new MothershipComputedStats
            {
                BaseAttack = baseStats.BaseAttack * hull.AttackMult,
                BonusAttack = Math.Max(0f, atkTotal - baseStats.BaseAttack * hull.AttackMult),
                BaseDefense = baseStats.BaseDefense * hull.DefenseMult,
                BonusDefense = Math.Max(0f, defTotal - baseStats.BaseDefense * hull.DefenseMult),
                MaxHullHp = hullHp,
                BonusHullHp = baseStats.BonusHullHp * hull.HullHpMult,
                MaxShieldHp = shieldHp,
                BonusShieldHp = baseStats.BonusShieldHp * hull.ShieldMult,
                MaxAttackEnergy = maxEn,
                BonusAttackEnergy = baseStats.BonusAttackEnergy * hull.EnergyMult,
                CruiseSpeed = cruise,
                BoostSpeed = boost,
                WarpSpeed = warp,
                MaxWarpFuel = fuel,
                BonusWarpFuel = baseStats.BonusWarpFuel * fuelScale,
                BonusSpeedMetersPerSec = baseStats.BonusSpeedMetersPerSec * hull.SpeedMult,
                HullRegenPerSec = hullRegen,
                BonusHullRegenPerSec = baseStats.BonusHullRegenPerSec * hull.RegenMult,
                ShieldRegenPerSec = shdRegen,
                EnergyRegenPerSec = enRegen,
                BonusEnergyRegenPerSec = baseStats.BonusEnergyRegenPerSec * hull.EnergyMult,
                CritChance = crit
            };
        }

        private static bool ContainsIgnoreCase(List<string> list, string value)
        {
            if (list == null || string.IsNullOrEmpty(value)) return false;
            for (int i = 0; i < list.Count; i++)
                if (string.Equals(list[i], value, StringComparison.OrdinalIgnoreCase))
                    return true;
            return false;
        }

        private static Dictionary<string, PlayableShipDefinition> BuildIndex(List<PlayableShipDefinition> list)
        {
            var dict = new Dictionary<string, PlayableShipDefinition>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < list.Count; i++)
                dict[list[i].ShipId] = list[i];
            return dict;
        }

        private static List<PlayableShipDefinition> BuildCatalog()
        {
            return new List<PlayableShipDefinition>
            {
                new PlayableShipDefinition
                {
                    ShipId = SovereignShipId,
                    Callsign = "ANU-00",
                    NamePt = "Caça ANU-00 · Falcão Estelar",
                    NameEn = "ANU-00 Fighter · Star Falcon",
                    RoleTagPt = "CAÇA DE BATALHA · VANGUARDA ANU",
                    RoleTagEn = "BATTLE FIGHTER · ANU VANGUARD",
                    BriefingPt = "Caça de batalha ágil da Aliança ANU equipado com 4 turbinas iônicas vetoriais, escudos prismáticos reforçados, arsenal clássico de 7 sistemas e reator de dobra quântica.",
                    BriefingEn = "Agile ANU Alliance battle fighter outfitted with quad vector ion thrusters, reinforced prismatic shielding, classic 7-system arsenal, and quantum warp core.",
                    ShipClass = PlayableShipClass.CosmicFlagship,
                    Rarity = EquipmentRarityTier.Normal,
                    Tier = 1,
                    UnlockedByDefault = true,
                    ModelResourcePath = "Models/Ships/ship_cosmic_base",
                    PbrTexturePrefix = "Textures/Ships/ship_cosmic_base",
                    PortraitResourcePath = "Textures/UI/Ships/ship_sovereign_cosmic",
                    OrientationMode = ShipModelOrientationMode.NormalizeIdentity,
                    StageTargetRadius = 1.92f,
                    FlightVisualRadius = 3.25f,
                    HangarPadScaleMeters = 4.65f,
                    AccentR = 0.98f, AccentG = 0.78f, AccentB = 0.28f,
                    AttackMult = 1.08f, DefenseMult = 1.12f, HullHpMult = 1.14f, ShieldMult = 1.16f,
                    EnergyMult = 1.08f, SpeedMult = 1.00f, AgilityMult = 1.00f, WarpMult = 1.12f, RegenMult = 1.10f,
                    BonusCritChance = 0.02f,
                    RatingSpeed = 66, RatingMobility = 68, RatingFirepower = 72, RatingArmor = 76, RatingShield = 78, RatingWarp = 76
                },
                new PlayableShipDefinition
                {
                    ShipId = FalconShipId,
                    Callsign = "XF-01",
                    NamePt = "Falcon · Caça Estelar Leve",
                    NameEn = "Falcon · Light Starfighter",
                    RoleTagPt = "CAÇA TÁTICO · MULTIMISSÃO",
                    RoleTagEn = "TACTICAL FIGHTER · MULTIROLE",
                    BriefingPt = "Caça orbital de superioridade ágil estacionado no Hangar. Excelente taxa de curva, pós-combustor responsivo e perfil baixo para dogfights cerrados.",
                    BriefingEn = "Agile orbital superiority starfighter docked in the Hangar. Sharp turn rate, snappy afterburner, and sleek silhouette for tight dogfights.",
                    ShipClass = PlayableShipClass.LightFighter,
                    Rarity = EquipmentRarityTier.Normal,
                    Tier = 1,
                    UnlockedByDefault = true,
                    ModelResourcePath = "Models/Hangar/Props/hangar_starfighter_light",
                    PbrTexturePrefix = "Textures/Hangar/hangar_prop_starfighter",
                    PortraitResourcePath = "Textures/UI/Ships/ship_falcon_light",
                    OrientationMode = ShipModelOrientationMode.NormalizeIdentity,
                    StageTargetRadius = 1.98f,
                    FlightVisualRadius = 3.15f,
                    HangarPadScaleMeters = 4.70f,
                    AccentR = 0.24f, AccentG = 0.88f, AccentB = 1.00f,
                    AttackMult = 1.02f, DefenseMult = 0.96f, HullHpMult = 0.96f, ShieldMult = 1.00f,
                    EnergyMult = 1.04f, SpeedMult = 1.14f, AgilityMult = 1.24f, WarpMult = 1.04f, RegenMult = 1.00f,
                    BonusCritChance = 0.03f,
                    RatingSpeed = 76, RatingMobility = 84, RatingFirepower = 64, RatingArmor = 56, RatingShield = 62, RatingWarp = 68
                },
                // =====================================================================
                // NOVA ARMADA ALIANÇA ANU (6 NAVES 3D EXCLUSIVAS · 3 A 6 HABILIDADES)
                // =====================================================================
                new PlayableShipDefinition
                {
                    ShipId = "ship_anu_solar_interceptor",
                    Callsign = "ANU-F1",
                    NamePt = "Águia Solar ANU",
                    NameEn = "ANU Solar Eagle",
                    RoleTagPt = "INTERCEPTADOR SOLAR · 3 SKILLS",
                    RoleTagEn = "SOLAR INTERCEPTOR · 3 SKILLS",
                    BriefingPt = "Caça prismático dourado da Aliança ANU com asas em V, empuxo vetorial fotônico e salto de fase instantâneo para flanquear esquadrões Arconte.",
                    BriefingEn = "Golden prismatic ANU Alliance fighter with swept delta wings, photonic vector thrust, and instant phase blink for flanking Archon squadrons.",
                    ShipClass = PlayableShipClass.Interceptor,
                    Faction = ShipFaction.AnuAlliance,
                    Rarity = EquipmentRarityTier.Rare,
                    Tier = 2,
                    UnlockedByDefault = true,
                    ModelResourcePath = "Models/Ships/Armada/ship_anu_solar_interceptor",
                    PbrTexturePrefix = "Textures/Ships/Armada/ship_anu_solar_interceptor",
                    PortraitResourcePath = "Textures/UI/Ships/ship_anu_solar_interceptor",
                    OrientationMode = ShipModelOrientationMode.NormalizeIdentity,
                    StageTargetRadius = 1.96f,
                    FlightVisualRadius = 3.20f,
                    HangarPadScaleMeters = 4.60f,
                    AccentR = 1.00f, AccentG = 0.80f, AccentB = 0.28f,
                    UnlockSovereigns = 0, UnlockMetals = 0, UnlockMinerals = 0, UnlockOrganic = 0,
                    LinkedFleetRole = null, LinkedFleetMinTier = 0,
                    AttackMult = 1.14f, DefenseMult = 1.00f, HullHpMult = 1.02f, ShieldMult = 1.12f,
                    EnergyMult = 1.16f, SpeedMult = 1.32f, AgilityMult = 1.40f, WarpMult = 1.16f, RegenMult = 1.08f,
                    BonusCritChance = 0.08f,
                    RatingSpeed = 92, RatingMobility = 95, RatingFirepower = 78, RatingArmor = 62, RatingShield = 74, RatingWarp = 80
                },
                new PlayableShipDefinition
                {
                    ShipId = "ship_anu_astrolabe_frigate",
                    Callsign = "ANU-S2",
                    NamePt = "Astrolábio Aegis",
                    NameEn = "Astrolabe Aegis",
                    RoleTagPt = "FRAGATA DE SUPORTE · 4 SKILLS",
                    RoleTagEn = "SUPPORT FRIGATE · 4 SKILLS",
                    BriefingPt = "Fragata sagrada com anel armilar giratório capaz de projetar domos de proteção coletiva, pulsos nanitas de reparo e lentes de estase gravitacional.",
                    BriefingEn = "Sacred frigate with a rotating armillary ring projecting fleetwide shield domes, nanite repair waves, and gravitational stasis lenses.",
                    ShipClass = PlayableShipClass.SupportFrigate,
                    Faction = ShipFaction.AnuAlliance,
                    Rarity = EquipmentRarityTier.Rare,
                    Tier = 2,
                    UnlockedByDefault = false,
                    ModelResourcePath = "Models/Ships/Armada/ship_anu_astrolabe_frigate",
                    PbrTexturePrefix = "Textures/Ships/Armada/ship_anu_astrolabe_frigate",
                    PortraitResourcePath = "Textures/UI/Ships/ship_anu_astrolabe_frigate",
                    OrientationMode = ShipModelOrientationMode.NormalizeIdentity,
                    StageTargetRadius = 2.02f,
                    FlightVisualRadius = 3.85f,
                    HangarPadScaleMeters = 4.90f,
                    AccentR = 0.22f, AccentG = 0.94f, AccentB = 0.98f,
                    UnlockSovereigns = 1150, UnlockMetals = 38, UnlockMinerals = 32, UnlockOrganic = 0,
                    LinkedFleetRole = CombatShipRole.InfantryFighter, LinkedFleetMinTier = 2,
                    AttackMult = 1.08f, DefenseMult = 1.24f, HullHpMult = 1.26f, ShieldMult = 1.44f,
                    EnergyMult = 1.30f, SpeedMult = 1.04f, AgilityMult = 1.06f, WarpMult = 1.18f, RegenMult = 1.40f,
                    BonusCritChance = 0.04f,
                    RatingSpeed = 68, RatingMobility = 70, RatingFirepower = 74, RatingArmor = 82, RatingShield = 96, RatingWarp = 82
                },
                new PlayableShipDefinition
                {
                    ShipId = "ship_anu_railgun_destroyer",
                    Callsign = "ANU-R3",
                    NamePt = "Lança-Trilho Hélios",
                    NameEn = "Helios Rail-Lance",
                    RoleTagPt = "DESTRÓIER RAILGUN · 4 SKILLS",
                    RoleTagEn = "RAILGUN DESTROYER · 4 SKILLS",
                    BriefingPt = "Destróier de longo alcance construído ao redor de três anéis aceleradores dourados. Perfura escudos de Dreadnoughts com relâmpagos hipersônicos.",
                    BriefingEn = "Long-range destroyer built around triple golden accelerator rings. Pierces Dreadnought shields with hypersonic lightning rail beams.",
                    ShipClass = PlayableShipClass.RailArtillery,
                    Faction = ShipFaction.AnuAlliance,
                    Rarity = EquipmentRarityTier.Epic,
                    Tier = 3,
                    UnlockedByDefault = false,
                    ModelResourcePath = "Models/Ships/Armada/ship_anu_railgun_destroyer",
                    PbrTexturePrefix = "Textures/Ships/Armada/ship_anu_railgun_destroyer",
                    PortraitResourcePath = "Textures/UI/Ships/ship_anu_railgun_destroyer",
                    OrientationMode = ShipModelOrientationMode.NormalizeIdentity,
                    StageTargetRadius = 2.10f,
                    FlightVisualRadius = 4.20f,
                    HangarPadScaleMeters = 5.10f,
                    AccentR = 0.36f, AccentG = 0.92f, AccentB = 1.00f,
                    UnlockSovereigns = 1950, UnlockMetals = 58, UnlockMinerals = 48, UnlockOrganic = 0,
                    LinkedFleetRole = CombatShipRole.LongRangeArtillery, LinkedFleetMinTier = 2,
                    AttackMult = 1.42f, DefenseMult = 1.08f, HullHpMult = 1.12f, ShieldMult = 1.22f,
                    EnergyMult = 1.38f, SpeedMult = 1.12f, AgilityMult = 1.06f, WarpMult = 1.24f, RegenMult = 1.16f,
                    BonusCritChance = 0.16f,
                    RatingSpeed = 76, RatingMobility = 72, RatingFirepower = 96, RatingArmor = 72, RatingShield = 80, RatingWarp = 86
                },
                new PlayableShipDefinition
                {
                    ShipId = "ship_anu_missile_cruiser",
                    Callsign = "ANU-M3",
                    NamePt = "Tempestade de Órion",
                    NameEn = "Orion Storm",
                    RoleTagPt = "CRUZADOR DE MÍSSEIS · 4 SKILLS",
                    RoleTagEn = "MISSILE CRUISER · 4 SKILLS",
                    BriefingPt = "Cruzador tático carregado com 24 silos verticais de mísseis guiados, cortina defensiva anti-projétil e minas orbitais de fragmentação.",
                    BriefingEn = "Tactical cruiser packed with 24 vertical homing missile silos, point-defense laser screen, and fragmentation orbital mines.",
                    ShipClass = PlayableShipClass.MissileCruiser,
                    Faction = ShipFaction.AnuAlliance,
                    Rarity = EquipmentRarityTier.Epic,
                    Tier = 3,
                    UnlockedByDefault = false,
                    ModelResourcePath = "Models/Ships/Armada/ship_anu_missile_cruiser",
                    PbrTexturePrefix = "Textures/Ships/Armada/ship_anu_missile_cruiser",
                    PortraitResourcePath = "Textures/UI/Ships/ship_anu_missile_cruiser",
                    OrientationMode = ShipModelOrientationMode.NormalizeIdentity,
                    StageTargetRadius = 2.04f,
                    FlightVisualRadius = 4.35f,
                    HangarPadScaleMeters = 5.05f,
                    AccentR = 1.00f, AccentG = 0.66f, AccentB = 0.22f,
                    UnlockSovereigns = 2350, UnlockMetals = 72, UnlockMinerals = 54, UnlockOrganic = 0,
                    LinkedFleetRole = CombatShipRole.TankBomber, LinkedFleetMinTier = 2,
                    AttackMult = 1.38f, DefenseMult = 1.26f, HullHpMult = 1.32f, ShieldMult = 1.28f,
                    EnergyMult = 1.28f, SpeedMult = 1.02f, AgilityMult = 0.98f, WarpMult = 1.14f, RegenMult = 1.22f,
                    BonusCritChance = 0.09f,
                    RatingSpeed = 68, RatingMobility = 64, RatingFirepower = 94, RatingArmor = 84, RatingShield = 84, RatingWarp = 78
                },
                new PlayableShipDefinition
                {
                    ShipId = "ship_anu_ziggurat_battlecruiser",
                    Callsign = "ANU-Z4",
                    NamePt = "Ziggurat de Núcleo",
                    NameEn = "Core Ziggurat",
                    RoleTagPt = "CRUZADOR DE BATALHA · 5 SKILLS",
                    RoleTagEn = "BATTLECRUISER · 5 SKILLS",
                    BriefingPt = "Colosso piramidal de combate com reator anelar exposto no coração do casco. Combina lança de núcleo, campo de gravidade áureo e dobra de impacto.",
                    BriefingEn = "Pyramidal battlecruiser housing an exposed golden ring reactor. Combines core-spear beams, golden gravity suppression, and assault warp impact.",
                    ShipClass = PlayableShipClass.Battlecruiser,
                    Faction = ShipFaction.AnuAlliance,
                    Rarity = EquipmentRarityTier.Legendary,
                    Tier = 4,
                    UnlockedByDefault = false,
                    ModelResourcePath = "Models/Ships/Armada/ship_anu_ziggurat_battlecruiser",
                    PbrTexturePrefix = "Textures/Ships/Armada/ship_anu_ziggurat_battlecruiser",
                    PortraitResourcePath = "Textures/UI/Ships/ship_anu_ziggurat_battlecruiser",
                    OrientationMode = ShipModelOrientationMode.NormalizeIdentity,
                    StageTargetRadius = 2.12f,
                    FlightVisualRadius = 5.20f,
                    HangarPadScaleMeters = 5.30f,
                    AccentR = 1.00f, AccentG = 0.84f, AccentB = 0.30f,
                    UnlockSovereigns = 3800, UnlockMetals = 115, UnlockMinerals = 92, UnlockOrganic = 0,
                    AttackMult = 1.54f, DefenseMult = 1.48f, HullHpMult = 1.58f, ShieldMult = 1.52f,
                    EnergyMult = 1.45f, SpeedMult = 1.04f, AgilityMult = 0.96f, WarpMult = 1.28f, RegenMult = 1.38f,
                    BonusCritChance = 0.14f,
                    RatingSpeed = 72, RatingMobility = 66, RatingFirepower = 98, RatingArmor = 96, RatingShield = 95, RatingWarp = 90
                },
                new PlayableShipDefinition
                {
                    ShipId = "ship_anu_ark_planetary",
                    Callsign = "ANU-X5",
                    NamePt = "Arca Planetária ANU",
                    NameEn = "ANU Planetary Ark",
                    RoleTagPt = "NAVE PLANETÁRIA ORBITAL · 6 SKILLS",
                    RoleTagEn = "ORBITAL PLANETARY ARK · 6 SKILLS",
                    BriefingPt = "Colossal Nave-Mãe Planetária que cruza suavemente em órbita como Base Central móvel da civilização ANU. Escala gigantesca, manobra cadenciada e poder soberano.",
                    BriefingEn = "Colossal Planetary Mothership gliding majestically in orbit as the mobile Central Base of ANU civilization. Towering scale, stately speed, and sovereign firepower.",
                    ShipClass = PlayableShipClass.PlanetaryCapital,
                    Faction = ShipFaction.AnuAlliance,
                    Rarity = EquipmentRarityTier.UltraLegendary,
                    Tier = 5,
                    UnlockedByDefault = false,
                    ModelResourcePath = "Models/Ships/Armada/ship_anu_ark_planetary",
                    PbrTexturePrefix = "Textures/Ships/Armada/ship_anu_ark_planetary",
                    PortraitResourcePath = "Textures/UI/Ships/ship_anu_ark_planetary",
                    OrientationMode = ShipModelOrientationMode.NormalizeIdentity,
                    StageTargetRadius = 2.18f,
                    FlightVisualRadius = 14.50f,
                    HangarPadScaleMeters = 5.65f,
                    RequiredCosmicStoryActId = CosmicStoryCampaignCatalog.Act5Id,
                    RequiredCosmicStoryActLabelPt = "ATO V — Defesa da Arca Planetária",
                    RequiredCosmicStoryActLabelEn = "ACT V — Defense of the Planetary Ark",
                    AccentR = 1.00f, AccentG = 0.88f, AccentB = 0.36f,
                    UnlockSovereigns = 7200, UnlockMetals = 210, UnlockMinerals = 175, UnlockOrganic = 0,
                    AttackMult = 1.72f, DefenseMult = 1.78f, HullHpMult = 1.95f, ShieldMult = 1.88f,
                    EnergyMult = 1.70f, SpeedMult = 0.86f, AgilityMult = 0.72f, WarpMult = 1.42f, RegenMult = 1.65f,
                    BonusCritChance = 0.16f,
                    RatingSpeed = 52, RatingMobility = 46, RatingFirepower = 100, RatingArmor = 100, RatingShield = 100, RatingWarp = 100
                },
                // =====================================================================
                // NOVA ARMADA ARCONTE (5 NAVES 3D EXCLUSIVAS · 2 A 6 HABILIDADES)
                // =====================================================================
                new PlayableShipDefinition
                {
                    ShipId = "ship_archon_void_scythe",
                    Callsign = "ARC-F1",
                    NamePt = "Foice do Vazio",
                    NameEn = "Void Scythe",
                    RoleTagPt = "CAÇA ARCONTE · 2 SKILLS",
                    RoleTagEn = "ARCHON FIGHTER · 2 SKILLS",
                    BriefingPt = "Interceptador de lâminas invertidas forjado em titânio violeta. Alta velocidade de ataque com corte de plasma abissal e piscar de fenda.",
                    BriefingEn = "Forward-swept blade interceptor forged in violet titanium. Blistering attack speed with abyssal plasma slash and rift blink.",
                    ShipClass = PlayableShipClass.Interceptor,
                    Faction = ShipFaction.ArchonArmada,
                    Rarity = EquipmentRarityTier.Rare,
                    Tier = 2,
                    UnlockedByDefault = false,
                    ModelResourcePath = "Models/Ships/Armada/ship_archon_void_scythe",
                    PbrTexturePrefix = "Textures/Ships/Armada/ship_archon_void_scythe",
                    PortraitResourcePath = "Textures/UI/Ships/ship_archon_void_scythe",
                    OrientationMode = ShipModelOrientationMode.NormalizeIdentity,
                    StageTargetRadius = 1.98f,
                    FlightVisualRadius = 3.25f,
                    HangarPadScaleMeters = 4.60f,
                    RequiredCosmicStoryActId = CosmicStoryCampaignCatalog.Act1Id,
                    RequiredCosmicStoryActLabelPt = "ATO I — Emboscada no Cinturão de Órion",
                    RequiredCosmicStoryActLabelEn = "ACT I — Ambush in the Orion Belt",
                    AccentR = 0.72f, AccentG = 0.28f, AccentB = 1.00f,
                    UnlockSovereigns = 920, UnlockMetals = 32, UnlockMinerals = 24, UnlockOrganic = 0,
                    AttackMult = 1.24f, DefenseMult = 0.94f, HullHpMult = 0.96f, ShieldMult = 1.08f,
                    EnergyMult = 1.20f, SpeedMult = 1.38f, AgilityMult = 1.46f, WarpMult = 1.20f, RegenMult = 1.04f,
                    BonusCritChance = 0.13f,
                    RatingSpeed = 96, RatingMobility = 98, RatingFirepower = 84, RatingArmor = 58, RatingShield = 70, RatingWarp = 82
                },
                new PlayableShipDefinition
                {
                    ShipId = "ship_archon_lightning_lance",
                    Callsign = "ARC-T2",
                    NamePt = "Lança-Relâmpago Catedral",
                    NameEn = "Cathedral Lightning Lance",
                    RoleTagPt = "DESTRÓIER TESLA · 3 SKILLS",
                    RoleTagEn = "TESLA DESTROYER · 3 SKILLS",
                    BriefingPt = "Casco gótico bipartido com bobinas voltaicas capazes de disparar relâmpagos em cadeia que saltam entre naves inimigas e desativam escudos.",
                    BriefingEn = "Split-prong gothic hull armed with voltaic coils unleashing chain lightning across hostile wings and EMP shield disruption.",
                    ShipClass = PlayableShipClass.RailArtillery,
                    Faction = ShipFaction.ArchonArmada,
                    Rarity = EquipmentRarityTier.Epic,
                    Tier = 3,
                    UnlockedByDefault = false,
                    ModelResourcePath = "Models/Ships/Armada/ship_archon_lightning_lance",
                    PbrTexturePrefix = "Textures/Ships/Armada/ship_archon_lightning_lance",
                    PortraitResourcePath = "Textures/UI/Ships/ship_archon_lightning_lance",
                    OrientationMode = ShipModelOrientationMode.NormalizeIdentity,
                    StageTargetRadius = 2.08f,
                    FlightVisualRadius = 4.10f,
                    HangarPadScaleMeters = 4.95f,
                    RequiredCosmicStoryActId = CosmicStoryCampaignCatalog.Act2Id,
                    RequiredCosmicStoryActLabelPt = "ATO II — O Bloqueio da Catedral Relâmpago",
                    RequiredCosmicStoryActLabelEn = "ACT II — Blockade of the Lightning Cathedral",
                    AccentR = 0.42f, AccentG = 0.72f, AccentB = 1.00f,
                    UnlockSovereigns = 2100, UnlockMetals = 64, UnlockMinerals = 54, UnlockOrganic = 0,
                    AttackMult = 1.38f, DefenseMult = 1.14f, HullHpMult = 1.18f, ShieldMult = 1.30f,
                    EnergyMult = 1.42f, SpeedMult = 1.16f, AgilityMult = 1.12f, WarpMult = 1.24f, RegenMult = 1.18f,
                    BonusCritChance = 0.14f,
                    RatingSpeed = 80, RatingMobility = 76, RatingFirepower = 92, RatingArmor = 76, RatingShield = 86, RatingWarp = 84
                },
                new PlayableShipDefinition
                {
                    ShipId = "ship_archon_siege_dreadnought",
                    Callsign = "ARC-D4",
                    NamePt = "Dreadnought de Cerco Catedral",
                    NameEn = "Cathedral Siege Dreadnought",
                    RoleTagPt = "COURAÇADO DE CERCO · 4 SKILLS",
                    RoleTagEn = "SIEGE DREADNOUGHT · 4 SKILLS",
                    BriefingPt = "Fortaleza gótica com canhões gêmeos de cerco carmesim e mandíbula de plasma devoradora. Resiste a bombardeios pesados enquanto esmaga frotas.",
                    BriefingEn = "Gothic dreadnought sporting twin crimson siege cannons and a devourer plasma maw. Shrugs off heavy fire while crushing formations.",
                    ShipClass = PlayableShipClass.SiegeDreadnought,
                    Faction = ShipFaction.ArchonArmada,
                    Rarity = EquipmentRarityTier.Legendary,
                    Tier = 4,
                    UnlockedByDefault = false,
                    ModelResourcePath = "Models/Ships/Armada/ship_archon_siege_dreadnought",
                    PbrTexturePrefix = "Textures/Ships/Armada/ship_archon_siege_dreadnought",
                    PortraitResourcePath = "Textures/UI/Ships/ship_archon_siege_dreadnought",
                    OrientationMode = ShipModelOrientationMode.NormalizeIdentity,
                    StageTargetRadius = 2.10f,
                    FlightVisualRadius = 5.40f,
                    HangarPadScaleMeters = 5.35f,
                    RequiredCosmicStoryActId = CosmicStoryCampaignCatalog.Act3Id,
                    RequiredCosmicStoryActLabelPt = "ATO III — Assalto a Aetherion",
                    RequiredCosmicStoryActLabelEn = "ACT III — Assault on Aetherion",
                    AccentR = 1.00f, AccentG = 0.22f, AccentB = 0.42f,
                    UnlockSovereigns = 3650, UnlockMetals = 112, UnlockMinerals = 86, UnlockOrganic = 0,
                    AttackMult = 1.56f, DefenseMult = 1.62f, HullHpMult = 1.68f, ShieldMult = 1.48f,
                    EnergyMult = 1.38f, SpeedMult = 0.94f, AgilityMult = 0.88f, WarpMult = 1.16f, RegenMult = 1.32f,
                    BonusCritChance = 0.11f,
                    RatingSpeed = 62, RatingMobility = 56, RatingFirepower = 98, RatingArmor = 100, RatingShield = 92, RatingWarp = 80
                },
                new PlayableShipDefinition
                {
                    ShipId = "ship_archon_singularity_leviathan",
                    Callsign = "ARC-L4",
                    NamePt = "Leviatã da Singularidade",
                    NameEn = "Singularity Leviathan",
                    RoleTagPt = "LEVIATÃ ABISSAL · 5 SKILLS",
                    RoleTagEn = "ABYSSAL LEVIATHAN · 5 SKILLS",
                    BriefingPt = "Cruzador apocalíptico construído em torno de um micro-buraco negro engaiolado. Suga esquadrões inteiros para o horizonte de eventos e drena seus escudos.",
                    BriefingEn = "Apocalyptic cruiser built around a caged micro black hole. Pulls entire squadrons into its event horizon while siphoning shields.",
                    ShipClass = PlayableShipClass.Battlecruiser,
                    Faction = ShipFaction.ArchonArmada,
                    Rarity = EquipmentRarityTier.Legendary,
                    Tier = 4,
                    UnlockedByDefault = false,
                    ModelResourcePath = "Models/Ships/Armada/ship_archon_singularity_leviathan",
                    PbrTexturePrefix = "Textures/Ships/Armada/ship_archon_singularity_leviathan",
                    PortraitResourcePath = "Textures/UI/Ships/ship_archon_singularity_leviathan",
                    OrientationMode = ShipModelOrientationMode.NormalizeIdentity,
                    StageTargetRadius = 2.14f,
                    FlightVisualRadius = 6.10f,
                    HangarPadScaleMeters = 5.45f,
                    RequiredCosmicStoryActId = CosmicStoryCampaignCatalog.Act4Id,
                    RequiredCosmicStoryActLabelPt = "ATO IV — O Horizonte do Leviatã",
                    RequiredCosmicStoryActLabelEn = "ACT IV — Horizon of the Leviathan",
                    AccentR = 0.84f, AccentG = 0.24f, AccentB = 1.00f,
                    UnlockSovereigns = 4900, UnlockMetals = 148, UnlockMinerals = 128, UnlockOrganic = 0,
                    AttackMult = 1.66f, DefenseMult = 1.54f, HullHpMult = 1.72f, ShieldMult = 1.66f,
                    EnergyMult = 1.62f, SpeedMult = 1.00f, AgilityMult = 0.92f, WarpMult = 1.36f, RegenMult = 1.46f,
                    BonusCritChance = 0.17f,
                    RatingSpeed = 68, RatingMobility = 62, RatingFirepower = 100, RatingArmor = 96, RatingShield = 98, RatingWarp = 94
                },
                new PlayableShipDefinition
                {
                    ShipId = "ship_archon_world_eater",
                    Callsign = "ARC-X5",
                    NamePt = "Devorador de Mundos Arconte",
                    NameEn = "Archon World-Eater",
                    RoleTagPt = "PLANETÓIDE SUPREMO · 6 SKILLS",
                    RoleTagEn = "SUPREME PLANETOID · 6 SKILLS",
                    BriefingPt = "Fortaleza planetária sombria com cinco lanças abissais e núcleo tectônico de antimatéria. Convoca enxames de Foices do Vazio e desencadeia o Colapso Estelar Ômega.",
                    BriefingEn = "Dark planetary fortress crowned with five abyssal lightning spears and an antimatter core. Summons Void Scythe swarms and triggers Omega Stellar Collapse.",
                    ShipClass = PlayableShipClass.PlanetaryCapital,
                    Faction = ShipFaction.ArchonArmada,
                    Rarity = EquipmentRarityTier.UltraLegendary,
                    Tier = 5,
                    UnlockedByDefault = false,
                    ModelResourcePath = "Models/Ships/Armada/ship_archon_world_eater",
                    PbrTexturePrefix = "Textures/Ships/Armada/ship_archon_world_eater",
                    PortraitResourcePath = "Textures/UI/Ships/ship_archon_world_eater",
                    OrientationMode = ShipModelOrientationMode.NormalizeIdentity,
                    StageTargetRadius = 2.16f,
                    FlightVisualRadius = 7.40f,
                    HangarPadScaleMeters = 5.60f,
                    RequiredCosmicStoryActId = CosmicStoryCampaignCatalog.Act6Id,
                    RequiredCosmicStoryActLabelPt = "ATO VI — Crepúsculo do Devorador de Mundos",
                    RequiredCosmicStoryActLabelEn = "ACT VI — Twilight of the World-Eater",
                    AccentR = 1.00f, AccentG = 0.18f, AccentB = 0.52f,
                    UnlockSovereigns = 8500, UnlockMetals = 250, UnlockMinerals = 210, UnlockOrganic = 0,
                    AttackMult = 1.82f, DefenseMult = 1.76f, HullHpMult = 2.05f, ShieldMult = 1.85f,
                    EnergyMult = 1.78f, SpeedMult = 0.94f, AgilityMult = 0.86f, WarpMult = 1.45f, RegenMult = 1.60f,
                    BonusCritChance = 0.20f,
                    RatingSpeed = 64, RatingMobility = 58, RatingFirepower = 100, RatingArmor = 100, RatingShield = 100, RatingWarp = 100
                }
            };
        }

        private static Dictionary<string, PlayableShipLaserStyle> BuildLaserStyleIndex(List<PlayableShipLaserStyle> list)
        {
            var dict = new Dictionary<string, PlayableShipLaserStyle>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < list.Count; i++)
                dict[list[i].ShipId] = list[i];
            return dict;
        }

        private static List<PlayableShipLaserStyle> BuildLaserStyles()
        {
            return new List<PlayableShipLaserStyle>
            {
                new PlayableShipLaserStyle
                {
                    ShipId = SovereignShipId,
                    StyleCode = "SOV_TWIN_ION",
                    Pattern = ShipPrimaryLaserPattern.TwinIonSaber,
                    CoreR = 0.86f, CoreG = 0.99f, CoreB = 1.00f, CoreIntensity = 7.0f,
                    PrimaryR = 0.18f, PrimaryG = 0.88f, PrimaryB = 1.00f, PrimaryIntensity = 3.9f,
                    SecondaryR = 0.24f, SecondaryG = 0.50f, SecondaryB = 1.00f, SecondaryIntensity = 2.3f,
                    ArcR = 0.34f, ArcG = 0.86f, ArcB = 1.00f,
                    CritR = 1.00f, CritG = 0.76f, CritB = 0.24f,
                    MuzzleFlareScale = 0.50f,
                    CoreWidth = 0.50f, SheathWidth = 1.88f, ArcWidth = 0.58f, ArcRadius = 1.48f, BridgeArcWidth = 0.34f,
                    BeamSharpness = 16.0f, Turbulence = 0.20f, NoiseScrollSpeed = 48.0f, InternalArcStrength = 2.85f,
                    SegmentFreq = 0.0f, HelixFreq = 0.0f, PulseSpeed = 4.8f, MachRingFrequency = 2.15f,
                    MaxRangeMeters = 1450f,
                    MuzzleXNorm = 0.78f, MuzzleYNorm = -0.10f, MuzzleZNorm = 0.20f
                },
                new PlayableShipLaserStyle
                {
                    ShipId = FalconShipId,
                    StyleCode = "FLC_RAPID_PULSE",
                    Pattern = ShipPrimaryLaserPattern.RapidPulseStreaks,
                    CoreR = 0.94f, CoreG = 0.99f, CoreB = 1.00f, CoreIntensity = 6.5f,
                    PrimaryR = 0.12f, PrimaryG = 0.96f, PrimaryB = 0.78f, PrimaryIntensity = 3.6f,
                    SecondaryR = 0.16f, SecondaryG = 0.42f, SecondaryB = 0.88f, SecondaryIntensity = 2.1f,
                    ArcR = 0.28f, ArcG = 0.96f, ArcB = 0.92f,
                    CritR = 1.00f, CritG = 0.82f, CritB = 0.28f,
                    MuzzleFlareScale = 0.44f,
                    CoreWidth = 0.38f, SheathWidth = 1.25f, ArcWidth = 0.40f, ArcRadius = 1.05f, BridgeArcWidth = 0.24f,
                    BeamSharpness = 24.0f, Turbulence = 0.12f, NoiseScrollSpeed = 82.0f, InternalArcStrength = 1.95f,
                    SegmentFreq = 0.22f, HelixFreq = 0.0f, PulseSpeed = 9.5f, MachRingFrequency = 2.95f,
                    MaxRangeMeters = 1450f,
                    MuzzleXNorm = 0.76f, MuzzleYNorm = -0.06f, MuzzleZNorm = 0.36f
                },
                new PlayableShipLaserStyle
                {
                    ShipId = "ship_anu_solar_interceptor",
                    StyleCode = "SOL_FLARE_STREAM",
                    Pattern = ShipPrimaryLaserPattern.SolarFlareStream,
                    CoreR = 1.00f, CoreG = 0.97f, CoreB = 0.82f, CoreIntensity = 6.8f,
                    PrimaryR = 1.00f, PrimaryG = 0.78f, PrimaryB = 0.14f, PrimaryIntensity = 3.9f,
                    SecondaryR = 1.00f, SecondaryG = 0.44f, SecondaryB = 0.08f, SecondaryIntensity = 2.4f,
                    ArcR = 1.00f, ArcG = 0.88f, ArcB = 0.36f,
                    CritR = 0.44f, CritG = 0.96f, CritB = 1.00f,
                    MuzzleFlareScale = 0.46f,
                    CoreWidth = 0.44f, SheathWidth = 1.65f, ArcWidth = 0.44f, ArcRadius = 1.22f, BridgeArcWidth = 0.0f,
                    BeamSharpness = 20.0f, Turbulence = 0.22f, NoiseScrollSpeed = 68.0f, InternalArcStrength = 2.10f,
                    SegmentFreq = 0.0f, HelixFreq = 0.0f, PulseSpeed = 6.4f, MachRingFrequency = 2.75f,
                    MaxRangeMeters = 1500f,
                    MuzzleXNorm = 0.86f, MuzzleYNorm = -0.05f, MuzzleZNorm = 0.34f
                },
                new PlayableShipLaserStyle
                {
                    ShipId = "ship_anu_astrolabe_frigate",
                    StyleCode = "AST_HARMONIC_HELIX",
                    Pattern = ShipPrimaryLaserPattern.HarmonicHelix,
                    CoreR = 0.84f, CoreG = 1.00f, CoreB = 0.94f, CoreIntensity = 6.9f,
                    PrimaryR = 0.16f, PrimaryG = 0.94f, PrimaryB = 0.54f, PrimaryIntensity = 3.8f,
                    SecondaryR = 0.20f, SecondaryG = 0.74f, SecondaryB = 0.94f, SecondaryIntensity = 2.3f,
                    ArcR = 0.24f, ArcG = 0.98f, ArcB = 0.82f,
                    CritR = 1.00f, CritG = 0.80f, CritB = 0.26f,
                    MuzzleFlareScale = 0.52f,
                    CoreWidth = 0.46f, SheathWidth = 1.78f, ArcWidth = 0.52f, ArcRadius = 1.38f, BridgeArcWidth = 0.28f,
                    BeamSharpness = 22.0f, Turbulence = 0.05f, NoiseScrollSpeed = 46.0f, InternalArcStrength = 2.40f,
                    SegmentFreq = 0.0f, HelixFreq = 0.28f, PulseSpeed = 4.6f, MachRingFrequency = 2.05f,
                    MaxRangeMeters = 1550f,
                    MuzzleXNorm = 0.26f, MuzzleYNorm = -0.12f, MuzzleZNorm = 0.72f
                },
                new PlayableShipLaserStyle
                {
                    ShipId = "ship_anu_railgun_destroyer",
                    StyleCode = "HRL_RAILGUN_NEEDLE",
                    Pattern = ShipPrimaryLaserPattern.RailgunNeedleShock,
                    CoreR = 0.95f, CoreG = 0.98f, CoreB = 1.00f, CoreIntensity = 7.8f,
                    PrimaryR = 0.32f, PrimaryG = 0.64f, PrimaryB = 1.00f, PrimaryIntensity = 4.3f,
                    SecondaryR = 1.00f, SecondaryG = 0.82f, SecondaryB = 0.34f, SecondaryIntensity = 2.5f,
                    ArcR = 0.52f, ArcG = 0.88f, ArcB = 1.00f,
                    CritR = 1.00f, CritG = 0.86f, CritB = 0.32f,
                    MuzzleFlareScale = 0.54f,
                    CoreWidth = 0.32f, SheathWidth = 1.18f, ArcWidth = 0.36f, ArcRadius = 0.55f, BridgeArcWidth = 0.0f,
                    BeamSharpness = 30.0f, Turbulence = 0.04f, NoiseScrollSpeed = 96.0f, InternalArcStrength = 3.20f,
                    SegmentFreq = 0.0f, HelixFreq = 0.0f, PulseSpeed = 10.5f, MachRingFrequency = 3.8f,
                    MaxRangeMeters = 1750f,
                    MuzzleXNorm = 0.22f, MuzzleYNorm = -0.02f, MuzzleZNorm = 0.78f
                },
                new PlayableShipLaserStyle
                {
                    ShipId = "ship_anu_missile_cruiser",
                    StyleCode = "ORN_THERMAL_BURST",
                    Pattern = ShipPrimaryLaserPattern.ThermalBurstTurbulent,
                    CoreR = 1.00f, CoreG = 0.92f, CoreB = 0.80f, CoreIntensity = 7.0f,
                    PrimaryR = 1.00f, PrimaryG = 0.48f, PrimaryB = 0.10f, PrimaryIntensity = 4.0f,
                    SecondaryR = 0.92f, SecondaryG = 0.22f, SecondaryB = 0.08f, SecondaryIntensity = 2.6f,
                    ArcR = 1.00f, ArcG = 0.62f, ArcB = 0.22f,
                    CritR = 1.00f, CritG = 0.92f, CritB = 0.44f,
                    MuzzleFlareScale = 0.58f,
                    CoreWidth = 0.58f, SheathWidth = 2.25f, ArcWidth = 0.60f, ArcRadius = 1.68f, BridgeArcWidth = 0.30f,
                    BeamSharpness = 11.0f, Turbulence = 0.34f, NoiseScrollSpeed = 54.0f, InternalArcStrength = 2.30f,
                    SegmentFreq = 0.08f, HelixFreq = 0.0f, PulseSpeed = 3.8f, MachRingFrequency = 1.85f,
                    MaxRangeMeters = 1550f,
                    MuzzleXNorm = 0.30f, MuzzleYNorm = -0.05f, MuzzleZNorm = 0.70f
                },
                new PlayableShipLaserStyle
                {
                    ShipId = "ship_anu_ziggurat_battlecruiser",
                    StyleCode = "ZIG_CORE_HELIX",
                    Pattern = ShipPrimaryLaserPattern.HarmonicHelix,
                    CoreR = 1.00f, CoreG = 0.96f, CoreB = 0.76f, CoreIntensity = 7.4f,
                    PrimaryR = 0.92f, PrimaryG = 0.68f, PrimaryB = 0.18f, PrimaryIntensity = 4.1f,
                    SecondaryR = 0.18f, SecondaryG = 0.88f, SecondaryB = 0.82f, SecondaryIntensity = 2.5f,
                    ArcR = 0.32f, ArcG = 0.96f, ArcB = 0.90f,
                    CritR = 0.48f, CritG = 0.98f, CritB = 1.00f,
                    MuzzleFlareScale = 0.64f,
                    CoreWidth = 0.64f, SheathWidth = 2.45f, ArcWidth = 0.72f, ArcRadius = 1.85f, BridgeArcWidth = 0.40f,
                    BeamSharpness = 14.0f, Turbulence = 0.14f, NoiseScrollSpeed = 42.0f, InternalArcStrength = 2.75f,
                    SegmentFreq = 0.0f, HelixFreq = 0.22f, PulseSpeed = 4.2f, MachRingFrequency = 1.95f,
                    MaxRangeMeters = 1650f,
                    MuzzleXNorm = 0.20f, MuzzleYNorm = -0.06f, MuzzleZNorm = 0.65f
                },
                new PlayableShipLaserStyle
                {
                    ShipId = "ship_anu_ark_planetary",
                    StyleCode = "ARK_SOLAR_SOVEREIGN",
                    Pattern = ShipPrimaryLaserPattern.SolarFlareStream,
                    CoreR = 1.00f, CoreG = 0.98f, CoreB = 0.90f, CoreIntensity = 7.6f,
                    PrimaryR = 0.42f, PrimaryG = 0.90f, PrimaryB = 1.00f, PrimaryIntensity = 4.2f,
                    SecondaryR = 1.00f, SecondaryG = 0.84f, SecondaryB = 0.32f, SecondaryIntensity = 2.7f,
                    ArcR = 0.62f, ArcG = 0.96f, ArcB = 1.00f,
                    CritR = 1.00f, CritG = 0.84f, CritB = 0.30f,
                    MuzzleFlareScale = 0.74f,
                    CoreWidth = 0.96f, SheathWidth = 3.35f, ArcWidth = 0.95f, ArcRadius = 2.45f, BridgeArcWidth = 0.52f,
                    BeamSharpness = 15.0f, Turbulence = 0.24f, NoiseScrollSpeed = 38.0f, InternalArcStrength = 3.10f,
                    SegmentFreq = 0.0f, HelixFreq = 0.0f, PulseSpeed = 3.6f, MachRingFrequency = 1.70f,
                    MaxRangeMeters = 1750f,
                    MuzzleXNorm = 0.76f, MuzzleYNorm = -0.04f, MuzzleZNorm = 0.40f
                },
                new PlayableShipLaserStyle
                {
                    ShipId = "ship_archon_void_scythe",
                    StyleCode = "VSC_VOID_STREAKS",
                    Pattern = ShipPrimaryLaserPattern.RapidPulseStreaks,
                    CoreR = 0.98f, CoreG = 0.86f, CoreB = 1.00f, CoreIntensity = 6.6f,
                    PrimaryR = 0.68f, PrimaryG = 0.20f, PrimaryB = 1.00f, PrimaryIntensity = 3.8f,
                    SecondaryR = 1.00f, SecondaryG = 0.22f, SecondaryB = 0.74f, SecondaryIntensity = 2.4f,
                    ArcR = 0.96f, ArcG = 0.34f, ArcB = 1.00f,
                    CritR = 1.00f, CritG = 0.74f, CritB = 0.32f,
                    MuzzleFlareScale = 0.45f,
                    CoreWidth = 0.38f, SheathWidth = 1.42f, ArcWidth = 0.46f, ArcRadius = 1.28f, BridgeArcWidth = 0.26f,
                    BeamSharpness = 26.0f, Turbulence = 0.26f, NoiseScrollSpeed = 88.0f, InternalArcStrength = 2.65f,
                    SegmentFreq = 0.16f, HelixFreq = 0.0f, PulseSpeed = 9.8f, MachRingFrequency = 3.10f,
                    MaxRangeMeters = 1450f,
                    MuzzleXNorm = 0.64f, MuzzleYNorm = -0.05f, MuzzleZNorm = 0.58f
                },
                new PlayableShipLaserStyle
                {
                    ShipId = "ship_archon_lightning_lance",
                    StyleCode = "CLL_VOLTAIC_CHAIN",
                    Pattern = ShipPrimaryLaserPattern.VoltaicChainStorm,
                    CoreR = 0.94f, CoreG = 0.90f, CoreB = 1.00f, CoreIntensity = 7.2f,
                    PrimaryR = 0.94f, PrimaryG = 0.26f, PrimaryB = 1.00f, PrimaryIntensity = 4.2f,
                    SecondaryR = 0.36f, SecondaryG = 0.30f, SecondaryB = 1.00f, SecondaryIntensity = 2.6f,
                    ArcR = 1.00f, ArcG = 0.42f, ArcB = 1.00f,
                    CritR = 1.00f, CritG = 0.80f, CritB = 0.28f,
                    MuzzleFlareScale = 0.56f,
                    CoreWidth = 0.46f, SheathWidth = 1.82f, ArcWidth = 0.92f, ArcRadius = 2.15f, BridgeArcWidth = 0.58f,
                    BeamSharpness = 18.0f, Turbulence = 0.38f, NoiseScrollSpeed = 64.0f, InternalArcStrength = 4.4f,
                    SegmentFreq = 0.0f, HelixFreq = 0.0f, PulseSpeed = 7.4f, MachRingFrequency = 2.60f,
                    MaxRangeMeters = 1600f,
                    MuzzleXNorm = 0.18f, MuzzleYNorm = -0.14f, MuzzleZNorm = 0.67f
                },
                new PlayableShipLaserStyle
                {
                    ShipId = "ship_archon_siege_dreadnought",
                    StyleCode = "CSD_SIEGE_THERMAL",
                    Pattern = ShipPrimaryLaserPattern.ThermalBurstTurbulent,
                    CoreR = 1.00f, CoreG = 0.86f, CoreB = 0.90f, CoreIntensity = 7.3f,
                    PrimaryR = 1.00f, PrimaryG = 0.12f, PrimaryB = 0.30f, PrimaryIntensity = 4.2f,
                    SecondaryR = 0.88f, SecondaryG = 0.28f, SecondaryB = 0.12f, SecondaryIntensity = 2.7f,
                    ArcR = 1.00f, ArcG = 0.28f, ArcB = 0.44f,
                    CritR = 1.00f, CritG = 0.78f, CritB = 0.26f,
                    MuzzleFlareScale = 0.66f,
                    CoreWidth = 0.72f, SheathWidth = 2.68f, ArcWidth = 0.74f, ArcRadius = 1.92f, BridgeArcWidth = 0.44f,
                    BeamSharpness = 9.0f, Turbulence = 0.36f, NoiseScrollSpeed = 34.0f, InternalArcStrength = 3.05f,
                    SegmentFreq = 0.06f, HelixFreq = 0.0f, PulseSpeed = 3.4f, MachRingFrequency = 1.65f,
                    MaxRangeMeters = 1650f,
                    MuzzleXNorm = 0.20f, MuzzleYNorm = -0.08f, MuzzleZNorm = 0.68f
                },
                new PlayableShipLaserStyle
                {
                    ShipId = "ship_archon_singularity_leviathan",
                    StyleCode = "SGL_ABYSSAL_HELIX",
                    Pattern = ShipPrimaryLaserPattern.HarmonicHelix,
                    CoreR = 0.92f, CoreG = 0.84f, CoreB = 1.00f, CoreIntensity = 7.4f,
                    PrimaryR = 0.48f, PrimaryG = 0.12f, PrimaryB = 0.92f, PrimaryIntensity = 4.1f,
                    SecondaryR = 0.96f, SecondaryG = 0.10f, SecondaryB = 0.44f, SecondaryIntensity = 2.7f,
                    ArcR = 0.76f, ArcG = 0.22f, ArcB = 1.00f,
                    CritR = 1.00f, CritG = 0.68f, CritB = 0.24f,
                    MuzzleFlareScale = 0.68f,
                    CoreWidth = 0.62f, SheathWidth = 2.55f, ArcWidth = 0.80f, ArcRadius = 2.05f, BridgeArcWidth = 0.46f,
                    BeamSharpness = 13.0f, Turbulence = 0.40f, NoiseScrollSpeed = -46.0f, InternalArcStrength = 3.35f,
                    SegmentFreq = 0.0f, HelixFreq = 0.34f, PulseSpeed = 4.4f, MachRingFrequency = 1.90f,
                    MaxRangeMeters = 1650f,
                    MuzzleXNorm = 0.22f, MuzzleYNorm = -0.08f, MuzzleZNorm = 0.70f
                },
                new PlayableShipLaserStyle
                {
                    ShipId = "ship_archon_world_eater",
                    StyleCode = "AWE_VOLTAIC_CATACLYSM",
                    Pattern = ShipPrimaryLaserPattern.VoltaicChainStorm,
                    CoreR = 1.00f, CoreG = 0.88f, CoreB = 0.86f, CoreIntensity = 7.7f,
                    PrimaryR = 1.00f, PrimaryG = 0.18f, PrimaryB = 0.48f, PrimaryIntensity = 4.4f,
                    SecondaryR = 0.46f, SecondaryG = 0.16f, SecondaryB = 0.90f, SecondaryIntensity = 2.8f,
                    ArcR = 1.00f, ArcG = 0.32f, ArcB = 0.72f,
                    CritR = 1.00f, CritG = 0.82f, CritB = 0.30f,
                    MuzzleFlareScale = 0.75f,
                    CoreWidth = 0.86f, SheathWidth = 3.15f, ArcWidth = 0.90f, ArcRadius = 2.25f, BridgeArcWidth = 0.64f,
                    BeamSharpness = 10.0f, Turbulence = 0.44f, NoiseScrollSpeed = 58.0f, InternalArcStrength = 3.6f,
                    SegmentFreq = 0.0f, HelixFreq = 0.0f, PulseSpeed = 5.8f, MachRingFrequency = 2.25f,
                    MaxRangeMeters = 1800f,
                    MuzzleXNorm = 0.28f, MuzzleYNorm = 0.14f, MuzzleZNorm = 0.78f
                }
            };
        }
    }
}
