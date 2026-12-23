import re,sys
sys.stdout.reconfigure(encoding='utf-8')
t=open(sys.argv[1],encoding='utf-8').read(); lo,hi=int(sys.argv[2]),int(sys.argv[3])
for b in t.split('##### ')[1:]:
    n=b.split('\n',1)[0]; k=int(re.search(r'\d+',n)[0])
    if not lo<=k<=hi: continue
    vs=re.findall(r'var (\w+):\w+ = ([^;]+);',b.split('function')[0])
    vs=[f'{a}={v}' for a,v in vs if a not in('ys','xs','id','drop_y','side','cnt','on_side','set_no','jump_flg','rot','power','type') or v not in('0','1') and a!='type']
    body=b.split('function onEnterFrame',1)
    pre=body[0].split('function',1)[-1] if len(sys.argv)>4 else ''
    x=body[1].split('\n',1)[1] if len(body)>1 else b
    x=(pre+'\n>>\n' if pre else '')+x
    x=re.sub(r'\s*if\(!R\.pause_flg && R\.game_mode == "main"\)','',x)
    x=re.sub(r'\s*if\(!R\.unit_func\(id\)\)\n\s*return;','',x)
    x=re.sub(r'public function reflection.*?(?=\n\w*\s*public|\n>>|$)','',x,flags=re.S)
    x=re.sub(r'addChild\(NEW\)','add',x)
    x=re.sub(r'\n +',lambda m:'\n'+' '*max(0,len(m[0])-3),x)
    print('#',n,' '.join(vs)); print(x.strip('\n'))
