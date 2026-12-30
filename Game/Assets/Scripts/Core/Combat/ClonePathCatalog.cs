using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.Combat
{
    /// <summary>
    /// Os 3 Caminhos Cósmicos exclusivos da Raiz de Habilidades do Personagem Principal (Avatar Clone).
    /// Escolhidos na Criação de Avatar (início do jogo) e travados permanentemente em <see cref="CombatUnitState.BaseLineageId"/>,
    /// coexistindo com qualquer uma das 22 Classes Arcanas na árvore dual.
    /// </summary>
    public enum CloneOriginPath
    {
        Sun = 0,
        Void = 1,
        Eternal = 2
    }

    public sealed class ClonePathSkillSpec
    {
        public string SkillId;
        public string PathId;
        public CloneOriginPath Path;
        public string TitlePt;
        public string TitleEn;
        public string ShortLabelPt;
        public string ShortLabelEn;
        public string DescriptionPt;
        public string DescriptionEn;
        public string ExclusiveTagPt;
        public string ExclusiveTagEn;
        public int TreeRow;
        public int TreeCol;
        public string[] PrerequisiteSkillIds = Array.Empty<string>();
        public int RequiredPrerequisiteRank = 1;
        public bool IsCapstone;
        public int RequiredLevel = 1;
        public int MaxRank = 5;
        public int JpCostPerRank = 55;
        public int MpCost = 6;
        public float CooldownSeconds = 5f;
        public int RangeMin = 1;
        public int RangeMax = 4;
        public TargetShape Shape = TargetShape.Single;
        public int AoeRadius;
        public bool IsMagical = true;
        public ElementType Element = ElementType.Cosmic;
        public StatusEffectType InflictsStatus = StatusEffectType.None;
        public float StatusDuration = 8f;
        public float PowerMultiplier = 1.3f;
        public bool IsPureSupport;
        public bool IsSupportHeal;
        /// <summary>True quando o impacto da habilidade aplica empurrão físico (knockback) nos alvos.</summary>
        public bool AppliesKnockback;

        public string ThumbnailResourcePath => "Textures/UI/Skills/" + SkillId;
    }

    public sealed class ClonePathDefinition
    {
        public string PathId;
        public CloneOriginPath Path;
        public string TitlePt;
        public string TitleEn;
        public string TitleUpperPt;
        public string SubtitlePt;
        public string SubtitleEn;
        public string RoleTagPt;
        public string RoleTagEn;
        public string DescriptionPt;
        public string DescriptionEn;
        public string AccentHex;
        public string SecondaryHex;
        public string CrestResourcePath;
        public string BannerResourcePath;
        public string StarterSkillId;
        public string UltimateSkillId;
        public List<ClonePathSkillSpec> Skills = new List<ClonePathSkillSpec>(7);
    }

    /// <summary>
    /// Catálogo oficial da Raiz de Habilidades do Personagem Principal (Clone):
    /// 3 Caminhos × 7 Habilidades = 21 skills únicas (incluindo 1 Ultimate apelona em área por caminho),
    /// cada uma com arte própria 256×256, coreografia 3D dedicada e mecânica exclusiva de combate.
    /// 100% C# puro (PlanetDiscover.Core, zero UnityEngine).
    /// </summary>
    public static class ClonePathCatalog
    {
        public const string PathSolId = "clone_path_sol";
        public const string PathVazioId = "clone_path_vazio";
        public const string PathEternoId = "clone_path_eterno";

        // ---- Caminho do Sol (7 skills: Luz, Fogo & Cura Solar) ----
        public const string SolChamaAurora = "sol_chama_aurora";
        public const string SolRaioHelio = "sol_raio_helio";
        public const string SolBencaoAlvorada = "sol_bencao_alvorada";
        public const string SolPilaresFogo = "sol_pilares_fogo";
        public const string SolMantoSolar = "sol_manto_solar";
        public const string SolJulgamentoRadiante = "sol_julgamento_radiante";
        public const string SolSupernovaEterna = "sol_supernova_eterna";

        // ---- Caminho do Vazio (7 skills: Invocações, Veneno, Debuffs, Meteoros & Buracos Negros) ----
        public const string VazToqueEntropia = "vaz_toque_entropia";
        public const string VazNevoaVenenosa = "vaz_nevoa_venenosa";
        public const string VazInvocarEspectro = "vaz_invocar_espectro";
        public const string VazMaldicaoAbissal = "vaz_maldicao_abissal";
        public const string VazChuvaMeteoros = "vaz_chuva_meteoros";
        public const string VazBuracoNegro = "vaz_buraco_negro";
        public const string VazColapsoApocalipse = "vaz_colapso_apocalipse";

        // ---- Caminho do Eterno (7 skills: Aceleração/Desaceleração Temporal & Manipulação da Realidade) ----
        public const string EteLaminaCronos = "ete_lamina_cronos";
        public const string EtePulsoAceleracao = "ete_pulso_aceleracao";
        public const string EteCampoEstase = "ete_campo_estase";
        public const string EteDobraRealidade = "ete_dobra_realidade";
        public const string EteFraturaEspaco = "ete_fratura_espaco";
        public const string EteReversaoQuantica = "ete_reversao_quantica";
        public const string EteJuizoEternidade = "ete_juizo_eternidade";

        private static bool _initialized;
        private static readonly List<ClonePathDefinition> _paths = new List<ClonePathDefinition>(3);
        private static readonly Dictionary<string, ClonePathDefinition> _pathById =
            new Dictionary<string, ClonePathDefinition>(StringComparer.OrdinalIgnoreCase);
        private static readonly List<ClonePathSkillSpec> _allSkills = new List<ClonePathSkillSpec>(21);
        private static readonly Dictionary<string, ClonePathSkillSpec> _skillById =
            new Dictionary<string, ClonePathSkillSpec>(StringComparer.OrdinalIgnoreCase);

        public static IReadOnlyList<ClonePathDefinition> AllPaths
        {
            get { EnsureInitialized(); return _paths; }
        }

        public static IReadOnlyList<ClonePathSkillSpec> AllSkills
        {
            get { EnsureInitialized(); return _allSkills; }
        }

        public static bool IsClonePathId(string rawId)
        {
            if (string.IsNullOrWhiteSpace(rawId)) return false;
            string s = rawId.Trim().ToLowerInvariant();
            return s == PathSolId || s == PathVazioId || s == PathEternoId
                || s == "sol" || s == "sun"
                || s == "vazio" || s == "void"
                || s == "eterno" || s == "eternal";
        }

        public static string NormalizePathId(string rawId)
        {
            if (string.IsNullOrWhiteSpace(rawId)) return PathSolId;
            string s = rawId.Trim().ToLowerInvariant();
            if (s == PathVazioId || s == "vazio" || s == "void" || s == "clone_vazio") return PathVazioId;
            if (s == PathEternoId || s == "eterno" || s == "eternal" || s == "clone_eterno") return PathEternoId;
            return PathSolId;
        }

        public static ClonePathDefinition GetPath(string pathId)
        {
            EnsureInitialized();
            string norm = NormalizePathId(pathId);
            return _pathById.TryGetValue(norm, out var def) ? def : _paths[0];
        }

        public static ClonePathDefinition GetPath(CloneOriginPath path)
        {
            switch (path)
            {
                case CloneOriginPath.Void: return GetPath(PathVazioId);
                case CloneOriginPath.Eternal: return GetPath(PathEternoId);
                default: return GetPath(PathSolId);
            }
        }

        public static bool TryGetSkill(string skillId, out ClonePathSkillSpec spec)
        {
            EnsureInitialized();
            if (string.IsNullOrWhiteSpace(skillId))
            {
                spec = null;
                return false;
            }
            return _skillById.TryGetValue(skillId.Trim(), out spec);
        }

        public static bool IsClonePathSkill(string skillId) => TryGetSkill(skillId, out _);

        public static bool IsClonePathUltimate(string skillId)
            => TryGetSkill(skillId, out var spec) && spec.IsCapstone;

        /// <summary>
        /// Converte as 21 skills da Raiz do Clone para <see cref="SkillDefinition"/> no catálogo tático.
        /// <c>OwnerJob = JobType.Colonist</c> é apenas placeholder técnico (sem vínculo à Maestria do Colonist);
        /// a posse real é travada permanentemente por <see cref="CombatUnitState.BaseLineageId"/>.
        /// </summary>
        public static List<SkillDefinition> BuildJobCatalogSkills()
        {
            EnsureInitialized();
            var list = new List<SkillDefinition>(_allSkills.Count);
            for (int i = 0; i < _allSkills.Count; i++)
            {
                var sk = _allSkills[i];
                list.Add(new SkillDefinition
                {
                    Id = sk.SkillId,
                    Name = sk.TitlePt,
                    Description = sk.DescriptionPt,
                    OwnerJob = JobType.Colonist, // Placeholder técnico; posse exclusiva por CombatUnitState.BaseLineageId.
                    Kind = SkillKind.Active,
                    JpCost = sk.JpCostPerRank,
                    MpCost = Math.Max(ClassSkillBarAndCooldownSystem.MinBasicMpCost, sk.MpCost),
                    RangeMin = sk.RangeMin,
                    RangeMax = sk.RangeMax,
                    Shape = sk.Shape,
                    AoeRadius = sk.AoeRadius,
                    IsMagical = sk.IsMagical,
                    Element = sk.Element,
                    PowerMultiplier = sk.PowerMultiplier,
                    InflictsStatus = sk.InflictsStatus,
                    StatusDuration = sk.StatusDuration,
                    CooldownSeconds = Math.Max(5f, sk.CooldownSeconds)
                });
            }
            return list;
        }

        public static void EnsureInitialized()
        {
            if (_initialized) return;
            _initialized = true;
            _paths.Clear();
            _pathById.Clear();
            _allSkills.Clear();
            _skillById.Clear();

            // =====================================================================
            // CAMINHO 1 — O CAMINHO DO SOL (Luz, Fogo & Cura Solar)
            // =====================================================================
            var sol = new ClonePathDefinition
            {
                PathId = PathSolId,
                Path = CloneOriginPath.Sun,
                TitlePt = "O Caminho do Sol",
                TitleEn = "The Path of the Sun",
                TitleUpperPt = "CAMINHO DO SOL",
                SubtitlePt = "RAIZ DO CLONE · LUZ, FOGO & CURA SOLAR",
                SubtitleEn = "CLONE ROOT · LIGHT, FIRE & SOLAR HEAL",
                RoleTagPt = "Luz · Fogo · Cura",
                RoleTagEn = "Light · Fire · Heal",
                DescriptionPt = "Canaliza o Sol Central para incinerar inimigos com chamas solares, erguer escudos radiantes e curar o grupo com luz pura.",
                DescriptionEn = "Channels the Central Sun to incinerate foes with solar fire, raise radiant shields, and heal allies with pure light.",
                AccentHex = "#FFD054",
                SecondaryHex = "#FF7A28",
                CrestResourcePath = "Textures/UI/ClonePaths/path_clone_sol",
                BannerResourcePath = "Textures/UI/ClonePaths/banner_clone_sol",
                StarterSkillId = SolChamaAurora,
                UltimateSkillId = SolSupernovaEterna
            };

            AddSkill(sol, new ClonePathSkillSpec
            {
                SkillId = SolChamaAurora,
                TitlePt = "Chama da Aurora",
                TitleEn = "Flame of Dawn",
                ShortLabelPt = "AURORA",
                ShortLabelEn = "DAWN",
                DescriptionPt = "Dispara um projétil solar de luz e fogo que explode em pequena área no impacto e incendeia inimigos com Queimadura. (CD 5s)",
                DescriptionEn = "Fires a blazing light-and-fire solar orb that explodes in a small area on impact, igniting foes with Burn. (5s CD)",
                ExclusiveTagPt = "Projétil Explosivo · Queimadura Solar",
                ExclusiveTagEn = "Explosive Orb · Solar Burn",
                TreeRow = 0, TreeCol = 1,
                RequiredLevel = 1, JpCostPerRank = 35, MpCost = 6, CooldownSeconds = 5f,
                RangeMax = 5, Shape = TargetShape.Cross, AoeRadius = 1,
                Element = ElementType.Fire, InflictsStatus = StatusEffectType.Burn, StatusDuration = 8f,
                PowerMultiplier = 1.28f
            });

            AddSkill(sol, new ClonePathSkillSpec
            {
                SkillId = SolRaioHelio,
                TitlePt = "Raio de Hélio",
                TitleEn = "Helios Beam",
                ShortLabelPt = "HÉLIO",
                ShortLabelEn = "HELIOS",
                DescriptionPt = "Feixe solar concentrado em linha reta que perfura todos os inimigos no caminho com luz e fogo ardentes, aplicando Queimadura. (CD 9s)",
                DescriptionEn = "Fires a piercing straight-line solar plasma beam searing all enemies in its path with light and fire, inflicting Burn. (9s CD)",
                ExclusiveTagPt = "Feixe Perfurante · Linha Solar",
                ExclusiveTagEn = "Piercing Beam · Solar Line",
                TreeRow = 1, TreeCol = 0,
                PrerequisiteSkillIds = new[] { SolChamaAurora },
                RequiredLevel = 3, JpCostPerRank = 55, MpCost = 12, CooldownSeconds = 9f,
                RangeMax = 6, Shape = TargetShape.Cross, AoeRadius = 0,
                Element = ElementType.Light, InflictsStatus = StatusEffectType.Burn, StatusDuration = 10f,
                PowerMultiplier = 1.56f
            });

            AddSkill(sol, new ClonePathSkillSpec
            {
                SkillId = SolBencaoAlvorada,
                TitlePt = "Bênção da Alvorada",
                TitleEn = "Blessing of Dawn",
                ShortLabelPt = "ALVORADA",
                ShortLabelEn = "BLESSING",
                DescriptionPt = "Cura com luz solar intensa o herói e aliados próximos (+32% HP), aplica Regeneração contínua e remove todos os debuffs. (CD 14s)",
                DescriptionEn = "Heals hero and nearby allies with pure solar light (+32% HP), grants Regen over time, and cleanses all debuffs. (14s CD)",
                ExclusiveTagPt = "Cura de Luz + Regen + Purificação",
                ExclusiveTagEn = "Light Heal + Regen + Cleanse",
                TreeRow = 1, TreeCol = 2,
                PrerequisiteSkillIds = new[] { SolChamaAurora },
                RequiredLevel = 4, JpCostPerRank = 60, MpCost = 14, CooldownSeconds = 14f,
                RangeMax = 1, Shape = TargetShape.Diamond, AoeRadius = 2,
                Element = ElementType.Light, InflictsStatus = StatusEffectType.Regen, StatusDuration = 12f,
                PowerMultiplier = 1.45f, IsPureSupport = true, IsSupportHeal = true
            });

            AddSkill(sol, new ClonePathSkillSpec
            {
                SkillId = SolPilaresFogo,
                TitlePt = "Pilares do Sol Nascente",
                TitleEn = "Pillars of the Rising Sun",
                ShortLabelPt = "PILARES",
                ShortLabelEn = "PILLARS",
                DescriptionPt = "Conjura 3 impactos em área de colunas incandescentes de fogo e luz solar sobre o terreno mirado, carbonizando inimigos com Queimadura. (CD 16s)",
                DescriptionEn = "Summons 3 cascading pillars of molten solar fire and light over the targeted ground area, scorching foes with Burn. (16s CD)",
                ExclusiveTagPt = "3 Ondas em Área · Fogo Sagrado",
                ExclusiveTagEn = "3-Wave Ground AoE · Sacred Fire",
                TreeRow = 2, TreeCol = 0,
                PrerequisiteSkillIds = new[] { SolRaioHelio },
                RequiredLevel = 8, JpCostPerRank = 85, MpCost = 18, CooldownSeconds = 16f,
                RangeMax = 6, Shape = TargetShape.Diamond, AoeRadius = 2,
                Element = ElementType.Fire, InflictsStatus = StatusEffectType.Burn, StatusDuration = 12f,
                PowerMultiplier = 1.82f
            });

            AddSkill(sol, new ClonePathSkillSpec
            {
                SkillId = SolMantoSolar,
                TitlePt = "Manto da Coroa Solar",
                TitleEn = "Solar Crown Mantle",
                ShortLabelPt = "COROA",
                ShortLabelEn = "CROWN",
                DescriptionPt = "Concede Protect (-33% dano recebido) e ativa uma aura solar flamejante (10s) ao redor do herói que pulsa dano de fogo e Queimadura nos inimigos próximos. (CD 18s)",
                DescriptionEn = "Grants Protect (-33% damage taken) and ignites a 10s Solar Crown aura around the hero that pulses fire damage and Burn to nearby foes. (18s CD)",
                ExclusiveTagPt = "Escudo Protect + Aura Flamejante 10s",
                ExclusiveTagEn = "Protect Shield + 10s Solar Burn Aura",
                TreeRow = 2, TreeCol = 2,
                PrerequisiteSkillIds = new[] { SolBencaoAlvorada },
                RequiredLevel = 9, JpCostPerRank = 90, MpCost = 16, CooldownSeconds = 18f,
                RangeMax = 1, Shape = TargetShape.Cross, AoeRadius = 1,
                Element = ElementType.Light, InflictsStatus = StatusEffectType.Protect, StatusDuration = 12f,
                PowerMultiplier = 1.38f, IsPureSupport = true, IsSupportHeal = false
            });

            AddSkill(sol, new ClonePathSkillSpec
            {
                SkillId = SolJulgamentoRadiante,
                TitlePt = "Julgamento Radiante",
                TitleEn = "Radiant Judgment",
                ShortLabelPt = "RADIANTE",
                ShortLabelEn = "RADIANT",
                DescriptionPt = "Onda de luz solar em cone frontal que castiga inimigos com alto dano luminoso e Cegueira (Blind), enquanto cura o herói e aliados com luz purificadora! (CD 22s)",
                DescriptionEn = "Unleashes a wide frontal cone of purifying solar light dealing heavy damage and Blind to enemies while healing the hero and allies! (22s CD)",
                ExclusiveTagPt = "Cone Ofensivo + Cegueira + Cura de Luz",
                ExclusiveTagEn = "Offensive Cone + Blind + Light Heal",
                TreeRow = 3, TreeCol = 1,
                PrerequisiteSkillIds = new[] { SolPilaresFogo, SolMantoSolar },
                RequiredLevel = 14, JpCostPerRank = 120, MpCost = 24, CooldownSeconds = 22f,
                RangeMax = 6, Shape = TargetShape.Diamond, AoeRadius = 2,
                Element = ElementType.Light, InflictsStatus = StatusEffectType.Blind, StatusDuration = 10f,
                PowerMultiplier = 2.08f
            });

            AddSkill(sol, new ClonePathSkillSpec
            {
                SkillId = SolSupernovaEterna,
                TitlePt = "Supernova do Sol Central",
                TitleEn = "Central Sun Supernova",
                ShortLabelPt = "SUPERNOVA",
                ShortLabelEn = "SUPERNOVA",
                DescriptionPt = "ULTIMATE EM ÁREA GIGANTE: detona um sol central em 5 impactos consecutivos de luz e fogo em área massiva, aplicando Queimadura e Atordoamento nos inimigos enquanto cura e renova a party com luz solar! (CD 55s)",
                DescriptionEn = "MASSIVE AoE ULTIMATE: detonates a blazing central star in 5 consecutive solar-fire waves across a huge radius, inflicting Burn & Stun on foes while healing and granting Regen to allies! (55s CD)",
                ExclusiveTagPt = "ULTIMATE AoE · 5 Ondas + Stun/Burn + Cura",
                ExclusiveTagEn = "AoE ULTIMATE · 5 Waves + Stun/Burn + Heal",
                TreeRow = 4, TreeCol = 1,
                PrerequisiteSkillIds = new[] { SolJulgamentoRadiante },
                RequiredPrerequisiteRank = 2,
                IsCapstone = true,
                RequiredLevel = 22, JpCostPerRank = 220, MpCost = 40, CooldownSeconds = 55f,
                RangeMax = 7, Shape = TargetShape.Diamond, AoeRadius = 3,
                Element = ElementType.Fire, InflictsStatus = StatusEffectType.Stun, StatusDuration = 6f,
                PowerMultiplier = 3.45f
            });

            // =====================================================================
            // CAMINHO 2 — O CAMINHO DO VAZIO (Invocações, Veneno, Debuffs, Meteoros & Buracos Negros)
            // =====================================================================
            var vazio = new ClonePathDefinition
            {
                PathId = PathVazioId,
                Path = CloneOriginPath.Void,
                TitlePt = "O Caminho do Vazio",
                TitleEn = "The Path of the Void",
                TitleUpperPt = "CAMINHO DO VAZIO",
                SubtitlePt = "RAIZ DO CLONE · INVOCAÇÕES, VENENO & BURACOS NEGROS",
                SubtitleEn = "CLONE ROOT · SUMMONS, POISON & BLACK HOLES",
                RoleTagPt = "Invocações · Veneno · Abismo",
                RoleTagEn = "Summons · Poison · Abyss",
                DescriptionPt = "Domina o abismo cósmico invocando espectros do vazio, espalhando venenos e maldições, bombardeando com meteoros sombrios e abrindo buracos negros.",
                DescriptionEn = "Commands the cosmic abyss by summoning void specters, spreading venom and curses, raining dark meteors, and tearing open black holes.",
                AccentHex = "#C45CFF",
                SecondaryHex = "#5EF278",
                CrestResourcePath = "Textures/UI/ClonePaths/path_clone_vazio",
                BannerResourcePath = "Textures/UI/ClonePaths/banner_clone_vazio",
                StarterSkillId = VazToqueEntropia,
                UltimateSkillId = VazColapsoApocalipse
            };

            AddSkill(vazio, new ClonePathSkillSpec
            {
                SkillId = VazToqueEntropia,
                TitlePt = "Toque da Entropia",
                TitleEn = "Touch of Entropy",
                ShortLabelPt = "ENTROPIA",
                ShortLabelEn = "ENTROPY",
                DescriptionPt = "Rasga o alvo com garras sombrias do vazio e injeta Veneno corrosivo de dano contínuo. (CD 5s)",
                DescriptionEn = "Rends the target with dark void claws, injecting corrosive Poison damage over time. (5s CD)",
                ExclusiveTagPt = "Garra Sombria · Veneno Corrosivo",
                ExclusiveTagEn = "Shadow Claw · Corrosive Poison",
                TreeRow = 0, TreeCol = 1,
                RequiredLevel = 1, JpCostPerRank = 35, MpCost = 6, CooldownSeconds = 5f,
                RangeMax = 4, Shape = TargetShape.Single, AoeRadius = 0,
                Element = ElementType.Dark, InflictsStatus = StatusEffectType.Poison, StatusDuration = 10f,
                PowerMultiplier = 1.28f
            });

            AddSkill(vazio, new ClonePathSkillSpec
            {
                SkillId = VazNevoaVenenosa,
                TitlePt = "Névoa Pestilenta do Abismo",
                TitleEn = "Abyssal Venom Mist",
                ShortLabelPt = "NÉVOA",
                ShortLabelEn = "MIASMA",
                DescriptionPt = "Espalha nuvem tóxica do vazio em área no alvo aplicando Veneno severo e Presságio (-25% DEF Física e Mágica). (CD 11s)",
                DescriptionEn = "Unleashes a toxic void miasma over the target area, inflicting severe Poison and Pressagio (-25% Physical & Magic DEF). (11s CD)",
                ExclusiveTagPt = "Área Tóxica · Veneno + Presságio (-25% DEF)",
                ExclusiveTagEn = "Toxic AoE · Poison + Pressagio (-25% DEF)",
                TreeRow = 1, TreeCol = 0,
                PrerequisiteSkillIds = new[] { VazToqueEntropia },
                RequiredLevel = 3, JpCostPerRank = 55, MpCost = 12, CooldownSeconds = 11f,
                RangeMax = 6, Shape = TargetShape.Diamond, AoeRadius = 2,
                Element = ElementType.Dark, InflictsStatus = StatusEffectType.Poison, StatusDuration = 12f,
                PowerMultiplier = 1.48f
            });

            AddSkill(vazio, new ClonePathSkillSpec
            {
                SkillId = VazInvocarEspectro,
                TitlePt = "Invocar Espectro do Vazio",
                TitleEn = "Summon Void Specter",
                ShortLabelPt = "ESPECTRO",
                ShortLabelEn = "SPECTER",
                DescriptionPt = "Invoca um Espectro do Vazio 3D real por 12s (15s ascendido) que persegue alvos a média distância e dispara projéteis de poder sombrio do Vazio + Veneno (cada 3º disparo sobrecarregado)! (CD 18s)",
                DescriptionEn = "Summons a real 3D Void Specter for 12s (15s when ascended) that pursues targets at mid-range and fires dark void power bolts + Poison (every 3rd shot overcharged)! (18s CD)",
                ExclusiveTagPt = "Invocação 3D Real · Conjura Poderes 12s",
                ExclusiveTagEn = "Live 3D Summon · Casts Void Powers 12s",
                TreeRow = 1, TreeCol = 2,
                PrerequisiteSkillIds = new[] { VazToqueEntropia },
                RequiredLevel = 4, JpCostPerRank = 65, MpCost = 16, CooldownSeconds = 18f,
                RangeMax = 5, Shape = TargetShape.Single, AoeRadius = 0,
                Element = ElementType.Dark, InflictsStatus = StatusEffectType.Poison, StatusDuration = 10f,
                PowerMultiplier = 1.42f, IsPureSupport = true, IsSupportHeal = false
            });

            AddSkill(vazio, new ClonePathSkillSpec
            {
                SkillId = VazMaldicaoAbissal,
                TitlePt = "Maldição do Abismo",
                TitleEn = "Abyssal Curse",
                ShortLabelPt = "MALDIÇÃO",
                ShortLabelEn = "CURSE",
                DescriptionPt = "Amaldiçoa inimigos em área com múltiplos debuffs (Presságio, Lentidão e Cegueira) enquanto drena vida de cada alvo atingido para o herói! (CD 16s)",
                DescriptionEn = "Curses enemies in an area with triple debuffs (Pressagio, Slow & Blind) while siphoning life from every target hit back to the hero! (16s CD)",
                ExclusiveTagPt = "Triplo Debuff em Área + Dreno de Vida",
                ExclusiveTagEn = "Triple AoE Debuff + Life Siphon",
                TreeRow = 2, TreeCol = 0,
                PrerequisiteSkillIds = new[] { VazNevoaVenenosa },
                RequiredLevel = 8, JpCostPerRank = 85, MpCost = 18, CooldownSeconds = 16f,
                RangeMax = 6, Shape = TargetShape.Diamond, AoeRadius = 2,
                Element = ElementType.Dark, InflictsStatus = StatusEffectType.Pressagio, StatusDuration = 12f,
                PowerMultiplier = 1.66f
            });

            AddSkill(vazio, new ClonePathSkillSpec
            {
                SkillId = VazChuvaMeteoros,
                TitlePt = "Chuva de Meteoros Sombrios",
                TitleEn = "Dark Meteor Shower",
                ShortLabelPt = "METEOROS",
                ShortLabelEn = "METEORS",
                DescriptionPt = "Bombardeio de 4 impactos de meteoros sombrios do vazio despencando do céu sobre a área mirado no chão, causando dano esmagador e empurrão! (CD 19s)",
                DescriptionEn = "Rains 4 waves of blazing obsidian void meteors from the sky onto the targeted area, dealing crushing damage and knockback! (19s CD)",
                ExclusiveTagPt = "4 Ondas de Meteoros · Mira no Chão",
                ExclusiveTagEn = "4-Wave Meteor Barrage · Ground Target",
                TreeRow = 2, TreeCol = 2,
                PrerequisiteSkillIds = new[] { VazInvocarEspectro },
                RequiredLevel = 9, JpCostPerRank = 95, MpCost = 22, CooldownSeconds = 19f,
                RangeMax = 7, Shape = TargetShape.Diamond, AoeRadius = 2,
                Element = ElementType.Dark, InflictsStatus = StatusEffectType.None, StatusDuration = 0f,
                PowerMultiplier = 1.98f, AppliesKnockback = true
            });

            AddSkill(vazio, new ClonePathSkillSpec
            {
                SkillId = VazBuracoNegro,
                TitlePt = "Singularidade: Buraco Negro",
                TitleEn = "Singularity: Black Hole",
                ShortLabelPt = "BURACO",
                ShortLabelEn = "SINGULARITY",
                DescriptionPt = "Abre um Buraco Negro 3D gravitacional na área mirado por 4,2s que suga continuamente os monstros próximos para o centro, causando pulsos sombrios e Lentidão! (CD 24s)",
                DescriptionEn = "Opens a 3D gravitational Black Hole at the target area for 4.2s that continuously pulls nearby monsters inward while dealing pulsing void damage and Slow! (24s CD)",
                ExclusiveTagPt = "Buraco Negro 3D · Sucção Gravitacional",
                ExclusiveTagEn = "3D Black Hole · Gravity Pull Vortex",
                TreeRow = 3, TreeCol = 1,
                PrerequisiteSkillIds = new[] { VazMaldicaoAbissal, VazChuvaMeteoros },
                RequiredLevel = 14, JpCostPerRank = 125, MpCost = 26, CooldownSeconds = 24f,
                RangeMax = 7, Shape = TargetShape.Diamond, AoeRadius = 3,
                Element = ElementType.Dark, InflictsStatus = StatusEffectType.Slow, StatusDuration = 10f,
                PowerMultiplier = 2.15f
            });

            AddSkill(vazio, new ClonePathSkillSpec
            {
                SkillId = VazColapsoApocalipse,
                TitlePt = "Eclipse do Buraco Negro Supremo",
                TitleEn = "Supreme Black Hole Eclipse",
                ShortLabelPt = "ECLIPSE",
                ShortLabelEn = "ECLIPSE",
                DescriptionPt = "ULTIMATE EM ÁREA GIGANTE: invoca um Buraco Negro colossal que puxa toda a horda, bombardeia com 5 impactos de meteoros abissais aplicando Veneno, Presságio e Atordoamento, e conjura 2 Espectros do Vazio! (CD 58s)",
                DescriptionEn = "MASSIVE AoE ULTIMATE: tears open a supermassive Black Hole pulling enemies inward, rains 5 abyssal meteor waves inflicting Poison, Pressagio & Stun, and summons 2 Void Specters! (58s CD)",
                ExclusiveTagPt = "ULTIMATE AoE · Buraco Negro + Meteoros + 2 Espectros",
                ExclusiveTagEn = "AoE ULTIMATE · Black Hole + Meteors + 2 Specters",
                TreeRow = 4, TreeCol = 1,
                PrerequisiteSkillIds = new[] { VazBuracoNegro },
                RequiredPrerequisiteRank = 2,
                IsCapstone = true,
                RequiredLevel = 22, JpCostPerRank = 220, MpCost = 42, CooldownSeconds = 58f,
                RangeMax = 8, Shape = TargetShape.Diamond, AoeRadius = 3,
                Element = ElementType.Dark, InflictsStatus = StatusEffectType.Stun, StatusDuration = 6f,
                PowerMultiplier = 3.60f
            });

            // =====================================================================
            // CAMINHO 3 — O CAMINHO DO ETERNO (Tempo, Aceleração/Desaceleração & Realidade)
            // =====================================================================
            var eterno = new ClonePathDefinition
            {
                PathId = PathEternoId,
                Path = CloneOriginPath.Eternal,
                TitlePt = "O Caminho do Eterno",
                TitleEn = "The Path of the Eternal",
                TitleUpperPt = "CAMINHO DO ETERNO",
                SubtitlePt = "RAIZ DO CLONE · TEMPO & MANIPULAÇÃO DA REALIDADE",
                SubtitleEn = "CLONE ROOT · TIME & REALITY MANIPULATION",
                RoleTagPt = "Tempo · Velocidade · Realidade",
                RoleTagEn = "Time · Speed · Reality",
                DescriptionPt = "Acelera o fluxo temporal para zerar recargas, desacelera e congela inimigos no tempo e rasga a própria realidade com dobras espaciais e ecos temporais.",
                DescriptionEn = "Accelerates time to reset cooldowns, decelerates and freezes foes in stasis, and shatters reality with spatial folds and temporal echoes.",
                AccentHex = "#4CEEFF",
                SecondaryHex = "#F2D478",
                CrestResourcePath = "Textures/UI/ClonePaths/path_clone_eterno",
                BannerResourcePath = "Textures/UI/ClonePaths/banner_clone_eterno",
                StarterSkillId = EteLaminaCronos,
                UltimateSkillId = EteJuizoEternidade
            };

            AddSkill(eterno, new ClonePathSkillSpec
            {
                SkillId = EteLaminaCronos,
                TitlePt = "Lâmina de Cronos",
                TitleEn = "Chronos Blade",
                ShortLabelPt = "CRONOS",
                ShortLabelEn = "CHRONOS",
                DescriptionPt = "Golpe temporal cósmico com lâmina de éter que corta o fluxo do alvo e aplica Desaceleração (Slow). (CD 5s)",
                DescriptionEn = "Slices the target's timeline with a cosmic aether blade, dealing damage and inflicting temporal Slow. (5s CD)",
                ExclusiveTagPt = "Corte Temporal · Desaceleração (Slow)",
                ExclusiveTagEn = "Temporal Slash · Deceleration (Slow)",
                TreeRow = 0, TreeCol = 1,
                RequiredLevel = 1, JpCostPerRank = 35, MpCost = 6, CooldownSeconds = 5f,
                RangeMax = 4, Shape = TargetShape.Single, AoeRadius = 0,
                Element = ElementType.Cosmic, InflictsStatus = StatusEffectType.Slow, StatusDuration = 8f,
                PowerMultiplier = 1.28f
            });

            AddSkill(eterno, new ClonePathSkillSpec
            {
                SkillId = EtePulsoAceleracao,
                TitlePt = "Pulso de Aceleração",
                TitleEn = "Acceleration Pulse",
                ShortLabelPt = "ACELERAR",
                ShortLabelEn = "ACCEL",
                DescriptionPt = "Aceleração temporal extrema: concede Haste (+50% velocidade) ao herói e aliados e reduz imediatamente em 4s a recarga de todas as outras habilidades! (CD 14s)",
                DescriptionEn = "Hyper-accelerates time: grants Haste (+50% speed) to hero and allies and instantly refunds 4s cooldown from all other active skills! (14s CD)",
                ExclusiveTagPt = "Aceleração Haste + Reduz 4s de Recarga",
                ExclusiveTagEn = "Haste Boost + Instant -4s Cooldown Refund",
                TreeRow = 1, TreeCol = 0,
                PrerequisiteSkillIds = new[] { EteLaminaCronos },
                RequiredLevel = 3, JpCostPerRank = 55, MpCost = 12, CooldownSeconds = 14f,
                RangeMax = 1, Shape = TargetShape.Diamond, AoeRadius = 2,
                Element = ElementType.Cosmic, InflictsStatus = StatusEffectType.Haste, StatusDuration = 14f,
                PowerMultiplier = 1.35f, IsPureSupport = true, IsSupportHeal = false
            });

            AddSkill(eterno, new ClonePathSkillSpec
            {
                SkillId = EteCampoEstase,
                TitlePt = "Campo de Desaceleração",
                TitleEn = "Deceleration Stasis Field",
                ShortLabelPt = "ESTASE",
                ShortLabelEn = "STASIS",
                DescriptionPt = "Abre uma cúpula temporal em área que aplica Slow pesado nos inimigos; quem já estiver desacelerado congela instantaneamente no tempo (Stop)! (CD 13s)",
                DescriptionEn = "Creates a temporal stasis dome inflicting heavy Slow in an area; enemies already under Slow are instantly frozen in time (Stop)! (13s CD)",
                ExclusiveTagPt = "Área de Desaceleração · Slow → Stop",
                ExclusiveTagEn = "Deceleration Dome · Slow → Time Freeze",
                TreeRow = 1, TreeCol = 2,
                PrerequisiteSkillIds = new[] { EteLaminaCronos },
                RequiredLevel = 4, JpCostPerRank = 60, MpCost = 14, CooldownSeconds = 13f,
                RangeMax = 6, Shape = TargetShape.Diamond, AoeRadius = 2,
                Element = ElementType.Cosmic, InflictsStatus = StatusEffectType.Slow, StatusDuration = 10f,
                PowerMultiplier = 1.50f
            });

            AddSkill(eterno, new ClonePathSkillSpec
            {
                SkillId = EteDobraRealidade,
                TitlePt = "Dobra da Realidade",
                TitleEn = "Reality Fold",
                ShortLabelPt = "DOBRA",
                ShortLabelEn = "FOLD",
                DescriptionPt = "Dobra o espaço para teleportar instantaneamente para as costas do alvo com golpe letal, deixando um eco dimensional que explode em área no ponto de partida! (CD 15s)",
                DescriptionEn = "Folds space to blink behind the target with a lethal strike, leaving a dimensional afterimage that detonates in an AoE at your origin! (15s CD)",
                ExclusiveTagPt = "Teleporte Espacial + Explosão de Pós-Imagem",
                ExclusiveTagEn = "Space Blink + Departure Afterimage AoE",
                TreeRow = 2, TreeCol = 0,
                PrerequisiteSkillIds = new[] { EtePulsoAceleracao },
                RequiredLevel = 8, JpCostPerRank = 85, MpCost = 18, CooldownSeconds = 15f,
                RangeMax = 6, Shape = TargetShape.Single, AoeRadius = 1,
                Element = ElementType.Cosmic, InflictsStatus = StatusEffectType.Slow, StatusDuration = 8f,
                PowerMultiplier = 1.78f
            });

            AddSkill(eterno, new ClonePathSkillSpec
            {
                SkillId = EteFraturaEspaco,
                TitlePt = "Fratura do Espaço-Tempo",
                TitleEn = "Spacetime Fracture",
                ShortLabelPt = "FRATURA",
                ShortLabelEn = "FRACTURE",
                DescriptionPt = "Rasga a realidade em linha reta causando dano cósmico e dispara um Eco Temporal 0,65s depois na mesma trilha (DOBRA o dano em alvos sob Slow ou Stop)! (CD 17s)",
                DescriptionEn = "Tears reality in a straight beam dealing cosmic damage and fires a delayed Temporal Echo 0.65s later along the rift (DOUBLES damage vs Slow/Stop)! (17s CD)",
                ExclusiveTagPt = "Feixe de Realidade + Eco Retardado ×2",
                ExclusiveTagEn = "Reality Rift Beam + Delayed ×2 Echo",
                TreeRow = 2, TreeCol = 2,
                PrerequisiteSkillIds = new[] { EteCampoEstase },
                RequiredLevel = 9, JpCostPerRank = 95, MpCost = 20, CooldownSeconds = 17f,
                RangeMax = 7, Shape = TargetShape.Cross, AoeRadius = 0,
                Element = ElementType.Cosmic, InflictsStatus = StatusEffectType.Slow, StatusDuration = 10f,
                PowerMultiplier = 1.86f
            });

            AddSkill(eterno, new ClonePathSkillSpec
            {
                SkillId = EteReversaoQuantica,
                TitlePt = "Reversão Quântica",
                TitleEn = "Quantum Reversal",
                ShortLabelPt = "REVERSÃO",
                ShortLabelEn = "REWIND",
                DescriptionPt = "Rebobina sua linha temporal restaurando HP (+35%) e MP (+25%), purificando todos os debuffs e concedendo Protect e Haste! (CD 24s)",
                DescriptionEn = "Rewinds your personal timeline, restoring HP (+35%) and MP (+25%), cleansing all debuffs, and granting both Protect and Haste! (24s CD)",
                ExclusiveTagPt = "Rollback Temporal · +35% HP/+25% MP + Protect/Haste",
                ExclusiveTagEn = "Timeline Rewind · +35% HP/+25% MP + Protect/Haste",
                TreeRow = 3, TreeCol = 1,
                PrerequisiteSkillIds = new[] { EteDobraRealidade, EteFraturaEspaco },
                RequiredLevel = 14, JpCostPerRank = 120, MpCost = 22, CooldownSeconds = 24f,
                RangeMax = 1, Shape = TargetShape.Single, AoeRadius = 0,
                Element = ElementType.Cosmic, InflictsStatus = StatusEffectType.Haste, StatusDuration = 12f,
                PowerMultiplier = 1.65f, IsPureSupport = true, IsSupportHeal = true
            });

            AddSkill(eterno, new ClonePathSkillSpec
            {
                SkillId = EteJuizoEternidade,
                TitlePt = "Colapso da Realidade Eterna",
                TitleEn = "Eternal Reality Collapse",
                ShortLabelPt = "ETERNIDADE",
                ShortLabelEn = "ETERNITY",
                DescriptionPt = "ULTIMATE EM ÁREA GIGANTE: congela o tempo em raio massivo (Stop / estende Stop +8s), estilhaça a realidade em 5 impactos cósmicos (DOBRA o dano em alvos sob Slow ou Stop) e acelera o herói com Haste + redução de 6s nas recargas! (CD 56s)",
                DescriptionEn = "MASSIVE AoE ULTIMATE: freezes time across a massive radius (Stop / extends Stop +8s), shatters reality in 5 cosmic waves (DOUBLES damage vs Slow/Stop), and empowers the hero with Haste + 6s cooldown refund! (56s CD)",
                ExclusiveTagPt = "ULTIMATE AoE · Stop Global + 5 Ondas ×2 + Haste/-6s CD",
                ExclusiveTagEn = "AoE ULTIMATE · Global Stop + 5 Waves ×2 + Haste/-6s CD",
                TreeRow = 4, TreeCol = 1,
                PrerequisiteSkillIds = new[] { EteReversaoQuantica },
                RequiredPrerequisiteRank = 2,
                IsCapstone = true,
                RequiredLevel = 22, JpCostPerRank = 220, MpCost = 42, CooldownSeconds = 56f,
                RangeMax = 8, Shape = TargetShape.Diamond, AoeRadius = 3,
                Element = ElementType.Cosmic, InflictsStatus = StatusEffectType.Stop, StatusDuration = 8f,
                PowerMultiplier = 3.55f
            });

            RegisterPath(sol);
            RegisterPath(vazio);
            RegisterPath(eterno);
        }

        private static void AddSkill(ClonePathDefinition path, ClonePathSkillSpec spec)
        {
            spec.PathId = path.PathId;
            spec.Path = path.Path;
            path.Skills.Add(spec);
            _allSkills.Add(spec);
            _skillById[spec.SkillId] = spec;
        }

        private static void RegisterPath(ClonePathDefinition def)
        {
            _paths.Add(def);
            _pathById[def.PathId] = def;
        }
    }
}
