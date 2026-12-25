using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Video;

namespace PlanetDiscover.Presentation.ShipAlive
{
    /// <summary>
    /// Fundo espacial animado em vídeo nas janelas da Ponte de Comando da Nave-Mãe (Deck 1):
    /// substitui o vidro da janela panorâmica (mat_01, preservando a moldura dourada) e das vigias laterais (mat_36)
    /// por um VideoPlayer em loop contínuo silencioso (StreamingAssets/Videos/mothership_bridge_space_bg.mp4, com
    /// retry automático de URL/caminho e fallback para loading_cosmic_map.mp4) projetado em espaço de mundo sem esticar,
    /// com parallax de profundidade, estrelas vivas e reflexo fresnel de vidro.
    /// </summary>
    public sealed class BridgeSpaceWindowVideoFx
    {
        public const string DefaultVideoRelativePath = "Videos/mothership_bridge_space_bg.mp4";
        public const string FallbackVideoRelativePath = "Videos/Loading/loading_cosmic_map.mp4";
        public const int VideoWidth = 1280;
        public const int VideoHeight = 720;
        public const float DefaultVideoAspect = 16f / 9f;

        private static readonly int VideoTexId = Shader.PropertyToID("_VideoTex");
        private static readonly int FallbackTexId = Shader.PropertyToID("_FallbackTex");
        private static readonly int VideoBlendId = Shader.PropertyToID("_VideoBlend");
        private static readonly int OriginId = Shader.PropertyToID("_Origin");
        private static readonly int RightId = Shader.PropertyToID("_Right");
        private static readonly int UpId = Shader.PropertyToID("_Up");
        private static readonly int BrightnessId = Shader.PropertyToID("_Brightness");
        private static readonly int ParallaxId = Shader.PropertyToID("_Parallax");
        private static readonly int PreserveGoldTrimId = Shader.PropertyToID("_PreserveGoldTrim");

        private readonly GameObject _root;
        private readonly List<(Renderer r, Material[] original)> _swapped = new List<(Renderer, Material[])>();
        private readonly List<Material> _windowMaterials = new List<Material>();
        private readonly List<string> _candidateUrls = new List<string>(4);
        private int _candidateIndex;
        private RenderTexture _rt;
        private VideoPlayer _player;
        private bool _prepared;
        private bool _failed;
        private bool _wantPlaying;
        private float _blend;

        public GameObject Root => _root;
        public int WindowSlotCount => _windowMaterials.Count;
        public bool HasVideoPlayer => _player != null;
        public bool IsPlaying => _player != null && _player.isPlaying;
        public float VideoBlend => _blend;
        public string ActiveVideoUrl => _player != null ? _player.url : "";
        public string Diagnostics { get; private set; } = "";

        /// <summary>Identifica os materiais das janelas espaciais do Deck 1 (panorâmica mat_01 e vigias mat_36).</summary>
        public static bool IsSpaceWindowMaterialName(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            string clean = name.EndsWith(" (Instance)", StringComparison.Ordinal)
                ? name.Substring(0, name.Length - " (Instance)".Length)
                : name;
            return clean.IndexOf("deck1", StringComparison.OrdinalIgnoreCase) >= 0 &&
                   (clean.EndsWith("_mat_01", StringComparison.OrdinalIgnoreCase) ||
                    clean.EndsWith("_mat_36", StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// Monta a fila ordenada de URLs candidatas para o vídeo do cosmos (URI padrão → caminho bruto Windows → fallback cósmico),
        /// eliminando falhas silenciosas por espaços/acentos no diretório de instalação.
        /// </summary>
        public static List<string> ResolveVideoCandidates(string streamingAssetsRoot, string primaryRelativePath = DefaultVideoRelativePath)
        {
            var list = new List<string>(4);
            if (string.IsNullOrEmpty(streamingAssetsRoot)) return list;

            void TryAdd(string rel)
            {
                if (string.IsNullOrWhiteSpace(rel)) return;
                string full = Path.Combine(streamingAssetsRoot, rel);
                if (!File.Exists(full)) return;
                try
                {
                    string uri = new Uri(full).AbsoluteUri;
                    if (!list.Contains(uri)) list.Add(uri);
                }
                catch (Exception) { /* segue para o caminho bruto */ }
                if (!list.Contains(full)) list.Add(full);
            }

            TryAdd(string.IsNullOrWhiteSpace(primaryRelativePath) ? DefaultVideoRelativePath : primaryRelativePath);
            if (!string.Equals(primaryRelativePath, FallbackVideoRelativePath, StringComparison.OrdinalIgnoreCase))
                TryAdd(FallbackVideoRelativePath);
            return list;
        }

        /// <summary>
        /// Calcula a base planar em espaço de mundo (centro + eixos escalados) a partir dos pontos da janela
        /// e da posição da câmera da Ponte, preservando a proporção do vídeo (cover-fit) sem inversão.
        /// Pura e testável.
        /// </summary>
        public static void ComputeWindowProjectionBasis(
            IList<Vector3> worldPoints,
            Vector3 cameraPos,
            float videoAspect,
            out Vector3 origin,
            out Vector3 rightAxisScaled,
            out Vector3 upAxisScaled)
        {
            if (worldPoints == null || worldPoints.Count == 0)
            {
                origin = new Vector3(-29.19f, 2.31f, -1.72f);
                rightAxisScaled = new Vector3(-0.22f, 0f, 0f);
                upAxisScaled = new Vector3(0f, 0.40f, 0f);
                return;
            }

            Vector3 center = Vector3.zero;
            for (int i = 0; i < worldPoints.Count; i++)
                center += worldPoints[i];
            center /= worldPoints.Count;

            Vector3 toWindow = center - cameraPos;
            toWindow.y = 0f;
            if (toWindow.sqrMagnitude < 1e-4f) toWindow = Vector3.back;
            toWindow.Normalize();

            // Em coordenadas left-handed da Unity: Cross(Up, Forward) aponta para a DIREITA da câmera.
            Vector3 rightDir = Vector3.Cross(Vector3.up, toWindow);
            if (rightDir.sqrMagnitude < 1e-4f) rightDir = Vector3.left;
            rightDir.Normalize();

            float minU = float.PositiveInfinity, maxU = float.NegativeInfinity;
            float minV = float.PositiveInfinity, maxV = float.NegativeInfinity;
            for (int i = 0; i < worldPoints.Count; i++)
            {
                Vector3 d = worldPoints[i] - center;
                float u = Vector3.Dot(d, rightDir);
                float v = d.y;
                if (u < minU) minU = u;
                if (u > maxU) maxU = u;
                if (v < minV) minV = v;
                if (v > maxV) maxV = v;
            }

            float midU = 0.5f * (minU + maxU);
            float midV = 0.5f * (minV + maxV);
            origin = center + rightDir * midU + Vector3.up * midV;

            float halfW = Mathf.Max(0.25f, 0.5f * (maxU - minU));
            float halfH = Mathf.Max(0.25f, 0.5f * (maxV - minV));
            float aspect = videoAspect > 0.1f ? videoAspect : DefaultVideoAspect;
            float winAspect = halfW / halfH;

            float scaleW = halfW;
            float scaleH = halfH;
            if (winAspect > aspect)
                scaleH = halfW / aspect;
            else
                scaleW = halfH * aspect;

            // Pequeno respiro (~4%) para acomodar o parallax sem encostar nas bordas do vídeo
            scaleW *= 1.04f;
            scaleH *= 1.04f;

            rightAxisScaled = rightDir / Mathf.Max(0.05f, scaleW);
            upAxisScaled = Vector3.up / Mathf.Max(0.05f, scaleH);
        }

        public BridgeSpaceWindowVideoFx(Transform parent, GameObject deck1Room, Vector3 bridgeCameraPos, string videoRelativePath = DefaultVideoRelativePath)
        {
            _root = new GameObject("ShipAlive_BridgeSpaceWindowVideo");
            _root.transform.SetParent(parent, false);

            if (deck1Room == null)
            {
                Diagnostics = "room1=null";
                return;
            }

            Shader shader = ShipAliveKit.LoadShader(ShipAliveKit.SpaceWindowShaderPath, "PlanetDiscover/ShipAlive/SpaceWindow");
            if (shader == null)
            {
                Diagnostics = "shader=null";
                return;
            }

            _candidateUrls.AddRange(ResolveVideoCandidates(Application.streamingAssetsPath, videoRelativePath));
            bool videoExists = _candidateUrls.Count > 0;

            if (Application.isPlaying && videoExists)
            {
                _rt = new RenderTexture(VideoWidth, VideoHeight, 0, RenderTextureFormat.ARGB32)
                {
                    name = "BridgeSpaceWindowVideoRT",
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear
                };
                _rt.Create();

                _player = _root.AddComponent<VideoPlayer>();
                _player.playOnAwake = false;
                _player.isLooping = true;
                _player.playbackSpeed = 0.85f;
                _player.skipOnDrop = true;
                _player.waitForFirstFrame = false;
                _player.audioOutputMode = VideoAudioOutputMode.None;
                _player.timeUpdateMode = VideoTimeUpdateMode.UnscaledGameTime;
                _player.renderMode = VideoRenderMode.RenderTexture;
                _player.aspectRatio = VideoAspectRatio.Stretch;
                _player.targetTexture = _rt;
                _player.source = VideoSource.Url;

                _player.errorReceived += OnVideoError;
                _player.prepareCompleted += OnVideoPrepared;
                _player.loopPointReached += OnVideoLoopReached;

                _candidateIndex = 0;
                StartCandidate(_candidateIndex);
            }

            int mainSlots = 0;
            int portholeSlots = 0;
            foreach (var r in deck1Room.GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer || r is LineRenderer) continue;
                var orig = r.sharedMaterials;
                if (orig == null || orig.Length == 0) continue;

                bool changed = false;
                var next = new Material[orig.Length];
                Array.Copy(orig, next, orig.Length);

                for (int i = 0; i < orig.Length; i++)
                {
                    var m = orig[i];
                    if (m == null || !IsSpaceWindowMaterialName(m.name)) continue;

                    bool isPanoramic = m.name.IndexOf("_mat_01", StringComparison.OrdinalIgnoreCase) >= 0;
                    var pts = ExtractSubmeshWorldPoints(r, i);
                    ComputeWindowProjectionBasis(pts, bridgeCameraPos, DefaultVideoAspect, out Vector3 origin, out Vector3 rightScaled, out Vector3 upScaled);

                    var wmat = new Material(shader) { name = m.name + "_SpaceVideo" };
                    Texture fallbackTex = null;
                    if (m.HasProperty("_BaseMap")) fallbackTex = m.GetTexture("_BaseMap");
                    if (fallbackTex == null && m.HasProperty("_MainTex")) fallbackTex = m.GetTexture("_MainTex");
                    if (fallbackTex != null) wmat.SetTexture(FallbackTexId, fallbackTex);
                    if (_rt != null) wmat.SetTexture(VideoTexId, _rt);
                    wmat.SetFloat(VideoBlendId, 0f);
                    wmat.SetVector(OriginId, new Vector4(origin.x, origin.y, origin.z, 0f));
                    wmat.SetVector(RightId, new Vector4(rightScaled.x, rightScaled.y, rightScaled.z, 0f));
                    wmat.SetVector(UpId, new Vector4(upScaled.x, upScaled.y, upScaled.z, 0f));
                    wmat.SetFloat(BrightnessId, isPanoramic ? 1.30f : 1.16f);
                    wmat.SetFloat(ParallaxId, isPanoramic ? 0.048f : 0.028f);
                    wmat.SetFloat(PreserveGoldTrimId, isPanoramic ? 1f : 0f);

                    next[i] = wmat;
                    _windowMaterials.Add(wmat);
                    changed = true;
                    if (isPanoramic) mainSlots++; else portholeSlots++;
                }

                if (changed)
                {
                    _swapped.Add((r, orig));
                    r.sharedMaterials = next;
                }
            }

            Diagnostics = $"windows={_windowMaterials.Count} (main={mainSlots}, portholes={portholeSlots}) candidates={_candidateUrls.Count}";
        }

        private void StartCandidate(int index)
        {
            if (_player == null || index < 0 || index >= _candidateUrls.Count)
            {
                _failed = true;
                return;
            }
            _prepared = false;
            _failed = false;
            _player.Stop();
            _player.url = _candidateUrls[index];
            _player.Prepare();
        }

        private void OnVideoError(VideoPlayer vp, string msg)
        {
            Debug.LogWarning($"[ShipAlive] BridgeSpaceWindowVideo erro (candidato {_candidateIndex + 1}/{_candidateUrls.Count}): {msg}");
            _candidateIndex++;
            if (_candidateIndex < _candidateUrls.Count)
                StartCandidate(_candidateIndex);
            else
                _failed = true;
        }

        private void OnVideoPrepared(VideoPlayer vp)
        {
            _prepared = true;
            if (_rt != null && !_rt.IsCreated())
                _rt.Create();
            if (_wantPlaying && !_failed && vp != null)
                vp.Play();
        }

        private void OnVideoLoopReached(VideoPlayer vp)
        {
            // Salvaguarda explícita para loop infinito contínuo em qualquer driver Media Foundation
            if (_wantPlaying && !_failed && vp != null && !vp.isPlaying)
                vp.Play();
        }

        private static List<Vector3> ExtractSubmeshWorldPoints(Renderer r, int submeshIndex)
        {
            var pts = new List<Vector3>(32);
            var mf = r.GetComponent<MeshFilter>();
            Mesh mesh = mf != null ? mf.sharedMesh : null;
            Matrix4x4 l2w = r.transform.localToWorldMatrix;

            if (mesh != null && mesh.isReadable && submeshIndex >= 0 && submeshIndex < mesh.subMeshCount)
            {
                var tris = mesh.GetTriangles(submeshIndex);
                var verts = mesh.vertices;
                if (tris != null && tris.Length > 0 && verts != null && verts.Length > 0)
                {
                    int step = Math.Max(1, tris.Length / 192);
                    for (int k = 0; k < tris.Length; k += step)
                    {
                        int vi = tris[k];
                        if (vi >= 0 && vi < verts.Length)
                            pts.Add(l2w.MultiplyPoint3x4(verts[vi]));
                    }
                    if (pts.Count >= 4) return pts;
                }
            }

            if (mesh != null)
            {
                Bounds lb = mesh.bounds;
                Vector3 c = lb.center;
                Vector3 e = lb.extents;
                for (int sx = -1; sx <= 1; sx += 2)
                    for (int sy = -1; sy <= 1; sy += 2)
                        for (int sz = -1; sz <= 1; sz += 2)
                            pts.Add(l2w.MultiplyPoint3x4(new Vector3(c.x + e.x * sx, c.y + e.y * sy, c.z + e.z * sz)));
                return pts;
            }

            Bounds wb = r.bounds;
            Vector3 wc = wb.center;
            Vector3 we = wb.extents;
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sy = -1; sy <= 1; sy += 2)
                    for (int sz = -1; sz <= 1; sz += 2)
                        pts.Add(new Vector3(wc.x + we.x * sx, wc.y + we.y * sy, wc.z + we.z * sz));
            return pts;
        }

        public void Tick(float dt, bool onDeck1)
        {
            _wantPlaying = onDeck1;
            if (_player == null || _failed) return;

            if (onDeck1)
            {
                if (_rt != null && !_rt.IsCreated())
                    _rt.Create();

                bool ready = _prepared || _player.isPrepared;
                if (ready && !_player.isPlaying)
                    _player.Play();

                bool hasFrame = _player.isPlaying && (_player.frame >= 0 || _player.time > 0.01 || _player.texture != null);
                if (hasFrame && _blend < 1f)
                {
                    _blend = Mathf.MoveTowards(_blend, 1f, Mathf.Max(0.016f, dt) * 3.0f);
                    for (int i = 0; i < _windowMaterials.Count; i++)
                    {
                        var m = _windowMaterials[i];
                        if (m != null) m.SetFloat(VideoBlendId, _blend);
                    }
                }
            }
            else if (_player.isPlaying)
            {
                _player.Pause();
            }
        }

        public void Dispose()
        {
            if (_player != null)
            {
                _player.errorReceived -= OnVideoError;
                _player.prepareCompleted -= OnVideoPrepared;
                _player.loopPointReached -= OnVideoLoopReached;
                _player.Stop();
                _player.targetTexture = null;
                ShipAliveKit.SafeDestroy(_player);
                _player = null;
            }
            if (_rt != null)
            {
                _rt.Release();
                ShipAliveKit.SafeDestroy(_rt);
                _rt = null;
            }
            for (int i = 0; i < _swapped.Count; i++)
            {
                var (r, orig) = _swapped[i];
                if (r != null) r.sharedMaterials = orig;
            }
            _swapped.Clear();
            for (int i = 0; i < _windowMaterials.Count; i++)
                ShipAliveKit.SafeDestroy(_windowMaterials[i]);
            _windowMaterials.Clear();
            if (_root != null)
                ShipAliveKit.SafeDestroy(_root);
        }
    }
}
