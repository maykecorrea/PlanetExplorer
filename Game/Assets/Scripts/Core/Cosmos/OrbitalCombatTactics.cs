using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.Cosmos
{
    public enum OrbitalFleetFormation
    {
        Spearhead = 0, // Lança: +15% ATK
        Phalanx = 1,   // Muralha: +20% DEF e +20% Escudo
        Flank = 2      // Flanco: +12% Crit, +18% Vel. e QUEBRA cobertura da Vanguarda (atinge Artilharia direto!)
    }

    public enum OrbitalFleetPosture
    {
        Advance = 0,         // [Q] Avançar: +20% ATK; Nave-Mãe exposta a flanco de Bombardeiros (+30% dano sofrido)
        ProtectFlagship = 1, // [W] Proteger Nave-Mãe: Caças interceptam 35% mísseis + 25% Escudo local; Artilharia -28% alcance
        Intercept = 2        // [E] Interceptar: Prioriza counter do triângulo (+15% Crit); ignora Foco de Alvo manual
    }

    public enum OrbitalFlagshipSkillId
    {
        SolarCannonAnu = 1,    // [1] Canhão Solar de ANU (+35% vs PEM/escudo rompido; refletido 120% pelo Espelho de Fase!)
        QuantumShieldDome = 2, // [2] Domo de Escudo Quântico (protege Nave-Mãe + esquadras feridas e aguenta Erupção Solar)
        EmpGravityPulse = 3,   // [3] Pulso PEM (lentidão, quebra escudos, interrompe especial, destrói Espelho de Fase, +35% p/ [1])
        EngineOverdrive = 4    // [4] Sobrecarga dos Motores (+vel/+cadência e arranca Artilharia do Poço Gravitacional Errático!)
    }

    public enum OrbitalBossPartKind
    {
        Hull = 0,
        ShieldGenerator = 1, // Quebrar remove escudo e abre +35% vulnerabilidade no casco
        Turrets = 2,         // Quebrar reduz dano na sua Vanguarda em -40%
        Core = 3             // Exposto/focado acelera abate e dá bônus de Núcleos Quânticos
    }

    public enum OrbitalDynamicEventKind
    {
        None = 0,
        // 4 Eventos Universais Aleatórios (independentes do planeta!)
        QuantumSiphon = 1,          // Parasita Orbital: absorve 50% Energia Quântica ao usar skill [1..4] -> escudo inimigo
        PhaseMirrorCloud = 2,       // Nuvem de Espelho de Fase (5s): reflete 120% de dano pesado contra a Nave-Mãe (quebrável com [3] PEM!)
        ErraticGravityWell = 3,     // Poço Gravitacional Errático (8s): puxa Artilharia pra frente quebrando Vanguarda (counter: [4] Sobrecarga ou [E])
        IonicTelemetryBlackout = 4, // Apagão Iônico de Telemetria (7s): some HP/escudo/ícones inimigos — ler dano/carga pelo 3D!
        // Eventos Planetários Jogáveis
        PyrosSolarEruption = 5,     // Pyros IV (telegrafia 4s): drena escudos de ambos os lados (segurar [2] Domo e punir com [1]!)
        AetherionCrystalMist = 6    // Aetherion (8s): bolsas de névoa amplificam +35% dano de energia (Artilharia + Canhão de ANU)
    }

    public enum OrbitalEventStage
    {
        Idle = 0,
        Telegraphing = 1, // Telegrafia obrigatória de 3.5s (4.0s em Pyros Solar Eruption)
        Active = 2
    }

    [Serializable]
    public sealed class ValeriusMarshalPassive
    {
        public int CommanderRank = 1; // Escala com o nível do Herói / Valerius Korr (1..5)
        public float StartingQuantumEnergyBonus => 15f + (CommanderRank - 1) * 4f; // +15% a +31% Energia Quântica inicial
        public float PostureSwitchCooldownSeconds => Math.Max(1.4f, 3.4f - (CommanderRank - 1) * 0.45f);
        public string SummaryText =>
            $"Passiva de Valerius Korr (Nv.{CommanderRank}): +{StartingQuantumEnergyBonus:0} Energia Quântica inicial · Troca de Postura em {PostureSwitchCooldownSeconds:0.0}s";
    }

    [Serializable]
    public sealed class OrbitalBossPartsState
    {
        public bool HasBossParts;
        public int ShieldGenMaxHp;
        public int ShieldGenHp;
        public int TurretsMaxHp;
        public int TurretsHp;
        public int CoreBonusHits;
        public OrbitalBossPartKind TargetedPart = OrbitalBossPartKind.ShieldGenerator;

        public bool IsShieldGenAlive => HasBossParts && ShieldGenHp > 0;
        public bool AreTurretsAlive => HasBossParts && TurretsHp > 0;
        public bool IsCoreExposed => HasBossParts && !IsShieldGenAlive;

        public void InitializeForTier(int bossMaxHp)
        {
            HasBossParts = true;
            ShieldGenMaxHp = Math.Max(120, (int)Math.Round(bossMaxHp * 0.28f));
            ShieldGenHp = ShieldGenMaxHp;
            TurretsMaxHp = Math.Max(140, (int)Math.Round(bossMaxHp * 0.30f));
            TurretsHp = TurretsMaxHp;
            CoreBonusHits = 0;
            TargetedPart = OrbitalBossPartKind.ShieldGenerator;
        }
    }

    [Serializable]
    public sealed class ActiveOrbitalEventState
    {
        public OrbitalDynamicEventKind Kind = OrbitalDynamicEventKind.None;
        public OrbitalEventStage Stage = OrbitalEventStage.Idle;
        public float StageTimer;
        public float TelegraphDuration = 3.5f;
        public float ActiveDuration = 6.0f;
        public string ValeriusAlertText = "";
        public string AudioCueId = "";
        public float WorldX;
        public float WorldY;
        public float WorldZ;
        public float Intensity = 1.0f;
        public string SpawnedActorId = "";
        public bool ResolvedEarlyByCounter;

        public float TelegraphProgress01 =>
            TelegraphDuration <= 0.01f ? 1f : Math.Max(0f, Math.Min(1f, StageTimer / TelegraphDuration));
        public float RemainingActiveSeconds =>
            Stage == OrbitalEventStage.Active ? Math.Max(0f, ActiveDuration - StageTimer) : 0f;
    }

    /// <summary>
    /// Diretor de Órbita (Dinâmico, Anti-Memorização, Nunca Injusto):
    /// - Orçamento rígido por batalha (Comum = 1, Perigoso = 2, Boss = 2..3).
    /// - NUNCA empilha 2 eventos punitivos no mesmo segundo (descanso mínimo entre eventos).
    /// - Telegrafia obrigatória de 3,5s (4,0s em Erupção Solar) com alerta de Valerius Korr + áudio.
    /// - Gatilhos paramétricos baseados no estado vivo da batalha (nunca segundo fixo memorizável).
    /// </summary>
    [Serializable]
    public sealed class OrbitalEventDirector
    {
        public const float MandatoryTelegraphSeconds = 3.5f;
        public const float SolarEruptionTelegraphSeconds = 4.0f;
        public const float MinimumCooldownBetweenEvents = 6.5f;

        public int EventBudgetTotal = 1;
        public int EventsTriggeredCount;
        public float CooldownUntilNextCheck = 4.5f;
        public string PlanetId = "";
        public bool HasOrbitalBoss;
        public ActiveOrbitalEventState CurrentEvent = new ActiveOrbitalEventState();
        public List<OrbitalDynamicEventKind> TriggeredHistory = new List<OrbitalDynamicEventKind>();

        public void ConfigureForBattle(PlanetNode targetPlanet, bool hasBoss, Random rng)
        {
            PlanetId = targetPlanet != null ? targetPlanet.PlanetId : "";
            HasOrbitalBoss = hasBoss;
            EventsTriggeredCount = 0;
            TriggeredHistory.Clear();
            CurrentEvent = new ActiveOrbitalEventState();

            int danger = targetPlanet != null ? targetPlanet.DangerLevel : 1;
            if (hasBoss)
                EventBudgetTotal = (rng != null && rng.NextDouble() > 0.45) ? 3 : 2;
            else if (danger >= 2)
                EventBudgetTotal = 2;
            else
                EventBudgetTotal = 1;

            // Variação paramétrica inicial (nunca segundo fixo!)
            CooldownUntilNextCheck = 4.0f + (rng != null ? (float)rng.NextDouble() * 3.5f : 1.5f);
        }

        public bool IsBusy => CurrentEvent != null && CurrentEvent.Stage != OrbitalEventStage.Idle;

        public bool TryPickParametricEvent(
            float quantumEnergyPct,
            float enemyFrontHpPct,
            bool playerHasArtilleryAlive,
            float bossHpPct,
            Random rng,
            out OrbitalDynamicEventKind chosen)
        {
            chosen = OrbitalDynamicEventKind.None;
            if (IsBusy || EventsTriggeredCount >= EventBudgetTotal || CooldownUntilNextCheck > 0f)
                return false;

            var candidates = new List<OrbitalDynamicEventKind>();

            // Gatilhos planetários jogáveis (Pyros IV & Aetherion)
            if (string.Equals(PlanetId, "planet_vulcan", StringComparison.OrdinalIgnoreCase) &&
                !TriggeredHistory.Contains(OrbitalDynamicEventKind.PyrosSolarEruption))
            {
                candidates.Add(OrbitalDynamicEventKind.PyrosSolarEruption);
            }
            if (string.Equals(PlanetId, "planet_cristal", StringComparison.OrdinalIgnoreCase) &&
                !TriggeredHistory.Contains(OrbitalDynamicEventKind.AetherionCrystalMist))
            {
                candidates.Add(OrbitalDynamicEventKind.AetherionCrystalMist);
            }

            // Gatilho paramétrico 1: Jogador acumulou > 70% de Energia Quântica -> Sifão Quântico!
            if (quantumEnergyPct >= 0.70f && !TriggeredHistory.Contains(OrbitalDynamicEventKind.QuantumSiphon))
                candidates.Add(OrbitalDynamicEventKind.QuantumSiphon);

            // Gatilho paramétrico 2: 1ª linha inimiga caiu abaixo de 60% -> Nuvem de Espelho de Fase ou Apagão!
            if (enemyFrontHpPct <= 0.62f)
            {
                if (!TriggeredHistory.Contains(OrbitalDynamicEventKind.PhaseMirrorCloud))
                    candidates.Add(OrbitalDynamicEventKind.PhaseMirrorCloud);
                if (!TriggeredHistory.Contains(OrbitalDynamicEventKind.IonicTelemetryBlackout))
                    candidates.Add(OrbitalDynamicEventKind.IonicTelemetryBlackout);
            }

            // Gatilho paramétrico 3: Jogador tem Artilharia protegida na Retaguarda -> Poço Gravitacional Errático!
            if (playerHasArtilleryAlive && !TriggeredHistory.Contains(OrbitalDynamicEventKind.ErraticGravityWell))
                candidates.Add(OrbitalDynamicEventKind.ErraticGravityWell);

            // Gatilho de fase do Boss Orbital (65% ou 35% HP)
            if (HasOrbitalBoss && bossHpPct <= 0.68f && candidates.Count == 0)
            {
                OrbitalDynamicEventKind[] allUniversal =
                {
                    OrbitalDynamicEventKind.QuantumSiphon,
                    OrbitalDynamicEventKind.PhaseMirrorCloud,
                    OrbitalDynamicEventKind.ErraticGravityWell,
                    OrbitalDynamicEventKind.IonicTelemetryBlackout
                };
                for (int i = 0; i < allUniversal.Length; i++)
                {
                    if (!TriggeredHistory.Contains(allUniversal[i]))
                        candidates.Add(allUniversal[i]);
                }
            }

            if (candidates.Count == 0)
                return false;

            int idx = rng != null ? rng.Next(candidates.Count) : 0;
            chosen = candidates[idx];
            return true;
        }

        public void BeginTelegraph(OrbitalDynamicEventKind kind, Random rng)
        {
            EventsTriggeredCount++;
            TriggeredHistory.Add(kind);

            float jitterZ = rng != null ? (float)(rng.NextDouble() * 6.0 - 3.0) : 0f;
            float intensity = rng != null ? (0.90f + (float)rng.NextDouble() * 0.25f) : 1.0f;

            CurrentEvent = new ActiveOrbitalEventState
            {
                Kind = kind,
                Stage = OrbitalEventStage.Telegraphing,
                StageTimer = 0f,
                TelegraphDuration = kind == OrbitalDynamicEventKind.PyrosSolarEruption
                    ? SolarEruptionTelegraphSeconds
                    : MandatoryTelegraphSeconds,
                ActiveDuration = GetDefaultActiveDuration(kind),
                ValeriusAlertText = GetTelegraphAlertText(kind),
                AudioCueId = GetAudioCueId(kind),
                WorldX = kind == OrbitalDynamicEventKind.ErraticGravityWell ? -6.5f : (kind == OrbitalDynamicEventKind.PhaseMirrorCloud ? 2.5f : 1.5f),
                WorldY = 1.2f,
                WorldZ = jitterZ,
                Intensity = intensity
            };
        }

        public void EndCurrentEvent(bool resolvedEarly, Random rng)
        {
            CurrentEvent.ResolvedEarlyByCounter = resolvedEarly;
            CurrentEvent.Stage = OrbitalEventStage.Idle;
            CurrentEvent.Kind = OrbitalDynamicEventKind.None;
            CurrentEvent.StageTimer = 0f;
            CurrentEvent.SpawnedActorId = "";
            CooldownUntilNextCheck = MinimumCooldownBetweenEvents + (rng != null ? (float)rng.NextDouble() * 3.0f : 1.5f);
        }

        public static float GetDefaultActiveDuration(OrbitalDynamicEventKind kind)
        {
            switch (kind)
            {
                case OrbitalDynamicEventKind.QuantumSiphon: return 18.0f; // fica ativo até ser destruído pelos Caças ou expirar
                case OrbitalDynamicEventKind.PhaseMirrorCloud: return 5.0f;
                case OrbitalDynamicEventKind.ErraticGravityWell: return 8.0f;
                case OrbitalDynamicEventKind.IonicTelemetryBlackout: return 7.0f;
                case OrbitalDynamicEventKind.PyrosSolarEruption: return 2.2f;
                case OrbitalDynamicEventKind.AetherionCrystalMist: return 8.0f;
                default: return 5.0f;
            }
        }

        public static string GetDisplayTitle(OrbitalDynamicEventKind kind)
        {
            switch (kind)
            {
                case OrbitalDynamicEventKind.QuantumSiphon:
                    return LocalizationCatalog.T("SIFÃO QUÂNTICO (PARASITA ORBITAL)", "QUANTUM SIPHON (ORBITAL PARASITE)");
                case OrbitalDynamicEventKind.PhaseMirrorCloud:
                    return LocalizationCatalog.T("NUVEM DE ESPELHO DE FASE", "PHASE MIRROR CLOUD");
                case OrbitalDynamicEventKind.ErraticGravityWell:
                    return LocalizationCatalog.T("POÇO GRAVITACIONAL ERRÁTICO", "ERRATIC GRAVITY WELL");
                case OrbitalDynamicEventKind.IonicTelemetryBlackout:
                    return LocalizationCatalog.T("APAGÃO IÔNICO DE TELEMETRIA", "IONIC TELEMETRY BLACKOUT");
                case OrbitalDynamicEventKind.PyrosSolarEruption:
                    return LocalizationCatalog.T("ERUPÇÃO SOLAR DE PYROS IV", "PYROS IV SOLAR FLARE");
                case OrbitalDynamicEventKind.AetherionCrystalMist:
                    return LocalizationCatalog.T("NÉVOA CRISTALINA DE AETHERION", "AETHERION CRYSTAL MIST");
                default: return "";
            }
        }

        public static string GetTelegraphAlertText(OrbitalDynamicEventKind kind)
        {
            switch (kind)
            {
                case OrbitalDynamicEventKind.QuantumSiphon:
                    return LocalizationCatalog.T(
                        "VALERIUS KORR: Sifão Quântico detectado! Segure [1–4] e foque seus Caças para abater o parasita antes!",
                        "VALERIUS KORR: Quantum Siphon detected! Hold [1–4] skills and focus your Fighters to destroy the parasite first!");
                case OrbitalDynamicEventKind.PhaseMirrorCloud:
                    return LocalizationCatalog.T(
                        "VALERIUS KORR: Nuvem de Espelho de Fase formando-se! Segure [1] Canhão Solar, use [W] Proteger ou quebre com [3] PEM!",
                        "VALERIUS KORR: Phase Mirror Cloud forming! Hold [1] Solar Cannon, switch to [W] Protect, or shatter it with [3] EMP!");
                case OrbitalDynamicEventKind.ErraticGravityWell:
                    return LocalizationCatalog.T(
                        "VALERIUS KORR: Poço Gravitacional puxando nossa Artilharia! Use [4] Sobrecarga dos Motores ou [E] Interceptar!",
                        "VALERIUS KORR: Gravity Well pulling our Artillery! Fire [4] Engine Overdrive or switch to [E] Intercept!");
                case OrbitalDynamicEventKind.IonicTelemetryBlackout:
                    return LocalizationCatalog.T(
                        "VALERIUS KORR: Apagão Iônico nos sensores! Barras inimigas vão sumir — leia fumaça e brilho dos canhões no 3D!",
                        "VALERIUS KORR: Ionic Blackout on sensors! Enemy HUD bars are down — read hull smoke and charging cannons in 3D!");
                case OrbitalDynamicEventKind.PyrosSolarEruption:
                    return LocalizationCatalog.T(
                        "VALERIUS KORR: Erupção Solar em 4s! Guarde [2] Domo de Escudo para sobreviver intacto e puna o inimigo sem escudo com [1]!",
                        "VALERIUS KORR: Solar Flare in 4s! Save [2] Shield Dome to stay intact and punish unshielded enemies with [1]!");
                case OrbitalDynamicEventKind.AetherionCrystalMist:
                    return LocalizationCatalog.T(
                        "VALERIUS KORR: Névoa Cristalina carregando! Dano de energia +35% — momento ideal para Artilharia e [1] Canhão Solar!",
                        "VALERIUS KORR: Crystal Mist charging! Energy damage +35% — prime window for Artillery and [1] Solar Cannon!");
                default:
                    return "";
            }
        }

        public static string GetAudioCueId(OrbitalDynamicEventKind kind)
        {
            switch (kind)
            {
                case OrbitalDynamicEventKind.QuantumSiphon: return "sfx_orbital_siphon_alarm";
                case OrbitalDynamicEventKind.PhaseMirrorCloud: return "sfx_orbital_mirror_shimmer";
                case OrbitalDynamicEventKind.ErraticGravityWell: return "sfx_orbital_gravity_hum";
                case OrbitalDynamicEventKind.IonicTelemetryBlackout: return "sfx_orbital_radio_static";
                case OrbitalDynamicEventKind.PyrosSolarEruption: return "sfx_orbital_solar_siren";
                case OrbitalDynamicEventKind.AetherionCrystalMist: return "sfx_orbital_crystal_chime";
                default: return "";
            }
        }
    }
}
