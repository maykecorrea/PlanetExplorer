
import sys, os
from PIL import Image, ImageDraw
# sheet2.py tiles out.png item1 item2 ... (base sem _M/_F); colunas fixas
tiles,out,items=sys.argv[1],sys.argv[2],sys.argv[3:]
COLS=[('M','M01','idle','front'),('M','M01','idle','q34'),('M','M01','idle','side'),('M','M01','idle','back'),('M','M01','combat','q34'),('M','M04','idle','q34'),('M','M04','combat','front'),
      ('F','F01','idle','front'),('F','F01','idle','side'),('F','F01','combat','q34'),('F','F02','idle','q34'),('F','F02','combat','back')]
sc=float(os.environ.get('SC','0.8'))
w0,h0=Image.open(os.path.join(tiles,os.listdir(tiles)[0])).size; w,h=int(w0*sc),int(h0*sc); H=14
S=Image.new('RGB',(w*len(COLS),(h+H)*len(items)+H),(25,25,25)); d=ImageDraw.Draw(S)
for x,c in enumerate(COLS): d.text((x*w+3,1),'%s %s %s'%c[1:],fill=(150,220,255))
for y,it in enumerate(items):
    d.text((3,H+y*(h+H)+1),it,fill=(255,255,120))
    for x,(g,b,p,v) in enumerate(COLS):
        f=os.path.join(tiles,'%s_%s__%s__%s_%s.png'%(it,g,b,p,v))
        if os.path.exists(f): S.paste(Image.open(f).convert('RGB').resize((w,h)),(x*w,H+y*(h+H)+H))
S.save(out); print(out,S.size)
