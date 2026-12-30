using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using PlanetDiscover.Core;

namespace PlanetDiscover.Core.Mounts
{
    /// <summary>
    /// Catálogo puro de localização (7 idiomas oficiais: EN, BR, PT, CH, FR, AL, AR)
    /// para o sistema de Montarias Dual-Mode ANU.
    /// Zero dependências de UnityEngine/UnityEditor e zero emojis/glifos Unicode proibidos.
    /// </summary>
    public static class MountLocalization
    {
        private const int LangCount = 7;

        private static readonly Dictionary<string, string[]> Table = BuildTable();
        private static readonly IReadOnlyCollection<string> CachedKeys = BuildSortedKeys(Table);

        /// <summary>Total de chaves registradas no catálogo de montarias.</summary>
        public static int KeyCount => Table.Count;

        /// <summary>Coleção somente leitura e ordenada de todas as chaves registradas.</summary>
        public static IReadOnlyCollection<string> AllKeys => CachedKeys;

        /// <summary>
        /// Obtém a tradução de <paramref name="key"/> para <paramref name="lang"/>.
        /// Nunca retorna nulo ou string vazia.
        /// </summary>
        public static string Get(GameLanguage lang, string key, string fallbackPt = null, string fallbackEn = null)
        {
            bool preferPt = lang == GameLanguage.BR || lang == GameLanguage.PT;

            if (string.IsNullOrEmpty(key))
                return PickNonEmptyFallback(preferPt, fallbackPt, fallbackEn, "?");

            if (Table.TryGetValue(key, out string[] row) && row != null && row.Length == LangCount)
            {
                int idx = ToIndex(lang);
                string direct = row[idx];
                if (!string.IsNullOrEmpty(direct))
                    return direct;

                if (preferPt)
                {
                    if (!string.IsNullOrEmpty(row[1])) return row[1];
                    if (!string.IsNullOrEmpty(row[0])) return row[0];
                }
                else
                {
                    if (!string.IsNullOrEmpty(row[0])) return row[0];
                    if (!string.IsNullOrEmpty(row[1])) return row[1];
                }
            }

            return PickNonEmptyFallback(preferPt, fallbackPt, fallbackEn, key);
        }

        /// <summary>Obtém a tradução usando <see cref="LocalizationCatalog.ActiveLanguage"/>.</summary>
        public static string T(string key, string fallbackPt = null, string fallbackEn = null)
        {
            return Get(LocalizationCatalog.ActiveLanguage, key, fallbackPt, fallbackEn);
        }

        /// <summary>Formata a tradução usando <see cref="LocalizationCatalog.ActiveLanguage"/> de forma segura.</summary>
        public static string Format(string key, string fallbackPt, string fallbackEn, params object[] args)
        {
            return FormatLang(LocalizationCatalog.ActiveLanguage, key, fallbackPt, fallbackEn, args);
        }

        /// <summary>Formata a tradução para <paramref name="lang"/> protegendo contra exceções de formato.</summary>
        public static string FormatLang(GameLanguage lang, string key, string fallbackPt, string fallbackEn, params object[] args)
        {
            string pattern = Get(lang, key, fallbackPt, fallbackEn);
            if (args == null || args.Length == 0)
                return pattern;

            try
            {
                return string.Format(CultureInfo.InvariantCulture, pattern, args);
            }
            catch (FormatException)
            {
                return pattern;
            }
        }

        private static int ToIndex(GameLanguage lang)
        {
            switch (lang)
            {
                case GameLanguage.EN: return 0;
                case GameLanguage.BR: return 1;
                case GameLanguage.PT: return 2;
                case GameLanguage.CH: return 3;
                case GameLanguage.FR: return 4;
                case GameLanguage.AL: return 5;
                case GameLanguage.AR: return 6;
                default: return 1;
            }
        }

        private static string PickNonEmptyFallback(bool preferPt, string fallbackPt, string fallbackEn, string lastResort)
        {
            if (preferPt)
            {
                if (!string.IsNullOrEmpty(fallbackPt)) return fallbackPt;
                if (!string.IsNullOrEmpty(fallbackEn)) return fallbackEn;
            }
            else
            {
                if (!string.IsNullOrEmpty(fallbackEn)) return fallbackEn;
                if (!string.IsNullOrEmpty(fallbackPt)) return fallbackPt;
            }
            return string.IsNullOrEmpty(lastResort) ? "?" : lastResort;
        }

        private static IReadOnlyCollection<string> BuildSortedKeys(Dictionary<string, string[]> table)
        {
            var keys = new string[table.Count];
            table.Keys.CopyTo(keys, 0);
            Array.Sort(keys, StringComparer.Ordinal);
            return new ReadOnlyCollection<string>(keys);
        }

        private static void Add(
            Dictionary<string, string[]> d,
            string key,
            string en,
            string br,
            string pt,
            string ch,
            string fr,
            string al,
            string ar)
        {
            d[key] = new string[LangCount] { en, br, pt, ch, fr, al, ar };
        }

        private static Dictionary<string, string[]> BuildTable()
        {
            var d = new Dictionary<string, string[]>(40, StringComparer.Ordinal);

            // HUD
            Add(d, "mount.hud.mount",
                "Mount", "Montar", "Montar", "骑乘", "Monter", "Aufsteigen", "ركوب");
            Add(d, "mount.hud.dismount",
                "Dismount", "Desmontar", "Desmontar", "下骑", "Descendre", "Absteigen", "ترجل");
            Add(d, "mount.hud.ground",
                "Ground", "Terra", "Solo", "地面", "Sol", "Boden", "الأرض");
            Add(d, "mount.hud.flight",
                "Flight", "Voo", "Voo", "飞行", "Vol", "Flug", "طيران");
            Add(d, "mount.hud.switch_mode",
                "Switch Mode", "Alternar Modo", "Trocar Modo", "切换模式", "Changer de mode", "Modus wechseln", "تبديل الوضع");
            Add(d, "mount.hud.select_title",
                "ANU Mounts", "Montarias ANU", "Montadas ANU", "阿努坐骑", "Montures ANU", "ANU-Reittiere", "مراكب آنو");
            Add(d, "mount.hud.speed_fmt",
                "{0:0} m/s", "{0:0} m/s", "{0:0} m/s", "{0:0} m/s", "{0:0} m/s", "{0:0} m/s", "{0:0} m/s");
            Add(d, "mount.hud.ground_stat",
                "Ground Speed", "Vel. Terra", "Vel. Solo", "地面速度", "Vitesse sol", "Bodentempo", "السرعة الأرضية");
            Add(d, "mount.hud.air_stat",
                "Flight Speed", "Vel. Ar", "Vel. Voo", "飞行速度", "Vitesse vol", "Flugtempo", "سرعة الطيران");
            Add(d, "mount.hud.equipped",
                "Equipped", "Equipada", "Equipada", "已装备", "Équipée", "Ausgerüstet", "مجهز");
            Add(d, "mount.hud.equip",
                "Equip", "Equipar", "Equipar", "装备", "Équiper", "Ausrüsten", "تجهيز");
            Add(d, "mount.hud.close",
                "Close", "Fechar", "Fechar", "关闭", "Fermer", "Schließen", "إغلاق");
            Add(d, "mount.hud.altitude_fmt",
                "{0:0.0} m", "{0:0.0} m", "{0:0.0} m", "{0:0.0} m", "{0:0.0} m", "{0:0.0} m", "{0:0.0} m");
            Add(d, "mount.hud.toggle_hint",
                "[F7] Mount / Dismount", "[F7] Montar / Desmontar", "[F7] Montar / Desmontar", "[F7] 骑乘 / 下骑", "[F7] Monter / Descendre", "[F7] Auf- / Absteigen", "[F7] ركوب / ترجل");
            Add(d, "mount.hud.mode_hint",
                "[F8] Ground / Flight", "[F8] Terra / Voo", "[F8] Solo / Voo", "[F8] 地面 / 飞行", "[F8] Sol / Vol", "[F8] Boden / Flug", "[F8] أرضي / طيران");
            Add(d, "mount.hud.picker_open",
                "Select Mount", "Escolher Montaria", "Escolher Montada", "选择坐骑", "Choisir une monture", "Reittier wählen", "اختيار المركبة");

            // Roles / Arquétipos
            Add(d, "mount.role.ground_vehicle",
                "Ground Hover Vehicle", "Veículo Antigravidade", "Viatura Antigravidade", "反重力地面载具", "Véhicule antigravité", "Antigrav-Bodenfahrzeug", "مركبة أرضية مضادة للجاذبية");
            Add(d, "mount.role.ground_creature",
                "BioTech Ground Strider", "Criatura BioTech Terrestre", "Criatura BioTech de Solo", "生化地面坐骑", "Créature BioTech terrestre", "BioTech-Bodenkreatur", "كائن حيوي أرضي");
            Add(d, "mount.role.air_vehicle",
                "Aerial Hover Skiff", "Nave Skiff Aérea", "Esquife Aéreo", "浮空飞行艇", "Esquif aérien", "Antigrav-Flugskiff", "زورق جوي طائر");
            Add(d, "mount.role.air_creature",
                "BioTech Winged Mount", "Criatura BioTech Alada", "Criatura BioTech Voadora", "生化飞翼坐骑", "Créature BioTech ailée", "BioTech-Flugkreatur", "كائن حيوي مجنح");

            // Nomes das 4 montarias ANU
            Add(d, "mount.name.zephyr",
                "Zephyr", "Zéfiro", "Zéfiro", "西风号", "Zéphyr", "Zephir", "زيفير");
            Add(d, "mount.name.khor_lupine",
                "Khor-Lupine", "Khor-Lupino", "Khor-Lupino", "科尔狼骑", "Khor-Lupin", "Khor-Lupin", "خور-لوبين");
            Add(d, "mount.name.solaris_skiff",
                "Solaris Skiff", "Solaris Skiff", "Esquife Solaris", "曜阳浮艇", "Esquif Solaris", "Solaris-Skiff", "سولاريس سكف");
            Add(d, "mount.name.draco_seraph",
                "Draco-Seraph", "Draco-Serafim", "Draco-Serafim", "炽翼龙骑", "Draco-Séraphin", "Draco-Seraph", "دراكو سيراف");

            // Tags / Especialidades
            Add(d, "mount.tag.ground_spec",
                "GROUND", "TERRA", "SOLO", "地面", "SOL", "BODEN", "أرضي");
            Add(d, "mount.tag.air_spec",
                "AIR", "AR", "AR", "空域", "AIR", "LUFT", "جوي");
            Add(d, "mount.tag.no_wheels_antigrav",
                "Wheelless Anti-Gravity", "Sem Rodas / Antigravidade", "Sem Rodas / Antigrav.", "无轮反重力", "Sans roues / Antigravité", "Radlos / Antigrav", "بلا عجلات / مضاد للجاذبية");
            Add(d, "mount.tag.biotech_anu",
                "ANU BioTech", "BioTech ANU", "BioTech ANU", "阿努生化科技", "BioTech ANU", "ANU-BioTech", "تقنية آنو الحيوية");

            // Mensagens de estado
            Add(d, "mount.msg.mounted",
                "Mount engaged.", "Montaria ativada.", "Montada ativada.", "已启动坐骑。", "Monture activée.", "Reittier aktiviert.", "تم تفعيل المركبة.");
            Add(d, "mount.msg.dismounted",
                "Dismounted.", "Você desmontou.", "Desmontou.", "已离开坐骑。", "Monture désactivée.", "Abgestiegen.", "تم الترجل.");
            Add(d, "mount.msg.mode_ground",
                "Ground Hover mode active.", "Modo Terra (hover) ativo.", "Modo Solo (planagem) ativo.", "已切换至地面悬浮模式。", "Mode vol rasant au sol actif.", "Bodenschwebemodus aktiv.", "وضع التحليق الأرضي نشط.");
            Add(d, "mount.msg.mode_flight",
                "Flight mode active.", "Modo Voo ativo.", "Modo de Voo ativo.", "已切换至飞行模式。", "Mode vol actif.", "Flugmodus aktiv.", "وضع الطيران نشط.");
            Add(d, "mount.msg.not_allowed",
                "Mounts cannot be used in this zone.", "Montarias não são permitidas nesta área.", "Não é permitido usar montadas nesta zona.", "当前区域禁止使用坐骑。", "Les montures sont interdites dans cette zone.", "Reittiere sind in diesem Bereich gesperrt.", "لا يُسمح باستخدام المراكب في هذه المنطقة.");
            Add(d, "mount.msg.equipped_fmt",
                "Equipped: {0}", "Equipada: {0}", "Montada equipada: {0}", "已装备：{0}", "Équipée : {0}", "Ausgerüstet: {0}", "تم التجهيز: {0}");

            return d;
        }
    }
}
