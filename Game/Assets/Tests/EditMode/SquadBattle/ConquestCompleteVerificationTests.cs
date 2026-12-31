using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Audio;
using PlanetDiscover.Core.Base;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.SquadBattle;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Tests
{
    /// <summary>
    /// Suite mestra pure-Core EditMode (Wave 5) verificando de ponta a ponta:
    /// anti-farm/GroundBattleWon, perigos de bioma, ataque orbital, IA em conquista,
    /// empate diferido/rendicao/generais unicos, snapshot deterministico + dicts internos,
    /// ponte anu_bridge/progresso/bonus/PlanetaryShield, combate orbital de frota,
    /// Talassa Gelada (cosmos_planet_18), paridade 27 planetas C# <-> JS,
    /// integridade de ConquestLocalization (7 idiomas) e MysticAudioCatalog.
    /// Zero dependencias de motor grafico, editor ou camadas de apresentacao/backend.
    /// </summary>
    public sealed class ConquestCompleteVerificationTests
    {
        private static readonly GameLanguage[] AllSevenLanguages =
        {
            GameLanguage.EN,
            GameLanguage.BR,
            GameLanguage.PT,
            GameLanguage.CH,
            GameLanguage.FR,
            GameLanguage.AL,
            GameLanguage.AR
        };

        private static string ResolveRepoRoot()
        {
            string dir = Directory.GetCurrentDirectory();
            for (int depth = 0; depth < 6 && !string.IsNullOrEmpty(dir); depth++)
            {
                if (Directory.Exists(Path.Combine(dir, "Game", "Assets", "Scripts")))
                    return dir;
                if (Directory.Exists(Path.Combine(dir, "Assets", "Scripts")))
                    return Directory.GetParent(dir)?.FullName ?? dir;
                dir = Directory.GetParent(dir)?.FullName;
            }
            return Directory.GetCurrentDirectory();
        }

        private static string ReadRepoFile(string relativePath)
        {
            string full = Path.Combine(ResolveRepoRoot(), relativePath.Replace('/', Path.DirectorySeparatorChar));
            Assert.IsTrue(File.Exists(full), $"Arquivo esperado ausente: {relativePath}");
            return File.ReadAllText(full);
        }

        private static bool IsForbiddenIconCodePoint(int cp)
        {
            if (cp >= 0x1F000) return true;
            if (cp == 0xFE0F) return true;
            if (cp >= 0x2300 && cp <= 0x23FF) return true;
            if (cp >= 0x2600 && cp <= 0x26FF && cp != 0x2605) return true;
            if (cp >= 0x2700 && cp <= 0x27BF && cp != 0x2713 && cp != 0x2715 && cp != 0x2726) return true;
            if ((cp >= 0x27F0 && cp <= 0x27FF) || (cp >= 0x2900 && cp <= 0x2BFF)) return true;
            if (cp == 0x21BA || cp == 0x21BB || cp == 0x21C4 || cp == 0x21C5
                || cp == 0x2261 || cp == 0x2295 || cp == 0x25CE || cp == 0x25C8)
                return true;
            return false;
        }

        private static bool IsArabicPresentationForm(int cp)
        {
            return (cp >= 0xFB50 && cp <= 0xFDFF) || (cp >= 0xFE70 && cp <= 0xFEFF);
        }

        private static bool IsFinite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);

        private static void RunSteps(SquadBattleSim sim, int ticks)
        {
            for (int i = 0; i < ticks && !sim.IsOver; i++)
                sim.Tick(SquadBattleSim.FixedStep);
        }

        private static void RunSeconds(SquadBattleSim sim, float seconds)
        {
            int steps = Math.Max(1, (int)Math.Ceiling(seconds / SquadBattleSim.FixedStep));
            RunSteps(sim, steps);
        }

        private static SquadBattleSim CreateOpenSim(int size = 64, bool fog = false, int seed = 2026)
        {
            var sim = new SquadBattleSim(size, size, seed)
            {
                FogEnabled = fog
            };
            var exp = sim.Player(SquadFaction.Expedition);
            exp.Minerals = 5000;
            exp.Metals = 5000;
            exp.Organic = 5000;
            var vd = sim.Player(SquadFaction.Void);
            vd.Minerals = 5000;
            vd.Metals = 5000;
            vd.Organic = 5000;
            return sim;
        }

        private static SquadHeroDef CreateHeroDef(string id, SquadFaction faction, int maxHp = 400, int dmg = 20, bool magicImmune = false)
        {
            return new SquadHeroDef
            {
                HeroId = id,
                NamePt = id,
                Faction = faction,
                Body = new SquadUnitDef
                {
                    Id = id,
                    NamePt = id,
                    Faction = faction,
                    Role = SquadUnitRole.Hero,
                    MaxHp = maxHp,
                    MaxMana = 100,
                    Armor = 0,
                    ArmorType = SquadArmorType.Hero,
                    Damage = dmg,
                    AttackRange = 3.0f,
                    AttackCooldown = 1.0f,
                    MoveSpeed = 4.6f,
                    SightRange = 12f,
                    Radius = 0.65f,
                    Tags = magicImmune ? SquadUnitTags.MagicImmune : SquadUnitTags.None,
                    ModelPath = "Models/Characters/Classes/Class_04_Vanguarda"
                }
            };
        }

        private static SquadEntity SpawnTestUnitWithTag(
            SquadBattleSim sim,
            string id,
            SquadFaction faction,
            Vec2 pos,
            int maxHp,
            SquadUnitTags tags = SquadUnitTags.None,
            SquadAltitudeLayer layer = SquadAltitudeLayer.Ground,
            float spellResist = 1f)
        {
            var hero = new SquadHeroDef
            {
                HeroId = id,
                NamePt = id,
                Faction = faction,
                Body = new SquadUnitDef
                {
                    Id = id,
                    NamePt = id,
                    Faction = faction,
                    Role = SquadUnitRole.Ranged,
                    MaxHp = maxHp,
                    MaxMana = 100,
                    Armor = 0,
                    ArmorType = SquadArmorType.Unarmored,
                    Damage = 10,
                    AttackRange = 5f,
                    AttackCooldown = 1.0f,
                    MoveSpeed = 4.2f,
                    SightRange = 10f,
                    Radius = 0.55f,
                    IsFlying = layer != SquadAltitudeLayer.Ground,
                    AltitudeLayer = layer,
                    Tags = tags,
                    SpellResistanceFactor = spellResist,
                    ModelPath = "Models/Characters/Classes/Class_04_Vanguarda"
                }
            };
            var entity = sim.SpawnHero(hero, pos);
            entity.Kind = SquadEntityKind.Unit;
            entity.Hero = null;
            entity.Hp = maxHp;
            entity.MaxHp = maxHp;
            return entity;
        }

        private static List<HangarShipInstance> CreateMarshalShips(int count)
        {
            var list = new List<HangarShipInstance>();
            for (int i = 0; i < count; i++)
            {
                list.Add(new HangarShipInstance
                {
                    ShipId = $"w5_ship_{i + 1}",
                    Name = $"Escolta #{i + 1}",
                    Role = i % 3 == 0 ? CombatShipRole.InfantryFighter
                         : i % 3 == 1 ? CombatShipRole.TankBomber
                         : CombatShipRole.LongRangeArtillery,
                    UpgradeTier = 1,
                    AssignedToMarshalFleet = true,
                    IsDestroyed = false,
                    SurvivingHp = -1
                });
            }
            return list;
        }

        private sealed class JsPlanetEntry
        {
            public string PlanetId;
            public string Biome;
            public string Rarity;
            public int DangerLevel;
            public int RequiredMinLevel;
            public bool IsSecret;
            public bool SupportsRts;
        }

        private static List<JsPlanetEntry> ParseServerPlanetCatalog()
        {
            string src = ReadRepoFile("Server/planet_conquest.mjs");
            int start = src.IndexOf("export const PLANET_CONQUEST_CATALOG = Object.freeze([", StringComparison.Ordinal);
            Assert.GreaterOrEqual(start, 0, "PLANET_CONQUEST_CATALOG nao encontrado em Server/planet_conquest.mjs");
            int end = src.IndexOf("]);", start, StringComparison.Ordinal);
            Assert.Greater(end, start, "Fechamento de PLANET_CONQUEST_CATALOG nao encontrado.");
            string block = src.Substring(start, end - start);

            var entries = new List<JsPlanetEntry>();
            var itemRegex = new Regex(
                @"Object\.freeze\(\{\s*planetId:\s*'(?<id>[^']+)'.*?"
                + @"biome:\s*'(?<biome>[^']+)'.*?"
                + @"rarity:\s*'(?<rarity>[^']+)'.*?"
                + @"dangerLevel:\s*(?<danger>\d+).*?"
                + @"requiredMinLevel:\s*(?<minlv>\d+).*?"
                + @"(?:isSecret:\s*(?<secret>true|false).*?)?"
                + @"supportsRts:\s*(?<rts>true|false)",
                RegexOptions.Singleline);

            foreach (Match m in itemRegex.Matches(block))
            {
                entries.Add(new JsPlanetEntry
                {
                    PlanetId = m.Groups["id"].Value,
                    Biome = m.Groups["biome"].Value,
                    Rarity = m.Groups["rarity"].Value,
                    DangerLevel = int.Parse(m.Groups["danger"].Value, CultureInfo.InvariantCulture),
                    RequiredMinLevel = int.Parse(m.Groups["minlv"].Value, CultureInfo.InvariantCulture),
                    IsSecret = m.Groups["secret"].Success && m.Groups["secret"].Value == "true",
                    SupportsRts = m.Groups["rts"].Value == "true"
                });
            }
            return entries;
        }

        private static string ExtractMethodBody(string source, string marker)
        {
            int idx = source.IndexOf(marker, StringComparison.Ordinal);
            Assert.GreaterOrEqual(idx, 0, $"Marcador nao encontrado: {marker}");
            int openBrace = source.IndexOf('{', idx);
            Assert.GreaterOrEqual(openBrace, 0, $"Abertura de bloco nao encontrada para: {marker}");
            int depth = 0;
            for (int i = openBrace; i < source.Length; i++)
            {
                if (source[i] == '{') depth++;
                else if (source[i] == '}')
                {
                    depth--;
                    if (depth == 0)
                        return source.Substring(openBrace, i - openBrace + 1);
                }
            }
            Assert.Fail($"Fechamento de bloco nao encontrado para: {marker}");
            return string.Empty;
        }

        // =====================================================================
        // 1. Anti-farm GroundBattleWon pre-colony & secret aether non-colonizable
        // =====================================================================

        [Test]
        public void AntiFarm_PreColonyLandingBlockedWithoutGroundBattleWon()
        {
            var galaxy = new StarGalaxySystem(42);
            var mgr = new PlanetConquestManager();
            mgr.EnsureInitializedForGalaxy(galaxy);
            var planet = galaxy.GetPlanet("planet_terra_verde");
            Assert.IsNotNull(planet);

            Assert.IsTrue(mgr.MarkOrbitalPhaseCleared(planet.PlanetId, galaxy, heroLevel: 50, devOverride: false, out string orbErr), orbErr);
            var rec = mgr.GetRecord(planet.PlanetId);
            Assert.IsNotNull(rec);
            Assert.IsTrue(rec.OrbitCleared);
            Assert.IsFalse(rec.GroundBattleWon);

            bool landedPremature = mgr.CompleteMothershipLanding(planet, 10, 12, heroLevel: 50, devOverride: false, out var premReward, out string failReason);
            Assert.IsFalse(landedPremature, "Pouso/fundacao da colonia nao pode ser permitido sem GroundBattleWon=true.");
            Assert.IsNull(premReward);
            Assert.IsNotEmpty(failReason);
            Assert.IsFalse(rec.IsConquered);

            // Apos vencer a batalha terrestre, a fundacao libera e repouso nao duplica recompensa.
            Assert.IsTrue(mgr.MarkGroundConquestBattleWon(planet, out string grdErr), grdErr);
            Assert.IsTrue(rec.GroundBattleWon);
            Assert.IsTrue(mgr.CompleteMothershipLanding(planet, 10, 12, heroLevel: 50, devOverride: false, out var firstReward, out string okErr), okErr);
            Assert.IsNotNull(firstReward);
            Assert.Greater(firstReward.Sovereigns, 0);
            Assert.IsTrue(rec.IsConquered);

            Assert.IsTrue(mgr.CompleteMothershipLanding(planet, 14, 15, heroLevel: 50, devOverride: false, out var repeatReward, out _));
            Assert.IsNull(repeatReward, "Reposicionamento do QG apos conquista nao pode pagar nova recompensa.");

            // Contrato de fonte em GameSession.CompleteMothershipLandingConquest e Server/planet_conquest.mjs
            string gsSrc = ReadRepoFile("Game/Assets/Scripts/Backend/GameSession.cs");
            string landingBody = ExtractMethodBody(gsSrc, "public ActionResult CompleteMothershipLandingConquest(int tileX, int tileZ, string explicitPlanetId, bool syncWithBackend = true)");
            int gateIdx = landingBody.IndexOf("PlanetConquest.CompleteMothershipLanding(", StringComparison.Ordinal);
            int hqIdx = landingBody.IndexOf("EnsureHeadquartersAtLandingForPlanet(", StringComparison.Ordinal);
            Assert.GreaterOrEqual(gateIdx, 0, "CompleteMothershipLandingConquest precisa validar PlanetConquest.CompleteMothershipLanding.");
            Assert.Greater(hqIdx, gateIdx, "EnsureHeadquartersAtLandingForPlanet deve vir somente apos o gate de CompleteMothershipLanding.");

            string jsSrc = ReadRepoFile("Server/planet_conquest.mjs");
            Assert.IsTrue(jsSrc.Contains("ground_battle_won"), "Server/planet_conquest.mjs deve validar ground_battle_won.");
            Assert.IsTrue(jsSrc.Contains("REPEAT_WIN_REWARD_MULTIPLIER = 0.20"), "Server/planet_conquest.mjs deve espelhar 0.20x.");
        }

        [Test]
        public void AntiFarm_RepeatSkirmishRewardIsTwentyPercentAndCapped()
        {
            Assert.AreEqual(0.20f, PlanetConquestManager.RepeatSkirmishRewardFactor, 0.0001f);

            var rarities = new[] { PlanetRarity.Common, PlanetRarity.Rare, PlanetRarity.Legendary };
            foreach (var rarity in rarities)
            {
                for (int danger = 1; danger <= 4; danger++)
                {
                    var full = PlanetConquestManager.ComputeBattleRewards(rarity, danger, won: true);
                    var rep = PlanetConquestManager.ComputeRepeatSkirmishRewards(rarity, danger);

                    int expSob = Math.Min(PlanetConquestManager.RepeatSkirmishMaxSovereigns, Math.Max(20, (int)Math.Round(full.Sovereigns * 0.20f)));
                    int expDust = Math.Min(PlanetConquestManager.RepeatSkirmishMaxCrystalDust, Math.Max(5, (int)Math.Round(full.CrystalDust * 0.20f)));
                    int expMet = Math.Min(PlanetConquestManager.RepeatSkirmishMaxMetals, Math.Max(1, (int)Math.Round(full.Metals * 0.20f)));
                    int expMin = Math.Min(PlanetConquestManager.RepeatSkirmishMaxMinerals, Math.Max(1, (int)Math.Round(full.Minerals * 0.20f)));
                    int expOrg = Math.Min(PlanetConquestManager.RepeatSkirmishMaxOrganic, Math.Max(1, (int)Math.Round(full.Organic * 0.20f)));

                    Assert.AreEqual(expSob, rep.Sovereigns, $"Sovereigns mismatch {rarity} D{danger}");
                    Assert.AreEqual(expDust, rep.CrystalDust, $"CrystalDust mismatch {rarity} D{danger}");
                    Assert.AreEqual(expMet, rep.Metals, $"Metals mismatch {rarity} D{danger}");
                    Assert.AreEqual(expMin, rep.Minerals, $"Minerals mismatch {rarity} D{danger}");
                    Assert.AreEqual(expOrg, rep.Organic, $"Organic mismatch {rarity} D{danger}");
                    Assert.LessOrEqual(rep.Sovereigns, PlanetConquestManager.RepeatSkirmishMaxSovereigns);
                    Assert.LessOrEqual(rep.CrystalDust, PlanetConquestManager.RepeatSkirmishMaxCrystalDust);
                    Assert.LessOrEqual(rep.Metals, PlanetConquestManager.RepeatSkirmishMaxMetals);
                    Assert.LessOrEqual(rep.Minerals, PlanetConquestManager.RepeatSkirmishMaxMinerals);
                    Assert.LessOrEqual(rep.Organic, PlanetConquestManager.RepeatSkirmishMaxOrganic);
                    Assert.Less(rep.Sovereigns, full.Sovereigns, "Repeat reward deve ser estritamente menor que vitoria cheia.");
                }
            }

            string jsSrc = ReadRepoFile("Server/planet_conquest.mjs");
            Assert.IsTrue(jsSrc.Contains($"sovereigns: {PlanetConquestManager.RepeatSkirmishMaxSovereigns}"));
            Assert.IsTrue(jsSrc.Contains($"metals: {PlanetConquestManager.RepeatSkirmishMaxMetals}"));
            Assert.IsTrue(jsSrc.Contains($"minerals: {PlanetConquestManager.RepeatSkirmishMaxMinerals}"));
            Assert.IsTrue(jsSrc.Contains($"organic: {PlanetConquestManager.RepeatSkirmishMaxOrganic}"));
            Assert.IsTrue(jsSrc.Contains($"crystalDust: {PlanetConquestManager.RepeatSkirmishMaxCrystalDust}"));
        }

        [Test]
        public void AntiFarm_SecretAetherSanctuaryIsStrictlyNonColonizable()
        {
            var galaxy = new StarGalaxySystem(42);
            var aether = galaxy.EnsureSecretPlanetAetherUnlocked();
            Assert.IsNotNull(aether);
            Assert.AreEqual("planet_secret_aether", aether.PlanetId);

            Assert.IsTrue(SecretPlanetSceneCatalog.TryGetByPlanetId("planet_secret_aether", out var spec));
            Assert.IsFalse(spec.SupportsPlanetaryConquestRts);

            var mgr = new PlanetConquestManager();
            mgr.EnsureInitializedForGalaxy(galaxy);
            Assert.IsFalse(mgr.MarkOrbitalPhaseCleared(aether.PlanetId, galaxy, heroLevel: 99, devOverride: true, out _));
            Assert.IsFalse(mgr.MarkGroundConquestBattleWon(aether, out _));

            // Mesmo adulterando estado do registro manualmente, CompleteMothershipLanding bloqueia.
            var rec = mgr.GetOrCreateRecord(aether);
            rec.OrbitCleared = true;
            rec.GroundBattleWon = true;
            rec.Stage = PlanetConquestStage.ReadyForMothershipLanding;

            Assert.IsFalse(mgr.CompleteMothershipLanding(aether, 0, 0, heroLevel: 99, devOverride: true, out var rew, out _));
            Assert.IsNull(rew);
            Assert.IsFalse(rec.IsConquered);
        }

        // =====================================================================
        // 2. Biome Hazards (MagmaPulse, AetherFissure, CryoStorm + concurrent)
        // =====================================================================

        [Test]
        public void BiomeHazards_MagmaPulse_DamagesGroundOnlyAndIgnoresAirAndCosmic()
        {
            var sim = CreateOpenSim();
            var center = new Vec2(32f, 32f);
            var ground = SpawnTestUnitWithTag(sim, "hz_ground", SquadFaction.Void, center, maxHp: 500, layer: SquadAltitudeLayer.Ground);
            var air = SpawnTestUnitWithTag(sim, "hz_air", SquadFaction.Void, center, maxHp: 500, layer: SquadAltitudeLayer.Air);
            var cosmic = SpawnTestUnitWithTag(sim, "hz_cosmic", SquadFaction.Void, center, maxHp: 500, layer: SquadAltitudeLayer.Cosmic);

            sim.ActiveHazardKind = SquadBiomeHazardKind.MagmaPulse;
            sim.ActiveHazardIntervalSeconds = 99f;
            sim.BiomeHazardTimer = 99f;
            sim.ActiveBiomeHazardTelegraphs.Add(new SquadBiomeHazardTelegraph
            {
                Kind = SquadBiomeHazardKind.MagmaPulse,
                Pos = center,
                Radius = 10f,
                Damage = 100,
                Total = 0.2f,
                Remaining = 0.1f
            });

            RunSeconds(sim, 0.35f);

            Assert.Less(ground.Hp, 500f, "MagmaPulse deve causar dano em unidades terrestres.");
            Assert.AreEqual(500f, air.Hp, 0.01f, "MagmaPulse deve ignorar unidades aereas.");
            Assert.AreEqual(500f, cosmic.Hp, 0.01f, "MagmaPulse deve ignorar unidades cosmicas.");
        }

        [Test]
        public void BiomeHazards_AetherFissure_DamagesAndStunsGroundOnly()
        {
            var sim = CreateOpenSim();
            var center = new Vec2(32f, 32f);
            var ground = SpawnTestUnitWithTag(sim, "af_ground", SquadFaction.Void, center, maxHp: 500, layer: SquadAltitudeLayer.Ground);
            var air = SpawnTestUnitWithTag(sim, "af_air", SquadFaction.Void, center, maxHp: 500, layer: SquadAltitudeLayer.Air);
            var cosmic = SpawnTestUnitWithTag(sim, "af_cosmic", SquadFaction.Void, center, maxHp: 500, layer: SquadAltitudeLayer.Cosmic);

            sim.ActiveHazardKind = SquadBiomeHazardKind.AetherFissure;
            sim.ActiveHazardIntervalSeconds = 99f;
            sim.BiomeHazardTimer = 99f;
            sim.ActiveBiomeHazardTelegraphs.Add(new SquadBiomeHazardTelegraph
            {
                Kind = SquadBiomeHazardKind.AetherFissure,
                Pos = center,
                Radius = 10f,
                Damage = 100,
                Total = 0.2f,
                Remaining = 0.1f
            });

            RunSeconds(sim, 0.15f);

            Assert.Less(ground.Hp, 500f, "AetherFissure deve causar dano em terrestres.");
            Assert.Greater(ground.StunTimer, 0f, "AetherFissure deve atordoar terrestres.");
            Assert.AreEqual(500f, air.Hp, 0.01f, "AetherFissure deve ignorar aereas.");
            Assert.AreEqual(0f, air.StunTimer, 0.001f);
            Assert.AreEqual(500f, cosmic.Hp, 0.01f, "AetherFissure deve ignorar cosmicas.");
            Assert.AreEqual(0f, cosmic.StunTimer, 0.001f);
        }

        [Test]
        public void BiomeHazards_CryoStorm_HitsGroundAndAirWithSlows_IgnoresCosmic()
        {
            var sim = CreateOpenSim();
            var center = new Vec2(32f, 32f);
            var ground = SpawnTestUnitWithTag(sim, "cs_ground", SquadFaction.Void, center, maxHp: 500, layer: SquadAltitudeLayer.Ground);
            var air = SpawnTestUnitWithTag(sim, "cs_air", SquadFaction.Void, center, maxHp: 500, layer: SquadAltitudeLayer.Air);
            var cosmic = SpawnTestUnitWithTag(sim, "cs_cosmic", SquadFaction.Void, center, maxHp: 500, layer: SquadAltitudeLayer.Cosmic);

            sim.ActiveHazardKind = SquadBiomeHazardKind.CryoStorm;
            sim.ActiveHazardIntervalSeconds = 99f;
            sim.BiomeHazardTimer = 99f;
            sim.ActiveBiomeHazardTelegraphs.Add(new SquadBiomeHazardTelegraph
            {
                Kind = SquadBiomeHazardKind.CryoStorm,
                Pos = center,
                Radius = 10f,
                Damage = 100,
                Total = 0.2f,
                Remaining = 0.1f
            });

            RunSeconds(sim, 0.15f);

            Assert.Less(ground.Hp, 500f, "CryoStorm deve atingir terrestres.");
            Assert.Greater(ground.SlowTimer, 0f);
            Assert.Greater(ground.AttackSlowTimer, 0f);
            Assert.Less(air.Hp, 500f, "CryoStorm deve atingir aereas.");
            Assert.Greater(air.SlowTimer, 0f);
            Assert.Greater(air.AttackSlowTimer, 0f);
            Assert.AreEqual(500f, cosmic.Hp, 0.01f, "CryoStorm deve ignorar camada cosmica.");
            Assert.AreEqual(0f, cosmic.SlowTimer, 0.001f);
            Assert.AreEqual(0f, cosmic.AttackSlowTimer, 0.001f);
        }

        [Test]
        public void BiomeHazards_MultipleConcurrentTelegraphsAllResolve()
        {
            var sim = CreateOpenSim();
            sim.PlaceBuilding(SquadCatalog.ExpMain, SquadFaction.Expedition, new Vec2(16f, 16f), true);
            sim.PlaceBuilding(SquadCatalog.VoidMain, SquadFaction.Void, new Vec2(48f, 48f), true);

            var posA = new Vec2(28f, 32f);
            var posB = new Vec2(42f, 32f);
            var unitA = SpawnTestUnitWithTag(sim, "mh_a", SquadFaction.Void, posA, maxHp: 600);
            var unitB = SpawnTestUnitWithTag(sim, "mh_b", SquadFaction.Expedition, posB, maxHp: 600);

            sim.ActiveHazardKind = SquadBiomeHazardKind.CryoStorm;
            sim.ActiveHazardIntervalSeconds = 0.2f;
            sim.BiomeHazardTimer = 0.1f;
            sim.ActiveBiomeHazardTelegraphs.Add(new SquadBiomeHazardTelegraph
            {
                Kind = SquadBiomeHazardKind.MagmaPulse,
                Pos = posA,
                Radius = 7f,
                Damage = 80,
                Total = 1.0f,
                Remaining = 0.6f
            });
            sim.ActiveBiomeHazardTelegraphs.Add(new SquadBiomeHazardTelegraph
            {
                Kind = SquadBiomeHazardKind.CryoStorm,
                Pos = posB,
                Radius = 7f,
                Damage = 80,
                Total = 1.0f,
                Remaining = 0.8f
            });

            RunSeconds(sim, 0.25f);
            Assert.GreaterOrEqual(sim.ActiveBiomeHazardTelegraphs.Count, 3, "TickBiomeHazard deve acumular multiplos telegrafos concorrentes sem sobrescrever.");

            RunSeconds(sim, 1.0f);
            Assert.Less(unitA.Hp, 600f, "Primeiro telegrafo concorrente deve causar dano.");
            Assert.Less(unitB.Hp, 600f, "Segundo telegrafo concorrente deve causar dano.");
            int strikes = sim.TacticalEvents.Count(ev => ev.Type == SquadTacticalEventType.BiomeHazardStrike);
            Assert.GreaterOrEqual(strikes, 2, "Ambos os telegrafos concorrentes devem emitir BiomeHazardStrike.");
        }

        // =====================================================================
        // 3. Orbital Strike (telegraph, dmg, cooldown, fog, MagicImmune, relays)
        // =====================================================================

        [Test]
        public void OrbitalStrike_TelegraphDamageCooldownAndMagicImmunity()
        {
            var sim = CreateOpenSim(fog: false);
            sim.PlaceBuilding(SquadCatalog.ExpMain, SquadFaction.Expedition, new Vec2(16f, 16f), true);
            sim.PlaceBuilding(SquadCatalog.VoidMain, SquadFaction.Void, new Vec2(50f, 50f), true);
            sim.ConfigureConquestOrbitalRules(initialCooldown: 0f, costMinerals: 150, costMetals: 75, requireVisible: false);

            var targetPos = new Vec2(32f, 32f);
            var normal = SpawnTestUnitWithTag(sim, "orb_norm", SquadFaction.Void, targetPos, maxHp: 800);
            var immune = SpawnTestUnitWithTag(sim, "orb_imm", SquadFaction.Void, targetPos, maxHp: 800, tags: SquadUnitTags.MagicImmune);

            int minBefore = sim.Player(SquadFaction.Expedition).Minerals;
            int metBefore = sim.Player(SquadFaction.Expedition).Metals;
            Assert.IsTrue(sim.CanCallOrbitalStrike(SquadFaction.Expedition));
            Assert.IsTrue(sim.TryCallOrbitalStrike(SquadFaction.Expedition, targetPos, out string okMsg), okMsg);

            Assert.AreEqual(minBefore - 150, sim.Player(SquadFaction.Expedition).Minerals);
            Assert.AreEqual(metBefore - 75, sim.Player(SquadFaction.Expedition).Metals);
            Assert.AreEqual(SquadBattleSim.OrbitalStrikeBaseCooldownSeconds, sim.GetOrbitalStrikeCooldownRemaining(SquadFaction.Expedition), 0.05f);
            Assert.AreEqual(1, sim.PendingOrbitalStrikes.Count);
            Assert.IsTrue(sim.TacticalEvents.Any(ev => ev.Type == SquadTacticalEventType.OrbitalStrikeTelegraph));

            // Cooldown bloqueia segundo disparo imediato
            Assert.IsFalse(sim.CanCallOrbitalStrike(SquadFaction.Expedition));
            Assert.IsFalse(sim.TryCallOrbitalStrike(SquadFaction.Expedition, targetPos, out _));

            // Apos o telegrafo (1.8s), causa dano no alvo normal e 0 no imune a magia
            RunSeconds(sim, SquadBattleSim.OrbitalStrikeTelegraphSeconds + 0.15f);
            Assert.AreEqual(0, sim.PendingOrbitalStrikes.Count);
            Assert.IsTrue(sim.TacticalEvents.Any(ev => ev.Type == SquadTacticalEventType.OrbitalStrikeImpact));
            Assert.Less(normal.Hp, 800f, "Alvo vulneravel deve sofrer dano orbital.");
            Assert.AreEqual(800f, immune.Hp, 0.01f, "Alvo MagicImmune deve ignorar dano orbital de feitico.");
        }

        [Test]
        public void OrbitalStrike_FogGating_ExploredVsVisible()
        {
            var sim = CreateOpenSim(size: 64, fog: true);
            sim.PlaceBuilding(SquadCatalog.ExpMain, SquadFaction.Expedition, new Vec2(12f, 12f), true);
            sim.PlaceBuilding(SquadCatalog.VoidMain, SquadFaction.Void, new Vec2(56f, 56f), true);
            sim.ConfigureConquestOrbitalRules(initialCooldown: 0f, costMinerals: 100, costMetals: 50, requireVisible: false);
            RunSteps(sim, 2);

            int tx = 40, tz = 40;
            var targetPos = new Vec2(tx * SquadGrid.TileSize, tz * SquadGrid.TileSize);
            Assert.IsFalse(sim.Fog.IsExplored(SquadFaction.Expedition, tx, tz));
            Assert.IsFalse(sim.TryCallOrbitalStrike(SquadFaction.Expedition, targetPos, out _), "Area inexplorada deve ser bloqueada sob nevoa.");

            // Marca como explorado (nao visivel)
            var fogRaw = sim.Fog.Raw(SquadFaction.Expedition);
            fogRaw[tz * sim.Fog.Width + tx] = SquadFog.Explored;
            Assert.IsTrue(sim.Fog.IsExplored(SquadFaction.Expedition, tx, tz));
            Assert.IsFalse(sim.Fog.IsVisible(SquadFaction.Expedition, tx, tz));

            // Com requireVisible=true, area apenas explorada deve ser bloqueada
            sim.ConfigureConquestOrbitalRules(initialCooldown: 0f, costMinerals: 100, costMetals: 50, requireVisible: true);
            Assert.IsFalse(sim.TryCallOrbitalStrike(SquadFaction.Expedition, targetPos, out _), "requireVisible=true deve bloquear tile apenas explorado.");

            // Com requireVisible=false, area explorada deve ser aceita
            sim.ConfigureConquestOrbitalRules(initialCooldown: 0f, costMinerals: 100, costMetals: 50, requireVisible: false);
            Assert.IsTrue(sim.TryCallOrbitalStrike(SquadFaction.Expedition, targetPos, out string okExp), okExp);

            // Com requireVisible=true e tile visivel, deve aceitar
            sim.ConfigureConquestOrbitalRules(initialCooldown: 0f, costMinerals: 100, costMetals: 50, requireVisible: true);
            fogRaw[tz * sim.Fog.Width + tx] = SquadFog.Visible;
            Assert.IsTrue(sim.TryCallOrbitalStrike(SquadFaction.Expedition, targetPos, out string okVis), okVis);
        }

        [Test]
        public void OrbitalStrike_DualRelayCaptureResyncsCooldown()
        {
            var sim = CreateOpenSim(fog: false);
            sim.PlaceBuilding(SquadCatalog.ExpMain, SquadFaction.Expedition, new Vec2(12f, 12f), true);
            sim.PlaceBuilding(SquadCatalog.VoidMain, SquadFaction.Void, new Vec2(56f, 56f), true);
            var r1 = sim.AddControlRelay("Rele Alfa", new Vec2(24f, 24f), captureRadius: 8f);
            var r2 = sim.AddControlRelay("Rele Beta", new Vec2(40f, 24f), captureRadius: 8f);
            sim.ConfigureConquestOrbitalRules(initialCooldown: 0f, costMinerals: 100, costMetals: 50, requireVisible: false);

            Assert.IsTrue(sim.TryCallOrbitalStrike(SquadFaction.Expedition, new Vec2(40f, 40f), out _));
            Assert.AreEqual(60f, sim.GetOrbitalStrikeCooldownForFaction(SquadFaction.Expedition), 0.05f);

            // Posiciona unidades para capturar ambos os reles via simulacao real
            SpawnTestUnitWithTag(sim, "cap_1", SquadFaction.Expedition, r1.Pos, maxHp: 400);
            SpawnTestUnitWithTag(sim, "cap_2", SquadFaction.Expedition, r2.Pos, maxHp: 400);

            RunSeconds(sim, 5.2f);
            Assert.AreEqual(SquadFaction.Expedition, r1.Owner);
            Assert.AreEqual(SquadFaction.Expedition, r2.Owner);

            float expectedCap = SquadBattleSim.OrbitalStrikeBaseCooldownSeconds * SquadBattleSim.RelayDualOrbitalCooldownFactor;
            Assert.AreEqual(expectedCap, sim.GetOrbitalStrikeCooldownForFaction(SquadFaction.Expedition), 0.05f);
            Assert.LessOrEqual(sim.GetOrbitalStrikeCooldownRemaining(SquadFaction.Expedition), expectedCap + 0.01f,
                "Ao capturar o 2o rele, o cooldown orbital em andamento deve ser resincronizado para o teto reduzido.");
        }

        // =====================================================================
        // 4. SquadAiDirector on Conquest maps (Easy, Normal, Hard)
        // =====================================================================

        [Test]
        public void AiDirector_ConquestEasyNormalHard_ZeroExceptionsNoNaNAndExercisesSystems()
        {
            var theater = SquadPlanetTheaterCatalog.GetForPlanetId("cosmos_planet_18", PlanetBiome.Glacial, 3, PlanetRarity.Rare, "Talassa Gelada");
            var difficulties = new[] { SquadAiDifficulty.Easy, SquadAiDifficulty.Normal, SquadAiDifficulty.Hard };

            foreach (var diff in difficulties)
            {
                var session = SquadBattleSession.CreatePlanetaryConquest(
                    theater,
                    new[] { "hero_anu", "kael" },
                    protagonistName: "Valerius",
                    difficulty: diff,
                    seed: 700 + (int)diff);

                var sim = session.Sim;
                var ai = session.Ai;
                var voidPlayer = sim.Player(SquadFaction.Void);
                voidPlayer.Minerals = 6000;
                voidPlayer.Metals = 4000;
                voidPlayer.Organic = 3000;

                // Permite exercitar ondas e ataque orbital sem esperar 7 minutos reais
                ai.FirstWaveSeconds = 1.0f;
                sim.ConfigureConquestOrbitalRules(initialCooldown: 0f, costMinerals: 100, costMetals: 50, requireVisible: false);

                Assert.DoesNotThrow(() =>
                {
                    for (int i = 0; i < 400 && !sim.IsOver; i++)
                        session.Advance(SquadBattleSim.FixedStep);
                }, $"SquadAiDirector lancou excecao em {diff}.");

                for (int i = 0; i < sim.Entities.Count; i++)
                {
                    var e = sim.Entities[i];
                    Assert.IsTrue(IsFinite(e.Pos.X) && IsFinite(e.Pos.Z), $"Posicao NaN/Inf em {diff} entidade {e.DefId}");
                    Assert.IsTrue(IsFinite(e.Hp) && IsFinite(e.Mana), $"Vitals NaN/Inf em {diff} entidade {e.DefId}");
                    Assert.IsTrue(IsFinite(e.FacingDeg), $"FacingDeg NaN/Inf em {diff} entidade {e.DefId}");
                }

                var aiState = ai.ExportAiState();
                Assert.IsTrue(IsFinite(aiState.Timer) && IsFinite(aiState.NextOrbitalAllowedTime));
                Assert.Greater(ai.DecisionLog.Count, 0, $"IA ({diff}) deve registrar decisoes reais de macro/micro.");
            }
        }

        // =====================================================================
        // 5. Draw (deferred simultaneous kills), Surrender & unique GeneralsDefeated
        // =====================================================================

        [Test]
        public void MatchOutcome_DeferredSameTickSimultaneousOrbitalKillsProduceDrawWithZeroReward()
        {
            var sim = CreateOpenSim(fog: false);
            sim.IsPlanetaryConquestMode = true;
            var expMain = sim.PlaceBuilding(SquadCatalog.ExpMain, SquadFaction.Expedition, new Vec2(16f, 32f), true);
            var voidMain = sim.PlaceBuilding(SquadCatalog.VoidMain, SquadFaction.Void, new Vec2(48f, 32f), true);
            expMain.Hp = 50f;
            voidMain.Hp = 50f;

            sim.PendingOrbitalStrikes.Add(new SquadPendingOrbitalStrike
            {
                Faction = SquadFaction.Expedition,
                TargetPos = voidMain.Pos,
                Radius = 10f,
                Damage = 600,
                TimeRemaining = SquadBattleSim.FixedStep * 0.5f,
                TotalTelegraph = 1.8f
            });
            sim.PendingOrbitalStrikes.Add(new SquadPendingOrbitalStrike
            {
                Faction = SquadFaction.Void,
                TargetPos = expMain.Pos,
                Radius = 10f,
                Damage = 600,
                TimeRemaining = SquadBattleSim.FixedStep * 0.5f,
                TotalTelegraph = 1.8f
            });

            RunSteps(sim, 3);

            Assert.IsTrue(sim.IsOver, "Ambas as cidadelas destruidas no mesmo tick devem encerrar a partida.");
            Assert.IsTrue(sim.IsDraw, "Mortes simultaneas no mesmo tick devem gerar empate diferido.");
            Assert.AreEqual(SquadFaction.Neutral, sim.Winner);

            var report = sim.BuildMatchReport(SquadFaction.Expedition);
            Assert.IsTrue(report.IsDraw);
            Assert.AreEqual(0, report.RewardSovereigns);
            Assert.AreEqual(0, report.RewardMetals);
            Assert.AreEqual(0, report.RewardMinerals);
            Assert.AreEqual(0, report.RewardOrganic);
            Assert.AreEqual(0, report.RewardCrystalDust);
        }

        [Test]
        public void MatchOutcome_DeferredSameTickSimultaneousAttackKillsProduceDraw()
        {
            var sim = CreateOpenSim(fog: false);
            sim.IsPlanetaryConquestMode = true;
            var expMain = sim.PlaceBuilding(SquadCatalog.ExpMain, SquadFaction.Expedition, new Vec2(16f, 32f), true);
            var voidMain = sim.PlaceBuilding(SquadCatalog.VoidMain, SquadFaction.Void, new Vec2(48f, 32f), true);
            expMain.Hp = 10f;
            voidMain.Hp = 10f;

            var expAttacker = SpawnTestUnitWithTag(sim, "atk_exp", SquadFaction.Expedition, new Vec2(voidMain.Pos.X - 3f, voidMain.Pos.Z), maxHp: 300);
            var voidAttacker = SpawnTestUnitWithTag(sim, "atk_void", SquadFaction.Void, new Vec2(expMain.Pos.X + 3f, expMain.Pos.Z), maxHp: 300);
            expAttacker.Unit.Damage = 120;
            voidAttacker.Unit.Damage = 120;
            expAttacker.Order = SquadOrder.Attack(voidMain.Id);
            voidAttacker.Order = SquadOrder.Attack(expMain.Id);

            RunSteps(sim, 3);

            Assert.IsTrue(sim.IsOver);
            Assert.IsTrue(sim.IsDraw, "Ataques simultaneos destruindo cidadelas no mesmo tick devem resultar em Draw.");
            Assert.AreEqual(SquadFaction.Neutral, sim.Winner);
        }

        [Test]
        public void MatchOutcome_SurrenderGivesZeroRewardAndClearsPendingStrikesAndHazards()
        {
            var sim = CreateOpenSim(fog: false);
            sim.PlaceBuilding(SquadCatalog.ExpMain, SquadFaction.Expedition, new Vec2(16f, 16f), true);
            sim.PlaceBuilding(SquadCatalog.VoidMain, SquadFaction.Void, new Vec2(48f, 48f), true);
            sim.ConfigureConquestOrbitalRules(initialCooldown: 0f, costMinerals: 100, costMetals: 50, requireVisible: false);

            Assert.IsTrue(sim.TryCallOrbitalStrike(SquadFaction.Expedition, new Vec2(40f, 40f), out _));
            sim.ActiveHazardKind = SquadBiomeHazardKind.CryoStorm;
            sim.ActiveBiomeHazardTelegraphs.Add(new SquadBiomeHazardTelegraph
            {
                Kind = SquadBiomeHazardKind.CryoStorm,
                Pos = new Vec2(24f, 24f),
                Radius = 8f,
                Damage = 90,
                Total = 2f,
                Remaining = 1.5f
            });
            sim.BiomeHazardTelegraphActive = true;

            Assert.IsTrue(sim.Surrender(SquadFaction.Expedition));
            Assert.IsFalse(sim.Surrender(SquadFaction.Expedition), "Segunda rendicao deve retornar false.");
            Assert.IsTrue(sim.IsOver);
            Assert.IsTrue(sim.IsSurrender);
            Assert.IsFalse(sim.IsDraw);
            Assert.AreEqual(SquadFaction.Void, sim.Winner);
            Assert.AreEqual(0, sim.PendingOrbitalStrikes.Count, "Surrender deve limpar ataques orbitais pendentes.");
            Assert.AreEqual(0, sim.ActiveBiomeHazardTelegraphs.Count, "Surrender deve limpar telegrafos de perigo ambiental.");
            Assert.IsFalse(sim.BiomeHazardTelegraphActive);

            var report = sim.BuildMatchReport(SquadFaction.Expedition);
            Assert.IsTrue(report.IsSurrender);
            Assert.IsFalse(report.Victory);
            Assert.AreEqual(0, report.RewardSovereigns);
            Assert.AreEqual(0, report.RewardMetals);
            Assert.AreEqual(0, report.RewardMinerals);
            Assert.AreEqual(0, report.RewardOrganic);
            Assert.AreEqual(0, report.RewardCrystalDust);
        }

        [Test]
        public void MatchOutcome_GeneralsDefeatedDeduplicatesRepeatedKills()
        {
            var sim = CreateOpenSim(fog: false);
            sim.PlaceBuilding(SquadCatalog.ExpMain, SquadFaction.Expedition, new Vec2(16f, 16f), true);
            sim.PlaceBuilding(SquadCatalog.VoidMain, SquadFaction.Void, new Vec2(56f, 56f), true);

            var zone = new Vec2(32f, 32f);
            sim.SpawnHero(CreateHeroDef("gen_archon_vorath", SquadFaction.Void, maxHp: 120), zone);
            sim.SpawnHero(CreateHeroDef("gen_archon_vorath", SquadFaction.Void, maxHp: 120), new Vec2(33f, 32f));
            sim.SpawnHero(CreateHeroDef("gen_archon_nyxara", SquadFaction.Void, maxHp: 120), new Vec2(31f, 33f));

            sim.PendingOrbitalStrikes.Add(new SquadPendingOrbitalStrike
            {
                Faction = SquadFaction.Expedition,
                TargetPos = zone,
                Radius = 10f,
                Damage = 1200,
                TimeRemaining = SquadBattleSim.FixedStep * 0.5f,
                TotalTelegraph = 1.8f
            });

            RunSteps(sim, 4);

            Assert.AreEqual(2, sim.GeneralsDefeated[(int)SquadFaction.Expedition],
                "Abates repetidos do mesmo general devem ser deduplicados.");
            Assert.AreEqual(2, sim.BuildMatchReport(SquadFaction.Expedition).GeneralsDefeated);
        }

        // =====================================================================
        // 6. SquadBattleSnapshot round-trip + 4 runtime dicts + 60-tick determinism
        // =====================================================================

        [Test]
        public void Snapshot_CaptureRestore_PreservesFourRuntimeDictsActiveTheaterAnd60TickDeterminism()
        {
            var theater = SquadPlanetTheaterCatalog.GetForPlanetId("cosmos_planet_18", PlanetBiome.Glacial, 3, PlanetRarity.Rare, "Talassa Gelada");
            var original = SquadBattleSession.CreatePlanetaryConquest(
                theater,
                new[] { "hero_anu", "kael" },
                protagonistName: "Valerius",
                difficulty: SquadAiDifficulty.Normal,
                seed: 9091);

            for (int i = 0; i < 10; i++)
                original.Advance(SquadBattleSim.FixedStep);

            var sim = original.Sim;
            var mover = sim.Entities.First(e => e.Alive && e.Faction == SquadFaction.Expedition && e.IsUnitLike);
            var victim = sim.Entities.First(e => e.Alive && e.Faction == SquadFaction.Void && e.IsUnitLike);
            var building = sim.Entities.First(e => e.Alive && e.Faction == SquadFaction.Expedition && e.IsBuilding);
            var relay = sim.Relays.FirstOrDefault() ?? sim.AddControlRelay("Rele Snap", new Vec2(48f, 48f));

            const BindingFlags PrivInst = BindingFlags.Instance | BindingFlags.NonPublic;
            var fMoveStuck = typeof(SquadBattleSim).GetField("_moveStuckState", PrivInst);
            var fPoisonSrc = typeof(SquadBattleSim).GetField("_poisonSourceFaction", PrivInst);
            var fRepairAlert = typeof(SquadBattleSim).GetField("_lastRepairNoResAlertTime", PrivInst);
            var fRelayEmit = typeof(SquadBattleSim).GetField("_lastRelayProgressEmitTime", PrivInst);
            Assert.IsNotNull(fMoveStuck);
            Assert.IsNotNull(fPoisonSrc);
            Assert.IsNotNull(fRepairAlert);
            Assert.IsNotNull(fRelayEmit);

            var stuckOrig = (Dictionary<int, (Vec2 Anchor, Vec2 Goal)>)fMoveStuck.GetValue(sim);
            var poisonOrig = (Dictionary<int, SquadFaction>)fPoisonSrc.GetValue(sim);
            var repairOrig = (Dictionary<int, float>)fRepairAlert.GetValue(sim);
            var relayOrig = (Dictionary<int, float>)fRelayEmit.GetValue(sim);

            stuckOrig[mover.Id] = (new Vec2(10.5f, 11.25f), new Vec2(28f, 29f));
            poisonOrig[victim.Id] = SquadFaction.Expedition;
            repairOrig[building.Id] = 12.75f;
            relayOrig[relay.Id] = 15.5f;

            var snap = SquadBattleSnapshot.Capture(original);
            Assert.IsNotNull(snap);
            Assert.IsTrue(snap.HasActiveTheater);
            Assert.AreEqual("cosmos_planet_18", snap.ActiveTheaterId);

            var restored = SquadBattleSession.CreatePlanetaryConquest(
                theater,
                new[] { "hero_anu", "kael" },
                protagonistName: "Valerius",
                difficulty: SquadAiDifficulty.Normal,
                seed: 1111);
            Assert.IsTrue(SquadBattleSnapshot.Restore(restored, snap));

            // ActiveTheater preservado
            Assert.IsNotNull(restored.Sim.ActiveTheater);
            Assert.AreEqual("cosmos_planet_18", restored.Sim.ActiveTheater.PlanetId);
            Assert.AreEqual(PlanetBiome.Glacial, restored.Sim.ActiveTheater.Biome);
            Assert.AreEqual(SquadBiomeHazardKind.CryoStorm, restored.Sim.ActiveTheater.HazardKind);
            Assert.AreEqual(3, restored.Sim.ActiveTheater.DangerLevel);
            Assert.AreEqual(PlanetRarity.Rare, restored.Sim.ActiveTheater.Rarity);

            // 4 dicionarios internos preservados fielmente
            var stuckRest = (Dictionary<int, (Vec2 Anchor, Vec2 Goal)>)fMoveStuck.GetValue(restored.Sim);
            var poisonRest = (Dictionary<int, SquadFaction>)fPoisonSrc.GetValue(restored.Sim);
            var repairRest = (Dictionary<int, float>)fRepairAlert.GetValue(restored.Sim);
            var relayRest = (Dictionary<int, float>)fRelayEmit.GetValue(restored.Sim);

            Assert.IsTrue(stuckRest.ContainsKey(mover.Id));
            Assert.AreEqual(10.5f, stuckRest[mover.Id].Anchor.X, 0.001f);
            Assert.AreEqual(28f, stuckRest[mover.Id].Goal.X, 0.001f);
            Assert.IsTrue(poisonRest.ContainsKey(victim.Id));
            Assert.AreEqual(SquadFaction.Expedition, poisonRest[victim.Id]);
            Assert.IsTrue(repairRest.ContainsKey(building.Id));
            Assert.AreEqual(12.75f, repairRest[building.Id], 0.001f);
            Assert.IsTrue(relayRest.ContainsKey(relay.Id));
            Assert.AreEqual(15.5f, relayRest[relay.Id], 0.001f);

            // SupplyUsed/SupplyCap preservados imediatamente apos Restore (regressao SquadHeroDefSnapshot.Supply)
            Assert.AreEqual(original.Sim.Player(SquadFaction.Expedition).SupplyUsed, restored.Sim.Player(SquadFaction.Expedition).SupplyUsed);
            Assert.AreEqual(original.Sim.Player(SquadFaction.Expedition).SupplyCap, restored.Sim.Player(SquadFaction.Expedition).SupplyCap);
            Assert.AreEqual(original.Sim.Player(SquadFaction.Void).SupplyUsed, restored.Sim.Player(SquadFaction.Void).SupplyUsed);
            Assert.AreEqual(original.Sim.Player(SquadFaction.Void).SupplyCap, restored.Sim.Player(SquadFaction.Void).SupplyCap);

            // Execucao identica por 60 ticks (3.0s)
            for (int t = 0; t < 60; t++)
            {
                original.Advance(SquadBattleSim.FixedStep);
                restored.Advance(SquadBattleSim.FixedStep);
            }

            Assert.AreEqual(original.Sim.Time, restored.Sim.Time, 0.0001f);
            Assert.AreEqual(original.Sim.Entities.Count, restored.Sim.Entities.Count);
            Assert.AreEqual(original.Sim.Player(SquadFaction.Expedition).Minerals, restored.Sim.Player(SquadFaction.Expedition).Minerals);
            Assert.AreEqual(original.Sim.Player(SquadFaction.Void).Minerals, restored.Sim.Player(SquadFaction.Void).Minerals);
            Assert.AreEqual(original.Sim.Player(SquadFaction.Expedition).SupplyUsed, restored.Sim.Player(SquadFaction.Expedition).SupplyUsed);
            Assert.AreEqual(original.Sim.Player(SquadFaction.Void).SupplyUsed, restored.Sim.Player(SquadFaction.Void).SupplyUsed);

            var origMap = original.Sim.Entities.ToDictionary(e => e.Id);
            foreach (var re in restored.Sim.Entities)
            {
                Assert.IsTrue(origMap.TryGetValue(re.Id, out var oe), $"Entidade divergente id={re.Id}");
                Assert.AreEqual(oe.Alive, re.Alive);
                Assert.AreEqual(oe.Pos.X, re.Pos.X, 0.001f);
                Assert.AreEqual(oe.Pos.Z, re.Pos.Z, 0.001f);
                Assert.AreEqual(oe.Hp, re.Hp, 0.001f);
                Assert.AreEqual(oe.Mana, re.Mana, 0.001f);
            }

            // Verifica limpeza dos dicionarios no RemoveNonHeroEntity (w5-core-minor / #1735)
            var cleanupSim = CreateOpenSim();
            var doomed = SpawnTestUnitWithTag(cleanupSim, "rm_chk", SquadFaction.Void, new Vec2(32f, 32f), maxHp: 50);
            ((Dictionary<int, (Vec2 Anchor, Vec2 Goal)>)fMoveStuck.GetValue(cleanupSim))[doomed.Id] = (new Vec2(1f, 1f), new Vec2(2f, 2f));
            ((Dictionary<int, SquadFaction>)fPoisonSrc.GetValue(cleanupSim))[doomed.Id] = SquadFaction.Expedition;
            var rmMethod = typeof(SquadBattleSim).GetMethod("RemoveNonHeroEntity", PrivInst);
            Assert.IsNotNull(rmMethod);
            rmMethod.Invoke(cleanupSim, new object[] { doomed, null });
            Assert.IsFalse(((Dictionary<int, (Vec2 Anchor, Vec2 Goal)>)fMoveStuck.GetValue(cleanupSim)).ContainsKey(doomed.Id));
            Assert.IsFalse(((Dictionary<int, SquadFaction>)fPoisonSrc.GetValue(cleanupSim)).ContainsKey(doomed.Id));
        }

        // =====================================================================
        // 7. anu_bridge water-only placement/move/rotate + Colony progress/bonus + zero PlanetaryShield
        // =====================================================================

        [Test]
        public void BaseBuilding_AnuBridgeWaterPlacementMoveRotate_AndNonBridgesRejectedOnWater()
        {
            Assert.IsTrue(BaseBuildingCatalog.TryGet("anu_bridge", out var bridgeDef));
            Assert.IsTrue(bridgeDef.CanPlaceOnWater);
            Assert.IsTrue(BaseBuildingCatalog.TryGet("base_hub", out var hqDef));

            var grid = new BaseFootprintGrid(new BaseBuildZone(0, 29, 0, 29));
            // Agua costeira em X=10..15, Z=0..29 (X=0..9 eh terra firme); agua profunda sem ancora em X=14..16
            for (int z = 0; z <= 29; z++)
                for (int x = 10; x <= 20; x++)
                    grid.MarkWaterGround(x, z);

            grid.AddBuilding(new PlacedBaseBuilding
            {
                BuildingId = hqDef.Id,
                OriginX = 5,
                OriginZ = 10,
                Width = hqDef.Width,
                Depth = hqDef.Depth,
                RotationQuarterTurns = 0
            });

            // Ponte ancorada em X=10 (adjacente a terra firme X=9) -> valida em todas as 4 rotacoes
            for (int rot = 0; rot < 4; rot++)
            {
                var ev = BasePlacementRules.Evaluate(bridgeDef, 10, 10, rot, grid, colonyFounded: true, canAfford: true);
                Assert.IsTrue(ev.IsValid, $"anu_bridge ancorada deve ser valida na rotacao {rot}: {ev.Message}");
            }

            // Agua profunda sem ancora em X=15 -> BlockedGround
            var deepEv = BasePlacementRules.Evaluate(bridgeDef, 15, 10, 0, grid, colonyFounded: true, canAfford: true);
            Assert.IsFalse(deepEv.IsValid);
            Assert.AreEqual(BasePlacementFailure.BlockedGround, deepEv.Failure);

            // Adiciona ponte ancorada e testa mover/rotacionar
            grid.AddBuilding(new PlacedBaseBuilding
            {
                BuildingId = bridgeDef.Id,
                OriginX = 10,
                OriginZ = 10,
                Width = 3,
                Depth = 1,
                RotationQuarterTurns = 0
            });

            var moveOk = BasePlacementRules.EvaluateMove(bridgeDef, 10, 12, 1, grid, colonyFounded: true, sourceOriginX: 10, sourceOriginZ: 10);
            Assert.IsTrue(moveOk.IsValid, moveOk.Message);

            var moveDeepFail = BasePlacementRules.EvaluateMove(bridgeDef, 15, 12, 0, grid, colonyFounded: true, sourceOriginX: 10, sourceOriginZ: 10);
            Assert.IsFalse(moveDeepFail.IsValid);
            Assert.AreEqual(BasePlacementFailure.BlockedGround, moveDeepFail.Failure);

            // Todos os outros 13 predios sao rejeitados sobre agua (base_hub em grade sem QG para testar BlockedGround em vez de LimitReached)
            var hqWaterGrid = BasePlacementRules.CloneWithoutBuilding(grid, hqDef.Id);
            foreach (var def in BaseBuildingCatalog.AllIncludingDefenses())
            {
                if (def.Id == "anu_bridge") continue;
                Assert.IsFalse(def.CanPlaceOnWater, $"{def.Id} nao deveria permitir agua.");
                var targetGrid = def.IsHeadquarters ? hqWaterGrid : grid;
                var ev = BasePlacementRules.Evaluate(def, 10, 11, 0, targetGrid, colonyFounded: true, canAfford: true);
                Assert.IsFalse(ev.IsValid, $"{def.Id} deve ser rejeitado na agua.");
                Assert.AreEqual(BasePlacementFailure.BlockedGround, ev.Failure, $"{def.Id} deveria falhar com BlockedGround na agua.");
            }
        }

        [Test]
        public void BaseBuilding_ColonyProgressBonuses_AndZeroPlanetaryShieldLink()
        {
            var emptyProg = BaseBuildingCatalog.ComputeColonyBuildProgress(null);
            Assert.AreEqual(0, emptyProg.TotalBuilt);
            Assert.AreEqual(13, emptyProg.UniqueMax);
            Assert.AreEqual(7, emptyProg.UniqueDefensesMax);

            var allDefs = BaseBuildingCatalog.AllIncludingDefenses();
            Assert.AreEqual(14, allDefs.Count);
            Assert.IsTrue(BaseBuildingCatalog.IsMothershipOnlyModule(BaseModuleType.PlanetaryShield));
            Assert.AreEqual(string.Empty, BaseBuildingCatalog.GetPrimaryBuildingIdForModule(BaseModuleType.PlanetaryShield));

            foreach (var def in allDefs)
            {
                var mod = BaseBuildingCatalog.GetUpgradeModuleForBuilding(def.Id);
                Assert.AreNotEqual(BaseModuleType.PlanetaryShield, mod, $"Predio {def.Id} nao pode vincular PlanetaryShield exclusivo da Nave-Mae.");
                Assert.IsFalse(BaseBuildingCatalog.TryGetUpgradeModuleForBuilding(def.Id, out var outMod) && outMod == BaseModuleType.PlanetaryShield);
            }

            var grid = new BaseFootprintGrid(new BaseBuildZone(0, 39, 0, 39));
            grid.AddBuilding(new PlacedBaseBuilding { BuildingId = "base_hub", OriginX = 2, OriginZ = 2, Width = 3, Depth = 3 });
            grid.AddBuilding(new PlacedBaseBuilding { BuildingId = "anu_relay_beacon", OriginX = 8, OriginZ = 2, Width = 1, Depth = 1 });
            grid.AddBuilding(new PlacedBaseBuilding { BuildingId = "anu_astral_shrine", OriginX = 10, OriginZ = 2, Width = 2, Depth = 2 });
            // Testa limite MaxCount em anu_astral_shrine (MaxCount = 2) adicionando 3 instancias
            grid.AddBuilding(new PlacedBaseBuilding { BuildingId = "anu_astral_shrine", OriginX = 13, OriginZ = 2, Width = 2, Depth = 2 });
            grid.AddBuilding(new PlacedBaseBuilding { BuildingId = "anu_astral_shrine", OriginX = 16, OriginZ = 2, Width = 2, Depth = 2 });
            grid.AddBuilding(new PlacedBaseBuilding { BuildingId = "anu_bridge", OriginX = 19, OriginZ = 2, Width = 3, Depth = 1 });

            var unfounded = BaseBuildingCatalog.ComputeColonyBuildProgress(grid, colonyFounded: false);
            Assert.AreEqual(0, unfounded.TotalBuilt);

            var founded = BaseBuildingCatalog.ComputeColonyBuildProgress(grid, colonyFounded: true);
            Assert.AreEqual(0, founded.CoreBuilt, "HQ nao entra na contagem CoreBuilt.");
            Assert.AreEqual(4, founded.DefensesBuilt, "Shrine deve ser limitado a MaxCount=2 + 1 relay + 1 bridge = 4.");
            Assert.AreEqual(3, founded.UniqueDefensesBuilt);

            var bonus = BaseBuildingCatalog.ComputeColonyBonuses(grid);
            Assert.AreEqual(22, bonus.DefenseRating, "base_hub (+20) + anu_bridge (+2) = 22 defenseRating.");
            Assert.AreEqual(7.5f, bonus.LogisticsBonusPct, 0.001f, "relay (5%) + bridge (2.5%) = 7.5%.");
            Assert.AreEqual(16f, bonus.LivingTroopVitalityPct, 0.001f, "2x shrine (8% cada, clamp MaxCount=2) = 16%.");
            Assert.AreEqual(2, bonus.SightRadiusBonusTiles, "relay concede +2 sightRadiusBonusTiles.");
        }

        // =====================================================================
        // 8. OrbitalFleetCombatSystem (SafePocketRing/ClockRay360, Mothership, Boss CD)
        // =====================================================================

        [Test]
        public void OrbitalFleetCombat_SafePocketRingAndClockRay360_AndBossCooldownRespect()
        {
            var galaxy = new StarGalaxySystem(77);
            var planet = galaxy.GetPlanet("planet_vulcan");
            planet.DangerLevel = 3;
            var sys = new OrbitalBattleSimulation(new Random(101));
            sys.PrepareBriefing(planet, CreateMarshalShips(2), fuelSpent: 2, valeriusCommanderRank: 1);
            Assert.IsTrue(sys.StartSimulation());

            var boss = sys.EnemyBoss;
            Assert.IsNotNull(boss, "Planeta danger 3 deve gerar Boss Orbital.");
            var players = sys.Actors.FindAll(a => a.IsPlayerFleet && !a.IsFlagship && a.IsAlive);
            Assert.AreEqual(2, players.Count);

            // Desabilita ataque normal durante o teste geometrico
            foreach (var a in sys.Actors) a.AttackCooldown = 999f;
            boss.PosX = 12f;
            boss.PosZ = 0f;

            // --- SafePocketRing (edn_safe_pocket_nova, radiusMeters=190 -> outer=20.9, inner=4.6) ---
            players[0].Role = CombatShipRole.InfantryFighter;
            players[1].Role = CombatShipRole.InfantryFighter;
            players[0].PosX = 2f;
            players[0].PosZ = 0f; // mais perto do boss -> ancora do bolso seguro (dist = 0 <= inner)
            players[1].PosX = -8f;
            players[1].PosZ = 0f; // dist = 10 -> dentro do anel explosivo (4.6 < 10 <= 20.9)
            sys.PlayerFlagship.PosX = -50f;
            sys.PlayerFlagship.PosZ = 0f; // fora do raio externo

            boss.ActiveSpecialSkillId = "edn_safe_pocket_nova";
            boss.SpecialChargeProgress = 0.9999f;
            boss.SpecialSkillCycleIndex = 0;
            sys.Tick(0.1f);

            var sp0 = sys.RecentShotEvents.Find(ev => ev.SkillId == "edn_safe_pocket_nova" && ev.TargetActorId == players[0].ActorId);
            var sp1 = sys.RecentShotEvents.Find(ev => ev.SkillId == "edn_safe_pocket_nova" && ev.TargetActorId == players[1].ActorId);
            Assert.IsNotNull(sp0);
            Assert.IsNotNull(sp1);
            Assert.IsFalse(sp0.Hit, "Nave no bolso seguro central de SafePocketRing deve esquivar.");
            Assert.IsTrue(sp1.Hit, "Nave no anel externo de SafePocketRing deve ser atingida.");

            // --- ClockRay360 (edn_clockwork_annihilation, cooldown=18.0s, radiusMeters=260 -> maxRange=31.2) ---
            double baseAngle = boss.SpecialSkillCycleIndex * 0.7853981633974483 + (sys.ElapsedSeconds + 0.1f) * 0.65;
            double offAngle = baseAngle + (Math.PI / 6.0); // meio entre 2 dos 6 raios do boss
            players[0].PosX = boss.PosX + (float)(Math.Sin(baseAngle) * 10.0);
            players[0].PosZ = boss.PosZ + (float)(Math.Cos(baseAngle) * 10.0);
            players[1].PosX = boss.PosX + (float)(Math.Sin(offAngle) * 10.0);
            players[1].PosZ = boss.PosZ + (float)(Math.Cos(offAngle) * 10.0);

            int castsBefore = boss.SpecialSkillsCastCount;
            boss.ActiveSpecialSkillId = "edn_clockwork_annihilation";
            boss.SpecialChargeProgress = 0.9999f;
            sys.Tick(0.1f);

            var cr0 = sys.RecentShotEvents.Find(ev => ev.SkillId == "edn_clockwork_annihilation" && ev.TargetActorId == players[0].ActorId);
            var cr1 = sys.RecentShotEvents.Find(ev => ev.SkillId == "edn_clockwork_annihilation" && ev.TargetActorId == players[1].ActorId);
            Assert.IsNotNull(cr0);
            Assert.IsNotNull(cr1);
            Assert.IsTrue(cr0.Hit, "Nave alinhada em um raio de ClockRay360 deve ser atingida.");
            Assert.IsFalse(cr1.Hit, "Nave no setor seguro entre raios de ClockRay360 deve esquivar.");
            Assert.AreEqual(castsBefore + 1, boss.SpecialSkillsCastCount);

            // --- Boss Cooldown Respect (18.0s) ---
            boss.ActiveSpecialSkillId = "edn_clockwork_annihilation";
            boss.SpecialChargeProgress = 0f;
            sys.Tick(10.0f);
            Assert.AreEqual(castsBefore + 1, boss.SpecialSkillsCastCount, "Boss nao pode disparar antes de respeitar os 18s de cooldown.");
            sys.Tick(8.5f);
            Assert.AreEqual(castsBefore + 2, boss.SpecialSkillsCastCount, "Boss deve disparar apos cumprir o cooldown completo.");
        }

        [Test]
        public void OrbitalFleetCombat_MothershipAlivePreventsDefeatUntilEmergencyJump()
        {
            var galaxy = new StarGalaxySystem(77);
            var planet = galaxy.GetPlanet("planet_terra_verde");
            planet.DangerLevel = 1;
            var sys = new OrbitalBattleSimulation(new Random(202));
            sys.PrepareBriefing(planet, CreateMarshalShips(2), fuelSpent: 2, valeriusCommanderRank: 1);
            Assert.IsTrue(sys.StartSimulation());

            foreach (var a in sys.Actors) a.AttackCooldown = 999f;
            foreach (var escort in sys.Actors.FindAll(a => a.IsPlayerFleet && !a.IsFlagship))
                escort.CurrentHp = 0;

            Assert.IsTrue(sys.PlayerFlagship.IsAlive);
            sys.Tick(0.1f);
            Assert.AreEqual(OrbitalBattlePhase.Simulating3D, sys.Phase, "Nave-Mae viva deve impedir derrota orbital mesmo sem escoltas.");

            // Reduz Nave-Mae para <=20% via Tick/ataque inimigo -> Salto de Emergencia
            sys.PlayerFlagship.CurrentShield = 0;
            sys.PlayerFlagship.CurrentHp = (int)Math.Max(1, sys.PlayerFlagship.MaxHp * 0.21f);
            var enemy = sys.Actors.Find(a => !a.IsPlayerFleet && a.IsAlive);
            enemy.AttackCooldown = 0f;
            enemy.AttackPower = 200;
            enemy.HitAccuracy = 1.0f;
            for (int i = 0; i < 40 && sys.Phase == OrbitalBattlePhase.Simulating3D; i++)
                sys.Tick(0.1f);

            Assert.AreEqual(OrbitalBattlePhase.Finished, sys.Phase);
            Assert.IsFalse(sys.PlayerVictory);
            Assert.IsTrue(sys.TriggeredEmergencyJump, "Nave-Mae aos <=20% HP deve acionar Salto de Emergencia.");
        }

        // =====================================================================
        // 9. Talassa Gelada (cosmos_planet_18)
        // =====================================================================

        [Test]
        public void TalassaGelada_CanonicalContractAndPhase8IceAssets()
        {
            var galaxy = new StarGalaxySystem(123);
            var node = galaxy.EnsureSecretCampaignPlanetRegistered("cosmos_planet_18");
            Assert.IsNotNull(node);
            Assert.AreEqual(PlanetBiome.Glacial, node.Biome);
            Assert.AreEqual(48, node.RequiredMinLevel);
            Assert.AreEqual(3, node.DangerLevel);
            Assert.AreEqual(PlanetRarity.Rare, node.Rarity);

            Assert.IsTrue(SecretPlanetSceneCatalog.TryGetByPlanetId("cosmos_planet_18", out var sceneSpec));
            Assert.AreEqual(PlanetBiome.Glacial, sceneSpec.Biome);
            Assert.AreEqual(48, sceneSpec.RequiredMinLevel);
            Assert.AreEqual("Scene_Secret_TalassaGelada", sceneSpec.SceneName);
            Assert.IsTrue(sceneSpec.SupportsPlanetaryConquestRts);

            var theater = SquadPlanetTheaterCatalog.GetForPlanet(node);
            Assert.AreEqual("cosmos_planet_18", theater.PlanetId);
            Assert.AreEqual(PlanetBiome.Glacial, theater.Biome);
            Assert.AreEqual(SquadBiomeHazardKind.CryoStorm, theater.HazardKind);
            Assert.AreEqual(3, theater.DangerLevel);
            Assert.AreEqual(PlanetRarity.Rare, theater.Rarity);

            string[] requiredIceAssets =
            {
                "Models/EnvironmentKit/Phase8/ice_aurora_obelisk_beacon",
                "Models/EnvironmentKit/Phase8/ice_crystal_spire_cluster",
                "Models/EnvironmentKit/Phase8/ice_frozen_temple_ruin",
                "Models/EnvironmentKit/Phase8/ice_glacier_arch_cavern"
            };
            string resRoot = Path.Combine(ResolveRepoRoot(), "Game", "Assets", "Resources");
            foreach (string rel in requiredIceAssets)
            {
                string fbx = Path.Combine(resRoot, rel.Replace('/', Path.DirectorySeparatorChar) + ".fbx");
                Assert.IsTrue(File.Exists(fbx), $"Asset Phase8/ice ausente no disco: {rel}.fbx");
            }
        }

        // =====================================================================
        // 10. 27-planet C# <-> JS (Server/planet_conquest.mjs) parity
        // =====================================================================

        [Test]
        public void Parity_All27Planets_CSharpMatchesServerJsCatalog()
        {
            var jsEntries = ParseServerPlanetCatalog();
            Assert.AreEqual(27, jsEntries.Count, "Server/planet_conquest.mjs deve listar exatamente 27 planetas.");
            var jsById = jsEntries.ToDictionary(e => e.PlanetId, StringComparer.Ordinal);
            Assert.AreEqual(27, jsById.Count, "IDs duplicados em PLANET_CONQUEST_CATALOG.");

            var galaxy = new StarGalaxySystem(42);
            var csNodes = new Dictionary<string, PlanetNode>(StringComparer.Ordinal);

            foreach (var p in galaxy.Planets)
                csNodes[p.PlanetId] = p;
            Assert.AreEqual(11, csNodes.Count, "StarGalaxySystem.Planets deve conter 11 mundos de campanha.");

            var aether = galaxy.EnsureSecretPlanetAetherUnlocked();
            Assert.IsNotNull(aether, "Segredo ausente em StarGalaxySystem: planet_secret_aether");
            csNodes[aether.PlanetId] = aether;

            foreach (string sid in StarGalaxySystem.SecretCampaignPlanetIds)
            {
                var sn = galaxy.EnsureSecretCampaignPlanetRegistered(sid);
                Assert.IsNotNull(sn, $"Segredo ausente em StarGalaxySystem: {sid}");
                csNodes[sn.PlanetId] = sn;
            }

            foreach (string eid in StarGalaxySystem.ExtraCosmosConquestPlanetIds)
            {
                var en = galaxy.EnsureExtraConquestPlanetRegistered(eid);
                Assert.IsNotNull(en, $"Planeta extra ausente em StarGalaxySystem: {eid}");
                csNodes[en.PlanetId] = en;
            }

            Assert.AreEqual(27, csNodes.Count, "Total C# (11 campanha + 6 secretos + 10 extras) deve ser 27.");

            var secretSet = new HashSet<string>(StarGalaxySystem.SecretCampaignPlanetIds, StringComparer.Ordinal)
            {
                aether.PlanetId
            };

            foreach (var kv in csNodes)
            {
                string id = kv.Key;
                PlanetNode cs = kv.Value;
                Assert.IsTrue(jsById.TryGetValue(id, out var js), $"Planeta C# ausente em Server/planet_conquest.mjs: {id}");

                bool csIsSecret = secretSet.Contains(id);
                bool csSupportsRts = true;
                if (csIsSecret)
                {
                    Assert.IsTrue(SecretPlanetSceneCatalog.TryGetByPlanetId(id, out var sSpec), $"Segredo ausente em SecretPlanetSceneCatalog: {id}");
                    csSupportsRts = sSpec.SupportsPlanetaryConquestRts;
                    Assert.AreEqual(cs.Biome, sSpec.Biome, $"Biome C# StarGalaxy vs SecretCatalog divergente em {id}");
                    Assert.AreEqual(cs.RequiredMinLevel, sSpec.RequiredMinLevel, $"RequiredMinLevel divergente em {id}");
                }

                Assert.AreEqual(cs.Biome.ToString(), js.Biome, $"Biome C# vs JS divergente em {id}");
                Assert.AreEqual(cs.DangerLevel, js.DangerLevel, $"DangerLevel C# vs JS divergente em {id}");
                Assert.AreEqual(cs.Rarity.ToString(), js.Rarity, $"Rarity C# vs JS divergente em {id}");
                Assert.AreEqual(cs.RequiredMinLevel, js.RequiredMinLevel, $"RequiredMinLevel C# vs JS divergente em {id}");
                Assert.AreEqual(csIsSecret, js.IsSecret, $"IsSecret C# vs JS divergente em {id}");
                Assert.AreEqual(csSupportsRts, js.SupportsRts, $"SupportsRts C# vs JS divergente em {id}");

                if (csSupportsRts)
                {
                    var th = SquadPlanetTheaterCatalog.GetForPlanet(cs);
                    Assert.AreEqual(cs.PlanetId, th.PlanetId);
                    Assert.AreEqual(cs.Biome, th.Biome, $"Theater Biome divergente em {id}");
                    Assert.AreEqual(cs.DangerLevel, th.DangerLevel, $"Theater DangerLevel divergente em {id}");
                    Assert.AreEqual(cs.Rarity, th.Rarity, $"Theater Rarity divergente em {id}");
                }
            }
        }

        // =====================================================================
        // 11. ConquestLocalization (>=1211 keys, 0 empty, 0 stale, 0 APF, 5 helpers) + MysticAudio
        // =====================================================================

        [Test]
        public void Localization_ConquestCompleteIntegrity_AndFiveDynamicHelpers()
        {
            Assert.GreaterOrEqual(ConquestLocalization.KeyCount, 1211, "ConquestLocalization deve ter >= 1211 chaves.");

            var tableField = typeof(ConquestLocalization).GetField("Table", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.IsNotNull(tableField);
            var table = (Dictionary<string, string[]>)tableField.GetValue(null);
            Assert.AreEqual(ConquestLocalization.KeyCount, table.Count);

            var emptyCells = new List<string>();
            var staleHits = new List<string>();
            var badChars = new List<string>();

            foreach (var kv in table)
            {
                Assert.IsNotNull(kv.Value, $"Linha nula para chave {kv.Key}");
                Assert.AreEqual(7, kv.Value.Length, $"Chave {kv.Key} deve ter exatamente 7 idiomas.");
                for (int i = 0; i < 7; i++)
                {
                    string val = kv.Value[i];
                    if (string.IsNullOrWhiteSpace(val))
                    {
                        emptyCells.Add($"{kv.Key}[{i}]");
                        continue;
                    }
                    string low = val.ToLowerInvariant();
                    if (low.Contains("alojamentos") || low.Contains("conquistar o planeta"))
                        staleHits.Add($"{kv.Key}[{i}]");

                    for (int c = 0; c < val.Length; c++)
                    {
                        int cp = char.ConvertToUtf32(val, c);
                        if (char.IsSurrogatePair(val, c)) c++;
                        if (IsForbiddenIconCodePoint(cp) || IsArabicPresentationForm(cp))
                            badChars.Add($"{kv.Key}[{i}]:U+{cp:X4}");
                    }
                }
            }

            Assert.AreEqual(0, emptyCells.Count, $"Celulas vazias encontradas: {string.Join(", ", emptyCells.Take(10))}");
            Assert.AreEqual(0, staleHits.Count, $"Textos obsoletos encontrados: {string.Join(", ", staleHits.Take(10))}");
            Assert.AreEqual(0, badChars.Count, $"Caracteres proibidos/APF encontrados: {string.Join(", ", badChars.Take(10))}");

            // Testa todos os 5 helpers dinamicos nos 7 idiomas
            foreach (var lang in AllSevenLanguages)
            {
                Assert.IsNotEmpty(ConquestLocalization.LocalizeUnitName(lang, SquadCatalog.ExpWorker, "Coletor", "Harvester"));
                Assert.IsNotEmpty(ConquestLocalization.LocalizeUpgradeName(lang, "exp_up_laminas", "Laminas", "Blades"));
                Assert.IsNotEmpty(ConquestLocalization.LocalizeGeneralName(lang, "gen_archon_vorath", "Vorath", "Vorath"));
                Assert.IsNotEmpty(ConquestLocalization.LocalizeSkillName(lang, "ab_rally", "Grito", "Rally"));

                foreach (BaseModuleType mod in Enum.GetValues(typeof(BaseModuleType)))
                {
                    string label = ConquestLocalization.LocalizeBaseModule(lang, mod.ToString());
                    Assert.IsNotEmpty(label, $"LocalizeBaseModule vazio para {mod} em {lang}");
                    Assert.AreNotEqual($"base_build.module.{mod}", label, $"Chave base_build.module.{mod} deve existir na tabela.");
                }
            }
        }

        [Test]
        public void MysticAudio_TalassaGeladaAndAllSixSecretGuardiansResolveIdentically()
        {
            Assert.AreEqual("secret_santuario_eter", MysticAudioCatalog.ResolveSecretGuardianIdForPlanet(null));
            Assert.AreEqual("secret_santuario_eter", MysticAudioCatalog.ResolveSecretGuardianIdForPlanet(""));
            Assert.AreEqual("secret_santuario_eter", MysticAudioCatalog.ResolveSecretGuardianIdForPlanet("planet_secret_aether"));
            Assert.AreEqual("secret_orbe_obsidiana", MysticAudioCatalog.ResolveSecretGuardianIdForPlanet("cosmos_planet_14"));
            Assert.AreEqual("secret_nebula_draconis", MysticAudioCatalog.ResolveSecretGuardianIdForPlanet("cosmos_planet_17"));
            Assert.AreEqual("secret_talassa_guardian", MysticAudioCatalog.ResolveSecretGuardianIdForPlanet("cosmos_planet_18"));
            Assert.AreEqual("secret_talassa_guardian", MysticAudioCatalog.ResolveSecretGuardianIdForPlanet("talassa"));
            Assert.AreEqual("secret_talassa_guardian", MysticAudioCatalog.ResolveSecretGuardianIdForPlanet("TalassaGelada"));
            Assert.AreEqual("secret_talassa_guardian", MysticAudioCatalog.ResolveSecretGuardianIdForPlanet("Scene_Secret_TalassaGelada"));
            Assert.AreEqual("secret_talassa_guardian", MysticAudioCatalog.ResolveSecretGuardianIdForPlanet("glacial"));
            Assert.AreEqual("secret_talassa_guardian", MysticAudioCatalog.ResolveSecretGuardianIdForPlanet("Glacial"));
            Assert.AreEqual("secret_forja_eter", MysticAudioCatalog.ResolveSecretGuardianIdForPlanet("cosmos_planet_19"));
            Assert.AreEqual("secret_trono_estrelas", MysticAudioCatalog.ResolveSecretGuardianIdForPlanet("cosmos_planet_25"));
        }
    }
}
