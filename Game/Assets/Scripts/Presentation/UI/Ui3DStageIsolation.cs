using UnityEngine;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Isolamento de camada (Layer 30) e profundidade para câmeras de palco 3D de UI.
    /// Impede que anéis panorâmicos, cúpulas de céu, véus atmosféricos ou props do mundo (Layer 0)
    /// vazem para dentro das RenderTextures transparentes dos modais (Inventário, Grupo, Itens, Montarias, Naves, Sol).
    /// Layers vizinhas reservadas: 29 = SquadBattleController.WorldLayer, 31 = PartnerPortraitRig.PortraitLayer.
    /// </summary>
    public static class Ui3DStageIsolation
    {
        public const int StageLayer = 30;
        public const int StageLayerMask = 1 << StageLayer;

        public static void IsolateCamera(Camera cam)
        {
            if (cam == null) return;
            cam.cullingMask = StageLayerMask;
        }

        public static void IsolateLight(Light light)
        {
            if (light == null) return;
            light.cullingMask = StageLayerMask;
        }

        public static void IsolateReflectionProbe(ReflectionProbe probe)
        {
            if (probe == null) return;
            probe.cullingMask = 0;
        }

        public static void SetLayerRecursive(GameObject root, int layer = StageLayer)
        {
            if (root == null) return;
            SetLayerRecursive(root.transform, layer);
        }

        public static void SetLayerRecursive(Transform t, int layer = StageLayer)
        {
            if (t == null) return;
            var go = t.gameObject;
            if (go.layer != layer) go.layer = layer;
            for (int i = 0, c = t.childCount; i < c; i++)
                SetLayerRecursive(t.GetChild(i), layer);
        }

        public static void ExcludeStageLayerFromWorldCamera(Camera cam, Camera ownStageCam)
        {
            if (cam == null || cam == ownStageCam) return;
            if ((cam.cullingMask & StageLayerMask) != 0 && cam.cullingMask != StageLayerMask)
                cam.cullingMask &= ~StageLayerMask;
        }
    }
}
