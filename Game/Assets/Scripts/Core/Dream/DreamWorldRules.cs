using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.Dream
{
    /// <summary>Os 3 modos do Mundo dos Sonhos, escolhidos pelos Cristais do Destino coletados (ordem oficial do Mayke, t541u).</summary>
    public enum DreamTier
    {
        /// <summary>0–2 cristais: zero combate, exploração surreal (o jogo começa com 0 cristais: também cai aqui).</summary>
        Errante = 0,
        /// <summary>3–6 cristais: o [Portador] percebe que sonha; o Anel Dimensional revela pontes e estabiliza portais.</summary>
        Lucido = 1,
        /// <summary>7 cristais: Pesadelo — combate ativo, Noite Eterna e ecos de Malakor.</summary>
        Pesadelo = 2
    }

    /// <summary>Retorno exato ao mundo real ao acordar.</summary>
    public struct DreamReturnTicket
    {
        public bool IsValid;
        public string SceneName;
        public string MapId;
        public string CampSocketName;
        public float X, Y, Z;
        public float YawDegrees;
    }

    /// <summary>Regras puras do Mundo dos Sonhos (sem Unity — testáveis em EditMode).</summary>
    public static class DreamWorldRules
    {
        public const string SceneName = "Scene_DreamWorld";
        public const float MinSleepSeconds = 10f;
        public const float MaxSleepSeconds = 60f;
        public const float WakeWarningSeconds = 8f;
        /// <summary>Cada pulso lúcido do Anel Dimensional estende o sono até este teto total.</summary>
        public const float LucidRingExtensionSeconds = 30f;
        public const float LucidMaxTotalExtensionSeconds = 120f;
        public const float VaseLineSeconds = 1.5f;
        public const int NightmareFissureCrystalCount = 6;

        public const string MapIdErrante = "dream_errante";
        public const string MapIdLucido = "dream_lucido";
        public const string MapIdPesadelo = "dream_pesadelo";
        public const string MapIdWake = "dream_wake";

        public static int ClampCrystals(int collected) => Math.Max(0, Math.Min(7, collected));

        public static DreamTier TierForCrystals(int collected)
        {
            int c = ClampCrystals(collected);
            if (c >= 7) return DreamTier.Pesadelo;
            if (c >= 3) return DreamTier.Lucido;
            return DreamTier.Errante;
        }

        /// <summary>6º cristal: o Sonho Lúcido racha em fissuras violetas — aviso do pesadelo.</summary>
        public static bool ShowsNightmareFissures(int collected) => ClampCrystals(collected) == NightmareFissureCrystalCount;

        public static bool CombatEnabled(DreamTier tier) => tier == DreamTier.Pesadelo;
        public static bool RingRevealsBridges(DreamTier tier) => tier == DreamTier.Lucido;

        public static string MapIdForTier(DreamTier tier)
        {
            switch (tier)
            {
                case DreamTier.Lucido: return MapIdLucido;
                case DreamTier.Pesadelo: return MapIdPesadelo;
                default: return MapIdErrante;
            }
        }

        /// <summary>Nome do vídeo em StreamingAssets/Videos/Loading/ usado na entrada do sonho.</summary>
        public static string VideoFileForTier(DreamTier tier) => MapIdForTier(tier) + ".mp4";
        public static string WakeVideoFile => MapIdWake + ".mp4";

        /// <summary>Tempo de sono aleatório 10 s – 1 min (t725u). <paramref name="random01"/> em [0,1].</summary>
        public static float RollSleepSeconds(double random01)
        {
            if (double.IsNaN(random01)) random01 = 0.5;
            double r = Math.Max(0.0, Math.Min(1.0, random01));
            return (float)(MinSleepSeconds + (MaxSleepSeconds - MinSleepSeconds) * r);
        }

        /// <summary>Chance de entrar no Mundo dos Sonhos ao dormir/descansar (t727u): 15%.</summary>
        public const double DreamEntryChance = 0.15;

        /// <summary>Sorteia se este sono leva ao sonho. <paramref name="random01"/> em [0,1).</summary>
        public static bool RollDreamEntry(double random01)
        {
            if (double.IsNaN(random01)) return false;
            return random01 >= 0.0 && random01 < DreamEntryChance;
        }

        /// <summary>Extensão lúcida do sono: soma no máximo <see cref="LucidMaxTotalExtensionSeconds"/> no total do sonho.</summary>
        public static float ApplyLucidExtension(DreamTier tier, float remainingSeconds, ref float totalExtendedSoFar)
        {
            if (tier != DreamTier.Lucido) return remainingSeconds;
            float room = Math.Max(0f, LucidMaxTotalExtensionSeconds - totalExtendedSoFar);
            float add = Math.Min(LucidRingExtensionSeconds, room);
            // t725u: o sonho nunca passa de MaxSleepSeconds (1 min).
            add = Math.Max(0f, Math.Min(add, MaxSleepSeconds - remainingSeconds));
            totalExtendedSoFar += add;
            return remainingSeconds + add;
        }

        /// <summary>Extensão lúcida do sono ajustando <paramref name="sleepTotal"/> para [Max(sleepTotal, sleepRemaining), MaxSleepSeconds] evitando queda na barra.</summary>
        public static float ApplyLucidExtension(DreamTier tier, float remainingSeconds, ref float sleepTotal, ref float totalExtendedSoFar)
        {
            if (tier != DreamTier.Lucido) return remainingSeconds;
            float nextRemaining = ApplyLucidExtension(tier, remainingSeconds, ref totalExtendedSoFar);
            sleepTotal = Math.Min(MaxSleepSeconds, Math.Max(sleepTotal, nextRemaining));
            return nextRemaining;
        }

        /// <summary>Alfa da vinheta de aviso nos últimos 8 s (pulsa; 0 fora da janela).</summary>
        public static float WakeWarningAlpha(float remainingSeconds, float timeSeconds)
        {
            if (remainingSeconds > WakeWarningSeconds) return 0f;
            float urgency = 1f - Math.Max(0f, Math.Min(1f, remainingSeconds / WakeWarningSeconds));
            float pulse = 0.65f + 0.35f * (float)Math.Sin(timeSeconds * 6.0);
            return Math.Max(0f, Math.Min(1f, urgency * pulse));
        }

        public static bool ShouldWake(float remainingSeconds) => remainingSeconds <= 0f;

        /// <summary>Conta os Fragmentos N/7 distintos registrados na crônica (MainStory.CollectedSwordFragmentNames).</summary>
        public static int CountCollectedCrystals(IEnumerable<string> fragmentNames)
        {
            if (fragmentNames == null) return 0;
            var seen = new HashSet<int>();
            foreach (var raw in fragmentNames)
            {
                if (string.IsNullOrEmpty(raw)) continue;
                int slash = raw.IndexOf("/7", StringComparison.Ordinal);
                if (slash <= 0) continue;
                int start = slash - 1;
                while (start > 0 && char.IsDigit(raw[start - 1])) start--;
                if (int.TryParse(raw.Substring(start, slash - start), out int n) && n >= 1 && n <= 7) seen.Add(n);
            }
            return seen.Count;
        }

        /// <summary>
        /// Baú Onírico: recompensa modesta no Errante, um pouco melhor no Lúcido; os baús do abismo do Pesadelo são raros.
        /// <paramref name="r1"/>/<paramref name="r2"/> em [0,1].
        /// </summary>
        public static DreamChestReward RollChestReward(DreamTier tier, bool abyssRare, double r1, double r2)
        {
            r1 = Math.Max(0, Math.Min(1, r1)); r2 = Math.Max(0, Math.Min(1, r2));
            var rw = new DreamChestReward();
            if (tier == DreamTier.Pesadelo && abyssRare)
            {
                rw.Gold = 150 + (int)(r1 * 110); rw.CrystalDust = 40 + (int)(r2 * 30);
                rw.ItemId = r2 < 0.5 ? "pot_heal_high" : "pot_fury_t1"; rw.ItemCount = 2; rw.IsRare = true;
            }
            else if (tier == DreamTier.Lucido)
            {
                rw.Gold = 25 + (int)(r1 * 30); rw.CrystalDust = 6 + (int)(r2 * 8);
                rw.ItemId = r2 < 0.5 ? "pot_haste_t1" : "pot_mana"; rw.ItemCount = 1;
            }
            else
            {
                rw.Gold = 12 + (int)(r1 * 25); rw.CrystalDust = 3 + (int)(r2 * 6);
                rw.ItemId = r1 < 0.5 ? "pot_heal" : "pot_mana"; rw.ItemCount = 1;
            }
            return rw;
        }

        /// <summary>Morte no pesadelo: acorda sem penalidade dura (HP volta cheio como o descanso, nada é perdido).</summary>
        public static bool DeathWakesWithoutPenalty(DreamTier tier) => true;

        public static DreamReturnTicket MakeTicket(string sceneName, string mapId, string campSocket, float x, float y, float z, float yaw)
        {
            return new DreamReturnTicket
            {
                IsValid = !string.IsNullOrEmpty(sceneName) && !string.Equals(sceneName, SceneName, StringComparison.Ordinal),
                SceneName = sceneName, MapId = mapId, CampSocketName = campSocket,
                X = x, Y = y, Z = z, YawDegrees = yaw
            };
        }
    }

    public struct DreamChestReward
    {
        public int Gold;
        public int CrystalDust;
        public string ItemId;
        public int ItemCount;
        public bool IsRare;
    }

    /// <summary>
    /// Estado global do sonho (estático, sobrevive à troca de cena). Nunca é salvo:
    /// o save é recusado enquanto <see cref="IsDreaming"/> e carregar um save acorda o herói.
    /// </summary>
    public static class DreamWorldState
    {
        public static bool IsDreaming { get; private set; }
        public static DreamTier Tier { get; private set; }
        public static int CrystalsAtSleep { get; private set; }
        public static DreamReturnTicket Ticket { get; private set; }
        public static event Action ForcedAwake;

        public static void Begin(DreamReturnTicket ticket, int crystals)
        {
            Ticket = ticket;
            CrystalsAtSleep = DreamWorldRules.ClampCrystals(crystals);
            Tier = DreamWorldRules.TierForCrystals(crystals);
            IsDreaming = ticket.IsValid;
        }

        /// <summary>Acordou normalmente (o ticket continua lido pela cena de retorno).</summary>
        public static void End() { IsDreaming = false; }

        /// <summary>Descarta o ticket de retorno do sonho sem disparar ForcedAwake (ex.: teletransporte direto para a Nave-Mãe).</summary>
        public static void ClearTicket() { Ticket = default; }

        /// <summary>Encerra o sonho e descarta o ticket de retorno (usado ao sair do sonho para destino explícito como Deck 1 da Nave-Mãe).</summary>
        public static void EndAndClearTicket()
        {
            IsDreaming = false;
            Ticket = default;
        }

        /// <summary>Carregar save / voltar ao menu: acorda sem retorno (o save manda na posição).</summary>
        public static void ForceAwake()
        {
            if (!IsDreaming) return;
            IsDreaming = false;
            Ticket = default;
            ForcedAwake?.Invoke();
        }

        /// <summary>Somente testes.</summary>
        public static void ResetForTests() { IsDreaming = false; Ticket = default; Tier = DreamTier.Errante; CrystalsAtSleep = 0; ForcedAwake = null; }
    }

    /// <summary>
    /// Rastreador puro (C# 9.0, zero UnityEngine) do combo básico de 4 passos (0 → 1 → 2 → 3 → 0) no Mundo dos Sonhos,
    /// com reinício automático ao exceder a janela de pausa entre golpes.
    /// </summary>
    public sealed class DreamBasicComboTracker
    {
        public const int StepCount = 4;
        /// <summary>Janela padrão (s) além da qual o combo volta ao passo 0 (compatível com HeroAttackCooldown ≈ 1,33 s + folga).</summary>
        public const float DefaultResetWindowSeconds = 2.15f;

        private int _lastStep = -1;
        private float _elapsedSinceLastAttack = float.PositiveInfinity;

        public int CurrentStep => _lastStep < 0 ? 0 : _lastStep;
        public int LastStep => _lastStep;
        public float ElapsedSinceLastAttack => _elapsedSinceLastAttack;
        public bool HasActiveCombo => _lastStep >= 0;

        /// <summary>Regra pura de transição do passo de combo (0..stepCount-1).</summary>
        public static int ResolveNextStep(
            int previousStep,
            float elapsedSinceLastAttack,
            float resetWindowSeconds = DefaultResetWindowSeconds,
            int stepCount = StepCount)
        {
            if (stepCount <= 1) return 0;
            if (previousStep < 0) return 0;
            if (float.IsNaN(elapsedSinceLastAttack) || float.IsInfinity(elapsedSinceLastAttack) || elapsedSinceLastAttack < 0f)
                return 0;
            float window = float.IsNaN(resetWindowSeconds) || resetWindowSeconds <= 0f
                ? DefaultResetWindowSeconds
                : resetWindowSeconds;
            if (elapsedSinceLastAttack > window) return 0;
            return (previousStep + 1) % stepCount;
        }

        public void Tick(float dt)
        {
            if (_lastStep < 0 || float.IsNaN(dt) || dt <= 0f) return;
            if (!float.IsPositiveInfinity(_elapsedSinceLastAttack))
                _elapsedSinceLastAttack += dt;
        }

        public int Advance(float resetWindowSeconds = DefaultResetWindowSeconds, int stepCount = StepCount)
        {
            int next = ResolveNextStep(_lastStep, _elapsedSinceLastAttack, resetWindowSeconds, stepCount);
            _lastStep = next;
            _elapsedSinceLastAttack = 0f;
            return next;
        }

        public void Reset()
        {
            _lastStep = -1;
            _elapsedSinceLastAttack = float.PositiveInfinity;
        }
    }
}
