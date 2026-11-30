using PlanetDiscover.Presentation.Audio;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Saída da TERRA do renascer comum (Mayke, revisão de 842bed1): nada de mancha chapada.
    ///  1) Decal de terra escura com rachaduras finas, borda irregular e alpha suave, tom neutro escuro tingido pelo chão,
    ///     raio ≤ 1,2 m, pousado com <see cref="VfxGroundAlign.PlaceOnGround"/>; some em ~1,8 s.
    ///  2) Poeira: billboards soft (textura de fumaça procedural), fade-in/out, cor terrosa dessaturada; nuvem curta (~1 s).
    ///  3) Pedrinhas e torrões com gravidade, quicam no plano do chão e encolhem até sumir.
    /// Sem sigilo, sem luz, sem rotações próprias (a malha do decal já é deitada em XZ; o chão dá a normal).
    /// </summary>
    public sealed class EarthEmergeFx : MonoBehaviour
    {
        public const float MaxDecalRadius = 1.2f;
        public const float DecalLifeSeconds = 1.8f;
        public const float DustLifeMaxSeconds = 1.1f;
        private const float GrowSeconds = 0.25f, FadeStartSeconds = 1.05f;

        private static Texture2D _decalTex, _dustTex;
        private static Material _decalMat, _dustMat, _rockMat;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private MeshRenderer _decal;
        private Transform _plane;
        private ParticleSystem _dust, _pebbles, _clods;
        private MaterialPropertyBlock _mpb;
        private float _t, _draw, _rise, _radius, _decalAlpha;
        private bool _burst, _playing;
        private Color _tint = DefaultTint;

        /// <summary>Tom neutro escuro (multiplica a textura já escura) quando não dá para amostrar o chão.</summary>
        public static readonly Color DefaultTint = new Color(0.62f, 0.60f, 0.58f, 1f);

        public bool Playing => _playing;
        public float DecalRadius => _radius;
        public float DecalAlpha => _decalAlpha;
        public Vector3 DecalUp => _decal != null ? _decal.transform.up : Vector3.up;
        public int LiveParticles => (_dust ? _dust.particleCount : 0) + (_pebbles ? _pebbles.particleCount : 0) + (_clods ? _clods.particleCount : 0);
        public bool Finished => _playing && ((_t > DecalLifeSeconds && LiveParticles == 0) || _t > DecalLifeSeconds + 1.2f);

        /// <summary>Alpha do decal no tempo t desde o início (puro, testado): sobe em 0,25 s, segura, some até 1,8 s.</summary>
        public static float DecalAlphaAt(float t)
        {
            if (t <= 0f) return 0f;
            float a = Mathf.Clamp01(t / GrowSeconds);
            float f = 1f - Mathf.Clamp01((t - FadeStartSeconds) / (DecalLifeSeconds - FadeStartSeconds));
            return a * f * f * (3f - 2f * f);
        }

        /// <summary>Tinge pelo chão: a cor-base do material do chão, dessaturada e escurecida (nunca laranja saturado).</summary>
        public static Color TintFromGround(Color groundBase)
        {
            float l = groundBase.r * 0.3f + groundBase.g * 0.59f + groundBase.b * 0.11f;
            var desat = Color.Lerp(groundBase, new Color(l, l, l, 1f), 0.75f);
            var c = Color.Lerp(DefaultTint, desat, 0.35f);
            c.a = 1f;
            return c;
        }

        public static EarthEmergeFx Create(Transform parent)
        {
            var go = new GameObject("EarthEmerge");
            go.transform.SetParent(parent, false);
            var fx = go.AddComponent<EarthEmergeFx>();
            fx.Build();
            go.SetActive(false);
            return fx;
        }

        private void Build()
        {
            _mpb = new MaterialPropertyBlock();
            var dgo = new GameObject("CrackDecal");
            dgo.transform.SetParent(transform, false);
            dgo.AddComponent<MeshFilter>().sharedMesh = DarkSpawnVfxAssets.GroundQuad;
            _decal = dgo.AddComponent<MeshRenderer>();
            _decal.sharedMaterial = DecalMat;
            _decal.shadowCastingMode = ShadowCastingMode.Off;
            _decal.receiveShadows = false;
            _decal.lightProbeUsage = LightProbeUsage.Off;
            _decal.reflectionProbeUsage = ReflectionProbeUsage.Off;
            _plane = new GameObject("GroundPlane").transform;
            _plane.SetParent(transform, false);

            _dust = MakePs("Dust", DustMat, 32);
            {
                var m = _dust.main;
                m.startLifetime = new ParticleSystem.MinMaxCurve(0.75f, DustLifeMaxSeconds);
                m.startSpeed = new ParticleSystem.MinMaxCurve(1.1f, 2.2f);
                m.startSize = new ParticleSystem.MinMaxCurve(0.34f, 0.70f);
                m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                m.startColor = new ParticleSystem.MinMaxGradient(new Color(0.56f, 0.55f, 0.52f, 1f), new Color(0.42f, 0.41f, 0.39f, 1f));
                m.gravityModifier = -0.02f;
                var sh = _dust.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 28f; sh.radius = 0.38f; sh.rotation = new Vector3(-90f, 0f, 0f);
                var lim = _dust.limitVelocityOverLifetime; lim.enabled = true; lim.limit = 0.55f; lim.dampen = 0.10f;
                var col = _dust.colorOverLifetime; col.enabled = true;
                var g = new Gradient();
                g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                          new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.48f, 0.15f), new GradientAlphaKey(0.28f, 0.55f), new GradientAlphaKey(0f, 1f) });
                col.color = g;
                var sol = _dust.sizeOverLifetime; sol.enabled = true; sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.55f, 1f, 2.3f));
                var rol = _dust.rotationOverLifetime; rol.enabled = true; rol.z = new ParticleSystem.MinMaxCurve(-0.8f, 0.8f);
                var em = _dust.emission; em.rateOverTime = 0f;
                var r = _dust.GetComponent<ParticleSystemRenderer>(); r.sortMode = ParticleSystemSortMode.Distance;
            }
            _pebbles = MakeRocks("Pebbles", 24, new Vector2(0.05f, 0.10f), new Vector2(2.4f, 4.2f), 26f,
                new Color(0.46f, 0.43f, 0.40f, 1f), new Color(0.26f, 0.24f, 0.22f, 1f));
            _clods = MakeRocks("Clods", 10, new Vector2(0.09f, 0.17f), new Vector2(1.5f, 2.7f), 20f,
                new Color(0.32f, 0.29f, 0.26f, 1f), new Color(0.18f, 0.16f, 0.15f, 1f));
        }

        private ParticleSystem MakeRocks(string n, int max, Vector2 size, Vector2 speed, float angle, Color a, Color b)
        {
            var ps = MakePs(n, RockMat, max);
            var m = ps.main;
            m.startLifetime = new ParticleSystem.MinMaxCurve(1.0f, 1.4f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(speed.x, speed.y);
            m.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
            m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            m.startColor = new ParticleSystem.MinMaxGradient(a, b);
            m.gravityModifier = 1f;
            var sh = ps.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = angle; sh.radius = 0.25f; sh.rotation = new Vector3(-90f, 0f, 0f);
            var rol = ps.rotationOverLifetime; rol.enabled = true; rol.z = new ParticleSystem.MinMaxCurve(-9f, 9f);
            var sol = ps.sizeOverLifetime; sol.enabled = true;
            var shrink = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.7f, 1f), new Keyframe(1f, 0f));
            sol.size = new ParticleSystem.MinMaxCurve(1f, shrink);
            var c = ps.collision; c.enabled = true; c.type = ParticleSystemCollisionType.Planes;
            c.SetPlane(0, _plane); c.bounce = 0.28f; c.dampen = 0.45f; c.lifetimeLoss = 0f; c.radiusScale = 0.5f;
            var em = ps.emission; em.rateOverTime = 0f;
            return ps;
        }

        private ParticleSystem MakePs(string n, Material mat, int max)
        {
            var go = new GameObject(n);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false; main.loop = false; main.duration = 3f; main.maxParticles = max;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Local;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return ps;
        }

        /// <summary>Começa a rachar já; a terra estoura em <paramref name="drawSeconds"/> e o corpo sobe por <paramref name="riseSeconds"/>.</summary>
        public void Play(Vector3 groundPos, Vector3 forward, float drawSeconds, float riseSeconds, float bodyRadius = 0.8f)
        {
            gameObject.SetActive(true);
            _draw = Mathf.Max(0.05f, drawSeconds);
            _rise = Mathf.Max(0.2f, riseSeconds);
            _radius = Mathf.Clamp(bodyRadius * 1.25f, 0.7f, MaxDecalRadius);
            Vector3 fwd = VfxGroundAlign.FlatForward(forward);
            // chão real: normal média sob a área do decal; nada herdado de osso/câmera
            Vector3 n = VfxGroundAlign.PlaceOnGround(_decal.transform, groundPos, fwd, 0.06f, null, null, _radius); // 6 cm: acima do relevo das lajes
            VfxGroundAlign.PlaceOnGround(_plane, groundPos, fwd, 0f, null, null, _radius);
            _decal.transform.localScale = Vector3.one * (_radius * 0.35f);
            transform.position = _plane.position;
            foreach (var ps in new[] { _dust, _pebbles, _clods })
            {
                ps.transform.SetPositionAndRotation(_plane.position + n * 0.05f, VfxGroundAlign.GroundRotation(n, fwd));
                ps.Clear(true);
                ps.Play(true);
            }
            _tint = SampleTint(groundPos);
            _t = 0f; _burst = false; _playing = true;
            Apply();
        }

        private static Color SampleTint(Vector3 groundPos)
        {
            if (Physics.Raycast(groundPos + Vector3.up * 1.5f, Vector3.down, out var hit, 4f, ~0, QueryTriggerInteraction.Ignore))
            {
                var r = hit.collider != null ? hit.collider.GetComponent<Renderer>() : null;
                var m = r != null ? r.sharedMaterial : null;
                if (m != null)
                {
                    if (m.HasProperty(BaseColorId)) return TintFromGround(m.GetColor(BaseColorId));
                    if (m.HasProperty(ColorId)) return TintFromGround(m.GetColor(ColorId));
                }
            }
            return DefaultTint;
        }

        public void Tick(float dt)
        {
            if (!_playing) return;
            _t += dt;
            // tremor antes de estourar: algumas pedrinhas pulam e as rachaduras avançam
            if (!_burst && _t >= _draw * 0.5f && _pebbles.particleCount == 0) _pebbles.Emit(3);
            if (!_burst && _t >= _draw)
            {
                _burst = true;
                _dust.Emit(16);
                _pebbles.Emit(12);
                _clods.Emit(6);
                SfxLibrary.PlayAt("monsters", "respawn", transform.position, 0.6f);
            }
            // nuvem curta durante a 1ª metade da subida (corpo arrastando terra)
            if (_burst && _t < _draw + _rise * 0.5f && Mathf.Repeat(_t, 0.09f) < dt) _dust.Emit(1);
            Apply();
            if (Finished) Stop();
        }

        /// <summary>Simula as partículas manualmente (capturas/EditMode).</summary>
        public void Simulate(float dt)
        {
            _dust.Simulate(dt, true, false, false);
            _pebbles.Simulate(dt, true, false, false);
            _clods.Simulate(dt, true, false, false);
        }

        private void Apply()
        {
            _decalAlpha = DecalAlphaAt(_t);
            // rachaduras avançam: 45% → 100% do raio até estourar, depois um leve "assentar"
            float grow = _t < _draw ? Mathf.Lerp(0.45f, 0.85f, _t / _draw) : Mathf.Lerp(0.85f, 1f, Mathf.Clamp01((_t - _draw) / 0.18f));
            _decal.transform.localScale = Vector3.one * (_radius * grow);
            _mpb.Clear();
            var c = new Color(_tint.r, _tint.g, _tint.b, _decalAlpha);
            _mpb.SetColor(BaseColorId, c);
            _mpb.SetColor(ColorId, c);
            _decal.SetPropertyBlock(_mpb);
            _decal.enabled = _decalAlpha > 0.003f;
        }

        public void Stop()
        {
            if (!_playing) return;
            _playing = false;
            foreach (var ps in new[] { _dust, _pebbles, _clods }) ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            _decal.enabled = false;
            gameObject.SetActive(false);
        }

        // ───────────── texturas procedurais ─────────────
        private static float Hash(int x, int y, int s)
        {
            unchecked
            {
                int h = x * 374761393 + y * 668265263 + s * 2147483647;
                h = (h ^ (h >> 13)) * 1274126177;
                return ((h ^ (h >> 16)) & 0xffff) / 65535f;
            }
        }

        private static float Noise(float x, float y, int s)
        {
            int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
            float fx = x - xi, fy = y - yi;
            fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy);
            float a = Hash(xi, yi, s), b = Hash(xi + 1, yi, s), c = Hash(xi, yi + 1, s), d = Hash(xi + 1, yi + 1, s);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        private static float Fbm(float x, float y, int s)
        {
            float v = 0f, amp = 0.5f;
            for (int o = 0; o < 4; o++) { v += Noise(x, y, s + o * 31) * amp; x *= 2.03f; y *= 2.03f; amp *= 0.5f; }
            return v / 0.9375f;
        }

        private static Texture2D NewTex(string name, int n)
            => new Texture2D(n, n, TextureFormat.RGBA32, true) { name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, anisoLevel = 4 };

        /// <summary>Terra escura com borda irregular (alpha suave) + rachaduras finas que se ramificam do centro.</summary>
        internal static Texture2D DecalTexture
        {
            get
            {
                if (_decalTex != null) return _decalTex;
                const int n = 256;
                var crack = new float[n * n];
                var rng = new System.Random(4171);
                // rachaduras: passeios aleatórios do centro para fora, finos e afinando, com galhos
                void Walk(float x, float y, float ang, float len, float width, int depth)
                {
                    float step = 1.2f;
                    for (float s = 0f; s < len; s += step)
                    {
                        ang += ((float)rng.NextDouble() - 0.5f) * 0.55f;
                        x += Mathf.Cos(ang) * step; y += Mathf.Sin(ang) * step;
                        float w = width * (1f - s / len * 0.7f);
                        int r = Mathf.CeilToInt(w + 1f);
                        for (int dy = -r; dy <= r; dy++)
                            for (int dx = -r; dx <= r; dx++)
                            {
                                int px = (int)x + dx, py = (int)y + dy;
                                if (px < 0 || py < 0 || px >= n || py >= n) continue;
                                float d = Mathf.Sqrt((px - x) * (px - x) + (py - y) * (py - y));
                                float a = Mathf.Clamp01(w + 0.5f - d);
                                int i = py * n + px;
                                if (a > crack[i]) crack[i] = a;
                            }
                        if (depth < 2 && rng.NextDouble() < 0.035)
                            Walk(x, y, ang + (rng.NextDouble() < 0.5 ? -1f : 1f) * (0.5f + (float)rng.NextDouble() * 0.6f), (len - s) * 0.55f, w * 0.7f, depth + 1);
                    }
                }
                int arms = 8;
                for (int k = 0; k < arms; k++)
                {
                    float ang = k / (float)arms * Mathf.PI * 2f + (float)rng.NextDouble() * 0.5f;
                    float start = 6f + (float)rng.NextDouble() * 10f;
                    Walk(n * 0.5f + Mathf.Cos(ang) * start, n * 0.5f + Mathf.Sin(ang) * start, ang, n * (0.36f + (float)rng.NextDouble() * 0.12f), 3.2f, 0);
                }
                var px32 = new Color32[n * n];
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float u = (x + 0.5f) / n * 2f - 1f, v = (y + 0.5f) / n * 2f - 1f;
                        float r = Mathf.Sqrt(u * u + v * v);
                        float ang = Mathf.Atan2(v, u);
                        float edge = 0.70f + 0.09f * Mathf.Sin(ang * 3f + 0.7f) + 0.06f * Mathf.Sin(ang * 7f + 2.1f) + 0.14f * (Fbm(u * 3f + 5f, v * 3f + 9f, 7) - 0.5f);
                        float soil = Mathf.Clamp01((edge - r) / 0.30f);            // borda suave e irregular
                        soil = soil * soil * (3f - 2f * soil);
                        float grain = Fbm(u * 9f, v * 9f, 3);
                        float core = Mathf.Clamp01(1f - r / Mathf.Max(0.05f, edge));
                        float soilA = soil * (0.38f + 0.22f * grain + 0.30f * core * core); // nunca chapado: grão de terra, mais denso no buraco
                        float cr = crack[y * n + x] * Mathf.Clamp01(1.05f - r * 1.05f); // rachaduras somem na borda
                        float a = Mathf.Clamp01(soilA + cr * 0.85f * (1f - soilA));
                        // borda clara da fenda (terra quebrada pega luz) → lê como rachadura, não como risco
                        float rim = 0f;
                        if (x > 0 && y > 0 && x < n - 1 && y < n - 1)
                        {
                            float nb = Mathf.Max(Mathf.Max(crack[y * n + x - 1], crack[y * n + x + 1]), Mathf.Max(crack[(y - 1) * n + x], crack[(y + 1) * n + x]));
                            rim = Mathf.Clamp01(nb - crack[y * n + x]) * Mathf.Clamp01(1.05f - r * 1.05f);
                        }
                        float lum = Mathf.Lerp(0.20f + 0.08f * grain, 0.03f, cr) + rim * 0.22f; // terra escura neutra; fenda quase preta
                        a = Mathf.Clamp01(a + rim * 0.35f);
                        byte c = (byte)(Mathf.Clamp01(lum) * 255f);
                        px32[y * n + x] = new Color32(c, (byte)(c * 0.97f), (byte)(c * 0.93f), (byte)(a * 255f));
                    }
                _decalTex = NewTex("pd_earth_crack_decal", n);
                _decalTex.SetPixels32(px32);
                _decalTex.Apply(true, false);
                return _decalTex;
            }
        }

        /// <summary>Fumaça soft: bolha radial suave recortada por fbm (sem bordas duras).</summary>
        internal static Texture2D DustTexture
        {
            get
            {
                if (_dustTex != null) return _dustTex;
                const int n = 64;
                var px = new Color32[n * n];
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float u = (x + 0.5f) / n * 2f - 1f, v = (y + 0.5f) / n * 2f - 1f;
                        float r = Mathf.Sqrt(u * u + v * v);
                        float fall = Mathf.Clamp01(1f - r); fall = fall * fall * (3f - 2f * fall);
                        float puff = Fbm(u * 2.6f + 3f, v * 2.6f + 1f, 11);
                        float a = Mathf.Clamp01(fall * (0.35f + 0.9f * puff) - 0.05f);
                        byte c = (byte)(Mathf.Lerp(0.82f, 1f, puff) * 255f);
                        px[y * n + x] = new Color32(c, c, c, (byte)(a * 255f));
                    }
                _dustTex = NewTex("pd_earth_dust", n);
                _dustTex.SetPixels32(px);
                _dustTex.Apply(true, false);
                return _dustTex;
            }
        }

        private static Material DecalMat => _decalMat != null ? _decalMat : (_decalMat = DarkSpawnVfxAssets.AlphaBlend(DecalTexture, "pd_earth_crack_decal"));
        private static Material DustMat => _dustMat != null ? _dustMat : (_dustMat = DarkSpawnVfxAssets.AlphaBlend(DustTexture, "pd_earth_dust"));
        private static Material RockMat => _rockMat != null ? _rockMat : (_rockMat = DarkSpawnVfxAssets.DebrisMat);
    }
}
