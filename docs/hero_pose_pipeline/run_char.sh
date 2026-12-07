#!/bin/bash
# run_char.sh <id> — pose final + keyframe + export + dump + gen_cs; grava log e .done
set -o pipefail
ID=$1; R=/var/tmp/hero_pose_authored; B=/home/box/.local/bin/blender; L=$R/work/$ID/run.log
cd $R; : > $L
ACT=$(python3 -c "import json;print(json.load(open('characters.json'))['characters']['$ID']['action'])")
$B -b work/$ID/scene.blend --python rig_mixamo_biped.py -- $ID approved >>$L 2>&1 && cp work/$ID/approved_report.json work/$ID/approved_report.json 2>/dev/null
cp work/$ID/work.blend work/$ID/approved.blend
$B -b work/$ID/approved.blend --python keyframe_generic.py -- "$ACT" 1.0 >>$L 2>&1 &&
$B -b work/$ID/approved.blend --python export_idle.py -- "$ACT" "$R/work/$ID/$ACT.fbx" >>$L 2>&1 &&
$B -b work/$ID/approved.blend --python dump_targets.py -- $ID >>$L 2>&1 &&
python3 gen_cs.py $ID > work/$ID/snippet.cs 2>>$L
echo "exit=$?" >> $L; touch work/$ID/run.done
