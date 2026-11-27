PLANO DE MONTAGEM: CENÁRIO 01a, A CRATERA (Khar-Dûn, Capítulo I, Mapa 1)
Projeto: Planet Discover, Unity 6 URP, WebGL2. RPG tático estilo FFT, câmera HD-2D.

1. O QUE É ESSE CENÁRIO
A cápsula do herói caiu em Khar-Dûn e abriu uma cratera de impacto. Ele sobreviveu 14 dias ali; na 15ª noite a horda de Valerius Korr ataca. O jogador começa no acampamento, vence a batalha 1 (3 batedores fracos) e a batalha 2 (4 batedores fortes) e sai pela entrada da caverna, que leva ao 01c (Cavernas Ressonantes).
Clima: noite, ar cor de ferrugem, neblina ferrosa leve. Nada de fogo: toda luz vem de cristais (âmbar e verde-água) e do núcleo partido da nave.

2. REGRAS GERAIS
- Grid tático: 1 tile = 1,60 m. 1 degrau de altura = 0,45 m. Tudo encaixa no grid.
- Tamanho do mapa: 20 x 16 tiles, com 3 níveis de altura (0, 1 e 2 degraus).
- Usar os .glb SEM "_shaded" (textura PBR, reage à luz da URP). Os "_shaded" ficam de reserva.
- O kit é modular e reaproveitável: não editar a malha dos .glb, só posicionar, girar e escalar.
- Os nomes dos Sockets abaixo já existem no projeto e devem ser mantidos iguais.
- Peça que ainda não tem 3D entra como cubo cinza com o nome final, pra trocar depois.
- Neblina, céu e partículas são da Unity (Volume, skybox, VFX), nunca das malhas.

3. LAYOUT (vista de cima, norte no topo)
- CENTRO-NORTE: a cratera de impacto. Chão rebaixado no nível 0, cercado por bordas de rocha no nível 2. No meio, a nave caída (crashed_ship_anu, Socket_CrashedShip), inclinada, com um sulco de arrasto de uns 6 tiles saindo dela pro sul. Ao longo do sulco ficam os destroços (Socket_Wreckage_01..08).
- LESTE: o acampamento do herói, no nível 1, protegido por uma parede de rocha. Abrigo, fogareiro de cristal e pilha de suprimentos. É o ponto de início do jogador.
- OESTE: a arena da batalha 1, chão no nível 0 e 1, com pedregulhos e colunas de basalto servindo de meia cobertura. Inimigos em Socket_Battle1_Enemy_01..03.
- SUL: a arena da batalha 2, mais aberta e com degraus subindo até a entrada da caverna. Inimigos em Socket_Battle2_Enemy_01..04.
- EXTREMO SUL: a entrada da caverna (cave_entrance_arch_khardun, Socket_CaveEntrance_Arch), encaixada num paredão. É a saída do mapa.
- Caminho do jogador: acampamento (leste) > batalha 1 (oeste) > passa pelo sulco da nave > batalha 2 (sul) > caverna.

4. LISTA DE PEÇAS E ONDE VAI CADA UMA
Já prontas em 3D (pasta khardun_fase1 do zip):
- crashed_ship_anu: nave de ANU caída, centro da cratera. Uns 5 x 3 tiles. O núcleo de cristal partido brilha e é a luz principal do centro.
- cave_entrance_arch_khardun: entrada da caverna, extremo sul. 3 tiles de largura.
- khardun_scout_weak: batedor fraco, 3 cópias na batalha 1.
- khardun_scout_strong: batedor veterano, 4 cópias na batalha 2.
- cave_floor_tile_flat_01: piso base de todo o mapa, 1 x 1 tile, altura 0,45 m. Girar em 0/90/180/270 graus aleatoriamente pra não repetir o padrão.
- cave_wall_straight_01: bordas da cratera e paredões. 1 tile de largura, 2 de altura.
- cave_wall_corner_01: curvas das bordas.
- cave_wall_passage_01: abertura natural na borda leste, ligando o acampamento à cratera.

Vêm nas folhas do WorldGen (usar cubo com o nome até chegar):
- cave_floor_tile_raised_01 e cave_floor_steps_01: níveis 1 e 2 e as rampas entre eles.
- cave_rock_cluster_01: meia cobertura nas arenas (4 a 6 cópias).
- cave_basalt_columns_01: cobertura alta e bordas da cratera (2 a 3 cópias).
- cave_crystal_cluster_01: luz natural espalhada, âmbar e verde-água (5 a 7 cópias).
- cave_crystal_lantern_01: iluminação do acampamento e do caminho até a caverna (3 a 4 cópias).
- cave_stalagmite_cluster_01: decoração nas bordas (opcional na superfície).
- crater_camp_shelter_01, crater_camp_hearth_01, crater_camp_supplies_01: acampamento leste.

Arte aprovada, mas ainda sem 3D:
- wreckage_debris_01..05: asa partida, cápsula de reator, porta de embarque, mastro de sensor e moldura da cabine. Vão nos Socket_Wreckage_01..08, repetindo peças giradas.

5. LUZ E CÂMERA
- Câmera tática 3/4, uns 35 a 40 graus de cima, com rotação em passos de 90 graus, igual ao FFT.
- Luz direcional fraca, avermelhada (lua atrás da neblina de ferro).
- Point lights âmbar nos cristais e no núcleo da nave, e verde-água nos cristais frios. Nada de fogo, chama ou fumaça.
- Neblina ferrosa leve pelo Volume da URP, densidade baixa pra não esconder o grid.
- Efeito HD-2D: profundidade de campo leve (tilt-shift) nas bordas e bloom suave só nos cristais.

6. ORDEM DE MONTAGEM
1) Criar a cena Scene_KharDun_01a_Cratera e o grid de 20 x 16.
2) Assentar o piso e os níveis de altura (cubos onde ainda não tem 3D).
3) Fechar o contorno com paredes e cantos.
4) Colocar a nave, o sulco e os sockets dos destroços.
5) Montar o acampamento, as arenas das batalhas 1 e 2 e a entrada da caverna.
6) Coberturas, cristais e lampiões.
7) Luz, neblina, câmera e pós-processamento.
8) Testar se todos os sockets estão no lugar e se todo tile caminhável fica alcançável pelo grid.
9) Me mandar prints de cima e da câmera tática pra conferir.
