using System.Collections.Generic;
using UnityEngine;

namespace PlanetDiscover.Presentation.Dream
{
    /// <summary>Materiais do sonho (shaders próprios em Resources/Shaders/Dream). Todos respondem a <see cref="SetNightmare"/>.</summary>
    public static class DreamMaterials
    {
        private static readonly List<Material> Created = new List<Material>();

        private static Shader Load(string res, string find)
        {
            var sh = Resources.Load<Shader>(res);
            if (sh == null) sh = Shader.Find(find);
            if (sh == null) sh = Shader.Find("Universal Render Pipeline/Unlit");
            return sh;
        }

        public static Shader IridescentShader => Load("Shaders/Dream/PD_DreamIridescent", "PlanetDiscover/Dream/Iridescent");
        public static Shader VeilShader => Load("Shaders/Dream/PD_DreamVeil", "PlanetDiscover/Dream/Veil");
        public static Shader MoteShader => Load("Shaders/Dream/PD_DreamMote", "PlanetDiscover/Dream/Mote");
        public static Shader SkyShader => Load("Shaders/Dream/PD_DreamSky", "PlanetDiscover/Dream/Sky");

        public static Material Surface(string name, Color baseColor, Color topTint, Color vein, float veinAmount, float irid = 0.8f, float smooth = 0.45f, float veinScale = 0.12f)
        {
            var m = new Material(IridescentShader) { name = "Dream_" + name };
            m.SetColor("_BaseColor", baseColor); m.SetColor("_TopTint", topTint);
            m.SetColor("_VeinColor", vein); m.SetFloat("_VeinAmount", veinAmount);
            m.SetFloat("_Iridescence", irid); m.SetFloat("_Smoothness", smooth); m.SetFloat("_VeinScale", veinScale);
            m.SetVector("_HeightRange", new Vector4(-20f, 40f, 0, 0));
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
