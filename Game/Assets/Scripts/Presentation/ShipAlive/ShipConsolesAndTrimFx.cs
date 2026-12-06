using System.Collections.Generic;
using UnityEngine;

namespace PlanetDiscover.Presentation.ShipAlive
{
    /// <summary>
    /// "UI/UX viva" espalhada pela nave: telas holográficas de console com dados rolando (leme da Ponte e painel de
    /// saída do reator), anéis de piso com cometas de luz em volta da mesa do mapa e indicadores pequenos piscando
    /// (MaterialPropertyBlock na emissão dos próprios materiais do modelo, sem alterar os assets).
    /// </summary>
    public sealed class ShipConsolesAndTrimFx
    {
        private readonly GameObject _root;
        private readonly List<(Renderer r, int idx, Color baseEmission, float phase, bool blink)> _indicators = new List<(Renderer, int, Color, float, bool)>();
        private readonly MaterialPropertyBlock _mpb = new MaterialPropertyBlock();
        private readonly List<Transform> _screens = new List<Transform>();
        private readonly List<Vector3> _screenBase = new List<Vector3>();
        private float _lastIndicatorTick = -99f;

        public GameObject Root => _root;
        public int IndicatorCount => _indicators.Count + _leds.Count;
        public int LedCount => _leds.Count;
        private readonly List<(Renderer r, float phase, bool blink)> _leds = new List<(Renderer, float, bool)>();
        public int ScreenCount => _screens.Count;

        public const int MaxIndicators = 72;

        public ShipConsolesAndTrimFx(Transform parent, GameObject[] rooms, ShipAliveTier tier)
        {
            _root = new GameObject("ShipAlive_ConsolesAndTrim");
            _root.transform.SetParent(parent, false);
            var t = _root.transform;
            Color cyan = new Color(0.22f, 1.25f, 1.9f, 1f);
            Color gold = new Color(2.3f, 1.5f, 0.45f, 1f);

            // Telas do leme (Deck 1): arco de 3 painéis sobre a mesa de comando, virados para a cadeira do piloto
            Vector3 helm = new Vector3(-29.55f, 1.62f, -1.45f);
            Vector3 facing = new Vector3(-0.72f, 0f, 0.69f).normalized; // da mesa para a cadeira / sala
            Vector3 side = Vector3.Cross(Vector3.up, facing).normalized;
            for (int i = -1; i <= 1; i++)
            {
                var mat = ShipAliveKit.DataScreen("Helm_DataScreen_" + (i + 1), cyan, gold, 1.7f + i * 3.1f);
                mat.SetFloat("_Alpha", 0.85f);
                Vector3 pos = helm + side * (i * 0.62f) - facing * (Mathf.Abs(i) * 0.12f) + Vector3.up * (i == 0 ? 0.06f : 0f);
                var rot = Quaternion.LookRotation(-facing, Vector3.up) * Quaternion.Euler(-12f, i * -24f, 0f);
                AddScreen("Helm_DataScreen_" + (i + 1), t, pos, rot, 0.58f, 0.36f, mat);
                AddLedRow("Helm_Leds_" + (i + 1), t, pos + rot * new Vector3(0f, 0.225f, 0f), rot, 7, 0.07f, (i + 2) * 17);
            }
            // Painel de saída do reator (Deck 2), na frente da turbina esquerda da tela
            var rmat = ShipAliveKit.DataScreen("Reactor_OutputScreen", cyan, gold, 9.3f);
            rmat.SetFloat("_Cols", 10f); rmat.SetFloat("_Rows", 12f);
            // painel holográfico flutuando ao lado do reator, acima da cabeça da tripulação, virado para o corredor
            var rpos = new Vector3(1.85f, 2.30f, 2.35f);
            var rrot = Quaternion.Euler(0f, 200f, 0f) * Quaternion.Euler(-6f, 0f, 0f);
            AddScreen("Reactor_OutputScreen", t, rpos, rrot, 0.80f, 0.46f, rmat);
            AddLedRow("Reactor_Leds", t, rpos + rrot * new Vector3(0f, -0.28f, 0f), rrot, 10, 0.07f, 91);

            // Anéis do piso em volta da mesa do mapa estelar (Deck 1), coincidindo com os aros dourados do modelo
            var ringMat = ShipAliveKit.Energy("Bridge_FloorRings", new Color(0.15f, 0.85f, 1.5f, 1f), gold, 2f, speed: 0.12f, sharp: 2.5f, baseLevel: 0.22f, alpha: 0.85f);
            ringMat.SetVector("_Rings", new Vector4(0.57f, 0.633f, 0.93f, 0f));
            ringMat.SetFloat("_RingWidth", 0.006f);
            ringMat.SetFloat("_Comets", 2f);
            ShipAliveKit.MeshObject("Bridge_FloorRings", t, ShipAliveKit.FlatQuad(6.4f, 6.4f, "BridgeFloorRings"), ringMat, new Vector3(-32.86f, 0.217f, 1.48f));

            if (rooms != null)
                foreach (var room in rooms) CollectIndicators(room);
        }

        private Material _ledCyan, _ledGold, _ledRed;

        /// <summary>Fileira de LEDs procedurais (pontos aditivos) sob uma tela: piscam/pulsam fora de fase.</summary>
        private void AddLedRow(string name, Transform parent, Vector3 center, Quaternion rot, int count, float spacing, int seed)
        {
            if (_ledCyan == null)
            {
                _ledCyan = ShipAliveKit.Energy("Led_Cyan", new Color(0.3f, 1.6f, 2.6f, 1f), new Color(1.8f, 2.8f, 3.2f, 1f), 1f, alpha: 1f);
                _ledGold = ShipAliveKit.Energy("Led_Gold", new Color(2.6f, 1.7f, 0.5f, 1f), new Color(3f, 2.6f, 1.6f, 1f), 1f, alpha: 1f);
                _ledRed = ShipAliveKit.Energy("Led_Red", new Color(2.6f, 0.45f, 0.35f, 1f), new Color(3f, 1.4f, 1.2f, 1f), 1f, alpha: 1f);
            }
            var rng = new System.Random(seed);
            var quad = ShipAliveKit.UprightQuad(0.05f, 0.05f, name + "_Dot");
            for (int k = 0; k < count; k++)
            {
                double roll = rng.NextDouble();
                var mat = roll < 0.12 ? _ledRed : roll < 0.35 ? _ledGold : _ledCyan;
                Vector3 p = center + rot * new Vector3((k - (count - 1) * 0.5f) * spacing, 0f, -0.004f);
                var go = ShipAliveKit.MeshObject(name + "_" + k, parent, quad, mat, p);
                go.transform.rotation = rot;
                _leds.Add((go.GetComponent<Renderer>(), (float)rng.NextDouble() * 10f, rng.NextDouble() < 0.4));
            }
        }

        private void AddScreen(string name, Transform parent, Vector3 pos, Quaternion rot, float w, float h, Material mat)
        {
            var go = ShipAliveKit.MeshObject(name, parent, ShipAliveKit.UprightQuad(w, h, name + "_Quad"), mat, pos);
            go.transform.rotation = rot;
            _screens.Add(go.transform);
            _screenBase.Add(pos);
        }

        /// <summary>Critério puro (testável) de indicador: emissivo, pequeno e não é o cristal do reator.</summary>
        public static bool IsIndicatorCandidate(Vector3 boundsSize, bool emissive, float emissionMax, string materialName)
        {
            if (!emissive || emissionMax < 0.02f) return false;
            if (!string.IsNullOrEmpty(materialName) && (materialName.EndsWith("_mat_29") || materialName.EndsWith("_mat_30") || materialName.EndsWith("_mat_31")) && materialName.Contains("deck2"))
                return false;
            float maxDim = Mathf.Max(boundsSize.x, Mathf.Max(boundsSize.y, boundsSize.z));
            return maxDim > 0.01f && maxDim < 1.6f;
        }

        private void CollectIndicators(GameObject room)
        {
            if (room == null) return;
            var rng = new System.Random(room.name.Length * 131 + 7);
            foreach (var r in room.GetComponentsInChildren<Renderer>(true))
            {
                if (_indicators.Count >= MaxIndicators) return;
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    if (m == null || !m.HasProperty("_EmissionColor")) continue;
                    Color e = m.GetColor("_EmissionColor");
                    if (!IsIndicatorCandidate(r.bounds.size, m.IsKeywordEnabled("_EMISSION"), e.maxColorComponent, m.name)) continue;
                    _indicators.Add((r, i, e, (float)rng.NextDouble() * 10f, rng.NextDouble() < 0.3));
                    if (_indicators.Count >= MaxIndicators) return;
                }
            }
        }

        public static float IndicatorLevel(float t, float phase, bool blink)
        {
            if (blink)
            {
                float c = Mathf.Repeat(t * 0.8f + phase, 1f);
                return c < 0.12f ? 2.4f : 0.55f;
            }
            return 0.75f + 0.45f * Mathf.Sin(t * 1.7f + phase);
        }

        public void Tick(float t)
        {
            if (_root == null) return;
            for (int i = 0; i < _screens.Count; i++)
            {
                if (_screens[i] == null) continue;
                _screens[i].position = _screenBase[i] + Vector3.up * (0.012f * Mathf.Sin(t * 1.3f + i));
            }
            // indicadores a ~20 Hz (barato, sem alocação)
            if (t - _lastIndicatorTick < 0.05f && t >= _lastIndicatorTick) return;
            _lastIndicatorTick = t;
            for (int i = 0; i < _leds.Count; i++)
            {
                var l = _leds[i];
                if (l.r == null) continue;
                l.r.GetPropertyBlock(_mpb);
                _mpb.SetFloat("_Alpha", Mathf.Clamp(IndicatorLevel(t, l.phase, l.blink) * 0.55f, 0.08f, 1.6f));
                l.r.SetPropertyBlock(_mpb);
            }
            for (int i = 0; i < _indicators.Count; i++)
            {
                var it = _indicators[i];
                if (it.r == null || !it.r.isVisible && Application.isPlaying) continue;
                it.r.GetPropertyBlock(_mpb, it.idx);
                _mpb.SetColor("_EmissionColor", it.baseEmission * IndicatorLevel(t, it.phase, it.blink));
                it.r.SetPropertyBlock(_mpb, it.idx);
            }
        }
    }
}
