"""Generate a detailed crew member. Pass -- Player, Sailor, Gunner, Shipwright, Physician, BritishRifleman, BritishGunner, Captain or BritishShipwright. Blender 5.3, metres, +Y up, +Z forward.
The 15 body joints and the 48 mm rammer are the animation contract. Hem and vent joints only carry clothing.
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
role=sys.argv[-1] if '--' in sys.argv else 'Gunner'
style=names.index(role)
player,sailor,smith,doc,gunner,marine,artillery,captain,carpenter=[role==name for name in names]
patrol=artillery or captain or carpenter
service=marine or patrol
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

def tube(track,tile,n=10,flat=1,ref=None,detail=0,blend=None):
    if tile in (hair,black,ginger,silver,chestnut,blond) and len(track)<12:
        smooth=[]
        for i in range(len(track)-1):
            a,b,c,d=[V(track[max(0,min(len(track)-1,k))]) for k in (i-1,i,i+1,i+2)]
            smooth.extend([b,b.lerp(c,.5)+(b+c-a-d)*.0625])
        track=smooth+[track[-1]]
    pts=[V(t[:3]) for t in track]
    axis=(pts[-1]-pts[0]).normalized()
    if axis.length<.01: axis=(pts[1]-pts[0]).normalized()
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
            row.append(p+radius*(u*sin(a)+flat*v*cos(a)))
        rows.append(row)
    shell(rows,tile,blend=blend)

def rod(p,q,r,tile,n=10):
    tube([(*p,r),(*q,r)],tile,n)

def trim(p,q,r,tile):
    a,b=V(p),V(q)
    d=(b-a)*.12
    tube([(*a,.93*r),(*(a+d),r),(*(b-d),r),(*b,.93*r)],tile,14)

def buckle(p,w,h,tilt=0,r=.005):
    mid=V(p)
    u=X*cos(tilt)+Y*sin(tilt)
    v=Y*cos(tilt)-X*sin(tilt)
    corners=[mid+u*a*w/2+v*b*h/2 for a,b in [(1,1),(-1,1),(-1,-1),(1,-1)]]
    for i,a in enumerate(corners):
        rod(a,corners[i-1],r,brass)
        oval(a,(r,r,r),brass,8,4)
    rod(mid+v*h*.51,mid-v*h*.16,.68*r,brass)

def boots_and_breeches(s,side):
    global group
    x=s*(.1534 if gunner else .145 if artillery else .141 if smith else .126)
    k=x+s*.041
    bone("Leg"+side,(x,.831,0),(k,.44,.023),"Hips")
    def crease(p,a):
        f=1+.024*cos(a*5+p.y*40)+.016*sin(8*a-10*p.y)
        return V((x+(k-x)*(.831-p.y)/.391+(p.x-x)*f,p.y+.009*sin(2*a+11*p.y),p.z*f))
    trouser=len(points)
    loft([(.399,.074,.082,.018),(.432,.083,.093,.023),(.45,.102,.111,.018),
          (.47,.109,.12,.016),(.482,.101,.11,.019),(.496,.112,.12,.016),
          (.519,.119,.122,.013),(.534,.109,.117,.01),(.582,.122,.131),
          (.682,.137,.144),(.793,.143,.156),(.86,.125,.131)],canvas,x,n=28,warp=crease)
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
        loft([(.103,.057,.059),(.157,.053,.056),(.228,.059,.066,-.005),
              (.289,.069,.081,-.007),(.34,.072,.083,.001),(.393,.067,.076,.018),
              (.459,.069,.08,.021)],stocking,k)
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
    loft([(.034,.093,.166,.055),(.052,.094,.165,.056),(.082,.09,.156,.052),
          (.098,.087,.139,.042),(.117,.081,.108,.019),(.152,.073,.081,.004)],boot,k,warp=toe)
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
    loft([(1.425,.113,.112),(1.494,.104,.102),(1.585,.09,.093)],skin,z=.015)
    # Diagonal bandolier wraps back across the shoulder. Raised edges and loops.
    strap=[(-.248,.918,.135),(-.212,.958,.181),(-.16,1.024,.227),
           (-.108,1.087,.24),(-.05,1.157,.238),(.003,1.224,.231),
           (.064,1.295,.214),(.119,1.361,.183),(.171,1.424,.142),
           (.206,1.476,.081),(.211,1.495,.006),(.197,1.465,-.099),
           (.149,1.397,-.151),(.061,1.289,-.209),(-.035,1.176,-.215),
           (-.147,1.047,-.199),(-.236,.927,-.13),(-.273,.889,-.02)]
    tube([(*p,.06) for p in strap],boot,14,.22,Z)
    for s in (-1,1):
        tube([(x+s*.039,y-s*.032,z+(.006 if z>0 else -.006),.0026)
              for x,y,z in strap],hide,6)
    buckle((.116,1.362,.205),.123,.077,-.68,.007)
    for i in range(3):
        p=V((-.13+i*.049,1.064+i*.061,.248))
        d=V((.78,-.625,.055))
        trim(p-d*.079,p+d*.079,.031,boot)
        for s in (-1,1):
            trim(p+d*s*.061,p+d*s*.086,.032,brass)
        trim(p-d*.014,p+d*.014,.033,hide)
        oval(p+Z*.033,(.006,.006,.003),brass)
    # Overlapping gathered sash with a knotted tail.
    def sash(p,a):
        p.y+=.013*sin(a+.9)+.008*sin(a*3+p.y*21)
        return p
    loft([(.805,.253,.194),(.819,.283,.219),(.853,.286,.226),
          (.88,.281,.221),(.89,.286,.221),(.917,.291,.226),
          (.947,.291,.222),(.963,.279,.212)],red,n=40,warp=sash)
    oval((.2,.892,.167),(.069,.064,.058),red,16)
    tail=len(points)
    tube([(.204,.875,.17,.042),(.216,.805,.186,.055),(.218,.746,.194,.052),
          (.206,.687,.196,.047),(.218,.624,.192,.04),(.206,.573,.187,.034)],red,12,.38,Z,detail=.13)
    tube([(.199,.884,.171,.038),(.166,.808,.201,.043),(.142,.75,.204,.028)],red,10,.4,Z)
    cloth_section(tail,'sash')
    # Brass-bound horn, strapped on below the sash.
    tube([(-.11,.804,.204,.012),(-.095,.781,.216,.022),(-.068,.76,.225,.03),
          (-.02,.745,.227,.041),(.034,.747,.218,.05),(.087,.772,.212,.057)],brass,18)
    trim((.067,.764,.213),(.09,.775,.21),.059,hide)
    trim((.086,.772,.21),(.097,.778,.209),.057,brass)
    rod((-.101,.789,.213),(-.121,.822,.206),.013,hide)

# The four new outfits share the gunner's skin, leather, metal and hand maps.
teal, moss, blue, green, felt, knit, apron, port, black, ginger, silver, chestnut, pleats, duck, gold, calf = range(8,24)

def rim(centre,rx,ry,thick,tile):
    x,y,z=centre
    tube([(x+rx*cos(tau*j/32),y+ry*sin(tau*j/32),z,thick) for j in range(33)],tile,7,ref=Z)

def panel(edge,tile,hem=None):
    # Width / height / front / camber for each horizontal seam.
    rows=[]
    for w,y,z,bow in edge:
        rows.append([V((w*i/12,y,z-bow*(i/12)**2-depth)) for depth in (0,.012)
                     for i in (range(-12,13) if not depth else range(12,-13,-1))])
    shell(rows,tile,uv=lambda i,j:tex(tile,min(j,49-j)/24,1-i/(len(rows)-1)))
    if hem is not None:
        for idx in (0,24): tube([(*row[idx],.004) for row in rows],hem,6)
        for row in [rows[0],rows[-1]]: tube([(*p,.004) for p in row[:25]],hem,6)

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
    oval((x,y,z+.009),(.005,)*3,brass)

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
    loft([(1.36,.097,.087),(1.455,.085,.092),(1.588,.078,.081)],skin,z=.019)
    if artillery:
        profile=[(.82,.282,.202),(.855,.279,.203),(.923,.271,.211),
                 (1.016,.282,.231),(1.107,.279,.222),(1.22,.278,.209),
                 (1.31,.291,.196),(1.391,.288,.174),(1.449,.266,.134),
                 (1.475,.23,.11),(1.497,.144,.104),(1.503,.095,.087)]
        def seam(p,a):
            p.y-=max(0,.96-p.y)*.41*exp(-((abs(a)-.38)/.42)**2)
            return p
        loft(profile,navy,n=64,warp=seam)
        for k in range(-18,19):
            a=k*tau/37
            line=[(*seam(V(((w+.004)*sin(a),max(y,.843),(d+.004)*cos(a))),a),.0016)
                  for y,w,d in profile[:-2]]
            tube(line,duck if k else calf,5)
        for y,z in [(.917,.214),(.98,.228),(1.047,.232),(1.114,.224),
                    (1.181,.216),(1.248,.207),(1.315,.197),(1.382,.179)]:
            oval((.018,y,z+.003),(.012,.012,.006),brass)
            rod((-.018,y,z+.004),(.011,y,z+.004),.0027,duck,6)
        loft([(1.424,.109,.105),(1.473,.122,.114),(1.49,.113,.103)],port,z=.014)
        oval((.016,1.418,.164),(.037,.032,.03),port)
        for s in (-1,1):
            tube([(.016,1.423,.166,.014),(.018+.023*s,1.383,.19,.025),
                  (.02+.034*s,1.328+.014*s,.211,.026),(.042+.046*s,1.27+.03*s,.226,.003)],port,12,.52,Z,.11)
    else:
        loft([(.79,.232,.162),(.908,.231,.154),(1.01,.221,.17),(1.088,.224,.174),
              (1.22,.227,.156),(1.37,.248,.16),(1.43,.237,.134),(1.475,.186,.112),
              (1.5,.091,.089)],blue,n=36)
        panel([(.005,1.343,.169,0),(.047,1.421,.152,.008),(.066,1.467,.133,.019),
               (.072,1.497,.103,.021)],skin)
        for s in (-1,1):
            tube([(s*.005,1.344,.167,.004),(s*.048,1.421,.143,.007),
                  (s*.072,1.469,.116,.01),(s*.08,1.492,.079,.008)],blue,9)
    for s in (-1,1):
        tube([(s*.106,1.493,.016,.019),(s*.091,1.473,.107,.038),
              (s*.126,1.403,.141 if artillery else .125,.006)],linen if artillery else blue,10,.4,Z)
    if artillery: return
    # Heavy leather apron with a riveted bib, curved skirt and tool pockets.
    for s in (-1,1):
        strap=[(s*.115,1.275,.167,.021),(s*.121,1.421,.132,.022),
               (s*.14,1.487,.064,.022),(s*.15,1.493,-.041,.021),
               (s*.11,1.376,-.154,.021),(s*.057,1.207,-.174,.021),
               (-s*.086,.988,-.178,.021),(-s*.149,.91,-.137,.02)]
        tube(strap,apron,10,.34,X)
        buckle((s*.115,1.323,.17),.045,.042,s*.03,.003)
        oval((s*.115,1.269,.186),(.009,.009,.005),brass)
    panel([(.217,.86,.203,.082),(.214,1,.197,.086),(.177,1.113,.185,.056),
           (.144,1.237,.18,.026),(.14,1.293,.178,.022)],apron,hide)
    rim((0,1.237,.189),.009,.009,.0035,boot)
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
    for s in (-1,1):
        for y in (.791,.92): oval((s*.076,y,.224),(.006,)*3,brass)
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
    oval((.173,.903,.211),(.009,)*3,brass)
    group='Chest'

def frock():
    global group
    # A generous skirt, split in front, meets a fitted waist. Part-weight the
    # side gores to their own thighs so the hem follows the boarding stance.
    loft([(.815,.135,.096),(.93,.176,.123),(1.22,.208,.14),(1.4,.222,.128),
          (1.478,.14,.097),(1.514,.088,.08)],duck)
    loft([(1.421,.084,.077),(1.51,.081,.082),(1.583,.08,.088)],skin if captain else fair,z=.015)
    outer=navy if captain else scarlet
    piping=blue if captain else port
    if captain:
        panel([(.123,.821,.163,.025),(.133,.916,.165,.029),(.128,1.132,.161,.031),
               (.11,1.323,.146,.019),(.076,1.413,.139,.012)],duck,hide)
        for i in range(8):
            y=.892+.066*i
            oval((.008,y,.171-.022*(i/7)**2),(.009,.009,.005),brass)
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
        shell(rows,outer,uv=lambda i,j:tex(outer,min(j,65-j)/32,1-i/(len(rows)-1)))
        tube([(*r[0],.004) for r in rows],piping,7)
        tube([(*p,.004) for p in rows[0][:33]],piping,6)
        for i in range(3 if captain else 6,15):
            if i==4: continue  # Extra bend row between the pocket and waist.
            p=rows[i][1]+Z*.006
            if captain:
                # Embroidered double buttonholes follow the curved coat front.
                if s==1:
                    a=rows[i][0]+Z*.006
                    b=rows[i][3]+Z*.006+X*.003
                    mid=rows[i][2]+Z*.009
                    for sign in (-1,1):
                        tube([(*a,.0035),(*(p+Y*.006*sign),.003),
                              (*(mid+Y*.006*sign),.003),(*b,.0035)],gold,6)
                    oval(p,(.014,.014,.008),brass)
                    oval(p+Z*.007,(.01,.01,.003),gold)
                continue
            if s==1:
                oval(p,(.011,.011,.006),brass,12,6)
                oval(p+Z*.005,(.007,.007,.002),gold,8,4)
            else: rod(p-X*.021,p+X*.009,.0026,port,6)
        # Welt pockets on both sides of the skirt.
        for y in [.812,.804,.75]:
            tube([(s*.103,y,.171,.005),(s*.164,y-.006,.142,.006),
                  (s*.214,y-.016,.095,.005)],piping,7)
        oval((.168*s,.764,.147),(.009,.009,.005),brass)
        cloth_section(start,'skirt')
    # White linen stock, knot and tucked ends.
    loft([(1.416,.089,.096),(1.446,.112,.116),(1.468,.111,.118),
          (1.475,.106,.117),(1.487,.111,.116),(1.509,.094,.103)],pleats,z=.008)
    oval((0,1.453,.142),(.042,.03,.024),pleats)
    for s in [-1,1]:
        tube([(0,1.454,.149,.018),(.025*s,1.409,.15,.028),
              (.027*s,1.361,.17,.023),(.015*s,1.322,.18,.007)],pleats,14,.47,Z,.13)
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
        cloth_section(scabbard,'fixed')
        group='Chest'
        return
    # Buff sling runs around the shoulder and down to the cartridge pouch.
    sling=len(points)
    strap=[(-.301,.837,.063),(-.268,.901,.12),(-.16,1.031,.176),
           (-.038,1.148,.194),(.05,1.25,.19),(.112,1.341,.167),
           (.156,1.428,.127),(.167,1.476,.075),(.163,1.492,0),
           (.161,1.46,-.08),(.111,1.334,-.167),(.032,1.209,-.195),
           (-.082,1.097,-.186),(-.18,.988,-.163),(-.269,.903,-.137),(-.309,.834,-.049)]
    # Model the flat strap's cross section including stitched piped edges.
    bands=[]
    for i,p in enumerate(strap):
        a=(V(strap[min(i+1,len(strap)-1)])-V(strap[max(0,i-1)])).normalized()
        normal=V((p[0]*.42,max(0,p[1]-1.39),p[2])).normalized()
        u=a.cross(normal).normalized()
        normal=u.cross(a).normalized()
        bands.append([V(p)+u*x+normal*z for x,z in
                     [(-.036,0),(-.033,.004),(.033,.004),(.036,0),(.033,-.006),(-.033,-.006)]])
    shell(bands,linen)
    for n in (0,3): tube([(*row[n],.0018) for row in bands],apron,6)
    buckle((-.083,1.102,.202),.081,.049,-.713,.004)
    for x,y,z in strap[2:5]: oval((x,y,z+.006),(.003,.003,.003),hide,8,4)
    cloth_section(sling,'sling')
    # A leather box beside the right hip. Its lid is at the reach target.
    group='Hips'
    def square(p,a):
        return V((-.298+.068*math.copysign(abs(sin(a))**.46,sin(a)),p.y,
                  .022+.11*math.copysign(abs(cos(a))**.46,cos(a))))
    for y,r,tile in [(.695,.155,boot),(.784,.079,hide)]:
        loft([(y,.07,.1),(y+.006,.07,.1),(y+r-.005,.07,.1),(y+r,.07,.1)],
             tile,n=28,warp=lambda p,a:V((-.298,p.y,.022))+(square(p,a)-V((-.298,p.y,.022)))*(1.045 if tile==hide else 1))
    oval((-.371,.798,.03),(.006,.013,.013),brass)
    group='Chest'

def marine_cap():
    # Short swept locks, with the ears clear of the lower band.
    oval((0,1.638,-.058),(.115,.117,.093),blond,24,11)
    for s in (-1,1):
        for j in range(11):
            a=j*.184-.24
            x=.114*cos(a)
            z=-.021-.127*sin(a)
            tip=1.509+.102*max(0,cos(a+.32))**3+.012*sin(4*j+s)
            tube([(s*x,1.672,z,.018),(s*(x+.006),1.648,z-.005,.021),
                  (s*(x+.011),tip+.046,z-.003,.021),
                  (s*(x+.012),tip+.017,z-.015,.012),
                  (s*(x+.022),tip+.008,z-.029,.002)],blond,10,.94,Z,.064)
        tube([(s*.083,1.711,.092,.015),(s*.101,1.692,.079,.022),
              (s*.113,1.668,.069,.012),(s*.11,1.636,.069,.002)],blond,10,.8,Z,.12)
    def tilt(p,a):
        p.y+=.023*cos(a)
        return p
    loft([(1.67,.12,.14),(1.695,.13,.15),(1.761,.129,.142),
          (1.837,.108,.114,.013),(1.9,.081,.086,.029),
          (1.931,.041,.042,.041),(1.942,.013,.016,.046)],scarlet,n=36,warp=tilt)
    loft([(1.662,.126,.149),(1.67,.134,.156),(1.688,.136,.154),
          (1.694,.131,.151)],facing,n=40,warp=tilt)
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

def coat_sleeve(s,side,sh,e,w):
    colour=navy if captain else scarlet
    def sleeve(t,r): return (*sh.lerp(e,t),r)
    tube([sleeve(t,r) for t,r in [(-.254,.028),(-.21,.061),(-.115,.086),
          (.01,.092),(.28,.095),(.46,.091),(.66,.083),(.72,.09),(.81,.085),
          (.84,.091),(.904,.083),(1,.079),(1.11,.059)]],colour,24,ref=Z,detail=.048)
    bone("Fore"+side,e,w,"Arm"+side)
    def fore(t,r): return (*e.lerp(w,t),r)
    tube([fore(t,r) for t,r in [(-.205,.06),(-.09,.081),(.018,.084),(.17,.076),
          (.23,.081),(.269,.077),(.32,.082),(.39,.071),(.69,.068),(.91,.052)]],
         colour,24,ref=Z,detail=.045)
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
        return p
    loft([(y,w*b,d*c) for y,b,c in base],blue if smith else boot if doc else pleats,n=40,warp=shape,
         uv=lambda i,j:tex(blue if smith else boot if doc else pleats,j/40,1-i/12))
    loft([(1.409,.092,.093),(1.49,.083,.087),(1.584,.08,.084)],skin,z=.013)
    if smith:
        for s in [-1,1]:
            tube([(s*.082,1.51,.061,.03),(s*.115,1.465,.112,.046),
                  (s*.09,1.4,.167,.034),(s*.058,1.369,.203,.002)],blue,12,.4,Z)
        for j in range(3):
            oval((0,1.342+.034*j,.205-.012*j),(.009,)*3,hide)
        # Tool apron with a sewn pocket and a carpenter's square.
        lower=len(points)
        panel([(.284,.515,.272,.071),(.285,.544,.272,.071),(.282,.635,.268,.068),
               (.275,.714,.261,.07),(.27,.764,.254,.071),(.261,.84,.25,.073),
               (.257,.917,.247,.078),(.204,1.136,.244,.067),(.181,1.32,.226,.054)],apron,hide)
        cloth_section(lower,'apron')
        for s in [-1,1]:
            x=.146*s
            tube([(x,1.27,.202,.026),(x,1.325,.194,.027),(x,1.42,.151,.026),
                  (x,1.488,.074,.028),(x,1.501,-.014,.027),(x,1.453,-.147,.027),
                  (-.135*s,.92,-.248,.026)],hide,12,.36,Z)
            oval((x,1.293,.209),(.014,.014,.007),brass)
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
        for x in [-.208,.208]: oval((x,.917,.201),(.015,)*3,brass)
    else:
        if doc:
            for j in range(5):
                oval((0,1.012+.054*j,d+.012),(.009,.009,.008),brass)
        if not doc:
            # Open collar with a glimpse of the neck inside it.
            panel([(.004,1.259,d+.011,0),(.039,1.346,d-.001,.006),
                   (.071,1.421,d*.84,.006),(.079,1.462,.118,.02),
                   (.067,1.508,.1,.019),(.048,1.547,.082,.017)],skin)
            for s in [-1,1]:
                tube([(s*.073,1.493,.098,.013),(s*.072,1.437,.135,.011),
                      (s*.045,1.355,d+.006,.01),(s*.004,1.257,d+.014,.004)],pleats,9,.58,Z)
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
            shell(rows,cloth,uv=lambda i,j:tex(cloth,min(j,49-j)/24,1-i/(len(rows)-1)))
            tube([(*row[0],.0045) for row in rows],hide if not doc else moss,7)
            tube([(*p,.0045) for p in rows[0][:25]],hide,6)
            for row in rows:
                p=row[0]
                if .969<p.y<1.39 and (not player or s==1):
                    oval(p+V((.019*s,0,-.001)),(.012,.012,.009),brass)
            if doc: cloth_section(lower,'skirt')
            if not doc:
                tube([(s*.072,1.493,.045,.027),(s*.097,1.45,.115,.037),
                      (s*.083,1.385,d-.006,.026),(s*.052,1.318,d+.013,.004)],linen,12,.34,Z)
        if doc:
            loft([(1.402,.106,.115),(1.457,.122,.137),(1.515,.103,.113)],port)
            oval((0,1.414,.149),(.043,.04,.038),port)
            for s in (-1,1):
                tube([(0,1.404,.152,.025),(.026*s,1.345,.185,.04),
                      (.034*s,1.271,.204,.037),(.042*s,1.235,.206,.032)],port,12,.45,Z,detail=.14)
            tube([(.151,1.396,.136,.004),(.154,1.233,.166,.004),(.169,1.15,.165,.004),
                  (.188,1.117,.159,.004),(.216,1.139,.126,.004)],brass,7)
            watch(.183,1.058,.168,.042)
        if sailor:
            for s in (-1,1):
                tube([(s*.093,1.454,.115,.005),(s*.071,1.33,.19,.005),(0,1.188,d+.041,.005)],hide,7)
            watch(0,1.132,d+.053,.057,True)
    if player:
        # Thin welted pocket over the fitted waistcoat.
        tube([(-.161,1.186,.16,.006),(-.128,1.172,.178,.006),(-.084,1.177,.187,.006)],calf,7)
    if sailor:
        def folds(p,a):
            p.y+=.011*sin(a*3+p.y*14)+.014*cos(a-.3)
            return p
        loft([(y,w+r,d+r) for y,r in [(.825,.023),(.842,.034),(.856,.029),(.872,.038),
              (.89,.031),(.902,.036),(.935,.039),(.956,.025)]],red,n=36,warp=folds)
        oval((.19,.892,.162),(.057,.058,.051),red)
        tail=len(points)
        for s in [-1,1]:
            tube([(.191,.891,.165,.035),(.208+s*.016,.787,.187,.049),
                  (.208+s*.032,.688,.204,.04),(.216+s*.043,.579+s*.041,.205,.035)],red,14,.36,Z,detail=.13)
        cloth_section(tail,'sash')
    else:
        extra=.046 if smith else .027
        loft([(y,w+extra+r,d+extra+r) for y,r in [(.856,0),(.865,.009),(.927,.01),(.942,0)]],boot,n=40)
        buckle((0,.9,d+extra+.019),.111,.079,.033,.008)
        for i in [-1,1]:
            for j in [1,2,3]:
                oval((i*(.049+.035*j),.899,d+extra+.013-.008*j*j*.52),(.005,)*3,brass)

def headgear():
    colour=[black,ginger,silver,chestnut][style]
    oval((0,1.72,-.019),(.116,.085,.135),colour,24,12)
    oval((0,1.638,-.063),(.117,.104,.092),colour,24,12)
    for s in (-1,1):
        if not smith:
            rim((s*.114,1.588,.042),.013,.021,.003,brass)
        for i in range(8):
            a=.354*i
            def lock(t,r):
                phi=a+.18*sin(7*t+i+s)
                w=.112+.011*sin(pi*t)+.008*sin(t*6+i)
                end=(.196 if sailor else .172 if smith else .259 if player else .23)
                length=(end+.017*sin(i*5+s))*(.55+.45*min(1,a*1.47))
                return (s*w*cos(phi),1.736-t*length,.051-.133*sin(a)+.026*sin(7*t+i)-.023*t,r)
            tube([lock(k/6,r) for k,r in enumerate([.012,.031,.027,.024,.02,.015,.002])],colour,10,.84,Z,.12)
        if sailor:
            for j in range(7):
                x=.011+.012*j
                z=.159-.063*(x/.1)**2
                tube([(s*x,1.541+.004*j,z-.012,.013),
                    (s*x,1.519+.005*j,z+.001,.014),
                    (s*(x-.003),1.498+.005*j,z-.005,.014),
                    (s*(x-.01),1.487+.006*j+.004*sin(3*j+s),z-.021,.002)],ginger,8,.69,Z)
        if smith:
            for j in range(5):
                y=1.59-j*.004
                tube([(0,y,.169,.004),(s*.023,y-.005,.175,.009),(s*.055,y-.018,.163,.008),
                      (s*.081,y-.019,.137,.007),(s*.102,y-.004+.003*j,.112,.001)],silver,8)
        if doc:
            rim((s*.043,1.637,.151),.034,.031,.0024,gold)
            rod((s*.076,1.644,.15),(s*.118,1.653,.014),.0024,gold,6)
            tube([(s*.008,1.576,.161,.005),(s*.033,1.573,.162,.009),
                  (s*.061,1.566,.142,.006),(s*.075,1.579,.127,.001)],chestnut,10)
            tube([(s*.012,1.527,.143,.02),(s*.009,1.504,.154,.022),
                  (s*.006,1.473,.147,.002)],chestnut,10)
    if doc:
        tube([(-.01,1.64,.153,.0025),(0,1.645,.167,.0025),(.01,1.64,.153,.0025)],brass,8)
    if smith or sailor:
        tile=knit if smith else red
        def cap(p,a):
            p.y+=.012*sin(a+.3)+.003*sin(3*a+p.y*29)
            return p
        loft([(1.696,.121,.142),(1.709,.136,.158),(1.73,.143,.16),
              (1.766,.137,.159),(1.797,.121,.139),(1.824,.091,.117),
              (1.844,.056,.067),(1.851,.016,.018)],tile,n=40,warp=cap)
        loft([(1.692,.119,.143),(1.697,.14,.157),(1.709,.145,.165),
              (1.724,.141,.162),(1.737,.146,.167),(1.753,.144,.165),(1.76,.134,.153)],tile,n=48,warp=cap)
        if sailor:
            # Knot beside the ear so the two tails fall along the shoulder.
            oval((-.121,1.694,-.074),(.043,.041,.039),red)
            for s in [-1,1]:
                tube([(-.126,1.693,-.069,.025),(-.143,1.656,-.091,.038),
                      (-.166,1.628+s*.018,-.073,.033),(-.155,1.572+s*.025,-.084,.025),
                      (-.179,1.528+s*.048,-.056,.004)],red,12,.39,Z,.13)
        return
    loft([(1.712,.145,.157),(1.789,.14,.15),(1.843,.123,.133),
          (1.863,.109,.119),(1.86,.078,.09),(1.843,.05,.063)],felt,n=36)
    loft([(1.741,.151,.162),(1.749,.153,.162),(1.782,.147,.159),
          (1.789,.141,.155)],port if doc else duck,n=36)
    def brim(p,a):
        r=max(0,(p.y-1.701)/.037)
        p.y=1.738+.031*sin(a+.6)
        if doc:
            tuck=r*r*(.74-.26*cos(3*a))
            p.x*=1-.32*tuck
            p.z*=1-.25*tuck
            p.y+=.133*tuck
        else:
            p.y+=.029*r*r*sin(2*a+.23)-.015*cos(a)
        return p
    # Radial thickness on the turned brim.
    rows=[]
    for r,dy in [(0,-.006),(.46,-.006),(.9,-.006),(1,0),(.95,.007),(.5,.008),(0,.006)]:
        row=[]
        for j in range(64):
            a=tau*j/64
            p=brim(V(((.119+r*.128)*sin(a),1.701+r*.037,(.132+r*.114)*cos(a))),a)
            row.append(p+Y*dy)
        rows.append(row)
    shell(rows,felt,cap=False)
    tube([(*p,.005 if doc else .0035) for p in rows[3]+rows[3][:1]],gold if doc else calf,7)
    if doc:
        oval((.18,1.791,.098),(.026,)*3,brass)
        for j in range(3):
            tube([(.17,1.784,.079,.009),(.218,1.883,.041,.022),(.271,1.918,.002,.034),
                  (.324,1.902-.019*j,-.011,.023),(.36,1.837-.025*j,-.019,.002)],red,10,.36,Z,.14)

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
    colour=ginger if artillery else silver if captain else black
    if not artillery: oval((0,1.721,-.02),(.118,.091,.136),colour,24,12)
    oval((0,1.64,-.074),(.115,.11,.089),colour,24,12)
    for s in (-1,1):
        for i in range(0 if artillery else 7):
            a=i*.245
            x=.117*sin(a)
            z=.134*cos(a)
            lift=.019*cos(4*a+s)
            tube([(s*x,1.721-.071*sin(a)**2,z,.018),
                  (s*(x+.015),1.758+lift-.065*sin(a)**2,z+.008,.026),
                  (s*(x+.021),1.795+lift-.082*sin(a)**2,z-.045,.028),
                  (s*(x+.01),1.797-.083*sin(a)**2,z-.114,.029),
                  (s*x,1.757-.076*sin(a),-.126+.069*sin(a),.025),
                  (s*(x+.008),1.661-.049*sin(a),-.143+.054*sin(a),.009)],colour,10,1,Z,.105)
        for i in range(7):
            a=.27*i
            def lock(t,r):
                wave=.014*sin(10*t+i*.42) if captain else .011*sin(6*t+i)
                size=.118+wave if not carpenter else .116-.066*t*t+wave
                length=(.23 if captain else .143 if artillery else .135)+.021*sin(2*i+s)
                return (s*size*cos(a),(1.687 if artillery else 1.728)-length*t,
                        .041-.174*sin(a)-(.152 if carpenter else .03)*t,r)
            tube([lock(k/9,.027 if k<8 else .018 if k==8 else .003) for k in range(10)],colour,10,.84,Z,.138)
        if captain:
            for i in range(3):
                for j in range(3):
                    c=V((s*(.123+.009*i-.012*j),1.652-.056*i+.007*j,.047-.074*j-.018*i))
                    tube([(*(c+V((s*.029*cos(t),.025*sin(t),-.075*k/14))),.019-.005*k/14)
                          for k,t in [(k,k*.69) for k in range(15)]],silver,9,.95,Z,.082)
        if artillery:
            for i in range(6):
                a=.24*i
                x=.089*sin(a)
                z=.144-.069*(1-cos(a))
                tube([(s*x,1.536+.026*sin(a),z,.015),(s*(x+.003),1.502+.041*sin(a),z+.008,.017),
                      (s*x,1.48+.05*sin(a),z-.01,.005)],ginger,9,.76,Z,.105)
        if carpenter:
            tube([(s*.014,1.573,.157,.006),(s*.036,1.569,.156,.009),
                  (s*.058,1.57,.141,.006),(s*.071,1.58,.136,.001)],black,9,.63,Z)
            tube([(s*.056,1.757,.098,.013),(s*.093,1.727,.118,.017),
                  (s*.106,1.684,.105,.012),(s*.091,1.652,.105,.006),
                  (s*.103,1.628,.087,.001)],black,9,.76,Z,.094)
    if carpenter:
        trim((0,1.612,-.154),(0,1.61,-.202),.044,calf)
        for s in (-1,1):
            oval((s*.042,1.621,-.197),(.035,.022,.016),felt)
        for i in range(8):
            x=(i-3.5)*.009
            tube([(x,1.614,-.192,.012),(x*1.46,1.558,-.221,.022),
                  (x*1.62-.019,1.485,-.222,.02),(x*1.57-.052,1.394+.021*sin(i),-.207,.003)],black,9,.91,Z,.12)
    if artillery:
        def tilt(p,a):
            p.x-=(p.y-1.71)*.26
            p.z-=(p.y-1.71)*.41
            p.y+=.012*sin(a+.36)+.003*sin(3*a+p.y*29)
            return p
        loft([(1.697,.136,.158),(1.738,.146,.161),(1.771,.14,.159),
              (1.806,.133,.142),(1.827,.106,.12),(1.846,.065,.079),
              (1.854,.012,.019)],navy,n=40,warp=tilt)
        loft([(1.688,.134,.151),(1.693,.145,.164),(1.702,.149,.168),
              (1.732,.15,.171),(1.744,.148,.165),(1.749,.14,.161)],blue,n=40,warp=tilt)
    if not captain: return
    # Black cocked felt hat, with both edges of the gold lace carried round the brim.
    loft([(1.707,.146,.17),(1.803,.137,.153),(1.845,.133,.143),
          (1.868,.112,.128),(1.87,.068,.08)],felt,n=36)
    def brim(a,t):
        fold=(.5-.5*cos(3*a))**.62
        r=.134+t*(.148-.104*fold)
        return V((sin(a)*r,1.72+.01*sin(a+.3)+(.039+.112*fold)*t*t,cos(a)*(r+.016)))
    rows=[]
    for t,drop in [(0,0),(.36,0),(.72,0),(.93,0),(1,0),(1,.01),(.93,.01),(.72,.01),(.36,.01),(0,.01)]:
        rows.append([brim(tau*j/72,t)-Y*drop for j in range(72)])
    shell(rows,felt,cap=False)
    for t,r in [(1,.006),(.958,.003)]:
        tube([(*(brim(tau*j/72,t)+V((sin(tau*j/72)*.004,-.004,cos(tau*j/72)*.004))),r)
              for j in range(73)],gold,8,ref=Y)
    for i in range(10):
        a=tau*i/10
        oval((-.161+.02*sin(a),1.793+.026*cos(a),.102),(.018,.019,.013),calf,9,5)
    oval((-.177,1.796,.112),(.014,.014,.013),brass)

def head():
    bone("Neck",(0,1.526,0),(0,1.741,.01),"Chest")
    # Circumferences at beard tip, jaw, lips, cheeks, orbital ridge and hairline.
    # Nose, brow, cheekbones and eye sockets displace the forward surface in metres.
    profile=[(1.476,.027,.031,.101,595),(1.49,.058,.06,.078,548),
             (1.512,.083,.089,.056,505),(1.532,.094,.103,.042,464),
             (1.542,.098,.106,.04,446),(1.552,.1,.106,.039,424),
             (1.562,.101,.109,.04,407),(1.576,.104,.109,.038,382),
             (1.585,.106,.111,.033,367),(1.595,.105,.11,.031,347),
             (1.607,.104,.112,.028,326),(1.62,.103,.114,.027,303),
             (1.635,.102,.114,.025,274),(1.647,.101,.116,.024,249),
             (1.658,.101,.118,.024,229),(1.669,.104,.119,.023,206),
             (1.679,.105,.12,.022,188),(1.697,.106,.12,.02,151),
             (1.72,.107,.116,.018,107),(1.74,.103,.111,.017,72),
             (1.76,.09,.097,.016,45),(1.778,.067,.078,.014,25),
             (1.79,.03,.04,.009,14)]
    if not gunner:
        # Eye, nostril, lip and chin landmarks of the projected portraits.
        landmarks=(252,371,441,578) if marine else [(237,346,402,537),(229,330,390,548),(222,332,398,542),(228,350,405,563),None,None,(244,344,379,558),(243,347,395,525),(250,371,420,548)][style]
        stops=list(zip([14,229,347,424,526,595],[12,*landmarks,landmarks[-1]+15]))
        def vertical(v):
            for (a,x),(b,y) in zip(stops,stops[1:]):
                if v<=b: return y+(v-b)*(y-x)/(b-a)
        profile=[(y+max(0,1.537-y)*.52,w*(1.005 if marine else [.99,.97,1.10,.925,1,1,1.106,.981,.923][style]),d,z,vertical(v)) for y,w,d,z,v in profile]
    n=64
    def gauss(x,w): return exp(-.5*(x/w)**2)
    def contour(p,a):
        x,y=abs(p.x),p.y
        if cos(a)>0:
            sculpt=(.021*gauss(x,.013)*gauss(y-1.625,.03)
                    +.024*gauss(x,.018)*gauss(y-1.598,.013)
                    +.014*gauss(x-.019,.009)*gauss(y-1.593,.008)
                    -.009*gauss(x,.016)*gauss(y-1.582,.005)
                    +.012*gauss(x-.051,.022)*gauss(y-1.621,.015)
                    -.006*gauss(x-.04,.022)*gauss(y-1.647,.009)
                    +.011*gauss(x-.039,.029)*gauss(y-1.661-.16*x,.008)
                    +.01*gauss(x-.025,.026)*gauss(y-1.567+.26*x,.009)
                    -.008*gauss(x,.027)*gauss(y-1.551,.005)
                    +.018*gauss(x,.045)*gauss(y-1.52,.023))
            p.z+=sculpt*([1,.97,1.08,1.06,1,.965,1.15,1.14,1.04][style])
        return p
    def face_uv(i,j):
        a=tau*(j/n-.5)
        y,w,_,_,v=profile[i]
        if patrol:
            cx=[324,953,316][style-6]
            # Turn the mapping back over a clear patch of cheek at the
            # temples. Clamping the profile to one column smears the pores.
            column=abs(j-n//2)
            x=abs(sin(a))*w*[1840,2040,2160][style-6]
            if column>=8:
                edge=166 if artillery else 137
                side=min(1,(column-8)/8)
                x=edge-(73 if artillery else 57)*side
                # Stay below the eye socket and above the curled moustache.
                # Tilt this patch slightly to follow the corner of the jaw.
                cheek=318+(v-345)*.39-12*side
                if artillery: cheek+=17
                v+=min(1,(column-7)/3)*(cheek-v)
                x-=max(0,v-427)*.64
            return 3+(cx+x*(1 if a>0 else -1))/1254,1-(v+(627 if carpenter else 0))/1254
        if marine:
            scale=2110-398*abs(sin(a))**7-250*min(1,max(0,(1.613-y)/.085))*abs(sin(a))**4
            # Wrap cheek colour under the ear. Crossing to the separate skin
            # swatch here would project a stripe of coat fabric down the jaw.
            side=min(1,max(0,(abs(a)-1.03)/.41))
            x=sin(a)*w*scale
            x+=side*((155+11*sin(4*abs(a)))*(1 if a>0 else -1)-x)
            v+=side*(min(v,453)-v)
            return 3+(317+x)/1254,1-v/1254
        if not gunner:
            if abs(a)>1.58: return tex(black+style,j/n,1-i/(len(profile)-1))
            cx=[332,951,332,954][style]
            return 3+(cx+sin(a)*w*[1830,1840,1860,1830][style])/1254,1-(v+627*(style//2))/1254
        if abs(a)>1.58: return tex(hair,j/n,1-i/(len(profile)-1))
        return pixel(323+sin(a)*w*1980,v)
    loft(profile,hair,n=n,warp=contour,uv=face_uv)
    for s in (-1,1):
        if service:
            # Wrap the portrait's ear onto the pinna, seen from either side.
            ear=[(1.588,.003,.007),(1.594,.008,.013),(1.61,.012,.018),
                 (1.63,.015,.022),(1.646,.013,.021),(1.656,.008,.016),(1.659,.002,.005)]
            def ear_uv(i,j):
                if patrol:
                    cx=[324,953,316][style-6]
                    return 3+(cx+s*((202 if artillery else 178)-16*cos(tau*j/16)))/1254,1-((627 if carpenter else 0)+375-81*i/6)/1254
                return 3+(318+s*(218-18*cos(tau*j/16)))/1254,1-(366-91*i/6)/1254
            loft(ear,skin,(.118 if artillery else .099 if carpenter else .107)*s,.046,n=16,uv=ear_uv)
        else: oval((s*.103,1.625,.024),(.021,.036,.021),skin)
        if not gunner: continue
        # Layered whiskers follow the cheek instead of a spherical beard.
        for i in range(6):
            x=.018+i*.014
            z=.157-.056*(x/.092)**2
            tube([(s*x,1.543+(.019 if i>3 else 0),z-.015,.012),
                  (s*(x+.003),1.519+.004*i,z-.002,.017),
                  (s*x,1.49+.005*i,z-.004,.014),
                  (s*(x-.008),1.469+.006*i+.006*sin(i*2+s),z-.023,.002)],hair,9,.78,Z)
        tube([(s*.004,1.577,.153,.006),(s*.026,1.573,.161,.013),
              (s*.05,1.561,.146,.014),(s*.067,1.549,.132,.011),
              (s*.077,1.537,.123,.002)],hair,10,.78,Z)
    if patrol: return patrol_hair()
    if marine: return marine_cap()
    if not gunner: return headgear()
    # Scalp dome with swept ridges, loose locks, interwoven plaits and tied ends.
    oval((0,1.705,-.012),(.121,.106,.133),hair,24,14)
    oval((0,1.623,-.057),(.127,.12,.091),hair,24,12)
    for s in (-1,1):
        for i in range(7):
            a=i*.236
            x=.109*sin(a)
            z=.115*cos(a)
            rise=.015*sin(4*i+2*s)
            tube([(s*x,1.733-.058*sin(a)**3+rise,z,.017),
                  (s*(x+.017),1.772-.056*sin(a)**2+rise,z+.006,.029),
                  (s*(x+.026),1.802-.077*sin(a)**2+rise,z-.045,.032),
                  (s*(x+.014),1.803-.095*sin(a)**2,z-.112,.03),
                  (s*x,1.751-.099*sin(a)**2,-.11+.057*sin(a),.027),
                  (s*(x+.011),1.66-.052*sin(a),-.129+.054*sin(a),.008)],hair,10,1,Z,detail=.11)
        for i in range(4):
            base=.45*i+.09*s
            def centre(t):
                a=base+.17*sin(t*5+i)
                return V((s*(.121+.032*t+.012*sin(t*4))*cos(a),
                          1.723-.239*t+.019*cos(i*4+s),.071-.155*sin(a)-.029*t))
            for strand in range(3):
                track=[]
                for j in range(20):
                    t=j/19
                    phase=t*13.5+strand*tau/3
                    p=centre(t)+V((.012*cos(phase),.005*sin(phase*2),.012*sin(phase)))
                    track.append((*p,.0145-.005*t))
                tube(track,hair,7)
            p=centre(.89)
            q=centre(.98)
            trim(p,q,.022,brass if (i+s)%3 else red)
            trim(centre(.81),centre(.86),.023,red if i%2==0 else brass)
            tube([(*q,.015),(*(q-Y*.014+X*.004*s),.017),(*(q-Y*.041+X*.013*s),.002)],hair,9)
        tube([(s*.082,1.757,.081,.015),(s*.109,1.722,.097,.014),
              (s*.117,1.69,.084,.01),(s*.102,1.666,.095,.007),
              (s*.113,1.636,.092,.001)],hair,8)

def arms(s,side):
    sh=V((s*width,1.418,0))
    e=V((s*(width+.092),1.162,.005))
    w=e+V((.006*s,-.237,.092))
    if service:
        e.y-=.048
        w=e+V((.006*s,-.282,.084))
    bone("Arm"+side,sh,e,"Chest")
    if marine or captain: return coat_sleeve(s,side,sh,e,w)
    scale=1 if gunner else .92 if artillery else .90 if smith else .81 if carpenter else .752
    cloth=blue if smith or carpenter else green if doc else linen
    def sleeve(t,r):
        # Leave room for the gunner's elbow below the roll. Ease the
        # shortened sleeve into the original seam above the biceps.
        if artillery: t=min(t,.927)-.106*ease(t,.32,.72)
        return (*sh.lerp(e,t),r*scale)
    tube([sleeve(t,r) for t,r in [(-.245,.042),(-.204,.077),(-.13,.099),
        (-.04,.109),(.18,.115),(.31,.12),(.48,.117),(.58,.108),(.625,.12),
        (.708,.114),(.74,.111),(.835,.11),(.903,.097),(1,.076)]],cloth,28,
        ref=Z,detail=.055)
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
    def fore(t,r): return (*e.lerp(w,t),r*(scale if t<.5 else max(scale,.92)))
    # Soft elbow and a tapered wrist. Blend the last two rings into the hand.
    def weight(i,j):
        if player or artillery: return "Fore"+side
        if i<2: return {"Arm"+side:.45,"Fore"+side:.55}
        if patrol: return "Fore"+side
        if i>=9: return {"Fore"+side:.42,"Hand"+side:.58}
        return "Fore"+side
    # A flat cap or half-weighted ring folds through the cuff on a deep
    # bend. Keep the elbow tip round as the forearm turns under the stock.
    joint=[(-.26,.005),(-.247,.028),(-.213,.05),(-.155,.068),(-.078,.08),
           (0,.084),(.082,.088)] if artillery else [(-.19,.077),(-.09,.084),(.03,.087)]
    tube([fore(t,r) for t,r in joint+[(.15,.09),
        (.28,.086),(.42,.078),(.57,.066),(.7,.057),(.81,.051),(.96,.045),(1.055,.039)]],
        cloth if player or doc else skin,24,.94,Z,.036,weight)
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
            oval(e.lerp(w,t)+V((s*.049,.016,.045)),(.011,)*3,brass)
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
    def skin_uv(x,y): return x/1024,1-y/1536
    hand_start=len(points)
    sleeves.append((side,sleeve_start,hand_start))
    rows=[]
    palm_uv=[]
    for d,x,rx,rz,z in [(-19,0,33,38,2),(1,0,35,42,3),(18,0,31,46,6),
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
                knuckle=exp(-((d-74)/17)**2)
                u-=(.7+3.1*knuckle)*cos(tau*(b-1)/25)
                u+=.003*(b-z)**2
            if u>0 and d>58: u=min(u,56-sqrt(max(0,26**2-(d-92)**2)))
            row.append(P(u,d,b))
            uvs.append(skin_uv(404-.51*d+(199+min(1,(d+12)/65)*117)*sin(a),209+6.74*d))
        rows.append(row)
        palm_uv.append(uvs)
    def wrist(i,j):
        if not service or i>1: return group
        flex=[.54,.16][i]
        return {"Fore"+side:flex,"Hand"+side:1-flex}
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
            v=axes.transposed() @ V((x,y-(16 if s>0 else 0),z))/.93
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
        target=[]
        for i,(c,h,k,depth,breadth) in enumerate(profile):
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
                if service: v=max(0,(v*19-4)/15)
                return skin_uv(px+cos(a)*[48,60,62,60][f],
                               643+(py-643)*v-max(0,sin(a)*s)*max(0,v-.75)*540)
            reach=[.83,.98,1.04,.95][f]
            scale=[.88,.97,1,.99][f]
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
                    radius=(12.7 if paper else 5.7)+scale*r
                    x,d=56-radius*cos(a),92+radius*sin(a)
                    zz=z+fan
                    x-=max(0,1-4*h)*20
                    d-=max(0,1-4*h)*6
                    if paper:
                        d+=max(0,2-f)*10*h
                        zz-=13*min(1,h*3)
                elif key==100:
                    a=-.48+3.05*h
                    radius=25.8+scale*r
                    x,d=56-radius*cos(a),92+radius*sin(a)
                    zz=z+.8*fan
                elif key==0 and artillery and s<0:
                    a=.095+1.17*h
                    radius=84+scale*r
                    x,d=111-radius*cos(a),65+radius*sin(a)
                    zz=z+6*fan
                elif key==65:
                    a=-.29+1.92*h
                    x,d=63-56*cos(a),87+56*sin(a)
                    zz=z+3*fan
                elif key==30:
                    x,d=-2-12*h+8*h*h,72+104*h
                    zz=z+10*fan
                else:
                    a=-.12+1.48*h
                    x,d=71-67*cos(a),79+67*sin(a)
                    zz=z+2*fan
                if j<3: x-=max(0,8-j*4)
                track.append((*P(x,d,zz),r*scale*.001))
            # Extend each metacarpal under the palm. Round the knuckle where
            # it emerges, so no flat tube ends are exposed on a curled hand.
            if service:
                p=V(track[0][:3])
                if on_stock:
                    q=stock(-15,-25,-34+f*22) if s>0 else stock(
                        *[(53,-16,-39),(50,-13,-16),(48,-10,5),(50,-16,7)][f])
                else: q=P(2,52,z)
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
            0:[(7,19,36),(20,32,48),(33,49,59),(46,67,63),(53,81,57),(56,87,55)],
            30:[(7,19,36),(21,24,50),(38,27,66),(51,28,85),(57,32,101),(59,35,107)],
            65:[(7,19,36),(24,24,46),(45,31,57),(64,39,65),(77,49,63),(81,55,61)],
            'Rod':[(7,19,36),(22,31,46),(42,45,52),(62,55,52),(69,77,45),(69,90,38)],
            'Paper':[(7,19,36),(21,34,48),(41,48,51),(60,60,47),(75,72,39),(81,82,32)],
            100:[(7,19,36),(26,30,45),(46,43,52),(68,52,47),(85,64,39),(91,75,34)]}[100 if on_stock else key]
        if artillery and key==0 and s<0:
            thumb=[(7,19,36),(24,21,48),(39,19,61),(56,15,73),(70,18,78),(80,19,82)]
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
            nail=Z
        pad=[(*p,r) for p,r in zip(thumb,[.022,.022,.019,.017,.014,.007])]
        if service:
            base=P(2,16,11)
            if on_stock: base=stock(-27,-35,-23) if s>0 else stock(60,-6,-43)
            pad[:0]=[(*base,.009),(*base.lerp(thumb[0],.5),.019)]
            pad.append((*(thumb[-1]+(thumb[-1]-thumb[-2]).normalized()*.002),.003))
        tube(pad,lambda u,v:skin_uv(625+258*v+49*sin(tau*u),384+440*v),14,.91,nail)
        p,q=thumb[3],thumb[5]
        def nail_point(t):
            if not on_stock: return p.lerp(q,t)+nail*.012
            # Follow the curved last joint and sit flush with the nail bed.
            middle=thumb[4]
            if t<.5: return p.lerp(middle,2*t)+nail*(.016-.004*t)
            return middle.lerp(q,2*t-1)+nail*(.014-.014*(t-.5))
        tube([(*nail_point(t),r) for t,r in
              [(.22,.004),(.38,.008),(.67 if on_stock else .76,.007 if on_stock else .006),(.87,.003)]],
             lambda u,v:skin_uv(283+30*cos(tau*u),1374+66*v),8,.21,nail)
    for key,label in [(30,'Spread'),(65,'Curl'),(100,'Rammer'),(0,'Rest')]:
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
                poses[key]=(hand_start,cup(port)+points[end:])
            del points[end:],weights[end:],faces[cut:],coords[cut:]
    hand_vertices.update(range(hand_start,len(points)))
    # The carried shot stows when GunView draws the loading shot.
    if s<0 and doc:
        first=len(points)
        bottle(P(53,69,59))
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
        centre=P(111,65,13) if artillery else P(69,62,94)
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

    def fit(a,b,f):
        if f<=.001: return a
        if f>=.999: return b
        return {a:1-f,b:f}

    for i in range(waist_start,waist_end):
        p=points[i]
        side='L' if p.x<0 else 'R'
        part=sections.get(i)
        if part=='fixed':
            weights[i]='Hips'
            continue
        if part=='sash':
            weights[i]=fit('Hips','HemR',ease(.89-p.y,0,.105))
            continue
        if part=='mallet':
            weights[i]='HemR'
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
                anchor=.77*(1-ease(h,-.035,.115))
                if h<.12:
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

    for i,g in enumerate(weights):
        if isinstance(g,dict):
            weights[i]={key:value for key,value in g.items() if value>1e-6}
            assert len(weights[i])<=4 and abs(sum(weights[i].values())-1)<1e-5

def paint(name):
    material=bpy.data.materials.new(name)
    material.use_nodes=True
    tree=material.node_tree
    texture=tree.nodes.new('ShaderNodeTexImage')
    shader=tree.nodes.get('Principled BSDF')
    shader.inputs['Roughness'].default_value=.73
    tree.links.new(texture.outputs[0],shader.inputs['Base Color'])
    return material,texture

def export():
    mesh=bpy.data.meshes.new(role)
    mesh.from_pydata([world(p) for p in points],[],faces)
    textures=[]
    maps=['GunnerHide','GunnerHands']
    if not gunner: maps.extend(['JackalWeave','MarineCloth' if marine else 'PatrolFaces' if patrol else 'JackalFaces'])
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
            base=poly.material_index if not gunner else 0
            uv.data[j].uv=(base+u-tile,v) if int(u)==tile else (base+.12+style*.25,.4)
    bm=bmesh.new()
    bm.from_mesh(mesh)
    bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
    bmesh.ops.triangulate(bm,faces=[f for f in bm.faces if len(f.verts)>4])
    for edge in bm.edges:
        if edge.calc_face_angle(0)>1.1: edge.smooth=False
    bm.to_mesh(mesh)
    bm.free()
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
        add_leaf_bones=False,bake_anim=False,path_mode='STRIP')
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
    rise=[.036,.012,-.064,.066,0,.014,-.024,.062,.034][style]
    def shift(p):
        return min(1,max(0,(p[1]-.92)/.46))*rise
    for i,p in enumerate(points):
        if service and isinstance(weights[i],dict):
            # The whole arm follows the shoulder. Only the skirt and sling
            # interpolate the height change down to the fixed hips.
            p.y+=rise if any(k.startswith('Fore') for k in weights[i]) else shift(p)
            continue
        dy=shift(p) if weights[i] in ('Chest','Neck') else 0
        if weights[i] not in ('Hips','Chest','Neck','LegR','LegL','ShinR','ShinL','ShoeR','ShoeL'): dy=rise
        p.y+=dy
    for _,targets in poses.values():
        for p in targets: p.y+=rise
    for name,(a,b,parent) in joints.items():
        if name.startswith(('Arm','Fore','Hand','Neck','Chest')):
            joints[name]=((a[0],a[1],a[2]+(0 if name=='Chest' else rise)),(b[0],b[1],b[2]+rise),parent)
garment_weights()
export()
