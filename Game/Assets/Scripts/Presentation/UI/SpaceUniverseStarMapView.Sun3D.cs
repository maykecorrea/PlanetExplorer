using System;
using PlanetDiscover.Core.Cosmos;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    public sealed partial class SpaceUniverseStarMapView
    {
        private enum SunParticleArchetype
        {
            Orbit3D = 0,
            ParkerEject = 1,
            ProminenceMote = 2,
            CoronaDust = 3
        }

        private struct SunCssParticle
        {
            public VisualElement El;
            public SunParticleArchetype Kind;
            public float Phase;
            public float Speed;
            public float ParamA;   // Orbit: semiMajor (sR) | Eject: baseAngle | Prom: baseAngle | Dust: radius (sR)
            public float ParamB;   // Orbit: eccentricity   | Eject: maxR (sR) | Prom: peakH (sR) | Dust: angle
            public float ParamC;   // Orbit: tiltX (rad)    | Eject: twist     | Prom: arcSpan    | Dust: twinkleSpeed
            public float ParamD;   // Orbit: rollZ (rad)    | Eject: baseSize  | Prom: baseSize   | Dust: baseSize
            public float BaseSize;
            public bool InFront;
        }

        private static Texture2D s_sunBloomTex;
        private static Texture2D s_sunSparkTex;
        private static Texture2D s_sunStreakTex;
        private static Texture2D s_sunCoronaFlareTex;
        private static Texture2D s_sunPhotosphereFallbackTex;
        private static StyleSheet s_sunStyleSheet;

        private SpaceStarMapSun3DStage _sunStage;
        private bool _ownsSunStage;
        private bool _sunDisposed;

        private VisualElement _sunLayer;
        private VisualElement _sunRig;
        private VisualElement _sunAuraOuter;
        private VisualElement _sunAuraInner;
        private VisualElement _sunCoronaCcw;
        private VisualElement _sunCoronaCw;
        private VisualElement _sunAnamorphicFlare;
        private VisualElement _sunRimRing;
        private VisualElement _sunParticlesBack;
        private VisualElement _sunParticlesFront;
        private Image _sun3DViewport;
        private VisualElement _sunFallbackCore;
        private VisualElement[] _sunPulseRings;
        private SunCssParticle[] _sunParticles;

        private float _lastSunRpx = 24f;
        private bool _sunRigVisible;

        /// <summary>Quantidade de partículas CSS/USS vivas em órbita/erupção no Sol do Atlas Estelar.</summary>
        public int SunCssParticleCount => _sunParticles != null ? _sunParticles.Length : 0;

        /// <summary>Indica se a camada 3D + partículas CSS do Sol está montada no Atlas Estelar.</summary>
        public bool HasLive3DSunLayer => _sunLayer != null && _sun3DViewport != null && _sunParticles != null && _sunParticles.Length > 0;

        /// <summary>Estúdio 3D usado por esta instância do mapa (compartilhado ou próprio).</summary>
        public SpaceStarMapSun3DStage Sun3DStage => _sunStage;

        private void BuildSun3DAndCssLayer(SpaceStarMapSun3DStage sharedSunStage)
        {
            if (s_sunStyleSheet == null)
                s_sunStyleSheet = Resources.Load<StyleSheet>(SpaceStarMapSun3DStage.SunCssUssResource);
            if (s_sunStyleSheet != null)
                Root.styleSheets.Add(s_sunStyleSheet);

            if (sharedSunStage != null)
            {
                _sunStage = sharedSunStage;
                _ownsSunStage = false;
            }
            else
            {
                _sunStage = new SpaceStarMapSun3DStage();
                _ownsSunStage = true;
            }
            _sunStage.EnsureBuilt();

            EnsureSunProceduralTextures();

            _sunLayer = new VisualElement { name = "StarMapSun3DLayer" };
            _sunLayer.AddToClassList("pd-starmap-sun-layer");
            _sunLayer.pickingMode = PickingMode.Ignore;
            _sunLayer.style.position = Position.Absolute;
            _sunLayer.style.left = 0;
            _sunLayer.style.right = 0;
            _sunLayer.style.top = 0;
            _sunLayer.style.bottom = 0;
            _sunLayer.style.overflow = Overflow.Hidden;
            Root.Add(_sunLayer);

            _sunRig = new VisualElement { name = "StarMapSun3DRig" };
            _sunRig.AddToClassList("pd-starmap-sun-rig");
            _sunRig.pickingMode = PickingMode.Ignore;
            _sunRig.style.position = Position.Absolute;
            _sunRig.style.width = 0;
            _sunRig.style.height = 0;
            _sunRig.style.overflow = Overflow.Visible;
            _sunRig.style.display = DisplayStyle.None;
            _sunLayer.Add(_sunRig);

            // 1. Aura térmica profunda (gradiente gaussiano real sem anéis em escada)
            _sunAuraOuter = CreateSunSpriteElement("StarMapSunAuraOuter", "pd-sun-aura-outer", s_sunBloomTex);
            _sunRig.Add(_sunAuraOuter);

            // 2. Halo interno incandescente pulsante
            _sunAuraInner = CreateSunSpriteElement("StarMapSunAuraInner", "pd-sun-aura-inner", s_sunBloomTex);
            _sunRig.Add(_sunAuraInner);

            // 3. Coroa volumétrica dupla contra-rotativa (vfx_solar_corona_flare.png)
            Texture2D coronaTex = s_sunCoronaFlareTex != null ? s_sunCoronaFlareTex : s_sunBloomTex;
            _sunCoronaCcw = CreateSunSpriteElement("StarMapSunCoronaCcw", "pd-sun-corona-ccw", coronaTex);
            _sunRig.Add(_sunCoronaCcw);

            _sunCoronaCw = CreateSunSpriteElement("StarMapSunCoronaCw", "pd-sun-corona-cw", coronaTex);
            _sunRig.Add(_sunCoronaCw);

            // 3b. Brilho anamórfico cinematográfico atrás da esfera 3D (dispara raios laterais sem embaçar a fotosfera)
            _sunAnamorphicFlare = CreateSunSpriteElement("StarMapSunAnamorphicFlare", "pd-sun-anamorphic-flare", s_sunStreakTex);
            _sunRig.Add(_sunAnamorphicFlare);

            // 4. Duas ondas de pulso coronal CSS (border-radius: 50% expandindo e dissipando suavemente)
            _sunPulseRings = new VisualElement[2];
            for (int i = 0; i < _sunPulseRings.Length; i++)
            {
                var ring = new VisualElement { name = "StarMapSunPulseRing_" + i };
                ring.AddToClassList("pd-sun-pulse-ring");
                ring.pickingMode = PickingMode.Ignore;
                ring.style.position = Position.Absolute;
                SetPercentRadius(ring, 50f);
                _sunRig.Add(ring);
                _sunPulseRings[i] = ring;
            }

            // 5. Camada de partículas CSS no plano traseiro (z < 0 atrás da esfera 3D)
            _sunParticlesBack = new VisualElement { name = "StarMapSunParticlesBack" };
            _sunParticlesBack.AddToClassList("pd-sun-particles-back");
            _sunParticlesBack.pickingMode = PickingMode.Ignore;
            _sunParticlesBack.style.position = Position.Absolute;
            _sunParticlesBack.style.overflow = Overflow.Visible;
            _sunRig.Add(_sunParticlesBack);

            // 6. Esfera 3D viva do Sol (RenderTexture 512x512 MSAA transparente)
            _sun3DViewport = new Image
            {
                name = "StarMapSun3DViewport",
                scaleMode = ScaleMode.StretchToFill,
                image = _sunStage.StageTexture
            };
            _sun3DViewport.AddToClassList("pd-sun-3d-viewport");
            _sun3DViewport.pickingMode = PickingMode.Ignore;
            _sun3DViewport.style.position = Position.Absolute;
            _sunRig.Add(_sun3DViewport);

            // Fallback circular texturizado caso rodando em modo headless (sem GPU)
            _sunFallbackCore = new VisualElement { name = "StarMapSunFallbackCore" };
            _sunFallbackCore.AddToClassList("pd-sun-3d-fallback");
            _sunFallbackCore.pickingMode = PickingMode.Ignore;
            _sunFallbackCore.style.position = Position.Absolute;
            SetPercentRadius(_sunFallbackCore, 50f);
            if (s_sunPhotosphereFallbackTex != null)
            {
                _sunFallbackCore.style.backgroundImage = new StyleBackground(s_sunPhotosphereFallbackTex);
                _sunFallbackCore.style.backgroundSize = new StyleBackgroundSize(new BackgroundSize(BackgroundSizeType.Cover));
            }
            _sunFallbackCore.style.display = DisplayStyle.None;
            _sunRig.Add(_sunFallbackCore);

            // 7. Anel cromosférico fino sobre o limbo da esfera 3D
            _sunRimRing = new VisualElement { name = "StarMapSunRimRing" };
            _sunRimRing.AddToClassList("pd-sun-rim-ring");
            _sunRimRing.pickingMode = PickingMode.Ignore;
            _sunRimRing.style.position = Position.Absolute;
            SetPercentRadius(_sunRimRing, 50f);
            _sunRig.Add(_sunRimRing);

            // 8. Camada de partículas CSS no plano frontal (z >= 0 passando NA FRENTE da esfera 3D + ejeções)
            _sunParticlesFront = new VisualElement { name = "StarMapSunParticlesFront" };
            _sunParticlesFront.AddToClassList("pd-sun-particles-front");
            _sunParticlesFront.pickingMode = PickingMode.Ignore;
            _sunParticlesFront.style.position = Position.Absolute;
            _sunParticlesFront.style.overflow = Overflow.Visible;
            _sunRig.Add(_sunParticlesFront);

            BuildSunCssParticles();
        }

        private void BuildSunCssParticles()
        {
            int orbitCount = IsExpanded ? 12 : 6;
            int ejectCount = IsExpanded ? 14 : 8;
            int promCount = IsExpanded ? 8 : 4;
            int dustCount = IsExpanded ? 10 : 4;
            int total = orbitCount + ejectCount + promCount + dustCount;

            _sunParticles = new SunCssParticle[total];
            var rng = new System.Random(IsExpanded ? 94871 : 41237);
            int idx = 0;

            // Arquétipo 1: Faíscas coronais em órbitas 3D inclinadas (cruzam atrás e na frente da esfera 3D)
            for (int i = 0; i < orbitCount; i++)
            {
                float semiMajor = 1.24f + (float)rng.NextDouble() * 1.15f;
                float ecc = 0.06f + (float)rng.NextDouble() * 0.22f;
                float tiltX = (22f + (float)rng.NextDouble() * 52f) * Mathf.Deg2Rad;
                if ((i & 1) == 1) tiltX = -tiltX;
                float rollZ = (float)rng.NextDouble() * Mathf.PI * 2f;
                float dir = (i % 3 == 0) ? -1f : 1f;
                float speed = dir * (0.58f + (2.4f - semiMajor) * 0.42f + (float)rng.NextDouble() * 0.22f);
                float baseSize = (IsExpanded ? 5.2f : 3.4f) + (float)rng.NextDouble() * (IsExpanded ? 4.4f : 2.2f);

                var el = CreateSunParticleElement("SunOrbitP_" + i, "pd-sun-particle--orbit");
                _sunParticlesFront.Add(el);
                _sunParticles[idx++] = new SunCssParticle
                {
                    El = el,
                    Kind = SunParticleArchetype.Orbit3D,
                    Phase = (float)rng.NextDouble() * Mathf.PI * 2f,
                    Speed = speed,
                    ParamA = semiMajor,
                    ParamB = ecc,
                    ParamC = tiltX,
                    ParamD = rollZ,
                    BaseSize = baseSize,
                    InFront = true
                };
            }

            // Arquétipo 2: Ejeções de massa coronal / Vento solar em espiral de Parker (faíscas alongadas na tangente)
            for (int i = 0; i < ejectCount; i++)
            {
                float baseAng = (i / (float)ejectCount) * Mathf.PI * 2f + (float)rng.NextDouble() * 0.45f;
                float maxR = 2.65f + (float)rng.NextDouble() * 1.45f;
                float twist = (0.50f + (float)rng.NextDouble() * 0.55f) * ((i & 1) == 0 ? 1f : -1f);
                float speed = 0.20f + (float)rng.NextDouble() * 0.24f;
                float baseSize = (IsExpanded ? 4.4f : 2.9f) + (float)rng.NextDouble() * (IsExpanded ? 3.8f : 2.0f);

                var el = CreateSunParticleElement("SunEjectP_" + i, "pd-sun-particle--eject");
                _sunParticlesFront.Add(el);
                _sunParticles[idx++] = new SunCssParticle
                {
                    El = el,
                    Kind = SunParticleArchetype.ParkerEject,
                    Phase = (float)rng.NextDouble(),
                    Speed = speed,
                    ParamA = baseAng,
                    ParamB = maxR,
                    ParamC = twist,
                    ParamD = baseSize,
                    BaseSize = baseSize,
                    InFront = true
                };
            }

            // Arquétipo 3: Labaredas & proeminências eruptivas rente à cromosfera
            for (int i = 0; i < promCount; i++)
            {
                float baseAng = (i / (float)promCount) * Mathf.PI * 2f + (float)rng.NextDouble() * 0.65f;
                float peakH = 0.22f + (float)rng.NextDouble() * 0.36f;
                float arcSpan = (0.28f + (float)rng.NextDouble() * 0.34f) * ((i & 1) == 0 ? 1f : -1f);
                float speed = 0.32f + (float)rng.NextDouble() * 0.34f;
                float baseSize = (IsExpanded ? 6.2f : 3.8f) + (float)rng.NextDouble() * (IsExpanded ? 4.8f : 2.4f);

                var el = CreateSunParticleElement("SunPromP_" + i, "pd-sun-particle--prominence");
                _sunParticlesFront.Add(el);
                _sunParticles[idx++] = new SunCssParticle
                {
                    El = el,
                    Kind = SunParticleArchetype.ProminenceMote,
                    Phase = (float)rng.NextDouble(),
                    Speed = speed,
                    ParamA = baseAng,
                    ParamB = peakH,
                    ParamC = arcSpan,
                    ParamD = baseSize,
                    BaseSize = baseSize,
                    InFront = true
                };
            }

            // Arquétipo 4: Poeira estelar dourada cintilando na coroa externa
            for (int i = 0; i < dustCount; i++)
            {
                float rad = 1.65f + (float)rng.NextDouble() * 1.95f;
                float ang = (float)rng.NextDouble() * Mathf.PI * 2f;
                float speed = (0.06f + (float)rng.NextDouble() * 0.12f) * ((i & 1) == 0 ? 1f : -1f);
                float twinkle = 1.6f + (float)rng.NextDouble() * 2.6f;
                float baseSize = (IsExpanded ? 3.2f : 2.2f) + (float)rng.NextDouble() * (IsExpanded ? 3.0f : 1.6f);

                var el = CreateSunParticleElement("SunDustP_" + i, "pd-sun-particle--dust");
                _sunParticlesBack.Add(el);
                _sunParticles[idx++] = new SunCssParticle
                {
                    El = el,
                    Kind = SunParticleArchetype.CoronaDust,
                    Phase = (float)rng.NextDouble() * Mathf.PI * 2f,
                    Speed = speed,
                    ParamA = rad,
                    ParamB = ang,
                    ParamC = twinkle,
                    ParamD = baseSize,
                    BaseSize = baseSize,
                    InFront = false
                };
            }
        }

        private static VisualElement CreateSunSpriteElement(string name, string ussClass, Texture2D tex)
        {
            var e = new VisualElement { name = name };
            e.AddToClassList(ussClass);
            e.pickingMode = PickingMode.Ignore;
            e.style.position = Position.Absolute;
            if (tex != null)
                e.style.backgroundImage = new StyleBackground(tex);
            return e;
        }

        private static VisualElement CreateSunParticleElement(string name, string archetypeClass)
        {
            var e = new VisualElement { name = name };
            e.AddToClassList("pd-sun-particle");
            e.AddToClassList(archetypeClass);
            e.pickingMode = PickingMode.Ignore;
            e.style.position = Position.Absolute;
            SetPercentRadius(e, 50f);
            if (s_sunSparkTex != null)
                e.style.backgroundImage = new StyleBackground(s_sunSparkTex);
            return e;
        }

        private static void SetPercentRadius(VisualElement e, float pct)
        {
            var r = Length.Percent(pct);
            e.style.borderTopLeftRadius = r;
            e.style.borderTopRightRadius = r;
            e.style.borderBottomLeftRadius = r;
            e.style.borderBottomRightRadius = r;
        }

        private static void SetCenteredBox(VisualElement e, float cx, float cy, float w, float h)
        {
            e.style.left = cx - w * 0.5f;
            e.style.top = cy - h * 0.5f;
            e.style.width = w;
            e.style.height = h;
        }

        /// <summary>
        /// Atualiza o Sol 3D + 44 partículas CSS/USS em 60 FPS contínuos (independente do throttle 30 Hz dos rótulos),
        /// acompanhando pan/zoom/tween sem nenhum atraso de frame.
        /// </summary>
        private void TickSun3DVisuals(float dt, float t)
        {
            if (_sunDisposed || _sunRig == null) return;
            if (Root.resolvedStyle.display == DisplayStyle.None) return;

            float w = _canvas.contentRect.width;
            float h = _canvas.contentRect.height;
            if (float.IsNaN(w) || w < 8f || h < 8f) return;

            // Avança o estúdio 3D se for proprietário (quando compartilhado, SpaceFlightHudOverlay também avança com dedupe por frame)
            if (_sunStage != null)
            {
                if (_ownsSunStage && !_sunStage.IsStageVisible)
                    _sunStage.SetStageVisible(true);
                _sunStage.Tick(dt, t);
            }

            float scale = _fitScale * _zoom;
            var sunPt = UniverseStarMapRules.WorldToMap(0f, 0f, _panX, _panZ, scale, w, h);
            float sR = ResolveCurrentSunRadius(scale);
            _lastSunRpx = sR;

            float cullMargin = sR * 4.6f;
            bool onScreen = sunPt.X >= -cullMargin && sunPt.X <= w + cullMargin
                         && sunPt.Y >= -cullMargin && sunPt.Y <= h + cullMargin;

            if (!onScreen)
            {
                if (_sunRigVisible)
                {
                    _sunRig.style.display = DisplayStyle.None;
                    _sunRigVisible = false;
                }
                return;
            }

            if (!_sunRigVisible)
            {
                _sunRig.style.display = DisplayStyle.Flex;
                _sunRigVisible = true;
            }

            _sunRig.style.left = sunPt.X;
            _sunRig.style.top = sunPt.Y;

            // 1. Auras volumétricas suaves (zero bandas concêntricas)
            float breathe = 1f + 0.045f * Mathf.Sin(t * 1.95f);
            float outerD = sR * 7.60f * breathe;
            SetCenteredBox(_sunAuraOuter, 0f, 0f, outerD, outerD);
            _sunAuraOuter.style.opacity = 0.88f + 0.12f * Mathf.Sin(t * 1.25f);

            float innerD = sR * 4.35f * (1f + 0.035f * Mathf.Sin(t * 2.65f + 0.9f));
            SetCenteredBox(_sunAuraInner, 0f, 0f, innerD, innerD);
            _sunAuraInner.style.opacity = 0.90f + 0.10f * Mathf.Sin(t * 2.4f);

            // 2. Duas camadas de coroa solar contra-rotativas calibradas no raio de raízes (0.35) de vfx_solar_corona_flare.png
            float ccwD = sR * 6.35f * (1f + 0.04f * Mathf.Sin(t * 1.55f + 1.4f));
            SetCenteredBox(_sunCoronaCcw, 0f, 0f, ccwD, ccwD);
            _sunCoronaCcw.style.rotate = new Rotate(Angle.Degrees((-t * 5.8f) % 360f));
            _sunCoronaCcw.style.opacity = 0.78f + 0.14f * Mathf.Sin(t * 1.35f);

            float cwD = sR * 5.65f * (1f + 0.03f * Mathf.Sin(t * 2.15f));
            SetCenteredBox(_sunCoronaCw, 0f, 0f, cwD, cwD);
            _sunCoronaCw.style.rotate = new Rotate(Angle.Degrees((t * 8.4f) % 360f));
            _sunCoronaCw.style.opacity = 0.90f + 0.10f * Mathf.Sin(t * 2.05f + 0.7f);

            // 3. Ondas expansivas ultra-delicadas de vento coronal CSS (sem competir com as linhas orbitais)
            for (int i = 0; i < _sunPulseRings.Length; i++)
            {
                float u = Repeat(t * 0.22f + i * 0.5f, 1f);
                float eased = 1f - (1f - u) * (1f - u);
                float ringD = sR * 2f * (1.04f + eased * 1.12f);
                SetCenteredBox(_sunPulseRings[i], 0f, 0f, ringD, ringD);
                float alpha = Mathf.Sin(u * Mathf.PI) * (1f - u) * (IsExpanded ? 0.24f : 0.16f);
                _sunPulseRings[i].style.opacity = alpha;
            }

            // 4. Viewport da esfera 3D viva (alinhada pixel-a-pixel com o raio sR * 1.06)
            bool useLiveRt = _sunStage != null
                          && _sunStage.StageTexture != null
                          && SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null;

            float sphereVisualR = sR * 1.06f;
            if (useLiveRt)
            {
                if (_sun3DViewport.image != _sunStage.StageTexture)
                    _sun3DViewport.image = _sunStage.StageTexture;
                float rtQuadD = (sphereVisualR * 2f) / SpaceStarMapSun3DStage.SunRadiusToHalfExtentRatio;
                SetCenteredBox(_sun3DViewport, 0f, 0f, rtQuadD, rtQuadD);
                _sun3DViewport.style.display = DisplayStyle.Flex;
                _sunFallbackCore.style.display = DisplayStyle.None;
            }
            else
            {
                float fbD = sphereVisualR * 2f;
                SetCenteredBox(_sunFallbackCore, 0f, 0f, fbD, fbD);
                _sunFallbackCore.style.rotate = new Rotate(Angle.Degrees((t * 6.5f) % 360f));
                _sunFallbackCore.style.display = DisplayStyle.Flex;
                _sun3DViewport.style.display = DisplayStyle.None;
            }

            // 5. Anel cromosférico fino + brilho anamórfico cinematográfico (atrás da esfera 3D)
            float rimD = sphereVisualR * 2.04f;
            SetCenteredBox(_sunRimRing, 0f, 0f, rimD, rimD);
            _sunRimRing.style.opacity = 0.36f + 0.18f * Mathf.Sin(t * 2.8f);

            float flareW = sR * 7.60f * (1f + 0.06f * Mathf.Sin(t * 1.7f));
            float flareH = Math.Max(4f, sR * 1.12f);
            SetCenteredBox(_sunAnamorphicFlare, 0f, 0f, flareW, flareH);
            _sunAnamorphicFlare.style.rotate = new Rotate(Angle.Degrees(-11f + Mathf.Sin(t * 0.55f) * 2.2f));
            _sunAnamorphicFlare.style.opacity = (IsExpanded ? 0.52f : 0.38f) + 0.12f * Mathf.Sin(t * 2.3f);

            // 6. Atualização 60 FPS das partículas CSS (4 arquétipos com profundidade 3D frente/trás)
            UpdateSunCssParticles(sR, t);
        }

        private void UpdateSunCssParticles(float sR, float t)
        {
            if (_sunParticles == null) return;
            float sizeScale = Mathf.Clamp(sR / (IsExpanded ? 40f : 18f), 0.52f, 1.85f);

            for (int i = 0; i < _sunParticles.Length; i++)
            {
                ref var p = ref _sunParticles[i];
                switch (p.Kind)
                {
                    case SunParticleArchetype.Orbit3D:
                    {
                        float ang = p.Phase + t * p.Speed;
                        float a = p.ParamA * sR;
                        float b = a * (1f - p.ParamB);
                        float cosA = Mathf.Cos(ang);
                        float sinA = Mathf.Sin(ang);
                        float ox = cosA * a;
                        float oz = sinA * b;

                        float sinT = Mathf.Sin(p.ParamC);
                        float cosT = Mathf.Cos(p.ParamC);
                        float ty = -oz * sinT;
                        float tz = oz * cosT;

                        float cosR = Mathf.Cos(p.ParamD);
                        float sinR = Mathf.Sin(p.ParamD);
                        float sx = ox * cosR - ty * sinR;
                        float sy = ox * sinR + ty * cosR;

                        // Vetor tangente em tela para alongamento sutil na direção da órbita
                        float dox = -sinA * a * p.Speed;
                        float doz = cosA * b * p.Speed;
                        float dty = -doz * sinT;
                        float dsx = dox * cosR - dty * sinR;
                        float dsy = dox * sinR + dty * cosR;
                        float rotDeg = Mathf.Atan2(dsy, dsx) * Mathf.Rad2Deg;

                        bool front = tz >= 0f;
                        if (front != p.InFront)
                        {
                            p.InFront = front;
                            if (front) _sunParticlesFront.Add(p.El);
                            else _sunParticlesBack.Add(p.El);
                        }

                        float depth01 = Mathf.Clamp01((tz / Math.Max(1f, a) + 1f) * 0.5f);
                        float persp = 0.62f + depth01 * 0.56f;
                        float sz = p.BaseSize * sizeScale * persp;
                        float twinkle = 0.82f + 0.18f * Mathf.Sin(t * 4.5f + p.Phase * 2f);

                        SetCenteredBox(p.El, sx, sy, sz * 1.65f, sz * 0.92f);
                        p.El.style.rotate = new Rotate(Angle.Degrees(rotDeg));
                        p.El.style.opacity = (front ? 0.94f : 0.48f) * twinkle;
                        p.El.style.unityBackgroundImageTintColor = front
                            ? new Color(1.00f, 0.95f, 0.72f, 1f)
                            : new Color(1.00f, 0.60f, 0.18f, 1f);
                        break;
                    }

                    case SunParticleArchetype.ParkerEject:
                    {
                        float u = Repeat(t * p.Speed + p.Phase, 1f);
                        float eased = 1f - (1f - u) * (1f - u);
                        float r = sR * (1.02f + eased * (p.ParamB - 1.02f));
                        float theta = p.ParamA + u * p.ParamC;

                        float sx = Mathf.Cos(theta) * r;
                        float sy = Mathf.Sin(theta) * r;

                        // Tangente da espiral de Parker
                        float dr = 2f * (1f - u) * (p.ParamB - 1.02f) * sR;
                        float dTheta = p.ParamC;
                        float vx = dr * Mathf.Cos(theta) - r * dTheta * Mathf.Sin(theta);
                        float vy = dr * Mathf.Sin(theta) + r * dTheta * Mathf.Cos(theta);
                        float rotDeg = Mathf.Atan2(vy, vx) * Mathf.Rad2Deg;

                        float fadeIn = Mathf.Clamp01(u / 0.14f);
                        float fadeOut = Mathf.Clamp01((1f - u) / 0.48f);
                        float alpha = fadeIn * fadeOut * fadeOut * 0.92f;

                        float sz = p.BaseSize * sizeScale * (1.15f - u * 0.55f);
                        SetCenteredBox(p.El, sx, sy, sz * 2.55f, sz * 0.88f);
                        p.El.style.rotate = new Rotate(Angle.Degrees(rotDeg));
                        p.El.style.opacity = alpha;
                        p.El.style.unityBackgroundImageTintColor = SampleSolarBlackbodyColor(u);
                        break;
                    }

                    case SunParticleArchetype.ProminenceMote:
                    {
                        float u = Repeat(t * p.Speed + p.Phase, 1f);
                        float arch = Mathf.Sin(u * Mathf.PI);
                        float r = sR * (0.98f + arch * p.ParamB);
                        float theta = p.ParamA + (u - 0.5f) * p.ParamC;

                        float sx = Mathf.Cos(theta) * r;
                        float sy = Mathf.Sin(theta) * r;
                        float sz = p.BaseSize * sizeScale * (0.55f + arch * 0.72f);

                        SetCenteredBox(p.El, sx, sy, sz, sz);
                        p.El.style.opacity = arch * 0.92f;
                        p.El.style.unityBackgroundImageTintColor = Color.Lerp(
                            new Color(1.00f, 0.44f, 0.08f, 1f),
                            new Color(1.00f, 0.94f, 0.62f, 1f),
                            arch);
                        break;
                    }

                    case SunParticleArchetype.CoronaDust:
                    {
                        float ang = p.ParamB + t * p.Speed;
                        float r = p.ParamA * sR * (1f + 0.04f * Mathf.Sin(t * 0.8f + p.Phase));
                        float sx = Mathf.Cos(ang) * r;
                        float sy = Mathf.Sin(ang) * r;
                        float twinkle = 0.20f + 0.52f * (0.5f + 0.5f * Mathf.Sin(t * p.ParamC + p.Phase));
                        float sz = p.BaseSize * sizeScale * (0.85f + 0.30f * twinkle);

                        SetCenteredBox(p.El, sx, sy, sz, sz);
                        p.El.style.opacity = twinkle;
                        break;
                    }
                }
            }
        }

        private float ResolveCurrentSunRadius(float scale)
        {
            if (_markers.Count > 0 && _markers[0].Kind == KindSun)
                return Math.Max(5f, _markers[0].Rpx);
            float u = RealScale ? 18f : 0.20f;
            float r = u * scale;
            return Mathf.Clamp(r, IsExpanded ? 9f : 5f, IsExpanded ? 84f : 32f);
        }

        private static Color SampleSolarBlackbodyColor(float u)
        {
            if (u < 0.28f)
            {
                return Color.Lerp(
                    new Color(1.00f, 0.98f, 0.80f, 1f),
                    new Color(1.00f, 0.78f, 0.28f, 1f),
                    u / 0.28f);
            }
            if (u < 0.66f)
            {
                return Color.Lerp(
                    new Color(1.00f, 0.78f, 0.28f, 1f),
                    new Color(1.00f, 0.44f, 0.08f, 1f),
                    (u - 0.28f) / 0.38f);
            }
            return Color.Lerp(
                new Color(1.00f, 0.44f, 0.08f, 1f),
                new Color(0.86f, 0.16f, 0.03f, 1f),
                (u - 0.66f) / 0.34f);
        }

        /// <summary>
        /// Substitui os antigos círculos 2D chapados e raios retos por filamentos magnéticos orgânicos (curvas Bézier)
        /// e irradiação sutil no canvas de fundo, deixando o protagonismo para a esfera 3D + coroa + partículas CSS.
        /// </summary>
        private void DrawSunOrganicBackgroundAccent(Painter2D p, Vector2 sun, float sR, float t)
        {
            // Irradiação cósmica ultra-sutil (sem degraus de cor visíveis)
            float pulse = 1f + 0.04f * Mathf.Sin(t * 1.9f);
            Disc(p, sun, sR * 4.6f * pulse, new Color(1.00f, 0.46f, 0.10f, 0.018f));
            Disc(p, sun, sR * 3.1f * pulse, new Color(1.00f, 0.58f, 0.14f, 0.024f));

            // 6 filamentos magnéticos orgânicos (arcos Bézier vivos) ondulando ao redor do limbo solar
            const int LoopCount = 6;
            const int Segs = 10;
            for (int k = 0; k < LoopCount; k++)
            {
                float baseA = t * 0.09f + k * (Mathf.PI * 2f / LoopCount);
                float span = 0.26f + 0.10f * Mathf.Sin(t * 0.9f + k * 1.7f);
                float sway = Mathf.Sin(t * (1.45f + k * 0.18f) + k * 2.1f);
                float peakR = sR * (1.30f + 0.16f * sway);
                float footR = sR * 0.98f;

                float a0 = baseA - span;
                float a1 = baseA + span;
                float aMid = baseA + 0.08f * Mathf.Cos(t * 1.2f + k);

                Vector2 p0 = sun + new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * footR;
                Vector2 p2 = sun + new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * footR;
                Vector2 p1 = sun + new Vector2(Mathf.Cos(aMid), Mathf.Sin(aMid)) * (peakR * 1.32f);

                float glowAlpha = 0.16f + 0.12f * (0.5f + 0.5f * sway);
                StrokeQuadraticArc(p, p0, p1, p2, Segs, new Color(1.00f, 0.52f, 0.10f, glowAlpha), IsExpanded ? 3.2f : 1.8f);
                StrokeQuadraticArc(p, p0, p1, p2, Segs, new Color(1.00f, 0.88f, 0.46f, glowAlpha * 1.15f), IsExpanded ? 1.1f : 0.7f);
            }
        }

        private static void StrokeQuadraticArc(Painter2D p, Vector2 p0, Vector2 p1, Vector2 p2, int segs, Color col, float width)
        {
            p.strokeColor = col;
            p.lineWidth = width;
            p.BeginPath();
            for (int s = 0; s <= segs; s++)
            {
                float u = s / (float)segs;
                float inv = 1f - u;
                Vector2 pt = inv * inv * p0 + 2f * inv * u * p1 + u * u * p2;
                if (s == 0) p.MoveTo(pt);
                else p.LineTo(pt);
            }
            p.Stroke();
        }

        private static void EnsureSunProceduralTextures()
        {
            if (s_sunCoronaFlareTex == null)
                s_sunCoronaFlareTex = Resources.Load<Texture2D>(SpaceFlightWorld3DController.SunCoronaFlareTexResource);
            if (s_sunPhotosphereFallbackTex == null)
                s_sunPhotosphereFallbackTex = Resources.Load<Texture2D>(SpaceFlightWorld3DController.SunPhotosphereTexResource);

            if (s_sunBloomTex == null)
            {
                const int S = 128;
                var tex = new Texture2D(S, S, TextureFormat.RGBA32, mipChain: false)
                {
                    name = "StarMapSunGaussianBloomTex",
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear
                };
                var px = new Color32[S * S];
                float half = (S - 1) * 0.5f;
                for (int y = 0; y < S; y++)
                {
                    float dy = (y - half) / half;
                    for (int x = 0; x < S; x++)
                    {
                        float dx = (x - half) / half;
                        float r2 = dx * dx + dy * dy;
                        if (r2 >= 1f)
                        {
                            px[y * S + x] = new Color32(255, 248, 232, 0);
                            continue;
                        }
                        float r = Mathf.Sqrt(r2);
                        float softEdge = 1f - r;
                        float a = Mathf.Clamp01(Mathf.Pow(softEdge, 2.4f) * 0.62f + Mathf.Exp(-r2 * 6.8f) * 0.52f * softEdge);
                        px[y * S + x] = new Color32(255, 248, 232, (byte)Mathf.RoundToInt(a * 255f));
                    }
                }
                tex.SetPixels32(px);
                tex.Apply(false, true);
                s_sunBloomTex = tex;
            }

            if (s_sunSparkTex == null)
            {
                const int S = 64;
                var tex = new Texture2D(S, S, TextureFormat.RGBA32, mipChain: false)
                {
                    name = "StarMapSunCssParticleGlowTex",
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear
                };
                var px = new Color32[S * S];
                float half = (S - 1) * 0.5f;
                for (int y = 0; y < S; y++)
                {
                    float dy = (y - half) / half;
                    for (int x = 0; x < S; x++)
                    {
                        float dx = (x - half) / half;
                        float r2 = dx * dx + dy * dy;
                        if (r2 >= 1f)
                        {
                            px[y * S + x] = new Color32(255, 255, 255, 0);
                            continue;
                        }
                        float core = Mathf.Exp(-r2 * 18.0f);
                        float halo = Mathf.Exp(-r2 * 4.2f) * (1f - r2);
                        float a = Mathf.Clamp01(core * 0.96f + halo * 0.56f);
                        px[y * S + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                    }
                }
                tex.SetPixels32(px);
                tex.Apply(false, true);
                s_sunSparkTex = tex;
            }

            if (s_sunStreakTex == null)
            {
                const int W = 128;
                const int H = 32;
                var tex = new Texture2D(W, H, TextureFormat.RGBA32, mipChain: false)
                {
                    name = "StarMapSunAnamorphicStreakTex",
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear
                };
                var px = new Color32[W * H];
                float hx = (W - 1) * 0.5f;
                float hy = (H - 1) * 0.5f;
                for (int y = 0; y < H; y++)
                {
                    float dy = (y - hy) / hy;
                    float ey = Mathf.Exp(-dy * dy * 12.5f) * Mathf.Max(0f, 1f - dy * dy);
                    for (int x = 0; x < W; x++)
                    {
                        float dx = (x - hx) / hx;
                        float ex = Mathf.Exp(-dx * dx * 4.8f) * Mathf.Max(0f, 1f - dx * dx);
                        float core = Mathf.Exp(-(dx * dx * 16f + dy * dy * 18f));
                        float a = Mathf.Clamp01(ex * ey * 0.85f + core * 0.42f);
                        px[y * W + x] = new Color32(255, 246, 220, (byte)Mathf.RoundToInt(a * 255f));
                    }
                }
                tex.SetPixels32(px);
                tex.Apply(false, true);
                s_sunStreakTex = tex;
            }
        }

        public void Dispose()
        {
            if (_sunDisposed) return;
            _sunDisposed = true;
            if (_sun3DViewport != null)
                _sun3DViewport.image = null;
            if (_ownsSunStage && _sunStage != null)
                _sunStage.Dispose();
            _sunStage = null;
            _ownsSunStage = false;
        }
    }
}
