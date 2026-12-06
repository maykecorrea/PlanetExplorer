#!/bin/bash
# blref_all.sh <ids...> : refaz work/<id>/blref.json a partir do approved.blend (background), log em work/blref_all.log
cd /var/tmp/hero_pose_authored; : > work/blref_all.log
for ID in "$@"; do /home/box/.local/bin/blender -b work/$ID/approved.blend --python bl_ref.py -- $ID 2>&1 | grep BLREF | cut -c1-80 >> work/blref_all.log; done
touch work/blref_all.done
