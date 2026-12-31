using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Base;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.SquadBattle;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Tests
{
    /// <summary>
    /// Suite pure-Core EditMode cobrindo todas as correcoes das Waves 1 e 2 de
    /// Conquista Planetaria, RTS SquadBattle, Base, Arconde, Planetas Secretos,
    /// Localizacao (7 idiomas) e Catalogos/Mapas.
    /// </summary>
    public sealed class ConquestFullAuditFixesTests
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

        private static readonly string[] OnOffCheckedKeys =
        {
            "hud.free_cam_on",
            "hud.free_cam_off",
            "cmd.autocast_on",
            "cmd.autocast_off",
            "modal.audio_on",
            "tactical.atk_on"
        };

        private static readonly string[] OfficialSummonAbilityIds =
        {
            "inv_titan_solar",
            "inv_bahamut",
            "arc_car_launch",
            "anu_car_launch"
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

        private static bool ResourcePngExists(string resourcePathWithoutExt)
        {
            if (string.IsNullOrWhiteSpace(resourcePathWithoutExt)) return false;
            string clean = resourcePathWithoutExt.Replace('\\', '/').TrimStart('/');
            string full = Path.Combine(ResolveRepoRoot(), "Game", "Assets", "Resources", clean + ".png");
            return File.Exists(full);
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

        private static void AdvanceSim(SquadBattleSim sim, float seconds)
        {
            float step = SquadBattleSim.FixedStep;
            int ticks = Math.Max(1, (int)Math.Ceiling(seconds / step));
            for (int i = 0; i < ticks; i++)
                sim.Tick(step);
        }

        private static bool IsFinite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);

        private static bool IsFinite(Vec2 v) => IsFinite(v.X) && IsFinite(v.Z);

        private static bool IsWalkableNear(SquadGrid grid, Vec2 pos, int radiusTiles)
        {
            if (grid.IsWalkableWorld(pos)) return true;
            return grid.TryNearestWalkable(pos, out _, radiusTiles);
        }

        private static SquadBattleSim CreateOpenSim(int sizeTiles = 96, bool fogEnabled = false)
        {
            var sim = new SquadBattleSim(sizeTiles, sizeTiles, seed: 2026);
            sim.FogEnabled = fogEnabled;
            sim.Player(SquadFaction.Expedition).Minerals = 5000;
            sim.Player(SquadFaction.Expedition).Metals = 3000;
            sim.Player(SquadFaction.Expedition).Organic = 1000;
            sim.Player(SquadFaction.Void).Minerals = 5000;
            sim.Player(SquadFaction.Void).Metals = 3000;
            sim.Player(SquadFaction.Void).Organic = 1000;
            return sim;
        }

        private static SquadHeroDef MakeCustomHero(
            string id,
            SquadFaction faction,
            SquadAbilityDef ability,
            float maxHp = 800f,
            float maxMana = 300f,
            float attackRange = 5f)
        {
            var h = new SquadHeroDef
            {
                HeroId = id,
                NamePt = id,
                ClassId = "class_test",
                Faction = faction,
                Body = new SquadUnitDef
                {
                    Id = id,
                    NamePt = id,
                    Faction = faction,
                    Role = SquadUnitRole.Hero,
                    AttackRange = attackRange,
                    MaxHp = (int)maxHp,
                    MaxMana = (int)maxMana,
                    Damage = 25,
                    Armor = 2,
                    AttackCooldown = 1.2f,
                    MoveSpeed = 6.0f,
                    SightRange = 14f,
                    Radius = 0.6f,
                    CanTargetGround = true,
                    CanTargetAir = true,
                    TargetLayers = SquadAltitudeLayer.Ground | SquadAltitudeLayer.Air | SquadAltitudeLayer.Cosmic
                }
            };
            if (ability != null) h.Abilities.Add(ability);
            return h;
        }

        private static SquadAbilityDef FindCatalogAbility(string skillId)
        {
            SquadConquestCatalog.EnsureInitialized();
            foreach (var u in SquadCatalog.AllUnits)
            {
                if (u?.UnitAbilities == null) continue;
                for (int i = 0; i < u.UnitAbilities.Length; i++)
                {
                    var ab = u.UnitAbilities[i];
                    if (ab != null && string.Equals(ab.SkillId, skillId, StringComparison.Ordinal))
                        return ab;
                }
            }

            foreach (var gen in SquadConquestCatalog.ArchonGenerals)
            {
                if (gen?.HeroDef?.Abilities == null) continue;
                for (int i = 0; i < gen.HeroDef.Abilities.Count; i++)
                {
                    var ab = gen.HeroDef.Abilities[i];
                    if (ab != null && string.Equals(ab.SkillId, skillId, StringComparison.Ordinal))
                        return ab;
                }
            }

            return null;
        }

        private static List<SquadAbilityDef> EnumerateAllCatalogAbilities()
        {
            SquadConquestCatalog.EnsureInitialized();
            var list = new List<SquadAbilityDef>();
            var seen = new HashSet<SquadAbilityDef>();

            void Add(SquadAbilityDef ab)
            {
                if (ab != null && seen.Add(ab)) list.Add(ab);
            }

            foreach (var u in SquadCatalog.AllUnits)
            {
                if (u?.UnitAbilities == null) continue;
                foreach (var ab in u.UnitAbilities) Add(ab);
            }

            foreach (var gen in SquadConquestCatalog.ArchonGenerals)
            {
                if (gen?.HeroDef?.Abilities == null) continue;
                foreach (var ab in gen.HeroDef.Abilities) Add(ab);
            }

            return list;
        }

        private static float DistanceToSegment(Vec2 p, Vec2 a, Vec2 b)
        {
            Vec2 ab = b - a;
            float lenSq = ab.SqrLength;
            if (lenSq < 1e-6f) return Vec2.Distance(p, a);
            float t = Math.Max(0f, Math.Min(1f, ((p.X - a.X) * ab.X + (p.Z - a.Z) * ab.Z) / lenSq));
            var proj = new Vec2(a.X + ab.X * t, a.Z + ab.Z * t);
            return Vec2.Distance(p, proj);
        }

        private static HashSet<string> ExtractPlaceholders(string text)
        {
            var set = new HashSet<string>(StringComparer.Ordinal);
            if (string.IsNullOrEmpty(text)) return set;
            foreach (Match m in Regex.Matches(text, @"\{(\d+(?::[^}]+)?)\}"))
                set.Add(m.Value);
            return set;
        }

        private static PlanetConquestManager CreateConqueredColonyManager(
            StarGalaxySystem galaxy,
            string planetId,
            int colonyLevel = 2)
        {
            var mgr = new PlanetConquestManager();
            var planet = galaxy.GetPlanetOrSecret(planetId);
            Assert.IsNotNull(planet, $"Planeta ausente na galaxia: {planetId}");
            var rec = mgr.GetOrCreateRecord(planet);
            rec.OrbitCleared = true;
            rec.GroundBattleWon = true;
            rec.GroundBattlesWonCount = 1;
            rec.MothershipLanded = true;
            rec.Stage = PlanetConquestStage.Conquered;
            rec.ColonyLevel = colonyLevel;
            rec.ConqueredOrder = 1;
            planet.OrbitalDefenseCleared = true;
            planet.IsColonized = true;
            return mgr;
        }

        // ── 1. OrderBuild queue-full nao debita recursos ─────────────────────

        [Test]
        public void OrderBuild_QueueFull_ReturnsQueueFullWithoutDebitingResources()
        {
            var sim = CreateOpenSim(64);
            var worker = sim.SpawnUnit(SquadCatalog.ExpWorker, SquadFaction.Expedition, new Vec2(20f, 20f));
            sim.IssueOrder(worker, SquadOrder.Move(new Vec2(22f, 20f)));
            for (int i = 0; i < SquadBattleSim.MaxOrderQueue; i++)
                sim.IssueOrder(worker, SquadOrder.Move(new Vec2(23f + (i % 4), 20f + (i / 4))), queue: true);

            Assert.AreEqual(SquadBattleSim.MaxOrderQueue, worker.Queue.Count);
            int minBefore = sim.Player(SquadFaction.Expedition).Minerals;
            int metBefore = sim.Player(SquadFaction.Expedition).Metals;

            var res = sim.OrderBuild(worker, SquadCatalog.ExpSupply, new Vec2(30f, 30f), queue: true);
            Assert.AreEqual(SquadCommandResult.QueueFull, res);
            Assert.AreEqual(minBefore, sim.Player(SquadFaction.Expedition).Minerals, "Fila cheia nao pode debitar cristais.");
            Assert.AreEqual(metBefore, sim.Player(SquadFaction.Expedition).Metals, "Fila cheia nao pode debitar metal.");
            Assert.AreEqual(SquadBattleSim.MaxOrderQueue, worker.Queue.Count);
        }

        // ── 2. Conjuracoes abortadas nao queimam mana/CD/evento Cast ─────────

        [Test]
        public void AbortedCasts_EnsnareBlink_UnwalkableBlink_InvalidSummon_MagicImmune_DoNotBurnManaOrCooldown()
        {
            // (a) BlinkStrike sob Ensnare
            {
                var sim = CreateOpenSim(64);
                var blinkAb = new SquadAbilityDef { SkillId = "t_blink", NamePt = "Blink", Kind = SquadAbilityKind.BlinkStrike, ManaCost = 30, Cooldown = 8f, Range = 8f, Power = 60 };
                var hero = sim.SpawnHero(MakeCustomHero("h_blink_ensnare", SquadFaction.Expedition, blinkAb), new Vec2(20f, 20f));
                var enemy = sim.SpawnUnit(SquadCatalog.VoidMelee, SquadFaction.Void, new Vec2(26f, 20f));
                sim.IssueOrder(enemy, SquadOrder.Hold());
                hero.EnsnareTimer = 5f;
                float manaBefore = hero.Mana;
                Assert.AreEqual(SquadCommandResult.Ok, sim.OrderCast(hero, 0, enemy.Id, enemy.Pos));
                AdvanceSim(sim, 0.5f);
                Assert.AreEqual(manaBefore, hero.Mana, 0.01f, "Blink abortado por Ensnare nao pode consumir mana.");
                Assert.AreEqual(0f, hero.AbilityCooldowns[0], 0.01f, "Blink abortado por Ensnare nao pode iniciar cooldown.");
                Assert.IsFalse(sim.Events.Any(e => e.Type == SquadEventType.Cast && e.Text == "t_blink"));
            }

            // (b) BlinkStrike para destino sem tile caminhavel proximo (raio de busca 12)
            {
                var sim = CreateOpenSim(64);
                var blinkAb = new SquadAbilityDef { SkillId = "t_blink_blk", NamePt = "Blink", Kind = SquadAbilityKind.BlinkStrike, ManaCost = 30, Cooldown = 8f, Range = 8f, Power = 60 };
                var hero = sim.SpawnHero(MakeCustomHero("h_blink_block", SquadFaction.Expedition, blinkAb), new Vec2(32f, 32f));
                var enemy = sim.SpawnUnit(SquadCatalog.VoidMelee, SquadFaction.Void, new Vec2(38f, 32f));
                sim.IssueOrder(enemy, SquadOrder.Hold());
                sim.Grid.BlockRect(0, 0, 63, 63);
                float manaBefore = hero.Mana;
                Assert.AreEqual(SquadCommandResult.Ok, sim.OrderCast(hero, 0, enemy.Id, enemy.Pos));
                AdvanceSim(sim, 0.5f);
                Assert.AreEqual(manaBefore, hero.Mana, 0.01f, "Blink em destino intransitavel nao pode consumir mana.");
                Assert.AreEqual(0f, hero.AbilityCooldowns[0], 0.01f, "Blink em destino intransitavel nao pode iniciar cooldown.");
                Assert.IsFalse(sim.Events.Any(e => e.Type == SquadEventType.Cast && e.Text == "t_blink_blk"));
            }

            // (c) Summon com SummonUnitId invalido
            {
                var sim = CreateOpenSim(64);
                var sumAb = new SquadAbilityDef { SkillId = "t_bad_sum", NamePt = "BadSum", Kind = SquadAbilityKind.Summon, ManaCost = 40, Cooldown = 12f, Range = 6f, SummonUnitId = "unidade_inexistente_xyz", SummonCount = 1, DurationSeconds = 10f };
                var hero = sim.SpawnHero(MakeCustomHero("h_bad_sum", SquadFaction.Expedition, sumAb), new Vec2(20f, 20f));
                float manaBefore = hero.Mana;
                Assert.AreEqual(SquadCommandResult.Ok, sim.OrderCast(hero, 0, 0, new Vec2(24f, 20f)));
                AdvanceSim(sim, 0.5f);
                Assert.AreEqual(manaBefore, hero.Mana, 0.01f, "Summon invalido nao pode consumir mana.");
                Assert.AreEqual(0f, hero.AbilityCooldowns[0], 0.01f, "Summon invalido nao pode iniciar cooldown.");
                Assert.IsFalse(sim.Events.Any(e => e.Type == SquadEventType.Cast && e.Text == "t_bad_sum"));
            }

            // (d) Damage em alvo MagicImmune
            {
                var sim = CreateOpenSim(64);
                var dmgAb = new SquadAbilityDef { SkillId = "t_dmg_imm", NamePt = "Dmg", Kind = SquadAbilityKind.Damage, ManaCost = 35, Cooldown = 9f, Range = 10f, Power = 120 };
                var hero = sim.SpawnHero(MakeCustomHero("h_dmg_imm", SquadFaction.Expedition, dmgAb), new Vec2(20f, 20f));
                var immune = sim.SpawnUnit("creep_cosmo_hierof", SquadFaction.Void, new Vec2(25f, 20f));
                Assert.IsNotNull(immune);
                Assert.IsTrue(immune.IsMagicImmune, "Hierofante do Vazio deve ser MagicImmune.");
                float manaBefore = hero.Mana;
                Assert.AreEqual(SquadCommandResult.Invalid, sim.OrderCast(hero, 0, immune.Id, immune.Pos), "Damage contra MagicImmune deve ser rejeitado imediatamente.");
                AdvanceSim(sim, 0.5f);
                Assert.AreEqual(manaBefore, hero.Mana, 0.01f, "Damage abortado contra MagicImmune nao pode consumir mana.");
                Assert.AreEqual(0f, hero.AbilityCooldowns[0], 0.01f, "Damage abortado contra MagicImmune nao pode iniciar cooldown.");
                Assert.IsFalse(sim.Events.Any(e => e.Type == SquadEventType.Cast && e.Text == "t_dmg_imm"));
            }
        }

        // ── 3. Autocast: MagicImmune, Slow > 6m, SiegeToggle hysteresis ───────

        [Test]
        public void Autocast_SkipsMagicImmune_OnDamageAndBlinkStrike()
        {
            var sim = CreateOpenSim(64);
            var stalker = sim.SpawnUnit("arc_inf_stalker", SquadFaction.Void, new Vec2(20f, 20f));
            stalker.Mana = stalker.MaxMana;
            var dmgAb = new SquadAbilityDef { SkillId = "t_ac_dmg", NamePt = "Dmg", Kind = SquadAbilityKind.Damage, ManaCost = 20, Cooldown = 6f, Range = 9f, Power = 80 };
            var caster = sim.SpawnHero(MakeCustomHero("h_ac_dmg", SquadFaction.Void, dmgAb), new Vec2(20f, 22f));
            caster.Mana = caster.MaxMana;

            var immune = sim.SpawnUnit("creep_cosmo_hierof", SquadFaction.Expedition, new Vec2(24f, 20f));
            Assert.IsTrue(immune.IsMagicImmune);
            Assert.IsFalse(SquadUnitAutocastAi.TryPickAutocast(sim, stalker, out _, out _, out _), "BlinkStrike nao deve mirar em MagicImmune.");
            Assert.IsFalse(SquadUnitAutocastAi.TryPickAutocast(sim, caster, out _, out _, out _), "Damage nao deve mirar em MagicImmune.");

            // Controle positivo com inimigo comum
            var normalEnemy = sim.SpawnUnit(SquadCatalog.ExpMelee, SquadFaction.Expedition, new Vec2(24.5f, 20f));
            Assert.IsTrue(SquadUnitAutocastAi.TryPickAutocast(sim, stalker, out int slot, out var target, out _));
            Assert.AreEqual(0, slot);
            Assert.AreEqual(normalEnemy.Id, target.Id);
        }

        [Test]
        public void Autocast_Slow_TargetsRangedEnemyBeyond6Meters()
        {
            var sim = CreateOpenSim(64);
            var probe = sim.SpawnUnit("anu_det_probe", SquadFaction.Expedition, new Vec2(20f, 20f));
            probe.Mana = probe.MaxMana;
            // Posiciona inimigo ranged a 7.2m (alem do antigo corte de 6m, dentro do alcance 8.0m de anu_prb_slow)
            var rangedEnemy = sim.SpawnUnit(SquadCatalog.VoidRanged, SquadFaction.Void, new Vec2(27.2f, 20f));
            Assert.IsTrue(SquadUnitAutocastAi.TryPickAutocast(sim, probe, out int slot, out var target, out _), "Slow deve mirar em inimigo ranged alem de 6m.");
            Assert.AreEqual(SquadAbilityKind.Slow, probe.Unit.UnitAbilities[slot].Kind);
            Assert.AreEqual(rangedEnemy.Id, target.Id);
        }

        [Test]
        public void Autocast_SiegeToggle_EnforcesDeployAndUndeployHysteresis()
        {
            var sim = CreateOpenSim(96);
            var bomb = sim.SpawnUnit("arc_inf_bombardier", SquadFaction.Void, new Vec2(30f, 30f));
            bomb.Mana = bomb.MaxMana;

            // FindNearestVisibleEnemy usa DistanceEdge (subtrai bomb.Radius + threat.Radius)
            var closeThreat = sim.SpawnUnit(SquadCatalog.ExpMelee, SquadFaction.Expedition, new Vec2(36f, 30f));
            sim.IssueOrder(closeThreat, SquadOrder.Hold());
            float sumRadii = bomb.Radius + closeThreat.Radius;

            // (1) Ameaca a edge 4.5m (< 5.5m) -> nao ancora
            closeThreat.Pos = new Vec2(30f + sumRadii + 4.5f, 30f);
            Assert.IsFalse(SquadUnitAutocastAi.TryPickAutocast(sim, bomb, out _, out _, out _), "Nao deve entrar em modo cerco com ameaca edge < 5.5m.");

            // (2) Sem ameaca proxima, alvo a edge 14.0m (<= 13 + 2) -> ancora
            closeThreat.Pos = new Vec2(30f + sumRadii + 14.0f, 30f);
            Assert.IsTrue(SquadUnitAutocastAi.TryPickAutocast(sim, bomb, out int s1, out _, out _), "Deve entrar em modo cerco com alvo <= baseRange + 2m.");
            Assert.AreEqual(SquadAbilityKind.SiegeToggle, bomb.Unit.UnitAbilities[s1].Kind);

            // (3) Ativa cerco em deploy (nao deployed ainda): ameaca edge 2.3m (>= 2.0m) -> NAO desancora
            Assert.AreEqual(SquadCommandResult.Ok, sim.OrderUnitCast(bomb.Id, s1, 0, bomb.Pos));
            sim.IssueOrder(bomb, SquadOrder.Hold());
            bomb.AbilityCooldowns[s1] = 0f;
            closeThreat.Pos = new Vec2(30f + sumRadii + 2.3f, 30f);
            Assert.IsFalse(sim.IsSiegeDeployed(bomb));
            Assert.IsFalse(SquadUnitAutocastAi.TryPickAutocast(sim, bomb, out _, out _, out _), "Durante deploy, ameaca edge >= 2.0m nao deve disparar undeploy.");

            // Move ameaca para edge 4.0m (>= 2.8m) para concluir deploy sem disparar autocast undeploy no Tick
            closeThreat.Pos = new Vec2(30f + sumRadii + 4.0f, 30f);
            AdvanceSim(sim, 2.5f);
            Assert.IsTrue(sim.IsSiegeDeployed(bomb), $"Esperado deployed apos 2.5s (SiegeModeActive={bomb.SiegeModeActive}, edgeDist={sim.DistanceEdge(bomb, closeThreat):0.00}).");

            // (4) Apos deploy concluido, ameaca a edge 2.4m (< 2.8m) -> desancora
            bomb.AbilityCooldowns[s1] = 0f;
            closeThreat.Pos = new Vec2(30f + sumRadii + 2.4f, 30f);
            Assert.IsTrue(SquadUnitAutocastAi.TryPickAutocast(sim, bomb, out int s2, out _, out _), "Deployed com ameaca edge < 2.8m deve desancorar.");
            Assert.AreEqual(SquadAbilityKind.SiegeToggle, bomb.Unit.UnitAbilities[s2].Kind);

            // (5) Deployed sem nenhum alvo <= baseRange + 6m (19m) -> desancora
            closeThreat.Pos = new Vec2(65.0f, 30f);
            Assert.IsTrue(SquadUnitAutocastAi.TryPickAutocast(sim, bomb, out int s3, out _, out _), "Deployed sem alvo ate baseRange + 6m deve desancorar.");
            Assert.AreEqual(SquadAbilityKind.SiegeToggle, bomb.Unit.UnitAbilities[s3].Kind);
        }

        // ── 4. FogOfWar: Unexplored->Visible->Explored, snapshot, orbital ────

        [Test]
        public void FogEnabled_TransitionsUnexploredVisibleExplored_AndHidesEnemies()
        {
            var sim = CreateOpenSim(96, fogEnabled: true);
            var scout = sim.SpawnUnit(SquadCatalog.ExpMelee, SquadFaction.Expedition, new Vec2(16f, 16f));
            var enemy = sim.SpawnUnit(SquadCatalog.VoidMelee, SquadFaction.Void, new Vec2(56f, 56f));
            int ex = sim.Grid.TileX(enemy.Pos.X), ez = sim.Grid.TileZ(enemy.Pos.Z);

            AdvanceSim(sim, 0.25f);
            Assert.AreEqual(SquadFog.Unexplored, sim.Fog.Get(SquadFaction.Expedition, ex, ez));
            Assert.IsFalse(sim.IsVisibleTo(SquadFaction.Expedition, enemy));

            scout.Pos = new Vec2(54f, 56f);
            AdvanceSim(sim, 0.3f);
            Assert.AreEqual(SquadFog.Visible, sim.Fog.Get(SquadFaction.Expedition, ex, ez));
            Assert.IsTrue(sim.IsVisibleTo(SquadFaction.Expedition, enemy));

            scout.Pos = new Vec2(16f, 16f);
            AdvanceSim(sim, 0.3f);
            Assert.AreEqual(SquadFog.Explored, sim.Fog.Get(SquadFaction.Expedition, ex, ez));
            Assert.IsFalse(sim.IsVisibleTo(SquadFaction.Expedition, enemy), "Inimigo nao-furtivo deve sumir sob nevoa explorada.");
        }

        [Test]
        public void FogEnabled_TryGetLastKnownBuilding_RetainsSnapshotAfterLosingVision()
        {
            var sim = CreateOpenSim(96, fogEnabled: true);
            var scout = sim.SpawnUnit(SquadCatalog.ExpMelee, SquadFaction.Expedition, new Vec2(52f, 56f));
            var enemyBldg = sim.PlaceBuilding(SquadCatalog.VoidSupply, SquadFaction.Void, new Vec2(56f, 56f), complete: true);
            int bx = sim.Grid.TileX(enemyBldg.Pos.X), bz = sim.Grid.TileZ(enemyBldg.Pos.Z);

            AdvanceSim(sim, 0.3f);
            Assert.AreEqual(SquadFog.Visible, sim.Fog.Get(SquadFaction.Expedition, bx, bz));
            Assert.IsTrue(sim.TryGetLastKnownBuilding(SquadFaction.Expedition, enemyBldg.Id, out var snap));
            Assert.AreEqual(SquadCatalog.VoidSupply, snap.DefId);
            Assert.AreEqual(SquadFaction.Void, snap.Faction);

            scout.Pos = new Vec2(12f, 12f);
            AdvanceSim(sim, 0.3f);
            Assert.AreEqual(SquadFog.Explored, sim.Fog.Get(SquadFaction.Expedition, bx, bz));
            Assert.IsTrue(sim.TryGetLastKnownBuilding(SquadFaction.Expedition, enemyBldg.Id, out var cached));
            Assert.AreEqual(enemyBldg.Id, cached.Id);
            Assert.IsFalse(sim.IsVisibleTo(SquadFaction.Expedition, enemyBldg), "Estrutura explorada na nevoa nao deve ficar visivel como alvo vivo (use TryGetLastKnownBuilding).");
        }

        [Test]
        public void FogEnabled_TryCallOrbitalStrike_BlockedOnUnexplored_AllowedOnExplored()
        {
            var sim = CreateOpenSim(96, fogEnabled: true);
            sim.ConfigureConquestOrbitalRules(initialCooldown: 0f, costMinerals: 150, costMetals: 75, requireVisible: false);
            var scout = sim.SpawnUnit(SquadCatalog.ExpMelee, SquadFaction.Expedition, new Vec2(16f, 16f));
            var target = new Vec2(64f, 64f);
            AdvanceSim(sim, 0.3f);

            int minBefore = sim.Player(SquadFaction.Expedition).Minerals;
            int metBefore = sim.Player(SquadFaction.Expedition).Metals;
            Assert.IsFalse(sim.TryCallOrbitalStrike(SquadFaction.Expedition, target, out string reason));
            Assert.IsNotEmpty(reason);
            Assert.AreEqual(minBefore, sim.Player(SquadFaction.Expedition).Minerals);
            Assert.AreEqual(metBefore, sim.Player(SquadFaction.Expedition).Metals);

            // Revela e depois afasta -> tile fica Explored
            scout.Pos = new Vec2(63f, 64f);
            AdvanceSim(sim, 0.3f);
            scout.Pos = new Vec2(16f, 16f);
            AdvanceSim(sim, 0.3f);
            Assert.AreEqual(SquadFog.Explored, sim.Fog.Get(SquadFaction.Expedition, sim.Grid.TileX(target.X), sim.Grid.TileZ(target.Z)));

            Assert.IsTrue(sim.TryCallOrbitalStrike(SquadFaction.Expedition, target, out _));
            Assert.AreEqual(minBefore - 150, sim.Player(SquadFaction.Expedition).Minerals);
            Assert.AreEqual(metBefore - 75, sim.Player(SquadFaction.Expedition).Metals);
        }

        // ── 5. Blink/Summon clamp, debuffs pareados, SuicideDetonate ─────────

        [Test]
        public void BlinkStrike_And_Summon_ClampTargetPointToRange()
        {
            var sim = CreateOpenSim(96);
            var blinkAb = new SquadAbilityDef { SkillId = "t_blk_clamp", NamePt = "Blink", Kind = SquadAbilityKind.BlinkStrike, ManaCost = 20, Cooldown = 6f, Range = 7f, Power = 50 };
            var heroOrigin = new Vec2(20f, 20f);
            var hero = sim.SpawnHero(MakeCustomHero("h_blk_clamp", SquadFaction.Expedition, blinkAb), heroOrigin);
            // Ponto em range+0.5m (dentro de range+radius=7.6m): TickCast dispara sem andar e ClampToAbilityRange limita a 7.0m
            sim.IssueOrder(hero, SquadOrder.Cast(0, 0, new Vec2(27.5f, 20f)));
            AdvanceSim(sim, 0.5f);
            Assert.LessOrEqual(Vec2.Distance(heroOrigin, hero.Pos), 7.6f, "BlinkStrike deve limitar o destino ao Range.");

            var carrierOrigin = new Vec2(20f, 40f);
            var carrier = sim.SpawnUnit("anu_ship_carrier", SquadFaction.Expedition, carrierOrigin);
            carrier.Mana = carrier.MaxMana;
            // Ponto em range+1.4m (dentro de range+radius=7.6m): TickCast dispara imediatamente e ClampToAbilityRange limita o centro a 6.0m
            Assert.AreEqual(SquadCommandResult.Ok, sim.OrderUnitCast(carrier.Id, 0, 0, new Vec2(27.4f, 40f)));
            AdvanceSim(sim, 0.5f);
            var summons = sim.Entities.Where(e => e.IsSummoned && e.Faction == SquadFaction.Expedition).ToList();
            Assert.GreaterOrEqual(summons.Count, 1, "Summon deve invocar unidades.");
            float avgX = summons.Average(s => s.Pos.X);
            Assert.LessOrEqual(avgX, carrierOrigin.X + 6.2f, "Centro dos summons deve respeitar ponto clampeado ao Range (6.0m).");
            foreach (var s in summons)
                Assert.LessOrEqual(Vec2.Distance(carrier.Pos, s.Pos), 8.2f, "Summon deve usar ponto clampeado ao Range.");
        }

        [Test]
        public void PairedDebuffs_PreserveStrongerPair_AndStrongerShorterReplacesPair()
        {
            var sim = CreateOpenSim(64);
            var strongSlow = new SquadAbilityDef { SkillId = "t_slow_hi", NamePt = "SlowHi", Kind = SquadAbilityKind.Slow, ManaCost = 10, Cooldown = 1f, Range = 10f, DurationSeconds = 4f, EffectValue = 0.55f };
            var weakSlow = new SquadAbilityDef { SkillId = "t_slow_lo", NamePt = "SlowLo", Kind = SquadAbilityKind.Slow, ManaCost = 10, Cooldown = 1f, Range = 10f, DurationSeconds = 12f, EffectValue = 0.20f };
            var strongShortSlow = new SquadAbilityDef { SkillId = "t_slow_top", NamePt = "SlowTop", Kind = SquadAbilityKind.Slow, ManaCost = 10, Cooldown = 1f, Range = 10f, DurationSeconds = 2f, EffectValue = 0.70f };
            var debuffHeroDef = MakeCustomHero("h_debuff", SquadFaction.Expedition, strongSlow, maxHp: 700f, maxMana: 300f, attackRange: 6f);
            debuffHeroDef.Abilities.Add(weakSlow);
            debuffHeroDef.Abilities.Add(strongShortSlow);
            var hero = sim.SpawnHero(debuffHeroDef, new Vec2(20f, 20f));
            var victim = sim.SpawnUnit(SquadCatalog.VoidMelee, SquadFaction.Void, new Vec2(25f, 20f));
            victim.MaxHp = 5000f; victim.Hp = 5000f;

            Assert.AreEqual(SquadCommandResult.Ok, sim.OrderCast(hero, 0, victim.Id, victim.Pos));
            AdvanceSim(sim, 0.2f);
            Assert.AreEqual(0.55f, victim.SlowFactor, 0.01f);
            float timerAfterStrong = victim.SlowTimer;

            // Slow mais fraco e mais longo NAO pode sobrescrever magnitude nem estender timer do mais forte
            Assert.AreEqual(SquadCommandResult.Ok, sim.OrderCast(hero, 1, victim.Id, victim.Pos));
            AdvanceSim(sim, 0.2f);
            Assert.AreEqual(0.55f, victim.SlowFactor, 0.01f);
            Assert.LessOrEqual(victim.SlowTimer, timerAfterStrong + 0.05f);

            // Slow mais forte e mais curto substitui o par inteiro
            Assert.AreEqual(SquadCommandResult.Ok, sim.OrderCast(hero, 2, victim.Id, victim.Pos));
            AdvanceSim(sim, 0.2f);
            Assert.AreEqual(0.70f, victim.SlowFactor, 0.01f);
            Assert.LessOrEqual(victim.SlowTimer, 2.05f);
            Assert.Greater(victim.SlowTimer, 1.5f);
        }

        [Test]
        public void SuicideDetonate_HasExplicitFlags_AndIgnoresHoldAndMove()
        {
            Assert.AreEqual(SquadSuicideEffectFlags.AcidShred, FindCatalogAbility("arc_vol_detonate").SuicideEffects);
            Assert.AreEqual(SquadSuicideEffectFlags.AcidShred, FindCatalogAbility("arc_scg_detonate").SuicideEffects);
            Assert.AreEqual(SquadSuicideEffectFlags.Emp | SquadSuicideEffectFlags.Stun, FindCatalogAbility("anu_spk_detonate").SuicideEffects);
            Assert.AreEqual(SquadSuicideEffectFlags.Emp | SquadSuicideEffectFlags.Stun, FindCatalogAbility("anu_kdz_emp_detonate").SuicideEffects);

            // Hold nao detona
            {
                var sim = CreateOpenSim(64);
                var bomb = sim.SpawnUnit("arc_sw_volatile", SquadFaction.Void, new Vec2(20f, 20f));
                var victim = sim.SpawnUnit(SquadCatalog.ExpMelee, SquadFaction.Expedition, new Vec2(21.1f, 20f));
                victim.MaxHp = 2000f; victim.Hp = 2000f;
                sim.IssueOrder(victim, SquadOrder.Hold());
                sim.IssueOrder(bomb, SquadOrder.Hold());
                AdvanceSim(sim, 0.6f);
                Assert.IsTrue(bomb.Alive, "SuicideDetonate nao deve auto-detonar em Hold.");
            }

            // Move nao detona
            {
                var sim = CreateOpenSim(64);
                var bomb = sim.SpawnUnit("arc_sw_volatile", SquadFaction.Void, new Vec2(20f, 20f));
                var victim = sim.SpawnUnit(SquadCatalog.ExpMelee, SquadFaction.Expedition, new Vec2(21.2f, 20f));
                victim.MaxHp = 2000f; victim.Hp = 2000f;
                sim.IssueOrder(victim, SquadOrder.Hold());
                sim.IssueOrder(bomb, SquadOrder.Move(victim.Pos));
                AdvanceSim(sim, 0.6f);
                Assert.IsTrue(bomb.Alive, "SuicideDetonate nao deve auto-detonar em Move.");
            }

            // AttackMove detona e aplica ArmorShred (AcidShred)
            {
                var sim = CreateOpenSim(64);
                var bomb = sim.SpawnUnit("arc_sw_volatile", SquadFaction.Void, new Vec2(20f, 20f));
                var victim = sim.SpawnUnit(SquadCatalog.ExpMelee, SquadFaction.Expedition, new Vec2(21.3f, 20f));
                victim.MaxHp = 2000f; victim.Hp = 2000f;
                sim.IssueOrder(victim, SquadOrder.Hold());
                sim.IssueOrder(bomb, SquadOrder.AttackMove(victim.Pos));
                AdvanceSim(sim, 1.0f);
                Assert.IsFalse(bomb.Alive, "SuicideDetonate deve detonar ao entrar em contato em AttackMove.");
                Assert.Greater(victim.ArmorShredAmount, 0f, "arc_vol_detonate deve aplicar AcidShred.");
            }
        }

        // ── 6. Patrol, SetRally, AttackMove, Hold, Stop ──────────────────────

        [Test]
        public void Patrol_QueuedOrder_SetsPatrolOriginInBeginOrder_AndBounces()
        {
            var sim = CreateOpenSim(64);
            var u = sim.SpawnUnit(SquadCatalog.ExpMelee, SquadFaction.Expedition, new Vec2(16f, 20f));
            var posA = new Vec2(22f, 20f);
            var posB = new Vec2(28f, 20f);

            sim.IssueOrder(u, SquadOrder.Move(posA));
            sim.IssueOrder(u, SquadOrder.Patrol(posB), queue: true);
            Assert.AreEqual(1, u.Queue.Count);

            // Chega em A (~1.4s) -> BeginOrder deve preencher PatrolOrigin com posA (nao 0,0)
            AdvanceSim(sim, 1.8f);
            Assert.AreEqual(SquadOrderType.Patrol, u.Order.Type);
            Assert.Less(Vec2.Distance(u.Order.PatrolOrigin, posA), 1.5f, "BeginOrder deve capturar PatrolOrigin ao iniciar Patrol enfileirada.");

            // Chega em B (~1.4s adicionais + margem) -> deve inverter (bounce) voltando para posA
            AdvanceSim(sim, 3.0f);
            Assert.AreEqual(SquadOrderType.Patrol, u.Order.Type);
            Assert.Less(Vec2.Distance(u.Order.Point, posA), 1.5f, "Patrol deve fazer bounce voltando ao PatrolOrigin.");
        }

        [Test]
        public void SetRally_CoversAllThreeProductionBranches_StaticAndHeroTarget()
        {
            var sim = CreateOpenSim(96);
            sim.PlaceBuilding(SquadCatalog.ExpMain, SquadFaction.Expedition, new Vec2(20f, 20f), complete: true);
            var barracks = sim.PlaceBuilding(SquadCatalog.ExpBarracks, SquadFaction.Expedition, new Vec2(28f, 20f), complete: true);
            var den = sim.PlaceBuilding(SquadConquestCatalog.ExpMonsterDen, SquadFaction.Expedition, new Vec2(20f, 28f), complete: true);
            var hangar = sim.PlaceBuilding(SquadConquestCatalog.ExpShipHangar, SquadFaction.Expedition, new Vec2(28f, 28f), complete: true);
            var hero = sim.SpawnHero(MakeCustomHero("h_rally", SquadFaction.Expedition, null), new Vec2(35f, 35f));

            // Estatico: DefendBase
            sim.CommandBaseTroopsDefendBase(SquadFaction.Expedition);
            foreach (var b in new[] { barracks, den, hangar })
            {
                Assert.IsTrue(b.HasRally, $"DefendBase deve marcar HasRally em {b.DefId}.");
                Assert.AreEqual(0, b.RallyTargetId);
            }

            // Hero target: FollowHero
            sim.CommandBaseTroopsFollowHero(SquadFaction.Expedition, hero.Id);
            foreach (var b in new[] { barracks, den, hangar })
            {
                Assert.IsTrue(b.HasRally);
                Assert.AreEqual(hero.Id, b.RallyTargetId, $"FollowHero deve apontar RallyTargetId para heroi em {b.DefId}.");
            }

            // IssueOrder direto no edificio (Patrol / Repair / ReturnCargo)
            sim.IssueOrder(barracks, SquadOrder.Patrol(new Vec2(40f, 40f)));
            Assert.AreEqual(new Vec2(40f, 40f), barracks.RallyPoint);
            sim.IssueOrder(den, SquadOrder.Repair(hangar.Id));
            Assert.AreEqual(hangar.Id, den.RallyTargetId);
            sim.IssueOrder(hangar, SquadOrder.Return());
            Assert.IsTrue(hangar.HasRally);
        }

        [Test]
        public void AttackMove_EngagesAndResumes_HoldDoesNotChase_StopClearsQueue()
        {
            // AttackMove engaja e retoma rota
            {
                var sim = CreateOpenSim(96);
                var unit = sim.SpawnUnit(SquadCatalog.ExpMelee, SquadFaction.Expedition, new Vec2(20f, 20f));
                unit.MaxHp = 1000f; unit.Hp = 1000f;
                var blocker = sim.SpawnUnit(SquadCatalog.VoidMelee, SquadFaction.Void, new Vec2(24f, 20f));
                blocker.Hp = 1f;
                var dest = new Vec2(42f, 20f);
                sim.IssueOrder(unit, SquadOrder.AttackMove(dest));
                AdvanceSim(sim, 6.0f);
                Assert.IsFalse(blocker.Alive, "AttackMove deve eliminar inimigo no caminho.");
                Assert.Greater(unit.Pos.X, 30f, "AttackMove deve retomar marcha ao destino apos abater inimigo.");
            }

            // Hold nao persegue inimigo fora do alcance
            {
                var sim = CreateOpenSim(64);
                var holder = sim.SpawnUnit(SquadCatalog.ExpMelee, SquadFaction.Expedition, new Vec2(20f, 20f));
                var farEnemy = sim.SpawnUnit(SquadCatalog.VoidMelee, SquadFaction.Void, new Vec2(27f, 20f));
                sim.IssueOrder(holder, SquadOrder.Hold());
                sim.IssueOrder(farEnemy, SquadOrder.Hold());
                AdvanceSim(sim, 2.5f);
                Assert.Less(Vec2.Distance(holder.Pos, new Vec2(20f, 20f)), 0.8f, "Unidade em Hold nao deve perseguir inimigo fora do alcance.");
            }

            // Stop limpa fila
            {
                var sim = CreateOpenSim(64);
                var u = sim.SpawnUnit(SquadCatalog.ExpMelee, SquadFaction.Expedition, new Vec2(20f, 20f));
                sim.IssueOrder(u, SquadOrder.Move(new Vec2(30f, 20f)));
                sim.IssueOrder(u, SquadOrder.Move(new Vec2(35f, 20f)), queue: true);
                sim.IssueOrder(u, SquadOrder.Move(new Vec2(40f, 20f)), queue: true);
                Assert.AreEqual(2, u.Queue.Count);
                sim.IssueOrder(u, SquadOrder.Stop());
                Assert.AreEqual(0, u.Queue.Count, "Stop deve limpar toda a fila de ordens.");
            }
        }

        // ── 7. CancelProduction & CancelConstruction ─────────────────────────

        [Test]
        public void CancelProduction_RefundsExact100Percent_AndCleansResearch()
        {
            var sim = CreateOpenSim(64);
            var p = sim.Player(SquadFaction.Expedition);
            var barracks = sim.PlaceBuilding(SquadCatalog.ExpBarracks, SquadFaction.Expedition, new Vec2(20f, 20f), complete: true);
            sim.PlaceBuilding(SquadCatalog.ExpMain, SquadFaction.Expedition, new Vec2(12f, 20f), complete: true);
            var forge = sim.PlaceBuilding(SquadCatalog.ExpForge, SquadFaction.Expedition, new Vec2(28f, 20f), complete: true);

            int startMin = p.Minerals;
            int startMet = p.Metals;
            int startOrg = p.Organic;

            Assert.AreEqual(SquadCommandResult.Ok, sim.TryTrain(barracks, SquadCatalog.ExpMelee));
            Assert.AreEqual(SquadCommandResult.Ok, sim.TryResearch(forge, "exp_up_laminas"));
            Assert.IsTrue(p.ResearchInProgress.Contains("exp_up_laminas"));

            // Faccao errada nao cancela
            Assert.IsFalse(sim.CancelProduction(barracks, 0, SquadFaction.Void));
            Assert.AreEqual(1, barracks.Production.Count);

            Assert.IsTrue(sim.CancelProduction(barracks, 0, SquadFaction.Expedition));
            Assert.IsTrue(sim.CancelProduction(forge, 0, SquadFaction.Expedition));
            Assert.AreEqual(startMin, p.Minerals, "CancelProduction deve reembolsar 100% dos cristais.");
            Assert.AreEqual(startMet, p.Metals, "CancelProduction deve reembolsar 100% do metal.");
            Assert.AreEqual(startOrg, p.Organic, "CancelProduction deve reembolsar 100% do organico.");
            Assert.IsFalse(p.ResearchInProgress.Contains("exp_up_laminas"), "CancelProduction deve limpar ResearchInProgress.");
        }

        [Test]
        public void CancelConstruction_ValidatesFaction_RefundsQueued_AndIsPrimaryCitadelSafe()
        {
            var sim = CreateOpenSim(64);
            sim.IsPlanetaryConquestMode = true;
            var p = sim.Player(SquadFaction.Expedition);
            sim.SpawnHero(MakeCustomHero("h_builder", SquadFaction.Expedition, null), new Vec2(16f, 20f));
            var main = sim.PlaceBuilding(SquadCatalog.ExpMain, SquadFaction.Expedition, new Vec2(20f, 20f), complete: false);
            var voidMain = sim.PlaceBuilding(SquadCatalog.VoidMain, SquadFaction.Void, new Vec2(45f, 45f), complete: true);
            Assert.IsTrue(main.IsPrimaryCitadel);
            Assert.IsTrue(voidMain.Alive);

            // Simula item de pesquisa enfileirado para validar limpeza e reembolso integral
            p.ResearchInProgress.Add("exp_up_couraca");
            main.Production.Add(new SquadProductionItem { Id = "exp_up_couraca", IsUpgrade = true, CostMinerals = 120, CostMetals = 60, Total = 20f, Remaining = 20f });

            int minBefore = p.Minerals;
            int metBefore = p.Metals;
            Assert.AreEqual(SquadCommandResult.Invalid, sim.CancelConstruction(main, SquadFaction.Void, 0.75f), "Outra faccao nao pode cancelar construcao.");
            Assert.IsTrue(main.Alive);

            Assert.AreEqual(SquadCommandResult.Ok, sim.CancelConstruction(main, SquadFaction.Expedition, 0.75f));
            int expectedMin = (int)Math.Round(main.Building.CostMinerals * 0.75f) + 120;
            int expectedMet = (int)Math.Round(main.Building.CostMetals * 0.75f) + 60;
            Assert.AreEqual(minBefore + expectedMin, p.Minerals);
            Assert.AreEqual(metBefore + expectedMet, p.Metals);
            Assert.IsFalse(p.ResearchInProgress.Contains("exp_up_couraca"));
            Assert.IsTrue(sim.Events.Any(e => e.Type == SquadEventType.Died && e.SourceId == main.Id && e.Amount == -1));

            // Cancelar cidadela primaria inacabada nao deve decretar derrota nem travar nova cidadela primaria
            AdvanceSim(sim, 1.5f);
            Assert.IsFalse(sim.IsOver, "Cancelar cidadela primaria antes da conclusao nao deve causar derrota instantanea.");
            var secondMain = sim.PlaceBuilding(SquadCatalog.ExpMain, SquadFaction.Expedition, new Vec2(20f, 20f), complete: true);
            Assert.IsTrue(secondMain.IsPrimaryCitadel, "Nova cidadela colocada apos cancelamento deve reassumir IsPrimaryCitadel.");
        }

        // ── 8. Surrender & Mutual-Kill Draw ──────────────────────────────────

        [Test]
        public void Surrender_SetsWinnerAndEmitsEvent_RejectsNeutralAndRepeat()
        {
            var sim = CreateOpenSim(64);
            Assert.IsFalse(sim.Surrender(SquadFaction.Neutral));
            Assert.IsFalse(sim.IsOver);

            Assert.IsTrue(sim.Surrender(SquadFaction.Void));
            Assert.IsTrue(sim.IsOver);
            Assert.AreEqual(SquadFaction.Expedition, sim.Winner);
            Assert.IsTrue(sim.Events.Any(e => e.Type == SquadEventType.Victory && e.Text == "surrender"));
            Assert.IsFalse(sim.Surrender(SquadFaction.Expedition));
        }

        [Test]
        public void MutualKill_OfBothMainBuildings_EndsInDraw()
        {
            var sim = CreateOpenSim(64);
            var expMain = sim.PlaceBuilding(SquadCatalog.ExpMain, SquadFaction.Expedition, new Vec2(20f, 20f), complete: true);
            var voidMain = sim.PlaceBuilding(SquadCatalog.VoidMain, SquadFaction.Void, new Vec2(44f, 44f), complete: true);

            expMain.Hp = 0f;
            voidMain.Hp = 0f;
            AdvanceSim(sim, 1.5f);

            Assert.IsTrue(sim.IsOver);
            Assert.AreEqual(SquadFaction.Neutral, sim.Winner);
            Assert.IsTrue(sim.Events.Any(e => e.Type == SquadEventType.Draw && e.Faction == SquadFaction.Neutral && e.Text == "draw"),
                "Destruicao mutua deve emitir evento de empate (SquadEventType.Draw, Text == \"draw\").");
        }

        // ── 9. Relays (Cosmic block + Upkeep yield) & Fountain (>=3s OOC) ────

        [Test]
        public void Relays_BlockCosmicShips_AndScalePassiveYieldByUpkeep()
        {
            // Cosmic nao captura
            {
                var sim = CreateOpenSim(64);
                var relay = new SquadControlRelay { Id = 1, NamePt = "Rele Teste", Pos = new Vec2(32f, 32f), CaptureRadius = 8.5f };
                sim.Relays.Add(relay);
                var cosmic = sim.SpawnUnit("anu_cosmic_seraph_fighter", SquadFaction.Expedition, new Vec2(32f, 32f));
                Assert.AreEqual(SquadAltitudeLayer.Cosmic, cosmic.EffectiveAltitudeLayer);
                AdvanceSim(sim, 3.0f);
                Assert.AreEqual(SquadFaction.Neutral, relay.Owner);
                Assert.AreEqual(0f, relay.CaptureProgress01, 0.001f);

                // Unidade terrestre captura
                sim.SpawnUnit(SquadCatalog.ExpMelee, SquadFaction.Expedition, new Vec2(32f, 32f));
                AdvanceSim(sim, 7.0f);
                Assert.AreEqual(SquadFaction.Expedition, relay.Owner);
            }

            // Upkeep escala rendimento passivo
            int GainWithSupply(int marineCount)
            {
                var sim = CreateOpenSim(96);
                sim.UpkeepEnabled = true;
                sim.Player(SquadFaction.Expedition).Minerals = 1000;
                sim.Relays.Add(new SquadControlRelay { Id = 1, NamePt = "Rele", Pos = new Vec2(32f, 32f), Owner = SquadFaction.Expedition, CaptureProgress01 = 1f });
                for (int i = 0; i < marineCount; i++)
                    sim.SpawnUnit(SquadCatalog.ExpMelee, SquadFaction.Expedition, new Vec2(10f + (i % 15) * 1.1f, 10f + (i / 15) * 1.1f));
                sim.RecomputeSupply();
                int before = sim.Player(SquadFaction.Expedition).Minerals;
                AdvanceSim(sim, 10.0f);
                return sim.Player(SquadFaction.Expedition).Minerals - before;
            }

            int lowUpkeepGain = GainWithSupply(2);   // <= 50 supply -> 1.0x
            int highUpkeepGain = GainWithSupply(45); // > 80 supply (90) -> 0.4x
            Assert.Greater(lowUpkeepGain, 0);
            Assert.Less(highUpkeepGain, lowUpkeepGain, "Rendimento do rele deve cair sob Upkeep alto.");
            Assert.AreEqual(0.4f, (float)highUpkeepGain / lowUpkeepGain, 0.12f);
        }

        [Test]
        public void Fountain_RequiresOutOfCombatTimer_AtLeast3Seconds()
        {
            var sim = CreateOpenSim(64);
            var main = sim.PlaceBuilding(SquadCatalog.ExpMain, SquadFaction.Expedition, new Vec2(20f, 20f), complete: true);
            var hero = sim.SpawnHero(MakeCustomHero("h_fountain", SquadFaction.Expedition, null, maxHp: 1000f), main.Pos + new Vec2(6f, 0f));
            hero.Hp = 300f;
            hero.LastDamagedAt = sim.Time;

            // Primeiro 1.0s em combate (< 3.0s): sem cura acelerada da fonte
            AdvanceSim(sim, 1.0f);
            float healedInCombat = hero.Hp - 300f;
            Assert.Less(healedInCombat, 15f, "Fonte nao deve curar antes de 3.0s fora de combate.");

            // Passa dos 3.0s e mede 1.0s fora de combate: cura acelerada ativa (>= 55 HP/s para 1000 MaxHp)
            AdvanceSim(sim, 2.2f);
            float hpAtOoc = hero.Hp;
            AdvanceSim(sim, 1.0f);
            float healedAtFountain = hero.Hp - hpAtOoc;
            Assert.Greater(healedAtFountain, 40f, "Fonte deve ativar regeneracao acelerada apos >= 3.0s fora de combate.");
        }

        // ── 10. SquadHeroFactory PortraitPath ────────────────────────────────

        [Test]
        public void SquadHeroFactory_BuildHero_SetsRealPortraitPaths_ForKeyPartyHeroes()
        {
            string[] ids = { "party_lucien", "party_selene", "party_noxian", "party_leader" };
            foreach (string id in ids)
            {
                var def = SquadHeroFactory.BuildHero(id, id, "Vanguarda", SquadFaction.Expedition, false, 2f, 500, 120, 25, 10, 5, 2, "Models/Test");
                Assert.IsFalse(string.IsNullOrWhiteSpace(def.PortraitPath), $"PortraitPath vazio para {id}.");
                Assert.IsTrue(ResourcePngExists(def.PortraitPath), $"PNG de retrato ausente para {id}: {def.PortraitPath}");
            }

            string leaderMale = SquadHeroFactory.ResolveHeroPortraitPath("party_leader", "Vanguarda", leaderIsFemale: false);
            string leaderFemale = SquadHeroFactory.ResolveHeroPortraitPath("party_leader", "Vanguarda", leaderIsFemale: true);
            Assert.IsTrue(ResourcePngExists(leaderMale), $"PNG ausente: {leaderMale}");
            Assert.IsTrue(ResourcePngExists(leaderFemale), $"PNG ausente: {leaderFemale}");
            Assert.AreNotEqual(leaderMale, leaderFemale);
        }

        // ── 11. PlanetConquestManager & StarGalaxySystem ─────────────────────

        [Test]
        public void PlanetConquestManager_AssignsGeneral_AndRejectsSecretAether()
        {
            var galaxy = new StarGalaxySystem();
            var mgr = new PlanetConquestManager();
            var terra = galaxy.GetPlanet("planet_terra_verde");
            var rec = mgr.GetOrCreateRecord(terra);
            Assert.IsFalse(string.IsNullOrWhiteSpace(rec.DefendingArchonGeneralId));
            Assert.IsNotNull(SquadConquestCatalog.GetArchonGeneral(rec.DefendingArchonGeneralId),
                $"General desconhecido atribuido a Terra Nova: {rec.DefendingArchonGeneralId}");

            Assert.IsTrue(SecretPlanetSceneCatalog.TryGetByPlanetId("planet_secret_aether", out var secretSpec));
            Assert.IsFalse(secretSpec.SupportsPlanetaryConquestRts);
            Assert.IsFalse(mgr.MarkOrbitalPhaseCleared("planet_secret_aether", galaxy, out _));
            Assert.IsFalse(mgr.TriggerOrCheckColonySiege("planet_secret_aether", galaxy, out _));
            Assert.IsFalse(SquadPlanetTheaterCatalog.IsConquerablePlanetId("planet_secret_aether"));
        }

        [Test]
        public void StarGalaxySystem_Cosmos17Volcanic_Cosmos19Danger3Rare_TerraVerdeUncleared()
        {
            var galaxy = new StarGalaxySystem();
            var c17 = galaxy.GetPlanetOrSecret("cosmos_planet_17");
            var c19 = galaxy.GetPlanetOrSecret("cosmos_planet_19");
            var terra = galaxy.GetPlanet("planet_terra_verde");

            Assert.IsNotNull(c17);
            Assert.IsNotNull(c19);
            Assert.IsNotNull(terra);

            Assert.AreEqual(PlanetBiome.Volcanic, c17.Biome);
            Assert.AreEqual(3, c19.DangerLevel);
            Assert.AreEqual(PlanetRarity.Rare, c19.Rarity);
            Assert.IsFalse(terra.OrbitalDefenseCleared, "planet_terra_verde deve iniciar com OrbitalDefenseCleared == false.");

            terra.OrbitalDefenseCleared = true;
            galaxy.ResetShipAndOrbitForNewCampaign();
            Assert.IsFalse(terra.OrbitalDefenseCleared, "ResetShipAndOrbitForNewCampaign deve manter planet_terra_verde com orbita nao limpa.");
        }

        // ── 12. ColonySiegeAlert & BarracksAndFleetSystem ────────────────────

        [Test]
        public void ColonySiege_Expiry_Cooldown_DefeatRetention_AndApplyServerState()
        {
            var galaxy = new StarGalaxySystem();
            var mgr = CreateConqueredColonyManager(galaxy, "planet_terra_verde", colonyLevel: 2);
            var t0 = DateTime.UtcNow;

            Assert.IsTrue(mgr.TriggerOrCheckColonySiege("planet_terra_verde", galaxy, t0, 1800, 1800, 2, out var alert));
            Assert.IsFalse(PlanetConquestManager.IsSiegeExpired(alert, t0.AddSeconds(1799)));
            Assert.IsTrue(PlanetConquestManager.IsSiegeExpired(alert, t0.AddSeconds(1801)));

            var expired = mgr.ClearExpiredSieges(t0.AddSeconds(1801));
            CollectionAssert.Contains(expired, "planet_terra_verde");
            Assert.IsNull(mgr.GetActiveSiege("planet_terra_verde"));

            // Expiracao carimba SiegeLastResolvedAtIso (t0+1801), entao reabrir antes de +1800s deve ser bloqueado
            Assert.IsFalse(mgr.TriggerOrCheckColonySiege("planet_terra_verde", galaxy, t0.AddSeconds(2000), 1800, 1800, 2, out _));

            // Reabre cerco apos cooldown e resolve derrota -> mantem colonia + inicia novo cooldown
            Assert.IsTrue(mgr.TriggerOrCheckColonySiege("planet_terra_verde", galaxy, t0.AddSeconds(3700), 1800, 1800, 2, out _));
            Assert.IsTrue(mgr.ResolveColonySiegeDefeat("planet_terra_verde", t0.AddSeconds(3800), out _));
            Assert.IsTrue(mgr.GetRecord("planet_terra_verde").IsConquered, "Derrota em cerco nao pode apagar a colonia.");
            Assert.IsTrue(mgr.IsColonySiegeOnCooldown("planet_terra_verde", t0.AddSeconds(3900), 1800));
            Assert.IsFalse(mgr.IsColonySiegeOnCooldown("planet_terra_verde", t0.AddSeconds(5700), 1800));

            // ApplyServerState
            var fresh = new PlanetConquestManager();
            var snap = new ConquestServerStateSnapshot
            {
                FirstBasePlanetId = "planet_terra_verde",
                TotalConquered = 1,
                Records = new List<ConquestServerRecordSnapshot>
                {
                    new ConquestServerRecordSnapshot
                    {
                        PlanetId = "planet_terra_verde",
                        Stage = (int)PlanetConquestStage.Conquered,
                        OrbitCleared = true,
                        GroundBattleWon = true,
                        MothershipLanded = true,
                        ColonyLevel = 3,
                        ConqueredOrder = 1,
                        SiegeActive = true,
                        SiegeStrength = 3
                    }
                },
                ActiveSieges = new List<ConquestServerSiegeSnapshot>
                {
                    new ConquestServerSiegeSnapshot
                    {
                        PlanetId = "planet_terra_verde",
                        PlanetName = "Terra Nova",
                        SiegeId = "srv_siege_1",
                        Active = true,
                        ColonyLevel = 3,
                        SiegeStrength = 3,
                        StartedAtIso = t0.ToString("O"),
                        ExpiresAtIso = t0.AddHours(1).ToString("O")
                    }
                }
            };
            int applied = fresh.ApplyServerState(snap, galaxy);
            Assert.GreaterOrEqual(applied, 1);
            Assert.AreEqual(3, fresh.GetRecord("planet_terra_verde").ColonyLevel);
            Assert.IsNotNull(fresh.GetActiveSiege("planet_terra_verde"));
            Assert.AreEqual("srv_siege_1", fresh.GetActiveSiege("planet_terra_verde").SiegeId);
        }

        [Test]
        public void BarracksAndFleetSystem_FortificationDefense_AndSiegeMitigation()
        {
            var fp = new BaseFootprintGrid(BaseBuildZone.Expanded);
            fp.AddBuilding(new PlacedBaseBuilding { BuildingId = "anu_spire_tower", OriginX = 0, OriginZ = 0, Width = 1, Depth = 1 });
            fp.AddBuilding(new PlacedBaseBuilding { BuildingId = "anu_defense_turret", OriginX = 2, OriginZ = 0, Width = 1, Depth = 1 });
            fp.AddBuilding(new PlacedBaseBuilding { BuildingId = "anu_gatehouse", OriginX = 4, OriginZ = 0, Width = 1, Depth = 1 });
            fp.AddBuilding(new PlacedBaseBuilding { BuildingId = "anu_wall_straight", OriginX = 6, OriginZ = 0, Width = 1, Depth = 1 });

            Assert.AreEqual(9, BarracksAndFleetSystem.ComputeFortificationDefensePower(fp));
            Assert.AreEqual(0.30f, BarracksAndFleetSystem.ComputeFortificationSiegeMitigation(fp), 0.001f);

            var barracks = new BarracksAndFleetSystem();
            var troops = new List<CombatUnitState>();
            // Colonia sem frota inicial -> somente fortificacoes (9 / 0.30)
            Assert.AreEqual(9, barracks.ComputeColonyDefensePower("planet_ferrum", troops, fp));
            Assert.AreEqual(0.30f, barracks.ComputeColonySiegeMitigation("planet_ferrum", troops, fp), 0.001f);
            // Terra Nova nasce com ProtectingShipsCount = 2 (+2 defesa / +0.08 mitigacao)
            Assert.AreEqual(11, barracks.ComputeColonyDefensePower("planet_terra_verde", troops, fp));
            Assert.AreEqual(0.38f, barracks.ComputeColonySiegeMitigation("planet_terra_verde", troops, fp), 0.001f);

            // Clamp em MaxDefenseSiegeMitigation (0.60f)
            for (int i = 0; i < 8; i++)
                fp.AddBuilding(new PlacedBaseBuilding { BuildingId = "anu_spire_tower", OriginX = -10 + i, OriginZ = 5, Width = 1, Depth = 1 });
            Assert.AreEqual(PlanetConquestManager.MaxDefenseSiegeMitigation,
                barracks.ComputeColonySiegeMitigation("planet_terra_verde", troops, fp), 0.001f);

            // Mitigacao reduz penalidade de cerco
            var galaxy = new StarGalaxySystem();
            var mgr = CreateConqueredColonyManager(galaxy, "planet_terra_verde", colonyLevel: 2);
            mgr.TriggerOrCheckColonySiege("planet_terra_verde", galaxy, out _);
            float rawFactor = mgr.EvaluateColonySiegePenalty("planet_terra_verde", 0f);
            float mitigatedFactor = mgr.EvaluateColonySiegePenalty("planet_terra_verde", 0.30f);
            Assert.Greater(mitigatedFactor, rawFactor, "Mitigacao de fortificacoes deve melhorar o fator de tributos sob cerco.");
        }

        // ── 13. BaseBuildingCatalog, anu_bridge, WorldGrid3D, progress, reveal

        [Test]
        public void BaseBuildingCatalog_14UniqueThumbnails_AndOnlyBridgePlacesOnWater()
        {
            var all14 = BaseBuildingCatalog.All.Concat(BaseBuildingCatalog.ExpandedDefenses).ToList();
            Assert.AreEqual(14, all14.Count, "7 nucleares + 7 defesas expandidas = 14 edificios.");
            var thumbs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var waterCapable = new List<string>();

            foreach (var def in all14)
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(def.ThumbnailResourcePath), $"Thumbnail vazia: {def.Id}");
                Assert.IsTrue(thumbs.Add(def.ThumbnailResourcePath), $"Thumbnail duplicada: {def.ThumbnailResourcePath} ({def.Id})");
                Assert.IsTrue(ResourcePngExists(def.ThumbnailResourcePath), $"PNG de thumbnail ausente: {def.ThumbnailResourcePath}");
                if (def.CanPlaceOnWater) waterCapable.Add(def.Id);
            }

            CollectionAssert.AreEquivalent(new[] { "anu_bridge" }, waterCapable);
        }

        [Test]
        public void AnuBridge_WaterAnchoredPlacement_AndWorldGrid3DMixedLandWaterCommit()
        {
            Assert.IsTrue(BaseBuildingCatalog.TryGet("anu_bridge", out var bridge));
            Assert.IsTrue(BaseBuildingCatalog.TryGet("anu_defense_turret", out var turret));

            var fp = new BaseFootprintGrid(BaseBuildZone.Expanded);
            fp.AddBuilding(new PlacedBaseBuilding { BuildingId = BaseBuildingCatalog.HeadquartersId, OriginX = 0, OriginZ = 0, Width = 3, Depth = 3 });
            // Agua em x=3..10: anu_bridge (3x1) em x=3 toca terra em x=2; em x=6..8 fica cercada por agua (x=5 e x=9)
            for (int x = 3; x <= 10; x++)
                for (int z = -2; z <= 4; z++)
                    fp.MarkWaterGround(x, z);

            var anchored = BasePlacementRules.Evaluate(bridge, 3, 1, 0, fp, colonyFounded: true, canAfford: true);
            Assert.IsTrue(anchored.IsValid, $"anu_bridge ancorada em terra deve ser valida: {anchored.Message}");

            var isolated = BasePlacementRules.Evaluate(bridge, 6, 1, 0, fp, colonyFounded: true, canAfford: true);
            Assert.IsFalse(isolated.IsValid, "anu_bridge isolada no meio da agua deve falhar.");

            var turretOnWater = BasePlacementRules.Evaluate(turret, 3, 1, 0, fp, colonyFounded: true, canAfford: true);
            Assert.IsFalse(turretOnWater.IsValid, "Predio nao-ponte nao deve ser aceito na agua.");

            // WorldGrid3D commit misto terra + agua
            var grid = new WorldGrid3D(seed: 123, PlanetBiome.Temperate);
            grid.GetTile(10, 10).Ground = GroundType.Soil;
            grid.GetTile(11, 10).Ground = GroundType.Water;
            Assert.IsFalse(grid.PlaceStructure("anu_bridge", 10, 10, 2, 1, solid: false, overridesGroundWalkable: false));
            Assert.IsTrue(grid.PlaceStructure("anu_bridge", 10, 10, 2, 1, solid: false, overridesGroundWalkable: true));

            grid.GetTile(13, 10).Ground = GroundType.LavaCrust;
            grid.GetTile(14, 10).Ground = GroundType.Water;
            Assert.IsFalse(grid.PlaceStructure("anu_bridge", 13, 10, 2, 1, solid: false, overridesGroundWalkable: true), "LavaCrust nao pode aceitar ponte.");
        }

        [Test]
        public void ColonyBuildProgress_AndComputeTotalRevealRadiusMeters()
        {
            var fp = new BaseFootprintGrid(BaseBuildZone.Expanded);
            string firstCoreId = BaseBuildingCatalog.Palette()[0].Id;
            fp.AddBuilding(new PlacedBaseBuilding { BuildingId = BaseBuildingCatalog.HeadquartersId, OriginX = 0, OriginZ = 0, Width = 2, Depth = 2 });
            fp.AddBuilding(new PlacedBaseBuilding { BuildingId = firstCoreId, OriginX = -3, OriginZ = 0, Width = 2, Depth = 2 });
            fp.AddBuilding(new PlacedBaseBuilding { BuildingId = "anu_wall_straight", OriginX = 5, OriginZ = 0, Width = 2, Depth = 1 });
            fp.AddBuilding(new PlacedBaseBuilding { BuildingId = "anu_defense_turret", OriginX = 8, OriginZ = 0, Width = 1, Depth = 1 });

            var prog = BaseUpgradeManager.ComputeColonyBuildProgress(fp);
            Assert.AreEqual(6, prog.CoreMax);
            Assert.AreEqual(54, prog.DefensesMax);
            Assert.AreEqual(1, prog.CoreBuilt);
            Assert.AreEqual(2, prog.DefensesBuilt);

            Assert.AreEqual((4 + 3 * 0.5f) * 1.6f, BasePlacementRules.ComputeTotalRevealRadiusMeters(4, 3, 2, 1.6f), 0.001f);
        }

        // ── 14. SquadMapCatalog (26 theaters), AuroraRift, contested, hotkeys

        [Test]
        public void SquadMapCatalog_BuildForPlanet_All26TheaterIds_ZeroNaN_WalkableKeyPoints()
        {
            var specs = new List<SquadPlanetTheaterSpec>();
            specs.AddRange(SquadPlanetTheaterCatalog.GetAllMappedCampaignTheaters());
            specs.AddRange(SquadPlanetTheaterCatalog.GetAllCosmosExtraTheaters());
            specs.Add(SquadPlanetTheaterCatalog.GetForPlanetId("planet_secret_aether"));
            Assert.AreEqual(26, specs.Count, "Esperados 10 campanha + 15 cosmos extra + 1 secreto = 26 teatros.");

            foreach (var spec in specs)
            {
                var layout = SquadMapCatalog.LayoutForTheater(spec);
                var sim = new SquadBattleSim(layout.WidthTiles, layout.HeightTiles, seed: 77);
                sim.FogEnabled = false;
                SquadMapCatalog.BuildForPlanet(sim, spec, Array.Empty<SquadHeroDef>(), voidHero: null, startWithoutPlayerMain: false);

                Assert.Greater(sim.Entities.Count, 0, $"{spec.PlanetId}: sem entidades.");
                foreach (var e in sim.Entities)
                {
                    Assert.IsTrue(IsFinite(e.Pos), $"{spec.PlanetId}: Pos NaN em {e.DefId}");
                    Assert.IsTrue(IsFinite(e.Hp) && IsFinite(e.MaxHp), $"{spec.PlanetId}: HP NaN em {e.DefId}");
                }

                Assert.IsTrue(IsWalkableNear(sim.Grid, layout.ExpeditionStart, 6), $"{spec.PlanetId}: ExpeditionStart bloqueada.");
                Assert.IsTrue(IsWalkableNear(sim.Grid, layout.VoidStart, 6), $"{spec.PlanetId}: VoidStart bloqueada.");
                foreach (var r in sim.Relays)
                    Assert.IsTrue(IsWalkableNear(sim.Grid, r.Pos, 4), $"{spec.PlanetId}: relay {r.Id} bloqueado.");
                foreach (var e in sim.Entities.Where(x => x.IsResource))
                    Assert.IsTrue(IsWalkableNear(sim.Grid, e.Pos, 3), $"{spec.PlanetId}: recurso {e.DefId} sem acesso.");
            }
        }

        [Test]
        public void AuroraRift_MidWaypointsClear_AndCampsSeparated()
        {
            var layout = SquadMapCatalog.AuroraRiftLayout();
            var sim = new SquadBattleSim(layout.WidthTiles, layout.HeightTiles, seed: 42);
            sim.FogEnabled = false;
            SquadMapCatalog.BuildAuroraRift(sim, layout, Array.Empty<SquadHeroDef>(), voidHero: null);

            foreach (var fac in new[] { SquadFaction.Expedition, SquadFaction.Void })
            {
                var wps = SquadLaneWaveSystem.GetWaypoints(layout, SquadLaneId.Mid, fac);
                Assert.GreaterOrEqual(wps.Length, 5);
                for (int i = 0; i < wps.Length - 1; i++)
                {
                    Assert.Greater(DistanceToSegment(new Vec2(48f, 46f), wps[i], wps[i + 1]), 5.0f, $"Mid {fac} colide com rocha (48,46).");
                    Assert.Greater(DistanceToSegment(new Vec2(120f, 122f), wps[i], wps[i + 1]), 5.0f, $"Mid {fac} colide com rocha espelhada.");
                }
            }

            // Todos os pares de acampamentos >= 18m (incluindo camp3 e camp4)
            Assert.GreaterOrEqual(sim.Camps.Count, 10);
            for (int i = 0; i < sim.Camps.Count; i++)
            {
                for (int j = i + 1; j < sim.Camps.Count; j++)
                {
                    float d = Vec2.Distance(sim.Camps[i].Center, sim.Camps[j].Center);
                    Assert.GreaterOrEqual(d, 18.0f, $"Camps muito proximos: {sim.Camps[i].NamePt} vs {sim.Camps[j].NamePt} ({d:0.00}m)");
                }
            }
        }

        [Test]
        public void ConquestContested_ClearsTop2Bot2_AndVoidMet1MirrorsAnuMet1()
        {
            foreach (SquadTheaterLayoutKind kind in Enum.GetValues(typeof(SquadTheaterLayoutKind)))
            {
                var spec = new SquadPlanetTheaterSpec
                {
                    PlanetId = "test_" + kind,
                    PlanetNamePt = kind.ToString(),
                    LayoutKind = kind,
                    Biome = PlanetBiome.Temperate,
                    DangerLevel = 2,
                    Rarity = PlanetRarity.Rare,
                    WidthTiles = 96,
                    HeightTiles = 96
                };
                var layout = SquadMapCatalog.LayoutForTheater(spec);
                var sim = new SquadBattleSim(layout.WidthTiles, layout.HeightTiles, seed: 99);
                sim.FogEnabled = false;
                SquadMapCatalog.BuildForPlanet(sim, spec, Array.Empty<SquadHeroDef>(), voidHero: null, startWithoutPlayerMain: false);

                var top = SquadLaneWaveSystem.GetWaypoints(layout, SquadLaneId.Top, SquadFaction.Expedition);
                var bot = SquadLaneWaveSystem.GetWaypoints(layout, SquadLaneId.Bot, SquadFaction.Expedition);
                foreach (var res in sim.Entities.Where(e => e.IsResource))
                {
                    Assert.GreaterOrEqual(Vec2.Distance(top[2], res.Pos), 14f, $"{kind}: Top[2] muito proximo de recurso {res.Pos}.");
                    Assert.GreaterOrEqual(Vec2.Distance(bot[2], res.Pos), 14f, $"{kind}: Bot[2] muito proximo de recurso {res.Pos}.");
                }

                // Void Met1 espelha ANU Met1: (+3, -19) vs (-3, +19)
                var expMet = sim.Entities.Where(e => e.IsResource && e.ResourceType == PlanetResourceType.Metals && Vec2.Distance(e.Pos, layout.ExpeditionStart) < 25f).ToList();
                var voidMet = sim.Entities.Where(e => e.IsResource && e.ResourceType == PlanetResourceType.Metals && Vec2.Distance(e.Pos, layout.VoidStart) < 25f).ToList();
                Assert.IsTrue(expMet.Any(e => Vec2.Distance(e.Pos - layout.ExpeditionStart, new Vec2(3f, -19f)) < 2.0f), $"{kind}: ANU Met1 ausente em (+3, -19).");
                Assert.IsTrue(voidMet.Any(e => Vec2.Distance(e.Pos - layout.VoidStart, new Vec2(-3f, 19f)) < 2.0f), $"{kind}: Void Met1 nao espelha ANU Met1 (-3, +19).");
            }
        }

        [Test]
        public void CatalogIntegrity_InvBahamut_UniqueHotkeysPerProductionBuilding_AllSummonsCdGeDuration()
        {
            SquadConquestCatalog.EnsureInitialized();

            // inv_bahamut invoca sum_bahamut_drake
            var bahamut = FindCatalogAbility("inv_bahamut");
            Assert.IsNotNull(bahamut);
            Assert.AreEqual(SquadAbilityKind.Summon, bahamut.Kind);
            Assert.AreEqual("sum_bahamut_drake", bahamut.SummonUnitId);
            Assert.IsNotNull(SquadCatalog.Unit("sum_bahamut_drake"));

            // Hotkeys 100% unicas por edificio de producao
            var prodBuildings = SquadCatalog.AllBuildings.Where(b => b.Trains != null && b.Trains.Length > 0).ToList();
            Assert.GreaterOrEqual(prodBuildings.Count, 10);
            foreach (var b in prodBuildings)
            {
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var uid in b.Trains)
                {
                    var u = SquadCatalog.Unit(uid);
                    Assert.IsNotNull(u, $"Unidade ausente em {b.Id}: {uid}");
                    Assert.IsFalse(string.IsNullOrWhiteSpace(u.Hotkey), $"Hotkey vazia em {b.Id}/{uid}.");
                    Assert.IsTrue(seen.Add(u.Hotkey), $"Hotkey duplicada '{u.Hotkey}' em {b.Id} ({uid}).");
                }
            }

            // 4/4 summons oficiais (e qualquer outro Summon do catalogo) com CD >= Dur
            foreach (string id in OfficialSummonAbilityIds)
            {
                var ab = FindCatalogAbility(id);
                Assert.IsNotNull(ab, $"Summon ausente: {id}");
                float dur = SquadBattleSim.GetAbilityDuration(ab, 0f);
                Assert.GreaterOrEqual(ab.Cooldown, dur, $"{id}: Cooldown ({ab.Cooldown}) < Duration ({dur}).");
            }

            foreach (var ab in EnumerateAllCatalogAbilities().Where(a => a.Kind == SquadAbilityKind.Summon))
            {
                float dur = SquadBattleSim.GetAbilityDuration(ab, 0f);
                Assert.GreaterOrEqual(ab.Cooldown, dur, $"{ab.SkillId}: Cooldown ({ab.Cooldown}) < Duration ({dur}).");
            }
        }

        // ── 15. ConquestLocalization (7 langs) ───────────────────────────────

        [Test]
        public void ConquestLocalization_1058PlusKeys_ZeroDuplicates_ZeroEmpty_PlaceholderParity()
        {
            Assert.GreaterOrEqual(ConquestLocalization.KeyCount, 1058);

            // Duplicatas nas fontes
            var seenKeys = new HashSet<string>(StringComparer.Ordinal);
            foreach (string rel in new[]
            {
                "Game/Assets/Scripts/Core/SquadBattle/ConquestLocalization.cs",
                "Game/Assets/Scripts/Core/SquadBattle/ConquestLocalization.Extended.cs"
            })
            {
                string src = ReadRepoFile(rel);
                foreach (Match m in Regex.Matches(src, @"Add\(\s*d\s*,\s*""([^""]+)"""))
                {
                    string key = m.Groups[1].Value;
                    Assert.IsTrue(seenKeys.Add(key), $"Chave duplicada em ConquestLocalization: {key}");
                }
            }

            // Zero celulas vazias, zero icones Unicode proibidos, paridade exata de placeholders {0}/{1}/{2}
            foreach (string key in ConquestLocalization.AllKeys)
            {
                string en = ConquestLocalization.Get(GameLanguage.EN, key);
                var enPlaceholders = ExtractPlaceholders(en);
                foreach (var lang in AllSevenLanguages)
                {
                    string val = ConquestLocalization.Get(lang, key);
                    Assert.IsFalse(string.IsNullOrWhiteSpace(val), $"Valor vazio para {key} ({lang}).");
                    var langPlaceholders = ExtractPlaceholders(val);
                    Assert.IsTrue(enPlaceholders.SetEquals(langPlaceholders),
                        $"Placeholders divergentes em {key} ({lang}): EN=[{string.Join(",", enPlaceholders)}] vs {lang}=[{string.Join(",", langPlaceholders)}]");

                    for (int i = 0; i < val.Length; i++)
                    {
                        int cp = char.ConvertToUtf32(val, i);
                        if (char.IsHighSurrogate(val[i])) i++;
                        Assert.IsFalse(IsForbiddenIconCodePoint(cp), $"Glifo proibido U+{cp:X4} em {key} ({lang}).");
                    }
                }
            }
        }

        [Test]
        public void ConquestLocalization_NoOnOffLeaks_PortalWarningArg_AndStageLabel7x5Matrix()
        {
            foreach (string key in OnOffCheckedKeys)
            {
                foreach (var lang in new[] { GameLanguage.BR, GameLanguage.PT, GameLanguage.FR })
                {
                    string val = ConquestLocalization.Get(lang, key);
                    Assert.IsFalse(Regex.IsMatch(val, @"\b(ON|OFF)\b"), $"Vazamento ON/OFF em {key} ({lang}): '{val}'");
                }
            }

            foreach (var lang in AllSevenLanguages)
            {
                string pattern = ConquestLocalization.Get(lang, "archon.portal_warning");
                StringAssert.Contains("{0}", pattern, $"archon.portal_warning sem {{0}} em {lang}.");
                string formatted = ConquestLocalization.FormatLang(lang, "archon.portal_warning", "", "", 3);
                StringAssert.Contains("3", formatted);
                Assert.IsFalse(formatted.Contains("{0}"));
            }

            var prevLang = LocalizationCatalog.ActiveLanguage;
            try
            {
                var stages = (PlanetConquestStage[])Enum.GetValues(typeof(PlanetConquestStage));
                Assert.AreEqual(5, stages.Length);
                foreach (var stage in stages)
                {
                    LocalizationCatalog.ActiveLanguage = GameLanguage.EN;
                    string enLabel = PlanetConquestManager.GetStageLabel(stage);
                    LocalizationCatalog.ActiveLanguage = GameLanguage.BR;
                    string brLabel = PlanetConquestManager.GetStageLabel(stage);
                    Assert.AreNotEqual(enLabel, brLabel, $"StageLabel EN == BR para {stage}.");

                    foreach (var lang in AllSevenLanguages)
                    {
                        LocalizationCatalog.ActiveLanguage = lang;
                        string label = PlanetConquestManager.GetStageLabel(stage);
                        Assert.IsFalse(string.IsNullOrWhiteSpace(label), $"StageLabel vazio em {lang}/{stage}.");
                    }
                }
            }
            finally
            {
                LocalizationCatalog.ActiveLanguage = prevLang;
            }
        }

        // ── 16. Real Tick incrementa contadores de BuildMatchReport ──────────

        [Test]
        public void RealTick_IncrementsBuildMatchReport_Kills_Losses_CreepsKilled_TroopsTrained()
        {
            var sim = CreateOpenSim(64);
            sim.PlaceBuilding(SquadCatalog.ExpMain, SquadFaction.Expedition, new Vec2(16f, 16f), complete: true);
            var barracks = sim.PlaceBuilding(SquadCatalog.ExpBarracks, SquadFaction.Expedition, new Vec2(22f, 16f), complete: true);
            Assert.AreEqual(SquadCommandResult.Ok, sim.TryTrain(barracks, SquadCatalog.ExpMelee));

            // Treino real via Tick
            AdvanceSim(sim, 25.0f);
            Assert.GreaterOrEqual(sim.TroopsTrained[(int)SquadFaction.Expedition], 1);

            // Creep morto em combate real via Tick
            var killer = sim.SpawnHero(MakeCustomHero("h_killer", SquadFaction.Expedition, null, maxHp: 1200f), new Vec2(36f, 36f));
            var camp = sim.AddCreepCamp("Camp Teste", new Vec2(38f, 36f), "creep_sapo");
            var creep = sim.Get(camp.Members[0]);
            creep.Hp = 1f;
            sim.IssueOrder(killer, SquadOrder.Attack(creep.Id));
            AdvanceSim(sim, 2.0f);
            Assert.GreaterOrEqual(sim.CreepsKilled[(int)SquadFaction.Expedition], 1);
            Assert.GreaterOrEqual(sim.Player(SquadFaction.Expedition).Kills, 1);

            // Perda real via Tick
            var victim = sim.SpawnUnit(SquadCatalog.ExpWorker, SquadFaction.Expedition, new Vec2(50f, 50f));
            victim.Hp = 1f;
            var enemy = sim.SpawnUnit(SquadCatalog.VoidMelee, SquadFaction.Void, new Vec2(51.5f, 50f));
            sim.IssueOrder(enemy, SquadOrder.Attack(victim.Id));
            AdvanceSim(sim, 2.0f);
            Assert.GreaterOrEqual(sim.Player(SquadFaction.Expedition).Losses, 1);

            var report = sim.BuildMatchReport(SquadFaction.Expedition);
            Assert.GreaterOrEqual(report.TroopsTrained, 1);
            Assert.GreaterOrEqual(report.CreepsKilled, 1);
            Assert.GreaterOrEqual(report.Kills, 1);
            Assert.GreaterOrEqual(report.Losses, 1);
        }

        // ── 17. TerraNova Step 1->2 so avanca na conclusao da construcao ─────

        [Test]
        public void TerraNova_Step1To2_DoesNotAdvanceOnFoundation_AdvancesOnCompletion()
        {
            var sim = CreateOpenSim(64);
            sim.IsTerraNovaMode = true;
            sim.TerraNovaTutorial = new TerraNovaRtsTutorialState();
            Assert.AreEqual(TerraNovaTutorialStep.Step1_BuildBase, sim.TerraNovaTutorial.Step);

            var foundation = sim.PlaceBuilding(SquadCatalog.ExpMain, SquadFaction.Expedition, new Vec2(20f, 20f), complete: false);
            Assert.IsTrue(foundation.UnderConstruction);
            Assert.AreEqual(0f, foundation.BuildProgress, 0.001f);
            Assert.AreEqual(TerraNovaTutorialStep.Step1_BuildBase, sim.TerraNovaTutorial.Step,
                "Colocar fundacao 0% NAO pode avancar o tutorial para Step 2.");

            // Avanca parcialmente -> ainda em Step 1
            AdvanceSim(sim, 2.0f);
            Assert.IsTrue(foundation.UnderConstruction);
            Assert.AreEqual(TerraNovaTutorialStep.Step1_BuildBase, sim.TerraNovaTutorial.Step);

            // Conclui construcao -> avanca para Step 2
            AdvanceSim(sim, foundation.Building.BuildSeconds + 2.0f);
            Assert.IsFalse(foundation.UnderConstruction);
            Assert.AreEqual(TerraNovaTutorialStep.Step2_BuildMinersAndGather, sim.TerraNovaTutorial.Step,
                "Concluir a base deve avancar o tutorial para Step 2.");
        }

        // ── 18. SquadAiDirector: hold Void-only + ignore lone scout poke ─────

        [Test]
        public void SquadAiDirector_HoldsVoidWavesOnlyDuringTutorial_AndIgnoresLoneScoutPoke()
        {
            // Parte A: tutorial segura apenas ondas Void (Expedition despacha normalmente)
            {
                var sim = CreateOpenSim(168);
                sim.ActiveMap = SquadMapCatalog.AuroraRiftLayout();
                sim.IsTerraNovaMode = true;
                sim.TerraNovaTutorial = new TerraNovaRtsTutorialState();

                sim.PlaceBuilding(SquadCatalog.ExpMain, SquadFaction.Expedition, sim.ActiveMap.ExpeditionStart, complete: true);
                sim.PlaceBuilding(SquadCatalog.ExpBarracks, SquadFaction.Expedition, sim.ActiveMap.ExpeditionStart + new Vec2(8f, 0f), complete: true);
                sim.PlaceBuilding(SquadCatalog.VoidMain, SquadFaction.Void, sim.ActiveMap.VoidStart, complete: true);
                sim.PlaceBuilding(SquadCatalog.VoidBarracks, SquadFaction.Void, sim.ActiveMap.VoidStart - new Vec2(8f, 0f), complete: true);

                var expP = sim.Player(SquadFaction.Expedition);
                var voidP = sim.Player(SquadFaction.Void);
                expP.WaveConfig.AutoWavesEnabled = true;
                expP.WaveConfig.WaveTimer = 0.05f;
                voidP.WaveConfig.AutoWavesEnabled = true;
                voidP.WaveConfig.WaveTimer = 0.05f;

                SquadLaneWaveSystem.TickWaves(sim, 0.2f);
                Assert.GreaterOrEqual(expP.WaveConfig.WavesDispatched, 1, "Ondas ANU (Expedition) NAO devem ficar pausadas durante o tutorial.");
                Assert.AreEqual(0, voidP.WaveConfig.WavesDispatched, "Ondas Arconde (Void) DEVEM ficar pausadas nos Passos 1-3.");
            }

            // Parte B: poke isolado de um unico batedor longe da base nao puxa o exercito Void
            {
                var sim = CreateOpenSim(168);
                sim.ActiveMap = SquadMapCatalog.AuroraRiftLayout();
                var voidMain = sim.PlaceBuilding(SquadCatalog.VoidMain, SquadFaction.Void, new Vec2(138f, 138f), complete: true);
                var ai = new SquadAiDirector(sim, SquadFaction.Void, SquadAiDifficulty.Normal);

                // Exercito Void proximo da base
                var guard1 = sim.SpawnUnit(SquadCatalog.VoidMelee, SquadFaction.Void, voidMain.Pos + new Vec2(-8f, -8f));
                var guard2 = sim.SpawnUnit(SquadCatalog.VoidRanged, SquadFaction.Void, voidMain.Pos + new Vec2(-10f, -6f));

                // Tropa Void isolada no canto oposto sendo cutucada por um unico batedor inimigo
                var distantTarget = sim.SpawnUnit(SquadCatalog.VoidMelee, SquadFaction.Void, new Vec2(28f, 28f));
                var loneScout = sim.SpawnUnit(SquadCatalog.ExpMelee, SquadFaction.Expedition, new Vec2(29f, 28f));
                sim.Emit(new SquadEvent
                {
                    Type = SquadEventType.Hit,
                    SourceId = loneScout.Id,
                    TargetId = distantTarget.Id,
                    Faction = SquadFaction.Void,
                    Point = distantTarget.Pos,
                    Amount = 5
                });

                ai.Think();
                Assert.IsFalse(guard1.Order.Type == SquadOrderType.AttackMove && Vec2.Distance(guard1.Order.Point, distantTarget.Pos) < 20f,
                    "Poke de batedor isolado do outro lado do mapa nao pode puxar o exercito Void.");
                Assert.IsFalse(guard2.Order.Type == SquadOrderType.AttackMove && Vec2.Distance(guard2.Order.Point, distantTarget.Pos) < 20f,
                    "Poke de batedor isolado do outro lado do mapa nao pode puxar tropas ranged Void.");
            }
        }
    }
}
