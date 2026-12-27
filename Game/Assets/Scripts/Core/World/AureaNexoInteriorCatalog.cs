using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace PlanetDiscover.Core.World
{
    /// <summary>
    /// Especificação imutável de um interior 3D de Áurea-Nexo hospedado em Pocket Room isolada.
    /// 100% C# puro (zero <c>UnityEngine</c>); medidas iniciais estimadas para posterior
    /// sincronização com os arquivos <c>meta_*.json</c> gerados pelos pipelines 3D.
    /// </summary>
    public sealed class AureaNexoInteriorSpec
    {
        public string InteriorId { get; }
        public string AssetFileName { get; }
        public string DisplayNamePt { get; }
        public string DisplayNameEn { get; }
        public string DistrictBannerPt { get; }
        public string DistrictBannerEn { get; }
        public string EntryDoorSlotId { get; }
        public string ParentInteriorId { get; }
        public string LinkedInteriorId { get; }
        public AureaNexoStationKind PrimaryStationKind { get; }
        public string HostNpcAssetFileName { get; }
        public string HostNpcSlotId { get; }
        public string ConsoleAssetPath { get; }
        public string ConsolePromptPt { get; }
        public string ConsolePromptEn { get; }
        public int PocketSlotIndex { get; }

        public float WalkMinX { get; }
        public float WalkMaxX { get; }
        public float WalkMinZ { get; }
        public float WalkMaxZ { get; }
        public float FloorY { get; }
        public float CeilingY { get; }

        public float EntrySpawnX { get; }
        public float EntrySpawnY { get; }
        public float EntrySpawnZ { get; }
        public float EntrySpawnYaw { get; }

        public float ExitDoorX { get; }
        public float ExitDoorZ { get; }
        public float ExitDoorYaw { get; }

        public float NpcPosX { get; }
        public float NpcPosZ { get; }
        public float NpcYaw { get; }

        public float ConsolePosX { get; }
        public float ConsolePosZ { get; }
        public float ConsoleYaw { get; }

        public float SecondaryPortalX { get; }
        public float SecondaryPortalZ { get; }
        public float SecondaryPortalYaw { get; }

        public float AmbientR { get; }
        public float AmbientG { get; }
        public float AmbientB { get; }
        public float AmbientIntensity { get; }

        public float KeyLightR { get; }
        public float KeyLightG { get; }
        public float KeyLightB { get; }
        public float KeyLightIntensity { get; }
        public float KeyLightRange { get; }
        public float SunMultiplier { get; }

        public float CameraMinDist { get; }
        public float CameraMaxDist { get; }
        public float CameraDefaultDist { get; }

        public bool HasSecondaryDockConsoles { get; }

        public AureaNexoInteriorSpec(
            string interiorId,
            string displayNamePt,
            string displayNameEn,
            string districtBannerPt,
            string districtBannerEn,
            string entryDoorSlotId,
            string parentInteriorId,
            string linkedInteriorId,
            AureaNexoStationKind primaryStationKind,
            string hostNpcAssetFileName,
            string hostNpcSlotId,
            string consoleAssetPath,
            string consolePromptPt,
            string consolePromptEn,
            int pocketSlotIndex,
            float walkMinX,
            float walkMaxX,
            float walkMinZ,
            float walkMaxZ,
            float floorY,
            float ceilingY,
            float entrySpawnX,
            float entrySpawnY,
            float entrySpawnZ,
            float entrySpawnYaw,
            float exitDoorX,
            float exitDoorZ,
            float exitDoorYaw,
            float npcPosX,
            float npcPosZ,
            float npcYaw,
            float consolePosX,
            float consolePosZ,
            float consoleYaw,
            float secondaryPortalX,
            float secondaryPortalZ,
            float secondaryPortalYaw,
            float ambientR,
            float ambientG,
            float ambientB,
            float ambientIntensity,
            float keyLightR,
            float keyLightG,
            float keyLightB,
            float keyLightIntensity,
            float keyLightRange,
            float sunMultiplier,
            float cameraMinDist,
            float cameraMaxDist,
            float cameraDefaultDist,
            bool hasSecondaryDockConsoles)
        {
            InteriorId = interiorId ?? throw new ArgumentNullException(nameof(interiorId));
            AssetFileName = "interior_" + InteriorId;
            DisplayNamePt = displayNamePt ?? "";
            DisplayNameEn = displayNameEn ?? "";
            DistrictBannerPt = districtBannerPt ?? "";
            DistrictBannerEn = districtBannerEn ?? "";
            EntryDoorSlotId = entryDoorSlotId ?? "";
            ParentInteriorId = parentInteriorId ?? "";
            LinkedInteriorId = linkedInteriorId ?? "";
            PrimaryStationKind = primaryStationKind;
            HostNpcAssetFileName = hostNpcAssetFileName ?? "";
            HostNpcSlotId = hostNpcSlotId ?? "";
            ConsoleAssetPath = consoleAssetPath ?? "";
            ConsolePromptPt = consolePromptPt ?? "";
            ConsolePromptEn = consolePromptEn ?? "";
            PocketSlotIndex = pocketSlotIndex;
            WalkMinX = walkMinX;
            WalkMaxX = walkMaxX;
            WalkMinZ = walkMinZ;
            WalkMaxZ = walkMaxZ;
            FloorY = floorY;
            CeilingY = ceilingY;
            EntrySpawnX = entrySpawnX;
            EntrySpawnY = entrySpawnY;
            EntrySpawnZ = entrySpawnZ;
            EntrySpawnYaw = entrySpawnYaw;
            ExitDoorX = exitDoorX;
            ExitDoorZ = exitDoorZ;
            ExitDoorYaw = exitDoorYaw;
            NpcPosX = npcPosX;
            NpcPosZ = npcPosZ;
            NpcYaw = npcYaw;
            ConsolePosX = consolePosX;
            ConsolePosZ = consolePosZ;
            ConsoleYaw = consoleYaw;
            SecondaryPortalX = secondaryPortalX;
            SecondaryPortalZ = secondaryPortalZ;
            SecondaryPortalYaw = secondaryPortalYaw;
            AmbientR = ambientR;
            AmbientG = ambientG;
            AmbientB = ambientB;
            AmbientIntensity = ambientIntensity;
            KeyLightR = keyLightR;
            KeyLightG = keyLightG;
            KeyLightB = keyLightB;
            KeyLightIntensity = keyLightIntensity;
            KeyLightRange = keyLightRange;
            SunMultiplier = sunMultiplier;
            CameraMinDist = cameraMinDist;
            CameraMaxDist = cameraMaxDist;
            CameraDefaultDist = cameraDefaultDist;
            HasSecondaryDockConsoles = hasSecondaryDockConsoles;
        }
    }

    /// <summary>
    /// Catálogo oficial dos 13 interiores 3D reais da capital estelar Áurea-Nexo.
    /// Cada sala ocupa uma Pocket Room exclusiva ao longo do eixo +X a partir de <see cref="PocketBaseX"/>.
    /// </summary>
    public static class AureaNexoInteriorCatalog
    {
        public const float PocketBaseX = 3200f;
        public const float PocketSpacingX = 200f;

        private static readonly ReadOnlyCollection<AureaNexoInteriorSpec> Specs;
        private static readonly Dictionary<string, AureaNexoInteriorSpec> ById;
        private static readonly Dictionary<string, AureaNexoInteriorSpec> ByEntryDoorSlotId;

        static AureaNexoInteriorCatalog()
        {
            var list = BuildSpecs();
            Specs = list.AsReadOnly();
            ById = new Dictionary<string, AureaNexoInteriorSpec>(list.Count, StringComparer.OrdinalIgnoreCase);
            ByEntryDoorSlotId = new Dictionary<string, AureaNexoInteriorSpec>(list.Count, StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < list.Count; i++)
            {
                var spec = list[i];
                ById[spec.InteriorId] = spec;
                if (!string.IsNullOrEmpty(spec.EntryDoorSlotId))
                    ByEntryDoorSlotId[spec.EntryDoorSlotId] = spec;
            }
        }

        public static IReadOnlyList<AureaNexoInteriorSpec> GetAll() => Specs;

        public static bool TryGetById(string interiorId, out AureaNexoInteriorSpec spec)
        {
            if (string.IsNullOrEmpty(interiorId))
            {
                spec = null;
                return false;
            }
            return ById.TryGetValue(interiorId, out spec);
        }

        public static bool TryGetByEntryDoorSlotId(string slotId, out AureaNexoInteriorSpec spec)
        {
            if (string.IsNullOrEmpty(slotId))
            {
                spec = null;
                return false;
            }
            return ByEntryDoorSlotId.TryGetValue(slotId, out spec);
        }

        public static float GetPocketOriginX(AureaNexoInteriorSpec spec)
        {
            if (spec == null) throw new ArgumentNullException(nameof(spec));
            return PocketBaseX + spec.PocketSlotIndex * PocketSpacingX;
        }

        public static bool SampleInteriorWalkable(AureaNexoInteriorSpec spec, float localX, float localZ, out float floorY)
        {
            if (spec == null)
            {
                floorY = 0f;
                return false;
            }

            if (localX >= spec.WalkMinX && localX <= spec.WalkMaxX
                && localZ >= spec.WalkMinZ && localZ <= spec.WalkMaxZ)
            {
                floorY = spec.FloorY;
                return true;
            }

            floorY = 0f;
            return false;
        }

        public static void ClampInteriorLocal(AureaNexoInteriorSpec spec, ref float localX, ref float localZ, float margin = 0.65f)
        {
            if (spec == null) return;

            float m = margin < 0f ? 0f : margin;
            float minX = spec.WalkMinX + m;
            float maxX = spec.WalkMaxX - m;
            if (minX > maxX)
            {
                float midX = 0.5f * (spec.WalkMinX + spec.WalkMaxX);
                minX = midX;
                maxX = midX;
            }

            float minZ = spec.WalkMinZ + m;
            float maxZ = spec.WalkMaxZ - m;
            if (minZ > maxZ)
            {
                float midZ = 0.5f * (spec.WalkMinZ + spec.WalkMaxZ);
                minZ = midZ;
                maxZ = midZ;
            }

            if (float.IsNaN(localX)) localX = 0.5f * (minX + maxX);
            else if (localX < minX) localX = minX;
            else if (localX > maxX) localX = maxX;

            if (float.IsNaN(localZ)) localZ = 0.5f * (minZ + maxZ);
            else if (localZ < minZ) localZ = minZ;
            else if (localZ > maxZ) localZ = maxZ;
        }

        private static List<AureaNexoInteriorSpec> BuildSpecs()
        {
            return new List<AureaNexoInteriorSpec>(13)
            {
                // 0. Chancelaria de Clãs (12.50 x 6.09 x 39.78m) — obsidiana / rubi-esmeralda-ouro
                new AureaNexoInteriorSpec(
                    interiorId: "chancelaria_clas",
                    displayNamePt: "Chancelaria de Clãs",
                    displayNameEn: "Clan Chancellery",
                    districtBannerPt: "Chancelaria de Clãs · Cidadela do Conclave",
                    districtBannerEn: "Clan Chancellery · Conclave Citadel",
                    entryDoorSlotId: "Door_Entrance_Clan_Chancellery",
                    parentInteriorId: "",
                    linkedInteriorId: "",
                    primaryStationKind: AureaNexoStationKind.ClanCitadelHall,
                    hostNpcAssetFileName: "npc_aurea_arauto_valerius",
                    hostNpcSlotId: "Npc_Clan_Herald",
                    consoleAssetPath: "Tech/tech_quantum_vault_terminal",
                    consolePromptPt: "Terminal da Chancelaria · Gerenciar Clãs",
                    consolePromptEn: "Chancellery Terminal · Manage Clans",
                    pocketSlotIndex: 0,
                    walkMinX: -4.6f, walkMaxX: 4.6f, walkMinZ: -18.5f, walkMaxZ: 16.0f,
                    floorY: 0f, ceilingY: 5.607f,
                    entrySpawnX: 0f, entrySpawnY: 0f, entrySpawnZ: -16.2f, entrySpawnYaw: 0f,
                    exitDoorX: 0f, exitDoorZ: -18.5f, exitDoorYaw: 0f,
                    npcPosX: 2.0f, npcPosZ: 9.5f, npcYaw: 195f,
                    consolePosX: -2.2f, consolePosZ: 11.0f, consoleYaw: 165f,
                    secondaryPortalX: 0f, secondaryPortalZ: 0f, secondaryPortalYaw: 0f,
                    ambientR: 0.24f, ambientG: 0.19f, ambientB: 0.22f, ambientIntensity: 0.65f,
                    keyLightR: 0.95f, keyLightG: 0.72f, keyLightB: 0.36f, keyLightIntensity: 3.2f, keyLightRange: 42f,
                    sunMultiplier: 0f,
                    cameraMinDist: 3.0f, cameraMaxDist: 10.5f, cameraDefaultDist: 7.14f,
                    hasSecondaryDockConsoles: false),

                // 1. Cidadela do Conclave (44.00 x 16.30 x 44.00m) — alabastro / safira
                new AureaNexoInteriorSpec(
                    interiorId: "cidadela_conclave",
                    displayNamePt: "Cidadela do Conclave",
                    displayNameEn: "Citadel of the Conclave",
                    districtBannerPt: "Alto Conclave · Conselho das 5 Facções",
                    districtBannerEn: "High Conclave · Council of the 5 Factions",
                    entryDoorSlotId: "Door_Entrance_Conclave_Citadel",
                    parentInteriorId: "",
                    linkedInteriorId: "",
                    primaryStationKind: AureaNexoStationKind.ConclaveDiplomacy,
                    hostNpcAssetFileName: "npc_aurea_chanceler_aurelius",
                    hostNpcSlotId: "Npc_Chancellor_Conclave",
                    consoleAssetPath: "Tech/tech_sovereign_astrolabe_monument",
                    consolePromptPt: "Astrolábio do Conclave · Diplomacia Imperial",
                    consolePromptEn: "Conclave Astrolabe · Imperial Diplomacy",
                    pocketSlotIndex: 1,
                    walkMinX: -8.6f, walkMaxX: 8.6f, walkMinZ: -20.0f, walkMaxZ: 10.5f,
                    floorY: 0f, ceilingY: 16.057f,
                    entrySpawnX: 0f, entrySpawnY: 0f, entrySpawnZ: -17.5f, entrySpawnYaw: 0f,
                    exitDoorX: 0f, exitDoorZ: -20.0f, exitDoorYaw: 0f,
                    npcPosX: 4.8f, npcPosZ: 1.5f, npcYaw: 205f,
                    consolePosX: -4.8f, consolePosZ: 2.0f, consoleYaw: 155f,
                    secondaryPortalX: 0f, secondaryPortalZ: 0f, secondaryPortalYaw: 0f,
                    ambientR: 0.56f, ambientG: 0.66f, ambientB: 0.86f, ambientIntensity: 0.85f,
                    keyLightR: 0.82f, keyLightG: 0.90f, keyLightB: 1.00f, keyLightIntensity: 3.8f, keyLightRange: 42f,
                    sunMultiplier: 0.30f,
                    cameraMinDist: 3.0f, cameraMaxDist: 9.91f, cameraDefaultDist: 6.74f,
                    hasSecondaryDockConsoles: false),

                // 2. Liceu Astral (17.94 x 7.88 x 21.75m) — índigo / dourado
                new AureaNexoInteriorSpec(
                    interiorId: "liceu_astral",
                    displayNamePt: "Liceu Astral",
                    displayNameEn: "Astral Lyceum",
                    districtBannerPt: "Liceu Astral · Arquivo Vivo & Bestiário",
                    districtBannerEn: "Astral Lyceum · Living Archive & Bestiary",
                    entryDoorSlotId: "Door_Entrance_Astral_Lyceum",
                    parentInteriorId: "",
                    linkedInteriorId: "",
                    primaryStationKind: AureaNexoStationKind.AstralLyceumCodex,
                    hostNpcAssetFileName: "npc_aurea_arquivista_selene",
                    hostNpcSlotId: "Npc_Archivist_Lyceum",
                    consoleAssetPath: "Tech/tech_lyceum_holographic_study_desk",
                    consolePromptPt: "Mesa Holográfica · Abrir Códice & Bestiário",
                    consolePromptEn: "Holographic Desk · Open Codex & Bestiary",
                    pocketSlotIndex: 2,
                    walkMinX: -5.4f, walkMaxX: 5.4f, walkMinZ: -9.8f, walkMaxZ: 5.5f,
                    floorY: 0f, ceilingY: 7.596f,
                    entrySpawnX: 0f, entrySpawnY: 0f, entrySpawnZ: -7.8f, entrySpawnYaw: 0f,
                    exitDoorX: 0f, exitDoorZ: -9.6f, exitDoorYaw: 0f,
                    npcPosX: 3.2f, npcPosZ: -2.5f, npcYaw: 205f,
                    consolePosX: -3.2f, consolePosZ: -2.5f, consoleYaw: 155f,
                    secondaryPortalX: 0f, secondaryPortalZ: 0f, secondaryPortalYaw: 0f,
                    ambientR: 0.28f, ambientG: 0.26f, ambientB: 0.56f, ambientIntensity: 0.78f,
                    keyLightR: 0.96f, keyLightG: 0.80f, keyLightB: 0.44f, keyLightIntensity: 3.4f, keyLightRange: 26f,
                    sunMultiplier: 0.18f,
                    cameraMinDist: 2.6f, cameraMaxDist: 6.5f, cameraDefaultDist: 4.42f,
                    hasSecondaryDockConsoles: false),

                // 3. Observatório (20.70 x 7.79 x 20.70m) — azul-noite cósmico
                new AureaNexoInteriorSpec(
                    interiorId: "observatorio",
                    displayNamePt: "Observatório Astral",
                    displayNameEn: "Astral Observatory",
                    districtBannerPt: "Ala do Observatório · Vista Cósmica Orbital",
                    districtBannerEn: "Observatory Wing · Cosmic Orbital View",
                    entryDoorSlotId: "Door_Entrance_Observatory_Wing",
                    parentInteriorId: "",
                    linkedInteriorId: "",
                    primaryStationKind: AureaNexoStationKind.CosmicObservatoryView,
                    hostNpcAssetFileName: "npc_aurea_erudito_observatorio",
                    hostNpcSlotId: "Npc_Lyceum_Scholar_01",
                    consoleAssetPath: "Tech/tech_astral_brass_telescope",
                    consolePromptPt: "Telescópio Astral · Contemplar Órbita",
                    consolePromptEn: "Astral Telescope · Gaze Upon Orbit",
                    pocketSlotIndex: 3,
                    walkMinX: -7.8f, walkMaxX: 7.8f, walkMinZ: -8.8f, walkMaxZ: 6.5f,
                    floorY: 0f, ceilingY: 7.516f,
                    entrySpawnX: 0f, entrySpawnY: 0f, entrySpawnZ: -7.2f, entrySpawnYaw: 0f,
                    exitDoorX: 0f, exitDoorZ: -8.8f, exitDoorYaw: 0f,
                    npcPosX: 3.2f, npcPosZ: -1.8f, npcYaw: 205f,
                    consolePosX: -3.2f, consolePosZ: -1.8f, consoleYaw: 155f,
                    secondaryPortalX: 0f, secondaryPortalZ: 0f, secondaryPortalYaw: 0f,
                    ambientR: 0.14f, ambientG: 0.22f, ambientB: 0.48f, ambientIntensity: 0.72f,
                    keyLightR: 0.52f, keyLightG: 0.78f, keyLightB: 1.00f, keyLightIntensity: 3.2f, keyLightRange: 26f,
                    sunMultiplier: 0.25f,
                    cameraMinDist: 2.6f, cameraMaxDist: 6.5f, cameraDefaultDist: 4.42f,
                    hasSecondaryDockConsoles: false),

                // 4. Câmara dos Contratos (10.31 x 8.84 x 19.43m) — âmbar-dourado / ardósia
                new AureaNexoInteriorSpec(
                    interiorId: "camara_contratos",
                    displayNamePt: "Câmara dos Contratos",
                    displayNameEn: "Chamber of Contracts",
                    districtBannerPt: "Câmara dos Contratos · Missões Imperiais",
                    districtBannerEn: "Chamber of Contracts · Imperial Bounties",
                    entryDoorSlotId: "Door_Entrance_Contracts_Chamber",
                    parentInteriorId: "",
                    linkedInteriorId: "",
                    primaryStationKind: AureaNexoStationKind.ContractsBoard,
                    hostNpcAssetFileName: "npc_aurea_magistrada_lyra",
                    hostNpcSlotId: "Npc_Magistrate_Contracts",
                    consoleAssetPath: "Tech/tech_lyceum_holographic_study_desk",
                    consolePromptPt: "Mesa de Ordens · Contratos Imperiais",
                    consolePromptEn: "Charter Desk · Imperial Contracts",
                    pocketSlotIndex: 4,
                    walkMinX: -3.9f, walkMaxX: 3.9f, walkMinZ: -9.1f, walkMaxZ: 6.2f,
                    floorY: 0f, ceilingY: 8.55f,
                    entrySpawnX: 0f, entrySpawnY: 0f, entrySpawnZ: -7.5f, entrySpawnYaw: 0f,
                    exitDoorX: 0f, exitDoorZ: -9.1f, exitDoorYaw: 0f,
                    npcPosX: -2.2f, npcPosZ: -2.4f, npcYaw: 155f,
                    consolePosX: 2.2f, consolePosZ: -2.4f, consoleYaw: 205f,
                    secondaryPortalX: 0f, secondaryPortalZ: 0f, secondaryPortalYaw: 0f,
                    ambientR: 0.30f, ambientG: 0.29f, ambientB: 0.34f, ambientIntensity: 0.72f,
                    keyLightR: 0.98f, keyLightG: 0.74f, keyLightB: 0.34f, keyLightIntensity: 3.3f, keyLightRange: 24f,
                    sunMultiplier: 0f,
                    cameraMinDist: 2.6f, cameraMaxDist: 6.5f, cameraDefaultDist: 4.42f,
                    hasSecondaryDockConsoles: false),

                // 5. Bolsa Prismática (21.61 x 7.66 x 25.65m) — bronze / prisma
                new AureaNexoInteriorSpec(
                    interiorId: "bolsa_prismatica",
                    displayNamePt: "Bolsa Prismática",
                    displayNameEn: "Prismatic Exchange",
                    districtBannerPt: "Bolsa Prismática · Cotações Galácticas (SOB)",
                    districtBannerEn: "Prismatic Exchange · Galactic Quotes (SOB)",
                    entryDoorSlotId: "Door_Entrance_Prismatic_Exchange",
                    parentInteriorId: "",
                    linkedInteriorId: "",
                    primaryStationKind: AureaNexoStationKind.PrismaticExchangeMarket,
                    hostNpcAssetFileName: "npc_aurea_corretor_valen",
                    hostNpcSlotId: "Npc_MasterBroker_Exchange",
                    consoleAssetPath: "Tech/tech_prismatic_exchange_holo_pillar",
                    consolePromptPt: "Pilar Prismático · Cotações ao Vivo (SOB)",
                    consolePromptEn: "Prismatic Pillar · Live SOB Quotes",
                    pocketSlotIndex: 5,
                    walkMinX: -9.2f, walkMaxX: 9.2f, walkMinZ: -10.2f, walkMaxZ: 9.8f,
                    floorY: 0f, ceilingY: 7.443f,
                    entrySpawnX: 0f, entrySpawnY: 0f, entrySpawnZ: -8.6f, entrySpawnYaw: 0f,
                    exitDoorX: 0f, exitDoorZ: -10.2f, exitDoorYaw: 0f,
                    npcPosX: -3.6f, npcPosZ: 1.8f, npcYaw: 155f,
                    consolePosX: 3.6f, consolePosZ: 1.8f, consoleYaw: 205f,
                    secondaryPortalX: 0f, secondaryPortalZ: 0f, secondaryPortalYaw: 0f,
                    ambientR: 0.38f, ambientG: 0.34f, ambientB: 0.42f, ambientIntensity: 0.80f,
                    keyLightR: 0.98f, keyLightG: 0.72f, keyLightB: 0.42f, keyLightIntensity: 3.6f, keyLightRange: 32f,
                    sunMultiplier: 0.20f,
                    cameraMinDist: 2.6f, cameraMaxDist: 6.5f, cameraDefaultDist: 4.42f,
                    hasSecondaryDockConsoles: false),

                // 6. Banco Quântico (12.01 x 7.63 x 21.16m) — ouro / ciano metálico
                new AureaNexoInteriorSpec(
                    interiorId: "banco_quantico",
                    displayNamePt: "Banco Quântico",
                    displayNameEn: "Quantum Bank",
                    districtBannerPt: "Banco Quântico · Câmbio de Recursos & Cofre",
                    districtBannerEn: "Quantum Bank · Resource Exchange & Vault",
                    entryDoorSlotId: "Door_Entrance_Quantum_Bank",
                    parentInteriorId: "",
                    linkedInteriorId: "",
                    primaryStationKind: AureaNexoStationKind.QuantumBankExchange,
                    hostNpcAssetFileName: "npc_aurea_magister_orion",
                    hostNpcSlotId: "Npc_Bank_Magister_NE",
                    consoleAssetPath: "Tech/tech_quantum_vault_terminal",
                    consolePromptPt: "Terminal do Cofre · Câmbio Quântico",
                    consolePromptEn: "Vault Terminal · Quantum Exchange",
                    pocketSlotIndex: 6,
                    walkMinX: -3.9f, walkMaxX: 3.9f, walkMinZ: -9.6f, walkMaxZ: 7.8f,
                    floorY: 0f, ceilingY: 7.371f,
                    entrySpawnX: 0f, entrySpawnY: 0f, entrySpawnZ: -8.0f, entrySpawnYaw: 0f,
                    exitDoorX: 0f, exitDoorZ: -9.6f, exitDoorYaw: 0f,
                    npcPosX: -2.0f, npcPosZ: 4.5f, npcYaw: 165f,
                    consolePosX: 2.0f, consolePosZ: 4.5f, consoleYaw: 195f,
                    secondaryPortalX: 0f, secondaryPortalZ: 0f, secondaryPortalYaw: 0f,
                    ambientR: 0.24f, ambientG: 0.36f, ambientB: 0.44f, ambientIntensity: 0.75f,
                    keyLightR: 0.96f, keyLightG: 0.82f, keyLightB: 0.42f, keyLightIntensity: 3.5f, keyLightRange: 26f,
                    sunMultiplier: 0f,
                    cameraMinDist: 2.6f, cameraMaxDist: 6.5f, cameraDefaultDist: 4.42f,
                    hasSecondaryDockConsoles: false),

                // 7. Botica Cósmica (20.00 x 7.54 x 24.00m) — violeta / esmeralda
                new AureaNexoInteriorSpec(
                    interiorId: "botica_cosmica",
                    displayNamePt: "Botica Cósmica",
                    displayNameEn: "Cosmic Apothecary",
                    districtBannerPt: "Botica Cósmica · Poções, Bebidas & Relíquias",
                    districtBannerEn: "Cosmic Apothecary · Potions, Drinks & Relics",
                    entryDoorSlotId: "Door_Entrance_Cosmic_Apothecary",
                    parentInteriorId: "",
                    linkedInteriorId: "",
                    primaryStationKind: AureaNexoStationKind.CosmicApothecary,
                    hostNpcAssetFileName: "npc_aurea_alquimista_lyria",
                    hostNpcSlotId: "Npc_Apothecary_Alchemist_NW",
                    consoleAssetPath: "Tech/tech_apothecary_aether_cauldron",
                    consolePromptPt: "Caldeirão de Éter · Poções & Elixires",
                    consolePromptEn: "Aether Cauldron · Potions & Elixirs",
                    pocketSlotIndex: 7,
                    walkMinX: -5.2f, walkMaxX: 5.2f, walkMinZ: -10.8f, walkMaxZ: 9.8f,
                    floorY: 0f, ceilingY: 7.268f,
                    entrySpawnX: 0f, entrySpawnY: 0f, entrySpawnZ: -8.8f, entrySpawnYaw: 0f,
                    exitDoorX: 0f, exitDoorZ: -10.6f, exitDoorYaw: 0f,
                    npcPosX: -2.6f, npcPosZ: 1.2f, npcYaw: 155f,
                    consolePosX: 2.6f, consolePosZ: 1.2f, consoleYaw: 205f,
                    secondaryPortalX: 0f, secondaryPortalZ: 0f, secondaryPortalYaw: 0f,
                    ambientR: 0.32f, ambientG: 0.24f, ambientB: 0.48f, ambientIntensity: 0.78f,
                    keyLightR: 0.30f, keyLightG: 0.92f, keyLightB: 0.66f, keyLightIntensity: 3.3f, keyLightRange: 28f,
                    sunMultiplier: 0.15f,
                    cameraMinDist: 2.6f, cameraMaxDist: 6.7f, cameraDefaultDist: 4.56f,
                    hasSecondaryDockConsoles: false),

                // 8. Grande Empório (38.44 x 17.97 x 28.73m) — travertino / ouro-mel
                new AureaNexoInteriorSpec(
                    interiorId: "grande_emporio",
                    displayNamePt: "Grande Empório",
                    displayNameEn: "Grand Emporium",
                    districtBannerPt: "Grande Empório · Loja Imperial de Equipamentos",
                    districtBannerEn: "Grand Emporium · Imperial Gear & Shop",
                    entryDoorSlotId: "Door_Entrance_Grand_Emporium",
                    parentInteriorId: "",
                    linkedInteriorId: "",
                    primaryStationKind: AureaNexoStationKind.GrandEmporiumShop,
                    hostNpcAssetFileName: "npc_aurea_mercador_emporio",
                    hostNpcSlotId: "Npc_Plaza_Merchant_W",
                    consoleAssetPath: "Tech/tech_prismatic_exchange_holo_pillar",
                    consolePromptPt: "Balcão Imperial · Loja de Equipamentos",
                    consolePromptEn: "Imperial Counter · Equipment Shop",
                    pocketSlotIndex: 8,
                    walkMinX: -5.2f, walkMaxX: 5.2f, walkMinZ: -12.1f, walkMaxZ: 7.2f,
                    floorY: 0f, ceilingY: 17.457f,
                    entrySpawnX: 0f, entrySpawnY: 0f, entrySpawnZ: -10.5f, entrySpawnYaw: 0f,
                    exitDoorX: 0f, exitDoorZ: -12.1f, exitDoorYaw: 0f,
                    npcPosX: -2.8f, npcPosZ: 5.8f, npcYaw: 160f,
                    consolePosX: 2.8f, consolePosZ: 5.8f, consoleYaw: 200f,
                    secondaryPortalX: 0f, secondaryPortalZ: 0f, secondaryPortalYaw: 0f,
                    ambientR: 0.56f, ambientG: 0.48f, ambientB: 0.36f, ambientIntensity: 0.82f,
                    keyLightR: 1.00f, keyLightG: 0.82f, keyLightB: 0.50f, keyLightIntensity: 3.6f, keyLightRange: 28f,
                    sunMultiplier: 0.22f,
                    cameraMinDist: 2.6f, cameraMaxDist: 6.5f, cameraDefaultDist: 4.42f,
                    hasSecondaryDockConsoles: false),

                // 9. Taverna & Galé Imperial (14.63 x 6.15 x 30.32m) — âmbar quente — ligada às Termas
                new AureaNexoInteriorSpec(
                    interiorId: "taverna_gale",
                    displayNamePt: "Taverna & Galé Imperial",
                    displayNameEn: "Imperial Tavern & Galley",
                    districtBannerPt: "Taverna & Galé Imperial · Cozinha & Descanso",
                    districtBannerEn: "Imperial Tavern & Galley · Kitchen & Rest",
                    entryDoorSlotId: "Door_Entrance_Imperial_Tavern",
                    parentInteriorId: "",
                    linkedInteriorId: "termas_imperiais",
                    primaryStationKind: AureaNexoStationKind.ImperialTavernKitchen,
                    hostNpcAssetFileName: "npc_aurea_mestre_cuca_thalor",
                    hostNpcSlotId: "Npc_Tavern_Master_SW",
                    consoleAssetPath: "Tech/tech_apothecary_aether_cauldron",
                    consolePromptPt: "Cozinha Cósmica · Banquetes & Descanso",
                    consolePromptEn: "Cosmic Kitchen · Banquets & Rest",
                    pocketSlotIndex: 9,
                    walkMinX: -5.6f, walkMaxX: 5.6f, walkMinZ: -13.9f, walkMaxZ: 8.8f,
                    floorY: 0f, ceilingY: 5.6f,
                    entrySpawnX: 0f, entrySpawnY: 0f, entrySpawnZ: -11.6f, entrySpawnYaw: 0f,
                    exitDoorX: 0f, exitDoorZ: -13.9f, exitDoorYaw: 0f,
                    npcPosX: 0f, npcPosZ: 8.2f, npcYaw: 180f,
                    consolePosX: 2.6f, consolePosZ: 7.6f, consoleYaw: 205f,
                    secondaryPortalX: -4.0f, secondaryPortalZ: 7.8f, secondaryPortalYaw: 180f,
                    ambientR: 0.48f, ambientG: 0.30f, ambientB: 0.16f, ambientIntensity: 0.80f,
                    keyLightR: 1.00f, keyLightG: 0.66f, keyLightB: 0.28f, keyLightIntensity: 3.5f, keyLightRange: 30f,
                    sunMultiplier: 0f,
                    cameraMinDist: 2.6f, cameraMaxDist: 7.38f, cameraDefaultDist: 5.02f,
                    hasSecondaryDockConsoles: false),

                // 10. Forja Hidrelétrica Aether (14.79 x 10.44 x 18.34m) — azul-aço + fogo laranja
                new AureaNexoInteriorSpec(
                    interiorId: "forja_aether",
                    displayNamePt: "Forja Hidrelétrica Aether",
                    displayNameEn: "Hydro-Aether Forge",
                    districtBannerPt: "Forja Aether · Armas, Aprimoramento & Gemas",
                    districtBannerEn: "Aether Forge · Weapons, Enhancement & Gems",
                    entryDoorSlotId: "Door_Entrance_Aether_Forge",
                    parentInteriorId: "",
                    linkedInteriorId: "",
                    primaryStationKind: AureaNexoStationKind.ImperialForgeWorkshop,
                    hostNpcAssetFileName: "npc_aurea_artifice_solon",
                    hostNpcSlotId: "Npc_Forge_Artificer_SE",
                    consoleAssetPath: "Tech/tech_crystal_energy_cargo_container",
                    consolePromptPt: "Bigorna Aether · Forjar & Fundir Gemas",
                    consolePromptEn: "Aether Anvil · Forge & Fuse Gems",
                    pocketSlotIndex: 10,
                    walkMinX: -4.6f, walkMaxX: 4.6f, walkMinZ: -8.4f, walkMaxZ: 6.0f,
                    floorY: 0f, ceilingY: 9.8f,
                    entrySpawnX: 0f, entrySpawnY: 0f, entrySpawnZ: -6.4f, entrySpawnYaw: 0f,
                    exitDoorX: 0f, exitDoorZ: -8.4f, exitDoorYaw: 0f,
                    npcPosX: -2.2f, npcPosZ: 4.4f, npcYaw: 160f,
                    consolePosX: 2.2f, consolePosZ: 4.4f, consoleYaw: 200f,
                    secondaryPortalX: 0f, secondaryPortalZ: 0f, secondaryPortalYaw: 0f,
                    ambientR: 0.24f, ambientG: 0.30f, ambientB: 0.42f, ambientIntensity: 0.72f,
                    keyLightR: 1.00f, keyLightG: 0.48f, keyLightB: 0.16f, keyLightIntensity: 3.9f, keyLightRange: 26f,
                    sunMultiplier: 0f,
                    cameraMinDist: 2.6f, cameraMaxDist: 6.5f, cameraDefaultDist: 4.42f,
                    hasSecondaryDockConsoles: false),

                // 11. Termas Imperiais (17.00 x 5.23 x 18.00m) — turquesa / lavanda — sub-sala da Taverna
                new AureaNexoInteriorSpec(
                    interiorId: "termas_imperiais",
                    displayNamePt: "Termas Imperiais",
                    displayNameEn: "Imperial Baths",
                    districtBannerPt: "Termas Imperiais · Descanso & Águas Termais",
                    districtBannerEn: "Imperial Baths · Rest & Thermal Springs",
                    entryDoorSlotId: "",
                    parentInteriorId: "taverna_gale",
                    linkedInteriorId: "",
                    primaryStationKind: AureaNexoStationKind.ImperialTavernKitchen,
                    hostNpcAssetFileName: "npc_cosmic_imperial_scholar",
                    hostNpcSlotId: "Npc_Plaza_Guide_E",
                    consoleAssetPath: "Tech/tech_astral_fast_travel_beacon",
                    consolePromptPt: "Fonte Termal · Restaurar Equipe (HP/MP)",
                    consolePromptEn: "Thermal Spring · Restore Squad (HP/MP)",
                    pocketSlotIndex: 11,
                    walkMinX: -6.8f, walkMaxX: 6.8f, walkMinZ: -7.8f, walkMaxZ: 7.4f,
                    floorY: 0f, ceilingY: 8.4f,
                    entrySpawnX: 0f, entrySpawnY: 0f, entrySpawnZ: -6.2f, entrySpawnYaw: 0f,
                    exitDoorX: 0f, exitDoorZ: -7.8f, exitDoorYaw: 0f,
                    npcPosX: -3.6f, npcPosZ: 2.2f, npcYaw: 150f,
                    consolePosX: 3.6f, consolePosZ: 2.2f, consoleYaw: 210f,
                    secondaryPortalX: 0f, secondaryPortalZ: -7.8f, secondaryPortalYaw: 0f,
                    ambientR: 0.28f, ambientG: 0.56f, ambientB: 0.62f, ambientIntensity: 0.84f,
                    keyLightR: 0.68f, keyLightG: 0.58f, keyLightB: 0.96f, keyLightIntensity: 3.4f, keyLightRange: 26f,
                    sunMultiplier: 0.35f,
                    cameraMinDist: 2.6f, cameraMaxDist: 6.5f, cameraDefaultDist: 4.42f,
                    hasSecondaryDockConsoles: false),

                // 12. Terminal das Docas (24.21 x 23.37 x 35.66m) — titânio / ciano
                new AureaNexoInteriorSpec(
                    interiorId: "terminal_docas",
                    displayNamePt: "Terminal das Docas Imperiais",
                    displayNameEn: "Imperial Docks Terminal",
                    districtBannerPt: "Terminal das Docas · Embarque & Estaleiro",
                    districtBannerEn: "Docks Terminal · Launch & Shipyard",
                    entryDoorSlotId: "Door_Dock_Launch_Space",
                    parentInteriorId: "",
                    linkedInteriorId: "",
                    primaryStationKind: AureaNexoStationKind.ImperialDocksLaunchSpace,
                    hostNpcAssetFileName: "npc_aurea_almirante_kora",
                    hostNpcSlotId: "Npc_DockAdmiral_Starport",
                    consoleAssetPath: "Architecture/door_cosmic_portal_arch",
                    consolePromptPt: "Portal de Embarque · Decolar ao Espaço 3D",
                    consolePromptEn: "Launch Gate · Depart to 3D Space",
                    pocketSlotIndex: 12,
                    walkMinX: -7.2f, walkMaxX: 7.2f, walkMinZ: -14.8f, walkMaxZ: 13.6f,
                    floorY: 0f, ceilingY: 13.8f,
                    entrySpawnX: 0f, entrySpawnY: 0f, entrySpawnZ: -12.6f, entrySpawnYaw: 0f,
                    exitDoorX: 0f, exitDoorZ: -14.8f, exitDoorYaw: 0f,
                    npcPosX: 0f, npcPosZ: 9.6f, npcYaw: 180f,
                    consolePosX: -3.6f, consolePosZ: 8.2f, consoleYaw: 155f,
                    secondaryPortalX: 0f, secondaryPortalZ: 0f, secondaryPortalYaw: 0f,
                    ambientR: 0.30f, ambientG: 0.40f, ambientB: 0.50f, ambientIntensity: 0.78f,
                    keyLightR: 0.36f, keyLightG: 0.88f, keyLightB: 1.00f, keyLightIntensity: 3.7f, keyLightRange: 38f,
                    sunMultiplier: 0.28f,
                    cameraMinDist: 3.0f, cameraMaxDist: 9.23f, cameraDefaultDist: 6.28f,
                    hasSecondaryDockConsoles: true),
            };
        }
    }
}
