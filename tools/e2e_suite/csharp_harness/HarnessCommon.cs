using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;

namespace PlanetDiscover.E2EHarness
{
    public sealed class E2ECaseResult
    {
        public string Id;
        public string Status;       // "PASS" | "FAIL" | "ERROR"
        public string Message;
        public string EvidenceJson; // JSON object string, default "{}"
    }

    public interface IE2ETestModule
    {
        void Register(IDictionary<string, Func<E2EContext, E2ECaseResult>> tests);
    }

    public static class MiniJson
    {
        public static string Escape(string s)
        {
            if (s == null) return "";
            StringBuilder sb = new StringBuilder(s.Length + 8);
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                switch (c)
                {
                    case '\\': sb.Append("\\\\"); break;
                    case '"': sb.Append("\\\""); break;
                    case '\b': sb.Append("\\b"); break;
                    case '\f': sb.Append("\\f"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20)
                        {
                            sb.Append("\\u");
                            sb.Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        }
                        else
                        {
                            sb.Append(c);
                        }
                        break;
                }
            }
            return sb.ToString();
        }

        public static string Str(string s)
        {
            if (s == null) return "null";
            return "\"" + Escape(s) + "\"";
        }

        public static string Bool(bool v)
        {
            return v ? "true" : "false";
        }

        public static string Int(long v)
        {
            return v.ToString(CultureInfo.InvariantCulture);
        }

        public static string Num(double v)
        {
            if (double.IsNaN(v) || double.IsInfinity(v)) return "null";
            return v.ToString("0.######", CultureInfo.InvariantCulture);
        }

        public static string StrArray(IEnumerable<string> items)
        {
            if (items == null) return "[]";
            StringBuilder sb = new StringBuilder();
            sb.Append('[');
            bool first = true;
            foreach (string item in items)
            {
                if (!first) sb.Append(',');
                first = false;
                sb.Append(Str(item));
            }
            sb.Append(']');
            return sb.ToString();
        }

        public static string RawArray(IEnumerable<string> rawJsonItems)
        {
            if (rawJsonItems == null) return "[]";
            StringBuilder sb = new StringBuilder();
            sb.Append('[');
            bool first = true;
            foreach (string item in rawJsonItems)
            {
                if (!first) sb.Append(',');
                first = false;
                sb.Append(string.IsNullOrEmpty(item) ? "null" : item);
            }
            sb.Append(']');
            return sb.ToString();
        }

        public static string Obj(params (string key, string rawJsonValue)[] pairs)
        {
            if (pairs == null || pairs.Length == 0) return "{}";
            StringBuilder sb = new StringBuilder();
            sb.Append('{');
            for (int i = 0; i < pairs.Length; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append(Str(pairs[i].key));
                sb.Append(':');
                sb.Append(string.IsNullOrEmpty(pairs[i].rawJsonValue) ? "null" : pairs[i].rawJsonValue);
            }
            sb.Append('}');
            return sb.ToString();
        }
    }

    public sealed class ContractResolver
    {
        public Assembly CoreAssembly { get; }
        private Type[] _cachedTypes;

        public ContractResolver(Assembly coreAssembly)
        {
            CoreAssembly = coreAssembly;
        }

        private Type[] GetAllTypes()
        {
            if (_cachedTypes != null) return _cachedTypes;
            try
            {
                _cachedTypes = CoreAssembly.GetTypes();
            }
            catch (ReflectionTypeLoadException ex)
            {
                _cachedTypes = ex.Types.Where(t => t != null).ToArray();
            }
            return _cachedTypes;
        }

        public Type FindType(string fullName)
        {
            if (string.IsNullOrWhiteSpace(fullName)) return null;
            Type exact = CoreAssembly.GetType(fullName, false, false);
            if (exact != null) return exact;
            Type ci = CoreAssembly.GetType(fullName, false, true);
            if (ci != null) return ci;

            string shortName = fullName.Contains(".")
                ? fullName.Substring(fullName.LastIndexOf('.') + 1)
                : fullName;
            Type[] all = GetAllTypes();
            for (int i = 0; i < all.Length; i++)
            {
                if (string.Equals(all[i].Name, shortName, StringComparison.OrdinalIgnoreCase))
                {
                    return all[i];
                }
            }
            return null;
        }

        public bool TypeExists(string fullName)
        {
            return FindType(fullName) != null;
        }

        public IReadOnlyList<Type> FindTypesInNamespace(string namespacePrefix, Func<Type, bool> predicate = null)
        {
            List<Type> matches = new List<Type>();
            Type[] all = GetAllTypes();
            for (int i = 0; i < all.Length; i++)
            {
                Type t = all[i];
                if (t == null || string.IsNullOrEmpty(t.Namespace)) continue;
                if (!t.Namespace.StartsWith(namespacePrefix, StringComparison.Ordinal)) continue;
                if (predicate != null && !predicate(t)) continue;
                matches.Add(t);
            }
            return matches;
        }

        public MethodInfo[] FindMethods(Type type, string methodName, bool includeInstance = true)
        {
            if (type == null || string.IsNullOrEmpty(methodName)) return Array.Empty<MethodInfo>();
            BindingFlags flags = BindingFlags.Public | BindingFlags.Static;
            if (includeInstance) flags |= BindingFlags.Instance;
            return type.GetMethods(flags)
                .Where(m => string.Equals(m.Name, methodName, StringComparison.Ordinal))
                .ToArray();
        }

        public MethodInfo FindStaticMethod(Type type, string methodName, params Type[] exactParamTypes)
        {
            return FindMethod(type, methodName, exactParamTypes != null && exactParamTypes.Length > 0 ? exactParamTypes : null, true);
        }

        public MethodInfo FindMethod(Type type, string methodName, Type[] argTypes = null, bool staticOnly = false)
        {
            if (type == null || string.IsNullOrEmpty(methodName)) return null;
            BindingFlags flags = BindingFlags.Public | BindingFlags.Static | (staticOnly ? BindingFlags.Default : BindingFlags.Instance);
            MethodInfo[] candidates = type.GetMethods(flags)
                .Where(m => string.Equals(m.Name, methodName, StringComparison.Ordinal))
                .ToArray();
            if (candidates.Length == 0) return null;
            if (argTypes == null) return candidates[0];

            for (int i = 0; i < candidates.Length; i++)
            {
                ParameterInfo[] ps = candidates[i].GetParameters();
                if (ps.Length == argTypes.Length)
                {
                    bool ok = true;
                    for (int k = 0; k < ps.Length; k++)
                    {
                        if (argTypes[k] != null && !ps[k].ParameterType.IsAssignableFrom(argTypes[k]))
                        {
                            ok = false;
                            break;
                        }
                    }
                    if (ok) return candidates[i];
                }
            }

            // Fallback: allow trailing optional parameters
            for (int i = 0; i < candidates.Length; i++)
            {
                ParameterInfo[] ps = candidates[i].GetParameters();
                if (ps.Length > argTypes.Length)
                {
                    bool ok = true;
                    for (int k = 0; k < argTypes.Length; k++)
                    {
                        if (argTypes[k] != null && !ps[k].ParameterType.IsAssignableFrom(argTypes[k]))
                        {
                            ok = false;
                            break;
                        }
                    }
                    for (int k = argTypes.Length; ok && k < ps.Length; k++)
                    {
                        if (!ps[k].IsOptional) ok = false;
                    }
                    if (ok) return candidates[i];
                }
            }
            return null;
        }

        private static bool TryPrepareArgs(ParameterInfo[] ps, object[] provided, out object[] finalArgs)
        {
            finalArgs = null;
            int supplied = provided == null ? 0 : provided.Length;
            if (supplied > ps.Length) return false;
            object[] buf = new object[ps.Length];
            for (int i = 0; i < ps.Length; i++)
            {
                if (i < supplied)
                {
                    object val = provided[i];
                    Type pt = ps[i].ParameterType;
                    if (pt.IsByRef) pt = pt.GetElementType();
                    if (val == null)
                    {
                        if (pt.IsValueType && Nullable.GetUnderlyingType(pt) == null)
                            return false;
                        buf[i] = null;
                    }
                    else if (pt.IsInstanceOfType(val))
                    {
                        buf[i] = val;
                    }
                    else
                    {
                        try
                        {
                            if (pt.IsEnum && val is string sVal)
                                buf[i] = Enum.Parse(pt, sVal, true);
                            else
                                buf[i] = Convert.ChangeType(val, pt, CultureInfo.InvariantCulture);
                        }
                        catch
                        {
                            return false;
                        }
                    }
                }
                else if (ps[i].IsOptional)
                {
                    buf[i] = ps[i].DefaultValue;
                }
                else
                {
                    return false;
                }
            }
            finalArgs = buf;
            return true;
        }

        public bool TryInvokeStatic(Type type, string methodName, object[] args, out object result, out string error)
        {
            result = null;
            error = null;
            if (type == null)
            {
                error = "Type is null";
                return false;
            }
            MethodInfo[] methods = FindMethods(type, methodName, includeInstance: false);
            for (int i = 0; i < methods.Length; i++)
            {
                object[] finalArgs;
                if (!TryPrepareArgs(methods[i].GetParameters(), args, out finalArgs))
                    continue;
                try
                {
                    result = methods[i].Invoke(null, finalArgs);
                    return true;
                }
                catch (TargetInvocationException tie)
                {
                    Exception inner = tie.InnerException ?? tie;
                    error = inner.GetType().Name + ": " + inner.Message;
                    return false;
                }
                catch (Exception ex)
                {
                    error = ex.GetType().Name + ": " + ex.Message;
                    return false;
                }
            }
            error = "No matching static method " + type.Name + "." + methodName;
            return false;
        }

        public bool TryInvokeInstance(object instance, string methodName, object[] args, out object result, out string error)
        {
            result = null;
            error = null;
            if (instance == null)
            {
                error = "Instance is null";
                return false;
            }
            Type type = instance.GetType();
            MethodInfo[] methods = type.GetMethods(BindingFlags.Public | BindingFlags.Instance)
                .Where(m => string.Equals(m.Name, methodName, StringComparison.Ordinal))
                .ToArray();
            for (int i = 0; i < methods.Length; i++)
            {
                object[] finalArgs;
                if (!TryPrepareArgs(methods[i].GetParameters(), args, out finalArgs))
                    continue;
                try
                {
                    result = methods[i].Invoke(instance, finalArgs);
                    return true;
                }
                catch (TargetInvocationException tie)
                {
                    Exception inner = tie.InnerException ?? tie;
                    error = inner.GetType().Name + ": " + inner.Message;
                    return false;
                }
                catch (Exception ex)
                {
                    error = ex.GetType().Name + ": " + ex.Message;
                    return false;
                }
            }
            error = "No matching instance method " + type.Name + "." + methodName;
            return false;
        }

        public bool HasEnumValue(Type enumType, string valueName)
        {
            object dummy;
            return TryParseEnum(enumType, valueName, out dummy);
        }

        public object ParseEnum(Type enumType, string valueName)
        {
            object val;
            return TryParseEnum(enumType, valueName, out val) ? val : null;
        }

        public bool TryParseEnum(Type enumType, string valueName, out object enumValue)
        {
            enumValue = null;
            if (enumType == null || !enumType.IsEnum || string.IsNullOrEmpty(valueName))
                return false;
            try
            {
                enumValue = Enum.Parse(enumType, valueName, false);
                return true;
            }
            catch
            {
                return false;
            }
        }

        public object GetMemberValue(object instance, string memberName)
        {
            if (instance == null || string.IsNullOrEmpty(memberName)) return null;
            object val;
            return TryGetMemberValue(instance, instance.GetType(), memberName, out val) ? val : null;
        }

        public bool TryGetMemberValue(object targetOrNull, Type type, string memberName, out object value)
        {
            value = null;
            if (type == null || string.IsNullOrEmpty(memberName)) return false;
            BindingFlags flags = BindingFlags.Public | (targetOrNull == null ? BindingFlags.Static : BindingFlags.Instance);
            PropertyInfo prop = type.GetProperty(memberName, flags)
                ?? type.GetProperty(memberName, flags | BindingFlags.IgnoreCase);
            if (prop != null && prop.CanRead)
            {
                value = prop.GetValue(targetOrNull);
                return true;
            }
            FieldInfo fld = type.GetField(memberName, flags)
                ?? type.GetField(memberName, flags | BindingFlags.IgnoreCase);
            if (fld != null)
            {
                value = fld.GetValue(targetOrNull);
                return true;
            }
            return false;
        }

        public bool TrySetMemberValue(object instance, string memberName, object value)
        {
            if (instance == null) return false;
            return TrySetMemberValue(instance, instance.GetType(), memberName, value);
        }

        public bool TrySetMemberValue(object targetOrNull, Type type, string memberName, object value)
        {
            if (type == null || string.IsNullOrEmpty(memberName)) return false;
            BindingFlags flags = BindingFlags.Public | (targetOrNull == null ? BindingFlags.Static : BindingFlags.Instance);
            PropertyInfo prop = type.GetProperty(memberName, flags)
                ?? type.GetProperty(memberName, flags | BindingFlags.IgnoreCase);
            if (prop != null && prop.CanWrite)
            {
                prop.SetValue(targetOrNull, value);
                return true;
            }
            FieldInfo fld = type.GetField(memberName, flags)
                ?? type.GetField(memberName, flags | BindingFlags.IgnoreCase);
            if (fld != null && !fld.IsInitOnly && !fld.IsLiteral)
            {
                fld.SetValue(targetOrNull, value);
                return true;
            }
            return false;
        }

        public object TryCreateInstance(Type type, params object[] args)
        {
            if (type == null) return null;
            try
            {
                if (args == null || args.Length == 0)
                    return Activator.CreateInstance(type);
                ConstructorInfo[] ctors = type.GetConstructors(BindingFlags.Public | BindingFlags.Instance);
                for (int i = 0; i < ctors.Length; i++)
                {
                    object[] finalArgs;
                    if (TryPrepareArgs(ctors[i].GetParameters(), args, out finalArgs))
                        return ctors[i].Invoke(finalArgs);
                }
                return Activator.CreateInstance(type, args);
            }
            catch
            {
                return null;
            }
        }
    }

    public sealed class E2EContext
    {
        public Assembly CoreAssembly { get; }
        public string RepoRoot { get; }
        public string TempDir { get; }
        public ContractResolver Resolver { get; }

        public E2EContext(Assembly coreAssembly, string repoRoot, string tempDir)
        {
            CoreAssembly = coreAssembly;
            RepoRoot = repoRoot;
            TempDir = tempDir;
            Resolver = new ContractResolver(coreAssembly);
        }

        public string RepoPath(string relPath)
        {
            string clean = (relPath ?? "").Replace('\\', '/').TrimStart('/');
            return Path.Combine(RepoRoot, clean.Replace('/', Path.DirectorySeparatorChar));
        }

        public string ResourcePath(string relFromResources)
        {
            string clean = (relFromResources ?? "").Replace('\\', '/').TrimStart('/');
            return RepoPath("Game/Assets/Resources/" + clean);
        }

        public bool ResourceExists(string relFromResources)
        {
            return File.Exists(ResourcePath(relFromResources));
        }

        public E2ECaseResult Pass(string id, string message, string evidenceJson = "{}")
        {
            return new E2ECaseResult
            {
                Id = id,
                Status = "PASS",
                Message = message ?? "",
                EvidenceJson = string.IsNullOrEmpty(evidenceJson) ? "{}" : evidenceJson
            };
        }

        public E2ECaseResult Fail(string id, string message, string evidenceJson = "{}")
        {
            return new E2ECaseResult
            {
                Id = id,
                Status = "FAIL",
                Message = message ?? "",
                EvidenceJson = string.IsNullOrEmpty(evidenceJson) ? "{}" : evidenceJson
            };
        }

        public E2ECaseResult ProgressiveFail(string id, string tag, string message, string evidenceJson = "{}")
        {
            string prefix = string.IsNullOrEmpty(tag) ? "" : "[" + tag + "] ";
            return Fail(id, prefix + (message ?? ""), evidenceJson);
        }

        public E2ECaseResult MissingContractFail(string id, string tag, string contractName, string detail = null)
        {
            string msg = "Missing target public contract: " + contractName;
            if (!string.IsNullOrEmpty(detail)) msg += " (" + detail + ")";
            string ev = MiniJson.Obj(("missing_contract", MiniJson.Str(contractName)));
            return ProgressiveFail(id, tag, msg, ev);
        }

        public E2ECaseResult Error(string id, string message, string evidenceJson = "{}")
        {
            return new E2ECaseResult
            {
                Id = id,
                Status = "ERROR",
                Message = message ?? "",
                EvidenceJson = string.IsNullOrEmpty(evidenceJson) ? "{}" : evidenceJson
            };
        }
    }

    public static class EditModeRunner
    {
        public static void RunAssembly(string dllPath, string outJsonPath)
        {
            Assembly asm = Assembly.LoadFrom(dllPath);
            Type[] types;
            try
            {
                types = asm.GetTypes();
            }
            catch (ReflectionTypeLoadException ex)
            {
                types = ex.Types.Where(t => t != null).ToArray();
            }

            int total = 0;
            int passed = 0;
            int failed = 0;
            int skipped = 0;
            List<string> failureJsonItems = new List<string>();

            Type testAttrType = typeof(NUnit.Framework.TestAttribute);
            Type testCaseAttrType = typeof(NUnit.Framework.TestCaseAttribute);
            Type setUpAttrType = typeof(NUnit.Framework.SetUpAttribute);
            Type tearDownAttrType = typeof(NUnit.Framework.TearDownAttribute);
            Type oneTimeSetUpType = typeof(NUnit.Framework.OneTimeSetUpAttribute);
            Type oneTimeTearDownType = typeof(NUnit.Framework.OneTimeTearDownAttribute);
            Type ignoreAttrType = typeof(NUnit.Framework.IgnoreAttribute);

            foreach (Type fixtureType in types.OrderBy(t => t.FullName, StringComparer.Ordinal))
            {
                if (fixtureType.IsAbstract || fixtureType.IsInterface || fixtureType.IsGenericTypeDefinition)
                    continue;

                MethodInfo[] allMethods = fixtureType.GetMethods(
                    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static
                );

                List<MethodInfo> testMethods = new List<MethodInfo>();
                for (int i = 0; i < allMethods.Length; i++)
                {
                    MethodInfo m = allMethods[i];
                    if (m.IsDefined(testAttrType, true) || m.IsDefined(testCaseAttrType, true))
                    {
                        testMethods.Add(m);
                    }
                }
                if (testMethods.Count == 0) continue;

                testMethods.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.Ordinal));

                MethodInfo[] oneTimeSetUps = allMethods.Where(m => m.IsDefined(oneTimeSetUpType, true)).ToArray();
                MethodInfo[] oneTimeTearDowns = allMethods.Where(m => m.IsDefined(oneTimeTearDownType, true)).ToArray();
                MethodInfo[] setUps = allMethods.Where(m => m.IsDefined(setUpAttrType, true)).ToArray();
                MethodInfo[] tearDowns = allMethods.Where(m => m.IsDefined(tearDownAttrType, true)).ToArray();

                bool fixtureIgnored = fixtureType.IsDefined(ignoreAttrType, true);
                object instance = null;
                string ctorError = null;
                if (!fixtureIgnored)
                {
                    try
                    {
                        instance = Activator.CreateInstance(fixtureType);
                        for (int i = 0; i < oneTimeSetUps.Length; i++)
                        {
                            oneTimeSetUps[i].Invoke(oneTimeSetUps[i].IsStatic ? null : instance, null);
                        }
                    }
                    catch (TargetInvocationException tie)
                    {
                        Exception inner = tie.InnerException ?? tie;
                        ctorError = inner.GetType().Name + ": " + inner.Message;
                    }
                    catch (Exception ex)
                    {
                        ctorError = ex.GetType().Name + ": " + ex.Message;
                    }
                }

                foreach (MethodInfo method in testMethods)
                {
                    object[] tcAttrs = method.GetCustomAttributes(testCaseAttrType, true);
                    List<object[]> invocations = new List<object[]>();
                    if (tcAttrs.Length > 0)
                    {
                        for (int i = 0; i < tcAttrs.Length; i++)
                        {
                            NUnit.Framework.TestCaseAttribute tc = tcAttrs[i] as NUnit.Framework.TestCaseAttribute;
                            invocations.Add(tc != null ? tc.Arguments : Array.Empty<object>());
                        }
                    }
                    else
                    {
                        invocations.Add(Array.Empty<object>());
                    }

                    bool methodIgnored = fixtureIgnored || method.IsDefined(ignoreAttrType, true);

                    for (int caseIdx = 0; caseIdx < invocations.Count; caseIdx++)
                    {
                        total++;
                        string displayMethod = tcAttrs.Length > 0
                            ? method.Name + "(" + string.Join(", ", invocations[caseIdx].Select(v => v == null ? "null" : v.ToString())) + ")"
                            : method.Name;

                        if (methodIgnored)
                        {
                            skipped++;
                            continue;
                        }
                        if (ctorError != null)
                        {
                            failed++;
                            failureJsonItems.Add(MiniJson.Obj(
                                ("fixture", MiniJson.Str(fixtureType.Name)),
                                ("method", MiniJson.Str(displayMethod)),
                                ("message", MiniJson.Str("Fixture setup failed: " + ctorError))
                            ));
                            continue;
                        }

                        bool bodyPassed = false;
                        bool bodyFailed = false;
                        bool bodySkipped = false;
                        try
                        {
                            for (int i = 0; i < setUps.Length; i++)
                            {
                                setUps[i].Invoke(setUps[i].IsStatic ? null : instance, null);
                            }

                            object[] callArgs = invocations[caseIdx];
                            ParameterInfo[] ps = method.GetParameters();
                            object[] converted = new object[ps.Length];
                            for (int p = 0; p < ps.Length; p++)
                            {
                                if (p < callArgs.Length)
                                {
                                    object raw = callArgs[p];
                                    if (raw == null || ps[p].ParameterType.IsInstanceOfType(raw))
                                        converted[p] = raw;
                                    else
                                        converted[p] = Convert.ChangeType(raw, ps[p].ParameterType, CultureInfo.InvariantCulture);
                                }
                                else if (ps[p].IsOptional)
                                {
                                    converted[p] = ps[p].DefaultValue;
                                }
                            }

                            method.Invoke(method.IsStatic ? null : instance, ps.Length == 0 ? null : converted);
                            passed++;
                            bodyPassed = true;
                        }
                        catch (TargetInvocationException tie)
                        {
                            Exception inner = tie.InnerException ?? tie;
                            if (inner is NUnit.Framework.SuccessException)
                            {
                                passed++;
                                bodyPassed = true;
                            }
                            else if (inner is NUnit.Framework.IgnoreException || inner is NUnit.Framework.InconclusiveException)
                            {
                                skipped++;
                                bodySkipped = true;
                            }
                            else
                            {
                                failed++;
                                bodyFailed = true;
                                failureJsonItems.Add(MiniJson.Obj(
                                    ("fixture", MiniJson.Str(fixtureType.Name)),
                                    ("method", MiniJson.Str(displayMethod)),
                                    ("message", MiniJson.Str(inner.GetType().Name + ": " + inner.Message))
                                ));
                            }
                        }
                        catch (Exception ex)
                        {
                            failed++;
                            bodyFailed = true;
                            failureJsonItems.Add(MiniJson.Obj(
                                ("fixture", MiniJson.Str(fixtureType.Name)),
                                ("method", MiniJson.Str(displayMethod)),
                                ("message", MiniJson.Str(ex.GetType().Name + ": " + ex.Message))
                            ));
                        }
                        finally
                        {
                            for (int i = 0; i < tearDowns.Length; i++)
                            {
                                try
                                {
                                    tearDowns[i].Invoke(tearDowns[i].IsStatic ? null : instance, null);
                                }
                                catch (TargetInvocationException tdTie)
                                {
                                    Exception tdInner = tdTie.InnerException ?? tdTie;
                                    if (!bodyFailed)
                                    {
                                        if (bodyPassed) { passed--; bodyPassed = false; }
                                        else if (bodySkipped) { skipped--; bodySkipped = false; }
                                        failed++;
                                        bodyFailed = true;
                                    }
                                    failureJsonItems.Add(MiniJson.Obj(
                                        ("fixture", MiniJson.Str(fixtureType.Name)),
                                        ("method", MiniJson.Str(displayMethod + " [TearDown]")),
                                        ("message", MiniJson.Str("TearDown failed: " + tdInner.GetType().Name + ": " + tdInner.Message))
                                    ));
                                }
                                catch (Exception tdEx)
                                {
                                    if (!bodyFailed)
                                    {
                                        if (bodyPassed) { passed--; bodyPassed = false; }
                                        else if (bodySkipped) { skipped--; bodySkipped = false; }
                                        failed++;
                                        bodyFailed = true;
                                    }
                                    failureJsonItems.Add(MiniJson.Obj(
                                        ("fixture", MiniJson.Str(fixtureType.Name)),
                                        ("method", MiniJson.Str(displayMethod + " [TearDown]")),
                                        ("message", MiniJson.Str("TearDown failed: " + tdEx.GetType().Name + ": " + tdEx.Message))
                                    ));
                                }
                            }
                        }
                    }
                }

                if (instance != null)
                {
                    for (int i = 0; i < oneTimeTearDowns.Length; i++)
                    {
                        try
                        {
                            oneTimeTearDowns[i].Invoke(oneTimeTearDowns[i].IsStatic ? null : instance, null);
                        }
                        catch (TargetInvocationException otdTie)
                        {
                            Exception otdInner = otdTie.InnerException ?? otdTie;
                            total++;
                            failed++;
                            failureJsonItems.Add(MiniJson.Obj(
                                ("fixture", MiniJson.Str(fixtureType.Name)),
                                ("method", MiniJson.Str(oneTimeTearDowns[i].Name + " [OneTimeTearDown]")),
                                ("message", MiniJson.Str("OneTimeTearDown failed: " + otdInner.GetType().Name + ": " + otdInner.Message))
                            ));
                        }
                        catch (Exception otdEx)
                        {
                            total++;
                            failed++;
                            failureJsonItems.Add(MiniJson.Obj(
                                ("fixture", MiniJson.Str(fixtureType.Name)),
                                ("method", MiniJson.Str(oneTimeTearDowns[i].Name + " [OneTimeTearDown]")),
                                ("message", MiniJson.Str("OneTimeTearDown failed: " + otdEx.GetType().Name + ": " + otdEx.Message))
                            ));
                        }
                    }
                }
            }

            string payload = MiniJson.Obj(
                ("total", MiniJson.Int(total)),
                ("passed", MiniJson.Int(passed)),
                ("failed", MiniJson.Int(failed)),
                ("skipped", MiniJson.Int(skipped)),
                ("failures", MiniJson.RawArray(failureJsonItems))
            );
            File.WriteAllText(outJsonPath, payload, new UTF8Encoding(false));
        }
    }

    public static class Program
    {
        public static int Main(string[] args)
        {
            string idsArg = null;
            string repoRoot = Directory.GetCurrentDirectory();
            string tempDir = Path.GetTempPath();
            string outPath = null;
            string editModeDll = null;
            string editModeOut = null;

            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i];
                string next = (i + 1 < args.Length) ? args[i + 1] : null;
                if (a == "--ids" && next != null) { idsArg = next; i++; }
                else if (a == "--repo" && next != null) { repoRoot = next; i++; }
                else if ((a == "--tmp" || a == "--temp") && next != null) { tempDir = next; i++; }
                else if (a == "--out" && next != null) { outPath = next; i++; }
                else if ((a == "--editmode-dll" || a == "--editmode") && next != null) { editModeDll = next; i++; }
                else if (a == "--editmode-out" && next != null) { editModeOut = next; i++; }
            }

            if (!string.IsNullOrEmpty(editModeDll))
            {
                string targetOut = !string.IsNullOrEmpty(editModeOut) ? editModeOut : outPath;
                if (string.IsNullOrEmpty(targetOut))
                {
                    Console.Error.WriteLine("Missing --editmode-out or --out");
                    return 2;
                }
                EditModeRunner.RunAssembly(editModeDll, targetOut);
                return 0;
            }

            if (string.IsNullOrEmpty(outPath))
            {
                Console.Error.WriteLine("Missing --out");
                return 2;
            }

            Dictionary<string, Func<E2EContext, E2ECaseResult>> registry =
                new Dictionary<string, Func<E2EContext, E2ECaseResult>>(StringComparer.Ordinal);

            Assembly selfAsm = typeof(Program).Assembly;
            Type moduleIface = typeof(IE2ETestModule);
            foreach (Type t in selfAsm.GetTypes().OrderBy(x => x.FullName, StringComparer.Ordinal))
            {
                if (t.IsAbstract || t.IsInterface || !moduleIface.IsAssignableFrom(t)) continue;
                IE2ETestModule mod = (IE2ETestModule)Activator.CreateInstance(t);
                mod.Register(registry);
            }

            Assembly coreAsm = typeof(PlanetDiscover.Core.Combat.ProgressionBalanceCurve).Assembly;
            E2EContext ctx = new E2EContext(coreAsm, repoRoot, tempDir);

            List<string> requestedIds;
            if (!string.IsNullOrWhiteSpace(idsArg))
            {
                requestedIds = idsArg
                    .Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(s => s.Trim())
                    .Where(s => s.Length > 0)
                    .ToList();
            }
            else
            {
                requestedIds = registry.Keys.OrderBy(k => k, StringComparer.Ordinal).ToList();
            }

            List<string> resultJsonItems = new List<string>(requestedIds.Count);
            foreach (string id in requestedIds)
            {
                E2ECaseResult res;
                Func<E2EContext, E2ECaseResult> fn;
                if (!registry.TryGetValue(id, out fn))
                {
                    res = ctx.Error(id, "C# test ID not registered in any IE2ETestModule: " + id);
                }
                else
                {
                    try
                    {
                        res = fn(ctx);
                        if (res == null)
                        {
                            res = ctx.Error(id, "C# test delegate returned null");
                        }
                        else if (string.IsNullOrEmpty(res.Id))
                        {
                            res.Id = id;
                        }
                    }
                    catch (Exception ex)
                    {
                        res = ctx.Error(id, ex.GetType().Name + ": " + ex.Message);
                    }
                }

                string evStr = string.IsNullOrWhiteSpace(res.EvidenceJson) ? "{}" : res.EvidenceJson;
                resultJsonItems.Add(MiniJson.Obj(
                    ("id", MiniJson.Str(res.Id)),
                    ("status", MiniJson.Str(res.Status)),
                    ("message", MiniJson.Str(res.Message)),
                    ("evidence_json", MiniJson.Str(evStr))
                ));
            }

            string json = MiniJson.Obj(("results", MiniJson.RawArray(resultJsonItems)));
            File.WriteAllText(outPath, json, new UTF8Encoding(false));
            return 0;
        }
    }
}

namespace NUnit.Framework
{
    [AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = true)]
    public sealed class TestFixtureAttribute : Attribute
    {
    }

    [AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = true)]
    public sealed class TestAttribute : Attribute
    {
    }

    [AttributeUsage(AttributeTargets.Method, AllowMultiple = true, Inherited = true)]
    public sealed class TestCaseAttribute : Attribute
    {
        public object[] Arguments { get; }
        public TestCaseAttribute(params object[] arguments)
        {
            Arguments = arguments ?? Array.Empty<object>();
        }
    }

    [AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = true)]
    public sealed class SetUpAttribute : Attribute
    {
    }

    [AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = true)]
    public sealed class TearDownAttribute : Attribute
    {
    }

    [AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = true)]
    public sealed class OneTimeSetUpAttribute : Attribute
    {
    }

    [AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = true)]
    public sealed class OneTimeTearDownAttribute : Attribute
    {
    }

    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true, Inherited = true)]
    public sealed class CategoryAttribute : Attribute
    {
        public string Name { get; }
        public CategoryAttribute(string name) { Name = name; }
    }

    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = false, Inherited = true)]
    public sealed class DescriptionAttribute : Attribute
    {
        public string Description { get; }
        public DescriptionAttribute(string description) { Description = description; }
    }

    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = false, Inherited = true)]
    public sealed class IgnoreAttribute : Attribute
    {
        public string Reason { get; }
        public IgnoreAttribute(string reason) { Reason = reason; }
    }

    public sealed class AssertionException : Exception
    {
        public AssertionException(string message) : base(message) { }
    }

    public sealed class IgnoreException : Exception
    {
        public IgnoreException(string message) : base(message) { }
    }

    public sealed class InconclusiveException : Exception
    {
        public InconclusiveException(string message) : base(message) { }
    }

    public sealed class SuccessException : Exception
    {
        public SuccessException(string message) : base(message) { }
    }

    public interface IResolveConstraint
    {
        bool Matches(object actual, out string failureDetail);
    }

    public sealed class DelegateConstraint : IResolveConstraint
    {
        private readonly Func<object, (bool ok, string detail)> _fn;

        public DelegateConstraint(Func<object, (bool ok, string detail)> fn)
        {
            _fn = fn;
        }

        public bool Matches(object actual, out string failureDetail)
        {
            var res = _fn(actual);
            failureDetail = res.detail;
            return res.ok;
        }
    }

    public sealed class NotConstraintBuilder
    {
        public IResolveConstraint Null
        {
            get
            {
                return new DelegateConstraint(a => (a != null, "Expected not null, but was null"));
            }
        }

        public IResolveConstraint Empty
        {
            get
            {
                return new DelegateConstraint(a => (!Assert.IsEmptyObject(a), "Expected non-empty, but was empty"));
            }
        }

        public IResolveConstraint EqualTo(object expected)
        {
            return new DelegateConstraint(a =>
                (!Assert.ValuesEqual(expected, a), "Expected not equal to <" + Assert.Fmt(expected) + ">"));
        }

        public IResolveConstraint SameAs(object expected)
        {
            return new DelegateConstraint(a =>
                (!ReferenceEquals(expected, a), "Expected not same reference"));
        }

        public IResolveConstraint Contain(string substring)
        {
            return new DelegateConstraint(a =>
            {
                string s = a as string;
                bool has = s != null && substring != null && s.IndexOf(substring, StringComparison.Ordinal) >= 0;
                return (!has, "Expected string not to contain '" + substring + "'");
            });
        }
    }

    public static class Is
    {
        public static NotConstraintBuilder Not
        {
            get { return new NotConstraintBuilder(); }
        }

        public static IResolveConstraint True
        {
            get { return new DelegateConstraint(a => (a is bool b && b, "Expected True, got " + Assert.Fmt(a))); }
        }

        public static IResolveConstraint False
        {
            get { return new DelegateConstraint(a => (a is bool b && !b, "Expected False, got " + Assert.Fmt(a))); }
        }

        public static IResolveConstraint Null
        {
            get { return new DelegateConstraint(a => (a == null, "Expected null, got " + Assert.Fmt(a))); }
        }

        public static IResolveConstraint Empty
        {
            get { return new DelegateConstraint(a => (Assert.IsEmptyObject(a), "Expected empty, got " + Assert.Fmt(a))); }
        }

        public static IResolveConstraint EqualTo(object expected)
        {
            return new DelegateConstraint(a =>
                (Assert.ValuesEqual(expected, a), "Expected <" + Assert.Fmt(expected) + "> but was <" + Assert.Fmt(a) + ">"));
        }

        public static IResolveConstraint GreaterThan(IComparable bound)
        {
            return new DelegateConstraint(a =>
            {
                int cmp;
                bool ok = Assert.TryCompareValues(a, bound, out cmp) && cmp > 0;
                return (ok, "Expected > " + Assert.Fmt(bound) + ", got " + Assert.Fmt(a));
            });
        }

        public static IResolveConstraint GreaterThanOrEqualTo(IComparable bound)
        {
            return new DelegateConstraint(a =>
            {
                int cmp;
                bool ok = Assert.TryCompareValues(a, bound, out cmp) && cmp >= 0;
                return (ok, "Expected >= " + Assert.Fmt(bound) + ", got " + Assert.Fmt(a));
            });
        }

        public static IResolveConstraint LessThan(IComparable bound)
        {
            return new DelegateConstraint(a =>
            {
                int cmp;
                bool ok = Assert.TryCompareValues(a, bound, out cmp) && cmp < 0;
                return (ok, "Expected < " + Assert.Fmt(bound) + ", got " + Assert.Fmt(a));
            });
        }

        public static IResolveConstraint LessThanOrEqualTo(IComparable bound)
        {
            return new DelegateConstraint(a =>
            {
                int cmp;
                bool ok = Assert.TryCompareValues(a, bound, out cmp) && cmp <= 0;
                return (ok, "Expected <= " + Assert.Fmt(bound) + ", got " + Assert.Fmt(a));
            });
        }

        public static IResolveConstraint InRange(IComparable from, IComparable to)
        {
            return new DelegateConstraint(a =>
            {
                int cmpLo;
                int cmpHi;
                bool ok = Assert.TryCompareValues(a, from, out cmpLo) && cmpLo >= 0
                    && Assert.TryCompareValues(a, to, out cmpHi) && cmpHi <= 0;
                return (ok, "Expected value in range [" + Assert.Fmt(from) + ", " + Assert.Fmt(to) + "], got " + Assert.Fmt(a));
            });
        }
    }

    public static class Does
    {
        public static NotConstraintBuilder Not
        {
            get { return new NotConstraintBuilder(); }
        }

        public static IResolveConstraint Contain(string substring)
        {
            return new DelegateConstraint(a =>
            {
                string s = a as string;
                bool ok = s != null && substring != null && s.IndexOf(substring, StringComparison.Ordinal) >= 0;
                return (ok, "Expected string containing '" + substring + "', got " + Assert.Fmt(a));
            });
        }

        public static IResolveConstraint StartWith(string prefix)
        {
            return new DelegateConstraint(a =>
            {
                string s = a as string;
                bool ok = s != null && prefix != null && s.StartsWith(prefix, StringComparison.Ordinal);
                return (ok, "Expected string starting with '" + prefix + "', got " + Assert.Fmt(a));
            });
        }

        public static IResolveConstraint EndWith(string suffix)
        {
            return new DelegateConstraint(a =>
            {
                string s = a as string;
                bool ok = s != null && suffix != null && s.EndsWith(suffix, StringComparison.Ordinal);
                return (ok, "Expected string ending with '" + suffix + "', got " + Assert.Fmt(a));
            });
        }
    }

    public sealed class HasCountBuilder
    {
        public IResolveConstraint EqualTo(int expected)
        {
            return new DelegateConstraint(a =>
            {
                int count = 0;
                if (a is ICollection col) count = col.Count;
                else if (a is IEnumerable en)
                {
                    foreach (object _ in en) count++;
                }
                return (count == expected, "Expected count " + expected + ", got " + count);
            });
        }
    }

    public static class Has
    {
        public static HasCountBuilder Count
        {
            get { return new HasCountBuilder(); }
        }
    }

    public static class Assert
    {
        internal static string Fmt(object o)
        {
            if (o == null) return "null";
            if (o is string s) return "\"" + s + "\"";
            return Convert.ToString(o, CultureInfo.InvariantCulture);
        }

        internal static string FormatUserMessage(string defaultDetail, string message, object[] args)
        {
            if (string.IsNullOrEmpty(message)) return defaultDetail;
            string user = message;
            if (args != null && args.Length > 0)
            {
                try { user = string.Format(CultureInfo.InvariantCulture, message, args); }
                catch { user = message; }
            }
            return user + " | " + defaultDetail;
        }

        internal static bool IsNumeric(object v)
        {
            return v is sbyte || v is byte || v is short || v is ushort
                || v is int || v is uint || v is long || v is ulong
                || v is float || v is double || v is decimal;
        }

        internal static bool IsNaNValue(object v)
        {
            if (v is float f) return float.IsNaN(f);
            if (v is double d) return double.IsNaN(d);
            return false;
        }

        internal static bool TryCompareValues(object a, object b, out int cmp)
        {
            cmp = 0;
            if (IsNaNValue(a) || IsNaNValue(b)) return false;
            if (a == null && b == null) { cmp = 0; return true; }
            if (a == null) { cmp = -1; return true; }
            if (b == null) { cmp = 1; return true; }
            if (IsNumeric(a) && IsNumeric(b))
            {
                double da = Convert.ToDouble(a, CultureInfo.InvariantCulture);
                double db = Convert.ToDouble(b, CultureInfo.InvariantCulture);
                if (double.IsNaN(da) || double.IsNaN(db)) return false;
                cmp = da.CompareTo(db);
                return true;
            }
            IComparable ca = a as IComparable;
            if (ca != null)
            {
                cmp = ca.CompareTo(b);
                return true;
            }
            throw new AssertionException("Values are not comparable: " + a.GetType().Name + " vs " + b.GetType().Name);
        }

        internal static int CompareValues(object a, object b)
        {
            int cmp;
            if (!TryCompareValues(a, b, out cmp))
                throw new AssertionException("Cannot order NaN values: " + Fmt(a) + " vs " + Fmt(b));
            return cmp;
        }

        internal static bool ValuesEqual(object a, object b)
        {
            if (ReferenceEquals(a, b)) return true;
            if (a == null || b == null) return false;
            if (IsNumeric(a) && IsNumeric(b))
            {
                double da = Convert.ToDouble(a, CultureInfo.InvariantCulture);
                double db = Convert.ToDouble(b, CultureInfo.InvariantCulture);
                if (double.IsNaN(da) && double.IsNaN(db)) return true;
                if ((a is float && b is double) || (a is double && b is float))
                {
                    if (da.Equals(db)) return true;
                    return Math.Abs(da - db) <= 1e-6;
                }
                return da.Equals(db);
            }
            if (!(a is string) && !(b is string) && a is IEnumerable ea && b is IEnumerable eb)
            {
                IEnumerator ia = ea.GetEnumerator();
                IEnumerator ib = eb.GetEnumerator();
                while (true)
                {
                    bool ha = ia.MoveNext();
                    bool hb = ib.MoveNext();
                    if (!ha && !hb) return true;
                    if (ha != hb) return false;
                    if (!ValuesEqual(ia.Current, ib.Current)) return false;
                }
            }
            return a.Equals(b);
        }

        internal static bool IsEmptyObject(object obj)
        {
            if (obj == null) return true;
            if (obj is string s) return s.Length == 0;
            if (obj is ICollection col) return col.Count == 0;
            if (obj is IEnumerable en)
            {
                IEnumerator it = en.GetEnumerator();
                return !it.MoveNext();
            }
            return false;
        }

        // Exactly TWO AreEqual overloads to prevent numeric/string ambiguity across all pure-Core tests.
        public static void AreEqual(double expected, double actual, double delta, string message = null, params object[] args)
        {
            if (double.IsNaN(delta))
            {
                throw new AssertionException(FormatUserMessage(
                    "Expected " + expected.ToString(CultureInfo.InvariantCulture) + " +/- NaN (delta cannot be NaN) but was " + actual.ToString(CultureInfo.InvariantCulture),
                    message, args));
            }
            if (double.IsNaN(expected) && double.IsNaN(actual)) return;
            if (expected == actual) return; // handles +Inf == +Inf and -Inf == -Inf
            if (double.IsNaN(expected) || double.IsNaN(actual) || !(Math.Abs(expected - actual) <= Math.Abs(delta)))
            {
                throw new AssertionException(FormatUserMessage(
                    "Expected " + expected.ToString(CultureInfo.InvariantCulture) + " +/- " + delta.ToString(CultureInfo.InvariantCulture) + " but was " + actual.ToString(CultureInfo.InvariantCulture),
                    message, args));
            }
        }

        public static void AreEqual(object expected, object actual, string message = null, params object[] args)
        {
            if (!ValuesEqual(expected, actual))
            {
                throw new AssertionException(FormatUserMessage(
                    "Expected <" + Fmt(expected) + "> but was <" + Fmt(actual) + ">",
                    message, args));
            }
        }

        public static void AreNotEqual(object expected, object actual, string message = null, params object[] args)
        {
            if (ValuesEqual(expected, actual))
            {
                throw new AssertionException(FormatUserMessage(
                    "Expected not equal to <" + Fmt(expected) + ">",
                    message, args));
            }
        }

        public static void AreSame(object expected, object actual, string message = null, params object[] args)
        {
            if (!ReferenceEquals(expected, actual))
            {
                throw new AssertionException(FormatUserMessage("Expected same object reference", message, args));
            }
        }

        public static void AreNotSame(object expected, object actual, string message = null, params object[] args)
        {
            if (ReferenceEquals(expected, actual))
            {
                throw new AssertionException(FormatUserMessage("Expected different object references", message, args));
            }
        }

        public static void IsTrue(bool condition, string message = null, params object[] args)
        {
            if (!condition)
                throw new AssertionException(FormatUserMessage("Expected True but was False", message, args));
        }

        public static void True(bool condition, string message = null, params object[] args)
        {
            IsTrue(condition, message, args);
        }

        public static void IsFalse(bool condition, string message = null, params object[] args)
        {
            if (condition)
                throw new AssertionException(FormatUserMessage("Expected False but was True", message, args));
        }

        public static void False(bool condition, string message = null, params object[] args)
        {
            IsFalse(condition, message, args);
        }

        public static void IsNull(object anObject, string message = null, params object[] args)
        {
            if (anObject != null)
                throw new AssertionException(FormatUserMessage("Expected null but was <" + Fmt(anObject) + ">", message, args));
        }

        public static void Null(object anObject, string message = null, params object[] args)
        {
            IsNull(anObject, message, args);
        }

        public static void IsNotNull(object anObject, string message = null, params object[] args)
        {
            if (anObject == null)
                throw new AssertionException(FormatUserMessage("Expected not null but was null", message, args));
        }

        public static void NotNull(object anObject, string message = null, params object[] args)
        {
            IsNotNull(anObject, message, args);
        }

        public static void IsEmpty(string s, string message = null, params object[] args)
        {
            if (!string.IsNullOrEmpty(s))
                throw new AssertionException(FormatUserMessage("Expected empty string, got <" + s + ">", message, args));
        }

        public static void IsEmpty(IEnumerable collection, string message = null, params object[] args)
        {
            if (!IsEmptyObject(collection))
                throw new AssertionException(FormatUserMessage("Expected empty collection", message, args));
        }

        public static void IsNotEmpty(string s, string message = null, params object[] args)
        {
            if (string.IsNullOrEmpty(s))
                throw new AssertionException(FormatUserMessage("Expected non-empty string", message, args));
        }

        public static void IsNotEmpty(IEnumerable collection, string message = null, params object[] args)
        {
            if (IsEmptyObject(collection))
                throw new AssertionException(FormatUserMessage("Expected non-empty collection", message, args));
        }

        public static void Greater(IComparable arg1, IComparable arg2, string message = null, params object[] args)
        {
            int cmp;
            if (!TryCompareValues(arg1, arg2, out cmp) || cmp <= 0)
                throw new AssertionException(FormatUserMessage("Expected " + Fmt(arg1) + " > " + Fmt(arg2), message, args));
        }

        public static void GreaterOrEqual(IComparable arg1, IComparable arg2, string message = null, params object[] args)
        {
            int cmp;
            if (!TryCompareValues(arg1, arg2, out cmp) || cmp < 0)
                throw new AssertionException(FormatUserMessage("Expected " + Fmt(arg1) + " >= " + Fmt(arg2), message, args));
        }

        public static void Less(IComparable arg1, IComparable arg2, string message = null, params object[] args)
        {
            int cmp;
            if (!TryCompareValues(arg1, arg2, out cmp) || cmp >= 0)
                throw new AssertionException(FormatUserMessage("Expected " + Fmt(arg1) + " < " + Fmt(arg2), message, args));
        }

        public static void LessOrEqual(IComparable arg1, IComparable arg2, string message = null, params object[] args)
        {
            int cmp;
            if (!TryCompareValues(arg1, arg2, out cmp) || cmp > 0)
                throw new AssertionException(FormatUserMessage("Expected " + Fmt(arg1) + " <= " + Fmt(arg2), message, args));
        }

        public static void Contains(object expected, ICollection actual, string message = null, params object[] args)
        {
            if (actual != null)
            {
                foreach (object item in actual)
                {
                    if (ValuesEqual(expected, item)) return;
                }
            }
            throw new AssertionException(FormatUserMessage("Collection did not contain <" + Fmt(expected) + ">", message, args));
        }

        public static void That(bool condition, string message = null, params object[] args)
        {
            IsTrue(condition, message, args);
        }

        public static void That(object actual, IResolveConstraint constraint, string message = null, params object[] args)
        {
            if (constraint == null)
                throw new ArgumentNullException("constraint");
            string detail;
            if (!constraint.Matches(actual, out detail))
                throw new AssertionException(FormatUserMessage(detail, message, args));
        }

        public static void Fail(string message = null, params object[] args)
        {
            throw new AssertionException(FormatUserMessage("Assert.Fail", message, args));
        }

        public static void Pass(string message = null, params object[] args)
        {
            throw new SuccessException(FormatUserMessage("Assert.Pass", message, args));
        }

        public static void Ignore(string message = null, params object[] args)
        {
            throw new IgnoreException(FormatUserMessage("Assert.Ignore", message, args));
        }

        public static T Throws<T>(Action code, string message = null, params object[] args) where T : Exception
        {
            try
            {
                code();
            }
            catch (T ex)
            {
                return ex;
            }
            catch (Exception other)
            {
                throw new AssertionException(FormatUserMessage(
                    "Expected exception " + typeof(T).Name + " but got " + other.GetType().Name + ": " + other.Message,
                    message, args));
            }
            throw new AssertionException(FormatUserMessage("Expected exception " + typeof(T).Name + " but none was thrown", message, args));
        }

        public static void DoesNotThrow(Action code, string message = null, params object[] args)
        {
            try
            {
                code();
            }
            catch (Exception ex)
            {
                throw new AssertionException(FormatUserMessage("Unexpected exception: " + ex.GetType().Name + ": " + ex.Message, message, args));
            }
        }
    }

    public static class Assume
    {
        public static void That(bool condition, string message = null, params object[] args)
        {
            if (!condition)
                throw new InconclusiveException(Assert.FormatUserMessage("Assume.That failed", message, args));
        }

        public static void That(object actual, IResolveConstraint constraint, string message = null, params object[] args)
        {
            if (constraint == null)
                throw new ArgumentNullException("constraint");
            string detail;
            if (!constraint.Matches(actual, out detail))
                throw new InconclusiveException(Assert.FormatUserMessage(detail, message, args));
        }
    }

    public static class StringAssert
    {
        public static void Contains(string expected, string actual, string message = null, params object[] args)
        {
            if (actual == null || expected == null || actual.IndexOf(expected, StringComparison.Ordinal) < 0)
                throw new AssertionException(Assert.FormatUserMessage("Expected '" + actual + "' to contain '" + expected + "'", message, args));
        }

        public static void DoesNotContain(string expected, string actual, string message = null, params object[] args)
        {
            if (actual != null && expected != null && actual.IndexOf(expected, StringComparison.Ordinal) >= 0)
                throw new AssertionException(Assert.FormatUserMessage("Expected '" + actual + "' not to contain '" + expected + "'", message, args));
        }

        public static void StartsWith(string expected, string actual, string message = null, params object[] args)
        {
            if (actual == null || expected == null || !actual.StartsWith(expected, StringComparison.Ordinal))
                throw new AssertionException(Assert.FormatUserMessage("Expected '" + actual + "' to start with '" + expected + "'", message, args));
        }

        public static void EndsWith(string expected, string actual, string message = null, params object[] args)
        {
            if (actual == null || expected == null || !actual.EndsWith(expected, StringComparison.Ordinal))
                throw new AssertionException(Assert.FormatUserMessage("Expected '" + actual + "' to end with '" + expected + "'", message, args));
        }

        public static void AreEqualIgnoringCase(string expected, string actual, string message = null, params object[] args)
        {
            if (!string.Equals(expected, actual, StringComparison.OrdinalIgnoreCase))
                throw new AssertionException(Assert.FormatUserMessage("Expected (ignore case) '" + expected + "' but was '" + actual + "'", message, args));
        }
    }

    public static class CollectionAssert
    {
        private static List<object> ToList(IEnumerable col)
        {
            List<object> res = new List<object>();
            if (col == null) return res;
            foreach (object item in col) res.Add(item);
            return res;
        }

        public static void AreEqual(IEnumerable expected, IEnumerable actual, string message = null, params object[] args)
        {
            if (!Assert.ValuesEqual(expected, actual))
                throw new AssertionException(Assert.FormatUserMessage("Collections are not equal", message, args));
        }

        public static void AreEquivalent(IEnumerable expected, IEnumerable actual, string message = null, params object[] args)
        {
            List<object> exp = ToList(expected);
            List<object> act = ToList(actual);
            if (exp.Count != act.Count)
                throw new AssertionException(Assert.FormatUserMessage("Collection counts differ: " + exp.Count + " vs " + act.Count, message, args));
            bool[] used = new bool[act.Count];
            for (int i = 0; i < exp.Count; i++)
            {
                bool matched = false;
                for (int j = 0; j < act.Count; j++)
                {
                    if (!used[j] && Assert.ValuesEqual(exp[i], act[j]))
                    {
                        used[j] = true;
                        matched = true;
                        break;
                    }
                }
                if (!matched)
                    throw new AssertionException(Assert.FormatUserMessage("Missing expected element: " + Assert.Fmt(exp[i]), message, args));
            }
        }

        public static void Contains(IEnumerable collection, object actual, string message = null, params object[] args)
        {
            foreach (object item in ToList(collection))
            {
                if (Assert.ValuesEqual(item, actual)) return;
            }
            throw new AssertionException(Assert.FormatUserMessage("Collection does not contain " + Assert.Fmt(actual), message, args));
        }

        public static void DoesNotContain(IEnumerable collection, object actual, string message = null, params object[] args)
        {
            foreach (object item in ToList(collection))
            {
                if (Assert.ValuesEqual(item, actual))
                    throw new AssertionException(Assert.FormatUserMessage("Collection unexpectedly contained " + Assert.Fmt(actual), message, args));
            }
        }

        public static void IsSubsetOf(IEnumerable subset, IEnumerable superset, string message = null, params object[] args)
        {
            List<object> sup = ToList(superset);
            foreach (object item in ToList(subset))
            {
                bool found = false;
                for (int i = 0; i < sup.Count; i++)
                {
                    if (Assert.ValuesEqual(item, sup[i])) { found = true; break; }
                }
                if (!found)
                    throw new AssertionException(Assert.FormatUserMessage("Subset element missing from superset: " + Assert.Fmt(item), message, args));
            }
        }

        public static void IsEmpty(IEnumerable collection, string message = null, params object[] args)
        {
            Assert.IsEmpty(collection, message, args);
        }

        public static void IsNotEmpty(IEnumerable collection, string message = null, params object[] args)
        {
            Assert.IsNotEmpty(collection, message, args);
        }

        public static void AllItemsAreUnique(IEnumerable collection, string message = null, params object[] args)
        {
            List<object> items = ToList(collection);
            for (int i = 0; i < items.Count; i++)
            {
                for (int j = i + 1; j < items.Count; j++)
                {
                    if (Assert.ValuesEqual(items[i], items[j]))
                        throw new AssertionException(Assert.FormatUserMessage("Duplicate element in collection: " + Assert.Fmt(items[i]), message, args));
                }
            }
        }
    }
}
