using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Base;
using PlanetDiscover.Core.Cosmos;

namespace PlanetDiscover.Core.SquadBattle
{
    /// <summary>Decoração estática do mapa (o Presentation usa para montar rochas, árvores e cristais).</summary>
    public struct SquadDecor
    {
        public string Kind; // "rock", "tree", "cliff", "ruin", "creep_ring", "wall", "gate", "bridge", "banner", "brazier", "statue", "floor_tile", "spore_node"
        public Vec2 Pos;
        public float Scale;
        public float YawDeg;
    }

    public sealed class SquadMapLayout
    {
        public string Id;
        public string NamePt;
        public string DescriptionPt;
        public int WidthTiles;
        public int HeightTiles;
        public Vec2 ExpeditionStart;
        public Vec2 VoidStart;
        public readonly List<SquadDecor> Decor = new List<SquadDecor>();
        public float WorldSize => WidthTiles * SquadGrid.TileSize;
    }

    /// <summary>
    /// Primeiro mapa: “Fenda de Aurora” (168 m, 1x1 simétrico). Bases nos cantos SO (Expedição) e NE (Legião),
    /// expansões naturais guardadas por criaturas, cordilheiras que criam três rotas e o Dragão Ancestral no centro.
    /// </summary>
    public static class SquadMapCatalog
    {
        public const string AuroraRiftId = "fenda_de_aurora";
        public const int StartMinerals = 350;
        public const int StartMetals = 100;
        public const int StartOrganic = 250;
        public const int StartWorkers = 5;

        public static SquadMapLayout AuroraRiftLayout()
        {
            var m = new SquadMapLayout
            {
                Id = AuroraRiftId,
                NamePt = "Fenda de Aurora",
                DescriptionPt = "Planalto cristalino de Terra Nova rasgado por uma fenda de éter. Três rotas, duas expansões por lado e o Dragão Mecânico Ancestral guardando o centro.",
                WidthTiles = 84,
                HeightTiles = 84,
            };
            m.ExpeditionStart = new Vec2(30f, 30f);
            m.VoidStart = Mirror(m, m.ExpeditionStart);
            return m;
        }

        public static Vec2 Mirror(SquadMapLayout m, Vec2 p) => new Vec2(m.WorldSize - p.X, m.WorldSize - p.Z);

        /// <summary>Monta o mapa completo na simulação. Retorna os ids dos campeões da Expedição.</summary>
        public static List<int> BuildAuroraRift(SquadBattleSim sim, SquadMapLayout m, IList<SquadHeroDef> expeditionHeroes, SquadHeroDef voidHero)
        {
            sim.ActiveMap = m;
            var heroIds = new List<int>();
            var g = sim.Grid;
            // Borda intransponível
            g.BlockRect(0, 0, m.WidthTiles - 1, 0); g.BlockRect(0, m.HeightTiles - 1, m.WidthTiles - 1, m.HeightTiles - 1);
            g.BlockRect(0, 0, 0, m.HeightTiles - 1); g.BlockRect(m.WidthTiles - 1, 0, m.WidthTiles - 1, m.HeightTiles - 1);

            // Cordilheiras (espelhadas) que formam as rotas com folga >= 4m em Top/Mid/Bot.
            var ridge = new List<Vec2[]>
            {
                new[] { new Vec2(35f, 118f), new Vec2(44f, 104f) },
                new[] { new Vec2(64f, 50f), new Vec2(70f, 40f) },
                new[] { new Vec2(98f, 38f), new Vec2(108f, 44f) },
            };
            foreach (var seg in ridge)
            {
                AddRidge(sim, m, seg[0], seg[1]);
                AddRidge(sim, m, Mirror(m, seg[0]), Mirror(m, seg[1]));
            }
            // Rochas soltas
            var rocks = new[] { new Vec2(52f, 20f), new Vec2(20f, 54f), new Vec2(70f, 84f), new Vec2(84f, 70f), new Vec2(48f, 46f) };
            foreach (var r in rocks)
            {
                AddRock(sim, m, r, 2.4f);
                AddRock(sim, m, Mirror(m, r), 2.4f);
            }
            // Árvores decorativas (bosques nas bordas)
            var rng = new Random(42);
            for (int i = 0; i < 90; i++)
            {
                float t = (float)rng.NextDouble();
                Vec2 p;
                int side = i % 4;
                float inset = 5f + (float)rng.NextDouble() * 6f;
                p = side == 0 ? new Vec2(inset, t * m.WorldSize) : side == 1 ? new Vec2(m.WorldSize - inset, t * m.WorldSize)
                  : side == 2 ? new Vec2(t * m.WorldSize, inset) : new Vec2(t * m.WorldSize, m.WorldSize - inset);
                if (Vec2.Distance(p, m.ExpeditionStart) < 22f || Vec2.Distance(p, m.VoidStart) < 22f) continue;
                m.Decor.Add(new SquadDecor { Kind = "tree", Pos = p, Scale = 0.8f + (float)rng.NextDouble() * 0.7f, YawDeg = (float)rng.NextDouble() * 360f });
                g.BlockCircle(p, 1.2f);
            }

            sim.Player(SquadFaction.Expedition).Minerals = StartMinerals;
            sim.Player(SquadFaction.Expedition).Metals = StartMetals;
            sim.Player(SquadFaction.Expedition).Organic = StartOrganic;
            sim.Player(SquadFaction.Void).Minerals = StartMinerals;
            sim.Player(SquadFaction.Void).Metals = StartMetals;
            sim.Player(SquadFaction.Void).Organic = StartOrganic;

            BuildBase(sim, m, SquadFaction.Expedition, m.ExpeditionStart, false);
            BuildBase(sim, m, SquadFaction.Void, m.VoidStart, true);

            // Expansões naturais (sem centro de comando) — mesma geometria espelhada.
            var naturals = new[] { new Vec2(26f, 82f), new Vec2(82f, 26f) };
            foreach (var n in naturals)
            {
                AddMineralArc(sim, n, 7f, 5, 1100, 200f);
                AddMineralArc(sim, Mirror(m, n), 7f, 5, 1100, 20f);
                // Offset impar (+7, -3) alinha ao centro de celula 1x1 (2k+1) em ambos os lados espelhados (evita snap assimetrico de Math.Round).
                var metalPos = n + new Vec2(7f, -3f);
                sim.SpawnResource(PlanetResourceType.Metals, metalPos, 900);
                sim.SpawnResource(PlanetResourceType.Metals, Mirror(m, metalPos), 900);
            }

            // Acampamentos de criaturas (XP de campeão) — espelhados (>18m entre pares, >9m das rotas, >10m dos arcos naturais).
            AddCampPair(sim, m, "Charco dos Sapos", new Vec2(56f, 42f), "creep_sapo", "creep_sapo", "creep_sapo");
            AddCampPair(sim, m, "Ferro-Velho Selvagem", new Vec2(44f, 80f), "creep_guaxinim", "creep_guaxinim", "creep_sapo");
            AddCampPair(sim, m, "Ferro-Velho do Leste", new Vec2(80f, 44f), "creep_guaxinim", "creep_guaxinim", "creep_sapo");
            AddCampPair(sim, m, "Toca de Obsidiana", new Vec2(56f, 98f), "creep_cao", "creep_cao", "creep_espreitador");
            AddCampPair(sim, m, "Ninho das Serpes", new Vec2(118f, 52f), "creep_wyvern", "creep_espreitador");
            sim.AddCreepCamp("Trono do Dragão Ancestral", new Vec2(m.WorldSize * 0.5f, m.WorldSize * 0.5f), "creep_dragao");

            // Campeões
            if (expeditionHeroes != null)
            {
                for (int i = 0; i < expeditionHeroes.Count; i++)
                {
                    var h = sim.SpawnHero(expeditionHeroes[i], m.ExpeditionStart + new Vec2(9f + i * 1.8f, 7f - i * 1.8f));
                    if (h != null) heroIds.Add(h.Id);
                }
            }
            if (voidHero != null) sim.SpawnHero(voidHero, m.VoidStart - new Vec2(9f, 7f));
            // A Legião começa com uma pequena guarda (compensa a Party de 3 campeões).
            sim.SpawnUnit(SquadCatalog.VoidMelee, SquadFaction.Void, m.VoidStart - new Vec2(11f, 4f));
            sim.SpawnUnit(SquadCatalog.VoidMelee, SquadFaction.Void, m.VoidStart - new Vec2(4f, 11f));
            sim.SpawnUnit(SquadCatalog.VoidRanged, SquadFaction.Void, m.VoidStart - new Vec2(10f, 10f));
            sim.RecomputeSupply();
            sim.Tick(SquadBattleSim.FixedStep); // névoa inicial
            return heroIds;
        }

        // ── MODO CONQUISTA PLANETÁRIA (StarCraft + LoL + Warcraft) ─────────────

        public static SquadMapLayout PlanetaryConquestLayout(string planetId, string planetName, int planetTier)
        {
            string label = string.IsNullOrWhiteSpace(planetName) ? "Planeta Hostil" : planetName;
            var m = new SquadMapLayout
            {
                Id = "conquista_" + (string.IsNullOrWhiteSpace(planetId) ? "planet" : planetId),
                NamePt = "Conquista de " + label,
                DescriptionPt = $"Batalha de Conquista Planetária (Tier {Math.Max(1, planetTier)}) — Base ANU vs Base Arconde em 3 rotas (Topo, Meio e Baixo) com ondas automáticas, torres evoluíveis, 22 Classes + Heróis Únicos, Monstros, Naves Aéreas e Coletores Warcraft.",
                WidthTiles = 96,
                HeightTiles = 96,
            };
            m.ExpeditionStart = new Vec2(32f, 32f);
            m.VoidStart = Mirror(m, m.ExpeditionStart);
            return m;
        }

        public static SquadMapLayout LayoutForTheater(SquadPlanetTheaterSpec spec)
        {
            if (spec == null) spec = SquadPlanetTheaterCatalog.GetForPlanet(null);
            var m = new SquadMapLayout
            {
                Id = "conquista_" + (string.IsNullOrWhiteSpace(spec.PlanetId) ? "planet" : spec.PlanetId) + "_" + spec.LayoutKind.ToString().ToLowerInvariant(),
                NamePt = "Conquista de " + (string.IsNullOrWhiteSpace(spec.PlanetNamePt) ? "Planeta Hostil" : spec.PlanetNamePt),
                DescriptionPt = string.IsNullOrWhiteSpace(spec.DescriptionPt)
                    ? $"Teatro {spec.LayoutKind} (Perigo {spec.DangerLevel}) — Base ANU vs Base Arconde com 2 Relés Táticos e ondas em 3 rotas."
                    : spec.DescriptionPt,
                WidthTiles = Math.Max(84, spec.WidthTiles),
                HeightTiles = Math.Max(84, spec.HeightTiles),
            };
            m.ExpeditionStart = new Vec2(32f, 32f);
            m.VoidStart = Mirror(m, m.ExpeditionStart);
            return m;
        }

        /// <summary>Monta o teatro planetário completo diretamente a partir de um <see cref="PlanetNode"/>.</summary>
        public static List<int> BuildForPlanet(
            SquadBattleSim sim,
            PlanetNode planet,
            IList<SquadHeroDef> expeditionHeroes,
            SquadHeroDef voidHero = null,
            bool startWithoutPlayerMain = false)
        {
            var spec = SquadPlanetTheaterCatalog.GetForPlanet(planet);
            return BuildForPlanet(sim, spec, expeditionHeroes, voidHero, startWithoutPlayerMain);
        }

        /// <summary>Monta o teatro planetário completo a partir de uma <see cref="SquadPlanetTheaterSpec"/>.</summary>
        public static List<int> BuildForPlanet(
            SquadBattleSim sim,
            SquadPlanetTheaterSpec spec,
            IList<SquadHeroDef> expeditionHeroes,
            SquadHeroDef voidHero = null,
            bool startWithoutPlayerMain = false)
        {
            if (spec == null) spec = SquadPlanetTheaterCatalog.GetForPlanet(null);
            var layout = LayoutForTheater(spec);
            int tier = Math.Max(1, spec.DangerLevel + (spec.Rarity == PlanetRarity.Legendary ? 1 : 0));
            return BuildPlanetaryConquestInternal(sim, layout, spec, tier, expeditionHeroes, spec.BuildDefendingGenerals(), voidHero, startWithoutPlayerMain);
        }

        /// <summary>
        /// Monta o campo de batalha completo da Conquista Planetária:
        /// Base ANU (SO) com modelos 3D da Terra Nova + Áurea-Nexo vs Base Arconde (NE) + Generais Especiais do Arconde,
        /// 3 rotas com torres defensivas, 2 Relés Táticos neutros, perigo ambiental de bioma e ondas automáticas LoL.
        /// </summary>
        public static List<int> BuildPlanetaryConquest(
            SquadBattleSim sim,
            SquadMapLayout m,
            string planetId,
            string planetName,
            int planetTier,
            IList<SquadHeroDef> expeditionHeroes,
            IList<SquadArchonGeneralDef> defendingGenerals = null,
            bool startWithoutPlayerMain = false)
        {
            var spec = SquadPlanetTheaterCatalog.GetForPlanetId(
                planetId,
                fallbackBiome: PlanetDiscover.Core.World.PlanetBiome.Temperate,
                dangerLevel: Math.Max(1, Math.Min(4, planetTier)),
                rarity: planetTier >= 4 ? PlanetRarity.Legendary : planetTier >= 2 ? PlanetRarity.Rare : PlanetRarity.Common,
                displayName: planetName);
            return BuildPlanetaryConquestInternal(sim, m, spec, planetTier, expeditionHeroes, defendingGenerals, voidHero: null, startWithoutPlayerMain);
        }

        private static int ComputeStableHash(string text)
        {
            unchecked
            {
                uint hash = 2166136261u;
                if (!string.IsNullOrEmpty(text))
                {
                    for (int i = 0; i < text.Length; i++)
                    {
                        hash ^= text[i];
                        hash *= 16777619u;
                    }
                }
                return (int)(hash & 0x7FFFFFFFu);
            }
        }

        private static List<int> BuildPlanetaryConquestInternal(
            SquadBattleSim sim,
            SquadMapLayout m,
            SquadPlanetTheaterSpec spec,
            int planetTier,
            IList<SquadHeroDef> expeditionHeroes,
            IList<SquadArchonGeneralDef> defendingGenerals,
            SquadHeroDef voidHero,
            bool startWithoutPlayerMain = false)
        {
            SquadConquestCatalog.EnsureInitialized();
            string planetId = spec?.PlanetId ?? "";
            string planetName = !string.IsNullOrWhiteSpace(spec?.PlanetNamePt) ? spec.PlanetNamePt : "Planeta Alvo";

            sim.IsPlanetaryConquestMode = true;
            sim.TargetPlanetId = planetId;
            sim.TargetPlanetName = planetName;
            sim.ActiveMap = m;
            sim.ActiveTheater = spec;
            sim.DefendingGenerals.Clear();
            sim.Relays.Clear();

            // Perigo ambiental do bioma
            sim.ActiveHazardKind = spec != null ? spec.HazardKind : SquadBiomeHazardKind.None;
            sim.ActiveHazardIntervalSeconds = spec != null ? spec.HazardIntervalSeconds : 0f;
            sim.ActiveHazardRadius = spec != null ? spec.HazardRadius : 8.5f;
            sim.ActiveHazardDamage = spec != null ? spec.HazardDamage : 75;
            sim.BiomeHazardTelegraphActive = false;
            sim.BiomeHazardTimer = sim.ActiveHazardIntervalSeconds > 0f ? Math.Max(8f, sim.ActiveHazardIntervalSeconds * 0.6f) : 0f;

            var generals = (defendingGenerals != null && defendingGenerals.Count > 0)
                ? new List<SquadArchonGeneralDef>(defendingGenerals)
                : (spec != null ? spec.BuildDefendingGenerals() : SquadConquestCatalog.GetDefendingGeneralsForPlanet(planetId, planetTier));
            sim.DefendingGenerals.AddRange(generals);

            var heroIds = new List<int>();
            var g = sim.Grid;
            // Borda intransponível
            g.BlockRect(0, 0, m.WidthTiles - 1, 0);
            g.BlockRect(0, m.HeightTiles - 1, m.WidthTiles - 1, m.HeightTiles - 1);
            g.BlockRect(0, 0, 0, m.HeightTiles - 1);
            g.BlockRect(m.WidthTiles - 1, 0, m.WidthTiles - 1, m.HeightTiles - 1);

            float ws = m.WorldSize;
            int seedHash = ComputeStableHash(planetId + "_" + (spec != null ? spec.LayoutKind.ToString() : "default"));
            var rng = new Random(seedHash);

            var layoutKind = spec != null ? spec.LayoutKind : SquadTheaterLayoutKind.FendaDeAurora;
            var relayCoords = BuildTheaterGeometryAndDecor(sim, m, layoutKind, rng);

            int tier = Math.Max(1, planetTier);
            float aiMult = spec != null ? Math.Max(0.8f, spec.ArchonAiMultiplier) : 1.0f;
            var anu = sim.Player(SquadFaction.Expedition);
            var archon = sim.Player(SquadFaction.Void);
            bool isTerraNova = TerraNovaOrbitalEntryRules.IsTerraNovaPlanetId(planetId);
            sim.IsTerraNovaMode = isTerraNova;
            if (isTerraNova && startWithoutPlayerMain)
                sim.TerraNovaTutorial = new TerraNovaRtsTutorialState();

            if (startWithoutPlayerMain)
            {
                anu.Minerals = 780;
                anu.Metals = 380;
                anu.Organic = StartOrganic;
            }
            else
            {
                anu.Minerals = spec != null ? spec.StartMinerals : 650;
                anu.Metals = spec != null ? spec.StartMetals : 320;
                anu.Organic = spec != null ? Math.Max(StartOrganic, spec.StartOrganic) : StartOrganic;
            }
            archon.Minerals = (int)Math.Round((550 + tier * 90) * aiMult);
            archon.Metals = (int)Math.Round((260 + tier * 60) * aiMult);
            archon.Organic = (int)Math.Round(StartOrganic * aiMult);

            // Planetas de tier mais alto começam com fortificações Arconde mais robustas
            if (tier >= 4)
            {
                archon.SetStructureLevel(SquadStructureBranch.Citadel, 2);
                archon.SetStructureLevel(SquadStructureBranch.Tower, 2);
            }

            // ── BASE ANU (SO) ────────────────────────────────────────────────────
            BuildConquestAnuBase(sim, m, m.ExpeditionStart, startWithoutPlayerMain);

            // ── BASE ARCONDE (NE) ────────────────────────────────────────────────
            BuildConquestArchonBase(sim, m, m.VoidStart);

            // Expansões e acampamentos neutros específicos do layout e bioma
            PopulateTheaterExpansionsAndCamps(sim, m, layoutKind, spec);

            // Garantir exatamente 2 Relés Táticos Neutros estratégicos e acessíveis em TODO mapa
            string relayAName = (spec?.RelayNamesPt != null && spec.RelayNamesPt.Length > 0 && !string.IsNullOrWhiteSpace(spec.RelayNamesPt[0]))
                ? spec.RelayNamesPt[0] : "Relé Tático Alfa";
            string relayBName = (spec?.RelayNamesPt != null && spec.RelayNamesPt.Length > 1 && !string.IsNullOrWhiteSpace(spec.RelayNamesPt[1]))
                ? spec.RelayNamesPt[1] : "Relé Tático Beta";
            sim.AddControlRelay(relayAName, relayCoords.A, 8.5f);
            sim.AddControlRelay(relayBName, relayCoords.B, 8.5f);

            // Heróis do Jogador (Party real) com fallback se expeditionHeroes for null/vazio
            if (expeditionHeroes != null)
            {
                for (int i = 0; i < expeditionHeroes.Count; i++)
                {
                    var h = sim.SpawnHero(expeditionHeroes[i], m.ExpeditionStart + new Vec2(12f + i * 2.1f, 10f - i * 1.9f));
                    if (h != null) heroIds.Add(h.Id);
                }
            }
            if (heroIds.Count == 0)
            {
                var fallbackHero = SquadHeroFactory.BuildFromParty(SquadHeroFactory.DefaultPartyIds[0], SquadFaction.Expedition);
                if (fallbackHero != null)
                {
                    var fh = sim.SpawnHero(fallbackHero, m.ExpeditionStart + new Vec2(12f, 10f));
                    if (fh != null) heroIds.Add(fh.Id);
                }
            }

            // Generais Especiais do Arconde (força contrária na Base Arconde)
            int spawnedArchonHeroes = 0;
            for (int i = 0; i < generals.Count; i++)
            {
                var gen = generals[i];
                if (gen?.HeroDef == null) continue;
                var gh = sim.SpawnHero(gen.HeroDef, m.VoidStart - new Vec2(12f + i * 2.5f, 10f - i * 2.2f));
                if (gh != null)
                {
                    spawnedArchonHeroes++;
                    if (tier >= 3)
                    {
                        gh.Level = Math.Min(SquadCombatRules.MaxHeroLevel, 1 + (tier - 2));
                        sim.RefreshHeroStats(gh, true);
                    }
                }
            }
            if (spawnedArchonHeroes == 0 && voidHero != null)
                sim.SpawnHero(voidHero, m.VoidStart - new Vec2(12f, 10f));

            // Pequena vanguarda inicial simétrica (3v3: 2 tropas terrestres + 1 monstro de cada lado)
            sim.SpawnUnit("anu_cls_sucateiro", SquadFaction.Expedition, m.ExpeditionStart + new Vec2(15f, 15f));
            sim.SpawnUnit("anu_cls_bio_alquimista", SquadFaction.Expedition, m.ExpeditionStart + new Vec2(13f, 17f));
            sim.SpawnUnit("anu_mon_mecha_raccoon_scrapper", SquadFaction.Expedition, m.ExpeditionStart + new Vec2(17f, 13f));
            sim.SpawnUnit(SquadCatalog.VoidMelee, SquadFaction.Void, m.VoidStart - new Vec2(15f, 15f));
            sim.SpawnUnit(SquadCatalog.VoidRanged, SquadFaction.Void, m.VoidStart - new Vec2(13f, 17f));
            sim.SpawnUnit("arc_mon_khardun_scout_weak", SquadFaction.Void, m.VoidStart - new Vec2(17f, 13f));

            // Ondas automáticas LoL configuradas e ativas (início sincronizado em 14s para ambos os lados)
            SquadLaneWaveSystem.ConfigureDefaultLineups(anu);
            SquadLaneWaveSystem.ConfigureDefaultLineups(archon);
            anu.WaveConfig.AutoWavesEnabled = true;
            anu.WaveConfig.WaveIntervalSeconds = 26f;
            anu.WaveConfig.WaveTimer = 14f;
            archon.WaveConfig.AutoWavesEnabled = true;
            archon.WaveConfig.WaveIntervalSeconds = Math.Max(15f, (28f - tier * 1.5f) / Math.Max(0.9f, aiMult));
            archon.WaveConfig.WaveTimer = 14f;

            sim.RecomputeSupply();
            sim.Tick(SquadBattleSim.FixedStep);
            return heroIds;
        }

        private static (Vec2 A, Vec2 B) BuildTheaterGeometryAndDecor(SquadBattleSim sim, SquadMapLayout m, SquadTheaterLayoutKind kind, Random rng)
        {
            float ws = m.WorldSize;
            Vec2 relayA;
            Vec2 relayB;

            switch (kind)
            {
                case SquadTheaterLayoutKind.ArquipelagoAbissal:
                    relayA = BuildLayout_ArquipelagoAbissal(sim, m, ws);
                    relayB = Mirror(m, relayA);
                    break;
                case SquadTheaterLayoutKind.CaldeiraVulcanica:
                    relayA = BuildLayout_CaldeiraVulcanica(sim, m, ws);
                    relayB = Mirror(m, relayA);
                    break;
                case SquadTheaterLayoutKind.LabirintoPrismas:
                    relayA = BuildLayout_LabirintoPrismas(sim, m, ws);
                    relayB = Mirror(m, relayA);
                    break;
                case SquadTheaterLayoutKind.CanyonDunas:
                    relayA = BuildLayout_CanyonDunas(sim, m, ws);
                    relayB = Mirror(m, relayA);
                    break;
                case SquadTheaterLayoutKind.CidadelaEclipse:
                    relayA = BuildLayout_CidadelaEclipse(sim, m, ws);
                    relayB = Mirror(m, relayA);
                    break;
                default:
                    relayA = BuildLayout_FendaDeAurora(sim, m, ws);
                    relayB = Mirror(m, relayA);
                    break;
            }

            // Decor de borda adaptado ao layout (árvores / ruínas / rochas)
            string edgeDecor = kind == SquadTheaterLayoutKind.CaldeiraVulcanica || kind == SquadTheaterLayoutKind.CanyonDunas ? "rock"
                : kind == SquadTheaterLayoutKind.LabirintoPrismas || kind == SquadTheaterLayoutKind.CidadelaEclipse ? "ruin"
                : "tree";
            GetTheaterExpansionCoords(ws, kind, out var naturals, out var contested);
            var camps = GetTheaterCampCoords();
            var bossCenter = new Vec2(ws * 0.5f, ws * 0.5f);
            var laneWps = new List<Vec2>(30);
            laneWps.AddRange(SquadLaneWaveSystem.GetWaypoints(m, SquadLaneId.Top, SquadFaction.Expedition));
            laneWps.AddRange(SquadLaneWaveSystem.GetWaypoints(m, SquadLaneId.Mid, SquadFaction.Expedition));
            laneWps.AddRange(SquadLaneWaveSystem.GetWaypoints(m, SquadLaneId.Bot, SquadFaction.Expedition));
            laneWps.AddRange(SquadLaneWaveSystem.GetWaypoints(m, SquadLaneId.Top, SquadFaction.Void));
            laneWps.AddRange(SquadLaneWaveSystem.GetWaypoints(m, SquadLaneId.Mid, SquadFaction.Void));
            laneWps.AddRange(SquadLaneWaveSystem.GetWaypoints(m, SquadLaneId.Bot, SquadFaction.Void));

            for (int i = 0; i < 72; i++)
            {
                float t = (float)rng.NextDouble();
                int side = i % 4;
                float inset = 5f + (float)rng.NextDouble() * 5.5f;
                Vec2 p = side == 0 ? new Vec2(inset, t * ws)
                    : side == 1 ? new Vec2(ws - inset, t * ws)
                    : side == 2 ? new Vec2(t * ws, inset)
                    : new Vec2(t * ws, ws - inset);
                if (Vec2.Distance(p, m.ExpeditionStart) < 30f || Vec2.Distance(p, m.VoidStart) < 30f) continue;
                if (Vec2.Distance(p, relayA) < 12f || Vec2.Distance(p, relayB) < 12f) continue;
                if (Vec2.Distance(p, bossCenter) < 14f) continue;
                bool blocked = false;
                for (int n = 0; n < naturals.Length; n++)
                {
                    if (Vec2.Distance(p, naturals[n]) < 14f || Vec2.Distance(p, Mirror(m, naturals[n])) < 14f)
                    { blocked = true; break; }
                }
                if (blocked) continue;
                if (Vec2.Distance(p, contested) < 14f || Vec2.Distance(p, Mirror(m, contested)) < 14f) continue;
                for (int c = 0; c < camps.Length; c++)
                {
                    if (Vec2.Distance(p, camps[c]) < 10f || Vec2.Distance(p, Mirror(m, camps[c])) < 10f)
                    { blocked = true; break; }
                }
                if (blocked) continue;
                for (int w = 0; w < laneWps.Count; w++)
                {
                    if (Vec2.Distance(p, laneWps[w]) < 10f)
                    { blocked = true; break; }
                }
                if (blocked) continue;
                m.Decor.Add(new SquadDecor { Kind = edgeDecor, Pos = p, Scale = 0.85f + (float)rng.NextDouble() * 0.65f, YawDeg = (float)rng.NextDouble() * 360f });
                sim.Grid.BlockCircle(p, 1.1f);
            }

            return (relayA, relayB);
        }

        private static void GetTheaterExpansionCoords(float ws, SquadTheaterLayoutKind layoutKind, out Vec2[] naturals, out Vec2 contested)
        {
            float natOffset = layoutKind == SquadTheaterLayoutKind.CaldeiraVulcanica ? 32f
                : layoutKind == SquadTheaterLayoutKind.CanyonDunas ? 24f
                : 28f;
            naturals = new[] { new Vec2(natOffset, ws * 0.50f), new Vec2(ws * 0.50f, natOffset) };
            // Expansões disputadas — folga >= 24m (17m+ do arco de minerais) das novas rotas Top[2]/Bot[2]=(19, ws-19)
            contested = layoutKind == SquadTheaterLayoutKind.CidadelaEclipse
                ? new Vec2(42f, ws - 42f)
                : new Vec2(36f, ws - 36f);
        }

        private static Vec2[] GetTheaterCampCoords()
        {
            // Folga >= 15.9m dos arcos minerais naturais (incl. CaldeiraVulcanica), >= 12.6m das rotas e >= 8.9m de rochas/muralhas.
            return new[]
            {
                new Vec2(66f, 46f),
                new Vec2(40f, 118f),
                new Vec2(118f, 40f),
            };
        }

        // Layout 1: Fenda de Aurora — 3 rotas equilibradas com cordilheiras espelhadas
        private static Vec2 BuildLayout_FendaDeAurora(SquadBattleSim sim, SquadMapLayout m, float ws)
        {
            var ridges = new[]
            {
                new[] { new Vec2(46f, 82f), new Vec2(62f, 108f) },
                new[] { new Vec2(82f, 46f), new Vec2(108f, 62f) },
                new[] { new Vec2(60f, 134f), new Vec2(82f, 128f) },
            };
            foreach (var seg in ridges)
            {
                AddRidge(sim, m, seg[0], seg[1]);
                AddRidge(sim, m, Mirror(m, seg[0]), Mirror(m, seg[1]));
            }
            var rocks = new[] { new Vec2(56f, 24f), new Vec2(24f, 56f), new Vec2(78f, 94f), new Vec2(94f, 78f) };
            foreach (var r in rocks)
            {
                AddRock(sim, m, r, 2.3f);
                AddRock(sim, m, Mirror(m, r), 2.3f);
            }
            return new Vec2(ws * 0.25f, ws * 0.72f);
        }

        // Layout 2: Arquipélago Abissal — ilhas ligadas por pontes estreitas e recifes
        private static Vec2 BuildLayout_ArquipelagoAbissal(SquadBattleSim sim, SquadMapLayout m, float ws)
        {
            var reefs = new[]
            {
                new[] { new Vec2(ws * 0.22f, ws * 0.42f), new Vec2(ws * 0.34f, ws * 0.56f) },
                new[] { new Vec2(ws * 0.42f, ws * 0.22f), new Vec2(ws * 0.56f, ws * 0.34f) },
                new[] { new Vec2(ws * 0.40f, ws * 0.62f), new Vec2(ws * 0.46f, ws * 0.68f) },
            };
            foreach (var seg in reefs)
            {
                AddRidge(sim, m, seg[0], seg[1]);
                AddRidge(sim, m, Mirror(m, seg[0]), Mirror(m, seg[1]));
            }
            var islets = new[] { new Vec2(ws * 0.38f, ws * 0.46f), new Vec2(ws * 0.46f, ws * 0.38f), new Vec2(ws * 0.28f, ws * 0.64f) };
            foreach (var r in islets)
            {
                AddRock(sim, m, r, 2.8f);
                AddRock(sim, m, Mirror(m, r), 2.8f);
            }
            return new Vec2(ws * 0.30f, ws * 0.78f);
        }

        // Layout 3: Caldeira Vulcânica — anel de basalto ao redor da bacia central com 4 passagens
        private static Vec2 BuildLayout_CaldeiraVulcanica(SquadBattleSim sim, SquadMapLayout m, float ws)
        {
            float c = ws * 0.5f;
            var arcs = new[]
            {
                new[] { new Vec2(c - 28f, c + 12f), new Vec2(c - 14f, c + 28f) },
                new[] { new Vec2(c + 14f, c - 28f), new Vec2(c + 28f, c - 12f) },
            };
            foreach (var seg in arcs)
            {
                AddRidge(sim, m, seg[0], seg[1]);
                AddRidge(sim, m, Mirror(m, seg[0]), Mirror(m, seg[1]));
            }
            var vents = new[]
            {
                new Vec2(c - 34f, c - 14f),
                new Vec2(c - 14f, c - 34f),
                new Vec2(c - 12f, c + 12f)
            };
            foreach (var v in vents)
            {
                AddRock(sim, m, v, 3.0f);
                AddRock(sim, m, Mirror(m, v), 3.0f);
            }
            return new Vec2(c - 42f, c + 38f);
        }

        // Layout 4: Labirinto de Prismas — pilares angulados criando linhas de visão diagonais
        private static Vec2 BuildLayout_LabirintoPrismas(SquadBattleSim sim, SquadMapLayout m, float ws)
        {
            var prisms = new[]
            {
                new[] { new Vec2(ws * 0.24f, ws * 0.56f), new Vec2(ws * 0.30f, ws * 0.44f) },
                new[] { new Vec2(ws * 0.38f, ws * 0.68f), new Vec2(ws * 0.48f, ws * 0.62f) },
                new[] { new Vec2(ws * 0.56f, ws * 0.24f), new Vec2(ws * 0.44f, ws * 0.30f) },
                new[] { new Vec2(ws * 0.40f, ws * 0.31f), new Vec2(ws * 0.46f, ws * 0.37f) },
            };
            foreach (var seg in prisms)
            {
                AddRidge(sim, m, seg[0], seg[1]);
                AddRidge(sim, m, Mirror(m, seg[0]), Mirror(m, seg[1]));
            }
            var ruinPos = new Vec2(ws * 0.32f, ws * 0.72f);
            var mirrorRuinPos = Mirror(m, ruinPos);
            sim.Grid.BlockCircle(ruinPos, 1.8f);
            m.Decor.Add(new SquadDecor { Kind = "ruin", Pos = ruinPos, Scale = 2.1f, YawDeg = 45f });
            sim.Grid.BlockCircle(mirrorRuinPos, 1.8f);
            m.Decor.Add(new SquadDecor { Kind = "ruin", Pos = mirrorRuinPos, Scale = 2.1f, YawDeg = 225f });
            return new Vec2(ws * 0.28f, ws * 0.68f);
        }

        // Layout 5: Cânion de Dunas — paredes escalonadas desenhando curvas amplas e oásis
        private static Vec2 BuildLayout_CanyonDunas(SquadBattleSim sim, SquadMapLayout m, float ws)
        {
            var dunes = new[]
            {
                new[] { new Vec2(ws * 0.20f, ws * 0.44f), new Vec2(ws * 0.40f, ws * 0.48f) },
                new[] { new Vec2(ws * 0.44f, ws * 0.20f), new Vec2(ws * 0.48f, ws * 0.40f) },
                new[] { new Vec2(ws * 0.26f, ws * 0.70f), new Vec2(ws * 0.34f, ws * 0.62f) },
            };
            foreach (var seg in dunes)
            {
                AddRidge(sim, m, seg[0], seg[1]);
                AddRidge(sim, m, Mirror(m, seg[0]), Mirror(m, seg[1]));
            }
            AddRock(sim, m, new Vec2(ws * 0.40f, ws * 0.30f), 2.1f);
            AddRock(sim, m, Mirror(m, new Vec2(ws * 0.40f, ws * 0.30f)), 2.1f);
            return new Vec2(ws * 0.24f, ws * 0.76f);
        }

        // Layout 6: Cidadela Eclipse — muralhas concêntricas com avenida central e portões gêmeos
        private static Vec2 BuildLayout_CidadelaEclipse(SquadBattleSim sim, SquadMapLayout m, float ws)
        {
            float c = ws * 0.5f;
            var walls = new[]
            {
                new[] { new Vec2(c - 44f, c - 8f), new Vec2(c - 28f, c - 8f) },
                new[] { new Vec2(c - 8f, c - 44f), new Vec2(c - 8f, c - 28f) },
                new[] { new Vec2(c - 24f, c + 18f), new Vec2(c - 8f, c + 30f) },
            };
            foreach (var seg in walls)
            {
                AddRidge(sim, m, seg[0], seg[1]);
                AddRidge(sim, m, Mirror(m, seg[0]), Mirror(m, seg[1]));
            }
            // Obeliscos em flancos simétricos fora da rota Mid (folga >= 6.29m com raio de bloqueio 2.2m).
            var obelisks = new[] { new Vec2(c - 26f, c - 14f), new Vec2(c - 32f, c + 32f) };
            foreach (var o in obelisks)
            {
                sim.Grid.BlockCircle(o, 2.2f);
                m.Decor.Add(new SquadDecor { Kind = "ruin", Pos = o, Scale = 2.6f, YawDeg = 30f });
                var mo = Mirror(m, o);
                sim.Grid.BlockCircle(mo, 2.2f);
                m.Decor.Add(new SquadDecor { Kind = "ruin", Pos = mo, Scale = 2.6f, YawDeg = 210f });
            }
            return new Vec2(c - 40f, c + 28f);
        }

        private static void PopulateTheaterExpansionsAndCamps(
            SquadBattleSim sim,
            SquadMapLayout m,
            SquadTheaterLayoutKind layoutKind,
            SquadPlanetTheaterSpec spec)
        {
            float ws = m.WorldSize;
            GetTheaterExpansionCoords(ws, layoutKind, out var naturals, out var contested);
            int metBonus = layoutKind == SquadTheaterLayoutKind.CaldeiraVulcanica ? 400 : 0;
            int minBonus = layoutKind == SquadTheaterLayoutKind.LabirintoPrismas ? 400 : 0;
            int orgBonus = layoutKind == SquadTheaterLayoutKind.ArquipelagoAbissal ? 400 : 0;

            foreach (var n in naturals)
            {
                AddMineralArc(sim, n, 7.5f, 5, 1500 + minBonus, 200f);
                AddMineralArc(sim, Mirror(m, n), 7.5f, 5, 1500 + minBonus, 20f);
                sim.SpawnResource(PlanetResourceType.Metals, n + new Vec2(7f, -4f), 1200 + metBonus);
                sim.SpawnResource(PlanetResourceType.Metals, Mirror(m, n + new Vec2(7f, -4f)), 1200 + metBonus);
                sim.SpawnResource(PlanetResourceType.OrganicMatter, n + new Vec2(-5f, -6f), 1300 + orgBonus);
                sim.SpawnResource(PlanetResourceType.OrganicMatter, n + new Vec2(3f, 6f), 1300 + orgBonus);
                sim.SpawnResource(PlanetResourceType.OrganicMatter, Mirror(m, n + new Vec2(-5f, -6f)), 1300 + orgBonus);
                sim.SpawnResource(PlanetResourceType.OrganicMatter, Mirror(m, n + new Vec2(3f, 6f)), 1300 + orgBonus);
            }

            // Expansões disputadas de flanco (compartilhadas com edgeDecor)
            AddMineralArc(sim, contested, 7f, 5, 1750 + minBonus, 120f);
            AddMineralArc(sim, Mirror(m, contested), 7f, 5, 1750 + minBonus, 300f);
            sim.SpawnResource(PlanetResourceType.OrganicMatter, contested + new Vec2(5f, 5f), 1500 + orgBonus);
            sim.SpawnResource(PlanetResourceType.OrganicMatter, Mirror(m, contested + new Vec2(5f, 5f)), 1500 + orgBonus);
            sim.SpawnResource(PlanetResourceType.Metals, contested + new Vec2(-5f, -5f), 1400 + metBonus);
            sim.SpawnResource(PlanetResourceType.Metals, Mirror(m, contested + new Vec2(-5f, -5f)), 1400 + metBonus);

            // Expansões e acampamentos neutros com creep_ring e spore_node
            var pool = (spec?.CreepPool != null && spec.CreepPool.Length >= 3)
                ? spec.CreepPool
                : new[] { "creep_sapo", "creep_guaxinim", "creep_cao" };
            string bossId = !string.IsNullOrWhiteSpace(spec?.BossCreepId) ? spec.BossCreepId : "creep_dragao";
            var camps = GetTheaterCampCoords();

            string p0 = !string.IsNullOrWhiteSpace(pool[0]) ? pool[0] : "creep_sapo";
            string p1 = !string.IsNullOrWhiteSpace(pool[1]) ? pool[1] : p0;
            string p2 = !string.IsNullOrWhiteSpace(pool[2]) ? pool[2] : p1;
            string p3 = pool.Length > 3 && !string.IsNullOrWhiteSpace(pool[3]) ? pool[3] : p0;
            string p4 = pool.Length > 4 && !string.IsNullOrWhiteSpace(pool[4]) ? pool[4] : p1;

            AddCampPair(sim, m, "Guarda da Fronteira", camps[0], p0, p0, p0);
            AddCampPair(sim, m, "Covil dos Flancos", camps[1], p1, p1, p3);
            AddCampPair(sim, m, "Santuário Selvagem", camps[2], p2, p2, p4);
            Vec2 bossCenter = new Vec2(ws * 0.5f, ws * 0.5f);
            sim.AddCreepCamp("Altar do Guardião Central", bossCenter, bossId);
            m.Decor.Add(new SquadDecor { Kind = "creep_ring", Pos = bossCenter, Scale = 1.65f, YawDeg = 0f });
            m.Decor.Add(new SquadDecor { Kind = "floor_tile", Pos = bossCenter, Scale = 1.5f, YawDeg = 45f });
            if (layoutKind == SquadTheaterLayoutKind.ArquipelagoAbissal)
            {
                m.Decor.Add(new SquadDecor { Kind = "bridge", Pos = new Vec2(ws * 0.36f, ws * 0.50f), Scale = 1.2f, YawDeg = 0f });
                m.Decor.Add(new SquadDecor { Kind = "bridge", Pos = Mirror(m, new Vec2(ws * 0.36f, ws * 0.50f)), Scale = 1.2f, YawDeg = 180f });
            }
            if (layoutKind == SquadTheaterLayoutKind.CidadelaEclipse)
            {
                // Portões decorativos nos flancos opostos aos obeliscos (sem bloqueio e fora do eixo central Mid).
                var gatePos = new Vec2(ws * 0.5f - 14f, ws * 0.5f - 26f);
                m.Decor.Add(new SquadDecor { Kind = "gate", Pos = gatePos, Scale = 1.15f, YawDeg = 45f });
                m.Decor.Add(new SquadDecor { Kind = "gate", Pos = Mirror(m, gatePos), Scale = 1.15f, YawDeg = 225f });
            }
        }

        private static void BuildConquestAnuBase(SquadBattleSim sim, SquadMapLayout m, Vec2 start, bool startWithoutPlayerMain)
        {
            SquadEntity main = null;
            Vec2 basePos;
            if (!startWithoutPlayerMain)
            {
                main = sim.PlaceBuilding(SquadCatalog.ExpMain, SquadFaction.Expedition, start, complete: true);
                if (main != null) main.IsPrimaryCitadel = true;
                basePos = main != null ? main.Pos : sim.Grid.SnapBuildingCenter(start, 4);
                sim.PlaceBuilding(SquadCatalog.ExpBarracks, SquadFaction.Expedition, start + new Vec2(12f, 2f), complete: true);
                sim.PlaceBuilding(SquadConquestCatalog.ExpMonsterDen, SquadFaction.Expedition, start + new Vec2(2f, 12f), complete: true);
                sim.PlaceBuilding(SquadConquestCatalog.ExpShipHangar, SquadFaction.Expedition, start + new Vec2(-5f, 13f), complete: true);
                sim.PlaceBuilding(SquadConquestCatalog.ExpMineRefinery, SquadFaction.Expedition, start + new Vec2(12f, -8f), complete: true);
                sim.PlaceBuilding(SquadCatalog.ExpSupply, SquadFaction.Expedition, start + new Vec2(-10f, 20f), complete: true);
                sim.PlaceBuilding(SquadCatalog.ExpForge, SquadFaction.Expedition, start + new Vec2(19f, -7f), complete: true);
                sim.PlaceBuilding(SquadCatalog.ExpSanctum, SquadFaction.Expedition, start + new Vec2(17f, -17f), complete: true);

                // Decoracao modular ANU (piso, portao, muralhas, estatuas, braseiros, estandartes)
                m.Decor.Add(new SquadDecor { Kind = "floor_tile", Pos = start, Scale = 1.4f, YawDeg = 0f });
                m.Decor.Add(new SquadDecor { Kind = "gate", Pos = start + new Vec2(18f, 18f), Scale = 1.0f, YawDeg = 45f });
                m.Decor.Add(new SquadDecor { Kind = "wall", Pos = start + new Vec2(12f, 20f), Scale = 1.0f, YawDeg = 45f });
                m.Decor.Add(new SquadDecor { Kind = "wall", Pos = start + new Vec2(20f, 12f), Scale = 1.0f, YawDeg = 45f });
                m.Decor.Add(new SquadDecor { Kind = "statue", Pos = start + new Vec2(8f, 16f), Scale = 1.0f, YawDeg = 45f });
                m.Decor.Add(new SquadDecor { Kind = "brazier", Pos = start + new Vec2(16f, 8f), Scale = 1.0f, YawDeg = 0f });
                m.Decor.Add(new SquadDecor { Kind = "banner", Pos = start + new Vec2(6f, 6f), Scale = 1.0f, YawDeg = 45f });

                // Torres defensivas nas 3 rotas (Top, Mid, Bot) + Torre Avançada no Meio
                sim.PlaceBuilding(SquadCatalog.ExpTower, SquadFaction.Expedition, start + new Vec2(6f, 24f), complete: true);
                sim.PlaceBuilding(SquadCatalog.ExpTower, SquadFaction.Expedition, start + new Vec2(22f, 22f), complete: true);
                sim.PlaceBuilding(SquadCatalog.ExpTower, SquadFaction.Expedition, start + new Vec2(24f, 6f), complete: true);
                sim.PlaceBuilding(SquadCatalog.ExpTower, SquadFaction.Expedition, new Vec2(m.WorldSize * 0.34f, m.WorldSize * 0.34f), complete: true);
            }
            else
            {
                // Primeiro pouso em Terra Nova: apenas plataforma de aterrissagem livre para o jogador construir a Cidadela ANU.
                int mainFootprint = SquadCatalog.Building(SquadCatalog.ExpMain)?.FootprintTiles ?? 4;
                basePos = sim.Grid.SnapBuildingCenter(start, mainFootprint);
                m.Decor.Add(new SquadDecor { Kind = "floor_tile", Pos = basePos, Scale = 1.4f, YawDeg = 0f });
            }

            // Linha de Cristais, Metais & Matéria Orgânica atrás da Cidadela ANU (Met1 afastado da Forja)
            AddMineralArc(sim, basePos, 14f, 7, 1800, 200f);
            sim.SpawnResource(PlanetResourceType.Metals, basePos + new Vec2(3f, -19f), 1500);
            sim.SpawnResource(PlanetResourceType.Metals, basePos + new Vec2(-15f, 3f), 1500);
            sim.SpawnResource(PlanetResourceType.OrganicMatter, basePos + new Vec2(-13f, -11f), 1400);
            sim.SpawnResource(PlanetResourceType.OrganicMatter, basePos + new Vec2(8f, -14f), 1400);
            sim.SpawnResource(PlanetResourceType.OrganicMatter, basePos + new Vec2(-14f, 8f), 1400);
            m.Decor.Add(new SquadDecor { Kind = "spore_node", Pos = basePos + new Vec2(-13f, -11f), Scale = 1.0f, YawDeg = 20f });

            if (startWithoutPlayerMain)
            {
                // 4 coletores iniciais em terreno aberto (fora do footprint 4x4 da futura Cidadela e sem sobrepor recursos).
                // Sem auto-coleta antes de existir um dropoff (ExpMain) para evitar que travem com carga cheia longe da base.
                var starterCollectors = new[]
                {
                    SquadCatalog.ExpWorker,
                    SquadCatalog.ExpWorker,
                    SquadConquestCatalog.ExpWorkerDrone,
                    SquadConquestCatalog.ExpWorkerGolem
                };
                for (int i = 0; i < starterCollectors.Length; i++)
                {
                    sim.SpawnUnit(starterCollectors[i], SquadFaction.Expedition, basePos + new Vec2(6f, -2f + i * 2f));
                }
            }
            else
            {
                // 5 Robôs Mineradores / Coletores em linha livre ao sul da Cidadela (fora da Refinaria)
                var collectorIds = new[]
                {
                    SquadCatalog.ExpWorker,
                    SquadCatalog.ExpWorker,
                    SquadCatalog.ExpWorker,
                    SquadConquestCatalog.ExpWorkerDrone,
                    SquadConquestCatalog.ExpWorkerGolem
                };
                for (int i = 0; i < collectorIds.Length; i++)
                {
                    var w = sim.SpawnUnit(collectorIds[i], SquadFaction.Expedition, basePos + new Vec2(-3f + i * 2f, -5f));
                    if (w == null) continue;
                    var rType = i == 2 ? PlanetResourceType.OrganicMatter : (i >= 3 ? PlanetResourceType.Metals : PlanetResourceType.Minerals);
                    var node = sim.NearestResource(w.Pos, rType, 45f) ?? sim.NearestResource(w.Pos, PlanetResourceType.Minerals, 50f);
                    if (node != null) sim.IssueOrder(w, SquadOrder.Gather(node.Id));
                }
                if (main != null) sim.SetRally(main, start + new Vec2(10f, 10f), 0);
            }
        }

        private static void BuildConquestArchonBase(SquadBattleSim sim, SquadMapLayout m, Vec2 start)
        {
            var main = sim.PlaceBuilding(SquadCatalog.VoidMain, SquadFaction.Void, start, complete: true);
            if (main != null) main.IsPrimaryCitadel = true;
            int mainFootprint = SquadCatalog.Building(SquadCatalog.VoidMain)?.FootprintTiles ?? 4;
            Vec2 basePos = main != null ? main.Pos : sim.Grid.SnapBuildingCenter(start, mainFootprint);
            sim.PlaceBuilding(SquadCatalog.VoidBarracks, SquadFaction.Void, start + new Vec2(-12f, -2f), complete: true);
            sim.PlaceBuilding(SquadConquestCatalog.VoidMonsterPit, SquadFaction.Void, start + new Vec2(-2f, -12f), complete: true);
            sim.PlaceBuilding(SquadConquestCatalog.VoidShipyard, SquadFaction.Void, start + new Vec2(5f, -13f), complete: true);
            sim.PlaceBuilding(SquadConquestCatalog.VoidMineExtractor, SquadFaction.Void, start + new Vec2(-12f, 8f), complete: true);
            sim.PlaceBuilding(SquadCatalog.VoidSupply, SquadFaction.Void, start + new Vec2(10f, -20f), complete: true);
            sim.PlaceBuilding(SquadCatalog.VoidForge, SquadFaction.Void, start + new Vec2(-19f, 7f), complete: true);
            sim.PlaceBuilding(SquadCatalog.VoidSanctum, SquadFaction.Void, start + new Vec2(-17f, 17f), complete: true);

            // Decoracao modular Arconde (piso, portao, muralhas, estatuas, braseiros, estandartes)
            m.Decor.Add(new SquadDecor { Kind = "floor_tile", Pos = start, Scale = 1.4f, YawDeg = 180f });
            m.Decor.Add(new SquadDecor { Kind = "gate", Pos = start - new Vec2(18f, 18f), Scale = 1.0f, YawDeg = 225f });
            m.Decor.Add(new SquadDecor { Kind = "wall", Pos = start - new Vec2(12f, 20f), Scale = 1.0f, YawDeg = 225f });
            m.Decor.Add(new SquadDecor { Kind = "wall", Pos = start - new Vec2(20f, 12f), Scale = 1.0f, YawDeg = 225f });
            m.Decor.Add(new SquadDecor { Kind = "statue", Pos = start - new Vec2(8f, 16f), Scale = 1.0f, YawDeg = 225f });
            m.Decor.Add(new SquadDecor { Kind = "brazier", Pos = start - new Vec2(16f, 8f), Scale = 1.0f, YawDeg = 180f });
            m.Decor.Add(new SquadDecor { Kind = "banner", Pos = start - new Vec2(6f, 6f), Scale = 1.0f, YawDeg = 225f });

            // Torres Espinho Arconde nas 3 rotas (Top, Mid, Bot) + Torre Avançada no Meio
            sim.PlaceBuilding(SquadCatalog.VoidTower, SquadFaction.Void, start + new Vec2(-6f, -24f), complete: true);
            sim.PlaceBuilding(SquadCatalog.VoidTower, SquadFaction.Void, start + new Vec2(-22f, -22f), complete: true);
            sim.PlaceBuilding(SquadCatalog.VoidTower, SquadFaction.Void, start + new Vec2(-24f, -6f), complete: true);
            sim.PlaceBuilding(SquadCatalog.VoidTower, SquadFaction.Void, new Vec2(m.WorldSize * 0.66f, m.WorldSize * 0.66f), complete: true);

            // Recursos da Base Arconde (Minerais, Metais e 3 nódulos de Matéria Orgânica espelhados)
            AddMineralArc(sim, basePos, 14f, 7, 1800, 20f);
            sim.SpawnResource(PlanetResourceType.Metals, basePos + new Vec2(-3f, 19f), 1500);
            sim.SpawnResource(PlanetResourceType.Metals, basePos + new Vec2(15f, -3f), 1500);
            sim.SpawnResource(PlanetResourceType.OrganicMatter, basePos + new Vec2(13f, 11f), 1400);
            sim.SpawnResource(PlanetResourceType.OrganicMatter, basePos + new Vec2(-8f, 14f), 1400);
            sim.SpawnResource(PlanetResourceType.OrganicMatter, basePos + new Vec2(14f, -8f), 1400);
            m.Decor.Add(new SquadDecor { Kind = "spore_node", Pos = basePos + new Vec2(13f, 11f), Scale = 1.0f, YawDeg = 200f });

            for (int i = 0; i < StartWorkers; i++)
            {
                var w = sim.SpawnUnit(SquadCatalog.VoidWorker, SquadFaction.Void, basePos + new Vec2(3f - i * 2f, 5f));
                if (w == null) continue;
                var rType = i == 2 ? PlanetResourceType.OrganicMatter : (i >= 3 ? PlanetResourceType.Metals : PlanetResourceType.Minerals);
                var node = sim.NearestResource(w.Pos, rType, 45f) ?? sim.NearestResource(w.Pos, PlanetResourceType.Minerals, 50f);
                if (node != null) sim.IssueOrder(w, SquadOrder.Gather(node.Id));
            }
            if (main != null) sim.SetRally(main, start - new Vec2(10f, 10f), 0);
        }

        private static void BuildBase(SquadBattleSim sim, SquadMapLayout m, SquadFaction f, Vec2 start, bool mirrored)
        {
            var main = sim.PlaceBuilding(SquadCatalog.MainOf(f), f, start, complete: true);
            // Linha de cristais atrás do centro (voltada para o canto do mapa)
            AddMineralArc(sim, main.Pos, 12f, 7, 1500, mirrored ? 20f : 200f);
            var metalA = mirrored ? main.Pos + new Vec2(-2f, 13f) : main.Pos + new Vec2(2f, -13f);
            var metalB = mirrored ? main.Pos + new Vec2(13f, -2f) : main.Pos + new Vec2(-13f, 2f);
            sim.SpawnResource(PlanetResourceType.Metals, metalA, 1200);
            sim.SpawnResource(PlanetResourceType.Metals, metalB, 1200);
            for (int i = 0; i < StartWorkers; i++)
            {
                var dir = mirrored ? new Vec2(-1f, -1f) : new Vec2(1f, 1f);
                var w = sim.SpawnUnit(SquadCatalog.WorkerOf(f), f, main.Pos + dir * 6f + new Vec2(i * 1.1f - 2.2f, -(i * 1.1f - 2.2f)));
                var node = sim.NearestResource(w.Pos, PlanetResourceType.Minerals, 40f);
                if (node != null) sim.IssueOrder(w, SquadOrder.Gather(node.Id));
            }
            sim.SetRally(main, main.Pos + (mirrored ? new Vec2(-7f, -7f) : new Vec2(7f, 7f)), 0);
        }

        private static void AddMineralArc(SquadBattleSim sim, Vec2 center, float radius, int count, int amount, float startDeg)
        {
            for (int i = 0; i < count; i++)
            {
                double a = (startDeg + i * (60.0 / Math.Max(1, count - 1)) - 5.0) * Math.PI / 180.0;
                var p = center + new Vec2((float)Math.Cos(a), (float)Math.Sin(a)) * radius;
                sim.SpawnResource(PlanetResourceType.Minerals, p, amount);
            }
        }

        private static void AddCampPair(SquadBattleSim sim, SquadMapLayout m, string name, Vec2 p, params string[] creeps)
        {
            sim.AddCreepCamp(name, p, creeps);
            m.Decor.Add(new SquadDecor { Kind = "creep_ring", Pos = p, Scale = 1.0f, YawDeg = 0f });
            var mp = Mirror(m, p);
            sim.AddCreepCamp(name + " II", mp, creeps);
            m.Decor.Add(new SquadDecor { Kind = "creep_ring", Pos = mp, Scale = 1.0f, YawDeg = 180f });
        }

        private static void AddRidge(SquadBattleSim sim, SquadMapLayout m, Vec2 a, Vec2 b)
        {
            float len = Vec2.Distance(a, b);
            int steps = Math.Max(2, (int)(len / 3f));
            for (int i = 0; i <= steps; i++)
            {
                var p = Vec2.Lerp(a, b, i / (float)steps);
                sim.Grid.BlockCircle(p, 3.2f);
                m.Decor.Add(new SquadDecor { Kind = "cliff", Pos = p, Scale = 2.6f + (i % 3) * 0.4f, YawDeg = i * 47f });
            }
        }

        private static void AddRock(SquadBattleSim sim, SquadMapLayout m, Vec2 p, float r)
        {
            sim.Grid.BlockCircle(p, r);
            m.Decor.Add(new SquadDecor { Kind = "rock", Pos = p, Scale = r, YawDeg = p.X * 13f });
        }
    }
}
