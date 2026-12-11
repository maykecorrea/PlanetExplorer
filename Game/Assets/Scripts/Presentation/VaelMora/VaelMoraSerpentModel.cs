using System.Collections.Generic;
using PlanetDiscover.Core.VaelMora;
using UnityEngine;

namespace PlanetDiscover.Presentation.VaelMora
{
    /// <summary>
    /// Serpente Cósmica com o modelo real (boss_serpente_cosmica): o rig procedural continua sendo a verdade da luta
    /// (Heads[i] = alvos de gameplay, poses, colisores), mas fica invisível; o modelo é assentado no terraço do trono
    /// com repouso sincronizado às cabeças reais em Idle e IK CCD estabilizado (sem acúmulo em pausa, com limites
    /// orgânicos por vértebra, piso mínimo, orientação sem rolagem de ponta-cabeça e mandíbula no eixo local da cabeça).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class VaelMoraSerpentModel : MonoBehaviour
    {
        /// <summary>Centro do corpo enrolado: da base do pilar em direção ao altar (m). Mantém espirais atrás do altar de 9 m.</summary>
        public const float ForwardFromBase = 42f;
        public const int Iterations = 10;
        public const float NeckStepDeg = 10f, BodyStepDeg = 2.8f, HeadAim = 0.65f, SpitJawDeg = 30f;
        public const float HeadMaxBendDeg = 42f, NeckMaxBendDeg = 48f;
        private static readonly float[] BodyMaxBendDeg = { 18f, 22f, 26f };

        public VaelMoraSerpentRig Rig;
        public VaelMoraBossModel Model;
        private readonly Transform[] _body = new Transform[3];
        private readonly Transform[][] _neck = { new Transform[3], new Transform[3], new Transform[3] };
        private readonly Transform[] _head = new Transform[3], _jaw = new Transform[3];
        private readonly Vector3[] _headFwdLocal = new Vector3[3], _headUpLocal = new Vector3[3];

        // Guarda anti-acúmulo: se a animação não sobrescrever os ossos num quadro (pausa/tribunal/fim de clipe),
        // o IK restaura a rotação base limpa antes de resolver em vez de acumular dobra até embolar os pescoços!
        private readonly Quaternion[] _baseBody = new Quaternion[3], _postBody = new Quaternion[3];
        private readonly Quaternion[][] _baseNeck = { new Quaternion[3], new Quaternion[3], new Quaternion[3] };
        private readonly Quaternion[][] _postNeck = { new Quaternion[3], new Quaternion[3], new Quaternion[3] };
        private readonly Quaternion[] _baseHead = new Quaternion[3], _postHead = new Quaternion[3];
        private readonly Quaternion[] _baseJaw = new Quaternion[3], _postJaw = new Quaternion[3];
        private bool _hasSolved;

        public bool Valid { get; private set; }

        public Transform HeadBone(int i) => _head[i];
        /// <summary>Pontos que a câmera da luta precisa enquadrar: as 3 cabeças (com folga acima) e o corpo (base dos pescoços).</summary>
        public void FramingPoints(List<Vector3> pts)
        {
            if (!Valid) return;
            for (int i = 0; i < 3; i++) { pts.Add(_head[i].position + Vector3.up * HeadClearance); pts.Add(_head[i].position - Vector3.up * HeadClearance); }
            for (int i = 0; i < 3; i++) pts.Add(_body[i].position);
        }
        public const float HeadClearance = 12f;   // crânio/coroa vão bem além do osso da cabeça
        /// <summary>Distância (m) entre a cabeça do modelo e o alvo de gameplay depois do IK.</summary>
        public float HeadError(int i) => Valid && Rig != null ? Vector3.Distance(_head[i].position, Rig.Heads[i].position) : float.MaxValue;

        public static VaelMoraSerpentModel Attach(VaelMoraSerpentRig rig)
        {
            if (rig == null) return null;
            var b = VaelMoraLayout.SerpentBodyBase;
            var toAltar = new Vector3(VaelMoraLayout.SerpentAltar.X - b.X, 0f, VaelMoraLayout.SerpentAltar.Z - b.Z).normalized;
            var pos = new Vector3(b.X, 0f, b.Z) + toAltar * ForwardFromBase;
            pos.y = VaelMoraWorldBuilder.TerrainHeight(pos.x, pos.z);
            var model = VaelMoraBossModel.Spawn(VaelMoraBossModels.Serpent, rig.transform, pos, Quaternion.LookRotation(toAltar, Vector3.up));
            if (model == null) return null;
            var sm = model.gameObject.AddComponent<VaelMoraSerpentModel>();
            sm.Rig = rig; sm.Model = model;
            sm.Bind();
            // Amostra o quadro 0 de Idle para alinhar os pontos de repouso do rig exatamente à postura majestosa real das 3 cabeças
            model.DebugStep(0f);
            if (sm.Valid)
            {
                rig.SyncRestPositionsToModel(sm._head[0].position, sm._head[1].position, sm._head[2].position);
                sm.CaptureBasePose();
            }
            // o procedural vira só gameplay: pilar/corpo/pescoços/cabeças invisíveis (colisores mantidos)
            foreach (var r in rig.GetComponentsInChildren<Renderer>(true))
                if (!r.transform.IsChildOf(model.transform)) r.enabled = false;
            return sm;
        }

        private static Transform Find(Transform root, string name)
        {
            if (root.name == name) return root;
            for (int i = 0; i < root.childCount; i++) { var f = Find(root.GetChild(i), name); if (f != null) return f; }
            return null;
        }

        public void Bind()
        {
            Valid = true;
            _hasSolved = false;
            for (int k = 0; k < 3; k++) { _body[k] = Find(transform, "body" + k); Valid &= _body[k] != null; }
            for (int i = 0; i < 3; i++)
            {
                for (int k = 0; k < 3; k++) { _neck[i][k] = Find(transform, "neck" + i + "_" + k); Valid &= _neck[i][k] != null; }
                _head[i] = Find(transform, "head" + i); _jaw[i] = Find(transform, "jaw" + i);
                Valid &= _head[i] != null && _jaw[i] != null;
                if (_head[i] != null)
                {
                    var inv = Quaternion.Inverse(_head[i].rotation);
                    var worldFwd = (transform.forward - transform.up * 0.15f).normalized;
                    _headFwdLocal[i] = (inv * worldFwd).normalized;
                    var worldUp = Vector3.ProjectOnPlane(Vector3.up, worldFwd);
                    _headUpLocal[i] = (inv * (worldUp.sqrMagnitude > 1e-4f ? worldUp.normalized : Vector3.up)).normalized;
                }
            }
            if (Valid) CaptureBasePose();
        }

        private void CaptureBasePose()
        {
            for (int k = 0; k < 3; k++) _baseBody[k] = _postBody[k] = _body[k].localRotation;
            for (int i = 0; i < 3; i++)
            {
                for (int k = 0; k < 3; k++) _baseNeck[i][k] = _postNeck[i][k] = _neck[i][k].localRotation;
                _baseHead[i] = _postHead[i] = _head[i].localRotation;
                _baseJaw[i] = _postJaw[i] = _jaw[i].localRotation;
            }
        }

        private void SyncBoneBase(Transform bone, ref Quaternion baseLocal, Quaternion lastPostLocal)
        {
            if (!_hasSolved)
            {
                baseLocal = bone.localRotation;
                return;
            }
            if (Quaternion.Angle(bone.localRotation, lastPostLocal) < 0.08f)
                bone.localRotation = baseLocal;
            else
                baseLocal = bone.localRotation;
        }

        private static void ClampFromBase(Transform bone, Quaternion baseLocal, float maxDeg)
        {
            float ang = Quaternion.Angle(baseLocal, bone.localRotation);
            if (ang > maxDeg && ang > 1e-3f)
                bone.localRotation = Quaternion.Slerp(baseLocal, bone.localRotation, maxDeg / ang);
        }

        private void LateUpdate() => Solve();

        private static void RotateToward(Transform bone, Vector3 eff, Vector3 tgt, float maxDeg)
        {
            var a = eff - bone.position; var c = tgt - bone.position;
            if (a.sqrMagnitude < 1e-4f || c.sqrMagnitude < 1e-4f) return;
            Quaternion.FromToRotation(a, c).ToAngleAxis(out float ang, out var axis);
            if (ang > 180f) ang -= 360f;
            if (float.IsNaN(axis.x) || Mathf.Abs(ang) < 0.01f) return;
            bone.rotation = Quaternion.AngleAxis(Mathf.Clamp(ang, -maxDeg, maxDeg), axis) * bone.rotation;
        }

        /// <summary>IK estabilizado sobre a pose animada do quadro (sem acúmulo em pausa, sem nós e sem cabeças de ponta-cabeça).</summary>
        public void Solve()
        {
            if (!Valid || Rig == null || Rig.Heads[0] == null) return;
            if (Model != null && Model.IsDead) { _hasSolved = false; return; }

            // 1) Restaura base limpa quando a animação não reescreveu o osso neste quadro (evita IK sobre IK)
            for (int k = 0; k < 3; k++) SyncBoneBase(_body[k], ref _baseBody[k], _postBody[k]);
            for (int i = 0; i < 3; i++)
            {
                for (int k = 0; k < 3; k++) SyncBoneBase(_neck[i][k], ref _baseNeck[i][k], _postNeck[i][k]);
                SyncBoneBase(_head[i], ref _baseHead[i], _postHead[i]);
                SyncBoneBase(_jaw[i], ref _baseJaw[i], _postJaw[i]);
            }

            // 2) Alvos com proteção de piso mínimo (nenhuma cabeça mergulha abaixo do piso de pedra do Santuário)
            float floorY = VaelMoraWorldBuilder.TerrainHeight(VaelMoraLayout.SerpentAltar.X, VaelMoraLayout.SerpentAltar.Z);
            float minHeadY = floorY + 2.4f;
            Vector3 t0 = Rig.Heads[0].position, t1 = Rig.Heads[1].position, t2 = Rig.Heads[2].position;
            if (t0.y < minHeadY) t0.y = minHeadY;
            if (t1.y < minHeadY) t1.y = minHeadY;
            if (t2.y < minHeadY) t2.y = minHeadY;
            Vector3[] targets = { t0, t1, t2 };

            // Peso maior no tronco para cabeças em ataque ativo (Slam/Down/Sweep), mantendo postura majestosa em Idle
            float w0 = Rig.Pose[0] == VaelMoraSerpentRig.HeadPose.Idle ? 1f : 2.6f;
            float w1 = Rig.Pose[1] == VaelMoraSerpentRig.HeadPose.Idle ? 1f : 2.6f;
            float w2 = Rig.Pose[2] == VaelMoraSerpentRig.HeadPose.Idle ? 1f : 2.6f;
            float wInv = 1f / (w0 + w1 + w2);
            Vector3 avgTgt = (t0 * w0 + t1 * w1 + t2 * w2) * wInv;

            // 3) CCD iterativo com limites orgânicos por vértebra
            for (int it = 0; it < Iterations; it++)
            {
                for (int k = 2; k >= 0; k--)
                {
                    Vector3 avgEff = (_head[0].position * w0 + _head[1].position * w1 + _head[2].position * w2) * wInv;
                    RotateToward(_body[k], avgEff, avgTgt, BodyStepDeg);
                    ClampFromBase(_body[k], _baseBody[k], BodyMaxBendDeg[k]);
                }
                for (int i = 0; i < 3; i++)
                {
                    for (int k = 2; k >= 0; k--)
                    {
                        RotateToward(_neck[i][k], _head[i].position, targets[i], NeckStepDeg);
                        ClampFromBase(_neck[i][k], _baseNeck[i][k], NeckMaxBendDeg);
                    }
                }
            }

            // 4) Mira estabilizada das 3 cabeças (com up-vector travado — zero rolagem invertida!) + mandíbula no eixo local
            for (int i = 0; i < 3; i++)
            {
                var want = Rig.Heads[i].forward;
                if (want.sqrMagnitude > 1e-4f)
                {
                    want.Normalize();
                    Vector3 safeUp = Mathf.Abs(Vector3.Dot(want, Vector3.up)) > 0.94f ? transform.forward : Vector3.up;
                    Quaternion targetBasis = Quaternion.LookRotation(want, safeUp);
                    Quaternion localBasis = Quaternion.LookRotation(_headFwdLocal[i], _headUpLocal[i]);
                    Quaternion desired = targetBasis * Quaternion.Inverse(localBasis);
                    _head[i].rotation = Quaternion.Slerp(_head[i].rotation, desired, HeadAim);
                    ClampFromBase(_head[i], _baseHead[i], HeadMaxBendDeg);
                }
                var p = Rig.Pose[i];
                if (p == VaelMoraSerpentRig.HeadPose.Spit || p == VaelMoraSerpentRig.HeadPose.SlamWindup)
                {
                    Vector3 headUpW = _head[i].rotation * _headUpLocal[i];
                    Vector3 headFwdW = _head[i].rotation * _headFwdLocal[i];
                    Vector3 headRight = Vector3.Cross(headUpW, headFwdW);
                    Vector3 jawAxis = headRight.sqrMagnitude > 1e-4f ? headRight.normalized : transform.right;
                    _jaw[i].rotation = Quaternion.AngleAxis(SpitJawDeg, jawAxis) * _jaw[i].rotation;
                }
            }

            // 5) Registra rotações pós-IK para detecção exata no próximo quadro
            for (int k = 0; k < 3; k++) _postBody[k] = _body[k].localRotation;
            for (int i = 0; i < 3; i++)
            {
                for (int k = 0; k < 3; k++) _postNeck[i][k] = _neck[i][k].localRotation;
                _postHead[i] = _head[i].localRotation;
                _postJaw[i] = _jaw[i].localRotation;
            }
            _hasSolved = true;
        }
    }
}
