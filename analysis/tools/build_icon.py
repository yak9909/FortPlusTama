# MOD の一覧に出る 80x80 のアイコンを作る: build_icon.py <MOD フォルダ>
import sys
from PIL import Image
M=sys.argv[1]
s=Image.new('RGBA',(80,80),(120,180,220,255)); s.paste((96,120,72,255),(0,62,80,80))
import glob
for i,(x,y) in {'01':(4,6),'03':(42,6),'41':(4,40),'21':(42,40)}.items():
    a=Image.open(glob.glob(f'{M}/Assets/Icons/UNIT{i}_*.png')[0]).convert('RGBA'); a.thumbnail((34,34),Image.LANCZOS)
    s.alpha_composite(a,(x+(34-a.width)//2,y+34-a.height))
s.save(M+'/icon.png')
