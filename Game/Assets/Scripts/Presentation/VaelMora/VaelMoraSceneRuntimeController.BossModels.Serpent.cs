using System.Collections.Generic;
using PlanetDiscover.Core.VaelMora;
using UnityEngine;

namespace PlanetDiscover.Presentation.VaelMora
{
    public sealed partial class VaelMoraSceneRuntimeController
    {
        public VaelMoraSerpentModel SerpentModel => World != null && World.SerpentRoot != null ? World.SerpentRoot.GetComponentInChildren<VaelMoraSerpentModel>(true) : null;

        private void SerpentModelBegin()
        {
            var s = SerpentModel; if (s == null || s.Model == null) return;
            s.Model.Revive();
            if (SerpentRematch) s.Model.SetTint(RematchTint, RematchEmission); else s.Model.SetTint(null);
        }

        private void SerpentModelEvent(CosmicSerpentEvent e)
        {
            var s = SerpentModel; if (s == null || s.Model == null) return;
            var m = s.Model;
            switch (e.Kind)
            {
                case CosmicSerpentEventKind.SkillStart: m.PlaySkill(VaelMoraBossModels.ClipFor(e.Skill), e.Skill == CosmicSerpentSkill.BoteSeco ? CosmicSerpentFight.HeadWarnSeconds : 0f); break;
                case CosmicSerpentEventKind.MidHeadDown: m.Play("MarteloDown", 0.2f); m.Rest = "MarteloDown"; break;
                case CosmicSerpentEventKind.MidHeadUp: m.Rest = VaelMoraBossModels.Idle; m.Play(VaelMoraBossModels.Idle, 0.4f); break;
            }
        }

        // ------------------------------------------------ câmera da luta: recuo cinematográfico contido dentro da Caverna (sem estourar 163 m para trás!)
        /// <summary>Câmera em 3ª pessoa normal (s=0) e recuada (s=1; extrapola até 3): offset atrás/acima do herói e ponto de mira (usados pela regra pura de enquadramento).</summary>
        public static readonly Vector3 SerpentCamNearOffset = new Vector3(0f, 7.5f, -11.5f), SerpentCamNearAim = new Vector3(0f, 1.4f, 0f);
        public static readonly Vector3 SerpentCamFarOffset = new Vector3(0f, 34f, -62f), SerpentCamFarAim = new Vector3(0f, 26f, 0f);
        public const float SerpentCamFov = 50f, SerpentCamMargin = 0.06f, SerpentCamHudTop = 0.24f; /* topo: barra de vida/nome */ public const int SerpentCamMaxSteps = 60;
        /// <summary>Limites reais de gameplay para o recuo automático dentro da Grande Caverna (mantém herói jogável e nunca atravessa muralhas).</summary>
        public const float SerpentLiveCamMaxPullbackMeters = 26f, SerpentLiveCamMaxHeightMeters = 10.5f, SerpentLiveCamMaxAimY = 8.2f;
        private float _serpCamS; private readonly List<Vector3> _serpCamPts = new List<Vector3>();
        public float SerpentCamBlend => _serpCamS;

        public static void SerpentCamPose(Vector3 pivot, float yaw, float s, out Vector3 pos, out Quaternion rot)
        {
            var q = Quaternion.Euler(0f, yaw, 0f);
            pos = pivot + q * Vector3.LerpUnclamped(SerpentCamNearOffset, SerpentCamFarOffset, s);
            var aim = pivot + Vector3.LerpUnclamped(SerpentCamNearAim, SerpentCamFarAim, s);
            rot = Quaternion.LookRotation(aim - pos, Vector3.up);
        }

        /// <summary>Calcula o offset e ponto de mira reais de combate a partir do offset do jogador (respeita zoom/órbita e nunca extrapola além da caverna).</summary>
        public static void ComputeLiveSerpentCamera(Vector3 nearOffset, float blend01, out Vector3 desiredOffset, out Vector3 targetOffset)
        {
            float t = Mathf.Clamp01(blend01);
            float smooth = t * t * (3f - 2f * t);
            Vector3 wideOffset = new Vector3(
                0f,
                Mathf.Max(nearOffset.y, SerpentLiveCamMaxHeightMeters),
                Mathf.Min(nearOffset.z, -SerpentLiveCamMaxPullbackMeters));
            desiredOffset = smooth > 0.001f ? Vector3.Lerp(nearOffset, wideOffset, smooth) : nearOffset;
            targetOffset = Vector3.Lerp(SerpentCamNearAim, new Vector3(0f, SerpentLiveCamMaxAimY, 0f), smooth);
        }

        /// <summary>Menor recuo em que herói + cabeças + corpo cabem no quadro (sem caber: o que mostra mais pontos). Serpente atrás da câmera = 0.</summary>
        public static float SerpentFrameFit(Vector3 pivot, float yaw, IList<Vector3> pts, float aspect)
        {
            if (pts.Count == 0) return 0f;
            var fwd = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward; var c = Vector3.zero;
            foreach (var p in pts) c += p; c /= pts.Count;
            if (Vector3.Dot(new Vector3(c.x - pivot.x, 0f, c.z - pivot.z), fwd) < 0f) return 0f;
            float t0 = Mathf.Tan(SerpentCamFov * 0.5f * Mathf.Deg2Rad), tv = t0 * (1f - SerpentCamMargin), th = tv * aspect, top = t0 * (1f - SerpentCamHudTop);
            int best = -1; float bestS = 0f;
            for (int k = 0; k <= SerpentCamMaxSteps; k++)   // até 3x o recuo (revanche: Serpente maior)
            {
                float s = k / 20f; SerpentCamPose(pivot, yaw, s, out var pos, out var rot); var inv = Quaternion.Inverse(rot); int n = 0;
                foreach (var p in pts)
                {
                    var v = inv * (p - pos);
                    if (v.z >= 1f && v.y / v.z <= top && -v.y / v.z <= tv && Mathf.Abs(v.x / v.z) <= th) n++;
                }
                if (n == pts.Count) return s;
                if (n > best) { best = n; bestS = s; }   // nada enquadra tudo (cabeça atrás do herói): o recuo que mostra mais
            }
            return bestS;
        }

        /// <summary>Restaura imediatamente o recuo/mira de boss da Serpente (usado ao encerrar combate, teletransportar ou dar Snap).</summary>
        private void ResetSerpentCameraImmediate()
        {
            _serpCamS = 0f;
            if (_vSurface == null) return;
            var rc = _vSurface.GetComponent<Unity.Cinemachine.CinemachineRotationComposer>();
            if (rc != null) rc.TargetOffset = SerpentCamNearAim;
        }

        /// <summary>Por quadro na luta: ajusta suavemente o FollowOffset/mira dentro de limites seguros de caverna + colisão de paredes.</summary>
        private void SerpentCameraFraming(float dt, bool active)
        {
            float goal = 0f;
            var sm = SerpentModel;
            // Enquadramento automático da luta (recuo/zoom-out) é movimento de câmera: respeita a opção de Screen Shake.
            if (active && sm != null && _camPivot != null && GameSettingsManager.ScreenShakeEnabled)
            {
                _serpCamPts.Clear(); sm.FramingPoints(_serpCamPts); _serpCamPts.Add(_camPivot.position + Vector3.up * 2f);
                float aspect = _cam != null ? _cam.aspect : 16f / 9f;
                float fit = SerpentFrameFit(_camPivot.position, _camYaw, _serpCamPts, aspect);
                // Normaliza 0..1 (nunca extrapola 3× para -163 m atrás do rio nem inclina +75 m para o céu!)
                goal = Mathf.Clamp01(fit);
            }
            _serpCamS = Mathf.MoveTowards(_serpCamS, goal, dt * (goal > _serpCamS ? 0.75f : 0.90f));
            if (_vSurface == null) return;
            var fol = _vSurfaceFollow != null ? _vSurfaceFollow : _vSurface.GetComponent<Unity.Cinemachine.CinemachineFollow>();
            var rc = _vSurface.GetComponent<Unity.Cinemachine.CinemachineRotationComposer>();
            ComputeLiveSerpentCamera(CurrentSurfaceFollowOffset(), _serpCamS, out Vector3 desiredOffset, out Vector3 targetAim);
            if (fol != null)
            {
                fol.FollowOffset = _camPivot != null
                    ? ResolveSafeSurfaceFollowOffset(_camPivot.position, _camPivot.rotation, desiredOffset)
                    : desiredOffset;
            }
            if (rc != null) rc.TargetOffset = targetAim;
        }

        partial void DebugStepSerpentModel(float dt)
        {
            var s = SerpentModel; if (s == null) return;
            if (s.Model != null) s.Model.DebugStep(dt);
            s.Solve();
        }
    }
}
