using System;

namespace PlanetDiscover.Core.Loading
{
    /// <summary>
    /// Etapas ponderadas de uma transição assíncrona de cena (<c>TransitionToScene</c>).
    /// Cada etapa ocupa uma faixa contígua e estritamente crescente em [0, 1], sem sobreposição
    /// entre carregamento assíncrono, troca aditiva, portão de montagem do mundo e finalização.
    /// </summary>
    public enum AsyncSceneLoadingStage
    {
        Prepare = 0,
        SceneLoad = 1,
        DeactivateOld = 2,
        ActivateScene = 3,
        UnloadOld = 4,
        WorldReadyGate = 5,
        Finalize = 6
    }

    /// <summary>
    /// Etapas ponderadas de uma transição interna de mapa (<c>TransitionToMap</c> com pré-carregador da Party).
    /// Garante que o término do pré-carregador não salte para 100% ("Pronto!") antes da reconstrução do cenário.
    /// </summary>
    public enum InSceneMapLoadingStage
    {
        Prepare = 0,
        AssetPreload = 1,
        SceneRebuild = 2,
        Finalize = 3
    }

    /// <summary>
    /// Faixa normalizada [Start, End] em [0, 1] reservada para uma etapa da barra de carregamento.
    /// </summary>
    public readonly struct LoadingStageBand
    {
        public readonly float Start;
        public readonly float End;

        public LoadingStageBand(float start, float end)
        {
            Start = Sanitize01(start);
            End = Math.Max(Start, Sanitize01(end));
        }

        public float Map(float stageFraction01)
        {
            float f = Sanitize01(stageFraction01);
            return Start + (End - Start) * f;
        }

        internal static float Sanitize01(float value)
        {
            if (float.IsNaN(value) || float.IsNegativeInfinity(value) || value <= 0f) return 0f;
            if (float.IsPositiveInfinity(value) || value >= 1f) return 1f;
            return value;
        }
    }

    /// <summary>
    /// Máquina de estado pura e estritamente monotônica para a barra de progresso de loading.
    /// Invariante garantida: entre um <see cref="Reset"/> e o próximo, <see cref="TargetProgress"/>
    /// e <see cref="DisplayedProgress"/> NUNCA diminuem, mesmo diante de:
    /// - múltiplas etapas (preload + troca aditiva + LoadingSceneReadyGate com Progress=0),
    /// - oscilação ou reinício de <c>AsyncOperation.progress</c> (ex.: descarte de cena parqueada),
    /// - hitches de frame (<c>unscaledDeltaTime</c> alto seguido de frame rápido),
    /// - callbacks fora de ordem, valores negativos ou <c>NaN</c>.
    /// </summary>
    public sealed class LoadingProgressTracker
    {
        public const float DefaultDisplaySpeed = 1.6f;

        private static readonly LoadingStageBand[] AsyncStageBands =
        {
            new LoadingStageBand(0.00f, 0.14f), // Prepare (overlay + descarte de cena parqueada)
            new LoadingStageBand(0.14f, 0.72f), // SceneLoad (LoadSceneAsync 0..0.9 + tempo mínimo + warmup)
            new LoadingStageBand(0.72f, 0.78f), // DeactivateOld (desligar raízes da cena antiga)
            new LoadingStageBand(0.78f, 0.85f), // ActivateScene (allowSceneActivation até op.isDone)
            new LoadingStageBand(0.85f, 0.90f), // UnloadOld (UnloadSceneAsync da cena antiga)
            new LoadingStageBand(0.90f, 0.97f), // WorldReadyGate (montagem fatiada de Khar-Dûn / Sonho)
            new LoadingStageBand(0.97f, 1.00f)  // Finalize (restaurar underlay + deslizar até 100% "Pronto!")
        };

        private static readonly LoadingStageBand[] InSceneStageBands =
        {
            new LoadingStageBand(0.00f, 0.08f), // Prepare (exibe overlay e cabeçalho do mapa)
            new LoadingStageBand(0.08f, 0.84f), // AssetPreload (PartyAssetPreloader 0..1 ponderado)
            new LoadingStageBand(0.84f, 0.95f), // SceneRebuild (onReadyToSwitchScene)
            new LoadingStageBand(0.95f, 1.00f)  // Finalize (tempo mínimo + deslizar até 100% "Pronto!")
        };

        public float TargetProgress { get; private set; }
        public float DisplayedProgress { get; private set; }
        public bool IsCompleted => DisplayedProgress >= 1f - 1e-5f && TargetProgress >= 1f - 1e-5f;

        public static LoadingStageBand GetAsyncStageBand(AsyncSceneLoadingStage stage)
        {
            int idx = (int)stage;
            if (idx < 0) idx = 0;
            if (idx >= AsyncStageBands.Length) idx = AsyncStageBands.Length - 1;
            return AsyncStageBands[idx];
        }

        public static LoadingStageBand GetInSceneStageBand(InSceneMapLoadingStage stage)
        {
            int idx = (int)stage;
            if (idx < 0) idx = 0;
            if (idx >= InSceneStageBands.Length) idx = InSceneStageBands.Length - 1;
            return InSceneStageBands[idx];
        }

        /// <summary>
        /// Reinicia o rastreador para 0% exclusivamente no início de uma nova transição,
        /// antes de tornar a tela de loading visível.
        /// </summary>
        public void Reset()
        {
            TargetProgress = 0f;
            DisplayedProgress = 0f;
        }

        /// <summary>
        /// Atualiza o alvo lógico mantendo monotonicidade estrita (nunca reduz <see cref="TargetProgress"/>).
        /// </summary>
        public float ReportTarget(float normalized01)
        {
            if (float.IsNaN(normalized01) || float.IsNegativeInfinity(normalized01))
                return TargetProgress;

            float clamped = LoadingStageBand.Sanitize01(normalized01);
            if (clamped > TargetProgress)
                TargetProgress = clamped;
            return TargetProgress;
        }

        /// <summary>
        /// Reporta progresso [0, 1] dentro de uma etapa ponderada de transição assíncrona de cena.
        /// </summary>
        public float ReportAsyncStage(AsyncSceneLoadingStage stage, float stageFraction01)
        {
            if (float.IsNaN(stageFraction01) || float.IsNegativeInfinity(stageFraction01))
                return TargetProgress;

            float mapped = GetAsyncStageBand(stage).Map(stageFraction01);
            return ReportTarget(mapped);
        }

        /// <summary>
        /// Reporta progresso [0, 1] dentro de uma etapa ponderada de transição interna de mapa.
        /// </summary>
        public float ReportInSceneStage(InSceneMapLoadingStage stage, float stageFraction01)
        {
            if (float.IsNaN(stageFraction01) || float.IsNegativeInfinity(stageFraction01))
                return TargetProgress;

            float mapped = GetInSceneStageBand(stage).Map(stageFraction01);
            return ReportTarget(mapped);
        }

        /// <summary>
        /// Avança suavemente <see cref="DisplayedProgress"/> em direção a <see cref="TargetProgress"/>,
        /// garantindo sempre <c>DisplayedProgress_prev &lt;= DisplayedProgress_next &lt;= TargetProgress</c>.
        /// </summary>
        public float AdvanceDisplay(float deltaTimeUnscaled, float maxUnitsPerSecond = DefaultDisplaySpeed)
        {
            if (float.IsNaN(deltaTimeUnscaled) || float.IsInfinity(deltaTimeUnscaled) || deltaTimeUnscaled <= 0f)
                return DisplayedProgress;

            float speed = (float.IsNaN(maxUnitsPerSecond) || float.IsInfinity(maxUnitsPerSecond) || maxUnitsPerSecond <= 0f)
                ? DefaultDisplaySpeed
                : maxUnitsPerSecond;

            if (TargetProgress <= DisplayedProgress)
                return DisplayedProgress;

            float step = deltaTimeUnscaled * speed;
            float next = DisplayedProgress + step;
            if (next > TargetProgress)
                next = TargetProgress;

            next = LoadingStageBand.Sanitize01(next);
            if (next > DisplayedProgress)
                DisplayedProgress = next;

            return DisplayedProgress;
        }

        /// <summary>
        /// Reporta um progresso e avança imediatamente o valor exibido (usado em quadros iniciais discretos
        /// ou eventos de progresso), mantendo estritamente a garantia de nunca diminuir.
        /// </summary>
        public float ReportAndSnap(float normalized01)
        {
            float target = ReportTarget(normalized01);
            if (target > DisplayedProgress)
                DisplayedProgress = target;
            return DisplayedProgress;
        }

        /// <summary>
        /// Conclui a transição fixando alvo e exibição em 100% (1.0f).
        /// </summary>
        public float Complete()
        {
            TargetProgress = 1f;
            DisplayedProgress = 1f;
            return DisplayedProgress;
        }

        /// <summary>
        /// Calcula a fração [0, 1] da etapa <see cref="AsyncSceneLoadingStage.SceneLoad"/> combinando
        /// progresso real de <c>LoadSceneAsync</c> (0..0.9), tempo mínimo de exibição do vídeo e conclusão do warmup.
        /// </summary>
        public static float EvaluateAsyncLoadFraction(
            float asyncProgress01,
            float elapsedUnscaled,
            float minSeconds,
            bool warmupDone,
            float warmupWaitElapsed = 0f,
            float warmupMaxWaitSeconds = 3f)
        {
            float safeAsync = (float.IsNaN(asyncProgress01) || float.IsNegativeInfinity(asyncProgress01)) ? 0f : asyncProgress01;
            float safeElapsed = (float.IsNaN(elapsedUnscaled) || float.IsNegativeInfinity(elapsedUnscaled)) ? 0f : elapsedUnscaled;
            float safeMin = float.IsNaN(minSeconds) ? 0f : minSeconds;

            float real = LoadingStageBand.Sanitize01(safeAsync / 0.9f);
            float time = safeMin <= 0f ? 1f : LoadingStageBand.Sanitize01(safeElapsed / safeMin);
            float coreLoad = Math.Min(real, time);

            if (warmupDone)
                return coreLoad;

            const float coreWeightWhileWarming = 0.92f;
            if (coreLoad < 1f)
                return coreLoad * coreWeightWhileWarming;

            float safeWarmElapsed = (float.IsNaN(warmupWaitElapsed) || float.IsNegativeInfinity(warmupWaitElapsed) || warmupWaitElapsed <= 0f)
                ? 0f
                : warmupWaitElapsed;
            float safeWarmMax = (float.IsNaN(warmupMaxWaitSeconds) || warmupMaxWaitSeconds <= 0.1f)
                ? 3f
                : warmupMaxWaitSeconds;
            float warmFrac = LoadingStageBand.Sanitize01(safeWarmElapsed / safeWarmMax);
            return coreWeightWhileWarming + 0.07f * warmFrac;
        }

        /// <summary>
        /// Curva assintótica suave em [0, ceiling] para etapas sem contagem explícita de passos
        /// (desativação de raízes, ativação da cena, descarga da cena antiga ou portão de montagem sem progresso explícito).
        /// </summary>
        public static float EvaluateAsymptoticStageFraction(float stageElapsedSeconds, float halfLifeSeconds, float ceiling = 0.95f)
        {
            if (float.IsNaN(stageElapsedSeconds) || float.IsNegativeInfinity(stageElapsedSeconds) || stageElapsedSeconds <= 0f)
                return 0f;
            if (float.IsPositiveInfinity(stageElapsedSeconds))
                return LoadingStageBand.Sanitize01(ceiling);

            float safeHalfLife = (float.IsNaN(halfLifeSeconds) || float.IsInfinity(halfLifeSeconds) || halfLifeSeconds <= 0.05f)
                ? 0.5f
                : halfLifeSeconds;
            float safeCeiling = LoadingStageBand.Sanitize01(ceiling);

            double frac = 1.0 - Math.Exp(-stageElapsedSeconds / safeHalfLife);
            return LoadingStageBand.Sanitize01((float)(safeCeiling * frac));
        }

        /// <summary>
        /// Calcula a fração [0, 1] da etapa <see cref="AsyncSceneLoadingStage.WorldReadyGate"/>, combinando o progresso
        /// reportado por <c>LoadingSceneReadyGate.Progress</c> (quando fornecido) com um avanço assintótico suave
        /// para evitar congelamento quando cenas fatiadas (ex.: Khar-Dûn, Mundo dos Sonhos) mantêm Progress = 0 até liberar.
        /// </summary>
        public static float EvaluateGateStageFraction(float reportedGateProgress01, float gateElapsedSeconds, float halfLifeSeconds = 1.8f)
        {
            float reported = LoadingStageBand.Sanitize01(reportedGateProgress01);
            float creep = EvaluateAsymptoticStageFraction(gateElapsedSeconds, halfLifeSeconds, 0.92f);
            return Math.Max(reported, creep);
        }

        /// <summary>
        /// Filtra mensagens prematuras de conclusão ("Pronto!" / "Ready!") emitidas pelo pré-carregador
        /// antes que a reconstrução do cenário tenha terminado.
        /// </summary>
        public static string SanitizePreloaderStageMessage(
            float rawPreloaderProgress01,
            string rawMessage,
            string fallbackMessage = "Finalizando setor...")
        {
            if (string.IsNullOrWhiteSpace(rawMessage))
                return fallbackMessage;

            string trimmed = rawMessage.Trim();
            if (rawPreloaderProgress01 >= 0.99f
                || string.Equals(trimmed, "Pronto!", StringComparison.OrdinalIgnoreCase)
                || string.Equals(trimmed, "Ready!", StringComparison.OrdinalIgnoreCase))
            {
                return fallbackMessage;
            }

            return rawMessage;
        }

        /// <summary>
        /// Calcula a velocidade ideal de deslize final para levar a barra suavemente até 100%
        /// em aproximadamente <paramref name="targetGlideDurationSeconds"/> segundos antes de exibir "Pronto!".
        /// </summary>
        public static float ComputeFinishGlideSpeed(
            float remainingProgress01,
            float targetGlideDurationSeconds = 0.22f,
            float minSpeed = 1.35f)
        {
            float rem = LoadingStageBand.Sanitize01(remainingProgress01);
            float dur = (float.IsNaN(targetGlideDurationSeconds) || targetGlideDurationSeconds <= 0.05f)
                ? 0.22f
                : targetGlideDurationSeconds;
            float floor = (float.IsNaN(minSpeed) || minSpeed <= 0.1f) ? 1.35f : minSpeed;
            return Math.Max(floor, rem / dur);
        }
    }
}
