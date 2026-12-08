using System;
using System.Collections.Generic;
using PlanetDiscover.Presentation;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.EditorTools
{
    // Luzes (1 sol, tetos, flicker/pulso, orçamento) e chão com mistura de bioma por vértice.
    public static partial class KharDunPhase1EnvironmentPass
    {
        private static Light RebalanceLights(SceneCtx ctx)
        {
            var lights = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Light sun = null;
            var extraDirectionals = new List<Light>();
            foreach (var l in lights)
            {
                if (l == null || l.type != LightType.Directional) continue;
                if (sun == null)
                {
                    sun = l;
                }
                else if (sun.shadows == LightShadows.None && l.shadows != LightShadows.None)
                {
                    extraDirectionals.Add(sun);
                    sun = l;
                }
                else
                {
                    extraDirectionals.Add(l);
                }
            }
            if (sun == null)
            {
                var env = GameObject.Find("00_Lighting_Camera_PostFX");
                var go = new GameObject("DirectionalLight_Sun");
                if (env != null) go.transform.SetParent(env.transform, false);
                sun = go.AddComponent<Light>();
                sun.type = LightType.Directional;
            }
            // Só 1 direcional: a 2ª "fill" deixava tudo chapado (PROPOSTA_MAPA §2.2 e §4.4).
            foreach (var d in extraDirectionals)
            {
                if (d == null) continue;
                if (d.GetComponents<Component>().Length <= 2) UnityEngine.Object.DestroyImmediate(d.gameObject);
                else d.enabled = false;
            }
            sun.name = ctx.IsCave ? "DirectionalLight_CaveFill_EnvFase1" : "DirectionalLight_DesertSun_EnvFase1";
            sun.shadows = LightShadows.Soft;
            sun.shadowBias = 0.04f;
            sun.shadowNormalBias = 0.35f;
            // QA 29/11: com os paredões grandes do anel, o near plane padrão (0,2) "achatava" (pancaking) os triângulos
            // enormes fora da cascata e sombreava o deserto inteiro com listras. 10 m resolve sem perder sombra perto.
            sun.shadowNearPlane = 10f;

            int kept = 0, removed = 0;
            foreach (var l in lights)
            {
                if (l == null || l.type != LightType.Point) continue;
                if (IsUnder(l.transform, EnvRootName)) continue;
                Vector3 p = l.transform.position;
                string n = l.gameObject.name;

                float capI, capR, priority = 1f;
                KharDunEnvLight.Mode mode = KharDunEnvLight.Mode.CrystalPulse;
                bool isHearth = n.IndexOf("Hearth", StringComparison.OrdinalIgnoreCase) >= 0;
                bool isMagma = n.IndexOf("Magma", StringComparison.OrdinalIgnoreCase) >= 0;
                bool isPortal = n.IndexOf("Portal", StringComparison.OrdinalIgnoreCase) >= 0;
                bool isGameplay = n.StartsWith("Light_Socket_", StringComparison.Ordinal)
                                  || n.IndexOf("Checkpoint", StringComparison.OrdinalIgnoreCase) >= 0
                                  || n.IndexOf("Chest", StringComparison.OrdinalIgnoreCase) >= 0;

                if (ctx.Kind == Cenario.A)
                {
                    bool sunny = p.x < 62f;
                    // Luzes de "arena" sob sol forte não aparecem e só custam: saem do deserto e da mistura (o cristal emissivo fica).
                    if (sunny && n.StartsWith("Light_Arena_", StringComparison.Ordinal))
                    {
                        UnityEngine.Object.DestroyImmediate(l.gameObject);
                        removed++;
                        continue;
                    }
                    if (p.x < 62f) { capI = 2.5f; capR = 9f; }
                    else if (p.x < 92f) { capI = 3.0f; capR = 10f; }
                    else { capI = 4.5f; capR = 13f; }
                    if (ctx.Biome(p.x, p.z).x > 0.5f) capI = Mathf.Min(capI, 2.2f);
                }
                else if (ctx.Kind == Cenario.B)
                {
                    capI = 5.0f;
                    capR = 14f;
                }
                else
                {
                    bool boss = n.IndexOf("Boss", StringComparison.OrdinalIgnoreCase) >= 0 || isMagma;
                    capI = boss ? 7.0f : 5.5f;
                    capR = boss ? 18f : 15f;
                }
                if (isPortal)
                {
                    capI = Mathf.Max(capI, 8f);
                    capR = Mathf.Max(capR, 18f);
                    priority = 3f;
                }

                if (isHearth)
                {
                    mode = UseRealFireInCamps ? KharDunEnvLight.Mode.Fire : KharDunEnvLight.Mode.CrystalPulse;
                    if (UseRealFireInCamps)
                    {
                        l.color = new Color(1.0f, 0.58f, 0.26f);
                        capI = 3.2f;
                        capR = 9f;
                    }
                    priority = 2.5f;
                }
                else if (isMagma)
                {
                    mode = KharDunEnvLight.Mode.Magma;
                    priority = 2f;
                }
                else if (isGameplay)
                {
                    mode = KharDunEnvLight.Mode.Steady;
                    priority = 2f;
                }

                l.intensity = Mathf.Min(l.intensity, capI);
                l.range = Mathf.Min(l.range, capR);
                if (isHearth && UseRealFireInCamps)
                {
                    l.intensity = capI; // fogo: valor fixo (não só teto), alcance maior que o do cristal antigo
                    l.range = capR;
                }
                l.shadows = LightShadows.None;

                var envLight = l.GetComponent<KharDunEnvLight>();
                if (envLight == null) envLight = l.gameObject.AddComponent<KharDunEnvLight>();
                envLight.LightMode = mode;
                envLight.BaseIntensity = l.intensity;
                envLight.BaseRange = l.range;
                envLight.CullDistance = ctx.LightCullDistance;
                envLight.Priority = priority;
                kept++;
            }
            Debug.Log($"[EnvFase1] Cenário {ctx.Kind}: {kept} luzes pontuais ajustadas, {removed} removidas (arena sob sol).");
            return sun;
        }

        // ---------------------------------------------------------------------------------
        // CHÃO
        // ---------------------------------------------------------------------------------
        private static Shader LoadGroundShader()
        {
            var sh = AssetDatabase.LoadAssetAtPath<Shader>(GroundShaderPath);
            if (sh == null) sh = Shader.Find(GroundShaderName);
            if (sh == null)
            {
                Debug.LogError("[EnvFase1] Shader de chão não encontrado: " + GroundShaderPath);
                return null;
            }
            if (ShaderUtil.ShaderHasError(sh))
            {
                Debug.LogError("[EnvFase1] Shader de chão com erro de compilação; usando URP/Lit de fallback.");
                return null;
            }
            return sh;
        }

        private static Texture2D Tex(string path) => AssetDatabase.LoadAssetAtPath<Texture2D>(path);

        private static Material GetOrCreateMaterial(string name, Shader shader, Action<Material> configure)
        {
            string path = $"{MatDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(shader) { name = name, enableInstancing = true };
                configure(m);
                AssetDatabase.CreateAsset(m, path);
            }
            else
            {
                if (m.shader != shader) m.shader = shader;
                m.enableInstancing = true;
                configure(m);
                EditorUtility.SetDirty(m);
            }
            return m;
        }

        private static void SetLayer(Material m, string prefix, string albedo, string normal, Color tint, float tiling, float smooth)
        {
            m.SetTexture($"_{prefix}Map", Tex(albedo));
            m.SetTexture($"_{prefix}Normal", Tex(normal));
            m.SetColor($"_{prefix}Tint", tint);
            m.SetFloat($"_{prefix}Tiling", tiling);
            m.SetFloat($"_{prefix}Smoothness", smooth);
        }

        private static Material GroundMaterial(SceneCtx ctx, bool cliff)
        {
            var sh = LoadGroundShader();
            string name = $"Mat_EnvF1_{(cliff ? "Cliff" : "Ground")}_{ctx.Kind}";
            if (sh == null)
            {
                var lit = Shader.Find("Universal Render Pipeline/Lit");
                return GetOrCreateMaterial(name + "_Fallback", lit, m =>
                {
                    m.SetTexture("_BaseMap", Tex(ctx.IsCave ? TexBasalt : TexSlate));
                    m.SetTexture("_BumpMap", Tex(ctx.IsCave ? TexBasaltN : TexSlateN));
                    m.SetFloat("_BumpScale", 0.5f);
                    m.EnableKeyword("_NORMALMAP");
                    m.SetColor("_BaseColor", ctx.IsCave ? new Color(0.55f, 0.6f, 0.7f) : new Color(1.0f, 0.88f, 0.74f));
                    m.SetFloat("_Smoothness", 0.2f);
                    m.SetFloat("_Metallic", 0f);
                });
            }

            return GetOrCreateMaterial(name, sh, m =>
            {
                m.SetTexture("_BaseMap", Tex(TexSlate));
                m.SetColor("_BaseColor", Color.white);
                if (ctx.Kind == Cenario.A)
                {
                    if (!cliff)
                    {
                        SetLayer(m, "Sand", TexSand, TexSandN, new Color(1.00f, 0.86f, 0.68f), 0.80f, 0.10f);
                        SetLayer(m, "Rock", TexSlate, TexSlateN, new Color(1.30f, 1.10f, 0.92f), 0.64f, 0.20f);
                        SetLayer(m, "Cave", TexBasalt, TexBasaltN, new Color(0.62f, 0.68f, 0.78f), 0.67f, 0.28f);
                        m.SetColor("_VeinGlowColor", new Color(0.03f, 0.21f, 0.25f));
                        m.SetFloat("_NormalStrength", 0.55f);
                        m.SetFloat("_KindBrightness", 0.18f);
                        m.SetFloat("_AOStrength", 0.75f);
                        // QA 29/11 (rocha/areia): frestas escuras + topos claros, manchas de cascalho quente,
                        // areia com 2ª escala girada e pontinhos pretos clareados por manchas.
                        m.SetTexture("_Rock2Map", Tex(TexSoil));
                        m.SetTexture("_Rock2Normal", Tex(TexSoilN));
                        // Solo tem luma ~0,29 como a ardósia: tint >1 para as manchas quentes clarearem, não escurecerem o chão.
                        m.SetColor("_Rock2Tint", new Color(1.25f, 1.05f, 0.85f));
                        m.SetFloat("_Rock2Tiling", 0.9f);
                        m.SetFloat("_Rock2Mix", 0.45f);
                        m.SetFloat("_RockCavity", 0.75f);
                        m.SetFloat("_SandAntiTile", 0.8f);
                        m.SetFloat("_SandDetailScale", 0.43f);
                        m.SetFloat("_SandDotLift", 0.85f);
                    }
                    else
                    {
                        SetLayer(m, "Sand", TexTerracotta, TexTerracottaN, new Color(0.92f, 0.80f, 0.70f), 0.50f, 0.12f);
                        SetLayer(m, "Rock", TexSlate, TexSlateN, new Color(1.05f, 0.92f, 0.80f), 0.50f, 0.18f);
                        SetLayer(m, "Cave", TexBasalt, TexBasaltN, new Color(0.45f, 0.50f, 0.58f), 0.55f, 0.24f);
                        m.SetColor("_VeinGlowColor", new Color(0.02f, 0.14f, 0.17f));
                        m.SetFloat("_NormalStrength", 0.80f);
                        m.SetFloat("_KindBrightness", 0f);
                        m.SetFloat("_AOStrength", 0.85f);
                        m.SetFloat("_RockCavity", 0.55f);
                        m.SetFloat("_SandAntiTile", 0.5f);
                    }
                }
                else
                {
                    float wallDim = cliff ? 0.70f : 1f;
                    SetLayer(m, "Sand", TexSand, TexSandN, new Color(0.70f, 0.64f, 0.56f) * wallDim, 0.80f, 0.10f);
                    // QA 29/11: albedo +35% e veio ciano ~1/3 — antes o chão virava preto com rede neon por cima.
                    SetLayer(m, "Rock", TexSlate, TexSlateN, new Color(0.84f, 0.89f, 1.00f) * wallDim, 0.60f, 0.26f);
                    SetLayer(m, "Cave", TexBasalt, TexBasaltN, new Color(0.80f, 0.86f, 1.00f) * wallDim, 0.67f, 0.32f);
                    m.SetColor("_VeinGlowColor", cliff ? new Color(0.02f, 0.12f, 0.15f) : new Color(0.025f, 0.18f, 0.21f));
                    m.SetFloat("_NormalStrength", cliff ? 0.8f : 0.6f);
                    m.SetFloat("_KindBrightness", cliff ? 0f : 0.15f);
                    m.SetFloat("_AOStrength", 0.8f);
                    m.SetFloat("_RockCavity", 0.45f);
                    if (cliff)
                    {
                        // Paredes da caverna: pé escuro, topo mais claro + borda fria sutil contra o teto preto.
                        m.SetVector("_HeightGradY", new Vector4(-1.5f, 3.5f, 0f, 0f));
                        m.SetFloat("_HeightGradDark", 0.28f);
                        m.SetColor("_TopRimColor", new Color(0.010f, 0.015f, 0.022f));
                    }
                }
                m.SetFloat("_VeinDesaturate", ctx.IsCave ? 0.35f : 0.6f);
                m.SetFloat("_HeightBlend", 1.2f);
                m.SetFloat("_BlendDepth", 0.22f);
                m.SetFloat("_MacroTiling", 0.035f);
                m.SetFloat("_MacroStrength", 0.22f);
            });
        }

        private static bool IsWallMeshName(string n) =>
            n.Contains("CliffRock") || n.Contains("CavernWall") || n.Contains("AbyssPrecipice") || n.Contains("CavernRock");

        private static void ApplyGroundBlend(SceneCtx ctx)
        {
            Material floorMat = GroundMaterial(ctx, cliff: false);
            Material wallMat = GroundMaterial(ctx, cliff: true);
            Shader blend = floorMat != null ? floorMat.shader : null;

            var filters = UnityEngine.Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            int touched = 0;
            foreach (var mf in filters)
            {
                if (mf == null || IsUnder(mf.transform, EnvRootName)) continue;
                string n = mf.gameObject.name;
                bool isFloor = n.StartsWith(ctx.FloorPrefix, StringComparison.Ordinal);
                bool isSkirt = n.Contains("Skirt");
                if (!isFloor && !isSkirt) continue;
                if (n.Contains("MagmaRift")) continue; // lava do Cenário C fica como está

                var mr = mf.GetComponent<MeshRenderer>();
                var mesh = mf.sharedMesh;
                if (mr == null || mesh == null) continue;
                if (!mesh.isReadable)
                {
                    Debug.LogWarning($"[EnvFase1] Malha sem leitura, pulando: {n}");
                    continue;
                }

                bool wall = isSkirt || IsWallMeshName(n);
                bool abyss = n.Contains("AbyssPrecipice") || (isSkirt && ctx.IsCave);

                // Brilho por tipo de tile (canal B): lido do tint antigo do dresser (arenas mais claras etc.).
                Color[] oldColors = mesh.colors;
                bool alreadyBlended = blend != null && mr.sharedMaterial != null && mr.sharedMaterial.shader == blend
                                      && oldColors != null && oldColors.Length == mesh.vertexCount;
                float kindB = 0.5f;
                if (!alreadyBlended && mr.sharedMaterial != null && mr.sharedMaterial.HasProperty("_BaseColor"))
                {
                    Color old = mr.sharedMaterial.GetColor("_BaseColor");
                    float lum = old.r * 0.299f + old.g * 0.587f + old.b * 0.114f;
                    kindB = wall ? 0.5f : Mathf.Clamp01(0.5f + (lum - 0.76f) * 2.5f);
                }
                if (abyss) kindB = 0f;

                var verts = mesh.vertices;
                var colors = new Color[verts.Length];
                var tr = mf.transform;
                for (int i = 0; i < verts.Length; i++)
                {
                    Vector3 w = tr.TransformPoint(verts[i]);
                    Vector2 bio = ctx.Biome(w.x, w.z);
                    float ao;
                    if (wall) ao = isSkirt ? 0.7f : Mathf.Lerp(0.55f, 1f, Smooth01((w.y + 0.5f) / 1.5f));
                    else ao = Mathf.Lerp(0.6f, 1f, Smooth01((ctx.DistToBlockedAt(w.x, w.z) - 0.5f) / 2.0f));
                    float b = alreadyBlended ? oldColors[i].b : kindB;
                    colors[i] = new Color(bio.x, bio.y, b, ao);
                }
                mesh.colors = colors;
                EditorUtility.SetDirty(mesh);

                mr.sharedMaterial = wall ? wallMat : floorMat;
                mr.receiveShadows = true;
                touched++;
            }
            Debug.Log($"[EnvFase1] Cenário {ctx.Kind}: {touched} malhas de chão/parede com mistura de bioma.");
        }

        // ---------------------------------------------------------------------------------
        // CHÃO FORA DO GRID (sem vazio preto): anel contínuo que sobe como cratera (A) ou leito de caverna (B/C)
        // ---------------------------------------------------------------------------------
        private static void BuildOuterGround(SceneCtx ctx, Transform parent)
        {
            const float cell = 3.2f;
            int margin = ctx.IsCave ? 12 : 20;
            int nx = Mathf.RoundToInt(ctx.Wm / cell) + margin * 2;
            int nz = Mathf.RoundToInt(ctx.Hm / cell) + margin * 2;
            float x0 = -margin * cell, z0 = -margin * cell;

            int vcount = (nx + 1) * (nz + 1);
            var verts = new List<Vector3>(vcount);
            var uvs = new List<Vector2>(vcount);
            var cols = new List<Color>(vcount);
            for (int iz = 0; iz <= nz; iz++)
            for (int ix = 0; ix <= nx; ix++)
            {
                float x = x0 + ix * cell, z = z0 + iz * cell;
                verts.Add(new Vector3(x, ctx.RingGroundY(x, z), z));
                uvs.Add(new Vector2(x / 3.2f, z / 3.2f));
                Vector2 bio = ctx.Biome(x, z);
                float d = ctx.DistOutside(x, z);
                float ao = 1f - 0.3f * Mathf.Clamp01(1f - Mathf.Abs(d - 5f) / 4f); // pé dos paredões do anel 1
                cols.Add(new Color(bio.x, bio.y, ctx.IsCave ? 0.3f : 0.45f, ao));
            }

            var tris = new List<int>(nx * nz * 6);
            const float eps = 0.01f;
            for (int iz = 0; iz < nz; iz++)
            for (int ix = 0; ix < nx; ix++)
            {
                float cx0 = x0 + ix * cell, cx1 = cx0 + cell;
                float cz0 = z0 + iz * cell, cz1 = cz0 + cell;
                bool inside = cx0 >= -eps && cx1 <= ctx.Wm + eps && cz0 >= -eps && cz1 <= ctx.Hm + eps;
                if (inside) continue; // dentro do grid quem desenha é o chão do dresser
                int i0 = iz * (nx + 1) + ix;
                int i1 = i0 + 1;
                int i2 = i0 + (nx + 1);
                int i3 = i2 + 1;
                tris.Add(i0); tris.Add(i2); tris.Add(i1);
                tris.Add(i1); tris.Add(i2); tris.Add(i3);
            }

            var mesh = new Mesh { name = $"EnvFase1_OuterGround_{ctx.Kind}" };
            if (vcount > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            mesh = PersistMesh(mesh, $"{MeshDir}/EnvFase1_OuterGround_{ctx.Kind}.asset");

            var go = new GameObject("EnvF1_ChaoForaDoGrid");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = GroundMaterial(ctx, cliff: false);
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = true;
            GameObjectUtility.SetStaticEditorFlags(go, EnvStaticFlags);
        }

        private static Mesh PersistMesh(Mesh mesh, string path)
        {
            var persisted = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (persisted == null)
            {
                AssetDatabase.CreateAsset(mesh, path);
                return mesh;
            }
            persisted.Clear();
            persisted.indexFormat = mesh.indexFormat;
            persisted.SetVertices(mesh.vertices);
            persisted.SetNormals(mesh.normals);
            persisted.SetTangents(mesh.tangents);
            persisted.SetUVs(0, mesh.uv);
            var uv1 = mesh.uv2; // AAA Fase 1: faixa de bioma da Zona A no UV1
            if (uv1 != null && uv1.Length == mesh.vertexCount) persisted.SetUVs(1, uv1);
            persisted.SetColors(mesh.colors);
            persisted.SetTriangles(mesh.triangles, 0);
            persisted.RecalculateBounds();
            EditorUtility.SetDirty(persisted);
            UnityEngine.Object.DestroyImmediate(mesh);
            return persisted;
        }
    }
}
