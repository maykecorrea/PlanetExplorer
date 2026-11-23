using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.Combat.FFXI
{
    public sealed class SupremeDeityDefinition
    {
        public string ArcanaClassId;
        public string DeityId;
        public string DeityTitle;
        public string ModelAssetName;
        public int BonusAllStats = 25;
        public float BonusWsdPercent = 15f;
        public float BonusMagicBurst2 = 0.15f;
    }

    public sealed class FFXIProgressionState
    {
        public const int MaxCharacterLevel = 99;
        public const int MaxItemLevel = 119;
        public const int MaxClassLevel = 100;
        public const int JobMasterJpThreshold = 2100;
        public const int MaxMasterLevel = 50;

        public int CharacterLevel = 1;       // 1..99
        public int EquippedItemLevel = 1;    // 1..119
        public int EffectiveLevel => Math.Max(CharacterLevel, Math.Min(MaxItemLevel, EquippedItemLevel));

        public string MainArcanaClassId = "sucateiro";
        public string SubArcanaClassId = "bio_alquimista";
        public bool IsLegendaryArchetype;    // Os 9 Lendários NÃO desbloqueiam Suprema Divindade!
        public bool SupremeDeityActive;

        // Nível de cada uma das 22 Classes Arcanas (1..100)
        public readonly Dictionary<string, int> ClassLevels = new Dictionary<string, int>();
        // Job Points investidos por classe (0..2100)
        public readonly Dictionary<string, int> ClassJobPoints = new Dictionary<string, int>();
        // Master Level por classe (0..50, liberado após 2100 JP)
        public readonly Dictionary<string, int> ClassMasterLevels = new Dictionary<string, int>();
        // Classes secretas "Suprema Divindade" desbloqueadas ao atingir Lv. 100
        public readonly HashSet<string> UnlockedSupremeDeities = new HashSet<string>();

        public int GetClassLevel(string classId) =>
            classId != null && ClassLevels.TryGetValue(classId, out int lv) ? lv : 1;

        public int GetJobPoints(string classId) =>
            classId != null && ClassJobPoints.TryGetValue(classId, out int jp) ? jp : 0;

        public int GetMasterLevel(string classId) =>
            classId != null && ClassMasterLevels.TryGetValue(classId, out int ml) ? ml : 0;

        public bool IsJobMaster(string classId) => GetJobPoints(classId) >= JobMasterJpThreshold;

        /// <summary>
        /// Nível efetivo do Subjob: metade do nível principal (até 49) + 1 a cada 5 Master Levels (até 59).
        /// </summary>
        public int GetEffectiveSubjobLevel()
        {
            int baseSub = Math.Min(49, CharacterLevel / 2);
            int ml = GetMasterLevel(MainArcanaClassId);
            int mlBonus = ml / 5; // 0..10 -> leva Subjob de 49 até 59!
            int subCap = GetClassLevel(SubArcanaClassId);
            return Math.Min(subCap, Math.Min(59, baseSub + mlBonus));
        }

        public bool SetClassLevel(string arcanaClassId, int newLevel)
        {
            if (string.IsNullOrEmpty(arcanaClassId)) return false;
            int clamped = Math.Max(1, Math.Min(MaxClassLevel, newLevel));
            ClassLevels[arcanaClassId] = clamped;

            // Regra Oficial: ao alcançar Lv. 100 em uma das 22 Classes Arcanas, libera a Suprema Divindade!
            // Os 9 Arquétipos Lendários NÃO possuem forma Suprema Divindade.
            if (!IsLegendaryArchetype && clamped >= MaxClassLevel && SupremeDeityCatalog.GetByArcanaClass(arcanaClassId) != null)
            {
                UnlockedSupremeDeities.Add(arcanaClassId);
                return true;
            }
            return false;
        }

        public bool AddJobPoints(string arcanaClassId, int amount)
        {
            if (string.IsNullOrEmpty(arcanaClassId) || amount <= 0) return false;
            int cur = GetJobPoints(arcanaClassId);
            ClassJobPoints[arcanaClassId] = Math.Min(JobMasterJpThreshold, cur + amount);
            return IsJobMaster(arcanaClassId);
        }

        public bool AdvanceMasterLevel(string arcanaClassId, int levels = 1)
        {
            if (!IsJobMaster(arcanaClassId) || levels <= 0) return false;
            int cur = GetMasterLevel(arcanaClassId);
            ClassMasterLevels[arcanaClassId] = Math.Min(MaxMasterLevel, cur + levels);
            return true;
        }

        public bool TryActivateSupremeDeity(string arcanaClassId)
        {
            if (IsLegendaryArchetype) return false;
            if (!UnlockedSupremeDeities.Contains(arcanaClassId)) return false;
            MainArcanaClassId = arcanaClassId;
            SupremeDeityActive = true;
            return true;
        }

        /// <summary>Bônus totais de Master Level (+1 stats, +7 HP, +2 MP por ML) + Suprema Divindade ativa.</summary>
        public void GetProgressionBonuses(out int bonusStats, out int bonusHp, out int bonusMp)
        {
            int ml = GetMasterLevel(MainArcanaClassId);
            bonusStats = ml;
            bonusHp = ml * 7;
            bonusMp = ml * 2;

            if (SupremeDeityActive && !IsLegendaryArchetype)
            {
                var deity = SupremeDeityCatalog.GetByArcanaClass(MainArcanaClassId);
                if (deity != null)
                {
                    bonusStats += deity.BonusAllStats;
                    bonusHp += 250;
                    bonusMp += 120;
                }
            }
        }
    }

    /// <summary>
    /// Catálogo das 22 Classes Secretas "Suprema Divindade" (desbloqueadas no Lv. 100 de cada Classe Arcana).
    /// Os 9 Arquétipos Lendários não possuem entrada aqui.
    /// </summary>
    public static class SupremeDeityCatalog
    {
        private static readonly Dictionary<string, SupremeDeityDefinition> _byClass = new Dictionary<string, SupremeDeityDefinition>();

        static SupremeDeityCatalog()
        {
            Register("sucateiro", "deity_00_sucateiro", "Soberano do Lixo Estelar");
            Register("bio_alquimista", "deity_01_bio_alquimista", "Arquiteto da Gênese Viva");
            Register("luminar", "deity_02_luminar", "Serafim do Éter Puro");
            Register("terraformador", "deity_03_terraformador", "Titã do Núcleo Planetário");
            Register("vanguarda", "deity_04_vanguarda", "Bastião Imortal do Sol");
            Register("emissario", "deity_05_emissario", "Voz do Conselho Cósmico");
            Register("sintetizador", "deity_06_sintetizador", "Maestro das Esferas");
            Register("lancador_orbital", "deity_07_lancador_orbital", "Cometa Soberano");
            Register("cibermonge", "deity_08_cibermonge", "Punho da Singularidade");
            Register("psionico", "deity_09_psionico", "Olho do Infinito");
            Register("cronomante_estelar", "deity_10_cronomante_estelar", "Senhor dos Éons");
            Register("ronin_cristal", "deity_11_ronin_cristal", "Shogun do Prisma Eterno");
            Register("saqueador", "deity_12_saqueador", "Fantasma da Fenda");
            Register("cavaleiro_vazio", "deity_13_cavaleiro_vazio", "Imperador da Entropia");
            Register("oraculo_quantico", "deity_14_oraculo_quantico", "Mente do Algoritmo Divino");
            Register("arcanista_plasma", "deity_15_arcanista_plasma", "Soberano da Supernova");
            Register("atirador_fotons", "deity_16_atirador_fotons", "Olho do Horizonte");
            Register("tecela_neon", "deity_17_tecela_neon", "Musa da Aurora Cósmica");
            Register("espectro_fase", "deity_18_espectro_fase", "Eclipse Absoluto");
            Register("invocador_cosmico", "deity_19_invocador_cosmico", "Criador de Constelações");
            Register("holografico", "deity_20_holografico", "Espelho do Multiverso");
            Register("nucleo_primordial", "deity_21_nucleo_primordial", "Origem de Todas as Estrelas");
        }

        private static void Register(string classId, string deityId, string title)
        {
            _byClass[classId] = new SupremeDeityDefinition
            {
                ArcanaClassId = classId,
                DeityId = deityId,
                DeityTitle = title,
                ModelAssetName = deityId + ".glb"
            };
        }

        public static SupremeDeityDefinition GetByArcanaClass(string arcanaClassId) =>
            arcanaClassId != null && _byClass.TryGetValue(arcanaClassId, out var d) ? d : null;

        public static IReadOnlyCollection<SupremeDeityDefinition> All => _byClass.Values;
    }
}
