# Planet Discover — Instruções para Agentes

Antes de realizar qualquer alteração de código, cena Unity, modelo 3D no Blender, textura ou build WebGL neste workspace, leia obrigatoriamente o documento mestre do projeto:

- **[PROJECT_SCOPE_AND_AGENTS_GUIDE.md](PROJECT_SCOPE_AND_AGENTS_GUIDE.md)**

Ele contém a direção de arte única ("Reciclagem Futurista com Elegância AAA"), restrições de hardware/ferramentas (Blender 3.3.21 LTS, Unity `6000.3.28f1`, disco `Z:`), mapa de pastas, regras arquitetônicas que não podem ser quebradas, status atual dos testes/builds e o log de handoff entre agentes.

Ao concluir qualquer entrega relevante, atualize a **Seção 5 (Status Atual)** e a **Seção 7 (Log de Sincronização Entre Agentes)** em `PROJECT_SCOPE_AND_AGENTS_GUIDE.md`.

**Trava de visual 3D (obrigatória):** todo interagível com prompt "[F] ..." precisa de modelo 3D renderizável. Teste EditMode, checagem em runtime e pré-build bloqueiam o que estiver sem visual. Regras em [docs/INTERACTABLE_VISUAL_GUARD.md](docs/INTERACTABLE_VISUAL_GUARD.md).
