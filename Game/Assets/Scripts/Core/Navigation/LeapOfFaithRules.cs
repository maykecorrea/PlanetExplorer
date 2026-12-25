using System;

namespace PlanetDiscover.Core.Navigation
{
    public enum LeapOfFaithPhase
    {
        Idle = 0,
        LaunchPush = 1,
        EagleArchDive = 2,
        TuckRollFlip = 3,
        SandRollLanding = 4,
        HeroicRise = 5
    }

    public readonly struct LeapOfFaithTrajectoryConfig
    {
        public readonly float StartX;
        public readonly float StartY;
        public readonly float StartZ;
        public readonly float EndX;
        public readonly float EndY;
        public readonly float EndZ;
        public readonly float ApexHeightAboveStart;
        public readonly float TotalDurationSeconds;
        public readonly float AirborneEndNormalized;
        public readonly float RollSlideMeters;
        public readonly float PromptRadiusMeters;
        public readonly float MinHeroPlateauYOffset;

        public LeapOfFaithTrajectoryConfig(
            float startX, float startY, float startZ,
            float endX, float endY, float endZ,
            float apexHeightAboveStart = 1.45f,
            float totalDurationSeconds = 2.45f,
            float airborneEndNormalized = 0.72f,
            float rollSlideMeters = 1.55f,
            float promptRadiusMeters = 3.60f,
            float minHeroPlateauYOffset = -1.25f)
        {
            StartX = startX;
            StartY = startY;
            StartZ = startZ;
            EndX = endX;
            EndY = endY;
            EndZ = endZ;
            ApexHeightAboveStart = Math.Max(0.4f, apexHeightAboveStart);
            TotalDurationSeconds = Math.Max(0.8f, totalDurationSeconds);
            AirborneEndNormalized = Clamp(airborneEndNormalized, 0.45f, 0.85f);
            RollSlideMeters = Math.Max(0.0f, rollSlideMeters);
            PromptRadiusMeters = Math.Max(1.0f, promptRadiusMeters);
            MinHeroPlateauYOffset = minHeroPlateauYOffset;
        }

        private static float Clamp(float v, float lo, float hi) => v < lo ? lo : (v > hi ? hi : v);
    }

    /// <summary>
    /// Matemática pura e determinística do Salto da Fé (estilo Assassin's Creed) no Pico de Valerius Korr:
    /// - Separa impulso inicial, voo em arco de águia (com leve câmera lenta no ápice), mortal grupado,
    ///   rolamento lateral na areia (deslize de absorção) e ergonomia heroica ao levantar.
    /// - Sem dependências da Unity: testado diretamente em EditMode e offline contra Core.dll.
    /// </summary>
    public static class LeapOfFaithRules
    {
        public const float LaunchPushEnd = 0.16f;
        public const float EagleArchEnd = 0.55f;
        public const float TuckRollEnd = 0.72f;
        public const float SandRollEnd = 0.88f;

        /// <summary>
        /// Coordenadas canônicas do poleiro na borda oeste do platô de Valerius (divisa gy=26/27, gx=65, 5,0 m longe de Valerius)
        /// e da área de pouso limpa no vale abaixo (gx=62, gy=26/27, 5,4 m a oeste da borda rochosa).
        /// </summary>
        public const float DefaultPerchX = 208.05f;
        public const float DefaultPerchY = 6.30f;
        public const float DefaultPerchZ = 54.40f;
        public const float DefaultLaunchOffsetFromPerchX = -0.85f;
        public const float DefaultLandingX = 199.40f;
        public const float DefaultLandingY = 0.90f;
        public const float DefaultLandingZ = 54.40f;
        public const float DefaultLaunchYawDegrees = 270f; // Oeste (-X)

        public static LeapOfFaithTrajectoryConfig CreateDefaultValeriusWestEdge(float groundLandingY = DefaultLandingY)
        {
            return new LeapOfFaithTrajectoryConfig(
                startX: DefaultPerchX + DefaultLaunchOffsetFromPerchX,
                startY: DefaultPerchY + 0.04f,
                startZ: DefaultPerchZ,
                endX: DefaultLandingX,
                endY: groundLandingY,
                endZ: DefaultLandingZ);
        }

        public static bool CanShowPrompt(
            float heroX, float heroY, float heroZ,
            float perchX, float perchY, float perchZ,
            float radiusMeters = 3.60f,
            float minHeroPlateauYOffset = -1.25f)
        {
            if (IsNonFinite(heroX) || IsNonFinite(heroY) || IsNonFinite(heroZ)) return false;
            if (heroY < perchY + minHeroPlateauYOffset) return false;
            float dx = heroX - perchX;
            float dz = heroZ - perchZ;
            return (dx * dx + dz * dz) <= (radiusMeters * radiusMeters);
        }

        public static LeapOfFaithPhase EvaluatePhase(float u)
        {
            float t = Clamp01(u);
            if (t < 0.0001f) return LeapOfFaithPhase.LaunchPush;
            if (t < LaunchPushEnd) return LeapOfFaithPhase.LaunchPush;
            if (t < EagleArchEnd) return LeapOfFaithPhase.EagleArchDive;
            if (t < TuckRollEnd) return LeapOfFaithPhase.TuckRollFlip;
            if (t < SandRollEnd) return LeapOfFaithPhase.SandRollLanding;
            return LeapOfFaithPhase.HeroicRise;
        }

        /// <summary>
        /// Posição mundial exata do herói ao longo do arco balístico, com touchdown suave em <c>AirborneEndNormalized</c>
        /// seguido de rolamento na areia até o repouso final em (EndX, EndY, EndZ).
        /// </summary>
        public static void EvaluatePosition(
            in LeapOfFaithTrajectoryConfig cfg,
            float u,
            out float x,
            out float y,
            out float z)
        {
            float t = Clamp01(u);
            float dxTotal = cfg.EndX - cfg.StartX;
            float dzTotal = cfg.EndZ - cfg.StartZ;
            float flatLen = (float)Math.Sqrt(dxTotal * dxTotal + dzTotal * dzTotal);
            float dirX = flatLen > 1e-4f ? dxTotal / flatLen : -1f;
            float dirZ = flatLen > 1e-4f ? dzTotal / flatLen : 0f;

            float slideDist = Math.Min(cfg.RollSlideMeters, flatLen * 0.35f);
            float touchX = cfg.EndX - dirX * slideDist;
            float touchZ = cfg.EndZ - dirZ * slideDist;

            float airEnd = cfg.AirborneEndNormalized;
            const float pushStart = 0.09f;

            if (t <= pushStart)
            {
                // Preparação curta: avança apenas um passo leve na ponta da prancha sem afundar.
                float p = SmoothStep(0f, pushStart, t);
                x = cfg.StartX + dirX * (0.28f * p);
                z = cfg.StartZ + dirZ * (0.28f * p);
                y = cfg.StartY;
                return;
            }

            if (t <= airEnd)
            {
                float f = Clamp01((t - pushStart) / Math.Max(1e-4f, airEnd - pushStart));
                // Progresso horizontal explosivo no impulso, depois quase constante no mergulho (estilo AC).
                float hEase = Lerp(f, EaseOutCubic(f), 0.32f);
                float launchX = cfg.StartX + dirX * 0.28f;
                float launchZ = cfg.StartZ + dirZ * 0.28f;
                x = Lerp(launchX, touchX, hEase);
                z = Lerp(launchZ, touchZ, hEase);

                // Arco vertical assimétrico: sobe rápido até o ápice em f≈0.28, paira um instante e acelera para baixo.
                const float fApex = 0.28f;
                float peakY = cfg.StartY + cfg.ApexHeightAboveStart;
                if (f <= fApex)
                {
                    float a = f / fApex;
                    // Curva de arremesso vertical: inclinação máxima no salto, derivada zero no ápice.
                    float rise = 1f - (1f - a) * (1f - a);
                    y = Lerp(cfg.StartY, peakY, rise);
                }
                else
                {
                    float d = (f - fApex) / (1f - fApex);
                    // Queda acelerada gravitacional (t^2.15) sem "quicada".
                    float fall = (float)Math.Pow(d, 2.15);
                    y = Lerp(peakY, cfg.EndY, fall);
                }
                return;
            }

            if (t <= SandRollEnd)
            {
                float r = Clamp01((t - airEnd) / Math.Max(1e-4f, SandRollEnd - airEnd));
                // Rolamento na areia com desaceleração quadrática suave até End.
                float slide = 1f - (1f - r) * (1f - r);
                x = Lerp(touchX, cfg.EndX, slide);
                z = Lerp(touchZ, cfg.EndZ, slide);
                y = cfg.EndY;
                return;
            }

            x = cfg.EndX;
            y = cfg.EndY;
            z = cfg.EndZ;
        }

        /// <summary>
        /// Escala temporal cinematográfica suave: leve câmera lenta (0,62x) no ápice do voo de águia,
        /// voltando suavemente a 1,0x antes do mortal e do impacto para manter o pouso visceral.
        /// </summary>
        public static float EvaluateTimeScale(float u)
        {
            float t = Clamp01(u);
            const float slowStart = 0.17f;
            const float slowEnd = 0.50f;
            if (t <= slowStart || t >= slowEnd) return 1.0f;
            float w = (t - slowStart) / (slowEnd - slowStart);
            float bell = (float)Math.Sin(w * Math.PI);
            return Lerp(1.0f, 0.62f, bell * bell);
        }

        /// <summary>
        /// Impulso de FOV durante a aceleração do mergulho (+14° no pico de velocidade, retorno limpo a 0°).
        /// </summary>
        public static float EvaluateFovDelta(float u)
        {
            float t = Clamp01(u);
            if (t <= 0.08f || t >= 0.99f) return 0f;
            if (t <= 0.62f)
                return 14.0f * SmoothStep(0.08f, 0.62f, t);
            return 14.0f * (1f - SmoothStep(0.62f, 0.99f, t));
        }

        /// <summary>
        /// Tremor sutil de câmera apenas no pouso (decai exponencialmente logo após o touchdown).
        /// </summary>
        public static float EvaluateCameraShake(float u, float airborneEnd = 0.72f)
        {
            float t = Clamp01(u);
            if (t < airborneEnd) return 0f;
            float dt = t - airborneEnd;
            if (dt > 0.18f) return 0f;
            return (float)Math.Exp(-dt * 24.0) * 0.24f;
        }

        /// <summary>
        /// Câmera cinematográfica 100% pelo lado aberto do vale (sul/esquerda do salto oeste):
        /// nunca atravessa o maciço rochoso atrás da borda e entrega a mão de volta exatamente atrás do herói.
        /// </summary>
        public static void EvaluateCameraPose(
            in LeapOfFaithTrajectoryConfig cfg,
            float u,
            float heroX, float heroY, float heroZ,
            out float camX, out float camY, out float camZ,
            out float lookX, out float lookY, out float lookZ)
        {
            float t = Clamp01(u);
            float dxTotal = cfg.EndX - cfg.StartX;
            float dzTotal = cfg.EndZ - cfg.StartZ;
            float flatLen = (float)Math.Sqrt(dxTotal * dxTotal + dzTotal * dzTotal);
            float fwdX = flatLen > 1e-4f ? dxTotal / flatLen : -1f;
            float fwdZ = flatLen > 1e-4f ? dzTotal / flatLen : 0f;
            // Vetor lateral apontando para o sul aberto (-Z quando fwd = -X): cross(up, fwd) = (fwdZ, 0, -fwdX)
            float leftX = fwdZ;
            float leftZ = -fwdX;

            // Fase 1 (vertigem no topo): alto atrás-ombro olhando para o abismo
            float backA = 4.6f, sideA = 1.6f, upA = 2.6f;
            // Fase 2 (silhueta icônica do voo de águia): varredura aberta pela lateral sul, levemente abaixo do pico
            float backB = 0.5f, sideB = 6.2f, upB = 0.85f;
            // Fase 3 (pouso + entrega perfeita para a câmera livre atrás do herói)
            float backC = 7.4f, sideC = 0.0f, upC = 3.1f;

            float back, side, up;
            if (t < 0.42f)
            {
                float w = SmoothStep(0.0f, 0.42f, t);
                back = Lerp(backA, backB, w);
                side = Lerp(sideA, sideB, w);
                up = Lerp(upA, upB, w);
            }
            else if (t < 0.72f)
            {
                float w = SmoothStep(0.42f, 0.72f, t);
                back = Lerp(backB, 3.8f, w);
                side = Lerp(sideB, 4.4f, w);
                up = Lerp(upB, 1.35f, w);
            }
            else
            {
                float w = SmoothStep(0.72f, 1.0f, t);
                back = Lerp(3.8f, backC, w);
                side = Lerp(4.4f, sideC, w);
                up = Lerp(1.35f, upC, w);
            }

            camX = heroX - fwdX * back + leftX * side;
            camZ = heroZ - fwdZ * back + leftZ * side;
            camY = Math.Max(cfg.EndY + 0.85f, heroY + up);

            // Ponto de mira: no início mostra o vale à frente; no mergulho crava no peito do herói; no pouso eleva suavemente.
            float ahead = (1f - SmoothStep(0.25f, 0.78f, t)) * 1.15f;
            lookX = heroX + fwdX * ahead;
            lookZ = heroZ + fwdZ * ahead;
            lookY = heroY + Lerp(1.05f, 1.35f, SmoothStep(0.72f, 1.0f, t));
        }

        public static float ResolveLaunchYawDegrees(float startX, float startZ, float endX, float endZ)
        {
            float dx = endX - startX;
            float dz = endZ - startZ;
            if (dx * dx + dz * dz < 1e-6f) return DefaultLaunchYawDegrees;
            float yaw = (float)(Math.Atan2(dx, dz) * (180.0 / Math.PI));
            if (yaw < 0f) yaw += 360f;
            return yaw;
        }

        private static bool IsNonFinite(float v) => float.IsNaN(v) || float.IsInfinity(v);
        private static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
        private static float Lerp(float a, float b, float t) => a + (b - a) * t;
        private static float EaseOutCubic(float t)
        {
            float inv = 1f - t;
            return 1f - inv * inv * inv;
        }
        private static float SmoothStep(float e0, float e1, float x)
        {
            float t = Clamp01((x - e0) / Math.Max(1e-6f, e1 - e0));
            return t * t * (3f - 2f * t);
        }
    }
}
