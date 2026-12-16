from PIL import Image
import sys
for f in sys.argv[1:]:
  im=Image.open(f).convert('RGB'); W,H=im.size; px=im.load()
  xs=[];ys=[]
  for y in range(H):
    for x in range(W):
      p=px[x,y]
      if max(p)>95 or (p[0]>60 and p[0]>p[2]*0.8): xs.append(x); ys.append(y)
  print(f.split('/')[-1],'bbox w %.2f h %.2f'%((max(xs)-min(xs)+1)/W,(max(ys)-min(ys)+1)/H), 'x',min(xs),max(xs),'y',min(ys),max(ys))
