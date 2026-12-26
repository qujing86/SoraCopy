# Optional developer tests, Python 3 + Pillow. All images and camera metadata are synthetic.
from pathlib import Path
from PIL import Image
from datetime import datetime
import os, struct, subprocess, hashlib, tempfile
src=Path(__file__).resolve().parent
tmp=Path(tempfile.mkdtemp(prefix='CameraFixtures-',dir=src))
def jpg(f,model='ILCE-7RM5',serial='0010007',day='2026:12:16',lens='998888'):
    f.parent.mkdir(parents=True,exist_ok=True)
    im=Image.new("RGB",(33,24),(22,36,57))
    e=Image.Exif()
    e[0x10f]='SONY'
    e[0x110]=model
    e[0x8769]={0x9003:day+' 00:10:27',0xA435:lens,0xA434:"FE 50mm"}
    if serial:e[0x8769][0xa431]=serial
    im.save(f,exif=e)
def stamp(f,i):
    t=1731000000+int(i*3)
    os.utime(f,(t,t))
def video(root,i,model='ILME-FX5',serial='0002005',day='2026-12-17',inner=None):
    stem='A%03d'%i
    def xml(md,sn):
        return ('<?xml version="1.0" encoding="utf-8"?><NonRealTimeMeta xmlns="urn:sony"><CreationDate value="'+day+'T00:01:02+08:00"/><Lens modelName="Lens123" serialNo="777888"/><Device manufacturer="Sony" modelName="'+md+'" serialNo="'+sn+'"/><CameraUnitMetadataSet><Item name="CameraAttributes" value="'+md+' '+sn+' Version1.00"/></CameraUnitMetadataSet></NonRealTimeMeta>').encode()
    root.mkdir(parents=True,exist_ok=True)
    file=root/(stem+'.MXF')
    file.write_bytes(b'\x06\x0e\x2b\x34'+b'\0'*18000+(xml(*inner) if inner else b''))
    if model:
        side=root/(stem+'M01.XML');side.write_bytes(xml(model,serial));stamp(side,i)
    stamp(file,i)
def call(name,mode='cam-scan',*args):
    cmd=[os.environ.get('SORACOPY_CHECK',str(src/'Check.exe')),mode,str(tmp/name),str(tmp/(name+'-output')),*args]
    r=subprocess.run(cmd,stdout=subprocess.PIPE,stderr=subprocess.STDOUT,timeout=40)
    text=r.stdout.decode('utf8',errors='replace')
    print(name,mode,text.splitlines()[0],flush=True)
    if r.returncode!=0:raise Exception(text)
    return text
def expect(name,label,*keywords):
    t=call(name)
    for word in (label,)+keywords:
        assert word in t,word+' not in '+t
    assert not (tmp/(name+'-output')).exists()
for n,(m,short) in enumerate([('ILCE-7RM5','A7R5'),('ILCE-1M2','A12'),('ILCE-7SM3','A7S3'),('ILME-FX5','FX5'),('Sony ILCE-7M4','A74'),('ILCE-6700','A6700'),('Sony A7R V','A7R5'),('Canon EOS R6 Mark II','R62'),('Canon EOS R6 Mark III','R63'),('Canon EOS R5 C','R5C'),('Canon EOS C50','C50'),('Canon EOS C70','C70'),('NIKON Z6_3','Z63'),('Nikon Z 6 III','Z63'),('NIKON Z 8','Z8'),('NIKON Z 9','Z9'),('NIKON ZR','ZR')]):
    d='photo'+str(n)
    jpg(tmp/d/'DCIM'/'100MSDCF'/'DSC00001.JPG',model=m)
    expect(d,'261216-'+short+'-007','JPG 1')
for k in range(33):
    p=tmp/'mixed'/'DCIM'/'100MSDCF'/('IMG_%03d.JPG'%k)
    jpg(p,model='ILCE-7RM5' if k<13 else 'ILCE-1M2',serial='0000123' if k<8 else '8877555',day='2026:12:13' if k==10 else '2026:12:18')
    stamp(p,k)
    if k<5:p.with_suffix('.ARW').write_bytes(b'raw')
    video(tmp/'mixed'/'Clip',k,'ILCE-7RM5' if k<11 else 'ILCE-1M2','0000123' if k<11 else '0011999',inner=('ILME-FX5','8808888'))
expect('mixed','261213-A7R5-123','JPG 20','XML 20','A7R5 × 24','A12 × 16')
for i in range(2):
    result=call('mixed','cam-copy')
    assert ('new 104' if i==0 else 'reused 104') in result
    assert 'OK' in result
assert (tmp/'mixed-output'/'261213-A7R5-123'/'video'/'XML'/'A032M01.XML').is_file()
assert (tmp/'mixed-output'/'261213-A7R5-123'/'Picture'/'JPG'/'IMG_032.JPG').is_file()
assert (tmp/'mixed-output'/'261213-A7R5-123'/'Picture'/'RAW'/'IMG_004.ARW').is_file()
video(tmp/'tie'/'Clip',1,'ILME-FX5','1100100',inner=('ILCE-1M2','0000999'))
jpg(tmp/'tie'/'DCIM'/'P1.JPG',model='ILCE-1M2',serial='5555999')
expect('tie','261216-FX5-100','XML 1','JPG 1')
video(tmp/'embedded'/'Clip',1,None,inner=('ILME-FX5','1111001'))
expect('embedded','261217-FX5-001','MXF 1')
jpg(tmp/'missing'/'DCIM'/'P.JPG',serial='')
expect('missing','261216-A7R5-','JPG 1')
assert 'OK' in call('missing','cam-copy','261216','ILCE-7RM5','023')
assert (tmp/'missing-output'/'261216-A7R5-023'/'Picture'/'JPG'/'P.JPG').is_file()
for i in range(2):jpg(tmp/'serialtie'/'DCIM'/('DSC%d.JPG'%i),serial='999888'+str(i))
expect('serialtie','261216-A7R5-','A7R5 × 2')
for i in range(2):jpg(tmp/'modeltie'/'DCIM'/('DSC%d.JPG'%i),model=['ILCE-1M2','ILCE-7RM5'][i])
expect('modeltie','261216--')
video(tmp/'side'/'Clip',1,'ILME-FX5','0001234',inner=('ILCE-7RM5','9997771'))
expect('side','261217-FX5-234')
jpg(tmp/'old'/'DCIM'/'A.JPG')
call('old','copy')
assert (tmp/'old-output'/'Picture'/'JPG'/'A.JPG').is_file()
assert not (tmp/'old-output'/'261216-A7R5-007').exists()
print('PASS',tmp.name)
