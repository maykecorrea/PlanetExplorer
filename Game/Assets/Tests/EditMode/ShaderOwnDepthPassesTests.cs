using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Mesmo bug do chão roxo (feat/knight-intro-cutscene 8b0cd18): passes ShadowCaster/DepthOnly/DepthNormals vindos do
    /// URP/Lit (por UsePass ou pelo FallBack) usam outro layout de UnityPerMaterial, quebram o SRP Batcher e o 1º desenho
    /// lê constantes erradas. Todo shader nosso opaco tem os 3 passes próprios e um único CBUFFER igual em todos os passes.
    /// </summary>
    public class ShaderOwnDepthPassesTests
    {
        private static readonly (string shader, string forwardPass)[] Shaders =
        {
            ("PlanetDiscover/KharDun/GroundBiomeBlend", "ForwardLit"),
            ("PlanetDiscover/KharDun/DryEarth", "ForwardLit"),
            ("PlanetDiscover/KharDun/Magma", "ForwardLit"),
            ("PlanetDiscover/KharDun/CaveWallRim", "ForwardLit"),
            ("PlanetDiscover/KharDun/CrystalFaceted", "ForwardLit"),
            ("PlanetDiscover/Environment/RealisticPlanet", "PD_RealisticPlanet_Forward"),
        };

        [Test]
        public void OpaqueShaders_HaveOwnDepthPasses_CompileClean()
        {
            foreach (var (name, forward) in Shaders)
            {
                var sh = Shader.Find(name);
                Assert.IsNotNull(sh, name);
                Assert.IsTrue(sh.isSupported, name + " suportado");
                Assert.AreEqual(0, UnityEditor.ShaderUtil.GetShaderMessageCount(sh), name + " sem erros/avisos de compilação");
                var m = new Material(sh);
                try
                {
                    foreach (var pass in new[] { forward, "ShadowCaster", "DepthOnly", "DepthNormals" })
                        Assert.GreaterOrEqual(m.FindPass(pass), 0, name + " tem o pass " + pass);
                }
                finally { Object.DestroyImmediate(m); }
            }
        }

        [Test]
        public void OpaqueShaders_NoUsePass_SingleUnityPerMaterialLayout()
        {
            foreach (var (name, _) in Shaders)
            {
                var sh = Shader.Find(name);
                Assert.IsNotNull(sh, name);
                string src = File.ReadAllText(UnityEditor.AssetDatabase.GetAssetPath(sh));
                string code = Regex.Replace(src, @"//[^\n]*", "");
                Assert.IsFalse(Regex.IsMatch(code, @"^\s*UsePass", RegexOptions.Multiline), name + ": nada de UsePass");
                var blocks = Regex.Matches(code, @"CBUFFER_START\(UnityPerMaterial\)(.*?)CBUFFER_END", RegexOptions.Singleline)
                    .Cast<Match>().Select(b => Regex.Replace(b.Groups[1].Value, @"\s+", " ").Trim()).ToArray();
                Assert.AreEqual(1, blocks.Length, name + ": um UnityPerMaterial só (no HLSLINCLUDE, visto por todos os passes)");
                Assert.IsTrue(Regex.IsMatch(code, @"HLSLINCLUDE.*?CBUFFER_START\(UnityPerMaterial\).*?ENDHLSL", RegexOptions.Singleline),
                    name + ": UnityPerMaterial no HLSLINCLUDE do SubShader");
            }
        }
    }
}
