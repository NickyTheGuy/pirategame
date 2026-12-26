"""Paint the cargo goods' shared 4 x 4 swatch sheet. Python, Pillow and NumPy.
Georgia Bold is rasterised from a local installation. Supply a font path if needed.
"""
from pathlib import Path
import sys, math, random
import numpy as np

root=Path(__file__).resolve().parents[1]
sys.path.insert(0,str(root/'Builds/PaintTools'))
from PIL import Image,ImageDraw,ImageFont,ImageColor

dest=root/'Assets/Shipwright/Resources/Goods'
dest.mkdir(exist_ok=True,parents=True)
font=sys.argv[1] if len(sys.argv)>1 else 'C:/Windows/Fonts/georgiab.ttf'
rng=np.random.default_rng(1904)
r=random.Random(1701)
S=512
atlas=Image.new('RGB',(S*4,S*4))
y,x=np.mgrid[:S,:S]/S
def noise(w,h):
    return np.asarray(Image.fromarray(rng.normal(size=(h,w)).astype('float32')).resize((S,S),Image.Resampling.BICUBIC))
def col(c):return np.array(ImageColor.getrgb('#'+c))
def paint(c,tone,b=None):
    if not b:a=col(c)*(1+tone[...,None])
    else:a=col(c)+(col(b)-col(c))*tone.clip(0,1)[...,None]
    return Image.fromarray(a.clip(0,255).astype('uint8'))
def put(i,im):
    atlas.paste(im,(i%4*S,i//4*S))
def text(d,at,s,sz,ink,outline=0,rim='#f9d687'):
    d.text(at,s,anchor='mm',font=ImageFont.truetype(font,sz),fill=ink,stroke_width=outline,stroke_fill=rim)
def ring(d,box,color,w=2):
    d.ellipse(box,outline=color,width=w)
def star(d,cx,cy,r,ink,n=4):
    p=[(cx+math.sin(a*math.pi/n)*(r if a%2==0 else r*.28),
        cy+math.cos(a*math.pi/n)*(r if a%2==0 else r*.28)) for a in range(2*n)]
    d.polygon(p,fill=ink)

grain=noise(490,490)
fleck=noise(134,130)
cloud=noise(9,8)
paper=.048*grain+.025*fleck+.024*cloud+.022*noise(35,21)
# A dark honey bottle with faint vertical waves and a lighter heel.
v=.18+.5*y+.08*noise(28,3)+.016*grain+.16*np.exp(-((y-.89)/.10)**2)
put(0,paint('2a0e08',v,'c0590b'))
im=paint('efd39a',paper-.12*((x-.5)**2+(y-.5)**2))
d=ImageDraw.Draw(im)
red,sepia,gold,pale='#85231c','#3e2114','#c88024','#fff0bb'
for inset,w,c in ((4,12,red),(18,3,red),(25,3,gold),(35,1,sepia)):
    d.rounded_rectangle((inset,inset,511-inset,511-inset),radius=24,outline=c,width=w)
for u in [63,449]:
    for v in [63,449]:
        ring(d,(u-19,v-19,u+19,v+19),red,3)
        star(d,u,v,15,sepia,8)
for i in range(48):
    a=math.pi*(i/47-.5)
    d.line((256+85*math.sin(a),204-85*math.cos(a),256+113*math.sin(a),204-113*math.cos(a)),fill=gold,width=2)
# Custom tall ship woodcut.
d.polygon([(151,203),(365,194),(327,224),(196,224),(175,214)],sepia)
for i,(u,v) in enumerate([(202,129),(252,89),(297,115)]):
    d.line((u,v-14,u,206),sepia,4)
    d.polygon([(u,v-14),(u-33,v-10),(u,v-4)],red)
    for j in range(2):
        h=(189-v)//2
        w=[21,25,18][i]+4*j
        a=v+j*h
        d.polygon([(u-w,a),(u+w,a),(u+w-5,a+h*.5),(u+w+4,a+h-2),(u-w-4,a+h-2),(u-w+4,a+h*.5)],sepia)
        d.line((u-w+4,a+5,u+w-4,a+5),pale,2)
d.polygon([(325,186),(370,186),(323,130)],sepia)
for u in range(185,339,13):d.rectangle((u,207,u+6,211),pale)
for i in range(2):
    d.line([(j,228+8*i+2*math.cos(j*.22)) for j in range(146+18*i,366-18*i)],sepia,3)
for u in (80,432):
    star(d,u,171,25,red,8)
text(d,(256,63),'R E D    J A C K A L',25,red)
text(d,(256,308),'RUM',131,red,2,sepia)
d.rounded_rectangle((58,379,454,426),radius=7,fill=red)
text(d,(256,401),'S P I C E D    R E S E R V E',22,pale)
text(d,(256,454),'★    X O    ★'.replace('★','•'),27,sepia)
put(1,im)
put(2,paint('ac2118',.033*grain+.074*cloud+.06*fleck))
put(3,paint('bb7944',paper+.08*noise(30,32)-.38*(fleck>1.25)))
rope=.083*grain+.09*noise(68,11)+.07*np.sin(6.28*(x*6+y*25))
put(4,paint('daaa65',rope))
# Cured leaf. The veins branch out from the midrib.
dist=abs(x-.5)
a=(y+.46*dist+.03*noise(7,9))*10%1
veins=(.17*(a<.11)-.16*(a>.94)+.24*np.exp(-(dist/.016)**2))
put(5,paint('a4541e',paper+.13*noise(29,5)+.095*cloud+veins-.6*dist))
put(6,paint('e48724',paper+.068*cloud+.06*noise(28,7)-.13*(fleck>1.4)))
put(7,paint('813920',paper+.13*noise(18,6)+.1*noise(19,12)))
# Woven linen with double blue selvedge.
weave=.062*(np.sin(539*x)+np.cos(695*y))+.033*noise(104,4)+.05*grain
im=paint('f5dfad',weave+.03*cloud)
d=ImageDraw.Draw(im)
for v in (21,32,480,491):d.line((0,v,S,v),'#48657b',6 if v in (21,491) else 3)
put(8,im)
u=y+.03*noise(6,9)+.007*noise(14,25)
k=(x-.28)**2*15+(y-.56)**2*47
u+=.063*np.exp(-k*2)
put(9,paint('c07436',paper+.073*noise(11,90)+.08*np.sin(u*140)+.047*noise(9,215)-.36*np.exp(-k*8)))
put(10,paint('748330',paper+.09*noise(29,6)+veins-.49*dist))
put(11,paint('47536a',.1*grain+.078*fleck+.075*cloud+.11*noise(40,37)))
put(12,paint('ffefcd',.11*grain+.052*fleck))
im=paint('d9b274',paper)
d=ImageDraw.Draw(im)
for j,(word,ink) in enumerate([('MUSKET','#213451'),('PISTOL','#8e2b18')]):
    v=256*j
    for p in (12,22):
        d.rectangle((p,v+p,511-p,v+255-p),outline=ink,width=5 if p==12 else 2)
    for u in (58,454):star(d,u,v+56,17,ink,6)
    text(d,(256,v+57),'R O Y A L    S T O R E S',23,ink)
    text(d,(256,v+125),word,86,ink)
    text(d,(256,v+195),'C A R T R I D G E S',28,ink)
put(13,im)
put(14,paint('315071',weave))
put(15,paint('f8b849',.035*grain+.024*cloud+.034*fleck))
atlas.save(dest/'Goods.png')
