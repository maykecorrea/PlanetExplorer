# DS-15 — Round 7 (2026-12-06, UTC-3)

## Item E — skillchain nas skills de classe
- Novo `Core/Combat/FFXI/ClassSkillChainRules.cs`: propriedade de skillchain derivada do elemento da skill
  (Fire→Liquefaction, Ice→Induration, Wind→Detonation, Earth→Scission, Lightning→Impaction, Water→Reverberation,
  Light→Transfixion, Dark→Compression, Cosmic→Gravitation+Fragmentation, Physical→Scission+Detonation; básico só a primária).
  Janela de chain 4 s (fecha na hora), janela de Magic Burst 5 s, MB ×1.30 (não vale para o ataque básico).
- `KharDunWorldCombatController.SkillEffects.cs`: estado de chain por inimigo, aplicado em `ApplyLedgerPart` após o dano
  (ignora cura/buff), popups "Magic Burst!" / "Skillchain: <nome>!", golpe que fecha vira crítico, evento `SkillchainFormed`.
- Testes `ClassSkillChainRulesTests` (4).
- **Por quê (2 linhas):** propriedade por elemento cobre todas as classes e skills futuras sem tabela por skill (zero manutenção, previsível pro jogador);
  janela de 4 s com fechamento instantâneo + burst de 5 s casa com combate de ação em tempo real (os 8 s/atraso de 3 s do FFXI ficam lentos e pouco responsivos).
