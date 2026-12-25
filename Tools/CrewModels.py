"""Build the articulated deckhands. Pass -- rifleman to export only the marine.
Coordinates in metres, Y up and Z out of the chest. One armature and one palette mesh per hand.
"""
import bpy, bmesh, sys
from mathutils import Vector as V
from math import pi, sin, cos, sqrt
from pathlib import Path

only_marine = 'rifleman' in sys.argv
root = Path(__file__).resolve().parents[1]
out = root / 'Assets/Shipwright/Resources/Hands'
studio = root.parent / 'CrewModels'
out.mkdir(parents=True, exist_ok=True)
studio.mkdir(exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.preferences.filepaths.save_version=0
sc = bpy.context.scene
X,Y,Z = V((1,0,0)), V((0,1,0)), V((0,0,1))
def world(p): return V((p[0], -p[2], p[1]))
def rgb(s): return [int(s[j:j+2],16)/255 for j in (0,2,4)]
def tint(s,k): return ''.join('%02x'%min(255,round(v*k*255)) for v in rgb(s))
palette=[]
mat=bpy.data.materials.new("Quarterdeck")
mat.use_nodes=True
texture=mat.node_tree.nodes.new("ShaderNodeTexImage")
bs=mat.node_tree.nodes.get("Principled BSDF")
bs.inputs['Roughness'].default_value=.72
mat.node_tree.links.new(texture.outputs[0],bs.inputs['Base Color'])
ink='241c21'; white='fff1cd'; linen='ecd19f'; gold='e8a749'; bright='ffdc7e'; red='b63228'; navy='233451'
blue='3d526d'; port='651d20'; leather='76422a'; boot='472e26'; hide='9d5d35'; pine='c8894a'; iron='554f4c'
def bone(name,p,q,parent=None):
    global group
    bones[name]=(world(p),world(q),parent)
    group=name

def skin(rows,colour,closed=True):
    if colour not in palette: palette.append(colour)
    start=len(points)
    n=len(rows[0])
    for r in rows:
        for v in r:
            points.append(world(v))
            owners.append(group)
    def face(f):
        faces.append(f)
        swatches.append(palette.index(colour))
    for i in range(len(rows)-1):
        for j in range(n):
            a=start+i*n+j
            b=start+i*n+(j+1)%n
            face((a,b,b+n,a+n))
    if closed:
        face(tuple(start+j for j in range(n)))
        face(tuple(len(points)-1-j for j in range(n)))

def loft(profiles,colour,x=0,z=0,n=16,warp=None):
    rows=[]
    for y,w,d,*offset in profiles:
        ring=[]
        for i in range(n):
            a=2*pi*i/n
            p=V((x+sin(a)*w,y,z+cos(a)*d+(offset[0] if offset else 0)))
            if warp: p=warp(p,a)
            ring.append(p)
        rows.append(ring)
    skin(rows,colour)

def oval(p,r,c,n=10,k=7,tilt=0):
    p=V(p)
    def warp(q,a):
        u,v=q.x-p.x,q.y-p.y
        return V((p.x+u*cos(tilt)-v*sin(tilt),p.y+u*sin(tilt)+v*cos(tilt),q.z))
    loft([(p.y+r[1]*sin(t),r[0]*cos(t),r[2]*cos(t)) for t in
        [-1.52+3.04*i/k for i in range(k+1)]],c,p.x,p.z,n,warp)

def arc(track,c,n=8,flat=1):
    rows=[]
    pts=[V(t[:3]) for t in track]
    axis=(pts[-1]-pts[0]).normalized()
    u=axis.cross(min((X,Y,Z),key=lambda a:abs(a.dot(axis)))).normalized()
    for i,(p,t) in enumerate(zip(pts,track)):
        axis=(pts[min(i+1,len(pts)-1)]-pts[max(i-1,0)]).normalized()
        v=axis.cross(u).normalized()
        u=v.cross(axis)
        rows.append([p+t[3]*(u*sin(2*pi*j/n)+flat*v*cos(2*pi*j/n)) for j in range(n)])
    skin(rows,c)

def pipe(a,b,r,c,n=8,end=None):
    arc([(*a,r),(*b,r if end is None else end)],c,n)
def block(p,w,h,d,c):
    x,y,z=p
    e=min(w,h,d)*.13
    rings=[]
    for dy,s in [(-h/2,e),(-h/2+e,0),(h/2-e,0),(h/2,e)]:
        u=w*.5-s
        v=d*.5-s
        rings.append([V((x+a,y+dy,z+b)) for a,b in
          [(-u,-v+e),(-u+e,-v),(u-e,-v),(u,-v+e),(u,v-e),(u-e,v),(-u+e,v),(-u,v-e)]])
    skin(rings,c)

def hoop(p,w,h,r,c,normal=Z,n=16):
    u=X if normal==Z else Z
    arc([(*(V(p)+u*w*sin(a)+Y*h*cos(a)),r) for a in [2*pi*j/n for j in range(n+1)]],c,6)
def button(x,y,z,r=.011):
    oval((x,y,z),(r,r,r*.55),gold,9,5)
    oval((x-.001,y+.002,z+r*.42),(r*.63,r*.63,r*.24),bright,7,4)

def head(role,h,sk,hair,marine=False):
    global group
    bone('Neck',(0,h-.115,0),(0,h+.1,.01),'Chest')
    fat=role in (1,2,4)
    age=role in (2,3,5)
    w=.129 if fat else (.105 if role in (0,3,6) else .117)
    ruddy=tint(sk,.89)
    blush=['d87f54','bc5d42','ce734c','c8714c','d87145','c4754e','cc7248'][role]
    def P(x,y,z): return (x,h+y,z)
    def stroke(path,c,n=8): arc([(x,h+y,z,r) for x,y,z,r in path],c,n)
    def ball(x,y,z,a,b,d,c,n=10,k=7,t=0): oval(P(x,y,z),(a,b,d),c,n,k,t)
    # Taper through the brow, cheekbones and chin
    loft([(h+y,s*w,d,z) for y,s,d,z in [
      (-.149,.29,.043,.067),(-.135,.57,.075,.047),(-.106,.77,.094,.023),
      (-.065,.91,.11,.001),(-.023,1,.118,-.004),(.019,.99,.123,-.01),
      (.052,1,.127,-.008),(.098,.93,.119,-.016),(.134,.73,.095,-.022),
      (.158,.44,.066,-.022),(.17,.12,.018,-.025)]],sk,n=20)
    for s in [-1,1]:
        ball(s*w,-.013,0,.028,.045,.023,sk,t=-s*.29)
        ball(s*(w+.01),-.01,.015,.011,.026,.009,blush,t=-s*.29)
        if s==1 and role in (0,1,2,3):
            hoop(P(s*(w+.007),-.062,.007),.018,.023,.004,gold)
        ball(s*w*.51,-.036,.061,.048,.035,.041,sk,14,8)
        # Recessed sockets with lids, irises and tiny catchlights
        x=s*w*.374
        eye=.016 if role==1 else .012
        y=.012 if role in (0,1) else .008
        ball(x,y,.099,.034,.022,.014,tint(sk,.76),12,6)
        ball(x,y,.104,.026,eye,.014,white,12,7)
        dx=0 if role in (0,1,5) else .006 if role==4 else -.006
        yy=y+(.004 if role==0 else 0)
        ball(x+dx,yy,.118,.009,.011,.004,'46352c',10,6)
        ball(x+dx,yy,.121,.006,.007,.003,ink,10,6)
        ball(x+dx-.002,yy+.003,.124,.002,.002,.002,'ffffff',6,4)
        stroke([(x-.027,y,.11,.0015),(x-.013,y+eye,.114,.003),
            (x+.009,y+eye+.001,.114,.003),(x+.027,y,.11,.0015)],tint(hair,.67),6)
        slope=[-.011,-.015,.009,.01,-.008,.019,.003][role]
        lift=(.014 if role in (0,1) else 0)+(.012 if s==-1 and role in (3,6) else 0)
        stroke([(s*.012,.033+lift-slope,.119,.007),(s*.034,.037+lift-slope*.4,.12,.012),
            (s*.06,.038+lift,.105,.011),(s*.087,.026+slope+lift,.079,.002)],tint(hair,.82))
        if age:
            stroke([(x-.019,-.011,.111,.001),(x,-.015,.111,.002),(x+.022,-.011,.103,.001)],ruddy,5)
    long=role in (0,3,6)
    nose=.166 if long else .153
    loft([(h+a,b,d,z) for a,b,d,z in [(-.056,.011,.013,.128),(-.044,.023,.023,nose-.02),
        (-.029,.022,.024,nose-.022),(.012,.015,.017,.12),(.05,.017,.012,.107)]],sk,n=12)
    for s in [-1,1]:
        ball(.019*s,-.044,.123,.014,.011,.014,ruddy)
        ball(.016*s,-.05,.133,.007,.004,.006,'733525',8,5)
    # Wry smiles, pursed lips and a powder-blackened open mouth
    smile=[.016,-.008,.008,-.008,.01,-.008,.01][role]
    m=.022 if role==1 else .044
    ball(0,-.081,.101,.061,.04,.023,sk)
    ball(0,-.119,.098,.054,.031,.029,sk)
    if role==1:
        ball(0,-.085,.126,.024,.021,.008,'3c2020')
    else:
        for i,c in enumerate(('974634','481e1b')):
            stroke([(t*m,-.089+smile*t*t+.004*t,.129-.008*t*t,(.007 if i==0 else .004)*(1-.6*abs(t))) for t in [-1,-.5,0,.5,1]],c,6)
        if role==0:
            stroke([(t*m,-.088+smile*t*t+.004*t,.132-.008*t*t,.005*(1-.55*abs(t))) for t in [-.85,-.4,0,.45,.9]],linen)
    # Hair cap, sideburns and curved locks
    if role!=1:
        ball(0,.054,-.048,w*1.065,.126,.115,hair,16,10)
    for s in (-1,1):
        for j in range(4):
            z=.041-j*.047
            length=.1 if role in (3,6,0) else .048
            stroke([(s*w*.76,.086,z-.01,.03),(s*w*.95,.045,z,.029),
              (s*w*1.02,-length*.7,z-.026,.023),(s*(w+.042),-length,z-.062,.002)],
              tint(hair,1+.09*(j%3)))
        if role in (1,4,5,0):
            stroke([(s*w*.9,-.005,.053,.014),(s*w*.83,-.055,.064,.022),
             (s*w*.67,-.103,.077,.028),(s*.032,-.152,.108,.013)],hair)
        if role in (1,3,5):
            stroke([(s*w*.82,-.082,.062,.018),(s*w*.56,-.128,.079,.033),
               (s*.016,-.151,.108,.031),(0,-.179,.12,.008)],hair)
        if role!=0:
            e=.028 if role in (1,2,5) else .013
            stroke([(s*.002,-.064,.126,e*.54),(s*.026,-.066,.134,e*.8),
              (s*.057,-.075,.121,e*.83),(s*.075,-.083+(s*.004),.107,e*.44),
              (s*.089,-.067,.102,.002)],tint(hair,1.09))
    if role in (0,3,6):
        for s in [-1,1]:
            stroke([(s*.07,.099,.055,.026),(s*.1,.079,.067,.022),(s*.098,-.004,.06,.011),(s*.115,-.04,.039,.001)],hair)
        ball(0,-.136,.11,.038,.026,.022,hair)
        stroke([(0,-.132,.117,.03),(.004,-.16,.126,.023),(.014,-.198 if role==3 else -.17,.13,.001)],hair)
    if role==1:
        ball(0,.035,-.057,.132,.14,.11,hair,14,8)
        for j in range(-3,4):
            stroke([(j*.024,.096,-.003,.034),(j*.039,.151,-.053,.022),(j*.039+.044,.19,-.062,.001)],hair)
        ball(0,-.151,.105,.083,.058,.047,hair)
        ball(0,-.084,.152,.021,.015,.004,ink)
        for i in range(10):
            a=(i-4.5)*.32
            stroke([(.081*sin(a),.094*cos(a)+.023,-.019,.03),(.135*sin(a),.147*cos(a)+.037,-.009,.022),
              (.164*sin(a)+.024,.18*cos(a)+.052,.024,.014),(.192*sin(a),.209*cos(a)+.058,.033,.001)],hair)
    if role==5:
        for j in range(5):
            stroke([(-.08,.102,-.086+j*.03,.021),(.09,.159-j*.012,-.075+j*.028,.029),(.19,.117-j*.013,-.059+j*.02,.021),
                    (.29-j*.017,.143-j*.023,-.026,.001)],tint(hair,1+.055*j))
    if role==3:
        for s in [-1,1]:
            hoop(P(s*.045,-.011,.143),.034,.025,.0028,bright,n=22)
            pipe(P(s*.078,-.006,.141),P(s*.112,.019,.008),.0028,gold)
        pipe(P(-.014,-.004,.145),P(.014,-.004,.145),.003,bright)
    if role==6:
        pipe(P(.128,.022,0),P(.135,.069,.151),.006,'eda331')
        pipe(P(.135,.069,.151),P(.137,.074,.168),.006,linen,end=.001)
        for i in range(-2,3):
            stroke([(i*.033,.139,-.055,.039),(i*.035+.025,.139,.075,.036),
                (i*.038+.05,.094,.098,.025),(i*.04+.014,.048,.116,.001)],hair)
    if marine:
        # Cloth mitre, a turned-up yellow front and an embroidered anchor.
        loft([(h+.052,.145,.148),(h+.136,.154,.155),(h+.245,.129,.128,-.016),
              (h+.342,.084,.082,-.045),(h+.39,.029,.043,-.061)],red,n=22)
        ball(0,.393,-.061,.032,.03,.031,white)
        loft([(h+.048,.151,.151),(h+.059,.159,.16),(h+.119,.16,.163),
              (h+.13,.154,.159)],gold,n=24)
        loft([(h+.065,.13,.033),(h+.172,.132,.038),(h+.268,.103,.033),
              (h+.323,.06,.028),(h+.351,.014,.016)],bright,z=.124,n=18)
        for s in (-1,1):
            stroke([(s*.112,.079,.146,.008),(s*.118,.17,.143,.007),
                    (s*.09,.261,.144,.007),(0,.343,.143,.007)],red)
            stroke([(0,.119,.166,.01),(s*.054,.14,.163,.009),(s*.072,.171,.162,.003)],navy)
        hoop(P(0,.247,.164),.021,.021,.007,navy)
        pipe(P(0,.121,.166),P(0,.231,.166),.01,navy)
        pipe(P(-.05,.203,.165),P(.05,.203,.165),.009,navy)
    elif role in (0,2,4):
        c=[red,None,'bb791e',None,navy][role]
        loft([(h+.05,w+.012,.143),(h+.11,w+.01,.136),(h+.16,w*.76,.114,-.025),
              (h+.187,.064,.088,-.046),(h+.195,.021,.028,-.064)],c,n=20)
        loft([(h+.036,w+.018,.144),(h+.048,w+.024,.148),(h+.079,w+.021,.145),(h+.09,w+.016,.14)],tint(c,1.18),n=22)
        if role==0:
            for j in range(2):
                stroke([(-.085,.072,-.05,.02),(-.164,.048,-.11,.032),(-.185,-.055+j*.052,-.096,.023),(-.236,-.126+j*.09,-.101,.006)],red)
            # Gull
            ball(0,.238,-.029,.056,.053,.108,'fff9de')
            for s in [-1,1]: ball(s*.042,.246,-.048,.023,.032,.116,'92a5b6')
            ball(0,.288,.046,.044,.045,.045,'fff9de')
            pipe(P(0,.282,.075),P(.006,.279,.146),.018,gold,end=.003)
            for s in [-1,1]:
                ball(s*.033,.297,.068,.006,.006,.007,ink,8,5)
    if role in (3,5):
        felt='352a28' if role==3 else '192032'
        ball(0,.128,-.01,.151,.131,.157,felt,18,9)
        def brim(p,a):
            t=(.5-.5*cos(3*a))**.72
            f=max(0,(p.y-h-.066)/.1)
            return p+V((sin(a)*.048*t*f,(t-.5)*.116*min(1,f),cos(a)*.038*t*f))
        loft([(h+.072,.128,.139),(h+.079,.193,.197),(h+.161,.239,.226),(h+.173,.235,.222)],felt,n=48,warp=brim)
        loft([(h+.162,.24,.227),(h+.175,.241,.226),(h+.18,.234,.219)],gold if role==5 else '94613b',n=48,warp=brim)

def costume(r,w,h,sk,marine=False):
    global group
    # Boot soles, turned cuffs and loose work trousers
    pants=['644833','463434','5f483b','513b30','ceac78','eee0bd','cbad84'][r]
    for s in [-1,1]:
        a=s*w*.52
        side='R' if s>0 else 'L'
        x=a+s*.041
        bone('Leg'+side,(a,.831,0),(x,.44,.023),'Hips')
        loft([(.398,.069,.073),(.428,.084,.092,.009),(.46,.108,.105,.017),(.484,.095,.096,.012),(.514,.11,.109,.013),
              (.59,.109,.113),(.706,.109,.111),(.781,.103,.117),(.838,.092,.106)],pants,a,n=14,
             warp=lambda p,t:p+X*(x-a)*(.838-p.y)/.44)
        if (r in (0,1,4,6) and s<0):
            block((x,.551,.129),.086,.104,.026,tint(pants,.78))
            for j in range(4):
                for b in (-1,1): pipe((x+.038*b,.496+.027*j,.14),(x+.04*b,.507+.027*j,.14),.0025,linen,5)
        bone('Shin'+side,(x,.44,.023),(x,.116,0),'Leg'+side)
        y=.376 if r in (1,3,5) else .217
        loft([(.102,.064,.067),(.273,.076,.083),(.371,.082,.086,.016),(.444,.074,.08,.022)],tint(pants,.85),x,n=12)
        loft([(.065,.079,.098),(.126,.081,.094),(.177,.073,.081),(y,.092,.1)],boot,x,n=14)
        loft([(y-.055,.092,.095),(y-.046,.103,.104),(y+.025,.116,.114),(y+.031,.111,.109)],'674433',x)
        bone('Shoe'+side,(x,.116,0),(x,.057,.155),'Shin'+side)
        for i,co in enumerate((ink,boot)):
            profile=[(.005,.092,.153,.051),(.015,.095,.159,.053),(.039,.096,.161,.055)] if not i else [
                (.033,.093,.16,.054),(.069,.095,.154,.051),(.099,.087,.14,.043),(.127,.077,.106,.013),(.152,.073,.081,.004)]
            loft(profile,co,x,n=16)
        loft([(.118,.082,.107,.012),(.128,.09,.113,.012),(.159,.088,.102,.01),(.168,.08,.095)],leather,x)
        block((x,.143,.133),.064,.04,.014,gold)
        block((x,.143,.141),.045,.025,.009,boot)
    group='Hips'
    loft([(.723,.171,.122),(.769,.217,.142),(.893,w*.86,.145)],pants)
    bone('Chest',(0,.839,0),(0,h-.112,0),'Hips')
    broad=r in (1,2,4)
    d=.211 if broad else .147
    cloth=[linen,'d4b48b',blue,'653f2f',linen,'eed7ac',navy][r]
    vest=['46503b',boot,leather,'29433b',navy,navy,hide][r]
    if marine:
        vest=red
        cloth=bright
    neck=h-.14
    pipe((0,neck-.08,0),(0,h-.038,0),.089,sk,14,.081)
    profile=[(.799,w*.83,d*.9),(.922,w*.98,d, .014),(1.028,w,d*1.04,.015),
            (neck-.135,w*1.03,d*.91),(neck-.051,w,.126),(neck-.016,w*.77,.097),(neck+.014,.094,.087)]
    loft(profile,cloth,n=22)
    if r in (2,6):
        # Wrapped ochre leather smith's apron
        fabric=hide if r==6 else '885032'
        # A curved apron with a flared hem and shoulder tabs.
        rows=[]
        for y,width,front in [(.533,.98,.037),(.557,1.02,.038),(.852,1.02,.024),(.965,.91,.027),
                              (1.116,.78,.036),(1.29,.66,-.005),(1.319,.61,-.01)]:
            rows.append([V((w*width*j/9,y,d+front+(.056 if r==6 and y>1.2 else 0)-.047*(j/9)**2-b))
               for b in (0,.026) for j in (range(-9,10) if b==0 else range(9,-10,-1))])
        skin(rows,fabric)
        for row in [rows[1],rows[-2]]:
            arc([(*p,.0055) for p in row[:19]],tint(fabric,1.26))
        for s in [-1,1]:
            arc([(*row[0 if s<0 else 18],.006) for row in rows],leather)
            arc([(s*w*.55,1.254,d+.025,.026),(s*w*.57,1.352,d+.02,.025),(s*w*.59,neck-.028,.101,.024),(s*w*.61,neck-.018,-.038,.023)],leather)
            button(s*w*.55,1.29,d+.019)
        loft([(.886,w+.017,d+.047),(.956,w+.017,d+.046)],leather)
        for j in range(-3,4): button(j*.043,.92,d+.052-.004*j*j,.006)
        block((0,1.107,d+.064),.224,.018,.026,leather)
        block((0,1.034,d+.048),.214,.165,.025,tint(leather,1.24))
        metal=iron if r==2 else 'b49d78'
        block((-.05,1.144,d+.071),.023,.107,.023,metal)
        pipe((-.053,1.19,d+.071),(.078,1.222,d+.071),.014,metal)
        pipe((.074,1.082,d+.053),(.081,1.196,d+.053),.009,gold)
        if r==6:
            pipe((0,.686,d+.046),(0,.824,d+.046),.01,ink)
            hoop((0,.819,d+.046),.016,.016,.006,ink)
            arc([(-.068,.756,d+.046,.011),(0,.69,d+.046,.012),(.068,.756,d+.046,.011)],ink)
        for b in (-1,1):
            if b==-1: continue
            pipe((b*w*.95,.963,d*.85),(b*(w+.043),.66,d*.86),.019,pine)
            pipe((w-.046,.66,d*.86),(w+.135,.66,d*.86),.052,pine,10)
    else:
        # Curved lapels, long tails on the officer and physician.
        long=r in (3,5)
        for s in [-1,1]:
            rows=[]
            base=([(.48,w*1.46,d*1.51),(.502,w*1.45,d*1.5),(.68,w*1.35,d*1.44),(.784,w*1.28,d*1.35)] if long else [])+profile[:-1]
            for i,(y,a,b,*off) in enumerate(base):
                start=(.43-(y-.48)*.79) if y<.8 else .12+max(0,y-neck+.26)*1.39
                if long and .79<y<.83: a=w*1.27; b=d*1.34
                if not long and y<.83: y=.856
                ring=[]
                for j in list(range(13))+list(reversed(range(13))):
                    ang=start+(pi+.025-start)*j/12
                    rad=.021 if len(ring)<13 else .003
                    power=.69 if long and y<.84 else 1
                    c=cos(ang)
                    ring.append(V((s*max(0,sin(ang))**power*(a+rad),y,(off[0] if off else 0)+(1 if c>0 else -1)*abs(c)**power*(b+rad))))
                rows.append(ring)
            skin(rows,vest)
            edge=gold if r==5 else tint(vest,1.36)
            arc([(*row[0],.007) for row in rows],edge)
            arc([(*p,.006) for p in rows[0][:13]],edge)
            if r in (0,1):
                arc([(s*.086,neck+.006,.052,.036),(s*.12,neck-.029,.102,.049),(s*.085,neck-.134,d+.028,.005)],linen)
                pipe((s*.046,neck,.081),(s*.01,neck-.18,d+.021),.011,tint(sk,.75),end=.004)
            for j in range(4):
                p=rows[-2][0].lerp(rows[-4][0],.22*j)
                button(p.x+s*.023,p.y,p.z+.012,.009)
            for row in rows:
                p=row[1]
                if p.y<.9 or p.y>neck-.035: continue
                button(p.x,p.y,p.z+.004,.014 if r==5 else .01)
            if r==5:
                pipe((.088*s,neck-.015,.105),(.168*s,neck-.148,.146),.04,linen,end=.007)
        if r in (0,1):
            loft([(.817,w+.029,d+.036),(.851,w+.04,d+.052),(.89,w+.038,d+.053),(.917,w+.028,d+.044)],red,n=20)
            arc([(.145,.901,d+.027,.046),(.194,.779,d+.041,.046),(.167,.596,d+.039,.027)],red,8,.49)
        else:
            loft([(.851,w+.025,d+.04),(.878,w+.041,d+.047),(.926,w+.036,d+.042)],boot)
            block((.007,.897,d+.049),.091,.068,.017,gold)
            block((.007,.897,d+.057),.066,.044,.01,boot)
        if r in (3,4,5):
            tie=white if r==5 else port
            loft([(neck-.046,.11,.131),(neck,.142,.14),(neck+.042,.124,.108)],tie)
            oval((0,neck-.026,.142),(.038,.044,.044),tie)
            arc([(.004,neck-.04,.149,.03),(-.02,neck-.138,d+.02,.052),(.013,neck-.228,d+.037,.033)],tie,9,.45)
        if r==1:
            arc([(-.14,.798,d*.73,.016),(-.086,.748,d,.031),(-.012,.741,d+.038,.043),(.077,.792,d+.032,.065)],gold)
            pipe((.068,.782,d+.034),(.097,.798,d+.034),.068,leather)
        if marine:
            # Buff shoulder belt and a leather cartridge box on the right hip.
            arc([(-.163,neck-.14,-.119,.038),(-.146,neck-.012,-.036,.038),
                 (-.126,neck-.01,.079,.038),(-.079,neck-.126,.174,.038),
                 (.073,1.108,.193,.038),(.205,.906,.121,.038),(.246,.838,.026,.038)],linen,10,.34)
            block((.25,.789,.03),.121,.184,.259,boot)
            block((.31,.811,.03),.031,.122,.262,leather)
            pipe((.325,.796,.03),(.335,.796,.03),.018,gold)
        elif r==5:
            pipe((.182,.91,.124),(.311,.328,-.078),.021,boot,end=.012)
            pipe((.162,1.054,.164),(.19,.884,.123),.017,gold)
            hoop((.192,.972,.153),.05,.077,.009,gold)
    for s in (-1,1):
        side='R' if s>0 else 'L'
        elbow=neck-.339
        sh=V((s*w,neck-.083,0))
        e=V((s*(w+.092),elbow,.005))
        wrist=e+V((.006*s,-.237,.092))
        bone('Arm'+side,sh,e,'Chest')
        sleeve=vest if r in (3,5) else cloth
        a=.103 if broad else .081
        arc([(*(sh+Y*.062),a*.43),(*(sh+Y*.044),a*.79),(*sh,a),(*sh.lerp(e,.44),a*1.08),(*sh.lerp(e,.83),a),(*e,a*.78)],sleeve,14)
        arc([(*(e+Y*.051),a*1.03),(*(e+Y*.017),a*1.13),(*(e-Y*.007),a*1.09)],red if marine else tint(sleeve,1.14),14)
        bone('Fore'+side,e,wrist,'Arm'+side)
        fore=sleeve if r in (3,5) else sk
        arc([(*(e+Y*.035),a*.72),(*e,a*.79),(*e.lerp(wrist,.3),a*.84),(*wrist,a*.49)],fore,14)
        if r in (3,5):
            arc([(*e.lerp(wrist,.58),a*.89),(*wrist,a*.77)],bright if marine else sleeve,12)
            arc([(*e.lerp(wrist,.89),a*.79),(*(wrist-Y*.013),a*.7)],linen)
        bone('Hand'+side,wrist,wrist-Y*.124,'Fore'+side)
        palm=wrist+V((0,-.056,.013))
        oval(palm,(.046,.078,.055),sk)
        for j in range(4):
            p=palm+Z*(j-1.5)*.024
            arc([(*p,.016),(*(p-Y*.047),.016),(*(p-s*X*.028-Y*.074),.013),
                 (*(p-X*s*.049-Y*.062),.007)],sk,7)
        pipe(palm+Z*.042+Y*.024,palm+Z*.041-s*X*.055-Y*.026,.023,sk,9,.016)
        if r==3 and s==-1: bottle(palm+X*.036)
        if r==4 and s==-1: oval(palm+X*.078+Z*.07,(.089,)*3,'34313b',14,10)
        if r==1 and s==-1: oval(palm+X*.059+Z*.074,(.093,)*3,'373640',14,10)
        if r==6 and s==-1:
            p=palm+Z*.081
            loft([(p.y-.038,.041,.04),(p.y+.028,.066,.062),(p.y+.043,.061,.057)],white,p.x,p.z,14)
            pipe(p+Y*.019,p+Y*.023,.066,navy,14)
            hoop(p-Z*.064,.021,.024,.005,white,X)

def bottle(p):
    x,y,z=p
    loft([(y+a,b,b) for a,b in [(-.227,.054),(-.215,.074),(-.084,.074),(-.062,.068),
        (-.041,.032),(-.024,.026),(.071,.023),(.077,.03),(.089,.028)]],'662d17',x,z,16)
    pipe(p+Y*.089,p+Y*.12,.022,pine,10,.025)
    for s in (-1,1): pipe(p+Y*(.056*s),p+Y*(.056*s+.009),.029,gold,14)
    pipe(p-Y*.187,p-Y*.094,.0755,'f8dea0',20)
    # Raised lettering follows the label around the bottle
    for char,ox in zip(['R','U','M'],[-.041,0,.041]):
        shape={'R':[[(-1,-1),(-1,1),(.33,1),(1,.56),(.48,.1),(-1,.1)],[(0,.1),(1,-1)]],
               'U':[[(-1,1),(-1,-.66),(0,-1),(1,-.66),(1,1)]],
               'M':[[(-1,-1),(-1,1),(0,0),(1,1),(1,-1)]]}[char]
        for line in shape:
            arc([(x+.078*sin((ox+u*.014)/.077),y-.139+v*.023,z+.078*cos((ox+u*.014)/.077),.0038) for u,v in line],ink,6)

models=[]
for r,name in enumerate(['Sailor','Gunner','Shipwright','Physician','BritishGunner','Captain','BritishShipwright','BritishRifleman']):
    points=[]; owners=[]; faces=[]; swatches=[]; bones={}
    sk=['dc905d','c2784d','dd9463','d28a54','df915b','d89469','d68a58','dc905d'][r]
    hair=['9b5b2a','392320','e5cba4','583024','ac5420','cfc0ac','4b2d20','4b2d20'][r]
    width=[.193,.295,.238,.19,.268,.223,.197,.218][r]
    height=[1.677,1.641,1.532,1.732,1.602,1.749,1.67,1.686][r]
    bone('Hips',(0,.825,0),(0,.96,0))
    if name=='BritishRifleman':
        original=len(palette)
        costume(5,width,height,sk,marine=True)
        head(4,height,sk,hair,marine=True)
        assert len(palette)==original, palette[original:]
    else:
        costume(r,width,height,sk)
        head(r,height,sk,hair)
    m=bpy.data.meshes.new(name)
    m.from_pydata(points,[],faces)
    m.materials.append(mat)
    m.update()
    uv=m.uv_layers.new(name='Paint')
    for f,i in zip(m.polygons,swatches):
        f.use_smooth=True
        for j in f.loop_indices: uv.data[j].uv=((i%16+.5)/16,(i//16+.5)/16)
    bm=bmesh.new()
    bm.from_mesh(m)
    bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
    if name=='BritishRifleman':
        bmesh.ops.triangulate(bm,faces=[f for f in bm.faces if len(f.verts)>4])
    for edge in bm.edges:
        if edge.calc_face_angle(0) > 1.06: edge.smooth=False
    bm.to_mesh(m)
    bm.free()
    obj=bpy.data.objects.new(name,m)
    sc.collection.objects.link(obj)
    arm=bpy.data.armatures.new(name+' joints')
    rig=bpy.data.objects.new(name+' Rig',arm)
    sc.collection.objects.link(rig)
    bpy.context.view_layer.objects.active=rig
    bpy.ops.object.mode_set(mode='EDIT')
    for joint,(a,b,parent) in bones.items():
        boneObj=arm.edit_bones.new(joint)
        boneObj.head=a
        boneObj.tail=b
        if parent: boneObj.parent=arm.edit_bones[parent]
        obj.vertex_groups.new(name=joint).add([i for i,g in enumerate(owners) if g==joint],1,'REPLACE')
    bpy.ops.object.mode_set(mode='OBJECT')
    obj.modifiers.new("Pose",'ARMATURE').object=rig
    obj.parent=rig
    models.append((obj,rig))
    print(name,len(points),sum(len(f)-2 for f in faces),'triangles')
tools=[]
for tool in ['Mallet','Pail']:
    points=[]; owners=[]; faces=[]; swatches=[]
    if tool=='Mallet':
        pipe((0,-.103,0),(0,.303,0),.022,leather,10,.016)
        pipe((0,.292,-.114),(0,.292,.114),.065,pine,12)
        for s in (-1,1): pipe((0,.292,s*.074),(0,.292,s*.094),.066,iron,12)
    else:
        arc([(.144*cos(a),-.164+.16*sin(a),0,.009) for a in [pi*j/16 for j in range(17)]],iron)
        loft([(-.408,.117,.117),(-.154,.15,.15),(-.15,.142,.142),(-.19,.134,.134)],pine)
        for y,rad in [(-.389,.124),(-.188,.151)]:
            pipe((0,y,0),(0,y+.021,0),rad,iron,16,rad+.002)
        pipe((0,-.147,0),(0,-.145,0),.131,'219ba5',16)
    m=bpy.data.meshes.new(tool)
    m.from_pydata(points,[],faces)
    m.materials.append(mat)
    m.update()
    uv=m.uv_layers.new(name='Paint')
    for f,i in zip(m.polygons,swatches):
        for j in f.loop_indices: uv.data[j].uv=((i%16+.5)/16,(i//16+.5)/16)
    bm=bmesh.new()
    bm.from_mesh(m)
    bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
    bm.to_mesh(m)
    bm.free()
    part=bpy.data.objects.new(tool,m)
    sc.collection.objects.link(part)
    tools.append(part)
assert len(palette)<256
# All crew use one 256-swatch palette. UVs sample the centre of a cell.
assert len(palette)>0
size=256
atlas=bpy.data.images.new('Quarterdeck',width=size,height=size,alpha=False)
import numpy as np
im=np.ones((16,16,4),dtype=np.float32)
for i,c in enumerate(palette): im[i//16,i%16,:3]=rgb(c)
atlas.pixels.foreach_set(im.repeat(size//16,0).repeat(size//16,1).ravel())
atlas.filepath_raw=str(out/'Quarterdeck.png')
atlas.file_format='PNG'
if not only_marine: atlas.save()
atlas.pack()
texture.image=atlas
for part in tools:
    if only_marine: continue
    bpy.ops.object.select_all(action='DESELECT')
    part.select_set(True)
    bpy.ops.export_scene.fbx(filepath=str(out/(part.name+'.fbx')),use_selection=True,axis_forward='-Z',
        axis_up='Y',apply_scale_options='FBX_SCALE_UNITS',bake_anim=False,path_mode='STRIP')
    part.hide_set(True)
    part.hide_render=True
for i,(obj,rig) in enumerate(models):
    if obj.name in ('Sailor','Gunner','Shipwright','Physician'): continue  # JackalGunner.py owns these.
    if only_marine and obj.name!='BritishRifleman': continue
    bpy.ops.object.select_all(action='DESELECT')
    bpy.context.view_layer.objects.active=rig
    obj.select_set(True);rig.select_set(True)
    # Unity binds the shared palette. Keep local texture paths out of the new FBX.
    if obj.name=='BritishRifleman': texture.image=None
    bpy.ops.export_scene.fbx(filepath=str(out/(obj.name+'.fbx')),use_selection=True,axis_forward='-Z',
        axis_up='Y',apply_scale_options='FBX_SCALE_UNITS',use_mesh_modifiers=True,
        add_leaf_bones=False,bake_anim=False,path_mode='STRIP')
    rig.location.x=(i-3)*1.12
bpy.ops.object.select_all(action='DESELECT')
for screen in bpy.data.screens:
    for area in screen.areas:
        if area.type=='VIEW_3D':
            s=area.spaces.active
            s.shading.type='SOLID'; s.shading.color_type='TEXTURE';s.shading.show_cavity=True
            s.overlay.show_overlays=False
            s.region_3d.view_distance=5.2
            s.region_3d.view_location=(0,0,1)
            s.region_3d.view_rotation=(.7071,.7071,0,0)
            s.region_3d.view_perspective='ORTHO'
texture.image=atlas
if not only_marine: bpy.ops.wm.save_as_mainfile(filepath=str(studio/'Crew.blend'))
