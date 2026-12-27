using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using NUnit.Framework;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Trava permanente (Core EditMode): impede regressão de escala 100x (bug do "capuz preto gigante" / botas e calças
    /// explodindo sobre o personagem) causada por exportadores Blender com <c>FBX_SCALE_NONE</c> misturados com
    /// equipamentos exportados em <c>FBX_SCALE_UNITS</c>.
    /// Todos os 48 FBXs de personagens (14 Avatars, 2 Bases, 22 Classes, 10 Legendaries) e todos os 110 FBXs modulares
    /// em <c>Resources/Models/Equipment/*_{M,F}.fbx</c> devem permanecer na convenção canônica <c>FBX_SCALE_UNITS</c>:
    /// <c>UnitScaleFactor == 100</c>, <c>Armature Lcl Scaling &lt;= 0.05</c>, <c>Mesh Lcl Scaling in [0.5, 2.0]</c>
    /// e <c>TransformLink &lt;= 0.05</c>.
    /// </summary>
    public sealed class RigFbxScaleUnitsParityTests
    {
        private static string ResolveModelsRoot()
        {
            string dir = Directory.GetCurrentDirectory();
            for (int depth = 0; depth < 6 && !string.IsNullOrEmpty(dir); depth++)
            {
                string candidate = Path.Combine(dir, "Game", "Assets", "Resources", "Models");
                if (Directory.Exists(candidate)) return candidate;
                string direct = Path.Combine(dir, "Assets", "Resources", "Models");
                if (Directory.Exists(direct)) return direct;
                dir = Directory.GetParent(dir)?.FullName;
            }
            return Path.Combine(Directory.GetCurrentDirectory(), "Game", "Assets", "Resources", "Models");
        }

        private struct FbxScaleStats
        {
            public double UnitScaleFactor;
            public bool HasUnitScale;
            public double MaxArmatureScale;
            public bool HasArmatureScale;
            public double MinMeshScale;
            public double MaxMeshScale;
            public bool HasMeshScale;
            public double MaxTransformLinkScale;
            public bool HasTransformLink;
        }

        private static FbxScaleStats ReadBinaryFbxScaleStats(string path)
        {
            byte[] data = File.ReadAllBytes(path);
            Assert.GreaterOrEqual(data.Length, 27, $"FBX truncado: {path}");
            string magic = Encoding.ASCII.GetString(data, 0, 21);
            Assert.AreEqual("Kaydara FBX Binary  \0", magic, $"FBX não binário: {path}");

            uint version = BitConverter.ToUInt32(data, 23);
            bool is64 = version >= 7500;
            int headerSize = is64 ? 25 : 13;

            var stats = new FbxScaleStats
            {
                MinMeshScale = double.MaxValue,
                MaxMeshScale = double.MinValue
            };

            void ReadProps(long offset, long count, List<object> outProps)
            {
                long p = offset;
                for (long i = 0; i < count; i++)
                {
                    char tc = (char)data[p++];
                    switch (tc)
                    {
                        case 'Y': outProps.Add((double)BitConverter.ToInt16(data, (int)p)); p += 2; break;
                        case 'C': outProps.Add(data[p] != 0); p += 1; break;
                        case 'I': outProps.Add((double)BitConverter.ToInt32(data, (int)p)); p += 4; break;
                        case 'F': outProps.Add((double)BitConverter.ToSingle(data, (int)p)); p += 4; break;
                        case 'D': outProps.Add(BitConverter.ToDouble(data, (int)p)); p += 8; break;
                        case 'L': outProps.Add((double)BitConverter.ToInt64(data, (int)p)); p += 8; break;
                        case 'd':
                        {
                            uint arrLen = BitConverter.ToUInt32(data, (int)p);
                            uint enc = BitConverter.ToUInt32(data, (int)p + 4);
                            uint compLen = BitConverter.ToUInt32(data, (int)p + 8);
                            p += 12;
                            if (arrLen == 16)
                            {
                                byte[] raw;
                                if (enc == 1)
                                {
                                    // Pula cabeçalho zlib (2 bytes) e infla via DeflateStream
                                    using (var ms = new MemoryStream(data, (int)p + 2, (int)compLen - 2))
                                    using (var ds = new DeflateStream(ms, CompressionMode.Decompress))
                                    using (var outMs = new MemoryStream(128))
                                    {
                                        ds.CopyTo(outMs);
                                        raw = outMs.ToArray();
                                    }
                                }
                                else
                                {
                                    raw = new byte[compLen];
                                    Buffer.BlockCopy(data, (int)p, raw, 0, (int)compLen);
                                }
                                double[] mat = new double[16];
                                for (int k = 0; k < 16; k++)
                                    mat[k] = BitConverter.ToDouble(raw, k * 8);
                                outProps.Add(mat);
                            }
                            else
                            {
                                outProps.Add(null);
                            }
                            p += compLen;
                            break;
                        }
                        case 'f':
                        case 'l':
                        case 'i':
                        case 'b':
                        {
                            uint compLen = BitConverter.ToUInt32(data, (int)p + 8);
                            p += 12 + compLen;
                            outProps.Add(null);
                            break;
                        }
                        case 'S':
                        {
                            uint strLen = BitConverter.ToUInt32(data, (int)p);
                            p += 4;
                            outProps.Add(Encoding.UTF8.GetString(data, (int)p, (int)strLen));
                            p += strLen;
                            break;
                        }
                        case 'R':
                        {
                            uint rawLen = BitConverter.ToUInt32(data, (int)p);
                            p += 4 + rawLen;
                            outProps.Add(null);
                            break;
                        }
                        default:
                            throw new InvalidDataException($"Tipo de propriedade FBX desconhecido '{tc}' em {path}");
                    }
                }
            }

            void Walk(long start, long end, string parentNode, string parentModelType)
            {
                long off = start;
                var props = new List<object>(8);
                while (off + headerSize <= end)
                {
                    long endOff, numProps, propLen;
                    if (is64)
                    {
                        endOff = BitConverter.ToInt64(data, (int)off);
                        numProps = BitConverter.ToInt64(data, (int)off + 8);
                        propLen = BitConverter.ToInt64(data, (int)off + 16);
                    }
                    else
                    {
                        endOff = BitConverter.ToUInt32(data, (int)off);
                        numProps = BitConverter.ToUInt32(data, (int)off + 4);
                        propLen = BitConverter.ToUInt32(data, (int)off + 8);
                    }
                    if (endOff == 0) break;

                    long nameOff = off + headerSize - 1;
                    byte nameLen = data[nameOff];
                    string name = Encoding.ASCII.GetString(data, (int)nameOff + 1, nameLen);
                    long propsStart = nameOff + 1 + nameLen;
                    long propsEnd = propsStart + propLen;

                    string nextParentNode = parentNode;
                    string nextModelType = parentModelType;

                    if (name == "P" && numProps >= 5)
                    {
                        props.Clear();
                        ReadProps(propsStart, numProps, props);
                        string propName = props[0] as string;
                        if (propName == "UnitScaleFactor" && props[4] is double usf)
                        {
                            stats.UnitScaleFactor = usf;
                            stats.HasUnitScale = true;
                        }
                        else if (propName == "Lcl Scaling" && numProps >= 7 && parentNode == "Model"
                                 && props[4] is double sx && props[5] is double sy && props[6] is double sz)
                        {
                            double maxC = Math.Max(Math.Abs(sx), Math.Max(Math.Abs(sy), Math.Abs(sz)));
                            double minC = Math.Min(Math.Abs(sx), Math.Min(Math.Abs(sy), Math.Abs(sz)));
                            if (parentModelType == "Null" || parentModelType == "Root")
                            {
                                stats.MaxArmatureScale = Math.Max(stats.MaxArmatureScale, maxC);
                                stats.HasArmatureScale = true;
                            }
                            else if (parentModelType == "Mesh")
                            {
                                stats.MinMeshScale = Math.Min(stats.MinMeshScale, minC);
                                stats.MaxMeshScale = Math.Max(stats.MaxMeshScale, maxC);
                                stats.HasMeshScale = true;
                            }
                        }
                    }
                    else if (name == "Model" && numProps >= 3)
                    {
                        props.Clear();
                        ReadProps(propsStart, numProps, props);
                        nextParentNode = "Model";
                        nextModelType = props[2] as string ?? string.Empty;
                    }
                    else if (name == "TransformLink" && numProps == 1)
                    {
                        props.Clear();
                        ReadProps(propsStart, numProps, props);
                        if (props[0] is double[] m && m.Length == 16)
                        {
                            for (int col = 0; col <= 8; col += 4)
                            {
                                double norm = Math.Sqrt(m[col] * m[col] + m[col + 1] * m[col + 1] + m[col + 2] * m[col + 2]);
                                if (norm > stats.MaxTransformLinkScale)
                                    stats.MaxTransformLinkScale = norm;
                            }
                            stats.HasTransformLink = true;
                        }
                    }

                    if (propsEnd < endOff && (name == "GlobalSettings" || name == "Properties70" || name == "Objects"
                                              || name == "Model" || name == "Deformer"))
                    {
                        Walk(propsEnd, endOff, nextParentNode, nextModelType);
                    }

                    off = endOff;
                }
            }

            Walk(27, data.Length, string.Empty, string.Empty);
            return stats;
        }

        [Test]
        public void All158CharactersAndModularEquipment_UseCanonicalFbxScaleUnits()
        {
            string modelsRoot = ResolveModelsRoot();
            var files = new List<string>();

            foreach (string sub in new[] { "Characters/Avatars", "Characters/Classes", "Characters/Legendaries" })
            {
                string dir = Path.Combine(modelsRoot, sub.Replace('/', Path.DirectorySeparatorChar));
                Assert.IsTrue(Directory.Exists(dir), $"Diretório ausente: {dir}");
                files.AddRange(Directory.GetFiles(dir, "*.fbx", SearchOption.TopDirectoryOnly));
            }

            foreach (string baseHero in new[] { "Hero_Male_Base.fbx", "Hero_Female_Base.fbx" })
            {
                string path = Path.Combine(modelsRoot, "Characters", baseHero);
                Assert.IsTrue(File.Exists(path), $"Base hero ausente: {path}");
                files.Add(path);
            }

            string eqDir = Path.Combine(modelsRoot, "Equipment");
            Assert.IsTrue(Directory.Exists(eqDir), $"Diretório ausente: {eqDir}");
            foreach (string eq in Directory.GetFiles(eqDir, "*.fbx", SearchOption.TopDirectoryOnly))
            {
                string name = Path.GetFileNameWithoutExtension(eq);
                if (name.EndsWith("_M", StringComparison.Ordinal) || name.EndsWith("_F", StringComparison.Ordinal))
                    files.Add(eq);
            }

            files.Sort(StringComparer.OrdinalIgnoreCase);
            Assert.GreaterOrEqual(files.Count, 158, $"Esperado >=158 FBXs canônicos (chars + equip), encontrado {files.Count}.");

            var errors = new List<string>();
            foreach (string file in files)
            {
                var st = ReadBinaryFbxScaleStats(file);
                string rel = Path.GetRelativePath(modelsRoot, file).Replace('\\', '/');
                if (!st.HasUnitScale || Math.Abs(st.UnitScaleFactor - 100.0) > 0.5)
                    errors.Add($"{rel}: UnitScaleFactor={st.UnitScaleFactor:F2} (esperado 100)");
                if (st.HasArmatureScale && st.MaxArmatureScale > 0.05)
                    errors.Add($"{rel}: Armature LclScaling={st.MaxArmatureScale:F5} (esperado <= 0.05)");
                if (st.HasMeshScale && (st.MinMeshScale < 0.5 || st.MaxMeshScale > 2.0))
                    errors.Add($"{rel}: Mesh LclScaling=[{st.MinMeshScale:F3},{st.MaxMeshScale:F3}] (esperado [0.5,2.0])");
                if (st.HasTransformLink && st.MaxTransformLinkScale > 0.05)
                    errors.Add($"{rel}: TransformLink={st.MaxTransformLinkScale:F5} (esperado <= 0.05)");
            }

            Assert.IsEmpty(errors,
                $"FBXs fora da convenção canônica FBX_SCALE_UNITS ({errors.Count}/{files.Count}) — risco de explosão 100x de malha:\n"
                + string.Join("\n", errors));
        }
    }
}
