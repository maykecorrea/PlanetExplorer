using System.Collections.Generic;
using System.IO;
using PlanetDiscover.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PlanetDiscover.EditorTools
{
    /// <summary>
    /// Capturas de QA do pico do Valerius na Zona A. O pico é montado em runtime (ValeriusMeditationHill.Ensure);
    /// aqui ele é montado na cena aberta só para fotografar — a cena NÃO é salva.
    /// </summary>
    public static partial class KharDunPhase1EnvironmentPass
    {
        public static void ZoneAValeriusCaptureBatch()
        {
            bool ok = false;
            try
            {
                EditorSceneManager.OpenScene(KharDunCenarioABuilder.ScenePath, OpenSceneMode.Single);
                ValeriusMeditationHill.Ensure();
                Physics.SyncTransforms();
                var ctx = SceneCtx.Create(Cenario.A);
                string dir = Path.Combine(ZoneACaptureRoot, "valerius");
                Directory.CreateDirectory(dir);
                var shots = new List<Shot>
                {
                    new Shot("V_1_pico_camera_jogo", 66, 27, -35f, 26f),
                    new Shot("V_2_pico_sul", 67, 26, 180f + 20f, 30f) { Pitch = 30f },
                    new Shot("V_3_pico_aberto", 66, 28, -35f, 48f),
                };
                Camera cam = Camera.main ?? Object.FindFirstObjectByType<Camera>();
                var atmo = Object.FindFirstObjectByType<KharDunZoneAtmosphere>();
                foreach (var shot in shots)
                {
                    Vector3 focus = ctx.WorldPos(shot.Gx, shot.Gy);
                    focus.y = ValeriusMeditationHill.PlateauY;
                    Quaternion rot = Quaternion.Euler(shot.Pitch, shot.Yaw, 0f);
                    cam.transform.rotation = rot;
                    cam.transform.position = focus + Vector3.up - rot * Vector3.forward * shot.Dist;
                    cam.farClipPlane = 600f;
                    if (atmo != null) atmo.ApplyAt(focus);
                    foreach (var veg in Object.FindObjectsByType<KharDunZoneAVegetation>(FindObjectsSortMode.None)) veg.Draw(cam);
                    RenderToPng(cam, Path.Combine(dir, shot.Name + ".png"));
                }
                Debug.Log($"[ZonaA] capturas do Valerius em {dir}");
                ok = true;
            }
            catch (System.Exception e) { Debug.LogException(e); }
            ExitBatch(ok);
        }
    }
}
