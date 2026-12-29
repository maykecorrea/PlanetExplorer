using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using NUnit.Framework;
using PlanetDiscover.Core.Characters;
using PlanetDiscover.Core.Items;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Trava permanente (Core EditMode + System.IO): garante integridade das 18 malhas vestiveis de luvas/manoplas
    /// (<c>luv_*_{M,F}.fbx</c>), ajuste conformal e offsets L/R nos 14 corpos (<c>M01..M07</c> / <c>F01..F07</c>),
    /// <c>AttachToBothSides</c> em todas as luvas (incluindo <c>boss_manoplas_soberana_vyr</c>),
    /// mapas PBR e icones PNG de UI.
    /// </summary>
    public sealed class GloveFitAndRigIntegrityTests
    {
        private static readonly string[] GloveModelBaseKeys =
        {
            "luv_t1_luvas_taticas",
            "luv_t1_lt_espectro",
            "luv_t2_manoplas_titanio",
            "luv_t2_md_vanguarda",
            "luv_t2_lt_falcao",
            "luv_t3_luvas_conduite",
            "luv_t4_manoplas_ouro_solar",
            "luv_t5_luvas_arquiteto",
            "luv_t6_manoplas_chi_primordial",
        };

        private static readonly string[] GloveUiIconKeys =
        {
            "luv_t1_luvas_taticas",
            "luv_t1_md_explorador",
            "luv_t1_lt_espectro",
            "luv_t2_manoplas_titanio",
            "luv_t2_md_vanguarda",
            "luv_t2_lt_falcao",
            "luv_t3_luvas_conduite",
            "luv_t4_manoplas_ouro_solar",
            "luv_t5_luvas_arquiteto",
            "luv_t6_manoplas_chi_primordial",
        };

        private static readonly string[] PbrMapSuffixes =
        {
            "_albedo.png",
            "_emissive.png",
            "_normal.png",
        };

        private static string ResolveResourcesRoot()
        {
            string dir = Directory.GetCurrentDirectory();
            for (int depth = 0; depth < 6 && !string.IsNullOrEmpty(dir); depth++)
            {
                string candidate = Path.Combine(dir, "Game", "Assets", "Resources");
                if (Directory.Exists(candidate)) return candidate;
                string direct = Path.Combine(dir, "Assets", "Resources");
                if (Directory.Exists(direct)) return direct;
                dir = Directory.GetParent(dir)?.FullName;
            }
            return Path.Combine(Directory.GetCurrentDirectory(), "Game", "Assets", "Resources");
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
            Assert.AreEqual("Kaydara FBX Binary  \0", magic, $"FBX nao binario: {path}");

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
                                    // Pula cabecalho zlib (2 bytes) e infla via DeflateStream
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

        private static bool IsFinite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);

        [Test]
        public void All14Avatars_GloveConformalFit_IsIdentityOnCanonical_AndWithinSafeBounds()
        {
            Assert.AreEqual(14, AvatarBodyProportionTable.AllProfiles.Length,
                "Tabela anatomica precisa cobrir exatamente os 14 corpos (M01..M07 e F01..F07).");

            // Canonicos M01 e F01: escala identidade exata e offset L/R desligado (zero proxies criados)
            foreach (var (preset, gender) in new[]
            {
                ("M01", AvatarGenderArchetype.Male),
                ("F01", AvatarGenderArchetype.Female),
            })
            {
                var fit = ArmorBodyConformalFitter.ComputeForPreset(preset, gender, EquipmentSlot.Gloves, "luv_t2_md_vanguarda");
                Assert.IsTrue(fit.IsIdentity, $"Canonico {preset} precisa retornar IsIdentity == true para luvas.");

                Assert.IsFalse(
                    ArmorBodyConformalFitter.TryGetGloveOffsetRootSpace(preset, gender, true, out float lx, out float ly, out float lz),
                    $"Canonico {preset} lado L nao deve aplicar offset root-space.");
                Assert.AreEqual(0f, lx, 1e-6f);
                Assert.AreEqual(0f, ly, 1e-6f);
                Assert.AreEqual(0f, lz, 1e-6f);

                Assert.IsFalse(
                    ArmorBodyConformalFitter.TryGetGloveOffsetRootSpace(preset, gender, false, out float rx, out float ry, out float rz),
                    $"Canonico {preset} lado R nao deve aplicar offset root-space.");
                Assert.AreEqual(0f, rx, 1e-6f);
                Assert.AreEqual(0f, ry, 1e-6f);
                Assert.AreEqual(0f, rz, 1e-6f);
            }

            // M07 (pulso fino) deve receber escala radial mais justa que M03 (pulso largo)
            var m07Fit = ArmorBodyConformalFitter.ComputeForPreset("M07", AvatarGenderArchetype.Male, EquipmentSlot.Gloves, "luv_t2_md_vanguarda");
            var m03Fit = ArmorBodyConformalFitter.ComputeForPreset("M03", AvatarGenderArchetype.Male, EquipmentSlot.Gloves, "luv_t2_md_vanguarda");
            Assert.Less(m07Fit.ScaleX, m03Fit.ScaleX,
                $"M07 (pulso fino, ScaleX={m07Fit.ScaleX:F4}) deve receber ScaleX menor que M03 (pulso largo, ScaleX={m03Fit.ScaleX:F4}).");

            // Todos os 14 corpos x todos os 9 modelos luv_* dentro de [MinConformalScale, MaxConformalScale]
            for (int i = 0; i < AvatarBodyProportionTable.AllProfiles.Length; i++)
            {
                var profile = AvatarBodyProportionTable.AllProfiles[i];
                for (int m = 0; m < GloveModelBaseKeys.Length; m++)
                {
                    string key = GloveModelBaseKeys[m];
                    var fit = ArmorBodyConformalFitter.ComputeForPreset(profile.PresetId, profile.Gender, EquipmentSlot.Gloves, key);
                    string ctx = $"{profile.PresetId}/{key}";

                    Assert.IsTrue(IsFinite(fit.ScaleX) && IsFinite(fit.ScaleY) && IsFinite(fit.ScaleZ), ctx);
                    Assert.GreaterOrEqual(fit.ScaleX, ArmorBodyConformalFitter.MinConformalScale, ctx);
                    Assert.LessOrEqual(fit.ScaleX, ArmorBodyConformalFitter.MaxConformalScale, ctx);
                    Assert.GreaterOrEqual(fit.ScaleY, ArmorBodyConformalFitter.MinConformalScale, ctx);
                    Assert.LessOrEqual(fit.ScaleY, ArmorBodyConformalFitter.MaxConformalScale, ctx);
                    Assert.GreaterOrEqual(fit.ScaleZ, ArmorBodyConformalFitter.MinConformalScale, ctx);
                    Assert.LessOrEqual(fit.ScaleZ, ArmorBodyConformalFitter.MaxConformalScale, ctx);
                }

                // Offsets L/R de todos os 14 corpos nunca devem produzir NaN/Infinity nem valores absurdos (> 0.05m)
                foreach (bool isLeft in new[] { true, false })
                {
                    bool hasOff = ArmorBodyConformalFitter.TryGetGloveOffsetRootSpace(
                        profile.PresetId, profile.Gender, isLeft, out float dx, out float dy, out float dz);
                    string side = isLeft ? "L" : "R";
                    Assert.IsTrue(IsFinite(dx) && IsFinite(dy) && IsFinite(dz), $"{profile.PresetId} {side}");
                    float mag = (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
                    if (hasOff)
                    {
                        Assert.LessOrEqual(mag, 0.05f,
                            $"Offset root-space absurdo em {profile.PresetId} {side}: {mag:F4}m (> 0.05m).");
                    }
                }
            }

            // Corpos nao canonicos com deslocamento significativo medido no Blender: M07 L, F07 R, F02 R
            foreach (var (preset, gender, isLeft) in new[]
            {
                ("M07", AvatarGenderArchetype.Male, true),
                ("F07", AvatarGenderArchetype.Female, false),
                ("F02", AvatarGenderArchetype.Female, false),
            })
            {
                string side = isLeft ? "L" : "R";
                bool hasOffset = ArmorBodyConformalFitter.TryGetGloveOffsetRootSpace(
                    preset, gender, isLeft, out float dx, out float dy, out float dz);
                Assert.IsTrue(hasOffset, $"{preset} {side} deveria retornar offset root-space nao nulo.");
                Assert.IsTrue(IsFinite(dx) && IsFinite(dy) && IsFinite(dz), $"{preset} {side} contem NaN/Infinity.");
                float mag = (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
                Assert.Greater(mag, 0.01f, $"{preset} {side} offset deveria ser > 0.01m (obtido {mag:F4}m).");
                Assert.LessOrEqual(mag, 0.05f, $"{preset} {side} offset deveria ser <= 0.05m (obtido {mag:F4}m).");
            }
        }

        [Test]
        public void BossUniqueGloves_HaveAttachToBothSidesTrue()
        {
            var bossGloves = ItemCatalog.Get(BossUniqueItemRules.ManoplasSoberanaVyrId);
            Assert.NotNull(bossGloves, $"Item ausente no ItemCatalog: {BossUniqueItemRules.ManoplasSoberanaVyrId}");
            Assert.AreEqual(EquipmentSlot.Gloves, bossGloves.EquipSlot);
            Assert.IsTrue(bossGloves.AttachToBothSides,
                $"{bossGloves.Id} precisa ter AttachToBothSides == true para montar as duas maos.");

            var sixTierGloves = new List<ItemDefinition>();
            SixTierEquipmentCatalog.RegisterAll(def =>
            {
                if (def != null && def.EquipSlot == EquipmentSlot.Gloves)
                    sixTierGloves.Add(def);
            });

            Assert.AreEqual(10, sixTierGloves.Count,
                $"Esperado exatamente 10 itens de luvas no SixTierEquipmentCatalog, encontrado {sixTierGloves.Count}.");

            var errors = new List<string>();
            for (int i = 0; i < sixTierGloves.Count; i++)
            {
                var def = sixTierGloves[i];
                if (!def.AttachToBothSides)
                    errors.Add($"{def.Id}: AttachToBothSides == false");
            }

            Assert.IsEmpty(errors,
                "Itens de luvas sem AttachToBothSides == true:\n" + string.Join("\n", errors));
        }

        [Test]
        public void All18WearableGloveFbxs_ExistAndUseCanonicalFbxScaleUnits()
        {
            string eqDir = Path.Combine(ResolveResourcesRoot(), "Models", "Equipment");
            Assert.IsTrue(Directory.Exists(eqDir), $"Diretorio ausente: {eqDir}");

            var errors = new List<string>();
            int checkedCount = 0;

            for (int i = 0; i < GloveModelBaseKeys.Length; i++)
            {
                string baseKey = GloveModelBaseKeys[i];
                foreach (string suffix in new[] { "_M.fbx", "_F.fbx" })
                {
                    string fileName = baseKey + suffix;
                    string fbxPath = Path.Combine(eqDir, fileName);
                    string metaPath = fbxPath + ".meta";

                    if (!File.Exists(fbxPath))
                    {
                        errors.Add($"{fileName}: FBX ausente");
                        continue;
                    }
                    if (!File.Exists(metaPath))
                    {
                        errors.Add($"{fileName}: .fbx.meta ausente");
                    }

                    var st = ReadBinaryFbxScaleStats(fbxPath);
                    if (!st.HasUnitScale || Math.Abs(st.UnitScaleFactor - 100.0) > 0.5)
                        errors.Add($"{fileName}: UnitScaleFactor={st.UnitScaleFactor:F2} (esperado 100 +/- 0.5)");
                    if (st.HasArmatureScale && st.MaxArmatureScale > 0.05)
                        errors.Add($"{fileName}: Armature/Null/Root LclScaling={st.MaxArmatureScale:F5} (esperado <= 0.05)");
                    if (st.HasMeshScale && (st.MinMeshScale < 0.5 || st.MaxMeshScale > 2.0))
                        errors.Add($"{fileName}: Mesh LclScaling=[{st.MinMeshScale:F3},{st.MaxMeshScale:F3}] (esperado [0.5,2.0])");
                    if (st.HasTransformLink && st.MaxTransformLinkScale > 0.05)
                        errors.Add($"{fileName}: TransformLink={st.MaxTransformLinkScale:F5} (esperado <= 0.05)");

                    checkedCount++;
                }
            }

            Assert.AreEqual(18, checkedCount,
                $"Esperado validar exatamente 18 FBXs vestiveis de luvas (9 x M/F), encontrado {checkedCount}.");
            Assert.IsEmpty(errors,
                $"Falhas em FBXs vestiveis de luvas ({errors.Count}):\n" + string.Join("\n", errors));
        }

        [Test]
        public void All9GloveSets_HavePbrMaps_AndCleanUiIcons()
        {
            string resRoot = ResolveResourcesRoot();
            string texEquipDir = Path.Combine(resRoot, "Textures", "Equipment");
            string uiItemsDir = Path.Combine(resRoot, "Textures", "UI", "Items");

            Assert.IsTrue(Directory.Exists(texEquipDir), $"Diretorio ausente: {texEquipDir}");
            Assert.IsTrue(Directory.Exists(uiItemsDir), $"Diretorio ausente: {uiItemsDir}");

            var errors = new List<string>();

            for (int i = 0; i < GloveModelBaseKeys.Length; i++)
            {
                string baseKey = GloveModelBaseKeys[i];
                for (int s = 0; s < PbrMapSuffixes.Length; s++)
                {
                    string fileName = baseKey + PbrMapSuffixes[s];
                    string pngPath = Path.Combine(texEquipDir, fileName);
                    string metaPath = pngPath + ".meta";

                    if (!File.Exists(pngPath) || new FileInfo(pngPath).Length == 0)
                        errors.Add($"Textures/Equipment/{fileName}: ausente ou vazio");
                    if (!File.Exists(metaPath))
                        errors.Add($"Textures/Equipment/{fileName}.meta: ausente");
                }
            }

            Assert.AreEqual(10, GloveUiIconKeys.Length, "Esperado exatamente 10 icones de UI de luvas.");
            for (int i = 0; i < GloveUiIconKeys.Length; i++)
            {
                string fileName = GloveUiIconKeys[i] + ".png";
                string pngPath = Path.Combine(uiItemsDir, fileName);
                string metaPath = pngPath + ".meta";

                if (!File.Exists(pngPath) || new FileInfo(pngPath).Length == 0)
                    errors.Add($"Textures/UI/Items/{fileName}: ausente ou vazio");
                if (!File.Exists(metaPath))
                    errors.Add($"Textures/UI/Items/{fileName}.meta: ausente");
            }

            Assert.IsEmpty(errors,
                $"Mapas PBR ou icones de UI de luvas ausentes/invalidos ({errors.Count}):\n" + string.Join("\n", errors));
        }
    }
}
