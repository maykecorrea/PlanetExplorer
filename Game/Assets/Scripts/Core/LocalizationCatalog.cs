using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core
{
    public enum GameLanguage
    {
        EN = 0,
        BR = 1,
        PT = 2,
        CH = 3,
        FR = 4,
        AL = 5,
        AR = 6
    }

    /// <summary>
    /// Catálogo central bilíngue (PT/BR, EN e 7 idiomas de configurações) em C# puro (PlanetDiscover.Core).
    /// Compartilhado por Core, Backend e Presentation sem criar dependências cíclicas.
    /// </summary>
    public static class LocalizationCatalog
    {
        private static readonly Dictionary<string, string> SettingsEn = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["title"] = "GAME SETTINGS",
            ["sound"] = "SOUND",
            ["music"] = "Music",
            ["sfx"] = "Effects",
            ["graphics"] = "GRAPHICS",
            ["shadows"] = "Shadows",
            ["superhd"] = "Super HD",
            ["resolution"] = "Resolution",
            ["high"] = "High",
            ["medium"] = "Medium",
            ["low"] = "Low",
            ["languages"] = "LANGUAGES",
            ["save"] = "Save Progress",
            ["load"] = "Load Progress",
            ["close"] = "Back to Game (ESC)"
        };

        private static readonly Dictionary<string, string> SettingsPt = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["title"] = "DEFINIÇÕES DO JOGO",
            ["sound"] = "SOM",
            ["music"] = "Música",
            ["sfx"] = "Efeitos",
            ["graphics"] = "GRÁFICOS",
            ["shadows"] = "Sombras",
            ["superhd"] = "Super HD",
            ["resolution"] = "Resolução",
            ["high"] = "Alta",
            ["medium"] = "Média",
            ["low"] = "Baixa",
            ["languages"] = "IDIOMAS",
            ["save"] = "Guardar Progresso",
            ["load"] = "Carregar Progresso",
            ["close"] = "Voltar ao Jogo (ESC)"
        };

        private static readonly Dictionary<string, string> SettingsBr = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["title"] = "CONFIGURAÇÕES DO GAME",
            ["sound"] = "SOM",
            ["music"] = "Música",
            ["sfx"] = "Efeitos",
            ["graphics"] = "GRÁFICOS",
            ["shadows"] = "Sombras",
            ["superhd"] = "Super HD",
            ["resolution"] = "Resolução",
            ["high"] = "Alta",
            ["medium"] = "Média",
            ["low"] = "Baixa",
            ["languages"] = "IDIOMAS",
            ["save"] = "Salvar Progresso",
            ["load"] = "Carregar Progresso",
            ["close"] = "Voltar ao Jogo (ESC)"
        };

        private static readonly Dictionary<string, string> SettingsCh = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["title"] = "游戏设置",
            ["sound"] = "声音",
            ["music"] = "音乐",
            ["sfx"] = "音效",
            ["graphics"] = "画面",
            ["shadows"] = "阴影",
            ["superhd"] = "超高清",
            ["resolution"] = "分辨率",
            ["high"] = "高",
            ["medium"] = "中",
            ["low"] = "低",
            ["languages"] = "语言",
            ["save"] = "保存进度",
            ["load"] = "读取进度",
            ["close"] = "返回游戏 (ESC)"
        };

        private static readonly Dictionary<string, string> SettingsFr = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["title"] = "PARAMÈTRES DU JEU",
            ["sound"] = "SON",
            ["music"] = "Musique",
            ["sfx"] = "Effets",
            ["graphics"] = "GRAPHIQUES",
            ["shadows"] = "Ombres",
            ["superhd"] = "Super HD",
            ["resolution"] = "Résolution",
            ["high"] = "Haute",
            ["medium"] = "Moyenne",
            ["low"] = "Basse",
            ["languages"] = "LANGUES",
            ["save"] = "Sauvegarder",
            ["load"] = "Charger",
            ["close"] = "Retour au Jeu (ESC)"
        };

        private static readonly Dictionary<string, string> SettingsAl = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["title"] = "SPIELEINSTELLUNGEN",
            ["sound"] = "TON",
            ["music"] = "Musik",
            ["sfx"] = "Effekte",
            ["graphics"] = "GRAFIK",
            ["shadows"] = "Schatten",
            ["superhd"] = "Super HD",
            ["resolution"] = "Auflösung",
            ["high"] = "Hoch",
            ["medium"] = "Mittel",
            ["low"] = "Niedrig",
            ["languages"] = "SPRACHEN",
            ["save"] = "Speichern",
            ["load"] = "Laden",
            ["close"] = "Zurück zum Spiel (ESC)"
        };

        private static readonly Dictionary<string, string> SettingsAr = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["title"] = "إعدادات اللعبة (UAE)",
            ["sound"] = "الصوت",
            ["music"] = "الموسيقى",
            ["sfx"] = "المؤثرات",
            ["graphics"] = "الرسوميات",
            ["shadows"] = "الظلال",
            ["superhd"] = "فائق الدقة HD",
            ["resolution"] = "الدقة",
            ["high"] = "عالية",
            ["medium"] = "متوسطة",
            ["low"] = "منخفضة",
            ["languages"] = "اللغات",
            ["save"] = "حفظ التقدم",
            ["load"] = "تحميل التقدم",
            ["close"] = "العودة للعبة (ESC)"
        };

        private static readonly Dictionary<string, string> GameplayPt = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            // Sobrecarga / Fala Bilíngue (R10)
            ["voice.overweight"] = "Não consigo carregar mais",
            ["inventory.reject.overweight"] = "Não consigo carregar mais (peso máximo atingido).",
            ["inventory.reject.nospace"] = "Não consigo carregar mais (grade de inventário sem espaço).",

            // Checkpoint & Morte (R7)
            ["checkpoint.saved.banner"] = "PONTO DE CONTROLE SALVO",
            ["checkpoint.saved.detail"] = "PONTO DE CONTROLE SALVO — {0} (v{1})",
            ["checkpoint.refused.outside"] = "BLOQUEADO: Pise em um Disco de Checkpoint para salvar o progresso!",
            ["checkpoint.refused.combat"] = "BLOQUEADO: Não é possível salvar durante combate ou fora da exploração!",
            ["checkpoint.respawn"] = "Você morreu! Progresso restaurado no último Checkpoint: {0}.",
            ["checkpoint.rewind"] = "O Éter reconstituiu o instante do Checkpoint: {0}.",
            ["checkpoint.rewind.nosave"] = "Sem instante gravado no Disco, o Éter te devolve ao último ponto seguro.",
            ["checkpoint.rewind.line"] = "A Espiral se desfaz... o Éter devolve o instante gravado no Disco.",

            // Level Up & Atributos (R1)
            ["levelup.title"] = "SUBIU DE NÍVEL!",
            ["levelup.points_available"] = "Pontos de Atributo Disponíveis: {0}",
            ["attr.strength"] = "Força",
            ["attr.intelligence"] = "Inteligência",
            ["attr.dexterity"] = "Destreza",
            ["attr.stamina"] = "Vigor",
            ["attr.dharma"] = "Darma",
            ["attr.resistance"] = "Resistência",
            ["attr.wisdom"] = "Sabedoria",
            ["attr.speed"] = "Speed",
            ["attr.speed.card"] = "+1% Movimento · +1,5% Estudo Arcano · +2% Coleta & Fazenda",
            ["attr.spend"] = "+1 Ponto",
            ["attr.insufficient_points"] = "Nenhum ponto de atributo disponível.",
            ["status.hp"] = "Vida (HP)",
            ["status.mp"] = "Mana (MP)",
            ["status.armor"] = "Armadura",
            ["status.attack"] = "Ataque",
            ["status.damage"] = "Dano",
            ["status.xp"] = "Experiência",
            ["status.next_level"] = "Próximo Nível",
            ["resist.header"] = "Resistências Elementais",
            ["resist.fire"] = "Fogo",
            ["resist.ice"] = "Gelo",
            ["resist.poison"] = "Veneno",
            ["resist.lightning"] = "Raio",
            ["resist.cosmic"] = "Cósmico",

            // Árvore de Habilidades (R2)
            ["skills.title"] = "ÁRVORE DE HABILIDADES",
            ["skills.unlock"] = "Desbloquear",
            ["skills.upgrade"] = "Aprimorar",
            ["skills.rank"] = "Nível {0}/{1}",
            ["skills.req_level"] = "Nível Requerido: {0}",
            ["skills.prereq_missing"] = "Pré-requisito pendente: {0}",
            ["skills.jp_cost"] = "Custo: {0} JP",
            ["skills.mp_cost"] = "Custo MP: {0}",
            ["skills.locked"] = "Bloqueada",
            ["skills.maxed"] = "Nível Máximo",

            ["skills.species_chip"] = "Espécie",
            ["skills.confirm.kicker"] = "CONFIRMAR EVOLUÇÃO",
            ["skills.confirm.learn_title"] = "Aprender {0}?",
            ["skills.confirm.upgrade_title"] = "Evoluir {0}\npara o Nível {1}?",
            ["skills.confirm.improvements"] = "O QUE VAI MELHORAR",
            ["skills.confirm.cost"] = "Custo: {0} JP",
            ["skills.confirm.available_jp"] = "Disponível: {0} JP",
            ["skills.confirm.confirm"] = "CONFIRMAR",
            ["skills.confirm.cancel"] = "CANCELAR",
            ["skills.confirm.new_skill"] = "Nova habilidade  ·  Nível {0}/{1}",
            ["skills.confirm.level_transition"] = "Nível {0}  →  Nível {1} / {2}",
            ["skills.confirm.power_unlock"] = "Poder inicial ativado: multiplicador ×{0}",
            ["skills.confirm.passive_on"] = "Bônus passivo ativo permanentemente no personagem",
            ["skills.confirm.combat_mp"] = "Liberada para uso em combate (Custo: {0} MP)",
            ["skills.confirm.combat_free"] = "Liberada para uso em combate (Sem custo de MP)",
            ["skills.confirm.power_up"] = "Potência da habilidade: ×{0} → ×{1} (+{2}%)",
            ["skills.confirm.passive_up"] = "Efeito passivo fortalecido (+{0}% sobre a base)",
            ["skills.confirm.efficiency_mp"] = "Eficiência de dano/efeito elevada para +{0}% mantendo {1} MP",
            ["skills.confirm.efficiency_free"] = "Eficiência de dano/efeito elevada para +{0}% (0 MP)",
            ["skills.confirm.capstone"] = "★ Habilidade Suprema amplificada no ápice da constelação",
            ["skills.confirm.mastery"] = "★ Maestria máxima alcançada ({0}/{1})",
            ["skills.confirm.path_unlock"] = "✦ Caminho liberado na árvore: {0}",
            ["skills.dmgtype.physical"] = "Físico",
            ["skills.dmgtype.magical"] = "Mágico",
            ["skills.dmgtype.mixed"] = "Misto",
            ["skills.dmgtype.heal"] = "Cura",
            ["skills.dmgtype.support"] = "Suporte",
            ["skills.dmgtype.passive"] = "Passiva",
            ["skills.dmg.base"] = "Dano base",
            ["skills.dmg.next"] = "Nv.{0}: {1}",
            ["skills.dmg.chip"] = "Dano base {0} · {1}",
            ["skills.dmg.chip_next"] = "Dano base {0} · {1}  →  Nv.{2}: {3}",
            ["skills.confirm.success_learn"] = "Habilidade aprendida",
            ["skills.confirm.success_upgrade"] = "Habilidade evoluída",

            // Barra de habilidades livre (hotbar)
            ["hotbar.assign.title"] = "ATALHO DA HABILIDADE",
            ["hotbar.assign.subtitle"] = "Escolha em qual slot (1–8) {0} fica. Slot ocupado troca de lugar.",
            ["hotbar.assign.empty"] = "Livre",
            ["hotbar.assign.cancel"] = "CANCELAR (Esc)",
            ["hotbar.assign.done"] = "{0} no slot {1}",
            ["hotbar.assign.passive"] = "Habilidades passivas não vão para a barra.",
            ["hotbar.assign.hint"] = "Botão direito: escolher o atalho",
            ["hotbar.picker.title"] = "SLOT {0}: ESCOLHER HABILIDADE",
            ["hotbar.picker.hint"] = "Clique numa habilidade para colocá-la neste slot. Esc fecha.",
            ["hotbar.picker.in_slot"] = "no slot {0}",
            ["hotbar.picker.current"] = "ATUAL",
            ["hotbar.picker.clear"] = "ESVAZIAR SLOT",
            ["hotbar.picker.none"] = "Nenhuma habilidade aprendida ainda.",
            ["hotbar.picker.stats"] = "Nv.{0}  ·  {1} MP  ·  Recarga {2}",
            ["hotbar.picker.count"] = "{0} habilidades",
            ["hotbar.picker.lvl"] = "Nv.{0}",
            ["hotbar.picker.cd"] = "Recarga {0}",
            ["hotbar.picker.cd_none"] = "Sem recarga",
            ["hotbar.picker.nocost"] = "Sem custo",
            ["hotbar.picker.aoe"] = "Área",
            ["hotbar.picker.heal"] = "Cura",
            ["hotbar.picker.buff"] = "Bênção",
            ["hotbar.slot.empty_title"] = "Slot {0} livre",
            ["hotbar.slot.empty_body"] = "Botão direito para escolher uma habilidade.",
            ["hotbar.slot.rclick"] = "Botão direito: trocar habilidade",
            ["hotbar.slot.lock"] = "Nv.{0}",
            ["hotbar.tactical_only"] = "Só em combate tático",

            // Modais Divididos & Inventário em Grade (R9, R10)
            ["modal.tab.weapons"] = "Armas",
            ["modal.tab.armor"] = "Armaduras",
            ["modal.tab.potions"] = "Poções e Pergaminhos",
            ["modal.tab.status"] = "Status e Atributos",
            ["modal.tab.classes"] = "Classes",
            ["modal.tab.skills"] = "Habilidades",
            ["inventory.weight"] = "Peso",
            ["inventory.gold"] = "SOB",
            ["inventory.defense"] = "Defesa",
            ["inventory.gem_slots"] = "Slots de Gema",
            ["inventory.price"] = "Preço",
            ["inventory.req_level"] = "Nível Requerido",
            ["inventory.size"] = "Espaço",

            // Mapa em 3 Estados (R8)
            ["map.state.large"] = "Mapa Expandido",
            ["map.state.small"] = "Minimapa",
            ["map.state.hidden"] = "Mapa Oculto",
            ["map.toggle_hint"] = "Alternar Mapa (N)"
        };

        private static readonly Dictionary<string, string> GameplayEn = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            // Overload / Bilingual Voice (R10)
            ["voice.overweight"] = "I can't carry any more",
            ["inventory.reject.overweight"] = "I can't carry any more (maximum weight reached).",
            ["inventory.reject.nospace"] = "I can't carry any more (no free space on inventory grid).",

            // Checkpoint & Death (R7)
            ["checkpoint.saved.banner"] = "CHECK POINT SAVED",
            ["checkpoint.saved.detail"] = "CHECK POINT SAVED — {0} (v{1})",
            ["checkpoint.refused.outside"] = "BLOCKED: Stand on a Checkpoint Disc to save your progress!",
            ["checkpoint.refused.combat"] = "BLOCKED: You cannot save during combat or outside exploration!",
            ["checkpoint.respawn"] = "You died! Restored progress at last Checkpoint: {0}.",
            ["checkpoint.rewind"] = "The Aether reconstituted the Checkpoint instant: {0}.",
            ["checkpoint.rewind.nosave"] = "With no instant etched in the Disc, the Aether returns you to the last safe point.",
            ["checkpoint.rewind.line"] = "The Spiral unravels... the Aether returns the instant etched in the Disc.",

            // Level Up & Attributes (R1)
            ["levelup.title"] = "LEVEL UP!",
            ["levelup.points_available"] = "Available Attribute Points: {0}",
            ["attr.strength"] = "Strength",
            ["attr.intelligence"] = "Intelligence",
            ["attr.dexterity"] = "Dexterity",
            ["attr.stamina"] = "Stamina",
            ["attr.dharma"] = "Dharma",
            ["attr.resistance"] = "Resistance",
            ["attr.wisdom"] = "Wisdom",
            ["attr.speed"] = "Speed",
            ["attr.speed.card"] = "+1% Movement · +1.5% Arcane Study · +2% Gathering & Farming",
            ["attr.spend"] = "+1 Point",
            ["attr.insufficient_points"] = "No attribute points available.",
            ["status.hp"] = "Health (HP)",
            ["status.mp"] = "Mana (MP)",
            ["status.armor"] = "Armor",
            ["status.attack"] = "Attack",
            ["status.damage"] = "Damage",
            ["status.xp"] = "Experience",
            ["status.next_level"] = "Next Level",
            ["resist.header"] = "Elemental Resistances",
            ["resist.fire"] = "Fire",
            ["resist.ice"] = "Ice",
            ["resist.poison"] = "Poison",
            ["resist.lightning"] = "Lightning",
            ["resist.cosmic"] = "Cosmic",

            // Skill Tree (R2)
            ["skills.title"] = "SKILL TREE",
            ["skills.unlock"] = "Unlock",
            ["skills.upgrade"] = "Upgrade",
            ["skills.rank"] = "Rank {0}/{1}",
            ["skills.req_level"] = "Required Level: {0}",
            ["skills.prereq_missing"] = "Missing prerequisite: {0}",
            ["skills.jp_cost"] = "Cost: {0} JP",
            ["skills.mp_cost"] = "MP Cost: {0}",
            ["skills.locked"] = "Locked",
            ["skills.maxed"] = "Max Rank",

            ["skills.species_chip"] = "Species",
            ["skills.confirm.kicker"] = "CONFIRM UPGRADE",
            ["skills.confirm.learn_title"] = "Learn {0}?",
            ["skills.confirm.upgrade_title"] = "Evolve {0}\nto Rank {1}?",
            ["skills.confirm.improvements"] = "WHAT WILL IMPROVE",
            ["skills.confirm.cost"] = "Cost: {0} JP",
            ["skills.confirm.available_jp"] = "Available: {0} JP",
            ["skills.confirm.confirm"] = "CONFIRM",
            ["skills.confirm.cancel"] = "CANCEL",
            ["skills.confirm.new_skill"] = "New skill  ·  Rank {0}/{1}",
            ["skills.confirm.level_transition"] = "Rank {0}  →  Rank {1} / {2}",
            ["skills.confirm.power_unlock"] = "Starting power unlocked: multiplier ×{0}",
            ["skills.confirm.passive_on"] = "Passive bonus active permanently on the character",
            ["skills.confirm.combat_mp"] = "Unlocked for combat use (Cost: {0} MP)",
            ["skills.confirm.combat_free"] = "Unlocked for combat use (No MP cost)",
            ["skills.confirm.power_up"] = "Skill power: ×{0} → ×{1} (+{2}%)",
            ["skills.confirm.passive_up"] = "Passive effect strengthened (+{0}% over the base)",
            ["skills.confirm.efficiency_mp"] = "Damage/effect efficiency raised to +{0}% while keeping {1} MP",
            ["skills.confirm.efficiency_free"] = "Damage/effect efficiency raised to +{0}% (0 MP)",
            ["skills.confirm.capstone"] = "★ Supreme skill amplified at the constellation apex",
            ["skills.confirm.mastery"] = "★ Maximum mastery reached ({0}/{1})",
            ["skills.confirm.path_unlock"] = "✦ Tree path unlocked: {0}",
            ["skills.dmgtype.physical"] = "Physical",
            ["skills.dmgtype.magical"] = "Magical",
            ["skills.dmgtype.mixed"] = "Mixed",
            ["skills.dmgtype.heal"] = "Heal",
            ["skills.dmgtype.support"] = "Support",
            ["skills.dmgtype.passive"] = "Passive",
            ["skills.dmg.base"] = "Base damage",
            ["skills.dmg.next"] = "Lv.{0}: {1}",
            ["skills.dmg.chip"] = "Base damage {0} · {1}",
            ["skills.dmg.chip_next"] = "Base damage {0} · {1}  →  Lv.{2}: {3}",
            ["skills.confirm.success_learn"] = "Skill learned",
            ["skills.confirm.success_upgrade"] = "Skill evolved",

            // Free skill hotbar
            ["hotbar.assign.title"] = "SKILL HOTKEY",
            ["hotbar.assign.subtitle"] = "Pick the slot (1–8) for {0}. An occupied slot swaps places.",
            ["hotbar.assign.empty"] = "Free",
            ["hotbar.assign.cancel"] = "CANCEL (Esc)",
            ["hotbar.assign.done"] = "{0} on slot {1}",
            ["hotbar.assign.passive"] = "Passive skills can't go on the hotbar.",
            ["hotbar.assign.hint"] = "Right-click: choose the hotkey",
            ["hotbar.picker.title"] = "SLOT {0}: CHOOSE A SKILL",
            ["hotbar.picker.hint"] = "Click a skill to put it in this slot. Esc closes.",
            ["hotbar.picker.in_slot"] = "in slot {0}",
            ["hotbar.picker.current"] = "CURRENT",
            ["hotbar.picker.clear"] = "EMPTY SLOT",
            ["hotbar.picker.none"] = "No skills learned yet.",
            ["hotbar.picker.stats"] = "Lv.{0}  ·  {1} MP  ·  Cooldown {2}",
            ["hotbar.picker.count"] = "{0} skills",
            ["hotbar.picker.lvl"] = "Lv.{0}",
            ["hotbar.picker.cd"] = "Cooldown {0}",
            ["hotbar.picker.cd_none"] = "No cooldown",
            ["hotbar.picker.nocost"] = "No cost",
            ["hotbar.picker.aoe"] = "Area",
            ["hotbar.picker.heal"] = "Heal",
            ["hotbar.picker.buff"] = "Blessing",
            ["hotbar.slot.empty_title"] = "Slot {0} empty",
            ["hotbar.slot.empty_body"] = "Right-click to choose a skill.",
            ["hotbar.slot.rclick"] = "Right-click: change skill",
            ["hotbar.slot.lock"] = "Lv.{0}",
            ["hotbar.tactical_only"] = "Tactical combat only",

            // Split Modals & Grid Inventory (R9, R10)
            ["modal.tab.weapons"] = "Weapons",
            ["modal.tab.armor"] = "Armor",
            ["modal.tab.potions"] = "Potions & Scrolls",
            ["modal.tab.status"] = "Status & Attributes",
            ["modal.tab.classes"] = "Classes",
            ["modal.tab.skills"] = "Skills",
            ["inventory.weight"] = "Weight",
            ["inventory.gold"] = "SOB",
            ["inventory.defense"] = "Defense",
            ["inventory.gem_slots"] = "Gem Slots",
            ["inventory.price"] = "Price",
            ["inventory.req_level"] = "Required Level",
            ["inventory.size"] = "Size",

            // 3-State Map (R8)
            ["map.state.large"] = "Full Map Overlay",
            ["map.state.small"] = "Minimap",
            ["map.state.hidden"] = "Map Hidden",
            ["map.toggle_hint"] = "Toggle Map (N)"
        };

        /// <summary>Idioma global sincronizado por GameSettingsManager e GameSession.</summary>
        public static GameLanguage ActiveLanguage { get; set; } = GameLanguage.BR;

        public static bool IsPortuguese(GameLanguage lang) =>
            lang == GameLanguage.BR || lang == GameLanguage.PT;

        public static bool IsEnglishLike(GameLanguage lang) => !IsPortuguese(lang);

        public static bool IsEnglishActive => IsEnglishLike(ActiveLanguage);

        /// <summary>Seletor multilíngue imediato respeitando o idioma ativo (todos os 7 idiomas do sistema).</summary>
        public static string T(string pt, string en) => T(pt, en, ActiveLanguage);

        /// <summary>Seletor multilíngue explícito por GameLanguage (BR, EN, PT, FR, AL, CH, AR).</summary>
        public static string T(string pt, string en, GameLanguage lang)
        {
            if (lang == GameLanguage.BR)
                return pt ?? string.Empty;
            if (lang == GameLanguage.EN)
                return en ?? pt ?? string.Empty;
            return MultiLanguageTextCatalog.Translate(pt ?? en ?? string.Empty, lang, en);
        }

        /// <summary>Traduz qualquer texto PT-BR de UI/jogo para o idioma ativo (todos os 7 idiomas).</summary>
        public static string TranslateText(string text) => TranslateText(text, ActiveLanguage);

        /// <summary>Traduz qualquer texto PT-BR de UI/jogo para <paramref name="lang"/> (BR, EN, PT, FR, AL, CH, AR).</summary>
        public static string TranslateText(string text, GameLanguage lang)
        {
            if (string.IsNullOrEmpty(text) || lang == GameLanguage.BR)
                return text ?? string.Empty;
            if (lang == GameLanguage.EN)
                return EnglishTextCatalog.Translate(text);
            return MultiLanguageTextCatalog.Translate(text, lang);
        }

        public static IEnumerable<string> AllGameplayKeys => GameplayEn.Keys;

        public static string GetOverweightVoiceLine(GameLanguage lang) =>
            Get("voice.overweight", lang);

        public static string Get(string key, GameLanguage lang = GameLanguage.BR)
        {
            if (string.IsNullOrEmpty(key)) return string.Empty;

            Dictionary<string, string> settingsMap;
            switch (lang)
            {
                case GameLanguage.EN: settingsMap = SettingsEn; break;
                case GameLanguage.PT: settingsMap = SettingsPt; break;
                case GameLanguage.CH: settingsMap = SettingsCh; break;
                case GameLanguage.FR: settingsMap = SettingsFr; break;
                case GameLanguage.AL: settingsMap = SettingsAl; break;
                case GameLanguage.AR: settingsMap = SettingsAr; break;
                default: settingsMap = SettingsBr; break;
            }

            if (settingsMap.TryGetValue(key, out string settingsVal))
                return settingsVal;

            if (lang == GameLanguage.BR && GameplayPt.TryGetValue(key, out string brVal))
                return brVal;

            if (lang == GameLanguage.EN && GameplayEn.TryGetValue(key, out string enDirect))
                return enDirect;

            GameplayPt.TryGetValue(key, out string ptVal);
            GameplayEn.TryGetValue(key, out string enVal);
            if (!string.IsNullOrEmpty(ptVal) || !string.IsNullOrEmpty(enVal))
                return MultiLanguageTextCatalog.Translate(ptVal ?? enVal, lang, enVal);

            return key;
        }

        /// <summary>
        /// Texto principal "Dormindo" para o prelúdio cinematográfico de entrada no Mundo dos Sonhos em todos os 7 idiomas oficiais.
        /// </summary>
        public static string GetDreamSleepingTitle(GameLanguage lang)
        {
            switch (lang)
            {
                case GameLanguage.EN: return "Sleeping";
                case GameLanguage.PT: return "A dormir";
                case GameLanguage.FR: return "En sommeil";
                case GameLanguage.AL: return "Schlafend";
                case GameLanguage.CH: return "沉睡中";
                case GameLanguage.AR: return "نائم";
                default:              return "Dormindo";
            }
        }

        /// <summary>
        /// Subtítulo etéreo do prelúdio de sono antes do loading do Mundo dos Sonhos em todos os 7 idiomas oficiais.
        /// </summary>
        public static string GetDreamSleepingSubtitle(GameLanguage lang)
        {
            switch (lang)
            {
                case GameLanguage.EN: return "ENTERING THE DREAM WORLD";
                case GameLanguage.PT: return "A ENTRAR NO MUNDO DOS SONHOS";
                case GameLanguage.FR: return "ENTRÉE DANS LE MONDE DES RÊVES";
                case GameLanguage.AL: return "EINTRITT IN DIE TRAUMWELT";
                case GameLanguage.CH: return "正在步入梦境世界";
                case GameLanguage.AR: return "الدخول إلى عالم الأحلام";
                default:              return "ADENTRANDO O MUNDO DOS SONHOS";
            }
        }

        /// <summary>
        /// Rótulo curto do badge/selo de proteção de invulnerabilidade em todos os 7 idiomas oficiais.
        /// </summary>
        public static string GetInvulnerableBadgeLabel(GameLanguage lang)
        {
            switch (lang)
            {
                case GameLanguage.EN: return "INVULNERABLE";
                case GameLanguage.PT: return "INVULNERÁVEL";
                case GameLanguage.FR: return "INVULNÉRABLE";
                case GameLanguage.AL: return "UNVERWUNDBAR";
                case GameLanguage.CH: return "无敌保护";
                case GameLanguage.AR: return "حصين";
                default:              return "INVULNERÁVEL";
            }
        }

        /// <summary>
        /// Tooltip descritivo do estado de invulnerabilidade conforme a origem (tutorial, vídeo ou ambos) em todos os 7 idiomas oficiais.
        /// </summary>
        public static string GetInvulnerableTooltip(GameLanguage lang, bool fromTutorial, bool fromVideo)
        {
            if (fromTutorial && fromVideo)
            {
                switch (lang)
                {
                    case GameLanguage.EN: return "Invulnerable — protected during tutorials and videos";
                    case GameLanguage.PT: return "Invulnerável — protegido durante tutoriais e vídeos";
                    case GameLanguage.FR: return "Invulnérable — protégé pendant les tutoriels et vidéos";
                    case GameLanguage.AL: return "Unverwundbar — während Tutorials und Videos geschützt";
                    case GameLanguage.CH: return "无敌状态 — 教程与视频播放期间受到保护";
                    case GameLanguage.AR: return "حصين — محمي أثناء الدروس والفيديوهات";
                    default:              return "Invulnerável — protegido durante tutoriais e vídeos";
                }
            }

            if (fromVideo)
            {
                switch (lang)
                {
                    case GameLanguage.EN: return "Invulnerable — protected during video cutscene";
                    case GameLanguage.PT: return "Invulnerável — protegido durante o vídeo";
                    case GameLanguage.FR: return "Invulnérable — protégé pendant la vidéo";
                    case GameLanguage.AL: return "Unverwundbar — während des Videos geschützt";
                    case GameLanguage.CH: return "无敌状态 — 视频播放期间受到保护";
                    case GameLanguage.AR: return "حصين — محمي أثناء الفيديو";
                    default:              return "Invulnerável — protegido durante o vídeo";
                }
            }

            switch (lang)
            {
                case GameLanguage.EN: return "Invulnerable — protected during tutorial";
                case GameLanguage.PT: return "Invulnerável — protegido durante o tutorial";
                case GameLanguage.FR: return "Invulnérable — protégé pendant le tutoriel";
                case GameLanguage.AL: return "Unverwundbar — während des Tutorials geschützt";
                case GameLanguage.CH: return "无敌状态 — 教程期间受到保护";
                case GameLanguage.AR: return "حصين — محمي أثناء الدرس";
                default:              return "Invulnerável — protegido durante o tutorial";
            }
        }

        /// <summary>
        /// Rótulo curto de duração ativa para o ícone de invulnerabilidade no tray de status do HUD em todos os 7 idiomas oficiais.
        /// </summary>
        public static string GetInvulnerableActiveDurationLabel(GameLanguage lang)
        {
            switch (lang)
            {
                case GameLanguage.EN: return "Active";
                case GameLanguage.PT: return "Ativo";
                case GameLanguage.FR: return "Actif";
                case GameLanguage.AL: return "Aktiv";
                case GameLanguage.CH: return "生效中";
                case GameLanguage.AR: return "نشط";
                default:              return "Ativo";
            }
        }

        public static string Format(string key, GameLanguage lang, params object[] args)
        {
            string pattern = Get(key, lang);
            if (args == null || args.Length == 0) return pattern;
            try
            {
                return string.Format(pattern, args);
            }
            catch (FormatException)
            {
                return pattern;
            }
        }
    }
}
