using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core
{
    /// <summary>
    /// Catálogo dedicado de localização nos 7 idiomas oficiais do Planet Discover
    /// (<see cref="GameLanguage.BR"/>, <see cref="GameLanguage.PT"/>, <see cref="GameLanguage.EN"/>,
    /// <see cref="GameLanguage.FR"/>, <see cref="GameLanguage.AL"/>, <see cref="GameLanguage.CH"/>,
    /// <see cref="GameLanguage.AR"/>) para o botão AAA da Espada Cósmica de Ataque Automático no HUD.
    /// 100% C# puro em <c>PlanetDiscover.Core</c> (sem dependência de UnityEngine).
    /// </summary>
    public static class AutoAttackLocalizationCatalog
    {
        private static readonly GameLanguage[] SupportedLanguages =
        {
            GameLanguage.BR,
            GameLanguage.PT,
            GameLanguage.EN,
            GameLanguage.FR,
            GameLanguage.AL,
            GameLanguage.CH,
            GameLanguage.AR
        };

        /// <summary>Todos os 7 idiomas suportados oficialmente pelo botão de Ataque Automático.</summary>
        public static IReadOnlyList<GameLanguage> AllLanguages => SupportedLanguages;

        /// <summary>
        /// Rótulo principal exibido na pílula sob o medalhão da espada cósmica no idioma ativo.
        /// Nunca retorna placeholders fixos como "AUTO" ou "AUTO ON".
        /// </summary>
        public static string GetButtonLabel(GameLanguage language)
        {
            switch (language)
            {
                case GameLanguage.BR: return "AUTO ATAQUE";
                case GameLanguage.PT: return "AUTO ATAQUE";
                case GameLanguage.EN: return "AUTO ATTACK";
                case GameLanguage.FR: return "ATTAQUE AUTO";
                case GameLanguage.AL: return "AUTO-ANGRIFF";
                case GameLanguage.CH: return "自动攻击";
                case GameLanguage.AR: return "هجوم تلقائي";
                default:              return "AUTO ATAQUE";
            }
        }

        /// <summary>
        /// Texto base do tooltip com atalho de teclado localizado nos 7 idiomas.
        /// </summary>
        public static string GetTooltipBase(GameLanguage language)
        {
            switch (language)
            {
                case GameLanguage.BR: return "Ataque Automático [Espaço]";
                case GameLanguage.PT: return "Ataque Automático [Espaço]";
                case GameLanguage.EN: return "Auto-Attack [Space]";
                case GameLanguage.FR: return "Attaque Automatique [Espace]";
                case GameLanguage.AL: return "Auto-Angriff [Leertaste]";
                case GameLanguage.CH: return "自动攻击 [空格]";
                case GameLanguage.AR: return "هجوم تلقائي [مسافة]";
                default:              return "Ataque Automático [Espaço]";
            }
        }

        /// <summary>
        /// Indicador curto de estado (Ligado / Desligado) localizado nos 7 idiomas.
        /// </summary>
        public static string GetStateWord(GameLanguage language, bool enabled)
        {
            switch (language)
            {
                case GameLanguage.BR:
                case GameLanguage.PT: return enabled ? "ATIVO" : "DESATIVADO";
                case GameLanguage.EN: return enabled ? "ON" : "OFF";
                case GameLanguage.FR: return enabled ? "ACTIVÉ" : "DÉSACTIVÉ";
                case GameLanguage.AL: return enabled ? "AKTIV" : "AUS";
                case GameLanguage.CH: return enabled ? "已开启" : "已关闭";
                case GameLanguage.AR: return enabled ? "مفعل" : "متوقف";
                default:              return enabled ? "ATIVO" : "DESATIVADO";
            }
        }

        /// <summary>
        /// Tooltip completo exibido no hover do medalhão de Ataque Automático.
        /// </summary>
        public static string GetTooltip(GameLanguage language, bool enabled)
        {
            return GetTooltipBase(language) + " · " + GetStateWord(language, enabled);
        }

        /// <summary>
        /// True para idiomas cujos glifos (CJK / Árabe) exigem fonte Unicode de fallback no uGUI Text
        /// (pois a fonte estilizada latina PlanetDiscoverCosmicTitle não contém glifos CH/AR).
        /// </summary>
        public static bool RequiresUnicodeFallbackFont(GameLanguage language)
        {
            return language == GameLanguage.CH || language == GameLanguage.AR;
        }

        /// <summary>
        /// Largura recomendada (px lógicos) da pílula de rótulo sob o medalhão (74×74) para caber
        /// confortavelmente sem corte e sem ultrapassar a margem direita da tela 1920×1080.
        /// </summary>
        public static float GetPreferredPillWidth(GameLanguage language)
        {
            switch (language)
            {
                case GameLanguage.CH: return 82f;
                case GameLanguage.AR: return 90f;
                case GameLanguage.FR:
                case GameLanguage.AL: return 94f;
                default:              return 92f;
            }
        }

        /// <summary>
        /// Tamanho de fonte calibrado (px) para leitura nítida em linha única dentro da pílula em todos os 7 idiomas.
        /// </summary>
        public static int GetPreferredPillFontSize(GameLanguage language)
        {
            return language == GameLanguage.CH ? 11 : 10;
        }

        /// <summary>
        /// Largura recomendada (px lógicos) do balão de tooltip lateral para evitar quebra ou corte.
        /// </summary>
        public static float GetPreferredTooltipWidth(GameLanguage language)
        {
            switch (language)
            {
                case GameLanguage.FR: return 296f;
                case GameLanguage.BR:
                case GameLanguage.PT: return 284f;
                case GameLanguage.AL: return 268f;
                case GameLanguage.CH: return 212f;
                case GameLanguage.AR: return 236f;
                default:              return 232f;
            }
        }

        // ---- Modal de Rotação de Combate Automático (7 idiomas, texto puro sem emojis/glifos-ícone) ----

        /// <summary>Título principal do modal de rotação de combate automático.</summary>
        public static string GetModalTitle(GameLanguage language)
        {
            switch (language)
            {
                case GameLanguage.BR: return "ROTAÇÃO DE COMBATE";
                case GameLanguage.PT: return "ROTAÇÃO DE COMBATE";
                case GameLanguage.EN: return "COMBAT ROTATION";
                case GameLanguage.FR: return "ROTATION DE COMBAT";
                case GameLanguage.AL: return "KAMPFROTATION";
                case GameLanguage.CH: return "战斗循环";
                case GameLanguage.AR: return "تسلسل القتال";
                default:              return "ROTAÇÃO DE COMBATE";
            }
        }

        /// <summary>Subtítulo do modal indicando quantas habilidades estão ativas na rotação.</summary>
        public static string GetModalSubtitle(GameLanguage language, int activeCount)
        {
            int n = activeCount < 0 ? 0 : activeCount;
            switch (language)
            {
                case GameLanguage.BR:
                case GameLanguage.PT:
                    return n == 1
                        ? "1 habilidade na rotação automática"
                        : n + " habilidades na rotação automática";
                case GameLanguage.EN:
                    return n == 1
                        ? "1 skill in auto rotation"
                        : n + " skills in auto rotation";
                case GameLanguage.FR:
                    return n == 1
                        ? "1 compétence en rotation auto"
                        : n + " compétences en rotation auto";
                case GameLanguage.AL:
                    return n == 1
                        ? "1 Fähigkeit in der Auto-Rotation"
                        : n + " Fähigkeiten in der Auto-Rotation";
                case GameLanguage.CH:
                    return n + " 个技能在自动循环中";
                case GameLanguage.AR:
                    return n == 1
                        ? "1 مهارة في التسلسل التلقائي"
                        : n + " مهارات في التسلسل التلقائي";
                default:
                    return n == 1
                        ? "1 habilidade na rotação automática"
                        : n + " habilidades na rotação automática";
            }
        }

        /// <summary>Rótulo do interruptor de energia do modal quando o ataque automático está ligado.</summary>
        public static string GetModalPowerOnLabel(GameLanguage language)
        {
            switch (language)
            {
                case GameLanguage.BR: return "AUTO ATIVO";
                case GameLanguage.PT: return "AUTO ATIVO";
                case GameLanguage.EN: return "AUTO ON";
                case GameLanguage.FR: return "AUTO ACTIVÉ";
                case GameLanguage.AL: return "AUTO AKTIV";
                case GameLanguage.CH: return "自动开启";
                case GameLanguage.AR: return "التلقائي مفعل";
                default:              return "AUTO ATIVO";
            }
        }

        /// <summary>Rótulo do interruptor de energia do modal quando o ataque automático está desligado.</summary>
        public static string GetModalPowerOffLabel(GameLanguage language)
        {
            switch (language)
            {
                case GameLanguage.BR: return "AUTO DESLIGADO";
                case GameLanguage.PT: return "AUTO DESLIGADO";
                case GameLanguage.EN: return "AUTO OFF";
                case GameLanguage.FR: return "AUTO DÉSACTIVÉ";
                case GameLanguage.AL: return "AUTO AUS";
                case GameLanguage.CH: return "自动关闭";
                case GameLanguage.AR: return "التلقائي متوقف";
                default:              return "AUTO DESLIGADO";
            }
        }

        /// <summary>Rótulo do botão rápido para incluir todas as habilidades disponíveis na rotação.</summary>
        public static string GetModalEnableAllLabel(GameLanguage language)
        {
            switch (language)
            {
                case GameLanguage.BR: return "ATIVAR TODAS";
                case GameLanguage.PT: return "ATIVAR TODAS";
                case GameLanguage.EN: return "ENABLE ALL";
                case GameLanguage.FR: return "TOUT ACTIVER";
                case GameLanguage.AL: return "ALLE AKTIVIEREN";
                case GameLanguage.CH: return "全部启用";
                case GameLanguage.AR: return "تفعيل الكل";
                default:              return "ATIVAR TODAS";
            }
        }

        /// <summary>Rótulo do botão rápido para limpar a rotação e usar apenas o ataque básico.</summary>
        public static string GetModalBasicOnlyLabel(GameLanguage language)
        {
            switch (language)
            {
                case GameLanguage.BR: return "SÓ BÁSICO";
                case GameLanguage.PT: return "SÓ BÁSICO";
                case GameLanguage.EN: return "BASIC ONLY";
                case GameLanguage.FR: return "BASE SEULE";
                case GameLanguage.AL: return "NUR BASIS";
                case GameLanguage.CH: return "仅普攻";
                case GameLanguage.AR: return "الأساسي فقط";
                default:              return "SÓ BÁSICO";
            }
        }

        /// <summary>Título da seção de habilidades ativas ordenadas na rotação.</summary>
        public static string GetModalActiveSectionTitle(GameLanguage language)
        {
            switch (language)
            {
                case GameLanguage.BR: return "ORDEM DE ROTAÇÃO ATIVA";
                case GameLanguage.PT: return "ORDEM DE ROTAÇÃO ATIVA";
                case GameLanguage.EN: return "ACTIVE ROTATION ORDER";
                case GameLanguage.FR: return "ORDRE DE ROTATION ACTIF";
                case GameLanguage.AL: return "AKTIVE ROTATIONSREIHENFOLGE";
                case GameLanguage.CH: return "当前循环顺序";
                case GameLanguage.AR: return "ترتيب التسلسل النشط";
                default:              return "ORDEM DE ROTAÇÃO ATIVA";
            }
        }

        /// <summary>Título da seção de habilidades disponíveis para adicionar à rotação.</summary>
        public static string GetModalAvailableSectionTitle(GameLanguage language)
        {
            switch (language)
            {
                case GameLanguage.BR: return "HABILIDADES DISPONÍVEIS";
                case GameLanguage.PT: return "HABILIDADES DISPONÍVEIS";
                case GameLanguage.EN: return "AVAILABLE SKILLS";
                case GameLanguage.FR: return "COMPÉTENCES DISPONIBLES";
                case GameLanguage.AL: return "VERFÜGBARE FÄHIGKEITEN";
                case GameLanguage.CH: return "可用技能";
                case GameLanguage.AR: return "المهارات المتاحة";
                default:              return "HABILIDADES DISPONÍVEIS";
            }
        }

        /// <summary>Mensagem exibida quando não há nenhuma habilidade na rotação ativa.</summary>
        public static string GetModalEmptyActiveHint(GameLanguage language)
        {
            switch (language)
            {
                case GameLanguage.BR: return "Nenhuma habilidade na rotação. O ataque automático usará apenas o ataque básico.";
                case GameLanguage.PT: return "Nenhuma habilidade na rotação. O ataque automático usará apenas o ataque básico.";
                case GameLanguage.EN: return "No skills in rotation. Auto-attack will use basic attacks only.";
                case GameLanguage.FR: return "Aucune compétence dans la rotation. L'attaque auto utilisera uniquement l'attaque de base.";
                case GameLanguage.AL: return "Keine Fähigkeiten in der Rotation. Der Auto-Angriff nutzt nur Basisangriffe.";
                case GameLanguage.CH: return "循环中暂无技能。自动攻击将仅使用普通攻击。";
                case GameLanguage.AR: return "لا توجد مهارات في التسلسل. سيستخدم الهجوم التلقائي الهجوم الأساسي فقط.";
                default:              return "Nenhuma habilidade na rotação. O ataque automático usará apenas o ataque básico.";
            }
        }

        /// <summary>Mensagem exibida quando todas as habilidades disponíveis já foram adicionadas.</summary>
        public static string GetModalEmptyAvailableHint(GameLanguage language)
        {
            switch (language)
            {
                case GameLanguage.BR: return "Todas as habilidades desbloqueadas já estão na rotação.";
                case GameLanguage.PT: return "Todas as habilidades desbloqueadas já estão na rotação.";
                case GameLanguage.EN: return "All unlocked skills are already in rotation.";
                case GameLanguage.FR: return "Toutes les compétences débloquées sont déjà dans la rotation.";
                case GameLanguage.AL: return "Alle freigeschalteten Fähigkeiten sind bereits in der Rotation.";
                case GameLanguage.CH: return "所有已解锁技能均已加入循环。";
                case GameLanguage.AR: return "جميع المهارات المفتوحة مضافة بالفعل إلى التسلسل.";
                default:              return "Todas as habilidades desbloqueadas já estão na rotação.";
            }
        }

        /// <summary>Rótulo do botão para adicionar uma habilidade à rotação.</summary>
        public static string GetModalAddLabel(GameLanguage language)
        {
            switch (language)
            {
                case GameLanguage.BR: return "ADICIONAR";
                case GameLanguage.PT: return "ADICIONAR";
                case GameLanguage.EN: return "ADD";
                case GameLanguage.FR: return "AJOUTER";
                case GameLanguage.AL: return "HINZUFÜGEN";
                case GameLanguage.CH: return "添加";
                case GameLanguage.AR: return "إضافة";
                default:              return "ADICIONAR";
            }
        }

        /// <summary>Rótulo do botão para remover uma habilidade da rotação.</summary>
        public static string GetModalRemoveLabel(GameLanguage language)
        {
            switch (language)
            {
                case GameLanguage.BR: return "REMOVER";
                case GameLanguage.PT: return "REMOVER";
                case GameLanguage.EN: return "REMOVE";
                case GameLanguage.FR: return "RETIRER";
                case GameLanguage.AL: return "ENTFERNEN";
                case GameLanguage.CH: return "移除";
                case GameLanguage.AR: return "إزالة";
                default:              return "REMOVER";
            }
        }

        /// <summary>Tooltip do controle que move uma habilidade para cima na prioridade.</summary>
        public static string GetModalMoveUpTooltip(GameLanguage language)
        {
            switch (language)
            {
                case GameLanguage.BR: return "Mover para cima na rotação";
                case GameLanguage.PT: return "Mover para cima na rotação";
                case GameLanguage.EN: return "Move up in rotation";
                case GameLanguage.FR: return "Monter dans la rotation";
                case GameLanguage.AL: return "In der Rotation nach oben";
                case GameLanguage.CH: return "在循环中上移";
                case GameLanguage.AR: return "تحريك لأعلى في التسلسل";
                default:              return "Mover para cima na rotação";
            }
        }

        /// <summary>Tooltip do controle que move uma habilidade para baixo na prioridade.</summary>
        public static string GetModalMoveDownTooltip(GameLanguage language)
        {
            switch (language)
            {
                case GameLanguage.BR: return "Mover para baixo na rotação";
                case GameLanguage.PT: return "Mover para baixo na rotação";
                case GameLanguage.EN: return "Move down in rotation";
                case GameLanguage.FR: return "Descendre dans la rotation";
                case GameLanguage.AL: return "In der Rotation nach unten";
                case GameLanguage.CH: return "在循环中下移";
                case GameLanguage.AR: return "تحريك لأسفل في التسلسل";
                default:              return "Mover para baixo na rotação";
            }
        }

        /// <summary>Dica de rodapé explicando a prioridade de execução e o atalho rápido.</summary>
        public static string GetModalFooterHint(GameLanguage language)
        {
            switch (language)
            {
                case GameLanguage.BR: return "A primeira habilidade pronta fora de recarga será lançada. Botão direito no medalhão liga ou desliga rápido.";
                case GameLanguage.PT: return "A primeira habilidade pronta fora de recarga será lançada. Botão direito no medalhão liga ou desliga rápido.";
                case GameLanguage.EN: return "The first ready skill off cooldown will be cast. Right-click the medallion to toggle quickly.";
                case GameLanguage.FR: return "La première compétence prête hors recharge sera lancée. Clic droit sur le médaillon pour basculer rapidement.";
                case GameLanguage.AL: return "Die erste bereite Fähigkeit ohne Abklingzeit wird gewirkt. Rechtsklick auf das Medaillon schaltet schnell um.";
                case GameLanguage.CH: return "将优先施放第一个冷却完毕的技能。右键点击徽章可快速开关。";
                case GameLanguage.AR: return "سيتم إطلاق أول مهارة جاهزة خارج وقت الانتظار. انقر بزر الفأرة الأيمن على الميدالية للتبديل السريع.";
                default:              return "A primeira habilidade pronta fora de recarga será lançada. Botão direito no medalhão liga ou desliga rápido.";
            }
        }

        /// <summary>Rótulo do botão primário para salvar a rotação e iniciar o ataque automático.</summary>
        public static string GetModalConfirmAndStartLabel(GameLanguage language)
        {
            switch (language)
            {
                case GameLanguage.BR: return "CONFIRMAR E INICIAR";
                case GameLanguage.PT: return "CONFIRMAR E INICIAR";
                case GameLanguage.EN: return "CONFIRM & START";
                case GameLanguage.FR: return "CONFIRMER ET LANCER";
                case GameLanguage.AL: return "BESTÄTIGEN & STARTEN";
                case GameLanguage.CH: return "确认并开始";
                case GameLanguage.AR: return "تأكيد وبدء";
                default:              return "CONFIRMAR E INICIAR";
            }
        }

        /// <summary>Rótulo do botão para fechar o modal.</summary>
        public static string GetModalCloseLabel(GameLanguage language)
        {
            switch (language)
            {
                case GameLanguage.BR: return "FECHAR";
                case GameLanguage.PT: return "FECHAR";
                case GameLanguage.EN: return "CLOSE";
                case GameLanguage.FR: return "FERMER";
                case GameLanguage.AL: return "SCHLIESSEN";
                case GameLanguage.CH: return "关闭";
                case GameLanguage.AR: return "إغلاق";
                default:              return "FECHAR";
            }
        }

        /// <summary>Linha extra de tooltip explicando clique esquerdo (configurar) e clique direito (atalho rápido).</summary>
        public static string GetModalRightClickHint(GameLanguage language)
        {
            switch (language)
            {
                case GameLanguage.BR: return "Clique esquerdo: configurar rotação · Clique direito: ligar/desligar rápido";
                case GameLanguage.PT: return "Clique esquerdo: configurar rotação · Clique direito: ligar/desligar rápido";
                case GameLanguage.EN: return "Left-click: configure rotation · Right-click: quick toggle";
                case GameLanguage.FR: return "Clic gauche : configurer la rotation · Clic droit : bascule rapide";
                case GameLanguage.AL: return "Linksklick: Rotation anpassen · Rechtsklick: schnell umschalten";
                case GameLanguage.CH: return "左键：配置循环 · 右键：快速开关";
                case GameLanguage.AR: return "نقر أيسر: إعداد التسلسل · نقر أيمن: تبديل سريع";
                default:              return "Clique esquerdo: configurar rotação · Clique direito: ligar/desligar rápido";
            }
        }
    }
}
