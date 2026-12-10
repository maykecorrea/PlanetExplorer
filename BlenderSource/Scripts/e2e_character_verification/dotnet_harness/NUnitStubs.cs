using System;
using System.Collections;

namespace NUnit.Framework
{
    [AttributeUsage(AttributeTargets.Method)]
    public sealed class TestAttribute : Attribute { }

    [AttributeUsage(AttributeTargets.Method)]
    public sealed class TearDownAttribute : Attribute { }

    [AttributeUsage(AttributeTargets.Method)]
    public sealed class SetUpAttribute : Attribute { }

    [AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
    public sealed class TestCaseAttribute : Attribute
    {
        public object[] Arguments { get; }
        public TestCaseAttribute(params object[] args) { Arguments = args ?? Array.Empty<object>(); }
    }

    [AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
    public sealed class TestCaseSourceAttribute : Attribute
    {
        public string SourceName { get; }
        public TestCaseSourceAttribute(string sourceName) { SourceName = sourceName; }
    }

    public sealed class AssertionException : Exception
    {
        public AssertionException(string msg) : base(msg) { }
    }

    public static class TestContext
    {
        public static void WriteLine(string s) { }
    }

    public sealed class RangeConstraint
    {
        public double Lo { get; }
        public double Hi { get; }
        public RangeConstraint(double lo, double hi) { Lo = lo; Hi = hi; }
    }

    public static class Is
    {
        public static RangeConstraint InRange(double lo, double hi) => new RangeConstraint(lo, hi);
    }

    public static class Assume
    {
        public static void That(bool cond, string msg = null)
        {
            if (!cond) throw new AssertionException("Assume failed: " + (msg ?? ""));
        }
    }

    public static class StringAssert
    {
        public static void Contains(string expected, string actual, string msg = null)
        {
            if (actual == null || !actual.Contains(expected ?? ""))
                throw new AssertionException($"Expected '{actual}' to contain '{expected}'. {msg}");
        }
    }

    public static class Assert
    {
        public static void IsTrue(bool cond, string msg = null) { if (!cond) throw new AssertionException(msg ?? "Expected true"); }
        public static void IsFalse(bool cond, string msg = null) { if (cond) throw new AssertionException(msg ?? "Expected false"); }
        public static void IsNotNull(object o, string msg = null) { if (o == null) throw new AssertionException(msg ?? "Expected non-null"); }
        public static void IsNull(object o, string msg = null) { if (o != null) throw new AssertionException(msg ?? $"Expected null, got {o}"); }
        public static void AreSame(object a, object b, string msg = null) { if (!ReferenceEquals(a, b)) throw new AssertionException(msg ?? "Expected same reference"); }
        public static void AreEqual(object expected, object actual, string msg = null)
        {
            if (!Equals(expected, actual)) throw new AssertionException($"Expected <{expected}>, got <{actual}>. {msg}");
        }
        public static void AreEqual(double expected, double actual, double delta, string msg = null)
        {
            if (Math.Abs(expected - actual) > delta) throw new AssertionException($"Expected {expected} +/- {delta}, got {actual}. {msg}");
        }
        public static void AreNotEqual(object notExpected, object actual, string msg = null)
        {
            if (Equals(notExpected, actual)) throw new AssertionException($"Expected not equal to <{notExpected}>. {msg}");
        }
        public static void Greater(double a, double b, string msg = null) { if (!(a > b)) throw new AssertionException($"Expected {a} > {b}. {msg}"); }
        public static void GreaterOrEqual(double a, double b, string msg = null) { if (!(a >= b)) throw new AssertionException($"Expected {a} >= {b}. {msg}"); }
        public static void Less(double a, double b, string msg = null) { if (!(a < b)) throw new AssertionException($"Expected {a} < {b}. {msg}"); }
        public static void LessOrEqual(double a, double b, string msg = null) { if (!(a <= b)) throw new AssertionException($"Expected {a} <= {b}. {msg}"); }
        public static void IsEmpty(IEnumerable col, string msg = null)
        {
            if (col != null)
                foreach (var _ in col) throw new AssertionException(msg ?? "Expected empty collection");
        }
        public static void That(double val, RangeConstraint rc, string msg = null)
        {
            if (val < rc.Lo || val > rc.Hi) throw new AssertionException($"Expected {val} in [{rc.Lo}, {rc.Hi}]. {msg}");
        }
        public static void Fail(string msg = null) => throw new AssertionException(msg ?? "Assert.Fail");
    }
}
