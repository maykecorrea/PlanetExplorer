using System.Collections.Generic;
using UnityEngine;

namespace PlanetDiscover.Presentation.Dream
{
    /// <summary>Materiais do sonho (shaders próprios em Resources/Shaders/Dream). Todos respondem a <see cref="SetNightmare"/>.</summary>
    public static class DreamMaterials
    {
        private static readonly List<Material> Created = new List<Material>();

        // Shaders: carregados por Resources.LoadAsync dentro do build orçado (LoadShaders). O caminho síncrono
        // (Resources.Load/Shader.Find) só roda em EditMode/capturas ou se algo pedir antes do carregamento terminar.
        private static readonly Dictionary<string, Shader> Cache = new Dictionary<string, Shader>();
        private static readonly string[][] Paths =
        {
            new[] { "Shaders/Dream/PD_DreamIridescent", "PlanetDiscover/Dream/Iridescent" },
            new[] { "Shaders/Dream/PD_DreamVeil", "PlanetDiscover/Dream/Veil" },
            new[] { "Shaders/Dream/PD_DreamMote", "PlanetDiscover/Dream/Mote" },
            new[] { "Shaders/Dream/PD_DreamSky", "PlanetDiscover/Dream/Sky" },
            new[] { "Shaders/Dream/PD_DreamFogLayer", "PlanetDiscover/Dream/FogLayer" },
            new[] { "Shaders/Dream/PD_DreamLightShaft", "PlanetDiscover/Dream/LightShaft" },
        };
        public static int SyncShaderLoads { get; private set; }

        public static System.Collections.IEnumerator LoadShaders()
        {
            foreach (var p in Paths)
            {
                if (Cache.TryGetValue(p[0], out var have) && have != null) continue;
                if (DreamBudget.Synchronous) { Load(p[0], p[1]); continue; }
                var rq = Resources.LoadAsync<Shader>(p[0]);
                while (!rq.isDone) yield return null;
                if (rq.asset is Shader sh) Cache[p[0]] = sh;
                if (DreamBudget.Over) yield return null;
            }
        }

        private static Shader Load(string res, string find)
        {
            if (Cache.TryGetValue(res, out var c) && c != null) return c;
            SyncShaderLoads++;
            var sh = Resources.Load<Shader>(res);
            if (sh == null) sh = Shader.Find(find);
            if (sh == null) sh = Shader.Find("Universal Render Pipeline/Unlit");
            Cache[res] = sh;
            return sh;
        }

        public static Shader IridescentShader => Load(Paths[0][0], Paths[0][1]);
        public static Shader VeilShader => Load(Paths[1][0], Paths[1][1]);
        public static Shader MoteShader => Load(Paths[2][0], Paths[2][1]);
        public static Shader SkyShader => Load(Paths[3][0], Paths[3][1]);
        public static Shader FogLayerShader => Load(Paths[4][0], Paths[4][1]);
        public static Shader LightShaftShader => Load(Paths[5][0], Paths[5][1]);

        /// <summary>Cor do rim de aresta (acento da paleta) aplicada a todas as superfícies criadas em seguida.</summary>
        public static Color EdgeColor = new Color(1.4f, 1.1f, 0.6f);
        public static float EdgeGlow = 1f;

        public static Material FogLayer(string name, Color color, float density, float scale, Vector2 wind, float radius)
        {
            var m = new Material(FogLayerShader) { name = "DreamFog_" + name };
            m.SetColor("_Color", color); m.SetFloat("_Density", density); m.SetFloat("_Scale", scale);
            m.SetVector("_Scroll", new Vector4(wind.x, wind.y, 0, 0)); m.SetFloat("_Radius", radius);
            Created.Add(m);
            return m;
        }

        public static Material LightShaft(string name, Color color, float intensity)
        {
            var m = new Material(LightShaftShader) { name = "DreamShaft_" + name };
            m.SetColor("_Color", color); m.SetFloat("_Intensity", intensity);
            Created.Add(m);
            return m;
        }

        public static Material Surface(string name, Color baseColor, Color topTint, Color vein, float veinAmount, float irid = 0.8f, float smooth = 0.45f, float veinScale = 0.12f)
        {
            var m = new Material(IridescentShader) { name = "Dream_" + name };
            m.SetColor("_BaseColor", baseColor); m.SetColor("_TopTint", topTint);
            m.SetColor("_VeinColor", vein); m.SetFloat("_VeinAmount", veinAmount);
            m.SetFloat("_Iridescence", irid); m.SetFloat("_Smoothness", smooth); m.SetFloat("_VeinScale", veinScale);
            m.SetVector("_HeightRange", new Vector4(-20f, 40f, 0, 0));
            m.SetColor("_EdgeColor", EdgeColor); m.SetFloat("_EdgeGlow", EdgeGlow);
            m.enableInstancing = true;
            Created.Add(m);
            return m;
        }

        public static Material Veil(string name, Color color, Color rim, float alpha, float swirl = 0f, float scroll = 0.25f)
        {
            var m = new Material(VeilShader) { name = "DreamVeil_" + name };
            m.SetColor("_Color", color); m.SetColor("_RimColor", rim);
            m.SetFloat("_Alpha", alpha); m.SetFloat("_Swirl", swirl); m.SetFloat("_Scroll", scroll); m.SetFloat("_Reveal", 1f);
            Created.Add(m);
            return m;
        }

        public static Material Mote(string name, Color color, float softness = 2.2f)
        {
            var m = new Material(MoteShader) { name = "DreamMote_" + name };
            m.SetColor("_Color", color); m.SetFloat("_Softness", softness);
            Created.Add(m);
            return m;
        }

        public static Material Sky()
        {
            var m = new Material(SkyShader) { name = "DreamSky" };
            Created.Add(m);
            return m;
        }

        /// <summary>Pesadelo: escurece superfícies e avermelha as veias de todos os materiais do sonho.</summary>
        public static void SetNightmare(float k)
        {
            for (int i = Created.Count - 1; i >= 0; i--)
            {
                var m = Created[i];
                if (m == null) { Created.RemoveAt(i); continue; }
                if (m.HasProperty("_Nightmare")) m.SetFloat("_Nightmare", k);
            }
        }

        public static void ReleaseAll()
        {
            foreach (var m in Created) if (m != null) DreamWorldBuilder.Kill(m);
            Created.Clear();
        }
    }
}
