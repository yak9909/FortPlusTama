# 原作の編集画面（要塞デザイン）の絵から、玉を選ぶメニューの部品を作る。大きさはすべて原作の2倍。
# 使い方: build_ui.py <analysis> <MOD>
import sys,re,os,glob
from PIL import Image,ImageChops,ImageDraw
A,M=sys.argv[1:3]
O=M+'/Assets/UI'; os.makedirs(O,exist_ok=True)
def op(p): return Image.open(p).convert('RGBA')
def spr(n,f=1): return op(glob.glob(f'{A}/export/sprite/DefineSprite_*_{n}/{f}.png')[0])
def ui(i,f=1): return op(glob.glob(f'{A}/export/ui/DefineSprite_{i}*/{f}.png')[0])
def save(im,n):
    r,g,b,a=im.split()
    Image.merge('RGBA',[ImageChops.multiply(c,a) for c in(r,g,b)]+[a]).save(f'{O}/{n}.png',optimize=True)
def sheet(ims,cols,n):
    w,h=ims[0].size; s=Image.new('RGBA',(cols*(w+2),-(-len(ims)//cols)*(h+2)))
    for j,x in enumerate(ims): s.paste(x,(j%cols*(w+2),j//cols*(h+2)))
    save(s,n)
main=open(A+'/export/script/scripts/FORT_P_fla/MainTimeline.as',encoding='utf-8-sig').read()
order=[int(x) for x in re.search(r'unit_edit_no = \[([^\]]*)\]',main)[1].split(',')][1:49]+[25,26,27,28,0,0,58,57,59,60,0,0] # 9と10のタブは壁。0 は空き
W=(255,255,255,255)

# 右側のパネル: 原作の画面（640x480）の右端を使う。パスワードの窓と金額の「¥0000」を消し、使わないボタンの行（見出しの下と一番下）は詰める
g=spr('GRP03_DESIGN').crop((798,3,1238,963)); d=ImageDraw.Draw(g)
d.rectangle((14,207,439,902),fill=(204,102,0,255)); d.rectangle((237,157,376,185),fill=g.getpixel((60,160)))
p=Image.new('RGBA',(440,861)); p.paste(g.crop((0,0,440,82)),(0,0)); p.paste(g.crop((0,137,440,916)),(0,82)); save(p,'Panel')

tabs=[]
for f in range(1,11): tabs.append(spr('GRP05_TAB',f))
sheet(tabs,4,'Tabs')

sheet([ui('702',f).resize((160,120),Image.LANCZOS) for f in(1,2,3)],3,'Button')
b=ui('771'); mask=ui('770').getchannel('A')
# 白い縁取りは、青い見本の上に描かれた絵から取り出す
box=b.getbbox(); e=b.crop((box[0],box[1],box[0]+166,box[1]+126)); al=ImageChops.multiply(e.getchannel('R'),e.getchannel('A'))
save(Image.merge('RGBA',[Image.new('L',al.size,255)]*3+[al]),'Outline')
save(ui('767',2),'Locked')
units=[]
for i in order:
    if i==0: units.append(Image.new('RGBA',(166,126))); continue
    dx=-13 if i in(14,53) else -20 if i in(22,50) else 0
    dy=11 if i in(9,33,49) else 10 if i==21 else 9 if i==23 else 0
    c=Image.new('RGBA',(166,126)); u=spr('PREVIEW_UNIT',i)
    c.paste(u,(round(83-69.7+dx*2),round(63-101.1+dy*2))); c.putalpha(ImageChops.multiply(c.getchannel('A'),mask)); units.append(c)
sheet(units,8,'Units')

# 説明の枠: 名前・絵・説明は原作のまま。値段の代わりに枠数を出し、書き直した説明だけ原作のフォントで描く
from PIL import ImageFont
def font(n): return ImageFont.truetype(A+'/export/font/uzura.ttf',n)
F=font(23); void=bytes(F.getmask('\uffff'))
def lack(s): return [c for c in s if c.strip() and bytes(F.getmask(c))==void]
HELP={}
for l in open(os.path.dirname(os.path.abspath(__file__))+'/help.txt',encoding='utf-8'):
    m=re.match(r'(\d+)([=*])(.+)',l)
    if m: HELP[int(m[1])]=(m[2],m[3].strip().split('/'))
assert sorted(HELP)==sorted(filter(None,order)) and all(len(x)<=17 for _,t in HELP.values() for x in t),[x for _,t in HELP.values() for x in t if len(x)>17]
def write(d,t):
    for r,line in enumerate(t):
        assert not lack(line),lack(line)
        for k,ch in enumerate(line): d.text((6+k*21.9,142+r*28),ch,font=F,fill=(0,0,0,255),anchor='ls') if ch.strip() else None
card=spr('GRP06_UNITHELP',1).crop((0,0,406,226)); d=ImageDraw.Draw(card); d.rectangle((12,12,393,213),fill=W); save(card,'Card')
tops=[]
for i in order:
    if i==0: tops.append(Image.new('RGBA',(386,206))); continue
    c=spr('GRP06_UNITHELP',i).crop((10,8,396,214)); d=ImageDraw.Draw(c); d.rectangle((0,34,110,66),fill=W)
    if HELP[i][0]=='*': d.rectangle((0,114,386,206),fill=W); write(d,HELP[i][1])
    tops.append(c)
if len(sys.argv)>4: # 書き写した文を原作の絵と見比べるための一覧
    s=Image.new('RGB',(1600,28*100),'white')
    for j,i in enumerate(filter(None,order)):
        a=spr('GRP06_UNITHELP',i).crop((10,122,396,214)); b=Image.new('RGBA',(386,206),W); write(ImageDraw.Draw(b),HELP[i][1]); s.paste(a,(j%2*800,j//2*100),a); s.paste(b.crop((0,114,386,206)),(j%2*800+396,j//2*100))
    s.save(sys.argv[4])
sheet(tops,8,'CardTop')
# 説明の枠の値段の所に出す文字（原作のフォントと色）
gl=[]
for ch in '０１２３４５６７８９.': # 「枠」の字は原作のフォントにないので、ゲームの文字で出す
    assert ch=='.' or not lack(ch),ch
    x=Image.new('RGBA',(26,32)); ImageDraw.Draw(x).text((1,25),ch,font=F,fill=(0,0,255,255),anchor='ls'); gl.append(x)
sheet(gl,11,'Price')
sheet([ui('846',f) for f in range(1,12)],11,'Digits')

z=spr('ETC_PRIZE',1); q=Image.new('RGBA',(726,216))
q.paste(z.crop((0,40+14,726,56+14)).resize((726,216)),(0,0))
q.paste(z.crop((0,30,726,60)),(0,0)); q.paste(z.crop((0,306,726,336)),(0,186)); d=ImageDraw.Draw(q); d.rectangle((30,8,695,207),fill=W); d.rectangle((14,34,711,181),fill=W)
q.paste(z.crop((20,162,700,212)),(20,14)); save(q,'Prize')

# 向きを決めるときの矢印と、繕玉・癒玉の効果の範囲
save(spr('GRP04_ALLOW'),'AimArrow'); save(spr('GRP_HEAL'),'AimHeal'); save(spr('GRP_REPAIR'),'AimRepair')

ic=tabs[0].resize((34,40),Image.LANCZOS)
u=units[order.index(1)]; u=u.crop(u.getbbox()); u.thumbnail((24,24),Image.LANCZOS); ic.alpha_composite(u,((34-u.width)//2,(40-u.height)//2)); save(ic,'DesignItem')
s=Image.new('RGB',(1900,1500),(90,90,120)); x=yy=h=0
for f in sorted(glob.glob(O+'/*.png')):
    k=op(f); k.thumbnail((900,500)); 
    if x+k.width>1900: x=0; yy+=h+8; h=0
    s.paste(k,(x,yy),k); x+=k.width+10; h=max(h,k.height)
s.crop((0,0,1900,yy+h)).save(sys.argv[3]) if len(sys.argv)>3 else None
