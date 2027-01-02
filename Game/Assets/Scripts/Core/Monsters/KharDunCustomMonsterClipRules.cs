using System;

namespace PlanetDiscover.Core.Monsters
{
    public enum CustomMonsterClip
    {
        Idle = 0,
        Walk = 1,
        Attack = 2,
        Skill = 3,
        Skill2 = 4,
        Hit = 5,
        Death = 6
    }

    public enum MonsterSkillChoreographyKind
    {
        HopShockwave = 0,   // Sapo Autômato: agacha → salto alto → pancada de onda
        AerialDive = 1,     // Ave Relojoeira: sobe alto → rasante inclinado para frente
        TripleBreath = 2,   // Hidra 3 Cabeças (skill 1): ergue os 3 pescoços → varredura frontal
        ColossalSlam = 3,   // Hidra (skill 2), Golem, Juggernaut: ergue/salta → impacto esmagador no chão
        AcidLunge = 4,      // Planta Carnívora: recua comprimindo caule → chicotada para frente
        StingerBarrage = 5, // Vespa Mecânica: sobe recuando → rajada em 3 pulsos de recuo
        CrystalBreath = 6,  // Dragãozinho de Cristal: sobe abrindo asas e inspirando → mergulha soprando
        SolarBeam = 7,      // Olho Cósmico: levita acelerando o anel → trava rígido no feixe solar
        VoidCleave = 8,     // Cavaleiro Espectral: torção para trás → avanço com corte diagonal
        TailWhip = 9        // Escorpião de Cristal: ergue o corpo e a cauda → chicotada de ferrão
    }

    public enum MonsterSkillVfxDelivery
    {
        ExpandingGroundPulse = 0,
        DirectionalBreathJet = 1,
        ProjectileVolley = 2,
        DashSlashTrail = 3,
        SelfShieldWard = 4
    }

    public struct CustomMonsterClipMix
    {
        public float Idle;
        public float Walk;
        public float Attack;
        public float Skill;
        public float Skill2;
        public float Hit;
        public float Death;
        public float WalkRate;

        public float Get(CustomMonsterClip clip)
        {
            switch (clip)
            {
                case CustomMonsterClip.Idle: return Idle;
                case CustomMonsterClip.Walk: return Walk;
                case CustomMonsterClip.Attack: return Attack;
                case CustomMonsterClip.Skill: return Skill;
                case CustomMonsterClip.Skill2: return Skill2;
                case CustomMonsterClip.Hit: return Hit;
                case CustomMonsterClip.Death: return Death;
                default: return 0f;
            }
        }
    }

    public struct MonsterMotionPose
    {
        public float OffsetY;
        public float OffsetZ;
        public float PitchDeg;
        public float RollDeg;
        public float YawDeg;
        public float ScalePulse;
        public float WingSpreadDeg;
        public float RingSpinMultiplier;
    }

    /// <summary>
    /// Regras puras (zero UnityEngine) de animação, mistura de clipes e coreografia de skills para os
    /// monstros customizados rigados (11 da Fase 1 em Khar-Dûn + compatível com os 6 da Fase 2).
    /// </summary>
    public static class KharDunCustomMonsterClipRules
    {
        public const int ClipCount = 7;

        public const float DefaultAttackDuration = 0.72f;
        public const float DefaultSkillDuration = 1.05f;
        public const float DefaultHitDuration = 0.34f;
        public const float DefaultDeathDuration = 1.25f;

        public const float AttackFadeIn = 0.06f;
        public const float AttackFadeOut = 0.14f;
        public const float SkillFadeIn = 0.08f;
        public const float SkillFadeOut = 0.18f;
        public const float HitFadeIn = 0.03f;
        public const float HitFadeOut = 0.11f;
        public const float DeathFadeIn = 0.10f;

        private const float TwoPi = 6.283185307179586f;

        private static readonly string[] ClipNames =
        {
            "idle", "walk", "attack", "skill", "skill2", "hit", "death"
        };

        public static bool IsLooping(CustomMonsterClip clip) =>
            clip == CustomMonsterClip.Idle || clip == CustomMonsterClip.Walk;

        public static bool ShouldApplyProceduralOverlay(bool usingClips, bool hasActiveClip)
            => !usingClips || !hasActiveClip;

        public static bool HasEffectiveClipForState(
            bool skillActive, bool skillIsSecond, bool attackActive, bool hitActive, float speed,
            bool hasIdle, bool hasWalk, bool hasAttack, bool hasSkill, bool hasSkill2, bool hasHit)
        {
            if (skillActive)
            {
                if (skillIsSecond)
                    return hasSkill2 || hasSkill || hasAttack;
                return hasSkill || hasAttack;
            }
            if (attackActive) return hasAttack;
            if (hitActive) return hasHit || hasIdle || hasWalk;
            if (speed > 0.15f) return hasWalk || hasIdle;
            return hasIdle;
        }

        public static float EvaluateClipSafeBodyOffsetY(string anatomyArchetype, float speed, float time, bool alert)
        {
            string arch = (anatomyArchetype ?? string.Empty).ToLowerInvariant();
            switch (arch)
            {
                case "eye":
                case "hover_bot":
                    return Clamp(0.18f + (float)Math.Sin(time * 2.2f) * 0.10f, 0.06f, 0.30f);
                case "wasp":
                    return Clamp(0.14f + (float)Math.Sin(time * 12f) * 0.06f, 0.06f, 0.24f);
                case "wyvern":
                    return Clamp(0.20f + (float)Math.Sin(time * 3.2f) * 0.08f, 0.08f, 0.30f);
                case "bird":
                    return Clamp(0.08f + (float)Math.Sin(time * 4.5f) * 0.06f, 0.02f, 0.16f);
                default:
                    return 0f;
            }
        }

        public static bool TryParseClipName(string name, out CustomMonsterClip clip)
        {
            clip = CustomMonsterClip.Idle;
            if (string.IsNullOrEmpty(name)) return false;
            if (name.StartsWith("__preview__", StringComparison.Ordinal)) return false;

            int bar = name.LastIndexOf('|');
            string n = (bar >= 0 ? name.Substring(bar + 1) : name).Trim();
            if (n.EndsWith(".001", StringComparison.Ordinal))
                n = n.Substring(0, n.Length - 4).Trim();

            for (int i = 0; i < ClipNames.Length; i++)
            {
                if (string.Equals(n, ClipNames[i], StringComparison.OrdinalIgnoreCase))
                {
                    clip = (CustomMonsterClip)i;
                    return true;
                }
            }

            if (string.Equals(n, "idl", StringComparison.OrdinalIgnoreCase)
                || string.Equals(n, "idle_loop", StringComparison.OrdinalIgnoreCase)
                || n.EndsWith("_idle_loop", StringComparison.OrdinalIgnoreCase))
            {
                clip = CustomMonsterClip.Idle;
                return true;
            }

            if (string.Equals(n, "run", StringComparison.OrdinalIgnoreCase)
                || string.Equals(n, "fly", StringComparison.OrdinalIgnoreCase)
                || string.Equals(n, "wal", StringComparison.OrdinalIgnoreCase)
                || string.Equals(n, "move", StringComparison.OrdinalIgnoreCase))
            {
                clip = CustomMonsterClip.Walk;
                return true;
            }

            if (string.Equals(n, "att", StringComparison.OrdinalIgnoreCase))
            {
                clip = CustomMonsterClip.Attack;
                return true;
            }

            if (string.Equals(n, "ski", StringComparison.OrdinalIgnoreCase))
            {
                clip = CustomMonsterClip.Skill;
                return true;
            }

            if (string.Equals(n, "skill_2", StringComparison.OrdinalIgnoreCase)
                || string.Equals(n, "castmagic", StringComparison.OrdinalIgnoreCase))
            {
                clip = CustomMonsterClip.Skill2;
                return true;
            }

            // Nao mapear "defend" para Hit: este controlador de 7 slots nao possui slot Defend
            // (modelos de 8 clipes usam PlanetaryMonsterAnimRules.TryParseClipName).

            if (string.Equals(n, "dea", StringComparison.OrdinalIgnoreCase))
            {
                clip = CustomMonsterClip.Death;
                return true;
            }

            return false;
        }

        public static MonsterSkillChoreographyKind ResolveChoreography(
            string assetId, string anatomyArchetype, bool isSecondSkill)
        {
            string id = (assetId ?? string.Empty).ToLowerInvariant();
            string arch = (anatomyArchetype ?? string.Empty).ToLowerInvariant();

            if (id.Contains("cavaleiro_espectral")) return MonsterSkillChoreographyKind.VoidCleave;
            if (id.Contains("juggernaut")) return MonsterSkillChoreographyKind.ColossalSlam;
            if (id.Contains("dragao_tres_cabecas") || arch == "hydra3")
                return isSecondSkill ? MonsterSkillChoreographyKind.ColossalSlam : MonsterSkillChoreographyKind.TripleBreath;
            if (id.Contains("dragaozinho") || arch == "wyvern") return MonsterSkillChoreographyKind.CrystalBreath;
            if (id.Contains("sapo") || arch == "frog") return MonsterSkillChoreographyKind.HopShockwave;
            if (id.Contains("garca") || arch == "bird") return MonsterSkillChoreographyKind.AerialDive;
            if (id.Contains("planta") || arch == "plant") return MonsterSkillChoreographyKind.AcidLunge;
            if (id.Contains("golem") || arch == "golem" || arch == "gorilla") return MonsterSkillChoreographyKind.ColossalSlam;
            if (id.Contains("vespa") || arch == "wasp") return MonsterSkillChoreographyKind.StingerBarrage;
            if (id.Contains("olho") || arch == "eye") return MonsterSkillChoreographyKind.SolarBeam;
            if (id.Contains("escorpiao") || arch == "scorpion") return MonsterSkillChoreographyKind.TailWhip;
            if (id.Contains("serpente") || arch == "naga") return MonsterSkillChoreographyKind.AcidLunge;
            if (id.Contains("robo") || arch == "hover_bot") return MonsterSkillChoreographyKind.SolarBeam;
            return isSecondSkill ? MonsterSkillChoreographyKind.ColossalSlam : MonsterSkillChoreographyKind.VoidCleave;
        }

        public static MonsterSkillVfxDelivery ResolveVfxDelivery(MonsterSkillSpec spec)
        {
            if (spec == null) return MonsterSkillVfxDelivery.ExpandingGroundPulse;
            if (string.Equals(spec.StatusEffect, "Shield", StringComparison.OrdinalIgnoreCase))
                return MonsterSkillVfxDelivery.SelfShieldWard;
            return ResolveVfxDelivery(spec.SkillId);
        }

        public static MonsterSkillVfxDelivery ResolveVfxDelivery(string skillId)
        {
            string s = (skillId ?? string.Empty).ToLowerInvariant();
            if (s.Contains("muralha") || s.Contains("couraca") || s.Contains("shield"))
                return MonsterSkillVfxDelivery.SelfShieldWard;
            if (s.Contains("sopro") || s.Contains("cristal_jade") || s.Contains("varredura_laser") || s.Contains("fenda_solar"))
                return MonsterSkillVfxDelivery.DirectionalBreathJet;
            if (s.Contains("enxame") || s.Contains("lanca_veneno") || s.Contains("orbita_arcana"))
                return MonsterSkillVfxDelivery.ProjectileVolley;
            if (s.Contains("rasante") || s.Contains("corte_vazio") || s.Contains("cauda_prisma"))
                return MonsterSkillVfxDelivery.DashSlashTrail;
            // Mordida corpo a corpo (ms_planta_esporo_acido) e impactos radiais usam pulso no chao/alvo
            return MonsterSkillVfxDelivery.ExpandingGroundPulse;
        }

        public static float WalkPlaybackRate(float speedMetersPerSecond, float nominalSpeed)
        {
            if (speedMetersPerSecond <= 0.05f) return 0f;
            float baseSpd = Math.Max(0.8f, nominalSpeed * 0.72f);
            float rate = speedMetersPerSecond / baseSpd;
            if (rate < 0.70f) rate = 0.70f;
            if (rate > 2.25f) rate = 2.25f;
            return rate;
        }

        public static CustomMonsterClipMix EvaluateMix(
            float speed,
            float attackT,
            float skillT,
            float skill2T,
            float hitT,
            float deathT,
            float attackDur = DefaultAttackDuration,
            float skillDur = DefaultSkillDuration,
            float skill2Dur = DefaultSkillDuration,
            float hitDur = DefaultHitDuration,
            float nominalSpeed = 4.6f)
        {
            var m = new CustomMonsterClipMix();
            float rest = 1f;

            float wd = deathT >= 0f ? Clamp01(deathT / DeathFadeIn) : 0f;
            m.Death = wd;
            rest -= wd;

            float s2d = Math.Max(0.2f, skill2Dur);
            float sd = Math.Max(0.2f, skillDur);
            float ad = Math.Max(0.2f, attackDur);
            float hd = Math.Max(0.15f, hitDur);

            bool inSkill2 = skill2T >= 0f && skill2T < s2d;
            float ws2 = inSkill2 ? Envelope(skill2T, s2d, SkillFadeIn, SkillFadeOut) : 0f;

            bool inSkill1 = !inSkill2 && skillT >= 0f && skillT < sd;
            float ws1 = inSkill1 ? Envelope(skillT, sd, SkillFadeIn, SkillFadeOut) : 0f;

            bool inAtk = !inSkill1 && !inSkill2 && attackT >= 0f && attackT < ad;
            float wa = inAtk ? Envelope(attackT, ad, AttackFadeIn, AttackFadeOut) : 0f;

            float wh = hitT >= 0f && hitT < hd ? Envelope(hitT, hd, HitFadeIn, HitFadeOut) : 0f;
            if (inSkill1 || inSkill2) wh *= 0.12f;
            else if (inAtk) wh *= 0.18f;

            m.Hit = Math.Min(rest, wh);
            rest -= m.Hit;

            m.Skill2 = Math.Min(rest, ws2);
            rest -= m.Skill2;

            m.Skill = Math.Min(rest, ws1);
            rest -= m.Skill;

            m.Attack = Math.Min(rest, wa);
            rest -= m.Attack;

            float move01 = Clamp01((speed - 0.12f) / 1.1f);
            m.Walk = rest * move01;
            m.Idle = rest - m.Walk;
            m.WalkRate = WalkPlaybackRate(speed, nominalSpeed);
            return m;
        }

        /// <summary>
        /// Movimento corporal vivo em Idle e Walk por arquétipo anatômico (somado sem acúmulo sobre o clip FBX).
        /// </summary>
        public static MonsterMotionPose EvaluateIdleAndWalkMotion(
            string anatomyArchetype, float speed, float time, bool alert)
        {
            var pose = new MonsterMotionPose { RingSpinMultiplier = 1f };
            string arch = (anatomyArchetype ?? string.Empty).ToLowerInvariant();
            float move01 = Clamp01((speed - 0.15f) / 2.2f);
            float alertMul = alert ? 1.25f : 1.0f;

            if (arch == "wyvern" || arch == "bird" || arch == "wasp")
            {
                float hoverFreq = arch == "wasp" ? 13.5f : (arch == "bird" ? 5.6f : 3.4f);
                float hoverAmp = arch == "wasp" ? 0.14f : (arch == "bird" ? 0.18f : 0.22f);
                float hoverBase = arch == "wasp" ? 0.16f : (arch == "wyvern" ? 0.24f : 0.06f);
                float wave = (float)Math.Sin(time * hoverFreq);
                pose.OffsetY = hoverBase + wave * hoverAmp * (0.65f + 0.55f * move01);
                pose.PitchDeg = (move01 * (arch == "wasp" ? 14f : 10f)) + (float)Math.Sin(time * hoverFreq - 0.6f) * 3.5f;
                pose.RollDeg = (float)Math.Sin(time * (arch == "wasp" ? 3.2f : 2.1f)) * (3.5f + 4.5f * move01);
                pose.WingSpreadDeg = wave * (arch == "wasp" ? 28f : (arch == "bird" ? 22f : 20f)) * (0.75f + 0.45f * move01);
                return pose;
            }

            if (arch == "eye" || arch == "hover_bot")
            {
                pose.OffsetY = 0.20f + (float)Math.Sin(time * 2.4f) * 0.16f;
                pose.PitchDeg = move01 * 12f + (float)Math.Sin(time * 1.4f) * 3.0f;
                pose.RollDeg = (float)Math.Sin(time * 1.7f) * (4.0f + 5.0f * move01);
                pose.ScalePulse = (float)Math.Sin(time * 3.1f) * 0.025f * alertMul;
                pose.RingSpinMultiplier = alert ? 1.8f : 1.0f;
                return pose;
            }

            if (arch == "frog")
            {
                if (move01 > 0.08f)
                {
                    float hopCycle = Repeat01(time * (1.85f + 0.85f * move01));
                    float hopArc = (float)Math.Sin(hopCycle * Math.PI);
                    pose.OffsetY = hopArc * hopArc * 0.42f * move01;
                    pose.PitchDeg = (float)Math.Cos(hopCycle * Math.PI) * -14f * move01;
                    pose.ScalePulse = hopCycle < 0.15f ? -0.04f : (hopCycle > 0.85f ? -0.03f : 0.03f * hopArc);
                }
                else
                {
                    float breath = (float)Math.Sin(time * 2.8f * alertMul);
                    pose.OffsetY = 0f;
                    pose.ScalePulse = breath * 0.025f * alertMul;
                }
                return pose;
            }

            if (arch == "plant")
            {
                float s = (float)Math.Sin(time * (2.2f + 2.5f * move01));
                pose.OffsetY = move01 < 0.05f ? 0f : Math.Abs(s) * 0.09f * move01;
                pose.PitchDeg = move01 * 12f + (float)Math.Sin(time * 3.6f) * 4.5f * alertMul;
                pose.RollDeg = s * (5.0f + 5.5f * move01);
                pose.YawDeg = (float)Math.Cos(time * 1.8f) * 5.0f;
                return pose;
            }

            if (arch == "scorpion")
            {
                float scuttle = (float)Math.Sin(time * (2.4f + 8.5f * move01));
                pose.OffsetY = move01 < 0.05f ? 0f : Math.Abs(scuttle) * 0.05f * move01;
                pose.PitchDeg = (alert ? 4f : 0f) + move01 * 6f;
                pose.RollDeg = scuttle * (1.8f + 5.5f * move01);
                pose.YawDeg = (float)Math.Sin(time * 1.9f) * (alert ? 4.5f : 2.5f);
                return pose;
            }

            if (arch == "hydra3")
            {
                float step = (float)Math.Sin(time * (1.6f + 3.6f * move01));
                pose.OffsetY = move01 < 0.05f ? 0f : (Math.Abs(step) * 0.14f * move01 + (float)Math.Sin(time * 2.1f) * 0.04f);
                pose.PitchDeg = (alert ? -3f : 0f) + move01 * 6f + (float)Math.Sin(time * 1.9f) * 3.0f;
                pose.RollDeg = step * (2.0f + 4.5f * move01);
                pose.YawDeg = (float)Math.Sin(time * 1.25f) * 4.5f;
                return pose;
            }

            // golem / juggernaut / cavaleiro / biped / naga
            bool heavy = arch == "golem" || arch == "gorilla";
            float freq = heavy ? (1.8f + 2.8f * move01) : (2.2f + 4.8f * move01);
            float w = (float)Math.Sin(time * freq);
            pose.OffsetY = move01 < 0.05f ? 0f : (Math.Abs(w) * (heavy ? 0.11f : 0.07f) * move01 + (float)Math.Sin(time * 2.0f) * 0.025f);
            pose.PitchDeg = move01 * (heavy ? 9f : 11f) + (alert ? 3.5f : 0f);
            pose.RollDeg = w * (heavy ? 4.5f : 3.2f) * (0.35f + 0.65f * move01);
            pose.ScalePulse = (float)Math.Sin(time * 2.2f) * 0.015f * alertMul;
            return pose;
        }

        /// <summary>
        /// Coreografia expressiva de ataque básico (windup → bote → recuperação).
        /// </summary>
        public static MonsterMotionPose EvaluateAttackMotion(string anatomyArchetype, float t01)
        {
            float t = Clamp01(t01);
            var pose = new MonsterMotionPose { RingSpinMultiplier = 1f };
            float wind = t < 0.36f ? Smooth01(t / 0.36f) : (1f - Smooth01((t - 0.36f) / 0.18f));
            float strike = t >= 0.32f && t < 0.72f ? (float)Math.Sin(Clamp01((t - 0.32f) / 0.40f) * Math.PI) : 0f;
            string arch = (anatomyArchetype ?? string.Empty).ToLowerInvariant();

            pose.OffsetZ = -0.22f * wind + 0.48f * strike;
            pose.PitchDeg = -14f * wind + 20f * strike;
            pose.OffsetY = (arch == "wyvern" || arch == "bird" || arch == "wasp" || arch == "eye")
                ? (0.28f * wind - 0.10f * strike)
                : (0.14f * strike);
            pose.WingSpreadDeg = 22f * wind - 18f * strike;
            pose.ScalePulse = 0.03f * wind + 0.04f * strike;
            pose.RingSpinMultiplier = 1f + 2.2f * (wind + strike);
            return pose;
        }

        /// <summary>
        /// Coreografia exclusiva de skill por espécie: antecipação nítida (telegraph01: 0..1)
        /// seguida de disparo/impacto explosivo (release01: 0..1).
        /// </summary>
        public static MonsterMotionPose EvaluateSkillMotion(
            MonsterSkillChoreographyKind kind, float telegraph01, float release01)
        {
            var pose = new MonsterMotionPose { RingSpinMultiplier = 1f };
            float tele = Clamp01(telegraph01);
            float rel = Clamp01(release01);
            bool inRelease = rel > 0.0001f;

            // Ease-out suave para carga e curva explosiva de impacto→retorno
            float charge = inRelease ? 0f : Smooth01(tele);
            float burst = inRelease ? (float)Math.Sin(Clamp01(rel / 0.38f) * Math.PI * 0.5f) * (1f - Smooth01(Clamp01((rel - 0.25f) / 0.75f))) : 0f;
            float settle = inRelease ? (1f - Smooth01(rel)) : 0f;
            float pulse = inRelease ? (float)Math.Sin(rel * TwoPi * 2.5f) * (1f - rel) : (float)Math.Sin(tele * TwoPi * 2.0f) * tele;

            switch (kind)
            {
                case MonsterSkillChoreographyKind.HopShockwave:
                    if (!inRelease)
                    {
                        float crouch = Smooth01(Clamp01(tele / 0.55f));
                        float leap = tele > 0.55f ? Smooth01((tele - 0.55f) / 0.45f) : 0f;
                        pose.OffsetY = -0.26f * crouch * (1f - leap) + 0.92f * leap;
                        pose.OffsetZ = -0.14f * crouch + 0.28f * leap;
                        pose.PitchDeg = 16f * crouch * (1f - leap) - 22f * leap;
                        pose.ScalePulse = -0.07f * crouch * (1f - leap) + 0.08f * leap;
                    }
                    else
                    {
                        float slam = Smooth01(Clamp01(rel / 0.22f));
                        pose.OffsetY = (1f - slam) * 0.92f - 0.20f * burst;
                        pose.OffsetZ = 0.28f * settle + 0.18f * burst;
                        pose.PitchDeg = -22f * (1f - slam) + 22f * burst;
                        pose.ScalePulse = -0.08f * burst + 0.03f * pulse;
                    }
                    break;

                case MonsterSkillChoreographyKind.AerialDive:
                    if (!inRelease)
                    {
                        pose.OffsetY = 1.25f * charge;
                        pose.OffsetZ = -0.35f * charge;
                        pose.PitchDeg = -24f * charge;
                        pose.WingSpreadDeg = 32f * charge;
                    }
                    else
                    {
                        float swoop = (float)Math.Sin(Clamp01(rel / 0.52f) * Math.PI);
                        pose.OffsetY = 1.25f * (1f - Smooth01(Clamp01(rel / 0.35f))) - 0.12f * swoop;
                        pose.OffsetZ = -0.35f * (1f - swoop) + 0.95f * swoop;
                        pose.PitchDeg = 36f * swoop;
                        pose.RollDeg = 12f * (float)Math.Sin(rel * Math.PI * 2f) * (1f - rel);
                        pose.WingSpreadDeg = -28f * swoop + 18f * settle;
                    }
                    break;

                case MonsterSkillChoreographyKind.TripleBreath:
                    if (!inRelease)
                    {
                        pose.OffsetY = 0.42f * charge;
                        pose.OffsetZ = -0.32f * charge;
                        pose.PitchDeg = -22f * charge;
                        pose.ScalePulse = 0.06f * charge;
                        pose.YawDeg = pulse * 6f;
                    }
                    else
                    {
                        pose.OffsetY = 0.15f * settle;
                        pose.OffsetZ = 0.52f * burst;
                        pose.PitchDeg = 20f * burst;
                        pose.YawDeg = (float)Math.Sin(rel * TwoPi * 1.4f) * 26f * (1f - rel);
                        pose.ScalePulse = 0.05f * burst;
                    }
                    break;

                case MonsterSkillChoreographyKind.ColossalSlam:
                    if (!inRelease)
                    {
                        pose.OffsetY = 0.85f * charge;
                        pose.OffsetZ = -0.24f * charge;
                        pose.PitchDeg = -24f * charge;
                        pose.ScalePulse = 0.06f * charge;
                    }
                    else
                    {
                        float drop = Smooth01(Clamp01(rel / 0.20f));
                        pose.OffsetY = 0.85f * (1f - drop) - 0.16f * burst;
                        pose.OffsetZ = 0.45f * burst;
                        pose.PitchDeg = -24f * (1f - drop) + 30f * burst;
                        pose.ScalePulse = -0.05f * burst + 0.04f * pulse;
                    }
                    break;

                case MonsterSkillChoreographyKind.AcidLunge:
                    if (!inRelease)
                    {
                        pose.OffsetY = -0.24f * charge;
                        pose.OffsetZ = -0.30f * charge;
                        pose.PitchDeg = -24f * charge;
                        pose.ScalePulse = 0.07f * charge;
                    }
                    else
                    {
                        pose.OffsetY = 0.18f * burst;
                        pose.OffsetZ = 0.72f * burst;
                        pose.PitchDeg = 30f * burst;
                        pose.RollDeg = pulse * 10f;
                        pose.ScalePulse = -0.04f * burst;
                    }
                    break;

                case MonsterSkillChoreographyKind.StingerBarrage:
                    if (!inRelease)
                    {
                        pose.OffsetY = 0.58f * charge;
                        pose.OffsetZ = -0.28f * charge;
                        pose.PitchDeg = -20f * charge;
                        pose.WingSpreadDeg = 34f * charge;
                        pose.RollDeg = pulse * 7f;
                    }
                    else
                    {
                        float recoil = Math.Abs((float)Math.Sin(rel * Math.PI * 3f)) * (1f - rel);
                        pose.OffsetY = 0.52f * settle;
                        pose.OffsetZ = -0.22f * recoil + 0.18f * burst;
                        pose.PitchDeg = 18f * recoil + 10f * burst;
                        pose.WingSpreadDeg = -18f * recoil + 26f * settle;
                    }
                    break;

                case MonsterSkillChoreographyKind.CrystalBreath:
                    if (!inRelease)
                    {
                        pose.OffsetY = 0.62f * charge;
                        pose.OffsetZ = -0.28f * charge;
                        pose.PitchDeg = -24f * charge;
                        pose.WingSpreadDeg = 36f * charge;
                        pose.ScalePulse = 0.08f * charge;
                    }
                    else
                    {
                        pose.OffsetY = 0.45f * settle + 0.10f * burst;
                        pose.OffsetZ = 0.46f * burst - 0.10f * pulse;
                        pose.PitchDeg = 24f * burst;
                        pose.WingSpreadDeg = -32f * burst + 18f * pulse;
                        pose.ScalePulse = 0.05f * pulse;
                    }
                    break;

                case MonsterSkillChoreographyKind.SolarBeam:
                    if (!inRelease)
                    {
                        pose.OffsetY = 0.72f * charge;
                        pose.OffsetZ = -0.18f * charge;
                        pose.PitchDeg = -10f * charge;
                        pose.ScalePulse = 0.11f * charge + 0.03f * pulse;
                        pose.RingSpinMultiplier = 1f + 4.5f * charge;
                    }
                    else
                    {
                        pose.OffsetY = 0.65f * settle;
                        pose.OffsetZ = -0.26f * burst;
                        pose.PitchDeg = 8f * burst;
                        pose.ScalePulse = 0.09f * burst + 0.04f * pulse;
                        pose.RingSpinMultiplier = 1f + 5.5f * settle;
                    }
                    break;

                case MonsterSkillChoreographyKind.VoidCleave:
                    if (!inRelease)
                    {
                        pose.OffsetY = 0.16f * charge;
                        pose.OffsetZ = -0.26f * charge;
                        pose.YawDeg = -40f * charge;
                        pose.PitchDeg = -14f * charge;
                        pose.RollDeg = -12f * charge;
                    }
                    else
                    {
                        pose.OffsetY = 0.12f * burst;
                        pose.OffsetZ = 0.88f * burst;
                        pose.YawDeg = -40f * (1f - Smooth01(Clamp01(rel / 0.25f))) + 56f * burst;
                        pose.PitchDeg = 20f * burst;
                        pose.RollDeg = 16f * burst;
                    }
                    break;

                case MonsterSkillChoreographyKind.TailWhip:
                    if (!inRelease)
                    {
                        pose.OffsetY = 0.18f * charge;
                        pose.OffsetZ = -0.22f * charge;
                        pose.PitchDeg = -28f * charge;
                        pose.ScalePulse = 0.04f * charge;
                    }
                    else
                    {
                        pose.OffsetY = 0.10f * burst;
                        pose.OffsetZ = 0.56f * burst;
                        pose.PitchDeg = 24f * burst;
                        pose.YawDeg = (float)Math.Sin(rel * Math.PI * 2f) * 14f * (1f - rel);
                    }
                    break;
            }

            return pose;
        }

        private static float Envelope(float t, float dur, float fadeIn, float fadeOut)
        {
            float fi = Math.Max(0.01f, fadeIn);
            float fo = Math.Max(0.01f, fadeOut);
            return Clamp01(Math.Min(t / fi, (dur - t) / fo));
        }

        private static float Smooth01(float x)
        {
            float c = Clamp01(x);
            return c * c * (3f - 2f * c);
        }

        private static float Repeat01(float x)
        {
            float r = x - (float)Math.Floor(x);
            return r < 0f ? r + 1f : r;
        }

        private static float Clamp(float v, float min, float max) => v < min ? min : (v > max ? max : v);

        private static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
    }
}
