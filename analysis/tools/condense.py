import re,sys,glob,os
src,out=sys.argv[1:3]
def cond(p):
    t=open(p,encoding='utf-8-sig').read()
    t=re.sub(r'\n +(?:internal|public) function kill\(\) : \*\n +\{.*?\n      \}','',t,flags=re.S)
    fr=re.findall(r'function (frame\d+)\(\) : \*\n +\{(.*?)\n      \}',t,flags=re.S)
    t=re.sub(r'\n +internal function frame\d+\(\) : \*\n +\{.*?\n      \}','',t,flags=re.S)
    t=re.sub(r' +addFrameScript.*\n','',t)
    t=t.replace('Object(root).','R.').replace('this.','').replace('Math.','M.')
    t=re.sub(r'R\.dict\[R\.id\]','NEW',t)
    fs=' '.join(f"{a[5:]}:{' '.join(b.split())}" for a,b in sorted(fr,key=lambda z:int(z[0][5:])) if ' '.join(b.split())!='this.stop();')
    L=[re.sub(r'^ +',lambda m:' '*(len(m[0])//3-2 if len(m[0])>6 else 0),l) for l in t.split('\n') if l.strip() and l.strip() not in '{}' and not re.match(r'\s*(import|package|addEventL|\+\+R\.id;|super)',l)]
    return '\n'.join(L)+('\nFR '+fs if fs else '')
for g in ('UNIT','ATK','ETC'):
    with open(f'{out}/{g}.txt','w',encoding='utf-8') as f:
        for p in sorted(glob.glob(f'{src}/{g}*.as')):
            f.write(f'##### {os.path.basename(p)[:-3]}\n'+cond(p)+'\n')
