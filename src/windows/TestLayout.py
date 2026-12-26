"""Run with Check.exe (or SORACOPY_CHECK). Only use --icons with an isolated test handler."""
import sys,os,struct,tempfile,subprocess,shutil
from pathlib import Path
from PIL import Image
exe=Path(os.environ.get('SORACOPY_CHECK',Path(__file__).parent/'Check.exe')).resolve()
icons='--icons' in sys.argv
def run(src,dst,action='copy',expect=None):
    p=subprocess.run([exe,action,src,dst],capture_output=True,timeout=45)
    log=(p.stdout+p.stderr).decode('utf8','replace')
    assert p.returncode==0 and (not expect or expect in log),log
def write(name,data):
    path=src/name
    path.parent.mkdir(parents=True,exist_ok=True)
    path.write_bytes(data)
def check(dst,*expected):
    actual={p.relative_to(dst).as_posix() for p in dst.rglob('*') if p.is_file() and p.suffix!='.tsv'}
    assert actual==set(expected),(actual,expected)
    for p in dst.rglob('*'):
        if p.is_dir(): assert any(p.iterdir()),p
def box(tag,b):return struct.pack('>I',len(b)+8)+tag+b
def mov(tag):
    a=box(b'stsd',struct.pack('>II',0,1)+box(tag,b''))
    for b in (b'stbl',b'minf',b'mdia',b'trak',b'moov'):a=box(b,a)
    return a
def sony(i):
    uid=bytes.fromhex('060A2B340101010501010D4313000000')+bytes([i])*16
    write('Clip/A001/A001.MXF',b'\x06\x0e\x2b\x34\x44\x01\x00\x20'+uid)
    write('Clip/A001/A001M01.XML',b'<TargetMaterial umidRef="'+uid.hex().encode()+b'"/>')
    write('Thmbnl/A001T01.JPG',b'')
    Image.new('RGB',(16,16),(i,80,80)).save(src/'Thmbnl/A001T01.JPG')
def m4():
    write('PRIVATE/M4ROOT/CLIP/C001.MP4',mov(b'hvc1'))
    write('PRIVATE/M4ROOT/CLIP/C001M01.XML',b'<xml/>')
    write('PRIVATE/M4ROOT/CLIP/C002.MOV',mov(b'avc1'))
with tempfile.TemporaryDirectory(dir=Path.cwd()) as tmp:
    root=Path(tmp)
    src=root/'raw'
    sony(1)
    raw=['A001.MXF','XML/A001M01.XML','Thmbnl/A001T01.JPG']
    normal=['C001.MP4','C002.MOV','XML/C001M01.XML']
    run(src,root/'a','link' if icons else 'copy','previews 1' if icons else 'OK')
    check(root/'a',*['video/'+x for x in raw])
    if icons:
        run(src,root/'a','relink','Linked: 1')
        run(src,root/'a/video','relink','Linked: 1')
        shutil.copytree(root/'a/video',root/'old/MXF')
        run(src,root/'old','relink','Linked: 1')
        run(src,root/'old/MXF','relink','Linked: 1')
    src=root/'normal'
    m4()
    write('DCIM/100MSDCF/PIC.ARW',b'photo')
    run(src,root/'b')
    check(root/'b','Picture/RAW/PIC.ARW',*['video/'+x for x in normal])
    src=root/'mix'
    m4();sony(2)
    run(src,root/'c','mxfonly')
    check(root/'c',*['video/RAW/'+x for x in raw])
    run(src,root/'c','m4only')
    check(root/'c',*['video/RAW/'+x for x in raw],*['video/非RAW/'+x for x in normal])
    run(src,root/'c','copy','reused 6')
    sony(3)
    run(src,root/'c','link' if icons else 'copy','previews 1' if icons else 'OK')
    for f in raw:assert (root/'c/video/RAW'/f.replace('A001','A001_02')).is_file()
    if icons:
        for f in ('c','c/video','c/video/RAW'):run(src,root/f,'relink','Linked: 2')
    src=root/'nikon'
    write('DCIM/100NIKON/B.NEV',b'NEV')
    write('DCIM/100NIKON/B.XML',b'xml')
    write('DCIM/100NIKON/C.MOV',mov(b'aprh'))
    run(src,root/'d')
    check(root/'d','video/B.NEV','video/XML/B.XML','video/C.MOV')
    write('DCIM/100NIKON/D.MOV',mov(b'apch'))
    run(src,root/'e')
    check(root/'e','video/RAW/B.NEV','video/RAW/XML/B.XML','video/RAW/C.MOV','video/非RAW/D.MOV')
    src=root/'canon'
    write('CONTENTS/CLIPS001/C.MXF',b'CANON')
    write('CONTENTS/CLIPS001/C.CIF',b'CI')
    run(src,root/'f')
    check(root/'f','video/C.MXF','video/配套文件/C.CIF')
    sony(4)
    run(src,root/'g')
    check(root/'g','video/非RAW/C.MXF','video/非RAW/配套文件/C.CIF',*['video/RAW/'+x for x in raw])
    src=root/'dji'
    for ext in ['MP4','SRT','lRF','ThM','WAV','DNG','JPG','XML','BIN']:
        write('DCIM/100MEDIA/DJI_0001.'+ext,mov(b'avc1') if ext=='MP4' else ext.encode())
    run(src,root/'h')
    check(root/'h','video/DJI_0001.MP4','video/DJI_0001.SRT','video/配套文件/DJI_0001.WAV',
          'Picture/RAW/DJI_0001.DNG','Picture/JPG/DJI_0001.JPG','video/XML/DJI_0001.XML','其他文件/DCIM/100MEDIA/DJI_0001.BIN')
    src=root/'photos'
    write('DCIM/100MSDCF/PIC.ARW',b'photo')
    run(src,root/'j')
    check(root/'j','Picture/RAW/PIC.ARW')
print('PASS layout, metadata, mixed card, independent selections, collisions, dedup, photos, DJI, icons='+str(icons))
