using System;
using System.Collections.Generic;
using PlanetDiscover.Core;

namespace PlanetDiscover.Core.Cosmos
{
    /// <summary>Arquétipo mecânico exclusivo de cada um dos 10 Atos Cósmicos (I–X).</summary>
    public enum CosmicActMechanicKind
    {
        MothershipDefense = 0,
        ShieldRelayPylons = 1,
        OrbitalSiegeBatteries = 2,
        GravityWellsAndChronoPulses = 3,
        PlanetaryArkEscort = 4,
        WorldEaterThreePhases = 5,
        RiftPortalsAndGravityMines = 6,
        DualPolarityWings = 7,
        CivilianFreightersAndEmpStorm = 8,
        TenHeroesCitadelStasis = 9
    }

    /// <summary>Polaridade de escudo ressonante usada no Ato VIII (Solar / Sombra).</summary>
    public enum PolarityShieldMode
    {
        None = 0,
        Solar = 1,
        Shadow = 2
    }

    /// <summary>
    /// Especificação determinística pura (zero UnityEngine) das mecânicas exclusivas de um Ato Cósmico.
    /// Alinhada 1:1 com os IDs e contratos de <see cref="CosmicStoryCampaignCatalog"/> (Atos I–X).
    /// </summary>
    public sealed class CosmicActMechanicSpec
    {
        public string ActId;
        public int ActNumber;
        public CosmicActMechanicKind Kind;

        public string BadgeLabelPt;
        public string BadgeLabelEn;
        public string SummaryPt;
        public string SummaryEn;
        public string SubObjectiveLabelPt;
        public string SubObjectiveLabelEn;

        public int SubObjectiveCount;
        public bool ProtectObjective;
        public int RequiredPlayerKills;
        public float ProtectedObjectiveMaxHp;
        public float ProtectedObjectiveMaxShield;
        public int ProtectedRefugeesCount;

        public float DamageReductionWhileSubObjectivesAlive;
        public float PolarityResonantDamageReduction;

        public float PeriodicHazardIntervalSeconds;
        public float PeriodicHazardWarningSeconds;
        public float PeriodicHazardDurationSeconds;
        public float HazardDrainPerSecond;

        public float[] BossPhaseThresholds;
        public bool SupportsBossRegenShield;
        public bool SupportsSwarmSummon;
        public bool SupportsFocusFireCounter;
        public bool HasGravityMines;
        public int AlliedHeroSquadronCount;

        public string BossTitlePt;
        public string BossTitleEn;
        public string HazardAlertPt;
        public string HazardAlertEn;
        public string CounterActionHintPt;
        public string CounterActionHintEn;
    }

    /// <summary>Eventos discretos emitidos por <see cref="CosmicActMechanicsRules.AdvanceTimers"/>.</summary>
    public struct CosmicActMechanicTickResult
    {
        public bool HazardWarningStarted;
        public bool HazardTriggered;
        public bool HazardEnded;
        public bool PolaritySwapped;
        public bool OverloadTriggered;
        public bool SwarmReinforcementRequested;
        public bool FocusFireCounterWindowOpened;
        public float DrainToApplyThisTick;
        public string HudAlertMessage;
    }

    /// <summary>Máquina de estado pura e serializável executada pelo runtime 3D de cada Ato Cósmico.</summary>
    [Serializable]
    public sealed class CosmicActMechanicRuntimeState
    {
        public string ActId = "";
        public CosmicActMechanicKind Kind;

        public int SubObjectivesTotal;
        public int SubObjectivesDestroyed;
        public int SubObjectivesAlive => Math.Max(0, SubObjectivesTotal - SubObjectivesDestroyed);

        public int ProtectedFreightersTotal;
        public int ProtectedFreightersLost;
        public int ProtectedFreightersAlive => Math.Max(0, ProtectedFreightersTotal - ProtectedFreightersLost);
        public int RefugeesTotal;
        public int RefugeesSaved;

        public float ProtectedObjectiveHp;
        public float ProtectedObjectiveMaxHp;
        public float ProtectedObjectiveShield;
        public float ProtectedObjectiveMaxShield;

        public int PlayerKills;
        public int RequiredPlayerKills;

        public float ElapsedSeconds;
        public float HazardTimerSeconds;
        public bool IsHazardWarningActive;
        public bool IsHazardActive;
        public float HazardActiveRemainingSeconds;

        public PolarityShieldMode ActivePolarity = PolarityShieldMode.None;
        public int PolaritySwapCount;

        public int BossPhase = 1;
        public float BossHpRatio = 1f;
        public float BossRegenShieldRatio;

        public int OverloadsTriggered;
        public int GravityMinesTriggered;
        public int SwarmWavesRequested;
        public int StasisWavesCountered;

        public bool IsFocusFireCounterWindowOpen;
        public float FocusFireWindowRemainingSeconds;

        public bool IsVictoryConditionMet;
        public bool IsDefeatConditionMet;
    }

    /// <summary>
    /// Catálogo e máquina de estado determinística (zero UnityEngine) das mecânicas exclusivas dos 10 Atos Cósmicos.
    /// </summary>
    public static class CosmicActMechanicsRules
    {
        public const float Act2RelayDamageReduction = 0.75f;
        public const float Act7RiftVeilDamageReduction = 0.35f;
        public const float Act8PolaritySwapIntervalSeconds = 18f;
        public const float Act8ResonantDamageReduction = 0.60f;
        public const float Act10StasisShieldReduction = 0.45f;
        public const float BossRegenShieldMaxHpFraction = 0.25f;
        public const int Act9TotalFreighters = 3;
        public const int Act9TotalRefugees = 180;

        private static readonly List<CosmicActMechanicSpec> AllSpecs = BuildSpecs();
        private static readonly Dictionary<string, CosmicActMechanicSpec> ByActId = BuildIndex(AllSpecs);

        public static IReadOnlyList<CosmicActMechanicSpec> GetAllSpecs() => AllSpecs;

        public static bool TryGetSpec(string actId, out CosmicActMechanicSpec spec)
        {
            if (!string.IsNullOrWhiteSpace(actId) && ByActId.TryGetValue(actId.Trim(), out spec))
                return true;
            spec = null;
            return false;
        }

        public static CosmicActMechanicSpec GetSpec(string actId)
        {
            if (TryGetSpec(actId, out var spec))
                return spec;
            return AllSpecs[0];
        }

        private static string PickLang(GameLanguage lang, string br, string pt, string en, string fr, string al, string ch, string ar)
        {
            switch (lang)
            {
                case GameLanguage.PT: return pt;
                case GameLanguage.EN: return en;
                case GameLanguage.FR: return fr;
                case GameLanguage.AL: return al;
                case GameLanguage.CH: return ch;
                case GameLanguage.AR: return ar;
                default: return br;
            }
        }

        public static string GetBadgeLabel(string actId, bool pt = true)
        {
            return GetBadgeLabel(actId, pt ? GameLanguage.BR : GameLanguage.EN);
        }

        public static string GetBadgeLabel(string actId, GameLanguage lang)
        {
            var spec = GetSpec(actId);
            switch (spec.Kind)
            {
                case CosmicActMechanicKind.MothershipDefense:
                    return PickLang(lang, spec.BadgeLabelPt, "DEFESA DA NAVE-MÃE", spec.BadgeLabelEn, "DÉFENSE DU VAISSEAU-MÈRE", "MUTTERSCHIFF-ABWEHR", "母舰防御", "دفاع السفينة الأم");
                case CosmicActMechanicKind.ShieldRelayPylons:
                    return PickLang(lang, spec.BadgeLabelPt, "3 PILONES RELÉ", spec.BadgeLabelEn, "3 PYLÔNES RELAIS", "3 RELAISPYLONEN", "3座中继塔", "3 أبراج ترحيل");
                case CosmicActMechanicKind.OrbitalSiegeBatteries:
                    return PickLang(lang, spec.BadgeLabelPt, "3 BATERIAS DE CERCO", spec.BadgeLabelEn, "3 BATTERIES DE SIÈGE", "3 BELAGERUNGSBATTERIEN", "3座轨道炮台", "3 بطاريات حصار");
                case CosmicActMechanicKind.GravityWellsAndChronoPulses:
                    return PickLang(lang, spec.BadgeLabelPt, "POÇO GRAV. & PULSO CRONO", spec.BadgeLabelEn, "PUITS GRAV. & CHRONO", "GRAVITATIONSFELD & CHRONO", "引力井与时间脉冲", "بئر جاذبية ونبضة زمنية");
                case CosmicActMechanicKind.PlanetaryArkEscort:
                    return PickLang(lang, spec.BadgeLabelPt, "ESCOLTA DA ARCA", spec.BadgeLabelEn, "ESCORTE DE L'ARCHE", "ARCHE-ESKORTE", "方舟护航", "مرافقة الفلك");
                case CosmicActMechanicKind.WorldEaterThreePhases:
                    return PickLang(lang, spec.BadgeLabelPt, "CHEFE 3 FASES", spec.BadgeLabelEn, "BOSS 3 PHASES", "3-PHASEN-BOSS", "三阶段首领", "زعيم بثلاث مراحل");
                case CosmicActMechanicKind.RiftPortalsAndGravityMines:
                    return PickLang(lang, spec.BadgeLabelPt, "3 PORTAIS & MINAS", spec.BadgeLabelEn, "3 PORTAILS & MINES", "3 PORTALE & MINEN", "3座裂隙门与地雷", "3 بوابات وألغام");
                case CosmicActMechanicKind.DualPolarityWings:
                    return PickLang(lang, spec.BadgeLabelPt, "POLARIDADE SOLAR/SOMBRA", spec.BadgeLabelEn, "POLARITÉ SOLAIRE/OMBRE", "SOLAR/SCHATTEN-POLARITÄT", "日/暗双极性", "قطبية شمسية/ظلية");
                case CosmicActMechanicKind.CivilianFreightersAndEmpStorm:
                    return PickLang(lang, spec.BadgeLabelPt, "3 CARGUEIROS & EMP", spec.BadgeLabelEn, "3 CARGOS & IEM", "3 FRACHTER & EMP", "3艘货船与EMP", "3 سفن شحن وEMP");
                case CosmicActMechanicKind.TenHeroesCitadelStasis:
                    return PickLang(lang, spec.BadgeLabelPt, "10 HERÓIS & ESTASE", spec.BadgeLabelEn, "10 HÉROS & STASE", "10 HELDEN & STASE", "十英雄与停滞", "الأبطال العشرة والسكون");
                default:
                    return LocalizationCatalog.T(spec.BadgeLabelPt, spec.BadgeLabelEn, lang);
            }
        }

        public static string GetMechanicSummary(string actId, bool pt = true)
        {
            return GetMechanicSummary(actId, pt ? GameLanguage.BR : GameLanguage.EN);
        }

        public static string GetMechanicSummary(string actId, GameLanguage lang)
        {
            var spec = GetSpec(actId);
            switch (spec.Kind)
            {
                case CosmicActMechanicKind.MothershipDefense:
                    return PickLang(lang, spec.SummaryPt, spec.SummaryPt, spec.SummaryEn,
                        "Protégez les boucliers et la coque du Vaisseau-Mère planétaire et détruisez 10 vaisseaux hostiles.",
                        "Schütze die Schilde und Hülle des planetaren Mutterschiffs und zerstöre 10 feindliche Schiffe.",
                        "保护行星母舰的护盾与舰体，并摧毁10艘敌舰。",
                        "احم دروع وهيكل السفينة الأم الكوكبية ودمر 10 سفن معادية.");
                case CosmicActMechanicKind.ShieldRelayPylons:
                    return PickLang(lang, spec.SummaryPt, spec.SummaryPt, spec.SummaryEn,
                        "3 pylônes relais réduisent de 75% les dégâts subis par le Croiseur Cathédrale jusqu'à leur destruction.",
                        "3 Schildrelais-Pylonen senken den Schaden am Kathedralenkreuzer um 75%, bis sie zerstört sind.",
                        "3座护盾中继塔会让大教堂巡洋舰受到的伤害降低75%，直至被摧毁。",
                        "تقلل 3 أبراج ترحيل الضرر على طراد الكاتدرائية بنسبة 75% حتى تدميرها.");
                case CosmicActMechanicKind.OrbitalSiegeBatteries:
                    return PickLang(lang, spec.SummaryPt, spec.SummaryPt, spec.SummaryEn,
                        "3 batteries de siège orbitales à surcharge périodique escortent le vaisseau amiral d'artillerie.",
                        "3 orbitale Belagerungsbatterien mit Überladungstimer eskortieren das Artillerie-Flaggschiff.",
                        "3座带过载计时的轨道攻城炮台护卫着炮击旗舰。",
                        "ترافق 3 بطاريات حصار مدارية ذات مؤقت تحميل زائد سفينة القيادة المدفعية.");
                case CosmicActMechanicKind.GravityWellsAndChronoPulses:
                    return PickLang(lang, spec.SummaryPt, spec.SummaryPt, spec.SummaryEn,
                        "Des puits gravitationnels et impulsions chrono drainent l'énergie sans Turbo actif.",
                        "Gravitationsfelder und Chronopulse entziehen Energie, solange kein Turbo aktiv ist.",
                        "周期性引力井与时间脉冲会在未开启加速时吸取能量。",
                        "تستنزف آبار الجاذبية والنبضات الزمنية الطاقة ما لم يكن التيربو نشطا.");
                case CosmicActMechanicKind.PlanetaryArkEscort:
                    return PickLang(lang, spec.SummaryPt, spec.SummaryPt, spec.SummaryEn,
                        "Escortez l'Arche Planétaire alliée dotée de sa coque et ses boucliers contre 3 vagues Archontes.",
                        "Eskortiere die verbündete Planetenarche mit eigener Hülle und Schilden gegen 3 Archon-Wellen.",
                        "护送拥有独立舰体和护盾的友军行星方舟抵御3波执政官攻势。",
                        "رافق الفلك الكوكبي الحليف بدرعه وهيكله ضد 3 موجات من الأرخون.");
                case CosmicActMechanicKind.WorldEaterThreePhases:
                    return PickLang(lang, spec.SummaryPt, spec.SummaryPt, spec.SummaryEn,
                        "Dévoreur de Mondes en 3 phases (100% / 65% / 30% PV) avec bouclier régénératif et essaim.",
                        "Weltenverschlinger in 3 Phasen (100% / 65% / 30% TP) mit regenerativem Schild und Schwarm.",
                        "噬星者分为3个阶段（100% / 65% / 30% 生命），配有再生护盾与虫群增援。",
                        "آكل العوالم في 3 مراحل (100% / 65% / 30%) مع درع متجدد وسرب هجومي.");
                case CosmicActMechanicKind.RiftPortalsAndGravityMines:
                    return PickLang(lang, spec.SummaryPt, spec.SummaryPt, spec.SummaryEn,
                        "3 portails de faille dimensionnelle et des mines gravitationnelles gardent la ceinture de Kieran.",
                        "3 dimensionale Rissportale und Gravitationsminen sichern Kierans Trümmergürtel.",
                        "3座次元裂隙传送门和引力雷守卫着基兰的残骸带。",
                        "تحرس 3 بوابات صدع بعدية وألغام جاذبية حزام حطام كيران.");
                case CosmicActMechanicKind.DualPolarityWings:
                    return PickLang(lang, spec.SummaryPt, spec.SummaryPt, spec.SummaryEn,
                        "Les ailes Solaire et Ombre inversent leur bouclier résonnant toutes les 18 s.",
                        "Solar- und Schattenflügel wechseln ihre resonante Schildpolarität alle 18 s.",
                        "日翼与暗翼每隔18秒切换一次共振护盾极性。",
                        "يبدل الجناحان الشمسي والظلي قطبية الدرع الرنيني كل 18 ثانية.");
                case CosmicActMechanicKind.CivilianFreightersAndEmpStorm:
                    return PickLang(lang, spec.SummaryPt, spec.SummaryPt, spec.SummaryEn,
                        "Protégez 3 cargos civils (180 réfugiés) sous les rafales IEM et abattez 12 ennemis.",
                        "Schütze 3 zivile Frachter (180 Flüchtlinge) bei EMP-Stößen und zerstöre 12 Feinde.",
                        "在离子EMP风暴下保护3艘民用货船（180名难民）并击落12艘敌舰。",
                        "احم 3 سفن شحن مدنية (180 لاجئا) تحت عواصف EMP ودمر 12 عدوا.");
                case CosmicActMechanicKind.TenHeroesCitadelStasis:
                    return PickLang(lang, spec.SummaryPt, spec.SummaryPt, spec.SummaryEn,
                        "Flotte des 10 Héros (10 vaisseaux alliés) contre la Citadelle de Stase de Malakor (3 phases + contre [F1]).",
                        "Flotte der 10 Helden (10 verbündete Schiffe) gegen Malakors Stase-Zitadelle (3 Phasen + [F1]-Konter).",
                        "十英雄舰队（10艘友舰）迎战马拉科的停滞堡垒（3阶段 + [F1] 集火反制）。",
                        "أسطول الأبطال العشرة (10 سفن حليفة) ضد قلعة سكون مالاكور (3 مراحل + صد بـ [F1]).");
                default:
                    return LocalizationCatalog.T(spec.SummaryPt, spec.SummaryEn, lang);
            }
        }

        public static string GetSubObjectiveLabel(CosmicActMechanicSpec spec, GameLanguage lang)
        {
            if (spec == null) return "";
            switch (spec.Kind)
            {
                case CosmicActMechanicKind.MothershipDefense:
                    return PickLang(lang, spec.SubObjectiveLabelPt, spec.SubObjectiveLabelPt, spec.SubObjectiveLabelEn, "Coque du Vaisseau-Mère", "Mutterschiff-Hülle", "母舰舰体", "هيكل السفينة الأم");
                case CosmicActMechanicKind.ShieldRelayPylons:
                    return PickLang(lang, spec.SubObjectiveLabelPt, spec.SubObjectiveLabelPt, spec.SubObjectiveLabelEn, "Pylônes Relais", "Relaispylonen", "中继塔", "أبراج الترحيل");
                case CosmicActMechanicKind.OrbitalSiegeBatteries:
                    return PickLang(lang, spec.SubObjectiveLabelPt, spec.SubObjectiveLabelPt, spec.SubObjectiveLabelEn, "Batteries de Siège", "Belagerungsbatterien", "攻城炮台", "بطاريات الحصار");
                case CosmicActMechanicKind.GravityWellsAndChronoPulses:
                    return PickLang(lang, spec.SubObjectiveLabelPt, spec.SubObjectiveLabelPt, spec.SubObjectiveLabelEn, "Impulsions Chrono", "Chronopulse", "时间脉冲", "النبضات الزمنية");
                case CosmicActMechanicKind.PlanetaryArkEscort:
                    return PickLang(lang, spec.SubObjectiveLabelPt, spec.SubObjectiveLabelPt, spec.SubObjectiveLabelEn, "Coque de l'Arche", "Arche-Hülle", "方舟舰体", "هيكل الفلك");
                case CosmicActMechanicKind.WorldEaterThreePhases:
                    return PickLang(lang, spec.SubObjectiveLabelPt, spec.SubObjectiveLabelPt, spec.SubObjectiveLabelEn, "Dévoreur de Mondes", "Weltenverschlinger", "噬星者", "آكل العوالم");
                case CosmicActMechanicKind.RiftPortalsAndGravityMines:
                    return PickLang(lang, spec.SubObjectiveLabelPt, spec.SubObjectiveLabelPt, spec.SubObjectiveLabelEn, "Portails de Faille", "Rissportale", "裂隙传送门", "بوابات الصدع");
                case CosmicActMechanicKind.DualPolarityWings:
                    return PickLang(lang, spec.SubObjectiveLabelPt, spec.SubObjectiveLabelPt, spec.SubObjectiveLabelEn, "Polarité Active", "Aktive Polarität", "当前极性", "القطبية النشطة");
                case CosmicActMechanicKind.CivilianFreightersAndEmpStorm:
                    return PickLang(lang, spec.SubObjectiveLabelPt, spec.SubObjectiveLabelPt, spec.SubObjectiveLabelEn, "Cargos Civils", "Zivile Frachter", "民用货船", "سفن الشحن المدنية");
                case CosmicActMechanicKind.TenHeroesCitadelStasis:
                    return PickLang(lang, spec.SubObjectiveLabelPt, spec.SubObjectiveLabelPt, spec.SubObjectiveLabelEn, "Flotte des Héros", "Heldenflotte", "英雄舰队", "أسطول الأبطال");
                default:
                    return LocalizationCatalog.T(spec.SubObjectiveLabelPt, spec.SubObjectiveLabelEn, lang);
            }
        }

        public static string GetBossTitle(string actId, GameLanguage lang)
        {
            var spec = GetSpec(actId);
            if (string.IsNullOrEmpty(spec.BossTitlePt)) return "";
            return LocalizationCatalog.T(spec.BossTitlePt, spec.BossTitleEn, lang);
        }

        public static string GetHazardAlert(string actId, GameLanguage lang)
        {
            var spec = GetSpec(actId);
            return LocalizationCatalog.T(spec.HazardAlertPt, spec.HazardAlertEn, lang);
        }

        public static string GetCounterActionHint(string actId, GameLanguage lang)
        {
            var spec = GetSpec(actId);
            return LocalizationCatalog.T(spec.CounterActionHintPt, spec.CounterActionHintEn, lang);
        }

        public static string GetSubObjectiveProgressLabel(CosmicActMechanicRuntimeState state, bool pt = true)
        {
            return GetSubObjectiveProgressLabel(state, pt ? GameLanguage.BR : GameLanguage.EN);
        }

        public static string GetSubObjectiveProgressLabel(CosmicActMechanicRuntimeState state, GameLanguage lang)
        {
            if (state == null) return "";
            var spec = GetSpec(state.ActId);
            string label = GetSubObjectiveLabel(spec, lang);
            if (state.Kind == CosmicActMechanicKind.CivilianFreightersAndEmpStorm)
            {
                string refugeesLabel = PickLang(lang, "Refugiados", "Refugiados", "Refugees", "Réfugiés", "Flüchtlinge", "难民", "لاجئون");
                return $"{label}: {state.ProtectedFreightersAlive}/{state.ProtectedFreightersTotal} · {refugeesLabel}: {state.RefugeesSaved}/{state.RefugeesTotal}";
            }
            if (state.Kind == CosmicActMechanicKind.DualPolarityWings)
            {
                string pol = state.ActivePolarity == PolarityShieldMode.Shadow
                    ? PickLang(lang, "SOMBRA", "SOMBRA", "SHADOW", "OMBRE", "SCHATTEN", "暗", "ظل")
                    : PickLang(lang, "SOLAR", "SOLAR", "SOLAR", "SOLAIRE", "SOLAR", "日", "شمسي");
                float remaining = Math.Max(0f, spec.PeriodicHazardIntervalSeconds - state.HazardTimerSeconds);
                return $"{label}: {pol} ({remaining:0.0}s)";
            }
            if (state.Kind == CosmicActMechanicKind.MothershipDefense || state.Kind == CosmicActMechanicKind.PlanetaryArkEscort)
            {
                return $"{label}: {Math.Max(0f, state.ProtectedObjectiveHp):0}/{state.ProtectedObjectiveMaxHp:0} HP";
            }
            if (state.Kind == CosmicActMechanicKind.WorldEaterThreePhases)
            {
                string phaseWord = PickLang(lang, "Fase", "Fase", "Phase", "Phase", "Phase", "阶段", "المرحلة");
                return $"{label}: {phaseWord} {state.BossPhase}/3 ({state.BossHpRatio * 100f:0}%)";
            }
            if (state.Kind == CosmicActMechanicKind.TenHeroesCitadelStasis)
            {
                string shipsWord = PickLang(lang, "naves", "naves", "ships", "vaisseaux", "Schiffe", "艘战舰", "سفن");
                string phaseWord = PickLang(lang, "Fase", "Fase", "Phase", "Phase", "Phase", "阶段", "المرحلة");
                return $"{label}: {state.SubObjectivesTotal} {shipsWord} · {phaseWord} {state.BossPhase}/3";
            }
            if (state.SubObjectivesTotal > 0)
            {
                return $"{label}: {state.SubObjectivesDestroyed}/{state.SubObjectivesTotal}";
            }
            return label;
        }

        public static CosmicActMechanicRuntimeState CreateRuntimeState(string actId)
        {
            var spec = GetSpec(actId);
            var actDef = CosmicStoryCampaignCatalog.GetAct(spec.ActId);

            // Garante HP/Escudo > 0 para blindar contra derrota instantânea no frame 1.
            float maxHp = spec.ProtectedObjectiveMaxHp;
            float maxShield = spec.ProtectedObjectiveMaxShield;
            if (spec.ProtectObjective)
            {
                if (maxHp <= 0f) maxHp = actDef != null && actDef.MothershipMaxHp > 0f ? actDef.MothershipMaxHp : 5000f;
                if (maxShield <= 0f) maxShield = actDef != null && actDef.MothershipMaxShield > 0f ? actDef.MothershipMaxShield : 2000f;
            }

            int reqKills = spec.RequiredPlayerKills;
            if (reqKills <= 0 && actDef != null && actDef.RequiredPlayerKills > 0)
                reqKills = actDef.RequiredPlayerKills;

            var state = new CosmicActMechanicRuntimeState
            {
                ActId = spec.ActId,
                Kind = spec.Kind,
                SubObjectivesTotal = spec.SubObjectiveCount,
                SubObjectivesDestroyed = 0,
                ProtectedFreightersTotal = spec.Kind == CosmicActMechanicKind.CivilianFreightersAndEmpStorm ? Act9TotalFreighters : 0,
                ProtectedFreightersLost = 0,
                RefugeesTotal = spec.ProtectedRefugeesCount,
                RefugeesSaved = spec.ProtectedRefugeesCount,
                ProtectedObjectiveMaxHp = maxHp,
                ProtectedObjectiveHp = maxHp,
                ProtectedObjectiveMaxShield = maxShield,
                ProtectedObjectiveShield = maxShield,
                PlayerKills = 0,
                RequiredPlayerKills = reqKills,
                ActivePolarity = spec.Kind == CosmicActMechanicKind.DualPolarityWings ? PolarityShieldMode.Solar : PolarityShieldMode.None,
                BossPhase = 1,
                BossHpRatio = 1f,
                BossRegenShieldRatio = 0f,
                IsVictoryConditionMet = false,
                IsDefeatConditionMet = false
            };

            return state;
        }

        /// <summary>Verificação rápida anti-derrota frame-1 para atos de proteção (ex.: Ato I e Ato IX).</summary>
        public static bool CheckFrameOneSafe(string actId)
        {
            var spec = GetSpec(actId);
            var fresh = CreateRuntimeState(actId);
            if (spec.ProtectObjective)
            {
                if (fresh.ProtectedObjectiveMaxHp <= 0f || fresh.ProtectedObjectiveHp <= 0f) return false;
                if (fresh.ProtectedObjectiveMaxShield <= 0f || fresh.ProtectedObjectiveShield <= 0f) return false;
            }
            if (spec.Kind == CosmicActMechanicKind.CivilianFreightersAndEmpStorm)
            {
                if (fresh.ProtectedFreightersAlive != Act9TotalFreighters) return false;
                if (fresh.RefugeesSaved != Act9TotalRefugees) return false;
            }
            return !fresh.IsDefeatConditionMet;
        }

        /// <summary>
        /// Absorve dano bruto no escudo regenerativo do Devorador de Mundos (Ato VI) permitindo quebrá-lo até 0.
        /// Retorna o dano excedente que deve atravessar para o HP do chefe.
        /// </summary>
        public static float DamageBossRegenShield(CosmicActMechanicRuntimeState state, float rawDamage, float bossMaxHp)
        {
            if (rawDamage <= 0f || float.IsNaN(rawDamage) || float.IsInfinity(rawDamage))
                return 0f;
            if (state == null || bossMaxHp <= 0f || float.IsNaN(bossMaxHp) || float.IsInfinity(bossMaxHp))
                return rawDamage;
            if (state.BossRegenShieldRatio <= 0f)
                return rawDamage;

            float shieldMaxHp = bossMaxHp * BossRegenShieldMaxHpFraction;
            float clampedRatio = Math.Max(0f, Math.Min(1f, state.BossRegenShieldRatio));
            float currentShieldHp = clampedRatio * shieldMaxHp;
            float absorbed = Math.Min(currentShieldHp, rawDamage);
            float remainingShieldHp = Math.Max(0f, currentShieldHp - absorbed);
            state.BossRegenShieldRatio = remainingShieldHp / shieldMaxHp;
            if (state.BossRegenShieldRatio <= 0.0001f)
                state.BossRegenShieldRatio = 0f;
            return Math.Max(0f, rawDamage - absorbed);
        }

        public static CosmicActMechanicTickResult AdvanceTimers(
            CosmicActMechanicRuntimeState state,
            float dtSeconds,
            bool isPlayerBoosting = false,
            bool isFocusFireActive = false,
            bool pt = true)
        {
            return AdvanceTimers(state, dtSeconds, isPlayerBoosting, isFocusFireActive, pt ? GameLanguage.BR : GameLanguage.EN);
        }

        public static CosmicActMechanicTickResult AdvanceTimers(
            CosmicActMechanicRuntimeState state,
            float dtSeconds,
            bool isPlayerBoosting,
            bool isFocusFireActive,
            GameLanguage lang)
        {
            var result = new CosmicActMechanicTickResult();
            if (state == null || dtSeconds <= 0f || float.IsNaN(dtSeconds) || float.IsInfinity(dtSeconds))
                return result;
            if (state.IsVictoryConditionMet || state.IsDefeatConditionMet)
                return result;

            var spec = GetSpec(state.ActId);
            state.ElapsedSeconds += dtSeconds;

            if (state.IsFocusFireCounterWindowOpen)
            {
                state.FocusFireWindowRemainingSeconds = Math.Max(0f, state.FocusFireWindowRemainingSeconds - dtSeconds);
                if (isFocusFireActive)
                {
                    RegisterFocusFireCounter(state);
                    result.HudAlertMessage = PickLang(lang,
                        "Onda de Estase contra-atacada com [F1] Focus Fire!",
                        "Onda de Estase contra-atacada com [F1] Focus Fire!",
                        "Stasis Wave countered with [F1] Focus Fire!",
                        "Onde de Stase contrée avec [F1] Tir Concentré !",
                        "Stasewelle mit [F1] Fokusfeuer gekontert!",
                        "已用 [F1] 集火反制停滞波！",
                        "تم صد موجة السكون بـ [F1] التركيز الناري!");
                }
                else if (state.FocusFireWindowRemainingSeconds <= 0f)
                {
                    state.IsFocusFireCounterWindowOpen = false;
                }
            }

            if (spec.SupportsBossRegenShield && state.BossPhase >= 2 && state.BossHpRatio > 0f && state.BossRegenShieldRatio < 1f)
            {
                float regenRate = state.BossPhase >= 3 ? 0.045f : 0.025f;
                state.BossRegenShieldRatio = Math.Min(1f, state.BossRegenShieldRatio + regenRate * dtSeconds);
            }

            if (spec.PeriodicHazardIntervalSeconds <= 0f)
                return result;

            if (state.IsHazardActive)
            {
                state.HazardActiveRemainingSeconds -= dtSeconds;
                if (state.Kind == CosmicActMechanicKind.GravityWellsAndChronoPulses)
                {
                    if (!isPlayerBoosting && spec.HazardDrainPerSecond > 0f)
                        result.DrainToApplyThisTick = spec.HazardDrainPerSecond * dtSeconds;
                }
                else if (state.Kind == CosmicActMechanicKind.CivilianFreightersAndEmpStorm)
                {
                    if (spec.HazardDrainPerSecond > 0f)
                        result.DrainToApplyThisTick = spec.HazardDrainPerSecond * dtSeconds;
                }

                if (state.HazardActiveRemainingSeconds <= 0f)
                {
                    state.IsHazardActive = false;
                    state.HazardActiveRemainingSeconds = 0f;
                    state.HazardTimerSeconds = 0f;
                    result.HazardEnded = true;
                }
                return result;
            }

            state.HazardTimerSeconds += dtSeconds;

            float warningThreshold = Math.Max(0f, spec.PeriodicHazardIntervalSeconds - spec.PeriodicHazardWarningSeconds);
            if (!state.IsHazardWarningActive && spec.PeriodicHazardWarningSeconds > 0f && state.HazardTimerSeconds >= warningThreshold)
            {
                state.IsHazardWarningActive = true;
                result.HazardWarningStarted = true;
                result.HudAlertMessage = GetHazardAlert(state.ActId, lang);
            }

            if (state.HazardTimerSeconds >= spec.PeriodicHazardIntervalSeconds)
            {
                state.IsHazardWarningActive = false;
                result.HazardTriggered = true;

                if (state.Kind == CosmicActMechanicKind.DualPolarityWings)
                {
                    state.ActivePolarity = state.ActivePolarity == PolarityShieldMode.Solar
                        ? PolarityShieldMode.Shadow
                        : PolarityShieldMode.Solar;
                    state.PolaritySwapCount++;
                    state.HazardTimerSeconds = 0f;
                    result.PolaritySwapped = true;
                    result.HudAlertMessage = state.ActivePolarity == PolarityShieldMode.Solar
                        ? PickLang(lang,
                            "Ressonância alternada para ALA SOLAR!",
                            "Ressonância alternada para ALA SOLAR!",
                            "Resonance swapped to SOLAR WING!",
                            "Résonance basculée vers l'AILE SOLAIRE !",
                            "Resonanz auf SOLARFLÜGEL umgeschaltet!",
                            "共振已切换至日翼！",
                            "تم تحويل الرنين إلى الجناح الشمسي!")
                        : PickLang(lang,
                            "Ressonância alternada para ALA SOMBRA!",
                            "Ressonância alternada para ALA SOMBRA!",
                            "Resonance swapped to SHADOW WING!",
                            "Résonance basculée vers l'AILE OMBRE !",
                            "Resonanz auf SCHATTENFLÜGEL umgeschaltet!",
                            "共振已切换至暗翼！",
                            "تم تحويل الرنين إلى الجناح الظلي!");
                }
                else if (state.Kind == CosmicActMechanicKind.OrbitalSiegeBatteries)
                {
                    if (state.SubObjectivesAlive > 0)
                    {
                        state.OverloadsTriggered++;
                        result.OverloadTriggered = true;
                        state.IsHazardActive = true;
                        state.HazardActiveRemainingSeconds = Math.Max(0.5f, spec.PeriodicHazardDurationSeconds);
                        result.HudAlertMessage = GetHazardAlert(state.ActId, lang);
                    }
                    else
                    {
                        state.HazardTimerSeconds = 0f;
                    }
                }
                else if (state.Kind == CosmicActMechanicKind.TenHeroesCitadelStasis)
                {
                    state.IsHazardActive = true;
                    state.HazardActiveRemainingSeconds = Math.Max(1.0f, spec.PeriodicHazardDurationSeconds);
                    state.IsFocusFireCounterWindowOpen = true;
                    state.FocusFireWindowRemainingSeconds = state.HazardActiveRemainingSeconds;
                    result.FocusFireCounterWindowOpened = true;
                    result.HudAlertMessage = GetCounterActionHint(state.ActId, lang);
                }
                else
                {
                    state.IsHazardActive = true;
                    state.HazardActiveRemainingSeconds = Math.Max(0.5f, spec.PeriodicHazardDurationSeconds);
                    result.HudAlertMessage = GetHazardAlert(state.ActId, lang);
                }
            }

            return result;
        }

        public static bool RegisterSubObjectiveDestroyed(CosmicActMechanicRuntimeState state, int count = 1)
        {
            if (state == null || count <= 0) return false;
            int before = state.SubObjectivesDestroyed;
            state.SubObjectivesDestroyed = Math.Min(state.SubObjectivesTotal, state.SubObjectivesDestroyed + count);
            if (state.SubObjectivesDestroyed == before) return false;

            if (state.Kind == CosmicActMechanicKind.OrbitalSiegeBatteries && state.SubObjectivesAlive == 0)
            {
                state.IsHazardWarningActive = false;
                state.IsHazardActive = false;
                state.HazardActiveRemainingSeconds = 0f;
            }
            return true;
        }

        public static bool RegisterPlayerKill(CosmicActMechanicRuntimeState state, int count = 1)
        {
            if (state == null || count <= 0) return false;
            state.PlayerKills += count;
            EvaluateProtectVictory(state);
            return true;
        }

        public static bool ApplyProtectedObjectiveDamage(CosmicActMechanicRuntimeState state, float rawDamage)
        {
            if (state == null || rawDamage <= 0f || float.IsNaN(rawDamage) || float.IsInfinity(rawDamage))
                return false;
            if (state.IsVictoryConditionMet || state.IsDefeatConditionMet)
                return false;

            float remaining = rawDamage;
            if (state.ProtectedObjectiveShield > 0f)
            {
                float absorbed = Math.Min(state.ProtectedObjectiveShield, remaining);
                state.ProtectedObjectiveShield -= absorbed;
                remaining -= absorbed;
            }

            if (remaining > 0f)
            {
                state.ProtectedObjectiveHp = Math.Max(0f, state.ProtectedObjectiveHp - remaining);
            }

            if (state.ProtectedObjectiveMaxHp > 0f && state.ProtectedObjectiveHp <= 0f)
            {
                state.IsDefeatConditionMet = true;
            }
            return true;
        }

        /// <summary>
        /// Regenera o escudo do objetivo protegido diretamente em <see cref="CosmicActMechanicRuntimeState.ProtectedObjectiveShield"/>
        /// como fonte única da verdade (evita sobrescrita entre HUD/frame e regen).
        /// </summary>
        public static float RegenerateProtectedObjectiveShield(CosmicActMechanicRuntimeState state, float deltaShield)
        {
            if (state == null || deltaShield <= 0f || float.IsNaN(deltaShield) || float.IsInfinity(deltaShield))
                return 0f;
            if (state.IsVictoryConditionMet || state.IsDefeatConditionMet)
                return 0f;
            if (state.ProtectedObjectiveHp <= 0f || state.ProtectedObjectiveMaxShield <= 0f)
                return 0f;

            float before = state.ProtectedObjectiveShield;
            float next = Math.Min(state.ProtectedObjectiveMaxShield, before + deltaShield);
            state.ProtectedObjectiveShield = next;
            return Math.Max(0f, next - before);
        }

        public static bool RegisterFreighterLost(CosmicActMechanicRuntimeState state, int count = 1)
        {
            if (state == null || count <= 0 || state.Kind != CosmicActMechanicKind.CivilianFreightersAndEmpStorm)
                return false;

            int before = state.ProtectedFreightersLost;
            state.ProtectedFreightersLost = Math.Min(state.ProtectedFreightersTotal, state.ProtectedFreightersLost + count);
            if (state.ProtectedFreightersLost == before) return false;

            int perFreighter = state.ProtectedFreightersTotal > 0 ? state.RefugeesTotal / state.ProtectedFreightersTotal : 0;
            state.RefugeesSaved = Math.Max(0, state.ProtectedFreightersAlive * perFreighter);
            if (state.ProtectedFreightersAlive == 0)
            {
                state.ProtectedObjectiveHp = 0f;
                state.IsDefeatConditionMet = true;
            }
            return true;
        }

        public static int ApplyBossHpRatio(CosmicActMechanicRuntimeState state, float hpRatio01)
        {
            if (state == null) return 1;
            float clamped = Math.Max(0f, Math.Min(1f, float.IsNaN(hpRatio01) || float.IsInfinity(hpRatio01) ? 1f : hpRatio01));
            state.BossHpRatio = clamped;

            var spec = GetSpec(state.ActId);
            int targetPhase = 1;
            if (spec.BossPhaseThresholds != null && spec.BossPhaseThresholds.Length > 0)
            {
                for (int i = 0; i < spec.BossPhaseThresholds.Length; i++)
                {
                    if (clamped <= spec.BossPhaseThresholds[i])
                        targetPhase = i + 1;
                }
            }

            if (targetPhase > state.BossPhase)
            {
                state.BossPhase = targetPhase;
                if (spec.SupportsBossRegenShield)
                    state.BossRegenShieldRatio = 1f;
                if (spec.SupportsSwarmSummon)
                    state.SwarmWavesRequested++;
                if (spec.SupportsFocusFireCounter)
                {
                    state.IsHazardActive = true;
                    state.IsFocusFireCounterWindowOpen = true;
                    state.FocusFireWindowRemainingSeconds = Math.Max(3.0f, spec.PeriodicHazardDurationSeconds);
                }
            }

            if (clamped <= 0f && !state.IsDefeatConditionMet)
            {
                if (spec.Kind == CosmicActMechanicKind.WorldEaterThreePhases
                    || spec.Kind == CosmicActMechanicKind.TenHeroesCitadelStasis)
                {
                    state.IsVictoryConditionMet = true;
                }
            }

            return state.BossPhase;
        }

        public static bool RegisterFocusFireCounter(CosmicActMechanicRuntimeState state)
        {
            if (state == null || !state.IsFocusFireCounterWindowOpen) return false;
            state.StasisWavesCountered++;
            state.IsFocusFireCounterWindowOpen = false;
            state.FocusFireWindowRemainingSeconds = 0f;
            state.IsHazardActive = false;
            state.HazardActiveRemainingSeconds = 0f;
            state.HazardTimerSeconds = 0f;
            return true;
        }

        public static bool RegisterGravityMineTriggered(CosmicActMechanicRuntimeState state)
        {
            if (state == null || state.Kind != CosmicActMechanicKind.RiftPortalsAndGravityMines) return false;
            state.GravityMinesTriggered++;
            return true;
        }

        /// <summary>
        /// Fator de redução de dano (0..0.95) sobre o alvo principal/chefe do ato.
        /// No Ato II, retorna 0.75 (75%) enquanto restarem Pilones Relé de Escudo ativos.
        /// </summary>
        public static float GetDamageReductionFactor(
            CosmicActMechanicRuntimeState state,
            PolarityShieldMode incomingAttackPolarity = PolarityShieldMode.None)
        {
            if (state == null) return 0f;
            var spec = GetSpec(state.ActId);

            switch (state.Kind)
            {
                case CosmicActMechanicKind.ShieldRelayPylons:
                    return state.SubObjectivesAlive > 0 ? spec.DamageReductionWhileSubObjectivesAlive : 0f;

                case CosmicActMechanicKind.RiftPortalsAndGravityMines:
                    return state.SubObjectivesAlive > 0 ? spec.DamageReductionWhileSubObjectivesAlive : 0f;

                case CosmicActMechanicKind.DualPolarityWings:
                    if (incomingAttackPolarity != PolarityShieldMode.None && incomingAttackPolarity == state.ActivePolarity)
                        return spec.PolarityResonantDamageReduction;
                    return 0f;

                case CosmicActMechanicKind.WorldEaterThreePhases:
                    return state.BossRegenShieldRatio > 0.05f ? 0.40f : 0f;

                case CosmicActMechanicKind.TenHeroesCitadelStasis:
                    return state.IsHazardActive ? spec.DamageReductionWhileSubObjectivesAlive : 0f;

                default:
                    return 0f;
            }
        }

        public static float GetIncomingDamageMultiplier(
            CosmicActMechanicRuntimeState state,
            PolarityShieldMode incomingAttackPolarity = PolarityShieldMode.None)
        {
            float red = GetDamageReductionFactor(state, incomingAttackPolarity);
            if (red < 0f) red = 0f;
            if (red > 0.95f) red = 0.95f;
            return 1f - red;
        }

        public static float GetProtectedObjectiveIntegrity01(CosmicActMechanicRuntimeState state)
        {
            if (state == null || state.ProtectedObjectiveMaxHp <= 0f) return 1f;
            float hpPart = Math.Max(0f, Math.Min(1f, state.ProtectedObjectiveHp / state.ProtectedObjectiveMaxHp));
            if (state.ProtectedObjectiveMaxShield <= 0f) return hpPart;
            float shPart = Math.Max(0f, Math.Min(1f, state.ProtectedObjectiveShield / state.ProtectedObjectiveMaxShield));
            return Math.Max(0f, Math.Min(1f, hpPart * 0.72f + shPart * 0.28f));
        }

        private static void EvaluateProtectVictory(CosmicActMechanicRuntimeState state)
        {
            if (state == null || state.IsDefeatConditionMet) return;
            if ((state.Kind == CosmicActMechanicKind.MothershipDefense
                 || state.Kind == CosmicActMechanicKind.CivilianFreightersAndEmpStorm)
                && state.RequiredPlayerKills > 0
                && state.PlayerKills >= state.RequiredPlayerKills)
            {
                state.IsVictoryConditionMet = true;
            }
        }

        private static List<CosmicActMechanicSpec> BuildSpecs()
        {
            return new List<CosmicActMechanicSpec>
            {
                // ==================== ATO I ====================
                new CosmicActMechanicSpec
                {
                    ActId = CosmicStoryCampaignCatalog.Act1Id,
                    ActNumber = 1,
                    Kind = CosmicActMechanicKind.MothershipDefense,
                    BadgeLabelPt = "DEFESA DA NAVE-MÃE",
                    BadgeLabelEn = "MOTHERSHIP DEFENSE",
                    SummaryPt = "Proteja os escudos e o casco da Nave-Mãe Planetária e abata 10 naves hostis.",
                    SummaryEn = "Protect the Planetary MotherShip shields and hull and destroy 10 hostile ships.",
                    SubObjectiveLabelPt = "Casco da Nave-Mãe",
                    SubObjectiveLabelEn = "MotherShip Hull",
                    SubObjectiveCount = 0,
                    ProtectObjective = true,
                    RequiredPlayerKills = 10,
                    ProtectedObjectiveMaxHp = 5000f,
                    ProtectedObjectiveMaxShield = 2000f,
                    HazardAlertPt = "Nave-Mãe sob ataque direto!",
                    HazardAlertEn = "MotherShip under direct fire!",
                    CounterActionHintPt = "Abata 10 naves inimigas para vencer e atracar.",
                    CounterActionHintEn = "Destroy 10 hostile ships to win and dock."
                },

                // ==================== ATO II ====================
                new CosmicActMechanicSpec
                {
                    ActId = CosmicStoryCampaignCatalog.Act2Id,
                    ActNumber = 2,
                    Kind = CosmicActMechanicKind.ShieldRelayPylons,
                    BadgeLabelPt = "3 PILONES RELÉ",
                    BadgeLabelEn = "3 RELAY PYLONS",
                    SummaryPt = "3 Pilones Relé de Escudo reduzem o dano no Cruzador Catedral em 75% até serem destruídos.",
                    SummaryEn = "3 Shield Relay Pylons cut damage to the Cathedral Cruiser by 75% until destroyed.",
                    SubObjectiveLabelPt = "Pilones Relé",
                    SubObjectiveLabelEn = "Relay Pylons",
                    SubObjectiveCount = 3,
                    DamageReductionWhileSubObjectivesAlive = Act2RelayDamageReduction,
                    BossTitlePt = "DREADNOUGHT INQUISIDOR · MALAKOR",
                    BossTitleEn = "INQUISITOR DREADNOUGHT · MALAKOR",
                    HazardAlertPt = "Escudo Relé ativo (-75% dano no Cruzador Catedral).",
                    HazardAlertEn = "Relay Shield active (-75% damage to Cathedral Cruiser).",
                    CounterActionHintPt = "Destrua os 3 Pilones Relé antes de focar [F1] na Capitânia.",
                    CounterActionHintEn = "Destroy all 3 Relay Pylons before focusing [F1] on the Flagship."
                },

                // ==================== ATO III ====================
                new CosmicActMechanicSpec
                {
                    ActId = CosmicStoryCampaignCatalog.Act3Id,
                    ActNumber = 3,
                    Kind = CosmicActMechanicKind.OrbitalSiegeBatteries,
                    BadgeLabelPt = "3 BATERIAS DE CERCO",
                    BadgeLabelEn = "3 SIEGE BATTERIES",
                    SummaryPt = "3 Baterias de Cerco Orbitais com temporizador de sobrecarga escoltam a Nave-Chefe de Artilharia.",
                    SummaryEn = "3 Orbital Siege Batteries with an overload timer escort the Artillery Flagship.",
                    SubObjectiveLabelPt = "Baterias de Cerco",
                    SubObjectiveLabelEn = "Siege Batteries",
                    SubObjectiveCount = 3,
                    PeriodicHazardIntervalSeconds = 24f,
                    PeriodicHazardWarningSeconds = 4.5f,
                    PeriodicHazardDurationSeconds = 4.0f,
                    BossTitlePt = "GÊMEOS DE CERCO · VEX & KHORN",
                    BossTitleEn = "SIEGE TWINS · VEX & KHORN",
                    HazardAlertPt = "Sobrecarga iminente nas Baterias de Cerco Orbitais!",
                    HazardAlertEn = "Overload imminent on the Orbital Siege Batteries!",
                    CounterActionHintPt = "Derrube as 3 baterias antes da sobrecarga para silenciar o bombardeio.",
                    CounterActionHintEn = "Destroy all 3 batteries before overload to silence the barrage."
                },

                // ==================== ATO IV ====================
                new CosmicActMechanicSpec
                {
                    ActId = CosmicStoryCampaignCatalog.Act4Id,
                    ActNumber = 4,
                    Kind = CosmicActMechanicKind.GravityWellsAndChronoPulses,
                    BadgeLabelPt = "POÇO GRAV. & PULSO CRONO",
                    BadgeLabelEn = "GRAVITY WELL & CHRONO",
                    SummaryPt = "Poços Gravitacionais e Pulsos Crono periódicos drenam energia se não usar Turbo durante o pulso.",
                    SummaryEn = "Periodic Gravity Wells and Chrono Pulses drain energy unless Turbo is active.",
                    SubObjectiveLabelPt = "Pulsos Crono",
                    SubObjectiveLabelEn = "Chrono Pulses",
                    SubObjectiveCount = 0,
                    PeriodicHazardIntervalSeconds = 16f,
                    PeriodicHazardWarningSeconds = 3.5f,
                    PeriodicHazardDurationSeconds = 4.0f,
                    HazardDrainPerSecond = 22f,
                    BossTitlePt = "LEVIATÃ DA SINGULARIDADE · VORAX",
                    BossTitleEn = "SINGULARITY LEVIATHAN · VORAX",
                    HazardAlertPt = "ALERTA CRONO: Acione o Turbo para escapar da drenagem gravitacional!",
                    HazardAlertEn = "CHRONO ALERT: Engage Turbo to escape gravitational drain!",
                    CounterActionHintPt = "Mantenha Turbo ativo durante o Pulso Crono e [F2] na Cúpula.",
                    CounterActionHintEn = "Hold Turbo during the Chrono Pulse and [F2] for Escort Dome."
                },

                // ==================== ATO V ====================
                new CosmicActMechanicSpec
                {
                    ActId = CosmicStoryCampaignCatalog.Act5Id,
                    ActNumber = 5,
                    Kind = CosmicActMechanicKind.PlanetaryArkEscort,
                    BadgeLabelPt = "ESCOLTA DA ARCA",
                    BadgeLabelEn = "ARK ESCORT",
                    SummaryPt = "Escolta da Arca Planetária Aliada com casco e escudo próprios contra 3 ondas Arconte.",
                    SummaryEn = "Escort the allied Planetary Ark with its own hull and shield against 3 Archon waves.",
                    SubObjectiveLabelPt = "Casco da Arca",
                    SubObjectiveLabelEn = "Ark Hull",
                    SubObjectiveCount = 0,
                    ProtectObjective = true,
                    ProtectedObjectiveMaxHp = 9000f,
                    ProtectedObjectiveMaxShield = 3500f,
                    HazardAlertPt = "Arca Planetária sob cerco concentrado!",
                    HazardAlertEn = "Planetary Ark under concentrated siege!",
                    CounterActionHintPt = "Intercepte Dreadnoughts e Leviatãs antes que alcancem a Arca.",
                    CounterActionHintEn = "Intercept Dreadnoughts and Leviathans before they reach the Ark."
                },

                // ==================== ATO VI ====================
                new CosmicActMechanicSpec
                {
                    ActId = CosmicStoryCampaignCatalog.Act6Id,
                    ActNumber = 6,
                    Kind = CosmicActMechanicKind.WorldEaterThreePhases,
                    BadgeLabelPt = "CHEFE 3 FASES",
                    BadgeLabelEn = "3-PHASE BOSS",
                    SummaryPt = "Devorador de Mundos em 3 fases (100% / 65% / 30% HP) com escudo regenerativo e enxame.",
                    SummaryEn = "World-Eater in 3 phases (100% / 65% / 30% HP) with regenerating shield and swarm.",
                    SubObjectiveLabelPt = "Devorador de Mundos",
                    SubObjectiveLabelEn = "World-Eater",
                    SubObjectiveCount = 0,
                    BossPhaseThresholds = new[] { 1.0f, 0.65f, 0.30f },
                    SupportsBossRegenShield = true,
                    SupportsSwarmSummon = true,
                    BossTitlePt = "FORTALEZA PLANETÁRIA · DEVORADOR DE MUNDOS",
                    BossTitleEn = "PLANETARY FORTRESS · WORLD-EATER",
                    HazardAlertPt = "Escudo regenerativo e enxame Arconte mobilizados!",
                    HazardAlertEn = "Regenerating shield and Archon swarm deployed!",
                    CounterActionHintPt = "Quebre o escudo regenerativo rápido antes que a fase se recupere.",
                    CounterActionHintEn = "Break the regenerating shield quickly before the phase recovers."
                },

                // ==================== ATO VII ====================
                new CosmicActMechanicSpec
                {
                    ActId = CosmicStoryCampaignCatalog.Act7Id,
                    ActNumber = 7,
                    Kind = CosmicActMechanicKind.RiftPortalsAndGravityMines,
                    BadgeLabelPt = "3 PORTAIS & MINAS",
                    BadgeLabelEn = "3 PORTALS & MINES",
                    SummaryPt = "3 Portais de Fenda Dimensional e Minas Gravitacionais protegem o cinturão de Kieran.",
                    SummaryEn = "3 Dimensional Rift Portals and Gravity Mines guard Kieran's debris belt.",
                    SubObjectiveLabelPt = "Portais de Fenda",
                    SubObjectiveLabelEn = "Rift Portals",
                    SubObjectiveCount = 3,
                    DamageReductionWhileSubObjectivesAlive = Act7RiftVeilDamageReduction,
                    HasGravityMines = true,
                    BossTitlePt = "CRUZADOR SOMBRIO · FENDA",
                    BossTitleEn = "DARK CRUISER · RIFT",
                    HazardAlertPt = "Minas Gravitacionais armadas no cinturão de destroços!",
                    HazardAlertEn = "Gravity Mines armed inside the debris belt!",
                    CounterActionHintPt = "Feche os 3 Portais de Fenda para expor o Cruzador Sombrio.",
                    CounterActionHintEn = "Close all 3 Rift Portals to expose the Dark Cruiser."
                },

                // ==================== ATO VIII ====================
                new CosmicActMechanicSpec
                {
                    ActId = CosmicStoryCampaignCatalog.Act8Id,
                    ActNumber = 8,
                    Kind = CosmicActMechanicKind.DualPolarityWings,
                    BadgeLabelPt = "POLARIDADE SOLAR/SOMBRA",
                    BadgeLabelEn = "SOLAR/SHADOW POLARITY",
                    SummaryPt = "Alas Solar e Sombra alternam escudo ressonante a cada 18s.",
                    SummaryEn = "Solar and Shadow wings swap resonant shield polarity every 18s.",
                    SubObjectiveLabelPt = "Polaridade Ativa",
                    SubObjectiveLabelEn = "Active Polarity",
                    SubObjectiveCount = 2,
                    PolarityResonantDamageReduction = Act8ResonantDamageReduction,
                    PeriodicHazardIntervalSeconds = Act8PolaritySwapIntervalSeconds,
                    PeriodicHazardWarningSeconds = 3.0f,
                    PeriodicHazardDurationSeconds = 0.5f,
                    BossTitlePt = "LEVIATÃ DO ECLIPSE",
                    BossTitleEn = "ECLIPSE LEVIATHAN",
                    HazardAlertPt = "Inversão de polaridade ressonante iminente!",
                    HazardAlertEn = "Resonant polarity inversion imminent!",
                    CounterActionHintPt = "Ataque com a polaridade oposta para ignorar o escudo ressonante.",
                    CounterActionHintEn = "Strike with the opposite polarity to bypass the resonant shield."
                },

                // ==================== ATO IX ====================
                new CosmicActMechanicSpec
                {
                    ActId = CosmicStoryCampaignCatalog.Act9Id,
                    ActNumber = 9,
                    Kind = CosmicActMechanicKind.CivilianFreightersAndEmpStorm,
                    BadgeLabelPt = "3 CARGUEIROS & EMP",
                    BadgeLabelEn = "3 FREIGHTERS & EMP",
                    SummaryPt = "Proteja 3 Cargueiros Civis (180 Refugiados) sob Rajadas EMP Iônicas e abata 12 naves hostis.",
                    SummaryEn = "Protect 3 Civilian Freighters (180 Refugees) under Ionic EMP bursts and destroy 12 hostiles.",
                    SubObjectiveLabelPt = "Cargueiros Civis",
                    SubObjectiveLabelEn = "Civilian Freighters",
                    SubObjectiveCount = Act9TotalFreighters,
                    ProtectObjective = true,
                    RequiredPlayerKills = 12,
                    ProtectedObjectiveMaxHp = 7500f,
                    ProtectedObjectiveMaxShield = 3000f,
                    ProtectedRefugeesCount = Act9TotalRefugees,
                    PeriodicHazardIntervalSeconds = 15f,
                    PeriodicHazardWarningSeconds = 3.0f,
                    PeriodicHazardDurationSeconds = 3.5f,
                    HazardDrainPerSecond = 18f,
                    BossTitlePt = "ENCOURAÇADO IMPERIAL",
                    BossTitleEn = "IMPERIAL DREADNOUGHT",
                    HazardAlertPt = "Rajada EMP Iônica chegando na rota dos 3 cargueiros!",
                    HazardAlertEn = "Ionic EMP burst incoming across the 3-freighter lane!",
                    CounterActionHintPt = "Abata 12 naves inimigas mantendo ao menos 1 cargueiro intacto.",
                    CounterActionHintEn = "Destroy 12 hostile ships while keeping at least 1 freighter alive."
                },

                // ==================== ATO X ====================
                new CosmicActMechanicSpec
                {
                    ActId = CosmicStoryCampaignCatalog.Act10Id,
                    ActNumber = 10,
                    Kind = CosmicActMechanicKind.TenHeroesCitadelStasis,
                    BadgeLabelPt = "10 HERÓIS & ESTASE",
                    BadgeLabelEn = "10 HEROES & STASIS",
                    SummaryPt = "Frota dos 10 Heróis (10 naves aliadas) contra a Cidadela de Estase de Malakor (3 fases + Ondas de Estase contra-atacadas com [F1]).",
                    SummaryEn = "10 Heroes' fleet (10 allied ships) vs Malakor's Stasis Citadel (3 phases + Stasis Waves countered with [F1] Focus Fire).",
                    SubObjectiveLabelPt = "Frota dos Heróis",
                    SubObjectiveLabelEn = "Hero Fleet",
                    SubObjectiveCount = 10,
                    AlliedHeroSquadronCount = 10,
                    DamageReductionWhileSubObjectivesAlive = Act10StasisShieldReduction,
                    BossPhaseThresholds = new[] { 1.0f, 0.65f, 0.30f },
                    SupportsFocusFireCounter = true,
                    PeriodicHazardIntervalSeconds = 20f,
                    PeriodicHazardWarningSeconds = 3.5f,
                    PeriodicHazardDurationSeconds = 5.0f,
                    BossTitlePt = "CIDADELA DE ESTASE · MALAKOR",
                    BossTitleEn = "STASIS CITADEL · MALAKOR",
                    HazardAlertPt = "Onda de Estase detectada na Cidadela de Malakor!",
                    HazardAlertEn = "Stasis Wave detected at Malakor's Citadel!",
                    CounterActionHintPt = "Use [F1] Focus Fire agora para romper a Onda de Estase!",
                    CounterActionHintEn = "Trigger [F1] Focus Fire now to shatter the Stasis Wave!"
                }
            };
        }

        private static Dictionary<string, CosmicActMechanicSpec> BuildIndex(List<CosmicActMechanicSpec> specs)
        {
            var dict = new Dictionary<string, CosmicActMechanicSpec>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < specs.Count; i++)
                dict[specs[i].ActId] = specs[i];
            return dict;
        }
    }
}
