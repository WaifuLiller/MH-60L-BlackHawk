r"""One file for the whole mod: attaches the folder of files to the end of the DLL, where src\Files.cs reads them.
python pack.py pack <built dll> <mark> <version> <folder> <out dll>      python pack.py unpack <packed dll> <mark> <new folder>      python pack.py list <packed dll> <mark>
mark: exactly 8 ASCII characters, the same as the mod's Files.Mark (MH-60: MH60PACK). Each mod has its own, so two mods made with the kit never read each other's files.
version: the DLL's own, three numbers. After a hot reload the DLL does not know its path; with several copies about, the one with its version is read."""
import io,os,re,struct,sys,zlib
from concurrent.futures import ThreadPoolExecutor
def marked(m):
    b=m.encode('ascii','replace')
    if len(b)!=8 or not m.isascii() or not m.isprintable(): raise SystemExit(f'the mark must be exactly 8 ASCII characters, not {m!r}')
    return b
def text(s):
    b=s.encode()
    if len(b)>127: raise SystemExit(f'name too long: {s}')
    return bytes([len(b)])+b
def index(f,mark):
    f.seek(0,2); end=f.tell()
    if end<1024: return None
    f.seek(end-20); at,n,m=struct.unpack('<qi8s',f.read(20))
    if m!=mark or at<=0 or n<0 or at+n+20!=end: return None
    f.seek(at); b=io.BytesIO(f.read(n)); s=lambda: b.read(b.read(1)[0]).decode(); v=s(); L={}
    for _ in range(struct.unpack('<i',b.read(4))[0]): k=s(); L[k]=struct.unpack('<qii?',b.read(17))
    return v,L
def already(base):
    """Whatever its mark: the last 20 bytes point at a list that ends right there."""
    at,n=struct.unpack('<qi',base[-20:-8]); return at>0 and n>0 and at+n+20==len(base)
def get(f,e):
    f.seek(e[0]); b=f.read(e[1]); b=zlib.decompress(b,-15) if e[3] else b
    if len(b)!=e[2]: raise SystemExit('a file came back with the wrong length')
    return b
def squeeze(b): c=zlib.compressobj(9,zlib.DEFLATED,-15); return c.compress(b)+c.flush()
def pack(dll,mark,version,folder,out):
    mark=marked(mark); base=open(dll,'rb').read()
    if not re.fullmatch(r'\d+\.\d+\.\d+',version): raise SystemExit(f'version {version!r}: three numbers, like 0.1.0')
    if base[:2]!=b'MZ' or already(base): raise SystemExit(f'{dll} is not a DLL, or already packed')
    names=sorted(n for n in os.listdir(folder) if os.path.isfile(os.path.join(folder,n)) and not n.endswith('.part'))
    if not names: raise SystemExit(f'{folder} is empty')
    if len({n.lower() for n in names})!=len(names): raise SystemExit('two files whose names differ only in capitals')
    def one(n): b=open(os.path.join(folder,n),'rb').read(); z=squeeze(b); return (n,b,z,True) if len(z)<.97*len(b) else (n,b,b,False)
    with ThreadPoolExecutor(6) as p: all_=list(p.map(one,names))
    tmp=out+'.part'; rows=b''
    with open(tmp,'wb') as f:
        f.write(base)
        for n,b,z,d in all_: rows+=text(n)+struct.pack('<qii?',f.tell(),len(z),len(b),d); f.write(z)
        at=f.tell(); head=text(version)+struct.pack('<i',len(all_))+rows; f.write(head+struct.pack('<qi',at,len(head))+mark)
    with open(tmp,'rb') as f:      # read back before it counts
        v,L=index(f,mark)
        if v!=version or len(L)!=len(names) or any(get(f,L[n])!=b for n,b,_,_ in all_): raise SystemExit('the packed file does not read back')
    os.replace(tmp,out); print(f'{out}: {len(names)} files, {sum(len(x[1]) for x in all_)/1e6:.2f} MB as {(os.path.getsize(out)-len(base))/1e6:.2f} MB, mark {mark.decode()}, version {version}, read back and equal')
def opened(f,mark):
    r=index(f,marked(mark))
    if r is None: raise SystemExit(f'no files with the mark {mark} in it')
    return r
def unpack(dll,mark,folder):
    with open(dll,'rb') as f:
        L=opened(f,mark)[1]; os.makedirs(folder)
        for n,e in L.items():
            if os.path.basename(n)!=n: raise SystemExit(f'bad name {n!r}')
            with open(os.path.join(folder,n),'wb') as o: o.write(get(f,e))
def show(dll,mark):
    with open(dll,'rb') as f:
        v,L=opened(f,mark); print('version',v)
        for n,e in L.items(): print(f'{e[2]:>10} {n}')
if __name__=='__main__':
    do={'pack':(pack,5),'unpack':(unpack,3),'list':(show,2)}; a=sys.argv[1:]
    if not a or a[0] not in do or len(a)-1!=do[a[0]][1]: raise SystemExit(__doc__)
    do[a[0]][0](*a[1:])
