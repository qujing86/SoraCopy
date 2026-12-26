"""Check both distributable ZIPs, permission bits, native payloads, artwork and single-file content."""
import io,zipfile,plistlib,struct,sys,hashlib,json
from pathlib import Path
from PIL import Image

src=Path(__file__).resolve().parents[1]
dist=Path(sys.argv[1])
prefix='SoraCopy.app/Contents/'
sha=lambda b:hashlib.sha256(b).digest()
def blob(f):
    n=shift=0
    while True:
        t=f.read(1)[0]
        n|=(t&127)<<shift
        if t<128:break
        shift+=7
    return f.read(n).decode()
def check_app(data,arch):
    marker=data.index(bytes.fromhex('8b1202b96a612038727b930214d7a03213f5b9e6efae3318ee3b2dce24b36aae'))
    offs=struct.unpack_from('<Q',data,marker-8)[0]
    f=io.BytesIO(data)
    f.seek(offs)
    major,minor,count=struct.unpack('<III',f.read(12))
    assert major==6 and count>100
    blob(f);f.read(40)
    entries={}
    for _ in range(count):
        pos,size,compressed,kind=struct.unpack('<QQQB',f.read(25))
        name=blob(f)
        assert compressed==0 and pos+size<=offs and name not in entries
        entries[name]=(pos,size)
    def read(name):
        pos,size=entries[name]
        return data[pos:pos+size]
    assert 'System.Private.CoreLib.dll' in entries and 'Avalonia.Native.dll' in entries
    dll=read('SoraCopy.dll')
    assert b'Mac.V01.2.2' in dll and (src/'Avatar.png').read_bytes() in dll
    assert '按相机编号归档'.encode('utf-16le') in dll
    assert all(t not in dll for t in [b'TestUI',b'proof-options',b'SORA_PROOF'])
    rt=json.loads(read('SoraCopy.runtimeconfig.json'))['runtimeOptions']
    assert rt['includedFrameworks'][0]['name']=='Microsoft.NETCore.App'
    deps=json.loads(read('SoraCopy.deps.json'))
    assert deps['runtimeTarget']['name'].endswith('/osx-'+arch)
    assert 'SoraCopy/1.2.2' in deps['libraries']
    print('  Embedded app, UI, avatar and runtime OK',len(entries),arch)
for arch,name,cpu in [('arm64','Apple-Silicon',0x100000c),('x64','Intel',0x1000007)]:
    file=dist/('SoraCopy-Mac.V01.2.2-'+name+'.zip')
    print(file.name,sha(file.read_bytes()).hex())
    with zipfile.ZipFile(file) as z:
        assert z.testzip() is None
        assert len(z.namelist())==8 and all(p.startswith(prefix) for p in z.namelist())
        read=lambda p:z.read(prefix+p)
        info=plistlib.loads(read('Info.plist'))
        assert info['CFBundleExecutable']=='SoraCopy' and info['CFBundleShortVersionString']=='1.2.2'
        assert info['CFBundleIconFile']=='SoraCopy.icns' and info['LSMinimumSystemVersion']=='12.0'
        res=plistlib.loads(read('_CodeSignature/CodeResources'))['files2']
        icon=read('Resources/SoraCopy.icns')
        assert icon==(src/'SoraCopy.icns').read_bytes()
        for resource in ['Resources/SoraCopy.icns','Resources/ThirdPartyNotices.txt']:
            assert sha(read(resource))==res[resource]['hash2']
        with Image.open(io.BytesIO(icon)) as image:
            assert image.size==(1024,1024) and len(image.info['sizes'])==11
            assert image.convert('RGBA').tobytes()==Image.open(src/'SoraCopy-1024.png').convert('RGBA').tobytes()
        for n in ['SoraCopy','libAvaloniaNative.dylib','libHarfBuzzSharp.dylib','libSkiaSharp.dylib']:
            path='MacOS/'+n
            assert z.getinfo(prefix+path).external_attr>>16==0o100755
            data=read(path)
            if data[:4]==bytes.fromhex('cafebabe'):
                slices=[struct.unpack_from('>5I',data,8+20*i) for i in range(struct.unpack_from('>I',data,4)[0])]
                pos,size=next((p,s) for c,_,p,s,_ in slices if c==cpu)
                data=data[pos:pos+size]
            magic,kind,_,_,ncmds=struct.unpack_from('<5I',data)
            assert magic==0xfeedfacf and kind==cpu
            pos=32;sig=None
            for i in range(ncmds):
                cmd,num=struct.unpack_from('<II',data,pos)
                if cmd==0x1d:sig=struct.unpack_from('<I',data,pos+8)[0]
                pos+=num
            assert sig and struct.unpack_from('>I',data,sig)[0]==0xfade0cc0
            slots=struct.unpack_from('>I',data,sig+8)[0]
            candidates=[sig+struct.unpack_from('>I',data,sig+16+i*8)[0] for i in range(slots)]
            cdstart=next(p for p in candidates if data[p:p+4]==bytes.fromhex('fade0c02') and data[p+37]==2)
            cd=data[cdstart:cdstart+struct.unpack_from('>I',data,cdstart+4)[0]]
            magic,_,_,flags,offset,_,_,pages,length=struct.unpack_from('>9I',cd)
            assert magic==0xfade0c02 and flags&2 and cd[36:38]==bytes([32,2]) and sig==length
            step=1<<cd[39]
            assert pages==(length+step-1)//step
            assert cd[offset:offset+pages*32]==b''.join(sha(data[i:min(i+step,length)]) for i in range(0,length,step))
            if n=='SoraCopy':
                assert sha(read('Info.plist'))==cd[offset-32:offset]
                assert sha(read('_CodeSignature/CodeResources'))==cd[offset-96:offset-64]
                check_app(data,arch)
            else:
                assert sha(cd)[:20].hex() in res[path]['requirement']
        print('  ZIP, icon, plist, ad hoc page hashes, architectures, permissions OK')
