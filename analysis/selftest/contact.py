# 画面の一覧を作る: contact.py <out> <保存先>
import sys,glob,os
from PIL import Image,ImageDraw
f=sorted(glob.glob(sys.argv[1]+'/[0-9]*.png'));c=5;w,h=390,230
s=Image.new('RGB',(c*w,-(-len(f)//c)*h))
for i,p in enumerate(f):
    im=Image.open(p).convert('RGB').resize((w,h));ImageDraw.Draw(im).text((4,4),os.path.basename(p)[:2],fill='red')
    s.paste(im,(i%c*w,i//c*h))
s.save(sys.argv[2])
