#!/bin/bash
# fw_try.sh <id> : pesos de dedo numa CÓPIA do work.blend (pose aprovada), render antes/depois das mãos + métrica de rasgo -> work/<id>/fw/
ID=$1; R=/var/tmp/hero_pose_authored; B=/home/box/.local/bin/blender; W=$R/work/$ID; O=$W/fw; mkdir -p $O
SRC=$W/work.blend; [ -f $W/approved.blend ] && SRC=$W/approved.blend
FW_OUT=$O/after.blend $B -b $SRC --python $R/finger_weights.py -- > $O/weights.log 2>&1
$B -b $SRC --python $R/fw_render.py -- $O before > $O/before.log 2>&1
$B -b $O/after.blend --python $R/fw_render.py -- $O after > $O/after.log 2>&1
python3 - $O <<'PY'
import sys; from PIL import Image
O=sys.argv[1]; ims=[Image.open(f'{O}/{t}_{c}.png') for t in ('before','after') for c in ('HandRa','HandRc','HandLa','HandLc')]
W,H=ims[0].size;S=Image.new('RGB',(W*4,H*2))
for k,im in enumerate(ims): S.paste(im,((k%4)*W,(k//4)*H))
S.resize((W*2,H)).save(f'{O}/cmp.png')
PY
grep -h TEAR $O/before.log $O/after.log; echo done > $O/try.done
