#!/usr/bin/env python3
"""multisheet.py <tag> <out.png> <ids...> : 1 linha por personagem (Frente, 3/4, Lado, close mão D a, close mão D c, close mão E a) com rótulo."""
import sys
from PIL import Image, ImageDraw
tag, out, ids = sys.argv[1], sys.argv[2], sys.argv[3:]
names = ["Front", "ThreeQuarter", "Side", "handRa", "handRc", "handLa"]
W, H = 216, 270; s = Image.new("RGB", (W*len(names), H*len(ids)), (30, 30, 36)); d = ImageDraw.Draw(s)
for r, i in enumerate(ids):
    for c, n in enumerate(names):
        try: im = Image.open(f"work/{i}/{tag}_{n}.png").convert("RGB").resize((W, H))
        except Exception: continue
        s.paste(im, (c*W, r*H))
    d.rectangle((0, r*H, 230, r*H+16), fill=(0, 0, 0)); d.text((3, r*H+2), i, fill=(255, 255, 0))
s.save(out); print(out)
