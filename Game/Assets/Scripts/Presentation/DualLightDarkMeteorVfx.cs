using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// VFX 3D da Magia Suprema "Meteoro de Luz e Escuridão" (`eter_meteoro_dual`):
    /// invoca literalmente um meteoro bipartido (hemisfério dourado-celeste de Luz + hemisfério abissal
    /// violeta-negro de Escuridão) cercado por anéis de eclipse que despenca do céu diretamente sobre
    /// o único inimigo marcado, explodindo no impacto com onda de choque e tremor de câmera.
    /// </summary>
    public sealed class DualLightDarkMeteorVfx : MonoBehaviour
    {
        private const float StartHeightMeters = 15.5f;
        private const float FallDurationSeconds = 0.48f;
        private const float ExplosionDurationSeconds = 0.72f;

        private readonly System.Collections.Generic.List<Material> _ownedMaterials = new System.Collections.Generic.List<Material>(4);
        private Vector3 _startPos;
        private Vector3 _targetPos;
        private Transform _meteorRoot;
        private Transform _eclipseRingA;
        private Transform _eclipseRingB;
        private Light _meteorLight;
        private float _elapsed;
        private bool _impacted;

        public static DualLightDarkMeteorVfx Spawn(Vector3 targetWorldPos)
        {
            if (!Application.isPlaying) return null;
            var go = new GameObject("VFX_DualLightDarkMeteor");
            var fx = go.AddComponent<DualLightDarkMeteorVfx>();
            fx.Initialize(targetWorldPos);
            return fx;
        }

        private void OnDestroy()
        {
            for (int i = 0; i < _ownedMaterials.Count; i++)
            {
                if (_ownedMaterials[i] != null) Destroy(_ownedMaterials[i]);
            }
            _ownedMaterials.Clear();
        }

        private void Initialize(Vector3 targetWorldPos)
        {
            _targetPos = targetWorldPos;
            _startPos = targetWorldPos + new Vector3(-2.4f, StartHeightMeters, -1.8f);
            transform.position = _startPos;

            PlanetDiscover.Presentation.Vfx.SkillMultiStageChoreographyDirector.TriggerSkillChoreography(
                "eter_meteoro_dual", _startPos, _targetPos, _targetPos.y);

            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            _meteorRoot = new GameObject("MeteorCore").transform;
            _meteorRoot.SetParent(transform, false);

            // Hemisfério Luz (Ouro Solar Radiante)
            var lightHalf = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            lightHalf.name = "LightHemisphere";
            lightHalf.transform.SetParent(_meteorRoot, false);
            lightHalf.transform.localPosition = new Vector3(0.28f, 0.14f, 0f);
            lightHalf.transform.localScale = Vector3.one * 1.48f;
            Destroy(lightHalf.GetComponent<Collider>());
            ApplyEmissiveMat(lightHalf.GetComponent<Renderer>(), sh,
                new Color(1.0f, 0.94f, 0.68f, 1f),
                new Color(1.0f, 0.84f, 0.34f, 1f) * 3.4f);

            // Hemisfério Escuridão (Abismo Violeta-Obsidiana)
            var darkHalf = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            darkHalf.name = "DarkHemisphere";
            darkHalf.transform.SetParent(_meteorRoot, false);
            darkHalf.transform.localPosition = new Vector3(-0.28f, -0.14f, 0f);
            darkHalf.transform.localScale = Vector3.one * 1.54f;
            Destroy(darkHalf.GetComponent<Collider>());
            ApplyEmissiveMat(darkHalf.GetComponent<Renderer>(), sh,
                new Color(0.06f, 0.02f, 0.14f, 1f),
                new Color(0.56f, 0.16f, 1.0f, 1f) * 2.6f);

            // Anéis de Eclipse orbitando o meteoro
            _eclipseRingA = CreateOrbitRing(_meteorRoot, sh, "EclipseRingGold", 2.45f,
                new Color(1.0f, 0.86f, 0.36f, 1f), new Color(1.0f, 0.78f, 0.25f, 1f) * 2.8f,
                Quaternion.Euler(35f, 0f, 20f));
            _eclipseRingB = CreateOrbitRing(_meteorRoot, sh, "EclipseRingVoid", 2.75f,
                new Color(0.55f, 0.20f, 1.0f, 1f), new Color(0.62f, 0.22f, 1.0f, 1f) * 2.6f,
                Quaternion.Euler(-40f, 45f, -15f));

            // Luz de queda dramática
            var lightGo = new GameObject("MeteorLight");
            lightGo.transform.SetParent(_meteorRoot, false);
            _meteorLight = lightGo.AddComponent<Light>();
            _meteorLight.type = LightType.Point;
            _meteorLight.color = new Color(0.95f, 0.78f, 1.0f);
            _meteorLight.range = 24f;
            _meteorLight.intensity = 22f;

            // Alvo marcado no chão (anel de advertência de Luz & Escuridão)
            SkillWorldVfx.GroundTelegraph(_targetPos, 2.2f, new Color(1f, 0.85f, 0.32f), new Color(0.58f, 0.20f, 1f), FallDurationSeconds);
        }

        private void Update()
        {
            _elapsed += Time.deltaTime;
            if (!_impacted)
            {
                float t = Mathf.Clamp01(_elapsed / FallDurationSeconds);
                // Aceleração gravitacional intensa (ease-in cúbico)
                float ease = t * t * t;
                transform.position = Vector3.Lerp(_startPos, _targetPos + Vector3.up * 0.6f, ease);
                if (_meteorRoot != null)
                {
                    _meteorRoot.Rotate(new Vector3(240f, 380f, 190f) * Time.deltaTime, Space.Self);
                    float grow = Mathf.Lerp(0.75f, 1.35f, t);
                    _meteorRoot.localScale = Vector3.one * grow;
                }
                if (_eclipseRingA != null) _eclipseRingA.Rotate(Vector3.up, 420f * Time.deltaTime, Space.Self);
                if (_eclipseRingB != null) _eclipseRingB.Rotate(Vector3.forward, -380f * Time.deltaTime, Space.Self);

                if (t >= 1f) TriggerImpact();
                return;
            }

            float post = (_elapsed - FallDurationSeconds) / ExplosionDurationSeconds;
            if (_meteorLight != null)
                _meteorLight.intensity = Mathf.Lerp(42f, 0f, Mathf.Clamp01(post));
            if (post >= 1f)
                Destroy(gameObject);
        }

        private void TriggerImpact()
        {
            _impacted = true;
            if (_meteorRoot != null)
            {
                foreach (var r in _meteorRoot.GetComponentsInChildren<Renderer>(true))
                    if (r != null) r.enabled = false;
            }
            if (_meteorLight != null)
            {
                _meteorLight.transform.position = _targetPos + Vector3.up * 2.0f;
                _meteorLight.intensity = 42f;
                _meteorLight.range = 32f;
            }
            // Dupla explosão: ouro solar + abismo violeta
            SkillWorldVfx.Impact(_targetPos + Vector3.up * 0.6f, _targetPos.y,
                new Color(1.0f, 0.88f, 0.38f), new Color(0.56f, 0.16f, 1.0f), 1.85f, 3.6f, 1.5f);
            SkillWorldVfx.Impact(_targetPos + Vector3.up * 1.1f, _targetPos.y,
                new Color(0.56f, 0.16f, 1.0f), new Color(1.0f, 0.94f, 0.72f), 1.55f, 2.4f, 1.3f);
            HD2DCameraRig.TriggerGlobalMicroShake(0.45f, 0.36f);
        }

        private Transform CreateOrbitRing(Transform parent, Shader sh, string name, float diam, Color baseCol, Color emCol, Quaternion rot)
        {
            var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ring.name = name;
            ring.transform.SetParent(parent, false);
            ring.transform.localRotation = rot;
            ring.transform.localScale = new Vector3(diam, 0.045f, diam);
            Destroy(ring.GetComponent<Collider>());
            ApplyEmissiveMat(ring.GetComponent<Renderer>(), sh, baseCol, emCol);
            return ring.transform;
        }

        private void ApplyEmissiveMat(Renderer r, Shader sh, Color baseCol, Color emCol)
        {
            if (r == null || sh == null) return;
            var mat = new Material(sh);
            _ownedMaterials.Add(mat);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseCol);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", baseCol);
            if (mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emCol);
            }
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }
    }
}
