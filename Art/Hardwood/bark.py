"""Periodic linear bark surface for the Unity material, in Blender Python."""
from pathlib import Path
import numpy as np
import bpy

size=2048
rng=np.random.default_rng(8451)
y,x=np.indices((size,size),dtype=np.float32)/size
def field(nx,ny,u=x,v=y):
    g=rng.standard_normal((ny,nx),dtype=np.float32)
    a,b=u*nx,v*ny
    i,j=np.floor(a).astype(np.int32),np.floor(b).astype(np.int32)
    a-=i;b-=j
    a=a*a*(3-2*a);b=b*b*(3-2*b)
    i%=nx;j%=ny
    k,l=(i+1)%nx,(j+1)%ny
    return (1-b)*((1-a)*g[j,i]+a*g[j,k])+b*((1-a)*g[l,i]+a*g[l,k])
def sat(z):return np.clip(z,0,1)
# Warped cellular plates. Difference to the second closest seed forms
# discontinuous valleys, with finer slivers nested in the surface.
def plates(u,v,w,h):
    a,b=u*w,v*h
    i,j=np.floor(a).astype(np.int32),np.floor(b).astype(np.int32)
    a-=i;b-=j
    g=rng.uniform(.12,.88,(3,h,w)).astype('f')
    first=np.full_like(a,10)
    second=first.copy()
    tone=np.zeros_like(a)
    for dz in (-1,0,1):
        for dx in (-1,0,1):
            p,q,t=g[:,(j+dz)%h,(i+dx)%w]
            d=(a-dx-p)**2+(b-dz-q)**2
            tone=np.where(d<first,t,tone)
            second=np.minimum(second,np.maximum(first,d))
            first=np.minimum(first,d)
    return np.sqrt(second)-np.sqrt(first),tone-.5

u=x+.007*field(8,5)+.002*field(31,15)+.00094*field(130,77)+.00045*field(440,280)
v=y+.012*field(12,6)+.004*field(45,29)+.001*field(247,154)
d,t=plates(u,v,53,10)
d2,t2=plates(u,v,137,24)
wear=field(31,23)
crack=sat(1-d/.109)**1.4*sat(.66+wear*.53)
split=sat(1-d2/.145)*sat(.53+.58*field(88,35))
curl=sat(1-abs(d-.117)*11)*sat(.43+field(61,25)*.51)
fibres=field(635,78,u,v)
grain=field(890,653)
pores=sat((field(255,469)+.23*grain-1.96)*2)
lichen=sat(2.3*(field(9,11)+.38*field(86,79)+.22*grain-1.63))
h=.73*t+.32*t2-3.6*crack-1.45*split+.72*curl+.13*fibres+.108*grain+.57*pores+.18*lichen
tone=sat(.54+.16*t+.14*t2-.49*crack-.35*split+.172*curl+.062*fibres+.062*grain+.32*pores+.04*wear)
rgba=np.empty((size,size,4),'f')
for axis in (1,0):
    diff=(np.roll(h,1,axis)-np.roll(h,-1,axis))*.5
    rgba[:,:,1-axis]=.5+.49*np.tanh(diff*.89)
rgba[:,:,2]=tone
rgba[:,:,3]=lichen
assert np.isfinite(rgba).all()
# Write raw RGBA, independent of display transform or alpha premultiplication.
import struct,zlib
def chunk(tag,data):
    return struct.pack('>I',len(data))+tag+data+struct.pack('>I',zlib.crc32(tag+data))
path=Path(__file__).resolve().parents[2]/'Assets/Hardwood/HardwoodDetail.png'
pixels=np.rint(rgba[::-1]*255).astype('uint8')
path.write_bytes(bytes.fromhex('89504e470d0a1a0a')+chunk(b'IHDR',struct.pack('>IIBBBBB',size,size,8,6,0,0,0))+chunk(b'IDAT',zlib.compress(b''.join(bytes(1)+row.tobytes() for row in pixels)))+chunk(b'IEND',b''))
print(path,rgba.mean(axis=(0,1)),rgba.std(axis=(0,1)))
