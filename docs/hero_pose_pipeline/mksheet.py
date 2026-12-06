import sys
from PIL import Image
tag=sys.argv[1]; d="/var/tmp/hero_pose_caps"
a=[Image.open(f"{d}/{tag}_{n}.png") for n in ("Front","ThreeQuarter","Side","Back")]
h=[Image.open(f"{d}/{tag}_{n}.png").resize((360,360)) for n in ("handRa","handRb","handRc","handRd","handLa","handLb")]
W=sum(i.width for i in a)
s=Image.new("RGB",(W,a[0].height+360)); x=0
for i in a: s.paste(i,(x,0)); x+=i.width
x=0
for i in h: s.paste(i,(x,a[0].height)); x+=i.width
s.save(f"{d}/{tag}_sheet.png"); print(s.size)
