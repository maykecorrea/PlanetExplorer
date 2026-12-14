using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Core.Monsters
{
    public enum MonsterBehaviorType
    {
        Aggressive = 0,
        Flanker = 1,
        Artillery = 2,
        Support = 3
    }

    public enum SporeMutationTrait
    {
        None = 0,
        ArmoredShell = 1,
        WingedJump = 2,
        ThermalSkin = 3,
        ToxicGlands = 4
    }

    public class LootEntry
    {
        public string ItemId;
        public float Chance; // 0..1
        public int MinQty = 1;
        public int MaxQty = 1;
    }

    public class MonsterSpeciesDefinition
    {
        public string SpeciesId;
        public string Name;
        public PlanetBiome NativeBiome;
        public MonsterBehaviorType Behavior;
        public int BaseHp;
        public int BaseAtk;
        public int BaseMag;
        public int BaseDef;
        public int BaseSpeed;
        public string SignatureSkillId;
        public string UniqueSpeciesSkillId; // 1 habilidade única característica da própria espécie (drop raro da ossada)
        public string RemainsName;          // Ossada respectiva a este tipo de monstro
        public ElementType StrongElement;   // Vantagem única ligada ao habitat (-30% dano recebido)
        public ElementType WeakElement;     // Desvantagem única ligada ao habitat (+45% dano recebido)
        public string AdvantageDescription;
        public string DisadvantageDescription;
        public List<LootEntry> LootTable;
    }

    public class MonsterAIDecision
    {
        public TileCoord Destination;
        public string SkillId;
        public TileCoord TargetCoord;
    }

    public static class MonsterCatalog
    {
        public static readonly Dictionary<string, MonsterSpeciesDefinition> Species =
            new Dictionary<string, MonsterSpeciesDefinition>
            {
                ["slime_sprout"] = new MonsterSpeciesDefinition
                {
                    SpeciesId = "slime_sprout",
                    Name = "Slime Broto",
                    NativeBiome = PlanetBiome.Temperate,
                    Behavior = MonsterBehaviorType.Aggressive,
                    BaseHp = 70,
                    BaseAtk = 14,
                    BaseMag = 10,
                    BaseDef = 6,
                    BaseSpeed = 9,
                    SignatureSkillId = "skill_basic_strike",
                    UniqueSpeciesSkillId = "skill_species_acid_gel",
                    RemainsName = "Ossada Gelatinosa de Slime Broto",
                    StrongElement = ElementType.Water,
                    WeakElement = ElementType.Fire,
                    AdvantageDescription = "Habitat Temperado: +20% atributos na floresta e resistência a Água/Veneno.",
                    DisadvantageDescription = "Corpo úmido: recebe +45% de dano de Fogo e perde 15% atributos fora do habitat.",
                    LootTable = new List<LootEntry>
                    {
                        new LootEntry { ItemId = "drop_slime", Chance = 0.85f, MinQty = 1, MaxQty = 2 },
                        new LootEntry { ItemId = "pot_heal", Chance = 0.45f, MinQty = 1, MaxQty = 1 },
                        new LootEntry { ItemId = "seed_turnip", Chance = 0.35f, MinQty = 1, MaxQty = 1 }
                    }
                },
                ["crystal_crab"] = new MonsterSpeciesDefinition
                {
                    SpeciesId = "crystal_crab",
                    Name = "Caranguejo-Cristal",
                    NativeBiome = PlanetBiome.Crystalline,
                    Behavior = MonsterBehaviorType.Flanker,
                    BaseHp = 95,
                    BaseAtk = 19,
                    BaseMag = 12,
                    BaseDef = 11,
                    BaseSpeed = 11,
                    SignatureSkillId = "skill_shield_bash",
                    UniqueSpeciesSkillId = "skill_species_prism_shard",
                    RemainsName = "Ossada Cristalina de Caranguejo-Cristal",
                    StrongElement = ElementType.Cosmic,
                    WeakElement = ElementType.Lightning,
                    AdvantageDescription = "Habitat Cristalino: +20% atributos e carapaça refrata magia Cósmica (-30% dano).",
                    DisadvantageDescription = "Condutor mineral: vulnerável a Raio (+45% dano) e lento fora de cavernas de cristal.",
                    LootTable = new List<LootEntry>
                    {
                        new LootEntry { ItemId = "ore_crystal", Chance = 0.70f, MinQty = 1, MaxQty = 2 },
                        new LootEntry { ItemId = "pot_heal", Chance = 0.40f, MinQty = 1, MaxQty = 1 },
                        new LootEntry { ItemId = "drop_slime", Chance = 0.50f, MinQty = 1, MaxQty = 1 }
                    }
                },
                ["magma_stalker"] = new MonsterSpeciesDefinition
                {
                    SpeciesId = "magma_stalker",
                    Name = "Predador Magma",
                    NativeBiome = PlanetBiome.Volcanic,
                    Behavior = MonsterBehaviorType.Artillery,
                    BaseHp = 88,
                    BaseAtk = 15,
                    BaseMag = 21,
                    BaseDef = 8,
                    BaseSpeed = 11,
                    SignatureSkillId = "skill_flare_burst",
                    UniqueSpeciesSkillId = "skill_species_magma_eruption",
                    RemainsName = "Ossada Vulcânica de Predador Magma",
                    StrongElement = ElementType.Fire,
                    WeakElement = ElementType.Water,
                    AdvantageDescription = "Habitat Vulcânico: +20% atributos na lava e pele ignífuga (-30% dano de Fogo).",
                    DisadvantageDescription = "Resfriamento térmico: recebe +45% de dano de Água e perde vigor fora do vulcão.",
                    LootTable = new List<LootEntry>
                    {
                        new LootEntry { ItemId = "drop_magma", Chance = 0.80f, MinQty = 1, MaxQty = 2 },
                        new LootEntry { ItemId = "pot_ct", Chance = 0.35f, MinQty = 1, MaxQty = 1 },
                        new LootEntry { ItemId = "seed_solarpepper", Chance = 0.30f, MinQty = 1, MaxQty = 1 }
                    }
                },
                ["tide_weaver"] = new MonsterSpeciesDefinition
                {
                    SpeciesId = "tide_weaver",
                    Name = "Tecelão das Marés",
                    NativeBiome = PlanetBiome.Oceanic,
                    Behavior = MonsterBehaviorType.Support,
                    BaseHp = 82,
                    BaseAtk = 11,
                    BaseMag = 19,
                    BaseDef = 8,
                    BaseSpeed = 10,
                    SignatureSkillId = "skill_first_aid",
                    UniqueSpeciesSkillId = "skill_species_tidal_surge",
                    RemainsName = "Ossada Coralina de Tecelão das Marés",
                    StrongElement = ElementType.Water,
                    WeakElement = ElementType.Lightning,
                    AdvantageDescription = "Habitat Oceânico: +20% atributos na água e resistência a ataques de Água.",
                    DisadvantageDescription = "Choque condutor: recebe +45% de dano de Raio e sofre em climas áridos.",
                    LootTable = new List<LootEntry>
                    {
                        new LootEntry { ItemId = "pot_heal", Chance = 0.50f, MinQty = 1, MaxQty = 1 },
                        new LootEntry { ItemId = "seed_moonwheat", Chance = 0.45f, MinQty = 1, MaxQty = 1 },
                        new LootEntry { ItemId = "drop_slime", Chance = 0.75f, MinQty = 1, MaxQty = 2 }
                    }
                },
                ["void_beetle"] = new MonsterSpeciesDefinition
                {
                    SpeciesId = "void_beetle",
                    Name = "Besouro do Vazio",
                    NativeBiome = PlanetBiome.Arid,
                    Behavior = MonsterBehaviorType.Flanker,
                    BaseHp = 135,
                    BaseAtk = 24,
                    BaseMag = 18,
                    BaseDef = 13,
                    BaseSpeed = 12,
                    SignatureSkillId = "skill_volt_chain",
                    UniqueSpeciesSkillId = "skill_species_void_rift",
                    RemainsName = "Ossada Quitinizada de Besouro do Vazio",
                    StrongElement = ElementType.Lightning,
                    WeakElement = ElementType.Cosmic,
                    AdvantageDescription = "Habitat Árido: +20% atributos no deserto e carapaça isolante (-30% dano de Raio).",
                    DisadvantageDescription = "Instabilidade dimensional: recebe +45% de dano Cósmico e perde precisão fora do deserto.",
                    LootTable = new List<LootEntry>
                    {
                        new LootEntry { ItemId = "drop_void", Chance = 0.75f, MinQty = 1, MaxQty = 1 },
                        new LootEntry { ItemId = "pot_ct", Chance = 0.40f, MinQty = 1, MaxQty = 1 },
                        new LootEntry { ItemId = "ore_meteor", Chance = 0.40f, MinQty = 1, MaxQty = 1 }
                    }
                },
                ["monster_mechanical_dragon"] = new MonsterSpeciesDefinition
                {
                    SpeciesId = "monster_mechanical_dragon",
                    Name = "Hidra Mecânica de ANU",
                    NativeBiome = PlanetBiome.Volcanic,
                    Behavior = MonsterBehaviorType.Aggressive,
                    BaseHp = 420,
                    BaseAtk = 38,
                    BaseMag = 32,
                    BaseDef = 22,
                    BaseSpeed = 11,
                    SignatureSkillId = "arc_fire",
                    UniqueSpeciesSkillId = "arc_flare",
                    RemainsName = "Núcleo Relojoeiro de Hidra de ANU",
                    StrongElement = ElementType.Fire,
                    WeakElement = ElementType.Ice,
                    AdvantageDescription = "Chassi de Latão Térmico (4 Cabeças): -30% dano de Fogo e retalia ataques nas costas com Spike Flail.",
                    DisadvantageDescription = "Engrenagens sensíveis a choque criogênico: recebe +45% de dano de Gelo.",
                    LootTable = new List<LootEntry>
                    {
                        new LootEntry { ItemId = "ore_meteor", Chance = 0.90f, MinQty = 2, MaxQty = 3 },
                        new LootEntry { ItemId = "drop_magma", Chance = 0.85f, MinQty = 1, MaxQty = 2 },
                        new LootEntry { ItemId = "pot_ct", Chance = 0.65f, MinQty = 1, MaxQty = 2 }
                    }
                },
                ["monster_abyssal_paladin"] = new MonsterSpeciesDefinition
                {
                    SpeciesId = "monster_abyssal_paladin",
                    Name = "Paladino Abissal Alado",
                    NativeBiome = PlanetBiome.Crystalline,
                    Behavior = MonsterBehaviorType.Flanker,
                    BaseHp = 240,
                    BaseAtk = 30,
                    BaseMag = 18,
                    BaseDef = 24,
                    BaseSpeed = 13,
                    SignatureSkillId = "mon_aura",
                    UniqueSpeciesSkillId = "arc_death",
                    RemainsName = "Carapaça Alada de Paladino Abissal",
                    StrongElement = ElementType.Dark,
                    WeakElement = ElementType.Light,
                    AdvantageDescription = "Carapaça Frontal Osso-Titânio (-28% dano físico frontal) e salto alado direto em platôs.",
                    DisadvantageDescription = "Vulnerável a ataques pelas costas/flanco e recebe +45% de dano de Luz.",
                    LootTable = new List<LootEntry>
                    {
                        new LootEntry { ItemId = "ore_crystal", Chance = 0.80f, MinQty = 1, MaxQty = 2 },
                        new LootEntry { ItemId = "drop_void", Chance = 0.65f, MinQty = 1, MaxQty = 2 },
                        new LootEntry { ItemId = "pot_heal", Chance = 0.50f, MinQty = 1, MaxQty = 2 }
                    }
                },
                ["monster_abyssal_eye"] = new MonsterSpeciesDefinition
                {
                    SpeciesId = "monster_abyssal_eye",
                    Name = "Olho Abissal Flutuante",
                    NativeBiome = PlanetBiome.Arid,
                    Behavior = MonsterBehaviorType.Artillery,
                    BaseHp = 165,
                    BaseAtk = 16,
                    BaseMag = 34,
                    BaseDef = 14,
                    BaseSpeed = 14,
                    SignatureSkillId = "arc_thun",
                    UniqueSpeciesSkillId = "ora_stasis_prison",
                    RemainsName = "Íris Ígnea de Olho Abissal",
                    StrongElement = ElementType.Earth,
                    WeakElement = ElementType.Wind,
                    AdvantageDescription = "Levitação permanente (Float +1m, imune a Terra), Olhar Petrificante frontal e Piscar Dimensional para Platô Alto.",
                    DisadvantageDescription = "Corpo etéreo frágil: recebe +45% de dano de Ar e baixo HP se cercado.",
                    LootTable = new List<LootEntry>
                    {
                        new LootEntry { ItemId = "drop_void", Chance = 0.85f, MinQty = 1, MaxQty = 2 },
                        new LootEntry { ItemId = "pot_ct", Chance = 0.55f, MinQty = 1, MaxQty = 1 },
                        new LootEntry { ItemId = "ore_crystal", Chance = 0.45f, MinQty = 1, MaxQty = 1 }
                    }
                }
            };

        static MonsterCatalog()
        {
            SyncCodexSpecies();
        }

        public static void SyncCodexSpecies()
        {
            MonsterBestiaryCodex.EnsureInitialized();
            foreach (var entry in MonsterBestiaryCodex.AllMonsters)
            {
                if (Species.ContainsKey(entry.SpeciesId))
                    continue;

                int tierMult = Math.Max(1, (int)entry.Tier);
                int bossBoost = entry.IsBoss ? 2 : 1;
                var loot = new List<LootEntry>();
                if (entry.Drops != null)
                {
                    foreach (var d in entry.Drops)
                        loot.Add(new LootEntry { ItemId = d.ItemId, Chance = d.DropChance, MinQty = d.MinQty, MaxQty = d.MaxQty });
                }

                Species[entry.SpeciesId] = new MonsterSpeciesDefinition
                {
                    SpeciesId = entry.SpeciesId,
                    Name = entry.Name,
                    NativeBiome = entry.Biome,
                    Behavior = entry.Behavior,
                    BaseHp = (75 + entry.MinLevel * 4 + tierMult * 22) * bossBoost,
                    BaseAtk = 12 + entry.MinLevel / 2 + tierMult * 5,
                    BaseMag = 12 + entry.MinLevel / 2 + tierMult * 5,
                    BaseDef = 7 + entry.MinLevel / 3 + tierMult * 3,
                    BaseSpeed = 9 + tierMult,
                    SignatureSkillId = entry.Behavior == MonsterBehaviorType.Artillery ? "skill_flare_burst" :
                                       (entry.Behavior == MonsterBehaviorType.Support ? "skill_first_aid" : "skill_shield_bash"),
                    UniqueSpeciesSkillId = "skill_species_void_rift",
                    RemainsName = $"Ossada de {entry.Name}",
                    StrongElement = entry.StrongElement,
                    WeakElement = entry.WeakElement,
                    AdvantageDescription = $"Habitat {entry.PlanetDisplayName}: resistência elemental a {ElementDisplayNames.Pt(entry.StrongElement)}.",
                    DisadvantageDescription = $"Vulnerabilidade elemental: recebe +45% de dano de {ElementDisplayNames.Pt(entry.WeakElement)}.",
                    LootTable = loot
                };
            }
        }

        public static CombatUnitState SpawnMonster(
            string unitId,
            string speciesId,
            int level,
            TileCoord spawnPos,
            SporeMutationTrait mutation = SporeMutationTrait.None,
            PlanetBiome? currentBiome = null)
        {
            var def = Species[speciesId];
            int scale = Math.Max(0, level - 1);

            var unit = new CombatUnitState
            {
                UnitId = unitId,
                Name = mutation == SporeMutationTrait.None ? def.Name : $"{def.Name} [{mutation}]",
                IsPlayerTeam = false,
                MonsterSpeciesId = speciesId,
                OriginKind = TroopOriginKind.SporeMutant,
                ActiveJob = def.Behavior == MonsterBehaviorType.Artillery ? JobType.BioMage :
                            def.Behavior == MonsterBehaviorType.Flanker ? JobType.StarRanger : JobType.Vanguard,
                Level = level,
                BaseMaxHp = Math.Max(1, (int)Math.Round((def.BaseHp + scale * 15) * CombatEarlyGameBalanceSystem.GlobalMonsterHpMultiplier)),
                BaseMaxMp = 60,
                BaseAtk = def.BaseAtk + scale * 3,
                BaseMag = def.BaseMag + scale * 3,
                BaseDef = Math.Max(1, (int)Math.Round((def.BaseDef + scale * 2) * CombatEarlyGameBalanceSystem.GlobalMonsterDefMultiplier)),
                BaseSpeed = def.BaseSpeed + scale / 2,
                Position = spawnPos,
                UnlockedSkillIds = new List<string> { "skill_basic_strike", def.SignatureSkillId, def.UniqueSpeciesSkillId }
            };

            // Adaptação evolutiva inspirada em Spore
            if (mutation == SporeMutationTrait.ArmoredShell) unit.BonusFlatDef += 5;
            else if (mutation == SporeMutationTrait.WingedJump) unit.BonusJump += 2;
            else if (mutation == SporeMutationTrait.ThermalSkin) unit.BonusFlatMag += 4;
            else if (mutation == SporeMutationTrait.ToxicGlands) unit.BonusFlatAtk += 4;

            // Vantagem/Desvantagem única correlacionada ao habitat em que vive
            if (currentBiome.HasValue)
            {
                if (currentBiome.Value == def.NativeBiome)
                {
                    unit.BaseAtk = (int)Math.Round(unit.BaseAtk * 1.20f);
                    unit.BaseMag = (int)Math.Round(unit.BaseMag * 1.20f);
                    unit.BaseDef = (int)Math.Round(unit.BaseDef * 1.20f);
                    unit.BaseSpeed += 1;
                }
                else
                {
                    unit.BaseAtk = Math.Max(4, (int)Math.Round(unit.BaseAtk * 0.85f));
                    unit.BaseMag = Math.Max(4, (int)Math.Round(unit.BaseMag * 0.85f));
                    unit.BaseDef = Math.Max(2, (int)Math.Round(unit.BaseDef * 0.85f));
                }
            }

            unit.CurrentHp = unit.MaxHp;
            unit.CurrentMp = unit.MaxMp;
            return unit;
        }

        public static float GetElementalMultiplierForSpecies(string speciesId, ElementType attackElement)
        {
            if (string.IsNullOrEmpty(speciesId) || !Species.TryGetValue(speciesId, out var def))
                return 1.0f;
            if (attackElement == def.WeakElement) return 1.45f;   // Desvantagem única do habitat
            if (attackElement == def.StrongElement) return 0.70f; // Vantagem única do habitat
            return 1.0f;
        }

        public static List<(string itemId, int quantity)> RollLoot(string speciesId, Random rng, float luckMultiplier = 1.0f, int monsterLevel = 0, MonsterCombatRank? rank = null)
        {
            var drops = new List<(string, int)>();
            if (string.IsNullOrEmpty(speciesId)) return drops;

            var codexDrops = MonsterBestiaryCodex.RollMonsterDrops(speciesId, rng, luckMultiplier, monsterLevel, rank);
            if (codexDrops.Count > 0 || MonsterBestiaryCodex.GetMonster(speciesId) != null)
            {
                for (int i = 0; i < codexDrops.Count; i++)
                    drops.Add((codexDrops[i].ItemId, codexDrops[i].Quantity));
                return drops;
            }

            if (!Species.TryGetValue(speciesId, out var def) || def.LootTable == null)
                return drops;

            foreach (var entry in def.LootTable)
            {
                if (rng.NextDouble() <= Math.Min(1.0, entry.Chance * luckMultiplier))
                {
                    int qty = rng.Next(entry.MinQty, entry.MaxQty + 1);
                    drops.Add((entry.ItemId, qty));
                }
            }
            return drops;
        }
    }

    /// <summary>
    /// Utility AI para monstros no combate tático: avalia elevação, flanco/costas e suporte a aliados.
    /// </summary>
    public static class MonsterTacticalAI
    {
        public static MonsterAIDecision DecideAction(CombatUnitState monster, TacticalCombatEngine combat)
        {
            var species = !string.IsNullOrEmpty(monster.MonsterSpeciesId) &&
                          MonsterCatalog.Species.TryGetValue(monster.MonsterSpeciesId, out var s)
                ? s
                : MonsterCatalog.Species["slime_sprout"];

            var reachable = combat.GetReachableTiles(monster);
            if (reachable.Count == 0) reachable.Add(monster.Position);

            // Se um monstro aliado caiu, qualquer monstro com MP suficiente tenta revivê-lo dentro dos 3 rounds!
            if (monster.CurrentMp >= 8)
            {
                CombatUnitState downedAlly = null;
                foreach (var u in combat.Units)
                {
                    if (!u.IsPlayerTeam && u.CanBeRevived)
                    {
                        downedAlly = u;
                        break;
                    }
                }
                if (downedAlly != null)
                {
                    var revSkill = JobCatalog.GetSkill("skill_revive_spark") ?? JobCatalog.GetSkill("skill_first_aid");
                    TileCoord bestRevTile = monster.Position;
                    int bestRevDist = int.MaxValue;
                    foreach (var pos in reachable)
                    {
                        int d = pos.ManhattanDistance(downedAlly.Position);
                        if (d <= revSkill.RangeMax && d < bestRevDist)
                        {
                            bestRevTile = pos;
                            bestRevDist = d;
                        }
                    }
                    if (bestRevTile.ManhattanDistance(downedAlly.Position) <= revSkill.RangeMax)
                    {
                        return new MonsterAIDecision
                        {
                            Destination = bestRevTile,
                            SkillId = revSkill.Id,
                            TargetCoord = downedAlly.Position
                        };
                    }
                }
            }

            // Suporte cura aliado ferido quando possível
            if (species.Behavior == MonsterBehaviorType.Support && monster.CurrentMp >= 8)
            {
                CombatUnitState hurtAlly = null;
                foreach (var u in combat.Units)
                {
                    if (!u.IsPlayerTeam && u.IsAlive && u.CurrentHp < u.MaxHp * 0.65f)
                    {
                        hurtAlly = u;
                        break;
                    }
                }
                if (hurtAlly != null)
                {
                    var healSkill = JobCatalog.GetSkill("skill_first_aid");
                    TileCoord bestTile = monster.Position;
                    int bestDist = int.MaxValue;
                    foreach (var pos in reachable)
                    {
                        int d = pos.ManhattanDistance(hurtAlly.Position);
                        if (d <= healSkill.RangeMax && d < bestDist)
                        {
                            bestTile = pos;
                            bestDist = d;
                        }
                    }
                    if (bestTile.ManhattanDistance(hurtAlly.Position) <= healSkill.RangeMax)
                    {
                        return new MonsterAIDecision
                        {
                            Destination = bestTile,
                            SkillId = healSkill.Id,
                            TargetCoord = hurtAlly.Position
                        };
                    }
                }
            }

            // Escolhe melhor skill ofensiva disponível (para monstros usa SignatureSkill; para rivais PvP usa a melhor skill desbloqueada)
            string chosenSkillId = species.SignatureSkillId;
            if (string.IsNullOrEmpty(monster.MonsterSpeciesId) && monster.UnlockedSkillIds.Count > 1)
            {
                for (int i = monster.UnlockedSkillIds.Count - 1; i >= 0; i--)
                {
                    var cand = JobCatalog.GetSkill(monster.UnlockedSkillIds[i]);
                    if (cand != null && cand.Kind == SkillKind.Active && !cand.IsHeal && monster.CurrentMp >= cand.MpCost)
                    {
                        chosenSkillId = cand.Id;
                        break;
                    }
                }
            }
            var skill = JobCatalog.GetSkill(chosenSkillId);
            if (skill == null || skill.IsHeal || monster.CurrentMp < skill.MpCost)
            {
                chosenSkillId = "skill_basic_strike";
                skill = JobCatalog.GetSkill(chosenSkillId);
            }

            float bestScore = float.NegativeInfinity;
            TileCoord bestDest = monster.Position;
            TileCoord bestTarget = monster.Position;
            bool foundDirectAttack = false;

            foreach (var candidatePos in reachable)
            {
                int posHeight = combat.Grid.PeekTile(candidatePos.X, candidatePos.Z).Height;
                int maxR = skill.RangeMax + ((skill.RangeMax >= 3 && posHeight >= 2) ? 1 : 0);

                foreach (var enemy in combat.Units)
                {
                    if (!enemy.IsPlayerTeam || !enemy.IsAlive) continue;

                    int dist = candidatePos.ManhattanDistance(enemy.Position);
                    if (dist >= skill.RangeMin && dist <= maxR)
                    {
                        foundDirectAttack = true;
                        var arc = WorldMath.ComputeAttackArc(candidatePos, enemy.Position, enemy.Facing);
                        int enemyH = combat.Grid.PeekTile(enemy.Position.X, enemy.Position.Z).Height;

                        float score = 100f;
                        score += (posHeight - enemyH) * 14f;
                        score += arc == RelativeArc.Back ? 35f : arc == RelativeArc.Flank ? 18f : 0f;
                        score += (1f - (float)enemy.CurrentHp / enemy.MaxHp) * 30f;

                        if (species.Behavior == MonsterBehaviorType.Artillery)
                            score += dist * 5f + posHeight * 8f;

                        if (score > bestScore)
                        {
                            bestScore = score;
                            bestDest = candidatePos;
                            bestTarget = enemy.Position;
                        }
                    }
                }
            }

            if (foundDirectAttack)
            {
                return new MonsterAIDecision
                {
                    Destination = bestDest,
                    SkillId = chosenSkillId,
                    TargetCoord = bestTarget
                };
            }

            // Se ninguém estiver ao alcance ainda, aproxima-se do jogador mais próximo
            CombatUnitState closestPlayer = null;
            int minPlayerDist = int.MaxValue;
            foreach (var u in combat.Units)
            {
                if (!u.IsPlayerTeam || !u.IsAlive) continue;
                int d = monster.Position.ManhattanDistance(u.Position);
                if (d < minPlayerDist)
                {
                    minPlayerDist = d;
                    closestPlayer = u;
                }
            }

            if (closestPlayer != null)
            {
                int bestMoveDist = int.MaxValue;
                foreach (var pos in reachable)
                {
                    int d = pos.ManhattanDistance(closestPlayer.Position);
                    if (d < bestMoveDist)
                    {
                        bestMoveDist = d;
                        bestDest = pos;
                    }
                }
            }

            return new MonsterAIDecision
            {
                Destination = bestDest,
                SkillId = null,
                TargetCoord = bestDest
            };
        }
    }
}
