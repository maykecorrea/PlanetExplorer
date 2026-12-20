using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Cosmos;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Instancia e prepara qualquer nave do <see cref="PlayableShipCatalog"/> em 3D com orientação exata
    /// (+Z = nariz, +Y = dorso, -Z = propulsores), escala normalizada por bounds reais e materiais PBR URP AAA.
    /// Compartilhado entre o palco 3D Ace Combat (<see cref="UI.HangarShipSelect3DStage"/>),
    /// o Hangar 360° (<see cref="HangarInteriorRuntimeController"/>), o Espaço 3D (<see cref="SpaceFlightWorld3DController"/>)
    /// e a inspeção de módulos (<see cref="UI.Ship3DInspectionStage"/>).
    /// </summary>
    public static class PlayableShipVisualHelper
    {
        public static GameObject InstantiateFittedShip(
            PlayableShipDefinition def,
            Transform parent,
            float targetRadius,
            bool lockedHologram,
            bool disableShadows,
            List<Material> createdMaterialsOut = null)
        {
            def = def ?? PlayableShipCatalog.Get(PlayableShipCatalog.DefaultShipId);

            var wrapper = new GameObject($"ShipVisual_{def.ShipId}");
            if (parent != null)
                wrapper.transform.SetParent(parent, false);
            wrapper.transform.localPosition = Vector3.zero;
            wrapper.transform.localRotation = Quaternion.identity;
            wrapper.transform.localScale = Vector3.one;

            var prefab = !string.IsNullOrEmpty(def.ModelResourcePath)
                ? Resources.Load<GameObject>(def.ModelResourcePath)
                : null;

            GameObject model;
            if (prefab != null)
            {
                model = UnityEngine.Object.Instantiate(prefab, wrapper.transform);
                model.name = "MeshRoot";

                if (def.OrientationMode == ShipModelOrientationMode.NormalizeIdentity)
                {
                    SpaceFlightWorld3DController.NormalizeImportedShipOrientation(model);
                }
                else
                {
                    model.transform.localPosition = Vector3.zero;
                    model.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
                }

                foreach (var c in model.GetComponentsInChildren<Collider>(true))
                {
                    if (Application.isPlaying) UnityEngine.Object.Destroy(c);
                    else UnityEngine.Object.DestroyImmediate(c);
                }
            }
            else
            {
                model = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                model.name = "FallbackHull";
                var col = model.GetComponent<Collider>();
                if (col != null)
                {
                    if (Application.isPlaying) UnityEngine.Object.Destroy(col);
                    else UnityEngine.Object.DestroyImmediate(col);
                }
                model.transform.SetParent(wrapper.transform, false);
                model.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                model.transform.localScale = new Vector3(1.1f, 1.8f, 1.1f);
            }

            ApplyShipMaterials(model, def, lockedHologram, disableShadows, createdMaterialsOut);
            FitWrapperToTargetRadius(wrapper, model, Mathf.Max(0.25f, targetRadius));
            return wrapper;
        }

        private static void FitWrapperToTargetRadius(GameObject wrapper, GameObject model, float targetRadius)
        {
            if (wrapper == null || model == null) return;

            var renderers = model.GetComponentsInChildren<Renderer>(true);
            bool hasBounds = false;
            Bounds localBounds = default;
            Matrix4x4 worldToWrapper = wrapper.transform.worldToLocalMatrix;

            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null) continue;
                var mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;

                Bounds mb = mf.sharedMesh.bounds;
                Matrix4x4 mToWrapper = worldToWrapper * r.transform.localToWorldMatrix;

                Vector3 c = mb.center;
                Vector3 e = mb.extents;
                for (int sx = -1; sx <= 1; sx += 2)
                for (int sy = -1; sy <= 1; sy += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    Vector3 corner = new Vector3(c.x + e.x * sx, c.y + e.y * sy, c.z + e.z * sz);
                    Vector3 p = mToWrapper.MultiplyPoint3x4(corner);
                    if (!hasBounds) { localBounds = new Bounds(p, Vector3.zero); hasBounds = true; }
                    else localBounds.Encapsulate(p);
                }
            }

            if (!hasBounds) return;
            float maxExt = Mathf.Max(localBounds.extents.x, Mathf.Max(localBounds.extents.y, localBounds.extents.z));
            if (maxExt > 0.0001f)
            {
                float s = targetRadius / maxExt;
                model.transform.localScale *= s;
                model.transform.localPosition -= localBounds.center * s;
            }
        }

        private static Shader _cachedShipLitShader;

        /// <summary>
        /// Resolve o URP Lit a partir do material serializado em Resources (HD2D_PBRNormalTemplate / HD2D_LitTemplate),
        /// que garante o shader incluído no Player build. Só depois tenta Shader.Find. Evita nave magenta por shader stripado.
        /// </summary>
        public static Shader ResolveShipLitShader()
        {
            if (_cachedShipLitShader != null) return _cachedShipLitShader;
            var template = Resources.Load<Material>("HD2D_PBRNormalTemplate") ?? Resources.Load<Material>("HD2D_LitTemplate");
            Shader sh = template != null && template.shader != null && template.shader.isSupported ? template.shader : null;
            if (sh == null) sh = Shader.Find("Universal Render Pipeline/Lit");
            if (sh == null) sh = Shader.Find("Standard");
            _cachedShipLitShader = sh;
            return sh;
        }

        private static void ApplyShipMaterials(
            GameObject model,
            PlayableShipDefinition def,
            bool lockedHologram,
            bool disableShadows,
            List<Material> createdMaterialsOut)
        {
            if (model == null || def == null) return;
            Shader litShader = ResolveShipLitShader();
            if (litShader == null) return;

            Color accent = new Color(def.AccentR, def.AccentG, def.AccentB, 1f);

            if (lockedHologram)
            {
                var holoMat = new Material(litShader) { name = $"Mat_ShipHolo_{def.ShipId}", enableInstancing = true };
                Texture2D lockedAlbedo = !string.IsNullOrEmpty(def.PbrTexturePrefix)
                    ? Resources.Load<Texture2D>($"{def.PbrTexturePrefix}_albedo")
                    : null;
                Texture2D lockedNormal = !string.IsNullOrEmpty(def.PbrTexturePrefix)
                    ? Resources.Load<Texture2D>($"{def.PbrTexturePrefix}_normal")
                    : null;
                Texture2D lockedMetallic = !string.IsNullOrEmpty(def.PbrTexturePrefix)
                    ? Resources.Load<Texture2D>($"{def.PbrTexturePrefix}_metallic")
                    : null;
                Texture2D lockedEmissive = !string.IsNullOrEmpty(def.PbrTexturePrefix)
                    ? Resources.Load<Texture2D>($"{def.PbrTexturePrefix}_emissive")
                    : null;

                // Preserva todo o relevo PBR (albedo + normal + metallic) sob um acabamento stealth azul-titânio elegante
                // em vez de chapar a malha em ciano uniforme sem detalhe.
                Color stealthTint = lockedAlbedo != null
                    ? new Color(0.42f, 0.56f, 0.72f, 1f)
                    : new Color(0.16f, 0.28f, 0.42f, 1f);
                if (lockedAlbedo != null)
                {
                    if (holoMat.HasProperty("_BaseMap")) holoMat.SetTexture("_BaseMap", lockedAlbedo);
                    holoMat.mainTexture = lockedAlbedo;
                }
                if (holoMat.HasProperty("_BaseColor")) holoMat.SetColor("_BaseColor", stealthTint);
                holoMat.color = stealthTint;

                if (lockedNormal != null && holoMat.HasProperty("_BumpMap"))
                {
                    holoMat.EnableKeyword("_NORMALMAP");
                    holoMat.SetTexture("_BumpMap", lockedNormal);
                    if (holoMat.HasProperty("_BumpScale")) holoMat.SetFloat("_BumpScale", 1.0f);
                }
                if (lockedMetallic != null && holoMat.HasProperty("_MetallicGlossMap"))
                {
                    holoMat.EnableKeyword("_METALLICSPECGLOSSMAP");
                    holoMat.SetTexture("_MetallicGlossMap", lockedMetallic);
                    if (holoMat.HasProperty("_Metallic")) holoMat.SetFloat("_Metallic", 0.90f);
                    if (holoMat.HasProperty("_Smoothness")) holoMat.SetFloat("_Smoothness", 0.78f);
                }
                else
                {
                    if (holoMat.HasProperty("_Metallic")) holoMat.SetFloat("_Metallic", 0.72f);
                    if (holoMat.HasProperty("_Smoothness")) holoMat.SetFloat("_Smoothness", 0.70f);
                }
                if (holoMat.HasProperty("_EmissionColor"))
                {
                    holoMat.EnableKeyword("_EMISSION");
                    if (lockedEmissive != null && holoMat.HasProperty("_EmissionMap"))
                    {
                        holoMat.SetTexture("_EmissionMap", lockedEmissive);
                        holoMat.SetColor("_EmissionColor", Color.Lerp(new Color(0.32f, 0.84f, 1.00f), accent, 0.40f) * 0.95f);
                    }
                    else
                    {
                        holoMat.SetColor("_EmissionColor", Color.Lerp(new Color(0.10f, 0.48f, 0.76f), accent, 0.30f) * 0.14f);
                    }
                }
                createdMaterialsOut?.Add(holoMat);

                foreach (var r in model.GetComponentsInChildren<Renderer>(true))
                {
                    if (r == null) continue;
                    var mats = new Material[Mathf.Max(1, r.sharedMaterials.Length)];
                    for (int i = 0; i < mats.Length; i++) mats[i] = holoMat;
                    r.sharedMaterials = mats;
                    if (disableShadows)
                    {
                        r.shadowCastingMode = ShadowCastingMode.Off;
                        r.receiveShadows = false;
                    }
                }
                return;
            }

            if (!string.IsNullOrEmpty(def.PbrTexturePrefix))
            {
                var mat = new Material(litShader) { name = $"Mat_ShipPBR_{def.ShipId}", enableInstancing = true };
                var albedo = Resources.Load<Texture2D>($"{def.PbrTexturePrefix}_albedo");
                var normal = Resources.Load<Texture2D>($"{def.PbrTexturePrefix}_normal");
                var metallic = Resources.Load<Texture2D>($"{def.PbrTexturePrefix}_metallic");
                var emissive = Resources.Load<Texture2D>($"{def.PbrTexturePrefix}_emissive");

                if (albedo != null)
                {
                    if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", albedo);
                    mat.mainTexture = albedo;
                    if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
                }
                else
                {
                    if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", new Color(0.78f, 0.84f, 0.92f, 1f));
                }

                if (normal != null && mat.HasProperty("_BumpMap"))
                {
                    mat.EnableKeyword("_NORMALMAP");
                    mat.SetTexture("_BumpMap", normal);
                    if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", 0.95f);
                }

                if (metallic != null && mat.HasProperty("_MetallicGlossMap"))
                {
                    mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                    mat.SetTexture("_MetallicGlossMap", metallic);
                    if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 1.0f);
                    if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.84f);
                }
                else
                {
                    if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.45f);
                    if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.64f);
                }

                if (emissive != null && mat.HasProperty("_EmissionMap"))
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.SetTexture("_EmissionMap", emissive);
                    mat.SetColor("_EmissionColor", Color.white * 1.65f);
                }

                createdMaterialsOut?.Add(mat);

                foreach (var r in model.GetComponentsInChildren<Renderer>(true))
                {
                    if (r == null) continue;
                    var mats = new Material[Mathf.Max(1, r.sharedMaterials.Length)];
                    for (int i = 0; i < mats.Length; i++) mats[i] = mat;
                    r.sharedMaterials = mats;
                    if (disableShadows)
                    {
                        r.shadowCastingMode = ShadowCastingMode.Off;
                        r.receiveShadows = false;
                    }
                }
                return;
            }

            // Naves multi-material da frota e novas naves procedurais (LONGO ALCANCE / CAÇA ARCON)
            Color hullCol = def.Tier >= 4 ? new Color(0.18f, 0.21f, 0.28f, 1f)
                          : def.Tier == 3 ? new Color(0.24f, 0.28f, 0.36f, 1f)
                          : new Color(0.56f, 0.62f, 0.70f, 1f);
            Color armorCol = def.Tier >= 3 ? new Color(0.11f, 0.14f, 0.20f, 1f)
                           : new Color(0.22f, 0.26f, 0.33f, 1f);
            Color canopyCol = new Color(0.06f, 0.24f, 0.38f, 1f);

            var matHull = MakeAceMat(litShader, $"Mat_{def.ShipId}_Hull", hullCol, 0.76f, 0.68f, Color.black, 0f, createdMaterialsOut);
            var matArmor = MakeAceMat(litShader, $"Mat_{def.ShipId}_Armor", armorCol, 0.86f, 0.56f, Color.black, 0f, createdMaterialsOut);
            var matCanopy = MakeAceMat(litShader, $"Mat_{def.ShipId}_Canopy", canopyCol, 0.22f, 0.96f, new Color(0.14f, 0.72f, 1.00f), 0.75f, createdMaterialsOut);
            var matAccent = MakeAceMat(litShader, $"Mat_{def.ShipId}_Accent", accent, 0.60f, 0.78f, accent, 1.45f, createdMaterialsOut);
            var matNozzle = MakeAceMat(litShader, $"Mat_{def.ShipId}_Nozzle", new Color(0.12f, 0.14f, 0.18f, 1f), 0.90f, 0.62f, Color.Lerp(new Color(0.18f, 0.90f, 1.00f), accent, 0.45f), 2.35f, createdMaterialsOut);

            // Materiais dedicados para Lança-Trilho Hélios (ANU) e Foice do Vazio (Arconte)
            var matIvory = MakeAceMat(litShader, $"Mat_{def.ShipId}_Ivory", new Color(0.86f, 0.87f, 0.90f, 1f), 0.34f, 0.78f, Color.black, 0f, createdMaterialsOut);
            var matBrass = MakeAceMat(litShader, $"Mat_{def.ShipId}_Brass", new Color(0.88f, 0.68f, 0.26f, 1f), 0.92f, 0.82f, new Color(1.00f, 0.78f, 0.26f), 0.22f, createdMaterialsOut);
            var matSteel = MakeAceMat(litShader, $"Mat_{def.ShipId}_Steel", new Color(0.46f, 0.50f, 0.58f, 1f), 0.88f, 0.72f, Color.black, 0f, createdMaterialsOut);
            var matGraphite = MakeAceMat(litShader, $"Mat_{def.ShipId}_Graphite", new Color(0.12f, 0.14f, 0.19f, 1f), 0.78f, 0.54f, Color.black, 0f, createdMaterialsOut);
            var matIonCyan = MakeAceMat(litShader, $"Mat_{def.ShipId}_IonCyan", new Color(0.24f, 0.92f, 1.00f, 1f), 0.20f, 0.95f, new Color(0.26f, 0.92f, 1.00f), 2.85f, createdMaterialsOut);
            var matCoreGold = MakeAceMat(litShader, $"Mat_{def.ShipId}_CoreGold", new Color(0.55f, 0.96f, 1.00f, 1f), 0.18f, 0.98f, new Color(0.42f, 0.96f, 1.00f), 3.40f, createdMaterialsOut);

            var matAmethystGlass = MakeAceMat(litShader, $"Mat_{def.ShipId}_Amethyst", new Color(0.32f, 0.10f, 0.56f, 1f), 0.28f, 0.98f, new Color(0.68f, 0.22f, 1.00f), 1.35f, createdMaterialsOut);
            var matCarbonCeramic = MakeAceMat(litShader, $"Mat_{def.ShipId}_Carbon", new Color(0.08f, 0.08f, 0.12f, 1f), 0.68f, 0.52f, Color.black, 0f, createdMaterialsOut);
            var matTitaniumViolet = MakeAceMat(litShader, $"Mat_{def.ShipId}_TitanViolet", new Color(0.26f, 0.18f, 0.36f, 1f), 0.88f, 0.74f, new Color(0.48f, 0.16f, 0.78f), 0.16f, createdMaterialsOut);
            var matSatinPlatinum = MakeAceMat(litShader, $"Mat_{def.ShipId}_Platinum", new Color(0.76f, 0.76f, 0.84f, 1f), 0.90f, 0.84f, Color.black, 0f, createdMaterialsOut);
            var matIonViolet = MakeAceMat(litShader, $"Mat_{def.ShipId}_IonViolet", new Color(0.78f, 0.26f, 1.00f, 1f), 0.20f, 0.96f, new Color(0.84f, 0.24f, 1.00f), 3.10f, createdMaterialsOut);
            var matCoronaCrimson = MakeAceMat(litShader, $"Mat_{def.ShipId}_Corona", new Color(1.00f, 0.34f, 0.82f, 1f), 0.15f, 0.98f, new Color(1.00f, 0.28f, 0.76f), 3.50f, createdMaterialsOut);

            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                var orig = r.sharedMaterials;
                var next = new Material[Mathf.Max(1, orig.Length)];
                for (int i = 0; i < next.Length; i++)
                {
                    string mName = (i < orig.Length && orig[i] != null) ? orig[i].name : r.gameObject.name;
                    if (mName.IndexOf("Amethyst", StringComparison.OrdinalIgnoreCase) >= 0) next[i] = matAmethystGlass;
                    else if (mName.IndexOf("Ion violet", StringComparison.OrdinalIgnoreCase) >= 0 || mName.IndexOf("Ion_violet", StringComparison.OrdinalIgnoreCase) >= 0) next[i] = matIonViolet;
                    else if (mName.IndexOf("Corona", StringComparison.OrdinalIgnoreCase) >= 0) next[i] = matCoronaCrimson;
                    else if (mName.IndexOf("Titanium violet", StringComparison.OrdinalIgnoreCase) >= 0 || mName.IndexOf("Titanium_violet", StringComparison.OrdinalIgnoreCase) >= 0) next[i] = matTitaniumViolet;
                    else if (mName.IndexOf("Carbon", StringComparison.OrdinalIgnoreCase) >= 0) next[i] = matCarbonCeramic;
                    else if (mName.IndexOf("Platinum", StringComparison.OrdinalIgnoreCase) >= 0) next[i] = matSatinPlatinum;
                    else if (mName.IndexOf("Gunmetal", StringComparison.OrdinalIgnoreCase) >= 0) next[i] = matGraphite;
                    else if (mName.IndexOf("Brass", StringComparison.OrdinalIgnoreCase) >= 0) next[i] = matBrass;
                    else if (mName.IndexOf("Ivory", StringComparison.OrdinalIgnoreCase) >= 0) next[i] = matIvory;
                    else if (mName.IndexOf("Steel", StringComparison.OrdinalIgnoreCase) >= 0) next[i] = matSteel;
                    else if (mName.IndexOf("Graphite", StringComparison.OrdinalIgnoreCase) >= 0) next[i] = matGraphite;
                    else if (mName.IndexOf("Core", StringComparison.OrdinalIgnoreCase) >= 0) next[i] = matCoreGold;
                    else if (mName.IndexOf("Ion", StringComparison.OrdinalIgnoreCase) >= 0) next[i] = matIonCyan;
                    else if (mName.IndexOf("Canopy", StringComparison.OrdinalIgnoreCase) >= 0) next[i] = matCanopy;
                    else if (mName.IndexOf("Nozzle", StringComparison.OrdinalIgnoreCase) >= 0) next[i] = matNozzle;
                    else if (mName.IndexOf("Accent", StringComparison.OrdinalIgnoreCase) >= 0) next[i] = matAccent;
                    else if (mName.IndexOf("Armor", StringComparison.OrdinalIgnoreCase) >= 0) next[i] = matArmor;
                    else next[i] = matHull;
                }
                r.sharedMaterials = next;
                if (disableShadows)
                {
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    r.receiveShadows = false;
                }
            }
        }

        private static Material MakeAceMat(
            Shader shader,
            string name,
            Color baseCol,
            float metallic,
            float smoothness,
            Color emissionCol,
            float emissionIntensity,
            List<Material> tracker)
        {
            var mat = new Material(shader) { name = name, enableInstancing = true };
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseCol);
            mat.color = baseCol;
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (emissionIntensity > 0.01f && mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emissionCol * emissionIntensity);
            }
            tracker?.Add(mat);
            return mat;
        }

        /// <summary>
        /// Mapeia IDs legados da frota orbital (<c>ship_interceptor_t1/upg</c>, <c>ship_bomber_t1/upg</c>,
        /// <c>ship_artillery_t1/upg</c>) para as naves AAA soldadas da Armada ANU, evitando que os modelos
        /// verticais low-poly antigos apareçam no Hangar ou em combate orbital.
        /// </summary>
        public static PlayableShipDefinition ResolveLegacyFleetVisualShip(
            string visualModelId,
            CombatShipRole fallbackRole = CombatShipRole.InfantryFighter)
        {
            string id = (visualModelId ?? "").Trim();
            if (string.Equals(id, "ship_interceptor_t1", StringComparison.OrdinalIgnoreCase))
                return PlayableShipCatalog.Get("ship_anu_solar_interceptor");
            if (string.Equals(id, "ship_interceptor_upg", StringComparison.OrdinalIgnoreCase))
                return PlayableShipCatalog.Get("ship_anu_astrolabe_frigate");
            if (string.Equals(id, "ship_bomber_t1", StringComparison.OrdinalIgnoreCase))
                return PlayableShipCatalog.Get("ship_anu_missile_cruiser");
            if (string.Equals(id, "ship_bomber_upg", StringComparison.OrdinalIgnoreCase))
                return PlayableShipCatalog.Get("ship_anu_ziggurat_battlecruiser");
            if (string.Equals(id, "ship_artillery_t1", StringComparison.OrdinalIgnoreCase)
                || string.Equals(id, "ship_artillery_upg", StringComparison.OrdinalIgnoreCase))
                return PlayableShipCatalog.Get("ship_anu_railgun_destroyer");

            var exact = PlayableShipCatalog.TryGetExact(id);
            if (exact != null) return exact;

            switch (fallbackRole)
            {
                case CombatShipRole.TankBomber:
                    return PlayableShipCatalog.Get("ship_anu_missile_cruiser");
                case CombatShipRole.LongRangeArtillery:
                    return PlayableShipCatalog.Get("ship_anu_railgun_destroyer");
                default:
                    return PlayableShipCatalog.Get("ship_anu_solar_interceptor");
            }
        }
    }
}
