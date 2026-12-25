using System;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Construtor 3D dedicado aos fenômenos visuais exclusivos dos 3 Caminhos da Raiz do Clone:
    /// - O Caminho do Sol: Coroa Solar Flamejante em órbita + Domo de Supernova Central.
    /// - O Caminho do Vazio: Entidade Espectro do Vazio 3D (Invocação real) + Buraco Negro Gravitacional 3D + Meteoros Abissais.
    /// - O Caminho do Eterno: Domo Astrolábio Temporal/Estase + Pós-Imagem de Dobra da Realidade.
    /// 100% URP-safe (sem shaders ausentes), autolimpante e seguro para EditMode/PlayMode.
    /// </summary>
    public static class ClonePathWorldEffectsController
    {
        public sealed class VoidSpecterVisualHandle
        {
            public GameObject Root;
            public Transform ScythePivot;
            public Transform CoreBody;
            public float Age;
            public float AttackSpinTimer;

            public void Update(Vector3 worldPos, Vector3 lookTarget, float dt)
            {
                if (Root == null) return;
                Age += dt;
                float hover = 1.05f + Mathf.Sin(Age * 4.2f) * 0.22f;
                Root.transform.position = new Vector3(worldPos.x, worldPos.y + hover, worldPos.z);

                Vector3 flatDir = lookTarget - worldPos;
                flatDir.y = 0f;
                if (flatDir.sqrMagnitude > 0.01f)
                {
                    Quaternion targetRot = Quaternion.LookRotation(flatDir.normalized, Vector3.up);
                    Root.transform.rotation = Quaternion.Slerp(Root.transform.rotation, targetRot, Mathf.Clamp01(dt * 9f));
                }

                if (ScythePivot != null)
                {
                    float spinSpeed = AttackSpinTimer > 0f ? 680f : 155f;
                    AttackSpinTimer = Mathf.Max(0f, AttackSpinTimer - dt);
                    ScythePivot.Rotate(Vector3.up, spinSpeed * dt, Space.Self);
                }

                if (CoreBody != null)
                {
                    float s = 1f + Mathf.Sin(Age * 6.5f) * 0.06f;
                    CoreBody.localScale = new Vector3(0.55f * s, 1.05f * s, 0.55f * s);
                }
            }

            public void TriggerAttackSlash()
            {
                AttackSpinTimer = 0.42f;
            }

            public void Destroy()
            {
                if (Root != null)
                {
                    UnityEngine.Object.Destroy(Root);
                    Root = null;
                }
            }
        }

        private sealed class TimedVisualRunner : MonoBehaviour
        {
            public float Duration = 2f;
            public float SpinSpeedY = 90f;
            public float SpinSpeedTilt = 0f;
            public float ExpandFromScale = 1f;
            public float ExpandToScale = 1f;
            public Transform FollowTarget;
            public Vector3 FollowOffset;
            public Transform SecondaryRing;
            public Transform MeteorBody;
            public Vector3 MeteorStart;
            public Vector3 MeteorEnd;
            private float _elapsed;

            private void Update()
            {
                _elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(_elapsed / Mathf.Max(0.05f, Duration));

                if (FollowTarget != null)
                    transform.position = FollowTarget.position + FollowOffset;

                if (Mathf.Abs(SpinSpeedY) > 0.01f)
                    transform.Rotate(Vector3.up, SpinSpeedY * Time.deltaTime, Space.World);

                if (SecondaryRing != null && Mathf.Abs(SpinSpeedTilt) > 0.01f)
                    SecondaryRing.Rotate(Vector3.forward, SpinSpeedTilt * Time.deltaTime, Space.Self);

                if (!Mathf.Approximately(ExpandFromScale, ExpandToScale))
                {
                    float eased = 1f - (1f - t) * (1f - t);
                    float sc = Mathf.Lerp(ExpandFromScale, ExpandToScale, eased);
                    transform.localScale = Vector3.one * sc;
                }

                if (MeteorBody != null)
                {
                    float dropT = Mathf.Clamp01(_elapsed / Mathf.Max(0.08f, Duration * 0.62f));
                    float accel = dropT * dropT;
                    MeteorBody.position = Vector3.Lerp(MeteorStart, MeteorEnd, accel);
                    MeteorBody.Rotate(new Vector3(240f, 380f, 190f) * Time.deltaTime, Space.Self);
                }

                if (_elapsed >= Duration)
                    Destroy(gameObject);
            }
        }

        private static Shader _cachedShader;

        private static Material CreateGlowMaterial(Color color, bool additive = true)
        {
            if (_cachedShader == null)
            {
                _cachedShader = Shader.Find("Universal Render Pipeline/Unlit")
                    ?? Shader.Find("Sprites/Default")
                    ?? Shader.Find("Unlit/Color");
            }
            var mat = new Material(_cachedShader);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            if (additive)
            {
                if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
                if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 2f); // URP Additive
                if (mat.HasProperty("_SrcBlend")) mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                if (mat.HasProperty("_DstBlend")) mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
                if (mat.HasProperty("_ZWrite")) mat.SetInt("_ZWrite", 0);
                if (mat.HasProperty("_Cull")) mat.SetInt("_Cull", (int)UnityEngine.Rendering.CullMode.Off);
                mat.SetOverrideTag("RenderType", "Transparent");
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.EnableKeyword("_BLENDMODE_ADD");
                mat.renderQueue = 3100;
            }
            return mat;
        }

        private static GameObject CreateNoColliderPrimitive(PrimitiveType type, Transform parent, string name, Vector3 localPos, Vector3 localScale, Color color, bool additive = true)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            var col = go.GetComponent<Collider>();
            if (col != null) UnityEngine.Object.Destroy(col);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sharedMaterial = CreateGlowMaterial(color, additive);
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }
            return go;
        }

        private static LineRenderer CreateOrbitRing(Transform parent, string name, float radius, float width, Color color, int segments = 40, Vector3? tiltEuler = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            if (tiltEuler.HasValue) go.transform.localEulerAngles = tiltEuler.Value;
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.loop = true;
            lr.positionCount = segments;
            lr.startWidth = width;
            lr.endWidth = width;
            lr.sharedMaterial = CreateGlowMaterial(color, true);
            lr.startColor = color;
            lr.endColor = color;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            for (int i = 0; i < segments; i++)
            {
                float a = (i / (float)segments) * Mathf.PI * 2f;
                lr.SetPosition(i, new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius));
            }
            return lr;
        }

        /// <summary>Spawna o Espectro do Vazio 3D animado (Invocação real de vaz_invocar_espectro e vaz_colapso_apocalipse).</summary>
        public static VoidSpecterVisualHandle SpawnVoidSpecterVisual(Vector3 worldPos)
        {
            if (!Application.isPlaying) return new VoidSpecterVisualHandle();
            var root = new GameObject("ClonePath_VoidSpecter_3D");
            root.transform.position = worldPos + Vector3.up * 1.05f;

            // Manto sombrio flutuante + núcleo abissal
            var body = CreateNoColliderPrimitive(PrimitiveType.Capsule, root.transform, "WraithCloak", Vector3.zero, new Vector3(0.55f, 1.05f, 0.55f), new Color(0.11f, 0.03f, 0.22f, 0.94f), false);
            CreateNoColliderPrimitive(PrimitiveType.Sphere, root.transform, "WraithHood", new Vector3(0f, 0.62f, 0f), new Vector3(0.44f, 0.44f, 0.44f), new Color(0.06f, 0.02f, 0.14f, 0.98f), false);
            // Olhos violetas brilhantes
            CreateNoColliderPrimitive(PrimitiveType.Sphere, root.transform, "EyeL", new Vector3(-0.10f, 0.64f, 0.19f), Vector3.one * 0.09f, new Color(0.88f, 0.36f, 1.0f, 1f), true);
            CreateNoColliderPrimitive(PrimitiveType.Sphere, root.transform, "EyeR", new Vector3(0.10f, 0.64f, 0.19f), Vector3.one * 0.09f, new Color(0.88f, 0.36f, 1.0f, 1f), true);

            // Foices espectrais orbitando o corpo
            var scythePivot = new GameObject("ScythePivot").transform;
            scythePivot.SetParent(root.transform, false);
            CreateNoColliderPrimitive(PrimitiveType.Cube, scythePivot, "ScytheL", new Vector3(-0.78f, 0.10f, 0.12f), new Vector3(0.12f, 0.95f, 0.26f), new Color(0.76f, 0.26f, 1.0f, 0.92f), true);
            CreateNoColliderPrimitive(PrimitiveType.Cube, scythePivot, "ScytheR", new Vector3(0.78f, 0.10f, -0.12f), new Vector3(0.12f, 0.95f, 0.26f), new Color(0.36f, 0.96f, 0.52f, 0.90f), true);

            // Anel rúnico do Vazio na base
            CreateOrbitRing(root.transform, "VoidHalo", 0.92f, 0.07f, new Color(0.74f, 0.28f, 1.0f, 0.9f), 32);
            CreateOrbitRing(scythePivot, "VenomHalo", 0.72f, 0.05f, new Color(0.38f, 0.96f, 0.56f, 0.85f), 28, new Vector3(24f, 0f, 14f));

            return new VoidSpecterVisualHandle
            {
                Root = root,
                ScythePivot = scythePivot,
                CoreBody = body.transform
            };
        }

        /// <summary>Spawna o Buraco Negro 3D gravitacional com horizonte de eventos negro, disco de acreção e jatos relativísticos.</summary>
        public static GameObject SpawnBlackHoleSingularityVisual(Vector3 groundPos, float pullRadius, float duration, bool isUltimate)
        {
            if (!Application.isPlaying) return null;
            var root = new GameObject(isUltimate ? "ClonePath_SupremeBlackHole_3D" : "ClonePath_BlackHole_3D");
            root.transform.position = groundPos + Vector3.up * (isUltimate ? 1.55f : 1.15f);

            float coreScale = isUltimate ? 2.15f : 1.35f;
            // Horizonte de eventos negro absoluto
            CreateNoColliderPrimitive(PrimitiveType.Sphere, root.transform, "EventHorizon", Vector3.zero, Vector3.one * coreScale, new Color(0.01f, 0.005f, 0.025f, 1f), false);

            // Anéis de acreção violeta-magenta inclinados
            CreateOrbitRing(root.transform, "PhotonRing", coreScale * 0.62f, isUltimate ? 0.16f : 0.11f, new Color(1.0f, 0.72f, 1.0f, 0.98f), 44, new Vector3(14f, 0f, -12f));
            var disk = CreateOrbitRing(root.transform, "AccretionDiskInner", coreScale * 1.08f, isUltimate ? 0.22f : 0.15f, new Color(0.84f, 0.24f, 1.0f, 0.92f), 48, new Vector3(18f, 0f, 10f));
            CreateOrbitRing(root.transform, "AccretionDiskOuter", Mathf.Min(pullRadius * 0.78f, isUltimate ? 5.6f : 3.9f), 0.12f, new Color(1.0f, 0.28f, 0.68f, 0.75f), 56, new Vector3(-8f, 0f, 6f));

            if (isUltimate)
            {
                // Jatos polares relativísticos atravessando o céu
                CreateNoColliderPrimitive(PrimitiveType.Cylinder, root.transform, "RelativisticJet", Vector3.zero, new Vector3(0.42f, 6.2f, 0.42f), new Color(0.95f, 0.34f, 1.0f, 0.72f), true);
            }

            var runner = root.AddComponent<TimedVisualRunner>();
            runner.Duration = duration;
            runner.SpinSpeedY = isUltimate ? 210f : 155f;
            runner.SpinSpeedTilt = 140f;
            runner.SecondaryRing = disk.transform;
            return root;
        }

        /// <summary>Spawna a Coroa Solar flamejante orbitando o herói (sol_manto_solar).</summary>
        public static GameObject SpawnSolarCrownAuraVisual(Transform followHero, float duration)
        {
            if (!Application.isPlaying || followHero == null) return null;
            var root = new GameObject("ClonePath_SolarCrownAura_3D");
            root.transform.position = followHero.position + Vector3.up * 1.05f;

            CreateOrbitRing(root.transform, "SolarRingLow", 1.55f, 0.09f, new Color(1.0f, 0.80f, 0.22f, 0.92f), 40);
            var ringHigh = CreateOrbitRing(root.transform, "SolarRingTilt", 1.32f, 0.08f, new Color(1.0f, 0.46f, 0.12f, 0.88f), 36, new Vector3(26f, 0f, -18f));
            CreateNoColliderPrimitive(PrimitiveType.Sphere, root.transform, "SolarOrbA", new Vector3(1.45f, 0.22f, 0f), Vector3.one * 0.26f, new Color(1.0f, 0.92f, 0.45f, 0.95f), true);
            CreateNoColliderPrimitive(PrimitiveType.Sphere, root.transform, "SolarOrbB", new Vector3(-1.45f, 0.22f, 0f), Vector3.one * 0.26f, new Color(1.0f, 0.56f, 0.16f, 0.95f), true);

            var runner = root.AddComponent<TimedVisualRunner>();
            runner.Duration = duration;
            runner.SpinSpeedY = 125f;
            runner.SpinSpeedTilt = 110f;
            runner.FollowTarget = followHero;
            runner.FollowOffset = Vector3.up * 1.05f;
            runner.SecondaryRing = ringHigh.transform;
            return root;
        }

        /// <summary>Spawna a explosão colossal da Supernova do Sol Central (sol_supernova_eterna).</summary>
        public static GameObject SpawnSupernovaDomeVisual(Vector3 groundPos, float radius)
        {
            if (!Application.isPlaying) return null;
            var root = new GameObject("ClonePath_SupernovaUltimate_3D");
            root.transform.position = groundPos + Vector3.up * 0.9f;

            CreateNoColliderPrimitive(PrimitiveType.Sphere, root.transform, "SunCore", Vector3.zero, Vector3.one * 1.9f, new Color(1.0f, 0.94f, 0.62f, 0.85f), true);
            CreateOrbitRing(root.transform, "CoronaRingA", radius * 0.52f, 0.24f, new Color(1.0f, 0.78f, 0.20f, 0.95f), 56);
            var ringB = CreateOrbitRing(root.transform, "CoronaRingB", radius * 0.88f, 0.20f, new Color(1.0f, 0.42f, 0.10f, 0.86f), 64, new Vector3(22f, 0f, -14f));
            CreateNoColliderPrimitive(PrimitiveType.Cylinder, root.transform, "SolarPillar", new Vector3(0f, 3.2f, 0f), new Vector3(1.6f, 4.8f, 1.6f), new Color(1.0f, 0.88f, 0.42f, 0.60f), true);

            var runner = root.AddComponent<TimedVisualRunner>();
            runner.Duration = 1.65f;
            runner.SpinSpeedY = 180f;
            runner.SpinSpeedTilt = 160f;
            runner.ExpandFromScale = 0.35f;
            runner.ExpandToScale = 1.25f;
            runner.SecondaryRing = ringB.transform;
            return root;
        }

        /// <summary>Spawna o Domo Astrolábio Temporal / Estase do Caminho do Eterno (ete_campo_estase & ete_juizo_eternidade).</summary>
        public static GameObject SpawnEternityClockDomeVisual(Vector3 groundPos, float radius, float duration, bool isUltimate)
        {
            if (!Application.isPlaying) return null;
            var root = new GameObject(isUltimate ? "ClonePath_EternityCollapse_3D" : "ClonePath_StasisDome_3D");
            root.transform.position = groundPos + Vector3.up * 0.22f;

            CreateOrbitRing(root.transform, "ClockOuter", radius * 0.92f, isUltimate ? 0.20f : 0.12f, new Color(0.32f, 0.94f, 1.0f, 0.94f), 60);
            var inner = CreateOrbitRing(root.transform, "ClockInner", radius * 0.56f, isUltimate ? 0.16f : 0.09f, new Color(1.0f, 0.86f, 0.46f, 0.90f), 44, new Vector3(12f, 0f, 0f));
            // Ponteiros do relógio cósmico no chão
            CreateNoColliderPrimitive(PrimitiveType.Cube, root.transform, "HourHand", new Vector3(0f, 0.12f, radius * 0.30f), new Vector3(0.18f, 0.06f, radius * 0.62f), new Color(0.88f, 0.98f, 1.0f, 0.92f), true);
            CreateNoColliderPrimitive(PrimitiveType.Cube, inner.transform, "MinHand", new Vector3(radius * 0.38f, 0.16f, 0f), new Vector3(radius * 0.76f, 0.06f, 0.12f), new Color(1.0f, 0.88f, 0.46f, 0.95f), true);

            if (isUltimate)
            {
                CreateNoColliderPrimitive(PrimitiveType.Sphere, root.transform, "TimeSingularity", new Vector3(0f, 2.2f, 0f), Vector3.one * 1.45f, new Color(0.44f, 0.96f, 1.0f, 0.72f), true);
            }

            var runner = root.AddComponent<TimedVisualRunner>();
            runner.Duration = duration;
            runner.SpinSpeedY = isUltimate ? -145f : -58f;
            runner.SpinSpeedTilt = isUltimate ? 210f : 82f;
            runner.SecondaryRing = inner.transform;
            return root;
        }

        /// <summary>Spawna a Pós-Imagem Dimensional na origem da Dobra da Realidade antes da detonação (ete_dobra_realidade).</summary>
        public static GameObject SpawnRealityAfterimageVisual(Vector3 groundPos, float duration)
        {
            if (!Application.isPlaying) return null;
            var root = new GameObject("ClonePath_RealityAfterimage_3D");
            root.transform.position = groundPos + Vector3.up * 0.95f;

            CreateNoColliderPrimitive(PrimitiveType.Capsule, root.transform, "GhostEcho", Vector3.zero, new Vector3(0.62f, 1.15f, 0.62f), new Color(0.38f, 0.94f, 1.0f, 0.68f), true);
            var ring = CreateOrbitRing(root.transform, "WarpPrismRing", 1.35f, 0.10f, new Color(0.78f, 0.52f, 1.0f, 0.92f), 32, new Vector3(20f, 0f, -20f));

            var runner = root.AddComponent<TimedVisualRunner>();
            runner.Duration = duration;
            runner.SpinSpeedY = 260f;
            runner.SpinSpeedTilt = 220f;
            runner.ExpandFromScale = 0.85f;
            runner.ExpandToScale = 1.45f;
            runner.SecondaryRing = ring.transform;
            return root;
        }

        /// <summary>Spawna um meteoro sombrio do Vazio caindo do céu no ponto alvo (vaz_chuva_meteoros & vaz_colapso_apocalipse).</summary>
        public static GameObject SpawnDarkMeteorDropVisual(Vector3 impactPos, float scale = 1f)
        {
            if (!Application.isPlaying) return null;
            var root = new GameObject("ClonePath_VoidMeteorDrop_3D");
            Vector3 startPos = impactPos + new Vector3(-3.8f, 12.5f, -2.4f);
            root.transform.position = impactPos;

            var rock = CreateNoColliderPrimitive(PrimitiveType.Sphere, root.transform, "VoidMeteorCore", Vector3.zero, Vector3.one * (1.05f * scale), new Color(0.14f, 0.04f, 0.24f, 1f), false);
            rock.transform.position = startPos;
            CreateNoColliderPrimitive(PrimitiveType.Sphere, rock.transform, "MeteorCorona", Vector3.zero, Vector3.one * 1.32f, new Color(0.84f, 0.24f, 1.0f, 0.65f), true);
            CreateOrbitRing(root.transform, "ImpactRing", 1.75f * scale, 0.10f, new Color(0.92f, 0.30f, 0.96f, 0.85f), 36);

            var runner = root.AddComponent<TimedVisualRunner>();
            runner.Duration = 0.56f;
            runner.MeteorBody = rock.transform;
            runner.MeteorStart = startPos;
            runner.MeteorEnd = impactPos + Vector3.up * 0.45f;
            return root;
        }
    }
}
