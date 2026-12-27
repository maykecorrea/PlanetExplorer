using System;
using System.Collections.Generic;

namespace PlanetDiscover.Presentation
{
    /// <summary>Famílias de animação de arma à distância. DualPistol = "pistola de 2 mãos" (Pistolas Duplas, AttachToBothSides).</summary>
    public enum GunFamily { None = 0, Pistol = 1, Rifle = 2, DualPistol = 3, Bow = 4 }

    /// <summary>
    /// Conjuntos de animação das armas de longo alcance.
    ///
    /// Dois tipos de movimento (pedido do Mayke):
    /// - Exploração (fora de combate): locomoção normal (idle/andar/correr desarmado) com a arma abaixada;
    ///   parado, pistolas usam o idle relaxado do Mayke (Pistol_Idle_Relaxado).
    /// - Combate (combat-ready / postura): guarda de mira da família + locomoção de combate; ao andar/correr a camada de
    ///   parte superior (HeroAnimationController.GunUpperBody) mantém braços/tronco na mira enquanto as pernas andam.
    ///
    /// Três conjuntos de arma de fogo: Rifle, Pistola (1 mão) e Pistolas Duplas ("pistola de 2 mãos").
    /// Clips do Mayke (Mixamo, FBX enviados em 15/12):
    ///   Pistol_Idle_Relaxado      7b40d733…  idle relaxado, arma abaixada (exploração)
    ///   Pistol_Fire               81149646…  pistola 1 mão: levanta, mira à frente, dispara, abaixa
    ///   Pistol_Idle_Combate       81149646…  recorte (quadros 18–30) da pose de mira de 1 mão do Pistol_Fire
    ///   DualPistol_Idle_Combate   2ec945f6…  mira com as duas mãos à frente (duas pistolas)
    ///   Bow_Idle_Combate          d3f7a0ed…  arco em pé na mão esquerda, mão da corda junto ao arco
    ///   Bow_Shoot                 a8a071c6…  puxa a corda, mira e solta ("ATIRANDO FLECHA" do Drive)
    /// </summary>
    public static class GunAnimationRules
    {
        // ===== Slots =====
        public const string PistolRelaxedIdleClip = "Pistol_Idle_Relaxado";
        /// <summary>Idle de combate da PISTOLA de 1 mão (pose de mira de 1 mão do clip do Mayke).</summary>
        public const string PistolCombatIdleClip = "Pistol_Idle_Combate";
        public const string PistolFireClip = "Pistol_Fire";
        /// <summary>Idle relaxado dedicado para Pistolas Duplas (ambas as mãos em guarda baixa simétrica).</summary>
        public const string DualPistolRelaxedIdleClip = "DualPistol_Idle_Relaxado";
        public const string DualPistolCombatIdleClip = "DualPistol_Idle_Combate";
        /// <summary>Disparo rápido alternado Direita→Esquerda exclusivo de Pistolas Duplas.</summary>
        public const string DualPistolFireClip = "DualPistol_Fire";
        public const string RifleCombatIdleClip = "Rifle_Idle_Automatico";
        public const string RifleWalkClip = "Rifle_Walk";
        /// <summary>Correr com rifle mirando → desacelerar → parar em mira (clip inteiro; o estado de parada toca o fim).</summary>
        public const string RifleRunStopClip = "Rifle_Run_Stop";
        public const string RifleFireClip = "Rifle_Fire";
        public const string BowCombatIdleClip = "Bow_Idle_Combate";
        public const string BowShootClip = "Bow_Shoot";

        public const string RifleRelaxedIdleClip = "Rifle_Idle_Espingarda";
        public const string BowRelaxedIdleClip = "Longbow_Locomotion_Pack_standing idle 01";

        // ===== Combos de disparo contínuos de 4 tiros (estilo Jhin): 0 -> 1 -> 2 -> 3 Finisher -> 0 =====
        public const string RifleFireWalkClip = "Rifle_Fire_Walk";
        public static readonly string[] RifleFireClips = new string[] { "Rifle_Fire", "Rifle_Fire_Walk", "WeaponAnim_Rifle_Burst_M", "WeaponAnim_Rifle_Finisher4_M" };
        public static readonly string[] RifleFemaleFireClips = new string[] { "WeaponAnim_Rifle_HipShot_F", "Rifle_Fire_Walk", "WeaponAnim_Rifle_Burst_F", "WeaponAnim_Rifle_Finisher4_F" };
        public static readonly string[] PistolFireClips = new string[] { "Pistol_Fire", "WeaponAnim_Pistol_Snap_M", "WeaponAnim_Pistol_Fan_M", "WeaponAnim_Pistol_Finisher4_M" };
        public static readonly string[] PistolFemaleFireClips = new string[] { "WeaponAnim_Pistol_Draw1_F", "WeaponAnim_Pistol_Snap_F", "WeaponAnim_Pistol_Fan_F", "WeaponAnim_Pistol_Finisher4_F" };
        public static readonly string[] DualPistolFireClips = new string[] { "DualPistol_Fire", "WeaponAnim_DualPistol_Cross_M", "WeaponAnim_DualPistol_Spin_M", "WeaponAnim_DualPistol_Finisher4_M" };
        public static readonly string[] DualPistolFemaleFireClips = new string[] { "DualPistol_Fire", "WeaponAnim_DualPistol_Cross_F", "WeaponAnim_DualPistol_Spin_F", "WeaponAnim_DualPistol_Finisher4_F" };
        public static readonly string[] BowShootClips = new string[] { "Bow_Shoot", "WeaponAnim_Bow_RapidShot_M", "WeaponAnim_Bow_PowerShot_M", "WeaponAnim_Bow_JumpShot4_M" };
        public static readonly string[] BowFemaleShootClips = new string[] { "Bow_Shoot", "WeaponAnim_Bow_RapidShot_F", "WeaponAnim_Bow_PowerShot_F", "WeaponAnim_Bow_JumpShot4_F" };

        /// <summary>Os 4 disparos básicos conectados da família (por gênero); vazio se não for arma à distância.</summary>
        public static IReadOnlyList<string> GetFireComboClips(GunFamily f, bool isFemale)
        {
            switch (f)
            {
                case GunFamily.Rifle: return isFemale ? RifleFemaleFireClips : RifleFireClips;
                case GunFamily.Pistol: return isFemale ? PistolFemaleFireClips : PistolFireClips;
                case GunFamily.DualPistol: return isFemale ? DualPistolFemaleFireClips : DualPistolFireClips;
                case GunFamily.Bow: return isFemale ? BowFemaleShootClips : BowShootClips;
                default: return Array.Empty<string>();
            }
        }

        /// <summary>Disparo do passo visual (cicla 0→1→2→3); null se não for arma à distância.</summary>
        public static string ResolveFireComboClip(GunFamily f, int visualStep, bool isFemale)
        {
            var clips = GetFireComboClips(f, isFemale);
            if (clips.Count == 0) return null;
            int i = visualStep % clips.Count;
            if (i < 0) i += clips.Count;
            return clips[i];
        }

        /// <summary>Fração do "Rifle_Run_Stop" em que a corrida termina e começa a desaceleração (medido: ~quadro 22 de 62).</summary>
        public const float RunStopRunEndNormalized = 0.34f;

        /// <summary>Família pelo modelo e, quando disponíveis, pelo id/nome do item e se há segunda arma na mão esquerda.</summary>
        public static GunFamily FamilyForModelPath(string modelPath, string itemId = null, string itemName = null, bool hasOffhandWeapon = false)
        {
            if (string.IsNullOrWhiteSpace(modelPath) && string.IsNullOrWhiteSpace(itemId) && string.IsNullOrWhiteSpace(itemName))
                return GunFamily.None;
            string p = (modelPath ?? string.Empty).ToLowerInvariant();
            string idn = ((itemId ?? string.Empty) + " " + (itemName ?? string.Empty)).ToLowerInvariant();
            bool dualByItem = idn.Contains("duplas") || idn.Contains("dupla") || idn.Contains("dual") || idn.Contains("gemeas") || idn.Contains("gêmeas");
            bool isPistolText = p.Contains("pistola") || p.Contains("pistol") || idn.Contains("pistol");
            // Pistolas Quânticas Gêmeas / "Pistolas Duplas" (plural) OU 2 pistolas de 1 mão equipadas = DualPistol!
            if (p.Contains("pistolas") || p.Contains("dualpistol") || p.Contains("twin")) return GunFamily.DualPistol;
            if ((dualByItem || hasOffhandWeapon) && isPistolText) return GunFamily.DualPistol;
            if (p.Contains("pistola") || p.Contains("pistol")) return GunFamily.Pistol;
            if (p.Contains("rifle") || p.Contains("engenheiro") || p.Contains("canhao")) return GunFamily.Rifle;
            if (p.Contains("arco") || p.Contains("bow")) return GunFamily.Bow;
            return GunFamily.None;
        }

        /// <summary>
        /// Idle relaxado de arma de fogo: só reaplica/toca quando ainda não está aplicado ou quando o clip do estado parado mudou
        /// (outro sistema reescreveu o idle). Já aplicado e tocando = nada (chamado todo quadro).
        /// </summary>
        public static bool RelaxedIdleNeedsReplay(bool alreadyApplied, bool idleSlotHasClip) => !alreadyApplied || !idleSlotHasClip;

        public static bool IsGun(GunFamily f) => f == GunFamily.Pistol || f == GunFamily.Rifle || f == GunFamily.DualPistol;
        public static bool IsBow(GunFamily f) => f == GunFamily.Bow;
        /// <summary>Usa a camada de mira na parte superior ao andar em combate (armas de fogo e arco).</summary>
        public static bool UsesUpperBodyAimLayer(GunFamily f) => IsGun(f) || IsBow(f);

        /// <summary>Idle de combate (guarda) da família; null se não for arma de fogo/arco.</summary>
        public static string CombatIdleClip(GunFamily f)
        {
            switch (f)
            {
                case GunFamily.Pistol: return PistolCombatIdleClip;
                case GunFamily.DualPistol: return DualPistolCombatIdleClip;
                case GunFamily.Rifle: return RifleCombatIdleClip;
                case GunFamily.Bow: return BowCombatIdleClip;
                default: return null;
            }
        }

        /// <summary>Idle relaxado único por família de arma à distância (exploração); null apenas para GunFamily.None.</summary>
        public static string RelaxedIdleClip(GunFamily f)
        {
            switch (f)
            {
                case GunFamily.Pistol: return PistolRelaxedIdleClip;
                case GunFamily.DualPistol: return DualPistolRelaxedIdleClip;
                case GunFamily.Rifle: return RifleRelaxedIdleClip;
                case GunFamily.Bow: return BowRelaxedIdleClip;
                default: return null;
            }
        }

        /// <summary>Clip de disparo do ataque básico; null se não for arma de fogo.</summary>
        public static string FireClip(GunFamily f)
        {
            switch (f)
            {
                case GunFamily.Pistol: return PistolFireClip;
                case GunFamily.DualPistol: return DualPistolFireClip;
                case GunFamily.Rifle: return RifleFireClip;
                default: return null;
            }
        }

        /// <summary>Clip de locomoção de combate com rifle para o estado; null = mantém o clip atual.</summary>
        public static string RifleCombatLocomotionClip(HeroMotionState state)
        {
            switch (state)
            {
                case HeroMotionState.HeroWalk1:
                case HeroMotionState.Jog:
                    return RifleWalkClip;
                case HeroMotionState.RunForward:
                case HeroMotionState.SprintForward:
                    return RifleWalkClip; // não há ciclo de corrida com rifle: andar com rifle acelerado pela passada medida
                case HeroMotionState.RunStopTransition:
                    return RifleRunStopClip;
                default:
                    return null;
            }
        }

        /// <summary>Estados de locomoção que o rifle troca em combate.</summary>
        public static readonly HeroMotionState[] RifleLocomotionStates =
        {
            HeroMotionState.HeroWalk1, HeroMotionState.Jog, HeroMotionState.RunForward, HeroMotionState.SprintForward,
            HeroMotionState.RunStopTransition
        };
    }
}
