using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation;
using UnityEditor;
using UnityEngine;

namespace PlanetDiscover.EditorTools
{
    /// <summary>
    /// ZONA A v2.1 — mapa maior e mais monstros:
    /// - <see cref="ScaleZoneALayout"/>: a cena A foi montada na planta de 1,6 m/tile; o grid agora é 3,2 m/tile
    ///   (<see cref="KharDunCenarioAGridData.TileSizeMeters"/>). Todo objeto "folha" das raízes (props, sockets, luzes,
    ///   destroços, NPCs) tem X/Z multiplicado (GridToWorld é linear pela origem, então cai no mesmo tile lógico).
    ///   Contêineres vazios na origem são percorridos; instâncias de prefab nunca são "abertas". Marcador = roda 1 vez.
    /// - Nave e arco da caverna crescem um pouco (marcos legíveis no mapa maior).
    /// - <see cref="SpawnZoneAMonsterPacks"/>: socket + visual para cada Socket_Encounter_Z* do grid (bandos/soltos).
    /// </summary>
    public static partial class KharDunPhase1EnvironmentPass
    {
        /// <summary>Batch: relatório de compilação dos shaders da Zona A (erros/avisos por plataforma).</summary>
        public static void ZoneAShaderReportBatch()
        {
            bool ok = true;
            foreach (var path in new[] { ZoneAShaderPath, ZoneAVegShaderPath })
            {
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                var sh = AssetDatabase.LoadAssetAtPath<Shader>(path);
                if (sh == null) { Debug.LogError("[ZonaA][shader] ausente " + path); ok = false; continue; }
                var msgs = ShaderUtil.GetShaderMessages(sh);
                Debug.Log($"[ZonaA][shader] {sh.name}: supported={sh.isSupported} hasError={ShaderUtil.ShaderHasError(sh)} msgs={msgs.Length}");
                foreach (var m in msgs) Debug.Log($"[ZonaA][shader] {m.severity} {m.platform} L{m.line}: {m.message} | {m.messageDetails}");
                ok &= sh.isSupported && !ShaderUtil.ShaderHasError(sh);
            }
            ExitBatch(ok);
        }

        private static bool IsZoneALayoutScaled() => GameObject.Find(ZoneALayoutScaleMarker) != null;

        private static void ScaleZoneALayout()
        {
            float k = KharDunCenarioAGridData.TileSizeMeters / 1.6f;
            if (Mathf.Abs(k - 1f) < 0.001f || IsZoneALayoutScaled()) return;
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            int moved = 0;
            foreach (var r in scene.GetRootGameObjects())
            {
                if (r.name.StartsWith("07_ZoneA", StringComparison.Ordinal)) continue;
                moved += ScaleNode(r.transform, k, 0);
            }
            // marcos: nave e arco um pouco maiores (base no lugar)
            foreach (var (asset, f) in new[] { ("crashed_ship_anu", 1.3f), ("cave_entrance_arch_khardun", 1.35f) })
            {
                var go = FindPropByAsset(asset);
                if (go != null) go.transform.localScale *= f;
            }
            var marker = new GameObject(ZoneALayoutScaleMarker);
            marker.transform.position = Vector3.zero;
            Debug.Log($"[ZonaA] layout escalado {k:F2}× em XZ ({moved} objetos).");
        }

        private static bool IsLayoutContainer(Transform t)
        {
            if (t.childCount == 0) return false;
            if (PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject)) return false;
            if (t.localPosition.sqrMagnitude > 1e-6f || Quaternion.Angle(t.localRotation, Quaternion.identity) > 0.01f) return false;
            if ((t.localScale - Vector3.one).sqrMagnitude > 1e-6f) return false;
            if (t.GetComponent<Renderer>() != null || t.GetComponent<MeshFilter>() != null || t.GetComponent<Collider>() != null ||
                t.GetComponent<Light>() != null || t.GetComponent<ParticleSystem>() != null) return false;
            return true;
        }

        private static int ScaleNode(Transform t, float k, int depth)
        {
            if (depth < 5 && IsLayoutContainer(t))
            {
                int n = 0;
                var kids = new List<Transform>();
                foreach (Transform ch in t) kids.Add(ch);
                foreach (var ch in kids) n += ScaleNode(ch, k, depth + 1);
                return n;
            }
            var p = t.position;
            t.position = new Vector3(p.x * k, p.y, p.z * k);
            var l = t.GetComponent<Light>();
            if (l != null && l.type == LightType.Point) l.range *= Mathf.Sqrt(k);
            return 1;
        }

        private static void SetZoneAHeroSpeed()
        {
            var ctrl = UnityEngine.Object.FindFirstObjectByType<KharDunSceneRuntimeController>();
            if (ctrl == null) { Debug.LogWarning("[ZonaA] sem KharDunSceneRuntimeController na cena A"); return; }
            var so = new SerializedObject(ctrl);
            var sp = so.FindProperty("HeroMoveSpeed");
            if (sp == null) return;
            float before = sp.floatValue;
            sp.floatValue = ZoneAHeroMoveSpeed;
            so.ApplyModifiedPropertiesWithoutUndo();
            Debug.Log($"[ZonaA] HeroMoveSpeed {before:F2} -> {ZoneAHeroMoveSpeed:F2} m/s (corrida ×1,38: {before * 1.38f:F1} -> {ZoneAHeroMoveSpeed * 1.38f:F1}).");
        }

        // ------------------------------------------------------------------ monstros
        private const string ZoneAPackVisualRoot = "ZA_Bandos_Monstros";

        private static GameObject FindEnemyTemplate(string asset)
        {
            GameObject fallback = null;
            foreach (var t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                var go = t.gameObject;
                if (!KharDunCrabRules.IsEnemyVisualName(go.name)) continue;
                if (t.parent != null && KharDunCrabRules.IsEnemyVisualName(t.parent.name)) continue; // só a raiz
                if (go.name.StartsWith("Socket_", StringComparison.Ordinal)) continue;
                var src = PrefabUtility.GetCorrespondingObjectFromOriginalSource(go);
                string n = src != null ? src.name : go.name;
                if (n == asset || go.name.StartsWith(asset, StringComparison.Ordinal)) return go;
                if (fallback == null && n.Contains(asset.Contains("crosta") ? "crosta" : "scout")) fallback = go;
            }
            return fallback;
        }

        private static GameObject CloneEnemyVisual(GameObject tpl, Transform parent)
        {
            GameObject inst = null;
            if (PrefabUtility.IsAnyPrefabInstanceRoot(tpl))
            {
                var src = PrefabUtility.GetCorrespondingObjectFromSource(tpl);
                if (src != null)
                {
                    inst = PrefabUtility.InstantiatePrefab(src, parent) as GameObject;
                    if (inst != null)
                    {
                        var mods = PrefabUtility.GetPropertyModifications(tpl);
                        if (mods != null) PrefabUtility.SetPropertyModifications(inst, mods);
                    }
                }
            }
            if (inst == null)
            {
                inst = UnityEngine.Object.Instantiate(tpl, parent);
            }
            inst.name = tpl.name;
            inst.transform.localScale = tpl.transform.lossyScale;
            return inst;
        }

        private static int SpawnZoneAMonsterPacks(KharDunZoneAHeightField hf, KharDunCenarioAGridData grid)
        {
            var socketsRoot = GameObject.Find("06_Gameplay_Sockets_And_Triggers");
            var arenas = GameObject.Find("04_Arenas_Crystals_Lanterns_Cover");
            if (socketsRoot == null || arenas == null) { Debug.LogWarning("[ZonaA] sem raízes de sockets/arenas"); return 0; }

            // idempotente: remove o que este passe criou antes
            var oldVis = arenas.transform.Find(ZoneAPackVisualRoot);
            if (oldVis != null) UnityEngine.Object.DestroyImmediate(oldVis.gameObject);
            var kill = new List<GameObject>();
            foreach (Transform t in socketsRoot.transform)
                if (t.name.StartsWith(KharDunCenarioAGridData.ZoneAPackPrefix, StringComparison.Ordinal)) kill.Add(t.gameObject);
            foreach (var g in kill) UnityEngine.Object.DestroyImmediate(g);

            Transform tplSocket = socketsRoot.transform.Find("Socket_Encounter_M1_Enemy_01");
            if (tplSocket == null)
                foreach (Transform t in socketsRoot.transform)
                    if (t.name.StartsWith("Socket_Encounter_", StringComparison.Ordinal)) { tplSocket = t; break; }

            var visRoot = new GameObject(ZoneAPackVisualRoot).transform;
            visRoot.SetParent(arenas.transform, false);
            var tplCache = new Dictionary<string, GameObject>();
            int made = 0;
            foreach (var s in grid.Sockets)
            {
                if (!s.Name.StartsWith(KharDunCenarioAGridData.ZoneAPackPrefix, StringComparison.Ordinal)) continue;
                float x = KharDunCenarioAGridData.GridToWorldX(s.GridX), z = KharDunCenarioAGridData.GridToWorldZ(s.GridY);
                float gy = hf.HeightAt(x, z);
                // socket
                GameObject sock = tplSocket != null ? UnityEngine.Object.Instantiate(tplSocket.gameObject, socketsRoot.transform) : new GameObject();
                sock.transform.SetParent(socketsRoot.transform, true);
                sock.name = s.Name;
                float sockDy = tplSocket != null ? tplSocket.position.y - hf.HeightAt(tplSocket.position.x, tplSocket.position.z) : 0f;
                sock.transform.SetPositionAndRotation(new Vector3(x, gy + Mathf.Clamp(sockDy, -0.2f, 2f), z), Quaternion.Euler(0f, s.YawDegrees, 0f));
                // visual do monstro (mesmo asset/overrides de material dos encontros originais)
                string asset = string.IsNullOrEmpty(s.SuggestedEnemyAssetId) ? "khardun_scout_weak" : s.SuggestedEnemyAssetId;
                if (!tplCache.TryGetValue(asset, out var tpl)) tplCache[asset] = tpl = FindEnemyTemplate(asset);
                if (tpl == null) { Debug.LogWarning("[ZonaA] sem visual-modelo para " + asset); continue; }
                var v = CloneEnemyVisual(tpl, visRoot);
                float tplDy = tpl.transform.position.y - hf.HeightAt(tpl.transform.position.x, tpl.transform.position.z);
                v.transform.SetPositionAndRotation(new Vector3(x, gy + Mathf.Clamp(tplDy, -0.3f, 0.6f), z),
                    Quaternion.Euler(tpl.transform.eulerAngles.x, s.YawDegrees, tpl.transform.eulerAngles.z));
                made++;
            }
            return made;
        }

        // =====================================================================================
        // ITEM 13: ESCALA REALISTA (nave ~8-10 m, arco proporcional, revisão de props de ~0,6 m)
        // =====================================================================================
        private static int NormalizeZoneALandmarkAndPropScales(KharDunZoneAHeightField hf)
        {
            int adjusted = 0;

            // 1) Nave caída: comprimento horizontal alvo ~9,2 m (dentro de 8-10 m), idempotente
            var ship = FindPropByAsset("crashed_ship_anu");
            if (ship != null)
            {
                Physics.SyncTransforms();
                var sb = RendererBounds(ship, out bool ok);
                float horiz = Mathf.Max(sb.size.x, sb.size.z);
                if (ok && horiz > 0.5f && (horiz < 8.0f || horiz > 10.2f))
                {
                    float factor = 9.2f / horiz;
                    ship.transform.localScale *= factor;
                    Physics.SyncTransforms();
                    sb = RendererBounds(ship, out _);
                    float groundY = hf.HeightAt(sb.center.x, sb.center.z);
                    ship.transform.position += Vector3.up * (groundY - sb.min.y - 0.18f);
                    adjusted++;
                    Debug.Log($"[ZonaA][Escala] Nave '{ship.name}': {horiz:F2}m -> 9.20m (fator {factor:F2}x).");
                }
            }

            // 2) Arco da caverna proporcional à nave (~8,4 m de largura / ~6,2 m de altura), idempotente
            var arch = FindPropByAsset("cave_entrance_arch_khardun");
            if (arch != null)
            {
                Physics.SyncTransforms();
                var ab = RendererBounds(arch, out bool ok);
                float archSpan = Mathf.Max(ab.size.x, ab.size.z);
                if (ok && archSpan > 0.5f && (archSpan < 7.2f || archSpan > 9.6f))
                {
                    float factor = 8.4f / archSpan;
                    arch.transform.localScale *= factor;
                    Physics.SyncTransforms();
                    ab = RendererBounds(arch, out _);
                    float groundY = hf.HeightAt(ab.center.x, ab.center.z);
                    arch.transform.position += Vector3.up * (groundY - ab.min.y - 0.15f);
                    adjusted++;
                    Debug.Log($"[ZonaA][Escala] Arco '{arch.name}': {archSpan:F2}m -> 8.40m (fator {factor:F2}x).");
                }
            }

            // 3) Revisão dos props pequenos (~0,6 m): aumenta props decorativos minúsculos (<0,85 m) para ~1,20 m
            //    sem tocar em sockets, monstros, NPCs, baús, lanternas, partículas ou luzes.
            foreach (var rn in ZoneAPropRoots)
            {
                var r = GameObject.Find(rn);
                if (r == null) continue;
                foreach (Transform ch in r.transform)
                {
                    var go = ch.gameObject;
                    if (!go.activeInHierarchy) continue;
                    string nl = go.name.ToLowerInvariant();
                    if (nl.StartsWith("socket_") || nl.StartsWith("light_") || nl.Contains("valerius")
                        || nl.Contains("chest") || nl.Contains("bau") || nl.Contains("lantern")
                        || nl.Contains("checkpoint") || nl.Contains("trigger") || nl.Contains("portal")
                        || nl.Contains("crashed_ship") || nl.Contains("cave_entrance")
                        || KharDunCrabRules.IsEnemyVisualName(go.name))
                        continue;
                    if (go.GetComponent<ParticleSystem>() != null || go.GetComponent<Light>() != null) continue;
                    if (go.GetComponentInChildren<MeshRenderer>(false) == null) continue;

                    var b = RendererBounds(go, out bool ok);
                    if (!ok) continue;
                    float maxDim = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
                    if (maxDim >= 0.30f && maxDim <= 0.82f)
                    {
                        float target = Mathf.Clamp(maxDim * 1.95f, 1.05f, 1.35f);
                        float f = target / maxDim;
                        go.transform.localScale *= f;
                        Physics.SyncTransforms();
                        b = RendererBounds(go, out _);
                        float groundY = hf.HeightAt(b.center.x, b.center.z);
                        go.transform.position += Vector3.up * (groundY - b.min.y - 0.04f);
                        adjusted++;
                    }
                }
            }

            return adjusted;
        }

        // =====================================================================================
        // ITEM 14: PROPS FLUTUANDO — checa por raycast contra a malha real e corrige só os reais
        // =====================================================================================
        [MenuItem("Planet Discover/Khar-Dûn/Zona A v2 (cinza vulcânica)/Auditar e corrigir props flutuando (Raycast)")]
        public static void FixFloatingPropsByMeshRaycastMenu()
        {
            int fixedCount = FixFloatingPropsByMeshRaycast();
            if (fixedCount > 0)
            {
                var active = UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene();
                if (active.IsValid()) UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(active);
            }
        }

        private static int FixFloatingPropsByMeshRaycast()
        {
            Physics.SyncTransforms();
            var terrainColliders = new List<MeshCollider>();
            var zoneRoot = GameObject.Find(ZoneARootName);
            if (zoneRoot != null)
            {
                foreach (var mc in zoneRoot.GetComponentsInChildren<MeshCollider>(false))
                {
                    if (mc != null && mc.enabled && mc.gameObject.name.StartsWith("ZA_Chao_", StringComparison.Ordinal))
                        terrainColliders.Add(mc);
                }
            }
            if (terrainColliders.Count == 0)
            {
                Debug.LogWarning("[ZonaA][FloatingCheck] Nenhum MeshCollider ZA_Chao_* encontrado para raycast.");
                return 0;
            }

            var rootsToCheck = new List<Transform>();
            foreach (var rn in ZoneAPropRoots)
            {
                var r = GameObject.Find(rn);
                if (r != null) rootsToCheck.Add(r.transform);
            }
            if (zoneRoot != null)
            {
                foreach (var sub in new[] { "ZA_Composicoes_Rocha", "ZA_Nave_Queda", "ZA_Cristais_EntradaCaverna", "ZA_ArcoCaverna_Farol" })
                {
                    var t = zoneRoot.transform.Find(sub);
                    if (t != null) rootsToCheck.Add(t);
                }
            }

            int checkedCount = 0;
            int fixedCount = 0;
            var visited = new HashSet<GameObject>();

            bool SampleRealMeshGround(Vector3 xzCenter, Bounds b, out float groundY)
            {
                groundY = float.MinValue;
                bool anyHit = false;
                float rx = Mathf.Min(b.extents.x * 0.65f, 1.8f);
                float rz = Mathf.Min(b.extents.z * 0.65f, 1.8f);
                Vector3[] samples =
                {
                    new Vector3(xzCenter.x, b.max.y + 4f, xzCenter.z),
                    new Vector3(xzCenter.x + rx, b.max.y + 4f, xzCenter.z + rz),
                    new Vector3(xzCenter.x - rx, b.max.y + 4f, xzCenter.z + rz),
                    new Vector3(xzCenter.x + rx, b.max.y + 4f, xzCenter.z - rz),
                    new Vector3(xzCenter.x - rx, b.max.y + 4f, xzCenter.z - rz),
                };
                for (int s = 0; s < samples.Length; s++)
                {
                    var ray = new Ray(samples[s], Vector3.down);
                    for (int m = 0; m < terrainColliders.Count; m++)
                    {
                        var mc = terrainColliders[m];
                        if (mc == null) continue;
                        if (!mc.bounds.IntersectRay(ray)) continue;
                        if (mc.Raycast(ray, out RaycastHit hit, 50f))
                        {
                            if (!anyHit || hit.point.y > groundY) groundY = hit.point.y;
                            anyHit = true;
                        }
                    }
                }
                return anyHit;
            }

            void InspectContainer(Transform container)
            {
                foreach (Transform ch in container)
                {
                    var go = ch.gameObject;
                    if (!go.activeInHierarchy || !visited.Add(go)) continue;
                    string nl = go.name.ToLowerInvariant();
                    if (nl.StartsWith("socket_") || nl.StartsWith("light_") || nl.Contains("fumaca")
                        || nl.Contains("faisca") || nl.Contains("brasa") || nl.Contains("sinalizador")
                        || nl.Contains("decal") || nl.Contains("laje") || nl.Contains("fogo")
                        || nl.Contains("particula") || nl.Contains("glow") || nl.Contains("valerius")
                        || KharDunCrabRules.IsEnemyVisualName(go.name))
                        continue;
                    if (go.GetComponent<ParticleSystem>() != null || go.GetComponent<Light>() != null) continue;

                    // Se for agrupador sem MeshRenderer próprio e não-prefab (ex.: ZA_Composicao_00), desce nos filhos reais.
                    if (!PrefabUtility.IsAnyPrefabInstanceRoot(go) && go.GetComponent<MeshRenderer>() == null && ch.childCount > 0)
                    {
                        InspectContainer(ch);
                        continue;
                    }

                    var b = RendererBounds(go, out bool ok);
                    if (!ok) continue;
                    checkedCount++;

                    if (!SampleRealMeshGround(b.center, b, out float groundY)) continue;
                    float gap = b.min.y - groundY;
                    // Corrige SOMENTE o que flutua de verdade (> 4 cm acima da malha real e < 6 m).
                    if (gap > 0.04f && gap < 6.0f)
                    {
                        go.transform.position += Vector3.down * (gap + 0.03f);
                        fixedCount++;
                        Debug.Log($"[ZonaA][FloatingFix] '{go.name}' flutuava +{gap:F2}m sobre a malha real -> assentado.");
                    }
                }
            }

            foreach (var r in rootsToCheck) InspectContainer(r);
            Physics.SyncTransforms();
            Debug.Log($"[ZonaA][FloatingCheck] Auditados {checkedCount} props por raycast na malha real: {fixedCount} flutuavam de verdade e foram corrigidos.");
            return fixedCount;
        }
    }
}
