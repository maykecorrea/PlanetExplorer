using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Items;

namespace PlanetDiscover.Core.Combat
{
    public enum CastMovementMode
    {
        Full = 0,
        SlowWalk35 = 1,
        Rooted = 2,
        SuperArmorRooted = 3
    }

    public enum CastStatePhase
    {
        Idle = 0,
        Channeling = 1,
        Releasing = 2,
        Interrupted = 3,
        Completed = 4
    }

    public sealed class SkillCastSpec
    {
        public string SkillId = "";
        public float BaseCastSeconds;
        public CastMovementMode MovementMode = CastMovementMode.Full;
        public bool CancelOnMove;
        public bool InterruptibleByHardCc = true;
        public float PushbackPerHitSeconds = 0.15f;
        public int MaxPushbacks = 2;
        public string CastAnimationSchool = "";

        public SkillCastSpec Clone(string overrideSkillId = null)
        {
            return new SkillCastSpec
            {
                SkillId = overrideSkillId ?? (SkillId ?? ""),
                BaseCastSeconds = BaseCastSeconds,
                MovementMode = MovementMode,
                CancelOnMove = CancelOnMove,
                InterruptibleByHardCc = InterruptibleByHardCc,
                PushbackPerHitSeconds = PushbackPerHitSeconds,
                MaxPushbacks = MaxPushbacks,
                CastAnimationSchool = CastAnimationSchool ?? ""
            };
        }
    }

    public sealed class ActiveCastState
    {
        public SkillCastSpec Spec;
        public string SkillId = "";
        public CastStatePhase Phase = CastStatePhase.Idle;
        public float TotalCastSeconds;
        public float ElapsedSeconds;
        public float ReleaseDurationSeconds;
        public float ReleaseElapsedSeconds;
        public int PushbacksApplied;
        public float TotalPushbackAppliedSeconds;
        public string CancelReason = "";
        public bool ResourcesCommitted;

        public bool IsActive => Phase == CastStatePhase.Channeling || Phase == CastStatePhase.Releasing;
        public bool ShouldDeductResources => Phase == CastStatePhase.Completed && !ResourcesCommitted;

        public float RemainingSeconds
        {
            get
            {
                if (Phase == CastStatePhase.Channeling)
                {
                    double total = (double)SkillCastRules.SanitizeNonNegative(TotalCastSeconds);
                    double elapsed = (double)SkillCastRules.SanitizeNonNegative(ElapsedSeconds);
                    double diff = total - elapsed;
                    if (diff <= 0.0 || double.IsNaN(diff)) return 0f;
                    return diff >= (double)float.MaxValue ? float.MaxValue : (float)diff;
                }
                if (Phase == CastStatePhase.Releasing)
                {
                    double relDur = (double)SkillCastRules.SanitizeNonNegative(ReleaseDurationSeconds);
                    double relElap = (double)SkillCastRules.SanitizeNonNegative(ReleaseElapsedSeconds);
                    double diff = relDur - relElap;
                    if (diff <= 0.0 || double.IsNaN(diff)) return 0f;
                    return diff >= (double)float.MaxValue ? float.MaxValue : (float)diff;
                }
                return 0f;
            }
        }

        public float Progress01
        {
            get
            {
                if (Phase == CastStatePhase.Completed || Phase == CastStatePhase.Releasing)
                    return 1f;
                if (Phase != CastStatePhase.Channeling)
                    return 0f;
                double total = (double)SkillCastRules.SanitizeNonNegative(TotalCastSeconds);
                if (total <= 0.0001)
                    return 1f;
                double elapsed = (double)SkillCastRules.SanitizeNonNegative(ElapsedSeconds);
                double ratio = elapsed / total;
                if (double.IsNaN(ratio) || double.IsInfinity(ratio))
                    return 0f;
                return (float)Math.Max(0.0, Math.Min(1.0, ratio));
            }
        }
    }

    public sealed class PhysicsDefyingSpellSpec
    {
        public string SkillId = "";
        public string OwnerClassId = "";
        public float BaseCastSeconds;
        public string RecommendedVfxArchetype = "";
        public string CastAnimationSchool = "";
        public float PrimaryRadiusMeters;
        public float SecondaryRangeMeters;
        public float LiftHeightMeters;
        public float ApexHoldSeconds;
        public float DurationSeconds;
        public float TimeDilationScale = 1.0f;
        public float EchoDamageRatio;
        public float AllyHealMaxHpFraction;
        public float ChainFalloffPerJump;
        public int MultiHitCount = 1;
        public bool GuaranteesBackCrit;
        public bool ClampsPullToWalkableBounds;
        public bool RestoresGroundOnFinish;
        public StatusEffectType PrimaryStatus = StatusEffectType.None;
        public StatusEffectType SecondaryStatus = StatusEffectType.None;
        public string PhysicsPrinciplePt = "";

        public PhysicsDefyingSpellSpec Clone()
        {
            return new PhysicsDefyingSpellSpec
            {
                SkillId = SkillId ?? "",
                OwnerClassId = OwnerClassId ?? "",
                BaseCastSeconds = BaseCastSeconds,
                RecommendedVfxArchetype = RecommendedVfxArchetype ?? "",
                CastAnimationSchool = CastAnimationSchool ?? "",
                PrimaryRadiusMeters = PrimaryRadiusMeters,
                SecondaryRangeMeters = SecondaryRangeMeters,
                LiftHeightMeters = LiftHeightMeters,
                ApexHoldSeconds = ApexHoldSeconds,
                DurationSeconds = DurationSeconds,
                TimeDilationScale = TimeDilationScale,
                EchoDamageRatio = EchoDamageRatio,
                AllyHealMaxHpFraction = AllyHealMaxHpFraction,
                ChainFalloffPerJump = ChainFalloffPerJump,
                MultiHitCount = MultiHitCount,
                GuaranteesBackCrit = GuaranteesBackCrit,
                ClampsPullToWalkableBounds = ClampsPullToWalkableBounds,
                RestoresGroundOnFinish = RestoresGroundOnFinish,
                PrimaryStatus = PrimaryStatus,
                SecondaryStatus = SecondaryStatus,
                PhysicsPrinciplePt = PhysicsPrinciplePt ?? ""
            };
        }
    }

    /// <summary>
    /// Especificações e matemática determinística em C# puro para as 8 magias canônicas que quebram as leis da física.
    /// Fonte única de verdade compartilhada entre Core, testes EditMode e Presentation (M3b2 / M5 / M6).
    /// </summary>
    public static class PhysicsDefyingSpellRules
    {
        public const string GravityInversionId = "cro_gravity_inversion";
        public const string SingularityFoldId = "cav_singularity_fold";
        public const string PrismRefractionId = "hol_prism_refraction";
        public const string ChronoRewindStrikeId = "ora_chrono_rewind_strike";
        public const string WormholeAmbushId = "esp_wormhole_ambush";
        public const string OrbitalRailPrismId = "ati_orbital_rail_prism";
        public const string AntimatterCollapseId = "arc_antimatter_collapse";
        public const string ZeroGCrystalBloomId = "ter_zero_g_crystal_bloom";

        private static readonly List<PhysicsDefyingSpellSpec> _allSpecs = new List<PhysicsDefyingSpellSpec>
        {
            new PhysicsDefyingSpellSpec
            {
                SkillId = GravityInversionId,
                OwnerClassId = "cronomante_estelar",
                BaseCastSeconds = 1.45f,
                RecommendedVfxArchetype = "GravityInversionDome",
                CastAnimationSchool = "ChronoAstrolabe",
                PrimaryRadiusMeters = 5.6f,
                SecondaryRangeMeters = 8.0f,
                LiftHeightMeters = 3.2f,
                ApexHoldSeconds = 0.45f,
                DurationSeconds = 1.65f,
                MultiHitCount = 2,
                RestoresGroundOnFinish = true,
                PrimaryStatus = StatusEffectType.Stun,
                SecondaryStatus = StatusEffectType.Slow,
                PhysicsPrinciplePt = "Inversão vetorial de gravidade: elevação a 3,2m, suspensão Zero-G no ápice e impacto sísmico com restauração segura ao solo."
            },
            new PhysicsDefyingSpellSpec
            {
                SkillId = SingularityFoldId,
                OwnerClassId = "cavaleiro_vazio",
                BaseCastSeconds = 1.85f,
                RecommendedVfxArchetype = "EventHorizonVortex",
                CastAnimationSchool = "PlasmaNova",
                PrimaryRadiusMeters = 7.2f,
                SecondaryRangeMeters = 3.8f,
                DurationSeconds = 1.80f,
                MultiHitCount = 2,
                ClampsPullToWalkableBounds = true,
                PrimaryStatus = StatusEffectType.Immobilize,
                SecondaryStatus = StatusEffectType.Slow,
                PhysicsPrinciplePt = "Lente gravitacional abissal: curva projéteis, puxa inimigos ao núcleo dentro dos limites caminháveis da arena e detona em pulso cinético."
            },
            new PhysicsDefyingSpellSpec
            {
                SkillId = PrismRefractionId,
                OwnerClassId = "holografico",
                BaseCastSeconds = 1.30f,
                RecommendedVfxArchetype = "RefractivePrismBeams",
                CastAnimationSchool = "PsionicDominion",
                PrimaryRadiusMeters = 3.5f,
                SecondaryRangeMeters = 9.6f,
                DurationSeconds = 1.40f,
                MultiHitCount = 3,
                PrimaryStatus = StatusEffectType.Confuse,
                SecondaryStatus = StatusEffectType.Blind,
                PhysicsPrinciplePt = "Triangulação óptica de 3 prismas flutuantes: ricochete cromático A→B→C→alvo preservando 100% da soma de dano em 3 impactos."
            },
            new PhysicsDefyingSpellSpec
            {
                SkillId = ChronoRewindStrikeId,
                OwnerClassId = "oraculo_quantico",
                BaseCastSeconds = 1.55f,
                RecommendedVfxArchetype = "ChronoAstrolabeRing",
                CastAnimationSchool = "ChronoAstrolabe",
                PrimaryRadiusMeters = 6.0f,
                SecondaryRangeMeters = 8.0f,
                DurationSeconds = 2.20f,
                TimeDilationScale = 0.18f,
                EchoDamageRatio = 0.65f,
                MultiHitCount = 2,
                PrimaryStatus = StatusEffectType.Slow,
                SecondaryStatus = StatusEffectType.Stop,
                PhysicsPrinciplePt = "Dilatação temporal 0,18× com gravação de 2,2s de dano e detonação simultânea em eco cronológico."
            },
            new PhysicsDefyingSpellSpec
            {
                SkillId = WormholeAmbushId,
                OwnerClassId = "espectro_fase",
                BaseCastSeconds = 1.10f,
                RecommendedVfxArchetype = "WormholePortalSlash",
                CastAnimationSchool = "NeonPhantomDance",
                PrimaryRadiusMeters = 2.8f,
                SecondaryRangeMeters = 12.0f,
                DurationSeconds = 1.25f,
                MultiHitCount = 2,
                GuaranteesBackCrit = true,
                PrimaryStatus = StatusEffectType.Blind,
                SecondaryStatus = StatusEffectType.None,
                PhysicsPrinciplePt = "Portais gêmeos de Einstein-Rosen (A no herói, B atrás do alvo) projetando lâminas pelas costas com acerto crítico garantido."
            },
            new PhysicsDefyingSpellSpec
            {
                SkillId = OrbitalRailPrismId,
                OwnerClassId = "atirador_fotons",
                BaseCastSeconds = 1.75f,
                RecommendedVfxArchetype = "RefractivePrismBeams",
                CastAnimationSchool = "PhotonPrecision",
                PrimaryRadiusMeters = 3.2f,
                SecondaryRangeMeters = 12.8f,
                DurationSeconds = 1.55f,
                ChainFalloffPerJump = 0.18f,
                MultiHitCount = 4,
                PrimaryStatus = StatusEffectType.Stun,
                SecondaryStatus = StatusEffectType.Blind,
                PhysicsPrinciplePt = "Trava orbital vertical com curvatura fotônica convergente, lança hipercinética, ondas concêntricas e relâmpago em cadeia."
            },
            new PhysicsDefyingSpellSpec
            {
                SkillId = AntimatterCollapseId,
                OwnerClassId = "arcanista_plasma",
                BaseCastSeconds = 2.00f,
                RecommendedVfxArchetype = "AntimatterMicroStar",
                CastAnimationSchool = "PlasmaNova",
                PrimaryRadiusMeters = 6.4f,
                SecondaryRangeMeters = 9.6f,
                LiftHeightMeters = 2.4f,
                DurationSeconds = 1.85f,
                MultiHitCount = 3,
                PrimaryStatus = StatusEffectType.Burn,
                SecondaryStatus = StatusEffectType.Slow,
                PhysicsPrinciplePt = "Implosão de micro-estrela de antimatéria flutuante invertendo em explosão tripla (Queimadura + Desaceleração + Descarga em Cadeia)."
            },
            new PhysicsDefyingSpellSpec
            {
                SkillId = ZeroGCrystalBloomId,
                OwnerClassId = "terraformador",
                BaseCastSeconds = 1.40f,
                RecommendedVfxArchetype = "CryoCrystalShatter",
                CastAnimationSchool = "SolarSanctuary",
                PrimaryRadiusMeters = 5.5f,
                SecondaryRangeMeters = 8.0f,
                LiftHeightMeters = 1.8f,
                DurationSeconds = 1.60f,
                AllyHealMaxHpFraction = 0.28f,
                MultiHitCount = 2,
                RestoresGroundOnFinish = true,
                PrimaryStatus = StatusEffectType.Immobilize,
                SecondaryStatus = StatusEffectType.Regen,
                PhysicsPrinciplePt = "Santuário de monólitos cristalinos em gravidade zero: restaura 28% do HP máximo de aliados enquanto empala inimigos erguidos no ar."
            }
        };

        private static readonly Dictionary<string, PhysicsDefyingSpellSpec> _byId = BuildIndex();

        private static Dictionary<string, PhysicsDefyingSpellSpec> BuildIndex()
        {
            var map = new Dictionary<string, PhysicsDefyingSpellSpec>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < _allSpecs.Count; i++)
            {
                map[_allSpecs[i].SkillId] = _allSpecs[i];
            }
            return map;
        }

        public static IReadOnlyList<PhysicsDefyingSpellSpec> AllSpecs
        {
            get
            {
                var clones = new PhysicsDefyingSpellSpec[_allSpecs.Count];
                for (int i = 0; i < _allSpecs.Count; i++)
                {
                    clones[i] = _allSpecs[i].Clone();
                }
                return Array.AsReadOnly(clones);
            }
        }

        public static bool IsPhysicsDefyingSpell(string skillId)
        {
            if (string.IsNullOrWhiteSpace(skillId)) return false;
            return _byId.ContainsKey(skillId.Trim());
        }

        public static bool TryGetSpec(string skillId, out PhysicsDefyingSpellSpec spec)
        {
            spec = null;
            if (string.IsNullOrWhiteSpace(skillId)) return false;
            if (!_byId.TryGetValue(skillId.Trim(), out var found) || found == null) return false;
            spec = found.Clone();
            return true;
        }

        private static float ClampDoubleToFiniteFloat(double v)
        {
            if (double.IsNaN(v)) return 0f;
            if (v >= (double)float.MaxValue) return float.MaxValue;
            if (v <= (double)float.MinValue) return float.MinValue;
            float f = (float)v;
            if (float.IsNaN(f) || float.IsInfinity(f))
                return v >= 0.0 ? float.MaxValue : float.MinValue;
            return f;
        }

        /// <summary>
        /// Curva de elevação de Inversão Gravitacional: sobe suavemente até peakHeight (3,2m), congela em Zero-G no ápice
        /// e despenca acelerando de volta ao solo (SEMPRE 0f quando elapsed <= 0 ou elapsed >= totalDuration).
        /// </summary>
        public static float ComputeGravityInversionHeight(float elapsed, float totalDuration, float peakHeight = 3.2f)
        {
            if (float.IsNaN(elapsed) || float.IsInfinity(elapsed) ||
                float.IsNaN(totalDuration) || float.IsInfinity(totalDuration) ||
                float.IsNaN(peakHeight) || float.IsInfinity(peakHeight))
            {
                return 0f;
            }
            if (totalDuration <= 0.0001f || peakHeight <= 0f || elapsed <= 0f || elapsed >= totalDuration)
                return 0f;

            float u = elapsed / totalDuration;
            if (u < 0.42f)
            {
                float t = u / 0.42f;
                float inv = 1f - t;
                return Math.Max(0f, peakHeight * (1f - inv * inv));
            }
            if (u <= 0.72f)
            {
                return peakHeight;
            }

            float slamT = (u - 0.72f) / 0.28f;
            if (slamT >= 1f) return 0f;
            return Math.Max(0f, peakHeight * (1f - slamT * slamT));
        }

        /// <summary>
        /// Puxão radial da Dobra de Singularidade estritamente limitado ao núcleo (nunca ultrapassa o centro)
        /// e estritamente confinado aos limites caminháveis da arena [minX..maxX] x [minZ..maxZ].
        /// </summary>
        public static void ComputeSingularityClampedPull(
            float enemyX,
            float enemyZ,
            float centerX,
            float centerZ,
            float pullDistance,
            float minX,
            float maxX,
            float minZ,
            float maxZ,
            out float outX,
            out float outZ)
        {
            double ex = (double)SkillCastRules.SanitizeFinite(enemyX);
            double ez = (double)SkillCastRules.SanitizeFinite(enemyZ);
            double cx = (double)SkillCastRules.SanitizeFinite(centerX);
            double cz = (double)SkillCastRules.SanitizeFinite(centerZ);
            double pull = (double)SkillCastRules.SanitizeNonNegative(pullDistance);

            double loX = (double)SkillCastRules.SanitizeFinite(minX);
            double hiX = (double)SkillCastRules.SanitizeFinite(maxX);
            if (loX > hiX) { double tmp = loX; loX = hiX; hiX = tmp; }

            double loZ = (double)SkillCastRules.SanitizeFinite(minZ);
            double hiZ = (double)SkillCastRules.SanitizeFinite(maxZ);
            if (loZ > hiZ) { double tmp = loZ; loZ = hiZ; hiZ = tmp; }

            double dx = cx - ex;
            double dz = cz - ez;
            double maxAbs = Math.Max(Math.Abs(dx), Math.Abs(dz));

            double nextX = ex;
            double nextZ = ez;
            if (maxAbs > 0.0 && pull > 0.0)
            {
                double sx = dx / maxAbs;
                double sz = dz / maxAbs;
                double scaledNorm = Math.Sqrt(sx * sx + sz * sz);
                double dist = maxAbs * scaledNorm;
                if (dist > 0.0001 && scaledNorm > 0.0)
                {
                    double step = Math.Min(dist, pull);
                    double ux = sx / scaledNorm;
                    double uz = sz / scaledNorm;
                    nextX = ex + ux * step;
                    nextZ = ez + uz * step;
                }
            }

            double clampedX = Math.Max(loX, Math.Min(hiX, nextX));
            double clampedZ = Math.Max(loZ, Math.Min(hiZ, nextZ));
            outX = ClampDoubleToFiniteFloat(clampedX);
            outZ = ClampDoubleToFiniteFloat(clampedZ);
        }

        /// <summary>
        /// Divide o dano total da Refração Prismática em N ricochetes (padrão 3) preservando 100% da soma exata.
        /// </summary>
        public static int[] ComputePrismBounceDamageSplit(int totalDamage, int bounces = 3)
        {
            int count = Math.Max(1, Math.Min(8, bounces));
            var result = new int[count];
            int total = Math.Max(0, totalDamage);
            if (total == 0) return result;
            if (count == 1)
            {
                result[0] = total;
                return result;
            }

            // Escalada cromática progressiva: último ricochete (convergência final) carrega o resto exato.
            double weightSum = 0.0;
            var weights = new double[count];
            for (int i = 0; i < count; i++)
            {
                weights[i] = 1.0 + i * 0.12;
                weightSum += weights[i];
            }

            long assigned = 0L;
            for (int i = 0; i < count - 1; i++)
            {
                int slice = (int)Math.Floor((double)total * (weights[i] / weightSum));
                result[i] = Math.Max(0, slice);
                assigned += result[i];
            }
            result[count - 1] = (int)Math.Max(0L, (long)total - assigned);
            return result;
        }

        /// <summary>
        /// Calcula o dano da detonação simultânea de eco temporal após a janela de 2,2s sob dilatação 0,18x.
        /// </summary>
        public static int ComputeChronoEchoDetonationDamage(int recordedDamage, float echoRatio = 0.65f)
        {
            if (recordedDamage <= 0) return 0;
            float ratio = SkillCastRules.SanitizeNonNegative(echoRatio);
            if (ratio <= 0f) return 0;
            if (ratio > 3.0f) ratio = 3.0f;
            double raw = Math.Round((double)recordedDamage * (double)ratio);
            return (int)Math.Max(1.0, Math.Min((double)int.MaxValue, raw));
        }

        /// <summary>
        /// Calcula a posição do Portal B da Emboscada de Buraco de Minhoca estritamente atrás das costas do alvo
        /// (garantindo arco traseiro para acerto crítico).
        /// </summary>
        public static void ComputeWormholeExitPosition(
            float targetX,
            float targetZ,
            float targetFwdX,
            float targetFwdZ,
            float behindOffset,
            out float exitX,
            out float exitZ)
        {
            double tx = (double)SkillCastRules.SanitizeFinite(targetX);
            double tz = (double)SkillCastRules.SanitizeFinite(targetZ);
            double fx = (double)SkillCastRules.SanitizeFinite(targetFwdX);
            double fz = (double)SkillCastRules.SanitizeFinite(targetFwdZ);
            double offset = (double)SkillCastRules.SanitizeNonNegative(behindOffset);

            double maxAbs = Math.Max(Math.Abs(fx), Math.Abs(fz));
            double ux;
            double uz;
            if (maxAbs <= 0.0)
            {
                ux = 0.0;
                uz = 1.0;
            }
            else
            {
                double sx = fx / maxAbs;
                double sz = fz / maxAbs;
                double scaledNorm = Math.Sqrt(sx * sx + sz * sz);
                double len = maxAbs * scaledNorm;
                if (len <= 0.0001 || scaledNorm <= 0.0)
                {
                    ux = 0.0;
                    uz = 1.0;
                }
                else
                {
                    ux = sx / scaledNorm;
                    uz = sz / scaledNorm;
                }
            }

            double ex = tx - ux * offset;
            double ez = tz - uz * offset;
            exitX = ClampDoubleToFiniteFloat(ex);
            exitZ = ClampDoubleToFiniteFloat(ez);
        }

        /// <summary>
        /// Decaimento determinístico do relâmpago em cadeia da Lança Orbital Prismática (nunca negativo, piso mínimo).
        /// </summary>
        public static int ComputeOrbitalRailChainFalloff(
            int baseDamage,
            int jumpIndex,
            float falloffPerJump = 0.18f,
            float minFactor = 0.35f)
        {
            if (baseDamage <= 0) return 0;
            int jump = Math.Max(0, jumpIndex);
            double falloff = Math.Min(0.90, (double)SkillCastRules.SanitizeNonNegative(falloffPerJump));
            double floor = Math.Max(0.05, Math.Min(1.0, (double)SkillCastRules.SanitizeNonNegative(minFactor)));
            double factor = Math.Max(floor, 1.0 - (double)jump * falloff);
            double raw = Math.Round((double)baseDamage * factor);
            return (int)Math.Max(1.0, Math.Min((double)int.MaxValue, raw));
        }

        /// <summary>
        /// Explosão tripla do Colapso de Antimatéria: [Queimadura, Desaceleração, Descarga em Cadeia], soma exata.
        /// </summary>
        public static int[] ComputeAntimatterTripleBurst(int totalDamage)
        {
            var stages = new int[3];
            int total = Math.Max(0, totalDamage);
            if (total == 0) return stages;
            int s1 = (int)Math.Floor((double)total * 0.30);
            int s2 = (int)Math.Floor((double)total * 0.30);
            int s3 = total - s1 - s2;
            stages[0] = s1;
            stages[1] = s2;
            stages[2] = Math.Max(0, s3);
            return stages;
        }

        /// <summary>
        /// Cura de aliados dentro do santuário de Florescência Zero-G (fração segura do HP máximo).
        /// </summary>
        public static int ComputeCrystalBloomAllyHeal(int allyMaxHp, float fraction = 0.28f)
        {
            if (allyMaxHp <= 0) return 0;
            float frac = Math.Min(1.0f, SkillCastRules.SanitizeNonNegative(fraction));
            if (frac <= 0f) return 0;
            double raw = Math.Round((double)allyMaxHp * (double)frac);
            int clamped = (int)Math.Max(1.0, Math.Min((double)int.MaxValue, raw));
            return Math.Min(allyMaxHp, clamped);
        }
    }

    /// <summary>
    /// Motor puro (C# 9.0, zero UnityEngine) de Casting Time em tempo real:
    /// - Especificação de canalização, movimento, interrupção por Hard-CC e pushback por golpe (0,15s, máx. 2x)
    /// - Cálculo de tempo efetivo (Gear Fast Cast + Passiva de Classe + DEX + SpeedStat + Haste - Slow + Poção)
    /// - Regra absoluta: MP e Cooldowns são consumidos SOMENTE ao concluir (CastStatePhase.Completed).
    /// </summary>
    public static class SkillCastRules
    {
        public const float MinEffectiveCastSeconds = 0.20f;
        public const float MinSpeedMod = -0.40f;
        public const float MaxSpeedMod = 0.70f;
        public const float DefaultPushbackSeconds = 0.15f;
        public const int DefaultMaxPushbacks = 2;

        private static readonly Dictionary<string, SkillCastSpec> ExplicitSpecs = BuildExplicitSpecs();

        private static SkillCastSpec MakeSpec(
            string skillId,
            float baseCastSeconds,
            CastMovementMode movementMode,
            bool cancelOnMove,
            bool interruptibleByHardCc,
            string castAnimationSchool)
        {
            return new SkillCastSpec
            {
                SkillId = skillId,
                BaseCastSeconds = baseCastSeconds,
                MovementMode = movementMode,
                CancelOnMove = cancelOnMove,
                InterruptibleByHardCc = interruptibleByHardCc,
                PushbackPerHitSeconds = DefaultPushbackSeconds,
                MaxPushbacks = DefaultMaxPushbacks,
                CastAnimationSchool = castAnimationSchool
            };
        }

        private static Dictionary<string, SkillCastSpec> BuildExplicitSpecs()
        {
            var list = new List<SkillCastSpec>
            {
                // === 8 Magias Canônicas que Quebram as Leis da Física (PROJECT.md #1 — tempos congelados) ===
                MakeSpec(PhysicsDefyingSpellRules.GravityInversionId,   1.45f, CastMovementMode.Rooted,           true,  true, "ChronoAstrolabe"),
                MakeSpec(PhysicsDefyingSpellRules.SingularityFoldId,    1.85f, CastMovementMode.SuperArmorRooted, true,  true, "PlasmaNova"),
                MakeSpec(PhysicsDefyingSpellRules.PrismRefractionId,    1.30f, CastMovementMode.SlowWalk35,       false, true, "PsionicDominion"),
                MakeSpec(PhysicsDefyingSpellRules.ChronoRewindStrikeId, 1.55f, CastMovementMode.SlowWalk35,       false, true, "ChronoAstrolabe"),
                MakeSpec(PhysicsDefyingSpellRules.WormholeAmbushId,     1.10f, CastMovementMode.SlowWalk35,       false, true, "NeonPhantomDance"),
                MakeSpec(PhysicsDefyingSpellRules.OrbitalRailPrismId,   1.75f, CastMovementMode.Rooted,           true,  true, "PhotonPrecision"),
                MakeSpec(PhysicsDefyingSpellRules.AntimatterCollapseId, 2.00f, CastMovementMode.Rooted,           true,  true, "PlasmaNova"),
                MakeSpec(PhysicsDefyingSpellRules.ZeroGCrystalBloomId,  1.40f, CastMovementMode.SlowWalk35,       false, true, "SolarSanctuary"),

                // === Protagonista (Herdeiro de ANU) + Classe Secreta ===
                MakeSpec("anu_convergencia_prismatica", 1.25f, CastMovementMode.SlowWalk35,       false, true, "SolarSanctuary"),
                MakeSpec("anu_singularidade_soberana",  1.75f, CastMovementMode.SuperArmorRooted, true,  true, "SolarSanctuary"),
                MakeSpec("anu_espiral_borboleta",       1.50f, CastMovementMode.SlowWalk35,       false, true, "SolarSanctuary"),
                MakeSpec("eter_meteoro_dual",           2.40f, CastMovementMode.SuperArmorRooted, true,  true, "CosmicSummon"),

                // === Novas Skills de Fechamento de Lacuna — Classes Arcanas (Lv.42 & Lv.70) ===
                MakeSpec("suc_magnet_barricade",    0.70f, CastMovementMode.SlowWalk35,       false, true, "VanguardSeismic"),
                MakeSpec("suc_scrap_nova_burst",    1.15f, CastMovementMode.SuperArmorRooted, true,  true, "PlasmaNova"),
                MakeSpec("alq_cryo_catalyst",       0.85f, CastMovementMode.SlowWalk35,       false, true, "AlchemyThrow"),
                MakeSpec("alq_mutagen_geyser",      1.35f, CastMovementMode.Rooted,           true,  true, "AlchemyThrow"),
                MakeSpec("van_aegis_fortress",      0.80f, CastMovementMode.SuperArmorRooted, true,  true, "VanguardSeismic"),
                MakeSpec("van_seismic_cataclysm",   1.30f, CastMovementMode.SuperArmorRooted, true,  true, "VanguardSeismic"),
                MakeSpec("ati_ricochet_salvo",      0.65f, CastMovementMode.SlowWalk35,       false, true, "PhotonPrecision"),
                MakeSpec("saq_mirage_feint",        0.00f, CastMovementMode.Full,             false, true, "NeonPhantomDance"),
                MakeSpec("saq_vault_breaker",       0.95f, CastMovementMode.SlowWalk35,       false, true, "NeonPhantomDance"),
                MakeSpec("psi_resonance_shatter",   0.90f, CastMovementMode.SlowWalk35,       false, true, "PsionicDominion"),
                MakeSpec("psi_astral_singularity",  1.50f, CastMovementMode.Rooted,           true,  true, "PsionicDominion"),
                MakeSpec("cro_time_barrier",        0.85f, CastMovementMode.SlowWalk35,       false, true, "ChronoAstrolabe"),
                MakeSpec("ter_magma_vent",          0.95f, CastMovementMode.SlowWalk35,       false, true, "VanguardSeismic"),
                MakeSpec("lan_sonic_dive",          0.70f, CastMovementMode.SlowWalk35,       false, true, "OrbitalDive"),
                MakeSpec("lan_hypervelocity_lance", 1.25f, CastMovementMode.SuperArmorRooted, true,  true, "OrbitalDive"),
                MakeSpec("emi_harmonic_decree",     0.80f, CastMovementMode.SlowWalk35,       false, true, "PsionicDominion"),
                MakeSpec("emi_sovereign_aegis",     1.20f, CastMovementMode.SlowWalk35,       false, true, "SolarSanctuary"),
                MakeSpec("ron_cryo_iaido",          0.65f, CastMovementMode.SlowWalk35,       false, true, "BladeIaidoSlash"),
                MakeSpec("ron_phantom_zanshin",     1.15f, CastMovementMode.SuperArmorRooted, true,  true, "BladeIaidoSlash"),
                MakeSpec("esp_phase_decoy_slash",   0.00f, CastMovementMode.Full,             false, true, "NeonPhantomDance"),
                MakeSpec("sin_sonic_crescendo",     0.90f, CastMovementMode.SlowWalk35,       false, true, "SolarSanctuary"),
                MakeSpec("sin_celestial_choir",     1.35f, CastMovementMode.Rooted,           true,  true, "SolarSanctuary"),
                MakeSpec("tec_prism_pirouette",     0.75f, CastMovementMode.SlowWalk35,       false, true, "NeonPhantomDance"),
                MakeSpec("tec_tidal_veil",          1.25f, CastMovementMode.SlowWalk35,       false, true, "NeonPhantomDance"),
                MakeSpec("hol_hardlight_bulwark",   0.80f, CastMovementMode.SlowWalk35,       false, true, "PsionicDominion"),
                MakeSpec("cav_abyssal_crescent",    0.75f, CastMovementMode.SuperArmorRooted, true,  true, "BladeIaidoSlash"),
                MakeSpec("nuc_celestial_ascension", 1.05f, CastMovementMode.SlowWalk35,       false, true, "SolarSanctuary"),
                MakeSpec("nuc_antimatter_orbit",    1.65f, CastMovementMode.Rooted,           true,  true, "PlasmaNova"),
                MakeSpec("lum_sol_retrogrado",      1.20f, CastMovementMode.SlowWalk35,       false, true, "SolarSanctuary"),

                // === Novas Skills de Fechamento de Lacuna — 9 Arquétipos Lendários ===
                MakeSpec("leg_pal_solar_bastion",     0.85f, CastMovementMode.SlowWalk35,       false, true, "SolarSanctuary"),
                MakeSpec("leg_pal_seraph_ascension",  1.45f, CastMovementMode.SuperArmorRooted, true,  true, "SolarSanctuary"),
                MakeSpec("leg_orl_phantom_iaido",     0.65f, CastMovementMode.SlowWalk35,       false, true, "BladeIaidoSlash"),
                MakeSpec("leg_orl_rift_dominion",     1.35f, CastMovementMode.SuperArmorRooted, true,  true, "BladeIaidoSlash"),
                MakeSpec("leg_mus_sonic_snare",       0.60f, CastMovementMode.SlowWalk35,       false, true, "PhotonPrecision"),
                MakeSpec("leg_mus_rail_prism",        1.40f, CastMovementMode.Rooted,           true,  true, "PhotonPrecision"),
                MakeSpec("leg_beo_hex_nullifier",     0.75f, CastMovementMode.SlowWalk35,       false, true, "PsionicDominion"),
                MakeSpec("leg_beo_void_verdict",      1.35f, CastMovementMode.Rooted,           true,  true, "PsionicDominion"),
                MakeSpec("leg_rei_tidal_surge",       0.80f, CastMovementMode.SlowWalk35,       false, true, "CosmicSummon"),
                MakeSpec("leg_rei_magma_ascent",      1.35f, CastMovementMode.SuperArmorRooted, true,  true, "PlasmaNova"),
                MakeSpec("leg_mel_cryo_fracture",     0.70f, CastMovementMode.SlowWalk35,       false, true, "VanguardSeismic"),
                MakeSpec("leg_mel_gravity_crush",     1.35f, CastMovementMode.SuperArmorRooted, true,  true, "VanguardSeismic"),
                MakeSpec("leg_cld_sonic_climhazzard", 0.65f, CastMovementMode.SlowWalk35,       false, true, "BladeIaidoSlash"),
                MakeSpec("leg_cld_portal_finisher",   1.35f, CastMovementMode.SuperArmorRooted, true,  true, "BladeIaidoSlash"),
                MakeSpec("leg_gem_prism_harmony",     0.90f, CastMovementMode.SlowWalk35,       false, true, "CosmicSummon"),
                MakeSpec("leg_gem_antimatter_twin",   1.50f, CastMovementMode.Rooted,           true,  true, "PlasmaNova"),
                MakeSpec("leg_bal_tidal_grapeshot",   0.60f, CastMovementMode.SlowWalk35,       false, true, "PhotonPrecision"),
                MakeSpec("leg_bal_sky_broadside",     1.40f, CastMovementMode.Rooted,           true,  true, "OrbitalDive")
            };

            var map = new Dictionary<string, SkillCastSpec>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < list.Count; i++)
            {
                map[list[i].SkillId] = list[i];
            }
            return map;
        }

        internal static float SanitizeFinite(float v)
        {
            return (float.IsNaN(v) || float.IsInfinity(v)) ? 0f : v;
        }

        internal static float SanitizeNonNegative(float v)
        {
            if (float.IsNaN(v) || float.IsInfinity(v) || v <= 0f) return 0f;
            return v;
        }

        private static float Clamp(float v, float min, float max)
        {
            if (v < min) return min;
            if (v > max) return max;
            return v;
        }

        private static float ApplySpeedModClamped(float baseCastSeconds, float clampedSpeedMod)
        {
            double eff = (double)baseCastSeconds * (1.0 - (double)clampedSpeedMod);
            if (double.IsNaN(eff) || double.IsInfinity(eff) || eff >= (double)float.MaxValue)
                eff = (double)float.MaxValue;
            if (eff < (double)MinEffectiveCastSeconds)
                eff = (double)MinEffectiveCastSeconds;
            float result = (float)eff;
            if (float.IsNaN(result) || float.IsInfinity(result))
                return float.MaxValue;
            return Math.Max(MinEffectiveCastSeconds, result);
        }

        private static float AddClampedFinite(float a, float b)
        {
            double sum = (double)SanitizeNonNegative(a) + (double)SanitizeNonNegative(b);
            if (double.IsNaN(sum) || double.IsInfinity(sum) || sum >= (double)float.MaxValue)
                return float.MaxValue;
            return (float)sum;
        }

        private static bool HasActiveStatus(CombatUnitState caster, StatusEffectType status)
        {
            if (caster == null || caster.Statuses == null) return false;
            for (int i = 0; i < caster.Statuses.Count; i++)
            {
                var st = caster.Statuses[i];
                if (st != null && st.Type == status && !float.IsNaN(st.RemainingSeconds) && st.RemainingSeconds > 0f)
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Resolve a especificação de Casting Time de uma habilidade (tabela canônica explícita + tiers consistentes).
        /// </summary>
        public static SkillCastSpec ResolveSpec(string skillId, int requiredLevel, int mpCost, string deliveryKind)
        {
            string id = string.IsNullOrWhiteSpace(skillId) ? "" : skillId.Trim();
            string deliv = string.IsNullOrWhiteSpace(deliveryKind) ? "" : deliveryKind.Trim().ToLowerInvariant();
            if (id.StartsWith("passive_", StringComparison.OrdinalIgnoreCase) || string.Equals(deliv, "passive", StringComparison.OrdinalIgnoreCase))
            {
                return MakeSpec(id, 0f, CastMovementMode.Full, false, false, ResolveCastAnimationSchool(id, deliv));
            }

            if (!string.IsNullOrEmpty(id) && ExplicitSpecs.TryGetValue(id, out var found))
            {
                return found.Clone(id);
            }

            string school = ResolveCastAnimationSchool(id, deliveryKind);
            int reqLv = Math.Max(1, requiredLevel);
            int mp = Math.Max(0, mpCost);

            bool isBasic = ClassSkillBarAndCooldownSystem.IsBasicFreeSkill(id, -1, mp);
            bool isMobility = deliv == "dash" || deliv == "blinkstrike" || deliv == "blink";
            if (isBasic || isMobility || (reqLv < 12 && mp < 16))
            {
                return MakeSpec(id, 0f, CastMovementMode.Full, false, true, school);
            }

            bool isUltimateTier = reqLv >= 75 || mp >= 36;
            if (isUltimateTier)
            {
                float castSec = Math.Min(2.40f, 1.75f + Math.Max(0, mp - 36) * 0.025f);
                bool superArmor = reqLv >= 85 && (deliv == "areaaroundself" || deliv == "cone");
                var mode = superArmor ? CastMovementMode.SuperArmorRooted : CastMovementMode.Rooted;
                return MakeSpec(id, (float)Math.Round(castSec, 2), mode, true, true, school);
            }

            bool isHeavyTier = reqLv >= 45 || mp >= 26;
            if (isHeavyTier)
            {
                float castSec = Math.Min(1.65f, 1.10f + Math.Max(0, reqLv - 45) * 0.015f);
                bool rooted = castSec >= 1.40f && deliv != "heal" && deliv != "buff";
                var mode = rooted ? CastMovementMode.Rooted : CastMovementMode.SlowWalk35;
                return MakeSpec(id, (float)Math.Round(castSec, 2), mode, rooted, true, school);
            }

            bool isMidTier = reqLv >= 15 || mp >= 16 ||
                             deliv == "areaattarget" || deliv == "areaaroundself" ||
                             deliv == "groundtarget" || deliv == "linebeam" ||
                             deliv == "cone" || deliv == "heal" || deliv == "summon";
            if (isMidTier)
            {
                float castSec = Clamp(0.55f + Math.Max(0, reqLv - 12) * 0.012f, 0.55f, 0.95f);
                return MakeSpec(id, (float)Math.Round(castSec, 2), CastMovementMode.SlowWalk35, false, true, school);
            }

            return MakeSpec(id, 0f, CastMovementMode.Full, false, true, school);
        }

        /// <summary>
        /// Calcula o tempo efetivo de conjuração considerando Gear Fast Cast, Passiva de Classe, DEX, SpeedStat,
        /// Haste (+25%), Slow (-35%) e PotionHasteBonus (*0.50). Clamp estrito em [-40%, +70%] e piso de 0,20s.
        /// </summary>
        public static float ComputeEffectiveCastSeconds(CombatUnitState caster, float baseCastSeconds)
        {
            return ComputeEffectiveCastSeconds(caster, baseCastSeconds, 0f);
        }

        /// <summary>
        /// Sobrecarga com bônus externo opcional de Fast Cast (ex.: EquipsetProfile.FastCastPercent / 100f).
        /// </summary>
        public static float ComputeEffectiveCastSeconds(CombatUnitState caster, float baseCastSeconds, float externalFastCastFraction)
        {
            if (float.IsNaN(baseCastSeconds) || float.IsInfinity(baseCastSeconds) || baseCastSeconds <= 0f)
                return 0f;

            float extFastCast = SanitizeFinite(externalFastCastFraction);

            if (caster == null)
            {
                float clampedNull = Clamp(extFastCast, MinSpeedMod, MaxSpeedMod);
                return ApplySpeedModClamped(baseCastSeconds, clampedNull);
            }

            var gear = GearPassiveEffectsEngine.Evaluate(caster);
            float gearAtkSpd = gear != null ? SanitizeNonNegative(gear.BonusAttackSpeedPercent) : 0f;
            float gearCdr = gear != null ? SanitizeNonNegative(gear.CooldownReductionPercent) : 0f;
            float gearFastCast = Math.Min(0.30f, Math.Max(0f, gearAtkSpd * 0.50f + gearCdr * 0.40f));

            var passiveSpec = AetherChroniclesCatalog.ResolveEffectivePassiveSpecForUnit(caster);
            float classPassiveFastCast = passiveSpec != null ? SanitizeNonNegative(passiveSpec.FastCastBonusPercent) : 0f;
            float astralFastCast = SanitizeNonNegative(caster.ActiveAstralPassiveBonuses.FastCastBonusPercent);

            long dexDelta = (long)caster.Dexterity - CombatUnitState.BaseAttributeBaseline;
            float dexFastCast = dexDelta > 0L ? (float)Math.Min(0.20, dexDelta * 0.004) : 0f;
            long speedDelta = (long)caster.SpeedStat - CombatUnitState.BaseAttributeBaseline;
            float speedFastCast = speedDelta > 0L ? (float)Math.Min(0.15, speedDelta * 0.003) : 0f;

            float hasteBonus = HasActiveStatus(caster, StatusEffectType.Haste) ? 0.25f : 0f;
            float slowPenalty = HasActiveStatus(caster, StatusEffectType.Slow) ? 0.35f : 0f;

            float potionFastCast = SanitizeNonNegative(caster.PotionHasteBonus) * 0.50f;

            float rawSpeedMod = gearFastCast
                + classPassiveFastCast
                + astralFastCast
                + dexFastCast
                + speedFastCast
                + hasteBonus
                - slowPenalty
                + potionFastCast
                + extFastCast;

            float clampedSpeedMod = Clamp(rawSpeedMod, MinSpeedMod, MaxSpeedMod);
            return ApplySpeedModClamped(baseCastSeconds, clampedSpeedMod);
        }

        /// <summary>
        /// Inicia um novo estado de conjuração. Skills instantâneas (effective <= 0) já entram como Completed
        /// (ou Releasing se releaseDurationSeconds > 0).
        /// </summary>
        public static ActiveCastState BeginCast(SkillCastSpec spec, CombatUnitState caster, float releaseDurationSeconds = 0f)
        {
            float relDur = SanitizeNonNegative(releaseDurationSeconds);
            string id = spec != null ? (spec.SkillId ?? "") : "";
            float effective = spec != null ? ComputeEffectiveCastSeconds(caster, spec.BaseCastSeconds) : 0f;

            var state = new ActiveCastState
            {
                Spec = spec != null ? spec.Clone(id) : MakeSpec(id, 0f, CastMovementMode.Full, false, true, "PlasmaNova"),
                SkillId = id,
                TotalCastSeconds = effective,
                ElapsedSeconds = 0f,
                ReleaseDurationSeconds = relDur,
                ReleaseElapsedSeconds = 0f,
                PushbacksApplied = 0,
                TotalPushbackAppliedSeconds = 0f,
                CancelReason = "",
                ResourcesCommitted = false
            };

            if (effective <= 0f)
            {
                state.Phase = relDur > 0.0001f ? CastStatePhase.Releasing : CastStatePhase.Completed;
            }
            else
            {
                state.Phase = CastStatePhase.Channeling;
            }
            return state;
        }

        /// <summary>
        /// Avança a máquina de estados de Casting Time em um passo determinístico:
        /// Prioridade durante Channeling: Hard-CC -> Movimento (se CancelOnMove) -> Pushback por golpe (imune em SuperArmorRooted; máx. MaxPushbacks nos demais modos) -> Avanço temporal -> Releasing/Completed.
        /// Estados terminais (Idle, Interrupted, Completed) são estritamente imutáveis.
        /// </summary>
        public static bool TryAdvanceCast(
            ActiveCastState state,
            float deltaTime,
            bool moved,
            bool hardCc,
            bool tookHit,
            out CastStatePhase nextPhase)
        {
            if (state == null)
            {
                nextPhase = CastStatePhase.Idle;
                return false;
            }

            if (state.Phase != CastStatePhase.Channeling && state.Phase != CastStatePhase.Releasing)
            {
                nextPhase = state.Phase;
                return false;
            }

            float dt = SanitizeNonNegative(deltaTime);
            state.ElapsedSeconds = SanitizeNonNegative(state.ElapsedSeconds);
            state.TotalCastSeconds = SanitizeNonNegative(state.TotalCastSeconds);
            state.ReleaseElapsedSeconds = SanitizeNonNegative(state.ReleaseElapsedSeconds);
            state.ReleaseDurationSeconds = SanitizeNonNegative(state.ReleaseDurationSeconds);
            state.PushbacksApplied = Math.Max(0, state.PushbacksApplied);
            state.TotalPushbackAppliedSeconds = SanitizeNonNegative(state.TotalPushbackAppliedSeconds);

            var spec = state.Spec;
            bool cancelOnMove = spec != null && spec.CancelOnMove;
            bool interruptibleByHardCc = spec == null || spec.InterruptibleByHardCc;
            bool pushbackImmune = spec != null && spec.MovementMode == CastMovementMode.SuperArmorRooted;
            float pushback = spec != null ? SanitizeNonNegative(spec.PushbackPerHitSeconds) : DefaultPushbackSeconds;
            int maxPushbacks = spec != null ? Math.Max(0, spec.MaxPushbacks) : DefaultMaxPushbacks;

            if (state.Phase == CastStatePhase.Channeling)
            {
                if (hardCc && interruptibleByHardCc)
                {
                    state.Phase = CastStatePhase.Interrupted;
                    state.CancelReason = "hard_cc";
                    nextPhase = state.Phase;
                    return true;
                }

                if (moved && cancelOnMove)
                {
                    state.Phase = CastStatePhase.Interrupted;
                    state.CancelReason = "moved";
                    nextPhase = state.Phase;
                    return true;
                }

                if (tookHit && !pushbackImmune && pushback > 0f && state.PushbacksApplied < maxPushbacks)
                {
                    state.PushbacksApplied++;
                    state.TotalPushbackAppliedSeconds = AddClampedFinite(state.TotalPushbackAppliedSeconds, pushback);
                    // Pushback híbrido: garante atraso exato de pushback mesmo em t = 0 sem ElapsedSeconds negativo!
                    if (state.ElapsedSeconds >= pushback)
                    {
                        state.ElapsedSeconds = Math.Max(0f, state.ElapsedSeconds - pushback);
                    }
                    else
                    {
                        float remainder = Math.Max(0f, pushback - state.ElapsedSeconds);
                        state.ElapsedSeconds = 0f;
                        state.TotalCastSeconds = AddClampedFinite(state.TotalCastSeconds, remainder);
                    }
                }

                double nextElapsed = (double)state.ElapsedSeconds + (double)dt;
                double totalCast = (double)state.TotalCastSeconds;

                if (totalCast <= 0.0 || nextElapsed >= totalCast)
                {
                    double overflowDouble = totalCast > 0.0 ? Math.Max(0.0, nextElapsed - totalCast) : 0.0;
                    float overflow = overflowDouble >= (double)float.MaxValue ? float.MaxValue : (float)overflowDouble;
                    state.ElapsedSeconds = Math.Max(0f, state.TotalCastSeconds);

                    if (state.ReleaseDurationSeconds > 0.0001f)
                    {
                        state.Phase = CastStatePhase.Releasing;
                        state.ReleaseElapsedSeconds = AddClampedFinite(state.ReleaseElapsedSeconds, overflow);
                        if (state.ReleaseElapsedSeconds >= state.ReleaseDurationSeconds)
                        {
                            state.ReleaseElapsedSeconds = state.ReleaseDurationSeconds;
                            state.Phase = CastStatePhase.Completed;
                        }
                    }
                    else
                    {
                        state.Phase = CastStatePhase.Completed;
                    }
                }
                else
                {
                    state.ElapsedSeconds = nextElapsed >= (double)float.MaxValue ? float.MaxValue : (float)nextElapsed;
                }

                nextPhase = state.Phase;
                return true;
            }

            // Phase == Releasing
            state.ReleaseElapsedSeconds = AddClampedFinite(state.ReleaseElapsedSeconds, dt);
            if (state.ReleaseDurationSeconds <= 0.0001f || state.ReleaseElapsedSeconds >= state.ReleaseDurationSeconds)
            {
                state.ReleaseElapsedSeconds = state.ReleaseDurationSeconds;
                state.Phase = CastStatePhase.Completed;
            }

            nextPhase = state.Phase;
            return true;
        }

        /// <summary>
        /// Cancela explicitamente uma conjuração ativa (ex.: Dodge ou tecla ESC). Estados terminais não são alterados.
        /// </summary>
        public static bool TryCancelCast(ActiveCastState state, string reason, out CastStatePhase nextPhase)
        {
            if (state == null)
            {
                nextPhase = CastStatePhase.Idle;
                return false;
            }
            if (!state.IsActive)
            {
                nextPhase = state.Phase;
                return false;
            }
            state.Phase = CastStatePhase.Interrupted;
            state.CancelReason = string.IsNullOrWhiteSpace(reason) ? "cancelled" : reason.Trim();
            nextPhase = state.Phase;
            return true;
        }

        /// <summary>
        /// Deduz MP, aplica Cooldown da habilidade e dispara GCD ESTRITAMENTE quando state.Phase == CastStatePhase.Completed
        /// e o conjurador possui MP suficiente. Cancelamentos, interrupções ou MP insuficiente não consomem recursos.
        /// </summary>
        public static bool TryCommitCastCompletionResources(
            CombatUnitState caster,
            ActiveCastState state,
            int mpCost,
            float cooldownSeconds,
            bool triggerGlobalCooldown = true)
        {
            if (caster == null || state == null)
                return false;
            if (state.Phase != CastStatePhase.Completed || state.ResourcesCommitted)
                return false;

            int safeMp = Math.Max(0, mpCost);
            if (safeMp > 0 && caster.CurrentMp < safeMp)
                return false;

            if (safeMp > 0)
            {
                caster.CurrentMp = Math.Max(0, caster.CurrentMp - safeMp);
                caster.NotifyManaRegenCombat();
            }

            float safeCd = SanitizeNonNegative(cooldownSeconds);
            string id = !string.IsNullOrWhiteSpace(state.SkillId)
                ? state.SkillId
                : (state.Spec != null ? state.Spec.SkillId : "");
            if (!string.IsNullOrWhiteSpace(id) && safeCd > 0f)
            {
                caster.SetSkillCooldown(id, safeCd);
            }

            if (triggerGlobalCooldown)
            {
                caster.TriggerGlobalCooldown();
            }

            state.ResourcesCommitted = true;
            return true;
        }

        public static bool IsHardCcStatus(StatusEffectType status)
        {
            switch (status)
            {
                case StatusEffectType.Stun:
                case StatusEffectType.Stop:
                case StatusEffectType.Sleep:
                case StatusEffectType.Petrify:
                case StatusEffectType.Disable:
                case StatusEffectType.Silence:
                case StatusEffectType.Confuse:
                case StatusEffectType.Charm:
                    return true;
                default:
                    return false;
            }
        }

        public static bool HasHardCcInterruptingCast(CombatUnitState caster)
        {
            if (caster == null || caster.Statuses == null) return false;
            for (int i = 0; i < caster.Statuses.Count; i++)
            {
                var st = caster.Statuses[i];
                if (st != null && st.RemainingSeconds > 0f && IsHardCcStatus(st.Type))
                    return true;
            }
            return false;
        }

        public static float ResolveMovementSpeedMultiplier(CastMovementMode mode)
        {
            switch (mode)
            {
                case CastMovementMode.Full: return 1.0f;
                case CastMovementMode.SlowWalk35: return 0.35f;
                case CastMovementMode.Rooted:
                case CastMovementMode.SuperArmorRooted:
                default:
                    return 0.0f;
            }
        }

        /// <summary>
        /// Equivalente puro-Core de SkillDeliveryRules para fornecer deliveryKind consistente a ResolveSpec.
        /// </summary>
        public static string InferDeliveryKind(string skillId, string mechanics, int rangeMax, bool isHeal, bool isBuff, bool isAoe)
        {
            string id = string.IsNullOrWhiteSpace(skillId) ? "" : skillId.Trim().ToLowerInvariant();
            string t = string.IsNullOrWhiteSpace(mechanics) ? "" : mechanics.ToLowerInvariant();

            if (id == "anu_passo_dimensional" || id == "esp_shadow_step" || id == PhysicsDefyingSpellRules.WormholeAmbushId)
                return "BlinkStrike";
            if (SpecialCosmicMageClassSystem.IsDualMeteorSkill(id))
                return "Single";
            if (id == SpecialCosmicMageClassSystem.SkillGroundId)
                return "GroundTarget";
            if (id == SpecialCosmicMageClassSystem.SkillChain1Id || id == SpecialCosmicMageClassSystem.SkillChain2Id)
                return "Projectile";

            if (t.Contains("todos os inimigos") || t.Contains("pelo mapa") || t.Contains("área global") || t.Contains("toda a arena"))
                return "AreaAroundSelf";
            if (t.Contains("em linha") || t.Contains("feixe") || t.Contains("railgun"))
                return "LineBeam";
            if (t.Contains("saraivada") || t.Contains("chuva") || t.Contains("bombardeio") || t.Contains("cometas") || t.Contains("despencam") || t.Contains("meteoro"))
                return "GroundTarget";
            if (t.Contains("leque") || t.Contains("cone") || t.Contains("frontal"))
                return "Cone";
            if ((t.Contains("avanço") || t.Contains("avanco") || t.Contains("investida") || t.Contains("arremet")) && !t.Contains("para trás"))
                return "Dash";
            if (t.Contains("adjacentes") || t.Contains("ao redor") || t.Contains("em volta") || t.Contains("circular") || t.Contains("360"))
                return "AreaAroundSelf";
            if (id.StartsWith("inv_") || t.Contains("invoca"))
                return "Summon";
            if (isHeal && !t.Contains("dano"))
                return "Heal";
            if (isBuff && !t.Contains("dano") && !t.Contains("inimigo"))
                return "Buff";
            if (rangeMax >= 3 && (t.Contains("dispar") || t.Contains("projet") || t.Contains("arremess") || t.Contains("flecha") || t.Contains("tiro ") || t.Contains("lança ") || t.Contains("onda")))
                return "Projectile";
            if (isAoe || t.Contains("área") || t.Contains("cruz") || t.Contains("diamante") || t.Contains("explos"))
                return rangeMax <= 1 ? "AreaAroundSelf" : "AreaAtTarget";

            return "Single";
        }

        /// <summary>
        /// Mapeia skillId / deliveryKind para nomes exatos do enum ArcanaSpellSchool (contrato M3 <-> M2).
        /// </summary>
        public static string ResolveCastAnimationSchool(string skillId, string deliveryKind)
        {
            string id = string.IsNullOrWhiteSpace(skillId) ? "" : skillId.Trim().ToLowerInvariant();
            if (!string.IsNullOrEmpty(id) && ExplicitSpecs.TryGetValue(id, out var explicitSpec))
                return explicitSpec.CastAnimationSchool;

            if (id.StartsWith("alq_")) return "AlchemyThrow";
            if (id.StartsWith("lum_") || id.StartsWith("sin_") || id.StartsWith("anu_") || id.StartsWith("leg_pal_") || id.StartsWith("sol_")) return "SolarSanctuary";
            if (id.StartsWith("arc_") || id.StartsWith("cav_") || id.StartsWith("nuc_") || id.StartsWith("vaz_")) return "PlasmaNova";
            if (id.StartsWith("cro_") || id.StartsWith("ora_") || id.StartsWith("ete_")) return "ChronoAstrolabe";
            if (id.StartsWith("psi_") || id.StartsWith("hol_") || id.StartsWith("emi_") || id.StartsWith("leg_beo_")) return "PsionicDominion";
            if (id.StartsWith("inv_") || id.StartsWith("eter_") || id.StartsWith("leg_rei_") || id.StartsWith("leg_gem_")) return "CosmicSummon";
            if (id.StartsWith("esp_") || id.StartsWith("tec_") || id.StartsWith("saq_")) return "NeonPhantomDance";
            if (id.StartsWith("ron_") || id.StartsWith("leg_orl_") || id.StartsWith("leg_cld_")) return "BladeIaidoSlash";
            if (id.StartsWith("van_") || id.StartsWith("ter_") || id.StartsWith("suc_") || id.StartsWith("leg_mel_")) return "VanguardSeismic";
            if (id.StartsWith("lan_")) return "OrbitalDive";
            if (id.StartsWith("mon_")) return "CyberMonkChi";
            if (id.StartsWith("ati_") || id.StartsWith("leg_mus_") || id.StartsWith("leg_bal_")) return "PhotonPrecision";

            string deliv = string.IsNullOrWhiteSpace(deliveryKind) ? "" : deliveryKind.Trim().ToLowerInvariant();
            if (deliv == "heal" || deliv == "buff") return "SolarSanctuary";
            if (deliv == "summon") return "CosmicSummon";
            if (deliv == "linebeam" || deliv == "projectile") return "PhotonPrecision";
            if (deliv == "blinkstrike" || deliv == "dash") return "NeonPhantomDance";
            return "PlasmaNova";
        }
    }
}
