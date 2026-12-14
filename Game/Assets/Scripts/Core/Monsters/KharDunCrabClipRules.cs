using System;

namespace PlanetDiscover.Core.Monsters
{
    /// <summary>Clipes do FBX rigado do caranguejo comum (monster_devorador_crosta).</summary>
    public enum CrabClip
    {
        Idle = 0,
        Walk = 1,
        Attack = 2,
        Hit = 3,
        Death = 4
    }

    /// <summary>Peso de cada clipe num quadro + velocidade do passo e giro de lado do corpo.</summary>
    public struct CrabClipMix
    {
        public float Idle, Walk, Attack, Hit, Death;
        /// <summary>Velocidade de reprodução do walk (1 = 1,0 m/s de pé de apoio em escala 1).</summary>
        public float WalkRate;
        /// <summary>Giro (graus, Y local do visual) que o corpo deve buscar: anda DE LADO (-90) e encara o alvo (0) no bote.</summary>
        public float SideYawTargetDeg;

        public float Get(CrabClip c)
        {
            switch (c)
            {
                case CrabClip.Idle: return Idle;
                case CrabClip.Walk: return Walk;
                case CrabClip.Attack: return Attack;
                case CrabClip.Hit: return Hit;
                default: return Death;
            }
        }

        public float Sum => Idle + Walk + Attack + Hit + Death;
    }

    /// <summary>
    /// Regras puras (sem Unity) da ligação dos clipes do caranguejo rigado:
    /// nome do take → estado, duração de cada clipe, impacto do bote em 0,45 s, mistura por velocidade e
    /// one-shots (ataque, hit, morte), velocidade do passo casada com a velocidade real da IA e o giro de lado.
    /// Sem clipes, o KharDunCrabCreatureAnimator cai na pose procedural de KharDunCrabRules.
    /// </summary>
    public static class KharDunCrabClipRules
    {
        public const int ClipCount = 5;
        public static readonly string[] ClipNames = { "idle", "walk", "attack", "hit", "death" };

        // Duração dos clipes exportados do Blender (60 fps)
        public const float IdleClipSeconds = 2.0f;
        public const float WalkClipSeconds = 0.40f;
        public const float AttackClipSeconds = 0.80f;   // = KharDunCrabRules.AttackTotalSeconds
        public const float HitClipSeconds = 0.40f;
        public const float DeathClipSeconds = 1.50f;

        /// <summary>Frame do impacto da pinçada (60 fps): 27 = 0,45 s (= EnemyImpactSeconds do combate).</summary>
        public const int AttackImpactFrame = 27;
        public const float ClipFps = 60f;
        public const float AttackImpactSeconds = AttackImpactFrame / ClipFps;
        public const string ImpactEventName = "Impact";

        /// <summary>
        /// Velocidade (unidades do modelo/s) do pé de apoio no clipe walk (in-place) a 1x: medida nos ossos
        /// L1..L3/R1..R3 do FBX no Blender (~0,85 u/s durante a fase de apoio no chão; ciclo de 0,40 s).
        /// </summary>
        public const float WalkStrideUnitsPerSecond = 0.85f;
        public const float MinWalkRate = 0.35f;
        /// <summary>Teto do walk: acima disso o passo vira borrão. Na escala das cenas (1,548) cobre até ~3,95 m/s sem patinar.</summary>
        public const float MaxWalkRate = 3.0f;

        /// <summary>Andando, o corpo gira para que o lado do caranguejo aponte para onde a IA anda.</summary>
        public const float SideWalkYawDeg = -90f;

        /// <summary>Giro no lugar (graus/s): acima deste limiar, as pernas dão passos suaves para girar o corpo sem deslizar congeladas.</summary>
        public const float TurnInPlaceStartDegPerSec = 25f;
        public const float TurnInPlaceFullDegPerSec = 150f;
        public const float TurnInPlaceMaxWalkWeight = 0.70f;
        public const float TurnInPlaceFootRadiusUnits = 0.72f;
        public const float TurnInPlaceMaxWalkRate = 1.35f;

        // Transições
        public const float AttackFadeIn = 0.06f, AttackFadeOut = 0.14f;
        public const float HitFadeIn = 0.03f, HitFadeOut = 0.12f;
        public const float DeathFadeIn = 0.08f;
        public const float WalkStartSpeed = 0.15f, WalkFullSpeed = 0.9f;

        public static float ClipSeconds(CrabClip c)
        {
            switch (c)
            {
                case CrabClip.Idle: return IdleClipSeconds;
                case CrabClip.Walk: return WalkClipSeconds;
                case CrabClip.Attack: return AttackClipSeconds;
                case CrabClip.Hit: return HitClipSeconds;
                default: return DeathClipSeconds;
            }
        }

        public static bool IsLooping(CrabClip c) => c == CrabClip.Idle || c == CrabClip.Walk;

        public static string ClipName(CrabClip c) => ClipNames[(int)c];

        /// <summary>
        /// Nome do clipe/take → estado. Aceita "walk", "Walk" e o take do FBX ("monster_devorador_crosta|walk");
        /// recusa as prévias do Editor ("__preview__…") e nomes desconhecidos.
        /// </summary>
        public static bool TryParseClipName(string name, out CrabClip clip)
        {
            clip = CrabClip.Idle;
            if (string.IsNullOrEmpty(name)) return false;
            if (name.StartsWith("__preview__", StringComparison.Ordinal)) return false;
            int bar = name.LastIndexOf('|');
            string n = (bar >= 0 ? name.Substring(bar + 1) : name).Trim();
            for (int i = 0; i < ClipNames.Length; i++)
            {
                if (string.Equals(n, ClipNames[i], StringComparison.OrdinalIgnoreCase)) { clip = (CrabClip)i; return true; }
            }
            return false;
        }

        /// <summary>Velocidade do clipe walk para o pé não escorregar: velocidade real (m/s) ÷ passada × escala do visual.</summary>
        public static float WalkPlaybackRate(float speedMetersPerSecond, float visualScale)
        {
            float s = Math.Max(0.05f, visualScale);
            float rate = speedMetersPerSecond / (WalkStrideUnitsPerSecond * s);
            if (rate < MinWalkRate) rate = MinWalkRate;
            if (rate > MaxWalkRate) rate = MaxWalkRate;
            return rate;
        }

        /// <summary>
        /// Mistura do quadro. speed = m/s real; attackT/hitT/deathT = segundos desde o início do clipe (negativo = inativo).
        /// Morte domina tudo; hit é reação por cima (metade do peso durante o bote, que não é cancelado);
        /// o bote fica com peso 1 do fim da entrada até o recuo, cobrindo o impacto em 0,45 s.
        /// </summary>
        public static CrabClipMix EvaluateMix(float speed, float attackT, float hitT, float deathT, float visualScale)
        {
            var m = new CrabClipMix();
            float rest = 1f;

            float wd = deathT >= 0f ? Clamp01(deathT / DeathFadeIn) : 0f;
            m.Death = wd; rest -= wd;

            bool attacking = attackT >= 0f && attackT < AttackClipSeconds;
            float wa = attacking ? Math.Min(1f, Math.Min(attackT / AttackFadeIn, (AttackClipSeconds - attackT) / AttackFadeOut)) : 0f;
            float wh = hitT >= 0f && hitT < HitClipSeconds ? Math.Min(1f, Math.Min(hitT / HitFadeIn, (HitClipSeconds - hitT) / HitFadeOut)) : 0f;
            if (attacking) wh *= 0.5f;

            float h = Clamp01(wh) * rest; m.Hit = h; rest -= h;
            float a = Clamp01(wa) * rest; m.Attack = a; rest -= a;

            float walkW = SmoothStep(WalkStartSpeed, WalkFullSpeed, speed);
            m.Walk = walkW * rest;
            m.Idle = rest - m.Walk;
            m.WalkRate = WalkPlaybackRate(speed, visualScale);

            bool oneShot = deathT >= 0f || attacking || (hitT >= 0f && hitT < HitClipSeconds);
            m.SideYawTargetDeg = oneShot ? 0f : SideWalkYawDeg * walkW;
            return m;
        }

        // ===== CombatIdle (alerta) do caranguejo: o rig não tem clipe de combat idle; é montado por mistura =====
        /// <summary>Peso máximo do quadro de antecipação do bote (pinças erguidas, corpo empinado) por cima do idle.</summary>
        public const float CombatIdlePoseWeight = 0.6f;
        /// <summary>Quadro (s) do clipe attack usado como pose de guarda: meio da antecipação (antes do bote).</summary>
        public const float CombatIdleHoldSeconds = 0.24f;
        /// <summary>Balanço leve das pinças (abre/fecha) em volta da pose de guarda.</summary>
        public const float CombatIdleFlexSeconds = 0.05f;
        public const float CombatIdleFlexHz = 0.9f;
        /// <summary>Entrada/saída suave do alerta (1/s).</summary>
        public const float CombatAlertBlendRate = 5f;

        /// <summary>Tempo do clipe attack segurado na guarda (oscila entre ~0,19 e ~0,29 s: pinças "respirando").</summary>
        public static float CombatIdleHoldTime(float clock) =>
            CombatIdleHoldSeconds + CombatIdleFlexSeconds * (float)Math.Sin(clock * 2.0 * Math.PI * CombatIdleFlexHz);

        /// <summary>
        /// Mistura com o alerta (0..1): parte do peso do IDLE vira o quadro de guarda do clipe attack (pinças levantadas).
        /// Só sai do idle (nunca do walk: o pé não patina) e some durante bote/hit/morte.
        /// O SideYawTargetDeg permanece contínuo com walkW (0° parado encarando o alvo → −90° andando de lado, sem degrau em 0,9 m/s).
        /// </summary>
        public static CrabClipMix EvaluateMixWithAlert(float speed, float attackT, float hitT, float deathT, float visualScale, float alert,
            out bool holdGuardPose)
        {
            var m = EvaluateMix(speed, attackT, hitT, deathT, visualScale);
            holdGuardPose = false;
            bool busy = deathT >= 0f || (attackT >= 0f && attackT < AttackClipSeconds) || (hitT >= 0f && hitT < HitClipSeconds);
            float a = Clamp01(alert);
            if (busy || a <= 0f || m.Idle <= 0f) return m;
            float g = m.Idle * CombatIdlePoseWeight * a;
            m.Idle -= g;
            m.Attack += g;
            holdGuardPose = true;
            return m;
        }

        /// <summary>
        /// Quando o caranguejo gira no lugar (virando para o herói, olhando na patrulha ou alinhando de lado → frente ao parar),
        /// aciona passos suaves nas 8 pernas a partir do peso disponível de Idle — evitando girar "congelado no gelo".
        /// Nunca altera SideYawTargetDeg (zero realimentação) e não atua durante bote/hit/morte.
        /// </summary>
        public static CrabClipMix ApplyTurnInPlaceWalk(CrabClipMix mix, float bodyTurnDegPerSec, float visualScale, bool oneShot)
        {
            if (oneShot || bodyTurnDegPerSec <= TurnInPlaceStartDegPerSec || mix.Idle <= 1e-4f) return mix;
            float turnWeight = SmoothStep(TurnInPlaceStartDegPerSec, TurnInPlaceFullDegPerSec, bodyTurnDegPerSec) * TurnInPlaceMaxWalkWeight;
            float add = turnWeight - mix.Walk;
            if (add > 0f)
            {
                if (add > mix.Idle) add = mix.Idle;
                mix.Walk += add;
                mix.Idle -= add;
            }
            float s = Math.Max(0.3f, visualScale);
            float turnArcSpeed = bodyTurnDegPerSec * (float)(Math.PI / 180.0) * TurnInPlaceFootRadiusUnits * s;
            float turnRate = WalkPlaybackRate(turnArcSpeed, s);
            if (turnRate > TurnInPlaceMaxWalkRate) turnRate = TurnInPlaceMaxWalkRate;
            if (turnRate > mix.WalkRate) mix.WalkRate = turnRate;
            return mix;
        }

        /// <summary>Tempo do clipe one-shot (para no último quadro: a morte termina parada).</summary>
        public static float OneShotTime(CrabClip c, float t)
        {
            if (t < 0f) return 0f;
            float len = ClipSeconds(c);
            return t > len ? len : t;
        }

        /// <summary>O impacto do bote cai entre t0 (exclusivo) e t1 (inclusivo)?</summary>
        public static bool CrossesImpact(float t0, float t1) => t0 < AttackImpactSeconds && t1 >= AttackImpactSeconds;

        /// <summary>Normaliza qualquer ângulo em graus para (−180, 180].</summary>
        public static float NormalizeAngle180(float deg)
        {
            float a = deg % 360f;
            if (a > 180f) a -= 360f;
            else if (a <= -180f) a += 360f;
            return a;
        }

        /// <summary>Retorna o equivalente de <paramref name="targetDeg"/> (mod 360°) mais próximo de <paramref name="referenceDeg"/> (menor arco ≤ 180°).</summary>
        public static float WrapNear(float targetDeg, float referenceDeg)
        {
            float t = targetDeg;
            while (t - referenceDeg > 180f) t -= 360f;
            while (t - referenceDeg < -180f) t += 360f;
            return t;
        }

        /// <summary>
        /// Giro de lado somado à direção REAL do passo (graus, relativo ao rosto): andando de ré ou empurrado de lado
        /// o flanco que lidera o clipe walk aponta para onde o corpo vai. Normaliza antes da mistura por walkW e escolhe
        /// sempre o ângulo equivalente mais próximo de currentYaw (inclusive ao voltar para 0°, sem nunca dar volta inteira).
        /// </summary>
        public static float SideYawForMove(float sideYawTarget, float moveAngleLocalDeg, float currentYaw)
        {
            if (Math.Abs(sideYawTarget) < 1e-3f) return WrapNear(0f, currentYaw); // parado/bote: encara o alvo pelo menor giro
            float walkW = Clamp01(Math.Abs(sideYawTarget / SideWalkYawDeg));
            float fullSide = NormalizeAngle180(SideWalkYawDeg + moveAngleLocalDeg);
            float rawTarget = fullSide * walkW;
            return WrapNear(rawTarget, currentYaw);
        }

        public static float SmoothYaw(float current, float target, float dt, float sharpness = 10f)
        {
            if (dt <= 0f) return current;
            float k = 1f - (float)Math.Exp(-sharpness * dt);
            return current + (target - current) * k;
        }

        private static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);

        private static float SmoothStep(float e0, float e1, float x)
        {
            float t = Clamp01((x - e0) / (e1 - e0));
            return t * t * (3f - 2f * t);
        }
    }
}
