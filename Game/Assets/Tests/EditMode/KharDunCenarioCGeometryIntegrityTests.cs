using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Core.Story;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Suite pura de integridade geometrica e guardas estaticas do Cenario C de Khar-Dun:
    /// 1) Conectividade, sockets, preservacao de ChestPocket e zonas das capturas em KharDunCenarioCGridData;
    /// 2) Qualidade do catalogo KharDunCenarioCEpicDressingCatalog (zero agua, zero pancakes altos, folga de rocha, zero cristal_destino_02);
    /// 3) Guardas estaticas nos builders, faders, sanitizer, bordas e metas de materiais/FBX.
    /// </summary>
    public sealed class KharDunCenarioCGeometryIntegrityTests
    {
        private static readonly Regex MetaGuidRegex = new Regex(@"^guid:\s*([0-9a-f]{32})\s*$", RegexOptions.Multiline);
        private static readonly Regex ExternalObjectGuidRegex = new Regex(@"guid:\s*([0-9a-f]{32})", RegexOptions.CultureInvariant);

        private static string ResolveAssetsRoot()
        {
            string dir = Directory.GetCurrentDirectory();
            for (int i = 0; i < 6 && !string.IsNullOrEmpty(dir); i++)
            {
                string candidate = Path.Combine(dir, "Game", "Assets");
                if (Directory.Exists(candidate))
                    return candidate;

                string direct = Path.Combine(dir, "Assets");
                if (Directory.Exists(Path.Combine(direct, "Scripts", "Core")))
                    return direct;

                dir = Path.GetDirectoryName(dir);
            }

            Assert.Fail("Nao foi possivel localizar Game/Assets.");
            return string.Empty;
        }

        private static string AssetPath(params string[] relativeSegments)
        {
            string assetsRoot = ResolveAssetsRoot();
            string[] all = new string[relativeSegments.Length + 1];
            all[0] = assetsRoot;
            Array.Copy(relativeSegments, 0, all, 1, relativeSegments.Length);
            return Path.Combine(all);
        }

        private static string ReadAssetText(params string[] relativeSegments)
        {
            string fullPath = AssetPath(relativeSegments);
            Assert.IsTrue(File.Exists(fullPath), $"Arquivo ausente: {fullPath}");
            return File.ReadAllText(fullPath);
        }

        private static string StripComments(string source)
        {
            var sb = new StringBuilder(source.Length);
            int i = 0;
            int n = source.Length;

            while (i < n)
            {
                char c = source[i];
                char next = i + 1 < n ? source[i + 1] : '\0';

                if (c == '/' && next == '/')
                {
                    i += 2;
                    while (i < n && source[i] != '\n')
                        i++;
                    continue;
                }

                if (c == '/' && next == '*')
                {
                    sb.Append(' ');
                    i += 2;
                    while (i + 1 < n && !(source[i] == '*' && source[i + 1] == '/'))
                    {
                        if (source[i] == '\n') sb.Append('\n');
                        i++;
                    }
                    i += 2;
                    continue;
                }

                if ((c == '@' && next == '"') ||
                    ((c == '$' && next == '@' || c == '@' && next == '$') && i + 2 < n && source[i + 2] == '"'))
                {
                    int start = i;
                    i += (c == '@' && next == '"') ? 2 : 3;
                    sb.Append(source, start, i - start);
                    while (i < n)
                    {
                        char sc = source[i];
                        sb.Append(sc);
                        i++;
                        if (sc == '"')
                        {
                            if (i < n && source[i] == '"')
                            {
                                sb.Append('"');
                                i++;
                            }
                            else
                            {
                                break;
                            }
                        }
                    }
                    continue;
                }

                if (c == '"' || c == '\'')
                {
                    char quote = c;
                    sb.Append(c);
                    i++;
                    while (i < n)
                    {
                        char sc = source[i];
                        sb.Append(sc);
                        i++;
                        if (sc == '\\' && i < n)
                        {
                            sb.Append(source[i]);
                            i++;
                            continue;
                        }
                        if (sc == quote)
                            break;
                    }
                    continue;
                }

                sb.Append(c);
                i++;
            }

            return sb.ToString();
        }

        private static string ExtractMethodBody(string codeNoComments, string methodSignaturePattern)
        {
            Match m = Regex.Match(codeNoComments, methodSignaturePattern, RegexOptions.Singleline);
            Assert.IsTrue(m.Success, $"Metodo nao encontrado para o padrao: {methodSignaturePattern}");

            int braceStart = codeNoComments.IndexOf('{', m.Index);
            Assert.GreaterOrEqual(braceStart, 0, $"Corpo '{{' ausente para: {methodSignaturePattern}");

            return ExtractBraceBlock(codeNoComments, braceStart);
        }

        private static string ExtractBraceBlock(string codeNoComments, int openBraceIndex)
        {
            int depth = 0;
            int i = openBraceIndex;
            int n = codeNoComments.Length;
            while (i < n)
            {
                char ch = codeNoComments[i];
                if (ch == '"' || ch == '\'')
                {
                    char quote = ch;
                    i++;
                    while (i < n)
                    {
                        if (codeNoComments[i] == '\\')
                        {
                            i += 2;
                            continue;
                        }
                        if (codeNoComments[i] == quote)
                        {
                            i++;
                            break;
                        }
                        i++;
                    }
                    continue;
                }

                if (ch == '{') depth++;
                else if (ch == '}')
                {
                    depth--;
                    if (depth == 0)
                        return codeNoComments.Substring(openBraceIndex, i - openBraceIndex + 1);
                }
                i++;
            }

            Assert.Fail("Chave de fechamento '}' nao encontrada ao extrair bloco.");
            return string.Empty;
        }

        private static float ParseInvariantFloat(string value)
        {
            return float.Parse(value, NumberStyles.Float, CultureInfo.InvariantCulture);
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        private static string ReadMetaGuid(params string[] relativeMetaSegments)
        {
            string metaText = ReadAssetText(relativeMetaSegments);
            Match m = MetaGuidRegex.Match(metaText);
            Assert.IsTrue(m.Success, $"GUID hex32 valido ausente em: {Path.Combine(relativeMetaSegments)}");
            return m.Groups[1].Value;
        }

        private static float ComputeScaledFloorInlayHeightMeters(KharDunCenarioCEpicPropSpec spec)
        {
            string effectivePath = KharDunCenarioCEpicDressingCatalog.ResolveEffectiveResourcePath(spec);
            if (!KharDunCenarioCEpicDressingCatalog.TryGetMeasuredModelSize(effectivePath, out float sx, out float sy, out float sz)
                && !KharDunCenarioCEpicDressingCatalog.TryGetMeasuredModelSize(spec.ResourcePath, out sx, out sy, out sz))
            {
                return spec.TargetHeightMeters;
            }

            float span = Math.Max(sx, sz);
            float factor = span > 0.05f ? Math.Max(0.25f, Math.Min(3.5f, 3.2f / span)) : 1f;
            return sy * factor;
        }

        private static float ComputeWorstCavernRockObbGap(KharDunCenarioCGridData grid, KharDunCenarioCEpicPropSpec spec)
        {
            KharDunCenarioCEpicDressingCatalog.ComputePropFootprint(spec, out float hx, out float hz, out float br);
            float wx = KharDunCenarioCGridData.GridToWorldX(spec.GridX);
            float wz = KharDunCenarioCGridData.GridToWorldZ(spec.GridY);
            float halfTile = KharDunCenarioCGridData.TileSizeMeters * 0.5f;

            int minGx = Math.Max(0, (int)Math.Floor(spec.GridX - br / KharDunCenarioCGridData.TileSizeMeters) - 1);
            int maxGx = Math.Min(KharDunCenarioCGridData.Width - 1, (int)Math.Ceiling(spec.GridX + br / KharDunCenarioCGridData.TileSizeMeters) + 1);
            int minGy = Math.Max(0, (int)Math.Floor(spec.GridY - br / KharDunCenarioCGridData.TileSizeMeters) - 1);
            int maxGy = Math.Min(KharDunCenarioCGridData.Height - 1, (int)Math.Ceiling(spec.GridY + br / KharDunCenarioCGridData.TileSizeMeters) + 1);

            float worstGap = float.PositiveInfinity;
            for (int tx = minGx; tx <= maxGx; tx++)
            for (int ty = minGy; ty <= maxGy; ty++)
            {
                if (grid.Kinds[tx, ty] != KharDunCenarioCTileKind.CavernRock) continue;
                float rwx = KharDunCenarioCGridData.GridToWorldX(tx);
                float rwz = KharDunCenarioCGridData.GridToWorldZ(ty);
                float gap = KharDunCenarioCEpicDressingCatalog.ComputeHorizontalObbGapMeters(
                    wx, wz, hx, hz, spec.YawDegrees,
                    rwx, rwz, halfTile, halfTile, 0f);
                if (gap < worstGap)
                    worstGap = gap;
            }
            return worstGap;
        }

        // =====================================================================
        // 1) KharDunCenarioCGridData invariants
        // =====================================================================

        [Test]
        public void GridData_AllWalkableTiles_FormSingleConnectedComponent_AndSocketsAreWalkable()
        {
            var grid = KharDunCenarioCGridData.Build();
            int walkableCount = 0;
            int startX = -1;
            int startY = -1;

            for (int x = 0; x < KharDunCenarioCGridData.Width; x++)
            for (int y = 0; y < KharDunCenarioCGridData.Height; y++)
            {
                if (!grid.Walkable[x, y]) continue;
                walkableCount++;
                if (startX < 0)
                {
                    startX = x;
                    startY = y;
                }
            }

            Assert.GreaterOrEqual(walkableCount, 6719,
                $"Esperado >= 6719 tiles andaveis em CenarioC 180x74, encontrado {walkableCount}.");
            Assert.GreaterOrEqual(startX, 0, "Nenhum tile andavel encontrado.");

            var visited = new bool[KharDunCenarioCGridData.Width, KharDunCenarioCGridData.Height];
            var queue = new Queue<(int x, int y)>(walkableCount);
            visited[startX, startY] = true;
            queue.Enqueue((startX, startY));
            int[] dx = { 1, -1, 0, 0 };
            int[] dy = { 0, 0, 1, -1 };
            int reached = 0;

            while (queue.Count > 0)
            {
                var (cx, cy) = queue.Dequeue();
                reached++;
                for (int d = 0; d < 4; d++)
                {
                    int nx = cx + dx[d];
                    int ny = cy + dy[d];
                    if (!grid.InBounds(nx, ny) || visited[nx, ny] || !grid.Walkable[nx, ny]) continue;
                    visited[nx, ny] = true;
                    queue.Enqueue((nx, ny));
                }
            }

            Assert.AreEqual(walkableCount, reached,
                $"Grid desconectado: apenas {reached}/{walkableCount} tiles alcancaveis em 4-conectividade.");

            var nonWalkableSockets = new List<string>();
            for (int i = 0; i < grid.Sockets.Count; i++)
            {
                var sock = grid.Sockets[i];
                Assert.IsNotNull(sock, $"Socket nulo no indice {i}.");
                Assert.IsTrue(grid.InBounds(sock.GridX, sock.GridY),
                    $"Socket '{sock.Name}' fora dos limites em ({sock.GridX},{sock.GridY}).");
                if (sock.Category == KharDunCenarioCSocketCategory.MagmaRiftCrystal) continue;
                if (!grid.Walkable[sock.GridX, sock.GridY])
                    nonWalkableSockets.Add($"{sock.Name} ({sock.GridX},{sock.GridY}, kind={grid.Kinds[sock.GridX, sock.GridY]})");
            }

            Assert.IsEmpty(nonWalkableSockets,
                "Sockets obrigatorios em tiles nao-andaveis:\n" + string.Join("\n", nonWalkableSockets));
        }

        [Test]
        public void GridData_ChestSouthSocket_PreservesChestPocketKind()
        {
            var grid = KharDunCenarioCGridData.Build();
            var chestSouth = grid.FindSocket("Socket_Chest_C_South");
            Assert.IsNotNull(chestSouth, "Socket_Chest_C_South deve existir.");
            Assert.AreEqual(141, chestSouth.GridX, "Socket_Chest_C_South deve permanecer em gx=141.");
            Assert.AreEqual(49, chestSouth.GridY, "Socket_Chest_C_South deve permanecer em gy=49.");
            Assert.IsTrue(grid.Walkable[chestSouth.GridX, chestSouth.GridY], "Tile de Socket_Chest_C_South deve ser andavel.");
            Assert.AreEqual(KharDunCenarioCTileKind.ChestPocket, grid.Kinds[chestSouth.GridX, chestSouth.GridY],
                "Socket_Chest_C_South (141,49) deve preservar kind=ChestPocket (nao sobrescrito para Corridor).");
        }

        [Test]
        public void GridData_Screenshot1AndScreenshot2Zones_HaveFullWalkableCoverage()
        {
            var grid = KharDunCenarioCGridData.Build();

            void AssertZoneWalkable(string label, int x0, int x1, int y0, int y1)
            {
                for (int x = x0; x <= x1; x++)
                for (int y = y0; y <= y1; y++)
                {
                    Assert.IsTrue(grid.InBounds(x, y), $"{label}: ({x},{y}) fora dos limites.");
                    Assert.IsTrue(grid.Walkable[x, y], $"{label}: ({x},{y}) deve ser andavel.");
                    var kind = grid.Kinds[x, y];
                    Assert.AreNotEqual(KharDunCenarioCTileKind.CavernRock, kind,
                        $"{label}: ({x},{y}) nao pode ser CavernRock.");
                    Assert.AreNotEqual(KharDunCenarioCTileKind.MagmaRift, kind,
                        $"{label}: ({x},{y}) nao pode ser MagmaRift.");

                    int tx = x;
                    int ty = y;
                    Assert.DoesNotThrow(() =>
                    {
                        float wx = KharDunCenarioCGridData.GridToWorldX(tx);
                        float wz = KharDunCenarioCGridData.GridToWorldZ(ty);
                        float wy = grid.GetWorldYAt(tx, ty);
                        Assert.IsTrue(IsFinite(wx) && IsFinite(wz) && IsFinite(wy),
                            $"{label}: coordenadas nao finitas em ({tx},{ty}).");
                        Assert.IsTrue(KharDunCenarioCGridData.TryWorldToCell(wx, wz, out int rx, out int ry),
                            $"{label}: TryWorldToCell falhou para ({tx},{ty}).");
                        Assert.AreEqual(tx, rx, $"{label}: round-trip X divergiu em ({tx},{ty}).");
                        Assert.AreEqual(ty, ry, $"{label}: round-trip Y divergiu em ({tx},{ty}).");
                    }, $"{label}: excecao inesperada ao consultar tile ({x},{y}).");
                }
            }

            AssertZoneWalkable("Screenshot2 (Passagem Sul / costura)", 121, 122, 43, 53);
            AssertZoneWalkable("Screenshot1 (Boca GateB / Galeria)", 19, 26, 50, 53);
        }

        // =====================================================================
        // 2) KharDunCenarioCEpicDressingCatalog invariants
        // =====================================================================

        [Test]
        public void Catalog_PassesValidation_AndContainsZeroCristalDestino02References()
        {
            var grid = KharDunCenarioCGridData.Build();
            var issues = KharDunCenarioCEpicDressingCatalog.ValidateCatalog(grid);
            Assert.IsEmpty(issues, "Violacoes em ValidateCatalog:\n" + string.Join("\n", issues));

            var props = KharDunCenarioCEpicDressingCatalog.BuildAllProps();
            Assert.GreaterOrEqual(props.Count, 100, "Catalogo deve manter cobertura rica (>= 100 props).");

            var forbiddenRefs = new List<string>();
            for (int i = 0; i < props.Count; i++)
            {
                var p = props[i];
                bool hasBad =
                    (p.Id ?? string.Empty).IndexOf("cristal_destino_02", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    (p.ResourcePath ?? string.Empty).IndexOf("cristal_destino_02", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    (p.DriveAssetId ?? string.Empty).IndexOf("cristal_destino_02", StringComparison.OrdinalIgnoreCase) >= 0;
                if (hasBad)
                    forbiddenRefs.Add($"{p.Id} (path='{p.ResourcePath}', drive='{p.DriveAssetId}')");
            }

            for (int g = 0; g < KharDunCenarioCGridData.BossArenaGateCount; g++)
            {
                KharDunCenarioCEpicDressingCatalog.GetBossGatePylonSpec(g, out string path, out _, out _, out _);
                if ((path ?? string.Empty).IndexOf("cristal_destino_02", StringComparison.OrdinalIgnoreCase) >= 0)
                    forbiddenRefs.Add($"BossGate{g} (path='{path}')");
            }

            Assert.IsEmpty(forbiddenRefs,
                "Referencias proibidas a cristal_destino_02 encontradas no catalogo:\n" + string.Join("\n", forbiddenRefs));
        }

        [Test]
        public void Catalog_HasZeroPropsCenteredInsideWaterBasins()
        {
            var grid = KharDunCenarioCGridData.Build();
            var props = KharDunCenarioCEpicDressingCatalog.BuildAllProps();
            var submerged = new List<string>();

            for (int i = 0; i < props.Count; i++)
            {
                var p = props[i];
                int gx = (int)Math.Round(p.GridX);
                int gy = (int)Math.Round(p.GridY);
                if (!grid.InBounds(gx, gy)) continue;
                if (grid.Walkable[gx, gy] && grid.ElevationSteps[gx, gy] == 0)
                {
                    submerged.Add($"{p.Id} em ({p.GridX:F1},{p.GridY:F1}) -> tile ({gx},{gy}) elev=0 role={p.Role}");
                }
            }

            Assert.IsEmpty(submerged,
                "Props centralizados dentro de bacias de agua (elev == 0), incluindo minecart/cristais submersos:\n"
                + string.Join("\n", submerged));
        }

        [Test]
        public void Catalog_FloorInlays_HaveNoTallPancakeMeshes_AndDoNotCoverBossEntryCheckpoint()
        {
            var grid = KharDunCenarioCGridData.Build();
            var bossEntryCp = grid.FindSocket("Socket_Checkpoint_BossEntry");
            Assert.IsNotNull(bossEntryCp, "Socket_Checkpoint_BossEntry deve existir.");
            float cpWx = KharDunCenarioCGridData.GridToWorldX(bossEntryCp.GridX);
            float cpWz = KharDunCenarioCGridData.GridToWorldZ(bossEntryCp.GridY);

            var props = KharDunCenarioCEpicDressingCatalog.BuildAllProps();
            var tallInlays = new List<string>();
            var overlappingCp = new List<string>();

            for (int i = 0; i < props.Count; i++)
            {
                var p = props[i];
                if (p.Role != KharDunCenarioCPropRole.FloorInlay) continue;

                float scaledHeight = ComputeScaledFloorInlayHeightMeters(p);
                if (scaledHeight > 1.25f)
                {
                    tallInlays.Add($"{p.Id} (eff='{KharDunCenarioCEpicDressingCatalog.ResolveEffectiveResourcePath(p)}', scaledH={scaledHeight:F2}m > 1.25m)");
                }

                if (string.Equals(p.Id, "Z6_Drive_AltarDaisVestibule", StringComparison.OrdinalIgnoreCase))
                {
                    float pwX = KharDunCenarioCGridData.GridToWorldX(p.GridX);
                    float pwZ = KharDunCenarioCGridData.GridToWorldZ(p.GridY);
                    float dist = (float)Math.Sqrt((pwX - cpWx) * (pwX - cpWx) + (pwZ - cpWz) * (pwZ - cpWz));
                    if (dist < 2.0f)
                    {
                        overlappingCp.Add($"{p.Id} dist={dist:F2}m de Socket_Checkpoint_BossEntry ({bossEntryCp.GridX},{bossEntryCp.GridY})");
                    }
                }
            }

            Assert.IsEmpty(tallInlays,
                "FloorInlay com malha 3D alta que viraria panqueca achatada:\n" + string.Join("\n", tallInlays));
            Assert.IsEmpty(overlappingCp,
                "Z6_Drive_AltarDaisVestibule nao pode ficar como FloorInlay sobre Socket_Checkpoint_BossEntry:\n"
                + string.Join("\n", overlappingCp));
        }

        [Test]
        public void Catalog_HasZeroPropsOnCavernRockCenters_AndCleanRockFootprintClearance()
        {
            var grid = KharDunCenarioCGridData.Build();
            var props = KharDunCenarioCEpicDressingCatalog.BuildAllProps();
            var onRockCenter = new List<string>();
            var marginHits = new List<string>();
            var overlapDetails = new List<string>();
            int totalRockOverlaps = 0;
            int deepRockOverlaps = 0;

            for (int i = 0; i < props.Count; i++)
            {
                var p = props[i];
                int gx = (int)Math.Round(p.GridX);
                int gy = (int)Math.Round(p.GridY);
                if (grid.InBounds(gx, gy) && grid.Kinds[gx, gy] == KharDunCenarioCTileKind.CavernRock)
                    onRockCenter.Add($"{p.Id} ({p.GridX:F1},{p.GridY:F1})");

                if (p.Role == KharDunCenarioCPropRole.FloorInlay) continue;

                float worstGap = ComputeWorstCavernRockObbGap(grid, p);
                if (worstGap < 0f)
                {
                    totalRockOverlaps++;
                    overlapDetails.Add($"{p.Id} role={p.Role} gap={worstGap:F2}m");
                    if (worstGap < -0.50f)
                        deepRockOverlaps++;
                    if (p.Role == KharDunCenarioCPropRole.WaterMargin && worstGap < -0.05f)
                        marginHits.Add($"{p.Id} gap={worstGap:F2}m");
                }
            }

            Assert.IsEmpty(onRockCenter,
                "Props centralizados em CavernRock:\n" + string.Join("\n", onRockCenter));
            Assert.IsEmpty(marginHits,
                "Props WaterMargin invadindo CavernRock:\n" + string.Join("\n", marginHits));
            Assert.LessOrEqual(deepRockOverlaps, 6,
                $"Sobreposicoes profundas com CavernRock (gap < -0.50m) acima do limite: {deepRockOverlaps} > 6.\n"
                + string.Join("\n", overlapDetails));
            Assert.LessOrEqual(totalRockOverlaps, 18,
                $"Total de footprints invadindo CavernRock (gap < 0m) acima do limite: {totalRockOverlaps} > 18.\n"
                + string.Join("\n", overlapDetails));
        }

        // =====================================================================
        // 3) Static source-guard and asset-meta checks
        // =====================================================================

        [Test]
        public void ExpansionBuilder_EmitsFullContinuousFloor_RetiresLegacyFloors_AndGuardsMaterialsAndMagmaFallback()
        {
            string code = StripComments(ReadAssetText("Scripts", "Presentation", "Environment", "KharDunCenarioCExpansionBuilder.cs"));

            string latticeBody = ExtractMethodBody(code, @"\bvoid\s+BuildSculptedFloorLattice\s*\([^)]*\)\s*\{");
            Assert.IsFalse(
                Regex.IsMatch(latticeBody, @"IsInsideLegacyBakedFloor\s*\([^)]*\)\s*\)\s*continue\s*;"),
                "BuildSculptedFloorLattice nao deve mais pular tiles via IsInsideLegacyBakedFloor.");

            Assert.IsTrue(
                Regex.IsMatch(latticeBody, @"\bKharDunTerrainSculptRules\.ComputeSocketFlattenFactor\s*\("),
                "BuildSculptedFloorLattice deve reutilizar KharDunTerrainSculptRules.ComputeSocketFlattenFactor.");
            Assert.IsFalse(
                Regex.IsMatch(code, @"\bfloat\s+ComputeSocketFlattenFactor\s*\("),
                "KharDunCenarioCExpansionBuilder nao deve manter copia privada duplicada de ComputeSocketFlattenFactor.");

            Match avgAssign = Regex.Match(latticeBody, @"=\s*sumY\s*\[[^\]]+\]\s*/\s*countY\s*\[[^\]]+\]\s*;");
            Assert.IsTrue(avgAssign.Success, "BuildSculptedFloorLattice deve calcular a media sumY / countY.");
            string postAverageCode = latticeBody.Substring(avgAssign.Index + avgAssign.Length);
            Assert.IsTrue(
                Regex.IsMatch(postAverageCode, @"Mathf\.Clamp\s*\([^;]*-\s*0\.08f?\s*,\s*0\.08f?\s*\)"),
                "BuildSculptedFloorLattice deve aplicar Mathf.Clamp(..., -0.08f, 0.08f) apos a media sumY / countY.");
            Assert.IsTrue(
                Regex.IsMatch(postAverageCode, @"touchedBoss|bossUniform|IsBossFightCell", RegexOptions.IgnoreCase),
                "Clamp pos-media em BuildSculptedFloorLattice deve ser condicionado aos vertices uniformes de BossFightCell.");
            Assert.IsTrue(
                Regex.IsMatch(postAverageCode, @"latticeY\s*\[[^\]]+\]\s*="),
                "BuildSculptedFloorLattice deve gravar o valor pos-clamp em latticeY.");

            string emitBody = ExtractMethodBody(code, @"\bvoid\s+TryEmitFloorChunk\s*\([^)]*\)\s*\{");
            Assert.IsFalse(
                Regex.IsMatch(emitBody, @"IsInsideLegacyBakedFloor\s*\([^)]*\)\s*\)\s*continue\s*;"),
                "TryEmitFloorChunk nao deve mais pular tiles via IsInsideLegacyBakedFloor.");

            Assert.IsTrue(
                Regex.IsMatch(code, @"CavC_"),
                "KharDunCenarioCExpansionBuilder deve desativar malhas legadas CavC_* de piso.");
            Assert.IsFalse(
                Regex.IsMatch(code, @"if\s*\(\s*n\.StartsWith\(""CavC_CavernRock_"",\s*StringComparison\.Ordinal\)\s*\|\|\s*n\.StartsWith\(""CavC_MagmaRift"",\s*StringComparison\.Ordinal\)\s*\)\s*\{\s*tr\.gameObject\.SetActive\(false\);\s*continue;\s*\}"),
                "ClearLegacyWesternBoundaryAndOldBoss deve aposentar todos os pisos CavC_* legados, nao apenas CavernRock e MagmaRift.");

            string scenePath = AssetPath("Scenes", "Scene_KharDun_CenarioC.unity");
            Assert.IsTrue(File.Exists(scenePath), $"Cena ausente: {scenePath}");
            string sceneText = File.ReadAllText(scenePath);
            var sceneCavCNames = new HashSet<string>(StringComparer.Ordinal);
            foreach (Match m in Regex.Matches(sceneText, @"m_Name:\s*(CavC_\S+)", RegexOptions.CultureInvariant))
                sceneCavCNames.Add(m.Groups[1].Value);
            Assert.Greater(sceneCavCNames.Count, 0, "Nenhum objeto CavC_* encontrado em Scene_KharDun_CenarioC.unity.");

            Match prefixDecl = Regex.Match(code, @"\bstring\[\]\s+LegacyCavCFloorPrefixes\s*=\s*(?:new\s*(?:string\s*)?\[\s*\]\s*)?\{", RegexOptions.CultureInvariant);
            Assert.IsTrue(prefixDecl.Success, "Array LegacyCavCFloorPrefixes nao encontrado em KharDunCenarioCExpansionBuilder.cs.");
            string prefixBlock = ExtractBraceBlock(code, code.IndexOf('{', prefixDecl.Index));
            var prefixes = new List<string>();
            foreach (Match m in Regex.Matches(prefixBlock, @"""([^""]+)""", RegexOptions.CultureInvariant))
                prefixes.Add(m.Groups[1].Value);
            Assert.Greater(prefixes.Count, 0, "LegacyCavCFloorPrefixes nao pode estar vazio.");

            var uncoveredCavCNames = new List<string>();
            foreach (string cavName in sceneCavCNames)
            {
                bool matched = false;
                for (int i = 0; i < prefixes.Count; i++)
                {
                    if (cavName.StartsWith(prefixes[i], StringComparison.Ordinal))
                    {
                        matched = true;
                        break;
                    }
                }
                if (!matched)
                    uncoveredCavCNames.Add(cavName);
            }
            uncoveredCavCNames.Sort(StringComparer.Ordinal);
            Assert.IsEmpty(
                uncoveredCavCNames,
                "Objetos CavC_* da cena sem prefixo correspondente em LegacyCavCFloorPrefixes:\n"
                + string.Join("\n", uncoveredCavCNames));

            Assert.IsTrue(
                Regex.IsMatch(code, @"""EnvF1_ChaoForaDoGrid"""),
                "KharDunCenarioCExpansionBuilder deve desativar EnvF1_ChaoForaDoGrid.");

            Assert.IsTrue(
                Regex.IsMatch(code, @"\bEnsureEnvironmentKitMaterialsHaveTextures\s*\("),
                "KharDunCenarioCExpansionBuilder deve chamar EnsureEnvironmentKitMaterialsHaveTextures.");

            string vaelMoraBody = ExtractMethodBody(code, @"\bbool\s+ApplyVaelMoraMapPiecePbr\s*\([^)]*\)\s*\{");
            Assert.IsFalse(
                Regex.IsMatch(vaelMoraBody, @"0\.92f?"),
                "ApplyVaelMoraMapPiecePbr nao deve mais hardcodar smoothness 0.92f em pedra.");

            string stoneMatBody = ExtractMethodBody(code, @"\bMaterial\s+CreateCavernStoneFloorMaterial\s*\([^)]*\)\s*\{");
            Assert.IsTrue(
                Regex.IsMatch(stoneMatBody, @"\.SetColor\s*\(\s*""_CavernTint""\s*,\s*Color\.white\s*\)"),
                "CreateCavernStoneFloorMaterial deve definir _CavernTint como Color.white.");
            Assert.IsFalse(
                Regex.IsMatch(stoneMatBody, @"\.SetColor\s*\(\s*""_CavernTint""\s*,(?!\s*Color\.white\s*\))"),
                "CreateCavernStoneFloorMaterial nao deve aplicar tint nao-branco em _CavernTint.");

            string bossMatBody = ExtractMethodBody(code, @"\bMaterial\s+CreateBossCitadelFloorMaterial\s*\([^)]*\)\s*\{");
            Assert.IsTrue(
                Regex.IsMatch(bossMatBody, @"\.SetColor\s*\(\s*""_CavernTint""\s*,\s*Color\.white\s*\)"),
                "CreateBossCitadelFloorMaterial deve definir _CavernTint como Color.white.");
            Assert.IsFalse(
                Regex.IsMatch(bossMatBody, @"\.SetColor\s*\(\s*""_CavernTint""\s*,(?!\s*Color\.white\s*\))"),
                "CreateBossCitadelFloorMaterial nao deve aplicar tint nao-branco em _CavernTint.");

            string magmaBody = ExtractMethodBody(code, @"\bMaterial\s+CreateMagmaRiftMaterial\s*\([^)]*\)\s*\{");
            Assert.IsTrue(
                Regex.IsMatch(magmaBody, @"Resources\.Load<Shader>\s*\(\s*""Shaders/Environment/PD_KharDunMagma""\s*\)"),
                "CreateMagmaRiftMaterial deve ter fallback Resources.Load<Shader>(\"Shaders/Environment/PD_KharDunMagma\").");
        }

        [Test]
        public void EdgeOccluderFader_GuardsShadowsOnlyCapture_SkipsInactive_AndKeepsLayer2TightRadius()
        {
            string code = StripComments(ReadAssetText("Scripts", "Presentation", "Environment", "KharDunEdgeOccluderFader.cs"));

            Assert.IsTrue(
                Regex.IsMatch(code, @"\bconst\s+int\s+OccluderLayer\s*=\s*2\s*;"),
                "KharDunEdgeOccluderFader deve manter OccluderLayer = 2.");

            Match radiusMatch = Regex.Match(code, @"\bpublic\s+float\s+CastRadius\s*=\s*(\d+(?:\.\d+)?)\s*f?\s*;");
            Assert.IsTrue(radiusMatch.Success, "Campo CastRadius nao encontrado.");
            float castRadius = ParseInvariantFloat(radiusMatch.Groups[1].Value);
            Assert.Greater(castRadius, 0f, "CastRadius deve ser > 0.");
            Assert.LessOrEqual(castRadius, 0.42f, $"CastRadius deve ser <= 0.42f (atual: {castRadius}f).");

            Assert.IsTrue(
                Regex.IsMatch(code, @"\bpublic\s+static\s+bool\s+IsRendererManagedByActiveFader\s*\("),
                "KharDunEdgeOccluderFader deve expor public static bool IsRendererManagedByActiveFader.");

            string rebuildBody = ExtractMethodBody(code, @"\bvoid\s+RebuildCache\s*\([^)]*\)\s*\{");
            Assert.IsTrue(
                Regex.IsMatch(rebuildBody, @"ShadowCastingMode\.ShadowsOnly") &&
                Regex.IsMatch(rebuildBody, @"ShadowCastingMode\.On"),
                "RebuildCache deve impedir gravar ShadowCastingMode.ShadowsOnly em _originalModes, restaurando para On.");
            Assert.IsTrue(
                Regex.IsMatch(rebuildBody, @"!\s*r\.gameObject\.activeInHierarchy"),
                "RebuildCache deve ignorar renderers inativos (!r.gameObject.activeInHierarchy).");
        }

        [Test]
        public void CameraCollisionRules_GuardsShadowsOnly_AndDefersToEdgeOccluderFader()
        {
            string code = StripComments(ReadAssetText("Scripts", "Presentation", "CameraCollisionRules.cs"));

            Assert.IsTrue(
                Regex.IsMatch(code, @"\bKharDunEdgeOccluderFader\.IsRendererManagedByActiveFader\s*\("),
                "SmartCameraOccluderFader deve respeitar KharDunEdgeOccluderFader.IsRendererManagedByActiveFader.");
            Assert.IsTrue(
                Regex.IsMatch(code, @"r\.shadowCastingMode\s*==\s*ShadowCastingMode\.ShadowsOnly\s*\?\s*ShadowCastingMode\.On") ||
                Regex.IsMatch(code, @"ShadowCastingMode\.ShadowsOnly[^;]*ShadowCastingMode\.On"),
                "CameraCollisionRules deve impedir snapshot de ShadowCastingMode.ShadowsOnly como modo original.");
            Assert.IsTrue(
                Regex.IsMatch(code, @"!\s*r\.gameObject\.activeInHierarchy"),
                "CameraCollisionRules deve ignorar renderers inativos.");
        }

        [Test]
        public void EnclosureController_UsesSmallChunks_CleansCenarioCEdgeWalls_AndCoversFullAbyss()
        {
            string code = StripComments(ReadAssetText("Scripts", "Presentation", "Environment", "KharDunCavernEnclosureController.cs"));

            Match chunkMatch = Regex.Match(code, @"\bconst\s+int\s+ChunkSizeCells\s*=\s*(\d+)\s*;");
            Assert.IsTrue(chunkMatch.Success, "Constante ChunkSizeCells nao encontrada.");
            int chunkSize = int.Parse(chunkMatch.Groups[1].Value, CultureInfo.InvariantCulture);
            Assert.GreaterOrEqual(chunkSize, 1, "ChunkSizeCells deve ser >= 1.");
            Assert.LessOrEqual(chunkSize, 4, $"ChunkSizeCells deve ser <= 4 (atual: {chunkSize}).");

            string cleanupBody = ExtractMethodBody(code, @"\bvoid\s+HideBrokenCenarioBLegacyWallRenderers\s*\([^)]*\)\s*\{");
            Assert.IsTrue(
                Regex.IsMatch(cleanupBody, @"FindObjectsInactive\.Include"),
                "Limpeza de bordas legadas deve usar FindObjectsInactive.Include.");
            Assert.IsTrue(
                Regex.IsMatch(cleanupBody, @"Edge_cave_wall_") && Regex.IsMatch(cleanupBody, @"Edge_prop_"),
                "Limpeza de bordas legadas deve cobrir Edge_cave_wall_* e Edge_prop_* no Cenario C.");
            Assert.IsTrue(
                Regex.IsMatch(cleanupBody, @"""EnvF1_ChaoForaDoGrid"""),
                "Limpeza de bordas legadas deve desativar EnvF1_ChaoForaDoGrid.");

            Assert.IsFalse(
                Regex.IsMatch(code, @"if\s*\(\s*isCenarioB\s*\)\s*\{?\s*HideBrokenCenarioBLegacyWallRenderers\s*\("),
                "HideBrokenCenarioBLegacyWallRenderers nao pode ficar restrito apenas a isCenarioB.");

            string abyssBody = ExtractMethodBody(code, @"\bvoid\s+ComputeAbyssBounds\s*\([^)]*\)\s*\{");
            Assert.IsTrue(
                Regex.IsMatch(abyssBody, @"-280(?:\.0+)?f?") &&
                Regex.IsMatch(abyssBody, @"-120(?:\.0+)?f?") &&
                Regex.IsMatch(abyssBody, @"\b180(?:\.0+)?f?"),
                "ComputeAbyssBounds deve cobrir a extensao completa do mapa 180x74 (X em [-280..180], Z em [-120..180]).");
            Assert.IsTrue(
                Regex.IsMatch(code, @"""KharDun_CenC_DeepBedrock_Skirt"""),
                "EnclosureController deve tratar KharDun_CenC_DeepBedrock_Skirt.");
        }

        [Test]
        public void MissingTextureSanitizer_RepairsSlotsIndividually_WithoutBlindOverwrite()
        {
            string code = StripComments(ReadAssetText("Scripts", "Presentation", "Environment", "KharDunMissingTextureSanitizer.cs"));
            string runOnceBody = ExtractMethodBody(code, @"\bint\s+RunOnce\s*\([^)]*\)\s*\{");

            Assert.IsFalse(
                Regex.IsMatch(runOnceBody, @"for\s*\(\s*int\s+\w+\s*=\s*0\s*;\s*\w+\s*<\s*slots\s*;\s*\w+\+\+\s*\)\s*outMats\[\w+\]\s*=\s*replacement\s*;"),
                "RunOnce nao deve sobrescrever cegamente todos os slots com replacement.");
            Assert.IsTrue(
                Regex.IsMatch(runOnceBody, @"Array\.Copy\s*\(\s*mats\s*,\s*outMats\s*,\s*mats\.Length\s*\)"),
                "RunOnce deve copiar os slots originais para preservar materiais saudaveis.");
            Assert.IsTrue(
                Regex.IsMatch(runOnceBody, @"outMats\[m\]\s*=\s*replacement\s*;"),
                "RunOnce deve substituir apenas o slot defeituoso individualmente (outMats[m] = replacement).");
            Assert.IsTrue(
                Regex.IsMatch(runOnceBody, @"\bShouldSkipSlot\s*\("),
                "RunOnce deve avaliar cada slot via ShouldSkipSlot.");
        }

        [Test]
        public void Phase1EnvironmentPassEdges_ClampsMaxYStretch()
        {
            string code = StripComments(ReadAssetText("Scripts", "Editor", "KharDunPhase1EnvironmentPass.Edges.cs"));

            Match stretchMatch = Regex.Match(code, @"\bpublic\s+float\s+MaxYStretch\s*=\s*(\d+(?:\.\d+)?)\s*f?\s*;");
            Assert.IsTrue(stretchMatch.Success, "Campo MaxYStretch nao encontrado.");
            float maxYStretch = ParseInvariantFloat(stretchMatch.Groups[1].Value);
            Assert.GreaterOrEqual(maxYStretch, 1.0f, "MaxYStretch deve ser >= 1.0f.");
            Assert.LessOrEqual(maxYStretch, 1.25f, $"MaxYStretch deve ser <= 1.25f (atual: {maxYStretch}f).");
        }

        [Test]
        public void KharDunCaveWallAndCliffAssets_HaveValidMatsAndExternalObjectRemaps()
        {
            string straightMatPath = AssetPath("Resources", "Materials", "KharDun", "Prop_cave_wall_straight_01.mat");
            string cliffMatPath = AssetPath("Resources", "Materials", "KharDun", "Prop_cavern_obsidian_cliff_a.mat");
            Assert.IsTrue(File.Exists(straightMatPath), $"Material ausente: {straightMatPath}");
            Assert.IsTrue(File.Exists(cliffMatPath), $"Material ausente: {cliffMatPath}");
            Assert.Greater(new FileInfo(straightMatPath).Length, 0L, "Prop_cave_wall_straight_01.mat vazio.");
            Assert.Greater(new FileInfo(cliffMatPath).Length, 0L, "Prop_cavern_obsidian_cliff_a.mat vazio.");

            string straightMatGuid = ReadMetaGuid("Resources", "Materials", "KharDun", "Prop_cave_wall_straight_01.mat.meta");
            string cliffMatGuid = ReadMetaGuid("Resources", "Materials", "KharDun", "Prop_cavern_obsidian_cliff_a.mat.meta");
            Assert.AreNotEqual(straightMatGuid, cliffMatGuid, "GUIDs dos dois materiais devem ser distintos.");

            string straightFbxMeta = ReadAssetText("Resources", "Models", "KharDun", "cave_wall_straight_01.fbx.meta");
            Assert.IsFalse(
                Regex.IsMatch(straightFbxMeta, @"externalObjects:\s*\{\s*\}"),
                "cave_wall_straight_01.fbx.meta nao pode ter externalObjects vazio.");

            Match extSection = Regex.Match(straightFbxMeta, @"externalObjects:\s*(.*?)\n\s*materials:", RegexOptions.Singleline);
            Assert.IsTrue(extSection.Success, "Bloco externalObjects nao encontrado em cave_wall_straight_01.fbx.meta.");
            Match straightRemapGuid = ExternalObjectGuidRegex.Match(extSection.Groups[1].Value);
            Assert.IsTrue(straightRemapGuid.Success, "GUID de material nao encontrado em externalObjects de cave_wall_straight_01.fbx.meta.");
            Assert.AreEqual(straightMatGuid, straightRemapGuid.Groups[1].Value,
                "cave_wall_straight_01.fbx.meta deve mapear para Prop_cave_wall_straight_01.mat.");

            string cliffFbxMeta = ReadAssetText("Resources", "Models", "KharDun", "cavern_obsidian_cliff_a.fbx.meta");
            Match cliffExtSection = Regex.Match(cliffFbxMeta, @"externalObjects:\s*(.*?)\n\s*materials:", RegexOptions.Singleline);
            Assert.IsTrue(cliffExtSection.Success, "Bloco externalObjects nao encontrado em cavern_obsidian_cliff_a.fbx.meta.");
            Match cliffRemapGuid = ExternalObjectGuidRegex.Match(cliffExtSection.Groups[1].Value);
            Assert.IsTrue(cliffRemapGuid.Success, "GUID de material nao encontrado em externalObjects de cavern_obsidian_cliff_a.fbx.meta.");
            Assert.AreEqual(cliffMatGuid, cliffRemapGuid.Groups[1].Value,
                "cavern_obsidian_cliff_a.fbx.meta deve mapear para Prop_cavern_obsidian_cliff_a.mat.");
        }
    }
}
