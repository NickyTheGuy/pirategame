"""python Tools/MerchantPlans.py <MerchantShipyard> after BakeWarships.
Keep all measurements in metres. Blender XYZ becomes Unity XZY.
"""
import json, sys, math
from pathlib import Path

root=Path(__file__).resolve().parents[1]
art=Path(sys.argv[1])
out=root/'Assets/Shipwright/Resources/Warships'
def vec(x,y,z):return dict(x=x,y=y,z=z)
def ship(i):
    key=f"M{1+i//2:02d}{'AB'[i%2]}"
    p=json.loads((art/'Plans'/(key[1:]+'.json')).read_text(encoding='utf-8'))
    bake=json.loads((root/'Temp/MerchantBake'/(key+'.json')).read_text())
    panels=bake['panels']
    assert 0<len(panels)<=17
    masts=sorted(p['mast'],key=lambda v:v['y'])
    l,b,h=p['length'],p['beam'],p['floor']
    gate=p['gate']
    steps=p['stair']
    profiles=p['deckProfiles']
    decks=[]
    def deck(num,y,a,c,idx):
        width=[r[idx] for r in profiles]
        boxes=[]
        def block(x,z,w,d):boxes.append(dict(x=x,z=z,w=w,l=d))
        for r in p['racks']:
            if y==h:block(r['x'],r['y'],.76,r['cols']*r['pitch']+.14)
        for m in masts:
            if m['deck']>=y:
                radius=m['radius']+.125
                block(0,m['y'],2*radius,2*radius)
        if y==0:
            for _,z,half,length in p['openings']:block(0,z,half*2,length)
        for o in p['obstacles']:
            if abs(o['z']-y)<.1:block(o['x'],o['y'],o['width'],o['length'])
        decks.append(dict(id=num,y=y,start=a,end=c,first=-l/2,step=l/(len(width)-1),width=width,boxes=boxes))
    stern=next((s['start'] for s in steps if s['top'] and s['start']<0),-l/2)
    bow=next((s['start'] for s in steps if s['top'] and s['start']>0),l/2)
    deck(1,0,stern,bow,1)
    if h:deck(0,h,-l/2,l/2,2)
    for s in steps:
        if s['top']>0:
            if s['start']<0:deck(2,s['top'],-l/2,stern,1)
            else:deck(3,s['top'],bow,l/2,1)
    # Assign posts to walkable wood, respecting both sides of the hatch.
    posts=[]
    def post(role,x,z,level=0):
        d=next(t for t in decks if t['y']==level and t['start']<=z<=t['end'])
        def score(a,c):
            edge=d['width'][round((c+l*.5)/d['step'])]
            if abs(a)>edge-.34 or c<d['start']+.24 or c>d['end']-.24:return 1e6
            if any(abs(a-s['x'])<s['width']*.5+.12 and min(s['start'],s['end'])-.14<c<max(s['start'],s['end'])+.14 for s in steps):return 1e6
            if any(abs(a-r['x'])<.12+r['w']/2 and abs(c-r['z'])<.12+r['l']/2 for r in d['boxes']):return 1e6
            gap=min([math.hypot(a-q['at']['x'],c-q['at']['z']) for q in posts if q['deck']==d['id']]+[2])
            return (a-x)**2+(c-z)**2+max(0,.82-gap)*70+(1 if abs(c-gate)<.65 else 0)
        points=((u*.23,v*.23) for u in range(-int(b/.46),int(b/.46)+1) for v in range(math.ceil(d['start']/.23),math.floor(d['end']/.23)+1))
        a,c=min(points,key=lambda v:score(*v))
        assert score(a,c)<1e6,(key,role,d['id'])
        posts.append(dict(role=role,deck=d['id'],at=vec(a,level,c)))
        return len(posts)-1
    post(0,0,max(stern+.5,-l*.28))
    post(1,0,min(bow-.5,l*.26))
    guns=[]
    for j,g in enumerate(bake['guns']):
        z=g['y']
        level=next(d['y'] for d in decks if d['id']!=0 and d['start']<=z<=d['end'])
        # Port and starboard pieces at the same station share one gunner.
        if j and z==bake['guns'][j-1]['y']:hand=guns[-1]['hand']
        else:hand=post(2,g['side']*max(.4,abs(g['x'])-1.25),z,level)
        guns.append(dict(at=vec(g['x'],g['z'],z),scale=1.058,side=g['side'],hand=hand,bow=False))
    for n in range(1 if p['well'] else 2 if l<22 else 3 if l<29 else 4):
        post(3,(-1)**n*(b/2-.56),max(stern+.48,min(bow-.48,l*[.12,-.12,.28,-.29][n])))
    freight=['Rum','NavalStores','Munitions','CashCrops']
    cargo=[dict(at=vec(r['x'],r['z'],r['y']),yaw=-90*r['side'],kind=freight.index(r['kind'])) for r in p['berths']]
    assert len(cargo)==p['count'] and len(cargo)<=64
    return dict(key=key,code=20+i,title=p['family']+' • '+p['title'],gate=gate,length=l,beam=b,water=p['water'],
        decks=decks,stairs=steps,posts=posts,guns=guns,freight=cargo,
        sparData=[dict(foot=m['y'],tip=m['head'][1],height=m['head'][2],radius=m['radius'],deck=m['deck']) for m in masts],
        canvas=''.join(str(v[0]) for v in panels),supports=''.join(str(v[1]) for v in panels),
        vertices=[v[2] for v in panels],indices=[v[3] for v in panels])
def trim(d):
    if isinstance(d,float):return round(d,5)
    if isinstance(d,list):return [trim(a) for a in d]
    if isinstance(d,dict):return {k:trim(v) for k,v in d.items()}
    return d
plans=[trim(ship(i)) for i in range(30)]
assert sum(len(p['freight']) for p in plans)==542
(out/'Merchants.json').write_text('{"plans":[\n'+',\n'.join(json.dumps(p,separators=(',',':')) for p in plans)+'\n]}\n',encoding='utf-8')
print('Baked',len(plans),'ships,',sum(len(p['guns']) for p in plans),'live guns,',sum(len(p['canvas']) for p in plans),'sheets')
