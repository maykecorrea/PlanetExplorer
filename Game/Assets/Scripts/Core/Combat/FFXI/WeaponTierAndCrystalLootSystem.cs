using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.Combat.FFXI
{
    public sealed class ClassWeaponDefinition
    {
        public string WeaponId;
        public string OwnerClassOrHeroId;
        public string Name;
        public bool IsLegendaryUniqueTier;
        public string UniqueSkillId;
        public int BaseDamage = 40;
    }

    public sealed class WeaponEvolutionState
    {
        public const int MaxWeaponLevel = 100;
        public const int MaxWeaponTier = 5;

        public string WeaponId;
        public string OwnerClassOrHeroId;
        public bool IsLegendaryUniqueTier;
        public int Level = 1; // 1..100
        public int Tier = 1;  // 1..5 (ou 0/Único se IsLegendaryUniqueTier)

        public static int GetTierForLevel(int level)
        {
            if (level >= 81) return 5;
            if (level >= 61) return 4;
            if (level >= 41) return 3;
            if (level >= 21) return 2;
            return 1;
        }

        /// <summary>
        /// Multiplicador de dificuldade em Pó de Cristal por Tier:
        /// - Até Tier 2: tranquilo (1.0x)
        /// - Tier 3: +150% mais difícil (2.5x)
        /// - Tier 4: +250% mais difícil (3.5x)
        /// - Tier 5: +500% mais difícil (6.0x)
        /// </summary>
        public static float GetTierDifficultyMultiplier(int targetTier)
        {
            switch (targetTier)
            {
                case 1: return 1.0f;
                case 2: return 1.0f;
                case 3: return 2.5f; // +150%
                case 4: return 3.5f; // +250%
                case 5: return 6.0f; // +500%
                default: return 1.0f;
            }
        }

        /// <summary>Custo em Pó de Cristal para subir 1 nível (de Level para Level+1).</summary>
        public int GetCrystalDustCostForNextLevel()
        {
            if (IsLegendaryUniqueTier || Level >= MaxWeaponLevel) return 0;
            int nextLevel = Level + 1;
            int targetTier = GetTierForLevel(nextLevel);
            bool isTierBreakthrough = (nextLevel == 21 || nextLevel == 41 || nextLevel == 61 || nextLevel == 81);

            float baseCost = 10f + (Level * 2.5f);
            float tierMult = GetTierDifficultyMultiplier(targetTier);
            float breakthroughBonus = isTierBreakthrough ? 120f * tierMult : 0f;
            return (int)Math.Ceiling(baseCost * tierMult + breakthroughBonus);
        }

        public bool TryUpgradeOneLevel(ref int availableCrystalDust, out int dustSpent)
        {
            dustSpent = 0;
            if (IsLegendaryUniqueTier || Level >= MaxWeaponLevel) return false;

            int cost = GetCrystalDustCostForNextLevel();
            if (availableCrystalDust < cost) return false;

            availableCrystalDust -= cost;
            dustSpent = cost;
            Level++;
            Tier = GetTierForLevel(Level);
            return true;
        }

        public int ComputeEffectiveWeaponDamage(int baseDamage)
        {
            if (IsLegendaryUniqueTier)
                return baseDamage + 260;
            return baseDamage + (Level * 2) + ((Tier - 1) * 35);
        }
    }

    public sealed class CrystalDropPayload
    {
        public string FallenUnitId;
        public string FallenName;
        public bool WasLegendaryHero;
        public string LegendaryWeaponId;
        public string LegendaryUniqueSkillId;
        public List<string> RegularLootItemIds = new List<string>();
    }

    public sealed class BattleEndRewards
    {
        public int CrystalDustEarned;
        public int GoldEarned;
        public int MetalsEarned;
        public int OrganicEarned;
        public int MineralsEarned;
        public List<string> CollectedLootItems = new List<string>();
        public List<string> InheritedLegendaryWeapons = new List<string>();
        public List<string> InheritedLegendaryPowers = new List<string>();
    }

    /// <summary>
    /// Catálogo de Armas Únicas (22 Classes Arcanas com 5 Tiers/100 Níveis + 9 Lendários de Tier Único)
    /// e Processador de Recompensas de Batalha (Pó de Cristal, Moedas, Loots de Cristal e Herança Lendária).
    /// </summary>
    public static class WeaponTierAndCrystalLootSystem
    {
        private static readonly Dictionary<string, ClassWeaponDefinition> _weaponsByOwner =
            new Dictionary<string, ClassWeaponDefinition>();

        static WeaponTierAndCrystalLootSystem()
        {
            // 22 Armas Únicas das Classes Arcanas (evoluem Tier 1..5 / Nível 1..100)
            string[][] arcanaWeapons =
            {
                new[] { "sucateiro", "wpn_class_sucateiro", "Chave-Sabre do Sucateiro", "ws_savage_blade" },
                new[] { "bio_alquimista", "wpn_class_bio_alquimista", "Injetor Etéreo", "ws_cataclysm" },
                new[] { "luminar", "wpn_class_luminar", "Cajado da Aurora", "ws_cataclysm" },
                new[] { "terraformador", "wpn_class_terraformador", "Machado Telúrico", "ws_void_torcleaver" },
                new[] { "vanguarda", "wpn_class_vanguarda", "Lâmina da Muralha", "ws_savage_blade" },
                new[] { "emissario", "wpn_class_emissario", "Pistola Harmônica", "ws_leaden_salute" },
                new[] { "sintetizador", "wpn_class_sintetizador", "Harpa de Fótons", "ws_cataclysm" },
                new[] { "lancador_orbital", "wpn_class_lancador_orbital", "Lança Orbital", "ws_savage_blade" },
                new[] { "cibermonge", "wpn_class_cibermonge", "Manoplas Cinéticas", "ws_blade_shun" },
                new[] { "psionico", "wpn_class_psionico", "Bastão Psiônico", "ws_cataclysm" },
                new[] { "cronomante_estelar", "wpn_class_cronomante", "Astrolábio Temporal", "ws_cataclysm" },
                new[] { "ronin_cristal", "wpn_class_ronin_cristal", "Katana de Prisma", "ws_savage_blade" },
                new[] { "saqueador", "wpn_class_saqueador", "Adagas de Fenda", "ws_blade_shun" },
                new[] { "cavaleiro_vazio", "wpn_class_cavaleiro_vazio", "Espada Longa do Vazio", "ws_void_torcleaver" },
                new[] { "oraculo_quantico", "wpn_class_oraculo_quantico", "Grimório Quântico", "ws_cataclysm" },
                new[] { "arcanista_plasma", "wpn_class_arcanista_plasma", "Cetro de Supernova", "ws_cataclysm" },
                new[] { "atirador_fotons", "wpn_class_atirador_fotons", "Arco de Fótons", "ws_photon_apex" },
                new[] { "tecela_neon", "wpn_class_tecela_neon", "Fitas Cinéticas", "ws_blade_shun" },
                new[] { "espectro_fase", "wpn_class_espectro_fase", "Lâminas Gêmeas de Fase", "ws_blade_shun" },
                new[] { "invocador_cosmico", "wpn_class_invocador_cosmico", "Báculo das Constelações", "ws_cataclysm" },
                new[] { "holografico", "wpn_class_holografico", "Orbe Espelhado", "ws_cataclysm" },
                new[] { "nucleo_primordial", "wpn_class_nucleo_primordial", "Relíquia Primordial", "ws_savage_blade" }
            };
            foreach (var row in arcanaWeapons)
            {
                _weaponsByOwner[row[0]] = new ClassWeaponDefinition
                {
                    OwnerClassOrHeroId = row[0],
                    WeaponId = row[1],
                    Name = row[2],
                    UniqueSkillId = row[3],
                    IsLegendaryUniqueTier = false,
                    BaseDamage = 42
                };
            }

            // 9 Armas Únicas dos Heróis Lendários (Tier Único — herdáveis via Cristal!)
            string[][] legendaryWeapons =
            {
                new[] { "paladina_solar", "wpn_leg_paladina_solar", "Excalibur Solar", "skill_leg_supernova_sagrada" },
                new[] { "grao_arquiteto_lamina", "wpn_leg_grao_arquiteto", "Lâmina do Arquiteto Supremo", "skill_leg_arte_suprema" },
                new[] { "engenheiro_balistico", "wpn_leg_engenheiro", "Rifle Gravitacional Singular", "skill_leg_tiro_cirurgico" },
                new[] { "inquisidor_psionico", "wpn_leg_inquisidor", "Espada Neural do Inquisidor", "skill_leg_lamina_neural" },
                new[] { "hibrida_draconica", "wpn_leg_hibrida", "Garras do Dragão Estelar", "skill_leg_sopro_cosmico" },
                new[] { "quebradora_sistemas", "wpn_leg_quebradora", "Desmontadora Divina", "skill_leg_corte_desmontador" },
                new[] { "mercenario_dimensional", "wpn_leg_mercenario", "Espada Buster Dimensional", "skill_leg_onicorte" },
                new[] { "gemeos_anomalia", "wpn_leg_gemeos", "Orbes da Anomalia", "skill_leg_tempestade_anomalia" },
                new[] { "corsario_estelar", "wpn_leg_corsario", "Carabina do Corsário", "skill_leg_pirataria_espacial" }
            };
            foreach (var row in legendaryWeapons)
            {
                _weaponsByOwner[row[0]] = new ClassWeaponDefinition
                {
                    OwnerClassOrHeroId = row[0],
                    WeaponId = row[1],
                    Name = row[2],
                    UniqueSkillId = row[3],
                    IsLegendaryUniqueTier = true,
                    BaseDamage = 110
                };
            }
        }

        public static ClassWeaponDefinition GetWeaponForOwner(string ownerId) =>
            ownerId != null && _weaponsByOwner.TryGetValue(ownerId, out var w) ? w : null;

        public static WeaponEvolutionState CreateStarterWeaponForClass(string ownerId)
        {
            var def = GetWeaponForOwner(ownerId);
            bool isLeg = def != null && def.IsLegendaryUniqueTier;
            return new WeaponEvolutionState
            {
                WeaponId = def != null ? def.WeaponId : "wpn_default",
                OwnerClassOrHeroId = ownerId,
                IsLegendaryUniqueTier = isLeg,
                Level = isLeg ? 100 : 1,
                Tier = isLeg ? 0 : 1 // 0 = Tier Único Lendário; 1..5 = Tiers das Classes
            };
        }

        /// <summary>
        /// Processa as 4 recompensas oficiais de fim de batalha:
        /// 1º Pó de Cristal | 2º Moedas &amp; Recursos | 3º Loots de Cristal | 4º Herança de Cristal Lendário.
        /// </summary>
        public static BattleEndRewards ResolveBattleRewards(
            int enemyDangerLevel,
            int defeatedEnemiesCount,
            IList<CrystalDropPayload> collectedCrystals,
            bool collectorIsArcanaJobClass,
            HashSet<string> collectorUnlockedPowers,
            List<string> collectorOwnedWeapons)
        {
            int mult = Math.Max(1, enemyDangerLevel) * Math.Max(1, defeatedEnemiesCount);
            var rewards = new BattleEndRewards
            {
                CrystalDustEarned = 18 * mult,
                GoldEarned = 45 * mult,
                MetalsEarned = 3 * mult,
                OrganicEarned = 3 * mult,
                MineralsEarned = 3 * mult
            };

            if (collectedCrystals != null)
            {
                foreach (var crystal in collectedCrystals)
                {
                    if (crystal.RegularLootItemIds != null)
                        rewards.CollectedLootItems.AddRange(crystal.RegularLootItemIds);

                    // Regra 4º: Herói Lendário que virou Cristal transfere sua Arma Única + Habilidade Única!
                    if (crystal.WasLegendaryHero && !string.IsNullOrEmpty(crystal.LegendaryWeaponId))
                    {
                        rewards.InheritedLegendaryWeapons.Add(crystal.LegendaryWeaponId);
                        if (collectorOwnedWeapons != null && !collectorOwnedWeapons.Contains(crystal.LegendaryWeaponId))
                            collectorOwnedWeapons.Add(crystal.LegendaryWeaponId);

                        // Se quem pegou for Job Class (22 Classes Arcanas), adiciona o poder único permanentemente!
                        if (collectorIsArcanaJobClass && !string.IsNullOrEmpty(crystal.LegendaryUniqueSkillId))
                        {
                            rewards.InheritedLegendaryPowers.Add(crystal.LegendaryUniqueSkillId);
                            collectorUnlockedPowers?.Add(crystal.LegendaryUniqueSkillId);
                        }
                    }
                }
            }

            return rewards;
        }
    }
}
