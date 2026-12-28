using System;

namespace PlanetDiscover.Core.Cosmos
{
    /// <summary>
    /// Expressões faciais canônicas do Capitão Alden Vance (Ponte da Nave-Mãe ANU).
    /// </summary>
    public enum CaptainExpressionKind
    {
        Idle = 0,
        Alert = 1,
        Proud = 2
    }

    /// <summary>
    /// Fala individual de diálogo exibida no modal cinematográfico do Capitão Alden Vance.
    /// </summary>
    [Serializable]
    public sealed class CaptainDialogueLine
    {
        public string SpeakerName;
        public CaptainExpressionKind Expression;
        public string Text;
    }

    /// <summary>
    /// Evento formal e serializável (C# puro, zero UnityEngine) disparado ao concluir ou falhar
    /// uma operação do Modo História Cósmico.
    /// </summary>
    [Serializable]
    public sealed class CosmicMissionCompletionEvent
    {
        public string ActId;
        public int ActNumber;
        public string CodeLabel;
        public bool IsVictory;
        public bool FirstTimeClear;
        public int PlayerKills;
        public int RequiredPlayerKills;
        public int EnemiesDestroyed;
        public float ObjectiveIntegrity01;
        public float DurationSeconds;
        public int RewardSovereigns;
        public int RewardMetals;
        public int RewardMinerals;
        public int RewardOrganic;
        public int RewardCrystalDust;
        public string NextDestinationLabel;
        public string StatusSummary;
        public string[] UnlockedShipIds = Array.Empty<string>();
        public CaptainDialogueLine[] CaptainDialogue = Array.Empty<CaptainDialogueLine>();
    }

    /// <summary>
    /// Catálogo puro (zero UnityEngine) de identidade visual, detecção de locutor, diálogos
    /// cinematográficos e rótulos de UI em 7 idiomas (BR, PT, EN, FR, AL, CH, AR) para o
    /// Capitão Alden Vance, oficial de comando da Ponte da Nave-Mãe ANU.
    /// </summary>
    public static class CaptainAldenVanceCatalog
    {
        public const string CaptainDisplayName = "CAPITÃO ALDEN VANCE";
        public const string PortraitIdleResource = "Textures/UI/SpaceCombat/Captain/captain_alden_vance_idle";
        public const string PortraitAlertResource = "Textures/UI/SpaceCombat/Captain/captain_alden_vance_alert";
        public const string PortraitProudResource = "Textures/UI/SpaceCombat/Captain/captain_alden_vance_proud";
        public const string PortraitBustResource = "Textures/UI/SpaceCombat/Captain/captain_alden_vance_bust_cut";

        private static readonly string[] BridgeSpeakerTokens =
        {
            "ALDEN",
            "VANCE",
            "PONTE DA NAVE-MÃE",
            "PONTE DA NAVE-MAE",
            "PONTE ANU",
            "PONTE DE EMERGÊNCIA",
            "PONTE DE EMERGENCIA",
            "MOTHERSHIP BRIDGE",
            "ANU BRIDGE",
            "EMERGENCY BRIDGE"
        };

        public static string ResolvePortraitResource(CaptainExpressionKind expr)
        {
            switch (expr)
            {
                case CaptainExpressionKind.Alert:
                    return PortraitAlertResource;
                case CaptainExpressionKind.Proud:
                    return PortraitProudResource;
                default:
                    return PortraitIdleResource;
            }
        }

        public static bool IsMothershipBridgeSpeaker(string speaker)
        {
            if (string.IsNullOrWhiteSpace(speaker))
                return false;

            for (int i = 0; i < BridgeSpeakerTokens.Length; i++)
            {
                if (speaker.IndexOf(BridgeSpeakerTokens[i], StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }
            return false;
        }

        public static string ResolveDisplayName(string langCode)
        {
            switch (NormalizeLanguageCode(langCode))
            {
                case "BR":
                case "PT":
                    return CaptainDisplayName;
                case "EN":
                    return "CAPTAIN ALDEN VANCE";
                case "FR":
                    return "CAPITAINE ALDEN VANCE";
                case "AL":
                    return "KAPITÄN ALDEN VANCE";
                case "CH":
                    return "奥尔登·万斯舰长";
                case "AR":
                    return "القبطان ألدن فانس";
                default:
                    return CaptainDisplayName;
            }
        }

        public static string ResolveRoleSubtitle(string langCode)
        {
            switch (NormalizeLanguageCode(langCode))
            {
                case "BR":
                    return "Oficial de Comando — Ponte da Nave-Mãe ANU";
                case "PT":
                    return "Oficial de Comando — Ponte da Nave-Mãe ANU";
                case "EN":
                    return "Command Officer — ANU Mothership Bridge";
                case "FR":
                    return "Officier de Commandement — Passerelle du Vaisseau-Mère ANU";
                case "AL":
                    return "Kommandooffizier — Brücke des ANU-Mutterschiffs";
                case "CH":
                    return "指挥官 — ANU母舰舰桥";
                case "AR":
                    return "ضابط القيادة — جسر السفينة الأم ANU";
                default:
                    return "Oficial de Comando — Ponte da Nave-Mãe ANU";
            }
        }

        public static CaptainDialogueLine[] BuildMissionCompleteDialogue(
            int actNumber,
            bool isVictory,
            int playerKills,
            int requiredKills,
            int enemiesDestroyed,
            float objectiveIntegrity01,
            bool unlockedMotherShip,
            string langCode)
        {
            string lang = NormalizeLanguageCode(langCode);
            string speaker = ResolveDisplayName(lang);
            int safeAct = actNumber < 1 ? 1 : actNumber;
            int safeKills = playerKills < 0 ? 0 : playerKills;
            int safeReq = requiredKills < 0 ? 0 : requiredKills;
            int safeDestroyed = enemiesDestroyed < 0 ? 0 : enemiesDestroyed;
            if (safeDestroyed < safeKills)
                safeDestroyed = safeKills;

            float clampedIntegrity = float.IsNaN(objectiveIntegrity01) || float.IsInfinity(objectiveIntegrity01)
                ? 0f
                : (objectiveIntegrity01 < 0f ? 0f : (objectiveIntegrity01 > 1f ? 1f : objectiveIntegrity01));
            int integrityPct = (int)Math.Round(clampedIntegrity * 100f);
            string roman = ToRomanNumeral(safeAct);

            if (isVictory)
            {
                string line1;
                string line2;
                string line3;

                if (safeAct == 1)
                {
                    BuildAct1VictoryLines(lang, safeKills, safeReq, safeDestroyed, integrityPct, unlockedMotherShip, out line1, out line2, out line3);
                }
                else
                {
                    BuildLaterActVictoryLines(lang, safeAct, roman, safeKills, safeReq, safeDestroyed, integrityPct, out line1, out line2, out line3);
                }

                return new[]
                {
                    new CaptainDialogueLine { SpeakerName = speaker, Expression = CaptainExpressionKind.Alert, Text = line1 },
                    new CaptainDialogueLine { SpeakerName = speaker, Expression = CaptainExpressionKind.Idle, Text = line2 },
                    new CaptainDialogueLine { SpeakerName = speaker, Expression = CaptainExpressionKind.Proud, Text = line3 }
                };
            }

            string fail1;
            string fail2;
            string fail3;
            BuildDefeatLines(lang, safeAct, roman, safeKills, safeReq, safeDestroyed, integrityPct, out fail1, out fail2, out fail3);

            return new[]
            {
                new CaptainDialogueLine { SpeakerName = speaker, Expression = CaptainExpressionKind.Alert, Text = fail1 },
                new CaptainDialogueLine { SpeakerName = speaker, Expression = CaptainExpressionKind.Alert, Text = fail2 },
                new CaptainDialogueLine { SpeakerName = speaker, Expression = CaptainExpressionKind.Idle, Text = fail3 }
            };
        }

        public static string ResolveUiLabel(string key, string langCode)
        {
            if (string.IsNullOrEmpty(key))
                return string.Empty;

            string lang = NormalizeLanguageCode(langCode);
            switch (key)
            {
                case "mission_complete":
                    return Pick(lang,
                        "MISSÃO CONCLUÍDA",
                        "MISSÃO CONCLUÍDA",
                        "MISSION COMPLETE",
                        "MISSION ACCOMPLIE",
                        "MISSION ABGESCHLOSSEN",
                        "任务完成",
                        "اكتملت المهمة");

                case "mission_failed":
                    return Pick(lang,
                        "FALHA NA MISSÃO",
                        "MISSÃO FALHADA",
                        "MISSION FAILED",
                        "MISSION ÉCHOUÉE",
                        "MISSION FEHLGESCHLAGEN",
                        "任务失败",
                        "فشلت المهمة");

                case "btn_continue":
                    return Pick(lang,
                        "CONTINUAR",
                        "PROSSEGUIR",
                        "CONTINUE",
                        "CONTINUER",
                        "WEITER",
                        "继续",
                        "متابعة");

                case "btn_finish":
                    return Pick(lang,
                        "FINALIZAR",
                        "CONCLUIR",
                        "FINISH",
                        "TERMINER",
                        "ABSCHLIESSEN",
                        "结束",
                        "إنهاء");

                case "btn_board_mothership":
                    return Pick(lang,
                        "ENTRAR NA NAVE-MÃE",
                        "EMBARCAR NA NAVE-MÃE",
                        "BOARD MOTHERSHIP",
                        "MONTER À BORD",
                        "MUTTERSCHIFF BETRETEN",
                        "返回母舰",
                        "الصعود إلى السفينة الأم");

                case "btn_next_act":
                    return Pick(lang,
                        "PRÓXIMO ATO",
                        "ATO SEGUINTE",
                        "NEXT ACT",
                        "ACTE SUIVANT",
                        "NÄCHSTER AKT",
                        "下一幕",
                        "الفصل التالي");

                case "rewards_header":
                    return Pick(lang,
                        "RECOMPENSAS DA OPERAÇÃO",
                        "RECOMPENSAS DA OPERAÇÃO",
                        "OPERATION REWARDS",
                        "RÉCOMPENSES D'OPÉRATION",
                        "EINSATZBELOHNUNGEN",
                        "行动奖励",
                        "مكافآت العملية");

                case "unlocked_ships":
                    return Pick(lang,
                        "NAVES DESBLOQUEADAS",
                        "NAVES DESBLOQUEADAS",
                        "UNLOCKED SHIPS",
                        "VAISSEAUX DÉBLOQUÉS",
                        "FREIGESCHALTETE SCHIFFE",
                        "已解锁战舰",
                        "السفن المفتوحة");

                case "kills_label":
                    return Pick(lang,
                        "ABATES",
                        "ABATES",
                        "KILLS",
                        "ÉLIMINATIONS",
                        "ABSCHÜSSE",
                        "击毁数",
                        "الإصابات المدمرة");

                case "integrity_label":
                    return Pick(lang,
                        "INTEGRIDADE",
                        "INTEGRIDADE",
                        "INTEGRITY",
                        "INTÉGRITÉ",
                        "INTEGRITÄT",
                        "完整度",
                        "سلامة الهيكل");

                case "duration_label":
                    return Pick(lang,
                        "DURAÇÃO",
                        "DURAÇÃO",
                        "DURATION",
                        "DURÉE",
                        "DAUER",
                        "耗时",
                        "المدة");

                case "hint_enter":
                    return Pick(lang,
                        "[ENTER] / [ESPAÇO] Avançar",
                        "[ENTER] / [ESPAÇO] Continuar",
                        "[ENTER] / [SPACE] Advance",
                        "[ENTRÉE] / [ESPACE] Suivant",
                        "[ENTER] / [LEERTASTE] Weiter",
                        "[ENTER] / [空格] 继续",
                        "[ENTER] / [SPACE] متابعة");

                case "radio_badge":
                    return Pick(lang,
                        "TRANSMISSÃO DA PONTE",
                        "TRANSMISSÃO DA PONTE",
                        "BRIDGE TRANSMISSION",
                        "TRANSMISSION PASSERELLE",
                        "BRÜCKENÜBERTRAGUNG",
                        "舰桥通讯",
                        "بث من الجسر");

                case "next_objective":
                    return Pick(lang,
                        "PRÓXIMO DESTINO",
                        "DESTINO SEGUINTE",
                        "NEXT OBJECTIVE",
                        "PROCHAIN OBJECTIF",
                        "NÄCHSTES ZIEL",
                        "下一目标",
                        "الهدف التالي");

                case "replay_note":
                    return Pick(lang,
                        "Repetição — recompensas principais já resgatadas",
                        "Repetição — recompensas principais já recolhidas",
                        "Replay — primary rewards already claimed",
                        "Rejouer — récompenses principales déjà obtenues",
                        "Wiederholung — Hauptbelohnungen bereits erhalten",
                        "重复挑战 — 主要奖励已领取",
                        "إعادة المهمة — تم استلام المكافآت الرئيسية مسبقا");

                default:
                    return key;
            }
        }

        private static void BuildAct1VictoryLines(
            string lang,
            int kills,
            int requiredKills,
            int destroyed,
            int integrityPct,
            bool unlockedMotherShip,
            out string line1,
            out string line2,
            out string line3)
        {
            string tally = requiredKills > 0 ? kills + "/" + requiredKills : destroyed.ToString();

            switch (lang)
            {
                case "PT":
                    line1 = requiredKills > 0
                        ? "Piloto, aqui é a Ponte! A emboscada Arconte recuou — os nossos sensores confirmam " + tally + " abates pessoais sob fogo cerrado (" + destroyed + " hostis neutralizados no setor)."
                        : "Piloto, aqui é a Ponte! A emboscada Arconte foi quebrada com " + destroyed + " naves hostis destruídas em todo o perímetro.";
                    line2 = "A Nave-Mãe ANU aguentou a investida: integridade estrutural em " + integrityPct + "%, reatores estabilizados e doca do Hangar novamente despressurizada para receção.";
                    line3 = unlockedMotherShip
                        ? "Excelente manobra de defesa! As comportas da Nave-Mãe foram destrancadas — aproxime-se da estação e prima [F] para atracar e entrar no Hangar."
                        : "Defesa impecável! As docas estão abertas para si — aproxime-se da Nave-Mãe e prima [F] para regressar ao Hangar quando desejar.";
                    break;

                case "EN":
                    line1 = requiredKills > 0
                        ? "Pilot, Bridge here! The Archon ambush is breaking off — telemetry confirms " + tally + " personal kills under heavy fire (" + destroyed + " total hostiles neutralized)."
                        : "Pilot, Bridge here! The Archon ambush is broken with " + destroyed + " hostile craft destroyed across the perimeter.";
                    line2 = "The ANU Mothership weathered the assault: hull integrity stands at " + integrityPct + "%, reactors are stabilized, and the Hangar bay is cleared for approach.";
                    line3 = unlockedMotherShip
                        ? "Outstanding defense! Mothership docking locks are now unlocked — close in and press [F] to dock and enter the Hangar."
                        : "Flawless flying! Our docking corridor is open — close in on the Mothership and press [F] to return to the Hangar whenever ready.";
                    break;

                case "FR":
                    line1 = requiredKills > 0
                        ? "Pilote, ici la Passerelle ! L'embuscade Arconte se replie — nos capteurs confirment " + tally + " éliminations personnelles sous le feu (" + destroyed + " hostiles neutralisés)."
                        : "Pilote, ici la Passerelle ! L'embuscade Arconte est brisée avec " + destroyed + " vaisseaux ennemis détruits dans le secteur.";
                    line2 = "Le Vaisseau-Mère ANU a tenu bon : intégrité de coque à " + integrityPct + "%, réacteurs stabilisés et baie du Hangar prête pour l'approche.";
                    line3 = unlockedMotherShip
                        ? "Défense remarquable ! L'accès au Vaisseau-Mère est désormais déverrouillé — approchez-vous et appuyez sur [F] pour vous amarrer et entrer au Hangar."
                        : "Pilotage exemplaire ! Le couloir d'amarrage est ouvert — approchez du Vaisseau-Mère et appuyez sur [F] pour rejoindre le Hangar.";
                    break;

                case "AL":
                    line1 = requiredKills > 0
                        ? "Pilot, hier spricht die Brücke! Der Archon-Hinterhalt bricht ab — die Telemetrie bestätigt " + tally + " persönliche Abschüsse (" + destroyed + " Feinde insgesamt neutralisiert)."
                        : "Pilot, hier spricht die Brücke! Der Archon-Hinterhalt wurde mit " + destroyed + " zerstörten Feindschiffen durchbrochen.";
                    line2 = "Das ANU-Mutterschiff hat dem Angriff standgehalten: Hüllenintegrität bei " + integrityPct + "%, Reaktoren stabil und die Hangarbucht ist frei für den Anflug.";
                    line3 = unlockedMotherShip
                        ? "Hervorragende Verteidigung! Die Schleusen des Mutterschiffs sind jetzt entriegelt — nähere dich und drücke [F], um anzudocken und den Hangar zu betreten."
                        : "Makellose Leistung! Unser Andockkorridor ist geöffnet — nähere dich dem Mutterschiff und drücke [F], um jederzeit in den Hangar zurückzukehren.";
                    break;

                case "CH":
                    line1 = requiredKills > 0
                        ? "飞行员，这里是舰桥！执政官伏击舰队正在撤退——遥测确认你在密集火力下完成了 " + tally + " 次个人击毁（共歼灭 " + destroyed + " 艘敌舰）。"
                        : "飞行员，这里是舰桥！执政官伏击已被瓦解，防区内共击毁 " + destroyed + " 艘敌舰。";
                    line2 = "ANU母舰成功顶住了首轮冲击：目前舰体完整度为 " + integrityPct + "%，反应堆已稳定，机库泊位已清空待命。";
                    line3 = unlockedMotherShip
                        ? "干得漂亮！母舰对接权限现已解锁——请靠近母舰并按 [F] 停靠，进入机库整备吧。"
                        : "防守无懈可击！对接通道已经开放——随时靠近母舰并按 [F] 返回机库。";
                    break;

                case "AR":
                    line1 = requiredKills > 0
                        ? "أيها الطيار، هنا الجسر! كمين الأركون يتراجع — تؤكد القياسات تحقيق " + tally + " إصابات شخصية مدمرة (" + destroyed + " من الأعداء تم تحييدهم)."
                        : "أيها الطيار، هنا الجسر! تم كسر كمين الأركون وتدمير " + destroyed + " سفينة معادية في المحيط.";
                    line2 = "صمدت السفينة الأم ANU أمام الهجوم: سلامة الهيكل عند " + integrityPct + "%، والمفاعلات مستقرة، وحظيرة الطائرات جاهزة للاستقبال.";
                    line3 = unlockedMotherShip
                        ? "دفاع رائع! لقد تم فتح أقفال الالتحام بالسفينة الأم — اقترب واضغط [F] للالتحام ودخول الحظيرة."
                        : "أداء مثالي! ممر الالتحام مفتوح الآن — اقترب من السفينة الأم واضغط [F] للعودة إلى الحظيرة متى شئت.";
                    break;

                default: // BR
                    line1 = requiredKills > 0
                        ? "Piloto, aqui é a Ponte! A emboscada Arconte está recuando — os sensores confirmam " + tally + " abates pessoais sob fogo pesado (" + destroyed + " hostis neutralizados no total)."
                        : "Piloto, aqui é a Ponte! A emboscada Arconte foi quebrada com " + destroyed + " naves hostis destruídas no perímetro.";
                    line2 = "A Nave-Mãe ANU segurou o impacto: integridade do casco em " + integrityPct + "%, reatores estabilizados e a baía do Hangar está liberada para aproximação.";
                    line3 = unlockedMotherShip
                        ? "Excelente defesa! As comportas da Nave-Mãe foram desbloqueadas — aproxime-se da nave e pressione [F] para atracar e entrar no Hangar."
                        : "Defesa impecável! Nosso corredor de atracagem está aberto — aproxime-se da Nave-Mãe e pressione [F] para entrar no Hangar quando quiser.";
                    break;
            }
        }

        private static void BuildLaterActVictoryLines(
            string lang,
            int actNumber,
            string roman,
            int kills,
            int requiredKills,
            int destroyed,
            int integrityPct,
            out string line1,
            out string line2,
            out string line3)
        {
            bool isFinale = actNumber >= 10;
            string tally = requiredKills > 0 ? kills + "/" + requiredKills : destroyed.ToString();

            switch (lang)
            {
                case "PT":
                    line1 = requiredKills > 0
                        ? "Operação do Ato " + roman + " confirmada! A nossa ponte registou " + tally + " abates de objetivo e " + destroyed + " naves inimigas abatidas."
                        : "Operação do Ato " + roman + " concluída! A frota hostil recuou com " + destroyed + " naves destruídas em combate.";
                    line2 = "A telemetria do alvo indica integridade em " + integrityPct + "%. Os nossos esquadrões estão a reagrupar e as linhas de suprimento estão seguras.";
                    line3 = isFinale
                        ? "Conseguiste, comandante! O coração de ANU respira em paz graças à tua coragem. Regressa à Nave-Mãe — a frota inteira aguarda para te saudar."
                        : "Bom trabalho, piloto. Recalibre os sistemas no Hangar ou siga para o próximo setor assim que estiver pronto para nova ofensiva.";
                    break;

                case "EN":
                    line1 = requiredKills > 0
                        ? "Act " + roman + " operation confirmed! Bridge logs record " + tally + " objective kills and " + destroyed + " total hostile ships eliminated."
                        : "Act " + roman + " cleared! The hostile armada broke formation with " + destroyed + " vessels destroyed.";
                    line2 = "Objective integrity holds at " + integrityPct + "%. Allied squadrons are reforming and supply corridors are back under ANU control.";
                    line3 = isFinale
                        ? "We did it, Commander! The heart of ANU stands unbroken thanks to your resolve. Return to the Mothership — the entire fleet stands at attention."
                        : "Fine work, pilot. Refit your craft in the Hangar or advance to the next theater whenever you are ready to press the initiative.";
                    break;

                case "FR":
                    line1 = requiredKills > 0
                        ? "Opération de l'Acte " + roman + " confirmée ! La passerelle enregistre " + tally + " cibles abattues et " + destroyed + " vaisseaux ennemis éliminés."
                        : "Acte " + roman + " accompli ! L'armada ennemie a rompu la formation après " + destroyed + " pertes confirmées.";
                    line2 = "L'intégrité de l'objectif se maintient à " + integrityPct + "%. Nos escadrons se regroupent et les corridors de ravitaillement sont sécurisés.";
                    line3 = isFinale
                        ? "Victoire totale, commandant ! Le cœur d'ANU est sauf grâce à votre détermination. Rejoignez le Vaisseau-Mère — toute la flotte vous rend hommage."
                        : "Beau travail, pilote. Réparez et améliorez votre vaisseau au Hangar ou poursuivez vers le prochain secteur dès que vous êtes prêt.";
                    break;

                case "AL":
                    line1 = requiredKills > 0
                        ? "Operation von Akt " + roman + " bestätigt! Die Brücke meldet " + tally + " Zielabschüsse und insgesamt " + destroyed + " ausgeschaltete Feindschiffe."
                        : "Akt " + roman + " abgeschlossen! Die feindliche Armada zog sich nach " + destroyed + " zerstörten Schiffen zurück.";
                    line2 = "Die Integrität des Ziels liegt bei " + integrityPct + "%. Unsere Geschwader sammeln sich neu und die Nachschubwege sind wieder gesichert.";
                    line3 = isFinale
                        ? "Es ist vollbracht, Kommandant! Das Herz von ANU ist dank deines Mutes gerettet. Kehre zum Mutterschiff zurück — die gesamte Flotte salutiert."
                        : "Gute Arbeit, Pilot. Rüste dein Schiff im Hangar nach oder rücke zum nächsten Sektor vor, sobald du bereit bist.";
                    break;

                case "CH":
                    line1 = requiredKills > 0
                        ? "第 " + actNumber + " 幕行动已确认完成！舰桥记录显示达成 " + tally + " 次目标击毁，共歼灭 " + destroyed + " 艘敌舰。"
                        : "第 " + actNumber + " 幕战区已肃清！敌方舰队在损失 " + destroyed + " 艘战舰后全线溃退。";
                    line2 = "当前目标完整度维持在 " + integrityPct + "%。友军中队正在重新编队，补给航道已重新由ANU掌控。";
                    line3 = isFinale
                        ? "我们做到了，指挥官！正是你的勇气守护了ANU的核心。请返航母舰，全舰队都在等待向你致敬。"
                        : "干得出色，飞行员。你可以前往机库整备战舰，或者随时向下一个战区进发。";
                    break;

                case "AR":
                    line1 = requiredKills > 0
                        ? "تم تأكيد نجاح عملية الفصل " + actNumber + "! تسجل أجهزة الجسر " + tally + " من إصابات الهدف وتدمير " + destroyed + " سفينة معادية."
                        : "تم تطهير مسرح الفصل " + actNumber + "! تراجع الأسطول المعادي بعد خسارة " + destroyed + " سفينة.";
                    line2 = "تقف سلامة الهدف عند " + integrityPct + "%. تعيد الأسراب الصديقة تجميع صفوفها وقد أصبحت خطوط الإمداد آمنة من جديد.";
                    line3 = isFinale
                        ? "لقد فعلناها أيها القائد! لقد أنقذت شجاعتك قلب ANU. عد إلى السفينة الأم — الأسطول بأكمله بانتظار تحيتك."
                        : "عمل ممتاز أيها الطيار. جهز سفينتك في الحظيرة أو تقدم نحو الجبهة التالية متى كنت مستعدا.";
                    break;

                default: // BR
                    line1 = requiredKills > 0
                        ? "Operação do Ato " + roman + " confirmada! A ponte registrou " + tally + " abates da meta e " + destroyed + " naves hostis eliminadas."
                        : "Ato " + roman + " concluído! A armada inimiga quebrou formação após perder " + destroyed + " naves em combate.";
                    line2 = "A integridade do objetivo está em " + integrityPct + "%. Os esquadrões aliados estão se reagrupando e as rotas de suprimento seguem seguras.";
                    line3 = isFinale
                        ? "Conseguimos, comandante! O coração de ANU está a salvo graças à sua coragem. Retorne à Nave-Mãe — toda a frota aguarda para prestar continência."
                        : "Ótimo trabalho, piloto. Ajuste sua nave no Hangar ou avance para o próximo setor assim que estiver pronto para a ofensiva.";
                    break;
            }
        }

        private static void BuildDefeatLines(
            string lang,
            int actNumber,
            string roman,
            int kills,
            int requiredKills,
            int destroyed,
            int integrityPct,
            out string line1,
            out string line2,
            out string line3)
        {
            string tally = requiredKills > 0 ? kills + "/" + requiredKills : destroyed.ToString();

            switch (lang)
            {
                case "PT":
                    line1 = "Alerta vermelho na Ponte! Perdemos o controlo do perímetro no Ato " + roman + " — conseguimos confirmar apenas " + tally + " abates antes do recuo.";
                    line2 = "Integridade do objetivo em " + integrityPct + "%. As equipas de emergência estão a conter incêndios e a abrir uma janela de extração segura.";
                    line3 = "Não desanime, piloto. Regresse ao Hangar da Nave-Mãe, reforce o casco e o armamento e voltaremos a lançar o contra-ataque.";
                    break;

                case "EN":
                    line1 = "Red alert on the Bridge! We lost perimeter control during Act " + roman + " — sensors logged " + tally + " confirmed kills before the line broke.";
                    line2 = "Objective integrity is down to " + integrityPct + "%. Damage control teams are sealing breaches and holding an emergency extraction corridor open.";
                    line3 = "Stay sharp, pilot. Regroup inside the Mothership Hangar, repair and refit your loadout, and we will strike back stronger.";
                    break;

                case "FR":
                    line1 = "Alerte rouge sur la Passerelle ! Nous avons perdu le périmètre lors de l'Acte " + roman + " — seulement " + tally + " cibles confirmées avant le repli.";
                    line2 = "Intégrité de l'objectif réduite à " + integrityPct + "%. Les équipes d'urgence contiennent les brèches et maintiennent un couloir d'évacuation.";
                    line3 = "Gardez la tête froide, pilote. Repliez-vous au Hangar du Vaisseau-Mère, réparez votre équipement et nous reprendrons l'offensive.";
                    break;

                case "AL":
                    line1 = "Alarmstufe Rot auf der Brücke! In Akt " + roman + " wurde unser Perimeter durchbrochen — vor dem Rückzug wurden " + tally + " Abschüsse bestätigt.";
                    line2 = "Die Zielintegrität liegt nur noch bei " + integrityPct + "%. Notfallteams sichern die Schotten und halten den Rückzugskorridor offen.";
                    line3 = "Kopf hoch, Pilot. Kehre in den Hangar des Mutterschiffs zurück, rüste dein Schiff auf und wir starten den Gegenangriff.";
                    break;

                case "CH":
                    line1 = "舰桥拉响红色警报！第 " + actNumber + " 幕防线失守，撤离前仅确认达成 " + tally + " 次击毁。";
                    line2 = "目标完整度已降至 " + integrityPct + "%。损管小队正在紧急抢修，并全力维持撤离通道畅通。";
                    line3 = "不要气馁，飞行员。先返回母舰机库修复机体并强化武装，我们会重整旗鼓再度反击。";
                    break;

                case "AR":
                    line1 = "إنذار أحمر على الجسر! فقدنا السيطرة على المحيط خلال الفصل " + actNumber + " — سُجلت " + tally + " إصابات مؤكدة قبل التراجع.";
                    line2 = "انخفضت سلامة الهدف إلى " + integrityPct + "%. تعمل فرق الطوارئ على احتواء الأضرار وإبقاء ممر الانسحاب مفتوحا.";
                    line3 = "لا تستسلم أيها الطيار. عد إلى حظيرة السفينة الأم، أصلح سفينتك وعزز تسليحك، وسنعود لهجوم مضاد أقوى.";
                    break;

                default: // BR
                    line1 = "Alerta vermelho na Ponte! Perdemos o perímetro no Ato " + roman + " — os sensores registraram " + tally + " abates antes da ordem de recuo.";
                    line2 = "A integridade do objetivo caiu para " + integrityPct + "%. Equipes de controle de danos estão contendo brechas e mantendo o corredor de extração aberto.";
                    line3 = "Cabeça erguida, piloto. Retorne ao Hangar da Nave-Mãe, reforce o casco e o armamento e voltaremos com um contra-ataque decisivo.";
                    break;
            }
        }

        private static string NormalizeLanguageCode(string langCode)
        {
            if (string.IsNullOrWhiteSpace(langCode))
                return "BR";

            string norm = langCode.Trim().ToUpperInvariant().Replace('_', '-');
            if (norm == "BR" || norm == "PT-BR")
                return "BR";
            if (norm == "PT" || norm == "PT-PT")
                return "PT";
            if (norm == "EN" || norm.StartsWith("EN-", StringComparison.Ordinal))
                return "EN";
            if (norm == "FR" || norm.StartsWith("FR-", StringComparison.Ordinal))
                return "FR";
            if (norm == "AL" || norm == "DE" || norm.StartsWith("DE-", StringComparison.Ordinal))
                return "AL";
            if (norm == "CH" || norm == "ZH" || norm == "CN" || norm.StartsWith("ZH-", StringComparison.Ordinal))
                return "CH";
            if (norm == "AR" || norm.StartsWith("AR-", StringComparison.Ordinal))
                return "AR";
            return "BR";
        }

        private static string Pick(
            string lang,
            string br,
            string pt,
            string en,
            string fr,
            string al,
            string ch,
            string ar)
        {
            switch (lang)
            {
                case "PT": return pt;
                case "EN": return en;
                case "FR": return fr;
                case "AL": return al;
                case "CH": return ch;
                case "AR": return ar;
                default: return br;
            }
        }

        private static string ToRomanNumeral(int value)
        {
            switch (value)
            {
                case 1: return "I";
                case 2: return "II";
                case 3: return "III";
                case 4: return "IV";
                case 5: return "V";
                case 6: return "VI";
                case 7: return "VII";
                case 8: return "VIII";
                case 9: return "IX";
                case 10: return "X";
                default: return value.ToString();
            }
        }
    }
}
