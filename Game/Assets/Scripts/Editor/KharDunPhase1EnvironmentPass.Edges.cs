using System.Collections.Generic;
using PlanetDiscover.Core.Story;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.EditorTools
{
    // Bordas do mapa: anéis de paredões/penhascos (A, subindo acima da câmera) ou paredes retas + teto escuro (B/C).
    public static partial class KharDunPhase1EnvironmentPass
    {
        private sealed class RingSpec
        {
            public float OffsetMin;
            public float OffsetMax;
            public float HeightMin;
            public float HeightMax;
            public bool Shadows;
            public bool StraightWall;
            public float Advance = 0.78f;
            /// <summary>Maior largura/profundidade (m) de uma peça. Os modelos de penhasco são achatados: escalar só pela
            /// altura gerava blocos de 50–75 m que invadiam o mapa e sombreavam o deserto inteiro. Acima disso a peça
            /// preserva proporções naturais de rocha (esticamento em Y limitado a <see cref="MaxYStretch"/>).</summary>
            public float MaxFootprint = 12f;
            public float MaxYStretch = 1.15f;
        }

        private struct EdgeSide
        {
            public Vector3 A;
            public Vector3 B;
            public Vector3 Outward;

            public EdgeSide(Vector3 a, Vector3 b, Vector3 outward)
            {
                A = a; B = b; Outward = outward;
            }
        }

        private struct EdgePick
        {
            public string Asset;
            public Color Tint;
            public string TintKey;

            public EdgePick(string asset, Color tint, string tintKey)
            {
                Asset = asset; Tint = tint; TintKey = tintKey;
            }
        }

        private static readonly Color TintSand = new Color(1.00f, 0.78f, 0.56f);
        private static readonly Color TintRock = new Color(0.86f, 0.80f, 0.74f);
        private static readonly Color TintEntrance = new Color(0.62f, 0.62f, 0.66f);
        private static readonly Color TintCave = new Color(0.52f, 0.57f, 0.67f);
        private static readonly Color TintCaveDeep = new Color(0.44f, 0.48f, 0.57f);
        private static readonly Color CaveCeilingColor = new Color(0.045f, 0.048f, 0.072f, 1f);

        private static void GetGridWorldBounds(SceneCtx ctx, out float minX, out float maxX, out float minZ, out float maxZ)
        {
            if (ctx.Kind == Cenario.C)
            {
                minX = KharDunCenarioCGridData.WorldOriginX;
                minZ = KharDunCenarioCGridData.WorldOriginZ;
                float widthMeters = Mathf.Max(ctx.Wm, KharDunCenarioCGridData.Width * KharDunCenarioCGridData.TileSizeMeters);
                float heightMeters = Mathf.Max(ctx.Hm, KharDunCenarioCGridData.Height * KharDunCenarioCGridData.TileSizeMeters);
                maxX = minX + widthMeters;
                maxZ = minZ + heightMeters;
                return;
            }

            minX = 0f;
            minZ = 0f;
            maxX = ctx.Wm;
            maxZ = ctx.Hm;
        }

        private static float EdgeGroundY(SceneCtx ctx, float wx, float wz, float minX, float maxX, float minZ, float maxZ)
        {
            if (ctx.GroundOverride != null || ctx.Kind != Cenario.C)
                return ctx.RingGroundY(wx, wz);
            float dx = Mathf.Max(0f, Mathf.Max(minX - wx, wx - maxX));
            float dz = Mathf.Max(0f, Mathf.Max(minZ - wz, wz - maxZ));
            float d = Mathf.Sqrt(dx * dx + dz * dz);
            return -0.06f + 0.02f * d;
        }

        private static void BuildEdges(SceneCtx ctx, Transform parent, List<Renderer> outRenderers)
        {
            var root = new GameObject("EnvF1_Bordas").transform;
            root.SetParent(parent, false);
            var rng = new System.Random(ctx.Kind == Cenario.A ? 7101 : (ctx.Kind == Cenario.B ? 7202 : 7303));

            RingSpec[] rings = ctx.IsCave
                ? new[]
                {
                    new RingSpec { OffsetMin = 1.0f, OffsetMax = 1.6f, HeightMin = 9f, HeightMax = 11f, Shadows = true, StraightWall = true, Advance = 0.92f, MaxFootprint = 14f },
                    new RingSpec { OffsetMin = 6f, OffsetMax = 10f, HeightMin = 13f, HeightMax = 18f, Shadows = false, MaxFootprint = 12f }
                }
                : new[]
                {
                    new RingSpec { OffsetMin = 3f, OffsetMax = 6f, HeightMin = 5f, HeightMax = 8f, Shadows = true, MaxFootprint = 9f },
                    new RingSpec { OffsetMin = 10f, OffsetMax = 15f, HeightMin = 11f, HeightMax = 17f, Shadows = true, MaxFootprint = 14f },
                    new RingSpec { OffsetMin = 22f, OffsetMax = 30f, HeightMin = 18f, HeightMax = 28f, Shadows = false, Advance = 0.7f, MaxFootprint = 22f }
                };

            GetGridWorldBounds(ctx, out float minX, out float maxX, out float minZ, out float maxZ);
            Vector3 center = new Vector3((minX + maxX) * 0.5f, 0f, (minZ + maxZ) * 0.5f);
            for (int r = 0; r < rings.Length; r++)
            {
                RingSpec ring = rings[r];
                float o = (ring.OffsetMin + ring.OffsetMax) * 0.5f;
                // Nenhuma peça do anel pode entrar no retângulo do grid + a folga mínima do anel.
                float inset = ring.StraightWall ? 0.05f : Mathf.Max(0.5f, ring.OffsetMin * 0.6f);
                Rect keepOut = Rect.MinMaxRect(minX - inset, minZ - inset, maxX + inset, maxZ + inset);
                EdgeSide[] sides =
                {
                    new EdgeSide(new Vector3(minX - o, 0f, minZ - o), new Vector3(maxX + o, 0f, minZ - o), Vector3.back),
                    new EdgeSide(new Vector3(maxX + o, 0f, maxZ + o), new Vector3(minX - o, 0f, maxZ + o), Vector3.forward),
                    new EdgeSide(new Vector3(minX - o, 0f, maxZ + o), new Vector3(minX - o, 0f, minZ - o), Vector3.left),
                    new EdgeSide(new Vector3(maxX + o, 0f, minZ - o), new Vector3(maxX + o, 0f, maxZ + o), Vector3.right)
                };

                foreach (EdgeSide side in sides)
                {
                    Vector3 dir = side.B - side.A;
                    float len = dir.magnitude;
                    if (len < 0.01f) continue;
                    dir /= len;
                    float t = (float)rng.NextDouble() * 2f;
                    int guard = 0;
                    while (t < len && guard++ < 400)
                    {
                        Vector3 p = side.A + dir * t;
                        float jitter = ring.StraightWall ? 0f : (float)(rng.NextDouble() - 0.5) * (ring.OffsetMax - ring.OffsetMin);
                        p += side.Outward * jitter;

                        float h = Mathf.Lerp(ring.HeightMin, ring.HeightMax, (float)rng.NextDouble());
                        if (ctx.Kind == Cenario.A && r > 0)
                        {
                            // Montanha atrás do arco da caverna (nordeste) mais alta.
                            float dArch = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(ctx.ArchPos.x, ctx.ArchPos.z));
                            h *= Mathf.Lerp(1.35f, 1f, Smooth01((dArch - 15f) / 30f));
                        }
                        p.y = EdgeGroundY(ctx, p.x, p.z, minX, maxX, minZ, maxZ) - (0.35f + h * 0.04f);

                        EdgePick pick = PickEdgeAsset(ctx, p, ring.StraightWall, rng);
                        Material mat = EdgeMaterial(pick.Asset, pick.TintKey, pick.Tint);
                        float width = SpawnEdgeProp(pick.Asset, root, p, -side.Outward, dir, h, ring.StraightWall, mat, ring.Shadows, rng, outRenderers,
                            ring.MaxFootprint, ring.MaxYStretch, keepOut);
                        t += Mathf.Max(ring.StraightWall ? 1.5f : 2.2f, width * ring.Advance);
                    }
                }

                // Cantos: fecham a quina do retângulo.
                Vector3[] corners =
                {
                    new Vector3(minX - o, 0f, minZ - o), new Vector3(maxX + o, 0f, minZ - o),
                    new Vector3(minX - o, 0f, maxZ + o), new Vector3(maxX + o, 0f, maxZ + o)
                };
                foreach (Vector3 cpos in corners)
                {
                    Vector3 p = cpos;
                    float h = ring.HeightMax * 1.1f;
                    p.y = EdgeGroundY(ctx, p.x, p.z, minX, maxX, minZ, maxZ) - (0.35f + h * 0.04f);
                    Vector3 inward = center - p;
                    inward.y = 0f;
                    EdgePick pick = PickEdgeAsset(ctx, p, false, rng);
                    SpawnEdgeProp(pick.Asset, root, p, inward.normalized, Vector3.right, h, false,
                        EdgeMaterial(pick.Asset, pick.TintKey, pick.Tint), ring.Shadows, rng, outRenderers,
                        ring.MaxFootprint, ring.MaxYStretch, keepOut);
                }
            }
        }

        private static EdgePick PickEdgeAsset(SceneCtx ctx, Vector3 p, bool straightWall, System.Random rng)
        {
            if (ctx.IsCave)
            {
                if (straightWall) return new EdgePick("cave_wall_straight_01", TintCave, "Cave");
                string[] cave = { "prop_fissured_cliff_block", "prop_stalagmite_b", "prop_basalt_columns", "prop_cliff_ledge_block" };
                return new EdgePick(cave[rng.Next(cave.Length)], TintCaveDeep, "CaveDeep");
            }

            Vector2 bio = ctx.Biome(p.x, p.z);
            if (bio.x > 0.5f)
            {
                string[] desert = { "prop_cliff_ledge_block", "prop_fissured_cliff_block", "prop_rock_cluster", "prop_cliff_ledge_block" };
                return new EdgePick(desert[rng.Next(desert.Length)], TintSand, "Sand");
            }
            if (bio.y > 0.35f)
            {
                string[] entrance = { "prop_basalt_columns", "prop_fissured_cliff_block", "prop_stalagmite_a" };
                return new EdgePick(entrance[rng.Next(entrance.Length)], TintEntrance, "Entrance");
            }
            string[] rock = { "prop_fissured_cliff_block", "prop_cliff_ledge_block", "prop_basalt_columns" };
            return new EdgePick(rock[rng.Next(rock.Length)], TintRock, "Rock");
        }

        private static Material EdgeMaterial(string asset, string tintKey, Color tint)
        {
            bool caveWall = tintKey == "Cave" || tintKey == "CaveDeep";
            var wallShader = caveWall ? AssetDatabase.LoadAssetAtPath<Shader>(CaveWallShaderPath) : null;
            if (wallShader != null && !ShaderUtil.ShaderHasError(wallShader))
            {
                // Paredão da caverna: gradiente de altura + borda superior sutil (silhueta contra o teto preto).
                return GetOrCreateMaterial($"Mat_EnvF1_Edge_{asset}_{tintKey}", wallShader, m =>
                {
                    var alb = Tex($"{KharDunFullSceneDresser.TexturesRoot}/{asset}_albedo.png");
                    var nrm = Tex($"{KharDunFullSceneDresser.TexturesRoot}/{asset}_normal.png");
                    if (alb != null) m.SetTexture("_BaseMap", alb);
                    if (nrm != null) m.SetTexture("_BumpMap", nrm);
                    m.SetFloat("_BumpScale", 1f);
                    m.SetColor("_BaseColor", tint * 1.15f);
                    m.SetFloat("_Smoothness", 0.16f);
                    bool deep = tintKey == "CaveDeep";
                    m.SetVector("_HeightGradY", new Vector4(-0.5f, deep ? 16f : 10.5f, 0f, 0f));
                    m.SetFloat("_HeightGradDark", 0.5f);
                    m.SetColor("_TopRimColor", deep ? new Color(0.03f, 0.042f, 0.06f) : new Color(0.05f, 0.07f, 0.10f));
                    m.SetFloat("_TopRimStart", 0.70f);
                });
            }
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            return GetOrCreateMaterial($"Mat_EnvF1_Edge_{asset}_{tintKey}", lit, m =>
            {
                var alb = Tex($"{KharDunFullSceneDresser.TexturesRoot}/{asset}_albedo.png");
                var nrm = Tex($"{KharDunFullSceneDresser.TexturesRoot}/{asset}_normal.png");
                if (alb != null) m.SetTexture("_BaseMap", alb);
                if (nrm != null)
                {
                    m.SetTexture("_BumpMap", nrm);
                    m.SetFloat("_BumpScale", 1f);
                    m.EnableKeyword("_NORMALMAP");
                }
                m.SetColor("_BaseColor", tint);
                m.SetFloat("_Smoothness", 0.16f);
                m.SetFloat("_Metallic", 0f);
            });
        }

        private static readonly Dictionary<string, GameObject> PrefabCache = new Dictionary<string, GameObject>();

        private static GameObject LoadModel(string asset)
        {
            string path = $"{KharDunFullSceneDresser.ModelsRoot}/{asset}.fbx";
            if (!PrefabCache.TryGetValue(path, out var prefab) || prefab == null)
            {
                prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                PrefabCache[path] = prefab;
            }
            return prefab;
        }

        private static Bounds RendererBounds(GameObject go, out bool any)
        {
            var rs = go.GetComponentsInChildren<Renderer>(true);
            any = rs.Length > 0;
            if (!any) return new Bounds(go.transform.position, Vector3.zero);
            Bounds b = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
            return b;
        }

        /// <summary>Instancia um prop de borda, escala para a altura, alinha e assenta no chão. Retorna a largura ao longo da borda.</summary>
        private static float SpawnEdgeProp(string asset, Transform parent, Vector3 pos, Vector3 inward, Vector3 edgeDir, float height,
            bool alignToEdge, Material mat, bool shadows, System.Random rng, List<Renderer> outRenderers,
            float maxFootprint = 0f, float maxYStretch = 1f, Rect? keepOut = null)
        {
            var prefab = LoadModel(asset);
            if (prefab == null)
            {
                Debug.LogWarning($"[EnvFase1] Modelo não encontrado: {asset}");
                return 4f;
            }
            var inst = PrefabUtility.InstantiatePrefab(prefab) as GameObject;
            if (inst == null) return 4f;
            inst.name = "Edge_" + asset;
            inst.transform.SetParent(parent, false);
            inst.transform.position = pos;
            inst.transform.rotation = Quaternion.identity;

            Physics.SyncTransforms();
            Bounds b0 = RendererBounds(inst, out bool any);
            if (!any)
            {
                Object.DestroyImmediate(inst);
                return 4f;
            }
            if (b0.size.y > 0.001f)
            {
                float s = height / b0.size.y;
                float horiz = Mathf.Max(b0.size.x, b0.size.z);
                float sy = s;
                if (maxFootprint > 0f && horiz * s > maxFootprint)
                {
                    s = maxFootprint / horiz;
                    sy = Mathf.Min(height / b0.size.y, s * Mathf.Clamp(maxYStretch, 1f, 1.15f));
                }
                inst.transform.localScale = Vector3.Scale(inst.transform.localScale, new Vector3(s, sy, s));
            }

            float yaw;
            if (alignToEdge)
            {
                float yawEdge = Mathf.Atan2(edgeDir.x, edgeDir.z) * Mathf.Rad2Deg;
                bool longAxisIsX = b0.size.x >= b0.size.z;
                yaw = longAxisIsX ? yawEdge - 90f : yawEdge;
                if (rng.NextDouble() < 0.5) yaw += 180f;
            }
            else
            {
                float yawIn = Mathf.Atan2(inward.x, inward.z) * Mathf.Rad2Deg;
                yaw = yawIn + (float)(rng.NextDouble() - 0.5) * 70f;
            }
            inst.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            Physics.SyncTransforms();
            Bounds b = RendererBounds(inst, out _);
            inst.transform.position += new Vector3(0f, pos.y - b.min.y, 0f);

            if (keepOut.HasValue)
            {
                // Empurra para fora (pelo eixo do "inward") até a caixa não invadir o mapa.
                Rect k = keepOut.Value;
                bool overlap = b.max.x > k.xMin && b.min.x < k.xMax && b.max.z > k.yMin && b.min.z < k.yMax;
                if (overlap)
                {
                    float sx = float.PositiveInfinity, sz = float.PositiveInfinity;
                    if (inward.x > 0.05f) sx = b.max.x - k.xMin;       // fora = -x
                    else if (inward.x < -0.05f) sx = k.xMax - b.min.x; // fora = +x
                    if (inward.z > 0.05f) sz = b.max.z - k.yMin;
                    else if (inward.z < -0.05f) sz = k.yMax - b.min.z;
                    Vector3 shift = sx <= sz
                        ? new Vector3(-Mathf.Sign(inward.x) * sx, 0f, 0f)
                        : new Vector3(0f, 0f, -Mathf.Sign(inward.z) * sz);
                    if (!float.IsInfinity(sx) || !float.IsInfinity(sz))
                    {
                        inst.transform.position += shift;
                        b.center += shift;
                    }
                }
            }

            var renderers = inst.GetComponentsInChildren<Renderer>(true);
            bool occluderCollider = keepOut.HasValue;
            foreach (var r in renderers)
            {
                if (occluderCollider)
                {
                    // Colisão com a malha real: o fader testa câmera->herói com SphereCast nela (não pela caixa).
                    var mf = r.GetComponent<MeshFilter>();
                    if (mf != null && mf.sharedMesh != null && r.GetComponent<Collider>() == null)
                    {
                        var mc = r.gameObject.AddComponent<MeshCollider>();
                        mc.sharedMesh = mf.sharedMesh;
                        r.gameObject.layer = EdgeOccluderLayer;
                    }
                }
                var mats = new Material[Mathf.Max(1, r.sharedMaterials.Length)];
                for (int i = 0; i < mats.Length; i++) mats[i] = mat;
                r.sharedMaterials = mats;
                r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                r.receiveShadows = true;
                outRenderers.Add(r);
            }
            foreach (Transform t in inst.GetComponentsInChildren<Transform>(true))
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, EnvStaticFlags);

            return Mathf.Abs(edgeDir.x) > Mathf.Abs(edgeDir.z) ? b.size.x : b.size.z;
        }

        private static void BuildCaveCeiling(SceneCtx ctx, Transform parent)
        {
            const float margin = 40f;
            const float y = 48f; // bem acima da câmera tática e dos paredões externos
            GetGridWorldBounds(ctx, out float minX, out float maxX, out float minZ, out float maxZ);
            float xa = minX - margin, xb = maxX + margin, za = minZ - margin, zb = maxZ + margin;

            // Apenas uma aba perimetral fora do retângulo jogável: evita quad preto chapado voltado para baixo
            // diretamente sobre salas caminháveis e acompanha WorldOriginX/Z + dimensões reais do grid.
            var verts = new List<Vector3>(16);
            var normals = new List<Vector3>(16);
            var uvs = new List<Vector2>(16);
            var colors = new List<Color>(16);
            var tris = new List<int>(24);
            AddCeilingQuad(verts, normals, uvs, colors, tris, xa, xb, za, minZ, y, xa, xb, za, zb); // sul
            AddCeilingQuad(verts, normals, uvs, colors, tris, xa, xb, maxZ, zb, y, xa, xb, za, zb); // norte
            AddCeilingQuad(verts, normals, uvs, colors, tris, xa, minX, minZ, maxZ, y, xa, xb, za, zb); // oeste
            AddCeilingQuad(verts, normals, uvs, colors, tris, maxX, xb, minZ, maxZ, y, xa, xb, za, zb); // leste

            var mesh = new Mesh { name = $"EnvFase1_CaveCeiling_{ctx.Kind}" };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(colors);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            mesh = PersistMesh(mesh, $"{MeshDir}/EnvFase1_CaveCeiling_{ctx.Kind}.asset");

            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Universal Render Pipeline/Lit");
            var mat = GetOrCreateMaterial("Mat_EnvF1_CaveCeiling", shader, m =>
            {
                m.SetColor("_BaseColor", CaveCeilingColor);
            });

            var go = new GameObject("EnvF1_TetoEscuroDaCaverna");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            GameObjectUtility.SetStaticEditorFlags(go, EnvStaticFlags);
        }

        private static void AddCeilingQuad(
            List<Vector3> verts, List<Vector3> normals, List<Vector2> uvs, List<Color> colors, List<int> tris,
            float x0, float x1, float z0, float z1, float y, float xa, float xb, float za, float zb)
        {
            if (x1 <= x0 || z1 <= z0) return;
            float spanX = Mathf.Max(0.001f, xb - xa);
            float spanZ = Mathf.Max(0.001f, zb - za);
            int b = verts.Count;
            verts.Add(new Vector3(x0, y, z0));
            verts.Add(new Vector3(x1, y, z0));
            verts.Add(new Vector3(x1, y, z1));
            verts.Add(new Vector3(x0, y, z1));
            normals.Add(Vector3.down);
            normals.Add(Vector3.down);
            normals.Add(Vector3.down);
            normals.Add(Vector3.down);
            uvs.Add(new Vector2((x0 - xa) / spanX, (z0 - za) / spanZ));
            uvs.Add(new Vector2((x1 - xa) / spanX, (z0 - za) / spanZ));
            uvs.Add(new Vector2((x1 - xa) / spanX, (z1 - za) / spanZ));
            uvs.Add(new Vector2((x0 - xa) / spanX, (z1 - za) / spanZ));
            colors.Add(Color.white);
            colors.Add(Color.white);
            colors.Add(Color.white);
            colors.Add(Color.white);
            tris.Add(b);
            tris.Add(b + 1);
            tris.Add(b + 2);
            tris.Add(b);
            tris.Add(b + 2);
            tris.Add(b + 3); // ordem horária vista de baixo = face para baixo
        }
    }
}
