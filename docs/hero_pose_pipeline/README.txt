Pose do protagonista por script (Blender 5.3 headless). Fonte: /var/tmp/hero_pose_blender/hero_pose_edit.blend (NAO modificado).
1) blender -b hero_pose_edit.blend --python pose_hero.py -- iter_NN   (gera work_iter_NN.blend em /var/tmp/hero_pose_scratch/bl + renders /var/tmp/hero_pose_caps/iter_NN_*.png)
2) blender -b work_iter_NN.blend --python keyframe.py   (acao Hero_HeroicIdle_Sword: frame 1 = 204, respiracao no 102; salva hero_authored.blend)
3) blender -b hero_authored.blend --python /var/tmp/hero_pose_blender/export_hero_idle.py -- Hero_HeroicIdle_Sword.fbx
Caminhos dos scripts assumem /var/tmp/hero_pose_scratch/bl.
