using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation.Vfx
{
    /// <summary>
    /// Portal dourado AAA usado na entrada e na fuga do Monstro Jackpot (Coletor Dourado).
    /// Reutiliza o shader <c>PlanetDiscover/VFX/CosmicPortalVortex</c> quando presente (com fallback URP/Unlit),
    /// anel orbital dourado rotativo, luz pontual quente e partículas cintilantes douradas.
    /// </summary>
    public sealed class GoldenJackpotPortalVfx : MonoBehaviour
    {
        private Transform _disc;
        private Transform _ring;
        private Light _pointLight;
        private ParticleSystem _sparks;
        private float _age;
        private float _holdSeconds = 1.15f;
        private float _openSeconds = 0.45f;
        private float _closeSeconds = 0.45f;
        private float _baseScale = 1.0f;

        public static GoldenJackpotPortalVfx Spawn(Vector3 worldPos, Quaternion rotation, float holdSeconds = 1.25f, float scale = 1.0f)
        {
            var root = new GameObject("GoldenJackpotPortalVfx");
            root.transform.position = worldPos + Vector3.up * (1.25f * scale);
            root.transform.rotation = rotation;
            var fx = root.AddComponent<GoldenJackpotPortalVfx>();
            fx._holdSeconds = Mathf.Max(0.4f, holdSeconds);
            fx._baseScale = Mathf.Max(0.5f, scale);
            fx.BuildVisuals();
            return fx;
        }

        private void BuildVisuals()
        {
            // 1) Membrana de vórtice dourado
            var discGo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            discGo.name = "GoldenPortalDisc";
            Destroy(discGo.GetComponent<Collider>());
            discGo.transform.SetParent(transform, false);
            discGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            discGo.transform.localScale = new Vector3(1.9f, 0.03f, 2.35f);
            _disc = discGo.transform;

            var discRend = discGo.GetComponent<MeshRenderer>();
            discRend.shadowCastingMode = ShadowCastingMode.Off;
            discRend.receiveShadows = false;
            var portalShader = Shader.Find(CosmicPortalArchVfx.ShaderName)
                            ?? Shader.Find("Universal Render Pipeline/Unlit")
                            ?? Shader.Find("Sprites/Default");
            var discMat = new Material(portalShader);
            if (discMat.HasProperty("_PrimaryColor")) discMat.SetColor("_PrimaryColor", new Color(1.00f, 0.78f, 0.14f, 0.92f));
            if (discMat.HasProperty("_SecondaryColor")) discMat.SetColor("_SecondaryColor", new Color(1.00f, 0.95f, 0.62f, 0.96f));
            if (discMat.HasProperty("_BaseColor")) discMat.SetColor("_BaseColor", new Color(1.00f, 0.80f, 0.18f, 0.88f));
            if (discMat.HasProperty("_Color")) discMat.SetColor("_Color", new Color(1.00f, 0.80f, 0.18f, 0.88f));
            discRend.sharedMaterial = discMat;

            // 2) Anel orbital dourado brilhante
            var ringGo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ringGo.name = "GoldenPortalHalo";
            Destroy(ringGo.GetComponent<Collider>());
            ringGo.transform.SetParent(transform, false);
            ringGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            ringGo.transform.localScale = new Vector3(2.22f, 0.015f, 2.68f);
            _ring = ringGo.transform;

            var ringRend = ringGo.GetComponent<MeshRenderer>();
            ringRend.shadowCastingMode = ShadowCastingMode.Off;
            ringRend.receiveShadows = false;
            var unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            var ringMat = new Material(unlit);
            if (ringMat.HasProperty("_BaseColor")) ringMat.SetColor("_BaseColor", new Color(1.00f, 0.88f, 0.34f, 0.65f));
            if (ringMat.HasProperty("_Color")) ringMat.SetColor("_Color", new Color(1.00f, 0.88f, 0.34f, 0.65f));
            ringRend.sharedMaterial = ringMat;

            // 3) Luz pontual dourada
            var lightGo = new GameObject("GoldenPortalLight");
            lightGo.transform.SetParent(transform, false);
            _pointLight = lightGo.AddComponent<Light>();
            _pointLight.type = LightType.Point;
            _pointLight.color = new Color(1.00f, 0.80f, 0.24f);
            _pointLight.intensity = 5.5f;
            _pointLight.range = 9.0f;
            _pointLight.shadows = LightShadows.None;

            // 4) Partículas douradas cintilantes em espiral
            var psGo = new GameObject("GoldenPortalSparks");
            psGo.transform.SetParent(transform, false);
            _sparks = psGo.AddComponent<ParticleSystem>();
            var main = _sparks.main;
            main.duration = 2.0f;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.95f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.1f, 2.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.20f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1.00f, 0.88f, 0.30f, 1.0f),
                new Color(1.00f, 0.65f, 0.08f, 0.9f));
            main.maxParticles = 72;

            var em = _sparks.emission;
            em.rateOverTime = 42f;

            var shape = _sparks.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 1.05f * _baseScale;

            var psr = psGo.GetComponent<ParticleSystemRenderer>();
            var tmpl = Resources.Load<Material>("VFX/SkillVfxAdditive");
            var pSh = (tmpl != null && tmpl.shader != null && tmpl.shader.isSupported)
                ? tmpl.shader
                : (Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? unlit);
            var sparkMat = new Material(pSh) { name = "Mat_GoldenPortalSparks" };
            var softTex = CreateSoftGlowTex();
            if (sparkMat.HasProperty("_BaseMap")) sparkMat.SetTexture("_BaseMap", softTex);
            if (sparkMat.HasProperty("_MainTex")) sparkMat.SetTexture("_MainTex", softTex);
            if (sparkMat.HasProperty("_BaseColor")) sparkMat.SetColor("_BaseColor", new Color(1.0f, 0.86f, 0.28f, 1.0f));
            if (sparkMat.HasProperty("_Color")) sparkMat.SetColor("_Color", new Color(1.0f, 0.86f, 0.28f, 1.0f));
            if (sparkMat.HasProperty("_Surface")) sparkMat.SetFloat("_Surface", 1f);
            if (sparkMat.HasProperty("_Blend")) sparkMat.SetFloat("_Blend", 2f);
            if (sparkMat.HasProperty("_BlendOp")) sparkMat.SetFloat("_BlendOp", (float)BlendOp.Add);
            if (sparkMat.HasProperty("_AlphaClip")) sparkMat.SetFloat("_AlphaClip", 0f);
            if (sparkMat.HasProperty("_SrcBlend")) sparkMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (sparkMat.HasProperty("_DstBlend")) sparkMat.SetFloat("_DstBlend", (float)BlendMode.One);
            if (sparkMat.HasProperty("_ZWrite")) sparkMat.SetFloat("_ZWrite", 0f);
            sparkMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            sparkMat.DisableKeyword("_ALPHATEST_ON");
            sparkMat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            sparkMat.SetOverrideTag("RenderType", "Transparent");
            sparkMat.renderQueue = (int)RenderQueue.Transparent + 50;
            psr.material = sparkMat;

            transform.localScale = Vector3.zero;
        }

        private static Texture2D _softGlowTex;
        private static Texture2D CreateSoftGlowTex()
        {
            if (_softGlowTex != null) return _softGlowTex;
            const int n = 32;
            _softGlowTex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = ((x + 0.5f) / n) * 2f - 1f;
                float dy = ((y + 0.5f) / n) * 2f - 1f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(Mathf.Exp(-r * r * 6.5f) * (1f - Mathf.InverseLerp(0.70f, 0.96f, r)));
                px[y * n + x] = new Color(1f, 1f, 1f, a);
            }
            _softGlowTex.SetPixels(px);
            _softGlowTex.Apply(false, true);
            return _softGlowTex;
        }

        private void Update()
        {
            _age += Time.deltaTime;
            float total = _openSeconds + _holdSeconds + _closeSeconds;
            if (_age >= total)
            {
                Destroy(gameObject);
                return;
            }

            float k;
            if (_age < _openSeconds)
            {
                float t = _age / _openSeconds;
                k = 1f - Mathf.Pow(1f - t, 3f);
            }
            else if (_age < _openSeconds + _holdSeconds)
            {
                k = 1f + Mathf.Sin(_age * 9f) * 0.04f;
            }
            else
            {
                float t = (_age - _openSeconds - _holdSeconds) / _closeSeconds;
                k = Mathf.Max(0f, 1f - t * t);
            }

            transform.localScale = Vector3.one * (_baseScale * k);
            if (_ring != null) _ring.Rotate(0f, 0f, 110f * Time.deltaTime, Space.Self);
            if (_disc != null) _disc.Rotate(0f, 0f, -65f * Time.deltaTime, Space.Self);
            if (_pointLight != null) _pointLight.intensity = 5.8f * k;
        }
    }
}
