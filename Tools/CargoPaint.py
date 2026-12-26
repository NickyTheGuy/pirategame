"""Draw the cargo atlas. Run with Python, numpy, Pillow and local Georgia Bold."""
from pathlib import Path
import sys
import math
import random
import numpy as np

root = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(root / 'Builds/PaintTools'))
from PIL import Image, ImageDraw, ImageFont, ImageColor

out = root / 'Assets/Shipwright/Resources/Cargo'
out.mkdir(parents=True, exist_ok=True)
rng = np.random.default_rng(1712)
rand = random.Random(1712)
rgb = lambda hex: np.array(ImageColor.getrgb('#'+hex))
def image(a):
    return Image.fromarray(a.clip(0,255).astype('uint8'))

def noise(w,h,nx,ny):
    grid = Image.fromarray(rng.normal(size=(ny,nx)).astype('float32'))
    return np.array(grid.resize((w,h), Image.Resampling.BICUBIC))

def grain(w,h,base):
    y,x = np.mgrid[:h,:w]/np.array([h,w])[:,None,None]
    v = y + .032*noise(w,h,3,6)+.006*noise(w,h,7,10)
    knot = 0
    for i in range(2):
        dx,dy = (x-rand.uniform(.1,.9))*9,(y-rand.random())*4
        r = dx*dx+dy*dy
        v -= .21*dy*np.exp(-r)
        knot += np.exp(-r)*(22*np.cos(27*np.sqrt(r))-97*np.exp(-r*9))
    ring = (v*11+.19*noise(w,h,4,6))*math.tau
    dark = np.maximum(0,np.cos(ring))**7
    tone = 8*noise(w,h,5,12)+3*noise(w,h,40,h)+5*noise(w,h,4,h)
    tone += knot - 16*dark+4*np.sin(ring)+2*noise(w,h,w,h)
    tone += 16*np.exp(-y*40)-22*np.exp((y-1)*17)
    return image(rgb(base)+tone[:,:,None]*[1,.81,.58])

# Sixteen padded strips. Slivers on the edges pick up highlights on the bevels.
atlas = Image.new('RGB',(2048,1024))
for i,color in enumerate(['c67a40','dc9652','ad5b2d','e9aa66','854126','633329',
                          '452630','373140','414253','635c60','b46d35','e4a44b',
                          'ffda82','b8793f','f2c07a','194c57']):
    strip = grain(1024,64,color)
    if 7 <= i <= 12:
        y = np.arange(64)/64
        strip = image(rgb(color)+(9*noise(1024,64,50,12)+3*noise(1024,64,512,64)
            +34*np.sin(4*y[:,None]) - 14)[:,:,None])
    atlas.paste(strip, ((i%2)*1024,512+(i//2)*64))

W,H = 900,600
ink = '#211928'
font = ImageFont.truetype(sys.argv[1] if len(sys.argv)>1 else 'georgiab.ttf',140)

def title(text,width,top,height):
    mask = Image.new('L',(2200,210))
    ImageDraw.Draw(mask).text((12,8),text,font=font,fill=255)
    mask = mask.crop(mask.getbbox()).resize((width,height), Image.Resampling.LANCZOS)
    ImageDraw.Draw(mask).line((0,height*.49,width,height*.49),0,6)
    canvas.paste(ink,((W-width)//2,top,(W+width)//2,top+height),mask)

def star(x,y,r,c):
    pen.polygon([(x+r*(1 if i%2==0 else .32)*math.cos(i*math.pi/4),
                  y+r*(1 if i%2==0 else .32)*math.sin(i*math.pi/4)) for i in range(8)],c)

def crops():
    outline,light,gold=ink,'#fff3a0','#ffc127'
    # Three ears of gold bound at the waist. Leave wood showing between the grains.
    for sign in (-1,1,0):
        def point(u,v):
            a = sign*.54
            return (450+math.cos(a)*u+math.sin(a)*v,323+math.sin(a)*u-math.cos(a)*v)
        pen.line([point(0,-17),point(0,201)],outline,15)
        pen.line([point(0,-15),point(0,201)],light,7)
        for j in range(4):
            for side in [-1,1]:
                v = 63+j*34
                def p(x,y): return point(side*x,v+y)
                pen.polygon([p(0,-3),p(22,2),p(37,17),p(39,48),p(12,33),p(0,17)],outline)
                pen.polygon([p(6,3),p(20,8),p(32,21),p(34,38),p(16,28),p(6,16)],gold)
                pen.polygon([p(8,11),p(31,34),p(15,26)],light)
        pen.polygon([point(0,186),point(20,215),point(0,255),point(-20,215)],outline)
        pen.polygon([point(0,196),point(13,216),point(0,243),point(-13,216)],gold)
        pen.polygon([point(0,202),point(0,233),point(-10,216)],light)
    pen.rounded_rectangle((415,299,485,321),8,fill=gold,outline=outline,width=6)

def rum():
    pen.rounded_rectangle((422,56,478,86),5,fill=ink)
    pen.rounded_rectangle((407,84,493,109),6,fill=ink)
    pen.polygon([(417,103),(483,103),(483,143),(520,167),(537,192),(537,297),
                 (519,322),(381,322),(363,297),(363,192),(380,167),(417,143)],ink)
    pen.polygon([(379,210),(450,197),(521,210),(521,281),(450,295),(379,281)],0)
    star(450,246,46,ink)
    pen.rectangle((416,116,485,122),0)
    pen.line([(433,127),(433,150),(397,176),(384,193)],0,9)
    for x in (314,586):star(x,148,25,ink)

def shot():
    # Powder keg with an explosion mark, three stacked round shot.
    pen.polygon([(311,81),(460,81),(479,173),(460,298),(311,298),(292,173)],ink)
    pen.ellipse((311,66,460,102),ink)
    pen.ellipse((311,74,460,108),outline=0,width=6)
    pen.line([(386,93),(390,61),(408,44),(435,45),(451,56)],ink,12,joint='curve')
    star(455,54,25,ink)
    for y in (122,142,247,267):
        pen.arc((267,y-66,504,y+4),0,180,0,7)
    for x in (344,417):pen.rectangle((x,146,x+5,233),0)
    pen.polygon([(384,149),(394,180),(420,174),(402,196),(414,219),(386,210),
                 (361,226),(368,200),(348,175),(376,180)],0)
    for x,y in [(510,185),(459,274),(561,274)]:
        pen.ellipse((x-55,y-55,x+55,y+55),0)
        pen.ellipse((x-49,y-49,x+49,y+49),ink)
        pen.arc((x-33,y-33,x+33,y+33),195,267,0,10)

def anchor():
    pen.ellipse((415,51,485,121),outline=ink,width=17)
    pen.rectangle((433,115,467,306),ink)
    pen.rounded_rectangle((352,131,548,156),8,fill=ink)
    pen.line([(341,232),(372,274),(450,310),(528,274),(559,232)],ink,29,joint='curve')
    for x,d in ((326,1),(574,-1)):
        pen.polygon([(x,193),(x+65*d,234),(x+d,263)],ink)
    # The rope passes behind the shank between turns.
    for y in (138,201):
        pen.line([(434,y+6),(408,y+12),(393,y+22),(389,y+34)],ink,15,joint='curve')
        pen.line([(512,y+59),(506,y+70),(488,y+76),(465,y+79)],ink,15,joint='curve')
    for y in (138,201):
        pts=[(389,y+30),(398,y+42),(417,y+48),(486,y+57),(501,y+63),(508,y+69)]
        pen.line(pts,0,28,joint='curve')
        pen.line(pts,ink,15,joint='curve')

for index,(name,symbol,width) in enumerate([
        ('CASH CROPS',crops,753),('RUM',rum,353),('MUNITIONS',shot,748),('NAVAL STORES',anchor,788)]):
    canvas = Image.new('RGBA',(W,H))
    pen = ImageDraw.Draw(canvas)
    for y in (366,539):
        pen.rectangle((60,y,840,y+10),ink)
    for x in (194,706):
        star(x,212,33,ink)
        pen.line([(x-78,212),(x-45,212)],ink,8)
        pen.line([(x+45,212),(x+78,212)],ink,8)
    symbol()
    title(name,width,413,108)
    boards = Image.new('RGB',(W,H))
    for j,c in enumerate(['cc854c','d08c52','cb8147']):
        boards.paste(grain(W,200,c),(0,j*200))
    wood = np.array(boards,dtype=float)
    a = np.array(canvas,dtype=float)
    weather = noise(W,H,66,95)+.54*noise(W,H,370,280)+.76*noise(W,H,22,H)
    flecks = .02+np.clip((weather-2.16)*.85,0,.94)
    a[:,:,:3] += (wood-wood.mean(axis=(0,1)))*.36
    alpha = (a[:,:,3]/255*(1-flecks))[:,:,None]
    y,x = np.mgrid[:H,:W]
    edge = np.minimum.reduce([x,W-1-x,y,H-1-y])
    result = image((wood*(1-alpha)+a[:,:,:3]*alpha)*(1-.4*np.exp(-edge/27))[:,:,None])
    atlas.paste(result.resize((512,512),Image.Resampling.LANCZOS),(index*512,0))
atlas.save(out/'Cargo.png')
