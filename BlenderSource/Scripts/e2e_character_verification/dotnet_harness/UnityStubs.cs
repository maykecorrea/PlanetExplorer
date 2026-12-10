using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace UnityEngine
{
    public enum LogType { Error, Assert, Warning, Log, Exception }
    public enum PrimitiveType { Sphere, Capsule, Cylinder, Cube, Plane, Quad }
    public enum CameraClearFlags { Skybox = 1, Color = 2, SolidColor = 2, Depth = 3, Nothing = 4 }
    public enum LightType { Spot, Directional, Point, Area, Disc }
    public enum LightShadows { None, Hard, Soft }
    public enum FilterMode { Point, Bilinear, Trilinear }
    public enum TextureWrapMode { Repeat, Clamp, Mirror, MirrorOnce }
    public enum TextureFormat { RGBA32 = 4, RGB24 = 3, ARGB32 = 5 }
    public enum RenderTextureFormat { ARGB32 = 0, Depth = 1, ARGBHalf = 2, Default = 7 }
    public enum CubemapFace { PositiveX = 0, NegativeX = 1, PositiveY = 2, NegativeY = 3, PositiveZ = 4, NegativeZ = 5 }
    public enum AnimatorUpdateMode { Normal, AnimatePhysics, UnscaledTime }
    public enum SendMessageOptions { RequireReceiver, DontRequireReceiver }
    public enum Space { World, Self }
    public enum HideFlags { None = 0, HideInHierarchy = 1, HideInInspector = 2, DontSaveInEditor = 4, NotEditable = 8, DontSaveInBuild = 16, DontUnloadUnusedAsset = 32, DontSave = 52, HideAndDontSave = 61 }

    public enum HumanBodyBones
    {
        Hips = 0, LeftUpperLeg, RightUpperLeg, LeftLowerLeg, RightLowerLeg, LeftFoot, RightFoot,
        Spine, Chest, UpperChest, Neck, Head, LeftShoulder, RightShoulder,
        LeftUpperArm, RightUpperArm, LeftLowerArm, RightLowerArm, LeftHand, RightHand,
        LeftToes, RightToes, LeftEye, RightEye, Jaw,
        LeftThumbProximal, LeftThumbIntermediate, LeftThumbDistal,
        LeftIndexProximal, LeftIndexIntermediate, LeftIndexDistal,
        LeftMiddleProximal, LeftMiddleIntermediate, LeftMiddleDistal,
        LeftRingProximal, LeftRingIntermediate, LeftRingDistal,
        LeftLittleProximal, LeftLittleIntermediate, LeftLittleDistal,
        RightThumbProximal, RightThumbIntermediate, RightThumbDistal,
        RightIndexProximal, RightIndexIntermediate, RightIndexDistal,
        RightMiddleProximal, RightMiddleIntermediate, RightMiddleDistal,
        RightRingProximal, RightRingIntermediate, RightRingDistal,
        RightLittleProximal, RightLittleIntermediate, RightLittleDistal,
        LastBone
    }

    [AttributeUsage(AttributeTargets.Class)]
    public sealed class DefaultExecutionOrderAttribute : Attribute
    {
        public int order;
        public DefaultExecutionOrderAttribute(int o) { order = o; }
    }

    [AttributeUsage(AttributeTargets.Class)]
    public sealed class DisallowMultipleComponentAttribute : Attribute { }

    [AttributeUsage(AttributeTargets.Field)]
    public sealed class SerializeField : Attribute { }

    [AttributeUsage(AttributeTargets.Field)]
    public sealed class HeaderAttribute : Attribute { public HeaderAttribute(string s) { } }

    [AttributeUsage(AttributeTargets.Field)]
    public sealed class RangeAttribute : Attribute { public RangeAttribute(float a, float b) { } }

    public static class Mathf
    {
        public const float PI = (float)Math.PI;
        public const float Deg2Rad = PI / 180f;
        public const float Rad2Deg = 180f / PI;
        public const float Epsilon = 1e-6f;
        public static float Abs(float f) => MathF.Abs(f);
        public static int Abs(int v) => Math.Abs(v);
        public static float Sin(float f) => MathF.Sin(f);
        public static float Cos(float f) => MathF.Cos(f);
        public static float Tan(float f) => MathF.Tan(f);
        public static float Asin(float f) => MathF.Asin(Clamp(f, -1f, 1f));
        public static float Acos(float f) => MathF.Acos(Clamp(f, -1f, 1f));
        public static float Atan(float f) => MathF.Atan(f);
        public static float Atan2(float y, float x) => MathF.Atan2(y, x);
        public static float Sqrt(float f) => MathF.Sqrt(MathF.Max(0f, f));
        public static float Pow(float f, float p) => MathF.Pow(f, p);
        public static float Exp(float f) => MathF.Exp(f);
        public static float Min(float a, float b) => MathF.Min(a, b);
        public static float Max(float a, float b) => MathF.Max(a, b);
        public static int Min(int a, int b) => Math.Min(a, b);
        public static int Max(int a, int b) => Math.Max(a, b);
        public static float Clamp(float v, float lo, float hi) => v < lo ? lo : (v > hi ? hi : v);
        public static int Clamp(int v, int lo, int hi) => v < lo ? lo : (v > hi ? hi : v);
        public static float Clamp01(float v) => Clamp(v, 0f, 1f);
        public static float Lerp(float a, float b, float t) => a + (b - a) * Clamp01(t);
        public static float LerpUnclamped(float a, float b, float t) => a + (b - a) * t;
        public static float InverseLerp(float a, float b, float v) => Abs(b - a) < 1e-9f ? 0f : Clamp01((v - a) / (b - a));
        public static float SmoothStep(float from, float to, float t) { t = Clamp01(t); t = -2f * t * t * t + 3f * t * t; return to * t + from * (1f - t); }
        public static float MoveTowards(float cur, float target, float maxDelta) => Abs(target - cur) <= maxDelta ? target : cur + Sign(target - cur) * maxDelta;
        public static float Sign(float f) => f >= 0f ? 1f : -1f;
        public static float Floor(float f) => MathF.Floor(f);
        public static float Ceil(float f) => MathF.Ceiling(f);
        public static float Round(float f) => MathF.Round(f);
        public static int FloorToInt(float f) => (int)MathF.Floor(f);
        public static int CeilToInt(float f) => (int)MathF.Ceiling(f);
        public static int RoundToInt(float f) => (int)MathF.Round(f);
        public static float Repeat(float t, float len) => Clamp(t - Floor(t / len) * len, 0f, len);
        public static float DeltaAngle(float cur, float target) { float d = Repeat(target - cur, 360f); return d > 180f ? d - 360f : d; }
        public static float LerpAngle(float a, float b, float t) => a + DeltaAngle(a, b) * Clamp01(t);
        public static float MoveTowardsAngle(float cur, float target, float maxDelta) { float d = DeltaAngle(cur, target); return Abs(d) <= maxDelta ? target : cur + Sign(d) * maxDelta; }
        public static bool Approximately(float a, float b) => Abs(b - a) < Max(1e-6f * Max(Abs(a), Abs(b)), 1e-6f);
        public static float PingPong(float t, float len) { t = Repeat(t, len * 2f); return len - Abs(t - len); }
    }

    public struct Vector2
    {
        public float x, y;
        public Vector2(float x, float y) { this.x = x; this.y = y; }
        public static Vector2 zero => new Vector2(0, 0);
        public static Vector2 one => new Vector2(1, 1);
        public float magnitude => Mathf.Sqrt(x * x + y * y);
        public float sqrMagnitude => x * x + y * y;
        public static Vector2 operator +(Vector2 a, Vector2 b) => new Vector2(a.x + b.x, a.y + b.y);
        public static Vector2 operator -(Vector2 a, Vector2 b) => new Vector2(a.x - b.x, a.y - b.y);
        public static Vector2 operator *(Vector2 a, float d) => new Vector2(a.x * d, a.y * d);
    }

    public struct Vector3 : IEquatable<Vector3>
    {
        public float x, y, z;
        public Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
        public Vector3(float x, float y) { this.x = x; this.y = y; this.z = 0f; }
        public static Vector3 zero => new Vector3(0, 0, 0);
        public static Vector3 one => new Vector3(1, 1, 1);
        public static Vector3 up => new Vector3(0, 1, 0);
        public static Vector3 down => new Vector3(0, -1, 0);
        public static Vector3 left => new Vector3(-1, 0, 0);
        public static Vector3 right => new Vector3(1, 0, 0);
        public static Vector3 forward => new Vector3(0, 0, 1);
        public static Vector3 back => new Vector3(0, 0, -1);
        public float sqrMagnitude => x * x + y * y + z * z;
        public float magnitude => Mathf.Sqrt(sqrMagnitude);
        public Vector3 normalized { get { float m = magnitude; return m > 1e-6f ? this / m : zero; } }
        public void Normalize() { float m = magnitude; if (m > 1e-6f) { x /= m; y /= m; z /= m; } else { x = y = z = 0f; } }
        public static float Dot(Vector3 a, Vector3 b) => a.x * b.x + a.y * b.y + a.z * b.z;
        public static Vector3 Cross(Vector3 a, Vector3 b) => new Vector3(a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x);
        public static float Distance(Vector3 a, Vector3 b) => (a - b).magnitude;
        public static Vector3 Scale(Vector3 a, Vector3 b) => new Vector3(a.x * b.x, a.y * b.y, a.z * b.z);
        public static Vector3 Min(Vector3 a, Vector3 b) => new Vector3(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Min(a.z, b.z));
        public static Vector3 Max(Vector3 a, Vector3 b) => new Vector3(Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y), Mathf.Max(a.z, b.z));
        public static Vector3 Lerp(Vector3 a, Vector3 b, float t) { t = Mathf.Clamp01(t); return new Vector3(a.x + (b.x - a.x) * t, a.y + (b.y - a.y) * t, a.z + (b.z - a.z) * t); }
        public static Vector3 Slerp(Vector3 a, Vector3 b, float t) => Lerp(a, b, t);
        public static Vector3 Project(Vector3 v, Vector3 n) { float s = Dot(n, n); return s < 1e-12f ? zero : n * (Dot(v, n) / s); }
        public static Vector3 ProjectOnPlane(Vector3 v, Vector3 planeNormal) => v - Project(v, planeNormal);
        public static float Angle(Vector3 from, Vector3 to)
        {
            float d = Mathf.Sqrt(from.sqrMagnitude * to.sqrMagnitude);
            if (d < 1e-12f) return 0f;
            return Mathf.Acos(Mathf.Clamp(Dot(from, to) / d, -1f, 1f)) * Mathf.Rad2Deg;
        }
        public static float SignedAngle(Vector3 from, Vector3 to, Vector3 axis)
        {
            float ang = Angle(from, to);
            float sign = Mathf.Sign(Dot(axis, Cross(from, to)));
            return ang * sign;
        }
        public static Vector3 operator +(Vector3 a, Vector3 b) => new Vector3(a.x + b.x, a.y + b.y, a.z + b.z);
        public static Vector3 operator -(Vector3 a, Vector3 b) => new Vector3(a.x - b.x, a.y - b.y, a.z - b.z);
        public static Vector3 operator -(Vector3 a) => new Vector3(-a.x, -a.y, -a.z);
        public static Vector3 operator *(Vector3 a, float d) => new Vector3(a.x * d, a.y * d, a.z * d);
        public static Vector3 operator *(float d, Vector3 a) => new Vector3(a.x * d, a.y * d, a.z * d);
        public static Vector3 operator /(Vector3 a, float d) => new Vector3(a.x / d, a.y / d, a.z / d);
        public static bool operator ==(Vector3 a, Vector3 b) => (a - b).sqrMagnitude < 1e-10f;
        public static bool operator !=(Vector3 a, Vector3 b) => !(a == b);
        public bool Equals(Vector3 o) => x == o.x && y == o.y && z == o.z;
        public override bool Equals(object o) => o is Vector3 v && Equals(v);
        public override int GetHashCode() => HashCode.Combine(x, y, z);
        public override string ToString() => $"({x:F4}, {y:F4}, {z:F4})";
    }

    public struct Quaternion : IEquatable<Quaternion>
    {
        public float x, y, z, w;
        public Quaternion(float x, float y, float z, float w) { this.x = x; this.y = y; this.z = z; this.w = w; }
        public static Quaternion identity => new Quaternion(0, 0, 0, 1);
        public Quaternion normalized { get { float m = Mathf.Sqrt(x * x + y * y + z * z + w * w); return m > 1e-8f ? new Quaternion(x / m, y / m, z / m, w / m) : identity; } }
        public static float Dot(Quaternion a, Quaternion b) => a.x * b.x + a.y * b.y + a.z * b.z + a.w * b.w;
        public static float Angle(Quaternion a, Quaternion b)
        {
            float d = Mathf.Min(Mathf.Abs(Dot(a.normalized, b.normalized)), 1f);
            return d > 0.999999f ? 0f : Mathf.Acos(d) * 2f * Mathf.Rad2Deg;
        }
        public static Quaternion Inverse(Quaternion q)
        {
            float s = q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w;
            return s > 1e-12f ? new Quaternion(-q.x / s, -q.y / s, -q.z / s, q.w / s) : identity;
        }
        public static Quaternion AngleAxis(float angleDeg, Vector3 axis)
        {
            if (axis.sqrMagnitude < 1e-12f) return identity;
            axis = axis.normalized;
            float half = angleDeg * Mathf.Deg2Rad * 0.5f;
            float s = Mathf.Sin(half);
            return new Quaternion(axis.x * s, axis.y * s, axis.z * s, Mathf.Cos(half));
        }
        public static Quaternion Euler(float x, float y, float z)
        {
            // Unity Euler order: Z then X then Y -> qY * qX * qZ
            return AngleAxis(y, Vector3.up) * AngleAxis(x, Vector3.right) * AngleAxis(z, Vector3.forward);
        }
        public static Quaternion Euler(Vector3 v) => Euler(v.x, v.y, v.z);
        public static Quaternion FromToRotation(Vector3 from, Vector3 to)
        {
            Vector3 f = from.normalized, t = to.normalized;
            if (f.sqrMagnitude < 1e-8f || t.sqrMagnitude < 1e-8f) return identity;
            float d = Vector3.Dot(f, t);
            if (d > 0.99999f) return identity;
            if (d < -0.99999f)
            {
                Vector3 ortho = Mathf.Abs(f.x) < 0.9f ? Vector3.Cross(f, Vector3.right) : Vector3.Cross(f, Vector3.up);
                return AngleAxis(180f, ortho.normalized);
            }
            Vector3 c = Vector3.Cross(f, t);
            return new Quaternion(c.x, c.y, c.z, 1f + d).normalized;
        }
        public static Quaternion LookRotation(Vector3 forward, Vector3 upwards)
        {
            Vector3 f = forward.normalized;
            if (f.sqrMagnitude < 1e-8f) return identity;
            Vector3 r = Vector3.Cross(upwards.normalized, f);
            if (r.sqrMagnitude < 1e-8f) r = Vector3.Cross(Mathf.Abs(f.y) < 0.9f ? Vector3.up : Vector3.right, f);
            r = r.normalized;
            Vector3 u = Vector3.Cross(f, r);
            float m00 = r.x, m01 = u.x, m02 = f.x;
            float m10 = r.y, m11 = u.y, m12 = f.y;
            float m20 = r.z, m21 = u.z, m22 = f.z;
            float tr = m00 + m11 + m22;
            Quaternion q;
            if (tr > 0f)
            {
                float s = Mathf.Sqrt(tr + 1f) * 2f;
                q = new Quaternion((m21 - m12) / s, (m02 - m20) / s, (m10 - m01) / s, 0.25f * s);
            }
            else if (m00 > m11 && m00 > m22)
            {
                float s = Mathf.Sqrt(1f + m00 - m11 - m22) * 2f;
                q = new Quaternion(0.25f * s, (m01 + m10) / s, (m02 + m20) / s, (m21 - m12) / s);
            }
            else if (m11 > m22)
            {
                float s = Mathf.Sqrt(1f + m11 - m00 - m22) * 2f;
                q = new Quaternion((m01 + m10) / s, 0.25f * s, (m12 + m21) / s, (m02 - m20) / s);
            }
            else
            {
                float s = Mathf.Sqrt(1f + m22 - m00 - m11) * 2f;
                q = new Quaternion((m02 + m20) / s, (m12 + m21) / s, 0.25f * s, (m10 - m01) / s);
            }
            return q.normalized;
        }
        public static Quaternion LookRotation(Vector3 forward) => LookRotation(forward, Vector3.up);
        public static Quaternion Slerp(Quaternion a, Quaternion b, float t)
        {
            t = Mathf.Clamp01(t);
            a = a.normalized; b = b.normalized;
            float d = Dot(a, b);
            if (d < 0f) { b = new Quaternion(-b.x, -b.y, -b.z, -b.w); d = -d; }
            if (d > 0.9995f)
                return new Quaternion(a.x + (b.x - a.x) * t, a.y + (b.y - a.y) * t, a.z + (b.z - a.z) * t, a.w + (b.w - a.w) * t).normalized;
            float theta = Mathf.Acos(Mathf.Clamp(d, -1f, 1f));
            float sinT = Mathf.Sin(theta);
            float w1 = Mathf.Sin((1f - t) * theta) / sinT;
            float w2 = Mathf.Sin(t * theta) / sinT;
            return new Quaternion(a.x * w1 + b.x * w2, a.y * w1 + b.y * w2, a.z * w1 + b.z * w2, a.w * w1 + b.w * w2).normalized;
        }
        public static Quaternion RotateTowards(Quaternion from, Quaternion to, float maxDeg)
        {
            float ang = Angle(from, to);
            return ang < 1e-6f ? to : Slerp(from, to, Mathf.Min(1f, maxDeg / ang));
        }
        public Vector3 eulerAngles
        {
            get
            {
                Vector3 fwd = this * Vector3.forward;
                float yaw = Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg;
                float pitch = -Mathf.Asin(Mathf.Clamp(fwd.y, -1f, 1f)) * Mathf.Rad2Deg;
                return new Vector3(pitch, yaw, 0f);
            }
        }
        public static Quaternion operator *(Quaternion a, Quaternion b) => new Quaternion(
            a.w * b.x + a.x * b.w + a.y * b.z - a.z * b.y,
            a.w * b.y + a.y * b.w + a.z * b.x - a.x * b.z,
            a.w * b.z + a.z * b.w + a.x * b.y - a.y * b.x,
            a.w * b.w - a.x * b.x - a.y * b.y - a.z * b.z);
        public static Vector3 operator *(Quaternion q, Vector3 v)
        {
            Vector3 qv = new Vector3(q.x, q.y, q.z);
            Vector3 t = 2f * Vector3.Cross(qv, v);
            return v + q.w * t + Vector3.Cross(qv, t);
        }
        public static bool operator ==(Quaternion a, Quaternion b) => Mathf.Abs(Dot(a, b)) > 0.999999f;
        public static bool operator !=(Quaternion a, Quaternion b) => !(a == b);
        public bool Equals(Quaternion o) => x == o.x && y == o.y && z == o.z && w == o.w;
        public override bool Equals(object o) => o is Quaternion q && Equals(q);
        public override int GetHashCode() => HashCode.Combine(x, y, z, w);
        public override string ToString() => $"({x:F4}, {y:F4}, {z:F4}, {w:F4})";
    }

    public struct Color
    {
        public float r, g, b, a;
        public Color(float r, float g, float b, float a = 1f) { this.r = r; this.g = g; this.b = b; this.a = a; }
        public static Color white => new Color(1, 1, 1, 1);
        public static Color black => new Color(0, 0, 0, 1);
        public static Color clear => new Color(0, 0, 0, 0);
        public static Color red => new Color(1, 0, 0, 1);
        public static Color green => new Color(0, 1, 0, 1);
        public static Color blue => new Color(0, 0, 1, 1);
        public static Color yellow => new Color(1, 0.92f, 0.016f, 1);
        public static Color cyan => new Color(0, 1, 1, 1);
        public static Color gray => new Color(0.5f, 0.5f, 0.5f, 1);
        public static Color Lerp(Color a, Color b, float t) { t = Mathf.Clamp01(t); return new Color(a.r + (b.r - a.r) * t, a.g + (b.g - a.g) * t, a.b + (b.b - a.b) * t, a.a + (b.a - a.a) * t); }
        public static Color operator +(Color a, Color b) => new Color(a.r + b.r, a.g + b.g, a.b + b.b, a.a + b.a);
        public static Color operator *(Color c, float s) => new Color(c.r * s, c.g * s, c.b * s, c.a * s);
    }

    public static class ColorUtility
    {
        public static bool TryParseHtmlString(string s, out Color c) { c = Color.white; return !string.IsNullOrEmpty(s); }
    }

    public struct Bounds
    {
        public Vector3 center;
        public Vector3 extents;
        public Bounds(Vector3 center, Vector3 size) { this.center = center; this.extents = size * 0.5f; }
        public Vector3 size { get => extents * 2f; set => extents = value * 0.5f; }
        public Vector3 min { get => center - extents; set => SetMinMax(value, max); }
        public Vector3 max { get => center + extents; set => SetMinMax(min, value); }
        public void SetMinMax(Vector3 mn, Vector3 mx) { extents = (mx - mn) * 0.5f; center = mn + extents; }
        public void Encapsulate(Vector3 p) => SetMinMax(Vector3.Min(min, p), Vector3.Max(max, p));
        public void Encapsulate(Bounds b) { Encapsulate(b.min); Encapsulate(b.max); }
    }

    public struct Matrix4x4
    {
        public Vector3 _pos;
        public Quaternion _rot;
        public Vector3 _scale;
        private bool _init;
        public static Matrix4x4 identity => new Matrix4x4 { _pos = Vector3.zero, _rot = Quaternion.identity, _scale = Vector3.one, _init = true };
        public static Matrix4x4 TRS(Vector3 pos, Quaternion q, Vector3 s) => new Matrix4x4 { _pos = pos, _rot = q, _scale = s, _init = true };
        public Vector3 MultiplyPoint3x4(Vector3 p)
        {
            if (!_init) return p;
            return _pos + _rot * Vector3.Scale(p, _scale);
        }
        public static Matrix4x4 operator *(Matrix4x4 a, Matrix4x4 b)
        {
            if (!a._init) a = identity;
            if (!b._init) b = identity;
            return new Matrix4x4
            {
                _pos = a.MultiplyPoint3x4(b._pos),
                _rot = (a._rot * b._rot).normalized,
                _scale = Vector3.Scale(a._scale, b._scale),
                _init = true,
            };
        }
    }

    public class Object
    {
        private static int _nextId = 1;
        private readonly int _id = _nextId++;
        private string _name = "";
        public virtual string name { get => _name; set => _name = value ?? ""; }
        public HideFlags hideFlags;
        public int GetInstanceID() => _id;
        public static T Instantiate<T>(T original) where T : Object => original;
        public static T Instantiate<T>(T original, Transform parent) where T : Object => original;
        public static T Instantiate<T>(T original, Transform parent, bool worldPositionStays) where T : Object => original;
        public static Object Instantiate(Object original) => original;
        public static void Destroy(Object obj) { }
        public static void DestroyImmediate(Object obj) { }
        public static void DontDestroyOnLoad(Object target) { }
        public static T[] FindObjectsOfType<T>(bool includeInactive = false) where T : Object => Array.Empty<T>();
        public static T FindObjectOfType<T>() where T : Object => null;
    }

    public class Component : Object
    {
        public GameObject gameObject { get; internal set; }
        public Transform transform => gameObject != null ? gameObject.transform : null;
        public override string name { get => gameObject != null ? gameObject.name : base.name; set { if (gameObject != null) gameObject.name = value; else base.name = value; } }
        public string tag { get => gameObject != null ? gameObject.tag : ""; set { if (gameObject != null) gameObject.tag = value; } }
        public T GetComponent<T>() where T : class => gameObject?.GetComponent<T>();
        public bool TryGetComponent<T>(out T comp) where T : class { comp = GetComponent<T>(); return comp != null; }
        public T AddComponent<T>() where T : Component, new() => gameObject?.AddComponent<T>();
        public T GetComponentInChildren<T>(bool includeInactive = false) where T : class => gameObject?.GetComponentInChildren<T>(includeInactive);
        public T[] GetComponentsInChildren<T>(bool includeInactive = false) where T : class => gameObject != null ? gameObject.GetComponentsInChildren<T>(includeInactive) : Array.Empty<T>();
        public T GetComponentInParent<T>() where T : class => gameObject?.GetComponentInParent<T>();
    }

    public class Behaviour : Component
    {
        public bool enabled { get; set; } = true;
        public bool isActiveAndEnabled => enabled && (gameObject == null || gameObject.activeInHierarchy);
    }

    public class MonoBehaviour : Behaviour
    {
        public Coroutine StartCoroutine(IEnumerator routine) => new Coroutine();
        public void StopCoroutine(Coroutine c) { }
        public void StopAllCoroutines() { }
    }

    public class Coroutine { }
    public class YieldInstruction { }
    public class WaitForEndOfFrame : YieldInstruction { }
    public class WaitForSeconds : YieldInstruction { public WaitForSeconds(float s) { } }

    public class Transform : Component, IEnumerable
    {
        private Transform _parent;
        private readonly List<Transform> _children = new List<Transform>();
        public Vector3 localPosition = Vector3.zero;
        public Quaternion localRotation = Quaternion.identity;
        public Vector3 localScale = Vector3.one;

        public Transform parent { get => _parent; set => SetParent(value, true); }
        public int childCount => _children.Count;
        public Transform GetChild(int idx) => _children[idx];
        public Transform root { get { var cur = this; while (cur._parent != null) cur = cur._parent; return cur; } }

        public void SetParent(Transform p, bool worldPositionStays = true)
        {
            Vector3 wp = position;
            Quaternion wr = rotation;
            _parent?._children.Remove(this);
            _parent = p;
            if (_parent != null && !_parent._children.Contains(this)) _parent._children.Add(this);
            if (worldPositionStays) { position = wp; rotation = wr; }
        }

        public Vector3 lossyScale => _parent == null ? localScale : Vector3.Scale(_parent.lossyScale, localScale);

        public Quaternion rotation
        {
            get => _parent == null ? localRotation : (_parent.rotation * localRotation).normalized;
            set => localRotation = _parent == null ? value.normalized : (Quaternion.Inverse(_parent.rotation) * value).normalized;
        }

        public Vector3 position
        {
            get => _parent == null ? localPosition : _parent.TransformPoint(localPosition);
            set => localPosition = _parent == null ? value : _parent.InverseTransformPoint(value);
        }

        public Vector3 forward { get => rotation * Vector3.forward; set => rotation = Quaternion.LookRotation(value); }
        public Vector3 right => rotation * Vector3.right;
        public Vector3 up { get => rotation * Vector3.up; set => rotation = Quaternion.FromToRotation(Vector3.up, value); }

        public Vector3 TransformPoint(Vector3 p)
        {
            Vector3 s = Vector3.Scale(p, lossyScale);
            return position + rotation * s;
        }

        public Vector3 InverseTransformPoint(Vector3 wp)
        {
            Vector3 rel = Quaternion.Inverse(rotation) * (wp - position);
            Vector3 ls = lossyScale;
            return new Vector3(
                Mathf.Abs(ls.x) > 1e-8f ? rel.x / ls.x : 0f,
                Mathf.Abs(ls.y) > 1e-8f ? rel.y / ls.y : 0f,
                Mathf.Abs(ls.z) > 1e-8f ? rel.z / ls.z : 0f);
        }

        public Vector3 TransformDirection(Vector3 d) => rotation * d;
        public Vector3 InverseTransformDirection(Vector3 d) => Quaternion.Inverse(rotation) * d;
        public Matrix4x4 localToWorldMatrix => Matrix4x4.TRS(position, rotation, lossyScale);
        public void LookAt(Vector3 target) { Vector3 d = target - position; if (d.sqrMagnitude > 1e-8f) rotation = Quaternion.LookRotation(d, Vector3.up); }
        public void Rotate(float x, float y, float z, Space s = Space.Self) { Quaternion dq = Quaternion.Euler(x, y, z); if (s == Space.Self) localRotation = localRotation * dq; else rotation = dq * rotation; }
        public Transform Find(string n) => _children.FirstOrDefault(c => c.name == n);
        public IEnumerator GetEnumerator() => _children.GetEnumerator();
    }

    public class GameObject : Object
    {
        private readonly List<Component> _components = new List<Component>();
        public Transform transform { get; }
        public bool activeSelf { get; private set; } = true;
        public bool activeInHierarchy => activeSelf && (transform.parent == null || transform.parent.gameObject.activeInHierarchy);
        public int layer;
        public string tag = "Untagged";
        public SceneManagement.Scene scene => SceneManagement.SceneManager.GetActiveScene();

        public GameObject(string n = "")
        {
            name = n;
            transform = new Transform { gameObject = this };
            _components.Add(transform);
        }

        public void SetActive(bool a) => activeSelf = a;

        public T AddComponent<T>() where T : Component, new()
        {
            var c = new T { gameObject = this };
            _components.Add(c);
            return c;
        }

        public T GetComponent<T>() where T : class
        {
            foreach (var c in _components) if (c is T t) return t;
            return null;
        }

        public T[] GetComponents<T>() where T : class => _components.OfType<T>().ToArray();

        public T GetComponentInChildren<T>(bool includeInactive = false) where T : class
        {
            if (!includeInactive && !activeSelf) return null;
            var hit = GetComponent<T>();
            if (hit != null) return hit;
            for (int i = 0; i < transform.childCount; i++)
            {
                var c = transform.GetChild(i).gameObject.GetComponentInChildren<T>(includeInactive);
                if (c != null) return c;
            }
            return null;
        }

        public T[] GetComponentsInChildren<T>(bool includeInactive = false) where T : class
        {
            var list = new List<T>();
            CollectInChildren(list, includeInactive);
            return list.ToArray();
        }

        private void CollectInChildren<T>(List<T> list, bool includeInactive) where T : class
        {
            if (!includeInactive && !activeSelf) return;
            foreach (var c in _components) if (c is T t) list.Add(t);
            for (int i = 0; i < transform.childCount; i++)
                transform.GetChild(i).gameObject.CollectInChildren(list, includeInactive);
        }

        public T GetComponentInParent<T>() where T : class
        {
            var cur = transform;
            while (cur != null)
            {
                var hit = cur.gameObject.GetComponent<T>();
                if (hit != null) return hit;
                cur = cur.parent;
            }
            return null;
        }

        public static GameObject Find(string name) => null;

        public static GameObject CreatePrimitive(PrimitiveType type)
        {
            var go = new GameObject(type.ToString());
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = new Mesh { name = type.ToString(), vertices = new[] { new Vector3(-0.5f, -0.5f, -0.5f), new Vector3(0.5f, 0.5f, 0.5f) } };
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = new Material(Shader.Find("Standard"));
            return go;
        }
    }

    public class Shader : Object
    {
        public bool isSupported { get; set; } = true;
        public static Shader Find(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            return new Shader { name = name, isSupported = !name.StartsWith("Hidden/InternalError", StringComparison.Ordinal) };
        }
    }

    public class Texture : Object
    {
        public int width = 256, height = 256;
        public FilterMode filterMode;
        public TextureWrapMode wrapMode;
        public int anisoLevel;
    }

    public class Texture2D : Texture
    {
        public Texture2D() { }
        public Texture2D(int w, int h, TextureFormat fmt = TextureFormat.RGBA32, bool mip = false) { width = w; height = h; }
        public void SetPixel(int x, int y, Color c) { }
        public void SetPixels(Color[] c) { }
        public void Apply(bool updateMipmaps = true, bool makeNoLongerReadable = false) { }
    }

    public class Cubemap : Texture
    {
        public Cubemap(int size, TextureFormat fmt, bool mip) { width = size; height = size; }
        public void SetPixel(CubemapFace face, int x, int y, Color c) { }
        public void SetPixels(Color[] colors, CubemapFace face) { }
        public void Apply(bool updateMipmaps = true, bool makeNoLongerReadable = false) { }
    }

    public struct RenderTextureDescriptor
    {
        public int width, height, depthBufferBits, msaaSamples;
        public RenderTextureFormat colorFormat;
        public bool sRGB;
        public RenderTextureDescriptor(int w, int h, RenderTextureFormat fmt, int depth)
        {
            width = w; height = h; colorFormat = fmt; depthBufferBits = depth; msaaSamples = 1; sRGB = true;
        }
    }

    public class RenderTexture : Texture
    {
        public int antiAliasing = 1;
        public RenderTexture(int w, int h, int d, RenderTextureFormat fmt = RenderTextureFormat.ARGB32) { width = w; height = h; }
        public RenderTexture(RenderTextureDescriptor desc) { width = desc.width; height = desc.height; }
        public bool Create() => true;
        public void Release() { }
    }

    public class Material : Object
    {
        public Shader shader;
        public Color color = Color.white;
        public Texture mainTexture;
        public int renderQueue;
        public Material(Shader s) { shader = s; name = s != null ? s.name : ""; }
        public Material(Material m) { shader = m?.shader; color = m != null ? m.color : Color.white; }
        public bool HasProperty(string prop) => true;
        public bool IsKeywordEnabled(string k) => false;
        public Texture GetTexture(string prop) => mainTexture;
        public Color GetColor(string prop) => color;
        public void SetColor(string prop, Color c) { }
        public void SetFloat(string prop, float v) { }
        public void SetInt(string prop, int v) { }
        public void SetTexture(string prop, Texture t) { }
        public void EnableKeyword(string k) { }
        public void DisableKeyword(string k) { }
    }

    public class Mesh : Object
    {
        public Vector3[] vertices { get; set; } = Array.Empty<Vector3>();
        public int vertexCount => vertices != null ? vertices.Length : 0;
        public Bounds bounds => new Bounds(Vector3.zero, Vector3.one);
        public void Clear() { vertices = Array.Empty<Vector3>(); }
    }

    public class MeshFilter : Component
    {
        public Mesh sharedMesh;
        public Mesh mesh { get => sharedMesh; set => sharedMesh = value; }
    }

    public class Renderer : Component
    {
        public bool enabled { get; set; } = true;
        public bool forceRenderingOff;
        public Transform probeAnchor;
        private Material[] _mats = Array.Empty<Material>();
        public Material sharedMaterial
        {
            get => _mats.Length > 0 ? _mats[0] : null;
            set => _mats = new[] { value };
        }
        public Material material { get => sharedMaterial; set => sharedMaterial = value; }
        public Material[] sharedMaterials { get => _mats; set => _mats = value ?? Array.Empty<Material>(); }
        public Material[] materials { get => _mats; set => _mats = value ?? Array.Empty<Material>(); }
        public Rendering.ShadowCastingMode shadowCastingMode;
        public bool receiveShadows;
        public Rendering.ReflectionProbeUsage reflectionProbeUsage;
        public bool updateWhenOffscreen;
        public Bounds bounds => new Bounds(transform != null ? transform.position : Vector3.zero, transform != null ? transform.lossyScale : Vector3.one);
    }

    public class MeshRenderer : Renderer { }
    public class SkinnedMeshRenderer : Renderer
    {
        public Mesh sharedMesh;
        public Transform rootBone;
        public Transform[] bones = Array.Empty<Transform>();
        public void BakeMesh(Mesh mesh, bool useScale = false) { if (mesh != null && sharedMesh != null) mesh.vertices = sharedMesh.vertices; }
    }
    public class Sprite : Object { }
    public class SpriteRenderer : Renderer { public Sprite sprite; }
    public class ParticleSystem : Component { }
    public class ParticleSystemRenderer : Renderer { }
    public class LineRenderer : Renderer { public int positionCount; }
    public class TrailRenderer : Renderer { }
    public class BillboardRenderer : Renderer { }

    public class Collider : Component { public bool isTrigger; public bool enabled = true; }
    public class CapsuleCollider : Collider { public float radius; public float height; public Vector3 center; }
    public class BoxCollider : Collider { }

    public class Camera : Behaviour
    {
        public CameraClearFlags clearFlags;
        public Color backgroundColor;
        public float fieldOfView = 60f;
        public float nearClipPlane = 0.1f;
        public float farClipPlane = 100f;
        public int cullingMask = -1;
        public bool allowHDR;
        public bool allowMSAA;
        public RenderTexture targetTexture;
        public float depth;
        public bool orthographic;
        public float orthographicSize = 5f;
        public void Render() { }
    }

    public class Light : Behaviour
    {
        public LightType type;
        public Color color = Color.white;
        public float intensity = 1f;
        public LightShadows shadows;
        public float range = 10f;
        public int cullingMask = -1;
    }

    public class ReflectionProbe : Behaviour
    {
        public Rendering.ReflectionProbeMode mode;
        public Texture customBakedTexture;
        public float intensity = 1f;
        public Vector3 size = Vector3.one * 10f;
        public bool boxProjection;
        public int importance;
    }

    public class AnimationClip : Object
    {
        public bool humanMotion = true;
        public bool isLooping = true;
        public float length = 6.767f;
        public float frameRate = 30f;
        public void SampleAnimation(GameObject go, float time) { }
    }

    public struct SkeletonBone { public string name; public Vector3 position; public Quaternion rotation; public Vector3 scale; }
    public struct HumanDescription { public SkeletonBone[] skeleton; }

    public class Avatar : Object
    {
        public bool isHuman = true;
        public bool isValid = true;
        public HumanDescription humanDescription = new HumanDescription { skeleton = Array.Empty<SkeletonBone>() };
    }

    public class Animator : Behaviour
    {
        public Avatar avatar;
        public AnimatorUpdateMode updateMode;
        public bool applyRootMotion;
        public bool isHuman => avatar != null && avatar.isHuman;
        public readonly Dictionary<HumanBodyBones, Transform> BoneMap = new Dictionary<HumanBodyBones, Transform>();
        public Transform GetBoneTransform(HumanBodyBones bone) => BoneMap.TryGetValue(bone, out var t) ? t : null;
        public void Update(float deltaTime) { }
        public void Rebind() { }
    }

    public struct HumanPose
    {
        public Vector3 bodyPosition;
        public Quaternion bodyRotation;
        public float[] muscles;
    }

    public class HumanPoseHandler : IDisposable
    {
        public HumanPoseHandler(Avatar avatar, Transform root) { }
        public void GetHumanPose(ref HumanPose pose)
        {
            if (pose.muscles == null || pose.muscles.Length != HumanTrait.MuscleCount)
                pose.muscles = new float[HumanTrait.MuscleCount];
            pose.bodyRotation = Quaternion.identity;
        }
        public void SetHumanPose(ref HumanPose pose) { }
        public void Dispose() { }
    }

    public static class HumanTrait
    {
        // All 95 canonical Unity Humanoid muscle names
        public static readonly string[] MuscleName =
        {
            "Spine Front-Back", "Spine Left-Right", "Spine Twist Left-Right",
            "Chest Front-Back", "Chest Left-Right", "Chest Twist Left-Right",
            "UpperChest Front-Back", "UpperChest Left-Right", "UpperChest Twist Left-Right",
            "Neck Nod Down-Up", "Neck Tilt Left-Right", "Neck Turn Left-Right",
            "Head Nod Down-Up", "Head Tilt Left-Right", "Head Turn Left-Right",
            "Left Eye Down-Up", "Left Eye In-Out", "Right Eye Down-Up", "Right Eye In-Out",
            "Jaw Close", "Jaw Left-Right",
            "Left Upper Leg Front-Back", "Left Upper Leg In-Out", "Left Upper Leg Twist In-Out",
            "Left Lower Leg Stretch", "Left Lower Leg Twist In-Out",
            "Left Foot Up-Down", "Left Foot Twist In-Out", "Left Toes Up-Down",
            "Right Upper Leg Front-Back", "Right Upper Leg In-Out", "Right Upper Leg Twist In-Out",
            "Right Lower Leg Stretch", "Right Lower Leg Twist In-Out",
            "Right Foot Up-Down", "Right Foot Twist In-Out", "Right Toes Up-Down",
            "Left Shoulder Down-Up", "Left Shoulder Front-Back",
            "Left Arm Down-Up", "Left Arm Front-Back", "Left Arm Twist In-Out",
            "Left Forearm Stretch", "Left Forearm Twist In-Out",
            "Left Hand Down-Up", "Left Hand In-Out",
            "Right Shoulder Down-Up", "Right Shoulder Front-Back",
            "Right Arm Down-Up", "Right Arm Front-Back", "Right Arm Twist In-Out",
            "Right Forearm Stretch", "Right Forearm Twist In-Out",
            "Right Hand Down-Up", "Right Hand In-Out",
            "Left Thumb 1 Stretched", "Left Thumb Spread", "Left Thumb 2 Stretched", "Left Thumb 3 Stretched",
            "Left Index 1 Stretched", "Left Index Spread", "Left Index 2 Stretched", "Left Index 3 Stretched",
            "Left Middle 1 Stretched", "Left Middle Spread", "Left Middle 2 Stretched", "Left Middle 3 Stretched",
            "Left Ring 1 Stretched", "Left Ring Spread", "Left Ring 2 Stretched", "Left Ring 3 Stretched",
            "Left Little 1 Stretched", "Left Little Spread", "Left Little 2 Stretched", "Left Little 3 Stretched",
            "Right Thumb 1 Stretched", "Right Thumb Spread", "Right Thumb 2 Stretched", "Right Thumb 3 Stretched",
            "Right Index 1 Stretched", "Right Index Spread", "Right Index 2 Stretched", "Right Index 3 Stretched",
            "Right Middle 1 Stretched", "Right Middle Spread", "Right Middle 2 Stretched", "Right Middle 3 Stretched",
            "Right Ring 1 Stretched", "Right Ring Spread", "Right Ring 2 Stretched", "Right Ring 3 Stretched",
            "Right Little 1 Stretched", "Right Little Spread", "Right Little 2 Stretched", "Right Little 3 Stretched",
        };
        public static int MuscleCount => MuscleName.Length;
    }

    public class ResourceRequest : YieldInstruction { public Object asset; public bool isDone => true; }

    public static class Resources
    {
        public static string AssetsRoot = "";
        public static T Load<T>(string path) where T : Object
        {
            if (string.IsNullOrEmpty(path) || string.IsNullOrEmpty(AssetsRoot)) return null;
            string resRoot = Path.Combine(AssetsRoot, "Resources");
            string full = Path.Combine(resRoot, path.Replace('/', Path.DirectorySeparatorChar));
            if (typeof(T) == typeof(GameObject))
            {
                if (File.Exists(full + ".fbx") || File.Exists(full + ".prefab"))
                {
                    var go = new GameObject(Path.GetFileName(path));
                    go.AddComponent<MeshRenderer>();
                    return go as T;
                }
            }
            if (typeof(T) == typeof(Texture2D))
            {
                if (File.Exists(full + ".png") || File.Exists(full + ".jpg"))
                    return new Texture2D { name = Path.GetFileName(path) } as T;
            }
            return null;
        }
        public static ResourceRequest LoadAsync<T>(string path) where T : Object => new ResourceRequest { asset = Load<T>(path) };
        public static T[] LoadAll<T>(string path) where T : Object => Array.Empty<T>();
    }

    public static class Application
    {
        public static bool isPlaying { get; set; } = false;
        public static bool isEditor => true;
        public static string dataPath { get; set; } = "";
    }

    public static class Time
    {
        public static float deltaTime = 1f / 30f;
        public static float unscaledDeltaTime = 1f / 30f;
        public static float time = 0f;
        public static int frameCount = 1;
    }

    public static class SystemInfo
    {
        public static Rendering.GraphicsDeviceType graphicsDeviceType = Rendering.GraphicsDeviceType.Null;
        public static int GetRenderTextureSupportedMSAASampleCount(RenderTextureDescriptor desc) => 1;
    }

    public static class Debug
    {
        public static bool isDebugBuild => true;
        public static readonly List<(LogType type, string msg)> Logs = new List<(LogType, string)>();
        public static void Log(object msg) => Logs.Add((LogType.Log, msg?.ToString() ?? ""));
        public static void LogWarning(object msg) => Logs.Add((LogType.Warning, msg?.ToString() ?? ""));
        public static void LogError(object msg) => Logs.Add((LogType.Error, msg?.ToString() ?? ""));
        public static void LogError(object msg, Object ctx) => Logs.Add((LogType.Error, msg?.ToString() ?? ""));
        public static void LogWarning(object msg, Object ctx) => Logs.Add((LogType.Warning, msg?.ToString() ?? ""));
    }

    namespace Rendering
    {
        public enum GraphicsDeviceType { Null = 4, OpenGLCore = 17, Direct3D11 = 2, Vulkan = 21 }
        public enum ShadowCastingMode { Off = 0, On = 1, TwoSided = 2, ShadowsOnly = 3 }
        public enum ReflectionProbeUsage { Off = 0, BlendProbes = 1, BlendProbesAndSkybox = 2, Simple = 3 }
        public enum ReflectionProbeMode { Baked = 0, Realtime = 1, Custom = 2 }
        public struct ScriptableRenderContext { }
        public static class RenderPipelineManager
        {
            public static event Action<ScriptableRenderContext, Camera> beginCameraRendering;
            public static event Action<ScriptableRenderContext, Camera> endCameraRendering;
            internal static void Touch() { _ = beginCameraRendering; _ = endCameraRendering; }
        }
    }

    namespace SceneManagement
    {
        public struct Scene
        {
            public string name;
            public bool isLoaded;
            public int handle;
            private GameObject[] _roots;
            public bool IsValid() => !string.IsNullOrEmpty(name);
            public GameObject[] GetRootGameObjects() => _roots ?? Array.Empty<GameObject>();
            public static Scene Create(string n, GameObject[] roots) => new Scene { name = n, isLoaded = true, handle = n?.GetHashCode() ?? 1, _roots = roots };
        }
        public static class SceneManager
        {
            public static Scene GetActiveScene() => Scene.Create("StubScene", Array.Empty<GameObject>());
        }
    }

    namespace TestTools
    {
        public static class LogAssert
        {
            public static void Expect(LogType type, Regex regex) { }
            public static void Expect(LogType type, string msg) { }
        }
    }
}

namespace UnityEditor
{
    public struct EditorCurveBinding { public string propertyName; public string path; }
    public static class AnimationUtility
    {
        public static EditorCurveBinding[] GetCurveBindings(UnityEngine.AnimationClip clip) => Array.Empty<EditorCurveBinding>();
    }
    public class EditorBuildSettingsScene { public bool enabled; public string path; }
    public static class EditorBuildSettings { public static EditorBuildSettingsScene[] scenes = Array.Empty<EditorBuildSettingsScene>(); }
    public static class AssetDatabase
    {
        public static string GetAssetPath(UnityEngine.Object obj) => "";
        public static string[] FindAssets(string filter, string[] searchInFolders) => Array.Empty<string>();
        public static string GUIDToAssetPath(string guid) => "";
        public static T LoadAssetAtPath<T>(string path) where T : UnityEngine.Object => null;
    }
    namespace SceneManagement
    {
        public enum OpenSceneMode { Single, Additive }
        public enum NewSceneSetup { EmptyScene, DefaultGameObjects }
        public enum NewSceneMode { Single, Additive }
        public static class EditorSceneManager
        {
            public static UnityEngine.SceneManagement.Scene OpenScene(string path, OpenSceneMode mode) => UnityEngine.SceneManagement.Scene.Create(path, Array.Empty<UnityEngine.GameObject>());
            public static UnityEngine.SceneManagement.Scene NewScene(NewSceneSetup s, NewSceneMode m) => UnityEngine.SceneManagement.Scene.Create("Empty", Array.Empty<UnityEngine.GameObject>());
        }
    }
    namespace Build
    {
        namespace Reporting { public class BuildReport { } }
        public interface IPreprocessBuildWithReport { int callbackOrder { get; } void OnPreprocessBuild(Reporting.BuildReport report); }
    }
}
