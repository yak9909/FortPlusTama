# FORT_PLUS の書き出し結果から、MOD 用のスプライトシートと C# の表を作る
# 使い方: build_assets.py <analysis フォルダ> <MOD フォルダ>
import sys,json,re,glob,os,math
from PIL import Image,ImageChops
def premul(x):
    # ゲームは乗算済みアルファで描くので、色に透明度を掛けておく
    r,g,b,a=x.split()
    return Image.merge('RGBA',[ImageChops.multiply(c,a) for c in(r,g,b)]+[a])
A,M=sys.argv[1:3]
L=json.load(open(A+'/labels.json',encoding='utf-8'))
skip={'UNIT29_JET','UNIT30_TURBO','ATK24_KAI','ATK25_GEI'}
extra={'ETC02_UNITDOWN','ETC03_KUDAKE','ETC15_HEAL','ETC16_HEAL_ICON','ETC17_REPAIR_ICON','ETC18_REPAIR','ETC20_BOMB_BOMB','ETC23_KAMINARI_D','ETC23_KATAI_D','ETC23_TOGATTA_D','ETC23_YOWAI_D','ETC29_GEI_HIT','ETC32_GEKI','ETC34_HOLY','ETC37_FIRE_EFFECT','ETC37_HINOKO_EFFECT','ETC38_HAN_EFFECT','ETC39_PUSH_HIT','ETC41_NIE','ETC50_SHA_BOMB','ETC53_KAN_EFFECT','ETC53_KAN_EFFECT2','ETC53_KAN_KUDAKE'}
def want(k):
    if k in skip: return False
    m=re.match(r'(UNIT|ATK)(\d+)',k)
    return bool(m and (1<=int(m[2])<=54 or m[1]=='UNIT' and 57<=int(m[2])<=60)) or k in extra
small={'ETC34_HOLY':.5,'ETC41_NIE':.25,'ATK17_KABE':.5,'ATK51_STAR':.5}
rows=[]
for k in sorted(filter(want,L)):
    i=L[k]; d=f"DefineSprite_{i['id']}_{k}"
    fr=sorted(glob.glob(f'{A}/export/sprite/{d}/*.png'),key=lambda p:int(os.path.basename(p)[:-4]))
    s=open(f'{A}/export/svg/{d}/1.svg',encoding='utf-8').read()
    o=[float(v)*2 for v in re.search(r'<g transform="matrix\(([^)]*)\)',s)[1].split(',')][4:]
    ims=[Image.open(f).convert('RGBA') for f in fr]
    assert len(ims)==i['frames'] and len({x.size for x in ims})==1,(k,len(ims),i)
    q=small.get(k,1)
    if q!=1: ims=[x.resize((max(1,round(x.width*q)),max(1,round(x.height*q))),Image.LANCZOS) for x in ims]; o=[v*q for v in o]
    # 同じ絵のコマはまとめる
    uniq=[];mp=[];seen={}
    for x in ims:
        b=x.tobytes()
        if b not in seen: seen[b]=len(uniq);uniq.append(x)
        mp.append(seen[b])
    w,h=ims[0].size; pad=2; n=len(uniq)
    cols=max(1,min(n,round(math.sqrt(n*(h+pad)/(w+pad))) or 1)); r=-(-n//cols)
    sh=Image.new('RGBA',(cols*(w+pad),r*(h+pad)))
    for j,x in enumerate(uniq): sh.paste(x,(j%cols*(w+pad),j//cols*(h+pad)))
    assert max(sh.size)<=4096,(k,sh.size)
    premul(sh).save(f'{M}/Assets/Sprites/{k}.png',optimize=True)
    src=open(f'{A}/export/script/scripts/{k}.as',encoding='utf-8-sig').read()
    go={}
    for a,b in re.findall(r'function frame(\d+)\(\) : \*\s*\{(.*?)\n      \}',src,flags=re.S):
        m=re.search(r'gotoAnd(?:Play|Stop)\("?([^")]+)"?\)',b)
        if m:
            t=i['labels'].get(m[1]) or (int(m[1]) if m[1].isdigit() else None)
            if t and t!=int(a): go[int(a)]=t
    rows.append((k,w,h,pad,cols,o,2*q,mp,i['labels'],go))
    if k.startswith('UNIT'):
        x=ims[0]; x=x.crop(x.getbbox()); x.thumbnail((40,40),Image.LANCZOS); premul(x).save(f'{M}/Assets/Icons/{k}.png')
        if k=='UNIT41_NIE': # 贄玉のデバフのアイコン
            b=Image.new('RGBA',(32,32),(40,8,16,255)); b.paste((120,24,40,255),(2,2,30,30)); b.paste((64,12,24,255),(4,4,28,28))
            y=x.copy(); y.thumbnail((22,22),Image.LANCZOS); b.alpha_composite(y,((32-y.width)//2,(32-y.height)//2))
            os.makedirs(f'{M}/Assets/Buffs',exist_ok=True); b.save(f'{M}/Assets/Buffs/NieDebuff.png')
with open(f'{M}/SpriteTable.cs','w',encoding='utf-8',newline='\n') as f:
    f.write('// analysis/tools/build_assets.py が生成。手で編集しない。\nusing System.Collections.Generic;\nnamespace FortPlusTama;\npublic static partial class Sprites\n{\n    static void Fill()\n    {\n')
    for k,w,h,p,c,o,z,mp,la,go in rows:
        g=', '.join(f'[{a}] = {b}' for a,b in go.items())
        l=', '.join(f'["{a}"] = {b}' for a,b in la.items() if a.isascii())
        f.write(f'        Add("{k}", {w}, {h}, {p}, {c}, {o[0]:g}f, {o[1]:g}f, {z:g}f, new[] {{ {", ".join(map(str,mp))} }}, new() {{ {l} }}, new() {{ {g} }});\n')
    f.write('    }\n}\n')
print(len(rows),'sprites', sum(os.path.getsize(p) for p in glob.glob(M+'/Assets/Sprites/*'))//1024,'KB')
