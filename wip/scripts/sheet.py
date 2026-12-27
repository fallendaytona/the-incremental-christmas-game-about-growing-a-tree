import sys,glob
from PIL import Image
f=sorted(glob.glob('tour/*.png')); 
for n,k in enumerate(range(0,len(f),4)):
    s=Image.new('RGB',(1920,1080))
    for i,p in enumerate(f[k:k+4]): s.paste(Image.open(p).convert('RGB').resize((960,540),Image.LANCZOS),((i%2)*960,(i//2)*540))
    s.save(f'sheet{n}.png')
