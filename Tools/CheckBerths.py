"""Blender -b -P Tools/CheckBerths.py -- <art root>
Generate the ship roster from the fitted models and check the standing space on
the exact triangles Unity consumes, including spars, fittings and railings.
"""
import bpy, csv, gzip, json, struct, sys
from pathlib import Path
from mathutils.bvhtree import BVHTree
import numpy as np

root=Path(sys.argv[-1]).resolve()/'Freebooters'
out=Path(__file__).resolve().parents[1]/'Assets/Shipwright/Resources/Dock'
# Deck coordinates, metres from the ship origin. x is port/starboard, z forward.
berths=[
 (-.8,0,-6.1),(-.64,0,-6.18),(-.62,0,-7.49),(-.73,0,-8.92),
 (-.81,2.52,-11.10),(-.82,2.79,-13.20),(-.82,2.51,-15.14),
 (-.87,2.78,-17.83),(-.93,5.868,-21.06)]
def point(x,y,z): return dict(x=x,y=y,z=z)
def unity(p):return point(p[0],p[2],p[1])
def check(i,pts):
    with gzip.open(out/f'P{i}.bytes','rb') as f:
        count,num,_,_,_,_=struct.unpack('<5if',f.read(24))
        vertices=np.frombuffer(f.read(count*20),dtype='3f4,4u1,2f2')['f0']
        faces=np.frombuffer(f.read(num*4),dtype='<u4').reshape(-1,3)
    for x,h,z in pts:
        vs=vertices[faces]
        mask=np.all((vs.min(axis=1)<[x+1,h+2,z+1]) & (vs.max(axis=1)>[x-1,h-.4,z-1]),axis=1)
        unique,index=np.unique(faces[mask],return_inverse=True)
        tree=BVHTree.FromPolygons(vertices[unique].tolist(),index.reshape(-1,3).tolist(),all_triangles=True)
        hits=[]
        for a,b in [(0,0),(.16,0),(-.16,0),(0,.16),(0,-.16)]:
            floor=tree.ray_cast((x+a,h+.12,z+b),(0,-1,0),.22)[0]
            hits.append(round(floor.y-h,4) if floor else None)
        safe=min(tree.find_nearest((x,h+y,z))[3] for y in np.arange(.3,1.77,.04))
        print(f'T{i} {x,h,z}: planks {hits}, min clearance {safe:.3f} m')
        assert all(r!=None and abs(r)<.002 for r in hits) and safe>.23

rows=[]
for i,row in enumerate(list(csv.reader((root/'Balance.csv').open(encoding='utf-8-sig')))[1:],1):
    d=json.loads((root/f'T{i}.json').read_text(encoding='utf-8-sig'))
    L=d['L']
    helm=next(m['point'] for m in d['mounts'] if m['anchor']=='Socket_Wheel') if i>1 else [0,-8.882,.45]
    wheel,high=helm[1:]
    stance=(0,high,wheel-.683)
    def pick(*values):return values[i-1]
    if i>1:check(i,[berths[i-1],stance])
    guns=[unity(m['point']) for m in d['mounts'] if m['asset'].startswith('Gun |')]
    if i>1:assert len(guns)==int(row[2])
    rows.append(dict(tier=i,title=row[1],kind=d['kind'],guns=int(row[2]),length=L,beam=d['B'],
        hires=pick(2,5,8,11,15,19,22,30,38), sectionHP=int(row[11]), cargo=int(row[12]),
        defaults=[m['asset'].split(' | ')[1].replace('Cargo','Hold') for m in d['mounts'] if m['asset'].startswith('Bay |')],
        speed=float(row[3]),acceleration=float(row[4]),halfTurn=float(row[6]),fullTurn=float(row[7]),
        chest=unity(next(m['point'] for m in d['mounts'] if m['anchor']=='Socket_Chest')) if i>1 else point(.529,-2.32,4.14),
        spawn=point(*berths[i-1]),helm=point(*stance),masts=d['masts'],cannons=guns,
        rooms=[unity(m['point']) for m in d['mounts'] if m['asset'].startswith('Bay |')],
        quarter=round(L*pick(-.38,-.397,-.397,-.395,-.187,-.151,-.149,-.149,-.093),5),
        forecastle=round(L*pick(.5,.5,.5,.5,.5,.5,.5,.186,.113),5),
        stern=pick(.52,.504,.447,.625,.62,.302,.566,.516,.711),
        belly=pick(.97,.977,.924,.966,.972,1,.931,.929,.974)))
(out/'Roster.json').write_text(json.dumps(dict(ships=rows),ensure_ascii=False,indent=1),encoding='utf-8')
