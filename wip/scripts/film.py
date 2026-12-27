# film.py <folder> <out.png> [columns] [max frames]: contact sheet of a demo
import sys,glob,os
from PIL import Image,ImageDraw
d,out=sys.argv[1:3]; c=int(sys.argv[3]) if len(sys.argv)>3 else 4; most=int(sys.argv[4]) if len(sys.argv)>4 else 16
f=sorted(glob.glob(d+'/*.png'),key=os.path.getmtime); step=max(1,-(-len(f)//most)); f=f[::step]
w=1920//c; h=w*9//16; s=Image.new('RGB',(w*c,h*-(-len(f)//c))); g=ImageDraw.Draw(s)
for i,p in enumerate(f):
    at=((i%c)*w,(i//c)*h); s.paste(Image.open(p).convert('RGB').resize((w,h),Image.LANCZOS),at); g.text((at[0]+6,at[1]+4),os.path.basename(p)[:-4],fill=(255,255,0))
s.save(out)
