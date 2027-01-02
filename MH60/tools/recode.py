"""python recode.py <built dll> <finished dll> <version> <out dll> [folder]      new code in front of the files another finished DLL already carries: for a change in the code only. Copies, squeezes nothing.
folder: files that are new or changed; only those are squeezed. drop.txt in it: names that go. The mark was UH60PACK up to 1.2.9: a finished DLL with that one is read too."""
import os,struct,sys; sys.path.insert(0,os.path.join(os.path.dirname(os.path.abspath(__file__)),'..','..','HeliKit','tools')); import pack
new,old,version,out=sys.argv[1:5]; F=sys.argv[5] if len(sys.argv)>5 else None; o=open(old,'rb'); L=(pack.index(o,b'MH60PACK') or pack.opened(o,'UH60PACK'))[1]; base=open(new,'rb').read(); rows=b''
if pack.already(base): raise SystemExit(f'{new} already carries files')
own={n:open(os.path.join(F,n),'rb').read() for n in os.listdir(F)} if F else {}; gone=own.pop('drop.txt',b'').decode().split(); L={n:e for n,e in L.items() if n not in gone}
def raw(g,e): g.seek(e[0]); return g.read(e[1])
with open(out,'wb') as f:
    f.write(base)
    for n in sorted({*L,*own}):
        if n in own: b=own[n]; z=pack.squeeze(b); d=len(z)<.97*len(b); z=z if d else b; e=(0,len(z),len(b),d)
        else: e=L[n]; z=raw(o,e)
        rows+=pack.text(n)+struct.pack('<qii?',f.tell(),*e[1:]); f.write(z)
    at=f.tell(); h=pack.text(version)+struct.pack('<i',len({*L,*own}))+rows; f.write(h+struct.pack('<qi',at,len(h))+b'MH60PACK')
f=open(out,'rb'); v,M=pack.opened(f,'MH60PACK'); f.seek(0)
if v!=version or f.read(len(base))!=base or set(M)!={*L,*own} or any(pack.get(f,M[n])!=own[n] if n in own else M[n][1:]!=L[n][1:] or raw(f,M[n])!=raw(o,L[n]) for n in M): raise SystemExit('the file does not read back')
print(f'{out}: {version}, {len(M)} files, {len(own)} of them new or changed: {" ".join(sorted(own))}; the rest as in {old}; read back and equal')
