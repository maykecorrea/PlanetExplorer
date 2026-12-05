using System.Collections.Generic;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Kit procedural do Cristal da Gênese Viva (1º Boss + skill Raízes da Gênese): materiais URP (Lit transparente/emissivo
    /// e Particles/Unlit aditivo), malhas facetadas de cristal, tubos de raiz com afinamento e árvores ramificadas.
    /// Tudo gerado por código (sem gerador de imagem). Os .mat em Resources/VFX/BossGenesis levam as variantes
    /// (transparente + _EMISSION) para dentro do build; sem eles o kit monta o material na hora (editor/testes).
    /// </summary>
    public static class GenesisVfxKit
    {
        public static readonly Color Emerald = new Color(0.16f, 1f, 0.52f, 1f);
        public static readonly Color EmeraldDeep = new Color(0.03f, 0.55f, 0.28f, 1f);
        public static readonly Color Gold = new Color(1f, 0.76f, 0.28f, 1f);
        public static readonly Color RootWhite = new Color(0.94f, 0.97f, 0.88f, 1f);

        public const string CrystalMatResource = "VFX/BossGenesis/GenesisCrystal";
        public const string GoldMatResource = "VFX/BossGenesis/GenesisRootGold";
        public const string WhiteMatResource = "VFX/BossGenesis/GenesisRootWhite";

        public static Color Hdr(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, c.a);

        private static Shader LitShader() => Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

        /// <summary>Esmeralda translúcida (URP Lit Transparent, alfa) com emissão — a árvore dourada aparece por dentro.</summary>
        public static Material NewCrystalMaterial()
        {
            var t = Resources.Load<Material>(CrystalMatResource);
            var m = t != null ? new Material(t) : BuildCrystalMaterial(LitShader());
            m.name = "GenesisCrystal_Inst";
            return m;
        }

        public static Material NewRootMaterial(bool gold)
        {
            var t = Resources.Load<Material>(gold ? GoldMatResource : WhiteMatResource);
            var m = t != null ? new Material(t) : BuildRootMaterial(LitShader(), gold);
            m.name = gold ? "GenesisRootGold_Inst" : "GenesisRootWhite_Inst";
            return m;
        }

        public static Material BuildCrystalMaterial(Shader sh)
        {
            var m = new Material(sh) { name = "GenesisCrystal" };
            SetColor(m, "_BaseColor", new Color(0.22f, 0.95f, 0.58f, 0.40f));
            SetColor(m, "_Color", new Color(0.22f, 0.95f, 0.58f, 0.40f));
            SetFloat(m, "_Smoothness", 0.96f);
            SetFloat(m, "_Glossiness", 0.96f);
            SetFloat(m, "_Metallic", 0.05f);
            SetFloat(m, "_Surface", 1f);
            SetFloat(m, "_Blend", 0f);
            SetFloat(m, "_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            SetFloat(m, "_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            SetFloat(m, "_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
            SetFloat(m, "_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            SetFloat(m, "_ZWrite", 0f);
            SetFloat(m, "_Cull", (float)UnityEngine.Rendering.CullMode.Back);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.DisableKeyword("_ALPHATEST_ON");
            m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            SetColor(m, "_EmissionColor", Hdr(Emerald, 0.55f));
            m.renderQueue = 3010;
            return m;
        }

        public static Material BuildRootMaterial(Shader sh, bool gold)
        {
            var m = new Material(sh) { name = gold ? "GenesisRootGold" : "GenesisRootWhite" };
            Color b = gold ? new Color(0.92f, 0.66f, 0.22f, 1f) : new Color(0.90f, 0.92f, 0.84f, 1f);
            SetColor(m, "_BaseColor", b);
            SetColor(m, "_Color", b);
            SetFloat(m, "_Smoothness", gold ? 0.72f : 0.45f);
            SetFloat(m, "_Metallic", gold ? 0.65f : 0.0f);
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            SetColor(m, "_EmissionColor", gold ? Hdr(Gold, 0.9f) : Hdr(RootWhite, 0.35f));
            return m;
        }

        private static Material _glowMat;
        private static Texture2D _softTex;

        /// <summary>Partícula/halo aditivo (URP Particles/Unlit do modelo SkillVfxAdditive) com disco suave gerado.</summary>
        public static Material GlowMaterial()
        {
            if (_glowMat != null) return _glowMat;
            _glowMat = SkillWorldVfx.MaterialFor(SoftDiscTexture(), additive: true);
            return _glowMat;
        }

        public static Texture2D SoftDiscTexture()
        {
            if (_softTex != null) return _softTex;
            const int n = 64;
            _softTex = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "GenesisSoftDisc", wrapMode = TextureWrapMode.Clamp };
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - d);
                    a = a * a * (3f - 2f * a);
                    px[y * n + x] = new Color(a, a, a, a);
                }
            _softTex.SetPixels(px);
            _softTex.Apply(false, true);
            return _softTex;
        }

        /// <summary>Material aditivo próprio (cor animável) para faixas de telegraph no chão.</summary>
        public static Material NewAdditiveTint(Color c)
        {
            var baseMat = GlowMaterial();
            var m = baseMat != null ? new Material(baseMat) : new Material(Shader.Find("Sprites/Default"));
            m.name = "GenesisAdditive_Inst";
            SetColor(m, "_BaseColor", c);
            SetColor(m, "_Color", c);
            return m;
        }

        private static void SetColor(Material m, string p, Color c) { if (m.HasProperty(p)) m.SetColor(p, c); }
        private static void SetFloat(Material m, string p, float v) { if (m.HasProperty(p)) m.SetFloat(p, v); }

        // ===================== Malhas =====================

        /// <summary>Prisma hexagonal facetado (sombreamento plano) com ponta piramidal — um "dente" de cristal.</summary>
        public static void AddCrystalShard(List<Vector3> v, List<int> t, Vector3 basePos, Quaternion rot, float radius, float height, int sides, float tipFrac, System.Random rng)
        {
            float bodyH = height * (1f - tipFrac);
            var ring0 = new Vector3[sides];
            var ring1 = new Vector3[sides];
            for (int i = 0; i < sides; i++)
            {
                float a = (i / (float)sides) * Mathf.PI * 2f;
                float r = radius * (0.85f + 0.3f * (float)rng.NextDouble());
                var d = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                ring0[i] = basePos + rot * (d * 0.72f + Vector3.down * height * 0.06f);
                ring1[i] = basePos + rot * (d + Vector3.up * bodyH);
            }
            Vector3 tip = basePos + rot * (Vector3.up * height + new Vector3((float)rng.NextDouble() - 0.5f, 0f, (float)rng.NextDouble() - 0.5f) * radius * 0.25f);
            Vector3 bottom = basePos + rot * (Vector3.down * height * 0.14f);
            for (int i = 0; i < sides; i++)
            {
                int j = (i + 1) % sides;
                Quad(v, t, ring0[i], ring0[j], ring1[j], ring1[i]);
                Tri(v, t, ring1[i], ring1[j], tip);
                Tri(v, t, ring0[j], ring0[i], bottom);
            }
        }

        /// <summary>Cacho de cristal: um prisma central alto e satélites inclinados (o Cristal da Gênese).</summary>
        public static Mesh CrystalCluster(float radius, float height, int satellites, int seed)
        {
            var rng = new System.Random(seed);
            var v = new List<Vector3>();
            var t = new List<int>();
            AddCrystalShard(v, t, Vector3.zero, Quaternion.identity, radius, height, 6, 0.32f, rng);
            for (int k = 0; k < satellites; k++)
            {
                float a = k / (float)satellites * 360f + (float)rng.NextDouble() * 25f;
                float tilt = 22f + (float)rng.NextDouble() * 20f;
                var rot = Quaternion.Euler(0f, a, 0f) * Quaternion.Euler(tilt, 0f, 0f);
                var p = Quaternion.Euler(0f, a, 0f) * new Vector3(0f, -height * 0.04f, radius * 0.55f);
                AddCrystalShard(v, t, p, rot, radius * (0.42f + 0.18f * (float)rng.NextDouble()), height * (0.48f + 0.22f * (float)rng.NextDouble()), 6, 0.36f, rng);
            }
            return Build("GenesisCrystalCluster", v, t);
        }

        /// <summary>Tubo afinando ao longo de uma polilinha (raiz). radius0 na base → radius1 na ponta; ponta fechada.</summary>
        public static void AddTube(List<Vector3> v, List<int> t, IList<Vector3> pts, float radius0, float radius1, int sides = 6)
        {
            if (pts == null || pts.Count < 2) return;
            int start = v.Count;
            Vector3 prevNormal = Vector3.zero;
            for (int i = 0; i < pts.Count; i++)
            {
                Vector3 fwd = i < pts.Count - 1 ? pts[i + 1] - pts[i] : pts[i] - pts[i - 1];
                if (fwd.sqrMagnitude < 1e-8f) fwd = Vector3.up;
                fwd.Normalize();
                Vector3 n = prevNormal == Vector3.zero ? Vector3.Cross(fwd, Mathf.Abs(fwd.y) < 0.95f ? Vector3.up : Vector3.right).normalized
                                                        : Vector3.ProjectOnPlane(prevNormal, fwd).normalized;
                if (n.sqrMagnitude < 1e-6f) n = Vector3.Cross(fwd, Vector3.right).normalized;
                prevNormal = n;
                Vector3 b = Vector3.Cross(fwd, n);
                float r = Mathf.Lerp(radius0, radius1, i / (float)(pts.Count - 1));
                for (int s = 0; s < sides; s++)
                {
                    float a = s / (float)sides * Mathf.PI * 2f;
                    v.Add(pts[i] + (n * Mathf.Cos(a) + b * Mathf.Sin(a)) * r);
                }
            }
            for (int i = 0; i < pts.Count - 1; i++)
                for (int s = 0; s < sides; s++)
                {
                    int a0 = start + i * sides + s, a1 = start + i * sides + (s + 1) % sides;
                    int b0 = a0 + sides, b1 = a1 + sides;
                    t.Add(a0); t.Add(b0); t.Add(a1);
                    t.Add(a1); t.Add(b0); t.Add(b1);
                }
            // ponta
            Vector3 last = pts[pts.Count - 1];
            Vector3 dir = (last - pts[pts.Count - 2]).normalized;
            int tipIdx = v.Count;
            v.Add(last + dir * Mathf.Max(radius1, 0.002f) * 2f);
            int lastRing = start + (pts.Count - 1) * sides;
            for (int s = 0; s < sides; s++) { t.Add(lastRing + s); t.Add(tipIdx); t.Add(lastRing + (s + 1) % sides); }
        }

        /// <summary>Árvore ramificada (polilinhas) partindo de origin em dir: tronco + galhos recursivos.</summary>
        public static void BranchTree(List<List<Vector3>> outLines, List<float> outRadii, Vector3 origin, Vector3 dir, float length, float radius, int depth, System.Random rng, float spread = 38f)
        {
            var line = new List<Vector3> { origin };
            Vector3 p = origin;
            Vector3 d = dir.normalized;
            const int segs = 5;
            for (int i = 1; i <= segs; i++)
            {
                d = (d + RandomUnit(rng) * 0.22f).normalized;
                p += d * (length / segs);
                line.Add(p);
            }
            outLines.Add(line);
            outRadii.Add(radius);
            if (depth <= 0) return;
            int kids = 2 + (rng.NextDouble() < 0.4 ? 1 : 0);
            for (int k = 0; k < kids; k++)
            {
                int at = 2 + rng.Next(segs - 2);
                Vector3 baseP = line[at];
                Vector3 kd = Quaternion.AngleAxis(spread * (0.6f + 0.6f * (float)rng.NextDouble()), Vector3.Cross(d, RandomUnit(rng)).normalized) * d;
                BranchTree(outLines, outRadii, baseP, kd, length * 0.62f, radius * 0.58f, depth - 1, rng, spread);
            }
        }

        public static Vector3 RandomUnit(System.Random rng)
        {
            var v = new Vector3((float)rng.NextDouble() * 2f - 1f, (float)rng.NextDouble() * 2f - 1f, (float)rng.NextDouble() * 2f - 1f);
            return v.sqrMagnitude < 1e-4f ? Vector3.up : v.normalized;
        }

        public static Mesh TubesMesh(string name, List<List<Vector3>> lines, List<float> radii, float tipFrac = 0.18f, int sides = 6)
        {
            var v = new List<Vector3>();
            var t = new List<int>();
            for (int i = 0; i < lines.Count; i++)
            {
                float r = radii != null && i < radii.Count ? radii[i] : 0.05f;
                AddTube(v, t, lines[i], r, r * tipFrac, sides);
            }
            return BuildSmooth(name, v, t);
        }

        /// <summary>Raízes enrolando uma esfera (as raízes brancas que abraçam o núcleo).</summary>
        public static List<List<Vector3>> WrapRoots(Vector3 center, float r, int count, int seed)
        {
            var rng = new System.Random(seed);
            var res = new List<List<Vector3>>();
            for (int k = 0; k < count; k++)
            {
                var line = new List<Vector3>();
                float phase = k / (float)count * Mathf.PI * 2f + (float)rng.NextDouble() * 0.6f;
                float turns = 0.55f + 0.35f * (float)rng.NextDouble();
                for (int i = 0; i <= 14; i++)
                {
                    float u = i / 14f;
                    float lat = Mathf.Lerp(-1.25f, 1.05f, u);           // de baixo (raiz) até perto do topo
                    float lon = phase + u * turns * Mathf.PI * 2f;
                    float rr = r * (1.02f + 0.04f * Mathf.Sin(u * 9f + k));
                    line.Add(center + new Vector3(Mathf.Cos(lat) * Mathf.Cos(lon), Mathf.Sin(lat), Mathf.Cos(lat) * Mathf.Sin(lon)) * rr);
                }
                res.Add(line);
            }
            return res;
        }

        /// <summary>Faixa plana no chão (telegraph de linha) — comprimento ao longo de +Z, meia-largura em X.</summary>
        public static Mesh GroundStrip(float length, float halfWidth)
        {
            var v = new List<Vector3> { new Vector3(-halfWidth, 0, 0), new Vector3(halfWidth, 0, 0), new Vector3(halfWidth, 0, length), new Vector3(-halfWidth, 0, length) };
            var uv = new List<Vector2> { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            var m = new Mesh { name = "GenesisGroundStrip" };
            m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(new[] { 0, 2, 1, 0, 3, 2 }, 0);
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        /// <summary>Leque plano no chão (telegraph de cone) centrado em +Z.</summary>
        public static Mesh GroundFan(float radius, float halfAngleDeg, int segs = 24)
        {
            var v = new List<Vector3> { Vector3.zero };
            var uv = new List<Vector2> { new Vector2(0.5f, 0.5f) };
            var t = new List<int>();
            for (int i = 0; i <= segs; i++)
            {
                float a = Mathf.Deg2Rad * Mathf.Lerp(-halfAngleDeg, halfAngleDeg, i / (float)segs);
                v.Add(new Vector3(Mathf.Sin(a) * radius, 0f, Mathf.Cos(a) * radius));
                uv.Add(new Vector2(0.5f + Mathf.Sin(a) * 0.5f, 0.5f + Mathf.Cos(a) * 0.5f));
                if (i > 0) { t.Add(0); t.Add(i); t.Add(i + 1); }
            }
            var m = new Mesh { name = "GenesisGroundFan" };
            m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        public static Mesh GroundDisc(float radius, int segs = 32)
        {
            var v = new List<Vector3> { Vector3.zero };
            var uv = new List<Vector2> { new Vector2(0.5f, 0.5f) };
            var t = new List<int>();
            for (int i = 0; i <= segs; i++)
            {
                float a = i / (float)segs * Mathf.PI * 2f;
                v.Add(new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius));
                uv.Add(new Vector2(0.5f + Mathf.Cos(a) * 0.5f, 0.5f + Mathf.Sin(a) * 0.5f));
                if (i > 0) { t.Add(0); t.Add(i + 1); t.Add(i); }
            }
            var m = new Mesh { name = "GenesisGroundDisc" };
            m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        private static void Tri(List<Vector3> v, List<int> t, Vector3 a, Vector3 b, Vector3 c)
        {
            int i = v.Count; v.Add(a); v.Add(b); v.Add(c); t.Add(i); t.Add(i + 1); t.Add(i + 2);
        }

        private static void Quad(List<Vector3> v, List<int> t, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            Tri(v, t, a, c, b); Tri(v, t, a, d, c);
        }

        private static Mesh Build(string name, List<Vector3> v, List<int> t)
        {
            var m = new Mesh { name = name };
            if (v.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(v); m.SetTriangles(t, 0);
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        private static Mesh BuildSmooth(string name, List<Vector3> v, List<int> t) => Build(name, v, t);

        public static GameObject MeshObject(string name, Transform parent, Mesh mesh, Material mat, bool castShadows = false)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = castShadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return go;
        }

        /// <summary>Esporos/partículas de luz (aditivo, simulação em mundo) para nódulos, piscinas e brilho do cristal.</summary>
        public static ParticleSystem Motes(Transform parent, string name, Color color, float rate, float size, float speed, float lifetime, float radius, int max = 160)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.duration = 2f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime * 0.6f, lifetime);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.4f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.5f, size);
            main.startColor = color;
            main.maxParticles = max;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = -0.05f;
            main.playOnAwake = true;
            var em = ps.emission; em.rateOverTime = rate;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = radius;
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = GlowMaterial();
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Play(true);
            return ps;
        }

        public static void SetEmission(Material m, Color hdr)
        {
            if (m != null && m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", hdr);
        }

        public static void SetTint(Material m, Color c)
        {
            if (m == null) return;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
        }
    }
}
