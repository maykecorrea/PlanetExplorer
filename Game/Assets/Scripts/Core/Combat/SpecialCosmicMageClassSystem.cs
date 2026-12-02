using System;
using System.Collections.Generic;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Core.Combat
{
    /// <summary>
    /// Classe Especial Secreta: "Arconte do Éter" (`arconte_eter`) — Mago Espiritual-Cósmico-Científico.
    /// Desbloqueada pelo Planeta Secreto revelado ao reunir os 5 pedaços do Mapa Cósmico (evento de 5% em Baús).
    ///
    /// - Passiva 1 (Sintonia Vital Planetária): integra a força vital do planeta atual, concedendo +35% de
    ///   resistência natural aos elementos do ambiente onde o personagem está.
    /// - Passiva 2 / Aura (Presságio): todos os monstros próximos no mapa (raio 11,5 m) recebem continuamente
    ///   o debuff "Presságio", reduzindo Defesa Física (-25%) e Defesa Mágica (-25%) (-15% em Chefes).
    /// - 3 Magias de Ataque em Grupo (AoE):
    ///   1) `eter_campo_gravidade` — 1 de Chão (GroundTarget · CD 14s)
    ///   2) `eter_corrente_astral` — 1ª de Chain (ricocheteia em até 5 alvos · CD 16s)
    ///   3) `eter_cadeia_entropia` — 2ª de Chain (ricocheteia em até 6 alvos + Presságio · CD 24s)
    /// - 1 Magia Suprema Single-Target (Mata-Monstro & Boss):
    ///   4) `eter_meteoro_dual` — Meteoro de Luz e Escuridão sobre 1 inimigo marcado (CD EXATO: 300s = 5 minutos).
    /// </summary>
    public static class SpecialCosmicMageClassSystem
    {
        public const string ClassId = "arconte_eter";
        public const string ClassDisplayNamePt = "Arconte do Éter";
        public const string ClassDisplayNameEn = "Aether Archon";

        public const string SkillGroundId = "eter_campo_gravidade";
        public const string SkillChain1Id = "eter_corrente_astral";
        public const string SkillChain2Id = "eter_cadeia_entropia";
        public const string SkillMeteorUltId = "eter_meteoro_dual";

        public const float MeteorUltimateCooldownSeconds = 300f; // 5 minutos exatos
        public const float GroundSkillCooldownSeconds = 14f;
        public const float Chain1CooldownSeconds = 16f;
        public const float Chain2CooldownSeconds = 24f;

        public const float PlanetaryResistanceBonusFraction = 0.35f; // +35% resistência natural ao ambiente atual
        public const float PressagioAuraRadiusMeters = 11.5f;
        public const float PressagioRefreshSeconds = 4.5f;
        public const float PressagioPhysicalDefMultiplier = 0.75f; // -25% DEF física
        public const float PressagioMagicDefMultiplier = 0.75f;    // -25% DEF mágica
        public const float PressagioBossDefMultiplier = 0.85f;     // -15% DEF física e mágica em Boss

        public static bool IsSpecialCosmicMage(CombatUnitState unit)
        {
            if (unit == null) return false;
            return IsSpecialCosmicMageClassId(unit.ArcanaClassId);
        }

        public static bool IsSpecialCosmicMageClassId(string classId)
        {
            return !string.IsNullOrEmpty(classId)
                && string.Equals(classId.Trim(), ClassId, StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsDualMeteorSkill(string skillId)
        {
            return !string.IsNullOrEmpty(skillId)
                && string.Equals(skillId, SkillMeteorUltId, StringComparison.OrdinalIgnoreCase);
        }

        public static ArcanaClassDefinition BuildClassDefinition()
        {
            return new ArcanaClassDefinition
            {
                Id = ClassId,
                Name = ClassDisplayNamePt,
                BaseJobName = "Cosmic Spiritual Scientist",
                ArcanaNumber = 22,
                ArcanaTitle = "Mago Espiritual-Científico do Universo",
                MappedCoreJob = JobType.VoidChronomancer,
                CosmicOrigin = "Ordem secreta que unificou espiritualidade cósmica e física quântica: sua alma respira com o planeta atual, impõe Presságio aos inimigos próximos e convoca o Meteoro de Luz e Escuridão.",
                AllowedEquipment = new[] { "Cajados Estelares", "Bastões de Ressonância", "Módulos Orbitais", "Manto de Éter", "Diademas Estelares", "Acessório" },
                VisualStyle3D = "Aura científico-espiritual de constelações douradas e geometria quântica índigo orbitando o corpo com halo planetário sob os pés.",
                CommandSetName = "Ciência Espiritual Cósmica",
                BaseMove = 4,
                BaseJump = 2,
                ReactionSkills = new[] { "Sintonia Vital Planetária (+35% resistência natural ao ambiente do planeta atual)" },
                SupportSkills = new[] { "Aura de Presságio (monstros próximos sofrem Presságio: -25% DEF Física e -25% DEF Mágica)" },
                MovementSkills = new[] { "Passo de Ressonância Quântica" },
                ActiveSkills = new List<ArcanaSkillEntry>
                {
                    new ArcanaSkillEntry
                    {
                        Id = SkillGroundId,
                        Name = "Campo de Ressonância Terrestre",
                        Mechanics = "Magia de chão em área: abre uma mandala científico-espiritual no solo que bombardeia o grupo inimigo com pulsos cósmicos e aplica Slow. (CD 14s)",
                        Vfx3D = "Mandala quântica dourado-ciano se abre no chão e dispara pilares de ressonância vital.",
                        MpCost = 16,
                        RangeMax = 6,
                        Element = ElementType.Cosmic,
                        InflictsStatus = StatusEffectType.Slow,
                        RequiredLevel = 1,
                        CooldownSeconds = GroundSkillCooldownSeconds
                    },
                    new ArcanaSkillEntry
                    {
                        Id = SkillChain1Id,
                        Name = "Corrente Astral",
                        Mechanics = "Magia em cadeia: disparo espiritual-quântico que ricocheteia em até 5 alvos próximos em corrente cósmica de alta voltagem. (CD 16s)",
                        Vfx3D = "Arcos de fótons espirituais saltam entre até 5 inimigos conectando runas geométricas no ar.",
                        MpCost = 18,
                        RangeMax = 6,
                        Element = ElementType.Lightning,
                        InflictsStatus = StatusEffectType.None,
                        RequiredLevel = 5,
                        CooldownSeconds = Chain1CooldownSeconds
                    },
                    new ArcanaSkillEntry
                    {
                        Id = SkillChain2Id,
                        Name = "Cadeia de Entropia Harmônica",
                        Mechanics = "Magia em cadeia avançada: dispara feixe de dualidade que ricocheteia em até 6 alvos próximos, aplica Presságio (-25% DEF Física/Mágica) e causa +25% dano em alvos já sob Presságio. (CD 24s)",
                        Vfx3D = "Corrente dupla de luz solar e antimatéria violeta salta entre até 6 inimigos marcando Presságio.",
                        MpCost = 24,
                        RangeMax = 7,
                        Element = ElementType.Cosmic,
                        InflictsStatus = StatusEffectType.Pressagio,
                        RequiredLevel = 15,
                        CooldownSeconds = Chain2CooldownSeconds
                    },
                    new ArcanaSkillEntry
                    {
                        Id = SkillMeteorUltId,
                        Name = "Meteoro de Luz e Escuridão",
                        Mechanics = "Magia Suprema de alvo único (Mata-Monstro & Boss): invoca um meteoro colossal de Luz e Escuridão diretamente sobre 1 único inimigo marcado, causando dano cataclísmico. Recarga de 5 minutos (300s).",
                        Vfx3D = "Fenda celestial se abre acima do alvo marcado e arremessa um meteoro bipartido em ouro radiante e abismo violeta.",
                        MpCost = 45,
                        RangeMax = 8,
                        Element = ElementType.Cosmic,
                        InflictsStatus = StatusEffectType.Pressagio,
                        RequiredLevel = 25,
                        CooldownSeconds = MeteorUltimateCooldownSeconds
                    }
                }
            };
        }

        public static ArcanaProfessionProfile BuildProfessionProfile()
        {
            return new ArcanaProfessionProfile
            {
                ClassId = ClassId,
                Group = ArcanaProfessionGroup.Equilibrio,
                UnlockTier = 5,
                RoleTitlePt = "MAGO CÓSMICO-CIENTÍFICO (SECRETA)",
                PillarSubtitlePt = "SINTONIA DO UNIVERSO",
                DefaultMaxHp = 224,
                DefaultMaxMp = 160,
                DefaultAtk = 24,
                DefaultMag = 62,
                DefaultDef = 28,
                DefaultSpeed = 18,
                RadarAttack = 98,
                RadarDefense = 82,
                RadarMobility = 76,
                RadarControl = 96,
                RadarEnergy = 100,
                RadarDifficulty = 95
            };
        }

        public static List<SkillDefinition> BuildJobCatalogSkills()
        {
            return new List<SkillDefinition>
            {
                new SkillDefinition
                {
                    Id = SkillGroundId,
                    Name = "Campo de Ressonância Terrestre",
                    Description = "Magia de chão em área: mandala científico-espiritual que causa dano cósmico em grupo e aplica Slow. (CD 14s)",
                    OwnerJob = JobType.VoidChronomancer,
                    JpCost = 80,
                    MpCost = 16,
                    RangeMin = 1,
                    RangeMax = 6,
                    Shape = TargetShape.Diamond,
                    AoeRadius = 2,
                    IsMagical = true,
                    Element = ElementType.Cosmic,
                    PowerMultiplier = 1.65f,
                    InflictsStatus = StatusEffectType.Slow,
                    StatusDuration = 8f,
                    CooldownSeconds = GroundSkillCooldownSeconds
                },
                new SkillDefinition
                {
                    Id = SkillChain1Id,
                    Name = "Corrente Astral",
                    Description = "Magia em cadeia: ricocheteia em até 5 alvos próximos com descarga espiritual-quântica. (CD 16s)",
                    OwnerJob = JobType.VoidChronomancer,
                    JpCost = 110,
                    MpCost = 18,
                    RangeMin = 1,
                    RangeMax = 6,
                    Shape = TargetShape.Single,
                    AoeRadius = 0,
                    IsMagical = true,
                    Element = ElementType.Lightning,
                    PowerMultiplier = 1.72f,
                    InflictsStatus = StatusEffectType.None,
                    StatusDuration = 0f,
                    CooldownSeconds = Chain1CooldownSeconds
                },
                new SkillDefinition
                {
                    Id = SkillChain2Id,
                    Name = "Cadeia de Entropia Harmônica",
                    Description = "Magia em cadeia avançada: ricocheteia em até 6 alvos próximos aplicando Presságio (-25% DEF Física/Mágica). (CD 24s)",
                    OwnerJob = JobType.VoidChronomancer,
                    JpCost = 160,
                    MpCost = 24,
                    RangeMin = 1,
                    RangeMax = 7,
                    Shape = TargetShape.Single,
                    AoeRadius = 0,
                    IsMagical = true,
                    Element = ElementType.Cosmic,
                    PowerMultiplier = 1.95f,
                    InflictsStatus = StatusEffectType.Pressagio,
                    StatusDuration = 12f,
                    CooldownSeconds = Chain2CooldownSeconds
                },
                new SkillDefinition
                {
                    Id = SkillMeteorUltId,
                    Name = "Meteoro de Luz e Escuridão",
                    Description = "Magia Suprema de alvo único: arremessa um meteoro de Luz e Escuridão sobre 1 inimigo marcado. (CD 5m / 300s)",
                    OwnerJob = JobType.VoidChronomancer,
                    JpCost = 320,
                    MpCost = 45,
                    RangeMin = 1,
                    RangeMax = 8,
                    Shape = TargetShape.Single,
                    AoeRadius = 0,
                    IsMagical = true,
                    Element = ElementType.Cosmic,
                    PowerMultiplier = 5.20f,
                    InflictsStatus = StatusEffectType.Pressagio,
                    StatusDuration = 16f,
                    CooldownSeconds = MeteorUltimateCooldownSeconds
                }
            };
        }

        /// <summary>
        /// Passiva 1 — Sintonia Vital Planetária:
        /// Resolve quais elementos naturais correspondem ao ambiente do planeta atual.
        /// </summary>
        public static ElementType[] GetPlanetaryEnvironmentElements(string planetId, PlanetBiome biome)
        {
            string pid = (planetId ?? "").ToLowerInvariant();
            if (pid.Contains("khardun") || pid.Contains("pyro") || pid.Contains("vulc"))
                return new[] { ElementType.Fire, ElementType.Earth };
            if (pid.Contains("ocean") || pid.Contains("vael") || pid.Contains("aqua"))
                return new[] { ElementType.Water, ElementType.Ice };
            if (pid.Contains("ferrum") || pid.Contains("tox"))
                return new[] { ElementType.Fire, ElementType.Lightning };
            if (pid.Contains("vyr") || pid.Contains("selva"))
                return new[] { ElementType.Earth, ElementType.Wind };
            if (pid.Contains("no_zero") || pid.Contains("miragem") || pid.Contains("cristal"))
                return new[] { ElementType.Lightning, ElementType.Cosmic };
            if (pid.Contains("eclipse") || pid.Contains("anu") || pid.Contains("fenda") || pid.Contains("omega"))
                return new[] { ElementType.Light, ElementType.Dark, ElementType.Cosmic };

            switch (biome)
            {
                case PlanetBiome.Volcanic:    return new[] { ElementType.Fire, ElementType.Earth };
                case PlanetBiome.Oceanic:     return new[] { ElementType.Water, ElementType.Ice };
                case PlanetBiome.Crystalline: return new[] { ElementType.Lightning, ElementType.Cosmic };
                case PlanetBiome.Arid:        return new[] { ElementType.Fire, ElementType.Wind };
                case PlanetBiome.Temperate:
                default:                      return new[] { ElementType.Earth, ElementType.Wind };
            }
        }

        /// <summary>
        /// Retorna o bônus de resistência natural (0.35 = -35% dano recebido) quando a unidade é Arconte do Éter
        /// e o dano recebido pertence ao ambiente do planeta atual.
        /// </summary>
        public static float GetPlanetaryResistanceBonus(
            CombatUnitState unit,
            ElementType incomingElement,
            string planetId,
            PlanetBiome biome)
        {
            if (!IsSpecialCosmicMage(unit)) return 0f;
            var envElements = GetPlanetaryEnvironmentElements(planetId, biome);
            for (int i = 0; i < envElements.Length; i++)
            {
                if (envElements[i] == incomingElement)
                    return PlanetaryResistanceBonusFraction;
            }
            return 0f;
        }

        /// <summary>Multiplicador de dano recebido após aplicar a Sintonia Vital Planetária (0.65 se resistido, 1.0 caso contrário).</summary>
        public static float ComputePlanetaryIncomingDamageMultiplier(
            CombatUnitState unit,
            ElementType incomingElement,
            string planetId,
            PlanetBiome biome)
        {
            float bonus = GetPlanetaryResistanceBonus(unit, incomingElement, planetId, biome);
            return Math.Max(0.25f, 1f - bonus);
        }

        public static string DescribePlanetaryAttunementPt(string planetId, PlanetBiome biome)
        {
            var els = GetPlanetaryEnvironmentElements(planetId, biome);
            var names = new string[els.Length];
            for (int i = 0; i < els.Length; i++)
                names[i] = els[i].ToString();
            return $"Sintonia Vital Planetária (+{(int)Math.Round(PlanetaryResistanceBonusFraction * 100f)}% resistência a {string.Join(" / ", names)})";
        }
    }
}
