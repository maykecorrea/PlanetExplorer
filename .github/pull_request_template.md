## Agente / tarefa
- Agente: 
- Tarefa: 
- Branch: `agent/<agente>/<tarefa>`

## O que mudou
- 

## Arquivos reservados (claim) usados nesta tarefa
<!-- cole a saida de: tools/agent/agent.sh status --mine -->

## Checklist do agente
- [ ] Rodei `tools/agent/agent.sh sync` e o branch esta em cima da main atual
- [ ] Rodei `tools/agent/agent.sh check` sem bloqueios
- [ ] Em conflito, mantive o trabalho dos DOIS lados (nada do outro agente foi apagado)
- [ ] Compila / testes EditMode passam
- [ ] Consultei `GUIA_DA_BIBLIOTECA.md` e atualizei a secao da minha area (se criei/movi arquivo)
- [ ] Sem emoji / glifo Unicode em texto de UI (regra Zero Emoji)
- [ ] Todo interagivel "[F] ..." novo tem modelo 3D (trava de visual 3D)

## Checklist do integrador
- [ ] CI "Agent Locks Check" verde
- [ ] Merge um PR por vez; depois do merge, avisar o agente para rodar `agent.sh done`
