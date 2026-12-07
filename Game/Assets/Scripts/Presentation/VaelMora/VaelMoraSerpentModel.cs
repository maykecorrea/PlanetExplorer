using System.Collections.Generic;
using PlanetDiscover.Core.VaelMora;
using UnityEngine;

namespace PlanetDiscover.Presentation.VaelMora
{
    /// <summary>
    /// Serpente Cósmica com o modelo real (serpemte): o rig procedural continua sendo a verdade da luta (Heads[i] = alvos de
    /// gameplay, poses, colisores), mas fica invisível; o modelo é posto entre o pilar e o altar e, depois da animação
    /// (clipes dão mandíbula/cabeça/cauda/corpo), um IK CCD dobra o tronco (body0..2) para a média dos alvos e cada pescoço
    /// (3 ossos) até a sua cabeça, e mira a cabeça na direção da cabeça procedural.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class VaelMoraSerpentModel : MonoBehaviour
    {
        /// <summary>Centro do corpo enrolado: da base do pilar em direção ao altar (m). Cabeças em repouso ficam sobre os alvos.</summary>
        public const float ForwardFromBase = 48f;
        public const int Iterations = 10;
        public const float NeckStepDeg = 12f, BodyStepDeg = 3f, HeadAim = 0.65f, SpitJawDeg = 30f;

        public VaelMoraSerpentRig Rig;
        public VaelMoraBossModel Model;
        private readonly Transform[] _body = new Transform[3];
        private readonly Transform[][] _neck = { new Transform[3], new Transform[3], new Transform[3] };
        private readonly Transform[] _head = new Transform[3], _jaw = new Transform[3];
        private readonly Vector3[] _headFwdLocal = new Vector3[3];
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
            for (int k = 0; k < 3; k++) { _body[k] = Find(transform, "body" + k); Valid &= _body[k] != null; }
            for (int i = 0; i < 3; i++)
            {
                for (int k = 0; k < 3; k++) { _neck[i][k] = Find(transform, "neck" + i + "_" + k); Valid &= _neck[i][k] != null; }
                _head[i] = Find(transform, "head" + i); _jaw[i] = Find(transform, "jaw" + i);
                Valid &= _head[i] != null && _jaw[i] != null;
                if (_head[i] != null) _headFwdLocal[i] = Quaternion.Inverse(_head[i].rotation) * (transform.forward - transform.up * 0.15f).normalized;
            }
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

        /// <summary>IK sobre a pose animada do quadro (stateless: a animação reescreve os ossos a cada quadro).</summary>
        public void Solve()
        {
            if (!Valid || Rig == null || Rig.Heads[0] == null) return;
            for (int it = 0; it < Iterations; it++)
            {
                Vector3 eff = Vector3.zero, tgt = Vector3.zero;
                for (int i = 0; i < 3; i++) { eff += _head[i].position; tgt += Rig.Heads[i].position; }
                for (int k = 2; k >= 0; k--)
                {
                    eff = (_head[0].position + _head[1].position + _head[2].position);
                    RotateToward(_body[k], eff / 3f, tgt / 3f, BodyStepDeg);
                }
                for (int i = 0; i < 3; i++)
                    for (int k = 2; k >= 0; k--) RotateToward(_neck[i][k], _head[i].position, Rig.Heads[i].position, NeckStepDeg);
            }
            for (int i = 0; i < 3; i++)
            {
                var cur = _head[i].rotation * _headFwdLocal[i];
                var want = Rig.Heads[i].forward;
                _head[i].rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(cur, want), HeadAim) * _head[i].rotation;
                var p = Rig.Pose[i];
                if (p == VaelMoraSerpentRig.HeadPose.Spit || p == VaelMoraSerpentRig.HeadPose.SlamWindup)
                    _jaw[i].rotation = Quaternion.AngleAxis(SpitJawDeg, transform.right) * _jaw[i].rotation; // +X do modelo abre a boca (ponta desce)
            }
        }
    }
}
