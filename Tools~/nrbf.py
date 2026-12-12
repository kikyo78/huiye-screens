# Reads a .NET BinaryFormatter file as plain data. Nothing from the file is executed.
import struct,sys
PRIM={1:('?',1),2:('B',1),5:None,6:('d',8),7:('h',2),8:('i',4),9:('q',8),10:('b',1),11:('f',4),12:('q',8),13:('Q',8),14:('H',2),15:('I',4),16:('Q',8)}
class R:
    def __init__(s,b): s.b,s.i,s.cls,s.obj=b,0,{},{}
    def u(s,f,n): v=struct.unpack_from('<'+f,s.b,s.i)[0]; s.i+=n; return v
    def st(s):
        n=k=0
        while True:
            c=s.b[s.i]; s.i+=1; n|=(c&127)<<k; k+=7
            if c<128: break
        v=s.b[s.i:s.i+n].decode('utf8','replace'); s.i+=n; return v
    def prim(s,t):
        if t==5 or t==18: return s.st()
        if t==3: c=s.b[s.i]; n=1 if c<128 else 2 if c<224 else 3; v=s.b[s.i:s.i+n].decode(); s.i+=n; return v
        return s.u(*PRIM[t])
    def types(s,n):
        bt=[s.u('B',1) for _ in range(n)]; o=[]
        for t in bt: o.append((t,s.u('B',1) if t in(0,7) else s.st() if t==3 else (s.st(),s.u('i',4)) if t==4 else None))
        return o
    def member(s,ty): return s.prim(ty[1]) if ty[0]==0 else s.rec()
    def fill(s,c,oid):
        o={'$type':c[0]}; s.obj[oid]=o
        for n,t in zip(c[1],c[2]): o[n]=s.member(t)
        return o
    def arr(s,n,ty):
        o=[]
        while len(o)<n:
            v=s.rec() if ty[0]!=0 else s.prim(ty[1]); o.extend([None]*v[1] if isinstance(v,tuple) and v[0]=='nulls' else [v])
        return o
    def rec(s):
        while True:
            t=s.u('B',1)
            if t==12: s.u('i',4); s.st(); continue
            break
        if t==0: s.i+=16; return s.rec()
        if t in(5,4): oid=s.u('i',4); nm=s.st(); n=s.u('i',4); ms=[s.st() for _ in range(n)]; ty=s.types(n); (s.u('i',4) if t==5 else 0); c=(nm,ms,ty); s.cls[oid]=c; return s.fill(c,oid)
        if t==1: oid=s.u('i',4); ref=s.u('i',4); c=s.cls[ref]; s.cls[oid]=c; return s.fill(c,oid)
        if t==6: oid=s.u('i',4); v=s.st(); s.obj[oid]=v; return v
        if t==8: return s.prim(s.u('B',1))
        if t==9: return ('ref',s.u('i',4))
        if t==10: return None
        if t==13: return ('nulls',s.u('B',1))
        if t==14: return ('nulls',s.u('i',4))
        if t==15:
            oid,n,p=s.u('i',4),s.u('i',4),s.u('B',1)
            if p==2: v=s.b[s.i:s.i+n]; s.i+=n
            else: v=[s.prim(p) for _ in range(n)]
            s.obj[oid]=v; return v
        if t in(16,17): oid,n=s.u('i',4),s.u('i',4); v=s.arr(n,(2,None)); s.obj[oid]=v; return v
        if t==7:
            oid,k,rk=s.u('i',4),s.u('B',1),s.u('i',4); ln=[s.u('i',4) for _ in range(rk)]; (k>2 and [s.u('i',4) for _ in range(rk)]); ty=s.types(1)[0]; n=1
            for x in ln: n*=x
            if ty==(0,2): v=s.b[s.i:s.i+n]; s.i+=n
            else: v=s.arr(n,ty)
            s.obj[oid]=v; return v
        if t==11: return ('end',)
        raise ValueError((t,s.i))
def load(path):
    r=R(open(path,'rb').read()); top=r.rec()
    while r.i<len(r.b):
        if r.rec()==('end',): break
    def ok(v,d=0):
        if isinstance(v,tuple) and v and v[0]=='ref': return ok(r.obj.get(v[1]),d+1)
        if d>14: return '...'
        if isinstance(v,dict):
            if v['$type'].startswith('System.Collections.Generic.List'): x=ok(v['_items'],d+1); return x[:v['_size']] if x else []
            return {k:ok(x,d+1) for k,x in v.items()}
        if isinstance(v,list): return [ok(x,d+1) for x in v]
        return v
    return ok(top)
def show(v,d=0,k=''):
    p='  '*d+k
    if isinstance(v,dict): print(p,'{',v['$type'].split(',')[0][:60]); [show(x,d+1,n+':') for n,x in v.items() if n!='$type']
    elif isinstance(v,list): print(p,'[%d]'%len(v)); [show(x,d+1,'-') for x in v[:3]]
    elif isinstance(v,bytes): print(p,'bytes',len(v),v[:8])
    else: print(p,repr(v)[:90])
if __name__=='__main__':
    for f in sys.argv[1:]: print('#####',f); show(load(f))
