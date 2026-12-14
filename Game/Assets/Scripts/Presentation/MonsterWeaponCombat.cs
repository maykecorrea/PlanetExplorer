using System;
using PlanetDiscover.Core.Monsters;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    public enum MonsterArmedDefendResult
    {
        None = 0,
        Blocked = 1,
        Dodged = 2
    }

    public enum MonsterArmedActionKind
    {
        Combo = 0,
        Skill = 1
    }

    public readonly struct MonsterArmedAction
    {
        public readonly MonsterArmedActionKind Kind;
        public readonly int ComboStep;
        public readonly bool UseLeftHand;
        public readonly MonsterWeaponSkillDef Skill;
        public readonly HeroMotionState Motion;
        public readonly float ImpactSeconds;
        public readonly float DamageMultiplier;
        public readonly Color VfxTint;
        public readonly bool DualStrike;
        /// <summary>Clip explícito (Resources/Animations/Hero) do golpe; vazio = usa o clip do HeroMotionState.</summary>
        public readonly string ClipName;

        public MonsterArmedAction(MonsterArmedActionKind kind, int comboStep, bool useLeft, MonsterWeaponSkillDef skill,
            HeroMotionState motion, float impact, float dmgMul, Color tint, bool dual, string clipName = null)
        {
            ClipName = clipName;
            Kind = kind;
            ComboStep = comboStep;
            UseLeftHand = useLeft;
            Skill = skill;
            Motion = motion;
            ImpactSeconds = impact;
            DamageMultiplier = dmgMul;
            VfxTint = tint;
            DualStrike = dual;
        }
    }

    /// <summary>
    /// Cérebro de combate da arma: combo de 3 golpes, defesa, esquiva e skills com cooldown.
    /// Sem alocação no tick quente (estado no componente).
    /// </summary>
    public sealed class MonsterWeaponCombat : MonoBehaviour
    {
        public MonsterWeaponRig Rig { get; private set; }
        public MonsterWeaponDef Weapon { get; private set; }

        private int _combo;
        private float[] _skillCd;
        private float _defendLock;
        private readonly System.Random _rng = new System.Random();

        public static MonsterWeaponCombat Bind(GameObject go, MonsterWeaponRig rig)
        {
            if (go == null || rig == null || rig.Weapon == null) return null;
            var c = go.GetComponent<MonsterWeaponCombat>() ?? go.AddComponent<MonsterWeaponCombat>();
            c.Rig = rig;
            c.Weapon = rig.Weapon;
            int n = rig.Weapon.Skills != null ? rig.Weapon.Skills.Length : 0;
            c._skillCd = n > 0 ? new float[n] : Array.Empty<float>();
            c._combo = 0;
            c._defendLock = 0f;
            return c;
        }

        public void Tick(float dt)
        {
            if (_skillCd == null) return;
            for (int i = 0; i < _skillCd.Length; i++)
                _skillCd[i] = Mathf.Max(0f, _skillCd[i] - dt);
            _defendLock = Mathf.Max(0f, _defendLock - dt);
        }

        public float AttackInterval => Weapon != null ? Weapon.AttackIntervalSeconds : 2.1f;
        public float AttackRange => Weapon != null ? Weapon.AttackRangeMeters : 2.75f;

        public MonsterArmedAction NextAttack(float distanceToTarget)
        {
            // Skill pronta e alvo no alcance da skill: 30% de chance (ou 100% se a distância pede a skill de linha).
            int skillIx = PickReadySkill(distanceToTarget);
            if (skillIx >= 0)
            {
                var sk = Weapon.Skills[skillIx];
                _skillCd[skillIx] = sk.CooldownSeconds;
                _combo = 0;
                Color tint = ParseHex(sk.VfxTintHex, new Color(0.5f, 0.85f, 1f));
                return new MonsterArmedAction(MonsterArmedActionKind.Skill, 0, false, sk, MotionForSkill(sk),
                    sk.TelegraphSeconds, sk.DamageMultiplier, tint, Weapon.Hold == MonsterWeaponHold.DualWield, ClipForSkill(sk));
            }

            int step = _combo;
            _combo = (_combo + 1) % 3;
            bool left = Weapon.Hold == MonsterWeaponHold.DualWield && (step % 2) == 1;
            bool dual = Weapon.Hold == MonsterWeaponHold.DualWield && step == 2;
            var motion = step == 0 ? HeroMotionState.StrikeObject
                : step == 1 ? HeroMotionState.MeleeDownwardAttack
                : HeroMotionState.CriticalStepBackAttack;
            float mul = step == 2 ? 1.35f : (step == 1 ? 1.10f : 1f);
            // Dez/2026 (t669u): golpes novos (sem chute/passo atrás): corte, golpe por cima, varrida pesada de finalização.
            string clip = step == 0 ? EnemyClipMotionExtras.StrikeSword
                : step == 1 ? EnemyClipMotionExtras.StrikeOverhead
                : EnemyClipMotionExtras.StrikeBlunt;
            return new MonsterArmedAction(MonsterArmedActionKind.Combo, step, left, null, motion, 0.42f, mul,
                DefaultTint(), dual, clip);
        }

        public MonsterArmedDefendResult TryDefendOrDodge()
        {
            if (Weapon == null || _defendLock > 0f) return MonsterArmedDefendResult.None;
            float roll = (float)_rng.NextDouble();
            if (roll < Weapon.DodgeChance)
            {
                _defendLock = 0.85f;
                return MonsterArmedDefendResult.Dodged;
            }
            if (roll < Weapon.DodgeChance + Weapon.BlockChance)
            {
                _defendLock = 0.55f;
                return MonsterArmedDefendResult.Blocked;
            }
            return MonsterArmedDefendResult.None;
        }

        public void PlayDefendMotion(MonsterArmedDefendResult result, HeroAnimationController anim)
        {
            if (anim == null) return;
            if (result == MonsterArmedDefendResult.Dodged)
                anim.TriggerActionAnimation(HeroMotionState.ArcherSpecialDodge, 0.55f);
            else if (result == MonsterArmedDefendResult.Blocked)
                anim.TriggerActionAnimation(HeroMotionState.BlockIdle, 0.45f);
        }

        private int PickReadySkill(float distance)
        {
            if (Weapon?.Skills == null || _skillCd == null) return -1;
            int best = -1;
            for (int i = 0; i < Weapon.Skills.Length; i++)
            {
                if (_skillCd[i] > 0f) continue;
                var sk = Weapon.Skills[i];
                if (distance > sk.RangeMeters + 0.4f) continue;
                // Skills de linha preferem um pouco mais de distância
                bool prefer = sk.TelegraphKind == "line" && distance > 1.8f;
                if (prefer) return i;
                if (best < 0) best = i;
            }
            if (best >= 0 && _rng.NextDouble() < 0.30)
                return best;
            return -1;
        }

        private static HeroMotionState MotionForSkill(MonsterWeaponSkillDef sk)
        {
            if (sk == null) return HeroMotionState.MagicCast1;
            if (sk.TelegraphKind == "circle" || sk.TelegraphKind == "ring") return HeroMotionState.MagicCast1;
            if (sk.TelegraphKind == "cross") return HeroMotionState.CapoeiraStrike;
            return HeroMotionState.MonkClassStrike;
        }

        /// <summary>Skills de linha/cruz (antes chute do monge/capoeira): golpe de duas mãos. Círculo/anel segue o cast.</summary>
        public static string ClipForSkill(MonsterWeaponSkillDef sk)
        {
            if (sk == null || sk.TelegraphKind == "circle" || sk.TelegraphKind == "ring") return null;
            return EnemyClipMotionExtras.SkillTwoHand;
        }

        public Color DefaultTint()
        {
            if (Weapon?.Skills != null && Weapon.Skills.Length > 0)
                return ParseHex(Weapon.Skills[0].VfxTintHex, new Color(0.6f, 0.9f, 1f));
            return new Color(0.6f, 0.9f, 1f);
        }

        public static Color ParseHex(string hex, Color fallback)
        {
            if (string.IsNullOrEmpty(hex) || hex.Length < 6) return fallback;
            if (ColorUtility.TryParseHtmlString("#" + hex.TrimStart('#'), out var c)) return c;
            return fallback;
        }
    }
}
