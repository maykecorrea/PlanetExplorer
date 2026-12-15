using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Regras puras da postura de combate do herói em campo (idle de guarda enquanto luta, idle normal fora do combate).
    /// O clip de guarda padrão (<see cref="GuardClipName"/>) vem da pasta de animações do Mayke ("IDLE DE POSTURA DE COMBATE
    /// QUANDO ESTIVER EM LUTA", Mixamo Humanoid). Armas com guarda própria (espada+escudo, 2 mãos, arco/rifle) mantêm o
    /// CombatIdleClip do preset da arma; as demais usam a guarda padrão.
    /// </summary>
    public static class HeroCombatReadyRules
    {
        public const string GuardClipName = "Idle_Combate_Guarda";
        /// <summary>Segundos que a guarda continua depois do último sinal de combate (alvo, golpe, dano, inimigo agressivo perto).</summary>
        public const float LingerSeconds = 4f;
        /// <summary>Raio (m) em que um inimigo perseguindo/atacando já põe o herói em guarda.</summary>
        public const float AggroSenseMeters = 12f;
        public const float BlendInSeconds = 0.28f;
        public const float BlendOutSeconds = 0.35f;

        /// <summary>Herói em combate: enquanto o temporizador de permanência (<see cref="Step"/>) ainda não zerou.
        /// Ao contrário do combate engajado de raio curto, sobrevive a abrir inventário/ficha (inimigos agressivos por perto,
        /// dano recebido ou golpe recente renovam o sinal) e some ~<see cref="LingerSeconds"/> s depois da luta.</summary>
        public static bool IsInCombat(float lingerTimer) => lingerTimer > 0f;

        /// <summary>Avança o temporizador de permanência; devolve true enquanto o herói deve estar em guarda.</summary>
        public static bool Step(bool combatSignal, ref float lingerTimer, float dt)
        {
            if (combatSignal) lingerTimer = LingerSeconds;
            else lingerTimer = Mathf.Max(0f, lingerTimer - Mathf.Max(0f, dt));
            return IsInCombat(lingerTimer);
        }

        // Toda arma usa a guarda do próprio preset: na guarda de boxe (Idle_Combate_Guarda) a lâmina/cajado de 1 mão,
        // dupla, haste e relíquia atravessavam a cabeça (auditoria de grip). Só desarmado/punho usa a guarda de boxe.
        public static bool UsesWeaponOwnGuard(WeaponMotionStyle style) =>
            style != WeaponMotionStyle.UnarmedOrFist;

        /// <summary>Nome (Resources/Animations/Hero) do idle de guarda para o estilo de arma; sempre não vazio.</summary>
        public static string ResolveClipName(WeaponMotionStyle style, string presetCombatIdleClip) =>
            UsesWeaponOwnGuard(style) && !string.IsNullOrEmpty(presetCombatIdleClip) ? presetCombatIdleClip : GuardClipName;
    }
}
