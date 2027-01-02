using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.EclipsePerpetuo;
using PlanetDiscover.Core.FendaDestrocos;
using PlanetDiscover.Core.FerrumIX;
using PlanetDiscover.Core.MarDeNevoa;
using PlanetDiscover.Core.MiragemDeVidro;
using PlanetDiscover.Core.NoZero;
using PlanetDiscover.Core.SelvaVyr;

namespace PlanetDiscover.Core.Monsters
{
    public delegate float PlanetaryFloorSampler(float x, float z, out bool walkable);
    public delegate bool PlanetaryBoundaryBlocker(float curX, float curZ, float nextX, float nextZ);

    [Serializable]
    public struct PlanetaryKeepOutZone
    {
        public float X;
        public float Z;
        public float Radius;

        public PlanetaryKeepOutZone(float x, float z, float radius)
        {
            X = x;
            Z = z;
            Radius = radius;
        }
    }

    [Serializable]
    public struct PlanetarySpawnRecord
    {
        public string SpeciesId;
        public int InstanceIndex;
        public int Level;
        public float X;
        public float Y;
        public float Z;
        public float FloorY;
        public float YawRad;
        public float AnchorX;
        public float AnchorZ;
        public string HabitatTag;
    }

    [Serializable]
    public sealed class PlanetaryMotionAgent
    {
        public float X;
        public float Y;
        public float Z;
        public float FloorY;
        public float YawRad;
        public float RollDeg;
        public float Vx;
        public float Vz;
        public float AnchorX;
        public float AnchorZ;
        public float WanderTargetX;
        public float WanderTargetZ;
        public bool HasWanderTarget;
        public float WanderTimerSec;
        public float IdlePauseSec;
        public float SeparationRadius = 3.8f;
        public float MoveSpeed = 4.6f;
        public float HoverHeight;
        public float BobPhase;
        public PlanetaryMonsterLocomotionMode LocomotionMode = PlanetaryMonsterLocomotionMode.Grounded;
        public float PreferredRange = 4.2f;
        public bool Alive = true;
        public bool Defending;
        public bool Casting;
    }

    /// <summary>
    /// Regras puras (zero UnityEngine) de keep-outs, spawn estratificado Poisson-Disc,
    /// anti-amontoamento 3 camadas (suave quadrático + swirl tangencial + duro cúbico + relaxamento pairwise),
    /// locomoção livre/flanqueamento 3D e seleção justa de skills (máx. 1 telégrafo ativo) para Mapas 3–9.
    /// </summary>
    public static class PlanetaryMonsterMovementRules
    {
        public const float EdgeSafetyMarginMeters = 3.5f;
        public const float KeepOutClearanceMargin = 4.0f;
        public const float InitialPlayerClearanceMeters = 42.0f;
        public const float RespawnPlayerClearanceMeters = 34.0f;
        public const float MinPairwiseSpawnDistanceMeters = 28.0f;
        public const float PairwiseSpawnMultiplier = 3.2f;
        public const float SoftRepulsionMultiplier = 2.2f;
        public const float SoftRepulsionStrength = 10.0f;
        public const float TangentialSwirlStrength = 3.6f;
        public const float HardRepulsionStrength = 48.0f;
        public const float MaxLeashMeters = 58.0f;
        public const float EdgeMaxHeightDelta = 1.25f;

        private const float WorldLimitMeters = 992f;
        private const float OuterFrontierMinRadiusMeters = 520f;
        private const float OuterFrontierMaxRadiusMeters = 955f;
        private const float GoldenAngleRad = 2.39996323f;
        private const float TwoPi = 6.283185307179586f;
        private const float MaxAntiClumpAccel = 96f;
        private const float DegToRad = 0.017453292519943295f;

        private static readonly float[] WallSlideFanCos =
        {
            (float)Math.Cos(28f * DegToRad),
            (float)Math.Cos(56f * DegToRad),
            (float)Math.Cos(84f * DegToRad),
            (float)Math.Cos(112f * DegToRad),
            (float)Math.Cos(140f * DegToRad)
        };

        private static readonly float[] WallSlideFanSin =
        {
            (float)Math.Sin(28f * DegToRad),
            (float)Math.Sin(56f * DegToRad),
            (float)Math.Sin(84f * DegToRad),
            (float)Math.Sin(112f * DegToRad),
            (float)Math.Sin(140f * DegToRad)
        };

        private struct HabitatSector
        {
            public string Tag;
            public float CenterX;
            public float CenterZ;
            public float RadiusX;
            public float RadiusZ;

            public HabitatSector(string tag, float cx, float cz, float rx, float rz)
            {
                Tag = tag;
                CenterX = cx;
                CenterZ = cz;
                RadiusX = rx;
                RadiusZ = rz;
            }
        }

        private static readonly HabitatSector[] FerrumSectors =
        {
            new HabitatSector("H2_AshDesert", 20f, 380f, 118f, 68f),
            new HabitatSector("H3_PressureGrid", 300f, 260f, 84f, 84f),
            new HabitatSector("H4_IronAqueducts", -160f, 40f, 100f, 76f),
            new HabitatSector("H6_ExcavationPits", 60f, -360f, 104f, 68f),
            new HabitatSector("Road_TransverseViaduct", 30f, 130f, 72f, 20f),
            new HabitatSector("Road_InnerCaldera", -18f, -192f, 20f, 66f),
            new HabitatSector("Road_EastSpiral", 292f, 28f, 18f, 68f),
            new HabitatSector("Road_WestDescent", -254f, 166f, 24f, 58f)
        };

        private static readonly HabitatSector[] NoZeroSectors =
        {
            new HabitatSector("OuterRing_N", 0f, 417f, 18f, 18f),
            new HabitatSector("OuterRing_S", 0f, -417f, 18f, 18f),
            new HabitatSector("OuterRing_E", 417f, 0f, 18f, 18f),
            new HabitatSector("OuterRing_W", -417f, 0f, 18f, 18f),
            new HabitatSector("MiddleRing_N", 0f, 240f, 14f, 14f),
            new HabitatSector("MiddleRing_NE", 170f, 170f, 14f, 14f),
            new HabitatSector("MiddleRing_NW", -170f, 170f, 14f, 14f),
            new HabitatSector("MiddleRing_SE", 170f, -170f, 14f, 14f),
            new HabitatSector("MiddleRing_SW", -170f, -170f, 14f, 14f),
            new HabitatSector("OuterChronoRamp_N", 0f, 327f, 10f, 48f),
            new HabitatSector("OuterChronoRamp_S", 0f, -327f, 10f, 48f),
            new HabitatSector("OuterChronoRamp_E", 327f, 0f, 48f, 10f),
            new HabitatSector("OuterChronoRamp_W", -327f, 0f, 48f, 10f)
        };

        private static readonly HabitatSector[] MiragemSectors =
        {
            new HabitatSector("H2_GlassDunes", 60f, -340f, 112f, 76f),
            new HabitatSector("H4_WhiteCloister", -330f, 80f, 84f, 84f),
            new HabitatSector("H5_OracleChessboard", -60f, 340f, 102f, 80f),
            new HabitatSector("H6_QuartzNeedles", 340f, -60f, 84f, 96f),
            new HabitatSector("Bridge_DunesToQuartz", 220f, -218f, 30f, 30f),
            new HabitatSector("Bridge_CloisterToBoard", -212f, 221f, 30f, 30f)
        };

        private static readonly HabitatSector[] SelvaVyrSectors =
        {
            new HabitatSector("H2_AcidMangrove", 280f, -290f, 84f, 84f),
            new HabitatSector("H3_MushroomForest", -350f, 40f, 78f, 92f),
            new HabitatSector("H5_DraconicNursery", 340f, 80f, 78f, 92f),
            new HabitatSector("H6_NectarSpringRim", -280f, 310f, 76f, 76f),
            new HabitatSector("H4_CanopyOuterRing", 0f, 0f, 104f, 104f),
            new HabitatSector("Bridge_DeltaToMangrove", -20f, -320f, 128f, 14f)
        };

        private static readonly HabitatSector[] FendaDestrocosSectors =
        {
            new HabitatSector("H2_FrigateGraveyard", -60f, -340f, 120f, 70f),
            new HabitatSector("H3_CargoField", 310f, -240f, 102f, 92f),
            new HabitatSector("H4_BattleshipSpine", 0f, 0f, 102f, 92f),
            new HabitatSector("H5_VexCatwalk", -335f, 30f, 96f, 90f),
            new HabitatSector("H6_RealityAnchors", -110f, 290f, 122f, 86f),
            new HabitatSector("Bridge_SpineToCargo", 160f, -109f, 46f, 36f),
            new HabitatSector("Bridge_VexToAnchors", -241f, 173f, 38f, 38f)
        };

        private static readonly HabitatSector[] EclipsePerpetuoSectors =
        {
            new HabitatSector("H2_SolarColonnades", -335f, 10f, 96f, 122f),
            new HabitatSector("H3_OrlaGardens", -225f, 250f, 106f, 82f),
            new HabitatSector("H4_PenumbraRidge", 0f, 0f, 92f, 80f),
            new HabitatSector("H5_PetrifiedNightGrove", 240f, -250f, 108f, 86f),
            new HabitatSector("H6_ObsidianCatacombs", 335f, 25f, 96f, 122f)
        };

        private static readonly HabitatSector[] MarDeNevoaSectors =
        {
            new HabitatSector("H2_RefugeeFreighters_W", -340f, 5f, 24f, 126f),
            new HabitatSector("H2_RefugeeFreighters_M", -245f, 8f, 20f, 118f),
            new HabitatSector("H2_RefugeeFreighters_E", -155f, 12f, 20f, 108f),
            new HabitatSector("H3_IonicSaltReefs_W", -110f, -315f, 64f, 64f),
            new HabitatSector("H3_IonicSaltReefs_E", 145f, -315f, 66f, 66f),
            new HabitatSector("H3_IonicSaltReefs_SE", 330f, -180f, 56f, 56f),
            new HabitatSector("H5_TurbineGraveyard", 310f, 10f, 86f, 86f),
            new HabitatSector("H6_CorsairFlank", -245f, 292f, 126f, 66f)
        };

        public static List<PlanetaryKeepOutZone> BuildFerrumIXKeepOutZones()
        {
            var zones = new List<PlanetaryKeepOutZone>(64)
            {
                // Santuários, Arena do Chefe, Portão Blindado e Antecâmara
                new PlanetaryKeepOutZone(-360f, 340f, 54f),                                               // H1 NW Safe Sanctuary
                new PlanetaryKeepOutZone(-320f, -280f, 68f),                                              // H5 SW South Civic Dome
                new PlanetaryKeepOutZone(FerrumIXWorldData.ArenaCenterX, FerrumIXWorldData.ArenaCenterZ, 78f),       // H7 Kargos Arena + Moat
                new PlanetaryKeepOutZone(FerrumIXWorldData.BlastGateX, FerrumIXWorldData.BlastGateZ, 32f),           // Blast Gate Ramp
                new PlanetaryKeepOutZone(FerrumIXWorldData.AntechamberCenterX, FerrumIXWorldData.AntechamberCenterZ, 38f), // Antechamber Mini-Boss Hub

                // Micro keep-outs de checkpoints, manômetros, baú e santuários
                new PlanetaryKeepOutZone(-60f, 370f, 14f),   // CP_04
                new PlanetaryKeepOutZone(246f, 232f, 14f),   // CP_05
                new PlanetaryKeepOutZone(252f, 290f, 12f),   // Manometer Alpha
                new PlanetaryKeepOutZone(348f, 286f, 12f),   // Manometer Beta
                new PlanetaryKeepOutZone(324f, 210f, 12f),   // Manometer Gamma
                new PlanetaryKeepOutZone(362f, 244f, 10f),   // Chest_03
                new PlanetaryKeepOutZone(34f, 408f, 10f),    // Shrine_02
                new PlanetaryKeepOutZone(286f, 314f, 10f),   // Shrine_03
                new PlanetaryKeepOutZone(-132f, 76f, 10f),   // Shrine_04
                new PlanetaryKeepOutZone(86f, -388f, 10f)    // Shrine_06
            };

            var slots = FerrumIXWorldData.GetWorldAssetSlots();
            if (slots != null)
            {
                for (int i = 0; i < slots.Count; i++)
                {
                    var s = slots[i];
                    if (s == null || !s.SolidCollider) continue;
                    float r = Math.Max(s.ExpectedSizeX, s.ExpectedSizeZ) * 0.65f + 3.0f;
                    zones.Add(new PlanetaryKeepOutZone(s.PosX, s.PosZ, r));
                }
            }

            var staticSpawns = FerrumIXWorldData.GetEnemySpawns();
            if (staticSpawns != null)
            {
                for (int i = 0; i < staticSpawns.Count; i++)
                {
                    var m = staticSpawns[i];
                    if (m == null) continue;
                    zones.Add(new PlanetaryKeepOutZone(m.PosX, m.PosZ, 14.0f));
                }
            }

            return zones;
        }

        public static List<PlanetaryKeepOutZone> BuildNoZeroKeepOutZones()
        {
            var zones = new List<PlanetaryKeepOutZone>(64)
            {
                // Santuários, Disco Central + Barreira de Fase e Arquivo NE
                new PlanetaryKeepOutZone(-300f, -295f, 60f), // SW Memory Dock Safe Sanctuary
                new PlanetaryKeepOutZone(240f, 0f, 60f),     // E Solenne Safe Sanctuary
                new PlanetaryKeepOutZone(0f, 0f, 110f),      // Central Disc + Phase Barrier
                new PlanetaryKeepOutZone(296f, 298f, 38f),   // NE Server Archive Mini-Boss Hub

                // Micro keep-outs de hubs e marcos
                new PlanetaryKeepOutZone(-300f, 298f, 36f),  // Loop 11:00 Hub
                new PlanetaryKeepOutZone(302f, -295f, 32f),  // Hologram Gardens Hub
                new PlanetaryKeepOutZone(-240f, 4f, 26f),    // Metronome Ave West Hub
                new PlanetaryKeepOutZone(10f, -240f, 22f),   // South Gate Checkpoint Hub
                new PlanetaryKeepOutZone(326f, 268f, 12f)    // Chest_03
            };

            var slots = NoZeroWorldData.GetWorldAssetSlots();
            if (slots != null)
            {
                for (int i = 0; i < slots.Count; i++)
                {
                    var s = slots[i];
                    if (s == null || !s.SolidCollider) continue;
                    float r = Math.Max(s.ExpectedSizeX, s.ExpectedSizeZ) * 0.65f + 3.0f;
                    zones.Add(new PlanetaryKeepOutZone(s.PosX, s.PosZ, r));
                }
            }

            var staticSpawns = NoZeroWorldData.GetEnemySpawns();
            if (staticSpawns != null)
            {
                for (int i = 0; i < staticSpawns.Count; i++)
                {
                    var m = staticSpawns[i];
                    if (m == null) continue;
                    zones.Add(new PlanetaryKeepOutZone(m.PosX, m.PosZ, 14.0f));
                }
            }

            return zones;
        }

        public static List<PlanetaryKeepOutZone> BuildMiragemKeepOutZones()
        {
            var zones = new List<PlanetaryKeepOutZone>(64)
            {
                // Santuarios seguros, Arena do Chefe, Selo do Ponto Cego e Antecamara
                new PlanetaryKeepOutZone(MiragemWorldData.PierCenterX, MiragemWorldData.PierCenterZ, 56f),
                new PlanetaryKeepOutZone(MiragemWorldData.OasisCenterX, MiragemWorldData.OasisCenterZ, 56f),
                new PlanetaryKeepOutZone(MiragemWorldData.ArenaCenterX, MiragemWorldData.ArenaCenterZ, 78f),
                new PlanetaryKeepOutZone(MiragemWorldData.SealGateX, MiragemWorldData.SealGateZ, 28f),
                new PlanetaryKeepOutZone(MiragemWorldData.AntechamberCenterX, MiragemWorldData.AntechamberCenterZ, 30f),

                // NPCs e altar nao-solidos
                new PlanetaryKeepOutZone(-320f, -332f, 12f), // NPC_LucienVey
                new PlanetaryKeepOutZone(-336f, 92f, 14f),   // NPC_NoviceElien
                new PlanetaryKeepOutZone(354f, 354f, 14f)    // Altar_FutureCrystal05
            };

            var slots = MiragemWorldData.GetWorldAssetSlots();
            if (slots != null)
            {
                for (int i = 0; i < slots.Count; i++)
                {
                    var s = slots[i];
                    if (s == null || !s.SolidCollider) continue;
                    float r = Math.Max(s.ExpectedSizeX, s.ExpectedSizeZ) * 0.65f + 3.0f;
                    zones.Add(new PlanetaryKeepOutZone(s.PosX, s.PosZ, r));
                }
            }

            var staticSpawns = MiragemWorldData.GetEnemySpawns();
            if (staticSpawns != null)
            {
                for (int i = 0; i < staticSpawns.Count; i++)
                {
                    var m = staticSpawns[i];
                    if (m == null) continue;
                    zones.Add(new PlanetaryKeepOutZone(m.PosX, m.PosZ, 14.0f));
                }
            }

            return zones;
        }

        public static List<PlanetaryKeepOutZone> BuildSelvaVyrKeepOutZones()
        {
            var zones = new List<PlanetaryKeepOutZone>(64)
            {
                // Santuarios seguros, Arena da Draga, Barreira de Esporos e Antecamara
                new PlanetaryKeepOutZone(SelvaVyrWorldData.DeltaCenterX, SelvaVyrWorldData.DeltaCenterZ, 60f),
                new PlanetaryKeepOutZone(SelvaVyrWorldData.SpringCenterX, SelvaVyrWorldData.SpringCenterZ, 52f),
                new PlanetaryKeepOutZone(SelvaVyrWorldData.CanopyCenterX, SelvaVyrWorldData.CanopyCenterZ, 48f),
                new PlanetaryKeepOutZone(SelvaVyrWorldData.ArenaCenterX, SelvaVyrWorldData.ArenaCenterZ, 78f),
                new PlanetaryKeepOutZone(SelvaVyrWorldData.BarrierGateX, SelvaVyrWorldData.BarrierGateZ, 28f),
                new PlanetaryKeepOutZone(SelvaVyrWorldData.AntechamberCenterX, SelvaVyrWorldData.AntechamberCenterZ, 30f),

                // NPCs e altar nao-solidos
                new PlanetaryKeepOutZone(-300f, -350f, 12f),              // NPC_NyraAstria
                new PlanetaryKeepOutZone(344f, 72f, 14f),                 // NPC_CriaAlbina
                new PlanetaryKeepOutZone(SelvaVyrWorldData.ArenaCenterX, 412f, 14f) // Altar_LifeCrystal06
            };

            var slots = SelvaVyrWorldData.GetWorldAssetSlots();
            if (slots != null)
            {
                for (int i = 0; i < slots.Count; i++)
                {
                    var s = slots[i];
                    if (s == null || !s.SolidCollider) continue;
                    float r = Math.Max(s.ExpectedSizeX, s.ExpectedSizeZ) * 0.65f + 3.0f;
                    zones.Add(new PlanetaryKeepOutZone(s.PosX, s.PosZ, r));
                }
            }

            var staticSpawns = SelvaVyrWorldData.GetEnemySpawns();
            if (staticSpawns != null)
            {
                for (int i = 0; i < staticSpawns.Count; i++)
                {
                    var m = staticSpawns[i];
                    if (m == null) continue;
                    zones.Add(new PlanetaryKeepOutZone(m.PosX, m.PosZ, 14.0f));
                }
            }

            return zones;
        }

        public static List<PlanetaryKeepOutZone> BuildFendaDestrocosKeepOutZones()
        {
            var zones = new List<PlanetaryKeepOutZone>(64)
            {
                // Docas seguras, Arena do Cruzador Negro, Eclusa e Antecamara
                new PlanetaryKeepOutZone(FendaDestrocosWorldData.DefaultSpawnX, FendaDestrocosWorldData.DefaultSpawnZ, 62f),
                new PlanetaryKeepOutZone(FendaDestrocosWorldData.ArenaCenterX, FendaDestrocosWorldData.ArenaCenterZ, 78f),
                new PlanetaryKeepOutZone(FendaDestrocosWorldData.AirlockGateX, FendaDestrocosWorldData.AirlockGateZ, 28f),
                new PlanetaryKeepOutZone(210f, 290f, 32f),

                // NPCs e console nao-solidos
                new PlanetaryKeepOutZone(FendaDestrocosWorldData.KieranNpcX, FendaDestrocosWorldData.KieranNpcZ, 12f),
                new PlanetaryKeepOutZone(FendaDestrocosWorldData.VexNpcX, FendaDestrocosWorldData.VexNpcZ, 14f),
                new PlanetaryKeepOutZone(FendaDestrocosWorldData.EclipseMapConsoleX, FendaDestrocosWorldData.EclipseMapConsoleZ, 14f)
            };

            var slots = FendaDestrocosWorldData.GetWorldAssetSlots();
            if (slots != null)
            {
                for (int i = 0; i < slots.Count; i++)
                {
                    var s = slots[i];
                    if (s == null || !s.SolidCollider) continue;
                    float r = Math.Max(s.ExpectedSizeX, s.ExpectedSizeZ) * 0.65f + 3.0f;
                    zones.Add(new PlanetaryKeepOutZone(s.PosX, s.PosZ, r));
                }
            }

            var staticSpawns = FendaDestrocosWorldData.GetEnemySpawns();
            if (staticSpawns != null)
            {
                for (int i = 0; i < staticSpawns.Count; i++)
                {
                    var m = staticSpawns[i];
                    if (m == null) continue;
                    zones.Add(new PlanetaryKeepOutZone(m.PosX, m.PosZ, 14.0f));
                }
            }

            return zones;
        }

        public static List<PlanetaryKeepOutZone> BuildEclipsePerpetuoKeepOutZones()
        {
            var zones = new List<PlanetaryKeepOutZone>(64)
            {
                // Portao Sul seguro, Patio Solar seguro, Arena da Catedral, Portao de Obsidiana e Antecamara
                new PlanetaryKeepOutZone(EclipsePerpetuoWorldData.DefaultSpawnX, EclipsePerpetuoWorldData.DefaultSpawnZ, 58f),
                new PlanetaryKeepOutZone(-240f, -260f, 65f),
                new PlanetaryKeepOutZone(EclipsePerpetuoWorldData.ArenaCenterX, EclipsePerpetuoWorldData.ArenaCenterZ, 78f),
                new PlanetaryKeepOutZone(EclipsePerpetuoWorldData.ObsidianGateX, EclipsePerpetuoWorldData.ObsidianGateZ, 28f),
                new PlanetaryKeepOutZone(0f, 245f, 30f),

                // NPCs e altar nao-solidos
                new PlanetaryKeepOutZone(EclipsePerpetuoWorldData.SeleneNpcX, EclipsePerpetuoWorldData.SeleneNpcZ, 14f),
                new PlanetaryKeepOutZone(EclipsePerpetuoWorldData.NoxianNpcX, EclipsePerpetuoWorldData.NoxianNpcZ, 14f),
                new PlanetaryKeepOutZone(EclipsePerpetuoWorldData.IrmaOrlaNpcX, EclipsePerpetuoWorldData.IrmaOrlaNpcZ, 14f),
                new PlanetaryKeepOutZone(EclipsePerpetuoWorldData.PolarityAltarX, EclipsePerpetuoWorldData.PolarityAltarZ, 14f)
            };

            var slots = EclipsePerpetuoWorldData.GetWorldAssetSlots();
            if (slots != null)
            {
                for (int i = 0; i < slots.Count; i++)
                {
                    var s = slots[i];
                    if (s == null || !s.SolidCollider) continue;
                    float r = Math.Max(s.ExpectedSizeX, s.ExpectedSizeZ) * 0.65f + 3.0f;
                    zones.Add(new PlanetaryKeepOutZone(s.PosX, s.PosZ, r));
                }
            }

            var staticSpawns = EclipsePerpetuoWorldData.GetEnemySpawns();
            if (staticSpawns != null)
            {
                for (int i = 0; i < staticSpawns.Count; i++)
                {
                    var m = staticSpawns[i];
                    if (m == null) continue;
                    zones.Add(new PlanetaryKeepOutZone(m.PosX, m.PosZ, 14.0f));
                }
            }

            return zones;
        }

        public static List<PlanetaryKeepOutZone> BuildMarDeNevoaKeepOutZones()
        {
            var zones = new List<PlanetaryKeepOutZone>(64)
            {
                // Proa segura, Farol central (enigma), Arena do Encouracado Imperial
                new PlanetaryKeepOutZone(-350f, -310f, 62f),
                new PlanetaryKeepOutZone(MarDeNevoaWorldData.LighthouseCenterX, MarDeNevoaWorldData.LighthouseCenterZ, 38f),
                new PlanetaryKeepOutZone(MarDeNevoaWorldData.ArenaCenterX, MarDeNevoaWorldData.ArenaCenterZ, 78f),

                // NPCs e altar nao-solidos
                new PlanetaryKeepOutZone(-330f, -290f, 12f), // NPC_DarianLocke
                new PlanetaryKeepOutZone(68f, 268f, 14f),    // NPC_ConvoyDilemma
                new PlanetaryKeepOutZone(MarDeNevoaWorldData.ArenaCenterX, MarDeNevoaWorldData.ArenaCenterZ + 38f, 14f) // Altar_LivingSextant
            };

            var slots = MarDeNevoaWorldData.GetWorldAssetSlots();
            if (slots != null)
            {
                for (int i = 0; i < slots.Count; i++)
                {
                    var s = slots[i];
                    if (s == null || !s.SolidCollider) continue;
                    float r = Math.Max(s.ExpectedSizeX, s.ExpectedSizeZ) * 0.65f + 3.0f;
                    zones.Add(new PlanetaryKeepOutZone(s.PosX, s.PosZ, r));
                }
            }

            var staticSpawns = MarDeNevoaWorldData.GetEnemySpawns();
            if (staticSpawns != null)
            {
                for (int i = 0; i < staticSpawns.Count; i++)
                {
                    var m = staticSpawns[i];
                    if (m == null) continue;
                    zones.Add(new PlanetaryKeepOutZone(m.PosX, m.PosZ, 14.0f));
                }
            }

            return zones;
        }

        public static bool IsSafeWalkableSpot(
            float x,
            float z,
            IReadOnlyList<PlanetaryKeepOutZone> keepOuts,
            PlanetaryFloorSampler sampleFloor,
            out float floorY)
        {
            floorY = 0f;
            if (sampleFloor == null) return false;
            if (!IsFinite(x) || !IsFinite(z)) return false;
            if (Math.Abs(x) > WorldLimitMeters || Math.Abs(z) > WorldLimitMeters) return false;

            if (!IsWalkableWithMargin(x, z, sampleFloor, out floorY))
                return false;

            if (IsInsideKeepOut(x, z, keepOuts, KeepOutClearanceMargin))
                return false;

            return true;
        }

        public static List<PlanetarySpawnRecord> GenerateInitialMapSpawns(
            PlanetaryMonsterMapId mapId,
            int seed,
            IReadOnlyList<PlanetaryKeepOutZone> keepOuts,
            float heroStartX,
            float heroStartZ,
            PlanetaryFloorSampler sampleFloor,
            PlanetaryBoundaryBlocker isGateBlocked)
        {
            var speciesList = PlanetaryMonsterCatalog.GetSpeciesForMap(mapId);
            int expectedTotal = PlanetaryMonsterCatalog.GetTotalSpawnCountForMap(mapId);
            var results = new List<PlanetarySpawnRecord>(expectedTotal);
            if (sampleFloor == null || speciesList == null || speciesList.Count == 0)
                return results;

            var placedX = new List<float>(expectedTotal);
            var placedZ = new List<float>(expectedTotal);
            var placedSep = new List<float>(expectedTotal);

            uint rng = (uint)(seed ^ unchecked((int)0x9E3779B9));
            if (rng == 0u) rng = 0x6D2B79F5u;

            int globalIdx = 0;
            for (int s = 0; s < speciesList.Count; s++)
            {
                var def = speciesList[s];
                if (def == null) continue;
                int count = Math.Max(0, def.SpawnCountPerMap);

                for (int inst = 0; inst < count; inst++)
                {
                    float chosenX = 0f, chosenZ = 0f, chosenFloorY = 0f;
                    string chosenTag = GetDefaultHabitatTag(mapId);
                    bool placed = false;

                    // 1) Poisson-Disc estratificado (160 tentativas por monstro)
                    for (int attempt = 0; attempt < 160; attempt++)
                    {
                        SampleStratifiedCandidate(mapId, globalIdx, attempt, ref rng,
                            out float candX, out float candZ, out string habTag);

                        if (IsCandidateBlockedByMapRules(mapId, candX, candZ))
                            continue;
                        if (isGateBlocked != null && isGateBlocked(heroStartX, heroStartZ, candX, candZ))
                            continue;
                        if (Dist2D(candX, candZ, heroStartX, heroStartZ) < InitialPlayerClearanceMeters)
                            continue;
                        if (!IsSafeWalkableSpot(candX, candZ, keepOuts, sampleFloor, out float floorY))
                            continue;
                        if (!CheckPairwiseSpacing(candX, candZ, def.SeparationRadiusMeters, placedX, placedZ, placedSep, strict: true))
                            continue;

                        chosenX = candX;
                        chosenZ = candZ;
                        chosenFloorY = floorY;
                        chosenTag = habTag;
                        placed = true;
                        break;
                    }

                    // 2) Fallback determinístico em espiral áurea (estrito -> relaxado -> mínimo)
                    if (!placed)
                    {
                        for (int pass = 0; pass < 3 && !placed; pass++)
                        {
                            bool strict = pass == 0;
                            bool relaxed = pass == 1;
                            float keepMargin = pass == 2 ? KeepOutClearanceMargin * 0.5f : KeepOutClearanceMargin;

                            for (int k = 0; k < 360; k++)
                            {
                                SampleSpiralCandidate(mapId, globalIdx, k, out float candX, out float candZ, out string habTag);

                                if (IsCandidateBlockedByMapRules(mapId, candX, candZ))
                                    continue;
                                if (isGateBlocked != null && isGateBlocked(heroStartX, heroStartZ, candX, candZ))
                                    continue;
                                if (Dist2D(candX, candZ, heroStartX, heroStartZ) < InitialPlayerClearanceMeters * (pass == 2 ? 0.75f : 1f))
                                    continue;
                                if (!IsWalkableWithMargin(candX, candZ, sampleFloor, out float floorY))
                                    continue;
                                if (IsInsideKeepOut(candX, candZ, keepOuts, keepMargin))
                                    continue;

                                if (strict)
                                {
                                    if (!CheckPairwiseSpacing(candX, candZ, def.SeparationRadiusMeters, placedX, placedZ, placedSep, strict: true))
                                        continue;
                                }
                                else if (relaxed)
                                {
                                    if (!CheckPairwiseSpacing(candX, candZ, def.SeparationRadiusMeters, placedX, placedZ, placedSep, strict: false, mult: 1.8f))
                                        continue;
                                }
                                else
                                {
                                    if (!CheckPairwiseSpacing(candX, candZ, def.SeparationRadiusMeters, placedX, placedZ, placedSep, strict: false, mult: 1.0f))
                                        continue;
                                }

                                chosenX = candX;
                                chosenZ = candZ;
                                chosenFloorY = floorY;
                                chosenTag = habTag;
                                placed = true;
                                break;
                            }
                        }
                    }

                    // 3) Garantia final de ponto caminhável válido (mantendo bloqueio de portões e keep-outs)
                    if (!placed)
                    {
                        for (int k = 0; k < 480; k++)
                        {
                            SampleSpiralCandidate(mapId, globalIdx + 37, k, out float candX, out float candZ, out string habTag);
                            if (IsCandidateBlockedByMapRules(mapId, candX, candZ))
                                continue;
                            if (isGateBlocked != null && isGateBlocked(heroStartX, heroStartZ, candX, candZ))
                                continue;
                            if (IsInsideKeepOut(candX, candZ, keepOuts, KeepOutClearanceMargin))
                                continue;
                            float fy = sampleFloor(candX, candZ, out bool ok);
                            if (!ok || !IsFinite(fy)) continue;
                            chosenX = candX;
                            chosenZ = candZ;
                            chosenFloorY = fy;
                            chosenTag = habTag;
                            placed = true;
                            break;
                        }
                    }

                    int level = mapId == PlanetaryMonsterMapId.NoZero
                        ? MapDepthLevelRules.ComputeRadialDepthLevel(chosenX, chosenZ, 0f, 0f, OuterFrontierMaxRadiusMeters, 110f, def.MinLevel, def.MaxLevel)
                        : MapDepthLevelRules.ComputeLinearDepthLevel(chosenX, chosenZ, heroStartX, heroStartZ, InitialPlayerClearanceMeters, OuterFrontierMaxRadiusMeters, def.MinLevel, def.MaxLevel);

                    float yaw = Next01(ref rng) * TwoPi;
                    placedX.Add(chosenX);
                    placedZ.Add(chosenZ);
                    placedSep.Add(def.SeparationRadiusMeters);

                    results.Add(new PlanetarySpawnRecord
                    {
                        SpeciesId = def.SpeciesId,
                        InstanceIndex = inst,
                        Level = level,
                        X = chosenX,
                        Y = chosenFloorY + def.HoverHeightMeters,
                        Z = chosenZ,
                        FloorY = chosenFloorY,
                        YawRad = yaw,
                        AnchorX = chosenX,
                        AnchorZ = chosenZ,
                        HabitatTag = chosenTag
                    });

                    globalIdx++;
                }
            }

            return results;
        }

        public static bool FindRespawnSpot(
            PlanetaryMonsterMapId mapId,
            int seed,
            PlanetaryMonsterSpeciesDef species,
            IReadOnlyList<PlanetaryKeepOutZone> keepOuts,
            float heroX,
            float heroZ,
            IReadOnlyList<PlanetaryMotionAgent> liveAgents,
            PlanetaryFloorSampler sampleFloor,
            PlanetaryBoundaryBlocker isGateBlocked,
            out float outX,
            out float outY,
            out float outZ,
            out float outFloorY)
        {
            outX = 0f;
            outY = 0f;
            outZ = 0f;
            outFloorY = 0f;

            if (species == null || sampleFloor == null) return false;

            uint rng = (uint)(seed ^ unchecked((int)0x85EBCA6B));
            if (rng == 0u) rng = 0x27D4EB2Fu;

            // 1) Tentativas aleatórias estratificadas respeitando distância do herói e outros monstros vivos
            for (int attempt = 0; attempt < 128; attempt++)
            {
                SampleStratifiedCandidate(mapId, seed + attempt, attempt, ref rng,
                    out float candX, out float candZ, out _);

                if (IsCandidateBlockedByMapRules(mapId, candX, candZ))
                    continue;
                if (isGateBlocked != null && isGateBlocked(heroX, heroZ, candX, candZ))
                    continue;
                if (Dist2D(candX, candZ, heroX, heroZ) < RespawnPlayerClearanceMeters)
                    continue;
                if (!IsSafeWalkableSpot(candX, candZ, keepOuts, sampleFloor, out float floorY))
                    continue;
                if (!CheckRespawnSpacing(candX, candZ, species.SeparationRadiusMeters, liveAgents, strict: true))
                    continue;

                outX = candX;
                outZ = candZ;
                outFloorY = floorY;
                outY = floorY + species.HoverHeightMeters;
                return true;
            }

            // 2) Fallback determinístico em espiral áurea
            for (int pass = 0; pass < 2; pass++)
            {
                bool strict = pass == 0;
                for (int k = 0; k < 320; k++)
                {
                    SampleSpiralCandidate(mapId, seed, k, out float candX, out float candZ, out _);

                    if (IsCandidateBlockedByMapRules(mapId, candX, candZ))
                        continue;
                    if (isGateBlocked != null && isGateBlocked(heroX, heroZ, candX, candZ))
                        continue;
                    if (Dist2D(candX, candZ, heroX, heroZ) < RespawnPlayerClearanceMeters)
                        continue;
                    if (!IsSafeWalkableSpot(candX, candZ, keepOuts, sampleFloor, out float floorY))
                        continue;
                    if (!CheckRespawnSpacing(candX, candZ, species.SeparationRadiusMeters, liveAgents, strict))
                        continue;

                    outX = candX;
                    outZ = candZ;
                    outFloorY = floorY;
                    outY = floorY + species.HoverHeightMeters;
                    return true;
                }
            }

            return false;
        }

        public static void ComputeAntiClumpRepulsion(
            IList<PlanetaryMotionAgent> agents,
            int index,
            out float fx,
            out float fz)
        {
            fx = 0f;
            fz = 0f;
            if (agents == null || index < 0 || index >= agents.Count) return;

            var self = agents[index];
            if (self == null || !self.Alive || !IsFinite(self.X) || !IsFinite(self.Z)) return;

            float sepA = IsFinite(self.SeparationRadius) ? Math.Max(0.5f, self.SeparationRadius) : 0.5f;

            for (int j = 0; j < agents.Count; j++)
            {
                if (j == index) continue;
                var other = agents[j];
                if (other == null || !other.Alive || !IsFinite(other.X) || !IsFinite(other.Z)) continue;

                float sepB = IsFinite(other.SeparationRadius) ? Math.Max(0.5f, other.SeparationRadius) : 0.5f;
                float hardDist = sepA + sepB;
                float softDist = hardDist * SoftRepulsionMultiplier;

                float dx = self.X - other.X;
                float dz = self.Z - other.Z;
                float distSq = dx * dx + dz * dz;
                if (distSq >= softDist * softDist) continue;

                float nx, nz, dist;
                if (distSq < 1e-6f)
                {
                    float angle = index * 1.73f + j * 2.41f;
                    nx = (float)Math.Cos(angle);
                    nz = (float)Math.Sin(angle);
                    dist = 0.001f;
                }
                else
                {
                    dist = (float)Math.Sqrt(distSq);
                    nx = dx / dist;
                    nz = dz / dist;
                }

                // Camada 1: Repulsão suave quadrática + swirl tangencial alternado
                float denom = Math.Max(0.1f, softDist - hardDist * 0.15f);
                float softNorm = Clamp01((softDist - dist) / denom);
                float softMag = softNorm * softNorm * SoftRepulsionStrength;
                fx += nx * softMag;
                fz += nz * softMag;

                float swirlSign = ((index + j) & 1) == 0 ? 1f : -1f;
                float tx = -nz * swirlSign;
                float tz = nx * swirlSign;
                fx += tx * (softNorm * TangentialSwirlStrength);
                fz += tz * (softNorm * TangentialSwirlStrength);

                // Camada 2: Repulsão dura cúbica dentro de (sepA + sepB)
                if (dist < hardDist)
                {
                    float hardNorm = Clamp01((hardDist - dist) / Math.Max(0.1f, hardDist));
                    float hardMag = hardNorm * hardNorm * hardNorm * HardRepulsionStrength;
                    fx += nx * hardMag;
                    fz += nz * hardMag;
                }
            }

            float magSq = fx * fx + fz * fz;
            if (magSq > MaxAntiClumpAccel * MaxAntiClumpAccel)
            {
                float inv = MaxAntiClumpAccel / (float)Math.Sqrt(magSq);
                fx *= inv;
                fz *= inv;
            }
        }

        public static void StepPlanetaryLocomotion(
            IList<PlanetaryMotionAgent> agents,
            int index,
            float dt,
            float heroX,
            float heroZ,
            bool combatActive,
            bool isAggroed,
            IReadOnlyList<PlanetaryKeepOutZone> keepOuts,
            PlanetaryFloorSampler sampleFloor,
            PlanetaryBoundaryBlocker isGateBlocked,
            ref uint rngState)
        {
            StepPlanetaryLocomotionCore(
                agents, index, dt, heroX, heroZ, combatActive, isAggroed,
                keepOuts, sampleFloor, isGateBlocked, mapId: null, ref rngState);
        }

        public static void StepPlanetaryLocomotion(
            IList<PlanetaryMotionAgent> agents,
            int index,
            float dt,
            float heroX,
            float heroZ,
            bool combatActive,
            bool isAggroed,
            IReadOnlyList<PlanetaryKeepOutZone> keepOuts,
            PlanetaryFloorSampler sampleFloor,
            PlanetaryBoundaryBlocker isGateBlocked,
            PlanetaryMonsterMapId mapId,
            ref uint rngState)
        {
            StepPlanetaryLocomotionCore(
                agents, index, dt, heroX, heroZ, combatActive, isAggroed,
                keepOuts, sampleFloor, isGateBlocked, mapId, ref rngState);
        }

        private static void StepPlanetaryLocomotionCore(
            IList<PlanetaryMotionAgent> agents,
            int index,
            float dt,
            float heroX,
            float heroZ,
            bool combatActive,
            bool isAggroed,
            IReadOnlyList<PlanetaryKeepOutZone> keepOuts,
            PlanetaryFloorSampler sampleFloor,
            PlanetaryBoundaryBlocker isGateBlocked,
            PlanetaryMonsterMapId? mapId,
            ref uint rngState)
        {
            if (agents == null || index < 0 || index >= agents.Count) return;
            var a = agents[index];
            if (a == null || !a.Alive || !IsFinite(a.X) || !IsFinite(a.Z)) return;
            if (dt <= 0f || !IsFinite(dt)) return;
            if (dt > 0.1f) dt = 0.1f;

            if (!IsFinite(a.Vx)) a.Vx = 0f;
            if (!IsFinite(a.Vz)) a.Vz = 0f;
            if (rngState == 0u) rngState = 0x9E3779B9u;

            float maxSpeed = IsFinite(a.MoveSpeed) ? Math.Max(0.5f, a.MoveSpeed) : 4.6f;
            bool isAirborne = a.LocomotionMode != PlanetaryMonsterLocomotionMode.Grounded;

            a.BobPhase += dt * (a.LocomotionMode == PlanetaryMonsterLocomotionMode.Floating3D ? 1.55f : 1.95f);
            if (a.BobPhase > TwoPi) a.BobPhase -= TwoPi;

            ComputeAntiClumpRepulsion(agents, index, out float repX, out float repZ);

            float desiredVx = 0f;
            float desiredVz = 0f;
            bool retreating = false;

            if (a.Casting || a.Defending)
            {
                // Mantém postura firme durante conjuração/defesa com leve acomodação anti-clump
                repX *= 0.25f;
                repZ *= 0.25f;
                desiredVx = 0f;
                desiredVz = 0f;
            }
            else if (combatActive && isAggroed && IsFinite(heroX) && IsFinite(heroZ))
            {
                float toX = heroX - a.X;
                float toZ = heroZ - a.Z;
                float dist = (float)Math.Sqrt(toX * toX + toZ * toZ);
                float pref = Math.Max(2.8f, a.PreferredRange);

                if (pref <= 5.5f)
                {
                    // Corpo a corpo: slot angular de flanqueamento ao redor do herói para evitar empilhamento
                    float flankAngle = (index * GoldenAngleRad) % TwoPi;
                    float targetX = heroX + (float)Math.Cos(flankAngle) * pref;
                    float targetZ = heroZ + (float)Math.Sin(flankAngle) * pref;
                    float dx = targetX - a.X;
                    float dz = targetZ - a.Z;
                    float dSlot = (float)Math.Sqrt(dx * dx + dz * dz);
                    if (dSlot > 0.75f)
                    {
                        float speedScale = Clamp01(dSlot / 3.0f);
                        desiredVx = (dx / dSlot) * maxSpeed * Math.Max(0.45f, speedScale);
                        desiredVz = (dz / dSlot) * maxSpeed * Math.Max(0.45f, speedScale);
                    }
                }
                else
                {
                    // À distância / magia: kiting tático com strafe tangencial
                    float nx = dist > 0.001f ? toX / dist : 1f;
                    float nz = dist > 0.001f ? toZ / dist : 0f;
                    float strafeSign = (index & 1) == 0 ? 1f : -1f;
                    float tx = -nz * strafeSign;
                    float tz = nx * strafeSign;

                    float radialFactor = 0f;
                    if (dist < pref * 0.80f) radialFactor = -0.85f;
                    else if (dist > pref * 1.15f) radialFactor = 0.90f;

                    float steerX = nx * radialFactor + tx * 0.55f;
                    float steerZ = nz * radialFactor + tz * 0.55f;
                    float steerLen = (float)Math.Sqrt(steerX * steerX + steerZ * steerZ);
                    if (steerLen > 0.001f)
                    {
                        desiredVx = (steerX / steerLen) * (maxSpeed * 0.78f);
                        desiredVz = (steerZ / steerLen) * (maxSpeed * 0.78f);
                    }
                }
            }
            else
            {
                // Fora de combate: ritmo natural entre caminhada aleatória (5-11s) e pausa idle (2.2-4.8s)
                if (a.IdlePauseSec > 0f)
                {
                    a.IdlePauseSec -= dt;
                    desiredVx = 0f;
                    desiredVz = 0f;
                }
                else
                {
                    a.WanderTimerSec -= dt;
                    float dTarget = Dist2D(a.X, a.Z, a.WanderTargetX, a.WanderTargetZ);
                    if (a.WanderTimerSec <= 0f || dTarget < 2.2f || !a.HasWanderTarget)
                    {
                        if (a.WanderTimerSec <= 0f && dTarget < 8f)
                        {
                            // Transiciona suavemente para uma pausa de observação / idle
                            a.IdlePauseSec = 2.2f + Next01(ref rngState) * 2.6f;
                        }

                        PickNextWanderTarget(a, mapId, keepOuts, sampleFloor, isGateBlocked, ref rngState);
                        a.WanderTimerSec = 5.0f + Next01(ref rngState) * 6.0f;
                    }

                    if (a.IdlePauseSec <= 0f)
                    {
                        float wx = a.WanderTargetX - a.X;
                        float wz = a.WanderTargetZ - a.Z;
                        float wDist = (float)Math.Sqrt(wx * wx + wz * wz);
                        if (wDist > 0.5f)
                        {
                            float wanderSpeed = maxSpeed * 0.58f;
                            desiredVx = (wx / wDist) * wanderSpeed;
                            desiredVz = (wz / wDist) * wanderSpeed;
                        }
                    }
                }

                // Leash suave para retornar ao setor natal se for puxado além de MaxLeashMeters
                float dAnchor = Dist2D(a.X, a.Z, a.AnchorX, a.AnchorZ);
                if (dAnchor > MaxLeashMeters && dAnchor > 0.001f)
                {
                    retreating = true;
                    float lx = (a.AnchorX - a.X) / dAnchor;
                    float lz = (a.AnchorZ - a.Z) / dAnchor;
                    float leashForce = Math.Min(18f, (dAnchor - MaxLeashMeters) * 0.8f);
                    repX += lx * leashForce;
                    repZ += lz * leashForce;
                }
            }

            // Desvio suave de keep-outs: amplo fora de combate; em aggro, apenas empurrão suave se já estiver dentro do núcleo
            if (keepOuts != null)
            {
                for (int i = 0; i < keepOuts.Count; i++)
                {
                    var z = keepOuts[i];
                    if (!IsFinite(z.X) || !IsFinite(z.Z) || !IsFinite(z.Radius) || z.Radius < 0f)
                        continue;

                    float coreR = z.Radius + KeepOutClearanceMargin;
                    float dx = a.X - z.X;
                    float dz = a.Z - z.Z;
                    float dSq = dx * dx + dz * dz;

                    if (!isAggroed)
                    {
                        float avoidR = coreR + 6.0f;
                        if (dSq >= avoidR * avoidR) continue;

                        float d = dSq > 1e-5f ? (float)Math.Sqrt(dSq) : 0.01f;
                        float nx = dSq > 1e-5f ? dx / d : (float)Math.Cos(index * GoldenAngleRad);
                        float nz = dSq > 1e-5f ? dz / d : (float)Math.Sin(index * GoldenAngleRad);
                        float pen = Clamp01((avoidR - d) / 10.0f);
                        float push = pen * (d < coreR ? 24f : 9f);
                        repX += nx * push;
                        repZ += nz * push;
                    }
                    else if (dSq < coreR * coreR)
                    {
                        float d = dSq > 1e-5f ? (float)Math.Sqrt(dSq) : 0.01f;
                        float nx = dSq > 1e-5f ? dx / d : (float)Math.Cos(index * GoldenAngleRad);
                        float nz = dSq > 1e-5f ? dz / d : (float)Math.Sin(index * GoldenAngleRad);
                        float pen = Clamp01((coreR - d) / Math.Max(1.0f, coreR));
                        float push = 4f + pen * 10f;
                        repX += nx * push;
                        repZ += nz * push;
                    }
                }
            }

            // Integração suave de velocidade
            float accelX = (desiredVx - a.Vx) * 3.8f + repX;
            float accelZ = (desiredVz - a.Vz) * 3.8f + repZ;
            a.Vx += accelX * dt;
            a.Vz += accelZ * dt;

            if (!IsFinite(a.Vx) || !IsFinite(a.Vz))
            {
                a.Vx = 0f;
                a.Vz = 0f;
            }

            float speed = (float)Math.Sqrt(a.Vx * a.Vx + a.Vz * a.Vz);
            if (speed > maxSpeed)
            {
                float inv = maxSpeed / speed;
                a.Vx *= inv;
                a.Vz *= inv;
                speed = maxSpeed;
            }
            else if (speed < 0.05f && Math.Abs(desiredVx) < 0.01f && Math.Abs(desiredVz) < 0.01f)
            {
                a.Vx = 0f;
                a.Vz = 0f;
                speed = 0f;
            }

            float nextX = a.X + a.Vx * dt;
            float nextZ = a.Z + a.Vz * dt;
            bool moved = false;

            if (CanStepTo(a.X, a.Z, nextX, nextZ, keepOuts, sampleFloor, isGateBlocked, out float fy))
            {
                a.X = nextX;
                a.Z = nextZ;
                if (sampleFloor != null && IsFinite(fy))
                    a.FloorY = fy;
                moved = true;
            }
            else
            {
                moved = TrySlideOrDetour(
                    a, index, dt, nextX, nextZ, speed, desiredVx, desiredVz, maxSpeed,
                    isAggroed, mapId, keepOuts, sampleFloor, isGateBlocked, ref rngState);
            }

            // Atualiza altura vertical com bob suave 3D para criaturas levitantes/flutuantes
            if (isAirborne)
            {
                float bobAmp = a.LocomotionMode == PlanetaryMonsterLocomotionMode.Floating3D ? 0.28f : 0.18f;
                a.Y = a.FloorY + a.HoverHeight + (float)Math.Sin(a.BobPhase) * bobAmp;
            }
            else
            {
                a.Y = a.FloorY;
            }

            // Rotação suave de orientação (Yaw) e inclinação lateral (RollDeg) ao curvar
            float prevYaw = a.YawRad;
            float targetYaw = prevYaw;
            bool faceHeroWhileKiting = combatActive && isAggroed && !retreating && a.PreferredRange > 5.5f;
            if ((combatActive && isAggroed && speed < 0.8f) || faceHeroWhileKiting)
            {
                float hx = heroX - a.X;
                float hz = heroZ - a.Z;
                if (hx * hx + hz * hz > 0.01f)
                    targetYaw = (float)Math.Atan2(hx, hz);
            }
            else if (moved && speed > 0.35f)
            {
                targetYaw = (float)Math.Atan2(a.Vx, a.Vz);
            }

            float yawDiff = WrapAngleRad(targetYaw - prevYaw);
            float maxTurn = (a.LocomotionMode == PlanetaryMonsterLocomotionMode.Floating3D ? 3.2f : 4.6f) * dt;
            float stepYaw = ClampFloat(yawDiff, -maxTurn, maxTurn);
            a.YawRad = WrapAngleRad(prevYaw + stepYaw);

            if (isAirborne)
            {
                float turnRate = stepYaw / Math.Max(0.001f, dt);
                float targetRoll = ClampFloat(-turnRate * 14f, -18f, 18f);
                a.RollDeg = a.RollDeg + (targetRoll - a.RollDeg) * Clamp01(dt * 8f);
            }
            else
            {
                a.RollDeg = 0f;
            }
        }

        public static void EnforcePlanetaryPairwiseSeparation(
            IList<PlanetaryMotionAgent> agents,
            PlanetaryFloorSampler sampleFloor,
            PlanetaryBoundaryBlocker isGateBlocked,
            int iterations = 6)
        {
            EnforcePlanetaryPairwiseSeparation(agents, null, sampleFloor, isGateBlocked, iterations);
        }

        public static void EnforcePlanetaryPairwiseSeparation(
            IList<PlanetaryMotionAgent> agents,
            IReadOnlyList<PlanetaryKeepOutZone> keepOuts,
            PlanetaryFloorSampler sampleFloor,
            PlanetaryBoundaryBlocker isGateBlocked,
            int iterations = 6)
        {
            if (agents == null || agents.Count <= 1 || iterations <= 0) return;

            int count = agents.Count;
            for (int iter = 0; iter < iterations; iter++)
            {
                bool anyOverlap = false;
                for (int i = 0; i < count; i++)
                {
                    var a = agents[i];
                    if (a == null || !a.Alive || !IsFinite(a.X) || !IsFinite(a.Z)) continue;
                    float rA = IsFinite(a.SeparationRadius) ? Math.Max(0.5f, a.SeparationRadius) : 0.5f;

                    for (int j = i + 1; j < count; j++)
                    {
                        var b = agents[j];
                        if (b == null || !b.Alive || !IsFinite(b.X) || !IsFinite(b.Z)) continue;
                        float rB = IsFinite(b.SeparationRadius) ? Math.Max(0.5f, b.SeparationRadius) : 0.5f;

                        float minDist = rA + rB;
                        float dx = a.X - b.X;
                        float dz = a.Z - b.Z;
                        float distSq = dx * dx + dz * dz;
                        if (distSq >= minDist * minDist) continue;

                        anyOverlap = true;
                        float nx, nz, dist;
                        if (distSq < 1e-6f)
                        {
                            float ang = i * GoldenAngleRad + j * 0.71f;
                            nx = (float)Math.Cos(ang);
                            nz = (float)Math.Sin(ang);
                            dist = 0f;
                        }
                        else
                        {
                            dist = (float)Math.Sqrt(distSq);
                            nx = dx / dist;
                            nz = dz / dist;
                        }

                        float overlap = (minDist - dist) * 1.005f;
                        float half = overlap * 0.5f;

                        float aNextX = a.X + nx * half;
                        float aNextZ = a.Z + nz * half;
                        float bNextX = b.X - nx * half;
                        float bNextZ = b.Z - nz * half;

                        bool aOk = CanRelaxTo(a.X, a.Z, aNextX, aNextZ, keepOuts, sampleFloor, isGateBlocked, out float aFy);
                        bool bOk = CanRelaxTo(b.X, b.Z, bNextX, bNextZ, keepOuts, sampleFloor, isGateBlocked, out float bFy);

                        if (aOk && bOk)
                        {
                            ApplyRelaxedPosition(a, aNextX, aNextZ, aFy);
                            ApplyRelaxedPosition(b, bNextX, bNextZ, bFy);
                        }
                        else if (aOk && !bOk)
                        {
                            float aFullX = a.X + nx * overlap;
                            float aFullZ = a.Z + nz * overlap;
                            if (CanRelaxTo(a.X, a.Z, aFullX, aFullZ, keepOuts, sampleFloor, isGateBlocked, out float aFullFy))
                                ApplyRelaxedPosition(a, aFullX, aFullZ, aFullFy);
                            else
                                ApplyRelaxedPosition(a, aNextX, aNextZ, aFy);
                        }
                        else if (!aOk && bOk)
                        {
                            float bFullX = b.X - nx * overlap;
                            float bFullZ = b.Z - nz * overlap;
                            if (CanRelaxTo(b.X, b.Z, bFullX, bFullZ, keepOuts, sampleFloor, isGateBlocked, out float bFullFy))
                                ApplyRelaxedPosition(b, bFullX, bFullZ, bFullFy);
                            else
                                ApplyRelaxedPosition(b, bNextX, bNextZ, bFy);
                        }
                        else
                        {
                            // Quando ambos falham na normal reta (ex.: parede diagonal/corredor estreito),
                            // tenta separar deslizando em leque (+-28, +-56, +-84 graus) sem violar piso/portão/keep-out.
                            float prefSign = ((i + j) & 1) == 0 ? 1f : -1f;
                            if (!TryRelaxAlongFan(a, nx, nz, overlap, prefSign, keepOuts, sampleFloor, isGateBlocked)
                                && !TryRelaxAlongFan(b, -nx, -nz, overlap, -prefSign, keepOuts, sampleFloor, isGateBlocked))
                            {
                                TryRelaxAlongFan(a, nx, nz, half, prefSign, keepOuts, sampleFloor, isGateBlocked);
                                TryRelaxAlongFan(b, -nx, -nz, half, -prefSign, keepOuts, sampleFloor, isGateBlocked);
                            }
                        }
                    }
                }

                if (!anyOverlap) break;
            }
        }

        private static bool TryRelaxAlongFan(
            PlanetaryMotionAgent agent,
            float nx,
            float nz,
            float distance,
            float preferredSide,
            IReadOnlyList<PlanetaryKeepOutZone> keepOuts,
            PlanetaryFloorSampler sampleFloor,
            PlanetaryBoundaryBlocker isGateBlocked)
        {
            // Usa somente os 3 primeiros ângulos (28, 56, 84 graus): cos > 0 garante afastamento líquido na normal
            for (int k = 0; k < 3; k++)
            {
                float cos = WallSlideFanCos[k];
                float sinBase = WallSlideFanSin[k];
                for (int s = 0; s < 2; s++)
                {
                    float side = s == 0 ? preferredSide : -preferredSide;
                    float sin = sinBase * side;
                    float rdx = nx * cos - nz * sin;
                    float rdz = nx * sin + nz * cos;
                    float candX = agent.X + rdx * distance;
                    float candZ = agent.Z + rdz * distance;
                    if (!CanRelaxTo(agent.X, agent.Z, candX, candZ, keepOuts, sampleFloor, isGateBlocked, out float fy))
                        continue;

                    ApplyRelaxedPosition(agent, candX, candZ, fy);
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Seleciona a próxima habilidade pronta com portão estrito de justiça (máximo 1 monstro telegrafando simultaneamente).
        /// </summary>
        public static int SelectNextReadySkill(
            PlanetaryMonsterSpeciesDef species,
            float[] cooldowns,
            float distToHero,
            bool anyOtherMonsterTelegraphing,
            float hpPct)
        {
            if (anyOtherMonsterTelegraphing) return -1;
            if (species == null || species.Skills == null || species.Skills.Count == 0) return -1;
            if (!IsFinite(distToHero) || distToHero < 0f) return -1;

            int maxSlots = cooldowns != null
                ? Math.Min(species.Skills.Count, cooldowns.Length)
                : species.Skills.Count;
            int count = Math.Min(6, maxSlots);
            if (count <= 0) return -1;

            float safeHp = float.IsNaN(hpPct) ? 1f : Clamp01(hpPct);

            bool hasExplicitUltimate = false;
            for (int i = 0; i < species.Skills.Count; i++)
            {
                if (species.Skills[i] != null && species.Skills[i].IsUltimate)
                {
                    hasExplicitUltimate = true;
                    break;
                }
            }

            uint readyMask = 0u;
            uint wardMask = 0u;
            int readyCount = 0;
            int ultimateIdx = -1;
            int defendIdx = -1;
            float maxEngagementDist = species.AggroRangeMeters > 0f ? species.AggroRangeMeters : 0f;

            for (int i = 0; i < count; i++)
            {
                var sk = species.Skills[i];
                if (sk == null) continue;
                float cd = cooldowns != null ? cooldowns[i] : 0f;
                if (!(cd <= 0.001f)) continue;

                bool selfWard = sk.DeliveryKind == PlanetaryMonsterSkillDelivery.WardBastion || sk.GrantsWardPct > 0f;
                if (selfWard)
                {
                    float wardLimit = maxEngagementDist > 0f ? Math.Max(maxEngagementDist, sk.RangeMeters) : sk.RangeMeters;
                    if (!(distToHero <= wardLimit)) continue;
                }
                else if (!(distToHero <= sk.RangeMeters))
                {
                    continue;
                }

                uint bit = 1u << i;
                readyMask |= bit;
                if (selfWard) wardMask |= bit;
                readyCount++;
                if (sk.IsUltimate || (!hasExplicitUltimate && i == count - 1))
                    ultimateIdx = i;
                if (selfWard || sk.AnimState == PlanetaryMonsterAnimState.Defend)
                    defendIdx = i;
            }

            if (readyCount == 0) return -1;

            // Prioriza Ultimate quando HP <= 45% (ou <= 65% se não houver defensiva mais urgente)
            if (ultimateIdx >= 0 && (readyMask & (1u << ultimateIdx)) != 0u && safeHp <= 0.45f)
                return ultimateIdx;

            // Prioriza habilidade defensiva/ward quando HP <= 72%
            if (defendIdx >= 0 && (readyMask & (1u << defendIdx)) != 0u && safeHp <= 0.72f)
                return defendIdx;

            if (ultimateIdx >= 0 && (readyMask & (1u << ultimateIdx)) != 0u && safeHp <= 0.65f)
                return ultimateIdx;

            // Prefere skill tática de slot mais alto (ex.: slots 4..1) sobre abertura (slot 0), sem desperdiçar ward em HP alto (> 72%)
            for (int i = count - 1; i >= 0; i--)
            {
                uint bit = 1u << i;
                if ((readyMask & bit) != 0u && i != ultimateIdx && !((wardMask & bit) != 0u && safeHp > 0.72f))
                    return i;
            }

            for (int i = 0; i < count; i++)
            {
                uint bit = 1u << i;
                if ((readyMask & bit) != 0u && !((wardMask & bit) != 0u && safeHp > 0.72f))
                    return i;
            }

            return -1;
        }

        private static string GetDefaultHabitatTag(PlanetaryMonsterMapId mapId)
        {
            switch (mapId)
            {
                case PlanetaryMonsterMapId.FerrumIX: return "H2_AshDesert";
                case PlanetaryMonsterMapId.NoZero: return "OuterRing";
                case PlanetaryMonsterMapId.MiragemDeVidro: return "H2_GlassDunes";
                case PlanetaryMonsterMapId.SelvaVyr: return "H2_AcidMangrove";
                case PlanetaryMonsterMapId.FendaDestrocos: return "H2_FrigateGraveyard";
                case PlanetaryMonsterMapId.EclipsePerpetuo: return "H2_SolarColonnades";
                case PlanetaryMonsterMapId.MarDeNevoa: return "H2_RefugeeFreighters_W";
                default: return "H2_AshDesert";
            }
        }

        private static HabitatSector[] GetSectorsForMap(PlanetaryMonsterMapId mapId)
        {
            switch (mapId)
            {
                case PlanetaryMonsterMapId.FerrumIX: return FerrumSectors;
                case PlanetaryMonsterMapId.NoZero: return NoZeroSectors;
                case PlanetaryMonsterMapId.MiragemDeVidro: return MiragemSectors;
                case PlanetaryMonsterMapId.SelvaVyr: return SelvaVyrSectors;
                case PlanetaryMonsterMapId.FendaDestrocos: return FendaDestrocosSectors;
                case PlanetaryMonsterMapId.EclipsePerpetuo: return EclipsePerpetuoSectors;
                case PlanetaryMonsterMapId.MarDeNevoa: return MarDeNevoaSectors;
                default: return FerrumSectors;
            }
        }

        private static void SampleStratifiedCandidate(
            PlanetaryMonsterMapId mapId,
            int globalIdx,
            int attempt,
            ref uint rng,
            out float candX,
            out float candZ,
            out string habTag)
        {
            // Em mapas 2000x2000m, permite distribuicao na fronteira externa (520..955m)
            // mantendo intactos os HabitatSector[] internos e o fallback em mapas menores.
            if ((attempt < 28 && ((uint)globalIdx % 3u) == 2u)
                || (attempt >= 120 && (attempt & 1) == 1))
            {
                SampleOuterFrontierCandidate(ref rng, out candX, out candZ, out habTag);
                return;
            }

            switch (mapId)
            {
                case PlanetaryMonsterMapId.FerrumIX:
                {
                    // Alterna entre habitats principais (H2, H3, H4, H6) e viadutos conectores
                    int sectorIdx = (globalIdx + (attempt >= 48 ? attempt : 0)) % (attempt < 96 ? 4 : FerrumSectors.Length);
                    var sec = FerrumSectors[sectorIdx];
                    float ang = Next01(ref rng) * TwoPi;
                    float rScale = (float)Math.Sqrt(Next01(ref rng));
                    candX = sec.CenterX + (float)Math.Cos(ang) * sec.RadiusX * rScale;
                    candZ = sec.CenterZ + (float)Math.Sin(ang) * sec.RadiusZ * rScale;
                    habTag = sec.Tag;
                    break;
                }
                case PlanetaryMonsterMapId.NoZero:
                {
                    // Nó-Zero: 55% Anel Externo, 35% Anel Médio, 10% Rampas Crono externas
                    int bucket = (globalIdx + (attempt >= 48 ? attempt : 0)) % 10;
                    if (bucket < 6)
                    {
                        float r = 396f + Next01(ref rng) * (438f - 396f);
                        float noZeroSlots = Math.Max(1f, (float)PlanetaryMonsterCatalog.GetTotalSpawnCountForMap(PlanetaryMonsterMapId.NoZero));
                        float ang = (((globalIdx + 0.5f) / noZeroSlots) * TwoPi) + (attempt >= 24 ? Next01(ref rng) * TwoPi : NextSigned01(ref rng) * 0.45f);
                        candX = (float)Math.Cos(ang) * r;
                        candZ = (float)Math.Sin(ang) * r;
                        habTag = "OuterRing";
                    }
                    else if (bucket < 9)
                    {
                        float r = 222f + Next01(ref rng) * (258f - 222f);
                        float ang = Next01(ref rng) * TwoPi;
                        candX = (float)Math.Cos(ang) * r;
                        candZ = (float)Math.Sin(ang) * r;
                        habTag = "MiddleRing";
                    }
                    else
                    {
                        int axis = (globalIdx + attempt) & 3;
                        float r = 274f + Next01(ref rng) * (380f - 274f);
                        float perp = NextSigned01(ref rng) * 11f;
                        switch (axis)
                        {
                            case 0: candX = perp; candZ = r; break;
                            case 1: candX = perp; candZ = -r; break;
                            case 2: candX = r; candZ = perp; break;
                            default: candX = -r; candZ = perp; break;
                        }
                        habTag = "OuterChronoRamp";
                    }
                    break;
                }
                case PlanetaryMonsterMapId.SelvaVyr:
                {
                    int primaryCount = attempt < 96 ? 5 : SelvaVyrSectors.Length;
                    int sectorIdx = (globalIdx + (attempt >= 48 ? attempt : 0)) % primaryCount;
                    var sec = SelvaVyrSectors[sectorIdx];
                    if (sectorIdx == 4)
                    {
                        // Rodovia elevada da Copa-Mae (R = 88..108m, Y = +18m)
                        float r = 88f + Next01(ref rng) * 20f;
                        float ang = Next01(ref rng) * TwoPi;
                        candX = (float)Math.Cos(ang) * r;
                        candZ = (float)Math.Sin(ang) * r;
                        habTag = sec.Tag;
                    }
                    else
                    {
                        float ang = Next01(ref rng) * TwoPi;
                        float rScale = (float)Math.Sqrt(Next01(ref rng));
                        candX = sec.CenterX + (float)Math.Cos(ang) * sec.RadiusX * rScale;
                        candZ = sec.CenterZ + (float)Math.Sin(ang) * sec.RadiusZ * rScale;
                        habTag = sec.Tag;
                    }
                    break;
                }
                case PlanetaryMonsterMapId.MiragemDeVidro:
                case PlanetaryMonsterMapId.FendaDestrocos:
                case PlanetaryMonsterMapId.EclipsePerpetuo:
                case PlanetaryMonsterMapId.MarDeNevoa:
                {
                    var sectors = GetSectorsForMap(mapId);
                    int mainCount = mapId == PlanetaryMonsterMapId.MiragemDeVidro ? 4
                        : (mapId == PlanetaryMonsterMapId.FendaDestrocos ? 5 : sectors.Length);
                    int poolCount = attempt < 96 ? mainCount : sectors.Length;
                    int sectorIdx = (globalIdx + (attempt >= 48 ? attempt : 0)) % poolCount;
                    var sec = sectors[sectorIdx];
                    float ang = Next01(ref rng) * TwoPi;
                    float rScale = (float)Math.Sqrt(Next01(ref rng));
                    candX = sec.CenterX + (float)Math.Cos(ang) * sec.RadiusX * rScale;
                    candZ = sec.CenterZ + (float)Math.Sin(ang) * sec.RadiusZ * rScale;
                    habTag = sec.Tag;
                    break;
                }
                default:
                {
                    candX = 0f;
                    candZ = 0f;
                    habTag = GetDefaultHabitatTag(mapId);
                    break;
                }
            }
        }

        private static void SampleSpiralCandidate(
            PlanetaryMonsterMapId mapId,
            int globalIdx,
            int k,
            out float candX,
            out float candZ,
            out string habTag)
        {
            if (k >= 240 && (k & 1) == 1)
            {
                SampleOuterFrontierSpiralCandidate(globalIdx, k, out candX, out candZ, out habTag);
                return;
            }

            int idx = globalIdx * 19 + k;
            float angle = idx * GoldenAngleRad;

            switch (mapId)
            {
                case PlanetaryMonsterMapId.NoZero:
                {
                    bool useOuter = (k % 3) != 2;
                    float r = useOuter
                        ? (396f + ((k % 24) / 23f) * (438f - 396f))
                        : (222f + ((k % 20) / 19f) * (258f - 222f));
                    candX = (float)Math.Cos(angle) * r;
                    candZ = (float)Math.Sin(angle) * r;
                    habTag = useOuter ? "OuterRing" : "MiddleRing";
                    break;
                }
                case PlanetaryMonsterMapId.SelvaVyr:
                {
                    int sectorIdx = (globalIdx + k) % SelvaVyrSectors.Length;
                    var sec = SelvaVyrSectors[sectorIdx];
                    if (sectorIdx == 4)
                    {
                        float r = 88f + ((k % 12) / 11f) * 20f;
                        candX = (float)Math.Cos(angle) * r;
                        candZ = (float)Math.Sin(angle) * r;
                    }
                    else
                    {
                        float frac = (float)Math.Sqrt(((k % 60) + 0.5f) / 60f);
                        candX = sec.CenterX + (float)Math.Cos(angle) * sec.RadiusX * frac;
                        candZ = sec.CenterZ + (float)Math.Sin(angle) * sec.RadiusZ * frac;
                    }
                    habTag = sec.Tag;
                    break;
                }
                case PlanetaryMonsterMapId.FerrumIX:
                case PlanetaryMonsterMapId.MiragemDeVidro:
                case PlanetaryMonsterMapId.FendaDestrocos:
                case PlanetaryMonsterMapId.EclipsePerpetuo:
                case PlanetaryMonsterMapId.MarDeNevoa:
                default:
                {
                    var sectors = GetSectorsForMap(mapId);
                    var sec = sectors[(globalIdx + k) % sectors.Length];
                    float frac = (float)Math.Sqrt(((k % 60) + 0.5f) / 60f);
                    candX = sec.CenterX + (float)Math.Cos(angle) * sec.RadiusX * frac;
                    candZ = sec.CenterZ + (float)Math.Sin(angle) * sec.RadiusZ * frac;
                    habTag = sec.Tag;
                    break;
                }
            }
        }

        private static void SampleOuterFrontierCandidate(
            ref uint rng,
            out float candX,
            out float candZ,
            out string habTag)
        {
            float ang = Next01(ref rng) * TwoPi;
            float minSq = OuterFrontierMinRadiusMeters * OuterFrontierMinRadiusMeters;
            float maxSq = OuterFrontierMaxRadiusMeters * OuterFrontierMaxRadiusMeters;
            float r = (float)Math.Sqrt(minSq + Next01(ref rng) * (maxSq - minSq));
            float maxCoord = WorldLimitMeters - EdgeSafetyMarginMeters;
            candX = ClampFloat((float)Math.Cos(ang) * r, -maxCoord, maxCoord);
            candZ = ClampFloat((float)Math.Sin(ang) * r, -maxCoord, maxCoord);
            habTag = "OuterFrontier";
        }

        private static void SampleOuterFrontierSpiralCandidate(
            int globalIdx,
            int k,
            out float candX,
            out float candZ,
            out string habTag)
        {
            int idx = globalIdx * 19 + k;
            float angle = idx * GoldenAngleRad;
            float frac = (float)Math.Sqrt(((k % 60) + 0.5f) / 60f);
            float minSq = OuterFrontierMinRadiusMeters * OuterFrontierMinRadiusMeters;
            float maxSq = OuterFrontierMaxRadiusMeters * OuterFrontierMaxRadiusMeters;
            float r = (float)Math.Sqrt(minSq + frac * (maxSq - minSq));
            float maxCoord = WorldLimitMeters - EdgeSafetyMarginMeters;
            candX = ClampFloat((float)Math.Cos(angle) * r, -maxCoord, maxCoord);
            candZ = ClampFloat((float)Math.Sin(angle) * r, -maxCoord, maxCoord);
            habTag = "OuterFrontier";
        }

        private static void PickNextWanderTarget(
            PlanetaryMotionAgent a,
            PlanetaryMonsterMapId? mapId,
            IReadOnlyList<PlanetaryKeepOutZone> keepOuts,
            PlanetaryFloorSampler sampleFloor,
            PlanetaryBoundaryBlocker isGateBlocked,
            ref uint rng)
        {
            for (int attempt = 0; attempt < 24; attempt++)
            {
                float ang = Next01(ref rng) * TwoPi;
                float radius = 18f + Next01(ref rng) * 37f;
                float tx = a.AnchorX + (float)Math.Cos(ang) * radius;
                float tz = a.AnchorZ + (float)Math.Sin(ang) * radius;

                if (mapId.HasValue && IsCandidateBlockedByMapRules(mapId.Value, tx, tz))
                    continue;
                if (isGateBlocked != null && isGateBlocked(a.X, a.Z, tx, tz))
                    continue;
                if (!IsSafeWalkableSpot(tx, tz, keepOuts, sampleFloor, out _))
                    continue;

                a.WanderTargetX = tx;
                a.WanderTargetZ = tz;
                a.HasWanderTarget = true;
                return;
            }

            // Fallback seguro: retorna em direção à âncora
            a.WanderTargetX = a.AnchorX;
            a.WanderTargetZ = a.AnchorZ;
            a.HasWanderTarget = true;
        }

        private static bool IsCandidateBlockedByMapRules(PlanetaryMonsterMapId mapId, float x, float z)
        {
            switch (mapId)
            {
                case PlanetaryMonsterMapId.FerrumIX:
                {
                    // Exclui rampa do Portão Blindado após (200, -295) rumo à Arena SE de Kargos
                    float dx = x - FerrumIXWorldData.ArenaCenterX;
                    float dz = z - FerrumIXWorldData.ArenaCenterZ;
                    if (dx * dx + dz * dz < 80f * 80f) return true;
                    if (x > 200f && z < -240f && z > -320f) return true;
                    return false;
                }
                case PlanetaryMonsterMapId.NoZero:
                {
                    // Exclui Disco Central, Pontes Internas e Barreira de Fase (R < 110m)
                    return (x * x + z * z) < 110f * 110f;
                }
                case PlanetaryMonsterMapId.MiragemDeVidro:
                {
                    float dx = x - MiragemWorldData.ArenaCenterX;
                    float dz = z - MiragemWorldData.ArenaCenterZ;
                    if (dx * dx + dz * dz < 80f * 80f) return true;
                    if ((x + z) * 0.5f > 268f && x > 180f && z > 180f) return true;
                    return false;
                }
                case PlanetaryMonsterMapId.SelvaVyr:
                {
                    float dx = x - SelvaVyrWorldData.ArenaCenterX;
                    float dz = z - SelvaVyrWorldData.ArenaCenterZ;
                    if (dx * dx + dz * dz < 80f * 80f) return true;
                    if (z > 306f && Math.Abs(x - SelvaVyrWorldData.ArenaCenterX) < 64f) return true;
                    return false;
                }
                case PlanetaryMonsterMapId.FendaDestrocos:
                {
                    float dx = x - FendaDestrocosWorldData.ArenaCenterX;
                    float dz = z - FendaDestrocosWorldData.ArenaCenterZ;
                    if (dx * dx + dz * dz < 80f * 80f) return true;
                    if (x > 256f && z > 270f) return true;
                    return false;
                }
                case PlanetaryMonsterMapId.EclipsePerpetuo:
                {
                    float dx = x - EclipsePerpetuoWorldData.ArenaCenterX;
                    float dz = z - EclipsePerpetuoWorldData.ArenaCenterZ;
                    if (dx * dx + dz * dz < 80f * 80f) return true;
                    if (z > 278f && Math.Abs(x) < 70f) return true;
                    return false;
                }
                case PlanetaryMonsterMapId.MarDeNevoa:
                {
                    float dx = x - MarDeNevoaWorldData.ArenaCenterX;
                    float dz = z - MarDeNevoaWorldData.ArenaCenterZ;
                    if (dx * dx + dz * dz < 80f * 80f) return true;
                    if (x > 110f && z > 270f) return true;
                    return false;
                }
                default:
                    return false;
            }
        }

        private static bool TrySlideOrDetour(
            PlanetaryMotionAgent a,
            int index,
            float dt,
            float nextX,
            float nextZ,
            float speed,
            float desiredVx,
            float desiredVz,
            float maxSpeed,
            bool isAggroed,
            PlanetaryMonsterMapId? mapId,
            IReadOnlyList<PlanetaryKeepOutZone> keepOuts,
            PlanetaryFloorSampler sampleFloor,
            PlanetaryBoundaryBlocker isGateBlocked,
            ref uint rngState)
        {
            float stepDx = nextX - a.X;
            float stepDz = nextZ - a.Z;
            float stepLen = IsFinite(stepDx) && IsFinite(stepDz)
                ? (float)Math.Sqrt(stepDx * stepDx + stepDz * stepDz)
                : 0f;
            float desiredLen = IsFinite(desiredVx) && IsFinite(desiredVz)
                ? (float)Math.Sqrt(desiredVx * desiredVx + desiredVz * desiredVz)
                : 0f;

            if (stepLen <= 1e-5f && desiredLen <= 1e-3f)
                return false;

            float dirX, dirZ, probeLen;
            if (stepLen > 1e-5f)
            {
                dirX = stepDx / stepLen;
                dirZ = stepDz / stepLen;
                probeLen = stepLen;
            }
            else
            {
                dirX = desiredVx / desiredLen;
                dirZ = desiredVz / desiredLen;
                probeLen = Math.Min(maxSpeed, Math.Max(1.0f, desiredLen * 0.65f)) * dt;
            }

            float preferredSide = ChoosePreferredDetourSide(index, a.Vx, a.Vz, desiredVx, desiredVz);

            // Tenta primeiro o leque tangencial (+-28, +-56, +-84, +-112, +-140) em passo cheio e depois meio passo
            if (TryFanDetourAtScale(
                a, dirX, dirZ, probeLen, 1.0f, preferredSide, speed, desiredLen, maxSpeed,
                keepOuts, sampleFloor, isGateBlocked))
            {
                return true;
            }

            if (probeLen > 0.02f && TryFanDetourAtScale(
                a, dirX, dirZ, probeLen, 0.5f, preferredSide, speed, desiredLen, maxSpeed,
                keepOuts, sampleFloor, isGateBlocked))
            {
                return true;
            }

            // Fallback de eixo X / Z apenas se todo o leque tangencial falhar
            if (Math.Abs(nextX - a.X) > 1e-5f
                && CanStepTo(a.X, a.Z, nextX, a.Z, keepOuts, sampleFloor, isGateBlocked, out float fyX))
            {
                a.X = nextX;
                if (sampleFloor != null && IsFinite(fyX))
                    a.FloorY = fyX;
                a.Vx *= 0.92f;
                a.Vz *= 0.15f;
                return true;
            }

            if (Math.Abs(nextZ - a.Z) > 1e-5f
                && CanStepTo(a.X, a.Z, a.X, nextZ, keepOuts, sampleFloor, isGateBlocked, out float fyZ))
            {
                a.Z = nextZ;
                if (sampleFloor != null && IsFinite(fyZ))
                    a.FloorY = fyZ;
                a.Vz *= 0.92f;
                a.Vx *= 0.15f;
                return true;
            }

            if (!isAggroed)
            {
                a.Vx *= 0.25f;
                a.Vz *= 0.25f;
                PickNextWanderTarget(a, mapId, keepOuts, sampleFloor, isGateBlocked, ref rngState);
            }
            else
            {
                // Em aggro e bloqueado: gira a velocidade para a tangente preferida para contornar no próximo tick
                float tx = -dirZ * preferredSide;
                float tz = dirX * preferredSide;
                float turnSpeed = Math.Min(maxSpeed, Math.Max(speed * 0.65f, desiredLen * 0.55f));
                a.Vx = tx * turnSpeed;
                a.Vz = tz * turnSpeed;
            }

            return false;
        }

        private static bool TryFanDetourAtScale(
            PlanetaryMotionAgent a,
            float dirX,
            float dirZ,
            float probeLen,
            float scale,
            float preferredSide,
            float speed,
            float desiredLen,
            float maxSpeed,
            IReadOnlyList<PlanetaryKeepOutZone> keepOuts,
            PlanetaryFloorSampler sampleFloor,
            PlanetaryBoundaryBlocker isGateBlocked)
        {
            float dist = probeLen * scale;
            float baseSpeed = Math.Max(speed, desiredLen * 0.55f);
            float scaleSpeedMult = scale < 1f ? 0.85f : 1f;

            for (int k = 0; k < WallSlideFanCos.Length; k++)
            {
                float cos = WallSlideFanCos[k];
                float sinBase = WallSlideFanSin[k];
                float speedKeep = cos >= 0f ? (0.70f + 0.30f * cos) : 0.68f;

                for (int s = 0; s < 2; s++)
                {
                    float side = s == 0 ? preferredSide : -preferredSide;
                    float sin = sinBase * side;
                    float rdx = dirX * cos - dirZ * sin;
                    float rdz = dirX * sin + dirZ * cos;
                    float candX = a.X + rdx * dist;
                    float candZ = a.Z + rdz * dist;

                    if (!CanStepTo(a.X, a.Z, candX, candZ, keepOuts, sampleFloor, isGateBlocked, out float candFy))
                        continue;

                    a.X = candX;
                    a.Z = candZ;
                    if (sampleFloor != null && IsFinite(candFy))
                        a.FloorY = candFy;

                    float slideSpeed = Math.Min(maxSpeed, baseSpeed * speedKeep * scaleSpeedMult);
                    a.Vx = rdx * slideSpeed;
                    a.Vz = rdz * slideSpeed;
                    return true;
                }
            }

            return false;
        }

        private static float ChoosePreferredDetourSide(
            int index,
            float vx,
            float vz,
            float desiredVx,
            float desiredVz)
        {
            float desiredLenSq = desiredVx * desiredVx + desiredVz * desiredVz;
            if (IsFinite(desiredLenSq) && desiredLenSq > 0.0001f && IsFinite(vx) && IsFinite(vz))
            {
                float inv = 1f / (float)Math.Sqrt(desiredLenSq);
                float ddx = desiredVx * inv;
                float ddz = desiredVz * inv;
                // Mesmo sinal da rotação (+theta -> (-ddz, ddx)): mantém o lado que o agente já está contornando
                float cross = ddx * vz - ddz * vx;
                if (Math.Abs(cross) > 0.08f)
                    return cross > 0f ? 1f : -1f;
            }

            return (index & 1) == 0 ? 1f : -1f;
        }

        private static bool CanStepTo(
            float curX,
            float curZ,
            float nextX,
            float nextZ,
            IReadOnlyList<PlanetaryKeepOutZone> keepOuts,
            PlanetaryFloorSampler sampleFloor,
            PlanetaryBoundaryBlocker isGateBlocked,
            out float floorY)
        {
            floorY = 0f;
            if (!IsFinite(curX) || !IsFinite(curZ) || !IsFinite(nextX) || !IsFinite(nextZ)) return false;
            if (isGateBlocked != null && isGateBlocked(curX, curZ, nextX, nextZ)) return false;
            if (keepOuts != null && ViolatesKeepOutStep(curX, curZ, nextX, nextZ, keepOuts, KeepOutClearanceMargin))
                return false;
            if (sampleFloor == null) return true;
            return IsWalkableWithMargin(nextX, nextZ, sampleFloor, out floorY);
        }

        private static bool IsWalkableWithMargin(float x, float z, PlanetaryFloorSampler sampleFloor, out float floorY)
        {
            floorY = 0f;
            if (sampleFloor == null) return false;
            if (!IsFinite(x) || !IsFinite(z)) return false;
            if (Math.Abs(x) > WorldLimitMeters || Math.Abs(z) > WorldLimitMeters) return false;

            float fy = sampleFloor(x, z, out bool centerOk);
            if (!centerOk || !IsFinite(fy)) return false;

            if (!SampleMarginOffsetOk(x + EdgeSafetyMarginMeters, z, fy, sampleFloor)
                || !SampleMarginOffsetOk(x - EdgeSafetyMarginMeters, z, fy, sampleFloor)
                || !SampleMarginOffsetOk(x, z + EdgeSafetyMarginMeters, fy, sampleFloor)
                || !SampleMarginOffsetOk(x, z - EdgeSafetyMarginMeters, fy, sampleFloor))
            {
                return false;
            }

            floorY = fy;
            return true;
        }

        private static bool SampleMarginOffsetOk(float px, float pz, float centerY, PlanetaryFloorSampler sampleFloor)
        {
            if (!IsFinite(px) || !IsFinite(pz)) return false;
            float oy = sampleFloor(px, pz, out bool ok);
            return ok && IsFinite(oy) && Math.Abs(oy - centerY) <= EdgeMaxHeightDelta;
        }

        private static bool CanRelaxTo(
            float curX,
            float curZ,
            float nextX,
            float nextZ,
            IReadOnlyList<PlanetaryKeepOutZone> keepOuts,
            PlanetaryFloorSampler sampleFloor,
            PlanetaryBoundaryBlocker isGateBlocked,
            out float floorY)
        {
            return CanStepTo(curX, curZ, nextX, nextZ, keepOuts, sampleFloor, isGateBlocked, out floorY);
        }

        private static void ApplyRelaxedPosition(PlanetaryMotionAgent a, float nx, float nz, float fy)
        {
            if (a == null || !IsFinite(nx) || !IsFinite(nz) || !IsFinite(fy))
                return;

            a.X = nx;
            a.Z = nz;
            a.FloorY = fy;
            if (a.LocomotionMode != PlanetaryMonsterLocomotionMode.Grounded)
            {
                float bobAmp = a.LocomotionMode == PlanetaryMonsterLocomotionMode.Floating3D ? 0.28f : 0.18f;
                a.Y = a.FloorY + a.HoverHeight + (float)Math.Sin(a.BobPhase) * bobAmp;
            }
            else
            {
                a.Y = a.FloorY;
            }
        }

        private static bool ViolatesKeepOutStep(
            float curX,
            float curZ,
            float nextX,
            float nextZ,
            IReadOnlyList<PlanetaryKeepOutZone> keepOuts,
            float margin)
        {
            if (keepOuts == null) return false;
            for (int i = 0; i < keepOuts.Count; i++)
            {
                var k = keepOuts[i];
                if (!IsFinite(k.X) || !IsFinite(k.Z) || !IsFinite(k.Radius)) continue;
                float r = k.Radius + margin;
                if (r <= 0f) continue;

                float rSq = r * r;
                float nextDx = nextX - k.X;
                float nextDz = nextZ - k.Z;
                float nextDistSq = nextDx * nextDx + nextDz * nextDz;
                if (nextDistSq >= rSq) continue;

                float curDx = curX - k.X;
                float curDz = curZ - k.Z;
                float curDistSq = curDx * curDx + curDz * curDz;
                // Bloqueia entrada de fora; se já estiver dentro, permite apenas passos que aumentem a distância (escape)
                if (curDistSq >= rSq || nextDistSq <= curDistSq + 1e-6f)
                    return true;
            }
            return false;
        }

        private static bool IsInsideKeepOut(float x, float z, IReadOnlyList<PlanetaryKeepOutZone> keepOuts, float margin)
        {
            if (keepOuts == null) return false;
            for (int i = 0; i < keepOuts.Count; i++)
            {
                var k = keepOuts[i];
                if (!IsFinite(k.X) || !IsFinite(k.Z) || !IsFinite(k.Radius)) continue;
                float r = k.Radius + margin;
                if (r <= 0f) continue;
                float dx = x - k.X;
                float dz = z - k.Z;
                if (dx * dx + dz * dz < r * r)
                    return true;
            }
            return false;
        }

        private static bool CheckPairwiseSpacing(
            float x,
            float z,
            float selfSep,
            IReadOnlyList<float> placedX,
            IReadOnlyList<float> placedZ,
            IReadOnlyList<float> placedSep,
            bool strict,
            float mult = PairwiseSpawnMultiplier)
        {
            for (int i = 0; i < placedX.Count; i++)
            {
                float req = strict
                    ? Math.Max(MinPairwiseSpawnDistanceMeters, (selfSep + placedSep[i]) * PairwiseSpawnMultiplier)
                    : (selfSep + placedSep[i]) * mult;
                float dx = x - placedX[i];
                float dz = z - placedZ[i];
                if (dx * dx + dz * dz < req * req)
                    return false;
            }
            return true;
        }

        private static bool CheckRespawnSpacing(
            float x,
            float z,
            float selfSep,
            IReadOnlyList<PlanetaryMotionAgent> liveAgents,
            bool strict)
        {
            if (liveAgents == null) return true;
            for (int i = 0; i < liveAgents.Count; i++)
            {
                var other = liveAgents[i];
                if (other == null || !other.Alive) continue;
                float req = strict
                    ? Math.Max(MinPairwiseSpawnDistanceMeters, (selfSep + other.SeparationRadius) * PairwiseSpawnMultiplier)
                    : (selfSep + other.SeparationRadius) * 1.5f;
                float dx = x - other.X;
                float dz = z - other.Z;
                if (dx * dx + dz * dz < req * req)
                    return false;
            }
            return true;
        }

        private static float Dist2D(float ax, float az, float bx, float bz)
        {
            float dx = ax - bx;
            float dz = az - bz;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }

        private static float WrapAngleRad(float angle)
        {
            while (angle > (float)Math.PI) angle -= TwoPi;
            while (angle < -(float)Math.PI) angle += TwoPi;
            return angle;
        }

        private static float Next01(ref uint state)
        {
            state ^= state << 13;
            state ^= state >> 17;
            state ^= state << 5;
            return (state & 0x00FFFFFFu) / 16777216f;
        }

        private static float NextSigned01(ref uint state) => Next01(ref state) * 2f - 1f;
        private static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
        private static float ClampFloat(float v, float min, float max) => v < min ? min : (v > max ? max : v);
        private static bool IsFinite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);
    }
}
