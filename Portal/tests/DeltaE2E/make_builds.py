#!/usr/bin/env python3
"""Gera dois 'builds' sintéticos parecidos com o do Unity: um resS gigante com dados que mudam no meio (inserção desloca tudo)."""
import os, random, sys
out = sys.argv[1]; mb = int(sys.argv[2]) if len(sys.argv) > 2 else 300
def blob(seed, n):
    r = random.Random(seed); return r.randbytes(n)
def write(path, data):
    os.makedirs(os.path.dirname(path), exist_ok=True); open(path, 'wb').write(data)
big = bytearray()
for i in range(mb): big += blob(1000 + i, 1 << 20)
big = bytes(big)
data1 = {'Game.exe': blob(1, 2_000_000), 'Game_Data/resources.assets.resS': big, 'Game_Data/resources.assets': blob(2, 20_000_000) + blob(3, 20_000_000),
         'Game_Data/level0': blob(4, 3_000_000), 'Game_Data/boot.config': b'gfx=1\n', 'Game_Data/old_only.dat': blob(5, 100_000), 'Game_Data/empty.bin': b''}
for k, v in data1.items(): write(f'{out}/v1/{k}', v)
mid = len(big) // 3
big2 = big[:mid] + blob(777, 700_001) + big[mid:]                       # inserção de 700 KB no meio (desloca todo o resto)
big2 = big2[:len(big2)//2] + blob(778, 1_500_000) + big2[len(big2)//2 + 1_500_000:]  # região regravada
a1 = blob(2, 20_000_000) + blob(3, 20_000_000)
a2 = a1[:10_000_000] + blob(888, 300_000) + a1[10_000_000:]             # inserção em resources.assets
data2 = {'Game.exe': data1['Game.exe'], 'Game_Data/resources.assets.resS': big2, 'Game_Data/resources.assets': a2,
         'Game_Data/level0': blob(44, 3_000_000), 'Game_Data/boot.config': b'gfx=1\nx=2\n', 'Game_Data/new_file.dat': blob(6, 500_000), 'Game_Data/empty.bin': b''}
for k, v in data2.items(): write(f'{out}/v2/{k}', v)
print('ok')
