"""Build standard and Retina representations from SoraCopy V01.1 artwork."""
import io,struct
from pathlib import Path
from PIL import Image

root=Path(__file__).resolve().parents[1]
main=Image.open(root/'SoraCopy-1024.png').convert("RGBA")
mini=Image.open(root/'Avatar.png').convert("RGBA")
def png(n):
    if n==1024:
        return (root/'SoraCopy-1024.png').read_bytes()
    stream=io.BytesIO()
    (mini if n<32 else main).resize((n,n),Image.Resampling.LANCZOS).save(stream,'PNG',optimize=True)
    return stream.getvalue()
def chunk(name,b):
    return struct.pack('>4sI',name.encode('ascii'),len(b)+8)+b
sizes={'icp4':16,'icp5':32,'icp6':64,'ic07':128,'ic08':256,'ic09':512,
       'ic11':32,'ic12':64,'ic13':256,'ic14':512,'ic10':1024}
result=root/'SoraCopy.icns'
result.write_bytes(chunk('icns',b''.join(chunk(tag,png(n)) for tag,n in sizes.items())))
with Image.open(result) as check:
    assert check.size==(1024,1024) and check.convert('RGBA').tobytes()==main.tobytes()
    print('ICNS',check.info.get('sizes'))
