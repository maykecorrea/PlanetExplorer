using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Farming;
using PlanetDiscover.Core.World;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Gera texturas e sprites 16-bit nítidos (FilterMode.Point, estilo Super Nintendo Full HD)
    /// em tempo real para terrenos, cultivos, animais, personagens, monstros, base e planetas.
    /// </summary>
    public class PixelArtGenerator
    {
        private readonly Dictionary<string, Texture2D> _textures = new Dictionary<string, Texture2D>();

        public Texture2D GetGroundTexture(GroundType ground)
        {
            string key = $"ground_{ground}";
            if (_textures.TryGetValue(key, out var cached)) return cached;

            var tex = NewPointTex(16, 16);
            switch (ground)
            {
                case GroundType.Grass:
                    FillChecker(tex, Hex("#3e8948"), Hex("#489c52"), Hex("#63c74d"), 0.14f);
                    break;
                case GroundType.Soil:
                    FillFurrows(tex, Hex("#8a5a36"), Hex("#6b4226"));
                    break;
                case GroundType.IrrigatedSoil:
                    FillFurrows(tex, Hex("#4d2e1b"), Hex("#361f12"));
                    break;
                case GroundType.Sand:
                    FillChecker(tex, Hex("#e4c97a"), Hex("#d8ba68"), Hex("#f5dfa1"), 0.12f);
                    break;
                case GroundType.Stone:
                    FillChecker(tex, Hex("#68707d"), Hex("#5a616d"), Hex("#8891a1"), 0.18f);
                    break;
                case GroundType.Water:
                    FillWaves(tex, Hex("#2468a6"), Hex("#3282c9"), Hex("#8bd2ff"));
                    break;
                case GroundType.LavaCrust:
                    FillChecker(tex, Hex("#3b1d1e"), Hex("#4e2422"), Hex("#ff6a1a"), 0.20f);
                    break;
                default: // CrystalFloor
                    FillChecker(tex, Hex("#425c8f"), Hex("#4f6ea8"), Hex("#7be6ff"), 0.16f);
                    break;
            }
            tex.Apply();
            _textures[key] = tex;
            return tex;
        }

        public Texture2D GetCropTexture(string cropId, int stage)
        {
            string key = $"crop_{cropId}_{stage}";
            if (_textures.TryGetValue(key, out var cached)) return cached;

            var tex = NewPointTex(16, 16, clear: true);
            Color leaf = stage == -1 ? Hex("#7d6b47") : Hex("#45a849");
            Color darkLeaf = stage == -1 ? Hex("#52452d") : Hex("#266b2c");

            Color fruit = Hex("#f5c242");
            if (cropId == "turnip") fruit = Hex("#e9dff5");
            else if (cropId == "moonwheat") fruit = Hex("#f2d06b");
            else if (cropId == "solarpepper") fruit = Hex("#ff4d2e");
            else if (cropId == "crystalberry") fruit = Hex("#4ce6ff");

            if (stage == 0)
            {
                // Sementinhas recém-plantadas
                DrawDot(tex, 5, 3, Hex("#d8b679"));
                DrawDot(tex, 10, 4, Hex("#d8b679"));
                DrawDot(tex, 8, 2, Hex("#a67c46"));
            }
            else if (stage == 1)
            {
                // Broto inicial
                DrawRect(tex, 7, 1, 2, 5, darkLeaf);
                DrawRect(tex, 5, 5, 3, 2, leaf);
                DrawRect(tex, 9, 6, 3, 2, leaf);
            }
            else if (stage == 2)
            {
                // Planta média
                DrawRect(tex, 7, 1, 2, 8, darkLeaf);
                DrawRect(tex, 4, 6, 4, 3, leaf);
                DrawRect(tex, 8, 7, 4, 3, leaf);
                DrawRect(tex, 6, 9, 4, 2, leaf);
            }
            else if (stage == -1)
            {
                // Murcha
                DrawRect(tex, 7, 1, 2, 6, darkLeaf);
                DrawRect(tex, 4, 3, 3, 2, leaf);
                DrawRect(tex, 9, 2, 3, 2, leaf);
            }
            else
            {
                // Maduro com fruto vibrante
                DrawRect(tex, 7, 1, 2, 8, darkLeaf);
                DrawRect(tex, 4, 5, 8, 4, leaf);
                DrawRect(tex, 5, 8, 6, 5, fruit);
                DrawDot(tex, 6, 11, Color.white);
            }

            tex.Apply();
            _textures[key] = tex;
            return tex;
        }

        public Texture2D GetUnitTexture(bool isPlayer, JobType job, string speciesId = null)
        {
            bool isHumanUnit = isPlayer || string.IsNullOrEmpty(speciesId);
            string key = isHumanUnit ? $"{(isPlayer ? "hero" : "rival")}_{job}" : $"monster_{speciesId}";
            if (_textures.TryGetValue(key, out var cached)) return cached;

            var tex = NewPointTex(16, 20, clear: true);

            if (isHumanUnit)
            {
                Color tunic = isPlayer ? Hex("#3b82f6") : Hex("#dc2626");
                Color trim = isPlayer ? Hex("#facc15") : Hex("#f97316");
                if (job == JobType.Vanguard) { tunic = isPlayer ? Hex("#b91c1c") : Hex("#7f1d1d"); trim = Hex("#cbd5e1"); }
                else if (job == JobType.BioMage) { tunic = isPlayer ? Hex("#6d28d9") : Hex("#9d174d"); trim = Hex("#38bdf8"); }
                else if (job == JobType.StarRanger) { tunic = isPlayer ? Hex("#15803d") : Hex("#854d0e"); trim = Hex("#fde047"); }
                else if (job == JobType.Engineer) { tunic = Hex("#c2410c"); trim = Hex("#94a3b8"); }
                else if (job == JobType.StarPaladin) { tunic = Hex("#f8fafc"); trim = Hex("#fbbf24"); }
                else if (job == JobType.VoidChronomancer) { tunic = Hex("#312e81"); trim = Hex("#22d3ee"); }

                if (!isPlayer)
                {
                    // Capa carmesim para distinguir facilmente o time rival no PvP
                    DrawRect(tex, 2, 3, 12, 8, Hex("#450a0a"));
                }

                // Botas e pernas
                DrawRect(tex, 5, 1, 2, 3, Hex("#334155"));
                DrawRect(tex, 9, 1, 2, 3, Hex("#334155"));
                // Túnica + Capa 16-bit
                DrawRect(tex, 4, 4, 8, 7, tunic);
                DrawRect(tex, 3, 5, 10, 2, trim);
                // Cabeça + Olhos expressivos estilo SNES
                DrawRect(tex, 5, 11, 6, 6, Hex("#fde2c4"));
                DrawRect(tex, 4, 15, 8, 3, Hex("#1e293b")); // cabelo/capacete
                DrawDot(tex, 6, 13, Hex("#0f172a"));
                DrawDot(tex, 9, 13, Hex("#0f172a"));
                // Arma/Cajado na mão
                DrawRect(tex, 13, 4, 2, 11, trim);
            }
            else
            {
                Color body = Hex("#4ade80");
                Color eye = Hex("#dc2626");
                if (speciesId == "crystal_crab") { body = Hex("#38bdf8"); eye = Hex("#fef08a"); }
                else if (speciesId == "magma_stalker") { body = Hex("#ef4444"); eye = Hex("#fde047"); }
                else if (speciesId == "tide_weaver") { body = Hex("#0ea5e9"); eye = Hex("#f472b6"); }
                else if (speciesId == "void_beetle") { body = Hex("#7e22ce"); eye = Hex("#22d3ee"); }

                DrawRect(tex, 3, 2, 10, 8, body);
                DrawRect(tex, 4, 10, 8, 3, Color.Lerp(body, Color.white, 0.25f));
                DrawRect(tex, 2, 1, 3, 3, Color.Lerp(body, Color.black, 0.3f));
                DrawRect(tex, 11, 1, 3, 3, Color.Lerp(body, Color.black, 0.3f));
                DrawDot(tex, 6, 7, eye);
                DrawDot(tex, 9, 7, eye);
            }

            tex.Apply();
            _textures[key] = tex;
            return tex;
        }

        public Texture2D GetAnimalTexture(AnimalSpecies species)
        {
            string key = $"animal_{species}";
            if (_textures.TryGetValue(key, out var cached)) return cached;

            var tex = NewPointTex(16, 16, clear: true);
            if (species == AnimalSpecies.Moowarp)
            {
                DrawRect(tex, 3, 3, 10, 7, Hex("#f8fafc"));
                DrawRect(tex, 5, 5, 3, 3, Hex("#334155"));
                DrawRect(tex, 10, 6, 4, 5, Hex("#f8fafc"));
                DrawRect(tex, 4, 1, 2, 2, Hex("#475569"));
                DrawRect(tex, 10, 1, 2, 2, Hex("#475569"));
                DrawDot(tex, 12, 9, Hex("#0f172a"));
            }
            else if (species == AnimalSpecies.CrystalHen)
            {
                DrawRect(tex, 4, 3, 8, 7, Hex("#bae6fd"));
                DrawRect(tex, 6, 10, 3, 2, Hex("#ef4444"));
                DrawDot(tex, 12, 8, Hex("#f59e0b"));
                DrawDot(tex, 10, 9, Hex("#0f172a"));
            }
            else
            {
                DrawRect(tex, 3, 3, 10, 8, Hex("#e9d5ff"));
                DrawRect(tex, 10, 5, 4, 4, Hex("#4c1d95"));
                DrawDot(tex, 12, 7, Color.white);
            }

            tex.Apply();
            _textures[key] = tex;
            return tex;
        }

        public Texture2D GetStructureOrResourceTexture(string id)
        {
            string key = $"prop_{id}";
            if (_textures.TryGetValue(key, out var cached)) return cached;

            var tex = NewPointTex(24, 24, clear: true);
            if (id == "tree")
            {
                DrawRect(tex, 10, 1, 4, 9, Hex("#6b4226"));
                DrawRect(tex, 4, 9, 16, 10, Hex("#266b2c"));
                DrawRect(tex, 6, 11, 12, 9, Hex("#45a849"));
            }
            else if (id == "bridge")
            {
                DrawRect(tex, 1, 2, 22, 20, Hex("#7c4a21"));
                for (int y = 4; y < 20; y += 5)
                    DrawRect(tex, 2, y, 20, 2, Hex("#4d2c12"));
            }
            else if (id == "rock_pillar")
            {
                DrawRect(tex, 5, 1, 14, 16, Hex("#525866"));
                DrawRect(tex, 7, 3, 10, 12, Hex("#7c8599"));
            }
            else if (id == "base_hub")
            {
                DrawRect(tex, 2, 1, 20, 13, Hex("#cbd5e1"));
                DrawRect(tex, 1, 13, 22, 8, Hex("#dc2626"));
                DrawRect(tex, 9, 1, 6, 8, Hex("#451a03"));
                DrawRect(tex, 4, 6, 4, 4, Hex("#38bdf8"));
                DrawRect(tex, 16, 6, 4, 4, Hex("#38bdf8"));
            }
            else if (id == "barn_building")
            {
                DrawRect(tex, 2, 1, 20, 11, Hex("#9a3412"));
                DrawRect(tex, 1, 12, 22, 8, Hex("#f59e0b"));
                DrawRect(tex, 8, 1, 8, 8, Hex("#431407"));
            }
            else if (id == "starship_pad")
            {
                DrawRect(tex, 2, 2, 20, 4, Hex("#475569"));
                DrawRect(tex, 5, 6, 14, 9, Hex("#e2e8f0"));
                DrawRect(tex, 8, 14, 8, 7, Hex("#38bdf8"));
                DrawRect(tex, 6, 4, 4, 3, Hex("#f97316"));
                DrawRect(tex, 14, 4, 4, 3, Hex("#f97316"));
            }
            else if (id == "planetary_mine")
            {
                // Entrada de Mina Planetária 16-bit com trilhos e cristais
                DrawRect(tex, 2, 1, 20, 15, Hex("#475569"));
                DrawRect(tex, 4, 15, 16, 5, Hex("#64748b"));
                DrawRect(tex, 6, 1, 12, 10, Hex("#0f172a")); // túnel escuro
                DrawRect(tex, 5, 10, 14, 2, Hex("#b45309")); // viga de madeira/metal
                DrawRect(tex, 5, 1, 2, 9, Hex("#b45309"));
                DrawRect(tex, 17, 1, 2, 9, Hex("#b45309"));
                DrawRect(tex, 18, 4, 3, 5, Hex("#38bdf8")); // cristal/mineral brilhante
                DrawRect(tex, 3, 4, 2, 4, Hex("#4ade80"));  // matéria orgânica
            }
            else if (id == "miner_robot")
            {
                DrawRect(tex, 6, 2, 12, 12, Hex("#94a3b8"));
                DrawRect(tex, 8, 14, 8, 5, Hex("#cbd5e1"));
                DrawRect(tex, 9, 16, 6, 2, Hex("#38bdf8")); // visor LED
                DrawRect(tex, 4, 5, 2, 6, Hex("#f59e0b"));  // broca de mineração
                DrawRect(tex, 18, 5, 2, 6, Hex("#f59e0b"));
            }
            else if (id == "miner_being")
            {
                DrawRect(tex, 6, 2, 12, 11, Hex("#22c55e"));
                DrawRect(tex, 7, 13, 10, 6, Hex("#4ade80"));
                DrawDot(tex, 9, 16, Hex("#0f172a"));
                DrawDot(tex, 14, 16, Hex("#0f172a"));
                DrawRect(tex, 17, 5, 3, 8, Hex("#eab308")); // picareta bio-mineral
            }
            else if (id == "barracks_factory")
            {
                // Quartel & Fábrica de Tropas (barracks_factory)
                DrawRect(tex, 2, 1, 20, 14, Hex("#334155"));
                DrawRect(tex, 3, 15, 18, 5, Hex("#991b1b")); // telhado militar vermelho
                DrawRect(tex, 8, 1, 8, 9, Hex("#0f172a"));   // portão de saída de tropas
                DrawRect(tex, 4, 7, 3, 5, Hex("#22c55e"));   // tanque de clonagem bio
                DrawRect(tex, 17, 7, 3, 5, Hex("#38bdf8"));  // baia de montagem de mecha
            }
            else if (id == "embassy_comms")
            {
                // Embaixada & Radar Galáctico
                DrawRect(tex, 3, 1, 18, 12, Hex("#e2e8f0"));
                DrawRect(tex, 5, 13, 14, 5, Hex("#1d4ed8"));
                DrawRect(tex, 10, 18, 4, 5, Hex("#94a3b8")); // antena radar
                DrawRect(tex, 8, 21, 8, 2, Hex("#38bdf8"));
            }
            else if (id == "drop_bio_orb")
            {
                // Bola Biológica (deixada após 3 rounds sem reviver -> dá recursos)
                DrawRect(tex, 6, 3, 12, 12, Hex("#16a34a"));
                DrawRect(tex, 8, 5, 8, 8, Hex("#4ade80"));
                DrawRect(tex, 9, 8, 4, 4, Hex("#bbf7d0"));
            }
            else if (id == "drop_loot_chest")
            {
                // Baú de Combate (deixado após 3 rounds sem reviver -> dá itens/ouro)
                DrawRect(tex, 4, 2, 16, 11, Hex("#92400e"));
                DrawRect(tex, 4, 8, 16, 2, Hex("#facc15"));
                DrawRect(tex, 10, 6, 4, 4, Hex("#fef08a"));
            }
            else if (id == "OreVein" || id == "CrystalCluster" || id == "FallenMeteor" || id == "WildHerb")
            {
                Color c = id == "CrystalCluster" ? Hex("#38bdf8") :
                          id == "FallenMeteor" ? Hex("#fb923c") :
                          id == "WildHerb" ? Hex("#4ade80") : Hex("#94a3b8");
                DrawRect(tex, 6, 1, 12, 8, Hex("#475569"));
                DrawRect(tex, 8, 5, 4, 10, c);
                DrawRect(tex, 13, 4, 4, 8, Color.Lerp(c, Color.white, 0.35f));
            }
            else
            {
                DrawRect(tex, 4, 1, 16, 16, Hex("#94a3b8"));
            }

            tex.Apply();
            _textures[key] = tex;
            return tex;
        }

        public Texture2D GetPlanetSphereTexture(PlanetBiome biome, int seed)
        {
            string key = $"planet_{biome}_{seed}";
            if (_textures.TryGetValue(key, out var cached)) return cached;

            var tex = NewPointTex(64, 32);
            Color cA = Hex("#2d6cdf"), cB = Hex("#45a849"), cC = Hex("#e2c779");
            if (biome == PlanetBiome.Oceanic) { cA = Hex("#1d4ed8"); cB = Hex("#38bdf8"); cC = Hex("#bae6fd"); }
            else if (biome == PlanetBiome.Volcanic) { cA = Hex("#291717"); cB = Hex("#7f1d1d"); cC = Hex("#fb923c"); }
            else if (biome == PlanetBiome.Crystalline) { cA = Hex("#312e81"); cB = Hex("#6366f1"); cC = Hex("#67e8f9"); }
            else if (biome == PlanetBiome.Arid) { cA = Hex("#92400e"); cB = Hex("#d97706"); cC = Hex("#fde68a"); }

            for (int y = 0; y < 32; y++)
            {
                for (int x = 0; x < 64; x++)
                {
                    float n = PlanetSurfaceGenerator.Fbm2D(x * 0.14f, y * 0.14f, seed);
                    Color px = n < 0.38f ? cA : n < 0.68f ? cB : cC;
                    tex.SetPixel(x, y, px);
                }
            }

            tex.Apply();
            _textures[key] = tex;
            return tex;
        }

        private static Texture2D NewPointTex(int w, int h, bool clear = false)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            if (clear)
            {
                var empty = new Color[w * h];
                tex.SetPixels(empty);
            }
            return tex;
        }

        private static void FillChecker(Texture2D tex, Color a, Color b, Color accent, float accentChance)
        {
            var rng = new System.Random(17);
            for (int y = 0; y < tex.height; y++)
            {
                for (int x = 0; x < tex.width; x++)
                {
                    Color c = ((x + y) % 2 == 0) ? a : b;
                    if (rng.NextDouble() < accentChance) c = accent;
                    tex.SetPixel(x, y, c);
                }
            }
        }

        private static void FillFurrows(Texture2D tex, Color light, Color dark)
        {
            for (int y = 0; y < tex.height; y++)
            {
                Color c = (y % 4 == 0 || y % 4 == 1) ? dark : light;
                for (int x = 0; x < tex.width; x++)
                    tex.SetPixel(x, y, c);
            }
        }

        private static void FillWaves(Texture2D tex, Color deep, Color mid, Color crest)
        {
            for (int y = 0; y < tex.height; y++)
            {
                for (int x = 0; x < tex.width; x++)
                {
                    Color c = ((y + x / 3) % 4 == 0) ? mid : deep;
                    if (y % 6 == 2 && (x % 8 == 2 || x % 8 == 3)) c = crest;
                    tex.SetPixel(x, y, c);
                }
            }
        }

        private static void DrawRect(Texture2D tex, int x, int y, int w, int h, Color c)
        {
            for (int dy = 0; dy < h; dy++)
            {
                for (int dx = 0; dx < w; dx++)
                {
                    int px = x + dx;
                    int py = y + dy;
                    if (px >= 0 && px < tex.width && py >= 0 && py < tex.height)
                        tex.SetPixel(px, py, c);
                }
            }
        }

        private static void DrawDot(Texture2D tex, int x, int y, Color c) => DrawRect(tex, x, y, 1, 1, c);

        private static Color Hex(string hex)
        {
            return ColorUtility.TryParseHtmlString(hex, out var col) ? col : Color.white;
        }
    }
}
