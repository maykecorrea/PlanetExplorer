using System;

namespace PlanetDiscover.Core.Combat
{
    /// <summary>
    /// Central Única de "Lógica de Combate" (Single Source of Truth) de Planet Discover.
    /// Todas as regras de targeting, auto-aproximação, troca automática de alvo, alcance real,
    /// velocidade de animação de golpe, visibilidade/movimento das criaturas e encerramento de batalha
    /// residem aqui e podem ser editadas ao vivo pela aba "Lógica de Combate" dentro do jogo.
    /// </summary>
    [Serializable]
    public sealed class CombatLogicSettings
    {
        private static CombatLogicSettings _active = CreateDefaults();

        public static CombatLogicSettings Active
        {
            get => _active ?? (_active = CreateDefaults());
            set
            {
                _active = value ?? CreateDefaults();
                OnChanged?.Invoke(_active);
            }
        }

        public static event Action<CombatLogicSettings> OnChanged;

        // ==================== 1. ALVO & FLUXO AUTOMÁTICO (CLICK-TO-ATTACK) ====================
        /// <summary>Ao clicar em um monstro, corre automaticamente até o alcance e inicia ataques normais contínuos.</summary>
        public bool ClickEnemyAutoApproachAndAttack = true;

        /// <summary>Ao matar o monstro atual, trava, corre e continua atacando o próximo monstro vivo automaticamente.</summary>
        public bool AutoTargetNextEnemyOnKill = true;

        /// <summary>Pressionar WASD/Analógico solta imediatamente a perseguição automática para esquiva/posicionamento livre.</summary>
        public bool WasdCancelsAutoApproach = true;

        /// <summary>Se um golpe empurrar ou o monstro recuar para fora do alcance, o herói reaproxima automaticamente.</summary>
        public bool AutoChaseAfterKnockback = true;

        // ==================== 2. ALCANCE, MOBILIDADE & FÍSICA DOS GOLPES ====================
        /// <summary>Alcance lógico melee padrão (1.55 * TileScale 1.60 = ~2.48m visuais reais — zero golpes no ar!).</summary>
        public float MeleeAttackRangeLogical = 1.55f;

        /// <summary>Velocidade de corrida do herói na Arena 360° (m/s lógicos — −50% do original 5,4 m/s).</summary>
        public float HeroCombatMoveSpeed = 2.7f;

        /// <summary>Reserva máxima de MovePoints em combate livre (alta para nunca travar o personagem no meio da arena).</summary>
        public float CombatMaxMovePoints = 60.0f;

        /// <summary>Regeneração de MovePoints por segundo em combate livre.</summary>
        public float CombatMovePointsRegen = 18.0f;

        /// <summary>Empurrão em golpes críticos normais (suave 0.45m para não quebrar o ritmo; Empurrão tático explícito continua 3.5m+).</summary>
        public float CritNormalHitKnockbackMeters = 0.45f;

        /// <summary>Multiplicador de velocidade das animações de normal hit do herói (ritmo tático cadenciado).</summary>
        public float HeroSwingSpeedMultiplier = 0.65f;

        // ==================== 3. CRIATURAS & VISIBILIDADE 3D ====================
        /// <summary>Desativa teleporte instantâneo invisível (substitui por dash/deslocamento visível e rastreável na arena).</summary>
        public bool AllowMonsterInstantTeleport = false;

        /// <summary>Força SkinnedMeshRenderer.updateWhenOffscreen = true e AnimationCullingType.AlwaysAnimate em todos os monstros.</summary>
        public bool ForceMonstersAlwaysVisible = true;

        /// <summary>Tempo (s) que o corpo do monstro permanece visível tocando a animação Death antes de dissolver.</summary>
        public float DeathAnimationHoldSeconds = 1.25f;

        // ==================== 4. FEEDBACK VISUAL & FIM DE COMBATE ====================
        /// <summary>Exibe o anel holográfico 3D no chão sob o monstro atualmente selecionado.</summary>
        public bool ShowTargetGroundRing = true;

        /// <summary>Exibe popups flutuantes de dano, crítico e cura na arena.</summary>
        public bool ShowDamagePopups = true;

        /// <summary>Tempo (s) de respiro cinematográfico após o último monstro cair antes de abrir a Tela de Vitória.</summary>
        public float VictoryBeatSeconds = 1.20f;

        /// <summary>Exibe o modal de Vitória &amp; Despojos (Soberanos, Pó de Cristal, Loots e Super Baú) ao vencer a arena.</summary>
        public bool ShowVictoryLootModal = true;

        public static CombatLogicSettings CreateDefaults() => new CombatLogicSettings();

        public void ResetToDefaults()
        {
            var d = CreateDefaults();
            CopyFrom(d);
            NotifyChanged();
        }

        public void CopyFrom(CombatLogicSettings other)
        {
            if (other == null) return;
            ClickEnemyAutoApproachAndAttack = other.ClickEnemyAutoApproachAndAttack;
            AutoTargetNextEnemyOnKill = other.AutoTargetNextEnemyOnKill;
            WasdCancelsAutoApproach = other.WasdCancelsAutoApproach;
            AutoChaseAfterKnockback = other.AutoChaseAfterKnockback;
            MeleeAttackRangeLogical = Clamp(other.MeleeAttackRangeLogical, 1.15f, 3.20f);
            HeroCombatMoveSpeed = Clamp(other.HeroCombatMoveSpeed, 1.5f, 9.0f);
            CombatMaxMovePoints = Clamp(other.CombatMaxMovePoints, 15f, 200f);
            CombatMovePointsRegen = Clamp(other.CombatMovePointsRegen, 4f, 60f);
            CritNormalHitKnockbackMeters = Clamp(other.CritNormalHitKnockbackMeters, 0f, 3.5f);
            HeroSwingSpeedMultiplier = Clamp(other.HeroSwingSpeedMultiplier, 0.25f, 1.85f);
            AllowMonsterInstantTeleport = other.AllowMonsterInstantTeleport;
            ForceMonstersAlwaysVisible = other.ForceMonstersAlwaysVisible;
            DeathAnimationHoldSeconds = Clamp(other.DeathAnimationHoldSeconds, 0.4f, 3.5f);
            ShowTargetGroundRing = other.ShowTargetGroundRing;
            ShowDamagePopups = other.ShowDamagePopups;
            VictoryBeatSeconds = Clamp(other.VictoryBeatSeconds, 0.2f, 3.0f);
            ShowVictoryLootModal = other.ShowVictoryLootModal;
        }

        public CombatLogicSettings Clone()
        {
            var c = new CombatLogicSettings();
            c.CopyFrom(this);
            return c;
        }

        public static void NotifyChanged()
        {
            OnChanged?.Invoke(Active);
        }

        private static float Clamp(float value, float min, float max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }
    }
}
