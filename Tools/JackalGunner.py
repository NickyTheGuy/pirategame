"""Generate a detailed crew member. Pass -- Player, Sailor, Gunner, Shipwright, Physician, BritishRifleman, BritishGunner, Captain or BritishShipwright. Blender 5.3, metres, +Y up, +Z forward.
The 15 body joints and the 48 mm rammer are the animation contract. Roll joints shape the wrist. Hem and vent joints only carry clothing.
The local studio file retains the intermediate finger poses as editable shape keys.
"""
from math import cos, sin, pi, sqrt, exp
from pathlib import Path
import math
import sys
import bpy
import bmesh
from mathutils import Vector as V, Matrix

root = Path(__file__).resolve().parents[1]
out = root / "Assets/Shipwright/Resources/Hands"
names=['Player','Sailor','Shipwright','Physician','Gunner','BritishRifleman','BritishGunner','Captain','BritishShipwright']
baking='--' in sys.argv and sys.argv[-1]=='CrewSkin'
role=names[0] if baking else sys.argv[-1] if '--' in sys.argv else 'Gunner'
style=names.index(role)
player,sailor,smith,doc,gunner,marine,artillery,captain,carpenter=[role==name for name in names]
patrol=artillery or captain or carpenter
service=marine or patrol
rise=[.036,.012,-.064,.066,0,.014,-.024,.062,.034][style]
# Keep the palm offset in PirateModel in sync with the hand sculpture.
hand_size=.88
boot_width,boot_length=.845,.89
width=[.234,.217,.269,.215,.295,.218,.277,.222,.226][style]
depth=[.171,.156,.215,.157,.226,.16,.212,.16,.163][style]
studio = root / "Builds" / role
studio.mkdir(exist_ok=True, parents=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.preferences.filepaths.save_version = 0
scene = bpy.context.scene
X, Y, Z = (V(v) for v in [(1,0,0),(0,1,0),(0,0,1)])
points, faces, coords, joints, weights, poses = [], [], [], {}, [], {}
hand_vertices=set()
sections={}
sleeves=[]
fittings=[]

def cloth_section(first,name):
    for i in range(first,len(points)): sections[i]=name

tau = 2*pi
skin, hide, linen, red, canvas, hair, brass, boot = range(8)

def world(p):
    return (p[0], -p[2], p[1])

def bone(name, a, b, parent=None):
    global group
    joints[name] = (world(a), world(b), parent)
    group = name

def tex(tile, u, v):
    # Use inset swatches. Clamping the edges keeps the mips inside their cell.
    if callable(tile):
        return tile(u,v)
    # Keep the atlas index in the integer part until the mesh is partitioned.
    if tile>=8:
        return (2+(tile%4+.035+.93*u)/4,1-((tile-8)//4+.035+.93*v)/4)
    return ((tile%4 + .055 + .89*u)/4, (.945 - .89*v + (tile<4))/4)

def pixel(x,y):
    return x/1254, 1-y/1254

def patch(x,y,r):
    return lambda u,v:pixel(x+r*(2*u-1),y+r*(2*v-1))

dark = patch(121,54,21)
iron = patch(328,1153,10)

def shell(rows, tile, uv=None, blend=None, cap=True):
    start=len(points)
    n=len(rows[0])
    last=len(rows)-1
    for i,row in enumerate(rows):
        for j,p in enumerate(row):
            points.append(V(p))
            weights.append(blend(i,j) if blend else group)
    def face(vertices):
        faces.append([start+i*n+j%n for i,j in vertices])
        coords.append([uv(i,j) if uv else tex(tile,j/n,i/last) for i,j in vertices])
    for i in range(last):
        for j in range(n):
            face([(i,j),(i,j+1),(i+1,j+1),(i+1,j)])
    if cap:
        face([(0,j) for j in reversed(range(n))])
        face([(last,j) for j in range(n)])

def rounded(profile,refine=True):
    # Cut corners on the silhouette. On dense cloth keep just the midpoint
    # of each cut so the original button and trim rows still line up.
    # Interpolate every field together, including face texture landmarks.
    yield profile[0]
    for prev,row,nxt in zip(profile,profile[1:],profile[2:]):
        if refine:
            for neighbour in (prev,nxt):
                yield tuple(.77*a+.23*b for a,b in zip(row,neighbour,strict=True))
        else:
            yield tuple(.77*b+.115*(a+c) for a,b,c in zip(prev,row,nxt,strict=True))
    yield profile[-1]

def loft(profile,tile,x=0,z=0,n=24,warp=None,uv=None,blend=None):
    rows=[]
    for y,w,d,*offset in profile:
        row=[]
        for j in range(n):
            a=tau*(j/n-.5)
            p=V((x+w*sin(a),y,z+d*cos(a)+(offset[0] if offset else 0)))
            row.append(warp(p,a) if warp else p)
        rows.append(row)
    shell(rows,tile,uv,blend)

def oval(p,r,tile,n=12,k=8):
    loft([(p[1]+r[1]*sin(a),r[0]*cos(a),r[2]*cos(a))
          for a in [-1.54+3.08*i/k for i in range(k+1)]],tile,p[0],p[2],n)

def tube_rows(track,n,flat,ref,detail):
    pts=[V(t[:3]) for t in track]
    axis=(pts[-1]-pts[0]).normalized()
    if callable(flat) or axis.length<.01: axis=(pts[1]-pts[0]).normalized()
    u=axis.cross(ref or min((X,Y,Z),key=lambda a:abs(a.dot(axis)))).normalized()
    rows=[]
    for i,(p,t) in enumerate(zip(pts,track)):
        axis=(pts[min(i+1,len(pts)-1)]-pts[max(i-1,0)]).normalized()
        v=axis.cross(u).normalized()
        u=v.cross(axis)
        row=[]
        for j in range(n):
            a=tau*j/n
            radius=t[3]*(1+detail*(.55*cos(4*a+i*1.54)+.45*sin(7*a-i*.86)))
            depth=flat(i) if callable(flat) else flat
            row.append(p+radius*(u*sin(a)+depth*v*cos(a)))
        rows.append(row)
    return rows

def tube(track,tile,n=10,flat=1,ref=None,detail=0,blend=None):
    if tile in (hair,black,ginger,silver,chestnut,blond) and len(track)<12:
        # Ease the locks around their bends without overshooting the small
        # radii of the tips. Leave the longer woven plaits on their paths.
        track=list(rounded(track))
        if max(p[3] for p in track)>.026: n=max(n,12)
        detail*=.5
    shell(tube_rows(track,n,flat,ref,detail),tile,blend=blend)

def rod(p,q,r,tile,n=10):
    tube([(*p,r),(*q,r)],tile,n)

def trim(p,q,r,tile,n=14):
    a,b=V(p),V(q)
    d=(b-a)*.12
    tube([(*a,.93*r),(*(a+d),r),(*(b-d),r),(*b,.93*r)],tile,n)

def buckle(p,w,h,tilt=0,r=.005):
    start=len(points)
    mid=V(p)
    u=X*cos(tilt)+Y*sin(tilt)
    v=Y*cos(tilt)-X*sin(tilt)
    corners=[mid+u*a*w/2+v*b*h/2 for a,b in [(1,1),(-1,1),(-1,-1),(1,-1)]]
    for i,a in enumerate(corners):
        rod(a,corners[i-1],r,brass)
        oval(a,(r,r,r),brass,6,3)
    rod(mid+v*h*.51,mid-v*h*.16,.68*r,brass)
    fittings.append((start,len(points),False))

def boots_and_breeches(s,side):
    global group
    x=s*(.1534 if gunner else .145 if artillery else .141 if smith else .126)
    k=x+s*.041
    bone("Leg"+side,(x,.831,0),(k,.44,.023),"Hips")
    def crease(p,a):
        f=1+.024*cos(a*5+p.y*40)+.016*sin(8*a-10*p.y)
        return V((x+(k-x)*(.831-p.y)/.391+(p.x-x)*f,p.y+.009*sin(2*a+11*p.y),p.z*f))
    trouser=len(points)
    loft(rounded([(.399,.074,.082,.018),(.432,.083,.093,.023),(.45,.102,.111,.018),
          (.47,.109,.12,.016),(.482,.101,.11,.019),(.496,.112,.12,.016),
          (.519,.119,.122,.013),(.534,.109,.117,.01),(.582,.122,.131,0),
          (.682,.137,.144,0),(.793,.143,.156,0),(.86,.125,.131,0)]),canvas,x,n=28,warp=crease)
    if s<0 and (gunner or sailor):
        rows=[]
        for i in range(6):
            y=.553+.023*i
            rows.append([V((k+.008+.026*j,y+.004*j,.135+.002*i-.0037*j*j)) for j in range(-2,3)])
        for i in range(5):
            a=rows[i];b=rows[i+1]
            for j in range(4):
                rod(a[j],a[j+1],.0025,hide) if i==0 else None
                start=len(points)
                points.extend((a[j],a[j+1],b[j+1],b[j]))
                weights.extend([group]*4)
                faces.append(list(range(start,start+4)))
                coords.append([tex(boot,u/4,v/5) for u,v in [(j,i),(j+1,i),(j+1,i+1),(j,i+1)]])
            for j in [0,4]:
                p=a[j].lerp(a[2],.08)+Z*.002
                rod(p,p+Y*.012,.0015,linen,6)
    if not gunner:
        slim=.98 if artillery else .95 if smith else .85
        for p in points[trouser:]:
            centre=x+(k-x)*(.831-p.y)/.391
            fit=slim if not (marine or captain) else .83-.22*min(1,max(0,(p.y-.45)/.22))
            p.x=centre+(p.x-centre)*fit
            p.z*=fit
            if sailor and s<0: p.z+=.009*exp(-((p.y-.616)/.066)**2)*max(0,(p.z-.088)/.03)
    bone("Shin"+side,(k,.44,.023),(k,.116,0),"Leg"+side)
    if service:
        stocking=calf if artillery or carpenter else pleats
        loft(rounded([(.103,.057,.059,0),(.157,.053,.056,0),(.228,.059,.066,-.005),
              (.289,.069,.081,-.007),(.34,.072,.083,.001),(.393,.067,.076,.018),
              (.459,.069,.08,.021)],refine=False),stocking,k)
        loft([(.39,.069,.078,.017),(.397,.074,.082,.017),(.408,.074,.083,.019),
              (.434,.071,.082,.022)],stocking,k)
    else:
        boot_leg(k)
    bone("Shoe"+side,(k,.116,0),(k,.057,.155),"Shin"+side)
    shoe(s,k)

def boot_leg(k):
    loft([(.095,.075,.08),(.22,.067,.076),(.371,.078,.088,.019),
          (.444,.077,.085,.022)],canvas,k)
    start=len(points)
    loft([(.06,.083,.097),(.124,.083,.095),(.15,.079,.083),(.17,.073,.077),
          (.186,.075,.08),(.211,.069,.072),(.256,.076,.083),(.32,.085,.091,.007),
          (.376,.089,.096,.01)],boot,k)
    loft([(.318,.09,.092,.006),(.322,.101,.105,.006),(.33,.102,.106,.009),
          (.396,.112,.12,.016),(.405,.105,.115,.018),(.407,.088,.093,.018)],hide,k)
    if smith or sailor:
        for p in points[start:]:
            if p.y>.18: p.y=.18+(p.y-.18)*.45

def shoe(s,k):
    def toe(p,a):
        return V((p.x+s*.11*p.z,p.y,p.z))
    loft([(.002,.084,.159,.058),(.008,.093,.17,.058),(.031,.094,.171,.056),
          (.041,.093,.166,.055)],dark,k,warp=toe)
    loft(rounded([(.034,.093,.166,.055),(.052,.094,.165,.056),(.082,.09,.156,.052),
          (.098,.087,.139,.042),(.117,.081,.108,.019),(.152,.073,.081,.004)]),boot,k,warp=toe)
    loft([(.112,.085,.115,.017),(.119,.088,.118,.017),(.149,.081,.099,.015),
          (.154,.077,.096,.015)],hide,k)
    buckle((k,.133,.138),.061,.042,.05*s,.0045)

def body():
    global group,waist_start
    bone("Hips",(0,.825,0),(0,.96,0))
    for s in (-1,1): boots_and_breeches(s,'L' if s<0 else 'R')
    group="Hips"
    loft([(.719,.163,.087),(.757,.225,.127),(.825,.251,.152),(.897,.224,.143),(.926,.205,.135)],canvas)
    if not gunner:
        for p in points[-120:]:
            p.x*=.97 if smith or artillery else .76 if marine or captain else .86
            if marine or captain: p.z*=.80
    waist_start=len(points)
    bone("Chest",(0,.839,0),(0,1.529,0),"Hips")
    if marine or captain: return frock()
    if patrol: return watch_clothes()
    if not gunner: return tailoring()
    # Broad ribcage with a convex belly. Torso UVs span the front semicircle.
    profile=[(.803,.244,.165,.002),(.907,.271,.195,.014),(.931,.28,.207,.016),
             (.978,.289,.221,.018),(1.032,.289,.226,.016),(1.078,.286,.221,.014),
             (1.123,.281,.209,.01),(1.18,.278,.207,.007),(1.24,.289,.206,.005),
             (1.294,.3,.199,.003),(1.357,.308,.181,.0),(1.403,.307,.163,-.002),
             (1.446,.295,.139,-.006),(1.472,.26,.119,-.008),(1.493,.195,.104,-.003),
             (1.512,.106,.093,0)]
    profile=list(rounded(profile))
    def vest_uv(i,j):
        a=(j/48-.5)*tau
        t=max(0,min(1,(1.50-profile[i][0])/.561))
        if abs(a)>1.571:
            return tex(hide,abs(a)/pi,t)
        return pixel(944+293*sin(a),30+565*t)
    def shape(p,a):
        p.z+=max(0,cos(a))*(.009*cos(6*a-p.y*4)+.006*sin(3*a+31*p.y))
        return p
    loft(profile,hide,n=48,uv=vest_uv,warp=shape)
    # Diagonal bandolier wraps back across the shoulder. Raised edges and loops.
    strap=[(-.248,.918,.135),(-.212,.958,.181),(-.16,1.024,.227),
           (-.108,1.087,.24),(-.05,1.157,.238),(.003,1.224,.231),
           (.064,1.295,.214),(.119,1.361,.183),(.171,1.424,.142),
           (.206,1.467,.077),(.211,1.481,.006),(.197,1.453,-.09),
           (.149,1.397,-.151),(.061,1.289,-.209),(-.035,1.176,-.215),
           (-.147,1.047,-.199),(-.236,.927,-.13),(-.273,.889,-.02)]
    shoulder_strap(strap,.058,.01,boot,hide)
    buckle((.116,1.362,.205),.123,.077,-.68,.007)
    for i in range(3):
        p=V((-.13+i*.049,1.064+i*.061,.248))
        d=V((.78,-.625,.055))
        trim(p-d*.079,p+d*.079,.031,boot,12)
        for s in (-1,1):
            trim(p+d*s*.061,p+d*s*.086,.032,brass,12)
        trim(p-d*.014,p+d*.014,.033,hide,12)
        oval(p+Z*.033,(.006,.006,.003),brass,8,4)
    # Overlapping gathered sash with a knotted tail.
    def sash(p,a):
        p.y+=.013*sin(a+.9)+.008*sin(a*3+p.y*21)
        return p
    loft([(.805,.253,.194),(.819,.283,.219),(.853,.286,.226),
          (.88,.281,.221),(.89,.286,.221),(.917,.291,.226),
          (.947,.291,.222),(.963,.279,.212)],red,n=40,warp=sash)
    sash_knot(.195,.176)
    tail=len(points)
    scarf_end([(.194,.885,.177,.029),(.216,.805,.186,.055),(.218,.746,.194,.052),
               (.206,.687,.196,.042),(.216,.615,.189,.036),(.199,.573,.186,.025)],red,1)
    scarf_end([(.19,.886,.177,.025),(.166,.808,.201,.041),(.142,.735,.204,.023)],red,-1)
    cloth_section(tail,'sash')
    # Seat the horn in two loops that feed under the belt. The leather
    # bends at the top and moves with the brass at the bottom.
    first=len(points)
    anchor=(0,.853,.212)
    for x,y,z in ((-.094,.786,.217),(.069,.767,.218)):
        tube([(x,.88,.19,.014),(x,.852,.221,.015),(x,y+.037,z+.034,.015),
              (x,y,z+.041,.014),(x,y-.031,z+.019,.013),(x,y-.017,z-.012,.012)],hide,8,.44,Z)
        oval((x,.846,.225),(.006,.006,.004),brass,8,4)
    mobile(first,'Gear',anchor,lambda p:ease(.858-p.y,0,.046),'Hips')
    first=len(points)
    tube([(-.11,.804,.204,.012),(-.095,.781,.216,.022),(-.068,.76,.225,.03),
          (-.02,.745,.227,.041),(.034,.747,.218,.05),(.087,.772,.212,.057)],brass,18)
    trim((.067,.764,.213),(.09,.775,.21),.059,hide)
    trim((.086,.772,.21),(.097,.778,.209),.057,brass)
    rod((-.101,.789,.213),(-.121,.822,.206),.013,hide)
    mobile(first,'Gear',anchor,1,'Hips')

# The four new outfits share the gunner's skin, leather, metal and hand maps.
teal, moss, blue, green, felt, knit, apron, port, black, ginger, silver, chestnut, pleats, duck, gold, calf = range(8,24)

def rim(centre,rx,ry,thick,tile,n=32,sides=7):
    x,y,z=centre
    tube([(x+rx*cos(tau*j/n),y+ry*sin(tau*j/n),z,thick) for j in range(n+1)],tile,sides,ref=Z)

def shoulder_strap(strap,width,thick,tile,piping):
    # Turn the wide face around the shoulder, with a slight camber along
    # the body. Derive the binding directly from the two rolled edges.
    bands=[]
    for i,p in enumerate(strap):
        tangent=(V(strap[min(i+1,len(strap)-1)])-V(strap[max(0,i-1)])).normalized()
        outward=V((p[0]*.42,max(0,p[1]-1.39),p[2])).normalized()
        u=tangent.cross(outward).normalized()
        outward=u.cross(tangent).normalized()
        bands.append([V(p)+u*(x*width)+outward*(h*thick-.005*x*x) for x,h in
                      [(-1,0),(-.91,.79),(0,1),(.91,.79),(1,0),(.91,-1),(0,-1),(-.91,-1)]])
    shell(bands,tile)
    for n in (1,3): tube([(*row[n],.0022) for row in bands],piping,5)

def sash_knot(x,z):
    for s in (-1,1):
        tube(list(rounded([(x-.06*s,.93,z-.017,.02),(x-.032*s,.912,z+.027,.033),
              (x+.021*s,.874,z+.039,.034),(x+.039*s,.851,z+.008,.022),
              (x+.037*s,.853,z-.022,.018)])),red,10,.76,Z,.09)

def panel(edge,tile,hem=None):
    # Width / height / front / camber for each horizontal seam.
    rows=[]
    for w,y,z,bow in edge:
        row=[]
        for back in (False,True):
            for i in (range(12,-13,-1) if back else range(-12,13)):
                u=i/12
                p=V((w*u,y,z-bow*u*u-.012*back))
                if tile==apron:
                    # Leather settles between the rivets, then breaks into
                    # broad soft folds as the lower edge clears the thighs.
                    fall=ease(.94-y,0,.45)
                    p.y+=.014*fall*(u*u+.36*sin(5*u))-.006*(1-u*u)
                    p.z+=(.003+.01*fall)*sin(8*u+2*y)+.003*cos(14*u-4*y)
                    p.x*=1-.035*fall**6*u**6
                elif (smith or carpenter) and tile==hide:
                    # Box pleat and a doubled-over lip at the tool pocket.
                    p.z+=.007*(1-u*u)-.007*bell(abs(u)-.82,.127)
                    p.y-=.007*(1-u*u)
                row.append(p)
        rows.append(row)
    shell(rows,tile,uv=lambda i,j:tex(tile,min(j,49-j)/24,1-i/(len(rows)-1)))
    if hem is not None:
        for idx in (0,24): tube([(*row[idx],.004) for row in rows],hem,6)
        for row in [rows[0],rows[-1]]: tube([(*p,.004) for p in row[:25]],hem,6)
        if (smith or carpenter) and tile==hide:
            tube([(*(p-Y*.011+Z*.002),.007) for p in rows[-1][:25:2]],tile,8,.75,Z)
            for p in (rows[-1][2],rows[-1][22]):
                oval(p-Y*.013+Z*.007,(.006,.006,.004),brass,8,4)

def watch(x,y,z,r,compass=False):
    rod((x,y,z-.013),(x,y,z),r,brass,24)
    rod((x,y,z),(x,y,z+.002),r*.85,teal if compass else linen,24)
    rim((x,y,z+.004),r*.92,r*.92,.0035,gold)
    for k in range(8 if compass else 12):
        a=tau*k/(8 if compass else 12)
        d=V((cos(a),sin(a),0))*r
        p=V((x,y,z+.006))
        rod(p+d*(0 if compass else .68),p+d*.8,.002,linen if compass else boot,5)
    rod((x-.012,y-.015,z+.009),(x+.017,y+.023,z+.009),.003,red if compass else dark)
    oval((x,y,z+.009),(.005,)*3,brass,8,4)

# The marine shares the crew skeleton, hand topology, and leather / linen atlas.
# MarineCloth holds the portrait, two broadcloth swatches and bare skin.
scarlet=lambda u,v:(3.515+.47*u,.985-.47*v)
facing=lambda u,v:(3.015+.47*u,.48-.46*v)
fair=lambda u,v:(3.52+.45*u,.485-.46*v)
blond=lambda u,v:(3+(252+47*u)/1254,1-(14+41*v)/1254)

# Portraits share the fourth map with a sample of navy broadcloth.
navy=lambda u,v:(3.517+.465*u,.482-.462*v)

def watch_clothes():
    global group
    # Both men wear open collars. The gunner's belly and seamed waistcoat
    # flare out over his breeches. The shipwright wears a looser work shirt.
    if artillery:
        profile=[(.82,.282,.202),(.855,.279,.203),(.923,.271,.211),
                 (1.016,.282,.231),(1.107,.279,.222),(1.22,.278,.209),
                 (1.31,.291,.196),(1.391,.288,.174),(1.449,.266,.134),
                 (1.475,.23,.11),(1.497,.144,.104),(1.503,.095,.087)]
        def seam(p,a):
            p.y-=max(0,.96-p.y)*.41*exp(-((abs(a)-.38)/.42)**2)
            return p
        profile=list(rounded(profile,refine=False))
        loft(profile,navy,n=64,warp=seam)
        for k in range(-15,16):
            a=k*tau/31
            line=[(*seam(V(((w+.004)*sin(a),max(y,.843),(d+.004)*cos(a))),a),.0016)
                  for y,w,d in profile[:-2]]
            tube(line,duck if k else calf,5)
        for y,z in [(.917,.214),(.98,.228),(1.047,.232),(1.114,.224),
                    (1.181,.216),(1.248,.207),(1.315,.197)]:
            oval((.018,y,z+.003),(.012,.012,.006),brass,9,5)
            rod((-.018,y,z+.004),(.011,y,z+.004),.0027,duck,6)
        neck_stock(port,.016,1.423,.178,.041)
    else:
        loft(rounded([(.79,.232,.162),(.908,.231,.154),(1.01,.221,.17),(1.088,.224,.174),
              (1.22,.227,.156),(1.37,.248,.16),(1.43,.237,.134),(1.475,.186,.112),
              (1.5,.091,.089)]),blue,n=40,warp=open_shirt)
        panel([(.005,1.343,.169,0),(.047,1.421,.152,.008),(.064,1.467,.133,.019),
               (.056,1.493,.108,.022),(.039,1.502,.089,.019),(.026,1.51,.067,.013)],skin)
        shirt_collar(blue)
        for s in (-1,1):
            tube([(s*.005,1.344,.167,.004),(s*.048,1.421,.143,.007),
                  (s*.066,1.469,.116,.01),(s*.059,1.5,.079,.008)],blue,9)
    if artillery:
        for s in (-1,1):
            tube(list(rounded([(s*.085,1.503,-.016,.014),(s*.096,1.5,.06,.028),
                  (s*.093,1.468,.107,.043),(s*.106,1.436,.13,.033),
                  (s*.126,1.403,.151,.006)])),linen,10,.37,Z,.085)
        return
    # Heavy leather apron with a riveted bib, curved skirt and tool pockets.
    for s in (-1,1):
        # Turn the broad side across the shoulder and follow the shirt
        # down the back. The straps cross below the shoulder blades.
        strap=[(s*.115,1.275,.167,.021),(s*.115,1.335,.156,.022),
               (s*.121,1.421,.128,.022),(s*.135,1.472,.084,.022),
               (s*.142,1.494,.037,.022),(s*.145,1.496,-.009,.022),
               (s*.139,1.483,-.064,.022),(s*.125,1.443,-.115,.022),
               (s*.11,1.376,-.152,.021),(s*.057,1.207,-.168,.021),
               (-s*.086,.988,-.178,.021),(-s*.149,.91,-.137,.02)]
        tube(list(rounded(strap)),apron,12,.27,Z)
        buckle((s*.115,1.323,.17),.045,.042,s*.03,.003)
        oval((s*.115,1.269,.171),(.009,.009,.005),brass,9,5)
    panel([(.217,.86,.203,.082),(.214,1,.197,.086),(.177,1.113,.185,.056),
           (.144,1.237,.18,.026),(.14,1.293,.178,.022)],apron,hide)
    rim((0,1.237,.189),.009,.009,.0035,boot,16,5)
    rod((0,1.234,.189),(0,1.154,.19),.004,boot)
    rod((-.025,1.218,.19),(.025,1.218,.19),.003,boot)
    tube([(-.04,1.184,.188,.005),(-.029,1.163,.19,.004),(0,1.151,.192,.005),
          (.029,1.163,.19,.004),(.04,1.184,.188,.005)],boot,8)
    group='Hips'
    loft([(.883,.244,.184),(.94,.241,.18)],hide)
    start=len(points)
    panel([(.276,.501,.239,.066),(.269,.599,.23,.065),(.264,.676,.223,.067),
           (.256,.751,.217,.073),(.25,.793,.209,.078),
           (.243,.876,.208,.089),(.228,.944,.204,.084)],apron,hide)
    panel([(.084,.776,.226,.009),(.089,.841,.227,.01),(.092,.903,.228,.011),(.091,.934,.233,.009)],hide,duck)
    for s in (-1,1): oval((s*.076,.791,.223),(.006,)*3,brass,8,4)
    cloth_section(start,'apron')
    # Steel square and a beech caulking mallet carried against the left seam.
    rod((-.022,.918,.217),(.009,1.057,.207),.015,iron,6)
    rod((-.001,1.052,.208),(.116,1.026,.195),.013,iron,6)
    for i in range(6): rod((.009+.017*i,1.05-.004*i,.22-.0018*i),(.01+.017*i,1.044-.004*i,.22-.0018*i),.0014,boot,5)
    start=len(points)
    p=V((.204,.694,.23))
    q=V((.157,.995,.172))
    trim(p,q,.021,duck)
    trim(p-X*.09-Y*.014,p+X*.09+Y*.014,.056,duck)
    for s in (-1,1):
        a=p+s*(X*.07+Y*.011)
        trim(a-X*.004,a+X*.004,.057,hide)
    cloth_section(start,'mallet')
    trim((.13,.903,.169),(.201,.903,.149),.049,hide)
    oval((.173,.903,.211),(.009,)*3,brass,9,5)
    group='Chest'

def frock():
    global group
    # A generous skirt, split in front, meets a fitted waist. Part-weight the
    # side gores to their own thighs so the hem follows the boarding stance.
    loft([(.815,.135,.096),(.93,.176,.123),(1.22,.208,.14),(1.4,.222,.128),
          (1.478,.14,.097),(1.514,.088,.08)],duck)
    outer=navy if captain else scarlet
    piping=blue if captain else port
    if captain:
        panel([(.123,.821,.163,.025),(.133,.916,.165,.029),(.128,1.132,.161,.031),
               (.11,1.323,.146,.019),(.076,1.413,.139,.012)],duck,hide)
        for i in range(8):
            y=.892+.066*i
            oval((.008,y,.171-.022*(i/7)**2),(.009,.009,.005),brass,9,5)
    profile=[(.493,.304,.224,.53),(.507,.303,.223,.515),(.581,.299,.217,.45),
             (.717,.292,.207,.31),(.764,.284,.202,.256),(.824,.272,.195,.18),(.888,.249,.184,.082),
             (.965,.225,.177,.045),(1.055,.228,.18,.043),(1.146,.237,.181,.052),
             (1.232,.249,.176,.062),(1.309,.254,.166,.096),(1.374,.254,.155,.135),
             (1.43,.246,.134,.21),(1.464,.221,.115,.303),(1.488,.164,.101,.44),
             (1.504,.101,.099,.45)]
    for s in (-1,1):
        start=len(points)
        rows=[]
        for y,w,d,gap in profile:
            if captain: gap+=.232+.077*max(0,1-y)
            row=[]
            for j in range(33):
                a=gap+(pi+.011-gap)*j/32
                pleat=max(0,1-y)*.034*sin(11*a)*sin(a)**2
                ripple=.0028*cos(6*a+26*y)+pleat
                row.append(V((s*(w+ripple)*sin(a),y,(d+ripple)*cos(a))))
            rows.append(row+[V((p.x*.95,p.y,p.z*.95)) for p in reversed(row)])
        rows=list(rounded(rows,refine=False))
        shell(rows,outer,uv=lambda i,j:tex(outer,min(j,65-j)/32,1-i/(len(rows)-1)))
        tube([(*r[0],.004) for r in rows],piping,7)
        tube([(*p,.004) for p in rows[0][:33]],piping,6)
        lapel(rows,outer,piping,gold if captain else port)
        for i in range(3 if captain else 6,15):
            if i==4: continue  # Extra bend row between the pocket and waist.
            # Keep the frogs and buttons clear of the rolled lapels.
            start_col=2 if i>=10 else 1 if i==9 else 0
            p=rows[i][1+start_col]+Z*.006
            if captain:
                # Embroidered double buttonholes follow the curved coat front.
                if s==1:
                    a=rows[i][start_col]+Z*.006
                    b=rows[i][start_col+3]+Z*.006+X*.003
                    mid=rows[i][start_col+2]+Z*.009
                    for sign in (-1,1):
                        tube([(*a,.0035),(*(p+Y*.006*sign),.003),
                              (*(mid+Y*.006*sign),.003),(*b,.0035)],gold,6)
                    oval(p,(.014,.014,.008),brass,10,5)
                    oval(p+Z*.007,(.01,.01,.003),gold,8,4)
                continue
            if s==1:
                oval(p,(.011,.011,.006),brass,9,5)
                oval(p+Z*.005,(.007,.007,.002),gold,8,4)
            else: rod(p-X*.021,p+X*.009,.0026,port,6)
        # Curved pocket flaps following the skirt, with a rolled lower edge.
        flap=[]
        for t in [0,.16,.78,1]:
            row=[]
            for i in range(10):
                a=.41+.63*i/9
                y=.817-.073*t-.012*t*sin(pi*i/9)-.009*a
                row.append(V((s*(.279+.014*t)*sin(a),y,(.201+.02*t)*cos(a))))
            flap.append(row+[p-V((s*.009,0,.007)) for p in reversed(row)])
        shell(flap,outer)
        for row in (flap[0],flap[-1]): tube([(*p,.004) for p in row[:10]],piping,6)
        oval(flap[2][4]+V((.003*s,0,.004)),(.009,.009,.005),brass,9,5)
        cloth_section(start,'skirt')
    neck_stock(pleats,0,1.45,.147,.012)
    if captain:
        # D-guard and scabbard tucked under the left side of the waistcoat.
        group='Hips'
        scabbard=len(points)
        foot=V((.231,.436,.211))
        guard=V((.132,.928,.214))
        end=guard+(guard-foot)*.29
        trim(foot,guard,.022,calf)
        trim(foot,foot+Y*.064-X*.013,.023,brass)
        trim(guard,guard-Y*.056+X*.011,.024,brass)
        trim(guard,end,.016,hide)
        oval(end,(.021,)*3,gold)
        rod(guard-X*.059,guard+X*.046,.007,gold)
        tube([(*end,.006),(*(end-X*.053-Y*.022),.006),
              (*(guard-X*.072+Y*.044),.007),(*(guard-X*.047),.006)],gold)
        mobile(scabbard,'Gear',guard,1,'Hips')
        tube([(.104,.979,.153,.016),(.126,.938,.194,.019),
              (.147,.898,.234,.019),(.17,.887,.211,.017),(.18,.893,.135,.014)],hide,8,.56,Z)
        oval((.147,.898,.244),(.006,.006,.004),brass,8,4)
        group='Chest'
        return
    # Buff sling runs around the shoulder and down to the cartridge pouch.
    sling=len(points)
    # Run the sling behind the right arm so the hand clears the lid.
    pouch=-.104
    strap=[(-.301,.837,pouch+.052),(-.284,.883,.035),(-.247,.929,.112),(-.16,1.031,.176),
           (-.038,1.148,.194),(.05,1.25,.19),(.112,1.341,.167),
           (.156,1.428,.127),(.167,1.476,.075),(.163,1.492,0),
           (.161,1.46,-.08),(.111,1.334,-.167),(.032,1.209,-.195),
           (-.082,1.097,-.186),(-.18,.988,-.163),(-.269,.903,-.164),(-.309,.834,pouch-.055)]
    shoulder_strap(strap,.036,.005,linen,apron)
    buckle((-.083,1.102,.202),.081,.049,-.713,.004)
    for x,y,z in strap[3:6]: oval((x,y,z+.006),(.003,.003,.003),hide,8,4)
    cloth_section(sling,'sling')
    # A leather box beside the right hip. Its lid is at the reach target.
    group='Hips'
    start=len(points)
    def square(p,a):
        return V((-.298+p.x*abs(sin(a))**.46*math.copysign(1,sin(a)),p.y,
                  pouch+p.z*abs(cos(a))**.46*math.copysign(1,cos(a))))
    def box(y,w,d):
        return [square(V((w,y,d)),j*tau/28) for j in range(28)]
    shell([box(.695,.058,.098),box(.702,.068,.11),box(.832,.068,.11),box(.847,.064,.106)],boot)
    shell([box(.78,.07,.112),box(.787,.074,.118),box(.842,.074,.118),
           box(.858,.069,.113),box(.864,.055,.099)],hide)
    lip=box(.786,.074,.118)
    tube([(*p,.003) for p in lip+lip[:1]],calf,6)
    trim((-.373,.819,pouch),(-.376,.747,pouch),.014,boot,8)
    oval((-.388,.764,pouch),(.006,.01,.01),brass,9,5)
    mobile(start,'Gear',(-.298,.849,pouch),1,'Hips')
    group='Chest'

def marine_cap():
    oval((0,1.637,-.056),(.104,.084,.077),blond,16,8)
    for s in (-1,1):
        temples(blond,s,False)
        first=len(points)
        for j in range(10):
            a=j*.195-.24
            x=.108*cos(a)
            z=-.019-.119*sin(a)
            tip=1.529+.071*max(0,cos(a+.45))**3+.009*sin(4*j+s)
            track=[(s*x*.84,1.661,z*.81,.008),(s*x*.9,1.644,z*.91,.015),
                   (s*(x+.002),1.619,z-.003,.021),
                   (s*(x+.005),tip+.024,z-.004,.017),
                   (s*(x+.002),tip+.012,z-.007,.009),
                   (s*(x-.006),tip,z+.002,.0006)]
            feather(track,blond,s,j)
        side_locks(first,s,146,68)
    start=len(points)
    def tilt(p,a):
        p.y+=.019*cos(a)
        p.z-=.016*ease(p.y,1.764,1.949)
        return p
    profile=[(1.665,.11,.135),(1.693,.119,.143),(1.729,.123,.146),
             (1.769,.12,.139),(1.837,.104,.114,.013),(1.9,.081,.086,.029),
             (1.931,.041,.042,.041),(1.942,.013,.016,.046)]
    loft(profile,scarlet,n=32,warp=tilt)
    for a in (-2.26,pi,2.26):
        tube([(*tilt(V((w*sin(a),y,d*cos(a)+(o[0] if o else 0))),a),.0026)
              for y,w,d,*o in profile],port,5)
    loft([(1.667,.109,.133),(1.662,.117,.142),(1.667,.123,.147),
          (1.677,.124,.148),(1.694,.126,.15),(1.699,.121,.146),
          (1.697,.117,.14)],facing,n=36,warp=tilt)
    # Stiff arched yellow front. Curve the raised anchor over its surface.
    def front(x,y): return .168-.037*((y-1.69)/.266)**2-4.4*x*x
    profile=[(1.686,.125),(1.703,.127),(1.806,.116),(1.858,.098),
             (1.913,.066),(1.942,.034),(1.949,.012),(1.95,.002)]
    panel([(w,y,front(0,y),4.4*w*w) for y,w in profile],facing,apron)
    for s in [-1,1]:
        tube([(s*w*.946,y,front(w*.946,y)+.002,.0026) for y,w in profile],gold,6)
    ink=felt
    def cord(track):
        tube([(x,y,front(x,y)+.005,r) for x,y,r in track],ink,8)
    cord([(.018*cos(tau*j/24),1.889+.018*sin(tau*j/24),.005) for j in range(25)])
    cord([(0,1.872,.0075),(0,1.744,.0075)])
    cord([(-.045,1.843,.006),(0,1.843,.006),(.045,1.843,.006)])
    for s in [-1,1]:
        cord([(0,1.74,.008),(s*.039,1.751,.008),(s*.06,1.766,.007),
              (s*.071,1.787,.006)])
        cord([(s*.05,1.777,.002),(s*.065,1.779,.012),(s*.073,1.8,.001)])
    mobile(start,'Brim',(0,1.68,0),lambda p:ease(p.y,1.697,1.92),'Neck')

def upper_sleeve(s,sh,e,track,cloth,n):
    # Sweep the cloth from inside the yoke to the biceps. Each meridian
    # meets the arm tangent at the first full ring. The crown travels much
    # farther than the underarm so the shoulder slopes out from the neck.
    axis=(e-sh).normalized()
    rows=tube_rows(track,n,1,Z,.028)
    cap=[]
    steps=10
    for i in range(steps):
        t=i/steps
        u=1-t
        row=[]
        for j,rim in enumerate(rows[0]):
            a=tau*j/n
            crown=(1-s*sin(a))*.5
            front=-cos(a)
            root=sh+V((-.126*s,-.043+.119*crown,.057*front))
            shoulder=sh+V((s*(-.108+.094*crown),-.074+.139*crown,track[0][3]*1.19*front))
            tangent=rim-axis*(.039+.053*crown)
            row.append(root*u**3+shoulder*(3*u*u*t)+tangent*(3*u*t*t)+rim*t**3)
        cap.append(row)
    def uv(i,j):
        v=.32*i/steps if i<=steps else .32+.68*(i-steps)/(len(rows)-1)
        return tex(cloth,j/n,v)
    shell(cap+rows,cloth,uv=uv)

def coat_sleeve(s,side,sh,e,w):
    colour=navy if captain else scarlet
    def sleeve(t,r): return (*sh.lerp(e,t),r)
    upper_sleeve(s,sh,e,[sleeve(t,r) for t,r in rounded([
          (.28,.095),(.46,.091),(.66,.083),(.72,.09),(.81,.085),
          (.84,.091),(.904,.083),(1,.079),(1.11,.059)])],colour,24)
    bone("Fore"+side,e,w,"Arm"+side)
    def fore(t,r): return (*e.lerp(w,t),r)
    tube([fore(t,r) for t,r in rounded([(-.267,.008),(-.235,.043),(-.16,.069),
          (-.09,.081),(.018,.084),(.17,.076),(.23,.081),(.269,.077),(.32,.082),
          (.39,.071),(.69,.068),(.91,.052)],refine=False)],colour,24,ref=Z,detail=.022)
    # Flared turnback, stitched edge, row of domed cuff buttons and linen.
    tube([fore(t,r) for t,r in [(.35,.079),(.344,.093),(.363,.096),(.41,.093),
          (.72,.078),(.816,.074),(.85,.069),(.852,.055)]],navy if captain else facing,24,ref=Z,detail=.021)
    for t,r in [(.373,.096),(.82,.0735)]:
        tube([fore(t,r),fore(t+.014,r+.0006)],gold,24,ref=Z)
    for t,r in [(.44,.09),(.587,.084),(.732,.077)]:
        p=e.lerp(w,t)+V((.77*s,.222,.59))*r
        oval(p,(.011,.011,.011),brass,10,6)
    tube([fore(.829,.057),fore(.896,.062),fore(.926,.057),fore(.965,.056),
          fore(.981,.04)],pleats,24,ref=Z,detail=.097)
    # Continue the hand's wrist grain into the shirt opening during a twist.
    start=len(points)
    tube([fore(.92,.041),fore(.983,.039),fore(1.025,.035),
          fore(1.057,.027),fore(1.082,.013),fore(1.09,.003)],
         lambda u,v:(.39+.19*cos(tau*u),.949-.13*v),24,ref=Z)
    hand_vertices.update(range(start,len(points)))
    bone("Hand"+side,w,w-Y*.124,"Fore"+side)
    hand(w,s,side)

def lapel(rows,tile,lining,edge):
    # Fold the facing out from the opening. Sample the actual curved fronts,
    # so the pressed roll and the outer piping sit on the same coat.
    fold=[]
    for row in rows:
        if row[0].y<1.018: continue
        y=row[0].y
        w=(.22+2.05*ease(y,1.058,1.358))*(1-.48*ease(y,1.41,1.49))
        lip=[]
        for t,h in ((0,.001),(.09,.012),(.24,.017),(.81,.013),(1,.02),(.97,.011),(.43,.005),(.09,-.001)):
            u=t*w
            i=int(u)
            p=row[i].lerp(row[i+1],u-i)
            normal=V((p.x*.6,0,p.z)).normalized()
            lip.append(p+normal*(h*min(1,w)))
        # Follow the turn of the shoulder into the cloth at the neck.
        if y>=1.415:
            t=ease(y,1.415,1.485)
            if marine or captain: t*=.63
            for p in lip:
                p.y+=(-.009 if marine or captain else .006)*t
                p.z-=.014*t
                p.x*=1-.33*t
        fold.append(lip)
    shell(fold,tile,uv=lambda i,j:tex(tile,min(j,8-j)/4,i/(len(fold)-1)))
    tube([(*r[4],.0027) for r in fold],edge,5)
    tube([(*r[2],.0022) for r in fold],lining,5)

def scarf_end(track,tile,s):
    # A folded strip of cloth with rolled sides, hollow flutes and an
    # oblique cut across the end. Both faces share the same drape.
    rows=[]
    for i,(x,y,z,w) in enumerate(rounded(track)):
        row=[]
        for k in range(16):
            a=k*pi/8
            u=sin(a)
            f=i/(2*len(track)-3)
            ripple=.005*sin(5.8*u+s+3*f)+.003*sin(11*u-2*f)
            row.append(V((x+w*u,y+.018*s*u*f**5,z+w*.27*cos(a)+ripple)))
        rows.append(row)
    shell(rows,tile)

def open_shirt(p,a):
    # Recess the shirt beneath the exposed throat on both sides of the V.
    inset=ease(p.y,1.431,1.502)*max(0,cos(a))**1.5
    p.z-=.043*inset
    p.y-=.019*inset
    return p

def shirt_collar(tile):
    # Roll a continuous collar from the nape to the two points. Its inner
    # edge returns inside the shirt so a turned neck never exposes a cut end.
    a=.079 if smith else .069
    rear=[(0,1.531,-.069,.027),(.047,1.529,-.056,.026),
          (a+.009,1.524,-.017,.027),(a+.012,1.516,.029,.029),
          (a+.004,1.503,.071,.03)]
    if smith:
        tip=[(.083,1.476,.121,.04),(.099,1.433,.162,.036),(.066,1.379,.207,.004)]
    elif carpenter:
        tip=[(.072,1.475,.113,.035),(.082,1.436,.144,.03),(.069,1.392,.166,.004)]
    else:
        tip=[(.073,1.479,.117,.035),(.085,1.442,.142,.037),
             (.083,1.39,depth+.006,.027),(.056,1.329,depth+.018,.004)]
    half=rear+tip
    track=[(-x,y,z,r) for x,y,z,r in reversed(half[1:])]+half
    rows=[]
    # Twist the front portions flat as they leave the throat.
    for x,y,z,r in rounded(track):
        t=ease(z,.023,.139)
        side=V((x*11,0,z*13)).normalized()
        u=(Y*(1-t)+X*(-t if x>0 else t)).normalized()
        n=side.lerp(Z,t).normalized()
        rows.append([V((x,y,z))+r*(u*sin(j*tau/12)+n*(.43*cos(j*tau/12)-.096*cos(j*tau/6)))
                     for j in range(12)])
    shell(rows,tile)

def neck_stock(tile,x,y,z,reach):
    def roll(p,a):
        p.y+=.005*sin(2*a+31*p.y)-.012*max(0,cos(a))**2
        p.z+=.004*cos(3*a+15*p.y)
        return p
    loft([(1.412,.091,.1),(1.445,.113,.123),(1.458,.114,.122),
          (1.467,.109,.117),(1.481,.113,.12),(1.504,.102,.11),
          (1.525,.08,.092),(1.521,.056,.071)],tile,z=.006,n=28,warp=roll)
    for s in (-1,1):
        tube(list(rounded([(.09*s,1.482,.072,.017),(.059*s,1.466,.114,.021),
                           (x,y,z-.004,.017)])),tile,8,.6,Z)
    oval((x,y,z),(.039,.029,.026),tile,12,6)
    first=len(points)
    for s in (-1,1):
        scarf_end([(x,y,z+.003,.014),(x+.019*s,y-.04,z+.016,.023),
                   (x+.027*s,y-.087,z+.022+reach*.44,.026),
                   (x+.024*s,y-.139+.012*s,z+.024+reach,.018)],tile,s)
    mobile(first,'Drape',(x,y,z),lambda p:ease(y-p.y,.012,.12))

def cravat():
    def rumple(p,a):
        p.y+=.006*sin(2*a+.4)+.002*sin(3*a+32*p.y)-.021*max(0,cos(a))**3
        p.z+=.003*cos(3*a-43*p.y)
        return p
    loft([(1.395,.095,.11),(1.408,.111,.136),(1.428,.119,.143),
          (1.447,.117,.134),(1.458,.12,.141),(1.478,.113,.137),
          (1.484,.108,.13),(1.501,.104,.123),(1.519,.09,.108),
          (1.526,.075,.091),(1.523,.059,.072),(1.511,.051,.064)],port,n=32,warp=rumple)
    for a in (-1,1):
        tube(list(rounded([(.087*a,1.488,.06,.018),(.069*a,1.466,.108,.022),
              (.032*a,1.439,.141,.023),(.004,1.414,.16,.019)])),port,9,.56,Z)
    oval((.003,1.421,.158),(.043,.036,.036),port,12,6)
    first=len(points)
    for s in (-1,1):
        scarf_end([(.003,1.418,.163,.014),(.019*s,1.385,.184,.029),
                   (.031*s,1.329,.203,.035),(.039*s,1.282,.211,.031),
                   (.049*s,1.234+.02*s,.209+.009*s,.029)],port,s)
    mobile(first,'Drape',(0,1.415,.158),lambda p:ease(1.414-p.y,.01,.132))

    # Both ends of the chain meet metal. Weight the bezel as a single piece.
    first=len(points)
    chain=[(.133,1.326,.161,.004),(.14,1.294,.176,.0032),
           (.15,1.219,.172,.0032),(.161,1.163,.165,.0032),
           (.163,1.136,.161,.0032),(.161,1.118,.159,.0032)]
    oval(chain[0][:3],(.009,.009,.006),brass,8,4)
    tube(list(rounded(chain)),brass,6)
    mobile(first,'Gear',chain[0][:3],lambda p:ease(1.354-p.y,.01,.216))
    first=len(points)
    centre=V((.161,1.059,.159))
    rim(centre+Y*.05,.008,.009,.0028,brass,16,5)
    watch(*centre,.043)
    turn=Matrix.Rotation(.52,3,'Y')
    for p in points[first:]: p.xyz=centre+turn@(p-centre)
    fittings.append((first,len(points),True))
    mobile(first,'Gear',chain[0][:3],1)

def tailoring():
    # Raised, turned-back front edges over a separate pleated linen placket.
    w=width
    d=depth
    cloth=[teal,moss,blue,green][style]
    base=[(.776,.88,.81),(.83,.996,.94),(.901,1,.99),(.97,1.004,1),
          (1.026,1.004,1.025),(1.119,.989,1.014),(1.228,1.018,1.014),
          (1.298,1.031,.972),(1.364,1.04,.911),(1.42,1.01,.78),
          (1.465,.881,.615),(1.491,.673,.491),(1.51,.412,.452)]
    def shape(p,a):
        waist=exp(-((p.y-.962)/.208)**2)
        p.x*=1+(.02 if smith else .078)*sin(pi*max(0,min(1,(p.y-1)/.476)))-.025*waist
        p.z+=.004*sin(4*a+21*p.y)+.0025*cos(9*a-12*p.y)
        if not smith:
            p.z+=.005*cos(15*a+2*p.y)*bell(p.y-1.29,.165)*bell(a,.47)
            p.y+=.007*cos(a*5-2*p.y)*bell(p.y-.932,.112)
        return p
    shirt=list(rounded(base,refine=smith))
    def fit_shirt(p,a):
        p=shape(p,a)
        return open_shirt(p,a) if player or sailor else p
    loft([(y,w*b,d*c) for y,b,c in shirt],blue if smith else boot if doc else pleats,n=40,warp=fit_shirt,
         uv=lambda i,j:tex(blue if smith else boot if doc else pleats,j/40,1-i/(len(shirt)-1)))
    if smith:
        shirt_collar(blue)
        for j in range(3):
            oval((0,1.342+.034*j,.205-.012*j),(.009,)*3,hide,9,5)
        # Tool apron with a sewn pocket and a carpenter's square.
        lower=len(points)
        panel([(.284,.515,.272,.071),(.285,.544,.272,.071),(.282,.635,.268,.068),
               (.275,.714,.261,.07),(.27,.764,.254,.071),(.261,.84,.25,.073),
               (.257,.917,.247,.078),(.204,1.136,.244,.067),(.181,1.32,.226,.054)],apron,hide)
        cloth_section(lower,'apron')
        for s in [-1,1]:
            x=.146*s
            strap=[(x,1.27,.202,.026),(x,1.325,.194,.027),(x,1.42,.16,.026),
                   (x,1.472,.109,.027),(x,1.495,.061,.028),(x,1.502,-.014,.027),
                   (x,1.486,-.091,.027),(x,1.442,-.144,.027),(x,1.362,-.18,.027),
                   (-.135*s,.92,-.248,.026)]
            tube(list(rounded(strap)),hide,12,.32,Z)
            oval((x,1.293,.202),(.014,.014,.007),brass,10,5)
        tube([(-.024,1.062,.255,.015),(-.084,1.225,.251,.015),(.034,1.263,.244,.015)],iron,8,.42,Z)
        rod((.048,1.06,.251),(.083,1.238,.24),.016,hide)
        trim((.056,1.103,.25),(.062,1.135,.246),.017,brass)
        panel([(.095,.974,.27,.012),(.106,1.061,.272,.012),(.109,1.167,.27,.012)],hide,boot)
        for s in [-1,1]:
            for j in range(6):
                p=V((s*(.089+.002*j),.986+.03*j,.264))
                rod(p,p+Y*.016,.0018,linen,6)
        # Belt loop and the stowed mallet.
        hammer=len(points)
        rod((.24,.914,.148),(.301,.63,.171),.02,hide)
        trim((.237,.652,.187),(.401,.692,.13),.051,duck)
        cloth_section(hammer,'mallet')
        tube([(.216,.93,.155,.021),(.229,.896,.193,.023),(.26,.887,.19,.024),
              (.277,.89,.154,.021),(.249,.915,.115,.013)],hide,9,.5,Z)
        for x in [-.208,.208]: oval((x,.917,.201),(.015,)*3,brass,10,5)
    else:
        if doc:
            for j in range(5):
                oval((0,1.012+.054*j,d+.012),(.009,.009,.008),brass,9,5)
        if not doc:
            # Open collar with a glimpse of the neck inside it.
            panel([(.004,1.259,d+.011,0),(.039,1.346,d-.001,.006),
                   (.066,1.421,d*.84,.008),(.064,1.462,.118,.018),
                   (.052,1.486,.102,.02),(.037,1.501,.086,.018),
                   (.025,1.511,.064,.012)],skin)
            shirt_collar(linen)
            for s in [-1,1]:
                tube([(s*.055,1.509,.079,.011),(s*.066,1.462,.104,.012),
                      (s*.066,1.424,d*.84,.012),(s*.043,1.35,d+.006,.009),
                      (s*.004,1.257,d+.014,.004)],pleats,9,.58,Z)
        for s in [-1,1]:
            rows=[]
            lower=len(points)
            skirt=[(.44,1.421,1.39),(.49,1.408,1.37),(.622,1.33,1.33),(.746,1.30,1.37)] if doc else []
            for y,b,c in skirt+base[:-1]:
                if doc and y<.855: b,c=1.298,1.347
                opening=(.045 if player else .205)+max(0,y-1.18)*1.92+max(0,.9-y)*1.38
                row=[]
                for layer in [.018,.004]:
                    for j in (range(25) if layer>.01 else range(24,-1,-1)):
                        a=opening+(pi+.01-opening)*j/24
                        zz=cos(a)
                        k=.68 if doc and y<.84 else 1
                        flare=max(0,.9-y)*(.44 if doc else .15)
                        yy=y+(.026*cos(a*3+.4*s) if y<.813 else 0)
                        p=V((s*(w*b+layer+flare*.19)*max(0,sin(a))**k,yy,
                             (1 if zz>0 else -1)*abs(zz)**k*(d*c+layer+flare*.17)))
                        row.append(shape(p,s*a))
                rows.append(row)
            rows=list(rounded(rows,refine=False))
            shell(rows,cloth,uv=lambda i,j:tex(cloth,min(j,49-j)/24,1-i/(len(rows)-1)))
            tube([(*row[0],.0045) for row in rows],hide if not doc else moss,7)
            tube([(*p,.0045) for p in rows[0][:25]],hide,6)
            for row in rows:
                p=row[0]
                if .969<p.y<1.39 and (not player or s==1):
                    stud=p+V((.019*s,0,-.001))
                    if p.y>1.06:
                        stud=row[3]+V((s*.003,0,.005))
                    oval(stud,(.012,.012,.009),brass,9,5)
            lapel(rows,cloth,hide,moss if doc else calf)
            if doc: cloth_section(lower,'skirt')
        if doc: cravat()
        if sailor:
            for s in (-1,1):
                first=len(points)
                tube(list(rounded([(s*.093,1.454,.107,.005),(s*.09,1.406,.164,.005),
                      (s*.066,1.335,.182,.005),(s*.034,1.253,.191,.005),
                      (0,1.193,d+.049,.004)])),hide,7)
                mobile(first,'Gear',(0,1.398,.135),lambda p:ease(1.401-p.y,0,.191))
            first=len(points)
            rim((0,1.192,d+.05),.008,.009,.0032,brass,14,5)
            watch(0,1.132,d+.053,.057,True)
            fittings.append((first,len(points),True))
            mobile(first,'Gear',(0,1.398,.135),1)
    if player:
        # Turned breast pocket with its top edge sewn to the waistcoat.
        first=len(points)
        rows=[]
        for t in [0,.19,.85,1]:
            row=[]
            for j in range(11):
                a=.31+.47*j/10
                y=1.19-.058*t-.012*sin(pi*j/10)*t
                row.append(V((-.272*sin(a),y,(.199+.013*t)*cos(a))))
            rows.append(row+[p-Z*.01 for p in reversed(row)])
        shell(rows,teal)
        for row in [rows[0],rows[-1]]: tube([(*p,.0036) for p in row[:11]],calf,6)
        oval(rows[2][5]+Z*.005,(.009,.009,.005),brass,9,5)
        mobile(first,'Drape',(-.138,1.19,.17),lambda p:.67*ease(1.19-p.y,0,.062))
    if sailor:
        def folds(p,a):
            p.y+=.011*sin(a*3+p.y*14)+.014*cos(a-.3)
            return p
        loft([(y,w+r,d+r) for y,r in [(.825,.023),(.842,.034),(.856,.029),(.872,.038),
              (.89,.031),(.902,.036),(.935,.039),(.956,.025)]],red,n=36,warp=folds)
        sash_knot(.171,.141)
        tail=len(points)
        for s in (-1,1):
            scarf_end([(.173,.891,.163,.026),(.184+s*.018,.787,.175,.046),
                       (.191+s*.031,.688,.189,.039),(.202+s*.043,.579+s*.041,.187,.026)],red,s)
        cloth_section(tail,'sash')
    else:
        extra=.046 if smith else .027
        loft([(y,w+extra+r,d+extra+r) for y,r in [(.856,0),(.865,.009),(.927,.01),(.942,0)]],boot,n=40)
        buckle((0,.9,d+extra+.019),.111,.079,.033,.008)
        for i in [-1,1]:
            for j in [1,2,3]:
                oval((i*(.049+.035*j),.899,d+extra+.013-.008*j*j*.52),(.005,)*3,brass,8,4)

# Additional weights are applied after fitting the torso and sleeves. A hat
# shares the unscaled scalp coordinates used by the hair and ears.
trim_weights={}

def mobile(first,name,anchor,weight,parent='Chest'):
    global group
    if name not in joints:
        old=group
        p=V(anchor)
        if parent=='Neck':
            p=head_point(p.x*1000,(p.y-1.5)*1000,p.z*1000)
        bone(name,p,p-Y*.06,parent)
        group=old
    for k in range(first,len(points)):
        t=weight(points[k]) if callable(weight) else weight
        trim_weights[k]=(parent,name,t)

def felt_hat():
    # Fit the oval band to the hair above the ears, independent of the
    # projecting corners. Give the crown a crease and two pinched cheeks.
    def tilt(p,a):
        p.y+=.066*p.x-.029*p.z+.004*sin(2*a+.3)
        return p
    def pinch(p,a):
        t=ease(p.y,1.754,1.85)
        p.z-=.014*t*bell(abs(a)-.61,.28)
        p.y+=t*(.012*sin(a)**2-.006*cos(2*a+.3))
        return tilt(p,a)
    loft([(1.684,.108,.134),(1.689,.115,.141),(1.709,.12,.145),
          (1.765,.117,.138),(1.813,.115,.132),(1.842,.11,.126),
          (1.853,.1,.116),(1.852,.082,.101),(1.842,.06,.085),
          (1.831,.031,.062),(1.829,.009,.014)],felt,n=36,warp=pinch)
    def ribbon(p,a):
        p.y+=.005*sin(3*a+17*p.y)
        return tilt(p,a)
    loft([(1.683,.109,.136),(1.686,.117,.145),(1.696,.119,.148),
          (1.708,.12,.147),(1.717,.123,.148),(1.727,.122,.145),
          (1.742,.117,.141)],port if doc else duck if player else navy,n=36,warp=ribbon)

    # The two faces of the swept brim follow the same roll. Use the local
    # surface normal to carry the edge binding even up the steep folds.
    first=len(points)
    n=56
    def edge(a,t,d):
        fold=(.5-.5*cos(3*a+(.04 if captain else .24)))**(.58 if captain else .74)
        curl=fold*(.95+.07*sin(a))
        run=(.152 if captain else .139)-.027*curl
        s=sin(a)
        c=cos(a)
        radius=run*t-.078*curl*t*t
        h=1.722+.026*t*t+(.117*curl+.013*sin(2*a+.5))*t**2.25
        slope=math.atan2(.052*t+2.25*(.117*curl+.013*sin(2*a+.5))*t**1.25,run-.156*curl*t)
        if player:
            # Worn leather sags over the brow and sweeps up on one side.
            lift=.033*sin(2*a+.28)-.016*c+.016
            radius=.124*t
            h=1.724+lift*t*t
            slope=math.atan2(2*t*lift,.124)
        radius-=d*sin(slope)
        h+=d*cos(slope)
        return tilt(V(((.112+radius)*s,h,(.132+radius)*c)),a)
    shape=[(0,-.005),(.34,-.006),(.58,-.006),(.77,-.006),(.91,-.006),
           (.99,-.004),(1,0),(.99,.004),(.91,.006),(.77,.006),
           (.58,.006),(.34,.006),(0,.005)]
    rows=[[edge(j*tau/n,t,d) for j in range(n)] for t,d in shape]
    shell(rows,felt,cap=False)
    binding=[(1,0,.0046,calf)] if player else [(1,0,.0057,gold),(.931,-.006,.0025,gold if captain else port)]
    for t,d,r,tile in binding:
        tube([(*edge(j*tau/n,t,d),r) for j in range(n+1)],tile,6,ref=Y)
    pivot=(0,1.715,0)
    mobile(first,'Brim',pivot,lambda p:.29*ease(math.hypot(p.x,p.z)+max(0,p.y-1.75)*.73,.146,.239),'Neck')

    if player:
        buckle((0,1.699,.148),.051,.026,.081,.003)
        return
    if captain:
        first=len(points)
        socket=edge(-1.04,.78,-.012)
        for i in range(10):
            a=tau*i/10
            p=socket+Y*(.021*cos(a))+V((.51,0,.86))*(.021*sin(a))
            oval(p,(.014,.017,.014),calf,8,4)
        oval(socket+V((-.012,0,.007)),(.018,.018,.018),brass,10,6)
        mobile(first,'Brim',pivot,.29,'Neck')
        return

    # A rosette holds the quills at the cocked edge. Each vane has a raised
    # spine, a hollow underside and a few splits along its trailing edge.
    socket=edge(.94,.79,-.01)
    oval(socket,(.033,.032,.026),port,12,6)
    oval(socket+V((.017,.002,.014)),(.019,.019,.015),brass,12,6)
    first=len(points)
    for j in range(2):
        track=[]
        rows=[]
        for k in range(19):
            f=k/18
            p=socket+V(((.207-.038*j)*f,.125*sin(f*2.87)+(.021-.061*j)*f,
                        -(.185+.063*j)*f+.014*sin(f*7+j)))
            side=V((-(.359*cos(f*2.87)+.021-.061*j),.207-.038*j,.035)).normalized()
            side=side*cos(.78*f)+Z*sin(.78*f)
            width=(.03-.004*j)*sin(.02+f*3.11)**.74
            notch=.4 if k in (5+j,10+j,14+j) else 1
            rows.append([p+side*(width*u*(notch if u<0 else 1))+Z*(width*v)
                         for u,v in ((-1,0),(-.31,.21),(0,.32),(.38,.24),(1,0),(.15,.055),(-.36,.04))])
            track.append((*(p+Z*(width*.34)),.0029-.0023*f))
        shell(rows,red)
        tube(track,duck,5)
    mobile(first,'Brim',pivot,lambda p:ease((p-socket).length,.015,.266),'Neck')

def seat_hat(first,level,width,depth,roll=0,pitch=0):
    # Compress the hair against the inside of the band. Relax the tuck
    # below its edge so there is no separate ledge above the ear.
    for p in points[first:]:
        y=p.y-level-roll*p.x-pitch*p.z
        delta=p.z-.006
        radius=math.hypot(p.x/width,delta/depth)
        if radius>1 and y>-.04:
            scale=1-(1-1/radius)*ease(y,-.04,.001)
            p.x*=scale
            p.z=.006+delta*scale

def soft_cap(first):
    # The underfold turns back into the hairline. Let the upper part sag
    # sideways and to the rear while keeping the rolled band snug.
    seat_hat(first,1.68,.11,.132,.07,.028)
    tile=knit if smith else navy if artillery else red
    def drape(p,a):
        f=ease(p.y,1.708,1.846)
        crush=.005*sin(7*a+2*f)+.003*sin(11*a-3*f+.4)
        r=crush*ease(p.y,1.72,1.758)*min(1,abs(p.x)*9+abs(p.z)*7)
        p.x+=r*sin(a)+f*(-.049 if artillery else .032 if smith else -.019)
        p.z+=r*cos(a)-f*(.057 if artillery else .021)
        p.y+=.009*sin(a+.42)+.004*sin(3*a+p.y*27)+r*.67
        if sailor: p.y-=.016*f
        return p
    start=len(points)
    loft([(1.683,.111,.139),(1.704,.119,.145),(1.739,.127,.148),
          (1.75,.132,.154),(1.769,.131,.151),(1.795,.115,.137),
          (1.815,.094,.118),(1.834,.061,.078),(1.839,.035,.045),
          (1.84,.012,.015)],tile,n=40,warp=drape)
    if not sailor:
        mobile(start,'Brim',(0,1.682,0),lambda p:.72*ease(p.y,1.718,1.821),'Neck')
    loft([(1.683,.107,.13),(1.68,.115,.14),(1.685,.122,.147),
          (1.698,.126,.149),(1.705,.124,.148),(1.711,.127,.15),
          (1.724,.13,.153),(1.735,.13,.153),(1.739,.126,.149),
          (1.737,.12,.142)],blue if artillery else tile,n=36,warp=drape)
    if sailor:
        knot=(-.112,1.69,-.069)
        oval(knot,(.033,.033,.034),red,12,6)
        start=len(points)
        for s in (-1,1):
            scarf_end([(*knot,.018),(-.144,1.66,-.079+.011*s,.03),
                       (-.153,1.617,-.09+.023*s,.033),(-.142,1.568+.016*s,-.094+.03*s,.023),
                       (-.152,1.516+.038*s,-.083+.044*s,.014)],red,s)
        mobile(start,'Brim',knot,lambda p:ease(1.684-p.y,0,.104),'Neck')

def headgear():
    colour=[black,ginger,silver,chestnut][style]
    scalp_start=len(points)
    oval((0,1.718,-.028),(.102,.075,.104),colour,14,7)
    oval((0,1.638,-.053),(.097,.095,.071),colour,14,7)
    if sailor: beard(ginger,12,.56)
    if smith: moustache(silver,91,13,1.56)
    if doc:
        moustache(chestnut,69,9,.89)
        first=len(points)
        for i in range(11):
            x=(i-5)*.0041
            strand([(x,1.542,.126,.003),(x,1.526,.136,.008),
                    (x*.78,1.512,.142,.009),(x*.66,1.492,.133,.005),
                    (x*.38,1.474+.01*sin(i*4),.119,.0003)],chestnut,5,.82)
        loose(first,'Beard',(0,35,124),-14)
    for s in (-1,1):
        if not smith:
            hoop=len(points)
            rim((s*.110,1.588,.040),.013,.021,.003,brass,24,5)
            # Reuse the nearby lock for a small swing below the lobe.
            for k in range(hoop,len(points)):
                trim_weights[k]=('Neck','LockL' if s<0 else 'LockR',.46*ease(1.606-points[k].y,0,.034))
        temples(colour,s,sailor)
        first=len(points)
        for i in range(9):
            a=.221*i-.024
            end=(.20 if sailor else .17 if smith else .259 if player else .23)
            length=(end+.02*sin(i*5+s))*(.54+.46*ease(a,-.1,.67))
            track=[]
            for k,r in enumerate((.006,.025,.027,.026,.023,.019,.012,.0006)):
                t=k/7
                phi=a+.05*sin(6*t+i+s)
                w=.097+.022*sin(2.52*t)+.005*sin(7*t+i)
                h=1.735-t*length
                # Sweep behind the ear before separating over the nape.
                # A shared bend keeps the ends from sticking out sideways.
                z=.041-.172*sin(a)+.009*sin(6*t+.61*i+s)-.022*t
                z-=.053*ease(1.712-h,0,.09)*ease(z,-.105,.025)
                tuck=1-.14*ease(h,1.67,1.728)
                track.append((s*w*cos(phi)*tuck,h,z*tuck,r*tuck))
            feather(track,colour,s,i)
        side_locks(first,s,167,80 if smith else 47)
        if doc:
            rim((s*.042,1.649,.146),.034,.031,.0024,gold)
            tube([(s*.076,1.653,.146,.0027),(s*.094,1.658,.116,.0026),
                  (s*.106,1.662,.052,.0025),(s*.108,1.646,.024,.0022)],gold,6)
    if doc:
        tube([(-.01,1.652,.153,.0025),(0,1.657,.159,.0025),(.01,1.652,.153,.0025)],brass,8)
    if smith or sailor: return soft_cap(scalp_start)
    seat_hat(scalp_start,1.681,.111,.134,.066,-.029)
    felt_hat()

def bottle(p):
    x,y,z=p
    loft([(y+a,r,r) for a,r in [(-.168,.052),(-.161,.062),(-.046,.064),
          (-.026,.057),(-.009,.026),(.064,.024),(.069,.029),(.081,.029)]],hide,x,z)
    trim(p+Y*.081,p+Y*.104,.021,duck)
    trim(p-Y*.139,p-Y*.067,.065,linen)
    # Raised brass anchor stamped on the paper label.
    q=p-Y*.102+Z*.066
    rim(q+Y*.021,.005,.005,.002,boot)
    rod(q-Y*.022,q+Y*.018,.0025,boot,6)
    rod(q-X*.014+Y*.008,q+X*.014+Y*.008,.002,boot,6)
    tube([(*(q-X*.022),.002),(*(q-Y*.021),.003),(*(q+X*.022),.002)],boot,7)

def patrol_hair():
    scalp_start=len(points)
    colour=ginger if artillery else silver if captain else black
    if captain: oval((0,1.717,-.024),(.103,.079,.115),colour,16,8)
    if not carpenter: oval((0,1.64,-.063),(.101,.102,.074),colour,14,7)
    if artillery: beard(ginger,18,.76)
    if carpenter:
        crown(black)
        moustache(black,71,8,.92)
    for s in (-1,1):
        temples(colour,s,artillery)
        first=len(points)
        if carpenter:
            # Gather into the actual bow instead of ending in a second
            # floating fringe behind it.
            for i in range(9):
                a=1.02+.238*i
                start=scalp(s*a,171,-1)
                x=s*cos(a-1.28)
                z=.027-.132*sin(a-1.08)
                low=.013*cos(4*i)
                track=[(start.x,1.674,start.z,.001),
                       (x*.104,1.682+low,z,.012),
                       (x*.106,1.67+low,z-.03,.018),
                       (x*.088,1.645+low,z*.52-.081,.02),
                       (x*.062,1.625+low,-.133,.017),
                       (s*.024,1.614+low*.45,-.171,.009)]
                feather(track,colour,s,i)
            continue
        for i in range(9):
            a=.23*i
            track=[]
            for k,r in enumerate((.006,.022,.027,.024,.023,.019,.013,.001)):
                t=k/7
                wave=.014*sin(10*t+i*.42) if captain else .011*sin(6*t+i)
                size=.086+.03*ease(t,0,.3)+.61*wave-.018*t*t
                length=(.221 if captain else .136)+.018*sin(2*i+s)
                track.append((s*size*cos(a),(1.69 if artillery else 1.728)-length*t,
                              .029-.157*sin(a)-.023*t+.026*t*t,r))
            feather(track,colour,s,i)
        if captain:
            for i in range(3):
                for j in range(3):
                    c=V((s*(.116+.004*i-.016*j),1.647-.05*i+.004*j,.04-.052*j-.012*i))
                    curl=[]
                    for k in range(22):
                        f=k/21
                        t=(9.66+.84*sin(2*i+j))*f+.34*j
                        r=(.018-.006*f)*(.09+.91*ease(min(f,1-f),0,.16))
                        curl.append((*(c+V((s*.027*cos(t),.024*sin(t),-.075*f))),r))
                    strand(curl,silver,8,.83,Z)
        side_locks(first,s,174 if captain else 144,45 if captain else 80)
    if carpenter:
        trim((0,1.612,-.154),(0,1.61,-.202),.044,calf)
        for s in (-1,1):
            oval((s*.042,1.621,-.197),(.035,.022,.016),felt)
        first=len(points)
        for i in range(12):
            x=(i-5.5)*.006
            strand([(x,1.614,-.192,.009),(x*1.28,1.574,-.212,.015),
                    (x*1.63,1.52,-.224,.018),(x*1.56-.019,1.47,-.222,.013),
                    (x*1.59-.042,1.428,-.218,.007),
                    (x*1.53-.056,1.395+.027*sin(i),-.207,.0003)],black,6,.96,Z)
        loose(first,'LockL',(0,110,-190),-28)
    if artillery: return soft_cap(scalp_start)
    if captain:
        seat_hat(scalp_start,1.681,.111,.134,.066,-.029)
        felt_hat()

# Individual proportions around the approved tapered head. The skull scale also
# carries hair and headgear. Offsets and radii below are in millimetres.
#               width height depth  lift   jaw  cheek chin  nose  neck depth  flare
proportions={
    'Player':          (.888,.925,.927,  4,   0,  0,  0, .98, 57, 64, 22),
    'Sailor':          (.862,.906,.915,  9,  -3,  2, -1, .92, 53, 59, 21),
    'Shipwright':      (.951,.907,.941,  0,   6,  3,  1, .96, 68, 70, 24),
    'Physician':       (.840,.970,.920, 17,  -5, -2,  1,1.09, 49, 57, 19),
    'Gunner':          (.964,.937,.952,  2,   5, -1,  3,1.04, 72, 76, 24),
    'BritishRifleman': (.901,.942,.929, 11,   3,  1,  1, .95, 60, 65, 19),
    'BritishGunner':   (.956,.897,.934, -1,   3,  5, -2, .91, 69, 74, 22),
    'Captain':         (.888,.925,.927,  4,   3,  0,  0,1.00, 56, 62, 19),
    'BritishShipwright':(.858,.952,.920,13,  -4,  1,  2,1.06, 52, 61, 24)
}

# Portrait registration within the existing fabric sheets, in pixels.
#           centre, top, eyes, nose, lips, chin, eye spacing, cheek edge, ear centre
registration=[
    (332,  0,237,345,402,545,41,161,202,318),
    (951,  0,229,330,390,548,42,159,202,316),
    (332,627,222,332,398,542,42,191,230,313),
    (954,627,228,350,405,563,41,151,198,302),
    (325,  0,245,363,425,572,44,185,237,273),
    (317,  0,252,371,441,578,44,175,215,333),
    (324,  0,244,344,382,554,40,170,199,318),
    (953,  0,243,341,397,526,39,146,176,343),
    (316,627,250,371,420,548,39,148,191,320)
]

def fit_head(index):
    global sx,sy,sz,lift,jaw,cheek,chin,nose,throat,nape,flare
    global cx,top,eyes,nostrils,lips,tip,pupil,edge,ear_x,ear_y,landmarks
    sx,sy,sz,lift,jaw,cheek,chin,nose,throat,nape,flare=proportions[names[index]]
    cx,top,eyes,nostrils,lips,tip,pupil,edge,ear_x,ear_y=registration[index]
    landmarks=[(4,tip),(20,tip-28),(38,lips+.57*(tip-lips)),(65,lips),
               (95,nostrils),(149,eyes),(170,eyes-35),(203,142),(241,72),(294,12)]
    return landmarks

def portrait(u,v):
    return ((0 if gunner else 3)+(cx+u)/1254,1-(top+v)/1254)

def head_point(x,h,z):
    return V((.001*x*sx,1.5+.001*(147+(h-135)*sy+lift),.001*(z*sz+9)))

def bell(x,w):
    return exp(-.5*(x/w)**2)

def sample(rows,h):
    # Cubic Hermite interpolation for irregularly spaced cross sections.
    for i,(b,c) in enumerate(zip(rows,rows[1:])):
        if h>c[0]: continue
        a,d=rows[max(0,i-1)],rows[min(len(rows)-1,i+2)]
        span=c[0]-b[0]
        t=max(0,(h-b[0])/span)
        return tuple(y+(z-y)*t*t*(3-2*t)+span*t*(1-t)*(
            (1-t)*(z-x)/(c[0]-a[0])-t*(w-y)/(d[0]-b[0]))
            for x,y,z,w in zip(a[1:],b[1:],c[1:],d[1:]))
    return rows[-1][1:]

# Height, half-width, ear plane, front and back of skull.
skull=[
    (12,44,98,130,71),(18,53,86,135,54),(26,62,66,137,29),
    (36,74,42,136,-7),(49,81,26,135,-31),(62,86,24,135,-51),
    (81,89,21,137,-68),(100,93,19,132,-83),(117,98,17,133,-91),
    (130,99,16,132,-95),(148,96,16,132,-98),(164,96,17,137,-101),
    (182,99,17,141,-105),(205,103,16,138,-107),(225,104,13,131,-108),
    (245,101,10,118,-104),(270,80,6,93,-86),(286,45,4,53,-50),(294,2,4,6,2)]

def relief(x,h):
    # Minor planes at the cheekbone, below the lip and across the temples.
    z=(11.25+cheek)*bell(x-54,23)*bell(h-116,49)
    z+=5*bell(x-61,18)*bell(h-122,13)
    z-=(4-.55*cheek)*bell(x-62,16)*bell(h-82,23)
    z+=3*bell(x-50,19)*bell(h-47,21)
    z+=(chin-2)*bell(x,29)*bell(h-27,13)
    z-=1.8*bell(x,25)*bell(h-45,5)+4.5*bell(x-81,14)*bell(h-156,22)
    # Orbit, lid rims, brow and glabella.
    u=x-pupil
    v=h-149-.035*u
    z-=13*bell(u,21)*bell(v,12)
    z+=5.8*bell(u,13)*bell(v,7)
    z+=2.4*bell(u,16)*bell(v+6-.009*u*u,2.6)
    z+=2*bell(u,17)*bell(v-5+.009*u*u,2.1)
    z-=1.4*bell(u,15)*bell(v-9+.008*u*u,1.9)
    z+=5*bell(u,24)*bell(v-17-.17*u+.005*u*u,6.6)
    z+=3.4*bell(x,14)*bell(h-163,11)
    # Nasal bridge, tip, nostrils and philtrum.
    f=h-95
    z+=nose*(13*bell(x,12)*bell(f-30,20)+8*bell(x,11)*bell(f-23,14)
             +20*bell(x,14)*bell(f-11,9)+7*bell(x,7)*bell(f-2,6))
    z+=.6*bell(x,10)*bell(f-30,9)+12*bell(x-17,7)*bell(f-7,7)
    z-=3*bell(x-12,5)*bell(f,3)+2.2*bell(x-26,4)*bell(f-7,7)
    z+=2.5*bell(x-5,3.6)*bell(f+10,7)
    # Keep the lip seam on the smile or frown in each portrait.
    smile=[.003,.003,0,.001,-.001,-.001,.002,-.006,.001][style]
    m=h-65-smile*min(x,45)**2
    z+=5.7*bell(x,31)*bell(m,17)
    z+=3.6*bell(x-9,15)*bell(m-4,3.6)+3.8*bell(x,19)*bell(m+5,4.3)
    z-=2.6*bell(x,25)*bell(m,1.6)+2*bell(x-39,6)*bell(m,5)
    return z-1.4*bell(x-(27+.42*(95-h)),4)*bell(h-77,15)

def jaw_height(a,level):
    return level+42*(1-cos(a))*(1-ease(level,12,203))

def face_profile(h):
    w,mid,front,back=sample(skull,h)
    w+=jaw*bell(h-52,32)-bell(h-89,21)-bell(h-158,16)
    w+=cheek*.65*bell(h-112,21)-4*bell(h-39,19)
    return w,mid,front,back

def face_point(a,h):
    w,mid,front,back=face_profile(h)
    q=cos(a)
    x=w*sin(a)
    z=mid+q*(front-mid if q>0 else mid-back)
    if q>0: z+=relief(abs(x),h)*ease(q,0,.45)
    return head_point(x,h,z)

# Unwrap the face and throat into one 3x3 sheet. Reserve most of each
# square for the portrait, compressing the covered nape and crown.
def skin_uv(index,a,row):
    t=abs(a)
    u=min(t,1)*.29+min(max(0,t-1),.65)*.205+max(0,t-1.65)*.041
    # Reserve a band above the covered crown. The face and neck keep
    # their exact UVs and texel density through the brow.
    if row<1: v=row*.19
    elif row<=181: v=.19+.67*(row-1)/196
    elif row<=221: v=.19+.67*180/196+.089*(row-181)/40
    else: v=.19+.67*180/196+.089+.0215*(row-221)/74
    return ((index%3+.5+math.copysign(u,a))/3,(index//3+.01+v)/3)

def neck_point(a,t):
    # Splay into the shoulder line and roll up behind the jaw. A pair of
    # shallow tendons runs from below the ears toward the collarbones.
    q=cos(a)
    bulge=bell(abs(a)-(.52+.82*t),.16)*sin(pi*t)
    radius=throat+flare*(1-t)**1.5+3.6*bulge
    d=nape+17*(1-t)**2+3*bulge+3*bell(a,.21)*bell(t-.66,.14)
    crest=23+lift+21*(1-q)+14*max(0,-q)
    y=-67+(crest+67)*t
    z=12+q*d+3*t
    if player or sailor or carpenter:
        # Continue the throat into the open shirt. Let the sides roll
        # behind the collar even when looking over the shoulder.
        z+=(24 if carpenter else 20)*ease(q,.35,.98)*(1-ease(t,.31,.96))
    return V((.001*radius*sin(a),1.5+.001*y,.001*z))


def face_and_neck():
    # Most loops are around the eyes, nose and lips. The covered back of
    # the head needs only a few columns. All rows share vertices at the jaw.
    half=[i*.05 for i in range(19)]+[.99,1.09,1.20,1.32,1.445,pi/2,
          1.72,1.88,2.05,2.22,2.4,2.59,2.78,2.96,pi]
    angles=[-a for a in reversed(half[1:])]+half[:-1]
    levels=[12,16,21,27,34,40,45,50,54,58,61,64,66,69,72,76,80,84,
            88,92,95,98,101,104,107,111,115,119,124,129,133,137,140,143,
            146,149,152,155,158,161,165,169,174,180,188,197,207,220,235,
            248,261,273,282,289,294]
    neck=[0,.2,.36,.5,.62,.72,.81,.89,.95,1]
    cols=[]
    for a in angles:
        q=cos(a)
        col=[(neck_point(a,t),ease(t,.17,1)) for t in neck]
        upper=[]
        for level in levels:
            h=jaw_height(a,level)
            upper.append((face_point(a,h),1))
        # A continuous underside curves in toward the throat, then out to
        # the mandibular rim. Keep this curve rigid with the lower jaw.
        start=col[-1][0]
        end=upper[0][0]
        # Tangent to the neck at the throat, tangent to the chin at the rim.
        low=start+Y*.008
        high=V((end.x*.90,end.y-.015,end.z-.012*q))
        for t in (.15,.34,.53,.72,.87):
            r=1-t
            p=start*(r**3)+low*(3*r*r*t)+high*(3*r*t*t)+end*(t**3)
            col.append((p,1))
        cols.append(col+upper)
    rows=[[v[0] for v in row] for row in zip(*cols)]
    def weight(i,j):
        turn=cols[j][i][1]
        if turn==0: return 'Chest'
        if turn==1: return 'Neck'
        return {'Chest':1-turn,'Neck':turn}
    # Rows below 1 run from the collar to the underside of the chin.
    bands=[.68*t for t in neck]+[.73,.79,.85,.91,.96]+[1+h for h in levels]
    def uv(i,j):
        a=angles[j] if j<len(angles) else pi
        u,v=skin_uv(style,a,bands[i])
        return ((2 if gunner else 4)+u,v)
    shell(rows,skin,uv=uv,blend=weight)

def pinna(s):
    # A raised helix and recessed bowl with a closed back extending into
    # the skull. Keep the earring centred on the lower lobe.
    n=24
    rows,uv=[],[]
    for r,offset in ((.05,-26),(.72,-16),(1,-4),(.92,1),(.78,5),(.64,0),
                     (.46,2),(.30,0),(.14,-1),(.04,-1)):
        row=[]
        for j in range(n):
            a=tau*j/n
            h=125+37*r*cos(a)
            w=r*sin(a)*(14+3*r*cos(a))
            x=s*(106+w+offset)
            z=42-1.04*w+offset-.17*(h-121)
            row.append(head_point(x,h,z))
            # The painted lobes are shorter on the short-haired crew.
            height=1.26 if doc or marine or carpenter or gunner else 1.65
            if gunner:
                # The exposed ears sit just inside the braids on the source.
                u=ear_x+(9 if s<0 else 0)+.84*w+.14*(h-125)
                uv.append(portrait(s*u,ear_y-1.03*(h-125)))
            else: uv.append(portrait(s*(ear_x+1.45*w),ear_y-height*(h-125)))
        rows.append(row)
    shell(rows,skin,uv=lambda i,j:uv[i*n+j%n])

def head():
    global scalp_end
    bone("Neck",(0,1.526,0),(0,1.741,.01),"Chest")
    face_and_neck()
    for s in (-1,1): pinna(s)
    scalp_end=len(points)
    first=len(points)
    hair_and_hat()
    for p in points[first:]:
        p.xyz=head_point(p.x*1000,(p.y-1.5)*1000,p.z*1000)

groom=set()

# Hair follows the scalp until a lock clears the ear or the jaw. The free
# lengths share a handful of joints, including the beads tied onto the braids.
def loose(first,name,anchor,end):
    global group
    if name not in joints:
        p=head_point(*anchor)
        bone(name,p,p-Y*.065,'Neck')
        group='Neck'
    for k in range(first,len(points)):
        t=ease(anchor[1]-(points[k].y-1.5)*1000,0,anchor[1]-end)
        if t>.001: weights[k]=name if t>.999 else {'Neck':1-t,name:t}

def side_locks(first,s,height=168,end=39):
    loose(first,'LockL' if s<0 else 'LockR',(s*106,height,-18),end)

def strand(track,colour,n=6,flat=.56,ref=Z):
    # Offset each lock along its own pigment strip. Denser sampling on
    # thicker locks keeps the grain about the same size across the crew.
    seed=len(points)*.751
    if n==3:
        track=list(rounded(track,False))
    elif len(track)<12:
        knots=[(i,*p) for i,p in enumerate(rounded(track,False))]
        steps=len(track)-(n<6)+(1 if n==6 and len(track)==6 else 0)
        track=[sample(knots,j*(len(knots)-1)/steps) for j in range(steps+1)]
    groom.update(range(len(points),len(points)+n*len(track)))
    width=max(p[3] for p in track)
    span=min(.85,(.019+width*13.7)*(1+.26*cos(seed*2.34)))
    left=.03+(.47+.46*sin(seed))*(1-span-.06)
    steps=len(track)-1
    def uv(i,j):
        t=i/steps
        u=left+span*(j/n+.024*sin(5*t+seed))
        return ((2 if gunner else 4)+(style%3+u)/3,(style//3+.941+.039*t)/3)
    shell(tube_rows(track,n,flat,ref,.067),colour,uv=uv)

def wisp(track,colour,outward,along,seed):
    # A fine split off the surface, tucked inside at the root and curling
    # free towards the end. It inherits the same skinning as its parent.
    first=len(track)-4
    spread=sin(seed*2.63)
    lift=.002+.002*cos(seed*3.5)
    fine=[]
    for j,(x,y,z,r) in enumerate(track[first:]):
        t=j/3
        p=V((x,y,z))
        p+=outward*(r*(.38+.66*sin(t*2.8))+lift*t)
        p+=along*(r*.47*spread+.005*t*sin(4*t+seed))
        p.y-=(.004+.004*spread)*t*t
        radius=(.00036,.00177,.00116,.00013)[j]*(1+.18*cos(seed*7))
        fine.append((*p,radius))
    strand(fine,colour,3,.85,None)

def feather(track,colour,s,i):
    # Part a shallow lock into a fine crest and a few uneven tips.
    seed=1.9*i+style*2.43+s
    root=[]
    crest=[]
    for k,(x,y,z,r) in enumerate(track):
        t=k/(len(track)-1)
        wave=sin(5*t+seed)
        drift=.0035*t*wave
        size=r*(.97+.06*cos(seed)-.28*t**3)
        root.append((x+drift,y+.003*t*cos(seed*3),z-.003*t*wave,size))
        crest.append((x+s*(.76*size+.006*wave*t),y-.007*sin(seed*4)*t,
                      z+.009*wave,size*(.128+.03*cos(i))))
    strand(root,colour,6,.73)
    strand(crest,colour,3,.78)
    if not carpenter:
        wisp(root,colour,V((s*cos(.22*i),0,-sin(.22*i))),Z,seed)

def beard(colour,length,fullness):
    # Overlapping layers flow inward under the jaw. Keep the lip opening
    # and the sideburn roots glued to the painted face.
    first=len(points)
    def path(a,t,ripple):
        f=abs(a)/1.35
        wave=sin(8*t+5*a)
        turn=a*(1-.21*t*t)+.072*wave*t
        root=43+51*f*f+5*sin(14*a)
        y=root-(root+length*(1-.84*f*f)+ripple)*t
        width=81+9*fullness+7*sin(pi*t)-14*t*t
        x=width*sin(turn)
        z=27+(104+13*fullness*sin(pi*t)+6*sin(2.2*t)-16*t*t)*cos(turn)
        z+=3*wave+4*(1-f)*sin(pi*t)-13*t**3
        if not gunner: z-=7*t
        return V((.001*x,1.5+.001*y,.001*z))
    for layer,count in enumerate((17,19,15) if gunner else (14,13,8)):
        for i in range(count):
            k=i+layer*count
            a=1.32*(2*i/(count-1)-1)+.024*sin(5.6*k)
            normal=V((sin(a),0,cos(a)))
            track=[]
            for j,r in enumerate((.11,.88,.98,.71,.32,.026)):
                t=(0,.19,.42,.68,.88,1)[j]
                curl=sin(3.8*k+4.2*t)
                p=path(a,t,7*sin(k*2.41)+3*sin(.74*k)-layer*4)
                if not gunner:
                    p.z-=.010*ease(t,.31,1)*cos(a)
                    p.y+=.005*ease(t,.28,1)
                p+=normal*((.009*layer-.004)*sin(pi*t)+.003*curl*t-.011*(1-t)**4)
                p.x+=.0048*t*curl+.004*t*t*sin(k*.77)
                size=(.016,.0068,.002)[layer]*(.87+.16*cos(k*5.1))*(1 if gunner else .82)
                track.append((*p,r*size*(1-.31*t*t)))
            strand(track,colour,(6,5,3)[layer],.78 if gunner else .69)
            if layer==1:
                wisp(track,colour,normal,V((cos(a),0,-sin(a))),k+style)
    loose(first,'Beard',(0,52,111),-length*.45)

def moustache(colour,spread,drop,bulk):
    for s in (-1,1):
        for i in range(5):
            t=i/4
            track=[]
            for k,r in enumerate((.42,1,.96,.8,.49,.04)):
                u=k/5
                x=3+spread*u*(.94+.06*cos(i)+.037*sin(i*7+s))
                curl=0 if gunner else 17*ease(u,.67,1)
                h=81-8*t-drop*u*u+2*sin(6*u+i)+curl-5*sin(u*pi)
                z=143+6*bulk*sin(pi*u)-.0068*x*x+4*sin(t*pi)+1.6*cos(i+5*u)
                if smith: z+=11*u
                h+=u*(2*sin(4*i+s)+2*t*cos(6*u+s))
                track.append((s*x*.001,1.5+h*.001,z*.001,.001*r*bulk*(6.7-4*t)))
            strand(track,colour,6,.86)
            wisp(track,colour,Z,Y,4*i+s)

def hairline(index,a):
    # One contour in scalp coordinates drives the root shading and the
    # first few millimetres of the swept hair, even at the temples.
    t=abs(a)
    peak=13 if index==4 else 8
    wave=2.1*sin(13*a+index)+1.5*sin(26*a+.32*index)
    return 215-peak*bell(a-.03,.143)-48*ease(t,.57,1.16)-94*ease(t,1.54,2.48)+wave

def scalp(a,h,offset):
    # Root positions on the same curved surface as the portrait. A negative
    # offset buries the first few millimetres beneath the skin.
    w,mid,front,back=face_profile(h)
    x=w*sin(a)
    z=mid+(front-mid if cos(a)>0 else mid-back)*cos(a)
    z+=relief(abs(x),h)*ease(cos(a),0,.45)
    return V((.001*(x+offset*sin(a)),1.5+.001*h,.001*(z+offset*cos(a))))

def temples(colour,s,long):
    for k in range(6):
        a=1.066+.041*k+.012*cos(3*k+s)
        tip=(116 if long else 125)+5*sin(k*4+s)+2*k
        path=[]
        for t,r in ((0,1),(.20,4),(.52,5.3),(.76,2.4),(1,.18)):
            h=183+(tip-183)*t
            az=s*(a+.028*sin(5*t+s)+.02*t)
            p=scalp(az,h,-.9-2.3*t+1.16*sin(k+2*t))
            path.append((*p,r*.001))
        strand(path,colour,5,.65,X)

def scalp_top(ray,lift):
    # Project the sweep onto the actual skull, including its changing
    # cross section. The ray starts inside the cranium and points out.
    ray=ray.normalized()
    low,high=0,175
    for _ in range(13):
        d=(low+high)*.5
        x,y,v=ray*d
        w,mid,front,back=face_profile(min(294,181+y))
        q=12+v-mid
        if y>113 or (x/w)**2+(q/(front-mid if q>=0 else mid-back))**2>1:
            high=d
        else: low=d
    return V((0,1.681,.012))+ray*((low+lift)*.001)

def crown(colour):
    # Keep the first rings under the short roots. Roll back around the
    # cranium on a continuous arc without a corner just above the brow.
    for i in range(-10,11):
        a=i*.125
        side=sin(a)**2
        high=hairline(style,a)+3.2+1.9*cos(i*7.62)
        wave=sin(i*4.53)
        outward=V((sin(a),0,cos(a)))
        tangent=V((cos(a),0,-sin(a)))
        line=[]
        for k,(dh,r,d) in enumerate(((-2,.42,-2),(6,3.6,-1.6),(16,7.6,-1))):
            az=a+.024*k+.018*sin(4*i-.85*k)
            p=scalp(az,high+dh,d)
            line.append((*p,r*.001))
        x,y,z=(p-V((0,1.681,.012)))*1000
        start=math.atan2(y,z)
        radius=math.hypot(y,z)
        for k,theta in enumerate((.112,.255,.44,.68,.98,1.30,1.64,1.98,2.34,2.7,3.05,3.35)):
            f=theta/3.35
            ang=start+theta
            cross=x+(16+6*wave)*sin(1.8*theta)*(1-side)-x*.15*f*f
            # On the sides the hair turns behind the ear much sooner.
            sweep=V((cross,radius*sin(ang)*(1-side*.43*ease(theta,0,1)),
                     radius*cos(ang)-side*(37+12*wave)*sin(theta*.87)))
            lift=-1.1+4.2*ease(theta,0,1.3)+2.5*wave*sin(2*theta)
            r=(10,12,14,16,17,17,18,18,17,16,13,4)[k]
            line.append((*scalp_top(sweep,lift),r*.001))
        strand(line,colour,6,lambda k:.27+.26*ease(k,2,7),outward)
        # Fine, staggered wisps emerge from under the scalp before the
        # thicker sections. Both ends bury into the parent surface.
        for j in (-1,1):
            edge=[]
            for k,(xx,y,zz,r) in enumerate(line[:7]):
                lift=(0,.0014,.0026,.0031,.0043,.004,.001)[k]
                p=V((xx,y,zz))+outward*lift
                p+=tangent*(j*.0036+.0024*sin(.85*k+i*3+j))
                p.y+=.0025*cos(2*i+j)*max(0,1-k/4)
                edge.append((*p,(.00014,.00078,.00165,.002,.0018,.00125,.00014)[k]))
            if j==1 and i%3:
                for k,(xx,y,zz,r) in enumerate(line[7:11]):
                    p=V((xx,y,zz))
                    p+=(p-V((0,1.681,.012))).normalized()*r*(.54+.065*wave)
                    p+=tangent*(.004*sin(k+i))
                    edge.append((*p,(.0017,.00165,.00122,.00012)[k]))
            strand(edge,colour,3,.74,None)

def sweep_ear(colour,s):
    # Curved bands over the ear pass underneath the hair at the back.
    # Their origin is on the temple, well in front of the hanging braids.
    for j in range(6):
        i=j*1.4
        a=.81+i*.059
        h=hairline(style,s*a)
        track=[]
        for k,(d,r) in enumerate(((-3,.3),(-1,3),(2,7),(6,10),(8,12),(6,11),(3,7),(-3,.5))):
            t=k/7
            az=s*(a+(2.38-a)*t+.027*sin(7*t+i))
            height=h+9+(170-6*i-h)*t+(45-4*i)*sin(t*pi)+3*cos(5*t+i)
            p=scalp(az,height,d)
            track.append((*p,r*.001))
        strand(track,colour,5,.52,X)

def hair_and_hat():
    if patrol: return patrol_hair()
    if marine: return marine_cap()
    if not gunner: return headgear()
    beard(hair,33,1)
    moustache(hair,68,27,1.35)
    oval((0,1.699,-.031),(.102,.083,.103),hair,12,6)
    oval((0,1.626,-.057),(.106,.104,.076),hair,12,6)
    crown(hair)
    for s in (-1,1):
        temples(hair,s,True)
        sweep_ear(hair,s)
        first=len(points)
        for i in range(3):
            # Loose braids gather at the nape. Keep their upper lengths
            # flush with the back of the head before they clear the neck.
            def centre(t):
                a=.16+.46*i+.064*sin(t*4+i+s*.6)
                settle=ease(t,0,.38)
                radius=.084+.031*settle+.013*t+.003*sin(i+5*t)
                f=t*t
                return V((s*radius*cos(a),1.713-(.186+.010*sin(i*7+s))*t+.007*cos(i*4+s),
                         -.027-.113*sin(a)+.008*(1-settle)+(.052-.019*i)*f))
            for plait in range(3):
                track=[]
                for j in range(17):
                    t=j/16
                    phase=t*12.3+plait*tau/3+.39*i
                    p=centre(t)+V((.0095*cos(phase),.003*sin(phase*2),.0095*sin(phase)))
                    track.append((*p,(.012-.004*t)*(.44+.56*ease(t,0,.18))))
                strand(track,hair,5,.95)
            p=centre(.89)
            q=centre(.98)
            trim(p,q,.017,brass if (i+s)%3 else red,12)
            trim(centre(.81),centre(.86),.018,red if i%2==0 else brass,12)
            for k in range(4):
                off=X*(.005*(k-1.5))+Z*(.004*sin(k*2))
                tail=[(*(p+off),.008),(*(q+off),.009),(*(q+off*1.6-Y*.018),.007),
                      (*(q+off*2-Y*(.042+.011*sin(i*k+s))+X*.009*s),.00025)]
                strand(tail,hair,4)
                if k%2: wisp(tail,hair,Z,X,k*6+i+s)
        side_locks(first,s)

def arms(s,side):
    sh=V((s*width,1.418,0))
    e=V((s*(width+.092),1.162,.005))
    w=e+V((.006*s,-.237,.092))
    if service:
        e.y-=.048
        w=e+V((.006*s,-.282,.084))
    # Patrol sleeves already have a longer cut. Distribute the additional
    # reach above and below the elbow and account for each shoulder height.
    add=(.036 if service else .106)+.48*rise
    e.y-=add*.52
    w.y-=add
    bone("Arm"+side,sh,e,"Chest")
    if marine or captain: return coat_sleeve(s,side,sh,e,w)
    scale=1 if gunner else .92 if artillery else .90 if smith else .81 if carpenter else .752
    cloth=blue if smith or carpenter else green if doc else linen
    def sleeve(t,r):
        # Leave room for the gunner's elbow below the roll. Ease the
        # shortened sleeve into the original seam above the biceps.
        if artillery: t=min(t,.927)-.106*ease(t,.32,.72)
        return (*sh.lerp(e,t),r*scale)
    upper_sleeve(s,sh,e,[sleeve(t,r) for t,r in rounded([
        (.31,.12),(.48,.117),(.58,.108),(.625,.12),(.708,.114),
        (.74,.111),(.835,.11),(.903,.097),(1,.076)])],cloth,28)
    if gunner and s<0:
        tube([sleeve(t,r) for t,r in [(.32,.121),(.339,.126),(.409,.124),
              (.49,.122),(.526,.117)]],red,28,ref=Z,detail=.018)
    tube([sleeve(t,r) for t,r in [(.69,.109),(.728,.121),(.77,.12),
          (.815,.123),(.866,.12),(.91,.111),(.914,.091)]],cloth,28,ref=Z,detail=.036)
    if artillery:
        # The exposed upper arm starts under the rolled linen. Round its
        # end about the joint, where it meets the rotating forearm.
        # Rigid skin weights also keep the linen wrinkle shape off the skin.
        tube([(*sh.lerp(e,t),r) for t,r in [(.705,.078),(.79,.079),(.86,.077),
              (.94,.075),(1,.074),(1.07,.07),(1.132,.06),(1.185,.044),
              (1.217,.025),(1.23,.004)]],skin,24,.97,Z,.012,
             lambda i,j: {"Arm"+side:1})
    bone("Fore"+side,e,w,"Arm"+side)
    def fore(t,r): return (*e.lerp(w,t),r*(scale+max(0,.92-scale)*ease(t,.32,.66)))
    # Round the exposed elbow about the pivot. A flat end under a short
    # sleeve becomes visible as a sharp ledge when the forearm folds up.
    radius=.084*scale
    joint=[(*e.lerp(w,-radius*cos(a)/(w-e).length),radius*sin(a))
           for a in (.06,.32,.61,.89,1.16,1.38,pi/2)]
    forearm=joint+[fore(t,r) for t,r in rounded([(.082,.088),(.15,.09),
        (.28,.086),(.42,.078),(.57,.066),(.7,.057),(.81,.051),(.96,.045),(1.055,.039)],refine=False)]
    tube(forearm,cloth if player or doc else skin,24,.96,Z,.012)
    if patrol:
        # The support wrist rolls nearly half a turn between the rammer and
        # a kneeling shot. Keep its volume at the pivot throughout that twist.
        oval(w,(.038,.038,.04),skin,20,10)
    if player or doc:
        tube([fore(t,r) for t,r in [(.52,.074),(.61,.076),(.69,.07),(.8,.07),(.908,.061)]],
             calf if player else green,24,ref=Z)
        for t in [.56,.86]:
            tube([fore(t,.074 if t<.6 else .068),fore(t+.018,.074 if t<.6 else .068)],hide,24,ref=Z)
        for t in [.62,.786]:
            oval(e.lerp(w,t)+V((s*.049,.016,.045)),(.011,)*3,brass,9,5)
        tube([fore(.899,.058),fore(.974,.056)],pleats,24,ref=Z)
    elif sailor or gunner:
        tube([fore(t,r) for t,r in [(.646,.061),(.67,.066),(.73,.064),(.79,.059),
         (.85,.057),(.91,.053),(.926,.048)]],boot,24,ref=Z)
        for t,r in [(.68,.066),(.87,.057)]:
            tube([fore(t,r),fore(t+.022,r+.001),fore(t+.033,r)],hide,24,ref=Z)
        for a in [0,.97,-.97]:
            p=e.lerp(w,.795)+V((.059*sin(a),.02*cos(a),.056*cos(a)))
            oval(p,(.006,.006,.005),brass,8,5)
    bone("Hand"+side,w,w-Y*.124,"Fore"+side)
    hand(w,s,side)

def hand(w,s,side):
    # Local axes: across the palm toward the thumb pad, down the hand, along the pole.
    # In the final grip each knuckle follows its own radius about (56,92) mm.
    def P(x,d,z): return w+V((-s*x,-d,z))*.001
    # At the cuff the oval follows the forearm direction, but rolls with
    # the thumb. Only the remaining wrist bend is blended across the heel.
    bone("Roll"+side,w,w-Y*.085,"Fore"+side)
    global group
    group="Hand"+side
    def skin_uv(x,y): return x/1024,1-y/1536
    hand_start=len(points)
    sleeves.append((side,sleeve_start,hand_start))
    rows=[]
    palm_uv=[]
    for d,x,rx,rz,z in [(-26,0,32,37,0),(-10,0,32,39,1),(5,0,32,42,3),(18,0,30,46,6),
                         (32,0,28,48,9),(47,1,25,51,12),(59,2,23,53,13),
                         (68,5,21,53,13),(74,7,19,52,13),(80,10,16,50,13),
                         (84,12,14,49,13),(90,16,10,46,13),(93,17,8,42,13)]:
        row=[]
        uvs=[]
        for j in range(48):
            a=tau*j/48
            u=x+rx*cos(a)
            b=z+rz*sin(a)
            if cos(a)<0:
                # Four low extensor ridges run into a staggered knuckle arch.
                arch=78-.006*(b-19)**2
                knuckle=exp(-((d-arch)/13)**2)
                u-=(.95*ease(d,0,32)+3.4*knuckle)*cos(tau*(b-.5)/25)
                u+=.003*(b-z)**2
            else:
                u+=cos(a)*(5*exp(-((b-36)/21)**2-((d-39)/22)**2)
                         -4*exp(-((b-5)/24)**2-((d-48)/22)**2))
            if u>0 and d>58: u=min(u,56-sqrt(max(0,(26/hand_size)**2-(d-92)**2)))
            row.append(P(u,d,b))
            uvs.append(skin_uv(404-.51*d+(199+min(1,(d+12)/65)*117)*sin(a),209+6.74*d))
        rows.append(row)
        palm_uv.append(uvs)
    def wrist(i,j):
        if i>3: return group
        flex=[1,.81,.39,.09][i]
        return {"Roll"+side:flex,"Hand"+side:1-flex}
    shell(rows,skin,uv=lambda i,j:palm_uv[i][j%48],blend=wrist)
    # Save the same ring layout in each hand pose, including nails and knuckle pads.
    start=len(points)
    face0=len(faces)
    # Coordinates on the service musket, in mm. +X is the lock side, +Y is up,
    # +Z runs towards the muzzle. Centre the support pose on its sliding grip.
    # Invert the same wrist rotations and crew scale used by PirateModel.
    def stock_pose(port=False):
        turn=Matrix.Rotation
        if s<0: axes=turn(math.radians(42),3,'Y') @ turn(math.radians(-37 if port else -66),3,'Z')
        else:
            axes=turn(math.radians(32),3,'X') @ turn(math.radians(114 if port else 124),3,'Z')
            if port: axes=turn(math.radians(15),3,'Y') @ axes
        def local(x,y,z):
            # The gun stays full size. Author the contact points in its
            # coordinates, then undo the hand and crew scales.
            v=axes.transposed() @ V((x,y-(16 if s>0 else 0),z))/(.93*hand_size)
            return P(56+s*v.x,92-v.y,13+v.z)
        return local
    stock=stock_pose() if service else None

    def cup(port=False):
        # Loft across the heel into the four knuckles. Keep the first ring
        # inside the wrist so the forearm can twist independently.
        if s<0:
            # Z, X, Y, depth, breadth. Taper below the lock plate.
            profile=[(-89,75,-15,12,13),(-80,73,-12,27,28),(-69,69,-10,32,36),
                     (-57,63,-9,33,40),(-44,56,-9,32,42),(-30,52,-7,30,41),
                     (-16,49,-6,28,40),(-1,47,-4,26,38),(12,46,-2,24,34),
                     (23,45,-4,20,26),(33,43,-9,16,18),(42,42,-15,7,9)]
            if port:
                # With the barrel raised, the heel comes in above the wrist
                # of the stock. Keep the knuckles wrapped around the wood.
                profile=[(-90,67,46,15,15),(-81,64,41,31,32),(-70,60,33,37,39),
                         (-58,56,22,35,42),(-45,53,13,32,45),(-32,51,5,30,47),
                         (-18,49,-2,28,44),(-3,47,-5,26,38),(10,46,-6,24,34),
                         (22,43,-7,21,28),(32,41,-10,16,21),(41,40,-12,8,13)]
        else:
            # X, Y, Z, depth, breadth. Seat the palm against the ramrod,
            # sloping away on either side of the narrow underside.
            profile=[(-55,-55,-64,14,15),(-46,-52,-56,29,30),(-38,-46,-41,32,38),
                     (-32,-36,-27,34,44),(-26,-30,-15,32,48),(-20,-26,-7,29,50),
                     (-13,-23,-3,26,51),(-6,-22,0,24,51),(1,-22,2,23,50),
                     (8,-21,4,21,49),(15,-19,5,17,45),(21,-16,6,10,40)]
            if port:
                # Roll the heel around the end of the forearm, keeping the
                # thumb and fingertips on the same points of the fore-end.
                profile=[(-92,-50,-48,14,15),(-83,-50,-43,34,34),(-71,-47,-38,39,41),
                         (-58,-43,-31,38,45),(-44,-36,-20,36,48),(-30,-30,-11,32,50),
                         (-17,-25,-5,28,51),(-7,-22,0,24,51),(1,-22,2,23,50),
                         (8,-21,4,21,49),(15,-19,5,17,45),(21,-16,6,10,40)]
        # Match the additional wrist ring in the open hand without moving
        # any of the fitted contact points farther along the stock.
        profile.insert(1,tuple((a+b)*.5 for a,b in zip(profile[0],profile[1])))
        target=[]
        for i,(c,h,k,depth,breadth) in enumerate(profile):
            # Bring the heel of the hand back inside the cuff. Retain the
            # stock-side surface under the thumb and trigger finger.
            breadth*=hand_size
            if i<4:
                c*=hand_size+(1-hand_size)*ease(i,0,4)
            for j in range(48):
                a=tau*j/48
                # Round the back, flatten the inside under compression.
                u=math.copysign(abs(cos(a))**.82,cos(a))
                f=math.copysign(abs(sin(a))**.85,sin(a))
                if s<0:
                    y=k+f*breadth
                    x=h-depth*u-5*max(0,-f)**2
                    z=c+3*f
                    if u>0: x=max(x,22+.05*(z+6))
                else:
                    x=c+f*4
                    y=h+depth*u
                    z=k+breadth*f
                    if u>0: y=min(y,1+.06*abs(x))
                target.append(stock(x,y,z))
        return target

    def finger_path(key,f):
        if key=='Support':
            # Stagger the four pads against the oval fore-end. The index
            # points a little forward. Leave the sight line free.
            return [
                [(3,-23,-34),(17,-16,-36),(26,-4,-37),(28.5,9,-38),
                 (28,20,-38),(26,28,-37),(24,33,-36)],
                [(6,-23,-11),(20,-15,-12),(29,-1,-13),(29,15,-13),
                 (28,29,-13),(25,40,-12),(20,46,-11)],
                [(9,-22,12),(23,-14,12),(31,1,12),(29,17,12),
                 (28.5,31,12),(24,44,13),(18,50,15)],
                [(11,-23,34),(23,-15,36),(30,-2,37),(29,13,39),
                 (27.7,26,41),(25,37,43),(21,43,45)]][f]
        if key=='Cock':
            # Thumb draws the cock back. The fingers fan out alongside the
            # lock plate, above the guard and clear of the moving steel.
            return [
                [(39,-38,-37),(32,-51,-32),(22,-59,-23),(13,-62,-13),(9,-61,-4)],
                [(42,-31,-14),(37,-46,-7),(29,-55,4),(19,-56,18),(13,-53,28)],
                [(44,-24,8),(44,-36,23),(39,-43,41),(30,-43,57),(21,-39,67)],
                [(47,-15,30),(46,-16,48),(42,-18,66),(36,-20,82),(29,-22,95)]][f]
        if f<3:
            # Tuck the little, ring and middle fingers just behind the guard.
            return [
                [(37,-39,-38),(26,-47,-39),(10,-52,-40),(-6,-54,-40),
                 (-20,-46,-39),(-28,-35,-38),(-30,-25,-36)],
                [(39,-32,-15),(27,-40,-16),(9,-44,-17),(-9,-44.8,-17),
                 (-24,-36,-17),(-32,-20,-16),(-31,-6,-14)],
                [(42,-24,7),(31,-32,9),(13,-36,10),(-6,-36,10),
                 (-23,-30,10),(-33,-15,10),(-33,1,10)]][f]
        if key=='Port':
            # A relaxed index following the side of the stock, clear of the guard.
            return [(43,-13,27),(43,-12,42),(41,-11,58),(38,-10,74),
                    (36,-10,88),(33,-12,100),(29,-15,109)]
        if key=='Trigger':
            return [(47,-15,30),(46,-18,48),(43,-22,69),(31,-24,87),
                    (16,-25,96),(2,-25,94.5),(-8,-25,92)]
        # Index outside the bow as the weapon comes up or goes to the bayonet.
        return [(47,-15,30),(43,-15,47),(37,-13,64),(33,-12,80),
                (29,-11,96),(25,-10,109),(20,-10,118)]

    def follow(path,t):
        u=min(len(path)-1.0001,t*(len(path)-1))
        i=int(u)
        a,b,c,g=[V(path[min(len(path)-1,max(0,i+q))]) for q in (-1,0,1,2)]
        u-=i
        return (b*2+(c-a)*u+(2*a-5*b+4*c-g)*u*u+(3*(b-c)+g-a)*u*u*u)*.5

    def digits(key):
        on_stock=key in ('Trigger','Small','Support','Cock','Port')
        along=(stock(0,0,1)-stock(0,0,0)).normalized() if on_stock else Z
        for f in range(4):
            z=13+(f-1.5)*25
            px=[103,275,453,640][f]
            py=[1300,1476,1523,1430][f]
            def finger_uv(u,v):
                # Wrap the scan about each phalanx. Keep nails on the dorsal side.
                a=tau*u
                v=max(0,(v*19-4)/15)
                return skin_uv(px+cos(a)*[48,60,62,60][f],
                               643+(py-643)*v-max(0,sin(a)*s)*max(0,v-.75)*540)
            reach=[.80,.96,1.035,.94][f]
            scale=[.82,.935,.98,.955][f]
            track=[]
            if on_stock: path=finger_path(key,f)
            for j,(t,r) in enumerate([(0,15),(.105,15.4),(.19,14.3),(.305,13.2),(.41,12.6),
                    (.47,13.5),(.54,13.6),(.59,12.9),(.655,12),(.714,11.6),
                    (.762,12.2),(.81,11.6),(.91,11.4),(.97,9.5),(1,5),(1.006,1.8)]):
                h=t*reach
                fan=(f-1.5)*h
                if on_stock:
                    p=stock(*follow(path,t))
                    r*=.855+.17*max(0,1-2*t) if s<0 and f==3 else .96
                    track.append((*p,r*scale*.001))
                    continue
                if key in ('Rod','Paper'):
                    # Roll the fingertips farther in for the slender rod. The
                    # thicker paper sits high in a thumb and forefinger pinch.
                    paper=key=='Paper'
                    a=-.68+(3.78-.33*max(0,2-f) if paper else 4.42)*h
                    radius=(12.7 if paper else 5.7)/hand_size+scale*r
                    x,d=56-radius*cos(a),92+radius*sin(a)
                    zz=z+fan
                    x-=max(0,1-4*h)*20
                    d-=max(0,1-4*h)*6
                    if paper:
                        d+=max(0,2-f)*10*h
                        zz-=13*min(1,h*3)
                elif key in (100,'Handle'):
                    # Each pad folds around the same centre. The narrower
                    # handles let the tips return further toward the palm.
                    narrow=key=='Handle'
                    a=-.42+(3.93 if narrow else 3.08)*h
                    radius=(16.4 if narrow else 25.8)/hand_size+scale*r
                    x,d=56-radius*cos(a),92+radius*sin(a)
                    if narrow: x-=10*max(0,1-3*h)
                    zz=z+.8*fan
                elif key=='Shot':
                    a=.095+1.17*h
                    radius=84/hand_size+scale*r
                    x=56+55/hand_size-radius*cos(a)
                    d=92-27/hand_size+radius*sin(a)
                    zz=z+6*fan
                else:
                    # The proximal phalanx leads. Ease into the middle
                    # and end joints, with more resting curl at the pinky.
                    curl=(3-f)*.095
                    if key==30: angle=-.14+.045*(3-f)
                    elif key==65: angle=.35+curl*.7
                    else: angle=.18+curl
                    x,d=6,78-[10,3,0,4][f]
                    for joint,part in enumerate((.45,.30,.25)):
                        begin=(0,.45,.75)[joint]
                        length=min(part,max(0,t-begin))*reach*104
                        x+=length*sin(angle)
                        d+=length*cos(angle)
                        angle+=((.16,.105,0) if key==30 else
                                (.89,.58,0) if key==65 else (.54,.32,0))[joint]
                    zz=z+fan*(10 if key==30 else 2.5)
                if j<3: x-=max(0,8-j*4)
                track.append((*P(x,d,zz),r*scale*.001))
            # Extend each metacarpal under the palm. Round the knuckle where
            # it emerges, so no flat tube ends are exposed on a curled hand.
            p=V(track[0][:3])
            if on_stock:
                q=stock(-15,-25,-34+f*22) if s>0 else stock(
                    *[(53,-16,-39),(50,-13,-16),(48,-10,5),(50,-16,7)][f])
            else: q=P(2,46,z)
            track[:0]=[(*(q.lerp(p,t)),r*scale) for t,r in
                       [(0,.006),(.23,.012),(.53,.015),(.8,.016)]]
            # An extended finger runs almost parallel to the bore. Give its
            # cross sections a stable axis and turn the nail away from the lock.
            extended=key=='Port' and f==3
            tube(track,finger_uv,14,.92,stock(0,1,0)-stock(0,0,0) if extended else along)
            # Nail plate sits opposite the pad on the distal phalanx.
            a,b=V(track[-5][:3]),V(track[-2][:3])
            normal=along.cross(b-a).normalized()*s
            if extended: normal=(stock(1,0,.36)-stock(0,0,0)).normalized()
            size=(.81 if s<0 and f==3 else .94) if on_stock else 1
            tube([(*(a.lerp(b,t)+normal*h*scale*size),r*scale*size) for t,r,h in
                  [(.05,.003,.011),(.19,.0065,.0116),(.64,.0067,.0102),(.81,.005,.0085)]],
                 lambda u,v:skin_uv(456+33*cos(tau*u),1416+77*v),10,.21,normal)
        thumb={
            0:[(7,19,36),(20,32,48),(31,49,60),(38,68,67),(42,84,67),(43,94,64)],
            30:[(7,19,36),(21,27,50),(35,37,66),(45,46,84),(50,56,96),(52,61,102)],
            65:[(7,19,36),(24,24,46),(45,31,57),(64,39,65),(77,49,63),(81,55,61)],
            'Handle':[(7,19,36),(25,32,44),(45,47,49),(67,58,46),(81,71,37),(84,83,31)],
            'Shot':[(7,19,36),(24,21,48),(39,19,61),(56,15,73),(70,18,78),(80,19,82)],
            'Rod':[(7,19,36),(22,31,46),(42,45,52),(62,55,52),(69,77,45),(69,90,38)],
            'Paper':[(7,19,36),(21,34,48),(41,48,51),(60,60,47),(75,72,39),(81,82,32)],
            100:[(7,19,36),(26,30,45),(46,43,52),(68,52,47),(85,64,39),(91,75,34)]}[100 if on_stock else key]
        if on_stock:
            path=([(53,7,-24),(38,21,-12),(19,35,-2),(-2,39,2),
                   (-19,33,7),(-30,22,10)] if s<0 else
                  [(-32,-21,6),(-34,-4,22),(-34,12,35),(-30.6,23,49),
                   (-29,28,64),(-24,29,76)])
            if key=='Cock':
                path=[(53,7,-24),(44,19,-14),(30,30,-6),(18,36,3),(13,37,14),(11,35,25)]
            thumb=[stock(*p) for p in path]
            outward=V((-.63,.78,0)) if s<0 else V((-1,.23,0))
            nail=(stock(*outward)-stock(0,0,0)).normalized()
        else:
            thumb=[P(*p) for p in thumb]
            tangent=(thumb[-1]-thumb[-3]).normalized()
            outward=V((-s*.54,0,1))
            nail=(outward-tangent*tangent.dot(outward)).normalized()
        pad=[(*p,r) for p,r in zip(thumb,[.023,.022,.019,.016,.013,.007])]
        base=stock(-27,-35,-23) if on_stock and s>0 else stock(60,-6,-43) if on_stock else P(2,16,11)
        pad[:0]=[(*base,.009),(*base.lerp(thumb[0],.5),.019)]
        pad.append((*(thumb[-1]+(thumb[-1]-thumb[-2]).normalized()*.002),.003))
        tube(pad,lambda u,v:skin_uv(625+258*v+49*sin(tau*u),384+440*v),14,.91,nail)
        p,q=thumb[3],thumb[5]
        def nail_point(t):
            # Follow the curved last joint and sit flush with the nail bed.
            middle=thumb[4]
            if t<.5: return p.lerp(middle,2*t)+nail*(.016-.004*t)
            return middle.lerp(q,2*t-1)+nail*(.014-.014*(t-.5))
        tube([(*nail_point(t),r) for t,r in
              [(.22,.004),(.38,.008),(.67 if on_stock else .76,.007 if on_stock else .006),(.87,.003)]],
             lambda u,v:skin_uv(283+30*cos(tau*u),1374+66*v),8,.21,nail)
    for key,label in [(30,'Spread'),(65,'Curl'),(100,'Rammer'),('Handle','Handle'),('Shot','Shot'),(0,'Rest')]:
        digits(key)
        if key==0: break
        poses[label+side]=(start,points[start:])
        del points[start:],weights[start:],faces[face0:],coords[face0:]
    if service:
        # Absolute poses give Unity a correctly lit palm and fingertip normal
        # for each grip. Preserve the rammer shapes for the gunnery station.
        end=len(points)
        cut=len(faces)
        for key in (['Small','Trigger','Cock','Rod','Paper','Port'] if s<0 else ['Support','Cradle']):
            port=key in ('Port','Cradle')
            stock=stock_pose(port)
            digits('Support' if key=='Cradle' else key)
            assert len(points)-end==end-start
            if key in ('Rod','Paper'):
                poses[key]=(start,points[end:])
            else:
                palm=cup(port)
                assert len(palm)==start-hand_start
                poses[key]=(hand_start,palm+points[end:])
            del points[end:],weights[end:],faces[cut:],coords[cut:]
    hand_vertices.update(range(hand_start,len(points)))
    # The carried shot stows when GunView draws the loading shot.
    if s<0 and doc:
        first=len(points)
        pivot=P(56,92,13)
        bottle(pivot-Y*.035)
        for i in range(first,len(points)):
            points[i]=pivot+Matrix.Rotation(pi/2,3,'X')@(points[i]-pivot)
        poses['FreeHands']=(first,[w.copy() for _ in points[first:]])
    if s<0 and captain:
        first=len(points)
        # Eyepiece toward the thumb, objective beyond the little finger.
        # Reverse about the grip centre (13 mm), keeping the barrel in the fist.
        for a,b,r,tile in [(-116,142,25,apron),(-126,-66,21,brass),(-131,-120,23,gold),
                           (78,155,29,hide),(143,166,33,brass),(164,169,31,gold),
                           (169,170,25,teal),(-78,-70,28,gold),(59,68,28,brass),(99,104,31,gold)]:
            trim(P(56,92,26-b),P(56,92,26-a),r/1000,tile)
        poses['FreeHands']=(first,[w.copy() for _ in points[first:]])
    if s<0 and carpenter:
        first=len(points)
        # Porcelain bowl pinched at its foot, blue underglaze and a tea surface.
        # Its local Z points up when the watch hand is in the carrying pose.
        def pot(track,tile):
            tube([(*P(56,92,z),r*.001) for z,r in track],tile,28,ref=X)
        pot([(-47,26),(-43,28),(36,26),(58,28),(72,48),(84,63),(110,74),(131,78),(134,76)],pleats)
        pot([(126,78),(132,78)],navy)
        pot([(87,65),(91,68)],navy)
        pot([(134,74),(135,73)],apron)
        for i in range(14):
            a=tau*i/14
            p=P(56,92,107)+V((cos(a),sin(a),0))*.072
            oval(p,(.006,.006,.009),blue,7,4)
        poses['FreeHands']=(first,[w.copy() for _ in points[first:]])
    if s<0 and (gunner or artillery):
        first=len(points)
        centre=P(111,65,13)
        oval(centre,(.083,)*3,iron,24,16)
        poses['FreeHands']=(first,[w.copy() for _ in points[first:]])

def ease(x,low,high):
    f=min(1,max(0,(x-low)/(high-low)))
    return f*f*(3-2*f)

def garment_weights():
    # Apply after height fitting so a seam, the lining, piping and the brass
    # stitched onto it all sample the same field, including duplicate UV edges.
    coat=doc or marine or captain
    leather=smith or carpenter
    for s,side in [(-1,'L'),(1,'R')]:
        x=s*(.141 if smith else .126)
        if coat or leather or (s>0 and (gunner or sailor)):
            pivot=(x,.858,.063) if coat else (x,.891,.212 if smith else .176) if leather else (.194,.874,.169)
            bone("Hem"+side,pivot,V(pivot)-Y*.2,"Hips")
        if coat:
            bone("Vent"+side,(x,.83,-.08),(x,.63,-.08),"Hips")

    if leather:
        # The loop follows the leather skirt. Let the tool respond to its
        # acceleration around the loop without moving the hanging strap.
        p=V((.24,.9,.149) if smith else (.17,.9,.19))
        bone('Gear',p,p-Y*.11,'HemR')

    def fit(a,b,f):
        if f<=.001: return a
        if f>=.999: return b
        return {a:1-f,b:f}

    for i in range(waist_start,waist_end):
        p=points[i]
        side='L' if p.x<0 else 'R'
        part=sections.get(i)
        if part=='sash':
            weights[i]=fit('Hips','HemR',ease(.89-p.y,0,.105))
            continue
        if part=='mallet':
            weights[i]='Gear'
            continue
        # The belt stays on the pelvis. Compress the cloth above it on a
        # forward bend. Keep long diagonals such as the crossbelt continuous.
        if part=='sling':
            weights[i]=fit('Hips','Chest',ease(p.y,.837,1.21))
            continue
        weights[i]=fit('Hips','Chest',ease(p.y,.921,1.155))
        if p.y>.88: continue
        if part=='apron':
            # A continuous leather panel. Share the pull of both legs at
            # centre front, leaving the square and belt in the firm bib.
            lift=ease(.912-p.y,0,.139)
            across=ease(p.x,-.153,.153)
            weights[i]={'Hips':1-lift,'HemL':lift*(1-across),'HemR':lift*across}
        elif part=='skirt':
            lift=ease(.898-p.y,0,.159)
            front=ease(p.z,-.061,.129)
            # Let the two halves of the back part gently at the centre vent.
            weights[i]={'Hips':1-lift,'Hem'+side:lift*front,'Vent'+side:lift*(1-front)}
        elif not coat and not leather:
            # The short waistcoat just rides up on the top of each thigh.
            weights[i]=fit('Hips','Leg'+side,.38*ease(.89-p.y,0,.147))

    # Avoid a hard hinge across the seat and the kneecap. Never pull the
    # shoe or its buckle along with the breeches.
    for i in range(waist_start):
        p=points[i]
        g=weights[i]
        if g.startswith('Leg'):
            if p.y>.665:
                weights[i]=fit(g,'Hips',.83*ease(p.y,.665,.854))
            elif p.y<.511:
                weights[i]=fit(g,'Shin'+g[-1],.79*ease(.511-p.y,0,.104))
        elif g.startswith('Shin') and p.y>.39:
            weights[i]=fit(g,'Leg'+g[-1],.52*ease(p.y,.39,.473))

    # Bend wrinkles across the front of the sleeve. The shoulder cap blends
    # into the body while the rolled band or turned cuff keeps its width.
    for side,start,end in sleeves:
        def joint(name):
            x,z,y=joints[name+side][0]
            return V((x,y,-z))
        sh,e,w=joint('Arm'),joint('Fore'),joint('Hand')
        axis=(e-sh).normalized()
        fore=(w-e).normalized()
        targets=[]
        for i in range(start,end):
            p=points[i]
            g=weights[i]
            offset=V()
            if g=='Arm'+side:
                h=(p-sh).dot(axis)
                radial=p-sh-h*axis
                # A shaped sleeve head sits on the shoulder line. Gather the
                # underside close to the seam as the arm reaches forward.
                # Lock the seam under the vest, then hand the outer sleeve
                # over to the arm sooner than the fabric under the armpit.
                reach=abs(p.x)-abs(sh.x)
                anchor=1-ease(h+.41*reach,-.036,.156)
                if anchor>0:
                    weights[i]=fit(g,'Chest',anchor)
                if h>=(e-sh).length-.062 and (marine or captain):
                    weights[i]=fit(g,'Fore'+side,.77*ease(h-(e-sh).length,-.062,.062))
                if radial.length>.01:
                    # On the inner elbow the short folds stack up toward the
                    # cuff. Keep the outside of the elbow under tension.
                    inward=.42+.58*max(0,radial.normalized().z)
                    crest=.008*sin(79*h+17*radial.x)+.004*sin(45*h-24*radial.z)
                    offset=radial.normalized()*crest*inward*ease(h,.03,.117)
                    offset-=axis*.011*inward*ease(h,.048,.148)
            elif g=='Fore'+side and (marine or captain):
                h=(p-e).dot(fore)
                radial=p-e-fore*h
                if h<.083:
                    weights[i]=fit('Arm'+side,g,ease(h,-.064,.083))
                    if radial.length>.01:
                        offset=radial.normalized()*(.006*sin(94*h+16*radial.x)*ease(.09-h,0,.066))
            targets.append(p+offset)
        poses['Sleeve'+side]=(start,targets)

    for i,(a,b,t) in trim_weights.items(): weights[i]=fit(a,b,t)
    for i,g in enumerate(weights):
        if isinstance(g,dict):
            weights[i]={key:value for key,value in g.items() if value>1e-6}
            assert len(weights[i])<=4 and abs(sum(weights[i].values())-1)<1e-5

def fit_build(frame,depth_scale,head_width,head_height):
    # Resize in modelling space before baking normals and contact colours.
    # The shoulder, cuffs, hand poses and grip origins travel together.
    pivot=joints['Neck'][0][2]
    neck=1+(head_width-1)*.28
    def head_fit(p,w=1):
        side=neck+(head_width-neck)*w
        return V((p.x*side,p.y+(p.y-pivot)*(head_height-1)*w,p.z*side))
    def trunk(p):
        return V((p.x*frame,p.y,p.z*depth_scale))
    # The buckle corners and circular bezels keep their own aspect ratio.
    # Take the centre from the finished geometry, after body height fitting.
    rigid_parts={}
    for start,stop,hanging in fittings:
        if not waist_start<=start<waist_end: continue
        part=points[start:stop]
        centre=sum(part,V((0,0,0)))/len(part)
        if hanging: centre.y=max(p.y for p in part)
        anchor=trunk(centre)
        for i in range(start,stop):
            rigid_parts[i]=anchor+(points[i]-centre)*.95

    arm_origin={}
    for side in ('L','R'):
        def loc(j):
            x,z,y=joints[j+side][0]
            return V((x,y,-z))
        arm_origin[side]=[loc(j) for j in ('Arm','Fore','Hand')]
    def limb(p,side,hand=False,prop=False):
        sh,e,w=arm_origin[side]
        shift=sh.x*(frame-1)
        if hand:
            # The stowed object stays full size. Move its socket with the palm.
            if prop:
                return p+X*shift+V((math.copysign(.056,-w.x),-.092,.013))*(hand_size-1)
            return w+(p-w)*hand_size+X*shift
        # Ease out the change in sleeve girth before reaching the palm.
        t=ease(p.y,w.y+.025,e.y+.03)
        centre=e.lerp(sh,(p.y-e.y)/(sh.y-e.y)) if p.y>e.y else w.lerp(e,(p.y-w.y)/(e.y-w.y))
        p=V((p.x+(p.x-centre.x)*(frame-1)*t,
             p.y,p.z+(p.z-centre.z)*(depth_scale-1)*t))
        # Ease the cuffs and fastenings down to the smaller wrist as a unit.
        axis=w-e
        u=(p-e).dot(axis)/axis.length_squared
        radial=p-(e+axis*u)
        return p+X*shift+radial*((hand_size-1)*ease(u,.42,.98))
    hip=abs(joints['LegR'][0][0])
    ankle=abs(joints['ShinR'][0][0])
    def leg(p):
        # Narrow the stance while retaining the knee and sole profile.
        t=ease(p.y,.34,.745)
        foot=p.x+math.copysign(hip,p.x)*(frame-1)
        dx=p.x-math.copysign(ankle,p.x)
        # Keep the sole planted and blend the smaller shoe into the calf.
        fade=1-ease(p.y,.13,.25) if service else 1-.48*ease(p.y,.15,.32)-.52*ease(p.y,.4,.46)
        foot+=dx*(boot_width-1)*fade
        z=p.z*(1+(boot_length-1)*fade+(depth_scale-1)*t)
        y=p.y*(1+.62*(boot_length-1)*(1-ease(p.y,.084,.18)))
        return V((foot+(p.x*frame-foot)*t,y,z))
    def vertex(i,p):
        if i<waist_start: return leg(p)
        if i in rigid_parts: return rigid_parts[i]
        if i<waist_end: return trunk(p)
        if i<sleeves[0][1]:
            # Meet the old collar at the base. Hair and headwear remain
            # in the same coordinate system as the jaw, even below the ears.
            w=ease(p.y-pivot,-.085,.012) if i<scalp_end else 1
            return head_fit(p,w)
        side,_,end=sleeves[0 if i<sleeves[1][1] else 1]
        return limb(p,side,i>=end,i>=end and i not in hand_vertices)
    for i,p in enumerate(points): points[i]=vertex(i,p)
    for name,(start,shape) in poses.items():
        poses[name]=(start,[vertex(start+i,p) for i,p in enumerate(shape)])
    def transform(name,parent,b):
        x,z,y=b
        p=V((x,y,-z))
        if name=='Neck' or parent=='Neck': return world(head_fit(p))
        if name.startswith(('Arm','Fore','Hand','Roll')):
            return world(p+X*(arm_origin[name[-1]][0].x*(frame-1)))
        if name.startswith(('Leg','Shin','Shoe')):
            # Translate the entire chain to preserve the calibrated stride.
            return world(p+X*(math.copysign(hip,p.x)*(frame-1)))
        return world(trunk(p))
    for name,(a,b,parent) in joints.items():
        joints[name]=(transform(name,parent,a),transform(name,parent,b),parent)

def paint(name):
    material=bpy.data.materials.new(name)
    material.use_nodes=True
    tree=material.node_tree
    texture=tree.nodes.new('ShaderNodeTexImage')
    shader=tree.nodes.get('Principled BSDF')
    shader.inputs['Roughness'].default_value=.73
    tree.links.new(texture.outputs[0],shader.inputs['Base Color'])
    return material,texture

def bake_contacts(mesh):
    # Short-range contact shade on the clothing, baked once at export. Keep
    # the mobile fingers, face and hair free of fixed shadows from the pose.
    from mathutils.bvhtree import BVHTree
    tree=BVHTree.FromPolygons([v.co for v in mesh.vertices],[p.vertices[:] for p in mesh.polygons])
    samples=[]
    for j in range(24):
        r=sqrt((j+.5)/24)
        a=j*2.39996323
        samples.append((r*cos(a),r*sin(a),sqrt(1-r*r)))
    values=[]
    for v in mesh.vertices:
        if v.index in hand_vertices or v.index in groom or waist_end<=v.index<scalp_end:
            values.append(1.)
            continue
        n=v.normal
        u=n.orthogonal().normalized()
        b=n.cross(u)
        p=v.co+.0015*n
        blocked=0
        for x,y,z in samples:
            dist=tree.ray_cast(p,u*x+b*y+n*z,.062)[3]
            if dist is not None: blocked+=1-dist/.062
        values.append(max(.38,1-.89*blocked/len(samples)))
    # Neighbouring samples on the same surface share the contact falloff.
    neighbours=[[] for _ in values]
    for edge in mesh.edges:
        i,j=edge.vertices
        neighbours[i].append(values[j])
        neighbours[j].append(values[i])
    tint=mesh.color_attributes.new(name='Contact',type='BYTE_COLOR',domain='POINT')
    for i,adjacent in enumerate(neighbours):
        shade=.72*values[i]+.28*(sum(adjacent)/len(adjacent) if adjacent else values[i])
        tint.data[i].color=(shade,shade,shade,1)

def export():
    mesh=bpy.data.meshes.new(role)
    mesh.from_pydata([world(p) for p in points],[],faces)
    textures=[]
    maps=['GunnerHide','GunnerHands']
    if not gunner: maps.extend(['JackalWeave','MarineCloth' if marine else 'PatrolFaces' if patrol else 'JackalFaces'])
    maps.append('CrewSkin')
    for name in maps:
        material,texture=paint(name)
        mesh.materials.append(material)
        textures.append(texture)
    mesh.update()
    uv=mesh.uv_layers.new(name='GunnerHide')
    for poly,texcoords in zip(mesh.polygons,coords):
        poly.use_smooth=True
        tile=min(int(t[0]) for t in texcoords)
        poly.material_index=1 if poly.vertices[0] in hand_vertices else tile
        for j,(u,v) in zip(poly.loop_indices,texcoords):
            # Whole horizontal repeats mark the source map across FBX material reordering.
            base=poly.material_index
            uv.data[j].uv=(base+u-tile,v) if int(u)==tile else (base+.12+style*.25,.4)
    bm=bmesh.new()
    bm.from_mesh(mesh)
    bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
    bmesh.ops.triangulate(bm,faces=[f for f in bm.faces if len(f.verts)>4])
    for edge in bm.edges:
        if edge.verts[0].index not in groom and edge.calc_face_angle(0)>1.1:
            edge.smooth=False
    bm.to_mesh(mesh)
    bm.free()
    bake_contacts(mesh)
    assert all((v.co-V(world(p))).length < 1e-5 for v,p in zip(mesh.vertices,points))
    obj=bpy.data.objects.new(role,mesh)
    scene.collection.objects.link(obj)
    obj.shape_key_add(name="Basis")
    for name,(start,targets) in poses.items():
        key=obj.shape_key_add(name=name,from_mix=False)
        key.value=0
        for i,p in enumerate(targets): key.data[start+i].co=world(p)
    arm=bpy.data.armatures.new(role+" joints")
    rig=bpy.data.objects.new(role+" Rig",arm)
    scene.collection.objects.link(rig)
    bpy.context.view_layer.objects.active=rig
    bpy.ops.object.mode_set(mode='EDIT')
    for joint,(a,b,parent) in joints.items():
        bone=arm.edit_bones.new(joint)
        bone.head=a
        bone.tail=b
        if parent: bone.parent=arm.edit_bones[parent]
        group=obj.vertex_groups.new(name=joint)
        group.add([i for i,g in enumerate(weights) if g==joint],1,'REPLACE')
        for i,g in enumerate(weights):
            if isinstance(g,dict) and joint in g: group.add([i],g[joint],'REPLACE')
    bpy.ops.object.mode_set(mode='OBJECT')
    obj.modifiers.new("Pose",'ARMATURE').object=rig
    obj.parent=rig
    obj.select_set(True)
    rig.select_set(True)
    bpy.ops.export_scene.fbx(filepath=str(out/(role+'.fbx')),use_selection=True,axis_forward='-Z',
        axis_up='Y',apply_scale_options='FBX_SCALE_UNITS',use_mesh_modifiers=False,
        add_leaf_bones=False,bake_anim=False,path_mode='STRIP',colors_type='LINEAR')
    for key in obj.data.shape_keys.key_blocks[1:]: key.value=0
    for texture,material in zip(textures,mesh.materials):
        texture.image=bpy.data.images.load(str(out/(material.name+'.png')))
        texture.image.pack()
    bpy.ops.object.select_all(action='DESELECT')
    for screen in bpy.data.screens:
        for area in screen.areas:
            if area.type=='VIEW_3D':
                space=area.spaces.active
                space.shading.type='SOLID'
                space.shading.color_type='TEXTURE'
                space.overlay.show_overlays=False
                space.region_3d.view_distance=2.55
                space.region_3d.view_location=(0,0,.92)
                space.region_3d.view_rotation=(.7071,.7071,0,0)
                space.region_3d.view_perspective='ORTHO'
    print(role,len(mesh.vertices),'vertices',sum(len(f.vertices)-2 for f in mesh.polygons),
          'triangles',len(joints),'bones',len(poses),'shape keys')
    bpy.ops.wm.save_as_mainfile(filepath=str(studio/(role+'.blend')))

if baking:
    import runpy
    bake=runpy.run_path(str(root/'Tools/CrewSkin.py'))['bake']
    bake(out,names,fit_head,skin_uv,face_profile,jaw_height,sample,registration,hairline)
    sys.exit(0)

fit_head(style)
if marine or artillery: canvas=pleats
if captain: canvas=blue
if carpenter: canvas=duck
if sailor or smith: canvas=hide if sailor else canvas
body()
waist_end=len(points)
head()
for sign,side in ((-1,'L'),(1,'R')):
    sleeve_start=len(points)
    arms(sign,side)
if not gunner:
    # Vary the length of the torso while keeping the stance and palm axes intact.
    def shift(p):
        return min(1,max(0,(p[1]-.92)/.46))*rise
    for i,p in enumerate(points):
        if isinstance(weights[i],dict):
            # The whole arm follows the shoulder. Only the skirt and sling
            # interpolate the height change down to the fixed hips.
            p.y+=rise if any(k.startswith(('Fore','Roll')) for k in weights[i]) else shift(p)
            continue
        dy=shift(p) if weights[i] in ('Chest','Neck') else 0
        if weights[i] not in ('Hips','Chest','Neck','LegR','LegL','ShinR','ShinL','ShoeR','ShoeL'): dy=rise
        p.y+=dy
    for _,targets in poses.values():
        for p in targets: p.y+=rise
    for name,(a,b,parent) in joints.items():
        if name in ('Gear','Drape') and parent=='Hips': continue
        if name.startswith(('Arm','Fore','Hand','Roll','Neck','Chest','Lock','Beard','Brim','Drape','Gear')):
            joints[name]=((a[0],a[1],a[2]+(0 if name=='Chest' else rise)),(b[0],b[1],b[2]+rise),parent)
garment_weights()
# Chosen full-body proportions, applied to each role's individual build.
fit_build(frame=.88,depth_scale=.93,head_width=1.064,head_height=1.055)
export()
