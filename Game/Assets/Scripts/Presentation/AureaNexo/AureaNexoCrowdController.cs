using System;
using System.Collections.Generic;
using PlanetDiscover.Core.World;
using UnityEngine;

namespace PlanetDiscover.Presentation.AureaNexo
{
    /// <summary>
    /// Driver procedural leve e expressivo para os 17 ossos de cada cidadão alienígena de Áurea-Nexo:
    /// - Passada natural sem escorregar os pés (frequência proporcional à velocidade);
    /// - Pulo/corrida alegre exclusiva para crianças em <see cref="AureaNexoCitizenState.PlayJog"/>;
    /// - Respiração suave, transferência de peso e olhar curioso em <see cref="AureaNexoCitizenState.IdleLookAround"/>;
    /// - Conversa realista: quem fala gesticula com mãos/antebraços e inclina levemente o tronco;
    ///   quem ouve balança a cabeça e acompanha a altura real dos olhos do parceiro (adulto olha p/ baixo p/ criança, criança olha p/ cima!).
    /// </summary>
    public sealed class AureaNexoCitizenRigDriver
    {
        private struct BoneRef
        {
            public Transform Tr;
            public Quaternion RestLocalRot;
            public Quaternion RestOffsetFromRoot;
            public Quaternion RestOffsetInv;
            public Vector3 RestLocalPos;
            public bool Valid;
        }

        private readonly Transform _root;
        private readonly bool _isChild;
        private readonly float _phaseSeed;

        private BoneRef _hips, _spine, _chest, _neck, _head;
        private BoneRef _uArmL, _fArmL, _handL;
        private BoneRef _uArmR, _fArmR, _handR;
        private BoneRef _thighL, _shinL, _footL;
        private BoneRef _thighR, _shinR, _footR;

        private float _blendWalk;
        private float _blendJog;
        private float _blendTalk;
        private float _blendListen;
        private float _curHeadYaw;
        private float _curHeadPitch;

        public int ValidBoneCount { get; private set; }

        public AureaNexoCitizenRigDriver(Transform root, bool isChild, float phaseSeed)
        {
            _root = root;
            _isChild = isChild;
            _phaseSeed = phaseSeed;

            var byName = new Dictionary<string, Transform>(StringComparer.OrdinalIgnoreCase);
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t == null || string.IsNullOrEmpty(t.name)) continue;
                if (!byName.ContainsKey(t.name))
                    byName[t.name] = t;
            }

            Quaternion invRoot = Quaternion.Inverse(root.rotation);
            BoneRef Bind(string name)
            {
                if (!byName.TryGetValue(name, out var tr) || tr == null)
                    return default;
                ValidBoneCount++;
                Quaternion rel = invRoot * tr.rotation;
                return new BoneRef
                {
                    Tr = tr,
                    RestLocalRot = tr.localRotation,
                    RestOffsetFromRoot = rel,
                    RestOffsetInv = Quaternion.Inverse(rel),
                    RestLocalPos = tr.localPosition,
                    Valid = true
                };
            }

            _hips = Bind("Hips");
            _spine = Bind("Spine");
            _chest = Bind("Chest");
            _neck = Bind("Neck");
            _head = Bind("Head");
            _uArmL = Bind("UpperArm_L");
            _fArmL = Bind("Forearm_L");
            _handL = Bind("Hand_L");
            _uArmR = Bind("UpperArm_R");
            _fArmR = Bind("Forearm_R");
            _handR = Bind("Hand_R");
            _thighL = Bind("Thigh_L");
            _shinL = Bind("Shin_L");
            _footL = Bind("Foot_L");
            _thighR = Bind("Thigh_R");
            _shinR = Bind("Shin_R");
            _footR = Bind("Foot_R");
        }

        public void UpdatePose(AureaNexoCitizenAgent ag, float dt, float simTime)
        {
            if (_root == null || ValidBoneCount == 0 || ag == null) return;

            float tMove = Mathf.Clamp01(ag.Speed / Mathf.Max(0.4f, ag.BaseWalkSpeed));
            bool isJog = ag.State == AureaNexoCitizenState.PlayJog && ag.Speed > 1.35f;
            bool isConv = ag.State == AureaNexoCitizenState.Conversing;

            float targetWalk = (tMove > 0.08f && !isJog) ? tMove : 0f;
            float targetJog = isJog ? 1f : 0f;
            float targetTalk = (isConv && ag.IsSpeaking) ? 1f : 0f;
            float targetListen = (isConv && !ag.IsSpeaking) ? 1f : 0f;

            float blendSpd = Mathf.Clamp01(dt * 5.2f);
            _blendWalk = Mathf.Lerp(_blendWalk, targetWalk, blendSpd);
            _blendJog = Mathf.Lerp(_blendJog, targetJog, blendSpd);
            _blendTalk = Mathf.Lerp(_blendTalk, targetTalk, blendSpd);
            _blendListen = Mathf.Lerp(_blendListen, targetListen, blendSpd);

            float ph = ag.WalkCyclePhase;
            float breath = Mathf.Sin(simTime * (_isChild ? 2.6f : 1.95f) + _phaseSeed);
            float loco = Mathf.Clamp01(_blendWalk + _blendJog);

            // Quadril: leve oscilação vertical + balanço pélvico oposto ao passo
            float bobAmp = (_isChild ? 0.024f : 0.030f) * _blendWalk + (_isChild ? 0.052f : 0.045f) * _blendJog;
            float hipBob = Mathf.Abs(Mathf.Sin(ph)) * bobAmp;
            float hipSwayRoll = Mathf.Sin(ph) * (2.6f * _blendWalk + 3.2f * _blendJog)
                              + Mathf.Sin(simTime * 0.7f + _phaseSeed) * 1.4f * (1f - loco);
            float hipTwistYaw = Mathf.Sin(ph) * (4.5f * _blendWalk + 7.5f * _blendJog);

            if (_hips.Valid)
            {
                // Mantém altura relativa ao pai (usa espaço do pai para evitar pular se a escala mudar)
                Vector3 upLocal = _hips.Tr.parent != null
                    ? _hips.Tr.parent.InverseTransformDirection(_root.up)
                    : Vector3.up;
                _hips.Tr.localPosition = _hips.RestLocalPos + upLocal * hipBob;
                ApplyDelta(_hips, 0f, hipTwistYaw, hipSwayRoll);
            }

            // Pernas (em Unity: -X envia perna para FRENTE/+Z; +X envia joelho para TRÁS/-Z!)
            float stride = Mathf.Sin(ph);
            float strideCos = Mathf.Cos(ph);
            float legAmp = (_isChild ? 26f : 23f) * _blendWalk + (_isChild ? 38f : 34f) * _blendJog;
            float kneeSwingAmp = (_isChild ? 34f : 30f) * _blendWalk + (_isChild ? 56f : 48f) * _blendJog;

            float thighLPitch = -stride * legAmp;
            float thighRPitch = stride * legAmp;
            float kneeLPitch = Mathf.Max(0f, -strideCos * 0.75f + 0.25f) * kneeSwingAmp + (4f * loco);
            float kneeRPitch = Mathf.Max(0f, strideCos * 0.75f + 0.25f) * kneeSwingAmp + (4f * loco);
            float footLPitch = stride * 10f * loco - kneeLPitch * 0.28f;
            float footRPitch = -stride * 10f * loco - kneeRPitch * 0.28f;

            ApplyDelta(_thighL, thighLPitch, 0f, 0f);
            ApplyDelta(_shinL, kneeLPitch, 0f, 0f);
            ApplyDelta(_footL, footLPitch, 0f, 0f);

            ApplyDelta(_thighR, thighRPitch, 0f, 0f);
            ApplyDelta(_shinR, kneeRPitch, 0f, 0f);
            ApplyDelta(_footR, footRPitch, 0f, 0f);

            // Tronco: leve inclinação natural + contra-rotação dos ombros + respiração
            float talkLean = _blendTalk * (3.2f + Mathf.Sin(simTime * 2.2f + _phaseSeed) * 1.8f);
            float talkYaw = _blendTalk * Mathf.Sin(simTime * 1.35f + _phaseSeed) * 5.0f;
            float spinePitch = 2.0f * _blendWalk + 6.5f * _blendJog + talkLean + breath * 1.0f;
            float spineYaw = -hipTwistYaw * 0.65f + talkYaw * 0.5f;
            float chestPitch = 1.5f * loco + breath * 1.4f + talkLean * 0.5f;
            float chestYaw = -hipTwistYaw * 0.65f + talkYaw * 0.7f;

            ApplyDelta(_spine, spinePitch, spineYaw, -hipSwayRoll * 0.45f);
            ApplyDelta(_chest, chestPitch, chestYaw, -hipSwayRoll * 0.25f);

            // Braços: balanço oposto às pernas durante caminhada/corrida + gestos naturais durante conversa!
            // Respeita ArmSwingScale medido na geometria real para evitar qualquer estiramento em casacos colados.
            float armScale = Mathf.Clamp01(ag.Archetype.ArmSwingScale);
            float armWalkAmp = (22f * _blendWalk + 40f * _blendJog) * armScale;
            float uArmLPitch = stride * armWalkAmp;
            float uArmRPitch = -stride * armWalkAmp;
            float fArmLPitch = -(12f * _blendWalk + 38f * _blendJog + Mathf.Max(0f, -stride) * 14f * _blendWalk) * armScale;
            float fArmRPitch = -(12f * _blendWalk + 38f * _blendJog + Mathf.Max(0f, stride) * 14f * _blendWalk) * armScale;

            // Gestos de fala (assimétricos, alternando mão direita, esquerda e ambas!)
            float gA = Mathf.Sin(simTime * 2.65f + _phaseSeed * 1.3f);
            float gB = Mathf.Sin(simTime * 1.85f + _phaseSeed * 2.1f);
            float gR = Mathf.Clamp01(0.45f + 0.55f * gA);
            float gL = Mathf.Clamp01(0.35f + 0.55f * Mathf.Sin(simTime * 2.1f + _phaseSeed * 0.7f + 1.8f));

            uArmRPitch += (_blendTalk * (-26f - 18f * gR) + _blendListen * (-8f + 4f * breath)) * armScale;
            fArmRPitch += (_blendTalk * (-42f - 24f * gR) + _blendListen * (-16f)) * armScale;
            float uArmRRoll = (_blendTalk * (8f + 8f * gB) - 3f * loco) * armScale;
            float uArmRYaw = (_blendTalk * (-10f - 12f * gA)) * armScale;

            uArmLPitch += (_blendTalk * (-14f - 22f * gL) + _blendListen * (-6f - 3f * breath)) * armScale;
            fArmLPitch += (_blendTalk * (-26f - 28f * gL) + _blendListen * (-14f)) * armScale;
            float uArmLRoll = (_blendTalk * (-7f - 6f * gB) + 3f * loco) * armScale;
            float uArmLYaw = (_blendTalk * (8f + 10f * gA)) * armScale;

            float restDrop = ag.Archetype.ArmRestDropDeg;
            ApplyDelta(_uArmL, uArmLPitch, uArmLYaw, restDrop + uArmLRoll);
            ApplyDelta(_fArmL, fArmLPitch, _blendTalk * 12f * gL * armScale, 0f);
            ApplyDelta(_handL, _blendTalk * (-10f * gA) * armScale, _blendTalk * 14f * gL * armScale, 0f);

            ApplyDelta(_uArmR, uArmRPitch, uArmRYaw, -restDrop + uArmRRoll);
            ApplyDelta(_fArmR, fArmRPitch, _blendTalk * -12f * gR * armScale, 0f);
            ApplyDelta(_handR, _blendTalk * (-10f * gA) * armScale, _blendTalk * -14f * gR * armScale, 0f);

            // Cabeça & Pescoço: acompanhamento real do olhar (parceiro de conversa ou herói) + acenos naturais!
            float targetYaw = 0f;
            float targetPitch = 0f;
            if (ag.LookAtWeight > 0.02f)
            {
                Vector3 headWorld = _head.Valid ? _head.Tr.position : (_root.position + Vector3.up * ag.EyeHeightMeters);
                Vector3 toTarget = new Vector3(ag.LookAtWorldX, ag.LookAtWorldY, ag.LookAtWorldZ) - headWorld;
                if (toTarget.sqrMagnitude > 0.04f)
                {
                    Vector3 localDir = _root.InverseTransformDirection(toTarget.normalized);
                    float rawYaw = Mathf.Atan2(localDir.x, localDir.z) * Mathf.Rad2Deg;
                    float rawPitch = -Mathf.Asin(Mathf.Clamp(localDir.y, -0.8f, 0.8f)) * Mathf.Rad2Deg;
                    targetYaw = Mathf.Clamp(rawYaw, -55f, 55f) * ag.LookAtWeight;
                    targetPitch = Mathf.Clamp(rawPitch, -28f, 28f) * ag.LookAtWeight;
                }
            }
            else if (ag.State == AureaNexoCitizenState.IdleLookAround)
            {
                targetYaw = ag.IdleScanAngleDeg;
                targetPitch = Mathf.Sin(simTime * 0.45f + _phaseSeed) * 5f;
            }

            // Aceno sutil de quem ouve e leve ritmo de quem fala
            float nod = _blendListen * (Mathf.Max(0f, Mathf.Sin(simTime * 3.1f + _phaseSeed)) * 6.5f)
                      + _blendTalk * (Mathf.Sin(simTime * 3.8f + _phaseSeed * 1.4f) * 3.5f);
            float headTilt = _blendListen * Mathf.Sin(simTime * 0.9f + _phaseSeed) * 5.0f
                           + _blendTalk * Mathf.Cos(simTime * 1.4f + _phaseSeed) * 3.5f;

            _curHeadYaw = Mathf.Lerp(_curHeadYaw, targetYaw, Mathf.Clamp01(dt * 4.5f));
            _curHeadPitch = Mathf.Lerp(_curHeadPitch, targetPitch + nod, Mathf.Clamp01(dt * 4.5f));

            ApplyDelta(_neck, _curHeadPitch * 0.38f, _curHeadYaw * 0.38f, headTilt * 0.35f);
            ApplyDelta(_head, _curHeadPitch * 0.62f, _curHeadYaw * 0.62f, headTilt * 0.65f);
        }

        private void ApplyDelta(BoneRef b, float rootPitchDeg, float rootYawDeg, float rootRollDeg)
        {
            if (!b.Valid) return;
            Quaternion rootDelta = Quaternion.Euler(rootPitchDeg, rootYawDeg, rootRollDeg);
            Quaternion localDelta = b.RestOffsetInv * rootDelta * b.RestOffsetFromRoot;
            b.Tr.localRotation = b.RestLocalRot * localDelta;
        }
    }

    /// <summary>
    /// Controlador de multidão viva de <b>Áurea-Nexo</b>:
    /// instancia os 9 modelos 3D PBR únicos (5 crianças alienígenas + 4 cidadãs alienígenas) distribuídos
    /// organicamente por todos os distritos da cidade, dirigidos por <see cref="AureaNexoCrowdRules"/>.
    /// Zero prompts [F] (não interfere no InteractableVisualGuard nem polui o HUD).
    /// </summary>
    public sealed class AureaNexoCrowdController : MonoBehaviour
    {
        private sealed class CitizenRuntimeView
        {
            public AureaNexoCitizenAgent Agent;
            public Transform Root;
            public AureaNexoCitizenRigDriver RigDriver;
            public float FarUpdateAccum;
        }

        private readonly List<AureaNexoCrowdWaypoint> _nodes = AureaNexoCrowdRules.BuildWaypointGraph();
        private readonly List<AureaNexoCitizenAgent> _agents = new List<AureaNexoCitizenAgent>();
        private readonly List<CitizenRuntimeView> _views = new List<CitizenRuntimeView>();
        private readonly List<Transform> _bodyTransforms = new List<Transform>();

        private float _simTime;
        private bool _initialized;

        public IReadOnlyList<Transform> BodyTransforms => _bodyTransforms;
        public int CitizenCount => _views.Count;

        public void Initialize(AureaNexoAssetSlotLoader loader)
        {
            if (_initialized) return;
            _initialized = true;

            _agents.Clear();
            _views.Clear();
            _bodyTransforms.Clear();

            var loadedPrefabs = new Dictionary<string, GameObject>(StringComparer.OrdinalIgnoreCase);
            foreach (var arch in AureaNexoCrowdRules.Archetypes)
            {
                if (!loadedPrefabs.ContainsKey(arch.AssetFileName))
                    loadedPrefabs[arch.AssetFileName] = Resources.Load<GameObject>(arch.ResourcePath);
            }

            var spawned = AureaNexoCrowdRules.CreateAgents();
            int realCount = 0;

            for (int i = 0; i < spawned.Count; i++)
            {
                var ag = spawned[i];
                loadedPrefabs.TryGetValue(ag.Archetype.AssetFileName, out var prefab);
                if (prefab == null)
                {
                    Debug.LogWarning($"[AureaNexoCrowd] Prefab 3D ausente em Resources: {ag.Archetype.ResourcePath}");
                    continue;
                }

                var citizenRoot = new GameObject(ag.Spec.CitizenId);
                citizenRoot.transform.SetParent(transform, false);
                citizenRoot.transform.position = new Vector3(ag.X, ag.Y, ag.Z);
                citizenRoot.transform.rotation = Quaternion.Euler(0f, ag.YawDeg, 0f);
                citizenRoot.transform.localScale = Vector3.one * ag.Spec.ScaleJitter;

                var model = Instantiate(prefab, citizenRoot.transform);
                model.name = ag.Archetype.AssetFileName;
                model.transform.localPosition = Vector3.zero;
                model.transform.localRotation = Quaternion.identity;
                model.transform.localScale = Vector3.one;

                if (loader != null)
                    loader.ApplyAssetMaterials(model, ag.Archetype.AssetFileName);

                // Mantém sombra suave realista sem poluir batching estático
                foreach (var r in model.GetComponentsInChildren<Renderer>(true))
                {
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                    r.receiveShadows = true;
                }

                var rigDriver = new AureaNexoCitizenRigDriver(citizenRoot.transform, ag.Archetype.IsChild, ag.Spec.PhaseSeed);
                // Posiciona imediatamente em uma pose natural (evita A-pose no frame 0)
                rigDriver.UpdatePose(ag, 0.05f, ag.Spec.PhaseSeed);

                _agents.Add(ag);
                _views.Add(new CitizenRuntimeView
                {
                    Agent = ag,
                    Root = citizenRoot.transform,
                    RigDriver = rigDriver
                });
                _bodyTransforms.Add(citizenRoot.transform);
                realCount++;
            }

            Debug.Log($"[AureaNexoCrowd] {realCount} cidadãos vivos ativos (9 arquétipos únicos: 5 crianças + 4 cidadãs alienígenas) em todos os distritos.");
        }

        public void SetCrowdVisible(bool visible)
        {
            if (gameObject.activeSelf != visible)
                gameObject.SetActive(visible);
        }

        public void TickCrowd(float dt, Transform heroActor, Camera mainCamera)
        {
            if (!_initialized || !gameObject.activeInHierarchy || _views.Count == 0) return;
            dt = Mathf.Min(0.05f, Mathf.Max(0f, dt));
            _simTime += dt;

            bool hasHero = heroActor != null && heroActor.gameObject.activeInHierarchy;
            Vector3 hp = hasHero ? heroActor.position : Vector3.zero;
            AureaNexoCrowdRules.StepSimulation(_agents, _nodes, dt, _simTime, hasHero, hp.x, hp.y, hp.z);

            Vector3 camPos = mainCamera != null ? mainCamera.transform.position : hp;
            const float NearRigDistSq = 78f * 78f;

            for (int i = 0; i < _views.Count; i++)
            {
                var v = _views[i];
                if (v.Root == null) continue;
                var ag = v.Agent;
                Vector3 pos = new Vector3(ag.X, ag.Y, ag.Z);
                v.Root.position = pos;
                v.Root.rotation = Quaternion.Euler(0f, ag.YawDeg, 0f);

                float distSq = (pos - camPos).sqrMagnitude;
                if (distSq <= NearRigDistSq)
                {
                    v.FarUpdateAccum = 0f;
                    v.RigDriver.UpdatePose(ag, dt, _simTime);
                }
                else
                {
                    v.FarUpdateAccum += dt;
                    if (v.FarUpdateAccum >= 0.16f)
                    {
                        v.RigDriver.UpdatePose(ag, v.FarUpdateAccum, _simTime);
                        v.FarUpdateAccum = 0f;
                    }
                }
            }
        }
    }
}
