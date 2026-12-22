using System;
using System.Collections.Generic;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Characters;
using PlanetDiscover.Core.Combat;
using UnityEngine;

namespace PlanetDiscover.Presentation.UI.CharacterCreation
{
    /// <summary>
    /// Dados completos de uma habilidade exibida na Lista Externa de Habilidades e no Modal Alert Cósmico AAA
    /// da Tela de Criação de Avatar.
    /// </summary>
    public sealed class AvatarCreationSkillCardData
    {
        public string SkillId = "";
        public int SlotIndex;
        public bool IsUltimate;
        public bool IsClonePathSkill;
        public string SourceOwnerId = "";
        public string SourceOwnerTitle = "";
        public string CommandSetName = "";
        public string DisplayName = "";
        public string Description = "";
        public string VfxFlavor = "";
        public int RequiredLevel = 1;
        public int MpCost;
        public int CtCost;
        public string CtLabel = "";
        public float CooldownSeconds;
        public int RangeMax = 1;
        public bool IsAreaOfEffect;
        public ElementType Element = ElementType.Physical;
        public string ElementLabel = "";
        public string ElementShortTag = "";
        public Color ElementColor = new Color(0.50f, 0.90f, 1.00f, 1f);
        public SkillDamageType DamageType = SkillDamageType.Physical;
        public string DamageTypeLabel = "";
        public Color DamageTypeColor = new Color(0.98f, 0.72f, 0.34f, 1f);
        public StatusEffectType InflictsStatus = StatusEffectType.None;
        public string StatusName = "";
        public string StatusDetail = "";
        public Color StatusAccentColor = new Color(0.45f, 0.95f, 0.85f, 1f);
        public float BasePowerMultiplier = 1.0f;
        public int MaxRank = 5;
        public string ScalingSummary = "";
        public string SynergyNote = "";
        public string SlotBadgeText = "";
        public Texture2D IconTexture;
    }

    /// <summary>
    /// Catálogo e formatador multilíngue (7 idiomas) da Lista Externa de Habilidades + Modal Alert Cósmico AAA
    /// na Tela de Criação de Avatar, integrado diretamente a <see cref="AetherChroniclesCatalog"/>,
    /// <see cref="SkillTreeSystem"/>, <see cref="ClonePathCatalog"/> e <see cref="CombatSkillIconResolver"/>.
    /// </summary>
    public static class AvatarCreationSkillCatalogHelper
    {
        public const string TextureResourceDir = "Textures/UI/CharacterCreation/";
        public const string AlertFrameResource = TextureResourceDir + "frame_cc_skill_alert_modal";
        public const string AlertMedallionResource = TextureResourceDir + "medallion_cc_skill_alert";
        public const string SkillsDockFrameResource = TextureResourceDir + "frame_cc_skills_dock";

        private static readonly Dictionary<string, string[]> UiTranslations =
            new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
            {
                // Ordem das colunas: [0]=BR, [1]=PT, [2]=EN, [3]=FR, [4]=AL, [5]=CH, [6]=AR
                ["dock_title"] = new[]
                {
                    "HABILIDADES DA CLASSE",
                    "HABILIDADES DA CLASSE",
                    "CLASS SKILLS",
                    "COMPÉTENCES DE CLASSE",
                    "KLASSENFÄHIGKEITEN",
                    "职业技能列表",
                    "مهارات الفئة"
                },
                ["dock_hint"] = new[]
                {
                    "✦ Passe o mouse para detalhes",
                    "✦ Passe o rato para detalhes",
                    "✦ Hover for full details",
                    "✦ Survolez pour les détails",
                    "✦ Für Details darüberfahren",
                    "✦ 悬停查看技能详情",
                    "✦ مرر المؤشر للتفاصيل"
                },
                ["stats_skills_pointer"] = new[]
                {
                    "◂ Lista completa de habilidades fora do painel (passe o mouse)",
                    "◂ Lista completa de habilidades fora do painel (passe o rato)",
                    "◂ Full class skill list docked outside (hover to inspect)",
                    "◂ Liste des compétences hors du panneau (survolez)",
                    "◂ Vollständige Fähigkeitenliste außen (Hover für Details)",
                    "◂ 完整职业技能列表位于面板外侧（悬停查看详情）",
                    "◂ قائمة مهارات الفئة الكاملة خارج اللوحة (مرر المؤشر)"
                },
                ["kicker_class"] = new[]
                {
                    "HABILIDADE DE CLASSE",
                    "HABILIDADE DE CLASSE",
                    "CLASS SKILL",
                    "COMPÉTENCE DE CLASSE",
                    "KLASSENFÄHIGKEIT",
                    "职业技能",
                    "مهارة الفئة"
                },
                ["kicker_ultimate"] = new[]
                {
                    "ULTIMATE DE CLASSE",
                    "ULTIMATE DE CLASSE",
                    "CLASS ULTIMATE",
                    "ULTIME DE CLASSE",
                    "KLASSEN-ULTIMATE",
                    "职业终极奥义",
                    "المهارة القصوى للفئة"
                },
                ["kicker_clone_path"] = new[]
                {
                    "RAIZ DO CLONE",
                    "RAIZ DO CLONE",
                    "CLONE ROOT",
                    "RACINE DU CLONE",
                    "KLON-WURZEL",
                    "克隆体根源",
                    "جذر الاستنساخ"
                },
                ["kicker_clone_ult"] = new[]
                {
                    "ULTIMATE AoE DA RAIZ",
                    "ULTIMATE AoE DA RAIZ",
                    "ROOT AoE ULTIMATE",
                    "ULTIME AoE DE RACINE",
                    "WURZEL-AoE-ULTIMATE",
                    "根源范围终极技",
                    "المهارة القصوى الجماعية"
                },
                ["sec_tactical_desc"] = new[]
                {
                    "DESCRIÇÃO TÁTICA",
                    "DESCRIÇÃO TÁTICA",
                    "TACTICAL DESCRIPTION",
                    "DESCRIPTION TACTIQUE",
                    "TAKTISCHE BESCHREIBUNG",
                    "战术说明",
                    "الوصف التكتيكي"
                },
                ["sec_scaling"] = new[]
                {
                    "ESCALAMENTO & PODER",
                    "ESCALAMENTO E PODER",
                    "SCALING & POWER",
                    "ÉCHELLE ET PUISSANCE",
                    "SKALIERUNG & KRAFT",
                    "成长与威力",
                    "التدرج والقوة"
                },
                ["sec_status"] = new[]
                {
                    "EFEITO & CONTROLE",
                    "EFEITO E CONTROLO",
                    "STATUS & EFFECT",
                    "STATUT ET EFFET",
                    "STATUS & EFFEKT",
                    "状态与效果",
                    "التأثير والحالة"
                },
                ["sec_synergy"] = new[]
                {
                    "SINERGIA DA CLASSE",
                    "SINERGIA DA CLASSE",
                    "CLASS SYNERGY",
                    "SYNERGIE DE CLASSE",
                    "KLASSENSYNERGIE",
                    "职业协同",
                    "تناغم الفئة"
                },
                ["pill_cd"] = new[]
                {
                    "Recarga",
                    "Recarga",
                    "Cooldown",
                    "Recharge",
                    "Abklingzeit",
                    "冷却",
                    "التهدئة"
                },
                ["pill_range"] = new[]
                {
                    "Alcance",
                    "Alcance",
                    "Range",
                    "Portée",
                    "Reichweite",
                    "射程",
                    "المدى"
                },
                ["pill_aoe"] = new[]
                {
                    "Área (AoE)",
                    "Área (AoE)",
                    "Area (AoE)",
                    "Zone (AoE)",
                    "Fläche (AoE)",
                    "范围 (AoE)",
                    "منطقة (AoE)"
                },
                ["pill_single"] = new[]
                {
                    "Alvo Único",
                    "Alvo Único",
                    "Single Target",
                    "Cible Unique",
                    "Einzelziel",
                    "单体目标",
                    "هدف واحد"
                },
                ["ct_instant"] = new[]
                {
                    "CT Instantâneo",
                    "CT Instantâneo",
                    "CT Instant",
                    "CT Instantané",
                    "CT Sofort",
                    "瞬发 CT",
                    "زمن فوري"
                },
                ["level_short"] = new[]
                {
                    "Nv.",
                    "Nv.",
                    "Lv.",
                    "Niv.",
                    "St.",
                    "级 ",
                    "مستوى "
                },
                ["slot_label"] = new[]
                {
                    "Slot",
                    "Slot",
                    "Slot",
                    "Emplacement",
                    "Platz",
                    "槽位",
                    "خانة"
                },
                ["status_none_dmg"] = new[]
                {
                    "Impacto Direto — Sem debuff secundário; ideal para pressão contínua e combos.",
                    "Impacto Direto — Sem debuff secundário; ideal para pressão contínua e combos.",
                    "Direct Impact — No secondary debuff; built for steady combat pressure and chains.",
                    "Impact Direct — Sans affaiblissement secondaire ; idéal pour la pression continue.",
                    "Direkttreffer — Kein Sekundär-Debuff; ideal für konstanten Kampfdruck.",
                    "直接冲击 — 无附加负面效果，专注稳定输出与连携节奏。",
                    "ضربة مباشرة — بدون تأثير سلبي إضافي، مثالية للضغط المستمر."
                },
                ["status_none_heal"] = new[]
                {
                    "Sustentação Vital — Restaura recursos e estabiliza a equipe sob fogo pesado.",
                    "Sustentação Vital — Restaura recursos e estabiliza a equipa sob fogo intenso.",
                    "Vital Sustain — Restores vitals and stabilizes allies under heavy enemy fire.",
                    "Soutien Vital — Restaure les ressources vitales et stabilise l'équipe.",
                    "Vitaler Halt — Stellt Ressourcen wieder her und stabilisiert das Team.",
                    "生命续航 — 恢复生命或能量，在高强度战斗中稳住战线。",
                    "دعم حيوي — يعيد الحيوية ويثبت الفريق تحت الضغط."
                },
                ["status_none_support"] = new[]
                {
                    "Vantagem Tática — Potencializa atributos, limpa penalidades ou acelera o fluxo de Éter.",
                    "Vantagem Tática — Potencia atributos, limpa penalidades ou acelera o fluxo de Éter.",
                    "Tactical Edge — Boosts combat power, cleanses penalties, or accelerates Aether flow.",
                    "Avantage Tactique — Renforce les statistiques, purifie ou accélère le flux d'Éther.",
                    "Taktischer Vorteil — Stärkt Attribute, reinigt Debuffs oder beschleunigt Ätherfluss.",
                    "战术增益 — 强化属性、净化异常或加速以太循环。",
                    "أفضلية تكتيكية — يعزز القدرات وينقي التأثيرات السلبية."
                },
                ["synergy_sucateiro_offense"] = new[]
                {
                    "Sucateiro (Arcano 0) converte sobrevivência em agressão física na linha de frente — abre a trilha para Vanguarda e Saqueador (G2).",
                    "Sucateiro (Arcano 0) converte sobrevivência em agressão física na linha da frente — abre caminho para Vanguarda e Saqueador (G2).",
                    "Scavenger (Arcana 0) turns frontline grit into physical momentum — unlocking Vanguard and Raider evolutions (G2).",
                    "Ferrailleur (Arcane 0) transforme la survie en pression physique de première ligne — ouvre Avant-Garde et Pilleur (G2).",
                    "Plünderer (Arkanum 0) wandelt Frontlinien-Ausdauer in physische Offensive um — schaltet Vorhut und Räuber (G2) frei.",
                    "拾荒者（0号奥术）将前线生存力转化为物理压制，解锁G2先锋与掠夺者进阶路线。",
                    "جامع الخردة (الأركانا 0) يحول الصمود في الخط الأمامي إلى هجوم جسدي ويفتح مسار الطليعة والغازي (G2)."
                },
                ["synergy_sucateiro_defense"] = new[]
                {
                    "Mantém o Sucateiro de pé em duelos prolongados contra chefes de Khar-Dûn, combinando mitigação modular com contra-ataque.",
                    "Mantém o Sucateiro de pé em duelos prolongados em Khar-Dûn, combinando mitigação modular com contra-ataque.",
                    "Keeps the Scavenger standing through extended Khar-Dûn boss fights by pairing modular defense with counter-pressure.",
                    "Maintient le Ferrailleur debout lors des longs duels sur Khar-Dûn grâce à la défense modulaire.",
                    "Hält den Plünderer in langen Bosskämpfen durch modulare Verteidigung und Konter stabil.",
                    "模块化防护与战场急救使拾荒者在持久战和首领战中屹立不倒。",
                    "يبقي جامع الخردة صامداً في المواجهات الطويلة بفضل الدروع المعيارية والاستدامة."
                },
                ["synergy_bio_heal"] = new[]
                {
                    "Bio-Alquimista (Arcano I) projeta suporte a 4 tiles de distância sem perder posicionamento — base direta para Luminar e Terraformador (G2).",
                    "Bio-Alquimista (Arcano I) projeta suporte a 4 tiles de distância — base direta para Luminar e Terraformador (G2).",
                    "Bio-Alchemist (Arcana I) projects 4-tile ranged sustain safely from the backline — leading directly into Luminar and Terraformer (G2).",
                    "Bio-Alchimiste (Arcane I) projette son soutien à 4 cases en sécurité — mène directement vers Luminaire et Terraformeur (G2).",
                    "Bio-Alchemist (Arkanum I) liefert sicheren Fern-Support auf 4 Felder — direkter Weg zu Luminar und Terraformer (G2).",
                    "生物炼金师（I号奥术）可在4格安全射程内提供精准支援，直通G2光辉使与行星改造者路线。",
                    "الكيميائي الحيوي (الأركانا I) يقدم دعماً بعيد المدى حتى 4 خانات ويفتح مسار المنير والمصلح (G2)."
                },
                ["synergy_bio_offense"] = new[]
                {
                    "Combina corrosão química e alta Sinergia de Éter (88) para desgastar inimigos blindados enquanto sustenta a equipe à distância.",
                    "Combina corrosão química e alta Sinergia de Éter (88) para desgastar inimigos blindados à distância.",
                    "Combines chemical corrosion with high Aether Synergy (88) to melt armored foes while keeping allies supplied from range.",
                    "Combine corrosion chimique et haute Synergie d'Éther (88) pour affaiblir les ennemis blindés à distance.",
                    "Kombiniert chemische Korrosion mit hoher Äthersynergie (88), um gepanzerte Gegner aus der Distanz zu zermürben.",
                    "结合化学腐蚀与高以太协同（88），在安全距离持续瓦解重甲敌方目标。",
                    "يمزج التآكل الكيميائي مع تناغم الأثير العالي (88) لإضعاف الأعداء المدرعين عن بعد."
                },
                ["synergy_clone_path"] = new[]
                {
                    "Habilidade permanente da Raiz do Clone — acompanha seu Avatar em TODAS as 22 Classes Arcanas e cria combos elementais com sua classe G1.",
                    "Habilidade permanente da Raiz do Clone — acompanha o teu Avatar em TODAS as 22 Classes Arcanas.",
                    "Permanent Clone Root skill — stays equipped across ALL 22 Arcana Classes and chains with your G1 starter kit.",
                    "Compétence permanente de Racine du Clone — vous accompagne dans TOUTES les 22 Classes Arcanes.",
                    "Permanente Klon-Wurzel-Fähigkeit — begleitet deinen Avatar durch ALLE 22 Arkanen Klassen.",
                    "克隆体根源永久技能 — 贯穿全部22个奥术职业并与初始职业产生联动。",
                    "مهارة دائمة لجذر الاستنساخ — ترافق شخصيتك عبر جميع فئات الأركانا الـ22."
                }
            };

        private static int LangColumnIndex(GameLanguage lang)
        {
            switch (lang)
            {
                case GameLanguage.PT: return 1;
                case GameLanguage.EN: return 2;
                case GameLanguage.FR: return 3;
                case GameLanguage.AL: return 4;
                case GameLanguage.CH: return 5;
                case GameLanguage.AR: return 6;
                default: return 0; // BR
            }
        }

        public static string TranslateUi(string key, GameLanguage? langOverride = null)
        {
            var lang = langOverride ?? LocalizationCatalog.ActiveLanguage;
            if (!string.IsNullOrEmpty(key) && UiTranslations.TryGetValue(key, out var cols))
            {
                int idx = LangColumnIndex(lang);
                if (idx >= 0 && idx < cols.Length && !string.IsNullOrEmpty(cols[idx]))
                    return cols[idx];
                return cols[0];
            }
            return LocalizationCatalog.TranslateText(key ?? string.Empty, lang);
        }

        public static string TranslateElementName(ElementType element, GameLanguage? langOverride = null)
        {
            var lang = langOverride ?? LocalizationCatalog.ActiveLanguage;
            string pt = ElementDisplayNames.Pt(element);
            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT:
                    return pt;
                case GameLanguage.EN:
                    switch (element)
                    {
                        case ElementType.Physical: return "Physical";
                        case ElementType.Fire: return "Fire";
                        case ElementType.Ice: return "Ice";
                        case ElementType.Lightning: return "Lightning";
                        case ElementType.Water: return "Water";
                        case ElementType.Earth: return "Earth";
                        case ElementType.Wind: return "Wind";
                        case ElementType.Light: return "Light";
                        case ElementType.Dark: return "Dark";
                        case ElementType.Cosmic: return "Cosmic";
                        default: return element.ToString();
                    }
                case GameLanguage.FR:
                    switch (element)
                    {
                        case ElementType.Physical: return "Physique";
                        case ElementType.Fire: return "Feu";
                        case ElementType.Ice: return "Glace";
                        case ElementType.Lightning: return "Foudre";
                        case ElementType.Water: return "Eau";
                        case ElementType.Earth: return "Terre";
                        case ElementType.Wind: return "Vent";
                        case ElementType.Light: return "Lumière";
                        case ElementType.Dark: return "Ténèbres";
                        case ElementType.Cosmic: return "Cosmique";
                        default: return LocalizationCatalog.TranslateText(pt, lang);
                    }
                case GameLanguage.AL:
                    switch (element)
                    {
                        case ElementType.Physical: return "Physisch";
                        case ElementType.Fire: return "Feuer";
                        case ElementType.Ice: return "Eis";
                        case ElementType.Lightning: return "Blitz";
                        case ElementType.Water: return "Wasser";
                        case ElementType.Earth: return "Erde";
                        case ElementType.Wind: return "Wind";
                        case ElementType.Light: return "Licht";
                        case ElementType.Dark: return "Dunkel";
                        case ElementType.Cosmic: return "Kosmisch";
                        default: return LocalizationCatalog.TranslateText(pt, lang);
                    }
                case GameLanguage.CH:
                    switch (element)
                    {
                        case ElementType.Physical: return "物理";
                        case ElementType.Fire: return "火焰";
                        case ElementType.Ice: return "寒冰";
                        case ElementType.Lightning: return "雷电";
                        case ElementType.Water: return "水流";
                        case ElementType.Earth: return "大地";
                        case ElementType.Wind: return "疾风";
                        case ElementType.Light: return "光耀";
                        case ElementType.Dark: return "暗影";
                        case ElementType.Cosmic: return "星宇";
                        default: return LocalizationCatalog.TranslateText(pt, lang);
                    }
                case GameLanguage.AR:
                    switch (element)
                    {
                        case ElementType.Physical: return "جسدي";
                        case ElementType.Fire: return "نار";
                        case ElementType.Ice: return "جليد";
                        case ElementType.Lightning: return "برق";
                        case ElementType.Water: return "ماء";
                        case ElementType.Earth: return "أرض";
                        case ElementType.Wind: return "رياح";
                        case ElementType.Light: return "نور";
                        case ElementType.Dark: return "ظلام";
                        case ElementType.Cosmic: return "كوني";
                        default: return LocalizationCatalog.TranslateText(pt, lang);
                    }
                default:
                    return pt;
            }
        }

        public static string TranslateElementShortTag(ElementType element, GameLanguage? langOverride = null)
        {
            var lang = langOverride ?? LocalizationCatalog.ActiveLanguage;
            if (lang == GameLanguage.CH || lang == GameLanguage.AR)
                return TranslateElementName(element, lang);

            string full = TranslateElementName(element, lang);
            if (string.IsNullOrEmpty(full)) return "COS";
            return full.Length <= 3 ? full.ToUpperInvariant() : full.Substring(0, 3).ToUpperInvariant();
        }

        public static string TranslateDamageType(SkillDamageType type, GameLanguage? langOverride = null)
        {
            var lang = langOverride ?? LocalizationCatalog.ActiveLanguage;
            switch (lang)
            {
                case GameLanguage.EN: return SkillDamageTypeRules.LabelEn(type);
                case GameLanguage.FR:
                    switch (type)
                    {
                        case SkillDamageType.Physical: return "Physique";
                        case SkillDamageType.Magical: return "Magique";
                        case SkillDamageType.Mixed: return "Mixte";
                        case SkillDamageType.Heal: return "Soin";
                        default: return "Soutien";
                    }
                case GameLanguage.AL:
                    switch (type)
                    {
                        case SkillDamageType.Physical: return "Physisch";
                        case SkillDamageType.Magical: return "Magisch";
                        case SkillDamageType.Mixed: return "Gemischt";
                        case SkillDamageType.Heal: return "Heilung";
                        default: return "Support";
                    }
                case GameLanguage.CH:
                    switch (type)
                    {
                        case SkillDamageType.Physical: return "物理";
                        case SkillDamageType.Magical: return "魔法";
                        case SkillDamageType.Mixed: return "混合";
                        case SkillDamageType.Heal: return "治疗";
                        default: return "支援";
                    }
                case GameLanguage.AR:
                    switch (type)
                    {
                        case SkillDamageType.Physical: return "جسدي";
                        case SkillDamageType.Magical: return "سحري";
                        case SkillDamageType.Mixed: return "مختلط";
                        case SkillDamageType.Heal: return "شفاء";
                        default: return "دعم";
                    }
                default:
                    return SkillDamageTypeRules.LabelPt(type);
            }
        }

        public static Color ResolveElementColor(ElementType element)
        {
            switch (element)
            {
                case ElementType.Fire:      return new Color(1.00f, 0.50f, 0.22f, 1f);
                case ElementType.Ice:       return new Color(0.54f, 0.90f, 1.00f, 1f);
                case ElementType.Lightning: return new Color(0.98f, 0.86f, 0.30f, 1f);
                case ElementType.Water:     return new Color(0.24f, 0.78f, 1.00f, 1f);
                case ElementType.Earth:     return new Color(0.84f, 0.66f, 0.36f, 1f);
                case ElementType.Wind:      return new Color(0.46f, 0.96f, 0.72f, 1f);
                case ElementType.Light:     return new Color(1.00f, 0.90f, 0.54f, 1f);
                case ElementType.Dark:      return new Color(0.76f, 0.44f, 1.00f, 1f);
                case ElementType.Cosmic:    return new Color(0.32f, 0.94f, 1.00f, 1f);
                default:                    return new Color(0.96f, 0.74f, 0.42f, 1f); // Physical bronze-amber
            }
        }

        public static int ComputeChargeTimeCost(string skillId, int requiredLevel, float cooldownSeconds, bool isUltimate)
        {
            if (isUltimate || requiredLevel >= 80 || cooldownSeconds >= 50f) return 50;
            if (ClassSkillBarAndCooldownSystem.IsBasicFreeSkill(skillId) || (requiredLevel <= 1 && cooldownSeconds <= 2f))
                return 0;
            if (requiredLevel >= 45 || cooldownSeconds >= 30f) return 35;
            if (requiredLevel >= 15 || cooldownSeconds >= 14f) return 25;
            return 15;
        }

        public static string FormatCtLabel(int ctCost, GameLanguage? langOverride = null)
        {
            if (ctCost <= 0)
                return TranslateUi("ct_instant", langOverride);
            return $"CT {ctCost}";
        }

        public static string FormatCooldownCompact(float cooldownSeconds)
        {
            float clamped = Mathf.Max(0f, cooldownSeconds);
            return Mathf.Abs(clamped - Mathf.Round(clamped)) < 0.05f
                ? $"{Mathf.RoundToInt(clamped)}s"
                : $"{clamped:0.#}s";
        }

        public static string FormatScalingSummary(
            SkillDamageType damageType,
            float basePowerMultiplier,
            int maxRank,
            GameLanguage? langOverride = null)
        {
            var lang = langOverride ?? LocalizationCatalog.ActiveLanguage;
            int basePct = Mathf.RoundToInt(Mathf.Max(0.5f, basePowerMultiplier) * 100f);
            int ranks = Mathf.Max(1, maxRank);
            int maxPct = basePct + (ranks - 1) * 12;

            string statKey;
            switch (damageType)
            {
                case SkillDamageType.Physical: statKey = "ATK"; break;
                case SkillDamageType.Magical:  statKey = "MAG"; break;
                case SkillDamageType.Mixed:    statKey = "ATK + MAG"; break;
                case SkillDamageType.Heal:     statKey = "MAG / Éter"; break;
                default:                       statKey = "Éter / Nv."; break;
            }

            if (lang == GameLanguage.EN)
            {
                if (damageType == SkillDamageType.Heal) statKey = "MAG / Aether";
                else if (damageType == SkillDamageType.Support) statKey = "Aether / Rank";
                return damageType.DealsDamage()
                    ? $"Base Power {basePct}% ({statKey})  ·  Rank {ranks}: {maxPct}%"
                    : $"Potency {basePct}% ({statKey})  ·  Rank {ranks}: {maxPct}%";
            }

            if (lang == GameLanguage.CH)
            {
                return $"基础倍率 {basePct}% ({statKey})  ·  满阶({ranks}): {maxPct}%";
            }

            if (lang == GameLanguage.FR)
            {
                return $"Puissance {basePct}% ({statKey})  ·  Rang {ranks} : {maxPct}%";
            }

            if (lang == GameLanguage.AL)
            {
                return $"Basisstärke {basePct}% ({statKey})  ·  Rang {ranks}: {maxPct}%";
            }

            if (lang == GameLanguage.AR)
            {
                return $"القوة الأساسية {basePct}% ({statKey}) · الرتبة {ranks}: {maxPct}%";
            }

            return damageType.DealsDamage()
                ? $"Poder Base {basePct}% (escala com {statKey})  ·  Rank {ranks}: {maxPct}%"
                : $"Potência {basePct}% (escala com {statKey})  ·  Rank {ranks}: {maxPct}%";
        }

        /// <summary>
        /// Resolve todas as habilidades reais da classe Arcana G1 selecionada (ex.: Sucateiro ou Bio-Alquimista)
        /// puxando diretamente de <see cref="AetherChroniclesCatalog"/> e <see cref="SkillTreeSystem"/>.
        /// </summary>
        public static List<AvatarCreationSkillCardData> ResolveClassSkills(string arcanaClassId, GameLanguage? langOverride = null)
        {
            AetherChroniclesCatalog.EnsureInitialized();
            SkillTreeSystem.EnsureInitialized();

            var lang = langOverride ?? LocalizationCatalog.ActiveLanguage;
            string normId = AvatarCustomizationData.NormalizeStarterClassId(arcanaClassId);
            var arcDef = AetherChroniclesCatalog.GetClass(normId);
            var result = new List<AvatarCreationSkillCardData>(6);
            if (arcDef == null || arcDef.ActiveSkills == null)
                return result;

            bool isBio = string.Equals(normId, AvatarCustomizationData.StarterClassBioAlquimista, StringComparison.OrdinalIgnoreCase);
            string ownerTitle = LocalizationCatalog.TranslateText(arcDef.Name, lang);
            string cmdSet = LocalizationCatalog.TranslateText(arcDef.CommandSetName ?? string.Empty, lang);

            for (int i = 0; i < arcDef.ActiveSkills.Count; i++)
            {
                var sk = arcDef.ActiveSkills[i];
                if (sk == null || string.IsNullOrEmpty(sk.Id)) continue;

                var node = SkillTreeSystem.GetNode(sk.Id);
                bool isUlt = (node != null && node.IsCapstone) || sk.RequiredLevel >= 80 || i == arcDef.ActiveSkills.Count - 1;
                SkillDamageType dmgType = node != null
                    ? node.DamageType
                    : SkillDamageTypeRules.Classify(sk.Id, sk.Element, false, false, false, null, sk.Name, sk.Mechanics);
                float baseMult = node != null ? node.BasePowerMultiplier : (1.15f + (sk.RequiredLevel / 90f) * 1.15f);
                int maxRank = node != null ? node.MaxRank : 5;
                int mp = Mathf.Max(ClassSkillBarAndCooldownSystem.MinBasicMpCost, sk.MpCost);
                float cd = Mathf.Max(ClassSkillBarAndCooldownSystem.MinBasicCooldownSeconds, sk.CooldownSeconds);
                int ct = ComputeChargeTimeCost(sk.Id, sk.RequiredLevel, cd, isUlt);

                bool isAoe = !string.IsNullOrEmpty(sk.Mechanics) &&
                    (sk.Mechanics.IndexOf("área", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     sk.Mechanics.IndexOf("cruz", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     sk.Mechanics.IndexOf("equipe", StringComparison.OrdinalIgnoreCase) >= 0);

                string statusName;
                string statusDetail;
                Color statusCol;
                ResolveStatusPresentation(sk.InflictsStatus, dmgType, lang, out statusName, out statusDetail, out statusCol);

                string synergyKey;
                if (isBio)
                    synergyKey = dmgType == SkillDamageType.Heal || dmgType == SkillDamageType.Support
                        ? "synergy_bio_heal"
                        : "synergy_bio_offense";
                else
                    synergyKey = dmgType == SkillDamageType.Heal || dmgType == SkillDamageType.Support
                        ? "synergy_sucateiro_defense"
                        : "synergy_sucateiro_offense";

                string displayName = LocalizationCatalog.TranslateText(sk.Name, lang);

                result.Add(new AvatarCreationSkillCardData
                {
                    SkillId = sk.Id,
                    SlotIndex = i + 1,
                    IsUltimate = isUlt,
                    IsClonePathSkill = false,
                    SourceOwnerId = arcDef.Id,
                    SourceOwnerTitle = ownerTitle,
                    CommandSetName = cmdSet,
                    DisplayName = displayName,
                    Description = SkillPlayerTooltipText.HasText(sk.Id)
                        ? SkillPlayerTooltipText.Describe(sk.Id, sk.Mechanics, lang)
                        : LocalizationCatalog.TranslateText(SkillPlayerTooltipText.CleanFallback(sk.Mechanics ?? string.Empty), lang),
                    // A descrição de VFX é nota interna de arte; não é mostrada ao jogador.
                    VfxFlavor = string.Empty,
                    RequiredLevel = Mathf.Max(1, sk.RequiredLevel),
                    MpCost = mp,
                    CtCost = ct,
                    CtLabel = FormatCtLabel(ct, lang),
                    CooldownSeconds = cd,
                    RangeMax = Mathf.Max(1, sk.RangeMax),
                    IsAreaOfEffect = isAoe,
                    Element = sk.Element,
                    ElementLabel = TranslateElementName(sk.Element, lang),
                    ElementShortTag = TranslateElementShortTag(sk.Element, lang),
                    ElementColor = ResolveElementColor(sk.Element),
                    DamageType = dmgType,
                    DamageTypeLabel = TranslateDamageType(dmgType, lang),
                    DamageTypeColor = PDDesignSystem.DamageTypeColor(dmgType),
                    InflictsStatus = sk.InflictsStatus,
                    StatusName = statusName,
                    StatusDetail = statusDetail,
                    StatusAccentColor = statusCol,
                    BasePowerMultiplier = baseMult,
                    MaxRank = maxRank,
                    ScalingSummary = FormatScalingSummary(dmgType, baseMult, maxRank, lang),
                    SynergyNote = TranslateUi(synergyKey, lang),
                    SlotBadgeText = isUlt ? "★" : (i + 1).ToString(),
                    IconTexture = CombatSkillIconResolver.Resolve(sk.Id, arcDef.Id)
                });
            }

            return result;
        }

        /// <summary>
        /// Constrói um <see cref="AvatarCreationSkillCardData"/> para qualquer habilidade da Raiz do Clone
        /// (Sol / Vazio / Eterno), permitindo usar o mesmo Modal Alert Cósmico AAA no hover dos mini-ícones da Raiz.
        /// </summary>
        public static AvatarCreationSkillCardData BuildClonePathSkillData(
            ClonePathDefinition pathDef,
            ClonePathSkillSpec sk,
            int slotIndex1Based,
            GameLanguage? langOverride = null)
        {
            if (pathDef == null || sk == null) return null;

            var lang = langOverride ?? LocalizationCatalog.ActiveLanguage;
            bool isEn = lang == GameLanguage.EN;
            SkillDamageType dmgType = SkillDamageTypeRules.Classify(
                sk.SkillId, sk.Element, false, sk.IsSupportHeal, sk.IsPureSupport, sk.IsMagical, sk.TitlePt, sk.DescriptionPt);

            int mp = Mathf.Max(ClassSkillBarAndCooldownSystem.MinBasicMpCost, sk.MpCost);
            float cd = Mathf.Max(5f, sk.CooldownSeconds);
            int ct = ComputeChargeTimeCost(sk.SkillId, sk.RequiredLevel, cd, sk.IsCapstone);
            bool isAoe = sk.AoeRadius > 0 || sk.Shape != TargetShape.Single;

            ResolveStatusPresentation(sk.InflictsStatus, dmgType, lang, out string stName, out string stDetail, out Color stCol);

            string title = isEn && !string.IsNullOrEmpty(sk.TitleEn)
                ? sk.TitleEn
                : LocalizationCatalog.TranslateText(sk.TitlePt, lang);
            string desc = SkillPlayerTooltipText.HasText(sk.SkillId)
                ? SkillPlayerTooltipText.Describe(sk.SkillId, sk.DescriptionPt, lang)
                : (isEn && !string.IsNullOrEmpty(sk.DescriptionEn)
                    ? sk.DescriptionEn
                    : LocalizationCatalog.TranslateText(SkillPlayerTooltipText.CleanFallback(sk.DescriptionPt), lang));
            string tag = isEn && !string.IsNullOrEmpty(sk.ExclusiveTagEn)
                ? sk.ExclusiveTagEn
                : LocalizationCatalog.TranslateText(sk.ExclusiveTagPt, lang);
            tag = SkillPlayerTooltipText.CloneExclusiveTag(sk.SkillId, tag, !isEn && LocalizationCatalog.IsPortuguese(lang), lang);
            string ownerTitle = isEn && !string.IsNullOrEmpty(pathDef.TitleEn)
                ? pathDef.TitleEn
                : LocalizationCatalog.TranslateText(pathDef.TitlePt, lang);

            return new AvatarCreationSkillCardData
            {
                SkillId = sk.SkillId,
                SlotIndex = Mathf.Max(1, slotIndex1Based),
                IsUltimate = sk.IsCapstone,
                IsClonePathSkill = true,
                SourceOwnerId = pathDef.PathId,
                SourceOwnerTitle = ownerTitle,
                CommandSetName = tag,
                DisplayName = title,
                Description = desc,
                VfxFlavor = tag,
                RequiredLevel = Mathf.Max(1, sk.RequiredLevel),
                MpCost = mp,
                CtCost = ct,
                CtLabel = FormatCtLabel(ct, lang),
                CooldownSeconds = cd,
                RangeMax = Mathf.Max(1, sk.RangeMax),
                IsAreaOfEffect = isAoe,
                Element = sk.Element,
                ElementLabel = TranslateElementName(sk.Element, lang),
                ElementShortTag = TranslateElementShortTag(sk.Element, lang),
                ElementColor = ResolveElementColor(sk.Element),
                DamageType = dmgType,
                DamageTypeLabel = TranslateDamageType(dmgType, lang),
                DamageTypeColor = PDDesignSystem.DamageTypeColor(dmgType),
                InflictsStatus = sk.InflictsStatus,
                StatusName = stName,
                StatusDetail = stDetail,
                StatusAccentColor = stCol,
                BasePowerMultiplier = sk.PowerMultiplier,
                MaxRank = Mathf.Max(1, sk.MaxRank),
                ScalingSummary = FormatScalingSummary(dmgType, sk.PowerMultiplier, sk.MaxRank, lang),
                SynergyNote = TranslateUi("synergy_clone_path", lang),
                SlotBadgeText = sk.IsCapstone ? "★" : Mathf.Max(1, slotIndex1Based).ToString(),
                IconTexture = CombatSkillIconResolver.Resolve(sk.SkillId) ?? Resources.Load<Texture2D>(sk.ThumbnailResourcePath)
            };
        }

        private static void ResolveStatusPresentation(
            StatusEffectType status,
            SkillDamageType damageType,
            GameLanguage lang,
            out string statusName,
            out string statusDetail,
            out Color accentColor)
        {
            if (status != StatusEffectType.None)
            {
                var stDef = AetherChroniclesCatalog.GetStatus(status);
                if (stDef != null)
                {
                    statusName = LocalizationCatalog.TranslateText(stDef.NamePt, lang);
                    statusDetail = LocalizationCatalog.TranslateText(stDef.Mechanics, lang);
                    if (!ColorUtility.TryParseHtmlString(stDef.PrimaryColorHex, out accentColor))
                        accentColor = stDef.IsBuff ? new Color(0.42f, 0.96f, 0.76f, 1f) : new Color(0.98f, 0.56f, 0.44f, 1f);
                    return;
                }
                statusName = status.ToString();
                statusDetail = status.ToString();
                accentColor = new Color(0.55f, 0.90f, 1.00f, 1f);
                return;
            }

            if (damageType == SkillDamageType.Heal)
            {
                statusName = TranslateDamageType(SkillDamageType.Heal, lang);
                statusDetail = TranslateUi("status_none_heal", lang);
                accentColor = new Color(0.42f, 0.96f, 0.72f, 1f);
            }
            else if (damageType == SkillDamageType.Support)
            {
                statusName = TranslateDamageType(SkillDamageType.Support, lang);
                statusDetail = TranslateUi("status_none_support", lang);
                accentColor = new Color(0.48f, 0.88f, 1.00f, 1f);
            }
            else
            {
                statusName = TranslateDamageType(damageType, lang);
                statusDetail = TranslateUi("status_none_dmg", lang);
                accentColor = new Color(0.98f, 0.80f, 0.42f, 1f);
            }
        }

        /// <summary>
        /// Calcula a posição (left, top) inteligente do Modal Alert de Habilidades dentro da tela,
        /// preferindo abrir ao lado esquerdo do item focado/em hover e garantindo 100% que nunca saia da tela.
        /// </summary>
        public static Vector2 ComputeClampedAlertPosition(
            Rect anchorInRoot,
            float rootWidth,
            float rootHeight,
            float modalWidth,
            float modalHeight,
            float gap = 14f,
            float margin = 18f)
        {
            float safeRootW = rootWidth > 1f && !float.IsNaN(rootWidth) ? rootWidth : 1920f;
            float safeRootH = rootHeight > 1f && !float.IsNaN(rootHeight) ? rootHeight : 1080f;
            float safeModalW = Mathf.Clamp(modalWidth > 1f && !float.IsNaN(modalWidth) ? modalWidth : 486f, 220f, Mathf.Max(220f, safeRootW - margin * 2f));
            float safeModalH = Mathf.Clamp(modalHeight > 1f && !float.IsNaN(modalHeight) ? modalHeight : 426f, 180f, Mathf.Max(180f, safeRootH - margin * 2f));

            float x;
            float y;

            bool hasValidAnchor = anchorInRoot.width > 1f && anchorInRoot.height > 1f && !float.IsNaN(anchorInRoot.x) && !float.IsNaN(anchorInRoot.y);
            if (!hasValidAnchor)
            {
                x = (safeRootW - safeModalW) * 0.5f;
                y = (safeRootH - safeModalH) * 0.5f;
            }
            else
            {
                // Preferência 1: abrir à ESQUERDA do item da lista externa (sem cobrir a lista nem o modal direito)
                float leftCandidate = anchorInRoot.xMin - gap - safeModalW;
                float rightCandidate = anchorInRoot.xMax + gap;

                if (leftCandidate >= margin)
                    x = leftCandidate;
                else if (rightCandidate + safeModalW <= safeRootW - margin)
                    x = rightCandidate;
                else
                    x = Mathf.Clamp(leftCandidate, margin, Mathf.Max(margin, safeRootW - safeModalW - margin));

                // Alinha verticalmente ao centro do item em hover, travando dentro das margens superior/inferior
                y = anchorInRoot.center.y - safeModalH * 0.5f;
            }

            float maxX = Mathf.Max(margin, safeRootW - safeModalW - margin);
            float maxY = Mathf.Max(margin, safeRootH - safeModalH - margin);
            x = Mathf.Clamp(x, margin, maxX);
            y = Mathf.Clamp(y, margin, maxY);
            return new Vector2(Mathf.Round(x), Mathf.Round(y));
        }
    }
}
