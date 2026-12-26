from pathlib import Path
from PIL import Image,ImageFont,ImageDraw,ImageOps,ImageEnhance
import sys,os,io,struct
dst=Path(__file__).resolve().parent
img=ImageOps.exif_transpose(Image.open(sys.argv[1])).convert("RGB")
img=img.resize((1010,1010),Image.Resampling.LANCZOS)
def shape(im,r,edge):
    n=im.width
    mask=Image.new("L",(n,n))
    ImageDraw.Draw(mask).rounded_rectangle((0,0,n-1,n-1),radius=r,fill=255)
    im.putalpha(mask)
    dc=ImageDraw.Draw(im)
    dc.rounded_rectangle((2,2,n-3,n-3),radius=r-1,outline=edge,width=4)
    return im
n=1024
# White ring fit from visible contours (pixel centers). Pillow crop coordinates count from pixel edges.
cx,cy=491.0,457.72
def centered(r):
    return ImageEnhance.Contrast(img.resize((n,n),Image.Resampling.LANCZOS,box=(cx-r,cy-r,cx+r,cy+r))).enhance(1.06).convert('RGBA')
def roundmark(r):
    v=centered(r);m=Image.new('L',(n,n));ImageDraw.Draw(m).ellipse((0,0,n-1,n-1),fill=255);v.putalpha(m)
    return v
badge=roundmark(415)
badge.save(dst/'Portrait-1024.png')
badge.resize((256,256),Image.Resampling.LANCZOS).save(dst/'Avatar.png')
mini=badge
art=ImageEnhance.Color(centered(415)).enhance(1.09)
mask=Image.new('L',(1,n))
for y in range(n):
    q=min(1,max(0,(y-684)/168))
    mask.putpixel((0,y),int((3*q*q-2*q*q*q)*251))
art=Image.composite(Image.new('RGBA',(n,n),(12,24,39,255)),art,mask.resize((n,n)))
font=ImageFont.truetype(os.path.join(os.environ.get('WINDIR','C:/Windows'),'Fonts','segoeuib.ttf'),193)
dc=ImageDraw.Draw(art)
word='SoraCopy';gap=-6
x=(n-sum(font.getlength(z)+gap for z in word)+gap)/2
for i,z in enumerate(word):
    dc.text((x,942),z,font=font,anchor='ls',fill='#F3F8FF' if i<4 else '#70F2D4',stroke_width=1,stroke_fill='#F3F8FF' if i<4 else '#70F2D4')
    x+=font.getlength(z)+gap
art=shape(art,227,(118,149,185,255))
art.save(dst/'SoraCopy-1024.png')
frames=[]
for d in [16,20,24,32,40,48,64,96,128,256]:
    base=mini if d<32 else art
    data=io.BytesIO()
    base.resize((d,d),Image.Resampling.LANCZOS).save(data,format='PNG',optimize=True)
    frames.append((d,data.getvalue()))
with open(dst/'SoraCopy.ico','wb') as f:
    f.write(struct.pack('<HHH',0,1,len(frames)))
    offset=6+16*len(frames)
    for d,b in frames:
        f.write(struct.pack('<BBBBHHII',d%256,d%256,0,0,1,32,len(b),offset))
        offset+=len(b)
    for _,b in frames:f.write(b)
print('ICO',Image.open(dst/'SoraCopy.ico').ico.sizes())
