using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Guarda Core EditMode (puro C# / System.IO + NUnit, sem UnityEngine) para integridade de malhas e metas FBX:
    /// 1. Proibe meshCompression &gt; 0 em Game/Assets/Resources/Models/ (0 excecoes).
    /// 2. Garante 0 GUIDs duplicados ou invalidos nos .fbx.meta de Game/Assets/Resources/Models/.
    /// 3. Impede que scripts Blender e importers Editor reintroduzam meshCompression != Off.
    /// 4. Garante a presenca e contrato basico de BlenderSource/Scripts/weld_first_decimate_clean.py.
    /// </summary>
    public sealed class MeshIntegrityGuardTests
    {
        private static readonly Regex ReGuid = new Regex(@"^guid:\s*([0-9a-f]{32})\s*$", RegexOptions.Multiline);
        private static readonly Regex ReMetaMeshCompression = new Regex(@"^\s*meshCompression:\s*([1-9][0-9]*)\s*$", RegexOptions.Multiline);
        private static readonly Regex ReCsNonOffCompression = new Regex(@"ModelImporterMeshCompression\.(?!Off\b)([A-Za-z0-9_]+)");
        private static readonly Regex RePyCompressedMeta = new Regex(@"meshCompression:\s*([1-9][0-9]*)");
        private static readonly Regex ReWinAbsLiteral = new Regex(@"[A-Za-z]:\\\\?Users|[A-Za-z]:\\\\?Projects|D:\\\\");

        private static string ResolveGameAssetsDir()
        {
            string[] candidates =
            {
                Path.Combine("Game", "Assets"),
                "Assets",
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "..", "Game", "Assets"),
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "..", "..", "Game", "Assets"),
            };
            for (int i = 0; i < candidates.Length; i++)
            {
                string full = Path.GetFullPath(candidates[i]);
                if (Directory.Exists(full) && Directory.Exists(Path.Combine(full, "Resources", "Models")))
                    return full;
            }
            Assert.Fail("Nao foi possivel localizar Game/Assets/Resources/Models.");
            return null;
        }

        private static string ResolveRepoRoot(string assetsDir)
        {
            return Path.GetFullPath(Path.Combine(assetsDir, "..", ".."));
        }

        [Test]
        public void AllModelMetas_HaveMeshCompressionDisabled()
        {
            string assetsDir = ResolveGameAssetsDir();
            string modelsDir = Path.Combine(assetsDir, "Resources", "Models");
            string[] metas = Directory.GetFiles(modelsDir, "*.meta", SearchOption.AllDirectories);
            Assert.Greater(metas.Length, 1000, "Esperados mais de 1000 arquivos .meta em Resources/Models/.");

            var offenders = new List<string>();
            foreach (string meta in metas)
            {
                string txt = File.ReadAllText(meta);
                Match m = ReMetaMeshCompression.Match(txt);
                if (m.Success)
                {
                    offenders.Add($"{Path.GetRelativePath(assetsDir, meta)} (meshCompression: {m.Groups[1].Value})");
                }
            }

            Assert.IsEmpty(offenders,
                $"Encontrados {offenders.Count} .meta com meshCompression > 0 em Resources/Models/ (0 excecoes):\n"
                + string.Join("\n", offenders));
        }

        [Test]
        public void AllModelFbxMetas_HaveValidAndUniqueGuids()
        {
            string assetsDir = ResolveGameAssetsDir();
            string modelsDir = Path.Combine(assetsDir, "Resources", "Models");
            string[] fbxMetas = Directory.GetFiles(modelsDir, "*.fbx.meta", SearchOption.AllDirectories);
            Assert.Greater(fbxMetas.Length, 1000, "Esperados mais de 1000 arquivos .fbx.meta em Resources/Models/.");

            var seen = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var invalid = new List<string>();
            var duplicates = new List<string>();

            foreach (string meta in fbxMetas)
            {
                string head;
                using (var sr = new StreamReader(meta))
                {
                    char[] buf = new char[512];
                    int read = sr.Read(buf, 0, buf.Length);
                    head = new string(buf, 0, read);
                }

                string rel = Path.GetRelativePath(assetsDir, meta);
                Match m = ReGuid.Match(head);
                if (!m.Success)
                {
                    invalid.Add(rel);
                    continue;
                }

                string guid = m.Groups[1].Value;
                if (seen.TryGetValue(guid, out string firstRel))
                {
                    duplicates.Add($"{guid}: '{firstRel}' e '{rel}'");
                }
                else
                {
                    seen[guid] = rel;
                }
            }

            Assert.IsEmpty(invalid, "Arquivos .fbx.meta sem guid valido de 32 hex:\n" + string.Join("\n", invalid));
            Assert.IsEmpty(duplicates, "GUIDs duplicados encontrados em Models/*.fbx.meta:\n" + string.Join("\n", duplicates));
        }

        [Test]
        public void BlenderScriptsAndEditorImporters_DoNotReintroduceMeshCompression()
        {
            string assetsDir = ResolveGameAssetsDir();
            string repoRoot = ResolveRepoRoot(assetsDir);

            // 1. Scripts Python de geracao Blender nao devem emitir meshCompression > 0 em .meta
            var pyOffenders = new List<string>();
            string[] pyRoots =
            {
                Path.Combine(repoRoot, "BlenderSource", "Scripts"),
                Path.Combine(repoRoot, "Game", "BlenderSource", "Scripts"),
            };
            foreach (string pyRoot in pyRoots)
            {
                if (!Directory.Exists(pyRoot)) continue;
                foreach (string pyFile in Directory.GetFiles(pyRoot, "*.py", SearchOption.AllDirectories))
                {
                    string[] lines = File.ReadAllLines(pyFile);
                    for (int i = 0; i < lines.Length; i++)
                    {
                        Match m = RePyCompressedMeta.Match(lines[i]);
                        if (m.Success)
                        {
                            pyOffenders.Add($"{Path.GetRelativePath(repoRoot, pyFile)}:{i + 1} -> meshCompression: {m.Groups[1].Value}");
                        }
                    }
                }
            }

            Assert.IsEmpty(pyOffenders,
                "Scripts Blender emitindo meshCompression > 0 (use meshCompression: 0):\n"
                + string.Join("\n", pyOffenders));

            // 2. Importers Editor C# nao devem introduzir ModelImporterMeshCompression != Off
            string scriptsRoot = Path.Combine(assetsDir, "Scripts");
            var csOffenders = new List<string>();

            foreach (string csFile in Directory.GetFiles(scriptsRoot, "*.cs", SearchOption.AllDirectories))
            {
                string norm = csFile.Replace('\\', '/');
                if (!norm.Contains("/Editor/")) continue;

                string[] lines = File.ReadAllLines(csFile);
                for (int i = 0; i < lines.Length; i++)
                {
                    string trimmed = lines[i].TrimStart();
                    if (trimmed.StartsWith("//") || trimmed.StartsWith("*")) continue;

                    Match m = ReCsNonOffCompression.Match(lines[i]);
                    if (!m.Success) continue;

                    csOffenders.Add($"{Path.GetRelativePath(assetsDir, csFile)}:{i + 1} -> ModelImporterMeshCompression.{m.Groups[1].Value}");
                }
            }

            Assert.IsEmpty(csOffenders,
                "Importers Editor usando ModelImporterMeshCompression diferente de Off:\n"
                + string.Join("\n", csOffenders));
        }

        [Test]
        public void WeldFirstDecimateHelper_ExistsAndEnforcesWeldBeforeDecimateAndRelativeExport()
        {
            string assetsDir = ResolveGameAssetsDir();
            string repoRoot = ResolveRepoRoot(assetsDir);
            string helperPath = Path.Combine(repoRoot, "BlenderSource", "Scripts", "weld_first_decimate_clean.py");

            Assert.IsTrue(File.Exists(helperPath), "Helper obrigatorio ausente: BlenderSource/Scripts/weld_first_decimate_clean.py");
            string src = File.ReadAllText(helperPath);

            int weldIdx = src.IndexOf("bmesh.ops.remove_doubles", StringComparison.Ordinal);
            int decIdx = src.IndexOf("type=\"DECIMATE\"", StringComparison.Ordinal);
            Assert.Greater(weldIdx, 0, "Helper precisa chamar bmesh.ops.remove_doubles.");
            Assert.Greater(decIdx, weldIdx, "bmesh.ops.remove_doubles precisa aparecer antes do modificador DECIMATE.");

            StringAssert.Contains("recalc_face_normals", src, "Helper precisa recalcular normais apos limpeza.");
            StringAssert.Contains("delimit", src, "Helper precisa expor delimit={'UV','MATERIAL','SHARP'} no DECIMATE.");
            StringAssert.Contains("path_mode", src, "Helper precisa configurar path_mode relativo/STRIP no export FBX.");
            StringAssert.Contains("embed_textures: bool = False", src, "Helper deve ter embed_textures=False por padrao.");
            StringAssert.DoesNotContain("/home/", src, "Helper nao pode conter paths absolutos /home/.");
            Assert.IsFalse(ReWinAbsLiteral.IsMatch(src), "Helper nao pode conter paths absolutos Windows.");
        }
    }
}
