using System.IO;
using PlanetDiscover.Presentation;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace PlanetDiscover.EditorTools
{
    // Capturas por zona (antes/depois) com a câmera da cena e o pipeline URP de verdade (pós-processo incluso).
    public static partial class KharDunPhase1EnvironmentPass
    {
        private const int CaptureWidth = 1600;
        private const int CaptureHeight = 900;

        private static void CaptureZones(SceneCtx ctx, string phase)
        {
            string dir = Path.Combine(CaptureRoot, phase);
            Directory.CreateDirectory(dir);

            Camera cam = Camera.main;
            if (cam == null) cam = Object.FindFirstObjectByType<Camera>();
            GameObject tempCamGo = null;
            if (cam == null)
            {
                tempCamGo = new GameObject("EnvF1_TempCaptureCamera");
                cam = tempCamGo.AddComponent<Camera>();
                cam.fieldOfView = 40f;
                var data = tempCamGo.AddComponent<UniversalAdditionalCameraData>();
                data.renderPostProcessing = true;
            }

            Vector3 oldPos = cam.transform.position;
            Quaternion oldRot = cam.transform.rotation;
            float oldFar = cam.farClipPlane;
            var atmo = Object.FindFirstObjectByType<KharDunZoneAtmosphere>();

            // Partículas (glow falso, fogo) não simulam no editor parado: avança alguns segundos para aparecerem.
            foreach (var ps in Object.FindObjectsByType<ParticleSystem>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (ps.transform.parent != null && ps.transform.parent.GetComponent<ParticleSystem>() != null) continue;
                ps.Simulate(6f, true, true, false);
            }

            try
            {
                foreach (var shot in ctx.Shots)
                {
                    Vector3 focus = ctx.WorldPos(shot.Gx, shot.Gy);
                    Quaternion rot = Quaternion.Euler(shot.Pitch, shot.Yaw, 0f);
                    cam.transform.rotation = rot;
                    cam.transform.position = focus + Vector3.up * 1.0f - rot * Vector3.forward * shot.Dist;
                    cam.farClipPlane = Mathf.Max(oldFar, 260f);
                    if (atmo != null) atmo.ApplyAt(focus);
                    string file = Path.Combine(dir, $"{ctx.Kind}_{shot.Name}.png");
                    RenderToPng(cam, file);
                }
            }
            finally
            {
                cam.transform.SetPositionAndRotation(oldPos, oldRot);
                cam.farClipPlane = oldFar;
                if (atmo != null) atmo.ApplyAt(ctx.DefaultFocus);
                if (tempCamGo != null) Object.DestroyImmediate(tempCamGo);
            }
            Debug.Log($"[EnvFase1] Cenário {ctx.Kind}: {ctx.Shots.Count} capturas '{phase}' em {dir}");
        }

        private static void RenderToPng(Camera cam, string file)
        {
            var rt = RenderTexture.GetTemporary(CaptureWidth, CaptureHeight, 24, RenderTextureFormat.ARGB32);
            rt.antiAliasing = 1;
            var prevTarget = cam.targetTexture;
            var prevActive = RenderTexture.active;
            Texture2D tex = null;
            try
            {
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                tex = new Texture2D(CaptureWidth, CaptureHeight, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, CaptureWidth, CaptureHeight), 0, 0);
                tex.Apply(false, false);
                File.WriteAllBytes(file, tex.EncodeToPNG());
            }
            finally
            {
                cam.targetTexture = prevTarget;
                RenderTexture.active = prevActive;
                RenderTexture.ReleaseTemporary(rt);
                if (tex != null) Object.DestroyImmediate(tex);
            }
        }
    }
}
