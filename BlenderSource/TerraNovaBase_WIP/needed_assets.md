# Planet Discover — Base Build Mode: art needed (Google Flow)

Where the files go in Unity: `Game/Assets/Resources/Textures/UI/BaseBuild/<file>.png`. Size: 512x328 px (the palette shows them at 112x72, ratio ~1.55:1), PNG with an opaque background. Until a file arrives, the palette draws a clean placeholder (initials on a dark blue panel).

Shared style for every prompt: *AAA sci-fi RTS build-menu thumbnail, isometric 3/4 view at 35°, a single building centered on a small hexagonal foundation, deep navy studio background with a soft cyan rim light and a warm gold key light, crisp PBR materials (gunmetal, white ceramic, champagne gold, cyan emissive accents), StarCraft II / Warhammer 40K Inquisitor quality, no text, no UI, no characters.*

| File | Building | Prompt (add the shared style) |
|---|---|---|
| thumb_base_hub.png | Quartel General (landed Mothership) | Sovereign command citadel made from a landed organic-robotic mothership shaped like a water droplet, tiered armored plates, glowing cyan core window, gold crown spires, landing struts folded into the foundation |
| thumb_barracks_factory.png | Quartel (Barracks) | Fortified military barracks, wide armored hangar door with a red-amber warning stripe, twin weapon racks, drill yard pad with cyan floor markings, banner masts with the ANU sun emblem |
| thumb_planetary_mine.png | Mina Planetária | Planetary mining rig: tall drill tower over a glowing crater, crystal ore conveyor, small spider-like mining robots, violet-iolite crystal heaps, white-hot drill core |
| thumb_hangar_building.png | Hangar Orbital | Orbital hangar with a crown-shaped roof that opens like petals, a small fighter visible inside, a launch rail with cyan guide lights, white ceramic and gold trim |
| thumb_starship_pad.png | Plataforma Estelar (3x2) | Rectangular starship landing and refuel pad, hematite steel deck with gold chevrons, fuel pylons on two corners, a small parked shuttle, blue landing lights in a ring |
| thumb_barn_building.png | Biodomo Celeiro | Glass biodome greenhouse-barn with an alien bonsai tree inside, a small livestock pen, hydroponic racks, warm interior light, soft green bioluminescence |
| thumb_embassy_comms.png | Embaixada de Comunicações | Diplomatic comms embassy: a polished black-spinel tower with a rotating warp-crucible antenna ring, holographic star-map beam, platinum and gold trim |

## Part B — Terra Nova base world: art still missing

The base world uses Mayke's Drive (cofre) props (cliff rocks, walls, pillars, lamps, stairs, obelisks, crystal beds, sandstone, sand arch, shrubs, dead trees, debris) plus procedurally baked ground (meadow splat, stone paths with curbs, farm soil, sand shore). These are the gaps, judged from /workspace/tnbase/preview.png:

| Asset | Where it goes | Prompt |
|---|---|---|
| Grass tuft / flower card set (8 cards, alpha) | meadow scatter on the plateau and wilds | Game-ready grass tuft and wildflower clump set, 8 variations, stylized-realistic AAA, lush green blades with small white and violet flowers, alpha cutout cards on transparent background, 2048x2048 atlas, top-down and 3/4 readable, soft painterly lighting, no ground plane |
| Seamless meadow grass PBR (albedo/normal/roughness 2048) | plateau splat base, replaces procedural meadow | Seamless top-down meadow grass texture, AAA game quality, varied blade directions, subtle clover and tiny flowers, natural green with slight warm/cool patches, no large repeating motif, PBR albedo + normal + roughness, 2048x2048 |
| Alien broadleaf tree (3 variants) | wilds and plateau rim, replaces repeated dead trees | Alien temperate broadleaf tree, full canopy in deep green with cyan-tipped leaves, slightly twisted trunk, game-ready 6-10k tris, PBR textures, 3 silhouette variants, neutral pose |
| Low cliff rock set with moss (4 variants) | plateau rim cliffs and shore stacks | Mossy stratified cliff rock set, 4 modular variants, warm grey stone with green moss on top faces, soft worn edges, game-ready 3-6k tris each, PBR textures |
| Wooden fence / low hedge kit | farm plot border (tx -6..4, tz -5..5) | Low rustic wooden fence kit with posts and rails, plus a trimmed hedge variant, stylized-realistic AAA, weathered wood, game-ready under 1.5k tris per piece, PBR |
