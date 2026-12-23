import sys,zlib,struct,json
b=open(sys.argv[1],'rb').read();u=zlib.decompress(b[8:]);nb=u[0]>>3;p=(5+nb*4+7)//8+4
def tags(u,p,e):
    while p<e:
        h=struct.unpack_from('<H',u,p)[0];p+=2;t,n=h>>6,h&63
        if n==63:n=struct.unpack_from('<I',u,p)[0];p+=4
        yield t,p,n;p+=n
sym={};S={}
for t,p0,n in tags(u,p,len(u)):
    d=u[p0:p0+n]
    if t==39:
        i,c=struct.unpack_from('<HH',d);f=1;L={}
        for t2,q,m in tags(d,4,n):
            if t2==1:f+=1
            if t2==43:L[d[q:d.index(0,q)].decode()]=f
        S[i]=(c,L)
    if t==76:
        c=struct.unpack_from('<H',d)[0];q=2
        for _ in range(c):
            i=struct.unpack_from('<H',d,q)[0];e=d.index(0,q+2);sym[i]=d[q+2:e].decode();q=e+1
r={sym[i]:dict(id=i,frames=c,labels=L) for i,(c,L) in S.items() if i in sym}
json.dump(r,open(sys.argv[2],'w',encoding='utf-8'),ensure_ascii=False)
for k in sorted(r):
    if k[:4] in('UNIT','ATK0','ATK1','ATK2','ATK3','ATK4','ATK5','ETC0','ETC1','ETC2','ETC3','ETC4','ETC5','GRP_'):print(k,r[k]['frames'],r[k]['labels'])
