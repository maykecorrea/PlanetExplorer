using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.Cosmos
{
    /// <summary>Ponto 2D do Mapa do Universo (pixels do painel, Y cresce para baixo).</summary>
    public struct StarMapPoint
    {
        public float X;
        public float Y;
        public StarMapPoint(float x, float y) { X = x; Y = y; }
    }

    /// <summary>
    /// Regras puras (sem Unity) do Mapa do Universo holográfico do Voo Espacial 3D:
    /// projeção top-down XZ (norte = +Z para cima), enquadramento automático do sistema inteiro,
    /// zoom ancorado no cursor, pan com limites, hit-test de corpos, rótulos de capítulo e formatação de distância/ETA.
    /// </summary>
    public static class UniverseStarMapRules
    {
        public const float MinZoom = 1f;
        public const float MaxZoom = 14f;
        public const float ZoomStepPerNotch = 1.18f;

        /// <summary>Escala (px por metro) que enquadra um raio de mundo dentro do painel quadrado/retangular.</summary>
        public static float ComputeFitScale(float worldExtentRadius, float panelWidth, float panelHeight, float paddingPx)
        {
            float half = Math.Max(8f, Math.Min(panelWidth, panelHeight) * 0.5f - Math.Max(0f, paddingPx));
            float extent = Math.Max(1f, worldExtentRadius);
            return half / extent;
        }

        /// <summary>Maior distância XZ ao Sol (origem) entre os pontos informados, + margem para orbitar sem sair do quadro.</summary>
        public static float ComputeSystemExtent(IReadOnlyList<CosmicVec3> points, float marginRatio = 0.06f)
        {
            float max = 1f;
            if (points != null)
            {
                for (int i = 0; i < points.Count; i++)
                {
                    float r = (float)Math.Sqrt(points[i].X * points[i].X + points[i].Z * points[i].Z);
                    if (r > max) max = r;
                }
            }
            return max * (1f + Math.Max(0f, marginRatio));
        }

        public static StarMapPoint WorldToMap(float worldX, float worldZ, float panX, float panZ, float scale, float panelWidth, float panelHeight)
        {
            return new StarMapPoint(
                panelWidth * 0.5f + (worldX - panX) * scale,
                panelHeight * 0.5f - (worldZ - panZ) * scale);
        }

        public static void MapToWorld(float mapX, float mapY, float panX, float panZ, float scale, float panelWidth, float panelHeight,
            out float worldX, out float worldZ)
        {
            float s = Math.Abs(scale) < 1e-6f ? 1e-6f : scale;
            worldX = panX + (mapX - panelWidth * 0.5f) / s;
            worldZ = panZ - (mapY - panelHeight * 0.5f) / s;
        }

        public static float ClampZoom(float zoom)
        {
            if (float.IsNaN(zoom) || zoom < MinZoom) return MinZoom;
            return zoom > MaxZoom ? MaxZoom : zoom;
        }

        /// <summary>
        /// Zoom ancorado no cursor: o ponto do mundo sob o cursor continua sob o cursor depois do zoom.
        /// Retorna o novo zoom e ajusta o pan (em metros).
        /// </summary>
        public static float ZoomAroundCursor(float currentZoom, float zoomFactor, float fitScale,
            float cursorX, float cursorY, float panelWidth, float panelHeight, ref float panX, ref float panZ)
        {
            float newZoom = ClampZoom(currentZoom * zoomFactor);
            MapToWorld(cursorX, cursorY, panX, panZ, fitScale * currentZoom, panelWidth, panelHeight, out float wx, out float wz);
            float newScale = fitScale * newZoom;
            panX = wx - (cursorX - panelWidth * 0.5f) / newScale;
            panZ = wz + (cursorY - panelHeight * 0.5f) / newScale;
            return newZoom;
        }

        /// <summary>Limita o pan para que o sistema nunca suma do painel (no zoom 1 o pan volta ao Sol).</summary>
        public static void ClampPan(ref float panX, ref float panZ, float worldExtent, float zoom)
        {
            float z = ClampZoom(zoom);
            float limit = Math.Max(0f, worldExtent * (1f - 1f / z));
            float d = (float)Math.Sqrt(panX * panX + panZ * panZ);
            if (d > limit && d > 1e-4f)
            {
                float k = limit / d;
                panX *= k;
                panZ *= k;
            }
        }

        /// <summary>Raio visual (px) do planeta no mapa: proporcional ao raio real com piso/teto legíveis.</summary>
        public static float ComputeBodyMarkerRadius(float surfaceRadius, float scale, float minPx, float maxPx)
        {
            float r = surfaceRadius * scale * 3.2f;
            if (r < minPx) r = minPx;
            if (r > maxPx) r = maxPx;
            return r;
        }

        /// <summary>Índice do marcador mais próximo do cursor dentro do raio de toque (ou -1).</summary>
        public static int HitTest(IReadOnlyList<StarMapPoint> markers, IReadOnlyList<float> markerRadii, float cursorX, float cursorY, float minTouchPx = 9f)
        {
            if (markers == null) return -1;
            int best = -1;
            float bestD = float.MaxValue;
            for (int i = 0; i < markers.Count; i++)
            {
                float rad = markerRadii != null && i < markerRadii.Count ? markerRadii[i] : 0f;
                float touch = Math.Max(minTouchPx, rad + 5f);
                float dx = markers[i].X - cursorX;
                float dy = markers[i].Y - cursorY;
                float d = (float)Math.Sqrt(dx * dx + dy * dy);
                if (d <= touch && d < bestD)
                {
                    bestD = d;
                    best = i;
                }
            }
            return best;
        }

        /// <summary>Separa "Ferrum-IX (Cap. III)" em nome base "Ferrum-IX" e rótulo "CAP. III".</summary>
        public static string SplitChapterLabel(string fullName, out string chapterLabel)
        {
            chapterLabel = "";
            if (string.IsNullOrWhiteSpace(fullName)) return "";
            string name = fullName.Trim();
            int open = name.LastIndexOf('(');
            int close = name.LastIndexOf(')');
            if (open >= 0 && close > open)
            {
                string inner = name.Substring(open + 1, close - open - 1).Trim();
                if (inner.StartsWith("Cap", StringComparison.OrdinalIgnoreCase) || inner.StartsWith("Ch", StringComparison.OrdinalIgnoreCase))
                {
                    chapterLabel = inner.ToUpperInvariant();
                    name = name.Substring(0, open).Trim();
                }
            }
            return name;
        }

        /// <summary>Distância compacta: "945 m", "7,43 km" (vírgula decimal no PT) ou "7.43 km".</summary>
        public static string FormatDistance(float meters, bool english)
        {
            if (float.IsNaN(meters) || meters < 0f) meters = 0f;
            if (meters < 1000f) return ((int)Math.Round(meters)).ToString() + " m";
            float km = meters / 1000f;
            string s = km < 100f ? km.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) : km.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
            if (!english) s = s.Replace('.', ',');
            return s + " km";
        }

        /// <summary>ETA compacto: "8 s", "1 min 26 s", "12 min".</summary>
        public static string FormatEta(float seconds)
        {
            if (float.IsNaN(seconds) || float.IsInfinity(seconds)) return "--";
            int s = (int)Math.Ceiling(Math.Max(0f, seconds));
            if (s < 60) return s + " s";
            int m = s / 60;
            int rem = s % 60;
            if (m >= 10 || rem == 0) return m + " min";
            return m + " min " + rem + " s";
        }

        /// <summary>
        /// Cursor no voo: travado para pilotar com o mouse, liberado enquanto SHIFT (ou ALT) estiver pressionado,
        /// com o Mapa do Universo expandido aberto ou com algum modal que exige ponteiro.
        /// </summary>
        public static bool ShouldFreeFlightCursor(bool shiftHeld, bool altHeld, bool expandedMapOpen, bool uiPointerRequired)
        {
            return shiftHeld || altHeld || expandedMapOpen || uiPointerRequired;
        }

        /// <summary>Janela máxima (s) entre dois cliques esquerdos no Mapa do Universo expandido para contar como duplo clique (viajar).</summary>
        public const float DoubleClickWindowSeconds = 0.50f;

        /// <summary>Deslocamento máximo (px) do cursor entre o 1º e o 2º clique para reconhecer o mesmo alvo mesmo se o mapa tiver começado a focar.</summary>
        public const float DoubleClickMaxDriftPx = 28f;

        /// <summary>Pequeno atraso (s) antes de iniciar o tween de foco no 1º clique do mapa expandido para não puxar o planeta debaixo do cursor no duplo clique.</summary>
        public const float ExpandedFocusDelaySeconds = 0.24f;

        /// <summary>
        /// Resolve se um clique esquerdo no Mapa do Universo expandido completa um duplo clique de viagem
        /// sobre um planeta/hub, mesmo quando <c>PointerUpEvent.clickCount</c> volta 1 (New Input System / CapturePointer)
        /// ou quando o tween de foco deslocou o marcador após o 1º clique.
        /// Retorna o <c>BodyId</c> a ativar, ou <c>null</c> se for apenas um clique simples.
        /// </summary>
        public static string ResolveExpandedLeftClickDoubleClickTarget(
            string hitBodyId,
            int eventClickCount,
            float clickX,
            float clickY,
            float nowSeconds,
            string lastBodyId,
            float lastClickX,
            float lastClickY,
            float lastClickTimeSeconds)
        {
            float elapsed = nowSeconds - lastClickTimeSeconds;
            bool withinWindow = !string.IsNullOrEmpty(lastBodyId)
                && elapsed >= 0f
                && elapsed <= DoubleClickWindowSeconds;

            if (!string.IsNullOrEmpty(hitBodyId))
            {
                if (eventClickCount >= 2)
                    return hitBodyId;
                if (withinWindow && string.Equals(hitBodyId, lastBodyId, StringComparison.OrdinalIgnoreCase))
                    return hitBodyId;
            }

            if (withinWindow)
            {
                float dx = clickX - lastClickX;
                float dy = clickY - lastClickY;
                if (dx * dx + dy * dy <= DoubleClickMaxDriftPx * DoubleClickMaxDriftPx)
                    return lastBodyId;
            }

            return null;
        }

        /// <summary>Yaw (graus, 0 = +Z/norte, horário) do nariz da nave projetado no plano XZ — usado pelo ícone de rumo.</summary>
        public static float HeadingDegreesXZ(CosmicVec3 forward)
        {
            if (Math.Abs(forward.X) < 1e-5f && Math.Abs(forward.Z) < 1e-5f) return 0f;
            double deg = Math.Atan2(forward.X, forward.Z) * 180.0 / Math.PI;
            if (deg < 0) deg += 360.0;
            return (float)deg;
        }
    }
}
