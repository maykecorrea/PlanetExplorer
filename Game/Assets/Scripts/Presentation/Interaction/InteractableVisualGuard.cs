using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Marcador para qualquer coisa com prompt de interação no mundo (checkpoint, baú, NPC, portal, loot, coletável).
    /// Quem implementa promete ter um visual renderizável em si ou nos filhos — o <see cref="InteractableVisualGuard"/> cobra.
    /// </summary>
    public interface IWorldInteractable
    {
        /// <summary>Raio (m, no plano XZ) em que um visual vizinho ainda conta como "o visual deste interagível".</summary>
        float VisualSearchRadiusMeters { get; }
    }

    /// <summary>Resultado de uma checagem de visual.</summary>
    public readonly struct InteractableVisualCheck
    {
        public readonly bool Ok;
        public readonly string Reason;
        public readonly string VisualName;

        public InteractableVisualCheck(bool ok, string reason, string visualName)
        {
            Ok = ok; Reason = reason ?? ""; VisualName = visualName ?? "";
        }
    }

    /// <summary>
    /// TRAVA PERMANENTE (29/11, depois do checkpoint invisível do Cenário A):
    /// todo objeto que mostra prompt "[F] ..." precisa ter um visual renderizável — Renderer ativo com malha e
    /// materiais válidos (sem material nulo, sem shader de erro/não suportado), SkinnedMesh, Sprite, partícula ou linha —
    /// em si, nos filhos, ou (sockets de cena) um prop sólido logo em cima do ponto.
    /// Usado por: teste EditMode (todas as cenas do build + prefabs), checagem em runtime (editor/dev build) e
    /// pré-build (<c>InteractableVisualBuildGate</c>) que bloqueia o build. Regras em docs/INTERACTABLE_VISUAL_GUARD.md.
    /// </summary>
    public static class InteractableVisualGuard
    {
        public const string LogTag = "[VISUAL-GUARD]";

        /// <summary>Raio padrão (XZ) entre o ponto do interagível e a caixa do visual. Visual tem que estar EM CIMA do ponto.</summary>
        public const float DefaultSearchRadiusMeters = 1.5f;

        /// <summary>Portais/gatilhos de passagem: o visual é o arco/portal em volta, que pode ser maior que o gatilho.</summary>
        public const float PassageSearchRadiusMeters = 4.0f;

        /// <summary>Caixa horizontal acima disso é chão/terreno/céu — nunca conta como visual de um interagível.</summary>
        public const float MaxVisualHorizontalExtentMeters = 30f;

        /// <summary>Altura mínima (m) que o visual precisa ter para ser visto pela câmera tática.</summary>
        public const float MinVisualHeightMeters = 0.12f;

        private static readonly string[] GroundTokens =
        {
            "terrain", "ground", "floor_tile", "grass", "vegetation", "veg_", "dryearth", "bedrock", "horizon",
            "water", "skydome", "skybox", "mist", "fogcard", "dustcloud", "decal", "shadowblob", "_collision", "collider"
        };

        // ------------------------------------------------------------------ regras de quem é interagível
        /// <summary>
        /// Socket da raiz "06_/05_Gameplay_Sockets_And_Triggers" que vira prompt "[F] ..." no
        /// <see cref="KharDunSceneRuntimeController"/> (mesma regra do ScanNearestInteractable).
        /// </summary>
        public static bool IsPromptSocketName(string n)
        {
            if (string.IsNullOrEmpty(n)) return false;
            if (IsNonInteractivePropSocketName(n)) return false;
            if (IsCombatSocketName(n)) return false;
            return true;
        }

        public static bool IsCombatSocketName(string n) =>
            !string.IsNullOrEmpty(n) &&
            (n.StartsWith("Socket_Encounter_", StringComparison.Ordinal) || n.StartsWith("Socket_MiniBoss_", StringComparison.Ordinal)
             || n.StartsWith("Socket_General_", StringComparison.Ordinal) || n == "Socket_Boss_ColossoSubterraneo");

        public static bool IsCampRestSocketName(string n) =>
            !string.IsNullOrEmpty(n) && (n == "Socket_Camp_Shelter" || n == "Socket_Camp_Hearth" ||
                                         n.StartsWith("Socket_Camp_Shelter", StringComparison.Ordinal) ||
                                         n.StartsWith("Socket_Camp_Hearth", StringComparison.Ordinal));

        public static bool IsNonInteractivePropSocketName(string n)
        {
            if (string.IsNullOrEmpty(n)) return true;
            if (n.Contains("Spawn") || n.Contains("Wreckage")) return true;
            if (n.Contains("Camp_") && !IsCampRestSocketName(n)) return true;
            return false;
        }

        public static bool IsPassageName(string n) =>
            !string.IsNullOrEmpty(n) &&
            (n.StartsWith("Trigger_", StringComparison.Ordinal) || n.IndexOf("Portal", StringComparison.OrdinalIgnoreCase) >= 0
             || n.IndexOf("CaveEntrance", StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("Elevator", StringComparison.OrdinalIgnoreCase) >= 0
             || n.IndexOf("Gallery", StringComparison.OrdinalIgnoreCase) >= 0);

        public static float SearchRadiusFor(GameObject go)
        {
            if (go == null) return DefaultSearchRadiusMeters;
            var wi = go.GetComponent<IWorldInteractable>();
            if (wi != null) return Mathf.Max(0f, wi.VisualSearchRadiusMeters);
            return IsPassageName(go.name) ? PassageSearchRadiusMeters : DefaultSearchRadiusMeters;
        }

        public static Transform FindSocketsRoot(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded) return null;
            foreach (var r in scene.GetRootGameObjects())
                if (r.name == "06_Gameplay_Sockets_And_Triggers") return r.transform;
            foreach (var r in scene.GetRootGameObjects())
                if (r.name == "05_Gameplay_Sockets_And_Triggers") return r.transform;
            return null;
        }

        // ------------------------------------------------------------------ renderer válido
        public static bool IsErrorShader(Shader s) =>
            s == null || s.name == "Hidden/InternalErrorShader" || s.name.StartsWith("Hidden/InternalError", StringComparison.Ordinal)
            || !s.isSupported;

        /// <summary>O renderer desenha alguma coisa de verdade? (ativo, malha/sprite, todos os materiais com shader válido)</summary>
        public static bool IsRenderableVisual(Renderer r, bool requireActive, out string problem)
        {
            problem = null;
            if (r == null) { problem = "renderer nulo"; return false; }
            if (requireActive && (!r.enabled || !r.gameObject.activeInHierarchy)) { problem = $"{r.name}: renderer desligado/inativo"; return false; }
            if (!requireActive && !r.enabled) { problem = $"{r.name}: renderer desligado"; return false; }
            if (r.forceRenderingOff) { problem = $"{r.name}: forceRenderingOff"; return false; }
            if (r.transform.lossyScale.sqrMagnitude < 1e-8f) { problem = $"{r.name}: escala zero"; return false; }

            switch (r)
            {
                case SkinnedMeshRenderer smr:
                    if (smr.sharedMesh == null || smr.sharedMesh.vertexCount == 0) { problem = $"{r.name}: SkinnedMesh sem malha"; return false; }
                    break;
                case MeshRenderer _:
                    var mf = r.GetComponent<MeshFilter>();
                    if (mf == null || mf.sharedMesh == null || mf.sharedMesh.vertexCount == 0) { problem = $"{r.name}: MeshRenderer sem malha"; return false; }
                    break;
                case SpriteRenderer sr:
                    if (sr.sprite == null) { problem = $"{r.name}: SpriteRenderer sem sprite"; return false; }
                    break;
                case ParticleSystemRenderer _:
                case LineRenderer _:
                case TrailRenderer _:
                case BillboardRenderer _:
                    break;
                default:
                    break;
            }

            var mats = r.sharedMaterials;
            if (mats == null || mats.Length == 0) { problem = $"{r.name}: sem material"; return false; }
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] == null) { problem = $"{r.name}: material nulo no slot {i}"; return false; }
                if (IsErrorShader(mats[i].shader)) { problem = $"{r.name}: material '{mats[i].name}' com shader de erro/ausente/não suportado"; return false; }
            }
            return true;
        }

        /// <summary>
        /// Visual próprio: algum Renderer válido em si ou nos filhos. Também acusa renderers quebrados
        /// (material nulo / shader de erro) — um deles quebrado já reprova, mesmo que outro esteja ok.
        /// </summary>
        public static InteractableVisualCheck CheckOwnVisual(GameObject go, bool requireActive)
        {
            if (go == null) return new InteractableVisualCheck(false, "objeto nulo", null);
            string firstProblem = null, okName = null;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                if (!r.enabled) continue; // desligado de propósito (estado aberto/fechado, glow apagado)
                if (requireActive && !r.gameObject.activeInHierarchy) continue; // estado (ex.: tampa aberta) pode esconder parte
                if (IsRenderableVisual(r, requireActive, out string p))
                {
                    if (okName == null && HasVisibleSize(r)) okName = r.name;
                }
                else if (firstProblem == null) firstProblem = p;
            }
            if (firstProblem != null) return new InteractableVisualCheck(false, firstProblem, okName);
            if (okName != null) return new InteractableVisualCheck(true, "", okName);
            return new InteractableVisualCheck(false, "nenhum Renderer (malha/sprite/VFX) em si ou nos filhos", null);
        }

        private static bool HasVisibleSize(Renderer r)
        {
            if (r is ParticleSystemRenderer || r is LineRenderer || r is TrailRenderer) return true;
            var b = r.bounds;
            if (b.size.sqrMagnitude < 1e-6f)
            {
                // prefab fora de cena: bounds podem vir zerados — usa a malha
                if (r is MeshRenderer && r.TryGetComponent<MeshFilter>(out var mf) && mf.sharedMesh != null)
                    return mf.sharedMesh.bounds.size.sqrMagnitude > 1e-6f;
                if (r is SkinnedMeshRenderer smr && smr.sharedMesh != null) return smr.sharedMesh.bounds.size.sqrMagnitude > 1e-6f;
                return false;
            }
            return true;
        }

        public static bool IsGroundLike(Renderer r)
        {
            if (r == null) return true;
            string n = r.name.ToLowerInvariant();
            for (int i = 0; i < GroundTokens.Length; i++)
                if (n.Contains(GroundTokens[i])) return true;
            var b = r.bounds;
            return Mathf.Max(b.size.x, b.size.z) > MaxVisualHorizontalExtentMeters;
        }

        /// <summary>Renderers candidatos a "visual vizinho" de uma cena (válidos, ativos, não-chão).</summary>
        public static List<Renderer> CollectSceneVisuals(Scene scene)
        {
            var list = new List<Renderer>(1024);
            if (!scene.IsValid() || !scene.isLoaded) return list;
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var r in root.GetComponentsInChildren<Renderer>(false))
                {
                    if (r is ParticleSystemRenderer || r is LineRenderer || r is TrailRenderer) continue; // pó/feixe solto não é "o objeto"
                    if (IsGroundLike(r)) continue;
                    if (!IsRenderableVisual(r, true, out _)) continue;
                    if (r.bounds.size.y < MinVisualHeightMeters) continue;
                    list.Add(r);
                }
            }
            return list;
        }

        /// <summary>Algum renderer da lista com a caixa a até <paramref name="radius"/> m (XZ) do ponto e na altura do ponto.</summary>
        public static Renderer FindVisualNear(Vector3 point, float radius, IList<Renderer> candidates)
        {
            if (candidates == null) return null;
            Renderer best = null; float bestD = float.MaxValue;
            for (int i = 0; i < candidates.Count; i++)
            {
                var r = candidates[i];
                if (r == null) continue;
                var b = r.bounds;
                float dx = Mathf.Max(0f, Mathf.Max(b.min.x - point.x, point.x - b.max.x));
                float dz = Mathf.Max(0f, Mathf.Max(b.min.z - point.z, point.z - b.max.z));
                float d = Mathf.Sqrt(dx * dx + dz * dz);
                if (d > radius) continue;
                // o visual tem que estar no nível do ponto (nem enterrado, nem flutuando lá em cima)
                if (b.max.y < point.y - 1.0f || b.min.y > point.y + 3.0f) continue;
                if (d < bestD) { bestD = d; best = r; }
            }
            return best;
        }

        /// <summary>Checagem completa de um interagível de cena: visual próprio OU um visual vizinho em cima do ponto.</summary>
        public static InteractableVisualCheck CheckSceneInteractable(GameObject go, IList<Renderer> sceneVisuals)
        {
            if (go == null) return new InteractableVisualCheck(false, "objeto nulo", null);
            var own = CheckOwnVisual(go, true);
            if (own.Ok) return own;
            bool hasOwnRenderers = go.GetComponentsInChildren<Renderer>(true).Length > 0;
            if (hasOwnRenderers && !string.IsNullOrEmpty(own.Reason) && !own.Reason.StartsWith("nenhum", StringComparison.Ordinal))
                return own; // tem renderer, mas quebrado (material nulo / shader de erro): não mascara com vizinho
            var near = FindVisualNear(go.transform.position, SearchRadiusFor(go), sceneVisuals);
            if (near != null) return new InteractableVisualCheck(true, "", near.name + " (vizinho)");
            return new InteractableVisualCheck(false,
                $"sem visual: {own.Reason}; e nenhum prop válido a {SearchRadiusFor(go):0.0} m de {Fmt(go.transform.position)}", null);
        }

        /// <summary>Todos os interagíveis de uma cena carregada (sockets com prompt + componentes IWorldInteractable).</summary>
        public static List<GameObject> CollectSceneInteractables(Scene scene)
        {
            var list = new List<GameObject>();
            var seen = new HashSet<GameObject>();
            var root = FindSocketsRoot(scene);
            if (root != null)
            {
                foreach (Transform ch in root)
                    if (IsPromptSocketName(ch.name) && ch.gameObject.activeInHierarchy && seen.Add(ch.gameObject)) list.Add(ch.gameObject);
            }
            if (scene.IsValid() && scene.isLoaded)
            {
                foreach (var r in scene.GetRootGameObjects())
                    foreach (var mb in r.GetComponentsInChildren<MonoBehaviour>(false))
                        if (mb is IWorldInteractable && seen.Add(mb.gameObject)) list.Add(mb.gameObject);
            }
            return list;
        }

        /// <summary>Audita uma cena carregada. Retorna as linhas de problema (vazio = ok).</summary>
        public static List<string> AuditScene(Scene scene)
        {
            var problems = new List<string>();
            var visuals = CollectSceneVisuals(scene);
            foreach (var go in CollectSceneInteractables(scene))
            {
                var c = CheckSceneInteractable(go, visuals);
                if (!c.Ok) problems.Add($"{scene.name}/{PathOf(go.transform)}: {c.Reason}");
            }
            return problems;
        }

        /// <summary>Audita um prefab (raiz fora de cena): se for interagível, precisa de visual próprio válido.</summary>
        public static List<string> AuditPrefabRoot(GameObject root, string assetPath)
        {
            var problems = new List<string>();
            if (root == null) return problems;
            bool interactable = IsPromptSocketName(root.name) && (root.name.StartsWith("Socket_", StringComparison.Ordinal) || root.name.StartsWith("Trigger_", StringComparison.Ordinal));
            foreach (var mb in root.GetComponentsInChildren<MonoBehaviour>(true))
                if (mb is IWorldInteractable) { interactable = true; break; }
            if (!interactable) return problems;
            var c = CheckOwnVisual(root, false);
            if (!c.Ok) problems.Add($"{assetPath}: {c.Reason}");
            return problems;
        }

        // ------------------------------------------------------------------ runtime (editor / development build)
        private static readonly HashSet<int> Reported = new HashSet<int>();
        private static readonly HashSet<int> Verified = new HashSet<int>();
        private static List<Renderer> _cachedVisuals;
        private static int _cachedSceneHandle = -1;
        private static int _cachedFrame = -1000;

        /// <summary>Liga em editor e development build; em release não custa nada.</summary>
        public static bool RuntimeChecksEnabled => Application.isEditor || Debug.isDebugBuild;

        /// <summary>Quantos erros o runtime já gritou (para testes).</summary>
        public static int RuntimeErrorCount { get; private set; }

        public static void ResetRuntimeState()
        {
            Reported.Clear(); Verified.Clear(); _cachedVisuals = null; _cachedSceneHandle = -1; RuntimeErrorCount = 0;
        }

        /// <summary>
        /// Chamar quando um interagível é registrado / vira alvo do prompt. Loga ERRO alto (uma vez por objeto) se não houver
        /// visual. Retorna true se está ok (ou se as checagens estão desligadas).
        /// </summary>
        public static bool VerifyRuntime(GameObject go, string context)
        {
            if (!RuntimeChecksEnabled || go == null) return true;
            int id = Unity67IdCompat.LegacyInstanceId(go);
            if (Verified.Contains(id)) return true;
            if (Reported.Contains(id)) return false;
            var scene = go.scene;
            if (_cachedVisuals == null || _cachedSceneHandle != scene.handle.LegacyHandle() || Time.frameCount - _cachedFrame > 600)
            {
                _cachedVisuals = CollectSceneVisuals(scene);
                _cachedSceneHandle = scene.handle.LegacyHandle();
                _cachedFrame = Time.frameCount;
            }
            var c = CheckSceneInteractable(go, _cachedVisuals);
            if (c.Ok) { Verified.Add(id); return true; }
            Reported.Add(id);
            RuntimeErrorCount++;
            Debug.LogError($"{LogTag} INTERAGÍVEL SEM VISUAL 3D: '{PathOf(go.transform)}' ({context}) — {c.Reason}. " +
                           "O jogador vê só o prompt flutuando no chão. Corrija o visual (ver docs/INTERACTABLE_VISUAL_GUARD.md).", go);
            return false;
        }

        /// <summary>Interagível sem GameObject próprio (ex.: pontos da nave): checa só por proximidade.</summary>
        public static bool VerifyRuntimePoint(Scene scene, string id, Vector3 point, float radius, string context)
        {
            if (!RuntimeChecksEnabled) return true;
            int key = (scene.handle.LegacyHandle() * 397) ^ (id ?? "").GetHashCode();
            if (Verified.Contains(key)) return true;
            if (Reported.Contains(key)) return false;
            var visuals = CollectSceneVisuals(scene);
            if (FindVisualNear(point, radius, visuals) != null) { Verified.Add(key); return true; }
            Reported.Add(key);
            RuntimeErrorCount++;
            Debug.LogError($"{LogTag} INTERAGÍVEL SEM VISUAL 3D: '{id}' ({context}) em {Fmt(point)} — nenhum prop válido a {radius:0.0} m.");
            return false;
        }

        /// <summary>Varre todos os interagíveis da cena (chamar 1× ao iniciar a cena). Retorna quantos falharam.</summary>
        public static int VerifyRuntimeScene(Scene scene, string context)
        {
            if (!RuntimeChecksEnabled) return 0;
            int bad = 0;
            foreach (var go in CollectSceneInteractables(scene))
                if (!VerifyRuntime(go, context)) bad++;
            return bad;
        }

        // ------------------------------------------------------------------ util
        public static string PathOf(Transform t)
        {
            if (t == null) return "";
            var sb = new StringBuilder(t.name);
            var p = t.parent;
            int guard = 0;
            while (p != null && guard++ < 16) { sb.Insert(0, p.name + "/"); p = p.parent; }
            return sb.ToString();
        }

        private static string Fmt(Vector3 v) => $"({v.x:0.0}, {v.y:0.0}, {v.z:0.0})";
    }
}
