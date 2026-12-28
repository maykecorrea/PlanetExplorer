# Planet Discover — Instruções para Agentes

**Mapa oficial de arquivos (obrigatório):** sempre que for localizar ou alterar qualquer arquivo (Frontend, Backend, UI/UX, Cenas, 3D, Áudio ou Server), consulte primeiro [GUIA_DA_BIBLIOTECA.md](GUIA_DA_BIBLIOTECA.md) como base de localização.

**Trava de visual 3D (obrigatória):** todo interagível com prompt "[F] ..." precisa de modelo 3D renderizável. Teste EditMode, checagem em runtime e pré-build bloqueiam o que estiver sem visual. Regras em [docs/INTERACTABLE_VISUAL_GUARD.md](docs/INTERACTABLE_VISUAL_GUARD.md).

**Trava Zero Emoji / Ícone PNG Real (obrigatória):** NUNCA use emojis Unicode (`🔥`, `🚀`, `🔒`, `🛡`, `🔑`, `🧪`, etc.) ou glifos-ícone (`⚠`, `⚡`, `⚙`, `⚔`, `⚒`, `⤢`, `⤡`, `↻`, `↺`, `✉`, `✈`, `⎋`, etc.) em textos de UI — eles quebram como quadrado (`□`) na fonte SDF do Unity. Sempre que um botão, aba ou alerta precisar de ícone, crie/use uma **imagem PNG transparente real** em `Game/Assets/Resources/Textures/UI/` via `CosmicUi.SetButtonIconAndText` ou `CosmicUi.CreateInlineImageIcon`. Trava automatizada em [NoBrokenUnicodeIconsInUiTests.cs](Game/Assets/Tests/EditMode/NoBrokenUnicodeIconsInUiTests.cs).

**Uso de /swarm por padrão (obrigatório):** em toda tarefa, crie e execute um `/swarm` como fluxo padrão mesmo quando o usuário não pedir explicitamente (dimensionado ao escopo da tarefa, sempre incluindo verificação independente). **Máximo de coworkers paralelos (obrigatório):** sempre use o máximo de coworkers paralelos possível (até o limite de 20 simultâneos), com posse exclusiva de arquivos (zero conflito) e sempre incluindo verificação independente.
