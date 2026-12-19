using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Quests;

namespace PlanetDiscover.Core.Combat
{
    public enum ArcanaProfessionGroup
    {
        Ordem = 0,
        Equilibrio = 1,
        Caos = 2
    }

    public sealed class ArcanaProfessionProfile
    {
        public string ClassId;
        public ArcanaProfessionGroup Group;
        public int UnlockTier; // 1 (Inicial) .. 5 (Suprema)
        public string RoleTitlePt;
        public string PillarSubtitlePt;

        // Status Default reais aplicados ao ativar a profissão (escalam diretamente com UnlockTier!)
        public int DefaultMaxHp;
        public int DefaultMaxMp;
        public int DefaultAtk;
        public int DefaultMag;
        public int DefaultDef;
        public int DefaultSpeed;

        // 6 eixos do gráfico radar hexagonal (0..100, escalando com UnlockTier)
        public float RadarAttack;
        public float RadarDefense;
        public float RadarMobility;
        public float RadarControl;
        public float RadarEnergy;
        public float RadarDifficulty;
    }

    public enum ArcanaUnlockReadiness
    {
        Locked = 0,
        TrialAvailable = 1,
        TrialInProgress = 2,
        ReadyToClaim = 3,
        Unlocked = 4
    }

    public sealed class ArcanaUnlockCheckItem
    {
        public string LabelPt;
        public bool Satisfied;
    }

    public sealed class ArcanaUnlockEvaluation
    {
        public bool IsUnlocked;
        public bool IsStarterClass;
        public ArcanaUnlockReadiness Readiness;
        public bool ChapterRequirementMet = true;
        public bool AllLineagePrereqsMet = true;
        public bool CrystallizedKillsMet = true;
        public string BlockingReasonPt = "";
        public SideQuestDefinition TrialQuest;
        public SideQuestStatus TrialStatus;
        public int TrialProgress;
        public int TrialRequired;
        public List<ArcanaUnlockCheckItem> Requirements = new List<ArcanaUnlockCheckItem>();

        public bool CanAcceptTrial => Readiness == ArcanaUnlockReadiness.TrialAvailable;
        public bool CanClaimUnlock => Readiness == ArcanaUnlockReadiness.ReadyToClaim;
    }

    /// <summary>
    /// Catálogo oficial da aba "PROFISSÕES" (22 Arcanos agrupados em ORDEM / EQUILÍBRIO / CAOS):
    /// - Define os Status Default de cada profissão escalando de forma estrita conforme o avanço e a
    ///   dificuldade de desbloqueio (Tier 1 Inicial -> Tier 5 Suprema).
    /// - Fornece os 6 eixos da roda radar hexagonal e avalia os requisitos de desbloqueio em tempo real.
    /// </summary>
    public static class ArcanaProfessionCatalog
    {
        private static readonly List<ArcanaProfessionProfile> _profiles = new List<ArcanaProfessionProfile>();
        private static readonly List<ArcanaProfessionProfile> _specialProfiles = new List<ArcanaProfessionProfile>();
        private static readonly Dictionary<string, ArcanaProfessionProfile> _byId =
            new Dictionary<string, ArcanaProfessionProfile>(StringComparer.OrdinalIgnoreCase);
        private static bool _initialized;

        public static IReadOnlyList<ArcanaProfessionProfile> AllProfiles
        {
            get { EnsureInitialized(); return _profiles; }
        }

        public static IReadOnlyList<ArcanaProfessionProfile> SpecialProfiles
        {
            get { EnsureInitialized(); return _specialProfiles; }
        }

        public static ArcanaProfessionProfile GetProfile(string classId)
        {
            EnsureInitialized();
            if (string.IsNullOrEmpty(classId)) return null;
            return _byId.TryGetValue(classId, out var p) ? p : null;
        }

        public static List<ArcanaProfessionProfile> GetByGroup(ArcanaProfessionGroup group)
        {
            EnsureInitialized();
            var list = new List<ArcanaProfessionProfile>();
            for (int i = 0; i < _profiles.Count; i++)
            {
                if (_profiles[i].Group == group)
                    list.Add(_profiles[i]);
            }
            return list;
        }

        public static string GroupTitlePt(ArcanaProfessionGroup group)
        {
            switch (group)
            {
                case ArcanaProfessionGroup.Ordem: return "ORDEM";
                case ArcanaProfessionGroup.Equilibrio: return "EQUILÍBRIO";
                case ArcanaProfessionGroup.Caos: return "CAOS";
                default: return "ORDEM";
            }
        }

        public static string TierLabelPt(int tier)
        {
            switch (tier)
            {
                case 1: return "INICIAL";
                case 2: return "INTERMEDIÁRIA";
                case 3: return "AVANÇADA";
                case 4: return "MESTRE";
                case 5: return "SUPREMA";
                default: return "INICIAL";
            }
        }

        public static string ToRomanArcana(int number)
        {
            switch (number)
            {
                case 0: return "0";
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
                case 11: return "XI";
                case 12: return "XII";
                case 13: return "XIII";
                case 14: return "XIV";
                case 15: return "XV";
                case 16: return "XVI";
                case 17: return "XVII";
                case 18: return "XVIII";
                case 19: return "XIX";
                case 20: return "XX";
                case 21: return "XXI";
                default: return number.ToString();
            }
        }

        /// <summary>Soma dos 6 atributos default (usada para comparação de poder por tier).</summary>
        public static int TotalDefaultPowerScore(ArcanaProfessionProfile p)
        {
            if (p == null) return 0;
            return p.DefaultMaxHp + p.DefaultMaxMp * 2 + p.DefaultAtk * 5 + p.DefaultMag * 5 + p.DefaultDef * 5 + p.DefaultSpeed * 6;
        }

        public static SideQuestDefinition FindUnlockTrialForClass(string classId)
        {
            if (string.IsNullOrEmpty(classId)) return null;
            var all = SideQuestCatalog.AllQuests;
            for (int i = 0; i < all.Count; i++)
            {
                var q = all[i];
                if (q.Category == SideQuestCategory.ClassUnlockTrial &&
                    string.Equals(q.UnlocksArcanaClassId, classId, StringComparison.OrdinalIgnoreCase))
                {
                    return q;
                }
            }
            return null;
        }

        public static bool IsStarterClassId(string classId)
        {
            return string.Equals(classId, "sucateiro", StringComparison.OrdinalIgnoreCase)
                || string.Equals(classId, "bio_alquimista", StringComparison.OrdinalIgnoreCase);
        }

        public static ArcanaUnlockEvaluation EvaluateUnlock(
            string classId,
            SideQuestProgressState sideQuests,
            CombatUnitState unit,
            int currentChapterIndex = 0,
            bool devOverride = false)
        {
            EnsureInitialized();
            var eval = new ArcanaUnlockEvaluation();
            var def = AetherChroniclesCatalog.GetClass(classId);
            if (def == null) return eval;

            bool isStarter = IsStarterClassId(classId);
            eval.IsStarterClass = isStarter;

            bool alreadyActive = unit != null && string.Equals(unit.ArcanaClassId, classId, StringComparison.OrdinalIgnoreCase);
            bool unlockedInState = isStarter || alreadyActive || (sideQuests != null && sideQuests.IsClassUnlocked(classId));
            string firstBlocker = "";

            var trial = FindUnlockTrialForClass(classId);
            eval.TrialQuest = trial;
            if (trial != null)
            {
                eval.TrialRequired = Math.Max(1, trial.RequiredCount);
                if (sideQuests != null)
                {
                    eval.TrialStatus = SideQuestCatalog.GetStatus(sideQuests, trial.QuestId, currentChapterIndex);
                    var entry = sideQuests.AcceptedQuests.Find(a => string.Equals(a.QuestId, trial.QuestId, StringComparison.OrdinalIgnoreCase));
                    eval.TrialProgress = eval.TrialStatus == SideQuestStatus.Completed
                        ? eval.TrialRequired
                        : (entry != null ? entry.Progress : 0);
                }
                else
                {
                    eval.TrialStatus = trial.RequiredStoryChapter <= currentChapterIndex
                        ? SideQuestStatus.Available
                        : SideQuestStatus.Locked;
                    eval.TrialProgress = 0;
                }

                bool chapterOk = unlockedInState || trial.RequiredStoryChapter <= 0 || currentChapterIndex >= trial.RequiredStoryChapter;
                eval.ChapterRequirementMet = chapterOk;
                if (trial.RequiredStoryChapter > 0)
                {
                    string chLabel = $"Alcançar o Capítulo {trial.RequiredStoryChapter} da História Principal";
                    eval.Requirements.Add(new ArcanaUnlockCheckItem
                    {
                        LabelPt = chLabel,
                        Satisfied = chapterOk
                    });
                    if (!chapterOk && string.IsNullOrEmpty(firstBlocker))
                        firstBlocker = $"Requer Capítulo {trial.RequiredStoryChapter} da História Principal";
                }

                bool trialDoneOrClaimable = unlockedInState
                    || eval.TrialStatus == SideQuestStatus.Completed
                    || eval.TrialStatus == SideQuestStatus.ReadyToClaim;
                string trialSuffix = eval.TrialStatus == SideQuestStatus.ReadyToClaim && !unlockedInState
                    ? $" ({eval.TrialProgress}/{eval.TrialRequired} — Pronta p/ Resgate!)"
                    : $" ({eval.TrialProgress}/{eval.TrialRequired})";
                eval.Requirements.Add(new ArcanaUnlockCheckItem
                {
                    LabelPt = $"Provação \"{trial.Title}\" ({trial.GiverName}): {trial.ObjectiveSummary}{trialSuffix}",
                    Satisfied = trialDoneOrClaimable
                });
            }

            // Pré-requisitos da linhagem arcana (ex.: Sucateiro Nv.2, Vanguarda Nv.4) — estritamente isolados por classe!
            bool allLineageOk = true;
            if (def.Prerequisites != null && def.Prerequisites.Count > 0)
            {
                for (int i = 0; i < def.Prerequisites.Count; i++)
                {
                    var req = def.Prerequisites[i];
                    var reqDef = AetherChroniclesCatalog.GetClass(req.ClassId);
                    string reqName = reqDef != null ? reqDef.Name : req.ClassId;
                    int curLv = GetUnitClassLevel(unit, req.ClassId, reqDef, sideQuests);
                    bool sat = unlockedInState || curLv >= req.RequiredLevel;
                    if (!sat)
                    {
                        allLineageOk = false;
                        if (string.IsNullOrEmpty(firstBlocker))
                            firstBlocker = $"Requer {reqName} Nv. {req.RequiredLevel} (atual: {curLv})";
                    }
                    eval.Requirements.Add(new ArcanaUnlockCheckItem
                    {
                        LabelPt = $"Dominar {reqName} até o Nível {req.RequiredLevel} (atual: {curLv})",
                        Satisfied = sat
                    });
                }
            }
            eval.AllLineagePrereqsMet = allLineageOk;

            if (def.RequiredCrystallizedKills > 0)
            {
                int curKills = unit != null ? Math.Max(0, unit.CrystallizedKills) : 0;
                bool killsOk = unlockedInState || curKills >= def.RequiredCrystallizedKills;
                eval.CrystallizedKillsMet = killsOk;
                eval.Requirements.Add(new ArcanaUnlockCheckItem
                {
                    LabelPt = $"Acumular {def.RequiredCrystallizedKills} abates cristalizados em combate (atual: {curKills}/{def.RequiredCrystallizedKills})",
                    Satisfied = killsOk
                });
                if (!killsOk && string.IsNullOrEmpty(firstBlocker))
                    firstBlocker = $"Requer {def.RequiredCrystallizedKills} abates cristalizados ({curKills}/{def.RequiredCrystallizedKills})";
            }

            eval.IsUnlocked = unlockedInState || devOverride;
            if (eval.IsUnlocked)
            {
                eval.Readiness = ArcanaUnlockReadiness.Unlocked;
                eval.BlockingReasonPt = "";
            }
            else if (trial != null)
            {
                bool nonTrialReqsMet = eval.ChapterRequirementMet && eval.AllLineagePrereqsMet && eval.CrystallizedKillsMet;
                if (eval.TrialStatus == SideQuestStatus.ReadyToClaim || eval.TrialStatus == SideQuestStatus.Completed)
                {
                    eval.Readiness = nonTrialReqsMet ? ArcanaUnlockReadiness.ReadyToClaim : ArcanaUnlockReadiness.Locked;
                    eval.BlockingReasonPt = nonTrialReqsMet ? "" : firstBlocker;
                }
                else if (eval.TrialStatus == SideQuestStatus.Active)
                {
                    eval.Readiness = ArcanaUnlockReadiness.TrialInProgress;
                    eval.BlockingReasonPt = !string.IsNullOrEmpty(firstBlocker)
                        ? firstBlocker
                        : $"Conclua a Provação: {trial.ObjectiveSummary} ({eval.TrialProgress}/{eval.TrialRequired})";
                }
                else if (eval.TrialStatus == SideQuestStatus.Available && nonTrialReqsMet)
                {
                    eval.Readiness = ArcanaUnlockReadiness.TrialAvailable;
                    eval.BlockingReasonPt = $"Aceite e conclua a Provação \"{trial.Title}\"";
                }
                else
                {
                    eval.Readiness = ArcanaUnlockReadiness.Locked;
                    eval.BlockingReasonPt = !string.IsNullOrEmpty(firstBlocker)
                        ? firstBlocker
                        : $"Conclua a Provação \"{trial.Title}\"";
                }
            }
            else
            {
                bool allOk = eval.ChapterRequirementMet && eval.AllLineagePrereqsMet && eval.CrystallizedKillsMet;
                eval.Readiness = allOk ? ArcanaUnlockReadiness.ReadyToClaim : ArcanaUnlockReadiness.Locked;
                eval.BlockingReasonPt = allOk ? "" : firstBlocker;
            }

            return eval;
        }

        public static int GetUnitClassLevel(CombatUnitState unit, string classId, ArcanaClassDefinition def)
        {
            return GetUnitClassLevel(unit, classId, def, sideQuests: null);
        }

        /// <summary>
        /// Retorna o nível real de domínio da classe Arcana sem vazar níveis entre classes distintas que
        /// compartilham o mesmo MappedCoreJob e sem jamais pontuar classes ainda bloqueadas.
        /// </summary>
        public static int GetUnitClassLevel(
            CombatUnitState unit,
            string classId,
            ArcanaClassDefinition def,
            SideQuestProgressState sideQuests)
        {
            if (unit == null || string.IsNullOrWhiteSpace(classId)) return 0;

            bool isStarter = IsStarterClassId(classId);
            bool isActive = string.Equals(unit.ArcanaClassId, classId, StringComparison.OrdinalIgnoreCase);
            bool isUnlocked = isStarter || isActive || (sideQuests != null && sideQuests.IsClassUnlocked(classId));

            // Classe bloqueada NUNCA satisfaz pré-requisitos nem empresta JobLevel de outra classe!
            if (sideQuests != null && !isUnlocked)
                return 0;

            // 1) Fonte autoritativa isolada por Classe Arcana (zero colisão entre classes do mesmo MappedCoreJob!)
            var arcProg = unit.FindArcanaClassProgress(classId);
            if (arcProg != null)
                return Math.Max(1, arcProg.MasteryLevel);

            // 2) Fallback seguro para classe ativa sem registro ainda em ArcanaClassProgress (saves legados / testes)
            if (isActive)
            {
                if (def != null && unit.JobProgress != null)
                {
                    var jp = unit.JobProgress.Find(j => j.Job == def.MappedCoreJob);
                    if (jp != null && jp.TotalJpEarned > 0)
                        return Math.Max(1, jp.JobLevel);
                }
                // Apenas classes iniciais sem tabela de JP (ex.: herói novo/testes unitários sem JobProgress)
                // usam unit.Level como fallback; classes avançadas recém-ativadas começam honestamente no Nv. 1!
                if (isStarter && (unit.JobProgress == null || unit.JobProgress.Count == 0))
                    return Math.Max(1, unit.Level);
                return 1;
            }

            // 3) Fallback legado para classes JÁ desbloqueadas em saves anteriores à tabela ArcanaClassProgress
            bool hasPerClassTracking = unit.ArcanaClassProgress != null && unit.ArcanaClassProgress.Count > 0;
            if (isUnlocked && !hasPerClassTracking && def != null && unit.JobProgress != null)
            {
                var jp = unit.JobProgress.Find(j => j.Job == def.MappedCoreJob);
                if (jp != null && jp.TotalJpEarned > 0)
                    return Math.Max(1, jp.JobLevel);
            }

            return 0;
        }

        /// <summary>
        /// Aplica a profissão escolhida ao herói, atualizando classe ativa, Job base e os Status Default
        /// escalados pela raridade/dificuldade da classe (preservando os pontos de atributo investidos pelo jogador).
        /// </summary>
        public static bool ApplyProfessionToUnit(CombatUnitState unit, string classId)
        {
            EnsureInitialized();
            if (unit == null || string.IsNullOrEmpty(classId)) return false;
            // Regra anti-exploit: não pode trocar de classe/profissão enquanto houver qualquer magia em recarga!
            if (!string.Equals(unit.ArcanaClassId, classId, StringComparison.OrdinalIgnoreCase) &&
                unit.HasAnySkillOnCooldown())
                return false;
            var def = AetherChroniclesCatalog.GetClass(classId);
            var prof = GetProfile(classId);
            if (def == null || prof == null) return false;

            float hpPct = unit.MaxHp > 0 ? Math.Max(0f, Math.Min(1f, (float)unit.CurrentHp / unit.MaxHp)) : 1f;
            float mpPct = unit.MaxMp > 0 ? Math.Max(0f, Math.Min(1f, (float)unit.CurrentMp / unit.MaxMp)) : 1f;

            // Preserva bônus de atributos (Vitalidade +8 HP/pt, Inteligência +4 MP/pt) já investidos pelo jogador
            int vitBonusHp = Math.Max(0, unit.Stamina - 10) * 8;
            int intBonusMp = Math.Max(0, unit.Intelligence - 10) * 4;

            // Trava permanentemente a Tier Base do personagem (Herdeiro / Único / Clone) ANTES de trocar a Classe Arcana
            SkillTreeSystem.EnsureBaseLineageLocked(unit);

            // Preserva o domínio real da classe anterior (migrando de JobProgress em saves legados) antes de trocar
            if (!string.IsNullOrWhiteSpace(unit.ArcanaClassId))
            {
                var prevArc = unit.FindArcanaClassProgress(unit.ArcanaClassId);
                if (prevArc == null)
                {
                    prevArc = unit.GetOrCreateArcanaClassProgress(unit.ArcanaClassId);
                    var prevDef = AetherChroniclesCatalog.GetClass(unit.ArcanaClassId);
                    if (prevArc != null && prevDef != null && unit.JobProgress != null)
                    {
                        var prevJp = unit.JobProgress.Find(j => j.Job == prevDef.MappedCoreJob);
                        if (prevJp != null && prevJp.TotalJpEarned > 0)
                        {
                            prevArc.TotalJpEarned = prevJp.TotalJpEarned;
                            prevArc.MasteryLevel = Math.Max(1, prevJp.JobLevel);
                        }
                    }
                }
            }

            unit.ArcanaClassId = def.Id;
            unit.ActiveJob = def.MappedCoreJob;
            unit.GetOrCreateJobProgress(def.MappedCoreJob);
            unit.GetOrCreateArcanaClassProgress(def.Id);

            unit.BaseMaxHp = prof.DefaultMaxHp + vitBonusHp;
            unit.BaseMaxMp = prof.DefaultMaxMp + intBonusMp;
            unit.BaseAtk = prof.DefaultAtk;
            unit.BaseMag = prof.DefaultMag;
            unit.BaseDef = prof.DefaultDef;
            unit.BaseSpeed = prof.DefaultSpeed;

            int newHp = (int)Math.Round(unit.MaxHp * hpPct);
            int newMp = (int)Math.Round(unit.MaxMp * mpPct);
            unit.CurrentHp = Math.Max(1, Math.Min(unit.MaxHp, newHp));
            unit.CurrentMp = Math.Max(0, Math.Min(unit.MaxMp, newMp));
            return true;
        }

        private static void EnsureInitialized()
        {
            if (_initialized) return;
            _initialized = true;
            AetherChroniclesCatalog.EnsureInitialized();

            // ==================== PILAR 1: ORDEM (8 classes) ====================
            Add("sucateiro", ArcanaProfessionGroup.Ordem, 1,
                "SOBREVIVENTE VERSÁTIL", "CENTELHA DO PONTO ZERO",
                hp: 118, mp: 36, atk: 20, mag: 15, def: 13, spd: 11,
                rAtk: 48, rDef: 48, rMob: 52, rCtrl: 40, rEne: 42, rDiff: 25);

            Add("vanguarda", ArcanaProfessionGroup.Ordem, 2,
                "TANQUE SOLAR", "MURALHA DA ORDEM",
                hp: 168, mp: 42, atk: 27, mag: 16, def: 23, spd: 11,
                rAtk: 64, rDef: 80, rMob: 42, rCtrl: 60, rEne: 48, rDiff: 46);

            Add("luminar", ArcanaProfessionGroup.Ordem, 2,
                "CURANDEIRO ESTELAR", "GUARDIÃO DA LUZ",
                hp: 136, mp: 74, atk: 16, mag: 29, def: 16, spd: 12,
                rAtk: 46, rDef: 58, rMob: 48, rCtrl: 62, rEne: 78, rDiff: 48);

            Add("emissario", ArcanaProfessionGroup.Ordem, 2,
                "ESTRATEGISTA VOCAL", "VOZ DAS ROTAS",
                hp: 140, mp: 62, atk: 22, mag: 25, def: 16, spd: 13,
                rAtk: 56, rDef: 54, rMob: 56, rCtrl: 74, rEne: 66, rDiff: 50);

            Add("cibermonge", ArcanaProfessionGroup.Ordem, 2,
                "LUTADOR CINÉTICO", "REATOR DE CHI",
                hp: 160, mp: 48, atk: 31, mag: 18, def: 18, spd: 14,
                rAtk: 76, rDef: 62, rMob: 68, rCtrl: 52, rEne: 56, rDiff: 54);

            Add("lancador_orbital", ArcanaProfessionGroup.Ordem, 3,
                "COMETA PERFURANTE", "LANÇA DOS CÉUS",
                hp: 196, mp: 58, atk: 37, mag: 22, def: 24, spd: 15,
                rAtk: 84, rDef: 72, rMob: 82, rCtrl: 58, rEne: 62, rDiff: 68);

            Add("ronin_cristal", ArcanaProfessionGroup.Ordem, 3,
                "ESPADACHIM CRISTALINO", "LÂMINA DA JUSTIÇA",
                hp: 192, mp: 68, atk: 39, mag: 28, def: 24, spd: 16,
                rAtk: 86, rDef: 74, rMob: 74, rCtrl: 66, rEne: 72, rDiff: 74);

            Add("nucleo_primordial", ArcanaProfessionGroup.Ordem, 5,
                "SOBERANO PRIMORDIAL", "PLENITUDE DE ANU",
                hp: 290, mp: 135, atk: 54, mag: 54, def: 34, spd: 20,
                rAtk: 96, rDef: 94, rMob: 90, rCtrl: 92, rEne: 98, rDiff: 98);

            // ==================== PILAR 2: EQUILÍBRIO (7 classes) ====================
            Add("bio_alquimista", ArcanaProfessionGroup.Equilibrio, 1,
                "SUPORTE QUÍMICO", "ALQUIMISTA DO ÉTER",
                hp: 112, mp: 48, atk: 16, mag: 21, def: 12, spd: 11,
                rAtk: 40, rDef: 44, rMob: 50, rCtrl: 52, rEne: 58, rDiff: 28);

            Add("terraformador", ArcanaProfessionGroup.Equilibrio, 2,
                "MESTRE DOS BIOMAS", "PULSO PLANETÁRIO",
                hp: 156, mp: 60, atk: 26, mag: 27, def: 20, spd: 13,
                rAtk: 66, rDef: 66, rMob: 62, rCtrl: 72, rEne: 64, rDiff: 52);

            Add("sintetizador", ArcanaProfessionGroup.Equilibrio, 2,
                "MAESTRO HARMÔNICO", "HARPA DAS ESFERAS",
                hp: 138, mp: 72, atk: 18, mag: 27, def: 16, spd: 14,
                rAtk: 48, rDef: 56, rMob: 72, rCtrl: 70, rEne: 78, rDiff: 54);

            Add("psionico", ArcanaProfessionGroup.Equilibrio, 2,
                "CONTROLADOR MENTAL", "ORÁCULO DA OBSIDIANA",
                hp: 134, mp: 76, atk: 17, mag: 30, def: 15, spd: 13,
                rAtk: 54, rDef: 50, rMob: 54, rCtrl: 84, rEne: 78, rDiff: 58);

            Add("cronomante_estelar", ArcanaProfessionGroup.Equilibrio, 3,
                "ARQUITETO DO TEMPO", "RODA DAS ÓRBITAS",
                hp: 164, mp: 96, atk: 22, mag: 38, def: 19, spd: 16,
                rAtk: 74, rDef: 60, rMob: 78, rCtrl: 88, rEne: 88, rDiff: 72);

            Add("oraculo_quantico", ArcanaProfessionGroup.Equilibrio, 4,
                "SENHOR DO ROLLBACK", "GUARDIÃO DO EQUILÍBRIO",
                hp: 206, mp: 116, atk: 28, mag: 45, def: 25, spd: 18,
                rAtk: 82, rDef: 76, rMob: 84, rCtrl: 96, rEne: 94, rDiff: 88);

            Add("holografico", ArcanaProfessionGroup.Equilibrio, 4,
                "ESPELHO QUÂNTICO", "CONSCIÊNCIA DE LUZ",
                hp: 214, mp: 110, atk: 42, mag: 42, def: 26, spd: 19,
                rAtk: 88, rDef: 78, rMob: 88, rCtrl: 86, rEne: 92, rDiff: 90);

            // ==================== PILAR 3: CAOS (7 classes) ====================
            Add("atirador_fotons", ArcanaProfessionGroup.Caos, 2,
                "ATIRADOR DE PRECISÃO", "SENTINELA FOTÔNICA",
                hp: 138, mp: 50, atk: 30, mag: 20, def: 15, spd: 15,
                rAtk: 76, rDef: 48, rMob: 70, rCtrl: 58, rEne: 56, rDiff: 48);

            Add("saqueador", ArcanaProfessionGroup.Caos, 2,
                "INFILTRADOR ÁGIL", "MÃOS DA NEBULOSA",
                hp: 142, mp: 48, atk: 29, mag: 19, def: 15, spd: 17,
                rAtk: 72, rDef: 48, rMob: 84, rCtrl: 64, rEne: 52, rDiff: 52);

            Add("arcanista_plasma", ArcanaProfessionGroup.Caos, 3,
                "DESTRUIDOR ELEMENTAL", "FISSÃO SUPERNOVA",
                hp: 160, mp: 102, atk: 20, mag: 42, def: 17, spd: 14,
                rAtk: 90, rDef: 52, rMob: 60, rCtrl: 76, rEne: 92, rDiff: 70);

            Add("tecela_neon", ArcanaProfessionGroup.Caos, 3,
                "DANÇARINA DA ENTROPIA", "VÉUS DE FIBRA ÓPTICA",
                hp: 168, mp: 84, atk: 32, mag: 34, def: 19, spd: 18,
                rAtk: 78, rDef: 58, rMob: 88, rCtrl: 84, rEne: 80, rDiff: 72);

            Add("espectro_fase", ArcanaProfessionGroup.Caos, 3,
                "ASSASSINO LUNAR", "LÂMINAS DE SOMBRA",
                hp: 174, mp: 66, atk: 41, mag: 24, def: 19, spd: 20,
                rAtk: 88, rDef: 58, rMob: 92, rCtrl: 68, rEne: 68, rDiff: 76);

            Add("invocador_cosmico", ArcanaProfessionGroup.Caos, 4,
                "ARAUTO DAS CONSTELAÇÕES", "PORTAL DOS TITÃS",
                hp: 198, mp: 128, atk: 26, mag: 49, def: 23, spd: 16,
                rAtk: 94, rDef: 68, rMob: 72, rCtrl: 86, rEne: 98, rDiff: 86);

            Add("cavaleiro_vazio", ArcanaProfessionGroup.Caos, 5,
                "CEIFADOR DO ABISMO", "DOMÍNIO DA MATÉRIA ESCURA",
                hp: 268, mp: 112, atk: 58, mag: 46, def: 31, spd: 19,
                rAtk: 100, rDef: 88, rMob: 86, rCtrl: 88, rEne: 92, rDiff: 96);

            // ==================== CLASSE ESPECIAL SECRETA (PLANETA DO MAPA CÓSMICO) ====================
            var specialProf = SpecialCosmicMageClassSystem.BuildProfessionProfile();
            _specialProfiles.Add(specialProf);
            _byId[specialProf.ClassId] = specialProf;
        }

        private static void Add(
            string classId,
            ArcanaProfessionGroup group,
            int unlockTier,
            string roleTitlePt,
            string pillarSubtitlePt,
            int hp, int mp, int atk, int mag, int def, int spd,
            float rAtk, float rDef, float rMob, float rCtrl, float rEne, float rDiff)
        {
            var entry = new ArcanaProfessionProfile
            {
                ClassId = classId,
                Group = group,
                UnlockTier = unlockTier,
                RoleTitlePt = roleTitlePt,
                PillarSubtitlePt = pillarSubtitlePt,
                DefaultMaxHp = hp,
                DefaultMaxMp = mp,
                DefaultAtk = atk,
                DefaultMag = mag,
                DefaultDef = def,
                DefaultSpeed = spd,
                RadarAttack = rAtk,
                RadarDefense = rDef,
                RadarMobility = rMob,
                RadarControl = rCtrl,
                RadarEnergy = rEne,
                RadarDifficulty = rDiff
            };
            _profiles.Add(entry);
            _byId[classId] = entry;
        }
    }
}
