import glob,os,sys
from PIL import Image, ImageDraw
d=sys.argv[1]; ids=sorted({os.path.basename(p).split('_side_')[0] for p in glob.glob(d+'/*_side_1.png')})
ids=ids[int(sys.argv[2]):int(sys.argv[3])]
S=180; sheet=Image.new('RGB',(S*4,S*len(ids)),'white'); dr=ImageDraw.Draw(sheet)
for r,i in enumerate(ids):
    fs=sorted(glob.glob(f'{d}/{i}_*.png'))
    for c,f in enumerate(fs[:4]):
        sheet.paste(Image.open(f).convert('RGB').resize((S,S)),(c*S,r*S))
    dr.text((4,r*S+4),i.replace('Idle_Authored_monster_',''),fill='red')
sheet.save(sys.argv[4])
