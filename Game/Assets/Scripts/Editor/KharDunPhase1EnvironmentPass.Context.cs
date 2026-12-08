using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation;
using UnityEngine;

namespace PlanetDiscover.EditorTools
{
    // Contexto por cena: grid, biomas (pesos do chão), zonas de clima e câmeras de captura.
    public static partial class KharDunPhase1EnvironmentPass
    {
        private sealed class Shot
        {
            public string Name;
            public int Gx;
            public int Gy;
            public float Yaw;
            public float Dist;
            public float Pitch = 38f;
            /// <summary>Planos de QA bem altos: sem neblina (senão a distância apaga tudo).</summary>
            public bool NoFog;

            public Shot(string name, int gx, int gy, float yaw, float dist)
            {
                Name = name; Gx = gx; Gy = gy; Yaw = yaw; Dist = dist;
            }
        }

        private sealed class SceneCtx
        {
            public Cenario Kind;
            public int Width;
            public int Height;
            public float Ts = 1.6f;
            public float Wm => Width * Ts;
            public float Hm => Height * Ts;
            public bool IsCave => Kind != Cenario.A;
            public string FloorPrefix;
            public Func<int, int, bool> Walkable;
            public Func<int, int, float> WorldY;
            public readonly List<Shot> Shots = new List<Shot>();
            public Vector3 DefaultFocus;
            public Vector3 ArchPos;          // A: arco da entrada da caverna
            public Vector3 HearthSocketPos;  // A: fogueira do acampamento
            public bool HasHearth;
            public Vector3 BrazierPos;       // C: braseiro da Cidade do Koor
            public bool HasBrazier;
            private float[,] _distField;

            public float LightCullDistance => IsCave ? 34f : 38f;

            public static SceneCtx Create(Cenario c)
            {
                var ctx = new SceneCtx { Kind = c };
                switch (c)
                {
                    case Cenario.A:
                    {
                        var g = KharDunCenarioAGridData.Build();
                        ctx.Ts = KharDunCenarioAGridData.TileSizeMeters; // Zona A v2: 3,2 m
                        ctx.Width = KharDunCenarioAGridData.Width;
                        ctx.Height = KharDunCenarioAGridData.Height;
                        ctx.FloorPrefix = "TerrainA_";
                        ctx.Walkable = (x, y) => g.Walkable[x, y];
                        ctx.WorldY = (x, y) => g.GetWorldYAt(x, y);
                        bool hasArch = false;
                        foreach (var s in g.Sockets)
                        {
                            if (s.Name == "Socket_CaveEntrance_Arch") { ctx.ArchPos = ctx.WorldPos(s.GridX, s.GridY); hasArch = true; }
                            if (s.Name == "Socket_Camp_Hearth") { ctx.HearthSocketPos = ctx.WorldPos(s.GridX, s.GridY); ctx.HasHearth = true; }
                        }
                        if (!hasArch) ctx.ArchPos = ctx.WorldPos(67, 10);
                        ctx.DefaultFocus = ctx.WorldPos(11, 21);
                        ctx.Shots.Add(new Shot("1_deserto_nave", 11, 21, -35f, 24f));
                        ctx.Shots.Add(new Shot("1b_areia_closeup", 8, 26, -35f, 11f));
                        ctx.Shots.Add(new Shot("2_areia_pedra", 26, 20, -35f, 24f));
                        ctx.Shots.Add(new Shot("3_rocha", 45, 20, -35f, 24f));
                        ctx.Shots.Add(new Shot("4_entrada_caverna", 63, 13, 45f, 24f));
                        ctx.Shots.Add(new Shot("borda_oeste_deserto", 4, 22, 270f, 26f));
                        ctx.Shots.Add(new Shot("borda_norte_rocha", 44, 3, 0f, 26f));
                        ctx.Shots.Add(new Shot("borda_sul_zoom40", 30, 40, 180f, 40f));
                        break;
                    }
                    case Cenario.B:
                    {
                        var g = KharDunCenarioBGridData.Build();
                        ctx.Width = KharDunCenarioBGridData.Width;
                        ctx.Height = KharDunCenarioBGridData.Height;
                        ctx.FloorPrefix = "CavB_";
                        ctx.Walkable = (x, y) => g.IsWalkable(x, y, false);
                        ctx.WorldY = (x, y) => g.GetWorldYAt(x, y);
                        ctx.DefaultFocus = ctx.WorldPos(40, 15);
                        ctx.Shots.Add(new Shot("5a_caverna_entrada", 40, 15, -35f, 24f));
                        ctx.Shots.Add(new Shot("5b_caverna_pilares", 21, 15, -35f, 28f));
                        ctx.Shots.Add(new Shot("borda_norte", 22, 2, 0f, 26f));
                        ctx.Shots.Add(new Shot("borda_oeste_portal_zoom40", 6, 15, 270f, 40f));
                        break;
                    }
                    default:
                    {
                        var g = KharDunCenarioCGridData.Build();
                        ctx.Width = KharDunCenarioCGridData.Width;
                        ctx.Height = KharDunCenarioCGridData.Height;
                        ctx.FloorPrefix = "CavC_";
                        ctx.Walkable = (x, y) => g.Walkable[x, y];
                        ctx.WorldY = (x, y) => g.GetWorldYAt(x, y);
                        foreach (var s in g.Sockets)
                        {
                            if (s.Name == "Socket_KorrShelter_CriasEFeridos")
                            {
                                ctx.BrazierPos = ctx.WorldPos(s.GridX, s.GridY) + new Vector3(1.8f, 0f, 1.4f);
                                ctx.HasBrazier = true;
                            }
                        }
                        ctx.DefaultFocus = ctx.WorldPos(52, 17);
                        ctx.Shots.Add(new Shot("5c_caverna_entrada_portal", 52, 17, -35f, 24f));
                        ctx.Shots.Add(new Shot("5d_cidade_do_koor", 37, 32, -35f, 22f));
                        ctx.Shots.Add(new Shot("5e_corredor", 28, 17, -35f, 24f));
                        ctx.Shots.Add(new Shot("5f_boss_magma", 8, 22, -52f, 26f));
                        ctx.Shots.Add(new Shot("borda_oeste_zoom40", 4, 22, 270f, 40f));
                        break;
                    }
                }
                ctx.BuildDistanceField();
                return ctx;
            }

            public Vector3 WorldPos(int gx, int gy)
            {
                gx = Mathf.Clamp(gx, 0, Width - 1);
                gy = Mathf.Clamp(gy, 0, Height - 1);
                return new Vector3((gx + 0.5f) * Ts, WorldY(gx, gy), ((Height - 1) - gy + 0.5f) * Ts);
            }

            /// <summary>Distância (em tiles) até o tile bloqueado mais próximo (BFS 8 vizinhos). Usada na oclusão falsa do chão.</summary>
            private void BuildDistanceField()
            {
                _distField = new float[Width, Height];
                var q = new Queue<Vector2Int>();
                for (int x = 0; x < Width; x++)
                for (int y = 0; y < Height; y++)
                {
                    if (!Walkable(x, y)) { _distField[x, y] = 0f; q.Enqueue(new Vector2Int(x, y)); }
                    else _distField[x, y] = float.MaxValue;
                }
                while (q.Count > 0)
                {
                    Vector2Int cur = q.Dequeue();
                    float d0 = _distField[cur.x, cur.y];
                    for (int dx = -1; dx <= 1; dx++)
                    for (int dy = -1; dy <= 1; dy++)
                    {
                        if (dx == 0 && dy == 0) continue;
                        int nx = cur.x + dx, ny = cur.y + dy;
                        if (nx < 0 || ny < 0 || nx >= Width || ny >= Height) continue;
                        float nd = d0 + ((dx != 0 && dy != 0) ? 1.4142f : 1f);
                        if (nd < _distField[nx, ny])
                        {
                            _distField[nx, ny] = nd;
                            q.Enqueue(new Vector2Int(nx, ny));
                        }
                    }
                }
                for (int x = 0; x < Width; x++)
                for (int y = 0; y < Height; y++)
                    if (_distField[x, y] == float.MaxValue) _distField[x, y] = 8f;
            }

            public float DistToBlockedAt(float wx, float wz)
            {
                float fx = wx / Ts - 0.5f;
                float fy = (Height - 1) - (wz / Ts - 0.5f);
                int x0 = Mathf.Clamp(Mathf.FloorToInt(fx), 0, Width - 1);
                int y0 = Mathf.Clamp(Mathf.FloorToInt(fy), 0, Height - 1);
                int x1 = Mathf.Min(x0 + 1, Width - 1);
                int y1 = Mathf.Min(y0 + 1, Height - 1);
                float tx = Mathf.Clamp01(fx - x0);
                float ty = Mathf.Clamp01(fy - y0);
                float a = Mathf.Lerp(_distField[x0, y0], _distField[x1, y0], tx);
                float b = Mathf.Lerp(_distField[x0, y1], _distField[x1, y1], tx);
                return Mathf.Lerp(a, b, ty);
            }

            /// <summary>Pesos de bioma no ponto do mundo: x = areia, y = caverna (rocha = 1 - x - y). Contínuo = sem emenda.</summary>
            public Vector2 Biome(float wx, float wz)
            {
                switch (Kind)
                {
                    case Cenario.A:
                    {
                        float n1 = (Mathf.PerlinNoise(wx * 0.045f + 11.3f, wz * 0.045f + 3.7f) - 0.5f) * 14f;
                        float n2 = (Mathf.PerlinNoise(wx * 0.17f + 5.1f, wz * 0.17f + 9.2f) - 0.5f) * 4f;
                        float xs = wx + n1 + n2;
                        // Deserto até ~30 m, mistura areia/pedra até ~62 m, depois só rocha (o grid A tem 115 m de largura).
                        float sand = 1f - Smooth01((xs - 30f) / 32f);
                        float dArch = Vector2.Distance(new Vector2(wx, wz), new Vector2(ArchPos.x, ArchPos.z));
                        float caveArch = 0.85f * (1f - Smooth01((dArch - 5f) / 16f));
                        float east = 0.25f * Smooth01((xs - 90f) / 25f);
                        float cave = Mathf.Clamp01(Mathf.Max(caveArch, east));
                        sand = Mathf.Min(sand, 1f - cave);
                        return new Vector2(sand, cave);
                    }
                    case Cenario.B:
                    {
                        float n = Mathf.PerlinNoise(wx * 0.08f + 2.3f, wz * 0.08f + 7.1f);
                        float cave = Mathf.Clamp01(0.62f + (n - 0.5f) * 0.9f);
                        cave *= Mathf.Lerp(1f, 0.55f, Smooth01((wx - 58f) / 14f)); // escada de entrada (leste) mais "pedra"
                        return new Vector2(0f, cave);
                    }
                    default:
                    {
                        float n = Mathf.PerlinNoise(wx * 0.08f + 4.9f, wz * 0.08f + 1.3f);
                        return new Vector2(0f, Mathf.Clamp01(0.66f + (n - 0.5f) * 0.9f));
                    }
                }
            }

            /// <summary>Distância (m) do ponto até o retângulo do grid (0 dentro).</summary>
            public float DistOutside(float wx, float wz)
            {
                float dx = Mathf.Max(0f, Mathf.Max(-wx, wx - Wm));
                float dz = Mathf.Max(0f, Mathf.Max(-wz, wz - Hm));
                return Mathf.Sqrt(dx * dx + dz * dz);
            }

            /// <summary>Altura do chão fora do grid: no A a cratera sobe em tigela; na caverna quase plano.</summary>
            /// <summary>AAA Fase 1: Zona A v2 assenta os anéis de borda na malha real das montanhas (HeightField).</summary>
            public Func<float, float, float> GroundOverride;

            public float RingGroundY(float wx, float wz)
            {
                if (GroundOverride != null) return GroundOverride(wx, wz);
                float d = DistOutside(wx, wz);
                if (Kind == Cenario.A) return -0.06f + 0.012f * Mathf.Pow(d, 1.6f);
                return -0.06f + 0.02f * d;
            }

            public KharDunAtmosphereKey[] AtmosphereKeys()
            {
                switch (Kind)
                {
                    case Cenario.A:
                        return new[]
                        {
                            Key("1_Deserto", 15f, new Color(1.00f, 0.88f, 0.70f), 1.65f, new Vector3(40f, -60f, 0f), 0.80f,
                                new Color(0.52f, 0.50f, 0.47f), new Color(0.46f, 0.38f, 0.29f), new Color(0.30f, 0.23f, 0.16f),
                                new Color(0.80f, 0.67f, 0.50f), 0.0085f, 0.05f, 4f, 10f, new Color(1.00f, 0.97f, 0.92f), 0.16f),
                            Key("2_AreiaPedra", 46f, new Color(1.00f, 0.86f, 0.70f), 1.50f, new Vector3(42f, -58f, 0f), 0.82f,
                                new Color(0.44f, 0.43f, 0.42f), new Color(0.38f, 0.32f, 0.26f), new Color(0.22f, 0.18f, 0.14f),
                                new Color(0.66f, 0.57f, 0.46f), 0.0095f, 0.00f, 0f, 12f, new Color(1.00f, 0.98f, 0.95f), 0.18f),
                            Key("3_Rocha", 77f, new Color(0.98f, 0.84f, 0.70f), 1.30f, new Vector3(44f, -55f, 0f), 0.85f,
                                new Color(0.34f, 0.34f, 0.36f), new Color(0.27f, 0.24f, 0.21f), new Color(0.14f, 0.12f, 0.10f),
                                new Color(0.46f, 0.41f, 0.36f), 0.0105f, -0.05f, -4f, 14f, new Color(1.00f, 0.98f, 0.96f), 0.22f),
                            Key("4_EntradaCaverna", 104f, new Color(0.90f, 0.80f, 0.70f), 1.15f, new Vector3(48f, -50f, 0f), 0.88f,
                                new Color(0.26f, 0.27f, 0.30f), new Color(0.18f, 0.18f, 0.19f), new Color(0.08f, 0.08f, 0.09f),
                                new Color(0.16f, 0.16f, 0.18f), 0.0130f, -0.02f, -8f, 16f, new Color(0.95f, 0.97f, 1.00f), 0.28f)
                        };
                    case Cenario.B:
                        return CaveReadable(new[]
                        {
                            Key("5_CavernaFunda", 20f, new Color(0.55f, 0.68f, 0.95f), 0.18f, new Vector3(60f, -30f, 0f), 0.90f,
                                new Color(0.10f, 0.13f, 0.19f), new Color(0.06f, 0.08f, 0.12f), new Color(0.03f, 0.035f, 0.05f),
                                new Color(0.035f, 0.045f, 0.07f), 0.016f, -0.08f, -10f, 18f, new Color(0.90f, 0.95f, 1.00f), 0.32f),
                            Key("5_CavernaEntrada", 66f, new Color(0.70f, 0.78f, 0.95f), 0.30f, new Vector3(55f, -40f, 0f), 0.90f,
                                new Color(0.14f, 0.16f, 0.20f), new Color(0.09f, 0.10f, 0.13f), new Color(0.04f, 0.045f, 0.06f),
                                new Color(0.06f, 0.065f, 0.08f), 0.014f, -0.06f, -8f, 16f, new Color(0.94f, 0.97f, 1.00f), 0.28f)
                        });
                    default:
                        return CaveReadable(new[]
                        {
                            // QA 29/11: ambiente menos vermelho (cinza-violeta frio) — o quente vem da lava (rebote + brasas), não do ar.
                            Key("5_BossMagma", 12f, new Color(1.00f, 0.66f, 0.42f), 0.20f, new Vector3(58f, 60f, 0f), 0.90f,
                                new Color(0.105f, 0.10f, 0.12f), new Color(0.08f, 0.072f, 0.08f), new Color(0.05f, 0.04f, 0.038f),
                                new Color(0.05f, 0.04f, 0.045f), 0.015f, -0.02f, -10f, 16f, new Color(1.00f, 0.97f, 0.96f), 0.30f),
                            Key("5_CidadeKoor", 62f, new Color(0.80f, 0.74f, 0.90f), 0.20f, new Vector3(60f, -30f, 0f), 0.90f,
                                new Color(0.13f, 0.12f, 0.15f), new Color(0.09f, 0.08f, 0.09f), new Color(0.04f, 0.035f, 0.035f),
                                new Color(0.05f, 0.045f, 0.06f), 0.015f, -0.06f, -8f, 16f, new Color(0.97f, 0.96f, 1.00f), 0.30f),
                            Key("5_EntradaPortal", 86f, new Color(0.62f, 0.66f, 0.95f), 0.18f, new Vector3(60f, -30f, 0f), 0.90f,
                                new Color(0.10f, 0.11f, 0.18f), new Color(0.06f, 0.07f, 0.11f), new Color(0.03f, 0.03f, 0.05f),
                                new Color(0.04f, 0.04f, 0.07f), 0.016f, -0.08f, -10f, 18f, new Color(0.92f, 0.94f, 1.00f), 0.32f)
                        });
                }
            }

            /// <summary>Ganho de legibilidade da caverna (QA 29/11): os valores do plano davam quadro quase preto
            /// (luminância média 0,4–9 de 255). Estilo Diablo: escuro, mas o chão e as paredes perto do herói ainda leem;
            /// os cristais/fogo continuam sendo as manchas de luz principais.</summary>
            private const float CaveSunGain = 3.5f;
            private const float CaveAmbientGain = 3.4f;
            private const float CaveExposureAdd = 0.55f;
            private const float CaveContrastAdd = -6f;
            private const float CaveFogGain = 0.7f;

            private static KharDunAtmosphereKey[] CaveReadable(KharDunAtmosphereKey[] keys)
            {
                for (int i = 0; i < keys.Length; i++)
                {
                    var k = keys[i];
                    k.SunIntensity *= CaveSunGain;
                    k.AmbientSky *= CaveAmbientGain;
                    k.AmbientEquator *= CaveAmbientGain;
                    k.AmbientGround *= CaveAmbientGain;
                    k.PostExposure += CaveExposureAdd;
                    k.Contrast += CaveContrastAdd;
                    k.FogDensity *= CaveFogGain;
                    keys[i] = k;
                }
                return keys;
            }

            private static KharDunAtmosphereKey Key(string name, float axis, Color sunCol, float sunI, Vector3 sunEuler, float shadow,
                Color sky, Color eq, Color ground, Color fog, float fogDensity, float exposure, float saturation, float contrast,
                Color filter, float vignette)
            {
                return new KharDunAtmosphereKey
                {
                    Name = name,
                    AxisValue = axis,
                    SunColor = sunCol,
                    SunIntensity = sunI,
                    SunEuler = sunEuler,
                    SunShadowStrength = shadow,
                    AmbientSky = sky,
                    AmbientEquator = eq,
                    AmbientGround = ground,
                    FogColor = fog,
                    FogDensity = fogDensity,
                    PostExposure = exposure,
                    Saturation = saturation,
                    Contrast = contrast,
                    ColorFilter = filter,
                    Vignette = vignette
                };
            }
        }
    }
}
