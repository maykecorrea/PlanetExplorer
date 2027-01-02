using System;
using System.Collections.Generic;
using PlanetDiscover.Core.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Construtor AAA de <b>passarelas, decks de madeira envelhecida e transições suaves madeira-terra</b> (fiel ao print 4):
    /// - Tábuas individuais com micro-desnível orgânico, vãos escuros e textura PBR + Normal Map (<c>tex_aaa_weathered_timber_planks</c>);
    /// - Vigas dormentes assentadas no terreno e balaustradas rústicas opcionais nas laterais;
    /// - <b>Saias de transição orgânica madeira-terra</b> (<c>PD_SoftGroundTransition</c> Modo 0 com fBm 4-oitavas)
    ///   onde terra úmida, musgo, areia ou cinza vulcânica invadem suavemente as bordas das tábuas sem costura reta;
    /// - Pedrinhas e tufos de grama aninhados na junção entre madeira e solo.
    /// </summary>
    public static class WeatheredTimberWalkwayBuilder
    {
        private static Material _cachedTimberMat;
        private static Material _cachedPostMat;
        private static readonly Dictionary<GroundCarpetBiome, Material> CachedApronMats = new Dictionary<GroundCarpetBiome, Material>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticCaches()
        {
            DestroyOwnedObject(_cachedTimberMat);
            _cachedTimberMat = null;
            DestroyOwnedObject(_cachedPostMat);
            _cachedPostMat = null;
            foreach (var kv in CachedApronMats)
                DestroyOwnedObject(kv.Value);
            CachedApronMats.Clear();
        }

        private static void DestroyOwnedObject(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(obj);
            else UnityEngine.Object.DestroyImmediate(obj);
        }

        private static int DeterministicFnvHash(string value)
        {
            unchecked
            {
                const uint offsetBasis = 2166136261u;
                const uint prime = 16777619u;
                uint h = offsetBasis;
                if (!string.IsNullOrEmpty(value))
                {
                    for (int i = 0; i < value.Length; i++)
                    {
                        h ^= value[i];
                        h *= prime;
                    }
                }
                return (int)h;
            }
        }

        public sealed class BuiltWalkway
        {
            public GameObject Root;
            public int PlankCount;
            public int SoftApronCount;
            public int SeamDetailCount;
            public int RailingColliderCount;
        }

        /// <summary>
        /// Constrói um deck/passarela de tábuas de madeira rústica entre <paramref name="startWorld"/> e <paramref name="endWorld"/>
        /// com saias suaves de terra/musgo sobrepondo as bordas da madeira.
        /// </summary>
        public static BuiltWalkway BuildBoardwalk(
            Transform parent,
            string name,
            Vector3 startWorld,
            Vector3 endWorld,
            float widthMeters,
            GroundCarpetBiome biome,
            Func<float, float, float> sampleGroundY,
            bool addLowRailings = true,
            bool addEndAprons = true,
            bool addSideAprons = true,
            bool addWalkableCollider = true,
            float deckElevationAboveGround = 0.08f,
            bool addRailingColliders = true)
        {
            var result = new BuiltWalkway();
            var root = new GameObject(name);
            if (parent != null) root.transform.SetParent(parent, false);
            result.Root = root;

            Vector3 delta = endWorld - startWorld;
            Vector3 flatDelta = new Vector3(delta.x, 0f, delta.z);
            float length = Mathf.Max(1.6f, flatDelta.magnitude);
            Vector3 forward = flatDelta.sqrMagnitude > 1e-4f ? flatDelta.normalized : Vector3.forward;
            Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
            Vector3 midXZ = (startWorld + endWorld) * 0.5f;

            float yStart = sampleGroundY != null ? sampleGroundY(startWorld.x, startWorld.z) : startWorld.y;
            float yEnd = sampleGroundY != null ? sampleGroundY(endWorld.x, endWorld.z) : endWorld.y;
            float yMid = sampleGroundY != null ? sampleGroundY(midXZ.x, midXZ.z) : (yStart + yEnd) * 0.5f;
            float deckBaseY = Mathf.Max(yMid, (yStart + yEnd) * 0.5f) + deckElevationAboveGround;
            float pitchDeg = -Mathf.Atan2(yEnd - yStart, length) * Mathf.Rad2Deg;
            pitchDeg = Mathf.Clamp(pitchDeg, -14f, 14f);

            root.transform.position = new Vector3(midXZ.x, deckBaseY, midXZ.z);
            root.transform.rotation = Quaternion.LookRotation(forward, Vector3.up) * Quaternion.Euler(pitchDeg, 0f, 0f);

            var timberMat = GetOrCreateTimberMaterial();
            var postMat = GetOrCreatePostMaterial();
            var apronMat = GetOrCreateSoilApronMaterial(biome);

            // 1) Malha combinada de tábuas individuais + vigas dormentes (1 draw call para todo o deck!)
            var deckMesh = BuildPlankedDeckMesh(name + "_Planks", widthMeters, length, out int plankCount);
            var deckGo = new GameObject("Timber_Planks");
            deckGo.transform.SetParent(root.transform, false);
            deckGo.AddComponent<MeshFilter>().sharedMesh = deckMesh;
            var deckMr = deckGo.AddComponent<MeshRenderer>();
            deckMr.sharedMaterial = timberMat;
            deckMr.shadowCastingMode = ShadowCastingMode.On;
            deckMr.receiveShadows = true;
            result.PlankCount = plankCount;

            if (addWalkableCollider)
            {
                // Filho "..._Floor": reconhecido como piso pisável (SolidWorldPropColliders.IsWalkableGroundCollider),
                // então nunca vira parede para a cápsula; o SampleGroundY apoia os pés no topo das tábuas.
                var floorGo = new GameObject(name + "_Floor");
                floorGo.transform.SetParent(root.transform, false);
                var bc = floorGo.AddComponent<BoxCollider>();
                bc.center = new Vector3(0f, -0.05f, 0f);
                bc.size = new Vector3(widthMeters, 0.14f, length);
            }

            // 2) Balaustradas baixas rústicas opcionais (como no print 4: postes de canto + travessas laterais)
            if (addLowRailings && length >= 3.2f)
            {
                var railMesh = BuildRusticRailingsMesh(name + "_Railings", widthMeters, length);
                var railGo = new GameObject("Timber_RusticRailings");
                railGo.transform.SetParent(root.transform, false);
                railGo.AddComponent<MeshFilter>().sharedMesh = railMesh;
                var railMr = railGo.AddComponent<MeshRenderer>();
                railMr.sharedMaterial = postMat;
                railMr.shadowCastingMode = ShadowCastingMode.On;
                railMr.receiveShadows = true;
            }

            // 2b) Colisão sólida dos corrimãos laterais: ninguém atravessa as laterais; as duas pontas ficam abertas
            //     (cobre 100% dos postes das pontas e da travessa superior usableLen + 0,12 m) para entrar/sair pela ponte.
            if (addRailingColliders && addLowRailings && length >= 3.2f)
            {
                float railHalfW = widthMeters * 0.5f - 0.06f;
                float railLen = length * 0.88f + 0.14f;
                int obstacleLayer = SolidWorldPropColliders.ObstacleLayerIndex;
                for (int side = -1; side <= 1; side += 2)
                {
                    var railColGo = new GameObject(name + (side < 0 ? "_RailingCollider_L" : "_RailingCollider_R"));
                    railColGo.transform.SetParent(root.transform, false);
                    if (obstacleLayer > 0) railColGo.layer = obstacleLayer;
                    var rb = railColGo.AddComponent<BoxCollider>();
                    // De -0,22 m abaixo do deck até +1,26 m (acima do degrau máximo de 0,6 m e do topo visual de 0,82 m),
                    // com 0,22 m de espessura contra tunneling.
                    rb.center = new Vector3(side * railHalfW, 0.52f, 0f);
                    rb.size = new Vector3(0.22f, 1.48f, railLen);
                    result.RailingColliderCount++;
                }
            }

            // 3) Saias orgânicas de transição suave terra/musgo -> madeira (ZERO corte reto!)
            int aprons = 0;
            if (apronMat != null)
            {
                if (addEndAprons)
                {
                    // Ponta inicial (terra entrando suavemente nas primeiras tábuas)
                    BuildSoftTransitionStrip(
                        root.transform, "SoftTransition_Start",
                        localCenter: new Vector3(0f, 0.028f, -length * 0.5f),
                        stripAxis: Vector3.right,
                        inwardDir: Vector3.forward,
                        stripLength: widthMeters + 1.15f,
                        terrainReach: 1.25f,
                        woodOverlap: 0.78f,
                        apronMat, sampleGroundY);
                    // Ponta final
                    BuildSoftTransitionStrip(
                        root.transform, "SoftTransition_End",
                        localCenter: new Vector3(0f, 0.028f, length * 0.5f),
                        stripAxis: Vector3.right,
                        inwardDir: Vector3.back,
                        stripLength: widthMeters + 1.15f,
                        terrainReach: 1.25f,
                        woodOverlap: 0.78f,
                        apronMat, sampleGroundY);
                    aprons += 2;
                }

                if (addSideAprons)
                {
                    BuildSoftTransitionStrip(
                        root.transform, "SoftTransition_Left",
                        localCenter: new Vector3(-widthMeters * 0.5f, 0.026f, 0f),
                        stripAxis: Vector3.forward,
                        inwardDir: Vector3.right,
                        stripLength: length + 0.90f,
                        terrainReach: 1.10f,
                        woodOverlap: 0.52f,
                        apronMat, sampleGroundY);
                    BuildSoftTransitionStrip(
                        root.transform, "SoftTransition_Right",
                        localCenter: new Vector3(widthMeters * 0.5f, 0.026f, 0f),
                        stripAxis: Vector3.forward,
                        inwardDir: Vector3.left,
                        stripLength: length + 0.90f,
                        terrainReach: 1.10f,
                        woodOverlap: 0.52f,
                        apronMat, sampleGroundY);
                    aprons += 2;
                }
            }
            result.SoftApronCount = aprons;

            // 4) Detalhes de costura (seixos e tufos de grama aninhados exatamente na borda da madeira)
            result.SeamDetailCount = BuildSeamAccentDetails(root.transform, widthMeters, length, biome, sampleGroundY);
            return result;
        }

        /// <summary>
        /// Constrói apenas uma saia de transição suave solo-estrutura em qualquer ponte, escada ou plataforma já existente.
        /// </summary>
        public static GameObject BuildStandaloneSoilApron(
            Transform parent,
            string name,
            Vector3 edgeCenterWorld,
            Vector3 inwardOntoStructureDir,
            float stripWidthMeters,
            GroundCarpetBiome biome,
            Func<float, float, float> sampleGroundY,
            float terrainReachMeters = 1.35f,
            float overlapMeters = 0.85f)
        {
            var apronMat = GetOrCreateSoilApronMaterial(biome);
            if (apronMat == null) return null;

            Vector3 flatIn = new Vector3(inwardOntoStructureDir.x, 0f, inwardOntoStructureDir.z);
            if (flatIn.sqrMagnitude < 1e-5f) flatIn = Vector3.forward;
            flatIn.Normalize();

            var holder = new GameObject(name);
            if (parent != null) holder.transform.SetParent(parent, false);
            float gy = sampleGroundY != null ? sampleGroundY(edgeCenterWorld.x, edgeCenterWorld.z) : edgeCenterWorld.y;
            holder.transform.position = new Vector3(edgeCenterWorld.x, gy + 0.03f, edgeCenterWorld.z);
            holder.transform.rotation = Quaternion.LookRotation(flatIn, Vector3.up);

            BuildSoftTransitionStrip(
                holder.transform, "ApronMesh",
                Vector3.zero, Vector3.right, Vector3.forward,
                stripWidthMeters, terrainReachMeters, overlapMeters,
                apronMat, sampleGroundY);
            return holder;
        }

        // ------------------------------------------------------------------ Geometria das tábuas & dormentes
        private static Mesh BuildPlankedDeckMesh(string meshName, float width, float length, out int plankCount)
        {
            const float plankPitch = 0.31f;
            const float plankGap = 0.026f;
            const float plankWidth = plankPitch - plankGap;
            const float plankThick = 0.065f;

            plankCount = Mathf.Max(4, Mathf.FloorToInt(length / plankPitch));
            float actualStep = length / plankCount;

            var verts = new List<Vector3>(plankCount * 24 + 72);
            var norms = new List<Vector3>(plankCount * 24 + 72);
            var uvs = new List<Vector2>(plankCount * 24 + 72);
            var tris = new List<int>(plankCount * 36 + 108);
            var rng = new System.Random(DeterministicFnvHash(meshName) ^ 739391);

            // 2 vigas dormentes longitudinais enterradas sob as tábuas (evita qualquer vão flutuante)
            float joistOffset = Mathf.Max(0.35f, width * 0.36f);
            AddBox(verts, norms, uvs, tris, new Vector3(-joistOffset, -0.16f, 0f), new Vector3(0.16f, 0.24f, length * 0.96f), 0f, 0.4f);
            AddBox(verts, norms, uvs, tris, new Vector3(joistOffset, -0.16f, 0f), new Vector3(0.16f, 0.24f, length * 0.96f), 0f, 0.4f);

            // Tábuas transversais com leve irregularidade artesanal de altura e comprimento
            for (int i = 0; i < plankCount; i++)
            {
                float z = -length * 0.5f + (i + 0.5f) * actualStep;
                float edgeEndSlope = (i == 0 || i == plankCount - 1) ? -0.025f : 0f;
                float yJitter = ((float)rng.NextDouble() - 0.5f) * 0.014f + edgeEndSlope;
                float wJitter = width + ((float)rng.NextDouble() - 0.5f) * 0.14f;
                float xShift = ((float)rng.NextDouble() - 0.5f) * 0.05f;
                float rollJitter = ((float)rng.NextDouble() - 0.5f) * 1.2f;
                float uvOff = (float)rng.NextDouble();

                AddBox(
                    verts, norms, uvs, tris,
                    new Vector3(xShift, -plankThick * 0.5f + yJitter, z),
                    new Vector3(wJitter, plankThick, Mathf.Min(plankWidth, actualStep * 0.91f)),
                    rollJitter,
                    uvOff);
            }

            var mesh = new Mesh { name = meshName };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildRusticRailingsMesh(string meshName, float width, float length)
        {
            var verts = new List<Vector3>(320);
            var norms = new List<Vector3>(320);
            var uvs = new List<Vector2>(320);
            var tris = new List<int>(480);

            int spans = Mathf.Max(2, Mathf.RoundToInt(length / 2.75f));
            float halfW = width * 0.5f - 0.06f;
            float usableLen = length * 0.88f;
            const float postHeight = 0.82f;

            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * halfW;
                // Postes verticais
                for (int p = 0; p <= spans; p++)
                {
                    float z = -usableLen * 0.5f + (p / (float)spans) * usableLen;
                    AddBox(verts, norms, uvs, tris, new Vector3(x, postHeight * 0.5f - 0.14f, z), new Vector3(0.13f, postHeight + 0.16f, 0.13f), 0f, p * 0.23f);
                }
                // Travessa superior e intermediária (estilo rústico de madeira do print 4)
                AddBox(verts, norms, uvs, tris, new Vector3(x, postHeight - 0.10f, 0f), new Vector3(0.08f, 0.085f, usableLen + 0.12f), 0f, 0.15f);
                AddBox(verts, norms, uvs, tris, new Vector3(x, postHeight * 0.48f, 0f), new Vector3(0.07f, 0.075f, usableLen + 0.06f), 0f, 0.55f);
            }

            var mesh = new Mesh { name = meshName };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        // ------------------------------------------------------------------ Saia suave madeira-terra
        private static void BuildSoftTransitionStrip(
            Transform parent,
            string childName,
            Vector3 localCenter,
            Vector3 stripAxis,
            Vector3 inwardDir,
            float stripLength,
            float terrainReach,
            float woodOverlap,
            Material apronMat,
            Func<float, float, float> sampleGroundY)
        {
            const int segsAlong = 14;
            const int segsAcross = 5; // 0 = fundo no terreno -> 1 = dissolvendo organicamente sobre as tábuas

            var verts = new Vector3[(segsAlong + 1) * (segsAcross + 1)];
            var norms = new Vector3[verts.Length];
            var uvs = new Vector2[verts.Length];
            var cols = new Color[verts.Length];

            for (int i = 0; i <= segsAlong; i++)
            {
                float u = i / (float)segsAlong;
                float along = (u - 0.5f) * stripLength;
                for (int k = 0; k <= segsAcross; k++)
                {
                    float v = k / (float)segsAcross; // 0 = terrain side, 1 = on top of timber planks
                    float across = Mathf.Lerp(-terrainReach, woodOverlap, v);
                    Vector3 localPos = localCenter + stripAxis * along + inwardDir * across;

                    if (sampleGroundY != null)
                    {
                        Vector3 worldPt = parent.TransformPoint(localPos);
                        float gy = sampleGroundY(worldPt.x, worldPt.z);
                        // Do lado do terreno acompanha a curva do chão; sobre a madeira assenta 2,5cm acima das tábuas
                        float deckY = worldPt.y;
                        float targetWorldY = Mathf.Lerp(gy + 0.025f, deckY + 0.026f, Mathf.SmoothStep(0.12f, 0.72f, v));
                        worldPt.y = targetWorldY;
                        localPos = parent.InverseTransformPoint(worldPt);
                    }

                    int idx = i * (segsAcross + 1) + k;
                    verts[idx] = localPos;
                    norms[idx] = Vector3.up;
                    uvs[idx] = new Vector2(u, v);
                    cols[idx] = Color.white;
                }
            }

            var tris = new int[segsAlong * segsAcross * 6];
            int t = 0;
            for (int i = 0; i < segsAlong; i++)
            for (int k = 0; k < segsAcross; k++)
            {
                int a0 = i * (segsAcross + 1) + k;
                int a1 = a0 + 1;
                int b0 = (i + 1) * (segsAcross + 1) + k;
                int b1 = b0 + 1;
                tris[t++] = a0; tris[t++] = b0; tris[t++] = a1;
                tris[t++] = a1; tris[t++] = b0; tris[t++] = b1;
            }

            var mesh = new Mesh { name = "Mesh_" + childName };
            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.uv = uvs;
            mesh.colors = cols;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            var calcN = mesh.normals;
            for (int i = 0; i < calcN.Length; i++)
                if (calcN[i].y < 0f) calcN[i] = -calcN[i];
            mesh.normals = calcN;
            mesh.RecalculateBounds();

            var go = new GameObject(childName);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = apronMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = true;
        }

        private static int BuildSeamAccentDetails(Transform parent, float width, float length, GroundCarpetBiome biome, Func<float, float, float> sampleGroundY)
        {
            var pal = GroundFoliageAndRockRules.GetPalette(biome);
            var vegShader = Resources.Load<Shader>("Shaders/Environment/PD_KharDunDryVegetation")
                ?? Shader.Find("PlanetDiscover/KharDun/DryVegetation")
                ?? Shader.Find("Universal Render Pipeline/Lit")
                ?? Shader.Find("Standard");
            if (vegShader == null) return 0;

            var grassMesh = ProceduralFoliageCarpetController.BuildLushGrassTuftMesh(pal);
            var pebbleMesh = ProceduralFoliageCarpetController.BuildShorePebbleClusterMesh(pal);

            var grassMat = new Material(vegShader) { name = "MAT_SeamGrass_" + biome };
            if (grassMat.HasProperty("_WindStrength")) grassMat.SetFloat("_WindStrength", pal.WindStrength * 0.8f);
            if (grassMat.HasProperty("_Translucency")) grassMat.SetFloat("_Translucency", pal.Translucency);
            if (grassMat.HasProperty("_AOBase")) grassMat.SetFloat("_AOBase", 0.42f);
            if (grassMat.HasProperty("_FadeStart")) grassMat.SetFloat("_FadeStart", 55f);
            if (grassMat.HasProperty("_FadeEnd")) grassMat.SetFloat("_FadeEnd", 75f);

            var pebMat = new Material(vegShader) { name = "MAT_SeamPebble_" + biome };
            if (pebMat.HasProperty("_WindStrength")) pebMat.SetFloat("_WindStrength", 0f);
            if (pebMat.HasProperty("_AOBase")) pebMat.SetFloat("_AOBase", 0f);
            if (pebMat.HasProperty("_FadeStart")) pebMat.SetFloat("_FadeStart", 55f);
            if (pebMat.HasProperty("_FadeEnd")) pebMat.SetFloat("_FadeEnd", 75f);

            var seamHost = new GameObject("Seam_GrassAndPebbles");
            seamHost.transform.SetParent(parent, false);

            var rng = new System.Random(DeterministicFnvHash(parent.name) ^ 99123);
            int count = 0;
            int sideSteps = Mathf.Clamp(Mathf.RoundToInt(length / 1.45f), 3, 14);
            for (int side = -1; side <= 1; side += 2)
            {
                for (int i = 0; i <= sideSteps; i++)
                {
                    float z = -length * 0.48f + (i / (float)sideSteps) * (length * 0.96f);
                    float x = side * (width * 0.5f + 0.10f + (float)rng.NextDouble() * 0.35f);
                    Vector3 wp = parent.TransformPoint(new Vector3(x, 0f, z));
                    if (sampleGroundY != null) wp.y = sampleGroundY(wp.x, wp.z) - 0.02f;

                    bool isPebble = (i + (side > 0 ? 1 : 0)) % 3 == 0;
                    var go = new GameObject(isPebble ? "Seam_Pebble_" + count : "Seam_Grass_" + count);
                    go.transform.SetParent(seamHost.transform, false);
                    go.transform.position = wp;
                    go.transform.rotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
                    float sc = isPebble ? (0.85f + (float)rng.NextDouble() * 0.55f) : (0.78f + (float)rng.NextDouble() * 0.52f);
                    go.transform.localScale = Vector3.one * sc;
                    go.AddComponent<MeshFilter>().sharedMesh = isPebble ? pebbleMesh : grassMesh;
                    var mr = go.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = isPebble ? pebMat : grassMat;
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                    mr.receiveShadows = true;
                    count++;
                }
            }
            return count;
        }

        // ------------------------------------------------------------------ Materiais PBR & Box helper
        private static Material GetOrCreateTimberMaterial()
        {
            if (_cachedTimberMat != null) return _cachedTimberMat;
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var mat = new Material(shader) { name = "MAT_AAA_WeatheredTimberPlanks" };
            var albedo = Resources.Load<Texture2D>(GroundFoliageAndRockRules.WeatheredTimberTextureResource);
            var normal = Resources.Load<Texture2D>(GroundFoliageAndRockRules.WeatheredTimberNormalResource);
            if (albedo != null && mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", albedo);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", new Color(0.92f, 0.88f, 0.84f, 1f));
            if (normal != null && mat.HasProperty("_BumpMap"))
            {
                mat.SetTexture("_BumpMap", normal);
                mat.SetFloat("_BumpScale", 1.15f);
                mat.EnableKeyword("_NORMALMAP");
            }
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.22f);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.04f);
            _cachedTimberMat = mat;
            return mat;
        }

        private static Material GetOrCreatePostMaterial()
        {
            if (_cachedPostMat != null) return _cachedPostMat;
            var baseMat = GetOrCreateTimberMaterial();
            var mat = new Material(baseMat) { name = "MAT_AAA_WeatheredTimberPosts" };
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", new Color(0.76f, 0.72f, 0.68f, 1f));
            _cachedPostMat = mat;
            return mat;
        }

        private static Material GetOrCreateSoilApronMaterial(GroundCarpetBiome biome)
        {
            if (CachedApronMats.TryGetValue(biome, out var cached) && cached != null) return cached;
            var shader = Resources.Load<Shader>(EndlessHorizonVistaRules.SoftGroundTransitionShaderResource)
                ?? Shader.Find("PlanetDiscover/Environment/SoftGroundTransition");
            if (shader == null) return null;

            var pal = GroundFoliageAndRockRules.GetPalette(biome);
            var mat = new Material(shader) { name = "MAT_AAA_SoftSoilApron_" + biome };
            mat.SetFloat("_Mode", 0f);
            var tex = Resources.Load<Texture2D>(pal.SoilApronTextureResource);
            if (tex != null) mat.SetTexture("_BaseMap", tex);
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_WorldTileScale", 3.1f);
            mat.SetFloat("_FeatherNoiseScale", 1.75f);
            mat.SetFloat("_FeatherSharpness", 0.42f);
            mat.SetFloat("_Opacity", 0.94f);
            CachedApronMats[biome] = mat;
            return mat;
        }

        private static void AddBox(
            List<Vector3> verts,
            List<Vector3> norms,
            List<Vector2> uvs,
            List<int> tris,
            Vector3 center,
            Vector3 size,
            float rollDeg,
            float uvOffset)
        {
            Quaternion rot = Mathf.Abs(rollDeg) > 0.01f ? Quaternion.Euler(0f, 0f, rollDeg) : Quaternion.identity;
            Vector3 h = size * 0.5f;

            void Face(Vector3 n, Vector3 uAxis, Vector3 vAxis, float uScale, float vScale)
            {
                int b = verts.Count;
                Vector3 c0 = center + rot * (n - uAxis - vAxis);
                Vector3 c1 = center + rot * (n + uAxis - vAxis);
                Vector3 c2 = center + rot * (n + uAxis + vAxis);
                Vector3 c3 = center + rot * (n - uAxis + vAxis);
                Vector3 wn = (rot * n).normalized;

                verts.Add(c0); verts.Add(c1); verts.Add(c2); verts.Add(c3);
                norms.Add(wn); norms.Add(wn); norms.Add(wn); norms.Add(wn);
                uvs.Add(new Vector2(uvOffset, uvOffset));
                uvs.Add(new Vector2(uvOffset + uScale, uvOffset));
                uvs.Add(new Vector2(uvOffset + uScale, uvOffset + vScale));
                uvs.Add(new Vector2(uvOffset, uvOffset + vScale));
                tris.Add(b); tris.Add(b + 2); tris.Add(b + 1);
                tris.Add(b); tris.Add(b + 3); tris.Add(b + 2);
            }

            // Topo (tábuas vistas de cima: UV segue o comprimento da tábua ao longo de X)
            Face(new Vector3(0f, h.y, 0f), new Vector3(h.x, 0f, 0f), new Vector3(0f, 0f, h.z), size.x * 0.42f, size.z * 0.65f);
            // Frente (+Z) e Trás (-Z)
            Face(new Vector3(0f, 0f, h.z), new Vector3(h.x, 0f, 0f), new Vector3(0f, -h.y, 0f), size.x * 0.42f, size.y * 0.8f);
            Face(new Vector3(0f, 0f, -h.z), new Vector3(-h.x, 0f, 0f), new Vector3(0f, -h.y, 0f), size.x * 0.42f, size.y * 0.8f);
            // Laterais (+X e -X)
            Face(new Vector3(h.x, 0f, 0f), new Vector3(0f, 0f, -h.z), new Vector3(0f, -h.y, 0f), size.z * 0.5f, size.y * 0.8f);
            Face(new Vector3(-h.x, 0f, 0f), new Vector3(0f, 0f, h.z), new Vector3(0f, -h.y, 0f), size.z * 0.5f, size.y * 0.8f);
        }
    }
}
