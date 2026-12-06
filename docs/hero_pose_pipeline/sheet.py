import sys
from PIL import Image
d,tag=sys.argv[1],sys.argv[2]
names=["Front","ThreeQuarter","Side","Back","handRa","handRc","handLa","handLc"]
ims=[Image.open(f"{d}/{tag}_{n}.png").convert("RGB") for n in names]; w,h=ims[0].size
s=Image.new("RGB",(w*4,h*2))
for i,im in enumerate(ims): s.paste(im,((i%4)*w,(i//4)*h))
s.resize((w*2,h)).save(f"{d}/{tag}_sheet.png"); print(f"{d}/{tag}_sheet.png")
