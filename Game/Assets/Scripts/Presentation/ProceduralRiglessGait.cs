using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Presentation.Combat;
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
        private float _hoverLift; private Quaternion _hoverTilt = Quaternion.identity;
        private MonsterAnimationController _monsterAnim;
        private UniversalMonsterIdleAndCombatAnimator _universalAnim;
        private bool _checkedAnimComponents;
        private bool _wasOwnerDead;

        // rig do Blender (planta/serpe, round 3): o "visual" é o nó do esqueleto (não dá para reparentar sem quebrar os
        // caminhos dos clips Legacy); deslocamento/inclinação/achatamento vão nele, relativos à pose de base.
        private Transform _carrier;
        private Vector3 _baseLocalPos, _baseLocalScale; private Quaternion _baseLocalRot;
        private int _upAxis = 1;
        public bool IsRigged => _carrier != null;
        /// <summary>Round 5 (sapo mecânico): o rig tem os pés como ossos na raiz do esqueleto (plantados no clip). Entre saltos
        /// a pata fica plantada: sem achatamento lateral (escala horizontal moveria os pés) e guinada travada no mundo; virar
        /// no lugar = saltinho que gira.</summary>
        public bool KeepFeetPlanted { get; private set; }
        public const string FrogKey = "FinnTheFrog";
        public const float PinnedTurnHopDeg = 25f;
        private float _pinYaw; private bool _hasPin; private float _hopYawFrom; private bool _wasHop;
        /// <summary>Guinada (mundo) do esqueleto agora — para a captura.</summary>
        public float VisualYaw => _pinYaw;

        /// <summary>Sem rig, ou rig do round 3 (planta: osso Stem_Base; serpe: Wing_L_Shoulder): marcha procedural por cima dos clips.</summary>
        public static bool WantsGait(GameObject go, bool flyer)
        {
            if (go == null) return false;
            // round 7: malha sem clips mas com pernas no catálogo (Colosso Subterrâneo) anda pelo IK + trava de pé, sem saltos
            if (MonsterLegRigCatalog.Find(go.transform) != null) return false;
            if (IsRigless(go)) return true;
            // só os rigs gerados pelo round 3 (outros voadores rigados já têm clips/altura próprios)
            foreach (var t in go.GetComponentsInChildren<Transform>(true))
                if (t.name == "Stem_Base" || t.name == FrogKey || (flyer && t.name == "Wing_L_Shoulder")) return true;
            return false;
        }

        private static Transform FindCarrier(Transform root)
        {
            var smr = root.GetComponentInChildren<SkinnedMeshRenderer>(true);
            if (smr == null || smr.rootBone == null || root.GetComponentInChildren<Animation>(true) == null) return null;
            Transform t = smr.rootBone;
            while (t.parent != null && t.parent != root) t = t.parent;
            return t.parent == root ? t : null;
        }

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
            _carrier = FindCarrier(transform);
            if (_carrier != null)
            {
                _visual = _carrier;
                _baseLocalPos = _carrier.localPosition; _baseLocalRot = _carrier.localRotation; _baseLocalScale = _carrier.localScale;
                // eixo local do nó que aponta para cima no mundo (FBX do Blender costuma vir com -90° em X)
                Vector3 u = _carrier.InverseTransformDirection(Vector3.up);
                _upAxis = Mathf.Abs(u.x) > Mathf.Abs(u.y) ? (Mathf.Abs(u.x) > Mathf.Abs(u.z) ? 0 : 2) : (Mathf.Abs(u.y) > Mathf.Abs(u.z) ? 1 : 2);
                if (HeroRuntimeSpawnAndLocomotion.TryComputeCharacterBounds(transform, out Bounds rb)) _height = Mathf.Max(0.3f, rb.size.y);
                _hop = new HopGaitPlanner(_height);
                _hasLast = false;
                foreach (var t in transform.GetComponentsInChildren<Transform>(true)) if (t.name == FrogKey) { KeepFeetPlanted = true; break; }
                return;
            }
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

        private bool IsOwnerDead()
        {
            if (!_checkedAnimComponents)
            {
                RefreshAnimComponentCache();
                _checkedAnimComponents = true;
            }
            else if ((!ReferenceEquals(_monsterAnim, null) && _monsterAnim == null)
                || (!ReferenceEquals(_universalAnim, null) && _universalAnim == null))
            {
                RefreshAnimComponentCache();
            }

            if (_monsterAnim != null && _monsterAnim.IsDead)
                return true;
            if (_universalAnim != null && (_universalAnim.IsDead || !_universalAnim.enabled))
                return true;
            return false;
        }

        private void RefreshAnimComponentCache()
        {
            _monsterAnim = GetComponent<MonsterAnimationController>();
            if (_monsterAnim == null)
                _monsterAnim = GetComponentInChildren<MonsterAnimationController>(true);
            if (_monsterAnim == null)
                _monsterAnim = GetComponentInParent<MonsterAnimationController>();

            _universalAnim = GetComponent<UniversalMonsterIdleAndCombatAnimator>();
            if (_universalAnim == null)
                _universalAnim = GetComponentInChildren<UniversalMonsterIdleAndCombatAnimator>(true);
            if (_universalAnim == null)
                _universalAnim = GetComponentInParent<UniversalMonsterIdleAndCombatAnimator>();
        }

        public void Tick(float dt)
        {
            if (_visual == null || dt <= 0f) return;
            if (IsOwnerDead())
            {
                _wasOwnerDead = true;
                return;
            }
            if (_wasOwnerDead)
            {
                _wasOwnerDead = false;
                _hasLast = false;
                _vel = Vector3.zero;
            }
            Vector3 p = transform.position;
            if (_hasLast) _vel = Vector3.Lerp(_vel, (p - _lastPos) / dt, Mathf.Clamp01(dt * 12f));
            _lastPos = p; _hasLast = true;
            _t += dt;

            if (GaitMode == Mode.Hop)
            {
                _hop.Step(dt, new GaitVec(p.x, p.y, p.z), new GaitVec(_vel.x, 0f, _vel.z));
                var vis = _hop.Visual;
                Vector3 world = new Vector3(vis.X, p.y + _hop.Lift, vis.Z);
                float sq = _hop.Squash;
                if (_carrier != null)
                {
                    Vector3 off = world - p;
                    Vector3 k = Vector3.one * (KeepFeetPlanted ? 1f : 1f / Mathf.Sqrt(sq)); k[_upAxis] = KeepFeetPlanted ? Mathf.Lerp(1f, sq, 0.5f) : sq;
                    _carrier.localScale = Vector3.Scale(_baseLocalScale, k);
                    _carrier.localRotation = _baseLocalRot;
                    if (KeepFeetPlanted)
                    {
                        // guinada travada no mundo enquanto plantado; gira só no ar (salto); passou do limite → saltinho
                        float rootYaw = transform.eulerAngles.y;
                        if (!_hasPin) { _pinYaw = rootYaw; _hasPin = true; }
                        bool wasHopping = _hop.IsHopping;
                        if (!wasHopping && Mathf.Abs(Mathf.DeltaAngle(_pinYaw, rootYaw)) > PinnedTurnHopDeg) _hop.RequestHop();
                        if (_hop.IsHopping)
                        {
                            if (!_wasHop) _hopYawFrom = _pinYaw;
                            float u = Mathf.Clamp01(_hop.Progress);
                            _pinYaw = _hopYawFrom + Mathf.DeltaAngle(_hopYawFrom, rootYaw) * (u * u * (3f - 2f * u));
                        }
                        else if (_wasHop) _pinYaw = rootYaw; // pousou alinhado
                        _wasHop = _hop.IsHopping;
                        Quaternion fix = Quaternion.Euler(0f, Mathf.DeltaAngle(rootYaw, _pinYaw), 0f);
                        _carrier.rotation = fix * _carrier.rotation;
                        // o nó gira em torno do pivô lógico (não da própria origem): pés ficam onde pousaram
                        Vector3 piv = p;
                        Vector3 basePos = (_carrier.parent != null ? _carrier.parent.TransformPoint(_baseLocalPos) : _baseLocalPos) + off;
                        _carrier.position = piv + fix * (basePos - piv);
                        return;
                    }
                    _carrier.localPosition = _baseLocalPos + (_carrier.parent != null ? _carrier.parent.InverseTransformVector(off) : off);
                    return;
                }
                _visual.position = world;
                _visual.localScale = new Vector3(1f / Mathf.Sqrt(sq), sq, 1f / Mathf.Sqrt(sq));
                _visual.localRotation = Quaternion.identity;
            }
            else
            {
                // voa: sempre acima do chão, bob lento, inclina para a velocidade (banking/pitch)
                Vector3 local = transform.InverseTransformDirection(_vel);
                float bob = 0.08f * _height * Mathf.Sin(_t * 2.1f);
                float lift = Mathf.Max(0f, MinHoverMeters - CurrentHoverAbove()) + bob;
                Quaternion tilt = Quaternion.Euler(Mathf.Clamp(local.z * 4f, -18f, 18f), 0f, Mathf.Clamp(-local.x * 6f, -25f, 25f));
                if (_carrier != null)
                {
                    _hoverLift = Mathf.Lerp(_hoverLift, lift, Mathf.Clamp01(dt * 6f));
                    _hoverTilt = Quaternion.Slerp(_hoverTilt, tilt, Mathf.Clamp01(dt * 5f));
                    Vector3 offW = Vector3.up * _hoverLift;
                    _carrier.localPosition = _baseLocalPos + (_carrier.parent != null ? _carrier.parent.InverseTransformVector(offW) : offW);
                    // inclinação no espaço do objeto lógico, aplicada sobre a rotação de base do nó do esqueleto
                    Quaternion baseW = (_carrier.parent != null ? _carrier.parent.rotation : Quaternion.identity) * _baseLocalRot;
                    Quaternion tiltW = transform.rotation * _hoverTilt * Quaternion.Inverse(transform.rotation);
                    _carrier.rotation = tiltW * baseW;
                    return;
                }
                _visual.localPosition = Vector3.Lerp(_visual.localPosition, new Vector3(0f, lift, 0f), Mathf.Clamp01(dt * 6f));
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
