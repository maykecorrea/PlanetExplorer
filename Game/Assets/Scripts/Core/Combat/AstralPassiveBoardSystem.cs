using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using PlanetDiscover.Core.Items;

namespace PlanetDiscover.Core.Combat
{
    public enum AstralBoardId
    {
        AnuStellarForge = 0,
        KoorRockAegis = 1,
        VaelTemporalFlow = 2,
        AureaArcaneNexus = 3,
        AetherZeroHorizon = 4
    }

    public enum AstralNodeTier
    {
        Origin = 0,
        Common = 1,
        Rare = 2,
        Epic = 3,
        Keystone = 4
    }

    public enum AstralNodeArchetype
    {
        Core = 0,
        Offense = 1,
        Defense = 2,
        Vitality = 3,
        Arcane = 4,
        Precision = 5,
        Temporal = 6,
        Keystone = 7
    }

    public enum AstralUnlockFailureReason
    {
        None = 0,
        InvalidUnitOrNode = 1,
        BoardLevelLocked = 2,
        AlreadyUnlocked = 3,
        NotAdjacentToActiveNode = 4,
        InsufficientAstralPoints = 5
    }

    /// <summary>
    /// Tetos globais rígidos da Matriz Astral para manter as passivas táticas e equilibradas,
    /// garantindo progressão satisfatória sem jamais tornar o personagem apelão/quebrado.
    /// </summary>
    public static class AstralPassiveCaps
    {
        public const int MaxBonusHp = 750;
        public const int MaxBonusMp = 320;
        public const int MaxBonusAtk = 75;
        public const int MaxBonusMag = 75;
        public const int MaxBonusDef = 60;
        public const int MaxBonusSpeed = 16;

        public const float MaxPhysicalDamageBonus = 0.14f;     // +14% máx.
        public const float MaxMagicalDamageBonus = 0.14f;      // +14% máx.
        public const float MaxAllDamageReduction = 0.10f;      // -10% máx. (mult >= 0.90)
        public const float MaxPhysicalDamageReduction = 0.10f; // -10% máx. físico
        public const float MaxCritChanceBonus = 0.06f;         // +6% taxa crítica máx.
        public const float MaxCritDamageBonus = 0.16f;         // +16% dano crítico máx.
        public const float MaxHitChanceBonus = 0.08f;          // +8% precisão máx.
        public const float MaxEvasionBonus = 0.06f;            // +6% esquiva máx.
        public const float MaxAttackSpeedBonus = 0.10f;        // +10% vel. ataque máx.
        public const float MaxCooldownReduction = 0.10f;       // +10% CDR máx.
        public const float MaxFastCastBonus = 0.12f;           // +12% vel. conjuração máx.
        public const float MaxMpCostDiscount = 0.12f;          // -12% custo MP máx.
        public const float MaxDefPenetration = 0.10f;          // +10% penetração DEF máx.
        public const float MaxMDefPenetration = 0.10f;         // +10% penetração MDEF máx.
        public const float MaxHealingBonus = 0.15f;            // +15% cura máx.
        public const float MaxElementalResist = 0.12f;         // +12% resist. elemental máx.
        public const float MaxDebuffResist = 0.12f;            // +12% resist. debuffs máx.
        public const float MaxHpRegenPerRound = 0.025f;        // +2,5% HP/rodada máx.
        public const float MaxMpRegenPerRound = 0.025f;        // +2,5% MP/rodada máx.
        public const float MaxReflectMelee = 0.08f;            // +8% refletir melee máx.
        public const float MaxExecuteBelow50 = 0.10f;          // +10% execução <50% HP máx.
    }

    public sealed class AstralPassiveNodeDefinition
    {
        public string Id;
        public AstralBoardId BoardId;
        public int Col;
        public int Row;
        public AstralNodeTier Tier;
        public AstralNodeArchetype Archetype;
        public int PointCost;
        public string TitlePt;
        public string TitleEn;
        public string DescriptionPt;
        public string DescriptionEn;
        public float KeystoneInternalCooldownSeconds;

        // Bônus flat moderados
        public int BonusMaxHp;
        public int BonusMaxMp;
        public int BonusAtk;
        public int BonusMag;
        public int BonusDef;
        public int BonusSpeed;

        // Bônus percentuais moderados (0.01f = 1%)
        public float PhysicalDamageBonusPercent;
        public float MagicalDamageBonusPercent;
        public float AllDamageReductionPercent;
        public float PhysicalDamageReductionPercent;
        public float CritChanceBonus;
        public float CritDamageBonusPercent;
        public float HitChanceBonus;
        public float EvasionBonus;
        public float AttackSpeedBonusPercent;
        public float CooldownReductionPercent;
        public float FastCastBonusPercent;
        public float MpCostDiscountPercent;
        public float DefPenetrationPercent;
        public float MDefPenetrationPercent;
        public float HealingBonusPercent;
        public float ElementalResistPercent;
        public float DebuffResistPercent;
        public float HpRegenPerRoundPercent;
        public float MpRegenPerRoundPercent;
        public float ReflectMeleePercent;
        public float ExecuteBelow50HpBonusPercent;
    }

    public struct AstralBoardEdge
    {
        public string FromNodeId;
        public string ToNodeId;
    }

    public sealed class AstralPassiveBoardDefinition
    {
        public const int GridColumns = 9;
        public const int GridRows = 7;
        public const int OriginCol = 4;
        public const int OriginRow = 3;

        public AstralBoardId BoardId;
        public int RequiredLevel;
        public string ShortNamePt;
        public string ShortNameEn;
        public string FullTitlePt;
        public string FullTitleEn;
        public string LorePt;
        public string LoreEn;
        public string PrimaryHighlightsPt;
        public string PrimaryHighlightsEn;
        public string AccentHex;
        public string OriginNodeId;
        public readonly List<AstralPassiveNodeDefinition> Nodes = new List<AstralPassiveNodeDefinition>();
        public readonly List<AstralBoardEdge> Edges = new List<AstralBoardEdge>();
        public readonly Dictionary<string, List<string>> Adjacency = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);

        public int TotalBoardPointCost
        {
            get
            {
                int total = 0;
                for (int i = 0; i < Nodes.Count; i++) total += Nodes[i].PointCost;
                return total;
            }
        }
    }

    public sealed class AstralPassiveTotals
    {
        public int ActiveNodeCount;
        public int ActiveKeystoneCount;
        public int SpentPoints;

        public int BonusMaxHp;
        public int BonusMaxMp;
        public int BonusAtk;
        public int BonusMag;
        public int BonusDef;
        public int BonusSpeed;

        public float PhysicalDamageBonusPercent;
        public float MagicalDamageBonusPercent;
        public float AllDamageReductionPercent;
        public float PhysicalDamageReductionPercent;
        public float CritChanceBonus;
        public float CritDamageBonusPercent;
        public float HitChanceBonus;
        public float EvasionBonus;
        public float AttackSpeedBonusPercent;
        public float CooldownReductionPercent;
        public float FastCastBonusPercent;
        public float MpCostDiscountPercent;
        public float DefPenetrationPercent;
        public float MDefPenetrationPercent;
        public float HealingBonusPercent;
        public float ElementalResistPercent;
        public float DebuffResistPercent;
        public float HpRegenPerRoundPercent;
        public float MpRegenPerRoundPercent;
        public float ReflectMeleePercent;
        public float ExecuteBelow50HpBonusPercent;

        public readonly List<AstralPassiveNodeDefinition> ActiveKeystones = new List<AstralPassiveNodeDefinition>();

        public void AddNode(AstralPassiveNodeDefinition n)
        {
            if (n == null) return;
            ActiveNodeCount++;
            SpentPoints += n.PointCost;
            if (n.Tier == AstralNodeTier.Keystone)
            {
                ActiveKeystoneCount++;
                ActiveKeystones.Add(n);
            }

            BonusMaxHp += n.BonusMaxHp;
            BonusMaxMp += n.BonusMaxMp;
            BonusAtk += n.BonusAtk;
            BonusMag += n.BonusMag;
            BonusDef += n.BonusDef;
            BonusSpeed += n.BonusSpeed;

            PhysicalDamageBonusPercent += n.PhysicalDamageBonusPercent;
            MagicalDamageBonusPercent += n.MagicalDamageBonusPercent;
            AllDamageReductionPercent += n.AllDamageReductionPercent;
            PhysicalDamageReductionPercent += n.PhysicalDamageReductionPercent;
            CritChanceBonus += n.CritChanceBonus;
            CritDamageBonusPercent += n.CritDamageBonusPercent;
            HitChanceBonus += n.HitChanceBonus;
            EvasionBonus += n.EvasionBonus;
            AttackSpeedBonusPercent += n.AttackSpeedBonusPercent;
            CooldownReductionPercent += n.CooldownReductionPercent;
            FastCastBonusPercent += n.FastCastBonusPercent;
            MpCostDiscountPercent += n.MpCostDiscountPercent;
            DefPenetrationPercent += n.DefPenetrationPercent;
            MDefPenetrationPercent += n.MDefPenetrationPercent;
            HealingBonusPercent += n.HealingBonusPercent;
            ElementalResistPercent += n.ElementalResistPercent;
            DebuffResistPercent += n.DebuffResistPercent;
            HpRegenPerRoundPercent += n.HpRegenPerRoundPercent;
            MpRegenPerRoundPercent += n.MpRegenPerRoundPercent;
            ReflectMeleePercent += n.ReflectMeleePercent;
            ExecuteBelow50HpBonusPercent += n.ExecuteBelow50HpBonusPercent;
        }

        public void ClampToHealthyCaps()
        {
            BonusMaxHp = Math.Min(AstralPassiveCaps.MaxBonusHp, Math.Max(0, BonusMaxHp));
            BonusMaxMp = Math.Min(AstralPassiveCaps.MaxBonusMp, Math.Max(0, BonusMaxMp));
            BonusAtk = Math.Min(AstralPassiveCaps.MaxBonusAtk, Math.Max(0, BonusAtk));
            BonusMag = Math.Min(AstralPassiveCaps.MaxBonusMag, Math.Max(0, BonusMag));
            BonusDef = Math.Min(AstralPassiveCaps.MaxBonusDef, Math.Max(0, BonusDef));
            BonusSpeed = Math.Min(AstralPassiveCaps.MaxBonusSpeed, Math.Max(0, BonusSpeed));

            PhysicalDamageBonusPercent = Clamp01Max(PhysicalDamageBonusPercent, AstralPassiveCaps.MaxPhysicalDamageBonus);
            MagicalDamageBonusPercent = Clamp01Max(MagicalDamageBonusPercent, AstralPassiveCaps.MaxMagicalDamageBonus);
            AllDamageReductionPercent = Clamp01Max(AllDamageReductionPercent, AstralPassiveCaps.MaxAllDamageReduction);
            PhysicalDamageReductionPercent = Clamp01Max(PhysicalDamageReductionPercent, AstralPassiveCaps.MaxPhysicalDamageReduction);
            CritChanceBonus = Clamp01Max(CritChanceBonus, AstralPassiveCaps.MaxCritChanceBonus);
            CritDamageBonusPercent = Clamp01Max(CritDamageBonusPercent, AstralPassiveCaps.MaxCritDamageBonus);
            HitChanceBonus = Clamp01Max(HitChanceBonus, AstralPassiveCaps.MaxHitChanceBonus);
            EvasionBonus = Clamp01Max(EvasionBonus, AstralPassiveCaps.MaxEvasionBonus);
            AttackSpeedBonusPercent = Clamp01Max(AttackSpeedBonusPercent, AstralPassiveCaps.MaxAttackSpeedBonus);
            CooldownReductionPercent = Clamp01Max(CooldownReductionPercent, AstralPassiveCaps.MaxCooldownReduction);
            FastCastBonusPercent = Clamp01Max(FastCastBonusPercent, AstralPassiveCaps.MaxFastCastBonus);
            MpCostDiscountPercent = Clamp01Max(MpCostDiscountPercent, AstralPassiveCaps.MaxMpCostDiscount);
            DefPenetrationPercent = Clamp01Max(DefPenetrationPercent, AstralPassiveCaps.MaxDefPenetration);
            MDefPenetrationPercent = Clamp01Max(MDefPenetrationPercent, AstralPassiveCaps.MaxMDefPenetration);
            HealingBonusPercent = Clamp01Max(HealingBonusPercent, AstralPassiveCaps.MaxHealingBonus);
            ElementalResistPercent = Clamp01Max(ElementalResistPercent, AstralPassiveCaps.MaxElementalResist);
            DebuffResistPercent = Clamp01Max(DebuffResistPercent, AstralPassiveCaps.MaxDebuffResist);
            HpRegenPerRoundPercent = Clamp01Max(HpRegenPerRoundPercent, AstralPassiveCaps.MaxHpRegenPerRound);
            MpRegenPerRoundPercent = Clamp01Max(MpRegenPerRoundPercent, AstralPassiveCaps.MaxMpRegenPerRound);
            ReflectMeleePercent = Clamp01Max(ReflectMeleePercent, AstralPassiveCaps.MaxReflectMelee);
            ExecuteBelow50HpBonusPercent = Clamp01Max(ExecuteBelow50HpBonusPercent, AstralPassiveCaps.MaxExecuteBelow50);
        }

        private static float Clamp01Max(float v, float max)
        {
            if (float.IsNaN(v) || float.IsInfinity(v) || v <= 0f) return 0f;
            return v > max ? max : v;
        }
    }

    /// <summary>
    /// Catálogo autoritativo dos 5 Tabuleiros Cósmicos da Matriz Astral (235 nós no total · 47 por tabuleiro).
    /// Geometria simétrica 9x7 com corredores abertos, 1 Nó Origem central, 4 Nós Épicos cardinais e 4 Pedras-Chave nos cantos.
    /// </summary>
    public static class AstralPassiveCatalog
    {
        // Topologia 9x7 canônica ('O'=Origin, 'C'=Common, 'R'=Rare, 'E'=Epic, 'K'=Keystone, '.'=vazio)
        // Todos os 47 nós são conectados ortogonalmente ao nó central (4,3), oferecendo 2 rotas para cada Pedra-Chave.
        private static readonly string[] TopologyRows =
        {
            "KCR.E.RCK",
            "C.CRCRC.C",
            "RC..R..CR",
            "ECRCOCRCE",
            "RC..R..CR",
            "C.CRCRC.C",
            "KCR.E.RCK"
        };

        private static readonly List<AstralPassiveBoardDefinition> _boards;
        private static readonly Dictionary<AstralBoardId, AstralPassiveBoardDefinition> _boardById;
        private static readonly Dictionary<string, AstralPassiveNodeDefinition> _nodeById;

        static AstralPassiveCatalog()
        {
            _boards = new List<AstralPassiveBoardDefinition>(5);
            _boardById = new Dictionary<AstralBoardId, AstralPassiveBoardDefinition>();
            _nodeById = new Dictionary<string, AstralPassiveNodeDefinition>(StringComparer.OrdinalIgnoreCase);

            RegisterBoard(BuildBoard(
                AstralBoardId.AnuStellarForge, 5,
                "Anu", "Anu",
                "Anu — Forja Estelar", "Anu — Stellar Forge",
                "Tabuleiro da Matriz Astral imbuído com a centelha primordial de Anu. Refina o ritmo ofensivo, a precisão orbital e o impacto crítico de forma constante e disciplinada.",
                "Astral Matrix board infused with Anu's primordial spark. Refines offensive rhythm, orbital accuracy, and disciplined critical strikes.",
                "ATQ, Vel. de Ataque, Taxa Crítica e Precisão",
                "ATK, Attack Speed, Crit Chance & Accuracy",
                "#28E0FF"));

            RegisterBoard(BuildBoard(
                AstralBoardId.KoorRockAegis, 12,
                "Koor", "Koor",
                "Koor — Égide de Rocha", "Koor — Stone Aegis",
                "Forjado sob os bastiões subterrâneos de Khar-Dûn. Fortalece a estrutura vital, a defesa física e a resistência contra efeitos debilitantes em combates prolongados.",
                "Forged beneath Khar-Dûn's subterranean bastions. Reinforces vitality, physical defense, and resistance against debilitating effects in prolonged fights.",
                "HP Máx., Defesa, Mitigação Física e Regen. de HP",
                "Max HP, Defense, Physical Mitigation & HP Regen",
                "#E8A845"));

            RegisterBoard(BuildBoard(
                AstralBoardId.VaelTemporalFlow, 22,
                "Vael", "Vael",
                "Vael — Fluxo Temporal", "Vael — Temporal Flow",
                "Calibrado pelas engrenagens cósmicas de Vael-Mora. Acelera a cadência de conjuração, reduz recargas e mantém o reservatório de Éter sempre fluido.",
                "Calibrated by Vael-Mora's cosmic gears. Accelerates casting cadence, trims cooldowns, and keeps your Aether reserves flowing steadily.",
                "Redução de Recarga, Vel. Conjuração, MP e Economia",
                "Cooldown Reduction, Cast Speed, MP & Mana Economy",
                "#A855F7"));

            RegisterBoard(BuildBoard(
                AstralBoardId.AureaArcaneNexus, 35,
                "Aurea", "Aurea",
                "Aurea — Nexo Arcano", "Aurea — Arcane Nexus",
                "Inspirado na cúpula cristalina de Aurea Nexo. Amplifica o domínio mágico, a eficiência de curas, a penetração arcana e a proteção contra danos elementais.",
                "Inspired by Aurea Nexo's crystalline dome. Enhances arcane mastery, healing potency, defense penetration, and elemental warding.",
                "MAG, Cura, Penetração Arcana e Resist. Elemental",
                "MAG, Healing, Arcane Penetration & Elemental Resist",
                "#FACC15"));

            RegisterBoard(BuildBoard(
                AstralBoardId.AetherZeroHorizon, 50,
                "Éter", "Aether",
                "Éter — Horizonte Zero", "Aether — Zero Horizon",
                "Síntese equilibrada do Éter Partido para veteranos do cosmos. Combina mobilidade, esquiva tática, dano de finalização e atributos híbridos de alta precisão.",
                "Balanced synthesis of the Shattered Aether for cosmic veterans. Combines mobility, tactical evasion, execution precision, and hybrid refinements.",
                "Esquiva, Velocidade, Execução e Sinergia Híbrida",
                "Evasion, Speed, Execution & Hybrid Synergy",
                "#38BDF8"));
        }

        public static IReadOnlyList<AstralPassiveBoardDefinition> AllBoards => _boards;

        public static AstralPassiveBoardDefinition GetBoard(AstralBoardId id) =>
            _boardById.TryGetValue(id, out var b) ? b : _boards[0];

        public static AstralPassiveNodeDefinition GetNode(string nodeId) =>
            !string.IsNullOrEmpty(nodeId) && _nodeById.TryGetValue(nodeId, out var n) ? n : null;

        public static IEnumerable<AstralPassiveNodeDefinition> EnumerateAllNodes() => _nodeById.Values;

        private static void RegisterBoard(AstralPassiveBoardDefinition board)
        {
            _boards.Add(board);
            _boardById[board.BoardId] = board;
            for (int i = 0; i < board.Nodes.Count; i++)
                _nodeById[board.Nodes[i].Id] = board.Nodes[i];
        }

        private static AstralPassiveBoardDefinition BuildBoard(
            AstralBoardId boardId,
            int requiredLevel,
            string shortPt, string shortEn,
            string fullPt, string fullEn,
            string lorePt, string loreEn,
            string highlightsPt, string highlightsEn,
            string accentHex)
        {
            var board = new AstralPassiveBoardDefinition
            {
                BoardId = boardId,
                RequiredLevel = requiredLevel,
                ShortNamePt = shortPt,
                ShortNameEn = shortEn,
                FullTitlePt = fullPt,
                FullTitleEn = fullEn,
                LorePt = lorePt,
                LoreEn = loreEn,
                PrimaryHighlightsPt = highlightsPt,
                PrimaryHighlightsEn = highlightsEn,
                AccentHex = accentHex
            };

            string prefix = GetBoardPrefix(boardId);
            var grid = new AstralPassiveNodeDefinition[AstralPassiveBoardDefinition.GridColumns, AstralPassiveBoardDefinition.GridRows];
            int commonIdx = 0, rareIdx = 0, epicIdx = 0, keystoneIdx = 0;

            for (int r = 0; r < AstralPassiveBoardDefinition.GridRows; r++)
            {
                string rowPattern = TopologyRows[r];
                for (int c = 0; c < AstralPassiveBoardDefinition.GridColumns; c++)
                {
                    char ch = rowPattern[c];
                    if (ch == '.') continue;

                    AstralNodeTier tier = ch switch
                    {
                        'O' => AstralNodeTier.Origin,
                        'R' => AstralNodeTier.Rare,
                        'E' => AstralNodeTier.Epic,
                        'K' => AstralNodeTier.Keystone,
                        _ => AstralNodeTier.Common
                    };

                    string id = $"{prefix}_c{c}_r{r}";
                    var node = new AstralPassiveNodeDefinition
                    {
                        Id = id,
                        BoardId = boardId,
                        Col = c,
                        Row = r,
                        Tier = tier,
                        PointCost = tier switch
                        {
                            AstralNodeTier.Origin => 0,
                            AstralNodeTier.Common => 1,
                            AstralNodeTier.Rare => 2,
                            AstralNodeTier.Epic => 3,
                            AstralNodeTier.Keystone => 4,
                            _ => 1
                        }
                    };

                    switch (tier)
                    {
                        case AstralNodeTier.Origin:
                            PopulateOriginNode(node, boardId, shortPt, shortEn);
                            board.OriginNodeId = id;
                            break;
                        case AstralNodeTier.Common:
                            PopulateCommonNode(node, boardId, commonIdx++);
                            break;
                        case AstralNodeTier.Rare:
                            PopulateRareNode(node, boardId, rareIdx++);
                            break;
                        case AstralNodeTier.Epic:
                            PopulateEpicNode(node, boardId, epicIdx++);
                            break;
                        case AstralNodeTier.Keystone:
                            PopulateKeystoneNode(node, boardId, keystoneIdx++);
                            break;
                    }

                    grid[c, r] = node;
                    board.Nodes.Add(node);
                    board.Adjacency[id] = new List<string>(4);
                }
            }

            // Conecta todos os pares ortogonalmente adjacentes na grade 9x7
            for (int r = 0; r < AstralPassiveBoardDefinition.GridRows; r++)
            {
                for (int c = 0; c < AstralPassiveBoardDefinition.GridColumns; c++)
                {
                    var a = grid[c, r];
                    if (a == null) continue;

                    if (c + 1 < AstralPassiveBoardDefinition.GridColumns && grid[c + 1, r] != null)
                        AddEdge(board, a.Id, grid[c + 1, r].Id);
                    if (r + 1 < AstralPassiveBoardDefinition.GridRows && grid[c, r + 1] != null)
                        AddEdge(board, a.Id, grid[c, r + 1].Id);
                }
            }

            return board;
        }

        private static void AddEdge(AstralPassiveBoardDefinition board, string a, string b)
        {
            board.Edges.Add(new AstralBoardEdge { FromNodeId = a, ToNodeId = b });
            board.Adjacency[a].Add(b);
            board.Adjacency[b].Add(a);
        }

        private static string GetBoardPrefix(AstralBoardId id) => id switch
        {
            AstralBoardId.AnuStellarForge => "anu",
            AstralBoardId.KoorRockAegis => "koor",
            AstralBoardId.VaelTemporalFlow => "vael",
            AstralBoardId.AureaArcaneNexus => "aurea",
            AstralBoardId.AetherZeroHorizon => "aether",
            _ => "anu"
        };

        private static void PopulateOriginNode(AstralPassiveNodeDefinition n, AstralBoardId b, string shortPt, string shortEn)
        {
            n.Archetype = AstralNodeArchetype.Core;
            n.TitlePt = $"{shortPt} — Núcleo de Origem";
            n.TitleEn = $"{shortEn} — Origin Core";
            switch (b)
            {
                case AstralBoardId.AnuStellarForge:
                    n.DescriptionPt = "Ponto focal da Forja Estelar de Anu. Ativo automaticamente no Nv. 5 para iniciar conexões na constelação.";
                    n.DescriptionEn = "Focal point of Anu's Stellar Forge. Automatically active at Lv. 5 to branch into the constellation.";
                    break;
                case AstralBoardId.KoorRockAegis:
                    n.DescriptionPt = "Núcleo mineral da Égide de Koor. Ativo automaticamente no Nv. 12 para iniciar conexões na constelação.";
                    n.DescriptionEn = "Mineral core of Koor's Aegis. Automatically active at Lv. 12 to branch into the constellation.";
                    break;
                case AstralBoardId.VaelTemporalFlow:
                    n.DescriptionPt = "Relógio primordial do Fluxo de Vael. Ativo automaticamente no Nv. 22 para iniciar conexões na constelação.";
                    n.DescriptionEn = "Primordial clock of Vael's Flow. Automatically active at Lv. 22 to branch into the constellation.";
                    break;
                case AstralBoardId.AureaArcaneNexus:
                    n.DescriptionPt = "Cristal central do Nexo de Aurea. Ativo automaticamente no Nv. 35 para iniciar conexões na constelação.";
                    n.DescriptionEn = "Central crystal of Aurea's Nexus. Automatically active at Lv. 35 to branch into the constellation.";
                    break;
                default:
                    n.DescriptionPt = "Convergência do Horizonte Zero do Éter Partido. Ativo automaticamente no Nv. 50 para iniciar conexões na constelação.";
                    n.DescriptionEn = "Convergence of the Shattered Aether's Zero Horizon. Automatically active at Lv. 50 to branch into the constellation.";
                    break;
            }
        }

        private static void PopulateCommonNode(AstralPassiveNodeDefinition n, AstralBoardId b, int idx)
        {
            int m = idx % 4;
            switch (b)
            {
                case AstralBoardId.AnuStellarForge:
                    if (m == 0) { n.Archetype = AstralNodeArchetype.Offense; n.BonusAtk = 3; n.TitlePt = "Fio Estelar"; n.TitleEn = "Stellar Edge"; n.DescriptionPt = "Afia os golpes físicos com micro-filamentos de luz estelar."; n.DescriptionEn = "Sharpens physical strikes with starlight filaments."; }
                    else if (m == 1) { n.Archetype = AstralNodeArchetype.Vitality; n.BonusMaxHp = 20; n.TitlePt = "Pulso de Vigor"; n.TitleEn = "Vigor Pulse"; n.DescriptionPt = "Estabiliza o fluxo vital do combatente em batalha."; n.DescriptionEn = "Stabilizes the combatant's vital flow in battle."; }
                    else if (m == 2) { n.Archetype = AstralNodeArchetype.Offense; n.BonusAtk = 2; n.BonusSpeed = 1; n.TitlePt = "Passo Cinético"; n.TitleEn = "Kinetic Stride"; n.DescriptionPt = "Coordena impulsos ofensivos com agilidade leve."; n.DescriptionEn = "Coordinates offensive impulses with light agility."; }
                    else { n.Archetype = AstralNodeArchetype.Defense; n.BonusDef = 2; n.TitlePt = "Placa de Liga Leve"; n.TitleEn = "Alloy Plating"; n.DescriptionPt = "Reforça a guarda com micro-escudo de liga orbital."; n.DescriptionEn = "Reinforces guard with an orbital alloy micro-plate."; }
                    break;

                case AstralBoardId.KoorRockAegis:
                    if (m == 0) { n.Archetype = AstralNodeArchetype.Vitality; n.BonusMaxHp = 26; n.TitlePt = "Veio de Basalto"; n.TitleEn = "Basalt Vein"; n.DescriptionPt = "Eleva a reserva de vida com a densidade das cavernas de Koor."; n.DescriptionEn = "Raises health reserves with the density of Koor's caverns."; }
                    else if (m == 1) { n.Archetype = AstralNodeArchetype.Defense; n.BonusDef = 3; n.TitlePt = "Couraça de Granito"; n.TitleEn = "Granite Shell"; n.DescriptionPt = "Adensa a defesa física contra golpes diretos."; n.DescriptionEn = "Hardens physical defense against direct blows."; }
                    else if (m == 2) { n.Archetype = AstralNodeArchetype.Vitality; n.BonusMaxHp = 18; n.BonusDef = 1; n.TitlePt = "Raiz Inabalável"; n.TitleEn = "Unshaken Root"; n.DescriptionPt = "Combina resiliência vital e postura defensiva firme."; n.DescriptionEn = "Combines vital resilience with steady defensive posture."; }
                    else { n.Archetype = AstralNodeArchetype.Arcane; n.BonusMaxMp = 10; n.BonusDef = 1; n.TitlePt = "Selo de Quartzo"; n.TitleEn = "Quartz Seal"; n.DescriptionPt = "Mantém a defesa equilibrada com reserva extra de Éter."; n.DescriptionEn = "Balances defense with a modest reserve of Aether."; }
                    break;

                case AstralBoardId.VaelTemporalFlow:
                    if (m == 0) { n.Archetype = AstralNodeArchetype.Temporal; n.BonusMaxMp = 14; n.TitlePt = "Ampulheta de Éter"; n.TitleEn = "Aether Hourglass"; n.DescriptionPt = "Expande o reservatório de mana para rotações longas."; n.DescriptionEn = "Expands mana pool for sustained skill rotations."; }
                    else if (m == 1) { n.Archetype = AstralNodeArchetype.Temporal; n.BonusSpeed = 1; n.BonusMaxMp = 8; n.TitlePt = "Compasso Crono"; n.TitleEn = "Chrono Beat"; n.DescriptionPt = "Ajusta o compasso de resposta em combate."; n.DescriptionEn = "Tunes combat reaction cadence."; }
                    else if (m == 2) { n.Archetype = AstralNodeArchetype.Arcane; n.BonusMag = 3; n.TitlePt = "Elo do Pêndulo"; n.TitleEn = "Pendulum Link"; n.DescriptionPt = "Canaliza energia temporal em poder arcano moderado."; n.DescriptionEn = "Channels temporal energy into steady arcane power."; }
                    else { n.Archetype = AstralNodeArchetype.Vitality; n.BonusMaxHp = 18; n.BonusMaxMp = 8; n.TitlePt = "Equilíbrio de Fases"; n.TitleEn = "Phase Balance"; n.DescriptionPt = "Harmoniza vida e mana sem excessos."; n.DescriptionEn = "Harmonizes health and mana cleanly."; }
                    break;

                case AstralBoardId.AureaArcaneNexus:
                    if (m == 0) { n.Archetype = AstralNodeArchetype.Arcane; n.BonusMag = 3; n.TitlePt = "Lente Prismática"; n.TitleEn = "Prismatic Lens"; n.DescriptionPt = "Focaliza o poder mágico através de cristais puros."; n.DescriptionEn = "Focuses magical power through pure crystals."; }
                    else if (m == 1) { n.Archetype = AstralNodeArchetype.Arcane; n.BonusMaxMp = 14; n.TitlePt = "Cálice Estelar"; n.TitleEn = "Starlight Chalice"; n.DescriptionPt = "Amplia a capacidade de mana do canalizador."; n.DescriptionEn = "Expands the channeler's mana capacity."; }
                    else if (m == 2) { n.Archetype = AstralNodeArchetype.Vitality; n.BonusMaxHp = 20; n.BonusMag = 1; n.TitlePt = "Trama Dourada"; n.TitleEn = "Golden Weave"; n.DescriptionPt = "Sustenta o corpo enquanto fortalece a sintonia arcana."; n.DescriptionEn = "Sustains the body while reinforcing arcane attunement."; }
                    else { n.Archetype = AstralNodeArchetype.Defense; n.BonusDef = 2; n.BonusMaxMp = 8; n.TitlePt = "Véu de Aurea"; n.TitleEn = "Veil of Aurea"; n.DescriptionPt = "Proteção sutil contra impactos físicos durante conjurações."; n.DescriptionEn = "Subtle physical protection while channeling."; }
                    break;

                default: // AetherZeroHorizon
                    if (m == 0) { n.Archetype = AstralNodeArchetype.Offense; n.BonusAtk = 2; n.BonusMag = 2; n.TitlePt = "Fração Dual"; n.TitleEn = "Dual Fraction"; n.DescriptionPt = "Refina simultaneamente força física e potência arcana."; n.DescriptionEn = "Simultaneously refines physical and arcane output."; }
                    else if (m == 1) { n.Archetype = AstralNodeArchetype.Vitality; n.BonusMaxHp = 24; n.BonusDef = 1; n.TitlePt = "Casco do Horizonte"; n.TitleEn = "Horizon Hull"; n.DescriptionPt = "Resistência estrutural calibrada para zonas de endgame."; n.DescriptionEn = "Structural resilience calibrated for endgame zones."; }
                    else if (m == 2) { n.Archetype = AstralNodeArchetype.Temporal; n.BonusSpeed = 1; n.BonusAtk = 2; n.TitlePt = "Vetor de Órbita"; n.TitleEn = "Orbital Vector"; n.DescriptionPt = "Agilidade tática associada a golpes precisos."; n.DescriptionEn = "Tactical agility paired with crisp strikes."; }
                    else { n.Archetype = AstralNodeArchetype.Arcane; n.BonusMaxMp = 12; n.BonusMag = 2; n.TitlePt = "Eco Sideral"; n.TitleEn = "Sidereal Echo"; n.DescriptionPt = "Reserva etérea estável para combates prolongados."; n.DescriptionEn = "Steady ethereal reserve for extended engagements."; }
                    break;
            }
        }

        private static void PopulateRareNode(AstralPassiveNodeDefinition n, AstralBoardId b, int idx)
        {
            int m = idx % 4;
            switch (b)
            {
                case AstralBoardId.AnuStellarForge:
                    if (m == 0) { n.Archetype = AstralNodeArchetype.Precision; n.CritChanceBonus = 0.006f; n.TitlePt = "Mira Constelar"; n.TitleEn = "Constellation Sight"; n.DescriptionPt = "Aumenta sutilmente a chance de acertar pontos vitais."; n.DescriptionEn = "Subtly increases chance to strike vital points."; }
                    else if (m == 1) { n.Archetype = AstralNodeArchetype.Temporal; n.AttackSpeedBonusPercent = 0.008f; n.TitlePt = "Cadência Solar"; n.TitleEn = "Solar Cadence"; n.DescriptionPt = "Acelera levemente a cadência de ataques básicos."; n.DescriptionEn = "Lightly accelerates basic attack cadence."; }
                    else if (m == 2) { n.Archetype = AstralNodeArchetype.Precision; n.HitChanceBonus = 0.008f; n.BonusAtk = 2; n.TitlePt = "Rastreio Orbital"; n.TitleEn = "Orbital Tracking"; n.DescriptionPt = "Reduz erros contra inimigos ágeis e esquivos."; n.DescriptionEn = "Reduces misses against agile, evasive foes."; }
                    else { n.Archetype = AstralNodeArchetype.Offense; n.CritDamageBonusPercent = 0.012f; n.TitlePt = "Centelha de Impacto"; n.TitleEn = "Impact Spark"; n.DescriptionPt = "Eleva moderadamente o multiplicador de acertos críticos."; n.DescriptionEn = "Moderately raises critical hit damage multiplier."; }
                    break;

                case AstralBoardId.KoorRockAegis:
                    if (m == 0) { n.Archetype = AstralNodeArchetype.Defense; n.PhysicalDamageReductionPercent = 0.008f; n.TitlePt = "Armadura de Proteção"; n.TitleEn = "Warding Armor"; n.DescriptionPt = "Amortece parte do dano físico recebido em cada impacto."; n.DescriptionEn = "Cushions a portion of incoming physical damage."; }
                    else if (m == 1) { n.Archetype = AstralNodeArchetype.Defense; n.DebuffResistPercent = 0.010f; n.TitlePt = "Firmeza do Anão"; n.TitleEn = "Dwarven Poise"; n.DescriptionPt = "Dificulta que venenos e controles se fixem no herói."; n.DescriptionEn = "Makes poisons and crowd controls harder to stick."; }
                    else if (m == 2) { n.Archetype = AstralNodeArchetype.Vitality; n.ElementalResistPercent = 0.010f; n.TitlePt = "Isolamento Térmico"; n.TitleEn = "Thermal Ward"; n.DescriptionPt = "Atenua levemente danos elementais de fogo, gelo e raio."; n.DescriptionEn = "Lightly dampens elemental fire, ice, and lightning damage."; }
                    else { n.Archetype = AstralNodeArchetype.Vitality; n.HpRegenPerRoundPercent = 0.003f; n.BonusMaxHp = 18; n.TitlePt = "Sopro Regenerativo"; n.TitleEn = "Regenerative Breath"; n.DescriptionPt = "Recuperação contínua e moderada de vida durante a luta."; n.DescriptionEn = "Steady, moderate health recovery during battle."; }
                    break;

                case AstralBoardId.VaelTemporalFlow:
                    if (m == 0) { n.Archetype = AstralNodeArchetype.Temporal; n.CooldownReductionPercent = 0.008f; n.TitlePt = "Atalho Temporal"; n.TitleEn = "Temporal Shortcut"; n.DescriptionPt = "Encurta levemente o tempo de recarga das habilidades."; n.DescriptionEn = "Lightly trims active skill cooldowns."; }
                    else if (m == 1) { n.Archetype = AstralNodeArchetype.Temporal; n.FastCastBonusPercent = 0.010f; n.TitlePt = "Sinapse Acelerada"; n.TitleEn = "Accelerated Synapse"; n.DescriptionPt = "Reduz o tempo de conjuração de magias canalizadas."; n.DescriptionEn = "Reduces casting time of channeled spells."; }
                    else if (m == 2) { n.Archetype = AstralNodeArchetype.Arcane; n.MpCostDiscountPercent = 0.010f; n.TitlePt = "Eficiência de Éter"; n.TitleEn = "Aether Efficiency"; n.DescriptionPt = "Diminui o consumo de mana ao ativar habilidades."; n.DescriptionEn = "Lowers mana consumption when activating skills."; }
                    else { n.Archetype = AstralNodeArchetype.Arcane; n.MpRegenPerRoundPercent = 0.003f; n.BonusMaxMp = 10; n.TitlePt = "Maré Arcana"; n.TitleEn = "Arcane Tide"; n.DescriptionPt = "Restaura fração constante de mana durante o combate."; n.DescriptionEn = "Restores a steady trickle of mana during combat."; }
                    break;

                case AstralBoardId.AureaArcaneNexus:
                    if (m == 0) { n.Archetype = AstralNodeArchetype.Arcane; n.MDefPenetrationPercent = 0.008f; n.TitlePt = "Fenda Mágica"; n.TitleEn = "Arcane Rift"; n.DescriptionPt = "Ignora pequena parcela da resistência mágica inimiga."; n.DescriptionEn = "Ignores a small fraction of enemy magic defense."; }
                    else if (m == 1) { n.Archetype = AstralNodeArchetype.Vitality; n.HealingBonusPercent = 0.012f; n.TitlePt = "Bálsamo Estelar"; n.TitleEn = "Starlight Balm"; n.DescriptionPt = "Aprimora moderadamente a potência de curas."; n.DescriptionEn = "Moderately enhances healing potency."; }
                    else if (m == 2) { n.Archetype = AstralNodeArchetype.Defense; n.ElementalResistPercent = 0.010f; n.TitlePt = "Refração Cósmica"; n.TitleEn = "Cosmic Refraction"; n.DescriptionPt = "Dispersa pequena fração de energia elemental recebida."; n.DescriptionEn = "Disperses a small fraction of incoming elemental damage."; }
                    else { n.Archetype = AstralNodeArchetype.Precision; n.CritChanceBonus = 0.006f; n.BonusMag = 2; n.TitlePt = "Foco Cristalino"; n.TitleEn = "Crystalline Focus"; n.DescriptionPt = "Eleva a precisão crítica de habilidades e feitiços."; n.DescriptionEn = "Improves critical precision of skills and spells."; }
                    break;

                default: // AetherZeroHorizon
                    if (m == 0) { n.Archetype = AstralNodeArchetype.Precision; n.EvasionBonus = 0.007f; n.TitlePt = "Desvio de Fase"; n.TitleEn = "Phase Sidestep"; n.DescriptionPt = "Pequena chance adicional de esquivar de ataques diretos."; n.DescriptionEn = "Modest extra chance to evade direct attacks."; }
                    else if (m == 1) { n.Archetype = AstralNodeArchetype.Offense; n.DefPenetrationPercent = 0.008f; n.TitlePt = "Ruptura Orbital"; n.TitleEn = "Orbital Breach"; n.DescriptionPt = "Perfura pequena fração da armadura do alvo."; n.DescriptionEn = "Pierces a small fraction of target armor."; }
                    else if (m == 2) { n.Archetype = AstralNodeArchetype.Temporal; n.AttackSpeedBonusPercent = 0.007f; n.FastCastBonusPercent = 0.007f; n.TitlePt = "Harmonia de Combate"; n.TitleEn = "Combat Harmony"; n.DescriptionPt = "Acelera suavemente ataques básicos e conjurações."; n.DescriptionEn = "Smoothly accelerates both basic attacks and casts."; }
                    else { n.Archetype = AstralNodeArchetype.Defense; n.AllDamageReductionPercent = 0.007f; n.TitlePt = "Escudo de Gravidade"; n.TitleEn = "Gravity Screen"; n.DescriptionPt = "Redução discreta sobre todo dano físico e mágico."; n.DescriptionEn = "Discreet reduction to all physical and magical damage."; }
                    break;
            }
        }

        private static void PopulateEpicNode(AstralPassiveNodeDefinition n, AstralBoardId b, int idx)
        {
            int m = idx % 4;
            switch (b)
            {
                case AstralBoardId.AnuStellarForge:
                    if (m == 0) { n.Archetype = AstralNodeArchetype.Offense; n.PhysicalDamageBonusPercent = 0.015f; n.BonusAtk = 3; n.TitlePt = "Núcleo da Lâmina"; n.TitleEn = "Blade Core"; n.DescriptionPt = "Refina a técnica ofensiva aumentando o dano físico de forma controlada."; n.DescriptionEn = "Refines offensive technique for controlled physical damage gain."; }
                    else if (m == 1) { n.Archetype = AstralNodeArchetype.Precision; n.CritDamageBonusPercent = 0.020f; n.CritChanceBonus = 0.005f; n.TitlePt = "Brilho da Precisão"; n.TitleEn = "Precision Flare"; n.DescriptionPt = "Amplifica impactos críticos mantendo a curva de dano equilibrada."; n.DescriptionEn = "Amplifies critical hits while keeping damage curves balanced."; }
                    else if (m == 2) { n.Archetype = AstralNodeArchetype.Temporal; n.AttackSpeedBonusPercent = 0.012f; n.HitChanceBonus = 0.010f; n.TitlePt = "Ritmo Estelar"; n.TitleEn = "Stellar Rhythm"; n.DescriptionPt = "Combina cadência fluida com excelente taxa de acerto."; n.DescriptionEn = "Combines fluid attack cadence with reliable hit rate."; }
                    else { n.Archetype = AstralNodeArchetype.Offense; n.DefPenetrationPercent = 0.015f; n.BonusAtk = 2; n.TitlePt = "Quebra-Carapaça"; n.TitleEn = "Shell Breaker"; n.DescriptionPt = "Eficaz contra chefes e monstros blindados de alto nível."; n.DescriptionEn = "Effective against armored monsters and high-level bosses."; }
                    break;

                case AstralBoardId.KoorRockAegis:
                    if (m == 0) { n.Archetype = AstralNodeArchetype.Defense; n.AllDamageReductionPercent = 0.012f; n.BonusDef = 3; n.TitlePt = "Bastião Sideral"; n.TitleEn = "Sidereal Bastion"; n.DescriptionPt = "Mitigação global estável para resistir a investidas pesadas."; n.DescriptionEn = "Steady global mitigation against heavy assaults."; }
                    else if (m == 1) { n.Archetype = AstralNodeArchetype.Vitality; n.BonusMaxHp = 45; n.HpRegenPerRoundPercent = 0.004f; n.TitlePt = "Coração Mineral"; n.TitleEn = "Mineral Heart"; n.DescriptionPt = "Sustentação vital reforçada para combates longos."; n.DescriptionEn = "Reinforced vital sustain for lengthy battles."; }
                    else if (m == 2) { n.Archetype = AstralNodeArchetype.Defense; n.PhysicalDamageReductionPercent = 0.015f; n.ReflectMeleePercent = 0.015f; n.TitlePt = "Escudo de Espinhos"; n.TitleEn = "Thorn Aegis"; n.DescriptionPt = "Reduz impactos físicos e devolve pequena fração ao atacante próximo."; n.DescriptionEn = "Reduces physical hits and returns a small fraction to melee attackers."; }
                    else { n.Archetype = AstralNodeArchetype.Defense; n.DebuffResistPercent = 0.018f; n.ElementalResistPercent = 0.012f; n.TitlePt = "Vontade de Ferro"; n.TitleEn = "Iron Will"; n.DescriptionPt = "Blindagem mental e elemental contra aflições de chefes."; n.DescriptionEn = "Mental and elemental resilience against boss afflictions."; }
                    break;

                case AstralBoardId.VaelTemporalFlow:
                    if (m == 0) { n.Archetype = AstralNodeArchetype.Temporal; n.CooldownReductionPercent = 0.015f; n.BonusMaxMp = 15; n.TitlePt = "Ressonância Crono"; n.TitleEn = "Chrono Resonance"; n.DescriptionPt = "Reduz o intervalo entre habilidades mantendo o ritmo tático."; n.DescriptionEn = "Reduces intervals between skills while preserving tactical pacing."; }
                    else if (m == 1) { n.Archetype = AstralNodeArchetype.Temporal; n.FastCastBonusPercent = 0.018f; n.MpCostDiscountPercent = 0.010f; n.TitlePt = "Conjuração Líquida"; n.TitleEn = "Fluid Casting"; n.DescriptionPt = "Torna magias com tempo de conjuração mais ágeis e econômicas."; n.DescriptionEn = "Makes cast-time spells nimbler and more economical."; }
                    else if (m == 2) { n.Archetype = AstralNodeArchetype.Arcane; n.MpRegenPerRoundPercent = 0.005f; n.MpCostDiscountPercent = 0.012f; n.TitlePt = "Fonte do Tempo"; n.TitleEn = "Well of Time"; n.DescriptionPt = "Garante sustentabilidade de mana sem eliminar o gerenciamento."; n.DescriptionEn = "Supports mana sustainability without trivializing management."; }
                    else { n.Archetype = AstralNodeArchetype.Temporal; n.BonusSpeed = 2; n.CooldownReductionPercent = 0.010f; n.TitlePt = "Impulso Orbital"; n.TitleEn = "Orbital Impulse"; n.DescriptionPt = "Mais iniciativa e fluidez nas rotações de batalha."; n.DescriptionEn = "Extra initiative and smoother battle rotations."; }
                    break;

                case AstralBoardId.AureaArcaneNexus:
                    if (m == 0) { n.Archetype = AstralNodeArchetype.Arcane; n.MagicalDamageBonusPercent = 0.015f; n.BonusMag = 3; n.TitlePt = "Fulgor Arcano"; n.TitleEn = "Arcane Radiance"; n.DescriptionPt = "Eleva o poder mágico com constância e elegância."; n.DescriptionEn = "Raises magical potency with steady elegance."; }
                    else if (m == 1) { n.Archetype = AstralNodeArchetype.Vitality; n.HealingBonusPercent = 0.025f; n.BonusMaxMp = 16; n.TitlePt = "Graça de Aurea"; n.TitleEn = "Grace of Aurea"; n.DescriptionPt = "Amplifica curas próprias e aliadas de forma equilibrada."; n.DescriptionEn = "Enhances self and ally healing in a balanced way."; }
                    else if (m == 2) { n.Archetype = AstralNodeArchetype.Arcane; n.MDefPenetrationPercent = 0.015f; n.CritDamageBonusPercent = 0.015f; n.TitlePt = "Raio Prismático"; n.TitleEn = "Prismatic Ray"; n.DescriptionPt = "Perfura barreiras mágicas de chefes elementais."; n.DescriptionEn = "Pierces magical barriers of elemental bosses."; }
                    else { n.Archetype = AstralNodeArchetype.Defense; n.ElementalResistPercent = 0.020f; n.BonusMaxHp = 28; n.TitlePt = "Cúpula de Luz"; n.TitleEn = "Light Dome"; n.DescriptionPt = "Proteção equilibrada contra tempestades elementais."; n.DescriptionEn = "Balanced ward against elemental storms."; }
                    break;

                default: // AetherZeroHorizon
                    if (m == 0) { n.Archetype = AstralNodeArchetype.Offense; n.ExecuteBelow50HpBonusPercent = 0.025f; n.BonusAtk = 2; n.TitlePt = "Selo de Finalização"; n.TitleEn = "Finisher Seal"; n.DescriptionPt = "Bônus tático moderado contra alvos abaixo de 50% de vida."; n.DescriptionEn = "Moderate tactical bonus against targets below 50% HP."; }
                    else if (m == 1) { n.Archetype = AstralNodeArchetype.Precision; n.EvasionBonus = 0.012f; n.BonusSpeed = 2; n.TitlePt = "Reflexo do Vácuo"; n.TitleEn = "Void Reflex"; n.DescriptionPt = "Agilidade apurada para esquivar de golpes previsíveis."; n.DescriptionEn = "Refined agility to sidestep telegraphed blows."; }
                    else if (m == 2) { n.Archetype = AstralNodeArchetype.Arcane; n.PhysicalDamageBonusPercent = 0.012f; n.MagicalDamageBonusPercent = 0.012f; n.TitlePt = "Convergência Etérea"; n.TitleEn = "Ethereal Convergence"; n.DescriptionPt = "Fortalece igualmente estilos físicos, mágicos e híbridos."; n.DescriptionEn = "Equally strengthens physical, magical, and hybrid playstyles."; }
                    else { n.Archetype = AstralNodeArchetype.Defense; n.AllDamageReductionPercent = 0.012f; n.BonusMaxHp = 35; n.TitlePt = "Estabilidade Zero"; n.TitleEn = "Zero Stability"; n.DescriptionPt = "Ancora a defesa geral nas fases mais avançadas."; n.DescriptionEn = "Anchors overall defense in the deepest late-game zones."; }
                    break;
            }
        }

        private static void PopulateKeystoneNode(AstralPassiveNodeDefinition n, AstralBoardId b, int idx)
        {
            n.Archetype = AstralNodeArchetype.Keystone;
            switch (b)
            {
                case AstralBoardId.AnuStellarForge:
                    if (idx == 0)
                    {
                        n.TitlePt = "Ápice: Lâmina Solar"; n.TitleEn = "Keystone: Solar Blade";
                        n.PhysicalDamageBonusPercent = 0.025f; n.AttackSpeedBonusPercent = 0.015f; n.CritDamageBonusPercent = 0.020f;
                        n.KeystoneInternalCooldownSeconds = 6f;
                        n.DescriptionPt = "Canaliza a forja de Anu: +2,5% Dano Físico, +1,5% Vel. Ataque e +2% Dano Crítico.";
                        n.DescriptionEn = "Channels Anu's forge: +2.5% Physical Damage, +1.5% Attack Speed, and +2% Crit Damage.";
                    }
                    else if (idx == 1)
                    {
                        n.TitlePt = "Ápice: Mira Orbital"; n.TitleEn = "Keystone: Orbital Aim";
                        n.CritChanceBonus = 0.012f; n.HitChanceBonus = 0.020f; n.CritDamageBonusPercent = 0.025f;
                        n.KeystoneInternalCooldownSeconds = 8f;
                        n.DescriptionPt = "Calibração estelar cirúrgica: +1,2% Taxa Crítica, +2% Precisão e +2,5% Dano Crítico.";
                        n.DescriptionEn = "Surgical stellar calibration: +1.2% Crit Chance, +2% Accuracy, and +2.5% Crit Damage.";
                    }
                    else if (idx == 2)
                    {
                        n.TitlePt = "Ápice: Ritmo Vanguardista"; n.TitleEn = "Keystone: Vanguard Tempo";
                        n.AttackSpeedBonusPercent = 0.015f; n.DefPenetrationPercent = 0.018f; n.BonusAtk = 5;
                        n.KeystoneInternalCooldownSeconds = 6f;
                        n.DescriptionPt = "Pressão contínua contra defesas pesadas: +5 ATQ, +1,5% Vel. Ataque e +1,8% Penetração DEF.";
                        n.DescriptionEn = "Steady pressure against heavy armor: +5 ATK, +1.5% Attack Speed, and +1.8% DEF Penetration.";
                    }
                    else
                    {
                        n.TitlePt = "Ápice: Eco da Forja"; n.TitleEn = "Keystone: Echo of the Forge";
                        n.ExecuteBelow50HpBonusPercent = 0.025f; n.PhysicalDamageBonusPercent = 0.020f; n.BonusMaxHp = 30;
                        n.KeystoneInternalCooldownSeconds = 10f;
                        n.DescriptionPt = "Golpes firmes no clímax do duelo: +2% Dano Físico, +2,5% Dano abaixo de 50% HP e +30 HP.";
                        n.DescriptionEn = "Decisive strikes late in battle: +2% Physical Damage, +2.5% Damage below 50% HP, and +30 HP.";
                    }
                    break;

                case AstralBoardId.KoorRockAegis:
                    if (idx == 0)
                    {
                        n.TitlePt = "Ápice: Égide de Basalto"; n.TitleEn = "Keystone: Basalt Aegis";
                        n.PhysicalDamageReductionPercent = 0.020f; n.BonusDef = 6; n.BonusMaxHp = 50;
                        n.KeystoneInternalCooldownSeconds = 8f;
                        n.DescriptionPt = "Defesa rochosa impecável: -2% Dano Físico sofrido, +6 DEF e +50 HP Máx.";
                        n.DescriptionEn = "Unwavering rock defense: -2% Physical Damage taken, +6 DEF, and +50 Max HP.";
                    }
                    else if (idx == 1)
                    {
                        n.TitlePt = "Ápice: Bastião Vital"; n.TitleEn = "Keystone: Vital Bastion";
                        n.HpRegenPerRoundPercent = 0.005f; n.HealingBonusPercent = 0.030f; n.BonusMaxHp = 45;
                        n.KeystoneInternalCooldownSeconds = 10f;
                        n.DescriptionPt = "Recuperação constante sob pressão: +0,5% Regen. HP/rodada, +3% Cura e +45 HP Máx.";
                        n.DescriptionEn = "Steady recovery under pressure: +0.5% HP Regen/round, +3% Healing, and +45 Max HP.";
                    }
                    else if (idx == 2)
                    {
                        n.TitlePt = "Ápice: Muralha Antigravidade"; n.TitleEn = "Keystone: Antigravity Wall";
                        n.AllDamageReductionPercent = 0.018f; n.DebuffResistPercent = 0.025f; n.BonusDef = 5;
                        n.KeystoneInternalCooldownSeconds = 12f;
                        n.DescriptionPt = "Campo estabilizador equilibrado: -1,8% Todo Dano sofrido, +2,5% Resist. Debuffs e +5 DEF.";
                        n.DescriptionEn = "Balanced stabilizing field: -1.8% All Damage taken, +2.5% Debuff Resist, and +5 DEF.";
                    }
                    else
                    {
                        n.TitlePt = "Ápice: Contra-Pulso Mineral"; n.TitleEn = "Keystone: Mineral Counterpulse";
                        n.ReflectMeleePercent = 0.030f; n.BonusDef = 6; n.BonusMaxHp = 35;
                        n.KeystoneInternalCooldownSeconds = 5f;
                        n.DescriptionPt = "Devolve impacto controlado a atacantes próximos: +3% Refletir Corpo-a-Corpo, +6 DEF e +35 HP.";
                        n.DescriptionEn = "Returns controlled impact to nearby attackers: +3% Melee Reflect, +6 DEF, and +35 HP.";
                    }
                    break;

                case AstralBoardId.VaelTemporalFlow:
                    if (idx == 0)
                    {
                        n.TitlePt = "Ápice: Aceleração Crono"; n.TitleEn = "Keystone: Chrono Acceleration";
                        n.CooldownReductionPercent = 0.020f; n.FastCastBonusPercent = 0.022f;
                        n.KeystoneInternalCooldownSeconds = 8f;
                        n.DescriptionPt = "Fluxo temporal refinado: +2% Redução de Recarga e +2,2% Velocidade de Conjuração.";
                        n.DescriptionEn = "Refined temporal flow: +2% Cooldown Reduction and +2.2% Cast Speed.";
                    }
                    else if (idx == 1)
                    {
                        n.TitlePt = "Ápice: Poço do Éter"; n.TitleEn = "Keystone: Well of Aether";
                        n.MpRegenPerRoundPercent = 0.006f; n.MpCostDiscountPercent = 0.025f; n.BonusMaxMp = 25;
                        n.KeystoneInternalCooldownSeconds = 8f;
                        n.DescriptionPt = "Fluxo econômico de mana: +0,6% Regen. MP/rodada, -2,5% Custo de MP e +25 MP Máx.";
                        n.DescriptionEn = "Economical mana flow: +0.6% MP Regen/round, -2.5% MP Cost, and +25 Max MP.";
                    }
                    else if (idx == 2)
                    {
                        n.TitlePt = "Ápice: Relógio Estelar"; n.TitleEn = "Keystone: Stellar Clockwork";
                        n.FastCastBonusPercent = 0.018f; n.AttackSpeedBonusPercent = 0.015f; n.BonusSpeed = 2;
                        n.KeystoneInternalCooldownSeconds = 6f;
                        n.DescriptionPt = "Sincroniza ataques e feitiços: +1,8% Vel. Conjuração, +1,5% Vel. Ataque e +2 Velocidade.";
                        n.DescriptionEn = "Synchronizes attacks and spells: +1.8% Cast Speed, +1.5% Attack Speed, and +2 SPD.";
                    }
                    else
                    {
                        n.TitlePt = "Ápice: Fenda de Economia"; n.TitleEn = "Keystone: Rift of Economy";
                        n.CooldownReductionPercent = 0.018f; n.MpCostDiscountPercent = 0.020f; n.BonusMaxMp = 20;
                        n.KeystoneInternalCooldownSeconds = 10f;
                        n.DescriptionPt = "Rotações sustentáveis em batalhas longas: +1,8% Recarga, -2% Custo de MP e +20 MP Máx.";
                        n.DescriptionEn = "Sustainable rotations in long fights: +1.8% CDR, -2% MP Cost, and +20 Max MP.";
                    }
                    break;

                case AstralBoardId.AureaArcaneNexus:
                    if (idx == 0)
                    {
                        n.TitlePt = "Ápice: Lente do Nexo"; n.TitleEn = "Keystone: Nexus Lens";
                        n.MagicalDamageBonusPercent = 0.025f; n.MDefPenetrationPercent = 0.020f; n.BonusMag = 5;
                        n.KeystoneInternalCooldownSeconds = 6f;
                        n.DescriptionPt = "Foco arcano preciso: +2,5% Dano Mágico, +2% Penetração Mágica e +5 MAG.";
                        n.DescriptionEn = "Precise arcane focus: +2.5% Magical Damage, +2% MDEF Penetration, and +5 MAG.";
                    }
                    else if (idx == 1)
                    {
                        n.TitlePt = "Ápice: Sinfonia Curativa"; n.TitleEn = "Keystone: Healing Symphony";
                        n.HealingBonusPercent = 0.040f; n.MpRegenPerRoundPercent = 0.005f; n.BonusMag = 4;
                        n.KeystoneInternalCooldownSeconds = 8f;
                        n.DescriptionPt = "Suporte cristalino equilibrado: +4% Cura, +0,5% Regen. MP/rodada e +4 MAG.";
                        n.DescriptionEn = "Balanced crystalline support: +4% Healing, +0.5% MP Regen/round, and +4 MAG.";
                    }
                    else if (idx == 2)
                    {
                        n.TitlePt = "Ápice: Prisma das Constelações"; n.TitleEn = "Keystone: Constellation Prism";
                        n.ElementalResistPercent = 0.025f; n.MagicalDamageBonusPercent = 0.020f; n.BonusMaxHp = 30;
                        n.KeystoneInternalCooldownSeconds = 10f;
                        n.DescriptionPt = "Harmonia defensiva e ofensiva: +2,5% Resist. Elemental, +2% Dano Mágico e +30 HP.";
                        n.DescriptionEn = "Defensive and offensive harmony: +2.5% Elemental Resist, +2% Magical Damage, and +30 HP.";
                    }
                    else
                    {
                        n.TitlePt = "Ápice: Centelha Arcana"; n.TitleEn = "Keystone: Arcane Spark";
                        n.CritChanceBonus = 0.012f; n.CritDamageBonusPercent = 0.030f; n.BonusMag = 4;
                        n.KeystoneInternalCooldownSeconds = 8f;
                        n.DescriptionPt = "Picos críticos refinados em magia: +1,2% Taxa Crítica, +3% Dano Crítico e +4 MAG.";
                        n.DescriptionEn = "Refined magical crits: +1.2% Crit Chance, +3% Crit Damage, and +4 MAG.";
                    }
                    break;

                default: // AetherZeroHorizon
                    if (idx == 0)
                    {
                        n.TitlePt = "Ápice: Passo do Horizonte"; n.TitleEn = "Keystone: Horizon Step";
                        n.EvasionBonus = 0.015f; n.BonusSpeed = 2; n.AttackSpeedBonusPercent = 0.015f;
                        n.KeystoneInternalCooldownSeconds = 6f;
                        n.DescriptionPt = "Mobilidade galáctica tática: +1,5% Esquiva, +2 Velocidade e +1,5% Vel. Ataque.";
                        n.DescriptionEn = "Tactical galactic mobility: +1.5% Evasion, +2 SPD, and +1.5% Attack Speed.";
                    }
                    else if (idx == 1)
                    {
                        n.TitlePt = "Ápice: Equilíbrio do Éter"; n.TitleEn = "Keystone: Aether Equilibrium";
                        n.PhysicalDamageBonusPercent = 0.018f; n.MagicalDamageBonusPercent = 0.018f; n.AllDamageReductionPercent = 0.015f;
                        n.KeystoneInternalCooldownSeconds = 10f;
                        n.DescriptionPt = "Domínio híbrido moderado: +1,8% Dano Físico, +1,8% Dano Mágico e -1,5% Dano Sofrido.";
                        n.DescriptionEn = "Balanced hybrid mastery: +1.8% Physical & Magical Damage and -1.5% Damage Taken.";
                    }
                    else if (idx == 2)
                    {
                        n.TitlePt = "Ápice: Execução Estelar"; n.TitleEn = "Keystone: Stellar Execution";
                        n.ExecuteBelow50HpBonusPercent = 0.035f; n.DefPenetrationPercent = 0.015f; n.MDefPenetrationPercent = 0.015f;
                        n.KeystoneInternalCooldownSeconds = 8f;
                        n.DescriptionPt = "Finalização cirúrgica: +3,5% Dano abaixo de 50% HP e +1,5% Penetração Física/Mágica.";
                        n.DescriptionEn = "Surgical finishing: +3.5% Damage below 50% HP and +1.5% DEF/MDEF Penetration.";
                    }
                    else
                    {
                        n.TitlePt = "Ápice: Núcleo Soberano"; n.TitleEn = "Keystone: Sovereign Core";
                        n.BonusMaxHp = 50; n.BonusMaxMp = 25; n.CooldownReductionPercent = 0.015f; n.ElementalResistPercent = 0.020f;
                        n.KeystoneInternalCooldownSeconds = 12f;
                        n.DescriptionPt = "Estabilidade suprema sem excessos: +50 HP, +25 MP, +1,5% CDR e +2% Resist. Elemental.";
                        n.DescriptionEn = "Balanced supreme stability: +50 HP, +25 MP, +1.5% CDR, and +2% Elemental Resist.";
                    }
                    break;
            }
        }
    }

    /// <summary>
    /// Motor puro C# de regras, economia de Pontos Astrais, validação de adjacência BFS,
    /// reembolso seguro (sem desconectar o grafo), reset de tabuleiro e aplicação real em combate.
    /// </summary>
    public static class AstralPassiveEvaluator
    {
        /// <summary>
        /// Calcula o total de Pontos Astrais ganhos pelo personagem:
        /// 1 ponto por nível a partir do Nv. 2 + 1 ponto bônus a cada 5 níveis + 2 por classe masterizada (máx. +10) + bônus explícitos.
        /// Retrocompatível com todos os saves existentes!
        /// </summary>
        public static int GetTotalEarnedPoints(CombatUnitState unit)
        {
            if (unit == null) return 0;
            int lvl = Math.Max(1, unit.Level);
            int fromLevel = Math.Max(0, lvl - 1) + (lvl / 5);
            int masteredBonus = Math.Min(5, Math.Max(0, unit.MasteredJobCount)) * 2;
            int extra = Math.Max(0, unit.BonusAstralPassivePoints);
            return fromLevel + masteredBonus + extra;
        }

        public static bool IsBoardUnlocked(CombatUnitState unit, AstralBoardId boardId)
        {
            if (unit == null) return false;
            var board = AstralPassiveCatalog.GetBoard(boardId);
            return board != null && unit.Level >= board.RequiredLevel;
        }

        public static bool IsNodeActive(CombatUnitState unit, string nodeId)
        {
            if (unit == null || string.IsNullOrEmpty(nodeId)) return false;
            var node = AstralPassiveCatalog.GetNode(nodeId);
            if (node == null) return false;
            if (!IsBoardUnlocked(unit, node.BoardId)) return false;
            if (node.Tier == AstralNodeTier.Origin) return true;
            if (unit.UnlockedPassiveNodeIds == null) return false;
            for (int i = 0; i < unit.UnlockedPassiveNodeIds.Count; i++)
            {
                if (string.Equals(unit.UnlockedPassiveNodeIds[i], node.Id, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        public static int GetSpentPoints(CombatUnitState unit)
        {
            if (unit == null || unit.UnlockedPassiveNodeIds == null) return 0;
            int spent = 0;
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < unit.UnlockedPassiveNodeIds.Count; i++)
            {
                string id = unit.UnlockedPassiveNodeIds[i];
                if (string.IsNullOrEmpty(id) || !seen.Add(id)) continue;
                var node = AstralPassiveCatalog.GetNode(id);
                if (node != null && node.Tier != AstralNodeTier.Origin)
                    spent += node.PointCost;
            }
            return spent;
        }

        public static int GetAvailablePoints(CombatUnitState unit) =>
            Math.Max(0, GetTotalEarnedPoints(unit) - GetSpentPoints(unit));

        public static int GetActiveNodeCountInBoard(CombatUnitState unit, AstralBoardId boardId)
        {
            if (unit == null || !IsBoardUnlocked(unit, boardId)) return 0;
            var board = AstralPassiveCatalog.GetBoard(boardId);
            int count = 0;
            for (int i = 0; i < board.Nodes.Count; i++)
            {
                if (IsNodeActive(unit, board.Nodes[i].Id)) count++;
            }
            return count;
        }

        public static int GetRemainingBoardCost(CombatUnitState unit, AstralBoardId boardId)
        {
            var board = AstralPassiveCatalog.GetBoard(boardId);
            int rem = 0;
            for (int i = 0; i < board.Nodes.Count; i++)
            {
                var n = board.Nodes[i];
                if (!IsNodeActive(unit, n.Id)) rem += n.PointCost;
            }
            return rem;
        }

        public static bool IsAdjacentToActiveNode(CombatUnitState unit, AstralPassiveNodeDefinition node)
        {
            if (unit == null || node == null) return false;
            var board = AstralPassiveCatalog.GetBoard(node.BoardId);
            if (!board.Adjacency.TryGetValue(node.Id, out var neighbors)) return false;
            for (int i = 0; i < neighbors.Count; i++)
            {
                if (IsNodeActive(unit, neighbors[i])) return true;
            }
            return false;
        }

        public static bool CanUnlockNode(CombatUnitState unit, string nodeId, out AstralUnlockFailureReason reason)
        {
            if (unit == null || string.IsNullOrEmpty(nodeId))
            {
                reason = AstralUnlockFailureReason.InvalidUnitOrNode;
                return false;
            }
            var node = AstralPassiveCatalog.GetNode(nodeId);
            if (node == null)
            {
                reason = AstralUnlockFailureReason.InvalidUnitOrNode;
                return false;
            }
            if (!IsBoardUnlocked(unit, node.BoardId))
            {
                reason = AstralUnlockFailureReason.BoardLevelLocked;
                return false;
            }
            if (IsNodeActive(unit, node.Id))
            {
                reason = AstralUnlockFailureReason.AlreadyUnlocked;
                return false;
            }
            if (!IsAdjacentToActiveNode(unit, node))
            {
                reason = AstralUnlockFailureReason.NotAdjacentToActiveNode;
                return false;
            }
            if (GetAvailablePoints(unit) < node.PointCost)
            {
                reason = AstralUnlockFailureReason.InsufficientAstralPoints;
                return false;
            }

            reason = AstralUnlockFailureReason.None;
            return true;
        }

        public static bool TryUnlockNode(CombatUnitState unit, string nodeId, out AstralUnlockFailureReason reason)
        {
            if (!CanUnlockNode(unit, nodeId, out reason)) return false;
            var node = AstralPassiveCatalog.GetNode(nodeId);
            if (unit.UnlockedPassiveNodeIds == null) unit.UnlockedPassiveNodeIds = new List<string>();
            unit.UnlockedPassiveNodeIds.Add(node.Id);
            return true;
        }

        /// <summary>
        /// Verifica se um nó ativo pode ser desativado individualmente sem desconectar nenhum outro nó ativo do Núcleo de Origem (checa conectividade via BFS).
        /// </summary>
        public static bool CanRefundNode(CombatUnitState unit, string nodeId)
        {
            if (unit == null || string.IsNullOrEmpty(nodeId)) return false;
            var node = AstralPassiveCatalog.GetNode(nodeId);
            if (node == null || node.Tier == AstralNodeTier.Origin) return false;
            if (!IsNodeActive(unit, node.Id)) return false;

            var board = AstralPassiveCatalog.GetBoard(node.BoardId);
            var activeSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < board.Nodes.Count; i++)
            {
                string id = board.Nodes[i].Id;
                if (!string.Equals(id, node.Id, StringComparison.OrdinalIgnoreCase) && IsNodeActive(unit, id))
                    activeSet.Add(id);
            }

            if (activeSet.Count <= 1) return true; // só restaria o Origin

            // BFS a partir do Origin para confirmar que todos os nós ativos restantes continuam conectados
            var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var queue = new Queue<string>();
            if (activeSet.Contains(board.OriginNodeId))
            {
                visited.Add(board.OriginNodeId);
                queue.Enqueue(board.OriginNodeId);
            }
            while (queue.Count > 0)
            {
                string cur = queue.Dequeue();
                if (!board.Adjacency.TryGetValue(cur, out var neighbors)) continue;
                for (int i = 0; i < neighbors.Count; i++)
                {
                    string nb = neighbors[i];
                    if (activeSet.Contains(nb) && visited.Add(nb))
                        queue.Enqueue(nb);
                }
            }

            return visited.Count == activeSet.Count;
        }

        public static bool TryRefundNode(CombatUnitState unit, string nodeId)
        {
            if (!CanRefundNode(unit, nodeId)) return false;
            if (unit.UnlockedPassiveNodeIds == null) return false;
            int removed = unit.UnlockedPassiveNodeIds.RemoveAll(id => string.Equals(id, nodeId, StringComparison.OrdinalIgnoreCase));
            return removed > 0;
        }

        public static int ResetBoard(CombatUnitState unit, AstralBoardId boardId)
        {
            if (unit == null || unit.UnlockedPassiveNodeIds == null || unit.UnlockedPassiveNodeIds.Count == 0)
                return 0;

            int refunded = 0;
            for (int i = unit.UnlockedPassiveNodeIds.Count - 1; i >= 0; i--)
            {
                var node = AstralPassiveCatalog.GetNode(unit.UnlockedPassiveNodeIds[i]);
                if (node != null && node.BoardId == boardId && node.Tier != AstralNodeTier.Origin)
                {
                    refunded += node.PointCost;
                    unit.UnlockedPassiveNodeIds.RemoveAt(i);
                }
            }
            return refunded;
        }

        /// <summary>
        /// Expande automaticamente em ondas (BFS) os nós adjacentes mais acessíveis no tabuleiro atual
        /// enquanto houver Pontos Astrais disponíveis (equivalente ao botão "Adquirir Todos os Nodos").
        /// </summary>
        public static int TryUnlockAllAffordableInBoard(CombatUnitState unit, AstralBoardId boardId)
        {
            if (unit == null || !IsBoardUnlocked(unit, boardId)) return 0;
            var board = AstralPassiveCatalog.GetBoard(boardId);
            int unlocked = 0;

            bool progressed = true;
            while (progressed)
            {
                progressed = false;
                AstralPassiveNodeDefinition best = null;
                int bestDist = int.MaxValue;

                for (int i = 0; i < board.Nodes.Count; i++)
                {
                    var cand = board.Nodes[i];
                    if (!CanUnlockNode(unit, cand.Id, out _)) continue;
                    int dist = Math.Abs(cand.Col - AstralPassiveBoardDefinition.OriginCol) + Math.Abs(cand.Row - AstralPassiveBoardDefinition.OriginRow);
                    if (best == null || dist < bestDist || (dist == bestDist && cand.PointCost < best.PointCost))
                    {
                        best = cand;
                        bestDist = dist;
                    }
                }

                if (best != null && TryUnlockNode(unit, best.Id, out _))
                {
                    unlocked++;
                    progressed = true;
                }
            }

            return unlocked;
        }

        public static AstralPassiveTotals EvaluateTotals(CombatUnitState unit)
        {
            var totals = new AstralPassiveTotals();
            if (unit == null) return totals;

            var boards = AstralPassiveCatalog.AllBoards;
            for (int b = 0; b < boards.Count; b++)
            {
                var board = boards[b];
                if (unit.Level < board.RequiredLevel) continue;
                var origin = AstralPassiveCatalog.GetNode(board.OriginNodeId);
                if (origin != null) totals.AddNode(origin);
            }

            if (unit.UnlockedPassiveNodeIds != null)
            {
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < unit.UnlockedPassiveNodeIds.Count; i++)
                {
                    string id = unit.UnlockedPassiveNodeIds[i];
                    if (string.IsNullOrEmpty(id) || !seen.Add(id)) continue;
                    var node = AstralPassiveCatalog.GetNode(id);
                    if (node == null || node.Tier == AstralNodeTier.Origin) continue;
                    if (!IsBoardUnlocked(unit, node.BoardId)) continue;
                    totals.AddNode(node);
                }
            }

            totals.ClampToHealthyCaps();
            return totals;
        }

        public static AstralPassiveTotals EvaluateBoardTotals(CombatUnitState unit, AstralBoardId boardId)
        {
            var totals = new AstralPassiveTotals();
            if (unit == null || !IsBoardUnlocked(unit, boardId)) return totals;

            var board = AstralPassiveCatalog.GetBoard(boardId);
            for (int i = 0; i < board.Nodes.Count; i++)
            {
                var n = board.Nodes[i];
                if (IsNodeActive(unit, n.Id))
                    totals.AddNode(n);
            }

            totals.ClampToHealthyCaps();
            return totals;
        }

        public static void ApplyToGearPassives(CombatUnitState unit, GearPassiveSummary s)
        {
            if (unit == null || s == null) return;
            ApplyTotalsToGearPassives(EvaluateTotals(unit), s);
        }

        public static void ApplyTotalsToGearPassives(AstralPassiveTotals t, GearPassiveSummary s, bool includeUnitEquippedStats = false)
        {
            if (t == null || s == null) return;

            s.PhysicalDamageBonusPercent += t.PhysicalDamageBonusPercent;
            s.MagicalDamageBonusPercent += t.MagicalDamageBonusPercent;
            if (t.AllDamageReductionPercent > 0f)
                s.AllDamageTakenMult *= Math.Max(0.85f, 1.0f - t.AllDamageReductionPercent);
            if (t.PhysicalDamageReductionPercent > 0f)
                s.PhysicalDamageTakenMult *= Math.Max(0.85f, 1.0f - t.PhysicalDamageReductionPercent);

            s.CritDamageBonusPercent += t.CritDamageBonusPercent;
            s.DefPenetrationPercent = Math.Min(0.75f, s.DefPenetrationPercent + t.DefPenetrationPercent);
            s.MDefPenetrationPercent = Math.Min(0.75f, s.MDefPenetrationPercent + t.MDefPenetrationPercent);
            s.PercentHpRegenPerRound += t.HpRegenPerRoundPercent;
            s.PercentMpRegenPerRound += t.MpRegenPerRoundPercent;
            s.MpCostDiscountPercent = Math.Min(0.60f, s.MpCostDiscountPercent + t.MpCostDiscountPercent);
            s.CooldownReductionPercent = Math.Min(0.55f, s.CooldownReductionPercent + t.CooldownReductionPercent);
            s.HealingBonusPercent += t.HealingBonusPercent;
            s.ReflectMeleePercent += t.ReflectMeleePercent;
            s.ExecuteBelow50HpBonusPercent += t.ExecuteBelow50HpBonusPercent;

            // AttackSpeed, ElementalResist e DebuffResist já entram via CombatUnitState.Equipped*
            // (que são repassados a GearPassiveEffectsEngine.Evaluate e FFXICombatant.SyncFromCombatUnit).
            // Só soma aqui se o chamador solicitar explicitamente um resumo isolado sem CombatUnitState.
            if (includeUnitEquippedStats)
            {
                s.BonusAttackSpeedPercent += t.AttackSpeedBonusPercent;
                s.AllElementalResistPercent = Math.Min(0.85f, s.AllElementalResistPercent + t.ElementalResistPercent);
                s.DebuffResistPercent = Math.Min(0.95f, s.DebuffResistPercent + t.DebuffResistPercent);
            }
        }

        public static string FormatNodeStatLines(AstralPassiveNodeDefinition n, bool portuguese)
        {
            if (n == null) return "";
            var sb = new StringBuilder();
            var ci = portuguese ? new CultureInfo("pt-BR") : CultureInfo.InvariantCulture;

            void AddInt(int v, string pt, string en)
            {
                if (v == 0) return;
                if (sb.Length > 0) sb.Append('\n');
                sb.Append('+').Append(v).Append(' ').Append(portuguese ? pt : en);
            }

            void AddPct(float v, string pt, string en, bool negativeSign = false)
            {
                if (Math.Abs(v) < 0.0001f) return;
                if (sb.Length > 0) sb.Append('\n');
                string pct = (v * 100f).ToString("0.#", ci);
                sb.Append(negativeSign ? "-" : "+").Append(pct).Append("% ").Append(portuguese ? pt : en);
            }

            AddInt(n.BonusMaxHp, "HP Máx.", "Max HP");
            AddInt(n.BonusMaxMp, "MP Máx.", "Max MP");
            AddInt(n.BonusAtk, "ATQ", "ATK");
            AddInt(n.BonusMag, "MAG", "MAG");
            AddInt(n.BonusDef, "DEF", "DEF");
            AddInt(n.BonusSpeed, "Velocidade", "Speed");

            AddPct(n.PhysicalDamageBonusPercent, "Dano Físico", "Physical Damage");
            AddPct(n.MagicalDamageBonusPercent, "Dano Mágico", "Magical Damage");
            AddPct(n.AllDamageReductionPercent, "Dano Total Sofrido", "All Damage Taken", negativeSign: true);
            AddPct(n.PhysicalDamageReductionPercent, "Dano Físico Sofrido", "Physical Damage Taken", negativeSign: true);
            AddPct(n.CritChanceBonus, "Taxa Crítica", "Crit Chance");
            AddPct(n.CritDamageBonusPercent, "Dano Crítico", "Crit Damage");
            AddPct(n.HitChanceBonus, "Precisão", "Accuracy");
            AddPct(n.EvasionBonus, "Esquiva", "Evasion");
            AddPct(n.AttackSpeedBonusPercent, "Vel. de Ataque", "Attack Speed");
            AddPct(n.CooldownReductionPercent, "Redução de Recarga", "Cooldown Reduction");
            AddPct(n.FastCastBonusPercent, "Vel. de Conjuração", "Cast Speed");
            AddPct(n.MpCostDiscountPercent, "Custo de MP", "MP Cost", negativeSign: true);
            AddPct(n.DefPenetrationPercent, "Penetração de DEF", "DEF Penetration");
            AddPct(n.MDefPenetrationPercent, "Penetração Mágica", "MDEF Penetration");
            AddPct(n.HealingBonusPercent, "Eficiência de Cura", "Healing Power");
            AddPct(n.ElementalResistPercent, "Resistência Elemental", "Elemental Resist");
            AddPct(n.DebuffResistPercent, "Resistência a Debuffs", "Debuff Resist");
            AddPct(n.HpRegenPerRoundPercent, "Regen. de HP/rodada", "HP Regen/round");
            AddPct(n.MpRegenPerRoundPercent, "Regen. de MP/rodada", "MP Regen/round");
            AddPct(n.ReflectMeleePercent, "Refletir Dano Corpo-a-Corpo", "Melee Damage Reflect");
            AddPct(n.ExecuteBelow50HpBonusPercent, "Dano contra alvos < 50% HP", "Damage vs < 50% HP");

            return sb.ToString();
        }
    }
}
