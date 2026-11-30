using System.Collections.Generic;
using PlanetDiscover.Core.Monsters;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Rastro do golpe dos monstros comuns (Mayke t414u: "severo e letal"): meia-lua de garra que varre rápido no impacto
    /// e some em ~0,16 s. Alinhamento pelas regras únicas de <see cref="VfxGroundAlign"/>: plano do swing pela DIREÇÃO
    /// DO ATAQUE (SwingFrame), centro no peito (ChestAnchor) e malha orientada por ArcMeshRotation — nunca pelo osso,
    /// sem giros de 90° por conta própria. Pool pequeno; sem luz; sem alocação por quadro.
    /// </summary>
    public sealed class MonsterSwingArcFx : MonoBehaviour
    {
        public const float SweepSeconds = 0.07f;
        public const float FadeSeconds = 0.10f;
        public const float ArcSpanDeg = 150f;
        private const int Segs = 18;

        private static readonly Stack<MonsterSwingArcFx> Free = new Stack<MonsterSwingArcFx>();
        private static Transform _root;
        public static int Active { get; private set; }

        private MeshFilter _mf; private MeshRenderer _mr; private Mesh _mesh;
        private readonly Vector3[] _v = new Vector3[(Segs + 1) * 2];
        private readonly Color[] _c = new Color[(Segs + 1) * 2];
        private float _t, _radius, _width; private bool _mirror, _playing; private Color _tint;

        /// <summary>Pose do arco (puro, testado): centro no peito e rotação da malha com a barriga (+Z) para o ataque.</summary>
        public static void ArcPose(Vector3 feet, Vector3 attackDir, float rollDeg, float chestHeight, out Vector3 center, out Quaternion meshRotation)
        {
            Quaternion frame = VfxGroundAlign.SwingFrame(VfxGroundAlign.FlatForward(attackDir), rollDeg);
            float theta = VfxGroundAlign.ArcAngleOf(frame, VfxGroundAlign.FlatForward(attackDir));
            meshRotation = VfxGroundAlign.ArcMeshRotation(frame, theta);
            center = VfxGroundAlign.ChestAnchor(feet, chestHeight);
        }

        /// <summary>Inclinação do plano por golpe (corte diagonal/horizontal); o 2º golpe do combo espelha.</summary>
        public static float RollFor(MonsterAttackMove move, int hitIndex, int strikeCounter)
        {
            switch (move)
            {
                case MonsterAttackMove.Investida: return 28f;
                case MonsterAttackMove.ComboDuplo: return hitIndex == 0 ? 18f : -24f;
                default: return (strikeCounter & 1) == 0 ? 55f : 8f; // golpe A de cima (diagonal forte) / golpe B horizontal
            }
        }

        public static MonsterSwingArcFx Play(Vector3 feet, Vector3 attackDir, float bodyHeight, MonsterAttackMove move, int hitIndex, int strikeCounter)
        {
            var fx = Acquire();
            float h = Mathf.Max(0.6f, bodyHeight);
            ArcPose(feet, attackDir, RollFor(move, hitIndex, strikeCounter), h * 0.55f, out Vector3 c, out Quaternion r);
            fx.transform.SetPositionAndRotation(c + VfxGroundAlign.FlatForward(attackDir) * (h * 0.12f), r);
            fx._radius = Mathf.Clamp(h * 0.62f, 0.7f, 1.9f);
            fx._width = fx._radius * (move == MonsterAttackMove.Investida ? 0.34f : 0.28f);
            fx._mirror = move == MonsterAttackMove.ComboDuplo ? hitIndex == 1 : (strikeCounter & 1) == 1;
            fx._tint = new Color(1.0f, 0.62f, 0.38f, 1f);
            fx._t = 0f; fx._playing = true;
            fx.gameObject.SetActive(true);
            fx.Rebuild();
            return fx;
        }

        private static MonsterSwingArcFx Acquire()
        {
            if (_root == null)
            {
                var g = new GameObject("MonsterSwingArcPool");
                if (Application.isPlaying) DontDestroyOnLoad(g);
                _root = g.transform; Free.Clear();
            }
            while (Free.Count > 0) { var f = Free.Pop(); if (f != null) { Active++; return f; } }
            var go = new GameObject("MonsterSwingArc");
            go.transform.SetParent(_root, false);
            var fx = go.AddComponent<MonsterSwingArcFx>();
            fx._mf = go.AddComponent<MeshFilter>();
            fx._mr = go.AddComponent<MeshRenderer>();
            fx._mr.sharedMaterial = DarkSpawnVfxAssets.LineMat;
            fx._mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            fx._mr.receiveShadows = false;
            fx._mesh = new Mesh { name = "monster_swing_arc" };
            fx._mesh.MarkDynamic();
            var uv = new Vector2[(Segs + 1) * 2];
            var tri = new int[Segs * 6];
            for (int i = 0; i <= Segs; i++) { uv[i * 2] = new Vector2(i / (float)Segs, 0f); uv[i * 2 + 1] = new Vector2(i / (float)Segs, 1f); }
            for (int i = 0; i < Segs; i++)
            {
                int a = i * 2; int k = i * 6;
                tri[k] = a; tri[k + 1] = a + 2; tri[k + 2] = a + 1; tri[k + 3] = a + 1; tri[k + 4] = a + 2; tri[k + 5] = a + 3;
            }
            fx._mesh.vertices = fx._v; fx._mesh.uv = uv; fx._mesh.colors = fx._c; fx._mesh.triangles = tri;
            fx._mf.sharedMesh = fx._mesh;
            Active++;
            return fx;
        }

        private void Update() { if (_playing && Application.isPlaying) StepForCapture(Time.deltaTime); }

        /// <summary>Avança manualmente (capturas/EditMode).</summary>
        public void StepForCapture(float dt)
        {
            if (!_playing) return;
            _t += dt;
            if (_t >= SweepSeconds + FadeSeconds) { Release(); return; }
            Rebuild();
        }

        private void Rebuild()
        {
            float sweep = Mathf.Clamp01(_t / SweepSeconds);
            float fade = 1f - Mathf.Clamp01((_t - SweepSeconds) / FadeSeconds);
            float half = ArcSpanDeg * 0.5f;
            // varredura: a ponta corre de um lado ao outro; o rabo afina e apaga atrás dela
            float head = Mathf.Lerp(-half, half, 1f - (1f - sweep) * (1f - sweep));
            for (int i = 0; i <= Segs; i++)
            {
                float u = i / (float)Segs;
                float phi = Mathf.Lerp(-half, half, u);
                if (_mirror) phi = -phi;
                float along = _mirror ? -phi : phi; // posição relativa à ponta
                float behind = Mathf.Clamp01((head - along) / ArcSpanDeg);
                bool lit = along <= head + 0.01f;
                float w = lit ? _width * Mathf.Lerp(1f, 0.25f, behind) : 0f;
                float rad = phi * Mathf.Deg2Rad;
                Vector3 dir = new Vector3(Mathf.Sin(rad), 0f, Mathf.Cos(rad)); // +Z = barriga da meia-lua
                _v[i * 2] = dir * (_radius - w * 0.5f);
                _v[i * 2 + 1] = dir * (_radius + w * 0.5f);
                float a = lit ? fade * Mathf.Lerp(1f, 0.15f, behind) : 0f;
                var col = new Color(_tint.r * a, _tint.g * a, _tint.b * a, a);
                _c[i * 2] = col; _c[i * 2 + 1] = col;
            }
            _mesh.vertices = _v; _mesh.colors = _c; _mesh.RecalculateBounds();
        }

        public void Release()
        {
            if (!_playing) return;
            _playing = false;
            Active = Mathf.Max(0, Active - 1);
            gameObject.SetActive(false);
            Free.Push(this);
        }
    }
}
