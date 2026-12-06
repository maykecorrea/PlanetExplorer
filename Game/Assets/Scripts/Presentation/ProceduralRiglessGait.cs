using PlanetDiscover.Core.Monsters;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Monstros sem rig/clips: nada de deslizar rígido.
    /// - Hop (no chão: Planta Carnívora, colossos estáticos): corpo plantado + saltos curtos que alcançam a posição
    ///   lógica (HopGaitPlanner), com achatamento ao aterrissar;
    /// - Hover (voadores: Serpe-Cristal): nunca toca o chão (altura mínima), flutua com bob e inclina na direção do voo.
    /// Mexe só num filho visual ("RiglessGaitVisual"); o transform lógico (colisor de clique, IA) não muda.
    /// </summary>
    [DefaultExecutionOrder(900)]
    public sealed class ProceduralRiglessGait : MonoBehaviour
    {
        public enum Mode { Hop, Hover }
        public Mode GaitMode;
        public float MinHoverMeters = 1.0f;

        private Transform _visual;
        private HopGaitPlanner _hop;
        private Vector3 _lastPos;
        private bool _hasLast;
        private Vector3 _vel;
        private float _t;
        private float _height = 1.5f;

        public HopGaitPlanner Planner => _hop;
        public Transform Visual => _visual;

        public static ProceduralRiglessGait Attach(GameObject go, Mode mode)
        {
            if (go == null) return null;
            var g = go.GetComponent<ProceduralRiglessGait>() ?? go.AddComponent<ProceduralRiglessGait>();
            g.GaitMode = mode;
            g.Build();
            return g;
        }

        /// <summary>Sem Animation com clips e sem Animator com controller = estático (precisa de marcha procedural).</summary>
        public static bool IsRigless(GameObject go)
        {
            foreach (var a in go.GetComponentsInChildren<Animation>(true)) if (a != null && a.GetClipCount() > 0) return false;
            foreach (var an in go.GetComponentsInChildren<Animator>(true)) if (an != null && (an.runtimeAnimatorController != null || an.isHuman)) return false;
            if (go.GetComponentInChildren<SkinnedMeshRenderer>(true) != null && go.GetComponentInChildren<Animation>(true) != null) return false;
            return true;
        }

        private void Build()
        {
            if (_visual != null) return;
            var v = new GameObject("RiglessGaitVisual").transform;
            v.SetParent(transform, false);
            var kids = new System.Collections.Generic.List<Transform>();
            foreach (Transform c in transform) if (c != v) kids.Add(c);
            foreach (var c in kids)
            {
                if (c.GetComponent<Collider>() != null && c.GetComponent<Renderer>() == null) continue; // colisores lógicos ficam
                c.SetParent(v, true);
            }
            _visual = v;
            if (HeroRuntimeSpawnAndLocomotion.TryComputeCharacterBounds(transform, out Bounds b)) _height = Mathf.Max(0.3f, b.size.y);
            _hop = new HopGaitPlanner(_height);
            _hasLast = false;
        }

        private void LateUpdate()
        {
            if (!Application.isPlaying) return;
            Tick(Time.deltaTime);
        }

        public void Tick(float dt)
        {
            if (_visual == null || dt <= 0f) return;
            Vector3 p = transform.position;
            if (_hasLast) _vel = Vector3.Lerp(_vel, (p - _lastPos) / dt, Mathf.Clamp01(dt * 12f));
            _lastPos = p; _hasLast = true;
            _t += dt;

            if (GaitMode == Mode.Hop)
            {
                _hop.Step(dt, new GaitVec(p.x, p.y, p.z), new GaitVec(_vel.x, 0f, _vel.z));
                var vis = _hop.Visual;
                Vector3 world = new Vector3(vis.X, p.y + _hop.Lift, vis.Z);
                _visual.position = world;
                float sq = _hop.Squash;
                _visual.localScale = new Vector3(1f / Mathf.Sqrt(sq), sq, 1f / Mathf.Sqrt(sq));
                _visual.localRotation = Quaternion.identity;
            }
            else
            {
                // voa: sempre acima do chão, bob lento, inclina para a velocidade (banking/pitch)
                Vector3 local = transform.InverseTransformDirection(_vel);
                float bob = 0.08f * _height * Mathf.Sin(_t * 2.1f);
                float lift = Mathf.Max(0f, MinHoverMeters - CurrentHoverAbove()) + bob;
                _visual.localPosition = Vector3.Lerp(_visual.localPosition, new Vector3(0f, lift, 0f), Mathf.Clamp01(dt * 6f));
                Quaternion tilt = Quaternion.Euler(Mathf.Clamp(local.z * 4f, -18f, 18f), 0f, Mathf.Clamp(-local.x * 6f, -25f, 25f));
                _visual.localRotation = Quaternion.Slerp(_visual.localRotation, tilt, Mathf.Clamp01(dt * 5f));
            }
        }

        private float CurrentHoverAbove()
        {
            // altura do transform lógico acima do chão (física); sem chão = já está no ar
            if (Physics.Raycast(transform.position + Vector3.up * 0.5f, Vector3.down, out var hit, 20f, ~0, QueryTriggerInteraction.Ignore))
                return Mathf.Max(0f, transform.position.y - hit.point.y);
            return MinHoverMeters;
        }
    }
}
