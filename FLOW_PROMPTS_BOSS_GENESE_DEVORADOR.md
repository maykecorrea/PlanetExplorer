# Planet Discover — Boss 1 "Devorador de Crosta" (Cristal da Gênese Viva) · Artes pendentes para o Google Flow

> **Contexto:** o 1º Boss de Khar-Dûn (`khardun_crust_devourer`, modelo `Models/KharDun/boss_colosso_caranguejo_cosmico.fbx`) ganhou o **Cristal da Gênese Viva** cravado no centro da carapaça e as raízes brancas/douradas. **Tudo o que está em jogo hoje foi feito em código:** shaders URP, malhas procedurais e partículas (`Scripts/Presentation/BossGenesis/`).
> Nenhuma arte abaixo foi gerada por IA dentro do projeto. Os dois ícones atuais são **placeholders**: renders em batchmode dos próprios VFX do jogo. Os arquivos da lista substituem esses placeholders **com o mesmo nome**, sem precisar mexer em código.
> **Direção:** Cosmic Sci-Fi Divino Lendário (AAA). Esmeralda translúcida, ouro solar, raízes brancas-osso, rocha basáltica de caverna. **ZERO** texto, números, marcas d'água, cartoon e borboletas.

**Negative prompt (todos):**
```text
text, letters, numbers, typography, watermark, logo, signature, UI frame, border, butterfly, fairy, cute, cartoon, chibi, low poly, blurry, noisy, cropped, cut off edges, white background, grey background
```

| # | Arquivo destino (substituir) | Ratio | Estado atual |
|---|---|---|---|
| 1 | `Game/Assets/Resources/Textures/UI/Skills/relic_raizes_genese.png` (256×256, RGB) | 1:1 | placeholder render (`GenesisRootsSkill.IconIsPlaceholder = true`) |
| 2 | `Game/Assets/Resources/Textures/UI/Items/relic_cristal_genese_viva.png` (256×256) | 1:1 | placeholder render |
| 3 | `Game/Assets/Resources/Textures/UI/Bestiary/khardun_crust_devourer.jpg` | 3:4 | arte antiga **sem** o cristal. Opcional: atualizar para o visual novo |

---

### 1 · Ícone da habilidade "Raízes da Gênese" (`relic_raizes_genese.png`)
```text
Square game skill icon, pure black background, centered composition. A legendary sword plunged point-down into dark cracked basalt ground, and from the impact a forward fan-shaped wave of twisting roots erupts: golden solar roots braided with bone-white roots, their tips glowing translucent emerald crystal light. Fine emerald spores and golden sparks float upward. Dramatic cinematic rim lighting, emerald and gold palette on near-black, high detail AAA fantasy sci-fi game icon, painterly realism, sharp silhouette readable at 64px.
```

### 2 · Miniatura da relíquia "Cristal da Gênese Viva" (`relic_cristal_genese_viva.png`)
```text
Square game item icon, pure black background, centered. A fist-sized living crystal: translucent faceted emerald with a tiny glowing golden tree visible inside its heart, its branches made of light, and thin bone-white roots tightly wrapped around the crystal like a cage, a few root ends dangling. Soft emerald inner glow, golden sparks, cinematic studio lighting, AAA fantasy sci-fi item icon, hyper detailed, readable silhouette at 64px.
```

### 3 · (Opcional) Card do Bestiário com o visual novo (`khardun_crust_devourer.jpg`)
```text
Vertical 3:4 bestiary card art, full creature in frame. A colossal cosmic rock crab boss in a dark crystal cave. A huge translucent emerald crystal is fused into the center of its craggy basalt carapace, with a glowing golden tree inside the crystal and bone-white roots wrapping its core. White and golden roots burst out of the shell's cracks with emerald glowing tips. One claw is regrowing as a crystal claw from golden root threads. Low dramatic camera, emerald rim light, golden embers, AAA dark fantasy sci-fi, hyper detailed, no text.
```

> Depois de gerar, salve o PNG/JPG com o nome exato. Para a skill, mude `GenesisRootsSkill.IconIsPlaceholder` para `false`. Não é preciso mais nada: o `.meta` atual se mantém.
