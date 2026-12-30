using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.World
{
    public enum AureaNexoCitizenState
    {
        Walking = 0,
        IdleLookAround = 1,
        ApproachingChat = 2,
        Conversing = 3,
        PlayJog = 4
    }

    public sealed class AureaNexoCitizenArchetype
    {
        public string AssetFileName = "";
        public string DisplayNamePt = "";
        public string DisplayNameEn = "";
        public bool IsChild;
        public float HeightMeters = 1.73f;
        public float BodyRadiusMeters = 0.36f;
        public float WalkSpeedMin = 1.20f;
        public float WalkSpeedMax = 1.48f;
        public float JogSpeedMin = 2.15f;
        public float JogSpeedMax = 2.65f;
        public float ArmSwingScale = 1.0f;
        public float ArmRestDropDeg = 12.0f;
        public string ResourcePath => $"Models/AureaNexo/NPCs/{AssetFileName}";
    }

    public sealed class AureaNexoCrowdWaypoint
    {
        public int Id;
        public float X;
        public float Z;
        public float Y;
        public bool AllowChatPause;
        public readonly List<int> Neighbors = new List<int>(4);
    }

    public sealed class AureaNexoChatSpot
    {
        public string SpotId = "";
        public float Ax;
        public float Az;
        public float Bx;
        public float Bz;
        public float FloorY;
        public AureaNexoDistrict District;
    }

    public sealed class AureaNexoCitizenSpawnSpec
    {
        public string CitizenId = "";
        public int ArchetypeIndex;
        public int StartWaypointId;
        public float StartX;
        public float StartZ;
        public float StartYawDeg;
        public string InitialChatSpotId = "";
        public bool InitialChatRoleA;
        public int InitialChatPartnerIndex = -1;
        public float PhaseSeed;
        public float ScaleJitter = 1.0f;
        public bool PrefersPlazaInner;
    }

    public sealed class AureaNexoCitizenAgent
    {
        public int Index;
        public AureaNexoCitizenSpawnSpec Spec;
        public AureaNexoCitizenArchetype Archetype;

        public float X;
        public float Y;
        public float Z;
        public float VelX;
        public float VelZ;
        public float VerticalVelocity;
        public float YawDeg;
        public float Speed;
        public float CurrentMoveSpeed;
        public float BaseWalkSpeed;
        public float WalkCyclePhase;

        public AureaNexoCitizenState State;
        public float StateTimer;
        public float StateDuration;
        public int CurrentWaypointId;
        public int TargetWaypointId;
        public int PrevWaypointId = -1;

        public int ChatPartnerIndex = -1;
        public bool IsSpeaking;
        public float SpeakerSwitchTimer;
        public float ChatCooldown;
        public float ChatTargetX;
        public float ChatTargetZ;
        public float LookAtWorldX;
        public float LookAtWorldY;
        public float LookAtWorldZ;
        public float LookAtWeight;
        public float IdleScanAngleDeg;

        public float HeightMeters => Archetype.HeightMeters * Spec.ScaleJitter;
        public float EyeHeightMeters => HeightMeters * (Archetype.IsChild ? 0.87f : 0.90f);
    }

    /// <summary>
    /// Simulação pura em C# (zero <c>UnityEngine</c>) da multidão viva de <b>Áurea-Nexo</b>:
    /// - 9 arquétipos únicos (5 crianças alienígenas + 4 cidadãs alienígenas);
    /// - Grafo de waypoints 100% validado sobre <see cref="AureaNexoWorldData.SampleWalkableFloorY"/>;
    /// - Caminhada natural com desvio de herói/cidadãos, pausas para observar a praça, corrida alegre das crianças
    ///   e conversas espontâneas + grupos sociais fixos com alternância de quem fala e quem ouve!
    /// </summary>
    public static class AureaNexoCrowdRules
    {
        private const float Deg2Rad = (float)(Math.PI / 180.0);
        private const float Rad2Deg = (float)(180.0 / Math.PI);

        public static readonly AureaNexoCitizenArchetype[] Archetypes =
        {
            // Crianças alienígenas (0..4)
            new AureaNexoCitizenArchetype
            {
                AssetFileName = "npc_citizen_kid_nacreon",
                DisplayNamePt = "Nacreon (Criança)",
                DisplayNameEn = "Nacreon (Child)",
                IsChild = true, HeightMeters = 1.26f, BodyRadiusMeters = 0.28f,
                WalkSpeedMin = 1.08f, WalkSpeedMax = 1.32f, JogSpeedMin = 2.20f, JogSpeedMax = 2.65f,
                ArmSwingScale = 1.00f, ArmRestDropDeg = 15.0f
            },
            new AureaNexoCitizenArchetype
            {
                AssetFileName = "npc_citizen_kid_lumenari",
                DisplayNamePt = "Lumenari (Criança)",
                DisplayNameEn = "Lumenari (Child)",
                IsChild = true, HeightMeters = 1.20f, BodyRadiusMeters = 0.27f,
                WalkSpeedMin = 1.05f, WalkSpeedMax = 1.28f, JogSpeedMin = 2.15f, JogSpeedMax = 2.55f,
                ArmSwingScale = 1.00f, ArmRestDropDeg = 14.0f
            },
            new AureaNexoCitizenArchetype
            {
                AssetFileName = "npc_citizen_kid_coralix",
                DisplayNamePt = "Coralix (Criança)",
                DisplayNameEn = "Coralix (Child)",
                IsChild = true, HeightMeters = 1.28f, BodyRadiusMeters = 0.28f,
                WalkSpeedMin = 1.12f, WalkSpeedMax = 1.36f, JogSpeedMin = 2.25f, JogSpeedMax = 2.75f,
                ArmSwingScale = 0.88f, ArmRestDropDeg = 15.0f
            },
            new AureaNexoCitizenArchetype
            {
                AssetFileName = "npc_citizen_kid_veridiana",
                DisplayNamePt = "Veridiana (Criança)",
                DisplayNameEn = "Veridiana (Child)",
                IsChild = true, HeightMeters = 1.20f, BodyRadiusMeters = 0.27f,
                WalkSpeedMin = 1.04f, WalkSpeedMax = 1.26f, JogSpeedMin = 2.10f, JogSpeedMax = 2.50f,
                ArmSwingScale = 0.94f, ArmRestDropDeg = 15.0f
            },
            new AureaNexoCitizenArchetype
            {
                AssetFileName = "npc_citizen_kid_celestino",
                DisplayNamePt = "Celestino (Criança)",
                DisplayNameEn = "Celestino (Child)",
                IsChild = true, HeightMeters = 1.26f, BodyRadiusMeters = 0.28f,
                WalkSpeedMin = 1.10f, WalkSpeedMax = 1.34f, JogSpeedMin = 2.20f, JogSpeedMax = 2.65f,
                ArmSwingScale = 1.00f, ArmRestDropDeg = 15.0f
            },
            // Cidadãs adultas alienígenas (5..8)
            new AureaNexoCitizenArchetype
            {
                AssetFileName = "npc_citizen_fem_solara",
                DisplayNamePt = "Solara · Jardineira Astral",
                DisplayNameEn = "Solara · Astral Gardener",
                IsChild = false, HeightMeters = 1.72f, BodyRadiusMeters = 0.35f,
                WalkSpeedMin = 1.18f, WalkSpeedMax = 1.42f,
                ArmSwingScale = 0.78f, ArmRestDropDeg = 16.0f
            },
            new AureaNexoCitizenArchetype
            {
                AssetFileName = "npc_citizen_fem_lythra",
                DisplayNamePt = "Lythra · Musicista Harmônica",
                DisplayNameEn = "Lythra · Harmonic Musician",
                IsChild = false, HeightMeters = 1.73f, BodyRadiusMeters = 0.35f,
                WalkSpeedMin = 1.20f, WalkSpeedMax = 1.44f,
                ArmSwingScale = 0.76f, ArmRestDropDeg = 14.0f
            },
            new AureaNexoCitizenArchetype
            {
                AssetFileName = "npc_citizen_fem_nyra",
                DisplayNamePt = "Nyra · Arquiteta Orbital",
                DisplayNameEn = "Nyra · Orbital Architect",
                IsChild = false, HeightMeters = 1.74f, BodyRadiusMeters = 0.35f,
                WalkSpeedMin = 1.26f, WalkSpeedMax = 1.52f,
                ArmSwingScale = 0.84f, ArmRestDropDeg = 16.0f
            },
            new AureaNexoCitizenArchetype
            {
                AssetFileName = "npc_citizen_fem_vespera",
                DisplayNamePt = "Vespera · Emissária Cultural",
                DisplayNameEn = "Vespera · Cultural Emissary",
                IsChild = false, HeightMeters = 1.75f, BodyRadiusMeters = 0.35f,
                WalkSpeedMin = 1.22f, WalkSpeedMax = 1.48f,
                ArmSwingScale = 0.82f, ArmRestDropDeg = 15.0f
            },
        };

        public static List<AureaNexoCrowdWaypoint> BuildWaypointGraph()
        {
            var nodes = new List<AureaNexoCrowdWaypoint>(96);

            int AddNode(float x, float z, bool allowChat = true)
            {
                float y = AureaNexoWorldData.SampleWalkableFloorY(x, z, out _);
                int id = nodes.Count;
                nodes.Add(new AureaNexoCrowdWaypoint { Id = id, X = x, Z = z, Y = y, AllowChatPause = allowChat });
                return id;
            }

            void Link(int a, int b)
            {
                if (a == b || a < 0 || b < 0 || a >= nodes.Count || b >= nodes.Count) return;
                if (!nodes[a].Neighbors.Contains(b)) nodes[a].Neighbors.Add(b);
                if (!nodes[b].Neighbors.Contains(a)) nodes[b].Neighbors.Add(a);
            }

            // 1. Anel interno da Fonte Central (R = 12.2m — livre da fonte R<=8.9 e das jardineiras R=16.5!)
            int innerStart = nodes.Count;
            const int innerCount = 12;
            for (int i = 0; i < innerCount; i++)
            {
                float rad = (i * 30f) * Deg2Rad;
                AddNode(12.2f * (float)Math.Cos(rad), 12.2f * (float)Math.Sin(rad), allowChat: (i % 3 == 0));
            }
            for (int i = 0; i < innerCount; i++)
                Link(innerStart + i, innerStart + ((i + 1) % innerCount));

            // 2. Grande Passeio da Praça Central (R = 30.8m — livre dos bancos R=19.8 e postes R=24.7!)
            int plazaStart = nodes.Count;
            const int plazaCount = 16;
            for (int i = 0; i < plazaCount; i++)
            {
                float rad = (i * 22.5f) * Deg2Rad;
                AddNode(30.8f * (float)Math.Cos(rad), 30.8f * (float)Math.Sin(rad), allowChat: (i % 2 == 0));
            }
            for (int i = 0; i < plazaCount; i++)
                Link(plazaStart + i, plazaStart + ((i + 1) % plazaCount));

            // Conectores cardeais (0°, 90°, 180°, 270°) entre anel da fonte e passeio da praça
            Link(innerStart + 0, plazaStart + 0);
            Link(innerStart + 3, plazaStart + 4);
            Link(innerStart + 6, plazaStart + 8);
            // Nota: o conector sul (inner_9 -> plaza_12) é desviado ao redor do Disco de Checkpoint no final do grafo
            // para preservar os índices existentes (0..79) usados em BuildInitialSpawns().

            // 3. Anel Circular Interno sobre os canais (R = 59.5m — faixa livre 55..64m!)
            int ringStart = nodes.Count;
            const int ringCount = 24;
            for (int i = 0; i < ringCount; i++)
            {
                float rad = (i * 15f) * Deg2Rad;
                AddNode(59.5f * (float)Math.Cos(rad), 59.5f * (float)Math.Sin(rad), allowChat: (i % 3 == 0));
            }
            for (int i = 0; i < ringCount; i++)
                Link(ringStart + i, ringStart + ((i + 1) % ringCount));

            // 4. Pontes Cardeais ligando Praça Central (R=30.8) <-> Anel Interno (R=59.5) <-> Distritos Cardeais
            // Norte (+Z, 90°): plaza[4], ring[6] -> Conclave (0, 96)
            int nMid = AddNode(0f, 45f, allowChat: false);
            int nBridge = AddNode(0f, 77f, allowChat: false);
            int nPlaza = AddNode(0f, 96f, allowChat: true);
            int nWest = AddNode(-8.5f, 96.5f, allowChat: true);
            int nEast = AddNode(8.5f, 96.5f, allowChat: true);
            Link(plazaStart + 4, nMid); Link(nMid, ringStart + 6);
            Link(ringStart + 6, nBridge); Link(nBridge, nPlaza);
            Link(nPlaza, nWest); Link(nPlaza, nEast);

            // Leste (+X, 0°): plaza[0], ring[0] -> Docas & Empório (x=96..134)
            int eMid = AddNode(45f, 0f, allowChat: false);
            int eBridge = AddNode(77f, 0f, allowChat: false);
            int ePlaza = AddNode(122f, 0f, allowChat: true);
            int eNorth = AddNode(127f, 12.5f, allowChat: true);
            int eSouth = AddNode(127f, -12.5f, allowChat: true);
            Link(plazaStart + 0, eMid); Link(eMid, ringStart + 0);
            Link(ringStart + 0, eBridge); Link(eBridge, ePlaza);
            Link(ePlaza, eNorth); Link(ePlaza, eSouth);

            // Oeste (-X, 180°): plaza[8], ring[12] -> Liceu Astral (desvia do plinto central em (-118, 0))
            int wMid = AddNode(-45f, 0f, allowChat: false);
            int wBridge = AddNode(-77f, 0f, allowChat: false);
            int wPlaza = AddNode(-96f, 0f, allowChat: true);
            int wNorth = AddNode(-100f, 13f, allowChat: true);
            int wSouth = AddNode(-100f, -13f, allowChat: true);
            Link(plazaStart + 8, wMid); Link(wMid, ringStart + 12);
            Link(ringStart + 12, wBridge); Link(wBridge, wPlaza);
            Link(wPlaza, wNorth); Link(wPlaza, wSouth);

            // Sul (-Z, 270°): plaza[12], ring[18] -> Câmara dos Contratos (0, -96)
            int sMid = AddNode(0f, -45f, allowChat: false);
            int sBridge = AddNode(0f, -77f, allowChat: false);
            int sPlaza = AddNode(0f, -96f, allowChat: true);
            int sWest = AddNode(-8.5f, -103.5f, allowChat: true);
            int sEast = AddNode(8.5f, -103.5f, allowChat: true);
            Link(plazaStart + 12, sMid); Link(sMid, ringStart + 18);
            Link(ringStart + 18, sBridge); Link(sBridge, sPlaza);
            Link(sPlaza, sWest); Link(sPlaza, sEast);

            // 5. Pontes Diagonais ligando Anel Interno (R=59.5) aos 4 Distritos Diagonais (NE, NW, SW, SE)
            // 45° -> ring[3], 135° -> ring[9], 225° -> ring[15], 315° -> ring[21]
            int[] diagRingIdx = { 3, 9, 15, 21 };
            float[] diagDegs = { 45f, 135f, 225f, 315f };
            float[] diagRadii = { 71.0f, 71.0f, 71.0f, 71.0f };
            for (int i = 0; i < 4; i++)
            {
                float rad = diagDegs[i] * Deg2Rad;
                float r = diagRadii[i];
                int dNode = AddNode(r * (float)Math.Cos(rad), r * (float)Math.Sin(rad), allowChat: true);
                Link(ringStart + diagRingIdx[i], dNode);
                // Também conecta à praça central pela diagonal? Praça central (30.8) não tem ponte diagonal só até R=36..66 — sim! SampleWalkableFloorY permite proj>=36!
                // Usa ponto em R=36.5..59.5
                float mRad = diagDegs[i] * Deg2Rad;
                int pIdx = plazaStart + 2 + i * 4;
                int dMid = AddNode(45f * (float)Math.Cos(mRad), 45f * (float)Math.Sin(mRad), allowChat: false);
                Link(pIdx, dMid);
                Link(dMid, ringStart + diagRingIdx[i]);
            }

            // 6. Desvio suave do conector sul (inner_9 -> plaza_12) ao redor do Disco de Checkpoint (0, -17.5)
            int sCkptEast = AddNode(3.8f, -17.5f, allowChat: false);
            int sCkptWest = AddNode(-3.8f, -17.5f, allowChat: false);
            Link(innerStart + 9, sCkptEast);
            Link(sCkptEast, plazaStart + 12);
            Link(innerStart + 9, sCkptWest);
            Link(sCkptWest, plazaStart + 12);

            return nodes;
        }

        public static List<AureaNexoChatSpot> BuildChatSpots()
        {
            var list = new List<AureaNexoChatSpot>
            {
                // Praça Central Leste — visível logo ao dar Spawn em (0, -24), livre dos bancos (>= 3.6m)!
                new AureaNexoChatSpot
                {
                    SpotId = "Chat_Plaza_EastPromenade",
                    Ax = 9.6f, Az = -16.6f, Bx = 10.9f, Bz = -16.0f,
                    FloorY = 0f, District = AureaNexoDistrict.AtrioDoSoberano
                },
                // Praça Central Oeste — Jardineira e criança conversando, livre dos bancos (>= 3.6m)!
                new AureaNexoChatSpot
                {
                    SpotId = "Chat_Plaza_WestGarden",
                    Ax = -9.6f, Az = -16.6f, Bx = -10.9f, Bz = -16.0f,
                    FloorY = 0f, District = AureaNexoDistrict.AtrioDoSoberano
                },
                // Praça Central Norte — atrás da Fonte Cristalina
                new AureaNexoChatSpot
                {
                    SpotId = "Chat_Plaza_NorthFountain",
                    Ax = 2.8f, Az = 12.2f, Bx = 4.2f, Bz = 11.9f,
                    FloorY = 0f, District = AureaNexoDistrict.AtrioDoSoberano
                },
                // Terraço da Cidadela do Conclave (Norte)
                new AureaNexoChatSpot
                {
                    SpotId = "Chat_Conclave_Terrace",
                    Ax = -8.2f, Az = 96.2f, Bx = -6.8f, Bz = 95.8f,
                    FloorY = AureaNexoWorldData.NorthDistrictFloorY, District = AureaNexoDistrict.CidadelaDoConclave
                },
                // Docas Imperiais / Mercado Leste
                new AureaNexoChatSpot
                {
                    SpotId = "Chat_Docks_Market",
                    Ax = 126.5f, Az = 12.2f, Bx = 127.9f, Bz = 11.6f,
                    FloorY = AureaNexoWorldData.EastDistrictFloorY, District = AureaNexoDistrict.DocasImperiaisBolsa
                },
                // Câmara dos Contratos (Sul)
                new AureaNexoChatSpot
                {
                    SpotId = "Chat_Contracts_Court",
                    Ax = -8.2f, Az = -103.5f, Bx = -6.8f, Bz = -103.0f,
                    FloorY = AureaNexoWorldData.SouthDistrictFloorY, District = AureaNexoDistrict.CamaraDosContratos
                },
                // Liceu Astral (Oeste) — consulta altura real caminhável (anel elevado vs terraço)
                new AureaNexoChatSpot
                {
                    SpotId = "Chat_Lyceum_Walk",
                    Ax = -99.8f, Az = -12.6f, Bx = -98.4f, Bz = -12.1f,
                    FloorY = AureaNexoWorldData.SampleWalkableFloorY(-99.8f, -12.6f, out _),
                    District = AureaNexoDistrict.LiceuAstralArquivo
                },
                // Banco Quântico (NE) — praça frontal livre entre fonte, porta e waypoint (eixo diagonal caminhável)
                new AureaNexoChatSpot
                {
                    SpotId = "Chat_Bank_Terrace",
                    Ax = 73.5f, Az = 78.5f, Bx = 74.6f, Bz = 79.4f,
                    FloorY = AureaNexoWorldData.DiagonalDistrictFloorY,
                    District = AureaNexoDistrict.BancoCofreQuantico
                },
                // Botica Cósmica (NW) — esplanada livre da botica
                new AureaNexoChatSpot
                {
                    SpotId = "Chat_Apothecary_Terrace",
                    Ax = -71.5f, Az = 89.5f, Bx = -72.8f, Bz = 88.9f,
                    FloorY = AureaNexoWorldData.DiagonalDistrictFloorY,
                    District = AureaNexoDistrict.BoticaReliquiasCosmicas
                },
                // Taverna & Termas Imperiais (SW) — pátio frontal da taverna
                new AureaNexoChatSpot
                {
                    SpotId = "Chat_Tavern_Terrace",
                    Ax = -71.5f, Az = -89.5f, Bx = -72.8f, Bz = -88.9f,
                    FloorY = AureaNexoWorldData.DiagonalDistrictFloorY,
                    District = AureaNexoDistrict.TavernaTermasImperiais
                },
                // Forja Estaleiro Aether (SE) — pátio lateral da forja
                new AureaNexoChatSpot
                {
                    SpotId = "Chat_Forge_Terrace",
                    Ax = 70.0f, Az = -85.0f, Bx = 71.3f, Bz = -84.4f,
                    FloorY = AureaNexoWorldData.DiagonalDistrictFloorY,
                    District = AureaNexoDistrict.ForjaEstaleiroAether
                },
            };
            return list;
        }

        public static List<AureaNexoCitizenSpawnSpec> BuildInitialSpawns()
        {
            var spots = BuildChatSpots();
            var nodes = BuildWaypointGraph();

            float YawFacing(float fx, float fz, float tx, float tz)
            {
                return (float)(Math.Atan2(tx - fx, tz - fz) * Rad2Deg);
            }

            var spawns = new List<AureaNexoCitizenSpawnSpec>(30);

            void AddChatPair(string idA, int archA, string idB, int archB, int spotIdx, int fallbackWp, float scaleA = 1f, float scaleB = 1f, float seed = 0f)
            {
                var sp = spots[spotIdx];
                int idxA = spawns.Count;
                int idxB = idxA + 1;
                spawns.Add(new AureaNexoCitizenSpawnSpec
                {
                    CitizenId = idA, ArchetypeIndex = archA, StartWaypointId = fallbackWp,
                    StartX = sp.Ax, StartZ = sp.Az,
                    StartYawDeg = YawFacing(sp.Ax, sp.Az, sp.Bx, sp.Bz),
                    InitialChatSpotId = sp.SpotId, InitialChatRoleA = true, InitialChatPartnerIndex = idxB,
                    PhaseSeed = seed, ScaleJitter = scaleA
                });
                spawns.Add(new AureaNexoCitizenSpawnSpec
                {
                    CitizenId = idB, ArchetypeIndex = archB, StartWaypointId = fallbackWp,
                    StartX = sp.Bx, StartZ = sp.Bz,
                    StartYawDeg = YawFacing(sp.Bx, sp.Bz, sp.Ax, sp.Az),
                    InitialChatSpotId = sp.SpotId, InitialChatRoleA = false, InitialChatPartnerIndex = idxA,
                    PhaseSeed = seed + 3.17f, ScaleJitter = scaleB
                });
            }

            void AddWalker(string id, int arch, int startWp, float scale = 1f, float seed = 0f, bool inner = false)
            {
                var wp = nodes[startWp % nodes.Count];
                int next = wp.Neighbors.Count > 0 ? wp.Neighbors[0] : startWp;
                var nwp = nodes[next];
                spawns.Add(new AureaNexoCitizenSpawnSpec
                {
                    CitizenId = id, ArchetypeIndex = arch, StartWaypointId = startWp,
                    StartX = wp.X, StartZ = wp.Z,
                    StartYawDeg = YawFacing(wp.X, wp.Z, nwp.X, nwp.Z),
                    PhaseSeed = seed, ScaleJitter = scale, PrefersPlazaInner = inner
                });
            }

            // 1. Praça Central — IMEDIATAMENTE VISÍVEL no spawn (0, -24)!
            // Par 0/1: Lythra & Vespera conversando no lado Leste da praça (Lythra gesticula suavemente, Vespera acena!)
            AddChatPair("Citizen_PlazaChat_Lythra", 6, "Citizen_PlazaChat_Vespera", 8, 0, 26, 1.00f, 0.99f, 0.4f);
            // Par 2/3: Solara conversando com a criança Lumenari no lado Oeste (Lumenari gesticula olhando p/ cima, Solara olha p/ baixo!)
            AddChatPair("Citizen_PlazaChat_Solara", 5, "Citizen_PlazaChat_KidLumenari", 1, 1, 18, 1.00f, 1.00f, 1.9f);
            // Par 4/5: Crianças Nacreon e Coralix conversando perto da Fonte Norte
            AddChatPair("Citizen_PlazaFountain_KidNacreon", 0, "Citizen_PlazaFountain_KidCoralix", 2, 2, 3, 1.00f, 1.02f, 3.3f);
            // 6..8: Andarilhos vivos na Praça Central (crianças correndo/brincando no anel da fonte + arquiteta passeando)
            AddWalker("Citizen_PlazaWalk_Nyra", 7, 14, 1.00f, 0.8f);
            AddWalker("Citizen_PlazaPlay_KidCelestino", 4, 7, 1.00f, 2.5f, inner: true);
            AddWalker("Citizen_PlazaPlay_KidVeridiana", 3, 10, 0.98f, 4.1f, inner: true);

            // 2. Anel Circular Interno sobre os canais (R = 59.5m) — 4 passeadores!
            AddWalker("Citizen_Ring_Solara", 5, 31, 1.01f, 5.2f);
            AddWalker("Citizen_Ring_Nyra", 7, 37, 0.98f, 6.7f);
            AddWalker("Citizen_Ring_Vespera", 8, 43, 1.02f, 7.9f);
            AddWalker("Citizen_Ring_KidNacreon", 0, 49, 0.97f, 9.1f);

            // 3. Cidadela do Conclave (Norte) — 2 conversando + 1 passeando
            AddChatPair("Citizen_Conclave_Vespera", 8, "Citizen_Conclave_Solara", 5, 3, 55, 0.99f, 1.01f, 11.2f);
            // 4. Docas Imperiais & Empório (Leste) — 2 conversando + 1 criança passeando
            AddChatPair("Citizen_Docks_Nyra", 7, "Citizen_Docks_Lythra", 6, 4, 60, 1.01f, 0.99f, 13.4f);
            AddWalker("Citizen_Docks_KidCoralix", 2, 59, 0.98f, 14.8f);
            // 5. Câmara dos Contratos (Sul) — 2 conversando
            AddChatPair("Citizen_Contracts_Solara", 5, "Citizen_Contracts_Nyra", 7, 5, 70, 0.98f, 1.00f, 16.0f);
            // 6. Liceu Astral (Oeste) — 2 conversando (criança curiosa ouvindo a musicista)
            AddChatPair("Citizen_Lyceum_Lythra", 6, "Citizen_Lyceum_KidLumenari", 1, 6, 65, 1.00f, 1.01f, 18.2f);
            // 7. Distritos Diagonais (NE Banco, NW Botica, SW Taverna, SE Forja) — 4 pares vivos!
            AddChatPair("Citizen_Bank_Vespera", 8, "Citizen_Bank_Nyra", 7, 7, 72, 1.00f, 0.99f, 20.5f);
            AddChatPair("Citizen_Apothecary_Solara", 5, "Citizen_Apothecary_KidVeridiana", 3, 8, 74, 0.99f, 1.01f, 22.7f);
            AddChatPair("Citizen_Tavern_Lythra", 6, "Citizen_Tavern_KidCelestino", 4, 9, 76, 1.01f, 0.98f, 24.9f);
            AddChatPair("Citizen_Forge_Nyra", 7, "Citizen_Forge_Vespera", 8, 10, 78, 0.98f, 1.00f, 27.1f);

            return spawns;
        }

        public static List<AureaNexoCitizenAgent> CreateAgents()
        {
            var nodes = BuildWaypointGraph();
            var spawns = BuildInitialSpawns();
            var agents = new List<AureaNexoCitizenAgent>(spawns.Count);

            for (int i = 0; i < spawns.Count; i++)
            {
                var sp = spawns[i];
                var arch = Archetypes[Math.Max(0, Math.Min(Archetypes.Length - 1, sp.ArchetypeIndex))];
                float baseSpd = Lerp(arch.WalkSpeedMin, arch.WalkSpeedMax, Frac((float)Math.Sin(sp.PhaseSeed * 12.9898f) * 43758.5453f));
                float y = AureaNexoWorldData.SampleWalkableFloorY(sp.StartX, sp.StartZ, out _);

                var ag = new AureaNexoCitizenAgent
                {
                    Index = i,
                    Spec = sp,
                    Archetype = arch,
                    X = sp.StartX,
                    Y = y,
                    Z = sp.StartZ,
                    VerticalVelocity = 0f,
                    YawDeg = sp.StartYawDeg,
                    BaseWalkSpeed = baseSpd,
                    WalkCyclePhase = sp.PhaseSeed * 2.1f,
                    CurrentWaypointId = sp.StartWaypointId,
                    TargetWaypointId = PickNextNeighbor(nodes, sp.StartWaypointId, -1, sp.PrefersPlazaInner, sp.PhaseSeed + i),
                    ChatPartnerIndex = sp.InitialChatPartnerIndex,
                    ChatCooldown = 6f + (i % 5) * 2.5f
                };

                if (sp.InitialChatPartnerIndex >= 0)
                {
                    ag.State = AureaNexoCitizenState.Conversing;
                    ag.StateTimer = (i % 3) * 1.4f;
                    ag.StateDuration = 12f + (i % 4) * 3.5f;
                    ag.IsSpeaking = sp.InitialChatRoleA;
                    ag.SpeakerSwitchTimer = 3.2f + (i % 3) * 0.9f;
                    ag.CurrentMoveSpeed = 0f;
                }
                else
                {
                    ag.State = (arch.IsChild && (i % 2 == 0)) ? AureaNexoCitizenState.PlayJog : AureaNexoCitizenState.Walking;
                    ag.StateDuration = 10f + (i % 5) * 2.5f;
                    ag.Speed = ag.State == AureaNexoCitizenState.PlayJog ? arch.JogSpeedMin : baseSpd;
                    ag.CurrentMoveSpeed = ag.Speed;
                }

                agents.Add(ag);
            }

            // Sincroniza ponto de olhar inicial para duplas em conversa
            for (int i = 0; i < agents.Count; i++)
            {
                var ag = agents[i];
                if (ag.State == AureaNexoCitizenState.Conversing && ag.ChatPartnerIndex >= 0 && ag.ChatPartnerIndex < agents.Count)
                {
                    var partner = agents[ag.ChatPartnerIndex];
                    ag.LookAtWorldX = partner.X;
                    ag.LookAtWorldY = partner.Y + partner.EyeHeightMeters;
                    ag.LookAtWorldZ = partner.Z;
                    ag.LookAtWeight = 1f;
                }
            }

            return agents;
        }

        public static void StepSimulation(
            List<AureaNexoCitizenAgent> agents,
            List<AureaNexoCrowdWaypoint> nodes,
            float dt,
            float simTime,
            bool hasHero,
            float heroX,
            float heroY,
            float heroZ)
        {
            if (agents == null || nodes == null || dt <= 0f) return;
            if (dt > 0.05f) dt = 0.05f;

            for (int i = 0; i < agents.Count; i++)
            {
                var ag = agents[i];
                ag.StateTimer += dt;
                if (ag.ChatCooldown > 0f) ag.ChatCooldown = Math.Max(0f, ag.ChatCooldown - dt);

                switch (ag.State)
                {
                    case AureaNexoCitizenState.Conversing:
                        TickConversing(ag, agents, nodes, dt, simTime);
                        break;
                    case AureaNexoCitizenState.ApproachingChat:
                        TickApproachingChat(ag, agents, nodes, dt);
                        break;
                    case AureaNexoCitizenState.IdleLookAround:
                        TickIdle(ag, nodes, dt, simTime, hasHero, heroX, heroY, heroZ);
                        break;
                    default:
                        TickWalking(ag, agents, nodes, dt, simTime, hasHero, heroX, heroY, heroZ);
                        break;
                }
            }

            // Encontros espontâneos: dois cidadãos caminhando que se cruzam param para conversar naturalmente!
            for (int i = 0; i < agents.Count; i++)
            {
                var a = agents[i];
                if ((a.State != AureaNexoCitizenState.Walking && a.State != AureaNexoCitizenState.PlayJog) || a.ChatCooldown > 0f)
                    continue;
                for (int j = i + 1; j < agents.Count; j++)
                {
                    var b = agents[j];
                    if ((b.State != AureaNexoCitizenState.Walking && b.State != AureaNexoCitizenState.PlayJog) || b.ChatCooldown > 0f)
                        continue;
                    if (Math.Abs(a.Y - b.Y) > 0.6f) continue;

                    float dx = b.X - a.X;
                    float dz = b.Z - a.Z;
                    float d2 = dx * dx + dz * dz;
                    if (d2 < 1.35f * 1.35f || d2 > 2.35f * 2.35f) continue;

                    // Evita começar conversa no meio de rampas estreitas ou se o herói estiver exatamente entre os dois
                    float mx = 0.5f * (a.X + b.X);
                    float mz = 0.5f * (a.Z + b.Z);
                    if (Math.Abs(mx) < 8f && Math.Abs(mz) > 36f && Math.Abs(mz) < 90f) continue;
                    if (Math.Abs(mz) < 8f && Math.Abs(mx) > 36f && Math.Abs(mx) < 90f) continue;
                    if (hasHero && DistSq(mx, mz, heroX, heroZ) < 1.6f * 1.6f) continue;

                    // Probabilidade determinística suave baseada no tempo + índices
                    float hash = Frac((float)Math.Sin((i * 31.7f + j * 17.3f + (int)(simTime * 0.5f)) * 43.1f) * 9157.3f);
                    if (hash > 0.32f) continue;

                    float d = (float)Math.Sqrt(d2);
                    float nx = dx / d;
                    float nz = dz / d;
                    float halfSocial = 0.72f;
                    float axT = mx - nx * halfSocial;
                    float azT = mz - nz * halfSocial;
                    float bxT = mx + nx * halfSocial;
                    float bzT = mz + nz * halfSocial;
                    float yA = AureaNexoWorldData.SampleWalkableFloorY(axT, azT, out bool okA);
                    float yB = AureaNexoWorldData.SampleWalkableFloorY(bxT, bzT, out bool okB);
                    if (!okA || !okB || Math.Abs(yA - yB) > 0.25f) continue;
                    float rA = a.Archetype.IsChild ? 0.34f : 0.44f;
                    float rB = b.Archetype.IsChild ? 0.34f : 0.44f;
                    if (!IsClearOfWalkableObstacles(axT, azT, yA, rA + 0.45f) ||
                        !IsClearOfWalkableObstacles(bxT, bzT, yB, rB + 0.45f) ||
                        !IsClearOfWalkableObstacles(mx, mz, 0.5f * (yA + yB), 0.70f))
                        continue;

                    a.State = AureaNexoCitizenState.ApproachingChat;
                    b.State = AureaNexoCitizenState.ApproachingChat;
                    a.StateTimer = 0f; b.StateTimer = 0f;
                    a.StateDuration = 3.0f; b.StateDuration = 3.0f;
                    a.ChatPartnerIndex = j; b.ChatPartnerIndex = i;
                    a.ChatTargetX = axT; a.ChatTargetZ = azT;
                    b.ChatTargetX = bxT; b.ChatTargetZ = bzT;
                    a.IsSpeaking = (i + j) % 2 == 0;
                    b.IsSpeaking = !a.IsSpeaking;
                    a.SpeakerSwitchTimer = 3.4f;
                    b.SpeakerSwitchTimer = 3.4f;
                    break;
                }
            }
        }

        private static void TickConversing(AureaNexoCitizenAgent ag, List<AureaNexoCitizenAgent> agents, List<AureaNexoCrowdWaypoint> nodes, float dt, float simTime)
        {
            ag.Speed = MoveToward(ag.Speed, 0f, dt * 4.0f);
            ag.CurrentMoveSpeed = MoveToward(ag.CurrentMoveSpeed, 0f, dt * 4.0f);
            ag.VelX = 0f;
            ag.VelZ = 0f;
            SettleVerticalIfIdle(ag, dt);

            if (ag.ChatPartnerIndex < 0 || ag.ChatPartnerIndex >= agents.Count)
            {
                BeginWalkingAgain(ag, nodes, simTime);
                return;
            }
            var partner = agents[ag.ChatPartnerIndex];
            if (partner.State != AureaNexoCitizenState.Conversing && partner.State != AureaNexoCitizenState.ApproachingChat)
            {
                BeginWalkingAgain(ag, nodes, simTime);
                return;
            }

            float targetYaw = (float)(Math.Atan2(partner.X - ag.X, partner.Z - ag.Z) * Rad2Deg);
            ag.YawDeg = MoveTowardAngle(ag.YawDeg, targetYaw, dt * 110f);

            // Alternância natural de quem está falando
            ag.SpeakerSwitchTimer -= dt;
            if (ag.SpeakerSwitchTimer <= 0f && ag.Index < partner.Index)
            {
                ag.IsSpeaking = !ag.IsSpeaking;
                partner.IsSpeaking = !ag.IsSpeaking;
                float nextTurn = 2.8f + Frac((float)Math.Sin(simTime * 1.7f + ag.Index) * 4375.5f) * 2.8f;
                ag.SpeakerSwitchTimer = nextTurn;
                partner.SpeakerSwitchTimer = nextTurn;
            }

            ag.LookAtWorldX = partner.X;
            ag.LookAtWorldY = partner.Y + partner.EyeHeightMeters;
            ag.LookAtWorldZ = partner.Z;
            ag.LookAtWeight = MoveToward(ag.LookAtWeight, 1f, dt * 3.5f);

            if (ag.StateTimer >= ag.StateDuration)
            {
                // Separam-se juntos e seguem rumos distintos pela cidade
                if (ag.Index < partner.Index)
                {
                    BeginWalkingAgain(ag, nodes, simTime + ag.Index);
                    BeginWalkingAgain(partner, nodes, simTime + partner.Index + 2.3f);
                }
            }
        }

        private static void TickApproachingChat(AureaNexoCitizenAgent ag, List<AureaNexoCitizenAgent> agents, List<AureaNexoCrowdWaypoint> nodes, float dt)
        {
            if (ag.ChatPartnerIndex < 0 || ag.ChatPartnerIndex >= agents.Count)
            {
                BeginWalkingAgain(ag, nodes, ag.WalkCyclePhase);
                return;
            }
            var partner = agents[ag.ChatPartnerIndex];
            float dx = ag.ChatTargetX - ag.X;
            float dz = ag.ChatTargetZ - ag.Z;
            float d = (float)Math.Sqrt(dx * dx + dz * dz);
            if (d <= 0.14f || ag.StateTimer >= ag.StateDuration)
            {
                ag.State = AureaNexoCitizenState.Conversing;
                ag.StateTimer = 0f;
                ag.StateDuration = 9f + Frac((float)Math.Sin(ag.Index * 7.1f + ag.X) * 819.3f) * 9f;
                ag.Speed = 0f;
                ag.CurrentMoveSpeed = 0f;
                return;
            }

            float spd = Math.Min(ag.BaseWalkSpeed * 0.72f, d * 2.5f);
            float vx = (dx / d) * spd;
            float vz = (dz / d) * spd;
            ApplySteppedPosition(ag, vx, vz, dt);
            ag.Speed = spd;
            ag.WalkCyclePhase += dt * (ag.CurrentMoveSpeed * 2.75f);
            float faceYaw = (float)(Math.Atan2(partner.X - ag.X, partner.Z - ag.Z) * Rad2Deg);
            ag.YawDeg = MoveTowardAngle(ag.YawDeg, faceYaw, dt * 130f);
            ag.LookAtWorldX = partner.X;
            ag.LookAtWorldY = partner.Y + partner.EyeHeightMeters;
            ag.LookAtWorldZ = partner.Z;
            ag.LookAtWeight = MoveToward(ag.LookAtWeight, 0.9f, dt * 3f);
        }

        private static void TickIdle(
            AureaNexoCitizenAgent ag,
            List<AureaNexoCrowdWaypoint> nodes,
            float dt,
            float simTime,
            bool hasHero, float heroX, float heroY, float heroZ)
        {
            ag.Speed = MoveToward(ag.Speed, 0f, dt * 3.5f);
            ag.CurrentMoveSpeed = MoveToward(ag.CurrentMoveSpeed, 0f, dt * 3.5f);
            ag.VelX = 0f;
            ag.VelZ = 0f;
            SettleVerticalIfIdle(ag, dt);
            ag.IdleScanAngleDeg = (float)Math.Sin(simTime * 0.55f + ag.Spec.PhaseSeed) * 28f;

            if (hasHero && DistSq(ag.X, ag.Z, heroX, heroZ) < 5.5f * 5.5f)
            {
                ag.LookAtWorldX = heroX;
                ag.LookAtWorldY = heroY + 1.55f;
                ag.LookAtWorldZ = heroZ;
                ag.LookAtWeight = MoveToward(ag.LookAtWeight, 0.75f, dt * 2.5f);
            }
            else
            {
                ag.LookAtWeight = MoveToward(ag.LookAtWeight, 0f, dt * 2.0f);
            }

            if (ag.StateTimer >= ag.StateDuration)
                BeginWalkingAgain(ag, nodes, simTime);
        }

        private static void TickWalking(
            AureaNexoCitizenAgent ag,
            List<AureaNexoCitizenAgent> agents,
            List<AureaNexoCrowdWaypoint> nodes,
            float dt,
            float simTime,
            bool hasHero, float heroX, float heroY, float heroZ)
        {
            if (ag.TargetWaypointId < 0 || ag.TargetWaypointId >= nodes.Count)
                ag.TargetWaypointId = PickNextNeighbor(nodes, ag.CurrentWaypointId, ag.PrevWaypointId, ag.Spec.PrefersPlazaInner, simTime + ag.Index);

            var tgt = nodes[ag.TargetWaypointId];
            float dx = tgt.X - ag.X;
            float dz = tgt.Z - ag.Z;
            float d = (float)Math.Sqrt(dx * dx + dz * dz);

            if (d < 0.85f)
            {
                ag.PrevWaypointId = ag.CurrentWaypointId;
                ag.CurrentWaypointId = ag.TargetWaypointId;
                ag.TargetWaypointId = PickNextNeighbor(nodes, ag.CurrentWaypointId, ag.PrevWaypointId, ag.Spec.PrefersPlazaInner, simTime + ag.Index * 1.37f);

                // Pausa natural ocasional para apreciar a vista/fonte/vitrine
                float roll = Frac((float)Math.Sin((simTime + ag.Spec.PhaseSeed + ag.CurrentWaypointId) * 19.3f) * 4375.5f);
                if (tgt.AllowChatPause && ag.ChatCooldown <= 2f && roll < 0.22f)
                {
                    ag.State = AureaNexoCitizenState.IdleLookAround;
                    ag.StateTimer = 0f;
                    ag.StateDuration = 3.2f + roll * 18.0f;
                    return;
                }
                if (ag.Archetype.IsChild && roll > 0.65f)
                {
                    ag.State = AureaNexoCitizenState.PlayJog;
                    ag.StateTimer = 0f;
                    ag.StateDuration = 6f + roll * 6f;
                }
                else if (ag.State == AureaNexoCitizenState.PlayJog && ag.StateTimer >= ag.StateDuration)
                {
                    ag.State = AureaNexoCitizenState.Walking;
                    ag.StateTimer = 0f;
                    ag.StateDuration = 10f;
                }
                tgt = nodes[ag.TargetWaypointId];
                dx = tgt.X - ag.X;
                dz = tgt.Z - ag.Z;
                d = Math.Max(0.001f, (float)Math.Sqrt(dx * dx + dz * dz));
            }

            float desiredSpd = ag.State == AureaNexoCitizenState.PlayJog
                ? Lerp(ag.Archetype.JogSpeedMin, ag.Archetype.JogSpeedMax, 0.5f + 0.5f * (float)Math.Sin(ag.Spec.PhaseSeed))
                : ag.BaseWalkSpeed;

            float dirX = dx / d;
            float dirZ = dz / d;

            // Separação suave (mão direita + desvio de outros cidadãos + desvio respeitoso do herói!)
            float sepX = 0f, sepZ = 0f;
            float myR = ag.Archetype.BodyRadiusMeters;
            for (int k = 0; k < agents.Count; k++)
            {
                if (k == ag.Index) continue;
                var other = agents[k];
                if (Math.Abs(other.Y - ag.Y) > 1.0f) continue;
                float ox = ag.X - other.X;
                float oz = ag.Z - other.Z;
                float minD = myR + other.Archetype.BodyRadiusMeters + 0.55f;
                float od2 = ox * ox + oz * oz;
                if (od2 > 1e-5f && od2 < minD * minD)
                {
                    float od = (float)Math.Sqrt(od2);
                    float push = (minD - od) / minD;
                    sepX += (ox / od) * push * 1.45f;
                    sepZ += (oz / od) * push * 1.45f;
                }
            }

            if (hasHero && Math.Abs(heroY - ag.Y) < 1.3f)
            {
                float hx = ag.X - heroX;
                float hz = ag.Z - heroZ;
                float hDistSq = hx * hx + hz * hz;
                if (hDistSq > 1e-4f && hDistSq < 1.95f * 1.95f)
                {
                    float hd = (float)Math.Sqrt(hDistSq);
                    float push = (1.95f - hd) / 1.95f;
                    sepX += (hx / hd) * push * 2.2f;
                    sepZ += (hz / hd) * push * 2.2f;
                    ag.LookAtWorldX = heroX;
                    ag.LookAtWorldY = heroY + 1.55f;
                    ag.LookAtWorldZ = heroZ;
                    ag.LookAtWeight = MoveToward(ag.LookAtWeight, 0.65f, dt * 3f);
                }
                else
                {
                    ag.LookAtWeight = MoveToward(ag.LookAtWeight, 0f, dt * 2.5f);
                }
            }
            else
            {
                ag.LookAtWeight = MoveToward(ag.LookAtWeight, 0f, dt * 2.5f);
            }

            // Repulsão suave de obstáculos estáticos (bancos, jardineiras, postes, fontes, disco de checkpoint)
            var obstacles = AureaNexoWorldData.GetWalkableObstacleCircles();
            if (obstacles != null)
            {
                float avoidPad = myR + 0.90f;
                for (int oi = 0; oi < obstacles.Count; oi++)
                {
                    var ob = obstacles[oi];
                    if (Math.Abs(ob.Y - ag.Y) > 2.2f) continue;
                    float ox = ag.X - ob.X;
                    float oz = ag.Z - ob.Z;
                    float avoidR = ob.Radius + avoidPad;
                    float od2 = ox * ox + oz * oz;
                    if (od2 > 1e-5f && od2 < avoidR * avoidR)
                    {
                        float od = (float)Math.Sqrt(od2);
                        float nxO = ox / od;
                        float nzO = oz / od;
                        float weight = (avoidR - od) / avoidR;
                        sepX += nxO * weight * 2.6f;
                        sepZ += nzO * weight * 2.6f;

                        // Componente tangencial suave quando o cidadão aponta direto contra o obstáculo
                        float into = -(dirX * nxO + dirZ * nzO);
                        if (into > 0.30f)
                        {
                            float cross = dirX * nzO - dirZ * nxO;
                            float side = cross >= 0f ? 1f : -1f;
                            if (Math.Abs(cross) < 0.05f) side = (ag.Index % 2 == 0) ? 1f : -1f;
                            float txO = -nzO * side;
                            float tzO = nxO * side;
                            sepX += txO * weight * into * 1.85f;
                            sepZ += tzO * weight * into * 1.85f;
                        }
                    }
                }
            }

            float steerX = dirX + sepX;
            float steerZ = dirZ + sepZ;
            float sLen = (float)Math.Sqrt(steerX * steerX + steerZ * steerZ);
            if (sLen > 1e-4f)
            {
                steerX /= sLen;
                steerZ /= sLen;
            }
            else
            {
                steerX = dirX;
                steerZ = dirZ;
            }

            // Desacelera suavemente durante curvas fechadas para aceleração/desaceleração orgânica
            float fwdX = (float)Math.Sin(ag.YawDeg * Deg2Rad);
            float fwdZ = (float)Math.Cos(ag.YawDeg * Deg2Rad);
            float turnDot = fwdX * steerX + fwdZ * steerZ;
            float turnSpeedFactor = Lerp(0.35f, 1.0f, Clamp01((turnDot + 0.35f) / 1.15f));
            ag.Speed = MoveToward(ag.Speed, desiredSpd * turnSpeedFactor, dt * 2.4f);

            float vx = steerX * ag.Speed;
            float vz = steerZ * ag.Speed;
            ApplySteppedPosition(ag, vx, vz, dt);

            float tgtYaw = (float)(Math.Atan2(steerX, steerZ) * Rad2Deg);
            ag.YawDeg = MoveTowardAngle(ag.YawDeg, tgtYaw, dt * (ag.State == AureaNexoCitizenState.PlayJog ? 145f : 105f));

            float freqScale = ag.Archetype.IsChild ? 3.25f : 2.55f;
            ag.WalkCyclePhase += dt * (ag.CurrentMoveSpeed * freqScale);
        }

        private static void ApplySteppedPosition(AureaNexoCitizenAgent ag, float vx, float vz, float dt)
        {
            float nx = ag.X + vx * dt;
            float nz = ag.Z + vz * dt;
            AureaNexoWorldData.ClampWalkablePosition(ag.X, ag.Z, nx, nz, out float ox, out float oz, out float fy);

            float bodyRadius = ag.Archetype.IsChild ? 0.34f : 0.44f;
            float px = ox;
            float pz = oz;
            if (AureaNexoWorldData.ResolveObstaclePushOutXZ(ref px, ref pz, fy, bodyRadius))
            {
                float py = AureaNexoWorldData.SampleWalkableFloorY(px, pz, out bool pushedWalkable);
                if (pushedWalkable)
                {
                    ox = px;
                    oz = pz;
                    fy = py;
                }
                else
                {
                    AureaNexoWorldData.ClampWalkablePosition(ag.X, ag.Z, px, pz, out float cx, out float cz, out float cfy);
                    float checkX = cx;
                    float checkZ = cz;
                    if (!AureaNexoWorldData.ResolveObstaclePushOutXZ(ref checkX, ref checkZ, cfy, bodyRadius))
                    {
                        ox = cx;
                        oz = cz;
                        fy = cfy;
                    }
                    else
                    {
                        ox = ag.X;
                        oz = ag.Z;
                        fy = AureaNexoWorldData.SampleWalkableFloorY(ag.X, ag.Z, out _);
                    }
                }
            }

            float invDt = 1f / Math.Max(0.0001f, dt);
            ag.VelX = (ox - ag.X) * invDt;
            ag.VelZ = (oz - ag.Z) * invDt;
            ag.CurrentMoveSpeed = (float)Math.Sqrt(ag.VelX * ag.VelX + ag.VelZ * ag.VelZ);
            ag.X = ox;
            ag.Z = oz;
            ApplyVerticalGrounding(ag, fy, dt);
        }

        private static void SettleVerticalIfIdle(AureaNexoCitizenAgent ag, float dt)
        {
            float fy = AureaNexoWorldData.SampleWalkableFloorY(ag.X, ag.Z, out bool ok);
            if (!ok) return;
            if (Math.Abs(ag.Y - fy) > 0.001f || Math.Abs(ag.VerticalVelocity) > 0.001f)
                ApplyVerticalGrounding(ag, fy, dt);
        }

        private static void ApplyVerticalGrounding(AureaNexoCitizenAgent ag, float fy, float dt)
        {
            float gap = fy - ag.Y;
            if (Math.Abs(gap) > 4.5f)
            {
                // Teleporte/inicialização fora de faixa — ajusta de forma limpa
                ag.Y = fy;
                ag.VerticalVelocity = 0f;
                return;
            }
            if (fy < ag.Y - 0.04f)
            {
                // Descida de degrau/borda sob gravidade real
                ag.VerticalVelocity = Math.Max(-14f, ag.VerticalVelocity - 22f * dt);
                ag.Y += ag.VerticalVelocity * dt;
                if (ag.Y <= fy)
                {
                    ag.Y = fy;
                    ag.VerticalVelocity = 0f;
                }
            }
            else if (fy > ag.Y)
            {
                // Subida suave em rampas/degraus sem saltos verticais
                float alpha = 1f - (float)Math.Exp(-12f * dt);
                ag.Y += (fy - ag.Y) * alpha;
                if (fy - ag.Y < 0.002f) ag.Y = fy;
                ag.VerticalVelocity = 0f;
            }
            else
            {
                ag.Y = fy;
                ag.VerticalVelocity = 0f;
            }
        }

        private static bool IsClearOfWalkableObstacles(float x, float z, float y, float clearance)
        {
            var obstacles = AureaNexoWorldData.GetWalkableObstacleCircles();
            if (obstacles == null) return true;
            for (int k = 0; k < obstacles.Count; k++)
            {
                var ob = obstacles[k];
                if (Math.Abs(ob.Y - y) > 2.2f) continue;
                float minR = ob.Radius + clearance;
                if (DistSq(x, z, ob.X, ob.Z) < minR * minR)
                    return false;
            }
            return true;
        }

        private static void BeginWalkingAgain(AureaNexoCitizenAgent ag, List<AureaNexoCrowdWaypoint> nodes, float seed)
        {
            ag.State = ag.Archetype.IsChild && Frac((float)Math.Sin(seed * 7.3f) * 321.1f) > 0.55f
                ? AureaNexoCitizenState.PlayJog
                : AureaNexoCitizenState.Walking;
            ag.StateTimer = 0f;
            ag.StateDuration = 10f + Frac((float)Math.Sin(seed * 3.1f) * 771.2f) * 10f;
            ag.ChatPartnerIndex = -1;
            ag.IsSpeaking = false;
            ag.ChatCooldown = 18f + (ag.Index % 5) * 3.0f;
            ag.LookAtWeight = 0f;

            // Escolhe o waypoint caminhável mais próximo
            int best = ag.CurrentWaypointId;
            float bestD = float.MaxValue;
            for (int i = 0; i < nodes.Count; i++)
            {
                float d = DistSq(ag.X, ag.Z, nodes[i].X, nodes[i].Z);
                if (d < bestD) { bestD = d; best = i; }
            }
            ag.CurrentWaypointId = best;
            // Se estiver longe do waypoint mais próximo (> 1.2m), caminha até ele primeiro em vez de cortar obstáculos na diagonal
            ag.TargetWaypointId = bestD > 1.2f * 1.2f
                ? best
                : PickNextNeighbor(nodes, best, ag.PrevWaypointId, ag.Spec.PrefersPlazaInner, seed);
        }

        private static int PickNextNeighbor(List<AureaNexoCrowdWaypoint> nodes, int curId, int prevId, bool preferInner, float seed)
        {
            if (curId < 0 || curId >= nodes.Count) return 0;
            var cur = nodes[curId];
            if (cur.Neighbors.Count == 0) return curId;
            if (cur.Neighbors.Count == 1) return cur.Neighbors[0];

            // Filtra para não voltar imediatamente para o mesmo ponto (sensação real de passeio)
            var candidates = new List<int>(cur.Neighbors.Count);
            for (int i = 0; i < cur.Neighbors.Count; i++)
            {
                int nb = cur.Neighbors[i];
                if (nb == prevId) continue;
                if (preferInner)
                {
                    float r = (float)Math.Sqrt(nodes[nb].X * nodes[nb].X + nodes[nb].Z * nodes[nb].Z);
                    if (r <= 32.5f) candidates.Add(nb);
                }
                else
                {
                    candidates.Add(nb);
                }
            }
            if (candidates.Count == 0)
            {
                for (int i = 0; i < cur.Neighbors.Count; i++)
                    if (cur.Neighbors[i] != prevId) candidates.Add(cur.Neighbors[i]);
            }
            if (candidates.Count == 0) return cur.Neighbors[0];
            int pick = (int)(Frac((float)Math.Sin(seed * 12.9898f + curId * 4.13f) * 43758.5453f) * candidates.Count);
            pick = Math.Max(0, Math.Min(candidates.Count - 1, pick));
            return candidates[pick];
        }

        private static float DistSq(float x1, float z1, float x2, float z2)
        {
            float dx = x1 - x2;
            float dz = z1 - z2;
            return dx * dx + dz * dz;
        }

        private static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);

        private static float Lerp(float a, float b, float t) => a + (b - a) * Clamp01(t);

        private static float Frac(float v) => v - (float)Math.Floor(v);

        private static float MoveToward(float cur, float tgt, float maxDelta)
        {
            if (Math.Abs(tgt - cur) <= maxDelta) return tgt;
            return cur + Math.Sign(tgt - cur) * maxDelta;
        }

        private static float MoveTowardAngle(float curDeg, float tgtDeg, float maxDelta)
        {
            float delta = tgtDeg - curDeg;
            while (delta > 180f) delta -= 360f;
            while (delta < -180f) delta += 360f;
            if (Math.Abs(delta) <= maxDelta) return tgtDeg;
            return curDeg + Math.Sign(delta) * maxDelta;
        }
    }
}
