"""Red Jackal fitting meshes. Run from repository root in Blender 5.3.
blender -b --factory-startup -P Tools/JackalFittings.py -- Assets/Resources/JackalFittings.fbx
"""
import bpy, bmesh, os, sys, math, random, json
from math import sin,cos,pi,tau
from mathutils import Vector as V,Matrix
import numpy as np
from pathlib import Path
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.preferences.filepaths.save_version=0
s=bpy.context.scene
s.name='Red Jackal  |  01'
s.unit_settings.system='METRIC'
s.view_settings.view_transform='AgX'
s.view_settings.look='AgX - Medium High Contrast'
random.seed(812)
rng=np.random.default_rng(29)
X=V((1,0,0));Y=V((0,1,0));Z=V((0,0,1));O=V((0,0,0))
def steps(a,b,n):return [a+(b-a)*i/n for i in range(n+1)]
def pairs(l):return zip(l,l[1:])
def frame(w):
 w=V(w).normalized();u=(X if abs(w.z)>.95 else Z).cross(w).normalized()
 return u,w.cross(u),w
mats={}
def paint(name,color,metal=0,wood=False):
 m=bpy.data.materials.new(name);m.use_nodes=True
 rgb=np.array(list(bytes.fromhex(color)))/255
 m.diffuse_color=tuple((rgb*(.87 if wood else 1))**2.2)+(1,)
 bs=m.node_tree.nodes.get('Principled BSDF')
 bs.inputs['Base Color'].default_value=m.diffuse_color
 bs.inputs['Roughness'].default_value=.32 if metal else .69
 bs.inputs['Metallic'].default_value=metal
 if name=='Amber':
  bs.inputs['Emission Color'].default_value=m.diffuse_color;bs.inputs['Emission Strength'].default_value=3.0
 mats[name]=m
for name,color in zip('Oak Teak Ash Cider Keel Crimson Claret Honey'.split(),'be6937 a5502a e2a164 77351c 362534 cb3123 851c21 e58a3b'.split()):paint(name,color,wood=True)
for name,color,m in [('Brass','ec9e38',.58),('Gold','ffcb60',.62),('Bronze','a75521',.5),('Iron','333746',.64),('Black','141520',.1),('Cord','c5894a',0),('Line','553324',0),('Ivory','ffe5b0',0),('Seam','d5a46b',0),('Ruby','aa1d1b',0),('Red','da3322',0),('Amber','ffaf36',0),('Jade','13b9b5',.32)]:paint(name,color,m)
paint('Lagoon','0d9391')
def group(name):
 global col
 col=bpy.data.collections.new(name);s.collection.children.link(col)
def marker(name,p,description):
 o=bpy.data.objects.new(name,None);col.objects.link(o);o.location=p;o.empty_display_type='PLAIN_AXES';o.empty_display_size=.17;o['Purpose']=description
class Piece:
 def __init__(self,name,pivot,bevel):
  self.name=name;self.v=[];self.f=[];self.m=[];self.uv=[];self.p=V(pivot);self.col=col;self.bevel=bevel
 def add(self,vs,fs,c,axis,uv=None):
  start=len(self.v)
  self.v.extend([V(v)-self.p for v in vs]);self.f.extend([tuple(start+i for i in f) for f in fs])
  self.m.extend([c]*len(fs) if type(c)==str else c)
  u,v,w=frame(axis);a,b=random.random(),random.random()
  if uv is None:uv=[(a+w.dot(V(p))/3.2,b+(v+u).dot(V(p))/.94) for p in vs]
  self.uv.extend(uv)
 def build(self):
  me=bpy.data.meshes.new(self.name)
  me.from_pydata(self.v,[],self.f);me.update()
  cs=list(dict.fromkeys(self.m))
  for c in cs:me.materials.append(mats[c])
  for p,c in zip(me.polygons,self.m):p.material_index=cs.index(c)
  uv=me.uv_layers.new(name='UVMap')
  uv.data.foreach_set('uv',np.array([self.uv[l.vertex_index] for l in me.loops],np.float32).ravel())
  bm=bmesh.new();bm.from_mesh(me);bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(me);bm.free()
  me.update()
  o=bpy.data.objects.new(self.name,me);self.col.objects.link(o);o.location=self.p
  if self.name in ('Gaff mainsail','Flying jib','Swallowtail'):
   b=o.modifiers.new('Double sided canvas','SOLIDIFY');b.thickness=.014;b.offset=0
   for f in me.polygons:f.use_smooth=True
  if self.bevel:
   b=o.modifiers.new('Soft arrises','BEVEL');b.width=self.bevel;b.segments=1;b.harden_normals=True;b.angle_limit=.59
   b.use_clamp_overlap=False
  return o
pieces=[]
def part(name,pivot=O,bev=0):
 global P
 P=Piece(name,pivot,bev);pieces.append(P)
def sweep(rings,c,axis=Y,caps=True):
 n=len(rings[0]);end=(len(rings)-1)*n
 fs=[(a+i,a+(i+1)%n,a+(i+1)%n+n,a+i+n) for a in range(0,end,n) for i in range(n)]
 if caps:fs+=[list(range(n)),list(range(end,end+n))]
 P.add(sum(rings,[]),fs,c,axis)
def box(p,d,c,R=None,axis=None):
 p=V(p);x,y,z=(v/2 for v in d);R=R if R!=None else Matrix.Identity(3)
 if axis is None:axis=R@([X,Y,Z][list(d).index(max(d))])
 sweep([[p+R@V((i*x,j*y,k*z)) for i,j in ((1,1),(1,-1),(-1,-1),(-1,1))] for k in (-1,1)],c,axis)
def beam(a,b,d,c,h=None):
 a,b=V(a),V(b)
 box((a+b)/2,(d,h or d,(a-b).length),c,(b-a).to_track_quat('Z','Y').to_matrix())
def lathe(a,w,profile,c,n=12):
 u,v,w=frame(w);a=V(a)
 if type(c)==list:c=[m for m in c for i in range(n)]+[c[0],c[-1]]
 sweep([[a+w*t+d*(cos(tau*i/n)*u+sin(tau*i/n)*v) for i in range(n)] for t,d in profile],c,w)
def rod(a,b,r,c,t=None,n=10):
 a,b=V(a),V(b);lathe(a,b-a,[(0,r),((b-a).length,r if t==None else t)],c,n)
def tube(ps,r,c,n=6,closed=False):
 ps=list(map(V,ps));rings=[];u=None
 for j,p in enumerate(ps):
  w=(ps[(j+1)%len(ps) if closed else min(j+1,len(ps)-1)]-ps[j-1 if closed else max(0,j-1)]).normalized()
  if u==None:u=frame(w)[0]
  v=w.cross(u).normalized();u=v.cross(w)
  rings.append([p+r*(u*cos(i*tau/n)+v*sin(i*tau/n)) for i in range(n)])
 if closed:
  vs=sum(rings,[]);l=len(vs)
  P.add(vs,[(j+i,j+(i+1)%n,(j+(i+1)%n+n)%l,(j+i+n)%l) for j in range(0,l,n) for i in range(n)],c,Y)
 else:sweep(rings,c)
def ring(p,r,t,c,u=X,v=Y,N=24,n=7):
 tube([V(p)+r*(u*cos(a)+v*sin(a)) for a in steps(0,tau,N)[:-1]],t,c,n,True)
def stud(p,w,r=.031,c='Gold'):
 lathe(p,w,[(-.01,r),(.012,r),(.022,r*.59)],c,8)
def coil(p,r,loops,u=X,v=Y):
 tube([V(p)+(r+.044*a/tau)*(u*cos(a)+v*sin(a)) for a in steps(0,tau*loops,loops*16)],.023,'Cord')
def lantern(p,size=1):
 p=V(p)
 def pt(h):return p+Z*h*size
 lathe(p,Z,[(z*size,r*size) for z,r in [(0,.07),(.058,.13),(.086,.135),(.115,.109),(.394,.142),(.404,.167),(.44,.167),(.46,.14),(.554,.06),(.6,.044)]],['Bronze','Brass','Gold','Amber','Brass','Gold','Bronze','Brass','Gold'],8)
 for i in range(8):
  q=(X*cos(i*tau/8)+Y*sin(i*tau/8))*size
  rod(pt(.09)+q*.108,pt(.4)+q*.145,.013*size,'Iron',n=5)
 ring(pt(.644),.046*size,.012*size,'Brass',X,Z,12)


def cask(x,y,z,r=.38,h=1):
 p=V((x,y,z));profile=[(0,.829),(.116,.91),(.493,1),(.883,.91),(1,.829)]
 for i in range(14):
  a=tau*i/14;b=a+tau/14
  sweep([[p+Z*t*h+r*(f-d)*(X*cos(u)+Y*sin(u)) for u,d in [(a,0),(b,0),(b,.127),(a,.127)]] for t,f in profile],random.choice(['Honey','Teak','Oak','Oak']),Z)
 for t,rad in [(.065,.89),(.26,.97),(.734,.97),(.929,.89)]:
  rod(p+Z*h*(t-.033),p+Z*h*(t+.033),r*(rad+(.019 if t>.5 else -.019)),'Iron',r*(rad+(-.019 if t>.5 else .019)),14)
 rod(p+Z*h*.958,p+Z*h*.995,r*.784,'Oak',n=14)
 rod(p+Z*h*.99+X*r*.43,p+Z*h*1.013+X*r*.43,.05,'Cider')
# Each module has the same pivot, dimensions and direction as Socket_Refit_01.
# Local coordinates run outboard to inboard in X, stern to bow in Y, with Z up.
group('Red Jackal hold')
base=V((-1.216,-2.965,-2.32))
def at(x,y,z):return base+V((x,y,z))
def plank(x,y,z,w,l,h,c,R=None):box(at(x,y,z),(w,l,h),c,R)
def barrel(y,z,r=.30,h=.71):
 p=at(-.035,y,z)
 cask(*p,r,h)
 return p
def shelf(z,w=.72):
 plank(-.055,0,z,w,2.34,.073,'Oak')
 plank(w*.5-.055,0,z,.033,2.37,.083,'Honey')
 for y in (-1.075,1.075):
  stud(at(w*.5-.033,y,z),X,.022)
def rack(h):
 for y in (-1.102,1.102):
  plank(-.432,y,h*.5,.095,.092,h,'Teak')
  for z in (.14,h-.08):plank(-.432,y,z,.115,.115,.082,'Brass')
def bottle(x,y,z,c,sz=1):
 p=at(x,y,z)
 lathe(p,Z,[(a*sz,r*sz) for a,r in [(0,.059),(.028,.065),(.165,.063),(.191,.033),(.226,.027),(.23,.037),(.247,.037),(.25,.021),(.272,.021)]],[c,c,c,c,'Brass',c,c,'Oak'],10)
 rod(p+Z*.06*sz,p+Z*.13*sz,.065*sz,'Ivory')
def rounded(x,y,z,w,l,h,c):
 rings=[]
 for dz,scale in [(-h/2,.83),(-h*.29,1),(h*.23,1),(h*.45,.91),(h*.5,.78)]:
  rings.append([at(x+w*.5*scale*math.copysign(abs(cos(t))**.45,cos(t)),y+l*.5*scale*math.copysign(abs(sin(t))**.45,sin(t)),z+dz) for t in steps(0,tau,25)[:-1]])
 sweep(rings,c)
def cross(x,y,z,r):
 plank(x,y,z,.028,r,r*.32,'Jade')
 plank(x+.002,y,z,.029,r*.32,r,'Jade')

part('Infirmary',base,.005)
rack(1.93)
for y in [-1.066,1.066]:
 for x in [-.35,.30]:
  plank(x,y,.408,.11,.1,.81,'Teak')
  stud(at(x,y,.812),Z,.056)
 plank(-.028,y,.489,.746,.076,.156,'Crimson')
shelf(.445,.86)
rounded(-.021,0,.59,.816,2.08,.224,'Ivory')
rounded(-.04,.786,.759,.69,.46,.178,'Ivory')
rounded(-.021,-.435,.721,.845,1.111,.089,'Lagoon')
for y in [-.862,-.787,.015,.078]:
 plank(-.022,y,.765,.702,.026,.014,'Gold')
 plank(.398,y,.628,.019,.026,.255,'Gold')
plank(.394,-.42,.622,.028,1.08,.276,'Lagoon')
shelf(1.314,.32)
for y in [-.79,.79]:
 for i in range(3):bottle(-.297,y+.157*(i-1),1.352,['Jade','Ruby','Iron'][i],.72+.16*i)
plank(-.337,0,1.612,.26,.873,.52,'Cider')
plank(-.19,0,1.612,.066,.795,.434,'Ivory')
cross(-.134,0,1.614,.341)
for y in [-.355,.355]:
 for z in [1.458,1.77]:stud(at(-.15,y,z),X,.025)
for y in [-.62,.18,.72]:
 plank(-.03,y,.218,.584,.485,.336,'Honey')
 plank(.274,y,.223,.046,.41,.251,'Teak')
 stud(at(.296,y,.213),X,.04)

part('Pumps',base,.005)
shelf(.06,.82)
for y in (-.635,.635):
 p=at(-.079,y,.094)
 lathe(p,Z,[(0,.26),(.109,.26),(.13,.203),(.21,.21),(.85,.18),(.895,.22),(.98,.22),(1.05,.14),(1.18,.13)],['Iron','Brass','Iron','Lagoon','Brass','Iron','Brass','Bronze'],16)
 for z in [.277,.695,.792]:
  ring(p+Z*z,.202-z*.033,.029,'Gold')
 rod(p+Z*1.14,p+Z*1.544,.05,'Brass')
 rod(p+Z*.61,p+Z*.61-Y*.328*math.copysign(1,y),.085,'Bronze')
 stem=at(-.08,y+math.copysign(.285,y),.1)
 rod(stem,stem+Z*1.478,.068,'Iron')
 t=p+Z*1.49
 a=t+Y*.413*math.copysign(1,y)+Z*.078
 b=t-Y*.438*math.copysign(1,y)-Z*.084
 beam(a,b,.094,'Honey')
 rod(b-X*.068,b+X*.37,.054,'Claret')
 rod(b+X*.285,b+X*.394,.061,'Brass')
 for step in (.0,.29):
  stud(t+X*.053+math.copysign(1,y)*Y*step+Z*step*.19,X,.043)
p=at(.141,0,.676)
rod(p-X*.267,p+X*.089,.107,'Bronze')
ring(p+X*.12,.277,.032,'Crimson',Y,Z)
for t in steps(0,pi,4)[:-1]:
 d=Y*cos(t)+Z*sin(t)
 rod(p+X*.12-d*.275,p+X*.12+d*.275,.021,'Brass')
stud(p+X*.136,X,.065)
rod(at(-.078,0,.712),at(-.078,0,.102),.097,'Iron')
rod(at(-.078,-.39,.707),at(-.078,.39,.707),.089,'Brass')

part('Galley',base,.006)
rack(1.94)
shelf(.095,.79)
plank(-.03,-.54,.483,.712,1.016,.796,'Iron')
for y in [-.986,-.11]:
 plank(.337,y,.478,.055,.063,.808,'Brass')
plank(.358,-.54,.493,.049,.721,.505,'Bronze')
plank(.388,-.54,.493,.018,.629,.391,'Black')
for y in steps(-.771,-.303,5):plank(.407,y,.49,.021,.056,.304,'Amber')
plank(-.036,.58,.464,.697,.97,.78,'Teak')
for y in [.338,.825]:
 plank(.336,y,.49,.06,.436,.671,'Honey')
 plank(.367,y,.49,.025,.34,.558,'Oak')
 stud(at(.381,y,.71),X,.031)
shelf(.892,.816)
p=at(.004,-.518,.936)
lathe(p,Z,[(0,.21),(.034,.239),(.21,.265),(.24,.278),(.266,.248),(.276,.259),(.347,.085),(.369,.053),(.407,.067)],['Iron','Bronze','Gold','Iron','Brass','Iron','Black','Honey'],18)
for k in (-1,1):ring(p+Y*.264*k+Z*.19,.082,.023,'Brass',Y,Z)
rod(at(-.291,-.913,.93),at(-.291,-.913,2.01),.094,'Iron')
for h in [1.077,1.773,1.978]:ring(at(-.291,-.913,h),.096,.018,'Brass')
rod(at(-.27,-.841,1.814),at(-.27,1.118,1.814),.029,'Brass')
for j in range(4):
 y=j*.382-.477
 rod(at(-.24,y,1.755),at(-.24,y,1.49),.029,'Oak')
 ring(at(-.24,y,1.797),.063,.016,'Bronze',X,Z)
 rod(at(-.328,y,1.402),at(-.219,y,1.402),.142,'Bronze' if j%2==0 else 'Iron',.176,18)
 ring(at(-.218,y,1.402),.165,.016,'Gold',Y,Z)
plank(.06,.356,.964,.46,.563,.056,'Cider')
for y in [.21,.404]:rounded(.08,y,1.06,.35,.171,.157,'Honey')
for x in [-.226,-.049,.136]:bottle(x,.886,.93,'Jade' if x<0 else 'Ruby',.93)

part('Magazine',base,.004)
rack(1.907)
for h in [.071,.923,1.788]:
 shelf(h,.825)
 plank(.355,0,h+.073,.047,2.338,.097,'Claret')
for k in [-1,1]:
 plank(.333,k*1.11,.967,.088,.086,1.89,'Teak')
 for h in [.119,.979,1.82]:stud(at(.388,k*1.11,h),X)
for z in [.111,.963]:
 for y in [-.713,0,.713]:
  p=barrel(y,z,.321,.759)
  rod(p+Z*.295,p+Z*.495,.327,'Crimson',n=16)
  for a in (-1,1):beam(p+V((.333,-.099,.394+a*.064)),p+V((.333,.099,.394-a*.064)),.029,'Ivory')
plank(.381,0,1.791,.05,.563,.188,'Iron')
for i in range(5):
 stud(at(.412,(i-2)*.106,1.792),X,.04,'Gold')
part('Hold',base,.004)
shelf(.061,.798)
def crate(x,y,z,d,c):
 for j in range(4):
  plank(x,y,z+d*(j+.5)/4,d-.052,d-.052,d*.235,c if j%2 else 'Teak')
 for i in [-1,1]:
  for j in [-1,1]:
   plank(x+i*(d/2-.032),y+j*(d/2-.032),z+d/2,.069,.069,d,'Cider')
  for h in [.039,d-.039]:
   plank(x,y+i*d*.47,z+h,d,.067,.076,'Honey')
   plank(x+i*d*.47,y,z+h,.067,d,.076,'Honey')
   for j in [-1,1]:stud(at(x+d*.53,y+j*(d/2-.05),z+h),X,.026,'Iron')
 beam(at(x+d*.48,y-d*.406,z+.083),at(x+d*.48,y+d*.406,z+d-.083),.063,'Honey')
 for k in [-1,1]:
  band=y+k*d*.321
  plank(x,band,z+d+.008,d,.04,.017,'Lagoon')
  plank(x+d*.514,band,z+d*.5,.018,.04,d,'Lagoon')
for i,y in enumerate([-.765,0,.765]):
 crate(-.052,y,.11,.709,'Oak')
 if i!=2:crate(-.097,y+.043,.84,.668,'Claret' if i==1 else 'Oak')
coil(at(-.088,.764,.871),.091,5)
for i in range(3):
 rounded(-.065,-.685+.385*i,1.61,.593,.362,.189,'Ivory')
lantern(at(.084,.484,1.526),.63)
# A small shelf under the lantern
plank(-.032,.391,1.514,.613,.373,.04,'Oak')

marker('Socket_Refit_01',base,'Original hull reference')
for module in pieces:module.build()
bpy.context.view_layer.update()
target=Path(sys.argv[sys.argv.index('--')+1]).resolve()
bpy.ops.export_scene.fbx(filepath=str(target),axis_forward='-Z',axis_up='Y',apply_scale_options='FBX_SCALE_UNITS',use_mesh_modifiers=True,path_mode='STRIP',add_leaf_bones=False,bake_anim=False)
print("Exported",len(pieces),"modules",target)
