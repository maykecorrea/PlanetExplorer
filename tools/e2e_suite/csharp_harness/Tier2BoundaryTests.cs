using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using PlanetDiscover.Core.Characters;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Dream;
using PlanetDiscover.Core.FerrumIX;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.MiragemDeVidro;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.NoZero;
using PlanetDiscover.Core.SelvaVyr;
using PlanetDiscover.Core.SquadBattle;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Core.VaelMora;

namespace PlanetDiscover.E2EHarness
{
    /// <summary>
    /// Shared reflection &amp; contract helpers reused across Tier 2, Tier 3, and Tier 4 C# modules.
    /// Strict C# 9.0; zero edits to frozen E2E-1 harness files.
    /// </summary>
    internal static class E2E2ContractHelpers
    {
        internal static readonly string[] CanonicalPhysicsCastSpellIds = new string[]
        {
            "cro_gravity_inversion",
            "cav_singularity_fold",
            "hol_prism_refraction",
            "ora_chrono_rewind_strike",
            "esp_wormhole_ambush",
            "ati_orbital_rail_prism",
            "arc_antimatter_collapse",
            "ter_zero_g_crystal_bloom"
        };

        internal static readonly string[] CanonicalNewVfxArchetypeNames = new string[]
        {
            "GravityInversionDome",
            "EventHorizonVortex",
            "WormholePortalSlash",
            "RefractivePrismBeams",
            "AntimatterMicroStar",
            "CryoCrystalShatter",
            "MagmaEruptionGeyser",
            "TidalWaveCrest",
            "SonicResonanceRings",
            "HexAegisBarrierWall",
            "PhantomAfterimageDash",
            "CelestialWingAscension"
        };

        internal static readonly string[] AttemptMemberNames = new string[]
        {
            "RemainingAttempts", "AttemptsRemaining", "AttemptsLeft", "Lives", "LivesRemaining", "Attempts"
        };

        internal static readonly string[] PieceMemberNames = new string[]
        {
            "PiecesCollected", "CollectedPieces", "Pieces", "PiecesAwarded", "CosmicMapMinigamePiecesCollected"
        };

        internal static readonly string[] WinMemberNames = new string[]
        {
            "IsCompleted", "Completed", "IsWon", "Won", "BoardCompleted", "PieceAwarded", "AwardedPiece"
        };

        internal static readonly string[] DefeatMemberNames = new string[]
        {
            "IsFailed", "Failed", "IsLost", "Lost", "IsDefeated", "Defeated", "IsGameOver", "GameOver", "IsOver"
        };

        internal static readonly string[] UnlockMemberNames = new string[]
        {
            "SecretPlanetAetherUnlocked", "IsSecretPlanetUnlocked", "SecretPlanetUnlocked", "UnlockedSecretPlanet"
        };

        internal static readonly string[] CurrentRowMemberNames = new string[]
        {
            "CurrentRow", "Row", "ActiveRow", "RowIndex", "CurrentStep", "StepIndex"
        };

        internal static bool IsFinite(float v)
        {
            return !float.IsNaN(v) && !float.IsInfinity(v);
        }

        internal static bool IsFinite(double v)
        {
            return !double.IsNaN(v) && !double.IsInfinity(v);
        }

        internal static string ExtractClipNameFromSpecOrString(E2EContext ctx, object specOrClip)
        {
            if (specOrClip == null) return "";
            if (specOrClip is string s) return s;
            object cn = ctx.Resolver.GetMemberValue(specOrClip, "ClipName");
            return Convert.ToString(cn, CultureInfo.InvariantCulture) ?? "";
        }

        internal static List<object> ToObjectList(object seq)
        {
            List<object> list = new List<object>();
            if (seq == null || seq is string) return list;
            if (seq is IEnumerable en)
            {
                foreach (object item in en) list.Add(item);
            }
            return list;
        }

        internal static int? TryReadFirstIntMember(E2EContext ctx, object obj, string[] names)
        {
            if (obj == null) return null;
            for (int i = 0; i < names.Length; i++)
            {
                object v = ctx.Resolver.GetMemberValue(obj, names[i]);
                if (v != null && (v is int || v is long || v is short || v is byte))
                    return Convert.ToInt32(v, CultureInfo.InvariantCulture);
            }
            return null;
        }

        internal static bool? TryReadFirstBoolMember(E2EContext ctx, object obj, string[] names)
        {
            if (obj == null) return null;
            for (int i = 0; i < names.Length; i++)
            {
                object v = ctx.Resolver.GetMemberValue(obj, names[i]);
                if (v is bool b) return b;
            }
            return null;
        }

        internal static ItemDefinition FindFirstT6Weapon()
        {
            return ItemCatalog.All.FirstOrDefault(delegate(ItemDefinition i)
            {
                return i != null
                    && i.Category == ItemCategory.Equipment
                    && i.RarityTier == EquipmentRarityTier.Unique
                    && i.EquipSlot == EquipmentSlot.Weapon;
            });
        }

        internal static bool TryInvokeNextVisualComboStep(
            E2EContext ctx,
            int prevStep,
            float dtSeconds,
            float cycleSeconds,
            int visualVariantCount,
            out int nextStep,
            out bool usedFourArgOverload,
            out string err)
        {
            nextStep = -1;
            usedFourArgOverload = false;
            err = "";
            object res;
            if (ctx.Resolver.TryInvokeStatic(
                typeof(AttackTimingRules),
                "NextVisualComboStep",
                new object[] { prevStep, dtSeconds, cycleSeconds, visualVariantCount },
                out res,
                out err))
            {
                nextStep = Convert.ToInt32(res, CultureInfo.InvariantCulture);
                usedFourArgOverload = true;
                return true;
            }
            if (ctx.Resolver.TryInvokeStatic(
                typeof(AttackTimingRules),
                "NextVisualComboStep",
                new object[] { prevStep, visualVariantCount },
                out res,
                out err))
            {
                nextStep = Convert.ToInt32(res, CultureInfo.InvariantCulture);
                usedFourArgOverload = false;
                return true;
            }
            return false;
        }

        internal static bool TryResolveCastSpec(
            E2EContext ctx,
            Type castRulesType,
            string skillId,
            int reqLv,
            int mpCost,
            string delivery,
            out object spec,
            out string err)
        {
            if (ctx.Resolver.TryInvokeStatic(castRulesType, "ResolveSpec", new object[] { skillId, reqLv, mpCost, delivery }, out spec, out err))
                return true;
            if (ctx.Resolver.TryInvokeStatic(castRulesType, "ResolveSpec", new object[] { skillId }, out spec, out err))
                return true;
            return false;
        }

        /// <summary>
        /// Constructs a fresh non-cached SkillCastSpec instance.
        /// Prefers parameterized constructors for value types (readonly struct safe) before default construction + setters.
        /// </summary>
        internal static object CreateFreshCastSpec(
            E2EContext ctx,
            float baseSeconds,
            string moveModeName,
            bool cancelOnMove,
            bool interruptibleByHardCc,
            float pushbackPerHit,
            int maxPushbacks,
            string school)
        {
            Type specType = ctx.Resolver.FindType("PlanetDiscover.Core.Combat.SkillCastSpec");
            if (specType == null) return null;
            Type moveModeType = ctx.Resolver.FindType("PlanetDiscover.Core.Combat.CastMovementMode");
            object modeVal = null;
            if (moveModeType != null)
            {
                modeVal = ctx.Resolver.ParseEnum(moveModeType, moveModeName);
                if (modeVal == null)
                {
                    Array vals = Enum.GetValues(moveModeType);
                    if (vals.Length > 0) modeVal = vals.GetValue(0);
                }
            }

            object spec = null;

            // Prefer parameterized constructors (essential for readonly structs with getter-only properties)
            ConstructorInfo[] ctors = specType.GetConstructors(BindingFlags.Public | BindingFlags.Instance);
            Array.Sort(ctors, delegate(ConstructorInfo a, ConstructorInfo b)
            {
                return b.GetParameters().Length.CompareTo(a.GetParameters().Length);
            });

            if (specType.IsValueType)
            {
                for (int i = 0; i < ctors.Length; i++)
                {
                    ParameterInfo[] ps = ctors[i].GetParameters();
                    if (ps.Length == 0) continue;
                    object[] args;
                    if (TryBindCastSpecCtorArgs(ps, moveModeType, modeVal, baseSeconds, cancelOnMove, interruptibleByHardCc, pushbackPerHit, maxPushbacks, school, out args))
                    {
                        try { spec = ctors[i].Invoke(args); break; } catch { }
                    }
                }
            }

            if (spec == null)
            {
                spec = ctx.Resolver.TryCreateInstance(specType);
            }

            if (spec == null)
            {
                for (int i = 0; i < ctors.Length; i++)
                {
                    ParameterInfo[] ps = ctors[i].GetParameters();
                    object[] args;
                    if (TryBindCastSpecCtorArgs(ps, moveModeType, modeVal, baseSeconds, cancelOnMove, interruptibleByHardCc, pushbackPerHit, maxPushbacks, school, out args))
                    {
                        try { spec = ctors[i].Invoke(args); break; } catch { }
                    }
                }
            }

            if (spec != null)
            {
                ctx.Resolver.TrySetMemberValue(spec, "SkillId", "e2e_fresh_cast_spec");
                ctx.Resolver.TrySetMemberValue(spec, "BaseCastSeconds", baseSeconds);
                if (modeVal != null) ctx.Resolver.TrySetMemberValue(spec, "MovementMode", modeVal);
                ctx.Resolver.TrySetMemberValue(spec, "CancelOnMove", cancelOnMove);
                ctx.Resolver.TrySetMemberValue(spec, "InterruptibleByHardCc", interruptibleByHardCc);
                ctx.Resolver.TrySetMemberValue(spec, "PushbackPerHitSeconds", pushbackPerHit);
                ctx.Resolver.TrySetMemberValue(spec, "MaxPushbacks", maxPushbacks);
                ctx.Resolver.TrySetMemberValue(spec, "CastAnimationSchool", school ?? "GravityInversion");
            }
            return spec;
        }

        private static bool TryBindCastSpecCtorArgs(
            ParameterInfo[] ps,
            Type moveModeType,
            object modeVal,
            float baseSeconds,
            bool cancelOnMove,
            bool interruptibleByHardCc,
            float pushbackPerHit,
            int maxPushbacks,
            string school,
            out object[] args)
        {
            args = new object[ps.Length];
            int boolIdx = 0;
            int floatIdx = 0;
            for (int k = 0; k < ps.Length; k++)
            {
                string pname = ps[k].Name ?? "";
                Type pt = ps[k].ParameterType;
                if (pt == typeof(string))
                {
                    args[k] = pname.IndexOf("School", StringComparison.OrdinalIgnoreCase) >= 0
                        ? (school ?? "GravityInversion")
                        : "e2e_fresh_cast_spec";
                }
                else if (pt == typeof(float))
                {
                    if (pname.IndexOf("Pushback", StringComparison.OrdinalIgnoreCase) >= 0)
                        args[k] = pushbackPerHit;
                    else if (pname.IndexOf("Base", StringComparison.OrdinalIgnoreCase) >= 0 || pname.IndexOf("Cast", StringComparison.OrdinalIgnoreCase) >= 0 || floatIdx == 0)
                        args[k] = baseSeconds;
                    else
                        args[k] = pushbackPerHit;
                    floatIdx++;
                }
                else if (pt == typeof(int))
                {
                    args[k] = maxPushbacks;
                }
                else if (pt == typeof(bool))
                {
                    if (pname.IndexOf("Move", StringComparison.OrdinalIgnoreCase) >= 0)
                        args[k] = cancelOnMove;
                    else if (pname.IndexOf("Cc", StringComparison.OrdinalIgnoreCase) >= 0 || pname.IndexOf("Hard", StringComparison.OrdinalIgnoreCase) >= 0 || pname.IndexOf("Interrupt", StringComparison.OrdinalIgnoreCase) >= 0)
                        args[k] = interruptibleByHardCc;
                    else
                        args[k] = (boolIdx == 0 ? cancelOnMove : interruptibleByHardCc);
                    boolIdx++;
                }
                else if (moveModeType != null && pt == moveModeType)
                {
                    args[k] = modeVal;
                }
                else if (pt.IsValueType)
                {
                    args[k] = Activator.CreateInstance(pt);
                }
                else if (ps[k].IsOptional)
                {
                    args[k] = ps[k].DefaultValue;
                }
                else
                {
                    return false;
                }
            }
            return true;
        }

        internal static MethodInfo FindTryAdvanceCastMethod(E2EContext ctx, Type castRulesType)
        {
            MethodInfo[] candidates = ctx.Resolver.FindMethods(castRulesType, "TryAdvanceCast", includeInstance: false);
            for (int i = 0; i < candidates.Length; i++)
            {
                ParameterInfo[] ps = candidates[i].GetParameters();
                if (ps.Length == 6 && (ps[5].IsOut || ps[5].ParameterType.IsByRef))
                {
                    return candidates[i];
                }
            }
            return null;
        }

        internal static object CreateActiveCastState(E2EContext ctx, Type castRulesType, Type stateType, object specArg, float effectiveDuration)
        {
            object st;
            string err;
            if (ctx.Resolver.TryInvokeStatic(castRulesType, "BeginCast", new object[] { specArg, effectiveDuration }, out st, out err) && st != null)
                return st;
            if (ctx.Resolver.TryInvokeStatic(castRulesType, "CreateState", new object[] { specArg, effectiveDuration }, out st, out err) && st != null)
                return st;
            if (ctx.Resolver.TryInvokeStatic(castRulesType, "StartCast", new object[] { specArg, effectiveDuration }, out st, out err) && st != null)
                return st;

            object specBaseObj = ctx.Resolver.GetMemberValue(specArg, "BaseCastSeconds");
            float specBaseSec = specBaseObj != null ? Convert.ToSingle(specBaseObj, CultureInfo.InvariantCulture) : -1f;
            bool baseMatchesEffective = Math.Abs(specBaseSec - effectiveDuration) < 0.001f;
            if (baseMatchesEffective || !stateType.IsValueType)
            {
                CombatUnitState baselineCaster = new CombatUnitState
                {
                    Dexterity = CombatUnitState.BaseAttributeBaseline,
                    SpeedStat = CombatUnitState.BaseAttributeBaseline
                };
                if ((ctx.Resolver.TryInvokeStatic(castRulesType, "BeginCast", new object[] { specArg, baselineCaster, 0f }, out st, out err) && st != null) ||
                    (ctx.Resolver.TryInvokeStatic(castRulesType, "BeginCast", new object[] { specArg, baselineCaster }, out st, out err) && st != null))
                {
                    if (!baseMatchesEffective)
                    {
                        ctx.Resolver.TrySetMemberValue(st, "TotalCastSeconds", effectiveDuration);
                        ctx.Resolver.TrySetMemberValue(st, "EffectiveCastSeconds", effectiveDuration);
                    }
                    return st;
                }
            }

            st = ctx.Resolver.TryCreateInstance(stateType, specArg, effectiveDuration);
            if (st != null)
            {
                object curPhase = ctx.Resolver.GetMemberValue(st, "Phase");
                string pStr = curPhase != null ? Convert.ToString(curPhase, CultureInfo.InvariantCulture) : "";
                if (string.IsNullOrEmpty(pStr) ||
                    string.Equals(pStr, "None", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(pStr, "Idle", StringComparison.OrdinalIgnoreCase))
                {
                    Type phaseType = ctx.Resolver.FindType("PlanetDiscover.Core.Combat.CastStatePhase");
                    if (phaseType != null)
                    {
                        object ch = ctx.Resolver.ParseEnum(phaseType, "Channeling");
                        if (ch != null) ctx.Resolver.TrySetMemberValue(st, "Phase", ch);
                    }
                }
                return st;
            }

            st = ctx.Resolver.TryCreateInstance(stateType);
            if (st != null)
            {
                ctx.Resolver.TrySetMemberValue(st, "Spec", specArg);
                ctx.Resolver.TrySetMemberValue(st, "EffectiveCastSeconds", effectiveDuration);
                ctx.Resolver.TrySetMemberValue(st, "TotalCastSeconds", effectiveDuration);
                object com = ctx.Resolver.GetMemberValue(specArg, "CancelOnMove");
                if (com is bool cb) ctx.Resolver.TrySetMemberValue(st, "CancelOnMove", cb);
                object icc = ctx.Resolver.GetMemberValue(specArg, "InterruptibleByHardCc");
                if (icc is bool ib) ctx.Resolver.TrySetMemberValue(st, "InterruptibleByHardCc", ib);
                Type phaseType = ctx.Resolver.FindType("PlanetDiscover.Core.Combat.CastStatePhase");
                if (phaseType != null)
                {
                    object ch = ctx.Resolver.ParseEnum(phaseType, "Channeling");
                    if (ch != null) ctx.Resolver.TrySetMemberValue(st, "Phase", ch);
                }
            }
            return st;
        }

        internal static bool? TryReadResourceConsumedFlag(E2EContext ctx, object stateObj)
        {
            if (stateObj == null) return null;
            string[] names = new string[]
            {
                "ShouldConsumeResources",
                "ResourcesConsumed",
                "ShouldDeductResources",
                "DeductsResources",
                "ConsumedMp",
                "ShouldCommitResources"
            };
            for (int i = 0; i < names.Length; i++)
            {
                object v = ctx.Resolver.GetMemberValue(stateObj, names[i]);
                if (v is bool b) return b;
            }
            return null;
        }

        internal static bool TryComputeUnifiedJp(E2EContext ctx, int level, bool isElite, bool isBoss, out int jp, out string methodUsed)
        {
            jp = 0;
            methodUsed = null;
            Type curve = typeof(ProgressionBalanceCurve);
            string[] methodNames = new string[]
            {
                "ComputeEnemyKillJp",
                "EvaluateEnemyJpReward",
                "ComputeKillJp",
                "ComputeScaledJp",
                "ComputeNormalEnemyKillJp",
                "ComputeJpReward"
            };
            MonsterCombatRank rank = isBoss
                ? MonsterCombatRank.UniqueBoss
                : (isElite ? MonsterCombatRank.General : MonsterCombatRank.Soldier);

            object res;
            string err;
            for (int i = 0; i < methodNames.Length; i++)
            {
                string mn = methodNames[i];
                if (ctx.Resolver.TryInvokeStatic(curve, mn, new object[] { level, isBoss, isElite }, out res, out err) && res != null)
                {
                    jp = Convert.ToInt32(res, CultureInfo.InvariantCulture);
                    methodUsed = mn + "(int,bool,bool)";
                    return true;
                }
                if (ctx.Resolver.TryInvokeStatic(curve, mn, new object[] { level, rank }, out res, out err) && res != null)
                {
                    jp = Convert.ToInt32(res, CultureInfo.InvariantCulture);
                    methodUsed = mn + "(int,MonsterCombatRank)";
                    return true;
                }
                if (ctx.Resolver.TryInvokeStatic(curve, mn, new object[] { level, isBoss }, out res, out err) && res != null)
                {
                    jp = Convert.ToInt32(res, CultureInfo.InvariantCulture);
                    methodUsed = mn + "(int,bool)";
                    return true;
                }
            }

            // Fallback: check if BalancedEnemySnapshot gained a JpReward / JobPointsReward member
            BalancedEnemySnapshot snap = ProgressionBalanceCurve.EvaluateEnemyStatsForLevel(level, isBoss, isElite);
            object jpVal = ctx.Resolver.GetMemberValue(snap, "JpReward")
                ?? ctx.Resolver.GetMemberValue(snap, "JobPointsReward");
            if (jpVal != null)
            {
                jp = Convert.ToInt32(jpVal, CultureInfo.InvariantCulture);
                methodUsed = "BalancedEnemySnapshot.JpReward";
                return true;
            }

            return false;
        }

        // --- Cosmic Map Path Minigame Helpers ---

        internal static object TryStartCosmicMinigameBoard(E2EContext ctx, Type sysType, int seed)
        {
            string[] factoryNames = new string[]
            {
                "StartSession", "CreateSession", "CreateBoard", "Begin", "BeginSession",
                "NewBoard", "NewSession", "GenerateBoard", "StartBoard"
            };
            object res;
            string err;
            for (int i = 0; i < factoryNames.Length; i++)
            {
                if (ctx.Resolver.TryInvokeStatic(sysType, factoryNames[i], new object[] { seed }, out res, out err) && res != null)
                    return res;
                if (ctx.Resolver.TryInvokeStatic(sysType, factoryNames[i], new object[0], out res, out err) && res != null)
                    return res;
            }

            List<Type> boardTypes = new List<Type>();
            if (!sysType.IsAbstract) boardTypes.Add(sysType);
            IReadOnlyList<Type> cosmosTypes = ctx.Resolver.FindTypesInNamespace("PlanetDiscover.Core.Cosmos", delegate(Type t)
            {
                return t.IsClass && !t.IsAbstract && t != sysType
                    && (t.Name.IndexOf("CosmicMap", StringComparison.OrdinalIgnoreCase) >= 0 || t.Name.IndexOf("Minigame", StringComparison.OrdinalIgnoreCase) >= 0)
                    && (t.Name.IndexOf("Session", StringComparison.OrdinalIgnoreCase) >= 0 || t.Name.IndexOf("Board", StringComparison.OrdinalIgnoreCase) >= 0 || t.Name.IndexOf("State", StringComparison.OrdinalIgnoreCase) >= 0);
            });
            for (int i = 0; i < cosmosTypes.Count; i++) boardTypes.Add(cosmosTypes[i]);

            for (int i = 0; i < boardTypes.Count; i++)
            {
                Type bt = boardTypes[i];
                ConstructorInfo seedCtor = bt.GetConstructor(new Type[] { typeof(int) });
                if (seedCtor != null)
                {
                    try { object inst = seedCtor.Invoke(new object[] { seed }); if (inst != null) return inst; } catch { }
                }
                object defInst = ctx.Resolver.TryCreateInstance(bt);
                if (defInst != null)
                {
                    for (int f = 0; f < factoryNames.Length; f++)
                    {
                        if (ctx.Resolver.TryInvokeInstance(defInst, factoryNames[f], new object[] { seed }, out res, out err))
                            return res ?? defInst;
                        if (ctx.Resolver.TryInvokeInstance(defInst, factoryNames[f], new object[0], out res, out err))
                            return res ?? defInst;
                    }
                    return defInst;
                }
            }
            return null;
        }

        internal static bool? ClassifyCosmicCellIsSafe(E2EContext ctx, object cellVal)
        {
            if (cellVal == null) return null;
            if (cellVal is bool b) return b;
            if (cellVal is int iv) return iv != 0;
            if (cellVal.GetType().IsEnum)
            {
                string en = cellVal.ToString();
                if (en.IndexOf("Safe", StringComparison.OrdinalIgnoreCase) >= 0 || en.IndexOf("Clear", StringComparison.OrdinalIgnoreCase) >= 0 || en.IndexOf("Path", StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
                if (en.IndexOf("Trap", StringComparison.OrdinalIgnoreCase) >= 0 || en.IndexOf("Mine", StringComparison.OrdinalIgnoreCase) >= 0 || en.IndexOf("Bomb", StringComparison.OrdinalIgnoreCase) >= 0 || en.IndexOf("Hazard", StringComparison.OrdinalIgnoreCase) >= 0)
                    return false;
            }
            object isSafeObj = ctx.Resolver.GetMemberValue(cellVal, "IsSafe") ?? ctx.Resolver.GetMemberValue(cellVal, "Safe");
            if (isSafeObj is bool sb) return sb;
            object isTrapObj = ctx.Resolver.GetMemberValue(cellVal, "IsTrap") ?? ctx.Resolver.GetMemberValue(cellVal, "Trap");
            if (isTrapObj is bool tb) return !tb;
            object kindObj = ctx.Resolver.GetMemberValue(cellVal, "Kind") ?? ctx.Resolver.GetMemberValue(cellVal, "CellKind") ?? ctx.Resolver.GetMemberValue(cellVal, "Type");
            if (kindObj != null && kindObj != cellVal) return ClassifyCosmicCellIsSafe(ctx, kindObj);
            return null;
        }

        internal static bool TryReadCosmicBoardGrid(E2EContext ctx, Type sysType, object board, int rows, int cols, out bool[,] safeGrid)
        {
            safeGrid = new bool[rows, cols];
            string[] safeMethods = new string[] { "IsSafeCell", "IsCellSafe", "IsSafe" };
            string[] trapMethods = new string[] { "IsTrapCell", "IsCellTrap", "IsTrap" };
            string[] cellMethods = new string[] { "GetCell", "CellAt", "GetCellKind" };

            for (int m = 0; m < safeMethods.Length; m++)
            {
                object v;
                string e;
                bool useInst = ctx.Resolver.TryInvokeInstance(board, safeMethods[m], new object[] { 0, 0 }, out v, out e) && v is bool;
                bool useStat = !useInst && ctx.Resolver.TryInvokeStatic(sysType, safeMethods[m], new object[] { board, 0, 0 }, out v, out e) && v is bool;
                if (useInst || useStat)
                {
                    for (int r = 0; r < rows; r++)
                    {
                        for (int c = 0; c < cols; c++)
                        {
                            bool ok = useInst
                                ? ctx.Resolver.TryInvokeInstance(board, safeMethods[m], new object[] { r, c }, out v, out e)
                                : ctx.Resolver.TryInvokeStatic(sysType, safeMethods[m], new object[] { board, r, c }, out v, out e);
                            if (!ok || !(v is bool)) return false;
                            safeGrid[r, c] = (bool)v;
                        }
                    }
                    return true;
                }
            }
            for (int m = 0; m < trapMethods.Length; m++)
            {
                object v;
                string e;
                bool useInst = ctx.Resolver.TryInvokeInstance(board, trapMethods[m], new object[] { 0, 0 }, out v, out e) && v is bool;
                bool useStat = !useInst && ctx.Resolver.TryInvokeStatic(sysType, trapMethods[m], new object[] { board, 0, 0 }, out v, out e) && v is bool;
                if (useInst || useStat)
                {
                    for (int r = 0; r < rows; r++)
                    {
                        for (int c = 0; c < cols; c++)
                        {
                            bool ok = useInst
                                ? ctx.Resolver.TryInvokeInstance(board, trapMethods[m], new object[] { r, c }, out v, out e)
                                : ctx.Resolver.TryInvokeStatic(sysType, trapMethods[m], new object[] { board, r, c }, out v, out e);
                            if (!ok || !(v is bool)) return false;
                            safeGrid[r, c] = !(bool)v;
                        }
                    }
                    return true;
                }
            }
            for (int m = 0; m < cellMethods.Length; m++)
            {
                object v;
                string e;
                bool useInst = ctx.Resolver.TryInvokeInstance(board, cellMethods[m], new object[] { 0, 0 }, out v, out e) && ClassifyCosmicCellIsSafe(ctx, v).HasValue;
                bool useStat = !useInst && ctx.Resolver.TryInvokeStatic(sysType, cellMethods[m], new object[] { board, 0, 0 }, out v, out e) && ClassifyCosmicCellIsSafe(ctx, v).HasValue;
                if (useInst || useStat)
                {
                    for (int r = 0; r < rows; r++)
                    {
                        for (int c = 0; c < cols; c++)
                        {
                            bool ok = useInst
                                ? ctx.Resolver.TryInvokeInstance(board, cellMethods[m], new object[] { r, c }, out v, out e)
                                : ctx.Resolver.TryInvokeStatic(sysType, cellMethods[m], new object[] { board, r, c }, out v, out e);
                            bool? cls = ok ? ClassifyCosmicCellIsSafe(ctx, v) : null;
                            if (!cls.HasValue) return false;
                            safeGrid[r, c] = cls.Value;
                        }
                    }
                    return true;
                }
            }

            string[] gridMembers = new string[] { "Cells", "Grid", "Board", "SafeMask", "TrapMask", "BoardRows", "RowCells", "Rows" };
            for (int g = 0; g < gridMembers.Length; g++)
            {
                string mname = gridMembers[g];
                bool isTrapMask = mname.IndexOf("Trap", StringComparison.OrdinalIgnoreCase) >= 0;
                object raw = ctx.Resolver.GetMemberValue(board, mname);
                if (raw == null) continue;
                Array arr = raw as Array;
                if (arr != null && arr.Rank == 2 && arr.GetLength(0) == rows && arr.GetLength(1) == cols)
                {
                    bool allOk = true;
                    for (int r = 0; r < rows && allOk; r++)
                    {
                        for (int c = 0; c < cols; c++)
                        {
                            bool? cls = ClassifyCosmicCellIsSafe(ctx, arr.GetValue(r, c));
                            if (!cls.HasValue) { allOk = false; break; }
                            safeGrid[r, c] = isTrapMask ? !cls.Value : cls.Value;
                        }
                    }
                    if (allOk) return true;
                }
                List<object> rowList = ToObjectList(raw);
                if (rowList.Count == rows)
                {
                    bool allOk = true;
                    for (int r = 0; r < rows && allOk; r++)
                    {
                        List<object> colList = ToObjectList(rowList[r]);
                        if (colList.Count != cols)
                        {
                            object subCells = ctx.Resolver.GetMemberValue(rowList[r], "Cells") ?? ctx.Resolver.GetMemberValue(rowList[r], "Columns");
                            colList = ToObjectList(subCells);
                        }
                        if (colList.Count != cols) { allOk = false; break; }
                        for (int c = 0; c < cols; c++)
                        {
                            bool? cls = ClassifyCosmicCellIsSafe(ctx, colList[c]);
                            if (!cls.HasValue) { allOk = false; break; }
                            safeGrid[r, c] = isTrapMask ? !cls.Value : cls.Value;
                        }
                    }
                    if (allOk) return true;
                }
            }
            return false;
        }

        internal static bool TryInvokeCosmicStep(E2EContext ctx, Type sysType, object board, int row, int col, out object stepResult, out string err)
        {
            stepResult = null;
            err = "no step method found";
            string[] stepMethods = new string[]
            {
                "SelectCell", "ChooseCell", "PickCell", "ClickCell", "Step", "TryStep",
                "Advance", "SubmitChoice", "ChooseColumn", "SelectColumn", "PickColumn", "StepColumn", "RevealCell"
            };
            for (int i = 0; i < stepMethods.Length; i++)
            {
                string mn = stepMethods[i];
                if (ctx.Resolver.TryInvokeInstance(board, mn, new object[] { row, col }, out stepResult, out err)) return true;
                if (ctx.Resolver.TryInvokeStatic(sysType, mn, new object[] { board, row, col }, out stepResult, out err)) return true;
            }
            for (int i = 0; i < stepMethods.Length; i++)
            {
                string mn = stepMethods[i];
                if (ctx.Resolver.TryInvokeInstance(board, mn, new object[] { col }, out stepResult, out err)) return true;
                if (ctx.Resolver.TryInvokeStatic(sysType, mn, new object[] { board, col }, out stepResult, out err)) return true;
            }
            return false;
        }

        internal static bool TryInvokeCosmicRowColStep(E2EContext ctx, Type sysType, object board, int row, int col, out object stepResult, out string err)
        {
            stepResult = null;
            err = "no (row, col) step method found";
            string[] stepMethods = new string[]
            {
                "SelectCell", "ChooseCell", "PickCell", "ClickCell", "Step", "TryStep",
                "Advance", "SubmitChoice", "RevealCell"
            };
            for (int i = 0; i < stepMethods.Length; i++)
            {
                string mn = stepMethods[i];
                if (ctx.Resolver.TryInvokeInstance(board, mn, new object[] { row, col }, out stepResult, out err)) return true;
                if (ctx.Resolver.TryInvokeStatic(sysType, mn, new object[] { board, row, col }, out stepResult, out err)) return true;
            }
            return false;
        }

        internal static bool TryRollCosmicChestTrigger(E2EContext ctx, Type sysType, int piecesCollected, Random rng, double roll01, out bool triggered, out string methodUsed)
        {
            triggered = false;
            methodUsed = null;
            string[] triggerMethods = new string[]
            {
                "ShouldTriggerOnChestOpen", "TryTriggerOnChestOpen", "RollChestTrigger",
                "ShouldTrigger", "TryTrigger", "EvaluateChestTrigger", "CanTriggerOnChestOpen"
            };
            object res;
            string err;
            for (int i = 0; i < triggerMethods.Length; i++)
            {
                string mn = triggerMethods[i];
                if (ctx.Resolver.TryInvokeStatic(sysType, mn, new object[] { piecesCollected, roll01 }, out res, out err) && res is bool b1)
                {
                    triggered = b1;
                    methodUsed = mn + "(int,double)";
                    return true;
                }
                if (ctx.Resolver.TryInvokeStatic(sysType, mn, new object[] { piecesCollected, (float)roll01 }, out res, out err) && res is bool b2)
                {
                    triggered = b2;
                    methodUsed = mn + "(int,float)";
                    return true;
                }
                if (ctx.Resolver.TryInvokeStatic(sysType, mn, new object[] { piecesCollected, rng }, out res, out err) && res is bool b3)
                {
                    triggered = b3;
                    methodUsed = mn + "(int,Random)";
                    return true;
                }
                if (ctx.Resolver.TryInvokeStatic(sysType, mn, new object[] { rng, piecesCollected }, out res, out err) && res is bool b4)
                {
                    triggered = b4;
                    methodUsed = mn + "(Random,int)";
                    return true;
                }
                if (ctx.Resolver.TryInvokeStatic(sysType, mn, new object[] { roll01, piecesCollected }, out res, out err) && res is bool b5)
                {
                    triggered = b5;
                    methodUsed = mn + "(double,int)";
                    return true;
                }
            }
            return false;
        }

        internal static bool HasCosmicRowColStepMethod(E2EContext ctx, Type sysType, object board)
        {
            if (board == null) return false;
            Type bt = board.GetType();
            string[] stepMethods = new string[]
            {
                "SelectCell", "ChooseCell", "PickCell", "ClickCell", "Step", "TryStep",
                "Advance", "SubmitChoice", "RevealCell"
            };
            Type[] instArgs = new Type[] { typeof(int), typeof(int) };
            Type[] statArgs = new Type[] { bt, typeof(int), typeof(int) };
            for (int i = 0; i < stepMethods.Length; i++)
            {
                if (ctx.Resolver.FindMethod(bt, stepMethods[i], instArgs, staticOnly: false) != null)
                    return true;
                if (sysType != null && ctx.Resolver.FindMethod(sysType, stepMethods[i], statArgs, staticOnly: true) != null)
                    return true;
            }
            return false;
        }

        internal static bool VerifyCosmicSecretPlanetUnlock(E2EContext ctx, Type sysType)
        {
            if (sysType == null) return false;
            string[] unlockMethods = new string[]
            {
                "IsSecretPlanetUnlocked", "ShouldUnlockSecretPlanet", "CheckSecretPlanetUnlock",
                "TryUnlockSecretPlanet", "EvaluateUnlock", "HasUnlockedSecretPlanet"
            };
            for (int u = 0; u < unlockMethods.Length; u++)
            {
                object r4, r5;
                string ue;
                if (ctx.Resolver.TryInvokeStatic(sysType, unlockMethods[u], new object[] { 4 }, out r4, out ue)
                    && ctx.Resolver.TryInvokeStatic(sysType, unlockMethods[u], new object[] { 5 }, out r5, out ue)
                    && r4 is bool b4 && r5 is bool b5)
                {
                    if (!b4 && b5) return true;
                }
            }

            string[] addPieceMethods = new string[] { "AwardPiece", "AddPiece", "RecordPieceCollected", "GrantPiece" };
            for (int a = 0; a < addPieceMethods.Length; a++)
            {
                object r4, r5;
                string ae;
                if (ctx.Resolver.TryInvokeStatic(sysType, addPieceMethods[a], new object[] { 3 }, out r4, out ae)
                    && ctx.Resolver.TryInvokeStatic(sysType, addPieceMethods[a], new object[] { 4 }, out r5, out ae))
                {
                    bool u4 = (TryReadFirstBoolMember(ctx, r4, UnlockMemberNames) ?? false)
                        || string.Equals(Convert.ToString(ctx.Resolver.GetMemberValue(r4, "UnlockedPlanetId"), CultureInfo.InvariantCulture), "planet_secret_aether", StringComparison.OrdinalIgnoreCase);
                    bool u5 = (TryReadFirstBoolMember(ctx, r5, UnlockMemberNames) ?? false)
                        || string.Equals(Convert.ToString(ctx.Resolver.GetMemberValue(r5, "UnlockedPlanetId"), CultureInfo.InvariantCulture), "planet_secret_aether", StringComparison.OrdinalIgnoreCase);
                    if (!u4 && u5) return true;
                }
            }

            object multi = TryStartCosmicMinigameBoard(ctx, sysType, 5505);
            if (multi != null && TryReadFirstIntMember(ctx, multi, PieceMemberNames).HasValue)
            {
                bool unlockedAt4 = false;
                bool unlockedAt5 = false;
                for (int bIdx = 0; bIdx < 5; bIdx++)
                {
                    if (bIdx > 0)
                    {
                        object tmp;
                        string re;
                        if (!ctx.Resolver.TryInvokeInstance(multi, "StartNextBoard", new object[] { 5505 + bIdx }, out tmp, out re)
                            && !ctx.Resolver.TryInvokeInstance(multi, "ResetBoard", new object[] { 5505 + bIdx }, out tmp, out re)
                            && !ctx.Resolver.TryInvokeInstance(multi, "NewBoard", new object[] { 5505 + bIdx }, out tmp, out re)
                            && !ctx.Resolver.TryInvokeInstance(multi, "Reset", new object[0], out tmp, out re))
                        {
                            break;
                        }
                    }
                    bool[,] g;
                    if (!TryReadCosmicBoardGrid(ctx, sysType, multi, 8, 4, out g)) break;
                    for (int r = 0; r < 8; r++)
                    {
                        int sc = -1;
                        for (int c = 0; c < 4; c++) { if (g[r, c]) { sc = c; break; } }
                        object dummy;
                        string stepErr;
                        if (sc < 0 || !TryInvokeCosmicStep(ctx, sysType, multi, r, sc, out dummy, out stepErr)) break;
                    }
                    bool isUnl = (TryReadFirstBoolMember(ctx, multi, UnlockMemberNames) ?? false)
                        || string.Equals(Convert.ToString(ctx.Resolver.GetMemberValue(multi, "UnlockedPlanetId"), CultureInfo.InvariantCulture), "planet_secret_aether", StringComparison.OrdinalIgnoreCase);
                    if (bIdx == 3) unlockedAt4 = isUnl;
                    if (bIdx == 4) unlockedAt5 = isUnl;
                }
                if (!unlockedAt4 && unlockedAt5) return true;
            }
            return false;
        }

        // --- Phase 3-6 Multi-Step Enigma Helpers ---

        internal static Type FindEnigmaTypeInChapter(E2EContext ctx, string ns, string[] keywords)
        {
            IReadOnlyList<Type> candidates = ctx.Resolver.FindTypesInNamespace(ns, delegate(Type t)
            {
                return t.IsClass && !t.IsAbstract;
            });
            for (int j = 0; j < candidates.Count; j++)
            {
                Type t = candidates[j];
                if (t.Name.EndsWith("Progress", StringComparison.Ordinal) ||
                    t.Name.EndsWith("WorldData", StringComparison.Ordinal))
                    continue;
                for (int k = 0; k < keywords.Length; k++)
                {
                    if (t.Name.IndexOf(keywords[k], StringComparison.OrdinalIgnoreCase) >= 0)
                        return t;
                }
            }
            return null;
        }

        internal static bool TryReadExplicitBoolSolved(Type enigmaType, object inst, out bool isSolved)
        {
            isSolved = false;
            string[] names = new string[] { "IsSolved", "Solved" };
            for (int i = 0; i < names.Length; i++)
            {
                PropertyInfo prop = enigmaType.GetProperty(names[i], BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase);
                if (prop != null && prop.PropertyType == typeof(bool) && prop.CanRead)
                {
                    isSolved = (bool)prop.GetValue(inst);
                    return true;
                }
                FieldInfo fld = enigmaType.GetField(names[i], BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase);
                if (fld != null && fld.FieldType == typeof(bool))
                {
                    isSolved = (bool)fld.GetValue(inst);
                    return true;
                }
            }
            return false;
        }

        internal static string TryReadNonEmptyHintOrFeedback(Type enigmaType, object inst)
        {
            string[] hintTokens = new string[] { "Hint", "Feedback", "Clue", "StatusMessage", "Guidance", "Prompt" };
            PropertyInfo[] props = enigmaType.GetProperties(BindingFlags.Public | BindingFlags.Instance);
            for (int i = 0; i < props.Length; i++)
            {
                PropertyInfo p = props[i];
                if (!p.CanRead || p.PropertyType != typeof(string) || p.GetIndexParameters().Length != 0) continue;
                for (int k = 0; k < hintTokens.Length; k++)
                {
                    if (p.Name.IndexOf(hintTokens[k], StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        try
                        {
                            string s = p.GetValue(inst) as string;
                            if (!string.IsNullOrWhiteSpace(s)) return s;
                        }
                        catch { }
                    }
                }
            }
            FieldInfo[] fields = enigmaType.GetFields(BindingFlags.Public | BindingFlags.Instance);
            for (int i = 0; i < fields.Length; i++)
            {
                FieldInfo f = fields[i];
                if (f.FieldType != typeof(string)) continue;
                for (int k = 0; k < hintTokens.Length; k++)
                {
                    if (f.Name.IndexOf(hintTokens[k], StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        try
                        {
                            string s = f.GetValue(inst) as string;
                            if (!string.IsNullOrWhiteSpace(s)) return s;
                        }
                        catch { }
                    }
                }
            }
            MethodInfo[] methods = enigmaType.GetMethods(BindingFlags.Public | BindingFlags.Instance);
            for (int i = 0; i < methods.Length; i++)
            {
                MethodInfo m = methods[i];
                if (m.IsSpecialName || m.ReturnType != typeof(string)) continue;
                for (int k = 0; k < hintTokens.Length; k++)
                {
                    if (m.Name.IndexOf(hintTokens[k], StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        ParameterInfo[] ps = m.GetParameters();
                        if (ps.Length == 0)
                        {
                            try
                            {
                                string s = m.Invoke(inst, null) as string;
                                if (!string.IsNullOrWhiteSpace(s)) return s;
                            }
                            catch { }
                        }
                        else if (ps.Length == 1 && ps[0].ParameterType == typeof(bool))
                        {
                            try
                            {
                                string s = m.Invoke(inst, new object[] { false }) as string;
                                if (!string.IsNullOrWhiteSpace(s)) return s;
                            }
                            catch { }
                        }
                    }
                }
            }
            return null;
        }

        private static bool HasReadOnlyMethodPrefix(string methodName)
        {
            if (string.IsNullOrEmpty(methodName)) return true;
            string[] readOnlyPrefixes = new string[]
            {
                "Get", "Is", "Has", "Can", "Count", "Current", "Peek", "Check", "Read", "To", "Equals", "Compare"
            };
            for (int i = 0; i < readOnlyPrefixes.Length; i++)
            {
                string pref = readOnlyPrefixes[i];
                if (string.Equals(methodName, pref, StringComparison.OrdinalIgnoreCase))
                    return true;
                if (methodName.StartsWith(pref, StringComparison.OrdinalIgnoreCase) &&
                    methodName.Length > pref.Length &&
                    !char.IsLower(methodName[pref.Length]))
                {
                    return true;
                }
            }
            return false;
        }

        internal static bool TryInvokeEnigmaAction(object inst, Type enigmaType, int intArg, string strArg, out string invokedMethodName, out string errorMsg)
        {
            invokedMethodName = null;
            errorMsg = null;
            List<MethodInfo> candidates = DiscoverEnigmaActionMethods(enigmaType);
            for (int i = 0; i < candidates.Count; i++)
            {
                MethodInfo m = candidates[i];
                ParameterInfo[] ps = m.GetParameters();
                object[] args = new object[ps.Length];
                bool synthOk = true;
                for (int p = 0; p < ps.Length; p++)
                {
                    if (ps[p].IsOut) { args[p] = null; continue; }
                    if (ps[p].IsOptional) { args[p] = ps[p].DefaultValue; continue; }
                    Type pt = ps[p].ParameterType;
                    if (pt.IsByRef) pt = pt.GetElementType();
                    if (pt == typeof(int)) args[p] = intArg;
                    else if (pt == typeof(float)) args[p] = (float)intArg;
                    else if (pt == typeof(double)) args[p] = (double)intArg;
                    else if (pt == typeof(bool)) args[p] = true;
                    else if (pt == typeof(string)) args[p] = strArg;
                    else if (pt.IsEnum) args[p] = Enum.GetValues(pt).GetValue(0);
                    else if (pt.IsValueType) args[p] = Activator.CreateInstance(pt);
                    else { synthOk = false; break; }
                }
                if (!synthOk) continue;
                try
                {
                    m.Invoke(inst, args);
                    invokedMethodName = m.Name;
                    return true;
                }
                catch (TargetInvocationException tie)
                {
                    Exception inner = tie.InnerException ?? tie;
                    errorMsg = m.Name + ":" + inner.GetType().Name + "(" + inner.Message + ")";
                }
                catch (Exception ex)
                {
                    errorMsg = m.Name + ":" + ex.GetType().Name + "(" + ex.Message + ")";
                }
            }
            return false;
        }

        internal sealed class EnigmaVerificationReport
        {
            public bool Instantiated;
            public bool HasIsSolved;
            public bool InitialSolved;
            public string InitialHint;
            public string InitialSaveString;
            public string SaveMethodName;
            public bool ActionInvocable;
            public string FirstInvokedActionName;
            public string ActionError;
            public bool SolvedInOneClick;
            public string OneClickMethod;
            public bool ObservableStateMutated;
            public bool SolvedInMultiStep;
            public int SolveStepCount;
            public string SolvedSaveString;
            public bool SaveStringChangedOnSolve;
            public bool HasDeserializationMethod;
            public bool DeserializationRoundTripOk;
            public string SerializationDetail;
            public bool HasResetMethod;
            public bool ResetSucceeded;
            public bool ResetClearedSolved;
            public bool ResetRestoredInitialState;
            public string ResetDetail;
            public int StatesExplored;
            public int InvocationsUsed;
        }

        private sealed class EnigmaMove
        {
            public MethodInfo Method;
            public object[] Args;
            public string Label;

            public bool TryInvoke(object inst, out object retObj, out string err)
            {
                retObj = null;
                err = null;
                object[] callArgs = new object[Args.Length];
                Array.Copy(Args, callArgs, Args.Length);
                try
                {
                    retObj = Method.Invoke(inst, callArgs);
                    return true;
                }
                catch (TargetInvocationException tie)
                {
                    Exception inner = tie.InnerException ?? tie;
                    err = Method.Name + ":" + inner.GetType().Name + "(" + inner.Message + ")";
                    return false;
                }
                catch (Exception ex)
                {
                    err = Method.Name + ":" + ex.GetType().Name + "(" + ex.Message + ")";
                    return false;
                }
            }
        }

        private static readonly string[] EnigmaActionTokens = new string[]
        {
            "Step", "Submit", "TryStep", "ApplyMove", "Apply", "Toggle", "Interact", "Select",
            "Tune", "Move", "Pollinate", "Adjust", "Press", "Activate", "Rotate", "Place",
            "Pulse", "Valve", "Frequency", "Advance", "Click", "PerformAction", "Execute",
            "Equalize", "Invert", "Commit", "Set", "Input", "Trigger", "Cycle", "Shift",
            "Align", "Connect", "Match", "Seed", "Bloom", "Play"
        };

        private static readonly string[] EnigmaCounterTokens = new string[]
        {
            "Attempt", "MoveCount", "ClickCount", "TurnCount", "TotalSteps", "ResetCount",
            "History", "Log", "Timestamp", "Elapsed"
        };

        private static readonly string[] EnigmaForbiddenActionTokens = new string[]
        {
            "Save", "Serialize", "Deserialize", "Load", "Restore", "Import", "Export",
            "Hint", "Force", "Cheat", "AutoSolve", "Debug", "Skip", "CompleteImmediately"
        };

        private static bool IsCounterMemberName(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            for (int i = 0; i < EnigmaCounterTokens.Length; i++)
            {
                if (name.IndexOf(EnigmaCounterTokens[i], StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }
            return false;
        }

        internal static bool TryInvokeEnigmaSave(Type enigmaType, object inst, out string saved, out string methodName)
        {
            saved = null;
            methodName = null;
            if (enigmaType == null || inst == null) return false;
            string[] saveMethodNames = new string[] { "ToSaveString", "Serialize", "SaveState", "ExportSaveString" };
            for (int i = 0; i < saveMethodNames.Length; i++)
            {
                MethodInfo sm = enigmaType.GetMethod(saveMethodNames[i], BindingFlags.Public | BindingFlags.Instance, null, Type.EmptyTypes, null);
                if (sm != null && sm.ReturnType == typeof(string))
                {
                    try
                    {
                        saved = sm.Invoke(inst, null) as string;
                        methodName = sm.Name;
                        return true;
                    }
                    catch { }
                }
            }
            return false;
        }

        internal static bool HasEnigmaDeserializationMethod(Type enigmaType)
        {
            if (enigmaType == null) return false;
            string[] staticNames = new string[] { "FromSaveString", "Deserialize", "LoadFromSaveString", "Parse", "ImportSaveString", "RestoreFromSaveString", "Load" };
            for (int i = 0; i < staticNames.Length; i++)
            {
                MethodInfo m = enigmaType.GetMethod(staticNames[i], BindingFlags.Public | BindingFlags.Static, null, new Type[] { typeof(string) }, null);
                if (m != null && enigmaType.IsAssignableFrom(m.ReturnType)) return true;
            }
            string[] instNames = new string[] { "LoadFromSaveString", "FromSaveString", "Deserialize", "RestoreFromSaveString", "ApplySaveString", "LoadState", "ImportSaveString", "Load", "Restore" };
            for (int i = 0; i < instNames.Length; i++)
            {
                MethodInfo m = enigmaType.GetMethod(instNames[i], BindingFlags.Public | BindingFlags.Instance, null, new Type[] { typeof(string) }, null);
                if (m != null) return true;
            }
            ConstructorInfo strCtor = enigmaType.GetConstructor(BindingFlags.Public | BindingFlags.Instance, null, new Type[] { typeof(string) }, null);
            return strCtor != null;
        }

        internal static bool TryDeserializeEnigma(E2EContext ctx, Type enigmaType, string saveStr, out object restored, out string methodUsed, out string err)
        {
            restored = null;
            methodUsed = null;
            err = null;
            if (enigmaType == null || string.IsNullOrWhiteSpace(saveStr))
            {
                err = "empty_save_string";
                return false;
            }

            string[] staticNames = new string[] { "FromSaveString", "Deserialize", "LoadFromSaveString", "Parse", "ImportSaveString", "RestoreFromSaveString", "Load" };
            for (int i = 0; i < staticNames.Length; i++)
            {
                MethodInfo m = enigmaType.GetMethod(staticNames[i], BindingFlags.Public | BindingFlags.Static, null, new Type[] { typeof(string) }, null);
                if (m != null && enigmaType.IsAssignableFrom(m.ReturnType))
                {
                    try
                    {
                        object r = m.Invoke(null, new object[] { saveStr });
                        if (r != null)
                        {
                            restored = r;
                            methodUsed = "static:" + m.Name;
                            return true;
                        }
                    }
                    catch (TargetInvocationException tie)
                    {
                        Exception inner = tie.InnerException ?? tie;
                        err = m.Name + ":" + inner.GetType().Name + "(" + inner.Message + ")";
                    }
                    catch (Exception ex)
                    {
                        err = m.Name + ":" + ex.GetType().Name + "(" + ex.Message + ")";
                    }
                }
            }

            string[] instNames = new string[] { "LoadFromSaveString", "FromSaveString", "Deserialize", "RestoreFromSaveString", "ApplySaveString", "LoadState", "ImportSaveString", "Load", "Restore" };
            for (int i = 0; i < instNames.Length; i++)
            {
                MethodInfo m = enigmaType.GetMethod(instNames[i], BindingFlags.Public | BindingFlags.Instance, null, new Type[] { typeof(string) }, null);
                if (m != null)
                {
                    object fresh = ctx.Resolver.TryCreateInstance(enigmaType);
                    if (fresh == null) continue;
                    try
                    {
                        object ret = m.Invoke(fresh, new object[] { saveStr });
                        if (ret != null && enigmaType.IsAssignableFrom(ret.GetType()))
                            restored = ret;
                        else
                            restored = fresh;
                        methodUsed = "inst:" + m.Name;
                        return true;
                    }
                    catch (TargetInvocationException tie)
                    {
                        Exception inner = tie.InnerException ?? tie;
                        err = m.Name + ":" + inner.GetType().Name + "(" + inner.Message + ")";
                    }
                    catch (Exception ex)
                    {
                        err = m.Name + ":" + ex.GetType().Name + "(" + ex.Message + ")";
                    }
                }
            }

            ConstructorInfo strCtor = enigmaType.GetConstructor(BindingFlags.Public | BindingFlags.Instance, null, new Type[] { typeof(string) }, null);
            if (strCtor != null)
            {
                try
                {
                    object r = strCtor.Invoke(new object[] { saveStr });
                    if (r != null)
                    {
                        restored = r;
                        methodUsed = "ctor(string)";
                        return true;
                    }
                }
                catch (TargetInvocationException tie)
                {
                    Exception inner = tie.InnerException ?? tie;
                    err = "ctor:" + inner.GetType().Name + "(" + inner.Message + ")";
                }
                catch (Exception ex)
                {
                    err = "ctor:" + ex.GetType().Name + "(" + ex.Message + ")";
                }
            }

            if (string.IsNullOrEmpty(err)) err = "no_deserialization_method";
            return false;
        }

        private static void AppendFormattedValue(StringBuilder sb, object val)
        {
            if (val == null)
            {
                sb.Append("<null>");
                return;
            }
            if (val is string s)
            {
                sb.Append(s);
                return;
            }
            if (val is bool || val is int || val is long || val is short || val is byte || val is float || val is double || val is decimal || val.GetType().IsEnum)
            {
                sb.Append(Convert.ToString(val, CultureInfo.InvariantCulture));
                return;
            }
            if (val is IEnumerable en)
            {
                sb.Append('[');
                int cnt = 0;
                foreach (object item in en)
                {
                    if (cnt > 0) sb.Append(',');
                    if (cnt >= 32) { sb.Append("..."); break; }
                    AppendFormattedValue(sb, item);
                    cnt++;
                }
                sb.Append(']');
                return;
            }
            sb.Append(Convert.ToString(val, CultureInfo.InvariantCulture));
        }

        internal static string CaptureEnigmaStateSignature(Type enigmaType, object inst, bool excludeCounters, out string hintVal, out string saveVal)
        {
            hintVal = TryReadNonEmptyHintOrFeedback(enigmaType, inst) ?? "";
            string smName;
            string saved;
            saveVal = TryInvokeEnigmaSave(enigmaType, inst, out saved, out smName) ? (saved ?? "") : "";

            bool solved;
            bool hasSolved = TryReadExplicitBoolSolved(enigmaType, inst, out solved);

            StringBuilder sb = new StringBuilder();
            sb.Append("S=").Append(hasSolved ? (solved ? "1" : "0") : "?").Append("|H=").Append(hintVal);

            bool hasCounterMember = false;
            int nonCounterStateMembers = 0;

            PropertyInfo[] props = enigmaType.GetProperties(BindingFlags.Public | BindingFlags.Instance);
            Array.Sort(props, delegate(PropertyInfo a, PropertyInfo b) { return string.Compare(a.Name, b.Name, StringComparison.Ordinal); });
            for (int i = 0; i < props.Length; i++)
            {
                PropertyInfo p = props[i];
                if (!p.CanRead || p.GetIndexParameters().Length != 0) continue;
                if (string.Equals(p.Name, "IsSolved", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(p.Name, "Solved", StringComparison.OrdinalIgnoreCase)) continue;
                if (IsCounterMemberName(p.Name))
                {
                    hasCounterMember = true;
                    if (excludeCounters) continue;
                }
                try
                {
                    object v = p.GetValue(inst);
                    sb.Append("|P:").Append(p.Name).Append('=');
                    AppendFormattedValue(sb, v);
                    if (!IsCounterMemberName(p.Name)) nonCounterStateMembers++;
                }
                catch { }
            }

            FieldInfo[] fields = enigmaType.GetFields(BindingFlags.Public | BindingFlags.Instance);
            Array.Sort(fields, delegate(FieldInfo a, FieldInfo b) { return string.Compare(a.Name, b.Name, StringComparison.Ordinal); });
            for (int i = 0; i < fields.Length; i++)
            {
                FieldInfo f = fields[i];
                if (f.IsStatic) continue;
                if (string.Equals(f.Name, "IsSolved", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(f.Name, "Solved", StringComparison.OrdinalIgnoreCase)) continue;
                if (IsCounterMemberName(f.Name))
                {
                    hasCounterMember = true;
                    if (excludeCounters) continue;
                }
                try
                {
                    object v = f.GetValue(inst);
                    sb.Append("|F:").Append(f.Name).Append('=');
                    AppendFormattedValue(sb, v);
                    if (!IsCounterMemberName(f.Name)) nonCounterStateMembers++;
                }
                catch { }
            }

            if (!excludeCounters || !hasCounterMember || nonCounterStateMembers == 0)
            {
                sb.Append("|SV=").Append(saveVal);
            }
            return sb.ToString();
        }

        private static List<MethodInfo> DiscoverEnigmaActionMethods(Type enigmaType)
        {
            MethodInfo[] allMethods = enigmaType.GetMethods(BindingFlags.Public | BindingFlags.Instance);
            List<MethodInfo> candidates = new List<MethodInfo>();
            for (int i = 0; i < allMethods.Length; i++)
            {
                MethodInfo m = allMethods[i];
                if (m.IsSpecialName || m.DeclaringType == typeof(object)) continue;
                if (string.Equals(m.Name, "Reset", StringComparison.OrdinalIgnoreCase)) continue;
                if (HasReadOnlyMethodPrefix(m.Name)) continue;

                bool forbidden = false;
                for (int f = 0; f < EnigmaForbiddenActionTokens.Length; f++)
                {
                    if (m.Name.IndexOf(EnigmaForbiddenActionTokens[f], StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        forbidden = true;
                        break;
                    }
                }
                if (forbidden) continue;

                for (int k = 0; k < EnigmaActionTokens.Length; k++)
                {
                    if (m.Name.IndexOf(EnigmaActionTokens[k], StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        candidates.Add(m);
                        break;
                    }
                }
            }

            candidates.Sort(delegate(MethodInfo a, MethodInfo b)
            {
                int ra = CountRequiredParams(a.GetParameters());
                int rb = CountRequiredParams(b.GetParameters());
                int oa = ra == 1 ? 0 : (ra == 2 ? 1 : (ra == 0 ? 2 : 3 + ra));
                int ob = rb == 1 ? 0 : (rb == 2 ? 1 : (rb == 0 ? 2 : 3 + rb));
                if (oa != ob) return oa.CompareTo(ob);
                int cmp = a.GetParameters().Length.CompareTo(b.GetParameters().Length);
                if (cmp != 0) return cmp;
                return string.Compare(a.Name, b.Name, StringComparison.Ordinal);
            });
            return candidates;
        }

        private static int CountRequiredParams(ParameterInfo[] ps)
        {
            int req = 0;
            for (int i = 0; i < ps.Length; i++)
            {
                if (!ps[i].IsOptional && !ps[i].IsOut) req++;
            }
            return req;
        }

        private static void CollectEnigmaTargetHints(Type enigmaType, object sampleInst, List<int> extraInts, List<string> extraStrings, List<float> extraFloats)
        {
            string[] hintNames = new string[] { "Target", "Goal", "Required", "Expected", "Solution", "Node", "Valve", "Piece", "Tower", "Flower", "Valid" };
            MemberInfo[] members = enigmaType.GetMembers(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static);
            for (int i = 0; i < members.Length; i++)
            {
                MemberInfo m = members[i];
                bool matched = false;
                for (int h = 0; h < hintNames.Length; h++)
                {
                    if (m.Name.IndexOf(hintNames[h], StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        matched = true;
                        break;
                    }
                }
                if (!matched) continue;

                object val = null;
                try
                {
                    if (m is PropertyInfo p && p.CanRead && p.GetIndexParameters().Length == 0)
                        val = p.GetValue(p.GetGetMethod().IsStatic ? null : sampleInst);
                    else if (m is FieldInfo f)
                        val = f.GetValue(f.IsStatic ? null : sampleInst);
                }
                catch { val = null; }

                if (val == null) continue;
                AddTargetHintValue(val, extraInts, extraStrings, extraFloats);
            }
        }

        private static void AddTargetHintValue(object val, List<int> extraInts, List<string> extraStrings, List<float> extraFloats)
        {
            if (val is int iv)
            {
                if (iv >= -10 && iv <= 10000 && !extraInts.Contains(iv)) extraInts.Add(iv);
            }
            else if (val is float fv)
            {
                if (IsFinite(fv) && !extraFloats.Contains(fv)) extraFloats.Add(fv);
            }
            else if (val is string sv)
            {
                if (!string.IsNullOrWhiteSpace(sv) && sv.Length <= 40 && !extraStrings.Contains(sv)) extraStrings.Add(sv);
            }
            else if (val is IEnumerable en)
            {
                int cnt = 0;
                foreach (object item in en)
                {
                    if (cnt++ >= 12) break;
                    if (item is int i2 && i2 >= -10 && i2 <= 10000 && !extraInts.Contains(i2)) extraInts.Add(i2);
                    else if (item is float f2 && IsFinite(f2) && !extraFloats.Contains(f2)) extraFloats.Add(f2);
                    else if (item is string s2 && !string.IsNullOrWhiteSpace(s2) && s2.Length <= 40 && !extraStrings.Contains(s2)) extraStrings.Add(s2);
                }
            }
        }

        private static List<object> BuildSingleParamPool(Type pt, List<int> extraInts, List<string> extraStrings, List<float> extraFloats, int maxCount)
        {
            List<object> pool = new List<object>();
            if (pt.IsByRef) pt = pt.GetElementType();
            if (pt == typeof(int))
            {
                int[] baseVals = new int[] { 0, 1, 2, 3, 4, 5 };
                for (int i = 0; i < baseVals.Length && pool.Count < maxCount; i++) pool.Add(baseVals[i]);
                for (int i = 0; i < extraInts.Count && pool.Count < maxCount; i++)
                {
                    if (!pool.Contains(extraInts[i])) pool.Add(extraInts[i]);
                }
            }
            else if (pt.IsEnum)
            {
                Array vals = Enum.GetValues(pt);
                for (int i = 0; i < vals.Length && pool.Count < maxCount; i++) pool.Add(vals.GetValue(i));
            }
            else if (pt == typeof(bool))
            {
                pool.Add(true);
                pool.Add(false);
            }
            else if (pt == typeof(float))
            {
                float[] baseVals = new float[] { 1.0f, 0.0f, 2.0f, 3.0f, -1.0f };
                for (int i = 0; i < baseVals.Length && pool.Count < maxCount; i++) pool.Add(baseVals[i]);
                for (int i = 0; i < extraFloats.Count && pool.Count < maxCount; i++)
                {
                    if (!pool.Contains(extraFloats[i])) pool.Add(extraFloats[i]);
                }
            }
            else if (pt == typeof(double))
            {
                double[] baseVals = new double[] { 1.0, 0.0, 2.0, 3.0, -1.0 };
                for (int i = 0; i < baseVals.Length && pool.Count < maxCount; i++) pool.Add(baseVals[i]);
                for (int i = 0; i < extraFloats.Count && pool.Count < maxCount; i++)
                {
                    double dv = (double)extraFloats[i];
                    if (!pool.Contains(dv)) pool.Add(dv);
                }
            }
            else if (pt == typeof(string))
            {
                for (int i = 0; i < extraStrings.Count && pool.Count < maxCount; i++) pool.Add(extraStrings[i]);
                string[] baseStrs = new string[] { "0", "1", "2", "3", "alpha", "beta", "gamma", "low", "mid", "high", "rook", "bishop", "king" };
                for (int i = 0; i < baseStrs.Length && pool.Count < maxCount; i++)
                {
                    if (!pool.Contains(baseStrs[i])) pool.Add(baseStrs[i]);
                }
            }
            return pool;
        }

        private static List<EnigmaMove> BuildEnigmaCandidateMoves(Type enigmaType, object sampleInst, List<MethodInfo> actionMethods)
        {
            List<EnigmaMove> moves = new List<EnigmaMove>();
            List<int> extraInts = new List<int>();
            List<string> extraStrings = new List<string>();
            List<float> extraFloats = new List<float>();
            CollectEnigmaTargetHints(enigmaType, sampleInst, extraInts, extraStrings, extraFloats);

            int maxMethods = Math.Min(actionMethods.Count, 6);
            for (int mIdx = 0; mIdx < maxMethods && moves.Count < 32; mIdx++)
            {
                MethodInfo m = actionMethods[mIdx];
                ParameterInfo[] ps = m.GetParameters();
                List<int> reqIndices = new List<int>();
                for (int p = 0; p < ps.Length; p++)
                {
                    if (!ps[p].IsOptional && !ps[p].IsOut) reqIndices.Add(p);
                }

                if (reqIndices.Count == 0)
                {
                    object[] args = new object[ps.Length];
                    for (int p = 0; p < ps.Length; p++) args[p] = ps[p].IsOptional ? ps[p].DefaultValue : null;
                    moves.Add(new EnigmaMove { Method = m, Args = args, Label = m.Name + "()" });
                }
                else if (reqIndices.Count == 1)
                {
                    int p0 = reqIndices[0];
                    List<object> pool = BuildSingleParamPool(ps[p0].ParameterType, extraInts, extraStrings, extraFloats, 10);
                    for (int v = 0; v < pool.Count && moves.Count < 32; v++)
                    {
                        object[] args = new object[ps.Length];
                        for (int p = 0; p < ps.Length; p++) args[p] = ps[p].IsOptional ? ps[p].DefaultValue : null;
                        args[p0] = pool[v];
                        moves.Add(new EnigmaMove { Method = m, Args = args, Label = m.Name + "(" + Convert.ToString(pool[v], CultureInfo.InvariantCulture) + ")" });
                    }
                }
                else if (reqIndices.Count == 2)
                {
                    int p0 = reqIndices[0];
                    int p1 = reqIndices[1];
                    List<object> pool0 = BuildSingleParamPool(ps[p0].ParameterType, extraInts, extraStrings, extraFloats, 4);
                    List<object> pool1 = new List<object>();
                    Type t1 = ps[p1].ParameterType.IsByRef ? ps[p1].ParameterType.GetElementType() : ps[p1].ParameterType;
                    if (t1 == typeof(int))
                    {
                        int[] secondVals = new int[] { 1, -1, 2, 0, 3 };
                        for (int i = 0; i < secondVals.Length; i++) pool1.Add(secondVals[i]);
                        for (int i = 0; i < extraInts.Count && pool1.Count < 6; i++)
                        {
                            if (!pool1.Contains(extraInts[i])) pool1.Add(extraInts[i]);
                        }
                    }
                    else
                    {
                        pool1 = BuildSingleParamPool(t1, extraInts, extraStrings, extraFloats, 4);
                    }

                    int addedForMethod = 0;
                    for (int a = 0; a < pool0.Count && addedForMethod < 20 && moves.Count < 32; a++)
                    {
                        for (int b = 0; b < pool1.Count && addedForMethod < 20 && moves.Count < 32; b++)
                        {
                            object[] args = new object[ps.Length];
                            for (int p = 0; p < ps.Length; p++) args[p] = ps[p].IsOptional ? ps[p].DefaultValue : null;
                            args[p0] = pool0[a];
                            args[p1] = pool1[b];
                            moves.Add(new EnigmaMove
                            {
                                Method = m,
                                Args = args,
                                Label = m.Name + "(" + Convert.ToString(pool0[a], CultureInfo.InvariantCulture) + "," + Convert.ToString(pool1[b], CultureInfo.InvariantCulture) + ")"
                            });
                            addedForMethod++;
                        }
                    }
                }
            }
            return moves;
        }

        private static EnigmaMove TryBindSingleValueMove(List<MethodInfo> actionMethods, object rawVal)
        {
            if (rawVal == null) return null;
            Type vt = rawVal.GetType();
            for (int i = 0; i < actionMethods.Count; i++)
            {
                MethodInfo m = actionMethods[i];
                ParameterInfo[] ps = m.GetParameters();
                int reqIdx = -1;
                int reqCnt = 0;
                for (int p = 0; p < ps.Length; p++)
                {
                    if (!ps[p].IsOptional && !ps[p].IsOut)
                    {
                        reqIdx = p;
                        reqCnt++;
                    }
                }
                if (reqCnt != 1) continue;
                Type pt = ps[reqIdx].ParameterType;
                if (pt.IsByRef) pt = pt.GetElementType();

                object bound = null;
                if (pt.IsAssignableFrom(vt))
                {
                    bound = rawVal;
                }
                else if (pt == typeof(int) && (vt == typeof(short) || vt == typeof(byte) || vt == typeof(long)))
                {
                    bound = Convert.ToInt32(rawVal, CultureInfo.InvariantCulture);
                }
                else if (pt == typeof(string))
                {
                    bound = Convert.ToString(rawVal, CultureInfo.InvariantCulture);
                }
                else
                {
                    continue;
                }

                object[] args = new object[ps.Length];
                for (int p = 0; p < ps.Length; p++) args[p] = ps[p].IsOptional ? ps[p].DefaultValue : null;
                args[reqIdx] = bound;
                return new EnigmaMove { Method = m, Args = args, Label = m.Name + "(" + Convert.ToString(bound, CultureInfo.InvariantCulture) + ")" };
            }
            return null;
        }

        private static List<EnigmaMove> TryDiscoverExplicitSolutionPath(E2EContext ctx, Type enigmaType, List<MethodInfo> actionMethods)
        {
            object sample = ctx.Resolver.TryCreateInstance(enigmaType);
            if (sample == null || actionMethods.Count == 0) return null;

            string[] seqNames = new string[]
            {
                "ExpectedSequence", "TargetSequence", "SolutionSequence", "SolutionSteps",
                "RequiredSequence", "CorrectSequence", "WinningSequence",
                "GetSolution", "GetSolutionSteps", "GetExpectedSequence", "GetTargetSequence"
            };
            for (int i = 0; i < seqNames.Length; i++)
            {
                object seqObj = ctx.Resolver.GetMemberValue(sample, seqNames[i]);
                if (seqObj == null)
                {
                    object mRes;
                    string mErr;
                    if (ctx.Resolver.TryInvokeInstance(sample, seqNames[i], new object[0], out mRes, out mErr))
                        seqObj = mRes;
                    else if (ctx.Resolver.TryInvokeStatic(enigmaType, seqNames[i], new object[0], out mRes, out mErr))
                        seqObj = mRes;
                }
                if (seqObj != null && !(seqObj is string) && seqObj is IEnumerable en)
                {
                    List<EnigmaMove> path = new List<EnigmaMove>();
                    foreach (object item in en)
                    {
                        EnigmaMove mv = TryBindSingleValueMove(actionMethods, item);
                        if (mv == null) { path.Clear(); break; }
                        path.Add(mv);
                        if (path.Count > 24) break;
                    }
                    if (path.Count >= 2)
                    {
                        object testInst = ctx.Resolver.TryCreateInstance(enigmaType);
                        if (testInst != null)
                        {
                            bool ok = true;
                            for (int s = 0; s < path.Count; s++)
                            {
                                object ret;
                                string err;
                                if (!path[s].TryInvoke(testInst, out ret, out err)) { ok = false; break; }
                                bool solvedNow;
                                if (s == 0 && TryReadExplicitBoolSolved(enigmaType, testInst, out solvedNow) && solvedNow)
                                    return null; // 1-click solver caught by main path
                            }
                            bool solvedEnd;
                            if (ok && TryReadExplicitBoolSolved(enigmaType, testInst, out solvedEnd) && solvedEnd)
                                return path;
                        }
                    }
                }
            }

            string[] nextStepNames = new string[] { "NextExpectedStep", "ExpectedNextStep", "NextRequiredStep", "GetNextExpectedStep", "GetNextRequiredStep" };
            for (int i = 0; i < nextStepNames.Length; i++)
            {
                object probeInst = ctx.Resolver.TryCreateInstance(enigmaType);
                if (probeInst == null) break;
                List<EnigmaMove> guided = new List<EnigmaMove>();
                for (int step = 0; step < 20; step++)
                {
                    bool solvedNow;
                    if (TryReadExplicitBoolSolved(enigmaType, probeInst, out solvedNow) && solvedNow) break;
                    object nextVal = ctx.Resolver.GetMemberValue(probeInst, nextStepNames[i]);
                    if (nextVal == null)
                    {
                        object mRes;
                        string mErr;
                        if (ctx.Resolver.TryInvokeInstance(probeInst, nextStepNames[i], new object[0], out mRes, out mErr))
                            nextVal = mRes;
                    }
                    if (nextVal == null) { guided.Clear(); break; }
                    EnigmaMove mv = TryBindSingleValueMove(actionMethods, nextVal);
                    if (mv == null) { guided.Clear(); break; }
                    object ret;
                    string err;
                    if (!mv.TryInvoke(probeInst, out ret, out err)) { guided.Clear(); break; }
                    guided.Add(mv);
                }
                bool solvedGuided;
                if (guided.Count >= 2 && TryReadExplicitBoolSolved(enigmaType, probeInst, out solvedGuided) && solvedGuided)
                    return guided;
            }
            return null;
        }

        internal static EnigmaVerificationReport VerifyEnigmaFullBehavior(E2EContext ctx, Type enigmaType)
        {
            EnigmaVerificationReport rep = new EnigmaVerificationReport();
            object initInst = ctx.Resolver.TryCreateInstance(enigmaType);
            if (initInst == null) return rep;
            rep.Instantiated = true;

            bool initSolved;
            rep.HasIsSolved = TryReadExplicitBoolSolved(enigmaType, initInst, out initSolved);
            rep.InitialSolved = initSolved;

            string initHint;
            string initSave;
            string initBfsSig = CaptureEnigmaStateSignature(enigmaType, initInst, excludeCounters: true, out initHint, out initSave);
            string initFullHint;
            string initFullSave;
            string initFullSig = CaptureEnigmaStateSignature(enigmaType, initInst, excludeCounters: false, out initFullHint, out initFullSave);
            rep.InitialHint = initHint;

            string saveMethod;
            string rawSave;
            if (TryInvokeEnigmaSave(enigmaType, initInst, out rawSave, out saveMethod))
            {
                rep.SaveMethodName = saveMethod;
                rep.InitialSaveString = rawSave ?? "";
            }
            rep.HasDeserializationMethod = HasEnigmaDeserializationMethod(enigmaType);

            MethodInfo[] resetMethods = ctx.Resolver.FindMethods(enigmaType, "Reset", includeInstance: true);
            rep.HasResetMethod = resetMethods.Length > 0;

            List<MethodInfo> actionMethods = DiscoverEnigmaActionMethods(enigmaType);
            List<EnigmaMove> candidateMoves = BuildEnigmaCandidateMoves(enigmaType, initInst, actionMethods);

            if (candidateMoves.Count == 0)
            {
                rep.ActionError = "no_invocable_action_methods";
                return rep;
            }

            // Step 1: Always probe all depth-1 moves to verify non-1-click solving and detect observable state mutation
            HashSet<string> visited = new HashSet<string>(StringComparer.Ordinal);
            visited.Add(initBfsSig);
            Queue<List<EnigmaMove>> highQueue = new Queue<List<EnigmaMove>>();
            Queue<List<EnigmaMove>> normalQueue = new Queue<List<EnigmaMove>>();

            for (int m = 0; m < candidateMoves.Count; m++)
            {
                object probe = ctx.Resolver.TryCreateInstance(enigmaType);
                if (probe == null) break;
                object ret;
                string err;
                rep.InvocationsUsed++;
                if (!candidateMoves[m].TryInvoke(probe, out ret, out err))
                {
                    if (string.IsNullOrEmpty(rep.ActionError)) rep.ActionError = err;
                    continue;
                }
                if (!rep.ActionInvocable)
                {
                    rep.ActionInvocable = true;
                    rep.FirstInvokedActionName = candidateMoves[m].Label;
                }

                bool solved1;
                if (TryReadExplicitBoolSolved(enigmaType, probe, out solved1) && solved1)
                {
                    rep.SolvedInOneClick = true;
                    rep.OneClickMethod = candidateMoves[m].Label;
                    rep.ObservableStateMutated = true;
                    break;
                }

                string h1;
                string s1;
                string sig1 = CaptureEnigmaStateSignature(enigmaType, probe, excludeCounters: true, out h1, out s1);
                if (!string.Equals(sig1, initBfsSig, StringComparison.Ordinal))
                {
                    rep.ObservableStateMutated = true;
                    if (visited.Add(sig1))
                    {
                        List<EnigmaMove> path1 = new List<EnigmaMove> { candidateMoves[m] };
                        bool high = (ret is bool rb && rb) || !string.Equals(h1, initHint, StringComparison.Ordinal);
                        if (high) highQueue.Enqueue(path1); else normalQueue.Enqueue(path1);
                    }
                }
            }

            // Step 2: Find a valid multi-step solution (>= 2 steps) via explicit solution metadata OR bounded priority BFS
            List<EnigmaMove> winningPath = null;
            if (!rep.SolvedInOneClick)
            {
                winningPath = TryDiscoverExplicitSolutionPath(ctx, enigmaType, actionMethods);
            }

            if (!rep.SolvedInOneClick && winningPath == null)
            {
                const int maxDepth = 8;
                const int maxVisited = 256;
                const int maxInvocations = 3000;

                while ((highQueue.Count > 0 || normalQueue.Count > 0) &&
                       visited.Count < maxVisited &&
                       rep.InvocationsUsed < maxInvocations &&
                       winningPath == null)
                {
                    List<EnigmaMove> curPath = highQueue.Count > 0 ? highQueue.Dequeue() : normalQueue.Dequeue();
                    if (curPath.Count >= maxDepth) continue;

                    for (int m = 0; m < candidateMoves.Count && rep.InvocationsUsed < maxInvocations; m++)
                    {
                        object probe = ctx.Resolver.TryCreateInstance(enigmaType);
                        if (probe == null) break;
                        bool replayOk = true;
                        for (int s = 0; s < curPath.Count; s++)
                        {
                            object rTmp;
                            string eTmp;
                            if (!curPath[s].TryInvoke(probe, out rTmp, out eTmp)) { replayOk = false; break; }
                        }
                        if (!replayOk) continue;

                        object ret;
                        string err;
                        rep.InvocationsUsed++;
                        if (!candidateMoves[m].TryInvoke(probe, out ret, out err)) continue;

                        bool solvedNow;
                        if (TryReadExplicitBoolSolved(enigmaType, probe, out solvedNow) && solvedNow)
                        {
                            winningPath = new List<EnigmaMove>(curPath);
                            winningPath.Add(candidateMoves[m]);
                            rep.ObservableStateMutated = true;
                            break;
                        }

                        string hNow;
                        string sNow;
                        string sigNow = CaptureEnigmaStateSignature(enigmaType, probe, excludeCounters: true, out hNow, out sNow);
                        if (!string.Equals(sigNow, initBfsSig, StringComparison.Ordinal))
                            rep.ObservableStateMutated = true;

                        if (visited.Count < maxVisited && visited.Add(sigNow))
                        {
                            List<EnigmaMove> nextPath = new List<EnigmaMove>(curPath);
                            nextPath.Add(candidateMoves[m]);
                            bool high = (ret is bool rb && rb) || !string.Equals(hNow, initHint, StringComparison.Ordinal);
                            if (high) highQueue.Enqueue(nextPath); else normalQueue.Enqueue(nextPath);
                        }
                    }
                }
            }
            rep.StatesExplored = visited.Count;

            // Step 3: Replay winning path on a clean fresh instance -> verify solve, serialization round-trip, and Reset()
            if (winningPath != null && winningPath.Count >= 2 && !rep.SolvedInOneClick)
            {
                object verifyInst = ctx.Resolver.TryCreateInstance(enigmaType);
                if (verifyInst != null)
                {
                    bool replayOk = true;
                    for (int s = 0; s < winningPath.Count; s++)
                    {
                        object rTmp;
                        string eTmp;
                        if (!winningPath[s].TryInvoke(verifyInst, out rTmp, out eTmp)) { replayOk = false; break; }
                        bool solvedStep;
                        if (s == 0 && TryReadExplicitBoolSolved(enigmaType, verifyInst, out solvedStep) && solvedStep)
                        {
                            rep.SolvedInOneClick = true;
                            rep.OneClickMethod = winningPath[0].Label;
                            replayOk = false;
                            break;
                        }
                    }

                    bool solvedFinal;
                    if (replayOk && TryReadExplicitBoolSolved(enigmaType, verifyInst, out solvedFinal) && solvedFinal)
                    {
                        rep.SolvedInMultiStep = true;
                        rep.SolveStepCount = winningPath.Count;
                        rep.ObservableStateMutated = true;

                        string solvedHint;
                        string solvedSave;
                        string solvedBfsSig = CaptureEnigmaStateSignature(enigmaType, verifyInst, excludeCounters: true, out solvedHint, out solvedSave);
                        rep.SolvedSaveString = solvedSave ?? "";
                        rep.SaveStringChangedOnSolve = !string.IsNullOrWhiteSpace(solvedSave)
                            && !string.Equals(solvedSave, rep.InitialSaveString, StringComparison.Ordinal);

                        // Serialization round-trip on BOTH solved and initial save strings
                        if (string.IsNullOrWhiteSpace(rep.InitialSaveString) || string.IsNullOrWhiteSpace(solvedSave))
                        {
                            rep.SerializationDetail = "empty_save_string";
                        }
                        else if (!rep.SaveStringChangedOnSolve)
                        {
                            rep.SerializationDetail = "save_string_unchanged_after_solve";
                        }
                        else
                        {
                            object restoredSolved;
                            string deserM;
                            string deserErr;
                            if (!TryDeserializeEnigma(ctx, enigmaType, solvedSave, out restoredSolved, out deserM, out deserErr))
                            {
                                rep.SerializationDetail = "solved_deserialize_failed(" + deserErr + ")";
                            }
                            else
                            {
                                bool rs;
                                string resaved;
                                string rsM;
                                if (!TryReadExplicitBoolSolved(enigmaType, restoredSolved, out rs) || !rs)
                                {
                                    rep.SerializationDetail = "deserialized_solved_state_is_not_solved";
                                }
                                else if (!TryInvokeEnigmaSave(enigmaType, restoredSolved, out resaved, out rsM) || string.IsNullOrWhiteSpace(resaved))
                                {
                                    rep.SerializationDetail = "deserialized_resave_empty";
                                }
                                else
                                {
                                    object restoredInit;
                                    string deserM2;
                                    string deserErr2;
                                    bool ri;
                                    if (!TryDeserializeEnigma(ctx, enigmaType, rep.InitialSaveString, out restoredInit, out deserM2, out deserErr2) ||
                                        !TryReadExplicitBoolSolved(enigmaType, restoredInit, out ri) || ri)
                                    {
                                        rep.SerializationDetail = "initial_deserialize_failed(" + (deserErr2 ?? "solved_true") + ")";
                                    }
                                    else
                                    {
                                        rep.DeserializationRoundTripOk = true;
                                        rep.SerializationDetail = deserM;
                                    }
                                }
                            }
                        }

                        // Reset() on the solved instance MUST clear IsSolved AND restore initial state
                        if (rep.HasResetMethod)
                        {
                            object rDummy;
                            string rErr;
                            if (ctx.Resolver.TryInvokeInstance(verifyInst, "Reset", new object[0], out rDummy, out rErr))
                            {
                                rep.ResetSucceeded = true;
                                bool solvedAfterReset;
                                if (TryReadExplicitBoolSolved(enigmaType, verifyInst, out solvedAfterReset) && !solvedAfterReset)
                                {
                                    rep.ResetClearedSolved = true;
                                    string resetHint;
                                    string resetSave;
                                    string resetBfsSig = CaptureEnigmaStateSignature(enigmaType, verifyInst, excludeCounters: true, out resetHint, out resetSave);
                                    bool awayFromSolved = !string.Equals(resetBfsSig, solvedBfsSig, StringComparison.Ordinal)
                                        && !string.Equals(resetSave, solvedSave, StringComparison.Ordinal);
                                    bool matchesInit = string.Equals(resetBfsSig, initBfsSig, StringComparison.Ordinal);
                                    rep.ResetRestoredInitialState = awayFromSolved && matchesInit;
                                    if (!rep.ResetRestoredInitialState)
                                    {
                                        rep.ResetDetail = "state_did_not_revert_to_initial";
                                    }
                                    else
                                    {
                                        // Post-Reset() replay on verifyInst proves zero post-Reset soft-lock or dirty hidden state
                                        bool postResetReplayOk = true;
                                        bool postResetOneClick = false;
                                        for (int s = 0; s < winningPath.Count; s++)
                                        {
                                            object prRet;
                                            string prErr;
                                            if (!winningPath[s].TryInvoke(verifyInst, out prRet, out prErr))
                                            {
                                                postResetReplayOk = false;
                                                break;
                                            }
                                            bool prSolvedStep;
                                            if (s == 0 && TryReadExplicitBoolSolved(enigmaType, verifyInst, out prSolvedStep) && prSolvedStep)
                                            {
                                                postResetOneClick = true;
                                                postResetReplayOk = false;
                                                break;
                                            }
                                        }
                                        bool postResetSolvedFinal;
                                        if (postResetOneClick)
                                        {
                                            rep.ResetRestoredInitialState = false;
                                            rep.ResetDetail = "post_reset_solved_in_1_click";
                                        }
                                        else if (!postResetReplayOk || !TryReadExplicitBoolSolved(enigmaType, verifyInst, out postResetSolvedFinal) || !postResetSolvedFinal)
                                        {
                                            rep.ResetRestoredInitialState = false;
                                            rep.ResetDetail = "post_reset_replay_did_not_resolve";
                                        }
                                    }
                                }
                                else
                                {
                                    rep.ResetDetail = "still_solved_after_Reset";
                                }
                            }
                            else
                            {
                                rep.ResetDetail = "Reset_failed(" + rErr + ")";
                            }
                        }
                        else
                        {
                            rep.ResetDetail = "missing_Reset";
                        }
                    }
                }
            }
            else
            {
                // Still check Reset() so diagnostics clearly capture reset health even on unsolvable/1-click stubs
                if (rep.HasResetMethod)
                {
                    object rDummy;
                    string rErr;
                    if (ctx.Resolver.TryInvokeInstance(initInst, "Reset", new object[0], out rDummy, out rErr))
                    {
                        rep.ResetSucceeded = true;
                        bool solvedAfterReset;
                        rep.ResetClearedSolved = TryReadExplicitBoolSolved(enigmaType, initInst, out solvedAfterReset) && !solvedAfterReset;
                    }
                    else
                    {
                        rep.ResetDetail = "Reset_failed(" + rErr + ")";
                    }
                }
                else
                {
                    rep.ResetDetail = "missing_Reset";
                }

                if (string.IsNullOrWhiteSpace(rep.InitialSaveString))
                    rep.SerializationDetail = "empty_save_string";
                else if (!rep.HasDeserializationMethod)
                    rep.SerializationDetail = "missing_deserialization_method";
            }

            // Avoid unused local warning if initFullSig wasn't needed
            if (initFullSig == null) rep.StatesExplored = visited.Count;
            return rep;
        }
    }

    public sealed class Tier2BoundaryTests : IE2ETestModule
    {
        private static readonly Regex HexColorRegex = new Regex("^#[0-9A-Fa-f]{6}$", RegexOptions.Compiled);

        public void Register(IDictionary<string, Func<E2EContext, E2ECaseResult>> tests)
        {
            // A05 (3 C# tests)
            tests["T2-A05-01"] = Test_T2_A05_01_AttackTimingSpeedBoundaries;
            tests["T2-A05-02"] = Test_T2_A05_02_ComboPauseAndOutOfRangeReset;
            tests["T2-A05-03"] = Test_T2_A05_03_WeaponKindNoneAndInvalidFallback;

            // A06 (3 C# tests)
            tests["T2-A06-01"] = Test_T2_A06_01_NullUnknownAndCervicalExtremeClamps;
            tests["T2-A06-02"] = Test_T2_A06_02_ThreePhaseTimingExactBoundaries;
            tests["T2-A06-05"] = Test_T2_A06_05_ZeroForbiddenClipsAcrossAll22Classes;

            // A07 (5 C# tests)
            tests["T2-A07-01"] = Test_T2_A07_01_EffectiveCastSecondsExtremes;
            tests["T2-A07-02"] = Test_T2_A07_02_CastPushbackCapsStrictlyAtTwo;
            tests["T2-A07-03"] = Test_T2_A07_03_CastMovementModesAndSuperArmor;
            tests["T2-A07-04"] = Test_T2_A07_04_CastRulesNegativeAndNullRobustness;
            tests["T2-A07-05"] = Test_T2_A07_05_EightPhysicsSpellsMetadataBounds;

            // A08 (2 C# tests)
            tests["T2-A08-01"] = Test_T2_A08_01_VfxNullUnknownAndInvalidEnumFallback;
            tests["T2-A08-02"] = Test_T2_A08_02_VfxEveryArchetypeNumericAndHexBounds;

            // A09 (6 C# tests)
            tests["T2-A09-01"] = Test_T2_A09_01_ProgressionCurveBandEdgesAndEndgameCap;
            tests["T2-A09-02"] = Test_T2_A09_02_LevelGapRewardPolicyExactEdges;
            tests["T2-A09-03"] = Test_T2_A09_03_MonsterEquipmentDropRankBoundaries;
            tests["T2-A09-04"] = Test_T2_A09_04_DropTierExactBreakpointFlips;
            tests["T2-A09-05"] = Test_T2_A09_05_BlacksmithZeroResourcesCap17AndNullRejection;
            tests["T2-A09-06"] = Test_T2_A09_06_UnifiedJpScalingBoundaries;

            // A10 (4 C# tests)
            tests["T2-A10-01"] = Test_T2_A10_01_CosmicMapTrapDepletionDefeat;
            tests["T2-A10-02"] = Test_T2_A10_02_CosmicMapOutOfOrderAndFiveOfFiveStop;
            tests["T2-A10-03"] = Test_T2_A10_03_CosmicMapFivePercentBinomialRate;
            tests["T2-A10-04"] = Test_T2_A10_04_ArconteEterCooldownLockAndPressagioCaps;

            // A11 (2 C# tests)
            tests["T2-A11-01"] = Test_T2_A11_01_DreamWorldTierAndTimerClamps;
            tests["T2-A11-03"] = Test_T2_A11_03_SquadBattle96x96BoundsAndLv6UpgradeCap;

            // A12 (4 C# tests)
            tests["T2-A12-01"] = Test_T2_A12_01_KharDunPillarPuzzleFailureAndPartnerTakeover;
            tests["T2-A12-02"] = Test_T2_A12_02_SerpentTribunalPrereqHostileAndTimeout;
            tests["T2-A12-03"] = Test_T2_A12_03_VaelMoraAcidImmunityAndAbyssBoundaries;
            tests["T2-A12-04"] = Test_T2_A12_04_BossUniqueAmpulhetaVaelAndRankGates;

            // A13 (2 C# tests)
            tests["T2-A13-01"] = Test_T2_A13_01_Phase3To6EnigmaNegativeAndResetSafety;
            tests["T2-A13-04"] = Test_T2_A13_04_MiragemEntryLevelBridgeAndGapDamage;
        }

        // ---------------------------------------------------------------------
        // A05: Weapon Basic Attack Combos
        // ---------------------------------------------------------------------

        private static E2ECaseResult Test_T2_A05_01_AttackTimingSpeedBoundaries(E2EContext ctx)
        {
            const string id = "T2-A05-01";
            float[] speedInputs = new float[] { -1f, 0f, 0.6f, 1.39f, 1.40f, 1.79f, 1.80f, 5.0f };
            List<string> issues = new List<string>();

            for (int i = 0; i < speedInputs.Length; i++)
            {
                float s = speedInputs[i];
                float sf = AttackTimingRules.SpeedFactor(s, 1.0f);
                if (!E2E2ContractHelpers.IsFinite(sf) || sf < AttackTimingRules.MinSpeedFactor || sf > AttackTimingRules.MaxSpeedFactor)
                    issues.Add("SpeedFactor(" + s + ")=" + sf + " out of [0.6,2.2]");

                int cl = AttackTimingRules.ComboLength(s);
                float pm = AttackTimingRules.ComboPowerMultiplier(0, cl);
                if (!E2E2ContractHelpers.IsFinite(pm) || pm <= 0f)
                    issues.Add("ComboPowerMultiplier(" + s + ")=" + pm);
            }

            if (AttackTimingRules.ComboLength(1.39f) != 1) issues.Add("ComboLength(1.39)!=1");
            if (AttackTimingRules.ComboLength(1.40f) != 2) issues.Add("ComboLength(1.40)!=2");
            if (AttackTimingRules.ComboLength(1.79f) != 2) issues.Add("ComboLength(1.79)!=2");
            if (AttackTimingRules.ComboLength(1.80f) != 3) issues.Add("ComboLength(1.80)!=3");

            float sfZeroBase = AttackTimingRules.SpeedFactor(1.5f, 0f);
            if (!E2E2ContractHelpers.IsFinite(sfZeroBase) || sfZeroBase != 1f)
                issues.Add("SpeedFactor(1.5,0)=" + sfZeroBase);

            if (issues.Count > 0)
            {
                return ctx.Fail(id, "AttackTimingRules numeric boundaries failed: " + string.Join("; ", issues));
            }

            MethodInfo[] methods = ctx.Resolver.FindMethods(typeof(AttackTimingRules), "NextVisualComboStep", includeInstance: false);
            if (methods.Length == 0)
            {
                return ctx.MissingContractFail(id, "FAIL_UNTIL_M2", "AttackTimingRules.NextVisualComboStep",
                    "SpeedFactor & ComboLength boundaries OK, but visual 3-step method absent");
            }

            List<string> visualErrors = new List<string>();
            float[] cycleDurations = new float[] { 1.6f, 1.0f, 0.7f, 0.5f };
            for (int i = 0; i < cycleDurations.Length; i++)
            {
                int s1, s2, s3;
                bool used4;
                string err;
                if (!E2E2ContractHelpers.TryInvokeNextVisualComboStep(ctx, 0, 0.2f, cycleDurations[i], 3, out s1, out used4, out err) ||
                    !E2E2ContractHelpers.TryInvokeNextVisualComboStep(ctx, s1, 0.2f, cycleDurations[i], 3, out s2, out used4, out err) ||
                    !E2E2ContractHelpers.TryInvokeNextVisualComboStep(ctx, s2, 0.2f, cycleDurations[i], 3, out s3, out used4, out err))
                {
                    visualErrors.Add("invoke_failed:" + err);
                    break;
                }
                if (s1 != 1 || s2 != 2 || s3 != 0)
                    visualErrors.Add("cycle(" + cycleDurations[i] + "):0->" + s1 + "->" + s2 + "->" + s3);
            }

            string ev = MiniJson.Obj(
                ("speed_samples", MiniJson.Int(speedInputs.Length)),
                ("visual_errors", MiniJson.StrArray(visualErrors))
            );
            if (visualErrors.Count > 0)
            {
                return ctx.ProgressiveFail(id, "FAIL_UNTIL_M2", "NextVisualComboStep failed across speed boundaries: " + string.Join(", ", visualErrors), ev);
            }
            return ctx.Pass(id, "AttackTimingRules speed clamping [0.6,2.2], ComboLength breakpoints, and visual 0->1->2->0 cycling verified", ev);
        }

        private static E2ECaseResult Test_T2_A05_02_ComboPauseAndOutOfRangeReset(E2EContext ctx)
        {
            const string id = "T2-A05-02";
            List<string> baseIssues = new List<string>();
            if (AttackTimingRules.NextComboStep(-1, 0.2f, 1.0f, 3) != 0) baseIssues.Add("NextComboStep(-1)!=0");
            if (AttackTimingRules.NextComboStep(1, 1.65f, 1.0f, 3) != 0) baseIssues.Add("NextComboStep(pause>cycle+0.6)!=0");
            if (AttackTimingRules.NextComboStep(1, 0.5f, 1.0f, 3) != 2) baseIssues.Add("NextComboStep(rapid)!=2");
            if (AttackTimingRules.NextComboStep(2, 0.5f, 1.0f, 3) != 0) baseIssues.Add("NextComboStep(wrap)!=0");

            if (baseIssues.Count > 0)
                return ctx.Fail(id, "AttackTimingRules.NextComboStep invariants failed: " + string.Join(", ", baseIssues));

            MethodInfo[] methods = ctx.Resolver.FindMethods(typeof(AttackTimingRules), "NextVisualComboStep", includeInstance: false);
            if (methods.Length == 0)
                return ctx.MissingContractFail(id, "FAIL_UNTIL_M2", "AttackTimingRules.NextVisualComboStep");

            List<string> issues = new List<string>();
            int negRes, highRes, pauseRes, r1, r2, r3;
            bool used4;
            string err;
            if (!E2E2ContractHelpers.TryInvokeNextVisualComboStep(ctx, -1, 0.2f, 1.0f, 3, out negRes, out used4, out err))
                return ctx.ProgressiveFail(id, "FAIL_UNTIL_M2", "NextVisualComboStep(-1) failed: " + err);
            if (negRes != 0) issues.Add("prev=-1 returned " + negRes + " (expected 0)");

            E2E2ContractHelpers.TryInvokeNextVisualComboStep(ctx, 99, 0.2f, 1.0f, 3, out highRes, out used4, out err);
            if (highRes < 0 || highRes >= 3) issues.Add("prev=99 returned out-of-range " + highRes);

            if (used4)
            {
                E2E2ContractHelpers.TryInvokeNextVisualComboStep(ctx, 1, 2.0f, 1.0f, 3, out pauseRes, out used4, out err);
                if (pauseRes != 0) issues.Add("pause 2.0s > cycle+0.6s returned " + pauseRes + " (expected 0)");
            }

            E2E2ContractHelpers.TryInvokeNextVisualComboStep(ctx, 0, 0.2f, 1.0f, 3, out r1, out used4, out err);
            E2E2ContractHelpers.TryInvokeNextVisualComboStep(ctx, r1, 0.2f, 1.0f, 3, out r2, out used4, out err);
            E2E2ContractHelpers.TryInvokeNextVisualComboStep(ctx, r2, 0.2f, 1.0f, 3, out r3, out used4, out err);
            if (r1 != 1 || r2 != 2 || r3 != 0)
                issues.Add("rapid sequence got 0->" + r1 + "->" + r2 + "->" + r3);

            string ev = MiniJson.Obj(
                ("used_4arg", MiniJson.Bool(used4)),
                ("neg_res", MiniJson.Int(negRes)),
                ("high_res", MiniJson.Int(highRes)),
                ("issues", MiniJson.StrArray(issues))
            );
            if (issues.Count > 0)
                return ctx.ProgressiveFail(id, "FAIL_UNTIL_M2", "NextVisualComboStep boundary reset issues: " + string.Join("; ", issues), ev);
            return ctx.Pass(id, "NextComboStep & NextVisualComboStep reset cleanly on -1, out-of-range, and pause while cycling 0->1->2->0", ev);
        }

        private static E2ECaseResult Test_T2_A05_03_WeaponKindNoneAndInvalidFallback(E2EContext ctx)
        {
            const string id = "T2-A05-03";
            List<string> issues = new List<string>();
            WeaponBasicAttackProfile noneProf = WeaponBasicAttackDynamics.ResolveForWeaponKind(WeaponKind.None);
            WeaponBasicAttackProfile badProf = WeaponBasicAttackDynamics.ResolveForWeaponKind((WeaponKind)999);
            if (noneProf == null) issues.Add("ResolveForWeaponKind(None) returned null");
            if (badProf == null) issues.Add("ResolveForWeaponKind(999) returned null");

            AttackTempoClass tNone = AttackTimingRules.TempoFor(WeaponKind.None);
            AttackTempoClass tBad = AttackTimingRules.TempoFor((WeaponKind)999);
            if (tNone != AttackTempoClass.Standard) issues.Add("TempoFor(None)=" + tNone);
            if (tBad != AttackTempoClass.Standard) issues.Add("TempoFor(999)=" + tBad);

            AttackSwingTiming zeroFit = AttackTimingRules.FitClip(0f, 0f, 0.4f, 0.6f, 0f, 0.2f);
            if (zeroFit.Valid) issues.Add("FitClip(0, ..., 0) should return Valid=false");
            if (!E2E2ContractHelpers.IsFinite(zeroFit.Playback) || !E2E2ContractHelpers.IsFinite(zeroFit.DurationSeconds))
                issues.Add("FitClip(0) produced non-finite values");

            AttackSwingTiming validFit = AttackTimingRules.FitClip(1.2f, 0f, 0.35f, 0.65f, 1.0f, 0.3f);
            if (!validFit.Valid || !E2E2ContractHelpers.IsFinite(validFit.ImpactSeconds) || validFit.DurationSeconds < 0.99f)
                issues.Add("FitClip(valid) failed");

            string ev = MiniJson.Obj(
                ("none_prof_ok", MiniJson.Bool(noneProf != null)),
                ("bad_prof_ok", MiniJson.Bool(badProf != null)),
                ("zero_fit_valid", MiniJson.Bool(zeroFit.Valid)),
                ("issues", MiniJson.StrArray(issues))
            );
            if (issues.Count > 0)
                return ctx.Fail(id, "WeaponKind.None / (WeaponKind)999 / FitClip(0) fallback failed: " + string.Join("; ", issues), ev);
            return ctx.Pass(id, "WeaponKind.None, invalid enum 999, and FitClip(0) return safe deterministic fallbacks with 0 exceptions", ev);
        }

        // ---------------------------------------------------------------------
        // A06: 22 Arcana Classes Skill Animations
        // ---------------------------------------------------------------------

        private static E2ECaseResult Test_T2_A06_01_NullUnknownAndCervicalExtremeClamps(E2EContext ctx)
        {
            const string id = "T2-A06-01";
            List<string> issues = new List<string>();

            if (ArcanaClassAnimationProfileCatalog.GetProfile(null) != null) issues.Add("GetProfile(null)!=null");
            if (ArcanaClassAnimationProfileCatalog.GetProfile("   ") != null) issues.Add("GetProfile(whitespace)!=null");
            if (ArcanaClassAnimationProfileCatalog.GetProfile("unknown_999") != null) issues.Add("GetProfile(unknown_999)!=null");

            ArcanaSpellAnimationSpec s1 = ArcanaClassAnimationProfileCatalog.ResolveSpellAnimation(null, null);
            ArcanaSpellAnimationSpec s2 = ArcanaClassAnimationProfileCatalog.ResolveSpellAnimation("", "");
            ArcanaSpellAnimationSpec s3 = ArcanaClassAnimationProfileCatalog.ResolveSpellAnimation("unknown_sk", "unknown_cls");
            ArcanaSpellAnimationSpec[] fallbacks = new ArcanaSpellAnimationSpec[] { s1, s2, s3 };
            for (int i = 0; i < fallbacks.Length; i++)
            {
                if (fallbacks[i] == null || string.IsNullOrWhiteSpace(fallbacks[i].ClipName) || !fallbacks[i].Timing.IsValidThreePhase)
                    issues.Add("ResolveSpellAnimation fallback #" + i + " invalid");
            }

            CervicalClampResult c1 = CervicalClampMath.ComputeClampedCervicalAngles(720f, -500f, 360f, -720f, 500f, -360f);
            CervicalClampResult c2 = CervicalClampMath.ComputeClampedCervicalAngles(150f, 90f, 80f, 150f, -90f, -80f);
            CervicalClampResult[] clamps = new CervicalClampResult[] { c1, c2 };
            for (int i = 0; i < clamps.Length; i++)
            {
                CervicalClampResult c = clamps[i];
                if (!E2E2ContractHelpers.IsFinite(c.NeckYawDeg) || !E2E2ContractHelpers.IsFinite(c.HeadYawDeg))
                    issues.Add("Cervical#" + i + ":non_finite");
                if (Math.Abs(c.NeckYawDeg) > CervicalClampMath.MaxNeckYawDeg + 0.01f ||
                    Math.Abs(c.NeckPitchDeg) > CervicalClampMath.MaxNeckPitchDeg + 0.01f ||
                    Math.Abs(c.NeckRollDeg) > CervicalClampMath.MaxNeckRollDeg + 0.01f)
                    issues.Add("Cervical#" + i + ":neck_exceeded");
                if (Math.Abs(c.HeadYawDeg) > CervicalClampMath.MaxHeadYawDeg + 0.01f ||
                    Math.Abs(c.HeadPitchDeg) > CervicalClampMath.MaxHeadPitchDeg + 0.01f ||
                    Math.Abs(c.HeadRollDeg) > CervicalClampMath.MaxHeadRollDeg + 0.01f)
                    issues.Add("Cervical#" + i + ":head_exceeded");
                if (Math.Abs(c.TotalCervicalYawDeg) > CervicalClampMath.MaxCombinedCervicalYawDeg + 0.01f)
                    issues.Add("Cervical#" + i + ":combined_yaw=" + c.TotalCervicalYawDeg);
            }

            string ev = MiniJson.Obj(
                ("c2_neck_yaw", MiniJson.Num(c2.NeckYawDeg)),
                ("c2_head_yaw", MiniJson.Num(c2.HeadYawDeg)),
                ("c2_total_yaw", MiniJson.Num(c2.TotalCervicalYawDeg)),
                ("issues", MiniJson.StrArray(issues))
            );
            if (issues.Count > 0)
                return ctx.Fail(id, "Null/unknown profile or cervical extreme clamp failed: " + string.Join("; ", issues), ev);
            return ctx.Pass(id, "Null/unknown Arcana profile & spell fallbacks and physiological CervicalClampMath bounds verified", ev);
        }

        private static E2ECaseResult Test_T2_A06_02_ThreePhaseTimingExactBoundaries(E2EContext ctx)
        {
            const string id = "T2-A06-02";
            List<string> issues = new List<string>();
            int timingsChecked = 0;

            Action<string, AnimationThreePhaseTiming> checkTiming = delegate(string label, AnimationThreePhaseTiming t)
            {
                timingsChecked++;
                bool ok = E2E2ContractHelpers.IsFinite(t.AnticipationEnd01)
                    && E2E2ContractHelpers.IsFinite(t.ImpactOrPeak01)
                    && E2E2ContractHelpers.IsFinite(t.RecoveryStart01)
                    && E2E2ContractHelpers.IsFinite(t.DurationSeconds)
                    && t.AnticipationEnd01 > 0.05f
                    && t.ImpactOrPeak01 > t.AnticipationEnd01 + 0.04f
                    && t.RecoveryStart01 >= t.ImpactOrPeak01 + 0.03f
                    && t.RecoveryStart01 < 0.96f
                    && t.DurationSeconds >= 0.40f
                    && t.IsValidThreePhase;
                if (!ok)
                {
                    issues.Add(label + "(a=" + t.AnticipationEnd01 + ",p=" + t.ImpactOrPeak01 + ",r=" + t.RecoveryStart01 + ",d=" + t.DurationSeconds + ")");
                }
            };

            foreach (ArcanaClassDefinition cls in AetherChroniclesCatalog.AllClasses)
            {
                ArcanaClassAnimationProfile prof = ArcanaClassAnimationProfileCatalog.GetProfile(cls.Id);
                if (prof == null)
                {
                    issues.Add(cls.Id + ":null_profile");
                    continue;
                }
                if (prof.ComboSteps != null)
                {
                    for (int c = 0; c < prof.ComboSteps.Length; c++)
                        checkTiming(cls.Id + ".combo" + c, prof.ComboSteps[c].Timing);
                }
                if (prof.DefaultSpellSpec != null)
                    checkTiming(cls.Id + ".defaultSpell", prof.DefaultSpellSpec.Timing);

                for (int s = 0; s < cls.ActiveSkills.Count; s++)
                {
                    ArcanaSpellAnimationSpec sp = ArcanaClassAnimationProfileCatalog.ResolveSpellAnimation(cls.ActiveSkills[s].Id, cls.Id);
                    if (sp == null)
                        issues.Add(cls.Id + "/" + cls.ActiveSkills[s].Id + ":null_spec");
                    else
                        checkTiming(cls.Id + "/" + cls.ActiveSkills[s].Id, sp.Timing);
                }
            }

            string ev = MiniJson.Obj(
                ("timings_checked", MiniJson.Int(timingsChecked)),
                ("issues", MiniJson.StrArray(issues.Take(15)))
            );
            if (timingsChecked < 200 || issues.Count > 0)
                return ctx.Fail(id, "Three-phase timing boundary failure (" + issues.Count + " issues across " + timingsChecked + " timings): " + string.Join(", ", issues.Take(6)), ev);
            return ctx.Pass(id, "All " + timingsChecked + " combo & spell 3-phase timings strictly satisfy biomechanical bounds", ev);
        }

        private static E2ECaseResult Test_T2_A06_05_ZeroForbiddenClipsAcrossAll22Classes(E2EContext ctx)
        {
            const string id = "T2-A06-05";
            string[] forbiddenTokens = new string[] { "blessing", "kneel", "pray", "sitting", "dying", "death" };
            ArcanaAttitudeKind[] attitudes = (ArcanaAttitudeKind[])Enum.GetValues(typeof(ArcanaAttitudeKind));
            List<string> hits = new List<string>();
            int clipsChecked = 0;

            Action<string, string> checkClip = delegate(string label, string clip)
            {
                clipsChecked++;
                if (string.IsNullOrWhiteSpace(clip))
                {
                    hits.Add(label + ":empty");
                    return;
                }
                if (ArcanaClassAnimationProfileCatalog.IsForbiddenCombatOrSpellClip(clip))
                    hits.Add(label + ":catalog_forbidden(" + clip + ")");
                for (int t = 0; t < forbiddenTokens.Length; t++)
                {
                    if (clip.IndexOf(forbiddenTokens[t], StringComparison.OrdinalIgnoreCase) >= 0)
                        hits.Add(label + ":token_" + forbiddenTokens[t] + "(" + clip + ")");
                }
            };

            foreach (ArcanaClassDefinition cls in AetherChroniclesCatalog.AllClasses)
            {
                ArcanaClassAnimationProfile prof = ArcanaClassAnimationProfileCatalog.GetProfile(cls.Id);
                if (prof == null) { hits.Add(cls.Id + ":null_profile"); continue; }

                ArcanaGenderAnimationSet[] gsets = new ArcanaGenderAnimationSet[] { prof.Male, prof.Female };
                for (int g = 0; g < gsets.Length; g++)
                {
                    string gl = g == 0 ? "M" : "F";
                    if (gsets[g] == null) { hits.Add(cls.Id + "." + gl + ":null"); continue; }
                    checkClip(cls.Id + "." + gl + ".Explore", gsets[g].ExplorationIdleClip);
                    checkClip(cls.Id + "." + gl + ".Combat", gsets[g].CombatStanceClip);
                    for (int a = 0; a < attitudes.Length; a++)
                        checkClip(cls.Id + "." + gl + "." + attitudes[a], gsets[g].ResolveAttitudeClip(attitudes[a]));
                }
                if (prof.ComboSteps != null)
                {
                    for (int c = 0; c < prof.ComboSteps.Length; c++)
                        checkClip(cls.Id + ".Combo" + c, prof.ComboSteps[c].ClipName);
                }
                for (int s = 0; s < cls.ActiveSkills.Count; s++)
                {
                    ArcanaSpellAnimationSpec sp = ArcanaClassAnimationProfileCatalog.ResolveSpellAnimation(cls.ActiveSkills[s].Id, cls.Id);
                    checkClip(cls.Id + "/" + cls.ActiveSkills[s].Id, sp != null ? sp.ClipName : "");
                }
            }

            string ev = MiniJson.Obj(
                ("clips_checked", MiniJson.Int(clipsChecked)),
                ("forbidden_hits", MiniJson.StrArray(hits.Take(15)))
            );
            if (hits.Count > 0)
                return ctx.Fail(id, "Found " + hits.Count + " forbidden clip(s) across 22 classes: " + string.Join(", ", hits.Take(6)), ev);
            return ctx.Pass(id, "0 forbidden clips (blessing/kneel/pray/sitting/dying/death) across " + clipsChecked + " checked Arcana clips", ev);
        }

        // ---------------------------------------------------------------------
        // A07: Real-Time Casting Time Engine & Physics-Defying Spells
        // ---------------------------------------------------------------------

        private static E2ECaseResult Test_T2_A07_01_EffectiveCastSecondsExtremes(E2EContext ctx)
        {
            const string id = "T2-A07-01";
            Type castRules = ctx.Resolver.FindType("PlanetDiscover.Core.Combat.SkillCastRules");
            if (castRules == null)
                return ctx.MissingContractFail(id, "FAIL_UNTIL_M3", "PlanetDiscover.Core.Combat.SkillCastRules");

            CombatUnitState zeroUnit = new CombatUnitState { Dexterity = 0, SpeedStat = 0 };
            CombatUnitState normUnit = new CombatUnitState { Dexterity = 15, SpeedStat = 15 };
            CombatUnitState maxUnit = new CombatUnitState { Dexterity = 999, SpeedStat = 999 };
            CombatUnitState hasteUnit = new CombatUnitState { Dexterity = 15, SpeedStat = 15 };
            hasteUnit.Statuses.Add(new ActiveStatusEffect { Type = StatusEffectType.Haste, RemainingSeconds = 10f });
            CombatUnitState slowUnit = new CombatUnitState { Dexterity = 15, SpeedStat = 15 };
            slowUnit.Statuses.Add(new ActiveStatusEffect { Type = StatusEffectType.Slow, RemainingSeconds = 10f });
            CombatUnitState bothUnit = new CombatUnitState { Dexterity = 15, SpeedStat = 15 };
            bothUnit.Statuses.Add(new ActiveStatusEffect { Type = StatusEffectType.Haste, RemainingSeconds = 10f });
            bothUnit.Statuses.Add(new ActiveStatusEffect { Type = StatusEffectType.Slow, RemainingSeconds = 10f });

            CombatUnitState[] units = new CombatUnitState[] { zeroUnit, normUnit, maxUnit, hasteUnit, slowUnit, bothUnit };
            string[] uLabels = new string[] { "zero", "norm", "max999", "haste", "slow", "haste+slow" };
            float[] bases = new float[] { 0.55f, 1.50f, 2.40f };
            List<string> issues = new List<string>();

            for (int b = 0; b < bases.Length; b++)
            {
                float baseSec = bases[b];
                float minBound = Math.Max(0.20f, baseSec * 0.30f) - 0.001f;
                float maxBound = baseSec * 1.75f + 0.001f;
                float[] vals = new float[units.Length];
                for (int u = 0; u < units.Length; u++)
                {
                    object r;
                    string err;
                    if (!ctx.Resolver.TryInvokeStatic(castRules, "ComputeEffectiveCastSeconds", new object[] { units[u], baseSec }, out r, out err))
                        return ctx.ProgressiveFail(id, "FAIL_UNTIL_M3", "ComputeEffectiveCastSeconds failed: " + err);
                    float v = Convert.ToSingle(r, CultureInfo.InvariantCulture);
                    vals[u] = v;
                    if (!E2E2ContractHelpers.IsFinite(v) || v <= 0f || v < minBound || v > maxBound)
                        issues.Add("base=" + baseSec + "," + uLabels[u] + "=" + v.ToString("F3", CultureInfo.InvariantCulture));
                }
                // max999 (idx 2) < norm (idx 1) < slow (idx 4), and haste (idx 3) < norm (idx 1)
                if (!(vals[2] < vals[1] && vals[3] < vals[1] && vals[1] < vals[4]))
                    issues.Add("ordering_broken_base_" + baseSec + "(max=" + vals[2] + ",haste=" + vals[3] + ",norm=" + vals[1] + ",slow=" + vals[4] + ")");
            }

            string ev = MiniJson.Obj(("issues", MiniJson.StrArray(issues.Take(12))));
            if (issues.Count > 0)
                return ctx.ProgressiveFail(id, "FAIL_UNTIL_M3", "ComputeEffectiveCastSeconds extreme bounds failed: " + string.Join("; ", issues.Take(5)), ev);
            return ctx.Pass(id, "ComputeEffectiveCastSeconds bounded cleanly across DEX/Speed 0..999, Haste, Slow & Haste+Slow", ev);
        }

        private static E2ECaseResult Test_T2_A07_02_CastPushbackCapsStrictlyAtTwo(E2EContext ctx)
        {
            const string id = "T2-A07-02";
            Type castRules = ctx.Resolver.FindType("PlanetDiscover.Core.Combat.SkillCastRules");
            Type stateType = ctx.Resolver.FindType("PlanetDiscover.Core.Combat.ActiveCastState");
            if (castRules == null || stateType == null)
                return ctx.MissingContractFail(id, "FAIL_UNTIL_M3", "SkillCastRules / ActiveCastState");

            MethodInfo advance = E2E2ContractHelpers.FindTryAdvanceCastMethod(ctx, castRules);
            if (advance == null)
                return ctx.ProgressiveFail(id, "FAIL_UNTIL_M3", "TryAdvanceCast 6-arg signature missing");

            object freshSpec = E2E2ContractHelpers.CreateFreshCastSpec(ctx, 1.50f, "SlowWalk35", false, true, 0.15f, 2, "GravityInversion");
            object state = E2E2ContractHelpers.CreateActiveCastState(ctx, castRules, stateType, freshSpec, 1.50f);
            if (freshSpec == null || state == null)
                return ctx.ProgressiveFail(id, "FAIL_UNTIL_M3", "Could not instantiate SkillCastSpec/ActiveCastState");

            string lastPhase = "";
            float elapsed = 0f;
            for (int tick = 0; tick < 35; tick++)
            {
                bool tookHit = tick >= 3 && tick < 8; // 5 mid-cast hits -> only first 2 add 0.15s each (= 0.30s total) under both pushback models
                object[] args = new object[] { state, 0.10f, false, false, tookHit, null };
                advance.Invoke(null, args);
                state = args[0];
                elapsed += 0.10f;
                lastPhase = Convert.ToString(args[5], CultureInfo.InvariantCulture) ?? "";
                if (string.Equals(lastPhase, "Completed", StringComparison.OrdinalIgnoreCase))
                    break;
            }

            string ev = MiniJson.Obj(
                ("last_phase", MiniJson.Str(lastPhase)),
                ("elapsed_with_5_hits", MiniJson.Num(Math.Round(elapsed, 3))),
                ("expected_window", MiniJson.Str("1.68..1.92"))
            );
            if (!string.Equals(lastPhase, "Completed", StringComparison.OrdinalIgnoreCase) || elapsed < 1.68f || elapsed > 1.92f)
            {
                return ctx.ProgressiveFail(id, "FAIL_UNTIL_M3",
                    "5 hits during 1.50s cast completed at " + elapsed.ToString("F2", CultureInfo.InvariantCulture) + "s (expected ~1.80s with 2x0.15s cap, phase=" + lastPhase + ")", ev);
            }
            return ctx.Pass(id, "5 hits during 1.50s cast strictly capped pushback at 2x0.15s (completed at " + elapsed.ToString("F2", CultureInfo.InvariantCulture) + "s)", ev);
        }

        private static E2ECaseResult Test_T2_A07_03_CastMovementModesAndSuperArmor(E2EContext ctx)
        {
            const string id = "T2-A07-03";
            Type castRules = ctx.Resolver.FindType("PlanetDiscover.Core.Combat.SkillCastRules");
            Type stateType = ctx.Resolver.FindType("PlanetDiscover.Core.Combat.ActiveCastState");
            Type modeType = ctx.Resolver.FindType("PlanetDiscover.Core.Combat.CastMovementMode");
            if (castRules == null || stateType == null || modeType == null)
                return ctx.MissingContractFail(id, "FAIL_UNTIL_M3", "SkillCastRules / ActiveCastState / CastMovementMode");

            string[] requiredModes = new string[] { "Full", "SlowWalk35", "Rooted", "SuperArmorRooted" };
            List<string> missingModes = new List<string>();
            for (int i = 0; i < requiredModes.Length; i++)
            {
                if (!ctx.Resolver.HasEnumValue(modeType, requiredModes[i]))
                    missingModes.Add(requiredModes[i]);
            }
            if (missingModes.Count > 0)
                return ctx.ProgressiveFail(id, "FAIL_UNTIL_M3", "CastMovementMode missing values: " + string.Join(", ", missingModes));

            MethodInfo advance = E2E2ContractHelpers.FindTryAdvanceCastMethod(ctx, castRules);
            if (advance == null)
                return ctx.ProgressiveFail(id, "FAIL_UNTIL_M3", "TryAdvanceCast 6-arg signature missing");

            List<string> issues = new List<string>();

            // 1. Full (CancelOnMove=false) survives moved=true
            object fullSpec = E2E2ContractHelpers.CreateFreshCastSpec(ctx, 1.0f, "Full", false, true, 0.15f, 2, "GravityInversion");
            object fullSt = fullSpec != null ? E2E2ContractHelpers.CreateActiveCastState(ctx, castRules, stateType, fullSpec, 1.0f) : null;
            string fullPhase = "";
            if (fullSpec == null || fullSt == null)
            {
                issues.Add("Full_state_instantiation_failed");
            }
            else
            {
                object[] fullArgs = new object[] { fullSt, 0.25f, true, false, false, null };
                advance.Invoke(null, fullArgs);
                fullPhase = Convert.ToString(fullArgs[5], CultureInfo.InvariantCulture) ?? "";
                if (string.Equals(fullPhase, "Interrupted", StringComparison.OrdinalIgnoreCase))
                    issues.Add("Full_interrupted_on_move");
            }

            // 2. SlowWalk35 (CancelOnMove=false) survives moved=true
            object walkSpec = E2E2ContractHelpers.CreateFreshCastSpec(ctx, 1.0f, "SlowWalk35", false, true, 0.15f, 2, "GravityInversion");
            object walkSt = walkSpec != null ? E2E2ContractHelpers.CreateActiveCastState(ctx, castRules, stateType, walkSpec, 1.0f) : null;
            string walkPhase = "";
            if (walkSpec == null || walkSt == null)
            {
                issues.Add("SlowWalk35_state_instantiation_failed");
            }
            else
            {
                object[] walkArgs = new object[] { walkSt, 0.25f, true, false, false, null };
                advance.Invoke(null, walkArgs);
                walkPhase = Convert.ToString(walkArgs[5], CultureInfo.InvariantCulture) ?? "";
                if (string.Equals(walkPhase, "Interrupted", StringComparison.OrdinalIgnoreCase))
                    issues.Add("SlowWalk35_interrupted_on_move");
            }

            // 3. Rooted (CancelOnMove=true) interrupts on moved=true with 0 resource loss
            object rootSpec = E2E2ContractHelpers.CreateFreshCastSpec(ctx, 1.0f, "Rooted", true, true, 0.15f, 2, "GravityInversion");
            object rootSt = rootSpec != null ? E2E2ContractHelpers.CreateActiveCastState(ctx, castRules, stateType, rootSpec, 1.0f) : null;
            string rootPhase = "";
            if (rootSpec == null || rootSt == null)
            {
                issues.Add("Rooted_state_instantiation_failed");
            }
            else
            {
                object[] rootArgs = new object[] { rootSt, 0.25f, true, false, false, null };
                advance.Invoke(null, rootArgs);
                rootPhase = Convert.ToString(rootArgs[5], CultureInfo.InvariantCulture) ?? "";
                bool? rootConsumed = E2E2ContractHelpers.TryReadResourceConsumedFlag(ctx, rootArgs[0]);
                if (!string.Equals(rootPhase, "Interrupted", StringComparison.OrdinalIgnoreCase))
                    issues.Add("Rooted_did_not_interrupt_on_move(" + rootPhase + ")");
                if (rootConsumed.HasValue && rootConsumed.Value)
                    issues.Add("Rooted_interrupt_consumed_resources");
            }

            // 4. Hard CC interrupts when InterruptibleByHardCc=true
            object ccSt = walkSpec != null ? E2E2ContractHelpers.CreateActiveCastState(ctx, castRules, stateType, walkSpec, 1.0f) : null;
            string ccPhase = "";
            if (ccSt == null)
            {
                issues.Add("HardCc_state_instantiation_failed");
            }
            else
            {
                object[] ccArgs = new object[] { ccSt, 0.25f, false, true, false, null };
                advance.Invoke(null, ccArgs);
                ccPhase = Convert.ToString(ccArgs[5], CultureInfo.InvariantCulture) ?? "";
                if (!string.Equals(ccPhase, "Interrupted", StringComparison.OrdinalIgnoreCase))
                    issues.Add("HardCc_did_not_interrupt(" + ccPhase + ")");
            }

            // 5. SuperArmorRooted ignores tookHit=true mid-cast pushback (completes in ~1.00s, NOT 1.30s)
            object saSpec = E2E2ContractHelpers.CreateFreshCastSpec(ctx, 1.0f, "SuperArmorRooted", false, true, 0.15f, 2, "GravityInversion");
            object saSt = saSpec != null ? E2E2ContractHelpers.CreateActiveCastState(ctx, castRules, stateType, saSpec, 1.0f) : null;
            float saElapsed = 0f;
            string saPhase = "";
            if (saSpec == null || saSt == null)
            {
                issues.Add("SuperArmorRooted_state_instantiation_failed");
            }
            else
            {
                for (int tick = 0; tick < 20; tick++)
                {
                    object[] saArgs = new object[] { saSt, 0.10f, false, false, tick >= 3 && tick < 6, null };
                    advance.Invoke(null, saArgs);
                    saSt = saArgs[0];
                    saElapsed += 0.10f;
                    saPhase = Convert.ToString(saArgs[5], CultureInfo.InvariantCulture) ?? "";
                    if (string.Equals(saPhase, "Completed", StringComparison.OrdinalIgnoreCase)) break;
                }
                if (!string.Equals(saPhase, "Completed", StringComparison.OrdinalIgnoreCase) || saElapsed > 1.15f)
                    issues.Add("SuperArmorRooted_suffered_pushback(elapsed=" + saElapsed.ToString("F2", CultureInfo.InvariantCulture) + "s,phase=" + saPhase + ")");
            }

            string ev = MiniJson.Obj(
                ("full_phase", MiniJson.Str(fullPhase)),
                ("walk_phase", MiniJson.Str(walkPhase)),
                ("root_phase", MiniJson.Str(rootPhase)),
                ("cc_phase", MiniJson.Str(ccPhase)),
                ("superarmor_elapsed", MiniJson.Num(Math.Round(saElapsed, 3))),
                ("issues", MiniJson.StrArray(issues))
            );
            if (issues.Count > 0)
                return ctx.ProgressiveFail(id, "FAIL_UNTIL_M3", "CastMovementMode matrix failures: " + string.Join("; ", issues), ev);
            return ctx.Pass(id, "All 4 CastMovementModes verified (Full/SlowWalk35 move-safe, Rooted move-cancel, HardCC interrupt, SuperArmorRooted pushback-immune)", ev);
        }

        private static E2ECaseResult Test_T2_A07_04_CastRulesNegativeAndNullRobustness(E2EContext ctx)
        {
            const string id = "T2-A07-04";
            Type castRules = ctx.Resolver.FindType("PlanetDiscover.Core.Combat.SkillCastRules");
            Type stateType = ctx.Resolver.FindType("PlanetDiscover.Core.Combat.ActiveCastState");
            if (castRules == null || stateType == null)
                return ctx.MissingContractFail(id, "FAIL_UNTIL_M3", "SkillCastRules / ActiveCastState");

            List<string> issues = new List<string>();
            object nullSpec;
            string err;
            if (!E2E2ContractHelpers.TryResolveCastSpec(ctx, castRules, null, -5, -10, null, out nullSpec, out err) || nullSpec == null)
            {
                issues.Add("ResolveSpec(null,-5,-10,null) failed: " + err);
            }
            else
            {
                float bSec = Convert.ToSingle(ctx.Resolver.GetMemberValue(nullSpec, "BaseCastSeconds") ?? -1f, CultureInfo.InvariantCulture);
                if (!E2E2ContractHelpers.IsFinite(bSec) || bSec != 0f)
                    issues.Add("ResolveSpec(null) BaseCastSeconds=" + bSec + " (expected 0)");
            }

            object rNeg, rZero;
            if (!ctx.Resolver.TryInvokeStatic(castRules, "ComputeEffectiveCastSeconds", new object[] { null, -2f }, out rNeg, out err))
                issues.Add("ComputeEffectiveCastSeconds(null,-2f) threw: " + err);
            else
            {
                float vNeg = Convert.ToSingle(rNeg, CultureInfo.InvariantCulture);
                if (!E2E2ContractHelpers.IsFinite(vNeg) || vNeg != 0f) issues.Add("ComputeEffectiveCastSeconds(null,-2f)=" + vNeg);
            }

            if (!ctx.Resolver.TryInvokeStatic(castRules, "ComputeEffectiveCastSeconds", new object[] { null, 0f }, out rZero, out err))
                issues.Add("ComputeEffectiveCastSeconds(null,0f) threw: " + err);
            else
            {
                float vZero = Convert.ToSingle(rZero, CultureInfo.InvariantCulture);
                if (!E2E2ContractHelpers.IsFinite(vZero) || vZero != 0f) issues.Add("ComputeEffectiveCastSeconds(null,0f)=" + vZero);
            }

            MethodInfo advance = E2E2ContractHelpers.FindTryAdvanceCastMethod(ctx, castRules);
            if (advance == null)
            {
                issues.Add("missing:TryAdvanceCast_6arg");
            }
            else
            {
                object freshSpec = E2E2ContractHelpers.CreateFreshCastSpec(ctx, 1.2f, "Rooted", true, true, 0.15f, 2, "GravityInversion");
                object st = freshSpec != null ? E2E2ContractHelpers.CreateActiveCastState(ctx, castRules, stateType, freshSpec, 1.2f) : null;
                if (freshSpec == null || st == null)
                {
                    issues.Add("ActiveCastState_instantiation_failed");
                }
                else
                {
                    try
                    {
                        object[] negDtArgs = new object[] { st, -0.5f, false, false, false, null };
                        advance.Invoke(null, negDtArgs);
                        object elapsedObj = ctx.Resolver.GetMemberValue(negDtArgs[0], "ElapsedSeconds")
                            ?? ctx.Resolver.GetMemberValue(negDtArgs[0], "Elapsed");
                        if (elapsedObj != null)
                        {
                            float el = Convert.ToSingle(elapsedObj, CultureInfo.InvariantCulture);
                            if (!E2E2ContractHelpers.IsFinite(el) || el < 0f)
                                issues.Add("negative_dt_produced_negative_elapsed=" + el);
                        }
                    }
                    catch (Exception ex)
                    {
                        issues.Add("TryAdvanceCast(-0.5f) threw: " + ex.GetType().Name);
                    }
                }

                if (!stateType.IsValueType)
                {
                    try
                    {
                        object[] nullStArgs = new object[] { null, 0.1f, false, false, false, null };
                        advance.Invoke(null, nullStArgs);
                    }
                    catch (Exception ex)
                    {
                        issues.Add("TryAdvanceCast(null) threw: " + ex.GetType().Name);
                    }
                }
            }

            string ev = MiniJson.Obj(("issues", MiniJson.StrArray(issues)));
            if (issues.Count > 0)
                return ctx.ProgressiveFail(id, "FAIL_UNTIL_M3", "SkillCastRules negative/null robustness failed: " + string.Join("; ", issues), ev);
            return ctx.Pass(id, "SkillCastRules handles null, negative duration, negative dt, and zero cast cleanly without exceptions", ev);
        }

        private static E2ECaseResult Test_T2_A07_05_EightPhysicsSpellsMetadataBounds(E2EContext ctx)
        {
            const string id = "T2-A07-05";
            Type castRules = ctx.Resolver.FindType("PlanetDiscover.Core.Combat.SkillCastRules");
            if (castRules == null)
                return ctx.MissingContractFail(id, "FAIL_UNTIL_M3", "PlanetDiscover.Core.Combat.SkillCastRules");

            Dictionary<string, ArcanaSkillEntry> byId = new Dictionary<string, ArcanaSkillEntry>(StringComparer.OrdinalIgnoreCase);
            foreach (ArcanaClassDefinition cls in AetherChroniclesCatalog.AllClasses)
                foreach (ArcanaSkillEntry sk in cls.ActiveSkills) byId[sk.Id] = sk;
            foreach (ArcanaSkillEntry sk in AetherChroniclesCatalog.ProtagonistClass.ActiveSkills) byId[sk.Id] = sk;
            foreach (ArcanaSkillEntry sk in AetherChroniclesCatalog.SpecialCosmicMageClass.ActiveSkills) byId[sk.Id] = sk;
            foreach (LegendaryArchetypeDefinition leg in AetherChroniclesCatalog.AllLegendaries)
                foreach (ArcanaSkillEntry sk in leg.UniqueSkills) byId[sk.Id] = sk;

            List<string> issues = new List<string>();
            for (int i = 0; i < E2E2ContractHelpers.CanonicalPhysicsCastSpellIds.Length; i++)
            {
                string sid = E2E2ContractHelpers.CanonicalPhysicsCastSpellIds[i];
                ArcanaSkillEntry sk;
                if (!byId.TryGetValue(sid, out sk) || sk == null)
                {
                    issues.Add(sid + ":missing_catalog");
                    continue;
                }
                if (sk.MpCost <= 0) issues.Add(sid + ":mp=" + sk.MpCost);
                if (sk.CooldownSeconds < 8f) issues.Add(sid + ":cd=" + sk.CooldownSeconds);
                if (sk.RequiredLevel < 1 || sk.RequiredLevel > 100) issues.Add(sid + ":reqLv=" + sk.RequiredLevel);
                if (string.IsNullOrWhiteSpace(sk.Name) || string.IsNullOrWhiteSpace(sk.Mechanics))
                    issues.Add(sid + ":empty_pt_metadata");

                SkillTreeNodeDefinition node = SkillTreeSystem.GetNode(sid);
                if (node == null || string.IsNullOrWhiteSpace(node.DescriptionEn))
                    issues.Add(sid + ":missing_en_skilltree_desc");

                object spec;
                string err;
                if (!E2E2ContractHelpers.TryResolveCastSpec(ctx, castRules, sid, sk.RequiredLevel, sk.MpCost, "Area", out spec, out err) || spec == null)
                {
                    issues.Add(sid + ":no_cast_spec");
                }
                else
                {
                    float sec = Convert.ToSingle(ctx.Resolver.GetMemberValue(spec, "BaseCastSeconds") ?? -1f, CultureInfo.InvariantCulture);
                    if (!E2E2ContractHelpers.IsFinite(sec) || sec < 1.0f || sec > 2.4f)
                        issues.Add(sid + ":cast=" + sec.ToString("F2", CultureInfo.InvariantCulture));
                }
            }

            string ev = MiniJson.Obj(("issues", MiniJson.StrArray(issues.Take(15))));
            if (issues.Count > 0)
                return ctx.ProgressiveFail(id, "FAIL_UNTIL_M3", "8 physics-defying spells metadata/cast bounds failed (" + issues.Count + "): " + string.Join("; ", issues.Take(6)), ev);
            return ctx.Pass(id, "All 8 physics-defying cast spells satisfy MP>0, CD>=8s, 1.0..2.4s cast, Lv 1..100, and PT+EN descriptions", ev);
        }

        // ---------------------------------------------------------------------
        // A08: VFX Archetypes
        // ---------------------------------------------------------------------

        private static E2ECaseResult Test_T2_A08_01_VfxNullUnknownAndInvalidEnumFallback(E2EContext ctx)
        {
            const string id = "T2-A08-01";
            List<string> issues = new List<string>();
            string[] inputs = new string[] { null, "", "   ", "unknown_xyz_999" };
            for (int i = 0; i < inputs.Length; i++)
            {
                SkillVfxArchetype arch = SkillVfxArchetypeCatalog.ResolveForSkill(inputs[i]);
                SkillVfxArchetypeSpec sp = SkillVfxArchetypeCatalog.GetSpec(arch);
                if (sp == null || sp.UsesConeOrTornadoFunnel)
                    issues.Add("ResolveForSkill(" + (inputs[i] ?? "<null>") + ") invalid");
            }

            SkillVfxArchetypeSpec negSpec = SkillVfxArchetypeCatalog.GetSpec((SkillVfxArchetype)(-1));
            SkillVfxArchetypeSpec highSpec = SkillVfxArchetypeCatalog.GetSpec((SkillVfxArchetype)999);
            if (negSpec == null || negSpec.UsesConeOrTornadoFunnel) issues.Add("GetSpec(-1) invalid");
            if (highSpec == null || highSpec.UsesConeOrTornadoFunnel) issues.Add("GetSpec(999) invalid");

            string ev = MiniJson.Obj(("issues", MiniJson.StrArray(issues)));
            if (issues.Count > 0)
                return ctx.Fail(id, "SkillVfxArchetypeCatalog fallback failure: " + string.Join("; ", issues), ev);
            return ctx.Pass(id, "SkillVfxArchetypeCatalog safely resolves null/empty/unknown skills and invalid enum values (-1, 999)", ev);
        }

        private static E2ECaseResult Test_T2_A08_02_VfxEveryArchetypeNumericAndHexBounds(E2EContext ctx)
        {
            const string id = "T2-A08-02";
            SkillVfxArchetype[] all = (SkillVfxArchetype[])Enum.GetValues(typeof(SkillVfxArchetype));
            List<string> issues = new List<string>();
            for (int i = 0; i < all.Length; i++)
            {
                SkillVfxArchetype a = all[i];
                SkillVfxArchetypeSpec sp = SkillVfxArchetypeCatalog.GetSpec(a);
                if (sp == null) { issues.Add(a + ":null"); continue; }
                if (!E2E2ContractHelpers.IsFinite(sp.MinHeightMeters) || !E2E2ContractHelpers.IsFinite(sp.MaxHeightMeters) ||
                    sp.MinHeightMeters < 0f || !(sp.MinHeightMeters < sp.MaxHeightMeters) || sp.MaxHeightMeters > 3.6f)
                    issues.Add(a + ":height(" + sp.MinHeightMeters + ".." + sp.MaxHeightMeters + ")");
                if (!E2E2ContractHelpers.IsFinite(sp.MaxHorizontalRadiusMeters) || sp.MaxHorizontalRadiusMeters <= 0f || sp.MaxHorizontalRadiusMeters > 3.4f)
                    issues.Add(a + ":radius=" + sp.MaxHorizontalRadiusMeters);
                if (!E2E2ContractHelpers.IsFinite(sp.MaxPeakAlpha) || sp.MaxPeakAlpha <= 0f || sp.MaxPeakAlpha > 0.72f)
                    issues.Add(a + ":alpha=" + sp.MaxPeakAlpha);
                if (!E2E2ContractHelpers.IsFinite(sp.MaxEmissionPower) || sp.MaxEmissionPower <= 0f || sp.MaxEmissionPower > 3.0f)
                    issues.Add(a + ":emission=" + sp.MaxEmissionPower);
                if (sp.BurstParticleCount <= 0) issues.Add(a + ":burst=" + sp.BurstParticleCount);
                if (sp.PrimaryLayerCount < 1) issues.Add(a + ":layers=" + sp.PrimaryLayerCount);
                if (sp.UsesConeOrTornadoFunnel) issues.Add(a + ":cone_banned");
                if (string.IsNullOrEmpty(sp.PrimaryHex) || !HexColorRegex.IsMatch(sp.PrimaryHex)) issues.Add(a + ":primaryHex=" + sp.PrimaryHex);
                if (string.IsNullOrEmpty(sp.SecondaryHex) || !HexColorRegex.IsMatch(sp.SecondaryHex)) issues.Add(a + ":secondaryHex=" + sp.SecondaryHex);
                if (string.IsNullOrEmpty(sp.AccentHex) || !HexColorRegex.IsMatch(sp.AccentHex)) issues.Add(a + ":accentHex=" + sp.AccentHex);
            }

            string ev = MiniJson.Obj(
                ("archetypes_checked", MiniJson.Int(all.Length)),
                ("issues", MiniJson.StrArray(issues.Take(15)))
            );
            if (issues.Count > 0)
                return ctx.Fail(id, "VFX archetype numeric/hex boundary violations (" + issues.Count + "): " + string.Join("; ", issues.Take(6)), ev);
            return ctx.Pass(id, "All " + all.Length + " SkillVfxArchetype specs pass height/radius/alpha/emission/particle/hex bounds", ev);
        }

        // ---------------------------------------------------------------------
        // A09: Core Stats, XP Curve, Loot & Forge Economy
        // ---------------------------------------------------------------------

        private static E2ECaseResult Test_T2_A09_01_ProgressionCurveBandEdgesAndEndgameCap(E2EContext ctx)
        {
            const string id = "T2-A09-01";
            int[] levels = new int[] { -5, 0, 1, 15, 16, 35, 36, 75, 76, 100, 105, 999 };
            List<string> issues = new List<string>();

            if (ProgressionBalanceCurve.GetDifficultyBand(1) != ProgressionDifficultyBand.Band1_Easy) issues.Add("Lv1!=Band1");
            if (ProgressionBalanceCurve.GetDifficultyBand(15) != ProgressionDifficultyBand.Band1_Easy) issues.Add("Lv15!=Band1");
            if (ProgressionBalanceCurve.GetDifficultyBand(16) != ProgressionDifficultyBand.Band2_Hard) issues.Add("Lv16!=Band2");
            if (ProgressionBalanceCurve.GetDifficultyBand(35) != ProgressionDifficultyBand.Band2_Hard) issues.Add("Lv35!=Band2");
            if (ProgressionBalanceCurve.GetDifficultyBand(36) != ProgressionDifficultyBand.Band3_VeryHard) issues.Add("Lv36!=Band3");
            if (ProgressionBalanceCurve.GetDifficultyBand(75) != ProgressionDifficultyBand.Band3_VeryHard) issues.Add("Lv75!=Band3");
            if (ProgressionBalanceCurve.GetDifficultyBand(76) != ProgressionDifficultyBand.Band4_Extreme) issues.Add("Lv76!=Band4");
            if (ProgressionBalanceCurve.GetDifficultyBand(100) != ProgressionDifficultyBand.Band4_Extreme) issues.Add("Lv100!=Band4");

            float b99 = ProgressionBalanceCurve.GetTargetNormalBattlesForLevel(99);
            float b100 = ProgressionBalanceCurve.GetTargetNormalBattlesForLevel(100);
            if (!E2E2ContractHelpers.IsFinite(b99) || b99 > 46.0f || b99 <= 0f) issues.Add("TargetBattles(99)=" + b99);
            if (!E2E2ContractHelpers.IsFinite(b100) || b100 > 46.0f || b100 <= 0f) issues.Add("TargetBattles(100)=" + b100);

            for (int i = 0; i < levels.Length; i++)
            {
                int lv = levels[i];
                DifficultyBandProfile prof = ProgressionBalanceCurve.GetDifficultyProfile(lv);
                int xpReq = ProgressionBalanceCurve.XpRequiredForLevel(lv);
                BalancedEnemySnapshot snap = ProgressionBalanceCurve.EvaluateEnemyStatsForLevel(lv);
                if (xpReq <= 0) issues.Add("XpReq(" + lv + ")=" + xpReq);
                if (snap.MaxHp <= 0 || snap.Atk <= 0 || snap.Def <= 0 || snap.XpReward <= 0 || snap.SovereignsReward <= 0)
                    issues.Add("Stats(" + lv + ") non-positive");
                if (!E2E2ContractHelpers.IsFinite(prof.TargetNormalBattlesForLevel) || prof.TargetNormalBattlesForLevel <= 0f)
                    issues.Add("Profile(" + lv + ") invalid battles");
            }

            string ev = MiniJson.Obj(
                ("battles_lv99", MiniJson.Num(b99)),
                ("battles_lv100", MiniJson.Num(b100)),
                ("issues", MiniJson.StrArray(issues))
            );
            if (issues.Count > 0)
                return ctx.Fail(id, "ProgressionBalanceCurve band edges/clamps failed: " + string.Join("; ", issues.Take(6)), ev);
            return ctx.Pass(id, "ProgressionBalanceCurve 4 band transitions, Lv.99/100 <=46 battles cap, and extreme level clamps (-5..999) verified", ev);
        }

        private static E2ECaseResult Test_T2_A09_02_LevelGapRewardPolicyExactEdges(E2EContext ctx)
        {
            const string id = "T2-A09-02";
            List<string> issues = new List<string>();
            int playerLv = 60;
            var cases = new (int gap, bool expectReward)[]
            {
                (-5, true),
                (0, true),
                (1, true),
                (2, false),
                (50, false)
            };

            for (int i = 0; i < cases.Length; i++)
            {
                int mobLv = playerLv - cases[i].gap;
                bool expect = cases[i].expectReward;

                bool solGrant = LevelGapRewardPolicy.GrantsKillRewards(playerLv, mobLv, MonsterCombatRank.Soldier);
                bool solGray = LevelGapRewardPolicy.ShouldGrayOutLevel(playerLv, mobLv, MonsterCombatRank.Soldier);
                if (solGrant != expect || solGray != !expect)
                    issues.Add("Soldier gap=" + cases[i].gap + "(grant=" + solGrant + ",gray=" + solGray + ")");

                bool genGrant = LevelGapRewardPolicy.GrantsKillRewards(playerLv, mobLv, MonsterCombatRank.General);
                bool genGray = LevelGapRewardPolicy.ShouldGrayOutLevel(playerLv, mobLv, MonsterCombatRank.General);
                if (genGrant != expect || genGray != !expect)
                    issues.Add("General gap=" + cases[i].gap + "(grant=" + genGrant + ",gray=" + genGray + ")");

                bool bossGrant = LevelGapRewardPolicy.GrantsKillRewards(playerLv, mobLv, MonsterCombatRank.UniqueBoss);
                bool bossGray = LevelGapRewardPolicy.ShouldGrayOutLevel(playerLv, mobLv, MonsterCombatRank.UniqueBoss);
                if (!bossGrant || bossGray)
                    issues.Add("UniqueBoss gap=" + cases[i].gap + " was NOT exempt");
            }

            string ev = MiniJson.Obj(("issues", MiniJson.StrArray(issues)));
            if (issues.Count > 0)
                return ctx.Fail(id, "LevelGapRewardPolicy edge failure: " + string.Join("; ", issues), ev);
            return ctx.Pass(id, "LevelGapRewardPolicy exact gap=+1 grant / gap>=+2 deny for Soldier & General and permanent UniqueBoss exemption verified", ev);
        }

        private static E2ECaseResult Test_T2_A09_03_MonsterEquipmentDropRankBoundaries(E2EContext ctx)
        {
            const string id = "T2-A09-03";
            List<string> issues = new List<string>();
            Random rng = new Random(20261218);

            float ch1 = MonsterEquipmentDropRules.ComputeEquipmentDropChance(1, MonsterCombatRank.Soldier);
            float ch2 = MonsterEquipmentDropRules.ComputeEquipmentDropChance(2, MonsterCombatRank.Soldier);
            if (ch1 != 0f) issues.Add("Lv1_Soldier_chance=" + ch1 + " (expected 0)");
            if (ch2 < 0.16f) issues.Add("Lv2_Soldier_chance=" + ch2 + " (expected >=0.16)");

            int lv1Drops = 0;
            for (int i = 0; i < 200; i++)
            {
                List<RolledDropResult> d = MonsterEquipmentDropRules.RollEquipment(null, 1, MonsterCombatRank.Soldier, rng, 1f);
                if (d.Count > 0) lv1Drops++;
            }
            if (lv1Drops != 0) issues.Add("Lv1_Soldier_drops=" + lv1Drops + "/200 (expected 0)");

            int lv2Drops = 0;
            for (int i = 0; i < 200; i++)
            {
                List<RolledDropResult> d = MonsterEquipmentDropRules.RollEquipment(null, 2, MonsterCombatRank.Soldier, rng, 1f);
                if (d.Count > 0) lv2Drops++;
            }
            if (lv2Drops < 12 || lv2Drops > 65) issues.Add("Lv2_Soldier_drops=" + lv2Drops + "/200 (expected [12..65])");

            int genDrops = 0;
            for (int i = 0; i < 200; i++)
            {
                List<RolledDropResult> d = MonsterEquipmentDropRules.RollEquipment(null, 20, MonsterCombatRank.General, rng, 1f);
                if (d.Count >= 1) genDrops++;
            }
            if (genDrops != 200) issues.Add("Lv20_General_drops=" + genDrops + "/200 (expected 200)");

            int bossOk = 0;
            int bossDupeKills = 0;
            for (int i = 0; i < 200; i++)
            {
                List<RolledDropResult> d = MonsterEquipmentDropRules.RollEquipment(null, 40, MonsterCombatRank.UniqueBoss, rng, 1f);
                if (d.Count >= 2) bossOk++;
                HashSet<string> ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                for (int k = 0; k < d.Count; k++)
                {
                    if (!ids.Add(d[k].ItemId)) { bossDupeKills++; break; }
                }
            }
            if (bossOk != 200) issues.Add("Lv40_Boss_ge2_drops=" + bossOk + "/200 (expected 200)");
            if (bossDupeKills > 0) issues.Add("Lv40_Boss_duplicate_item_ids_in_" + bossDupeKills + "_kills");

            string ev = MiniJson.Obj(
                ("lv1_drops", MiniJson.Int(lv1Drops)),
                ("lv2_drops", MiniJson.Int(lv2Drops)),
                ("gen_drops", MiniJson.Int(genDrops)),
                ("boss_ge2_drops", MiniJson.Int(bossOk)),
                ("boss_dupe_kills", MiniJson.Int(bossDupeKills)),
                ("issues", MiniJson.StrArray(issues))
            );
            if (issues.Count > 0)
                return ctx.Fail(id, "MonsterEquipmentDropRules rank boundaries failed: " + string.Join("; ", issues), ev);
            return ctx.Pass(id, "Drop rank boundaries verified: Lv1=0/200, Lv2=" + lv2Drops + "/200, General=200/200, UniqueBoss=200/200 (>=2 distinct items)", ev);
        }

        private static E2ECaseResult Test_T2_A09_04_DropTierExactBreakpointFlips(E2EContext ctx)
        {
            const string id = "T2-A09-04";
            var probes = new (int lv, int expectedTier)[]
            {
                (-1, 1), (0, 1), (1, 1), (12, 1),
                (13, 2), (31, 2),
                (32, 3), (51, 3),
                (52, 4), (71, 4),
                (72, 5), (85, 5),
                (86, 6), (105, 6)
            };
            List<string> mismatches = new List<string>();
            for (int i = 0; i < probes.Length; i++)
            {
                int actual = MonsterEquipmentDropRules.ResolveTierForLevel(probes[i].lv);
                if (actual != probes[i].expectedTier)
                    mismatches.Add("Lv" + probes[i].lv + "->T" + actual + "(expected T" + probes[i].expectedTier + ")");
            }

            string ev = MiniJson.Obj(("mismatches", MiniJson.StrArray(mismatches)));
            if (mismatches.Count > 0)
                return ctx.ProgressiveFail(id, "FAIL_UNTIL_M3", "Drop tier breakpoints misaligned (" + mismatches.Count + "): " + string.Join(", ", mismatches.Take(8)), ev);
            return ctx.Pass(id, "All 14 ResolveTierForLevel breakpoint probes match exact 2-level preview schedule", ev);
        }

        private static E2ECaseResult Test_T2_A09_05_BlacksmithZeroResourcesCap17AndNullRejection(E2EContext ctx)
        {
            const string id = "T2-A09-05";
            ItemDefinition t6Wpn = E2E2ContractHelpers.FindFirstT6Weapon();
            if (t6Wpn == null)
                return ctx.Error(id, "No Tier 6 Unique weapon found in ItemCatalog.All");

            List<string> issues = new List<string>();
            Random rng = new Random(42);

            // 1. 0 SOB rejection (plenty of dust/metals/minerals, 0 Gold)
            {
                WeaponEnchantProgressState st = new WeaponEnchantProgressState();
                InventorySystem inv = new InventorySystem();
                inv.Gold = 0;
                int metals = 99999;
                int minerals = 99999;
                int dust = 99999;
                BlacksmithUpgradeResult r = BlacksmithEnchantAndDismantleSystem.AttemptEnhanceLevelUp(
                    st, inv, ref metals, ref minerals, ref dust, t6Wpn.Id, rng, 0.0, 1.0);
                if (r.Ok || r.Outcome != BlacksmithUpgradeOutcomeKind.Invalid || inv.Gold != 0 || dust != 99999 || metals != 99999 || minerals != 99999 || st.GetEnhanceLevel(t6Wpn.Id) != 0)
                    issues.Add("zero_SOB_not_cleanly_rejected");
            }

            // 2. 0 CrystalDust rejection (plenty of SOB/metals/minerals, 0 Dust)
            {
                WeaponEnchantProgressState st = new WeaponEnchantProgressState();
                InventorySystem inv = new InventorySystem();
                inv.Gold = 9999999;
                int metals = 99999;
                int minerals = 99999;
                int dust = 0;
                BlacksmithUpgradeResult r = BlacksmithEnchantAndDismantleSystem.AttemptEnhanceLevelUp(
                    st, inv, ref metals, ref minerals, ref dust, t6Wpn.Id, rng, 0.0, 1.0);
                if (r.Ok || r.Outcome != BlacksmithUpgradeOutcomeKind.Invalid || inv.Gold != 9999999 || dust != 0 || metals != 99999 || minerals != 99999 || st.GetEnhanceLevel(t6Wpn.Id) != 0)
                    issues.Add("zero_Dust_not_cleanly_rejected");
            }

            // 3. +17 cap rejection
            {
                WeaponEnchantProgressState st = new WeaponEnchantProgressState();
                st.GetOrCreate(t6Wpn.Id).EnhanceLevel = BlacksmithEnchantAndDismantleSystem.MaxEnhanceLevel;
                InventorySystem inv = new InventorySystem();
                inv.Gold = 9999999;
                int metals = 99999;
                int minerals = 99999;
                int dust = 99999;
                BlacksmithUpgradeResult r = BlacksmithEnchantAndDismantleSystem.AttemptEnhanceLevelUp(
                    st, inv, ref metals, ref minerals, ref dust, t6Wpn.Id, rng, 0.0, 1.0);
                if (r.Ok || r.Outcome != BlacksmithUpgradeOutcomeKind.Invalid || inv.Gold != 9999999 || dust != 99999 || st.GetEnhanceLevel(t6Wpn.Id) != 17)
                    issues.Add("cap_17_not_cleanly_rejected");
                if (BlacksmithEnchantAndDismantleSystem.GetUpgradeCost(t6Wpn.Id, 17) != null)
                    issues.Add("GetUpgradeCost(17)!=null");
            }

            // 4. Null state / null inventory / null weaponId rejection
            {
                WeaponEnchantProgressState st = new WeaponEnchantProgressState();
                InventorySystem inv = new InventorySystem();
                inv.Gold = 50000;
                int metals = 500, minerals = 500, dust = 500;
                BlacksmithUpgradeResult rNullState = BlacksmithEnchantAndDismantleSystem.AttemptEnhanceLevelUp(null, inv, ref metals, ref minerals, ref dust, t6Wpn.Id, rng, 0.0, 1.0);
                BlacksmithUpgradeResult rNullInv = BlacksmithEnchantAndDismantleSystem.AttemptEnhanceLevelUp(st, null, ref metals, ref minerals, ref dust, t6Wpn.Id, rng, 0.0, 1.0);
                BlacksmithUpgradeResult rNullWpn = BlacksmithEnchantAndDismantleSystem.AttemptEnhanceLevelUp(st, inv, ref metals, ref minerals, ref dust, null, rng, 0.0, 1.0);
                if (rNullState.Ok || rNullState.Outcome != BlacksmithUpgradeOutcomeKind.Invalid) issues.Add("null_state_accepted");
                if (rNullInv.Ok || rNullInv.Outcome != BlacksmithUpgradeOutcomeKind.Invalid) issues.Add("null_inventory_accepted");
                if (rNullWpn.Ok || rNullWpn.Outcome != BlacksmithUpgradeOutcomeKind.Invalid) issues.Add("null_weapon_accepted");
                if (inv.Gold != 50000 || dust != 500 || metals != 500 || minerals != 500) issues.Add("null_calls_mutated_balances");
            }

            string ev = MiniJson.Obj(
                ("t6_weapon_id", MiniJson.Str(t6Wpn.Id)),
                ("issues", MiniJson.StrArray(issues))
            );
            if (issues.Count > 0)
                return ctx.Fail(id, "Blacksmith negative/boundary rejection failed: " + string.Join("; ", issues), ev);
            return ctx.Pass(id, "Blacksmith cleanly rejects 0 SOB, 0 Dust, +17 cap, and null inputs on T6 weapon " + t6Wpn.Id + " with 0 balance mutation", ev);
        }

        private static E2ECaseResult Test_T2_A09_06_UnifiedJpScalingBoundaries(E2EContext ctx)
        {
            const string id = "T2-A09-06";
            int jp1, jp20, jp70, jp100;
            int jp70Gen, jp70Boss, jp1Gen, jp1Boss, jp20Gen, jp20Boss, jp100Gen, jp100Boss;
            string methodUsed;

            if (!E2E2ContractHelpers.TryComputeUnifiedJp(ctx, 1, false, false, out jp1, out methodUsed))
            {
                return ctx.MissingContractFail(id, "FAIL_UNTIL_M3", "ProgressionBalanceCurve unified JP scaling API (ComputeEnemyKillJp / JpReward)");
            }

            E2E2ContractHelpers.TryComputeUnifiedJp(ctx, 20, false, false, out jp20, out methodUsed);
            E2E2ContractHelpers.TryComputeUnifiedJp(ctx, 70, false, false, out jp70, out methodUsed);
            E2E2ContractHelpers.TryComputeUnifiedJp(ctx, 100, false, false, out jp100, out methodUsed);

            E2E2ContractHelpers.TryComputeUnifiedJp(ctx, 1, true, false, out jp1Gen, out methodUsed);
            E2E2ContractHelpers.TryComputeUnifiedJp(ctx, 1, false, true, out jp1Boss, out methodUsed);
            E2E2ContractHelpers.TryComputeUnifiedJp(ctx, 20, true, false, out jp20Gen, out methodUsed);
            E2E2ContractHelpers.TryComputeUnifiedJp(ctx, 20, false, true, out jp20Boss, out methodUsed);
            E2E2ContractHelpers.TryComputeUnifiedJp(ctx, 70, true, false, out jp70Gen, out methodUsed);
            E2E2ContractHelpers.TryComputeUnifiedJp(ctx, 70, false, true, out jp70Boss, out methodUsed);
            E2E2ContractHelpers.TryComputeUnifiedJp(ctx, 100, true, false, out jp100Gen, out methodUsed);
            E2E2ContractHelpers.TryComputeUnifiedJp(ctx, 100, false, true, out jp100Boss, out methodUsed);

            List<string> issues = new List<string>();
            if (jp1 < 15) issues.Add("Lv1_Soldier_JP=" + jp1 + " (<15)");
            if (!(jp1 < jp20 && jp20 < jp70 && jp70 < jp100))
                issues.Add("non_monotonic_levels(" + jp1 + "," + jp20 + "," + jp70 + "," + jp100 + ")");
            if (!(jp1 < jp1Gen && jp1Gen < jp1Boss)) issues.Add("Lv1_rank_order(" + jp1 + "," + jp1Gen + "," + jp1Boss + ")");
            if (!(jp20 < jp20Gen && jp20Gen < jp20Boss)) issues.Add("Lv20_rank_order(" + jp20 + "," + jp20Gen + "," + jp20Boss + ")");
            if (!(jp70 < jp70Gen && jp70Gen < jp70Boss)) issues.Add("Lv70_rank_order(" + jp70 + "," + jp70Gen + "," + jp70Boss + ")");
            if (!(jp100 < jp100Gen && jp100Gen < jp100Boss)) issues.Add("Lv100_rank_order(" + jp100 + "," + jp100Gen + "," + jp100Boss + ")");
            if (jp70Boss <= 100) issues.Add("Lv70_Boss_JP=" + jp70Boss + " (expected >100)");

            string ev = MiniJson.Obj(
                ("method", MiniJson.Str(methodUsed)),
                ("soldier_1_20_70_100", MiniJson.Str(jp1 + "/" + jp20 + "/" + jp70 + "/" + jp100)),
                ("lv70_sol_gen_boss", MiniJson.Str(jp70 + "/" + jp70Gen + "/" + jp70Boss)),
                ("issues", MiniJson.StrArray(issues))
            );
            if (issues.Count > 0)
                return ctx.ProgressiveFail(id, "FAIL_UNTIL_M3", "Unified JP scaling boundaries failed: " + string.Join("; ", issues), ev);
            return ctx.Pass(id, "Unified JP scaling verified via " + methodUsed + " (Lv1=" + jp1 + ", Lv70 Boss=" + jp70Boss + ")", ev);
        }

        // ---------------------------------------------------------------------
        // A10: Space, Cosmic Map Minigame & Arconte do Eter
        // ---------------------------------------------------------------------

        private static E2ECaseResult Test_T2_A10_01_CosmicMapTrapDepletionDefeat(E2EContext ctx)
        {
            const string id = "T2-A10-01";
            Type sysType = ctx.Resolver.FindType("PlanetDiscover.Core.Cosmos.CosmicMapPathMinigameSystem");
            if (sysType == null)
                return ctx.MissingContractFail(id, "FAIL_UNTIL_M4", "PlanetDiscover.Core.Cosmos.CosmicMapPathMinigameSystem");

            object board = E2E2ContractHelpers.TryStartCosmicMinigameBoard(ctx, sysType, 9001);
            bool[,] grid;
            if (board == null || !E2E2ContractHelpers.TryReadCosmicBoardGrid(ctx, sysType, board, 8, 4, out grid))
                return ctx.ProgressiveFail(id, "FAIL_UNTIL_M4", "Failed to start/read CosmicMapPathMinigameSystem board");

            int? startAttempts = E2E2ContractHelpers.TryReadFirstIntMember(ctx, board, E2E2ContractHelpers.AttemptMemberNames);
            int startPieces = E2E2ContractHelpers.TryReadFirstIntMember(ctx, board, E2E2ContractHelpers.PieceMemberNames) ?? 0;
            if (!startAttempts.HasValue || startAttempts.Value <= 0)
                return ctx.ProgressiveFail(id, "FAIL_UNTIL_M4", "CosmicMapPath board does not expose positive RemainingAttempts");

            int trapCol = -1;
            for (int c = 0; c < 4; c++) { if (!grid[0, c]) { trapCol = c; break; } }
            int safeCol = -1;
            for (int c = 0; c < 4; c++) { if (grid[0, c]) { safeCol = c; break; } }

            object lastRes = null;
            string err;
            for (int a = 0; a < startAttempts.Value; a++)
            {
                if (!E2E2ContractHelpers.TryInvokeCosmicStep(ctx, sysType, board, 0, trapCol, out lastRes, out err))
                    return ctx.ProgressiveFail(id, "FAIL_UNTIL_M4", "Trap click #" + a + " failed: " + err);
            }

            int afterAttempts = E2E2ContractHelpers.TryReadFirstIntMember(ctx, board, E2E2ContractHelpers.AttemptMemberNames) ?? -1;
            int afterPieces = E2E2ContractHelpers.TryReadFirstIntMember(ctx, board, E2E2ContractHelpers.PieceMemberNames) ?? 0;
            bool isDefeated = (E2E2ContractHelpers.TryReadFirstBoolMember(ctx, board, E2E2ContractHelpers.DefeatMemberNames) ?? false)
                || (E2E2ContractHelpers.TryReadFirstBoolMember(ctx, lastRes, E2E2ContractHelpers.DefeatMemberNames) ?? false)
                || afterAttempts == 0;
            bool isWon = (E2E2ContractHelpers.TryReadFirstBoolMember(ctx, board, E2E2ContractHelpers.WinMemberNames) ?? false);

            // Post-defeat click must not mutate state or award piece
            object postRes;
            E2E2ContractHelpers.TryInvokeCosmicStep(ctx, sysType, board, 0, safeCol, out postRes, out err);
            int postAttempts = E2E2ContractHelpers.TryReadFirstIntMember(ctx, board, E2E2ContractHelpers.AttemptMemberNames) ?? -1;
            int postPieces = E2E2ContractHelpers.TryReadFirstIntMember(ctx, board, E2E2ContractHelpers.PieceMemberNames) ?? 0;

            string ev = MiniJson.Obj(
                ("start_attempts", MiniJson.Int(startAttempts.Value)),
                ("after_attempts", MiniJson.Int(afterAttempts)),
                ("is_defeated", MiniJson.Bool(isDefeated)),
                ("is_won", MiniJson.Bool(isWon)),
                ("post_attempts", MiniJson.Int(postAttempts)),
                ("post_pieces", MiniJson.Int(postPieces))
            );
            if (afterAttempts != 0 || !isDefeated || isWon || afterPieces != startPieces || postAttempts != 0 || postPieces != startPieces)
                return ctx.ProgressiveFail(id, "FAIL_UNTIL_M4", "Trap depletion defeat or post-end lock failed", ev);
            return ctx.Pass(id, "CosmicMapPathMinigameSystem cleanly terminates in defeat at 0 attempts with 0 pieces awarded and post-end lock", ev);
        }

        private static E2ECaseResult Test_T2_A10_02_CosmicMapOutOfOrderAndFiveOfFiveStop(E2EContext ctx)
        {
            const string id = "T2-A10-02";
            Type sysType = ctx.Resolver.FindType("PlanetDiscover.Core.Cosmos.CosmicMapPathMinigameSystem");
            if (sysType == null)
                return ctx.MissingContractFail(id, "FAIL_UNTIL_M4", "PlanetDiscover.Core.Cosmos.CosmicMapPathMinigameSystem");

            object board = E2E2ContractHelpers.TryStartCosmicMinigameBoard(ctx, sysType, 9002);
            if (board == null)
                return ctx.ProgressiveFail(id, "FAIL_UNTIL_M4", "Could not instantiate CosmicMapPath board");

            int? startAttempts = E2E2ContractHelpers.TryReadFirstIntMember(ctx, board, E2E2ContractHelpers.AttemptMemberNames);
            List<string> issues = new List<string>();
            bool hasRowColApi = E2E2ContractHelpers.HasCosmicRowColStepMethod(ctx, sysType, board);
            var invalidCoords = hasRowColApi
                ? new (int r, int c)[] { (3, 0), (-1, 0), (0, 4), (8, 0), (0, -1) }
                : new (int r, int c)[] { (0, 4), (0, -1) };

            for (int i = 0; i < invalidCoords.Length; i++)
            {
                int r = invalidCoords[i].r;
                int c = invalidCoords[i].c;
                object res;
                string err;
                bool invoked = hasRowColApi
                    ? E2E2ContractHelpers.TryInvokeCosmicRowColStep(ctx, sysType, board, r, c, out res, out err)
                    : E2E2ContractHelpers.TryInvokeCosmicStep(ctx, sysType, board, r, c, out res, out err);
                if (!invoked)
                {
                    issues.Add("invalid_coord_(" + r + "," + c + ")_failed_or_threw:" + err);
                    continue;
                }
                if (res is bool bRes && bRes)
                    issues.Add("invalid_coord_(" + r + "," + c + ")_accepted_returned_true");

                int? curAttempts = E2E2ContractHelpers.TryReadFirstIntMember(ctx, board, E2E2ContractHelpers.AttemptMemberNames);
                if (startAttempts.HasValue && curAttempts.HasValue && curAttempts.Value != startAttempts.Value)
                    issues.Add("invalid_coord_(" + r + "," + c + ")_changed_attempts(" + startAttempts.Value + "->" + curAttempts.Value + ")");

                int? curRow = E2E2ContractHelpers.TryReadFirstIntMember(ctx, board, E2E2ContractHelpers.CurrentRowMemberNames);
                if (curRow.HasValue && curRow.Value != 0)
                    issues.Add("invalid_coord_(" + r + "," + c + ")_advanced_row_to_" + curRow.Value);

                bool isCompleted = E2E2ContractHelpers.TryReadFirstBoolMember(ctx, board, E2E2ContractHelpers.WinMemberNames) ?? false;
                if (isCompleted)
                    issues.Add("invalid_coord_(" + r + "," + c + ")_marked_board_completed");
            }

            // Part (b): Trigger liveness at pieces=0 (roll=0.01 -> true) AND strict stop at 5/5 pieces (0/200)
            Random rng0 = new Random(1234);
            bool trig0;
            string trig0Method;
            if (!E2E2ContractHelpers.TryRollCosmicChestTrigger(ctx, sysType, 0, rng0, 0.01, out trig0, out trig0Method))
            {
                issues.Add("missing_chest_trigger_method_accepting_piecesCollected");
            }
            else if (trig0Method != null && trig0Method.IndexOf("Random", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                int hitsAt0 = trig0 ? 1 : 0;
                for (int i = 1; i < 200; i++)
                {
                    bool t0;
                    string tm;
                    if (E2E2ContractHelpers.TryRollCosmicChestTrigger(ctx, sysType, 0, rng0, 0.01, out t0, out tm) && t0)
                        hitsAt0++;
                }
                if (hitsAt0 == 0)
                    issues.Add("trigger_dead_0_of_200_at_pieces_0");
            }
            else if (!trig0)
            {
                issues.Add("trigger_returned_false_at_pieces_0_roll_0.01");
            }

            Random rng = new Random(1234);
            int triggersAt5 = 0;
            bool checkedTrigger = false;
            string trigMethod = null;
            for (int i = 0; i < 200; i++)
            {
                bool trig;
                if (E2E2ContractHelpers.TryRollCosmicChestTrigger(ctx, sysType, 5, rng, i / 200.0, out trig, out trigMethod))
                {
                    checkedTrigger = true;
                    if (trig) triggersAt5++;
                }
            }
            if (!checkedTrigger)
                issues.Add("missing_chest_trigger_method_accepting_piecesCollected_5");
            else if (triggersAt5 > 0)
                issues.Add("triggered_" + triggersAt5 + "_times_at_5_of_5_pieces");

            string ev = MiniJson.Obj(
                ("has_row_col_api", MiniJson.Bool(hasRowColApi)),
                ("trigger_method", MiniJson.Str(trigMethod)),
                ("triggers_at_5_of_5", MiniJson.Int(triggersAt5)),
                ("issues", MiniJson.StrArray(issues))
            );
            if (issues.Count > 0)
                return ctx.ProgressiveFail(id, "FAIL_UNTIL_M4", "CosmicMapPath out-of-order / 5-of-5 stop check failed: " + string.Join("; ", issues), ev);
            return ctx.Pass(id, "CosmicMapPath rejects all invalid clicks (false, 0 attempt loss, row 0, !IsCompleted), fires at pieces=0, and stops at 5/5 pieces", ev);
        }

        private static E2ECaseResult Test_T2_A10_03_CosmicMapFivePercentBinomialRate(E2EContext ctx)
        {
            const string id = "T2-A10-03";
            Type sysType = ctx.Resolver.FindType("PlanetDiscover.Core.Cosmos.CosmicMapPathMinigameSystem");
            if (sysType == null)
                return ctx.MissingContractFail(id, "FAIL_UNTIL_M4", "PlanetDiscover.Core.Cosmos.CosmicMapPathMinigameSystem");

            Random rng = new Random(2026);
            int hits = 0;
            string methodUsed = null;
            for (int i = 0; i < 2000; i++)
            {
                double roll = rng.NextDouble();
                bool trig;
                if (!E2E2ContractHelpers.TryRollCosmicChestTrigger(ctx, sysType, 0, rng, roll, out trig, out methodUsed))
                {
                    return ctx.ProgressiveFail(id, "FAIL_UNTIL_M4", "CosmicMapPathMinigameSystem missing deterministic chest trigger method");
                }
                if (trig) hits++;
            }

            double pct = (hits * 100.0) / 2000.0;
            string ev = MiniJson.Obj(
                ("method", MiniJson.Str(methodUsed)),
                ("trials", MiniJson.Int(2000)),
                ("hits", MiniJson.Int(hits)),
                ("rate_pct", MiniJson.Num(Math.Round(pct, 3)))
            );
            if (hits < 64 || hits > 136)
                return ctx.ProgressiveFail(id, "FAIL_UNTIL_M4", "Empirical trigger rate " + pct.ToString("F2", CultureInfo.InvariantCulture) + "% (" + hits + "/2000) outside [3.2%, 6.8%]", ev);
            return ctx.Pass(id, "CosmicMapPath chest trigger empirical rate=" + pct.ToString("F2", CultureInfo.InvariantCulture) + "% (" + hits + "/2000) within 5% binomial window", ev);
        }

        private static E2ECaseResult Test_T2_A10_04_ArconteEterCooldownLockAndPressagioCaps(E2EContext ctx)
        {
            const string id = "T2-A10-04";
            List<string> issues = new List<string>();

            if (Math.Abs(SpecialCosmicMageClassSystem.MeteorUltimateCooldownSeconds - 300f) > 0.01f)
                issues.Add("MeteorCD=" + SpecialCosmicMageClassSystem.MeteorUltimateCooldownSeconds);
            if (Math.Abs(SpecialCosmicMageClassSystem.PressagioPhysicalDefMultiplier - 0.75f) > 0.001f)
                issues.Add("PressagioPhys=" + SpecialCosmicMageClassSystem.PressagioPhysicalDefMultiplier);
            if (Math.Abs(SpecialCosmicMageClassSystem.PressagioMagicDefMultiplier - 0.75f) > 0.001f)
                issues.Add("PressagioMag=" + SpecialCosmicMageClassSystem.PressagioMagicDefMultiplier);
            if (Math.Abs(SpecialCosmicMageClassSystem.PressagioBossDefMultiplier - 0.85f) > 0.001f)
                issues.Add("PressagioBoss=" + SpecialCosmicMageClassSystem.PressagioBossDefMultiplier);

            CombatUnitState unit = new CombatUnitState { UnitId = "e2e_arconte", Level = 80 };
            bool applied = ArcanaProfessionCatalog.ApplyProfessionToUnit(unit, SpecialCosmicMageClassSystem.ClassId);
            if (!applied) issues.Add("failed_to_apply_arconte_eter");

            unit.SetSkillCooldown(SpecialCosmicMageClassSystem.SkillMeteorUltId, SpecialCosmicMageClassSystem.MeteorUltimateCooldownSeconds);
            if (!unit.HasAnySkillOnCooldown()) issues.Add("HasAnySkillOnCooldown_false_with_300s_cd");

            bool switchedWhileCd = ArcanaProfessionCatalog.ApplyProfessionToUnit(unit, "luminar");
            if (switchedWhileCd) issues.Add("class_switch_allowed_while_meteor_on_300s_cooldown");
            if (!SpecialCosmicMageClassSystem.IsSpecialCosmicMage(unit)) issues.Add("class_mutated_despite_blocked_switch");

            unit.SkillCooldowns.Clear();
            unit.GlobalCooldownRemaining = 0f;
            bool switchedAfterClear = ArcanaProfessionCatalog.ApplyProfessionToUnit(unit, "luminar");
            if (!switchedAfterClear) issues.Add("class_switch_still_blocked_after_cooldown_clear");

            string ev = MiniJson.Obj(
                ("meteor_cd", MiniJson.Num(SpecialCosmicMageClassSystem.MeteorUltimateCooldownSeconds)),
                ("pressagio_mob_mult", MiniJson.Num(SpecialCosmicMageClassSystem.PressagioPhysicalDefMultiplier)),
                ("pressagio_boss_mult", MiniJson.Num(SpecialCosmicMageClassSystem.PressagioBossDefMultiplier)),
                ("blocked_during_cd", MiniJson.Bool(!switchedWhileCd)),
                ("allowed_after_clear", MiniJson.Bool(switchedAfterClear)),
                ("issues", MiniJson.StrArray(issues))
            );
            if (issues.Count > 0)
                return ctx.Fail(id, "Arconte do Eter anti-exploit/Pressagio check failed: " + string.Join("; ", issues), ev);
            return ctx.Pass(id, "Arconte do Eter 300s meteor cooldown locks class switch (anti-exploit) and Pressagio -25% mob / -15% boss caps verified", ev);
        }

        // ---------------------------------------------------------------------
        // A11: Dream World & Squad Battle Boundaries
        // ---------------------------------------------------------------------

        private static E2ECaseResult Test_T2_A11_01_DreamWorldTierAndTimerClamps(E2EContext ctx)
        {
            const string id = "T2-A11-01";
            List<string> issues = new List<string>();

            if (DreamWorldRules.TierForCrystals(-1) != DreamTier.Errante) issues.Add("Tier(-1)!=Errante");
            if (DreamWorldRules.TierForCrystals(0) != DreamTier.Errante) issues.Add("Tier(0)!=Errante");
            if (DreamWorldRules.TierForCrystals(2) != DreamTier.Errante) issues.Add("Tier(2)!=Errante");
            if (DreamWorldRules.TierForCrystals(3) != DreamTier.Lucido) issues.Add("Tier(3)!=Lucido");
            if (DreamWorldRules.TierForCrystals(6) != DreamTier.Lucido) issues.Add("Tier(6)!=Lucido");
            if (DreamWorldRules.TierForCrystals(7) != DreamTier.Pesadelo) issues.Add("Tier(7)!=Pesadelo");
            if (DreamWorldRules.TierForCrystals(99) != DreamTier.Pesadelo) issues.Add("Tier(99)!=Pesadelo");
            if (!DreamWorldRules.ShowsNightmareFissures(6) || DreamWorldRules.ShowsNightmareFissures(5) || DreamWorldRules.ShowsNightmareFissures(7))
                issues.Add("ShowsNightmareFissures_not_exact_6");

            double[] sleepProbes = new double[] { -1.0, 0.0, 0.5, 1.0, 5.0, double.NaN };
            for (int i = 0; i < sleepProbes.Length; i++)
            {
                float s = DreamWorldRules.RollSleepSeconds(sleepProbes[i]);
                if (!E2E2ContractHelpers.IsFinite(s) || s < DreamWorldRules.MinSleepSeconds || s > DreamWorldRules.MaxSleepSeconds)
                    issues.Add("RollSleepSeconds(" + sleepProbes[i] + ")=" + s);
            }

            float totalExt = 0f;
            float afterExt = DreamWorldRules.ApplyLucidExtension(DreamTier.Lucido, 50f, ref totalExt);
            if (!E2E2ContractHelpers.IsFinite(afterExt) || afterExt > DreamWorldRules.MaxSleepSeconds + 0.001f)
                issues.Add("ApplyLucidExtension_exceeded_60s=" + afterExt);

            float totalExtErr = 0f;
            float errExt = DreamWorldRules.ApplyLucidExtension(DreamTier.Errante, 20f, ref totalExtErr);
            if (Math.Abs(errExt - 20f) > 0.001f || totalExtErr != 0f)
                issues.Add("Errante_allowed_lucid_extension");

            if (!DreamWorldRules.DeathWakesWithoutPenalty(DreamTier.Errante) ||
                !DreamWorldRules.DeathWakesWithoutPenalty(DreamTier.Lucido) ||
                !DreamWorldRules.DeathWakesWithoutPenalty(DreamTier.Pesadelo))
                issues.Add("DeathWakesWithoutPenalty_false");

            DreamReturnTicket selfTicket = DreamWorldRules.MakeTicket(DreamWorldRules.SceneName, "dream_lucido", "camp", 0f, 0f, 0f, 0f);
            if (selfTicket.IsValid) issues.Add("MakeTicket(Scene_DreamWorld)_allowed_recursion");

            string ev = MiniJson.Obj(
                ("ext_capped_at", MiniJson.Num(afterExt)),
                ("issues", MiniJson.StrArray(issues))
            );
            if (issues.Count > 0)
                return ctx.Fail(id, "DreamWorldRules boundary checks failed: " + string.Join("; ", issues), ev);
            return ctx.Pass(id, "DreamWorldRules crystal tiers (-1..99), [10..60s] sleep & lucid extension clamps, and recursion guard verified", ev);
        }

        private static E2ECaseResult Test_T2_A11_03_SquadBattle96x96BoundsAndLv6UpgradeCap(E2EContext ctx)
        {
            const string id = "T2-A11-03";
            List<string> issues = new List<string>();
            SquadBattleSession session = SquadBattleSession.CreatePlanetaryConquest("planet_terra_nova", "Terra Nova", 2, null, "E2EHero", SquadAiDifficulty.Normal, 1337);
            SquadGrid grid = session.Sim.Grid;

            if (grid.Width != 96 || grid.Height != 96)
                issues.Add("grid_size=" + grid.Width + "x" + grid.Height + " (expected 96x96)");

            var oob = new (int x, int z)[] { (-1, 0), (0, -1), (96, 0), (0, 96) };
            for (int i = 0; i < oob.Length; i++)
            {
                if (grid.InBounds(oob[i].x, oob[i].z)) issues.Add("InBounds_true_for_oob_" + oob[i].x + "_" + oob[i].z);
                if (grid.IsWalkable(oob[i].x, oob[i].z)) issues.Add("IsWalkable_true_for_oob");
                if (grid.OccupantAt(oob[i].x, oob[i].z) != -1) issues.Add("OccupantAt_oob!=-1");
            }
            if (grid.CanPlace(new Vec2(-10f, -10f), 2, null)) issues.Add("CanPlace_oob_true");
            Vec2 near = grid.NearestWalkable(new Vec2(-50f, -50f), 4);
            if (!E2E2ContractHelpers.IsFinite(near.X) || !E2E2ContractHelpers.IsFinite(near.Z)) issues.Add("NearestWalkable_nonfinite");
            List<Vec2> oobPath = grid.FindPath(new Vec2(-20f, -20f), new Vec2(300f, 300f), 100);
            if (oobPath == null) issues.Add("FindPath_oob_returned_null");

            // Upgrade Citadel Lv. 1 -> 2 -> 3 -> 4 -> 5 (Ok), then Lv. 6 -> Invalid with 0 deduction
            SquadPlayerState human = session.Sim.Player(SquadFaction.Expedition);
            human.Minerals = 50000;
            human.Metals = 50000;
            for (int expectedNext = 2; expectedNext <= SquadStructureUpgradeRules.MaxLevel; expectedNext++)
            {
                SquadCommandResult r = session.Sim.TryUpgradeStructure(SquadFaction.Expedition, SquadStructureBranch.Citadel);
                if (r != SquadCommandResult.Ok)
                {
                    issues.Add("Citadel_upgrade_to_" + expectedNext + "_returned_" + r);
                    continue;
                }
                if (human.GetStructureLevel(SquadStructureBranch.Citadel) != expectedNext - 1)
                    issues.Add("Citadel_upgrade_to_" + expectedNext + "_completed_instantly");
                SquadCommandResult dup = session.Sim.TryUpgradeStructure(SquadFaction.Expedition, SquadStructureBranch.Citadel);
                if (dup != SquadCommandResult.NotReady)
                    issues.Add("Citadel_dup_upgrade_to_" + expectedNext + "_returned_" + dup);
                float dur = session.Sim.GetStructureUpgradeDurationSeconds(SquadStructureBranch.Citadel, expectedNext);
                float elapsed = 0f;
                while (elapsed < dur + 1f && human.GetStructureLevel(SquadStructureBranch.Citadel) < expectedNext)
                {
                    session.Sim.Tick(0.25f);
                    elapsed += 0.25f;
                }
                if (human.GetStructureLevel(SquadStructureBranch.Citadel) != expectedNext)
                    issues.Add("Citadel_upgrade_to_" + expectedNext + "_did_not_complete_after_" + elapsed + "s");
            }
            int lvAfter5 = human.GetStructureLevel(SquadStructureBranch.Citadel);
            if (lvAfter5 != 5) issues.Add("Citadel_level_after_upgrades=" + lvAfter5);

            var specMax = SquadStructureUpgradeRules.GetUpgradeSpec(human, SquadStructureBranch.Citadel);
            if (!specMax.IsMaxed) issues.Add("GetUpgradeSpec_at_Lv5_not_IsMaxed");

            int minBefore6 = human.Minerals;
            int metBefore6 = human.Metals;
            SquadCommandResult r6 = session.Sim.TryUpgradeStructure(SquadFaction.Expedition, SquadStructureBranch.Citadel);
            if (r6 != SquadCommandResult.Invalid) issues.Add("Lv6_upgrade_returned_" + r6 + " (expected Invalid)");
            if (human.Minerals != minBefore6 || human.Metals != metBefore6) issues.Add("Lv6_upgrade_deducted_resources");

            if (SquadStructureUpgradeRules.CanUpgrade(null, SquadFaction.Expedition, SquadStructureBranch.Citadel) != SquadCommandResult.Invalid)
                issues.Add("CanUpgrade(null)!=Invalid");
            if (SquadStructureUpgradeRules.CanUpgrade(session.Sim, SquadFaction.Expedition, SquadStructureBranch.None) != SquadCommandResult.Invalid)
                issues.Add("CanUpgrade(None)!=Invalid");

            string ev = MiniJson.Obj(
                ("grid", MiniJson.Str(grid.Width + "x" + grid.Height)),
                ("citadel_level", MiniJson.Int(lvAfter5)),
                ("lv6_result", MiniJson.Str(r6.ToString())),
                ("issues", MiniJson.StrArray(issues))
            );
            if (issues.Count > 0)
                return ctx.Fail(id, "SquadBattle 96x96 bounds / Lv.6 cap failed: " + string.Join("; ", issues), ev);
            return ctx.Pass(id, "SquadBattle 96x96 grid OOB safety and Citadel Lv.1->5 OK / Lv.6 Invalid (0 deduction) verified", ev);
        }

        // ---------------------------------------------------------------------
        // A12: Khar-Dun & Vael-Mora Boundaries
        // ---------------------------------------------------------------------

        private static E2ECaseResult Test_T2_A12_01_KharDunPillarPuzzleFailureAndPartnerTakeover(E2EContext ctx)
        {
            const string id = "T2-A12-01";
            List<string> issues = new List<string>();

            // 1. Exact solution immediately solves & materializes crystal bridge
            Chapter01TrilogyProgressState stOk = new Chapter01TrilogyProgressState();
            CavernPillarSymbol[] sol = KharDunPillarPuzzleData.Solution;
            PillarChoiceOutcome lastOk = PillarChoiceOutcome.Rejected;
            for (int i = 0; i < 4; i++)
                lastOk = KharDunPillarPuzzle.Choose(stOk, i, sol[i]);
            if (lastOk != PillarChoiceOutcome.CorrectCombination || !stOk.CenarioBPillarPuzzleSolved || !stOk.CenarioBCrystalBridgeMaterialized)
                issues.Add("exact_solution_failed(" + lastOk + ")");

            // 2. Invalid indices rejected
            Chapter01TrilogyProgressState stFail = new Chapter01TrilogyProgressState();
            if (KharDunPillarPuzzle.Choose(stFail, -1, CavernPillarSymbol.ArcC) != PillarChoiceOutcome.Rejected)
                issues.Add("index_-1_not_rejected");
            if (KharDunPillarPuzzle.Choose(stFail, 4, CavernPillarSymbol.ArcC) != PillarChoiceOutcome.Rejected)
                issues.Add("index_4_not_rejected");

            // 3. 1st wrong combo -> WrongCombination, war active, CanChoose false, GlowState Wrong
            PillarChoiceOutcome w1 = PillarChoiceOutcome.Rejected;
            for (int i = 0; i < 4; i++)
                w1 = KharDunPillarPuzzle.Choose(stFail, i, CavernPillarSymbol.JaggedC);
            if (w1 != PillarChoiceOutcome.WrongCombination || !stFail.CenarioBPillarWarActive || KharDunPillarPuzzle.CanChoose(stFail, 0))
                issues.Add("wrong1_failed(outcome=" + w1 + ",war=" + stFail.CenarioBPillarWarActive + ")");
            if (KharDunPillarPuzzle.GlowStateOf(stFail, 0) != PillarGlowState.Wrong)
                issues.Add("wrong1_glow=" + KharDunPillarPuzzle.GlowStateOf(stFail, 0));

            // 4. OnWarCleared resets choices while keeping attempts == 1
            KharDunPillarPuzzle.OnWarCleared(stFail);
            if (stFail.CenarioBPillarWarActive || stFail.CenarioBPillarWrongAttempts != 1 || stFail.CenarioBPillarChosenSymbols[0] != -1)
                issues.Add("OnWarCleared_state_mismatch");

            // 5. 2nd wrong combo -> PartnerTakesOver -> ApplyPartnerSolve -> solved (0 soft-lock)
            PillarChoiceOutcome w2 = PillarChoiceOutcome.Rejected;
            for (int i = 0; i < 4; i++)
                w2 = KharDunPillarPuzzle.Choose(stFail, i, CavernPillarSymbol.ArcC);
            if (w2 != PillarChoiceOutcome.PartnerTakesOver)
                issues.Add("wrong2_outcome=" + w2 + " (expected PartnerTakesOver)");
            KharDunPillarPuzzle.ApplyPartnerSolve(stFail);
            if (!stFail.CenarioBPillarPuzzleSolved || !stFail.CenarioBPillarSolvedByPartner || !stFail.CenarioBCrystalBridgeMaterialized || stFail.CenarioBPillarWarActive)
                issues.Add("ApplyPartnerSolve_failed");

            string ev = MiniJson.Obj(("issues", MiniJson.StrArray(issues)));
            if (issues.Count > 0)
                return ctx.Fail(id, "KharDunPillarPuzzle edge transitions failed: " + string.Join("; ", issues), ev);
            return ctx.Pass(id, "KharDunPillarPuzzle solution, invalid index rejection, 1st-fail war, OnWarCleared, and 2nd-fail PartnerTakesOver verified", ev);
        }

        private static E2ECaseResult Test_T2_A12_02_SerpentTribunalPrereqHostileAndTimeout(E2EContext ctx)
        {
            const string id = "T2-A12-02";
            List<string> issues = new List<string>();

            // (1) hasMemory=true, inscriptions=1 -> Q4 has no reachable correct, fails PreRequisitoOcultoAusente
            {
                SerpentTribunal t = new SerpentTribunal();
                t.Begin(true, 1);
                t.Answer("q1_b");
                t.Answer("q2_b");
                t.Tick(2.5f);
                t.Answer("q3_a");
                if (t.CurrentRoundHasReachableCorrect()) issues.Add("case1_q4_should_not_have_reachable_correct");
                t.Answer("q4_a");
                if (t.Phase != TribunalPhase.Reprovado || t.FailReason != TribunalFailReason.PreRequisitoOcultoAusente)
                    issues.Add("case1_expected_PreRequisitoOcultoAusente_got_" + t.Phase + "/" + t.FailReason);
            }

            // (2) hasMemory=false, inscriptions=2 -> Q5 has no reachable correct, fails PreRequisitoOcultoAusente
            {
                SerpentTribunal t = new SerpentTribunal();
                t.Begin(false, 2);
                t.Answer("q1_b");
                t.Answer("q2_b");
                t.Tick(2.5f);
                t.Answer("q3_a");
                t.Answer("q4_c");
                if (t.CurrentRoundHasReachableCorrect()) issues.Add("case2_q5_should_not_have_reachable_correct");
                t.Answer("q5_a");
                if (t.Phase != TribunalPhase.Reprovado || t.FailReason != TribunalFailReason.PreRequisitoOcultoAusente)
                    issues.Add("case2_expected_PreRequisitoOcultoAusente_got_" + t.Phase + "/" + t.FailReason);
            }

            // (3) ReportHostileInput during FalsoBote -> Reprovado(HostilidadeNoFalsoBote)
            {
                SerpentTribunal t = new SerpentTribunal();
                t.Begin(true, 2);
                t.Answer("q1_b");
                t.Answer("q2_b");
                if (t.Phase != TribunalPhase.FalsoBote) issues.Add("case3_expected_FalsoBote");
                t.ReportHostileInput();
                if (t.Phase != TribunalPhase.Reprovado || t.FailReason != TribunalFailReason.HostilidadeNoFalsoBote)
                    issues.Add("case3_expected_HostilidadeNoFalsoBote_got_" + t.Phase + "/" + t.FailReason);
            }

            // (4) Tick(14.5f) -> Reprovado(TempoEsgotado)
            {
                SerpentTribunal t = new SerpentTribunal();
                t.Begin(true, 2);
                t.Tick(14.5f);
                if (t.Phase != TribunalPhase.Reprovado || t.FailReason != TribunalFailReason.TempoEsgotado)
                    issues.Add("case4_expected_TempoEsgotado_got_" + t.Phase + "/" + t.FailReason);
            }

            // (5) Coherent 5-round run -> Aprovado + VaelMoraProgress grants Key 2 & HasAcidImmunity
            {
                SerpentTribunal t = new SerpentTribunal();
                t.Begin(true, 2);
                t.Answer("q1_b");
                t.Answer("q2_b");
                t.Tick(2.5f);
                t.Answer("q3_a");
                t.Answer("q4_c");
                t.Answer("q5_c");
                if (t.Phase != TribunalPhase.Aprovado)
                    issues.Add("case5_expected_Aprovado_got_" + t.Phase + "/" + t.FailReason);

                VaelMoraProgress p = new VaelMoraProgress();
                p.ResolveGuardian(VaelMoraGuardian.SerpenteTresCabecas, GuardianOutcome.ConvencidoEmPaz);
                if (!p.HasKey(VaelMoraGuardian.SerpenteTresCabecas) || !p.HasAcidImmunity)
                    issues.Add("case5_peace_did_not_grant_key2_and_acid_immunity");
            }

            string ev = MiniJson.Obj(("issues", MiniJson.StrArray(issues)));
            if (issues.Count > 0)
                return ctx.Fail(id, "SerpentTribunal boundary cases failed: " + string.Join("; ", issues), ev);
            return ctx.Pass(id, "SerpentTribunal missing prereqs (Q4/Q5), FalsoBote hostility, 14.5s timeout, and coherent Aprovado path verified", ev);
        }

        private static E2ECaseResult Test_T2_A12_03_VaelMoraAcidImmunityAndAbyssBoundaries(E2EContext ctx)
        {
            const string id = "T2-A12-03";
            List<string> issues = new List<string>();

            VaelMoraProgress prog = new VaelMoraProgress();
            if (prog.CanDiveIntoAbyss) issues.Add("initial_CanDiveIntoAbyss_true");
            if (prog.EvaluateAcidContact(false) != AcidContactResult.Seguro) issues.Add("out_of_acid_not_Seguro");
            if (prog.EvaluateAcidContact(true) != AcidContactResult.MorteInstantanea) issues.Add("no_immunity_acid_not_MorteInstantanea");
            if (Math.Abs(AcidCloudRules.DamagePerSecondFor(false) - 60f) > 0.01f) issues.Add("AcidCloud(false)!=60");
            if (Math.Abs(AcidCloudRules.DamagePerSecondFor(true) - 0f) > 0.01f) issues.Add("AcidCloud(true)!=0");

            prog.ResolveGuardian(VaelMoraGuardian.SerpenteTresCabecas, GuardianOutcome.VencidoEmCombate);
            if (!prog.CanDiveIntoAbyss || prog.EvaluateAcidContact(true) != AcidContactResult.ImuneAoAcido)
                issues.Add("immune_acid_failed");

            if (VaelMoraAbyssLabyrinth.Chests.Length != 4)
                issues.Add("abyss_chests=" + VaelMoraAbyssLabyrinth.Chests.Length + " (expected 4)");

            // Entrance (2,2) -> BossExit (58,12) reachable; Secret pocket (49,4) blocked until wallBroken=true
            if (!VaelMoraAbyssLabyrinth.IsReachable(2, 2, 58, 12, false))
                issues.Add("entrance_to_boss_exit_unreachable");
            if (VaelMoraAbyssLabyrinth.IsReachable(2, 2, 49, 4, false))
                issues.Add("secret_pocket_reachable_before_wall_broken");
            if (!VaelMoraAbyssLabyrinth.IsReachable(2, 2, 49, 4, true))
                issues.Add("secret_pocket_unreachable_after_wall_broken");

            for (int i = 0; i < VaelMoraAbyssLabyrinth.Chests.Length; i++)
                prog.MarkChestOpened(VaelMoraAbyssLabyrinth.Chests[i].Id);

            VaelMoraProgress loaded = VaelMoraProgress.FromSaveString(prog.ToSaveString());
            if (loaded == null || loaded.OpenedChestIds.Count != 4 || !loaded.HasAcidImmunity)
                issues.Add("abyss_chests_save_roundtrip_failed");

            string ev = MiniJson.Obj(
                ("chests_count", MiniJson.Int(VaelMoraAbyssLabyrinth.Chests.Length)),
                ("issues", MiniJson.StrArray(issues))
            );
            if (issues.Count > 0)
                return ctx.Fail(id, "Vael-Mora acid immunity / abyss boundaries failed: " + string.Join("; ", issues), ev);
            return ctx.Pass(id, "Vael-Mora acid contact & cloud damage, Abyss reachability & secret-wall gate, and 4-chest persistence verified", ev);
        }

        private static E2ECaseResult Test_T2_A12_04_BossUniqueAmpulhetaVaelAndRankGates(E2EContext ctx)
        {
            const string id = "T2-A12-04";
            List<string> issues = new List<string>();
            string ampId = BossUniqueItemRules.AmpulhetaVaelId;
            if (ampId != "boss_ampulheta_vael") issues.Add("AmpulhetaVaelId=" + ampId);

            ItemDefinition def = ItemCatalog.Get(ampId);
            if (def == null)
            {
                issues.Add("boss_ampulheta_vael_missing_from_ItemCatalog");
            }
            else
            {
                if (!BossUniqueItemRules.IsBossExclusive(def)) issues.Add("IsBossExclusive_false");
                if (def.BossSourceSpeciesId != "vaelmora_boss_vael") issues.Add("BossSourceSpeciesId=" + def.BossSourceSpeciesId);
                if (BossUniqueItemRules.CanAppearInShopForSale(def)) issues.Add("allowed_in_shop");
                if (BossUniqueItemRules.CanBeQuickSoldAsJunk(def)) issues.Add("allowed_quick_sell_junk");
                if (BossUniqueItemRules.CanDropInRegularChest(def)) issues.Add("allowed_regular_chest");
            }

            if (BossUniqueItemRules.CanDropFromRank(MonsterCombatRank.Soldier, false)) issues.Add("allowed_Soldier_rank");
            if (BossUniqueItemRules.CanDropFromRank(MonsterCombatRank.General, false)) issues.Add("allowed_General_rank");
            if (!BossUniqueItemRules.CanDropFromRank(MonsterCombatRank.UniqueBoss, false)) issues.Add("blocked_UniqueBoss_rank");

            BestiaryMonsterEntry fakeMob = new BestiaryMonsterEntry { SpeciesId = "khardun_mob_1", Rank = MonsterCombatRank.Soldier, IsBoss = false };
            BestiaryMonsterEntry fakeBoss = new BestiaryMonsterEntry { SpeciesId = "vaelmora_boss_vael", Rank = MonsterCombatRank.UniqueBoss, IsBoss = true };
            if (BossUniqueItemRules.CanItemDropFromMonster(ampId, fakeMob)) issues.Add("allowed_on_soldier_entry");
            if (!BossUniqueItemRules.CanItemDropFromMonster(ampId, fakeBoss)) issues.Add("blocked_on_boss_entry");

            string ev = MiniJson.Obj(
                ("ampulheta_id", MiniJson.Str(ampId)),
                ("source_species", MiniJson.Str(def != null ? def.BossSourceSpeciesId : null)),
                ("issues", MiniJson.StrArray(issues))
            );
            if (issues.Count > 0)
                return ctx.Fail(id, "BossUniqueItemRules Ampulheta de Vael / rank gates failed: " + string.Join("; ", issues), ev);
            return ctx.Pass(id, "boss_ampulheta_vael bound to vaelmora_boss_vael and strictly gated to UniqueBoss only", ev);
        }

        // ---------------------------------------------------------------------
        // A13: Phases 3-6 Enigmas & Miragem Level Bridge
        // ---------------------------------------------------------------------

        private static E2ECaseResult Test_T2_A13_01_Phase3To6EnigmaNegativeAndResetSafety(E2EContext ctx)
        {
            const string id = "T2-A13-01";
            var chapterSpecs = new (string label, string ns, string[] keywords)[]
            {
                ("FerrumIX", "PlanetDiscover.Core.FerrumIX", new string[] { "Enigma", "Puzzle", "Manometer" }),
                ("NoZero", "PlanetDiscover.Core.NoZero", new string[] { "Enigma", "Puzzle", "Harmonic", "Symphony" }),
                ("MiragemDeVidro", "PlanetDiscover.Core.MiragemDeVidro", new string[] { "Enigma", "Puzzle", "Chess" }),
                ("SelvaVyr", "PlanetDiscover.Core.SelvaVyr", new string[] { "Enigma", "Puzzle", "Pollination", "Spore" })
            };

            List<string> missingChapters = new List<string>();
            List<string> issues = new List<string>();

            for (int i = 0; i < chapterSpecs.Length; i++)
            {
                var ch = chapterSpecs[i];
                Type enigmaType = E2E2ContractHelpers.FindEnigmaTypeInChapter(ctx, ch.ns, ch.keywords);
                if (enigmaType == null)
                {
                    missingChapters.Add(ch.label);
                    continue;
                }
                object inst = ctx.Resolver.TryCreateInstance(enigmaType);
                if (inst == null)
                {
                    issues.Add(ch.label + ":cannot_instantiate");
                    continue;
                }

                // Submit negative & out-of-range inputs and repeated single moves -> must remain unsolved with 0 throws
                int[] badInts = new int[] { -1, -99, 999, 0, 0, 0 };
                for (int b = 0; b < badInts.Length; b++)
                {
                    string mName;
                    string mErr;
                    if (!E2E2ContractHelpers.TryInvokeEnigmaAction(inst, enigmaType, badInts[b], "invalid_oob_" + badInts[b], out mName, out mErr))
                    {
                        if (!string.IsNullOrEmpty(mErr))
                            issues.Add(ch.label + ":threw_on_" + badInts[b] + "(" + mErr + ")");
                        else
                            issues.Add(ch.label + ":no_invocable_action");
                        break;
                    }
                }

                bool solvedAfterBad;
                if (!E2E2ContractHelpers.TryReadExplicitBoolSolved(enigmaType, inst, out solvedAfterBad))
                    issues.Add(ch.label + ":missing_IsSolved");
                else if (solvedAfterBad)
                    issues.Add(ch.label + ":solved_by_invalid_or_repeated_moves");

                string hint = E2E2ContractHelpers.TryReadNonEmptyHintOrFeedback(enigmaType, inst);
                if (string.IsNullOrWhiteSpace(hint))
                    issues.Add(ch.label + ":empty_or_missing_hint_string");

                object dummy;
                string rErr;
                if (!ctx.Resolver.TryInvokeInstance(inst, "Reset", new object[0], out dummy, out rErr))
                    issues.Add(ch.label + ":Reset_failed(" + rErr + ")");
                else
                {
                    bool solvedAfterReset;
                    if (E2E2ContractHelpers.TryReadExplicitBoolSolved(enigmaType, inst, out solvedAfterReset) && solvedAfterReset)
                        issues.Add(ch.label + ":solved_after_Reset");
                }

                // Non-dead-stub liveness & clean Reset restoration guard (rejects empty Step/Reset no-op stubs)
                E2E2ContractHelpers.EnigmaVerificationReport rep = E2E2ContractHelpers.VerifyEnigmaFullBehavior(ctx, enigmaType);
                if (rep.SolvedInOneClick)
                    issues.Add(ch.label + ":solved_in_1_click(" + rep.OneClickMethod + ")");
                if (string.IsNullOrWhiteSpace(rep.InitialSaveString))
                    issues.Add(ch.label + ":empty_or_missing_save_serialization");
                if (!rep.ObservableStateMutated)
                    issues.Add(ch.label + ":dead_noop_no_state_mutation");
                if (!rep.SolvedInMultiStep || rep.SolveStepCount < 2)
                    issues.Add(ch.label + ":unsolvable_or_dead_enigma");
                else if (!rep.ResetSucceeded || !rep.ResetClearedSolved || !rep.ResetRestoredInitialState)
                    issues.Add(ch.label + ":reset_did_not_restore_initial_state(" + (rep.ResetDetail ?? "unknown") + ")");
            }

            string ev = MiniJson.Obj(
                ("missing_chapters", MiniJson.StrArray(missingChapters)),
                ("issues", MiniJson.StrArray(issues))
            );
            if (missingChapters.Count > 0)
                return ctx.MissingContractFail(id, "FAIL_UNTIL_M6", "Phase 3-6 multi-step enigma types (" + string.Join(", ", missingChapters) + ")");
            if (issues.Count > 0)
                return ctx.ProgressiveFail(id, "FAIL_UNTIL_M6", "Phase 3-6 enigma negative/reset safety failed: " + string.Join("; ", issues), ev);
            return ctx.Pass(id, "All 4 Phase 3-6 enigmas reject negative/out-of-range/repeated moves, exhibit live multi-step state transitions, provide non-empty guidance, and Reset cleanly", ev);
        }

        private static E2ECaseResult Test_T2_A13_04_MiragemEntryLevelBridgeAndGapDamage(E2EContext ctx)
        {
            const string id = "T2-A13-04";
            List<MiragemEnemySpawnSpec> spawns = MiragemWorldData.GetEnemySpawns();
            if (spawns == null || spawns.Count == 0)
                return ctx.Fail(id, "MiragemWorldData.GetEnemySpawns returned empty list");

            int minEntryLv = int.MaxValue;
            int miniBossLv = -1;
            int finalBossLv = -1;
            for (int i = 0; i < spawns.Count; i++)
            {
                MiragemEnemySpawnSpec s = spawns[i];
                if (s.Zone == MiragemZoneId.Zone05a_PonteDeCorrentes && !s.IsMiniBoss && !s.IsFinalBoss)
                    minEntryLv = Math.Min(minEntryLv, s.Level);
                if (s.Zone == MiragemZoneId.Zone05c_CriptaBranca && s.IsMiniBoss)
                    miniBossLv = s.Level;
                if (s.Zone == MiragemZoneId.Zone05d_LabirintoPsiquico && s.IsFinalBoss)
                    finalBossLv = s.Level;
            }

            float gapMult = CombatEarlyGameBalanceSystem.ComputeLevelGapDamageMultiplier(44, minEntryLv);
            List<string> issues = new List<string>();
            if (minEntryLv > 48) issues.Add("Zone05a_min_level=" + minEntryLv + " (>48; cliff from NoZero Lv.44)");
            if (miniBossLv < 62 || miniBossLv > 66) issues.Add("Zone05c_miniBoss_level=" + miniBossLv + " (expected [62,66])");
            if (finalBossLv < 66 || finalBossLv > 70) issues.Add("Zone05d_finalBoss_level=" + finalBossLv + " (expected [66,70])");
            if (!E2E2ContractHelpers.IsFinite(gapMult) || gapMult < 0.20f)
                issues.Add("ComputeLevelGapDamageMultiplier(44," + minEntryLv + ")=" + gapMult.ToString("F3", CultureInfo.InvariantCulture) + " (<0.20)");

            string ev = MiniJson.Obj(
                ("zone05a_min_level", MiniJson.Int(minEntryLv)),
                ("zone05c_miniboss_level", MiniJson.Int(miniBossLv)),
                ("zone05d_finalboss_level", MiniJson.Int(finalBossLv)),
                ("lv44_gap_damage_mult", MiniJson.Num(Math.Round(gapMult, 4))),
                ("issues", MiniJson.StrArray(issues))
            );
            if (issues.Count > 0)
                return ctx.ProgressiveFail(id, "FAIL_UNTIL_M6", "Miragem Lv.44->54 bridge boundary failed: " + string.Join("; ", issues), ev);
            return ctx.Pass(id, "Miragem entry zone bridged to Lv." + minEntryLv + " (Lv.44 gap mult=" + gapMult.ToString("F2", CultureInfo.InvariantCulture) + "), MiniBoss Lv." + miniBossLv + ", FinalBoss Lv." + finalBossLv, ev);
        }
    }
}
