using System;
using System.Collections.Generic;
using UnityEngine;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Matemática pura (sem estado, sem Unity runtime) do enquadramento automático do visualizador 3D de itens:
    /// esfera envolvente dos Renderers, distância da câmera pelo FOV/aspect (com margem), zoom relativo,
    /// planos near/far e posição da grade do chão. Testável em EditMode.
    /// </summary>
    public static class Item3DFraming
    {
        /// <summary>Respiro ao redor do item (12%).</summary>
        public const float DefaultMargin = 0.12f;
        public const float MinZoomRatio = 0.50f;
        public const float MaxZoomRatio = 1.90f;
        public const float FloorMinFraction = 0.62f;
        public const float FloorMaxFraction = 0.86f;
        public const float FloorFallbackFraction = 0.74f;

        /// <summary>
        /// Esfera envolvente centrada no centro dos bounds combinados (o pivô de rotação do item).
        /// Raio = menor entre a meia-diagonal do AABB combinado e o maior alcance por Renderer (ambos conservadores).
        /// Como é uma esfera, não corta em nenhum ângulo de yaw/pitch.
        /// </summary>
        public static bool TryComputeSphere(IReadOnlyList<Bounds> boundsList, out Vector3 center, out float radius)
        {
            center = Vector3.zero;
            radius = 0f;
            if (boundsList == null) return false;

            bool has = false;
            Bounds all = default;
            for (int i = 0; i < boundsList.Count; i++)
            {
                Bounds b = boundsList[i];
                if (!IsFinite(b.center) || !IsFinite(b.extents)) continue;
                if (!has) { all = b; has = true; }
                else all.Encapsulate(b);
            }
            if (!has) return false;

            center = all.center;
            float aabbRadius = all.extents.magnitude;
            float perRenderer = 0f;
            for (int i = 0; i < boundsList.Count; i++)
            {
                Bounds b = boundsList[i];
                if (!IsFinite(b.center) || !IsFinite(b.extents)) continue;
                perRenderer = Mathf.Max(perRenderer, Vector3.Distance(b.center, center) + b.extents.magnitude);
            }
            radius = Mathf.Min(aabbRadius, perRenderer);
            return radius > 1e-5f;
        }

        /// <summary>
        /// Distância da câmera (perspectiva) para a esfera de raio <paramref name="radius"/> caber inteira, com
        /// <paramref name="margin"/> de respiro, na menor dimensão VISÍVEL do viewport.
        /// <paramref name="cropToFill"/> = true quando a imagem usa ScaleAndCrop (parte do RenderTexture some);
        /// com ScaleToFit o RenderTexture inteiro aparece (letterbox) e o aspect do display é irrelevante.
        /// </summary>
        public static float ComputeFitDistance(float radius, float verticalFovDegrees, float textureAspect,
            float displayAspect, bool cropToFill, float margin = DefaultMargin)
        {
            float tanV = Mathf.Tan(Mathf.Deg2Rad * Mathf.Clamp(verticalFovDegrees, 5f, 120f) * 0.5f);
            textureAspect = Mathf.Max(0.1f, textureAspect);
            float tanH = tanV * textureAspect;
            if (cropToFill && displayAspect > 0.01f)
            {
                if (displayAspect > textureAspect) tanV *= textureAspect / displayAspect;
                else tanH *= displayAspect / textureAspect;
            }
            float tanMin = Mathf.Min(tanV, tanH);
            float sinHalf = tanMin / Mathf.Sqrt(1f + tanMin * tanMin);
            return Mathf.Max(0.0001f, radius) * (1f + Mathf.Max(0f, margin)) / Mathf.Max(1e-4f, sinHalf);
        }

        /// <summary>Limites de zoom relativos à distância de enquadramento.</summary>
        public static void ComputeZoomRange(float fitDistance, out float minDistance, out float maxDistance)
        {
            minDistance = fitDistance * MinZoomRatio;
            maxDistance = fitDistance * MaxZoomRatio;
        }

        /// <summary>Near/far que contêm a esfera em toda a faixa de zoom (sem cortar o item nem desperdiçar precisão de depth).</summary>
        public static void ComputeClipPlanes(float minDistance, float maxDistance, float radius, out float near, out float far)
        {
            float r = radius * (1f + DefaultMargin) + 0.05f;
            near = Mathf.Max(0.02f, minDistance - r);
            far = Mathf.Max(near + 1f, maxDistance + r + 0.5f);
        }

        /// <summary>
        /// Posição vertical (fração 0..1 de cima para baixo, no espaço do RenderTexture) do plano do chão: logo abaixo
        /// da base do item na pose padrão.
        /// </summary>
        public static float ComputeFloorFraction(Vector3 extents, float pitchDegrees, float distance, float verticalFovDegrees)
        {
            float visHalf = Mathf.Max(1e-4f, distance * Mathf.Tan(Mathf.Deg2Rad * verticalFovDegrees * 0.5f));
            float p = Mathf.Deg2Rad * Mathf.Abs(pitchDegrees);
            float halfDown = extents.y * Mathf.Cos(p) + Mathf.Max(extents.x, extents.z) * Mathf.Sin(p);
            float f = 0.5f + halfDown / (2f * visHalf) + 0.03f;
            return Mathf.Clamp(f, FloorMinFraction, FloorMaxFraction);
        }

        /// <summary>
        /// Converte uma fração vertical do RenderTexture para fração do retângulo do elemento Image
        /// (ScaleToFit = letterbox; ScaleAndCrop = corte).
        /// </summary>
        public static float MapTextureYToElement(float fractionY, float textureAspect, float displayAspect, bool cropToFill)
        {
            if (displayAspect <= 0.01f || textureAspect <= 0.01f) return fractionY;
            float ratio = displayAspect / textureAspect;
            float s = cropToFill ? Mathf.Max(1f, ratio) : Mathf.Min(1f, ratio);
            return 0.5f + (fractionY - 0.5f) * s;
        }

        private static bool IsFinite(Vector3 v) =>
            !(float.IsNaN(v.x) || float.IsNaN(v.y) || float.IsNaN(v.z) ||
              float.IsInfinity(v.x) || float.IsInfinity(v.y) || float.IsInfinity(v.z));
    }
}
