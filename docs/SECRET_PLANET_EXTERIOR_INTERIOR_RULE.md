# Regra Obrigatória — Coerência Visual Exterior ↔ Interior do Planeta Secreto (`planet_secret_aether`)

> **REGRA DEFINIDA PELO DIRETOR (NÃO QUEBRAR):**
> **Todas as texturas usadas para construir o Planeta Secreto por FORA (órbita no Mapa Estelar) DEVEM ser exatamente as mesmas reutilizadas para construir o planeta por DENTRO (mapa explorável, chão, falésias, fendas de plasma, céu/auroras e altar do Arconte do Éter), garantindo 100% de compatibilidade visual entre exterior e interior.**

---

## 1. Kit Oficial Único de Texturas Compartilhadas (`Resources/Textures/Planets/SecretPlanet/`)

Fonte canônica em código: `Game/Assets/Scripts/Core/Cosmos/SecretPlanetBiomeRegistry.cs` (`SecretPlanetBiomeRegistry.SharedExteriorInteriorTexturePaths`) e fábrica única `Game/Assets/Scripts/Presentation/SecretPlanetMaterialFactory.cs`.

| Textura Compartilhada (`Resources/Textures/Planets/SecretPlanet/`) | Origem (`PLANETA SECRETO/TEXTURAS/`) | Uso no **EXTERIOR (Órbita)** | Uso Obrigatório no **INTERIOR (Mapa)** |
| :--- | :--- | :--- | :--- |
| `secret_planet_crust_albedo.png` (`1024×1024`, RGB+Smoothness) | Derivada de `Grayscale_jagged_fracture` + paleta `Cosmic_plasma` + `VFX_flow_noise` | Placas tectônicas de obsidiana-índigo fraturada e fragmentos flutuantes | **Chão principal, rochas, falésias e pilares** do mapa interior |
| `secret_planet_crust_normal.png` (`1024×1024`, NormalMap) | Derivada de `Grayscale_jagged_fracture` | Relevo micro-rochoso e sulcos profundos nas placas externas | **Normal Map oficial** do solo e paredões rochosos internos |
| `secret_planet_crust_mask.png` (`1024×1024`, Linear RGB) | `Grayscale_jagged_fracture_texture` (`R`=fendas, `G`=borda quente, `B`=ruído) | Controla onde o plasma cósmico vaza pelas fissuras da crosta | Controla **rachaduras incandescentes no chão e paredes** do interior |
| `secret_planet_plasma_core.png` (`1024×1024`, sRGB) | `Cosmic_plasma_texture_map_194fcd95.jpg` | Núcleo vivo dourado-magenta-violeta brilhando entre as placas partidas | **Rios, crateras, fendas abissais e coração de éter** no interior |
| `secret_planet_flow_energy.png` (`1024×1024`, sRGB) | `VFX_flow_noise_texture_streaks_e950460e.jpg` | Correntes animadas deslizando sobre o núcleo e fissuras | **Fluxo animado das fendas no piso + correntes de éter no céu** |
| `secret_planet_plasma_ribbon.png` (`1376×768`, RGBA32) | `Cosmic_plasma_flame_ribbon_sweeping_7c044a6b.jpg` | 2 faixas/coroas inclinadas de plasma girando ao redor do planeta | **Auroras cósmicas no céu + barreiras/vórtices de energia** no interior |
| `secret_planet_orbital_ring.png` (`1024×1024`, RGBA32) | `Orbital_scanner_ring_UI_7ba36c5c.jpg` | Anel orbital holográfico dourado-ciano no plano equatorial | **Selo rúnico/altar circular gigante** do Arconte do Éter no chão do interior |

*(Mapa auxiliar exclusivo da malha externa: `secret_planet_ao_cavity.png`, assado em Cycles sobre `planet_secret_aether.fbx` contendo `R`=profundidade radial, `G`=Cycles AO, `B`=parede de fratura.)*

---

## 2. Como Aplicar no Interior (1 Chamada — Zero Divergência)

O shader **`PD_SecretPlanetAether.shader`** já possui o modo duplo `_UseWorldSpaceTriplanar`:
- `_UseWorldSpaceTriplanar = 0` → **Exterior orbital** (`SecretPlanetMaterialFactory.CreateExteriorMaterial(...)`), projeção triplanar em Object-Space + cavidade assada.
- `_UseWorldSpaceTriplanar = 1` → **Interior explorável** (`SecretPlanetMaterialFactory.CreateInteriorTerrainMaterial(...)`), projeção triplanar em **World-Space** usando **exatamente o mesmo kit de texturas** sem emendas em terrenos, rochas e ilhas flutuantes!

E para auroras/altar do interior:
- `SecretPlanetMaterialFactory.CreatePlasmaRibbonMaterial(...)`
- `SecretPlanetMaterialFactory.CreateOrbitalRingMaterial(...)`
