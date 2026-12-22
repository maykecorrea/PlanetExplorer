using System.Collections.Generic;
using PlanetDiscover.Core.Monsters;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Rig procedural de pernas para quadrúpedes cujo FBX veio SEM esqueleto (ex.: Besta da Crosta / Lobo de Magma).
    /// Em tempo de execução:
    /// 1) acha as 4 pernas na malha (vértices baixos agrupados em 4 quadrantes, k-means no plano XZ);
    /// 2) troca o MeshRenderer por um SkinnedMeshRenderer com 1 osso de corpo + 1 osso por perna (pivô no quadril,
    ///    peso 1 no pé → 0 na coxa/ombro, cauda e cabeça ficam no corpo);
    /// 3) a cada quadro o <see cref="QuadrupedFootPlanner"/> decide onde cada pé pisa (trote diagonal, pé TRAVADO no
    ///    chão enquanto apoiado, passos de ré/lado, passos ao virar no lugar) e um IK de 1 osso + extensão leva o pé
    ///    até o alvo, com raycast para o chão irregular (foot IK).
    /// Resultado: o bicho anda de verdade em qualquer direção — nunca desliza com as patas paradas.
    /// </summary>
    public sealed class ProceduralQuadrupedRig : MonoBehaviour
    {
        public const int LegCount = QuadrupedFootPlanner.LegCount;
        public const int MaxLegs = QuadrupedFootPlanner.MaxLegs;
        private int _n = LegCount;
        /// <summary>Pernas deste rig (4 no lobo/besta; 2 nos bípedes; até 8).</summary>
        public int Legs => _n;
        private const float LowBandFrac = 0.22f;      // vértices abaixo disso (fração da altura) = pés/canelas
        private const float FullWeightFrac = 0.28f;   // até aqui peso 1 na perna
        private const float ZeroWeightFrac = 0.52f;   // daqui para cima peso 0 (corpo)
        private const float HipFrac = 0.48f;          // pivô do quadril/ombro
        private const float MaxLegSwingDeg = 58f;
        private const float GroundProbeFrac = 0.40f;  // foot IK: desvio máximo do chão sob o pé (fração da perna)

        public bool Active { get; private set; }
        public float LegLengthWorld { get; private set; }
        public QuadrupedFootPlanner Planner { get; private set; }
        public SkinnedMeshRenderer Skin { get; private set; }
        /// <summary>Velocidade máxima de um pé APOIADO no último segundo (m/s) — diagnóstico de foot sliding.</summary>
        public float MaxPlantedFootSpeedRecent { get; private set; }
        public float GaitBob => Active && Planner != null ? Planner.GaitBob : 0f;

        private Transform _wrapper;
        private Transform _meshT;
        private readonly Transform[] _legBones = new Transform[MaxLegs];
        private readonly Vector3[] _hipLocal = new Vector3[MaxLegs];      // no espaço da malha
        private readonly Vector3[] _footRestLocal = new Vector3[MaxLegs]; // no espaço da malha
        private readonly GaitVec[] _homes = new GaitVec[MaxLegs];
        private readonly Vector3[] _prevFoot = new Vector3[MaxLegs];
        private readonly bool[] _prevPlanted = new bool[MaxLegs];
        /// <summary>Guinada (mundo) de cada pata: fica fixa apoiada (o corpo gira por cima, a pata não "torce"
        /// no chão), e no balanço alcança a guinada do corpo até pousar.</summary>
        private readonly float[] _footYaw = new float[MaxLegs];
        private float _footYOffsetFromWrapper;
        private float _diagTimer;
        private bool _needReset = true;
        private Vector3 _lastRootPos; private bool _rootSeen;
        private bool _boundsExpanded;
        private Transform _bodyBone;
        private float _crouch;
        // ---- rig de verdade (FBX com esqueleto: Leg_{FL,FR,BL,BR}_{Upper,Lower,Foot} + Pelvis) ----
        private bool _real;
        private readonly Transform[] _lower = new Transform[MaxLegs];
        private readonly Transform[] _footBone = new Transform[MaxLegs];
        private readonly float[] _ankleH = new float[MaxLegs];
        private Animation _clipPlayer;
        public bool IsSkeletal => _real;
        public const float SkeletalTwistStepDeg = 30f;
        public readonly float[] LastTwist = new float[MaxLegs], LastIkError = new float[MaxLegs];
        private readonly Quaternion[] _footClipRot = new Quaternion[MaxLegs], _footRestYawRel = new Quaternion[MaxLegs];
        public const float SkeletalRunCrouchFrac = 0.30f;
        /// <summary>Besta (rig do Blender, round 3): o clip Run já vem baixo; com 0,30 em Play (onde a pelve abaixa de
        /// verdade) a cabeça caía 43% e o peito raspava no chão.</summary>
        public const float BestaRunCrouchFrac = 0.12f;
        private readonly Quaternion[] _footRestRel = new Quaternion[MaxLegs];
        private float _reachDrop, _reachHold;
        /// <summary>Teto do abaixar por alcance (fração da perna) por cima do abaixar de corrida.</summary>
        public const float ReachDropMaxFrac = 0.18f;
        private Vector3 _pelvisSetLocal = new Vector3(float.NaN, 0f, 0f), _pelvisPreLocal; // espaço do pai da pelve (a raiz anda/gira)
        public static readonly string[] SkeletonLegPrefix = { "Leg_FL", "Leg_FR", "Leg_BL", "Leg_BR" };
        private readonly RaycastHit[] _hits = new RaycastHit[8];

        public Vector3 FootWorld(int leg) => Planner != null ? ToV(Planner.Foot(leg)) : Vector3.zero;
        public bool IsFootPlanted(int leg) => Planner != null && !Planner.IsSwinging(leg);
        public Transform LegBone(int leg) => _legBones[leg];
        public Transform LowerBone(int leg) => _lower[leg];
        public Transform FootBone(int leg) => _footBone[leg];

        /// <summary>Cria o rig se a malha estática tiver 4 pernas reconhecíveis. Retorna null (sem mudar nada) se não.</summary>
        public static ProceduralQuadrupedRig TryBuild(Transform wrapper, Transform body, string resourcesFallbackPath = null)
        {
            if (wrapper == null || body == null) return null;
            var existing = wrapper.GetComponent<ProceduralQuadrupedRig>();
            if (existing != null) return existing;
            if (body.GetComponentInChildren<SkinnedMeshRenderer>(true) != null)
            {
                // já tem rig de verdade: usa os ossos das pernas dele (IK de 2 ossos + pisadas travadas)
                var skel = wrapper.gameObject.AddComponent<ProceduralQuadrupedRig>();
                if (!skel.BuildFromSkeleton(wrapper, body))
                {
                    if (Application.isPlaying) Destroy(skel); else DestroyImmediate(skel);
                    return null;
                }
                return skel;
            }

            MeshFilter best = null;
            foreach (var mf in body.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf == null || mf.sharedMesh == null || mf.GetComponent<MeshRenderer>() == null) continue;
                if (best == null || mf.sharedMesh.vertexCount > best.sharedMesh.vertexCount) best = mf;
            }
            if (best == null) return null;
            Mesh src = best.sharedMesh;
            // Static batching troca a malha por "Combined Mesh": usa a original de Resources
            if ((!src.isReadable || src.name.StartsWith("Combined Mesh")) && !string.IsNullOrEmpty(resourcesFallbackPath))
            {
                var prefab = Resources.Load<GameObject>(resourcesFallbackPath);
                var pmf = prefab != null ? prefab.GetComponentInChildren<MeshFilter>(true) : null;
                if (pmf != null && pmf.sharedMesh != null) src = pmf.sharedMesh;
            }
            if (!src.isReadable)
            {
                Debug.LogWarning($"[ProceduralQuadrupedRig] Malha '{src.name}' sem Read/Write: pernas procedurais desligadas (marque isReadable no .fbx.meta).");
                return null;
            }

            var rig = wrapper.gameObject.AddComponent<ProceduralQuadrupedRig>();
            if (!rig.Build(wrapper, best, src))
            {
                if (Application.isPlaying) Destroy(rig); else DestroyImmediate(rig);
                return null;
            }
            return rig;
        }

        private bool Build(Transform wrapper, MeshFilter mf, Mesh src)
        {
            _wrapper = wrapper;
            _meshT = mf.transform;
            Vector3[] verts = src.vertices;
            int n = verts.Length;
            if (n < 64) return false;

            Matrix4x4 wrapFromMesh = wrapper.worldToLocalMatrix * _meshT.localToWorldMatrix;
            Matrix4x4 meshFromWrap = wrapFromMesh.inverse;
            var w = new Vector3[n];
            float minY = float.MaxValue, maxY = float.MinValue;
            for (int i = 0; i < n; i++)
            {
                w[i] = wrapFromMesh.MultiplyPoint3x4(verts[i]);
                if (w[i].y < minY) minY = w[i].y;
                if (w[i].y > maxY) maxY = w[i].y;
            }
            float h = maxY - minY;
            if (h < 1e-4f) return false;

            // --- 4 aglomerados no plano XZ com os vértices baixos ---
            var low = new List<int>();
            for (int i = 0; i < n; i++) if (w[i].y < minY + LowBandFrac * h) low.Add(i);
            if (low.Count < 16) return false;
            var zs = new List<float>(low.Count);
            foreach (int i in low) zs.Add(w[i].z);
            zs.Sort();
            float zMed = zs[zs.Count / 2];
            float fxSum = 0, bxSum = 0; int fc = 0, bc = 0;
            foreach (int i in low) { if (w[i].z >= zMed) { fxSum += w[i].x; fc++; } else { bxSum += w[i].x; bc++; } }
            float fxMean = fc > 0 ? fxSum / fc : 0f, bxMean = bc > 0 ? bxSum / bc : 0f;
            // pernas: 0 = dianteira esq., 1 = dianteira dir., 2 = traseira esq., 3 = traseira dir.
            var center = new Vector2[LegCount];
            var cnt = new int[LegCount];
            var label = new int[low.Count];
            for (int k = 0; k < low.Count; k++)
            {
                Vector3 p = w[low[k]];
                bool front = p.z >= zMed;
                bool right = p.x >= (front ? fxMean : bxMean);
                label[k] = (front ? 0 : 2) + (right ? 1 : 0);
            }
            for (int iter = 0; iter < 7; iter++)
            {
                for (int c = 0; c < LegCount; c++) { center[c] = Vector2.zero; cnt[c] = 0; }
                for (int k = 0; k < low.Count; k++) { Vector3 p = w[low[k]]; center[label[k]] += new Vector2(p.x, p.z); cnt[label[k]]++; }
                for (int c = 0; c < LegCount; c++)
                {
                    if (cnt[c] < 4) return false; // não tem 4 pernas separadas
                    center[c] /= cnt[c];
                }
                if (iter == 6) break;
                for (int k = 0; k < low.Count; k++)
                {
                    Vector3 p = w[low[k]];
                    var q = new Vector2(p.x, p.z);
                    int bestC = 0; float bd = float.MaxValue;
                    for (int c = 0; c < LegCount; c++) { float d = (q - center[c]).sqrMagnitude; if (d < bd) { bd = d; bestC = c; } }
                    label[k] = bestC;
                }
            }
            // reetiqueta pela posição final (frente = z maior, direita = x maior) para os pares diagonais
            int[] order = { 0, 1, 2, 3 };
            System.Array.Sort(order, (a, b) => center[b].y.CompareTo(center[a].y)); // z desc
            int fl = center[order[0]].x <= center[order[1]].x ? order[0] : order[1];
            int fr = fl == order[0] ? order[1] : order[0];
            int bl = center[order[2]].x <= center[order[3]].x ? order[2] : order[3];
            int br = bl == order[2] ? order[3] : order[2];
            int[] remap = new int[LegCount];
            remap[fl] = 0; remap[fr] = 1; remap[bl] = 2; remap[br] = 3;
            var c2 = new Vector2[LegCount];
            for (int c = 0; c < LegCount; c++) c2[remap[c]] = center[c];
            center = c2;
            var radius = new float[LegCount];
            var rms = new float[LegCount]; var rc = new int[LegCount];
            for (int k = 0; k < low.Count; k++)
            {
                int c = remap[label[k]];
                Vector3 p = w[low[k]];
                rms[c] += (new Vector2(p.x, p.z) - center[c]).sqrMagnitude; rc[c]++;
            }
            for (int c = 0; c < LegCount; c++) radius[c] = Mathf.Max(0.06f * h, 2.2f * Mathf.Sqrt(rms[c] / Mathf.Max(1, rc[c])));
            // pernas sobrepostas (malha que não é quadrúpede) → desiste
            if (Vector2.Distance(center[0], center[1]) < 0.5f * (radius[0] + radius[1]) ||
                Vector2.Distance(center[0], center[2]) < 0.5f * (radius[0] + radius[2])) return false;

            // --- pesos ---
            var bw = new BoneWeight[n];
            for (int i = 0; i < n; i++)
            {
                Vector3 p = w[i];
                float yr = (p.y - minY) / h;
                float wt = 0f; int leg = 0;
                if (yr < ZeroWeightFrac)
                {
                    var q = new Vector2(p.x, p.z);
                    float bd = float.MaxValue;
                    for (int c = 0; c < LegCount; c++) { float d = (q - center[c]).magnitude; if (d < bd) { bd = d; leg = c; } }
                    float ry = radius[leg] * (1f + 1.2f * yr);
                    float wv = 1f - SmoothStep(FullWeightFrac, ZeroWeightFrac, yr);
                    float wh = 1f - SmoothStep(0.7f * ry, ry, bd);
                    wt = Mathf.Clamp01(wv * wh);
                }
                if (wt >= 0.5f)
                    bw[i] = new BoneWeight { boneIndex0 = leg + 1, weight0 = wt, boneIndex1 = 0, weight1 = 1f - wt };
                else
                    bw[i] = new BoneWeight { boneIndex0 = 0, weight0 = 1f - wt, boneIndex1 = leg + 1, weight1 = wt };
            }

            // --- ossos ---
            var bones = new Transform[LegCount + 1];
            var bodyBone = new GameObject("AutoRig_Body").transform;
            bodyBone.SetParent(_meshT, false);
            bones[0] = bodyBone;
            _bodyBone = bodyBone;
            string[] names = { "AutoRig_Leg_FL", "AutoRig_Leg_FR", "AutoRig_Leg_HL", "AutoRig_Leg_HR" };
            for (int c = 0; c < LegCount; c++)
            {
                Vector3 hipW = new Vector3(center[c].x, minY + HipFrac * h, center[c].y);
                Vector3 footW = new Vector3(center[c].x, minY, center[c].y);
                _hipLocal[c] = meshFromWrap.MultiplyPoint3x4(hipW);
                _footRestLocal[c] = meshFromWrap.MultiplyPoint3x4(footW);
                var b = new GameObject(names[c]).transform;
                b.SetParent(_meshT, false);
                b.localPosition = _hipLocal[c];
                b.localRotation = Quaternion.identity;
                b.localScale = Vector3.one;
                _legBones[c] = b;
                bones[c + 1] = b;
            }
            var bind = new Matrix4x4[bones.Length];
            for (int i = 0; i < bones.Length; i++) bind[i] = bones[i].worldToLocalMatrix * _meshT.localToWorldMatrix;

            Mesh m = Instantiate(src);
            m.name = src.name + "_autoRig";
            m.boneWeights = bw;
            m.bindposes = bind;

            var mr = mf.GetComponent<MeshRenderer>();
            Material[] mats = mr.sharedMaterials;
            var shadows = mr.shadowCastingMode;
            bool receive = mr.receiveShadows;
            GameObject go = mf.gameObject;
            DestroyImmediate(mr);
            DestroyImmediate(mf);
            var smr = go.AddComponent<SkinnedMeshRenderer>();
            smr.sharedMesh = m;
            smr.bones = bones;
            smr.rootBone = _meshT;
            smr.sharedMaterials = mats;
            smr.shadowCastingMode = shadows;
            smr.receiveShadows = receive;
            smr.quality = SkinQuality.Bone2;
            smr.updateWhenOffscreen = false;
            // Bounds EXATOS na criação (o spawn mede o bicho logo depois: pé/colisor/barra não podem mudar);
            // a folga para as patas balançando entra no primeiro Tick, só para os lados e para cima.
            smr.localBounds = m.bounds;
            _boundsExpanded = false;
            Skin = smr;

            float scaleY = Mathf.Abs(wrapper.lossyScale.y);
            LegLengthWorld = Mathf.Max(0.05f, HipFrac * h * scaleY);
            _footYOffsetFromWrapper = minY * scaleY;
            Planner = new QuadrupedFootPlanner(LegLengthWorld);
            Active = true;
            _needReset = true;
            return true;
        }

        /// <summary>
        /// Avança pisadas + IK. Chamar DEPOIS de aplicar a pose do corpo (sobe/desce, inclinação) no quadro.
        /// bodyVelocity = velocidade real do corpo no mundo (m/s). disabled = morto/congelado → pernas em repouso.
        /// </summary>
        public void Tick(float dt, Vector3 bodyVelocity, bool disabled)
        {
            if (!Active || _meshT == null) return;
            if (disabled && _real) { _crouch = 0f; _needReset = true; return; } // morto: o clip/pose do corpo manda
            if (disabled)
            {
                for (int c = 0; c < _n; c++)
                {
                    if (_legBones[c] == null) continue;
                    _legBones[c].localPosition = _hipLocal[c];
                    _legBones[c].localRotation = Quaternion.identity;
                }
                if (_bodyBone != null) { _bodyBone.localPosition = Vector3.zero; _bodyBone.localRotation = Quaternion.identity; }
                _crouch = 0f;
                _needReset = true;
                return;
            }
            if (dt <= 0f) return;
            if (!_boundsExpanded && Skin != null && Skin.sharedMesh != null)
            {
                Bounds b = Skin.sharedMesh.bounds;
                Vector3 pad = new Vector3(b.size.x * 0.35f, b.size.y * 0.15f, b.size.z * 0.35f);
                b.SetMinMax(new Vector3(b.min.x - pad.x, b.min.y, b.min.z - pad.z), b.max + pad);
                Skin.localBounds = b;
                _boundsExpanded = true;
            }

            // abaixa o corpo em movimento (pernas com folga para alcançar à frente/atrás sem esticar)
            // velocidade das casas conta (virar no lugar com o pivô longe do corpo = os quadris andam em círculo)
            float moveSpeed = Mathf.Max(new Vector2(bodyVelocity.x, bodyVelocity.z).magnitude, Planner != null ? Planner.HomeSpeedMax : 0f);
            float move01 = Mathf.Clamp01(moveSpeed / 2f);
            // rig do Blender: pernas quase esticadas na pose de bind (alcance horizontal ~0,35 da perna) — abaixa mais o corpo
            // na corrida para a passada caber no alcance sem o pé ser arrastado
            float crouchFrac = _real ? Mathf.Max(QuadrupedFootPlanner.CrouchFrac, _runCrouchFrac * Mathf.Clamp01(moveSpeed / 3.5f)) : QuadrupedFootPlanner.CrouchFrac;
            _crouch = Mathf.MoveTowards(_crouch, crouchFrac * LegLengthWorld * move01, LegLengthWorld * dt);
            if (_real)
            {
                // abaixa a pelve (o guarda no espaço local não deixa acumular mesmo se o clip não reescrever a pelve, então não
                // precisa mais exigir Animation.isPlaying — que fica false com o clip amostrado à mão nas capturas de editor)
                // + "abaixar por alcance": se no quadro anterior alguma perna não alcançou o alvo (erro do IK), o corpo desce
                // esse tanto rápido e volta devagar — o pouso fecha em qualquer fase do quique do clip Run, sem agachar sempre
                // round 7: também sem clip (Colosso Subterrâneo: malha estática com rig) — o guarda local acima desfaz o
                // abaixamento anterior, então não acumula; sem isso a perna esticada da pose de bind não alcança passo nenhum
                if (_bodyBone != null)
                {
                    // se o clip não reescreveu a pelve desde o último quadro (pausado/sem avaliação), desfaz o abaixamento
                    // anterior antes de aplicar o novo, senão ele acumula e a bacia afunda
                    // comparado no espaço LOCAL: em mundo a raiz andando/girando mudava a posição e o abaixamento
                    // acumulava a cada quadro (em Play a besta afundava até deitar na corrida)
                    if ((_bodyBone.localPosition - _pelvisSetLocal).sqrMagnitude < 1e-10f) _bodyBone.localPosition = _pelvisPreLocal;
                    _pelvisPreLocal = _bodyBone.localPosition;
                    float need = 0f;
                    for (int c = 0; c < _n; c++) need = Mathf.Max(need, LastIkError[c]);
                    float want = Mathf.Min(_reachDrop + need * 1.25f, ReachDropMaxFrac * LegLengthWorld);
                    // segura 0,6 s sem erro antes de subir (sem "bombear" a cada passada)
                    _reachHold = need > 0.004f ? 0.6f : Mathf.Max(0f, _reachHold - dt);
                    if (want > _reachDrop + 1e-4f && need > 0.004f) _reachDrop = Mathf.MoveTowards(_reachDrop, want, LegLengthWorld * 6f * dt);
                    else if (_reachHold <= 0f) _reachDrop = Mathf.MoveTowards(_reachDrop, 0f, LegLengthWorld * 0.35f * dt);
                    _bodyBone.position -= Vector3.up * (_crouch + _reachDrop);
                    _pelvisSetLocal = _bodyBone.localPosition;
                }
            }
            else if (_bodyBone != null) _bodyBone.position = _meshT.position - Vector3.up * _crouch;
            for (int c = 0; c < _n; c++)
            {
                Vector3 hipW = _meshT.TransformPoint(_hipLocal[c]);
                _homes[c] = new GaitVec(hipW.x, SampleGround(hipW), hipW.z);
            }
            float bodyYaw = BodyYaw();
            // teleporte = a RAIZ (wrapper) pulou; o recuo de golpe só mexe o corpo (casas) e não replanta as 4 patas
            Vector3 rootP = transform.position;
            if (_rootSeen) { Vector3 rd = rootP - _lastRootPos; rd.y = 0f; if (rd.magnitude / dt > QuadrupedFootPlanner.TeleportSpeed) _needReset = true; }
            _lastRootPos = rootP; _rootSeen = true;
            Planner.TeleportFromHomes = false;
            if (_needReset) { Planner.Reset(_homes); _needReset = false; for (int c = 0; c < _n; c++) { _prevFoot[c] = ToV(_homes[c]); _prevPlanted[c] = true; _footYaw[c] = bodyYaw; } }
            else Planner.Step(dt, _homes, new GaitVec(bodyVelocity.x, 0f, bodyVelocity.z));

            _diagTimer += dt;
            if (_diagTimer > 1f) { _diagTimer = 0f; MaxPlantedFootSpeedRecent = 0f; }
            for (int c = 0; c < _n; c++)
            {
                Vector3 target = ToV(Planner.Foot(c));
                bool planted = !Planner.IsSwinging(c);
                bool landed = planted && !_prevPlanted[c];
                if (planted && _prevPlanted[c])
                {
                    Vector3 d = target - _prevFoot[c]; d.y = 0f;
                    MaxPlantedFootSpeedRecent = Mathf.Max(MaxPlantedFootSpeedRecent, d.magnitude / dt);
                }
                _prevFoot[c] = target;
                _prevPlanted[c] = planted;
                if (!planted)
                {
                    // no ar a pata gira até a guinada do corpo; pousa alinhada
                    float p = Planner.SwingProgress(c);
                    float rem = Mathf.DeltaAngle(_footYaw[c], bodyYaw);
                    _footYaw[c] += rem * Mathf.Clamp01(p >= 0.999f ? 1f : dt / Mathf.Max(dt, (1f - p) * 0.3f));
                }
                if (_real) { RestoreUnanimatedChain(c); SolveLegReal(c, target); } else SolveLeg(c, target);
                float rawTwist = Mathf.DeltaAngle(bodyYaw, _footYaw[c]);
                float twist = Mathf.Clamp(rawTwist, -60f, 60f);
                LastTwist[c] = rawTwist;
                // pata plantada torcida além do limite: passo procedural (não deixa a perna torcer/arrastar)
                if (_real && planted && Mathf.Abs(rawTwist) > SkeletalTwistStepDeg) Planner.RequestStep(c);
                if (Mathf.Abs(twist) > 0.01f && _legBones[c] != null)
                {
                    // gira a perna em torno do eixo quadril→pé: o pé fica no alvo e a sola mantém a guinada do mundo
                    Vector3 hipW = _legBones[c].position;
                    // eixo pé→quadril (para cima): mesmo sentido de giro de AngleAxis(·, up). No rig do Blender o eixo passa
                    // pelo TORNOZELO resolvido (girar em torno da sola deslocava o tornozelo ~4 cm a 30° e a pata escorregava)
                    Vector3 axis = hipW - (_real && _footBone[c] != null ? _footBone[c].position : target);
                    if (axis.sqrMagnitude > 1e-6f) _legBones[c].rotation = Quaternion.AngleAxis(twist, axis.normalized) * _legBones[c].rotation;
                }
                if (_real)
                {
                    // pin de pata (como o lobo procedural): a plantada fica na guinada do mundo em que pousou, exata,
                    // independente da torção aproximada da perna acima
                    Quaternion flat = Quaternion.Euler(0f, _footYaw[c], 0f) * _footRestYawRel[c];
                    float air = Planner.IsSwinging(c) ? Mathf.Sin(Mathf.PI * Mathf.Clamp01(Planner.SwingProgress(c))) : 0f;
                    _footBone[c].rotation = Quaternion.Slerp(flat, _footClipRot[c], air);
                    // dedos/garras abaixo do pé (rigs do pack 2): apoiados ficam na pose de bind (o clip não varre a sola no chão)
                    var toes = _toes[c];
                    if (toes != null) for (int k = 0; k < toes.Count; k++) toes[k].t.localRotation = Quaternion.Slerp(toes[k].q, toes[k].t.localRotation, air);
                    if (_follow[c] != null) foreach (var f in _follow[c]) f.t.SetPositionAndRotation(_footBone[c].TransformPoint(f.p), _footBone[c].rotation * f.r);
                    LastIkError[c] = (_footBone[c].position - (target + Vector3.up * _ankleH[c])).magnitude;
                    // pousou sem alcançar o alvo (perna da frente no strafe do besouro: 2–3 cm): o apoio passa a ser onde a pata
                    // tocou — senão ela desliza até o alvo no quadro seguinte, quando o corpo chega perto
                    if (landed && LastIkError[c] > ReplantMinError && !_spike)
                    {
                        Vector3 sole = _footBone[c].position - Vector3.up * _ankleH[c];
                        Planner.Replant(c, new GaitVec(sole.x, target.y, sole.z));
                        _prevFoot[c] = new Vector3(sole.x, target.y, sole.z);
                    }
                    RememberChain(c);
                }
            }
        }

        private static Transform FindBone(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name || t.name.EndsWith(":" + name)) return t;
            return null;
        }

        /// <summary>Esqueleto do Blender (round 3): pés pelo planner (travados), coxa/canela por IK analítico de 2 ossos.
        /// O clip (Idle/Walk/Run) anima coluna, cabeça, cauda e mandíbula; as pernas saem do IK por cima do clip.</summary>
        private bool BuildFromSkeleton(Transform wrapper, Transform body)
        {
            var up = new Transform[LegCount]; var lo = new Transform[LegCount]; var ft = new Transform[LegCount];
            for (int c = 0; c < LegCount; c++)
            {
                up[c] = FindBone(body, SkeletonLegPrefix[c] + "_Upper");
                lo[c] = FindBone(body, SkeletonLegPrefix[c] + "_Lower");
                ft[c] = FindBone(body, SkeletonLegPrefix[c] + "_Foot");
                if (up[c] == null || lo[c] == null || ft[c] == null) return false;
            }
            return BuildChains(wrapper, body, up, lo, ft, FindBone(body, "Pelvis"), BestaRunCrouchFrac);
        }

        /// <summary>Round 5: rig de qualquer FBX com cadeias coxa→canela→pé (2..8 pernas), pelo catálogo
        /// <see cref="MonsterLegRigCatalog"/>. Pé sem osso (ponta da canela) vira um nó "IKTip" filho da canela.</summary>
        public static ProceduralQuadrupedRig TryBuildFromSpec(Transform wrapper, Transform body, MonsterLegRigSpec spec)
        {
            if (wrapper == null || body == null || spec == null) return null;
            var existing = wrapper.GetComponent<ProceduralQuadrupedRig>();
            if (existing != null) return existing;
            if (spec.SpikeLegs > 0)
            {
                var sr = wrapper.gameObject.AddComponent<ProceduralQuadrupedRig>();
                if (!sr.BuildSpikes(wrapper, body, spec))
                {
                    if (Application.isPlaying) Destroy(sr); else DestroyImmediate(sr);
                    return null;
                }
                return sr;
            }
            int n = spec.Upper.Length;
            if (n < 2 || n > MaxLegs) return null;
            var up = new Transform[n]; var lo = new Transform[n]; var ft = new Transform[n];
            for (int c = 0; c < n; c++)
            {
                up[c] = FindBone(body, spec.Upper[c]);
                lo[c] = FindBone(body, spec.Lower[c]);
                if (up[c] == null || lo[c] == null) return null;
                string fn = spec.Foot != null && c < spec.Foot.Length ? spec.Foot[c] : null;
                if (!string.IsNullOrEmpty(fn)) ft[c] = FindBone(body, fn);
                else
                {
                    var tip = new GameObject("IKTip_" + c).transform;
                    tip.SetParent(lo[c], false);
                    tip.localPosition = spec.TipLocal != null && c < spec.TipLocal.Length ? spec.TipLocal[c] : Vector3.zero;
                    tip.localRotation = Quaternion.identity;
                    ft[c] = tip;
                }
                if (ft[c] == null) return null;
            }
            var rig = wrapper.gameObject.AddComponent<ProceduralQuadrupedRig>();
            Transform pelvis = string.IsNullOrEmpty(spec.Pelvis) ? null : FindBone(body, spec.Pelvis);
            float[] ank = null;
            if (spec.AnkleH != null && spec.AnkleH.Length == n)
            {
                ank = new float[n];
                for (int c = 0; c < n; c++) ank[c] = spec.AnkleH[c] * Mathf.Abs(wrapper.lossyScale.y);
            }
            if (!rig.BuildChains(wrapper, body, up, lo, ft, pelvis, spec.RunCrouchFrac, ank))
            {
                if (Application.isPlaying) Destroy(rig); else DestroyImmediate(rig);
                return null;
            }
            rig.CaptureToes();
            rig._bindPoseLegs = spec.BindPoseLegs;
            if (spec.FootFollow != null)
                for (int c = 0; c < n && c < spec.FootFollow.Length; c++)
                {
                    if (string.IsNullOrEmpty(spec.FootFollow[c])) continue;
                    foreach (var name in spec.FootFollow[c].Split(','))
                    {
                        var f = FindBone(body, name.Trim());
                        if (f == null) continue;
                        (rig._follow[c] ??= new System.Collections.Generic.List<(Transform, Vector3, Quaternion)>())
                            .Add((f, ft[c].InverseTransformPoint(f.position), Quaternion.Inverse(ft[c].rotation) * f.rotation));
                    }
                }
            if (spec.ReweightSole) rig.ReweightSoles(spec);
            return rig;
        }

        private float _runCrouchFrac = SkeletalRunCrouchFrac;
        private bool _bindPoseLegs;
        public const float ReplantMinError = 0.004f;
        // round 6: ossos que seguem o pé sem serem filhos dele (MonsterLegRigSpec.FootFollow)
        private readonly System.Collections.Generic.List<(Transform t, Vector3 p, Quaternion r)>[] _follow = new System.Collections.Generic.List<(Transform t, Vector3 p, Quaternion r)>[MaxLegs];
        public System.Collections.Generic.IEnumerable<Transform> FollowBones(int leg)
        {
            if (_follow[leg] != null) foreach (var f in _follow[leg]) yield return f.t;
        }
        // ossos da perna que o clip NÃO anima (pack 2: Walk só mexe tronco/braços): sem reset, a torção e o IK do quadro
        // anterior se acumulariam (perna girando/dobrando para dentro do corpo). Volta à pose de bind antes do IK.
        private readonly Quaternion[] _bindUp = new Quaternion[MaxLegs], _bindLo = new Quaternion[MaxLegs], _bindFt = new Quaternion[MaxLegs];
        private readonly Quaternion[] _setUp = new Quaternion[MaxLegs], _setLo = new Quaternion[MaxLegs], _setFt = new Quaternion[MaxLegs];
        private static bool Same(Quaternion a, Quaternion b) => Mathf.Abs(a.x - b.x) + Mathf.Abs(a.y - b.y) + Mathf.Abs(a.z - b.z) + Mathf.Abs(a.w - b.w) < 1e-6f;
        private void RestoreUnanimatedChain(int c)
        {
            if (_bindPoseLegs)
            {
                if (_legBones[c] != null) _legBones[c].localRotation = _bindUp[c];
                if (_lower[c] != null) _lower[c].localRotation = _bindLo[c];
                if (_footBone[c] != null) _footBone[c].localRotation = _bindFt[c];
                return;
            }
            if (_legBones[c] != null && Same(_legBones[c].localRotation, _setUp[c])) _legBones[c].localRotation = _bindUp[c];
            if (_lower[c] != null && Same(_lower[c].localRotation, _setLo[c])) _lower[c].localRotation = _bindLo[c];
            if (_footBone[c] != null && Same(_footBone[c].localRotation, _setFt[c])) _footBone[c].localRotation = _bindFt[c];
        }
        private void RememberChain(int c)
        {
            if (_legBones[c] != null) _setUp[c] = _legBones[c].localRotation;
            if (_lower[c] != null) _setLo[c] = _lower[c].localRotation;
            if (_footBone[c] != null) _setFt[c] = _footBone[c].localRotation;
        }
        private readonly System.Collections.Generic.List<(Transform t, Quaternion q)>[] _toes = new System.Collections.Generic.List<(Transform t, Quaternion q)>[MaxLegs];

        private static readonly System.Collections.Generic.Dictionary<string, Mesh> SoleMeshCache = new System.Collections.Generic.Dictionary<string, Mesh>();
        /// <summary>Quantos vértices de sola foram repesados (diagnóstico).</summary>
        public int SoleVertsReweighted { get; private set; }

        /// <summary>
        /// Sola rígida no osso do pé (como o rig_wolf.py fez na besta, mas na cópia da malha em runtime: o FBX original não
        /// é reexportado). Pernas sem osso de pé ganham o IKTip como osso de skin (bindpose = bindpose da canela × ponta⁻¹).
        /// </summary>
        private void ReweightSoles(MonsterLegRigSpec spec)
        {
            var smr = Skin;
            if (smr == null || smr.sharedMesh == null) { Debug.LogWarning("[ProceduralQuadrupedRig] sola: sem SkinnedMeshRenderer"); return; }
            Mesh src = smr.sharedMesh;
            if (!src.isReadable) { Debug.LogWarning($"[ProceduralQuadrupedRig] {src.name} sem Read/Write: sola não repesada."); return; }
            var bones = new System.Collections.Generic.List<Transform>(smr.bones);
            var bind = new System.Collections.Generic.List<Matrix4x4>(src.bindposes);
            var footIdx = new int[_n];
            for (int c = 0; c < _n; c++)
            {
                int fi = bones.IndexOf(_footBone[c]);
                if (fi < 0)
                {
                    int li = bones.IndexOf(_lower[c]);
                    if (li < 0) { Debug.LogWarning($"[ProceduralQuadrupedRig] sola: canela {_lower[c].name} fora do skin de {smr.name}"); return; }
                    Matrix4x4 tipLocal = Matrix4x4.TRS(_footBone[c].localPosition, _footBone[c].localRotation, _footBone[c].localScale);
                    bones.Add(_footBone[c]); bind.Add(tipLocal.inverse * bind[li]); fi = bones.Count - 1;
                }
                footIdx[c] = fi;
            }
            string key = Unity67IdCompat.LegacyInstanceId(src) + "|" + spec.Key;
            if (!SoleMeshCache.TryGetValue(key, out Mesh mesh) || mesh == null)
            {
                mesh = Instantiate(src); mesh.name = src.name + "_soleR5";
                var verts = src.vertices; var bw = src.boneWeights;
                // cadeia de cada perna (índices de osso): canela, pé e filhos do pé
                var legOf = new int[bones.Count]; for (int i = 0; i < legOf.Length; i++) legOf[i] = -1;
                for (int c = 0; c < _n; c++)
                {
                    int li = bones.IndexOf(_lower[c]); if (li >= 0) legOf[li] = c;
                    foreach (var t in _footBone[c].GetComponentsInChildren<Transform>(true)) { int k = bones.IndexOf(t); if (k >= 0) legOf[k] = c; }
                    if (footIdx[c] >= 0) legOf[footIdx[c]] = c;
                }
                Matrix4x4 l2w = smr.transform.localToWorldMatrix;
                float minAll = float.MaxValue, maxAll = float.MinValue;
                var wy = new float[verts.Length];
                for (int i = 0; i < verts.Length; i++) { wy[i] = l2w.MultiplyPoint3x4(verts[i]).y; minAll = Mathf.Min(minAll, wy[i]); maxAll = Mathf.Max(maxAll, wy[i]); }
                float band = Mathf.Max(0.01f, spec.SoleBandFrac * (maxAll - minAll));
                var legMin = new float[_n]; for (int c = 0; c < _n; c++) legMin[c] = float.MaxValue;
                var vLeg = new int[verts.Length];
                for (int i = 0; i < verts.Length; i++)
                {
                    int b0 = bw[i].boneIndex0; vLeg[i] = b0 >= 0 && b0 < legOf.Length ? legOf[b0] : -1;
                    if (vLeg[i] >= 0) legMin[vLeg[i]] = Mathf.Min(legMin[vLeg[i]], wy[i]);
                }
                int changed = 0;
                for (int i = 0; i < verts.Length; i++)
                {
                    int c = vLeg[i]; if (c < 0) continue;
                    float hgt = wy[i] - legMin[c];
                    if (hgt > band) continue;
                    float sW = hgt <= band * 0.6f ? 1f : 1f - (hgt - band * 0.6f) / (band * 0.4f);
                    bw[i] = AddInfluence(bw[i], footIdx[c], sW);
                    changed++;
                }
                mesh.boneWeights = bw;
                mesh.bindposes = bind.ToArray();
                SoleMeshCache[key] = mesh;
                SoleVertsReweighted = changed;
            }
            smr.bones = bones.ToArray();
            smr.sharedMesh = mesh;
            Debug.Log($"[ProceduralQuadrupedRig] sola repesada em {smr.name}: {SoleVertsReweighted} vértices, {bones.Count} ossos");
        }

        private static BoneWeight AddInfluence(BoneWeight b, int bone, float s)
        {
            var idx = new[] { b.boneIndex0, b.boneIndex1, b.boneIndex2, b.boneIndex3, bone };
            var w = new[] { b.weight0 * (1f - s), b.weight1 * (1f - s), b.weight2 * (1f - s), b.weight3 * (1f - s), s };
            // funde se o osso já estava entre as influências
            for (int k = 0; k < 4; k++) if (idx[k] == bone) { w[k] += w[4]; w[4] = 0f; }
            var order = new[] { 0, 1, 2, 3, 4 };
            System.Array.Sort(order, (x, y) => w[y].CompareTo(w[x]));
            float sum = w[order[0]] + w[order[1]] + w[order[2]] + w[order[3]];
            if (sum <= 1e-6f) return b;
            return new BoneWeight
            {
                boneIndex0 = idx[order[0]], weight0 = w[order[0]] / sum,
                boneIndex1 = idx[order[1]], weight1 = w[order[1]] / sum,
                boneIndex2 = idx[order[2]], weight2 = w[order[2]] / sum,
                boneIndex3 = idx[order[3]], weight3 = w[order[3]] / sum,
            };
        }

        private void CaptureToes()
        {
            for (int c = 0; c < _n; c++)
            {
                if (_footBone[c] == null || _footBone[c].childCount == 0) continue;
                var l = new System.Collections.Generic.List<(Transform t, Quaternion q)>();
                foreach (var t in _footBone[c].GetComponentsInChildren<Transform>(true))
                    if (t != _footBone[c]) l.Add((t, t.localRotation));
                _toes[c] = l;
            }
        }

        private bool BuildChains(Transform wrapper, Transform body, Transform[] up, Transform[] lo, Transform[] ft, Transform pelvis, float runCrouchFrac, float[] ankleH = null)
        {
            _wrapper = wrapper; _meshT = body;
            _n = up.Length;
            _runCrouchFrac = runCrouchFrac;
            for (int c = 0; c < _n; c++)
            {
                _legBones[c] = up[c]; _lower[c] = lo[c]; _footBone[c] = ft[c];
                _bindUp[c] = up[c].localRotation; _bindLo[c] = lo[c].localRotation; _bindFt[c] = ft[c].localRotation;
            }
            _bodyBone = pelvis;
            _clipPlayer = body.GetComponentInChildren<Animation>(true);
            Skin = body.GetComponentInChildren<SkinnedMeshRenderer>(true);
            // malha que tem as pernas (alguns FBX têm peças soltas com outro SkinnedMeshRenderer)
            foreach (var r in body.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (r != null && System.Array.IndexOf(r.bones, lo[0]) >= 0) { Skin = r; break; }
            float minFootY = float.MaxValue, hipSum = 0f;
            for (int c = 0; c < _n; c++) minFootY = Mathf.Min(minFootY, _footBone[c].position.y);
            // sola ≈ ponto mais baixo da malha; altura do tornozelo (cabeça do osso do pé) acima dela
            float soleY = minFootY;
            if (ankleH != null)
            {
                soleY = float.MaxValue;
                for (int c = 0; c < _n; c++) soleY = Mathf.Min(soleY, _footBone[c].position.y - ankleH[c]);
            }
            else if (HeroRuntimeSpawnAndLocomotion.TryComputeCharacterBounds(body, out Bounds bb)) soleY = Mathf.Min(minFootY, bb.min.y);
            for (int c = 0; c < _n; c++)
            {
                Vector3 foot = _footBone[c].position, hip = _legBones[c].position;
                _footRestRel[c] = Quaternion.Inverse(YawOnly(body)) * _footBone[c].rotation; // relativo só à guinada do corpo
                _footRestYawRel[c] = Quaternion.Euler(0f, -YawOnly(body).eulerAngles.y, 0f) * _footBone[c].rotation;
                _ankleH[c] = ankleH != null ? Mathf.Max(0f, ankleH[c]) : Mathf.Max(0f, foot.y - soleY);
                // casa do pé = embaixo do pé na pose de bind; "quadril" na altura do osso da coxa
                _hipLocal[c] = body.InverseTransformPoint(new Vector3(foot.x, hip.y, foot.z));
                _footRestLocal[c] = body.InverseTransformPoint(new Vector3(foot.x, soleY, foot.z));
                hipSum += hip.y - soleY;
            }
            LegLengthWorld = Mathf.Max(0.05f, hipSum / _n);
            _footYOffsetFromWrapper = soleY - wrapper.position.y;
            Planner = new QuadrupedFootPlanner(LegLengthWorld, _n) { StepInsteadOfSkid = true }; // trava com passagem direta (round 4)
            if (ankleH != null)
            {
                // rigs do catálogo: alcance horizontal que a cadeia cobre com o corpo abaixado da corrida (sem esticar)
                float reach = float.MaxValue;
                for (int c = 0; c < _n; c++)
                {
                    float chain = 0.97f * ((_lower[c].position - _legBones[c].position).magnitude + (_footBone[c].position - _lower[c].position).magnitude);
                    float vert = Mathf.Max(0f, _legBones[c].position.y - _footBone[c].position.y - _runCrouchFrac * LegLengthWorld);
                    reach = Mathf.Min(reach, vert < chain ? Mathf.Sqrt(chain * chain - vert * vert) : 0.05f);
                }
                Planner.MaxReachOverride = Mathf.Max(0.05f, reach);
            }
            _real = true;
            _boundsExpanded = true;
            Active = true;
            _needReset = true;
            return true;
        }

        // ---- pernas-lâmina (escorpião, round 5) ----
        private bool _spike;
        private readonly Quaternion[] _spikeBindRot = new Quaternion[MaxLegs];
        public const float SpikeStretch = 0.25f;

        /// <summary>
        /// Ilhas da malha que tocam o chão (lâminas) → osso novo por lâmina, filho de spec.SpikeParent, no ponto da lâmina mais
        /// perto do corpo; skin dos vértices da ilha 100% nele (só esse peso muda, numa cópia da malha); ponta = nó filho.
        /// </summary>
        private bool BuildSpikes(Transform wrapper, Transform body, MonsterLegRigSpec spec)
        {
            _wrapper = wrapper; _meshT = body;
            SkinnedMeshRenderer smr = null;
            foreach (var r in body.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (r != null && r.sharedMesh != null && (smr == null || r.sharedMesh.vertexCount > smr.sharedMesh.vertexCount)) smr = r;
            if (smr == null) return false;
            Mesh src = smr.sharedMesh;
            if (!src.isReadable) { Debug.LogWarning($"[ProceduralQuadrupedRig] {src.name} sem Read/Write: pernas-lâmina desligadas."); return false; }
            Transform parent = FindBone(body, spec.SpikeParent);
            var bones = new System.Collections.Generic.List<Transform>(smr.bones);
            int pi = bones.IndexOf(parent);
            if (pi < 0) return false;
            var bind = new System.Collections.Generic.List<Matrix4x4>(src.bindposes);
            Matrix4x4 bpP = bind[pi];
            var verts = src.vertices; var tris = src.triangles;
            int nv = verts.Length;
            // ilhas (componentes conexos pelos triângulos)
            var uf = new int[nv]; for (int i = 0; i < nv; i++) uf[i] = i;
            int Root(int x) { while (uf[x] != x) { uf[x] = uf[uf[x]]; x = uf[x]; } return x; }
            for (int t = 0; t < tris.Length; t += 3) { int a = Root(tris[t]), b = Root(tris[t + 1]); if (a != b) uf[a] = b; int c2 = Root(tris[t + 2]); b = Root(tris[t + 1]); if (c2 != b) uf[c2] = b; }
            // costuras de UV/normal duplicam vértices: solda pela posição
            var weld = new System.Collections.Generic.Dictionary<Vector3Int, int>();
            for (int i = 0; i < nv; i++)
            {
                var q = new Vector3Int(Mathf.RoundToInt(verts[i].x * 1e4f), Mathf.RoundToInt(verts[i].y * 1e4f), Mathf.RoundToInt(verts[i].z * 1e4f));
                if (weld.TryGetValue(q, out int j)) { int a = Root(i), b = Root(j); if (a != b) uf[a] = b; } else weld[q] = i;
            }
            Matrix4x4 l2w = smr.transform.localToWorldMatrix;
            var wp = new Vector3[nv]; float minY = float.MaxValue, maxY = float.MinValue;
            for (int i = 0; i < nv; i++) { wp[i] = l2w.MultiplyPoint3x4(verts[i]); minY = Mathf.Min(minY, wp[i].y); maxY = Mathf.Max(maxY, wp[i].y); }
            float h = Mathf.Max(0.1f, maxY - minY);
            var islands = new System.Collections.Generic.Dictionary<int, System.Collections.Generic.List<int>>();
            for (int i = 0; i < nv; i++) { int r = Root(i); if (!islands.TryGetValue(r, out var l)) islands[r] = l = new System.Collections.Generic.List<int>(); l.Add(i); }
            var legs = new System.Collections.Generic.List<System.Collections.Generic.List<int>>();
            foreach (var l in islands.Values)
            {
                if (l.Count < 20 || l.Count > nv / 5) continue;
                float lo = float.MaxValue; foreach (int i in l) lo = Mathf.Min(lo, wp[i].y);
                if (lo <= minY + 0.03f * h) legs.Add(l);
            }
            if (legs.Count != spec.SpikeLegs) { Debug.LogWarning($"[ProceduralQuadrupedRig] {src.name}: {legs.Count} lâminas no chão (esperado {spec.SpikeLegs})."); return false; }
            // ordem FL, FR, BL, BR no espaço da raiz (frente = +Z, direita = +X)
            Vector3 center = wrapper.InverseTransformPoint(parent.position);
            var key = new System.Collections.Generic.List<(int slot, System.Collections.Generic.List<int> l)>();
            foreach (var l in legs)
            {
                Vector3 c0 = Vector3.zero; foreach (int i in l) c0 += wp[i]; c0 /= l.Count;
                Vector3 q = wrapper.InverseTransformPoint(c0) - center;
                key.Add(((q.z >= 0f ? 0 : 2) + (q.x >= 0f ? 1 : 0), l));
            }
            key.Sort((x, y) => x.slot.CompareTo(y.slot));
            for (int k = 0; k < key.Count; k++) if (key[k].slot != k) { Debug.LogWarning("[ProceduralQuadrupedRig] lâminas fora dos 4 quadrantes."); return false; }
            _n = spec.SpikeLegs;
            Mesh mesh = Instantiate(src); mesh.name = src.name + "_spikesR5";
            var bw = src.boneWeights;
            Vector3 parentW = parent.position;
            float soleY = minY;
            for (int c = 0; c < _n; c++)
            {
                var l = key[c].l;
                float lo = float.MaxValue; foreach (int i in l) lo = Mathf.Min(lo, wp[i].y);
                Vector3 tipM = Vector3.zero; int tn = 0; foreach (int i in l) if (wp[i].y <= lo + 0.02f * h) { tipM += verts[i]; tn++; }
                tipM /= Mathf.Max(1, tn);
                // pivô: os 5% de vértices da lâmina mais perto (no plano) do corpo
                var byDist = new System.Collections.Generic.List<int>(l);
                byDist.Sort((x, y) => { Vector3 a = wp[x] - parentW, b = wp[y] - parentW; a.y = 0f; b.y = 0f; return a.sqrMagnitude.CompareTo(b.sqrMagnitude); });
                Vector3 pivM = Vector3.zero; int pn = Mathf.Max(1, byDist.Count / 20); for (int k = 0; k < pn; k++) pivM += verts[byDist[k]]; pivM /= pn;
                Vector3 pivT = bpP.MultiplyPoint3x4(pivM), tipT = bpP.MultiplyPoint3x4(tipM);
                Vector3 axis = tipT - pivT; if (axis.sqrMagnitude < 1e-10f) return false;
                Quaternion rot = Quaternion.FromToRotation(Vector3.up, axis.normalized);
                var bone = new GameObject("R5Spike_" + c).transform;
                bone.SetParent(parent, false); bone.localPosition = pivT; bone.localRotation = rot; bone.localScale = Vector3.one;
                var tip = new GameObject("R5SpikeTip_" + c).transform;
                tip.SetParent(bone, false); tip.localPosition = new Vector3(0f, axis.magnitude, 0f);
                bones.Add(bone); bind.Add(Matrix4x4.TRS(pivT, rot, Vector3.one).inverse * bpP);
                int bi = bones.Count - 1;
                foreach (int i in l) bw[i] = new BoneWeight { boneIndex0 = bi, weight0 = 1f };
                _legBones[c] = bone; _lower[c] = bone; _footBone[c] = tip; _spikeBindRot[c] = rot;
                _bindUp[c] = rot; _bindLo[c] = rot; _bindFt[c] = Quaternion.identity;
                SoleVertsReweighted += l.Count;
            }
            mesh.boneWeights = bw; mesh.bindposes = bind.ToArray();
            smr.bones = bones.ToArray(); smr.sharedMesh = mesh;
            Skin = smr;
            _clipPlayer = body.GetComponentInChildren<Animation>(true);
            _bodyBone = null; _runCrouchFrac = 0f;
            float hipSum = 0f, reach = float.MaxValue;
            for (int c = 0; c < _n; c++)
            {
                Vector3 foot = _footBone[c].position, hip = _legBones[c].position;
                _footRestRel[c] = Quaternion.Inverse(YawOnly(body)) * _footBone[c].rotation;
                _footRestYawRel[c] = Quaternion.Euler(0f, -YawOnly(body).eulerAngles.y, 0f) * _footBone[c].rotation;
                _ankleH[c] = Mathf.Max(0f, foot.y - soleY);
                _hipLocal[c] = body.InverseTransformPoint(new Vector3(foot.x, hip.y, foot.z));
                _footRestLocal[c] = body.InverseTransformPoint(new Vector3(foot.x, soleY, foot.z));
                hipSum += hip.y - soleY;
                // alcance: a ponta no chão com a lâmina entre 0,75 e 1,25 do comprimento (raio no plano em torno do pivô)
                float H = hip.y - soleY, L0 = (foot - hip).magnitude;
                Vector3 d = foot - hip; d.y = 0f; float d0 = d.magnitude;
                float dMax = Mathf.Sqrt(Mathf.Max(0f, (1f + SpikeStretch) * (1f + SpikeStretch) * L0 * L0 - H * H));
                float lo2 = (1f - SpikeStretch) * L0; float dMin = lo2 > H ? Mathf.Sqrt(lo2 * lo2 - H * H) : 0f;
                reach = Mathf.Min(reach, Mathf.Min(dMax - d0, d0 - dMin + 2f * d0)); // de lado (tangencial) cabe mais que no raio
            }
            LegLengthWorld = Mathf.Max(0.05f, hipSum / _n);
            _footYOffsetFromWrapper = soleY - wrapper.position.y;
            Planner = new QuadrupedFootPlanner(LegLengthWorld, _n) { StepInsteadOfSkid = true, MaxReachOverride = Mathf.Max(0.08f, reach) };
            _real = true; _spike = true;
            _boundsExpanded = true; Active = true; _needReset = true;
            Debug.Log($"[ProceduralQuadrupedRig] {src.name}: {_n} pernas-lâmina, {SoleVertsReweighted} vértices, perna {LegLengthWorld:F2} m, alcance {Planner.MaxReach:F2} m");
            return true;
        }

        private void SolveSpike(int c, Vector3 target)
        {
            var b = _legBones[c];
            b.localScale = Vector3.one;
            Vector3 p = b.position, tipNow = _footBone[c].position;
            Vector3 cur = tipNow - p, want = target - p;
            if (cur.sqrMagnitude < 1e-8f || want.sqrMagnitude < 1e-8f) return;
            b.rotation = Quaternion.FromToRotation(cur, want) * b.rotation;
            float s = Mathf.Clamp(want.magnitude / cur.magnitude, 1f - SpikeStretch, 1f + SpikeStretch);
            b.localScale = new Vector3(1f, s, 1f);
        }

        private void SolveLegReal(int c, Vector3 soleTarget)
        {
            if (_spike) { SolveSpike(c, soleTarget); return; }
            Vector3 ankle = soleTarget + Vector3.up * _ankleH[c];
            Quaternion clipRot = _footBone[c].rotation; _footClipRot[c] = clipRot;
            HumanoidFootPlanting.SolveTwoBone(_legBones[c], _lower[c], _footBone[c], ankle);
            // apoio: pata na pose de repouso, girada só na guinada (sola chapada, sem varrer o chão com a rotação do clip);
            // no ar: a dobra do clip entra e sai com o arco do passo
            Quaternion flat = YawOnly(_meshT) * _footRestRel[c]; // chapada no mundo (corpo inclinando/subindo não balança a pata); guinada própria vem da torção
            float air = Planner.IsSwinging(c) ? Mathf.Sin(Mathf.PI * Mathf.Clamp01(Planner.SwingProgress(c))) : 0f;
            _footBone[c].rotation = Quaternion.Slerp(flat, clipRot, air);
        }

        private static Quaternion YawOnly(Transform t)
        {
            Vector3 f = t.forward; f.y = 0f;
            return f.sqrMagnitude < 1e-6f ? Quaternion.identity : Quaternion.LookRotation(f.normalized, Vector3.up);
        }

        private float BodyYaw()
        {
            Vector3 f = _meshT.forward; f.y = 0f;
            return f.sqrMagnitude < 1e-6f ? 0f : Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
        }

        private void SolveLeg(int c, Vector3 target)
        {
            var bone = _legBones[c];
            if (bone == null) return;
            // começa da pose de repouso sob a pose atual do corpo
            bone.localPosition = _hipLocal[c];
            bone.localRotation = Quaternion.identity;
            Vector3 drop = Vector3.up * _crouch; // quadril desce junto com o corpo
            Vector3 hipW = _meshT.TransformPoint(_hipLocal[c]) - drop;
            Vector3 footRestW = _meshT.TransformPoint(_footRestLocal[c]) - drop;
            bone.position = hipW;
            Vector3 a = footRestW - hipW;
            Vector3 b = target - hipW;
            float la = a.magnitude, lb = b.magnitude;
            if (la < 1e-4f || lb < 1e-4f) return;
            Quaternion rot = Quaternion.FromToRotation(a, b);
            rot.ToAngleAxis(out float ang, out Vector3 axis);
            if (ang > 180f) ang -= 360f;
            if (Mathf.Abs(ang) > MaxLegSwingDeg) rot = Quaternion.AngleAxis(Mathf.Sign(ang) * MaxLegSwingDeg, axis);
            bone.rotation = rot * bone.rotation;
            // diferença de comprimento: encolhe (joelho dobrando ao levantar/subir degrau) ou estica pouco
            float delta = Mathf.Clamp(lb - la, -0.45f * la, QuadrupedFootPlanner.MaxStretchFrac * la);
            bone.position = hipW + (rot * a).normalized * delta;
        }

        private float SampleGround(Vector3 hipW)
        {
            float fallback = _wrapper.position.y + _footYOffsetFromWrapper;
            float up = LegLengthWorld * 0.9f;
            int count = Physics.RaycastNonAlloc(new Ray(hipW + Vector3.up * up * 0.2f, Vector3.down), _hits,
                up * 3f, ~0, QueryTriggerInteraction.Ignore);
            float bestY = float.NaN; float bestDist = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                var col = _hits[i].collider;
                if (col == null || col.transform.IsChildOf(_wrapper)) continue;
                if (col.GetComponentInParent<HeroAnimationController>() != null) continue; // nunca pisar em outro personagem
                if (_hits[i].distance < bestDist) { bestDist = _hits[i].distance; bestY = _hits[i].point.y; }
            }
            if (float.IsNaN(bestY)) return fallback;
            float lim = LegLengthWorld * GroundProbeFrac;
            return Mathf.Clamp(bestY, fallback - lim, fallback + lim);
        }

        private static Vector3 ToV(GaitVec g) => new Vector3(g.X, g.Y, g.Z);
        private static float SmoothStep(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / (b - a));
            return t * t * (3f - 2f * t);
        }
    }
}
