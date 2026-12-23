# 使い方: sheet.py <export> <labels.json> <出力png> <接頭辞...>  画像一覧を作る（赤十字=原点）
import sys,json,re,glob,os
from PIL import Image,ImageDraw
ex,lj,out,*pre=sys.argv[1:]
L=json.load(open(lj)); rows=[]
for k in sorted(L):
    if not any(k.startswith(p) for p in pre): continue
    d=f"DefineSprite_{L[k]['id']}_{k}"
    fr=sorted(glob.glob(f'{ex}/sprite/{d}/*.png'),key=lambda p:int(os.path.basename(p)[:-4]))
    s=open(f'{ex}/svg/{d}/1.svg',encoding='utf-8').read()
    m=re.search(r'<g transform="matrix\(([^)]*)\)',s); o=[float(v) for v in m[1].split(',')][4:] if m else [0,0]
    w,h=re.search(r'width="([\d.]+)px"',s),re.search(r'height="([\d.]+)px"',s)
    im=[Image.open(f).convert('RGBA') for f in fr]
    print(k,len(fr),im[0].size,'svg',w and w[1],h and h[1],'org',o)
    rows.append((k,im[:22],o))
W=1900;y=0;sh=Image.new('RGBA',(W,12000),(150,190,150,255));dr=ImageDraw.Draw(sh);x=0;rh=0
for k,im,o in rows:
    n=len(im);cw=min(im[0].width,260)+4
    need=cw*n
    if x+min(need,W)>W: x=0;y+=rh+4;rh=0
    dr.text((x+2,y),k,fill=(0,0,0))
    for i in im:
        if x+cw>W: x=0;y+=rh+4;rh=0
        t=i.copy();t.thumbnail((260,260));sh.paste(t,(x,y+12),t)
        r=t.width/i.width;a,b=x+o[0]*2*r,y+12+o[1]*2*r
        dr.line((a-3,b,a+3,b),fill=(255,0,0));dr.line((a,b-3,a,b+3),fill=(255,0,0))
        x+=cw;rh=max(rh,t.height+12)
    x+=8
sh.crop((0,0,W,y+rh+4)).save(out)
