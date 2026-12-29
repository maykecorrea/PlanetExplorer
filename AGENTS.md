# Planet Discover — Instruções para Agentes

**Mapa oficial de arquivos (obrigatório):** sempre que for localizar ou alterar qualquer arquivo (Frontend, Backend, UI/UX, Cenas, 3D, Áudio ou Server), consulte primeiro [GUIA_DA_BIBLIOTECA.md](GUIA_DA_BIBLIOTECA.md) como base de localização.

**Trava de visual 3D (obrigatória):** todo interagível com prompt "[F] ..." precisa de modelo 3D renderizável. Teste EditMode, checagem em runtime e pré-build bloqueiam o que estiver sem visual. Regras em [docs/INTERACTABLE_VISUAL_GUARD.md](docs/INTERACTABLE_VISUAL_GUARD.md).

**Trava Zero Emoji / Ícone PNG Real (obrigatória):** NUNCA use emojis Unicode (`🔥`, `🚀`, `🔒`, `🛡`, `🔑`, `🧪`, etc.) ou glifos-ícone (`⚠`, `⚡`, `⚙`, `⚔`, `⚒`, `⤢`, `⤡`, `↻`, `↺`, `✉`, `✈`, `⎋`, etc.) em textos de UI — eles quebram como quadrado (`□`) na fonte SDF do Unity. Sempre que um botão, aba ou alerta precisar de ícone, crie/use uma **imagem PNG transparente real** em `Game/Assets/Resources/Textures/UI/` via `CosmicUi.SetButtonIconAndText` ou `CosmicUi.CreateInlineImageIcon`. Trava automatizada em [NoBrokenUnicodeIconsInUiTests.cs](Game/Assets/Tests/EditMode/NoBrokenUnicodeIconsInUiTests.cs).

**Uso de /swarm por padrão (obrigatório):** em toda tarefa, crie e execute um `/swarm` como fluxo padrão mesmo quando o usuário não pedir explicitamente (dimensionado ao escopo da tarefa, sempre incluindo verificação independente). **Máximo de coworkers paralelos (obrigatório):** sempre use o máximo de coworkers paralelos possível (até o limite de 20 simultâneos), com posse exclusiva de arquivos (zero conflito) e sempre incluindo verificação independente.

## Trabalho com varios agentes ao mesmo tempo (obrigatorio)

Guia completo: [docs/MULTI_AGENTES_GIT.md](docs/MULTI_AGENTES_GIT.md). Ferramenta: `tools/agent/agent.sh`.

1. **Nunca trabalhe na `main`.** Comece toda tarefa com `tools/agent/agent.sh task "<resumo da tarefa>"`: o nome do agente (unico, lembrado em `~/.planet-agent-name`) e o nome da tarefa sao automaticos. Descubra seu nome com `tools/agent/agent.sh name`; nunca invente outro.
2. **Reserve antes de editar.** Antes de alterar qualquer arquivo que outro agente possa estar mexendo, rode `tools/agent/agent.sh claim <arquivo>`. Arquivos listados em `tools/agent/hot-files.txt` EXIGEM reserva (o commit e bloqueado sem ela). Se a resposta for `OCUPADO` (codigo 2), NAO edite: escolha outra tarefa ou espere (`--wait 30`).
3. **Atualize com frequencia:** `tools/agent/agent.sh sync` antes de comecar, a cada ~1h e antes de entregar.
4. **Conflito:** junte as DUAS versoes. E proibido apagar o trabalho de outro agente para "passar". Se nao entender o codigo do outro, `git rebase --abort` e avise o integrador.
5. **Entrega so por Pull Request:** `tools/agent/agent.sh land` (abre o PR, espera o merge AUTOMATICO e limpa tudo; saida 1 = corrigir, 3 = conflito/sync, 6 = avisar o dono). Push direto na `main`, `git push --force` em branch de outro agente e `AGENT_SKIP_HOOKS=1` sao PROIBIDOS.
6. **Tarefa so termina quando o `land` sai com 0.** Tarefa cancelada: `tools/agent/agent.sh abandon`. Reserva parada segura os outros agentes.
7. **Commits pequenos e com prefixo:** `[seu-nome] descricao curta`. Um assunto por commit.
8. **Arquivos novos > editar arquivo gigante:** prefira criar arquivo novo (classe `partial` em C#) em vez de crescer `GameSession.cs` / controladores de cena. Registre o arquivo novo no `GUIA_DA_BIBLIOTECA.md` (com claim).
9. **Unity:** uma cena (`.unity`) por agente de cada vez, sempre com claim. Prefab/material/binario compartilhado tambem com claim (binario nao tem merge).
