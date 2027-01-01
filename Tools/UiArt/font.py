import struct,sys,time
from array import array
U=struct.unpack_from
def load(p):
    d=open(p,'rb').read(); T={}
    for i in range(U('>H',d,4)[0]):
        t,c,o,l=U('>4sIII',d,12+16*i); T[t.decode()]=d[o:o+l]
    return T
def cmap(b):
    M={}
    for i in range(U('>H',b,2)[0]):
        p,e,q=U('>HHI',b,4+8*i); F=U('>H',b,q)[0]
        if F==12:
            for j in range(U('>I',b,q+12)[0]):
                a,z,g=U('>III',b,q+16+12*j)
                for c in range(a,z+1): M[c]=g+c-a
        elif F==4 and p in(0,3):
            s=U('>H',b,q+6)[0]; n=s//2
            E=U('>%dH'%n,b,q+14);B=U('>%dH'%n,b,q+16+s);D=U('>%dH'%n,b,q+16+2*s);R=U('>%dH'%n,b,q+16+3*s)
            for k in range(n):
                for c in range(B[k],E[k]+1):
                    if c==0xffff: continue
                    if R[k]==0: g=(c+D[k])&0xffff
                    else:
                        g=U('>H',b,q+16+3*s+2*k+R[k]+2*(c-B[k]))[0]
                        if g: g=(g+D[k])&0xffff
                    if g: M.setdefault(c,g)
    return M
def loca(T):
    n=U('>H',T['maxp'],4)[0]
    return U('>%dI'%(n+1),T['loca']) if U('>h',T['head'],50)[0] else [2*x for x in U('>%dH'%(n+1),T['loca'])]
def metrics(T,g):
    n=U('>H',T['hhea'],34)[0]
    if g<n: return U('>Hh',T['hmtx'],4*g)
    return U('>H',T['hmtx'],4*(n-1))[0],U('>h',T['hmtx'],4*n+2*(g-n))[0]
def simple(b):
    nc=U('>h',b,0)[0]; ends=U('>%dH'%nc,b,10); q=10+2*nc; q+=2+U('>H',b,q)[0]; n=ends[-1]+1; fl=[]
    while len(fl)<n:
        f=b[q];q+=1;fl.append(f)
        if f&8: r=b[q];q+=1;fl+= [f]*r
    out=[]
    for sh,sm in((2,16),(4,32)):
        v=0;L=[]
        for f in fl:
            if f&sh: v+= b[q] if f&sm else -b[q]; q+=1
            elif not f&sm: v+=U('>h',b,q)[0];q+=2
            L.append(v)
        out.append(L)
    return ends,[f&1 for f in fl],out[0],out[1]
def pts(b,q):
    n=b[q];q+=1
    if n&128: n=(n&127)<<8|b[q];q+=1
    if n==0: return None,q
    L=[];v=0
    while len(L)<n:
        c=b[q];q+=1;k=(c&127)+1
        for _ in range(k):
            if c&128: v+=U('>H',b,q)[0];q+=2
            else: v+=b[q];q+=1
            L.append(v)
    return L,q
def deltas(b,q,n):
    L=[]
    while len(L)<n:
        c=b[q];q+=1;k=(c&63)+1
        if c&128: L+=[0]*k
        elif c&64: L+=U('>%dh'%k,b,q);q+=2*k
        else: L+=U('>%db'%k,b,q);q+=k
    return L,q
def iup(co,de,ends,n):
    s=0
    for e in ends:
        idx=[i for i in range(s,e+1) if de[i] is not None]
        if not idx:
            for i in range(s,e+1): de[i]=0
        else:
            m=len(idx)
            for a in range(m):
                i,j=idx[a],idx[(a+1)%m]; c1,c2,d1,d2=co[i],co[j],de[i],de[j]
                if c1>c2: c1,c2,d1,d2=c2,c1,d2,d1
                k=i
                while True:
                    k=s if k==e else k+1
                    if k==j: break
                    x=co[k]
                    if c1==c2: v=d1 if d1==d2 else 0
                    elif x<=c1: v=d1
                    elif x>=c2: v=d2
                    else: v=d1+(d2-d1)*(x-c1)/(c2-c1)
                    de[k]=v
                    if k==i: break
        s=e+1
class VF:
    def __init__(s,p):
        s.T=load(p);s.lo=loca(s.T);s.g=s.T['gvar'];g=s.g
        _,_,s.ax,sc,so,gc,fl,s.do=U('>HHHHIHHI',g,0)
        s.off=U('>%dI'%(gc+1),g,20) if fl&1 else [2*x for x in U('>%dH'%(gc+1),g,20)]
        s.sh=[U('>%dh'%s.ax,g,so+2*s.ax*i) for i in range(sc)]
    def heavy(s,gid):
        b=s.T['glyf'][s.lo[gid]:s.lo[gid+1]]; adv,lsb=metrics(s.T,gid)
        if not b: return b'',adv,0,0,0
        if U('>h',b,0)[0]<0: return None
        ends,on,X,Y=simple(b); n=len(X); x0=min(X)-lsb if False else U('>h',b,2)[0]-lsb
        X=X+[x0,x0+adv,0,0];Y=Y+[0,0,0,0];N=n+4;TX=[0]*N;TY=[0]*N
        v=s.g[s.do+s.off[gid]:s.do+s.off[gid+1]]
        if v:
            c,q=U('>HH',v,0); h=4; shared=None
            if c&0x8000: shared,q=pts(v,q)
            for _ in range(c&0xfff):
                sz,ti=U('>HH',v,h);h+=4
                if ti&0x8000: pk=U('>%dh'%s.ax,v,h);h+=2*s.ax
                else: pk=s.sh[ti&0xfff]
                k=1.0
                if ti&0x4000:
                    a=U('>%dh'%s.ax,v,h);z=U('>%dh'%s.ax,v,h+2*s.ax);h+=4*s.ax
                    for p,l,r in zip(pk,a,z):
                        if p and p!=16384: k*= 0 if r<=16384 else (r-16384)/(r-p)
                else:
                    for p in pk:
                        if p and p!=16384: k=0
                r=q
                P=shared
                if ti&0x2000: P,r=pts(v,r)
                m=N if P is None else len(P)
                dx,r=deltas(v,r,m);dy,r=deltas(v,r,m); q+=sz
                if not k: continue
                if P is not None:
                    fx=[None]*N;fy=[None]*N
                    for i,a,bb in zip(P,dx,dy): fx[i]=a;fy[i]=bb
                    E=list(ends)+[n,n+1,n+2,n+3]
                    iup(X,fx,E,N);iup(Y,fy,E,N);dx,dy=fx,fy
                for i in range(N): TX[i]+=k*dx[i];TY[i]+=k*dy[i]
        RX=[round(a+b) for a,b in zip(X,TX)];RY=[round(a+b) for a,b in zip(Y,TY)]
        o=RX[n];adv=RX[n+1]-o;RX=[a-o for a in RX[:n]];RY=RY[:n]
        out=struct.pack('>hhhhh',len(ends),min(RX),min(RY),max(RX),max(RY))+struct.pack('>%dH'%len(ends),*ends)+b'\0\0'
        F=bytearray();xb=bytearray();yb=bytearray();px=py=0
        for i in range(n):
            f=on[i]
            for d,bu,sh,sm in((RX[i]-px,xb,2,16),(RY[i]-py,yb,4,32)):
                if d==0: f|=sm
                elif -256<d<256: f|=sh|(sm if d>0 else 0);bu.append(abs(d))
                else: bu+=struct.pack('>h',d)
            F.append(f);px,py=RX[i],RY[i]
        out+=bytes(F+xb+yb)
        return out+b'\0'*(-len(out)%4),adv,min(RX),n,len(ends)
B=load('Assets/Fonts/SourceHanSerifSC-Heavy.ttf');V=VF('C:/Windows/Fonts/NotoSerifSC-VF.ttf')
fv=V.T['fvar'];print('axis',fv[16:20],[x/65536 for x in U('>iii',fv,20)],'upm',U('>H',B['head'],18),U('>H',V.T['head'],18))
bm=cmap(B['cmap']);vm=cmap(V.T['cmap']);bl=loca(B);n0=len(bl)-1
want=[c for r in((0xa0,0x100),(0x2010,0x2040),(0x2190,0x2194),(0x2460,0x2474),(0x3000,0x3020),(0x4e00,0xa000),(0xff00,0xff66)) for c in range(*r) if c in vm and c not in bm]
t=time.time();gl=[];glyf=bytearray(B['glyf'][:bl[-1]]);glyf+=b'\0'*(-len(glyf)%4);L=list(bl[:-1]);H=[metrics(B,g) for g in range(n0)];end=len(glyf);mp=mc=0;skip=0;done={}
L.append(bl[-1]);L[-1]=end
for c in want:
    g=vm[c]
    if g in done: bm[c]=done[g];continue
    r=V.heavy(g)
    if r is None: skip+=1;continue
    d,a,l,p,k=r; bm[c]=done[g]=len(H);H.append((a,l));glyf+=d;L.append(len(glyf));mp=max(mp,p);mc=max(mc,k)
print('added',len(done),'skipped composite',skip,'%.1fs'%(time.time()-t))
N=len(H);O={k:B[k] for k in B if k in('OS/2','head','hhea','maxp')}
O['glyf']=bytes(glyf);O['loca']=struct.pack('>%dI'%len(L),*L);assert len(L)==N+1
O['hmtx']=b''.join(struct.pack('>Hh',*x) for x in H)
h=bytearray(O['head']);struct.pack_into('>h',h,50,1);struct.pack_into('>I',h,8,0);O['head']=bytes(h)
h=bytearray(O['hhea']);struct.pack_into('>H',h,34,N);O['hhea']=bytes(h)
m=bytearray(O['maxp']);struct.pack_into('>H',m,4,N);a,b=U('>HH',m,6);struct.pack_into('>HH',m,6,max(a,mp),max(b,mc));O['maxp']=bytes(m)
O['post']=struct.pack('>IIhhIIIII',0x30000,0,-100,50,0,0,0,0,0)
G=[]
for c in sorted(bm):
    if G and G[-1][1]==c-1 and G[-1][2]+c-G[-1][0]==bm[c]: G[-1][1]=c
    else: G.append([c,c,bm[c]])
O['cmap']=struct.pack('>HHHHI',0,1,3,10,12)+struct.pack('>HHIII',12,0,16+12*len(G),0,len(G))+b''.join(struct.pack('>III',*x) for x in G)
nm=[(0,'Based on Source Han Serif / Noto Serif SC, (c) Adobe, SIL Open Font License 1.1'),(1,'Fengshen Serif'),(2,'Regular'),(4,'Fengshen Serif'),(6,'FengshenSerif'),(13,'SIL Open Font License 1.1')]
st=b'';rec=b''
for i,s in nm: e=s.encode('utf-16-be');rec+=struct.pack('>HHHHHH',3,1,0x409,i,len(e),len(st));st+=e
O['name']=struct.pack('>HHH',0,len(nm),6+12*len(nm))+rec+st
def cs(b):
    b+=b'\0'*(-len(b)%4);a=array('I',b);a.byteswap();return sum(a)&0xffffffff
k=len(O);e=k.bit_length()-1;head=struct.pack('>IHHHH',0x10000,k,16<<e,e,16*k-(16<<e));off=12+16*k;dirr=b'';body=b'';hp=0
for t0 in sorted(O):
    b=O[t0];dirr+=struct.pack('>4sIII',t0.encode(),cs(b),off,len(b))
    if t0=='head': hp=off
    p=b+b'\0'*(-len(b)%4);body+=p;off+=len(p)
f=bytearray(head+dirr+body);struct.pack_into('>I',f,hp+8,(0xB1B0AFBA-cs(bytes(f)))&0xffffffff)
open('Assets/Fonts/FengshenSerif.ttf','wb').write(f);print(N,len(f))
