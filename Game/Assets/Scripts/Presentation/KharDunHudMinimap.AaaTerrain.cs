using PlanetDiscover.Core.Navigation;
using PlanetDiscover.Presentation.UI;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Ponte de tema por bioma, relevo organico esculpido e nevoa atmosferica cartografica do minimapa.
    /// </summary>
    public sealed partial class KharDunHudMinimap
    {
        private void ResolveCurrentPalette()
        {
            _activePalette = KharDunMapThemeCatalog.Resolve(_src != null ? _src.ZoneTitle : null, _src != null && _src.IsCave);
        }

        private void BuildAaaRelief(WalkGridNavGraph nav)
        {
            if (_reliefTex != null) { DestroyTex(_reliefTex); _reliefTex = null; }
            if (_shadowTex != null) { DestroyTex(_shadowTex); _shadowTex = null; }
            if (nav == null) return;
            if (_activePalette.FogUnexplored.a <= 0.001f) ResolveCurrentPalette();

            KharDunMapCartography.BuildOrganicRelief(nav, PadCells, _activePalette, out _reliefTex, out _shadowTex);

            if (_shadow != null)
            {
                _shadow.texture = _shadowTex;
                _shadow.color = _activePalette.ReliefShadow;
            }
            if (_wallSide != null)
            {
                _wallSide.texture = _reliefTex;
                _wallSide.color = _activePalette.ReliefSide;
            }
            if (_wallTop != null)
            {
                _wallTop.texture = _reliefTex;
                _wallTop.color = _activePalette.ReliefTop;
            }
        }

        private void PlaceAaaRelief(float imgW, float imgH, float yaw, Rect uv, float pxPerCell, bool expanded)
        {
            if (_wallTop == null || _wallSide == null || _shadow == null) return;
            bool hasRelief = _reliefTex != null;
            bool hasShadow = hasRelief && _shadowTex != null;
            if (_shadow.gameObject.activeSelf != hasShadow) _shadow.gameObject.SetActive(hasShadow);
            if (_wallSide.gameObject.activeSelf != hasRelief) _wallSide.gameObject.SetActive(hasRelief);
            if (_wallTop.gameObject.activeSelf != hasRelief) _wallTop.gameObject.SetActive(hasRelief);
            if (!hasRelief) return;
            if (_activePalette.FogUnexplored.a <= 0.001f) ResolveCurrentPalette();

            // Altura moderada com luz do noroeste e parallax contido: relevo esculpido e ancorado ao solo.
            float H = expanded ? Mathf.Clamp(pxPerCell * 0.42f, 2.0f, 8.5f) : 1.25f;
            Vector2 par = expanded ? _parallax : Vector2.zero;

            if (hasShadow)
            {
                PlaceMapLayer(_shadow, imgW, imgH, yaw, uv);
                _shadow.rectTransform.anchoredPosition = new Vector2(
                    H * 0.92f - par.x * H * 0.38f,
                    -H * 1.08f - par.y * H * 0.24f);
                Color shadowCol = _activePalette.ReliefShadow;
                shadowCol.a = expanded ? 0.50f : 0.34f;
                _shadow.color = shadowCol;
            }

            PlaceMapLayer(_wallSide, imgW, imgH, yaw, uv);
            _wallSide.rectTransform.anchoredPosition = new Vector2(
                H * 0.08f - par.x * H * 0.14f,
                -H * 0.12f - par.y * H * 0.10f);
            _wallSide.color = _activePalette.ReliefSide;

            PlaceMapLayer(_wallTop, imgW, imgH, yaw, uv);
            _wallTop.rectTransform.anchoredPosition = new Vector2(
                -H * 0.18f - par.x * H * 0.52f,
                H * 0.85f - par.y * H * 0.38f);
            _wallTop.color = _activePalette.ReliefTop;
        }

        private void RebuildAaaFogTexture()
        {
            if (_fogTex == null || _fogCells == null || _fogPx == null) return;
            int total = _texW * _texH;
            if (_fogCells.Length < total || _fogPx.Length < total) return;
            if (_activePalette.FogUnexplored.a <= 0.001f) ResolveCurrentPalette();

            Color fogBase = _activePalette.FogUnexplored;
            Color fogDot = _activePalette.FogDot;
            Color fogFrontier = _activePalette.FogFrontier;

            float baseR = Mathf.Clamp01(fogBase.r) * 255f;
            float baseG = Mathf.Clamp01(fogBase.g) * 255f;
            float baseB = Mathf.Clamp01(fogBase.b) * 255f;

            // Pontos cartograficos sutis a cada 8 celulas (com estrela discreta a cada 16 celulas).
            float dotLum = 0.299f * fogDot.r + 0.587f * fogDot.g + 0.114f * fogDot.b;
            float dotAlpha = fogDot.a > 0.01f ? Mathf.Clamp01(fogDot.a) : 0.35f;
            float dotMix = dotLum > 0.45f && dotAlpha > 0.65f ? dotAlpha * 0.24f : dotAlpha;
            float dotR = Mathf.Lerp(baseR, Mathf.Clamp01(fogDot.r) * 255f, dotMix);
            float dotG = Mathf.Lerp(baseG, Mathf.Clamp01(fogDot.g) * 255f, dotMix);
            float dotB = Mathf.Lerp(baseB, Mathf.Clamp01(fogDot.b) * 255f, dotMix);

            float starMix = Mathf.Clamp01(dotMix * 1.45f);
            float starR = Mathf.Lerp(baseR, Mathf.Clamp01(fogDot.r) * 255f, starMix);
            float starG = Mathf.Lerp(baseG, Mathf.Clamp01(fogDot.g) * 255f, starMix);
            float starB = Mathf.Lerp(baseB, Mathf.Clamp01(fogDot.b) * 255f, starMix);

            // Nevoa luminosa sutil (ouro ou mineral-teal conforme o bioma) na fronteira de descoberta.
            float frontLum = 0.299f * fogFrontier.r + 0.587f * fogFrontier.g + 0.114f * fogFrontier.b;
            float frontAlpha = fogFrontier.a > 0.01f ? Mathf.Clamp01(fogFrontier.a) : 0.45f;
            float frontMix = frontLum > 0.45f && frontAlpha > 0.70f ? frontAlpha * 0.42f : frontAlpha * 0.80f;
            float frontR = Mathf.Clamp01(fogFrontier.r) * 255f;
            float frontG = Mathf.Clamp01(fogFrontier.g) * 255f;
            float frontB = Mathf.Clamp01(fogFrontier.b) * 255f;

            float[] vision = _visionCells;
            int visLen = vision != null ? vision.Length : 0;

            for (int y = 0; y < _texH; y++)
            {
                int row = y * _texW;
                bool yDot = (y & 7) == 0;
                bool yStar = (y & 15) == 0;
                for (int x = 0; x < _texW; x++)
                {
                    int i = row + x;
                    float exp = _fogCells[i];

                    if (exp <= 0.01f)
                    {
                        // 100% opaco (alpha = 255): zero vazamento de terreno/paredes antes da exploracao.
                        if (yDot && (x & 7) == 0)
                        {
                            bool star = yStar && (x & 15) == 0;
                            _fogPx[i] = new Color32(
                                (byte)Mathf.Clamp(Mathf.RoundToInt(star ? starR : dotR), 0, 255),
                                (byte)Mathf.Clamp(Mathf.RoundToInt(star ? starG : dotG), 0, 255),
                                (byte)Mathf.Clamp(Mathf.RoundToInt(star ? starB : dotB), 0, 255),
                                255);
                        }
                        else
                        {
                            float grain = (Hash(x, y) - 0.5f) * 3.5f + (Hash(x >> 2, y >> 2) - 0.5f) * 5.0f;
                            _fogPx[i] = new Color32(
                                (byte)Mathf.Clamp(Mathf.RoundToInt(baseR + grain * 0.90f), 0, 255),
                                (byte)Mathf.Clamp(Mathf.RoundToInt(baseG + grain * 0.92f), 0, 255),
                                (byte)Mathf.Clamp(Mathf.RoundToInt(baseB + grain * 1.05f), 0, 255),
                                255);
                        }
                    }
                    else
                    {
                        float vis = (i < visLen) ? vision[i] : exp;
                        float expClamped = Mathf.Clamp01(exp);
                        float visFade = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(vis));

                        // Transicao suave: inexplorado (255) -> memoria visitada (~88) -> visao ativa (0).
                        float baseAlpha = Mathf.Lerp(255f, 88f, expClamped);
                        float finalAlpha = baseAlpha * (1f - visFade);

                        float frontier = exp < 0.85f ? Mathf.Sin(Mathf.Clamp01(exp / 0.85f) * Mathf.PI) : 0f;
                        float wisp = frontier * frontier * frontMix;

                        byte r = (byte)Mathf.Clamp(Mathf.RoundToInt(Mathf.Lerp(baseR, frontR, wisp)), 0, 255);
                        byte g = (byte)Mathf.Clamp(Mathf.RoundToInt(Mathf.Lerp(baseG, frontG, wisp)), 0, 255);
                        byte b = (byte)Mathf.Clamp(Mathf.RoundToInt(Mathf.Lerp(baseB, frontB, wisp)), 0, 255);
                        byte a = (byte)Mathf.Clamp(Mathf.RoundToInt(finalAlpha), 0, 255);
                        _fogPx[i] = new Color32(r, g, b, a);
                    }
                }
            }

            _fogTex.SetPixels32(_fogPx);
            _fogTex.Apply(false, false);
        }
    }
}
