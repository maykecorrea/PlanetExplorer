#!/bin/bash
# fila: espera cls1 terminar (arquivo done) e roda os lotes seguintes de classes, um por vez
W() { while [ ! -f /var/tmp/hero_pose_caps/$1/done ]; do sleep 15; done; }
cd /var/tmp/hero_pose_authored
W cls1; ./unity_batch.sh cls2 sintetizador,lancador_orbital,cibermonge,psionico,cronomante_estelar,ronin_cristal
W cls2; ./unity_batch.sh cls3 saqueador,cavaleiro_vazio,oraculo_quantico,arcanista_plasma,atirador_fotons,tecela_neon
W cls3; ./unity_batch.sh cls4 espectro_fase,invocador_cosmico,holografico,nucleo_primordial
