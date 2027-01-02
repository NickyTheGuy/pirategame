"""Blender 5.3, background. Recut all twenty civilian outfits around the bare 02U master."""
from pathlib import Path
from math import sin,cos,pi,exp
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from mathutils.geometry import barycentric_transform
import bpy, numpy as np,sys,struct,zlib

root=Path.cwd()
args=sys.argv[sys.argv.index('--')+1:]
source=Path(args[0]) if args else root/'GoldenAgeCrew/Wardrobe/CrewBases/Game/Crew-Bases.blend'
out=(root/args[1]).resolve() if len(args)>1 else root/'Assets/Resources'
out.mkdir(exist_ok=True,parents=True)
bpy.ops.wm.open_mainfile(filepath=str(source))
bpy.context.preferences.filepaths.save_version=0
body=bpy.data.objects['Body']
rig=bpy.data.objects['PirateMaster']
rig.animation_data_clear()
for b in rig.pose.bones:b.matrix_basis.identity()
rig.data.pose_position='REST'
bones=[b.name for b in rig.data.bones]
assert len(bones)==65 and 'FemaleFit' in body.data.shape_keys.key_blocks
# No pirate clothing, surfaces, textures or garment donors enter the cut.
for obj in list(bpy.data.objects):
    if obj!=body and obj!=rig:bpy.data.objects.remove(obj,do_unlink=True)
norm=body.data
verts=[v.co.copy() for v in norm.vertices]
female=np.array([list(x.co-y.co) for x,y in zip(norm.shape_keys.key_blocks['FemaleFit'].data,norm.vertices)])
links=np.zeros((len(verts),len(bones)))
for v in norm.vertices:
    for g in v.groups:links[v.index,bones.index(body.vertex_groups[g.group].name)]=g.weight
tri=np.array([list(t.vertices) for t in norm.loop_triangles])
shell=BVHTree.FromPolygons(verts,tri,all_triangles=True)
xyz=[Vector(v) for v in np.eye(3)]
# Base linen, wool, oil tanned leather, dull brass, pitch, faded dyes.
hexes="""ead9b8 bda982 f8edcd 706047 39271e 774631 a57045 ddab58
393834 534434 2b485d 486c79 839998 8f4b38 be753b 775242
242c37 36435b 526576 7a8490 344b45 537664 8c9163 c59b51
552d2b 81362e a65644 d58d5f 4b3547 654955 866049 693627
454029 64643d 394454 73593d c0a679 ceab77 b7ab94 947958
33434b 3b655b 518586 8d9fa0 d4c6aa 8a785c 904435 b98847
e0cea4 bfac89 7a6957 5f362d 2c2724 995d38 c99564 e4c583
534434 956049 987144 354e59 473638 8a9b88 6a7667 171e26""".split()
pal=np.array([list(bytes.fromhex(c)) for c in hexes],float)
def weave():
    size=1024
    y,x=np.indices((size,size))
    key=(y//128)*8+(x//128)
    l=(x%128)/128
    t=(y%128)/128
    rng=np.random.default_rng(1710)
    n=rng.normal(0,.027,x.shape)
    f=.96+n+.022*np.sin(2*x+np.sin(.16*y))+.019*np.cos(2*y)+.009*np.sin((x-y)*1.7)
    # Sun-bleached folds, highlights on ridges, grime on turned edges.
    f+=.03*np.sin(t*12+l*6)+.037*np.cos(17*l+t*.5)+.042*np.cos(31*l+np.sin(t*16))
    folds=np.sin(56*l+1.85*np.sin(6*t+.2*key)+5*t)
    f+=.054*folds-.095*(.5-.5*folds)**6
    f-=.06*np.cos(15*t+7*np.sin(l*5))**8
    f-=.09*np.exp(-36*np.minimum(t,1-t))
    f-=.065*np.exp(-60*np.minimum(l,1-l))
    # Every stripe is woven into the new merchant atlas.
    stripe=(key>=48)&(key<52)
    f[stripe]*=np.where((x[stripe]+.4*np.sin(y[stripe]*.2))%15<3,.70,1.04)
    rgb=(pal[key]*f[:,:,None]).clip(0,255).astype('uint8')[::-1]
    def chunk(n,raw):return struct.pack('>I',len(raw))+n+raw+struct.pack('>I',zlib.crc32(n+raw))
    (out/'TradeWeave.png').write_bytes(b'\x89PNG\r\n\x1a\n'+chunk(b'IHDR',struct.pack('>2I5B',size,size,8,2,0,0,0))+chunk(b'IDAT',zlib.compress(b''.join(b'\0'+r.tobytes() for r in rgb)))+chunk(b'IEND',b''))
weave()
mat=bpy.data.materials.new('Merchant homespun')
if not mat.use_nodes:mat.use_nodes=True
texture=mat.node_tree.nodes.new('ShaderNodeTexImage')
texture.image=bpy.data.images.load(str(out/'TradeWeave.png'))
mat.node_tree.links.new(texture.outputs[0],mat.node_tree.nodes['Principled BSDF'].inputs['Base Color'])
def grid(m,n,fn,col,flip=False,soft=True):
    start=len(V)
    for j in range(n+1):
        for i in range(m+1):
            u=i/m;v=j/n
            V.append(fn(u,v))
            K.append(tag)
            UV.append(((col%8+.075+.85*u)/8,(col//8+.075+.85*v)/8))
            if not (i and j):continue
            a=len(V)-1
            F.append((a-m-2,a-m-1,a,a-1)[::-1] if flip else (a-m-2,a-m-1,a,a-1))
            softs.append(soft)
def shellwork(profile,col,m=24,fold=0,span=(0,2*pi),side=0,arch=0):
    # Ring is z, radius across, radius in depth, and optional x/y offset.
    def surface(u,v):
        j=round((len(profile)-1)*v)
        z,rx,ry,*c=profile[j]
        a=span[0]+(span[1]-span[0])*u
        rr=1+fold*(.52*sin(a*11+v*2)+.34*sin(a*7-v*1.9)+.29*sin(a*17+v*5))
        x=rx*sin(a)*rr+(c[0] if c else 0)
        y=-ry*cos(a)*rr+(c[1] if len(c)>1 else .003)
        if side:
            taper=.94-.082*min(1,max(0,(z-.21)/.2))
            return (side*z,y*taper,1.402-x*taper)
        return (x,y,z+arch*sin(a)**2)
    grid(m,len(profile)-1,surface,col,side<0)
def band(z,rx,ry,height,col,cx=0,cy=.003,side=0,arch=0,detail=.003):
    shellwork([(z-height*.5,rx-detail,ry-detail,cx,cy),(z-height*.37,rx,ry,cx,cy),(z+height*.37,rx,ry,cx,cy),(z+height*.5,rx-detail,ry-detail,cx,cy)],col,22 if not side else 16,side=side,arch=arch)
def ball(x,y,z,w,d,h,col,m=10):
    shellwork([(z+h*sin(a),w*cos(a),d*cos(a),x,y) for a in np.linspace(-1.55,1.55,7)],col,m)
def strip(points,width,col):
    q=[Vector(p) for p in points]
    frames=[]
    for j,p in enumerate(q):
        axis=(q[min(j+1,len(q)-1)]-q[max(j-1,0)]).normalized()
        ref=Vector((0,1,0)) if abs(axis.y)<.95 else Vector((1,0,0))
        a=axis.cross(ref).normalized()
        b=axis.cross(a)
        frames.append((p,width*a,width*b))
    def rail(u,v):
        p,a,b=frames[round((len(q)-1)*v)]
        return p+cos(2*pi*u)*a+sin(2*pi*u)*b
    grid(6,len(q)-1,rail,col)
def plate(x,y,z,w,h,col):
    grid(1,1,lambda u,v:(x+(u-.5)*w,y,z+(v-.5)*h),col)
def legs(kind,cloth,sock,tape,shoe):
    global tag
    for s in (-1,1):
        tag='leg'+str(s)
        # Low leather quarters, layered sole, a separate heel, latchets or bow.
        cx=.146*s
        for rr,z0,z1,c in [(1,.005,.026,52),(.98,.026,.033,6)]:
            shellwork([(z,.072*rr*r,.153*rr*r,cx+.01*s,-.078) for z,r in [(z0,.974),(z0+.004,1),(z1,1)]],c,22)
        shellwork([(.032,.07,.15,cx+.01*s,-.078),(.055,.071,.149,cx+.01*s,-.078),(.079,.066,.136,cx+.01*s,-.067),(.092,.059,.114,cx,-.049),(.126,.052,.072,cx,-.013),(.135,.049,.066,cx,-.012)],shoe,22)
        band(.127,.055,.076,.013,4,cx,-.016)
        for a in [-1,1]:
            strip([(cx+a*.047,-.104,.096),(cx+a*.018,-.116,.102),(cx,-.113,.112)],.008,6 if shoe==4 else 4)
        if kind%2:ball(cx,-.119,.112,.017,.008,.011,7)
        else:strip([(cx-.027,-.121,.107),(cx+.027,-.121,.107),(cx+.027,-.114,.124),(cx-.027,-.114,.124),(cx-.027,-.121,.107)],.004,55)
        cx=.136*s
        shellwork([(.075,.038,.051,.145*s,0),(.15,.046,.057,.142*s,-.009),(.22,.047,.052,.14*s,0),(.31,.063,.069,cx,.011),(.39,.069,.083,cx,.018),(.477,.065,.076,.129*s,.013),(.56,.074,.083,.122*s,0),(.61,.079,.088,.115*s,0)],sock,18,.012)
        band(.418,.071,.085,.025,sock,.133*s,.016)
        band(.398,.07,.085,.009,tape,.134*s,.016)
        low=[.485,.436,.528,.478,.397][kind]
        wide=[.074,.126,.088,.105,.12][kind]
        band(low,.003+wide,.018+wide,.026,tape,s*.123,.007)
        shellwork([(low,.003+wide,.018+wide,s*.123,.007),(low+.032,wide+.005,wide+.024,s*.122,.008),
            (.599,wide*.54+.06,wide*.36+.08,s*.115,.005),(.661,.114,.133,s*.106,0),
            (.746,.116,.146,s*.103,0),(.804,.118,.153,s*.094,.004),(.876,.115,.155,s*.09,.004),
            (.961,.096,.138,s*.086,0),(1,.09,.126,s*.08,0)],cloth,24,.049)
        if kind in (1,3,4):
            # Mending at a worn thigh, edged with visible linen stitches.
            if s==(1 if kind==3 else -1):
                def patch(u,v):
                    a=.86*(u-.5)+s*.37
                    z=.615+.11*v+.018*(u-.5)
                    return (.11*s+.123*sin(a),-.154*cos(a),z)
                grid(5,6,patch,39 if cloth in (48,49) else 50)
                for j in range(5):
                    for v in (.03,.97):strip([patch(j*.19+.04,v),patch(j*.19+.15,v)],.0019,1)
        else:
            for j in range(3):ball(.199*s,.001,.519+j*.021,.007,.009,.008,7)
    tag='hip'
    shellwork([(.783,.181,.138),(.84,.211,.161),(.912,.207,.169),(.981,.19,.153),(1.023,.175,.143)],cloth,28,.026)
def sleeves(mode,linen,coat,edge):
    global tag
    for s in (-1,1):
        tag='arm'+str(s)
        sleeve=coat if mode in (0,4) else linen
        short=mode in (1,3)
        profile=[(.137,.068,.084),(.185,.084,.098),(.222,.092,.099),(.277,.09,.084),(.333,.085,.08),(.367,.084,.077)]
        if short:
            # Finish the turned sleeve above the elbow's bend weights so the
            # fold stays together when the forearm comes up under the gun.
            profile=profile[:4]+[(.302,.088,.092),(.325,.087,.093),(.341,.085,.091),
                (.351,.078,.084),(.352,.06,.065)]
            band(.316,.098,.102,.043,linen,side=s)
            band(.302,.099,.104,.007,edge,side=s)
            band(.341,.092,.098,.02,linen,side=s)
        else:
            profile+=[(.394,.082,.079),(.442,.074,.072),(.482,.083,.082),(.531,.072,.074),(.57,.065,.066),(.604,.056,.058)]
            band(.61,.054,.054,.056,linen,side=s)
            band(.636,.05,.051,.012,edge,side=s)
            shellwork([(.634,.049,.051),(.641,.048,.05),(.643,.028,.03)],linen,16,side=s)
            if mode in (0,4):
                shellwork([(.502,.085,.085),(.52,.085,.085),(.594,.073,.071),(.604,.066,.063),(.603,.047,.048)],edge,18,.018,side=s)
                band(.511,.086,.086,.012,sleeve,side=s)
                for j in range(3):ball(s*(.526+.025*j),-.070+.005*j,1.402,.007,.007,.007,7)
        shellwork(profile,sleeve,20,.035 if mode==0 else .062,side=s)
def torso(mode,shirt,coat,edge,belt,job,nation):
    global tag
    tag='chest'
    # Closed underlayer and a split, edged front. Slit short smocks,
    # peaked doublets and working jackets have distinct hems and armholes.
    shirtform=[(.965,.177,.144),(1.028,.184,.152),(1.08,.185,.149),(1.172,.175,.146),
        (1.26,.201,.164),(1.337,.222,.168),(1.401,.225,.15),(1.448,.207,.104),(1.484,.085,.082),(1.489,.066,.068)]
    shellwork(shirtform,shirt,36,.047)
    # Draw the collar up under the neck and support the rolled seam.
    shellwork([(1.451,.115,.106),(1.476,.095,.098),(1.498,.083,.087),(1.503,.057,.06)],shirt,25,.02)
    if mode!=1:
        hem=[.854,.96,.927,.976,.904][mode]
        if job==0 and nation in (2,3):hem-=.052
        if job==4:hem+=.021
        cut=[(hem,.239,.193),(hem+.025,.235,.193),(.998,.203,.173),(1.04,.204,.176),
            (1.115,.193,.169),(1.21,.2,.178),(1.305,.23,.19),(1.36,.232,.184),
            (1.419,.219,.166),(1.454,.202,.123),(1.486,.103,.095)]
        openfront=[.17,.06,.32,.41,.05][mode]
        def jacket(u,v):
            t=v*(len(cut)-1)
            j=min(int(t),len(cut)-2)
            z,rx,ry=tuple(a+(b-a)*(t-j) for a,b in zip(cut[j],cut[j+1]))
            front=openfront+.27*max(0,(v-.62)/.38)+.15*max(0,(.23-v)/.23)
            if nation==2 and job==0:front+=.075+.09*max(0,1-.5*v)
            if job==4:front+=.08*max(0,(v-.43)/.57)
            a=front+(2*pi-2*front)*u
            r=1+.015*sin(13*a+v*2.4)+.014*sin(7*a-6*v)
            return (r*rx*sin(a),-ry*r*cos(a)+.003,z+(.025 if mode!=4 else -.024)*cos(a)*max(0,1-v*2))
        grid(40,19,jacket,coat)
        if nation==2 and job==0:
            # A turned, buttoned facing on the French master's coat.
            for side in [0,1]:
                def turnback(u,v):
                    x,y,z=jacket(abs(side-u*(.024+.043*v)),.48+.43*v)
                    return (x,y-.011-.014*u,z-.045*u)
                grid(5,8,turnback,18,side==1)
                strip([turnback(1,t/8) for t in range(9)],.003,6)
                for t in [.19,.47,.75]:
                    x,y,z=turnback(.54,t)
                    ball(x,y-.007,z,.008,.006,.008,7)
        for u in [0,1]:
            strip([jacket(u,j/20) for j in range(21)],.005,edge)
        strip([jacket(j/38,0) for j in range(39)],.005,edge)
        for j in range(4 if mode==3 else 7):
            x,y,z=jacket(.018,.32+j*.078)
            ball(x,y-.006,z,.009,.006,.009,7 if job==0 else 6,8)
        for s in [-1,1]:
            if mode in (0,4):
                # Buttoned flaps sewn around the hip curve.
                def pocket(u,v):
                    a=s*(.48+u*.57)
                    return (.238*sin(a),-.202*cos(a),.927+.049*v+.01*u)
                grid(6,2,pocket,edge,s<0)
                strip([pocket(j/6,0) for j in range(7)],.004,coat)
                ball(*pocket(.5,.25),.008,.009,.009,7)
            strip([(s*.172,-.098,1.39),(s*.178,-.112,1.344),(s*.169,-.114,1.278)],.0035,edge)
    else:
        strip([(.01,-.151,1.235),(0,-.176,1.329),(0,-.149,1.405),(0,-.103,1.465)],.006,1)
        for i in range(3):ball(.012,-(.154+i*.005),1.28+.035*i,.006,.008,.006,6)
    band(1.034,.207,.18,.082,belt)
    for z in (1.001,1.066):band(z,.209,.183,.008,edge)
    if job in (0,2):
        strip([(-.041,-.184,1.01),(.041,-.184,1.01),(.041,-.184,1.053),(-.041,-.184,1.053),(-.041,-.184,1.006)],.006,7)
        strip([(-.041,-.188,1.031),(.008,-.188,1.031)],.004,55)
    else:
        ball(-.125,-.151,1.04,.04,.028,.036,belt)
        for j in (0,1):
            def ties(u,v):return (-.141+.04*j+(u-.5)*.032+.021*sin(v*7+j),-.165-.034*v,1.04-(.145+.052*j)*v)
            grid(3,9,ties,belt,True)
    if job==2:
        tag='apron'
        # A split hide apron. The two halves follow the separate upper legs.
        for s in [-1,1]:
            def apron(u,v):
                a=s*(.036+.94*u)
                return ((.237+.024*v)*sin(a),-(.213+.012*v)*cos(a),1.012-.305*v+.028*u*v)
            grid(9,9,apron,5 if nation in (0,3) else 35,s>0)
            strip([apron(i/10,1) for i in range(11)],.004,6)
            for j in range(3):
                x,y,z=apron(.285+j*.182,.1)
                ball(x,y-.006,z,.007,.008,.008,7)
        tag='chest'
    # Wide falling collars for some masters. Smaller gathered collars, tabs
    # and working neck cloths on the open deck.
    if job==0 and nation in (1,3):
        # Sit outside the coat all the way down the curved breast.
        long=nation==3
        def falling(u,v):
            a=.035+u*(2*pi-.07)
            r=.084+.103*v
            d=.095+.126*sin(v*1.36)
            tip=cos(a)**4*max(0,cos(a))
            h=.112+.042*tip if long else .087+.016*tip
            return (sin(a)*r,-cos(a)*d,1.497-v*h+.071*v*sin(a)**2+.003*v*sin(a*26))
        grid(52,10,falling,2,True)
        for v in ([.91,1] if long else [1]):
            strip([falling(t/56,v) for t in range(57)],.003,44 if long else 1)
        band(1.495,.091,.096,.027,2)
        ball(0,-.128,1.467,.014,.008,.014,7)
    elif job==2 or (nation,job) in [(1,1),(2,4),(3,3)]:
        # A plain gathered, laced opening for work with the hands free.
        band(1.494,.087,.094,.019,shirt)
        for s in [-1,1]:
            strip([(s*.014,-.097,1.493),(s*.034,-.124,1.448),(s*.012,-.175,1.376),
                (0,-.177,1.335)],.004,1)
        for i in range(3):
            for s in [-1,1]:
                z=1.375+.032*i
                y=-.181+.018*i
                strip([(s*.018,y,z),(-s*.02,y+.009,z+.018)],.003,6)
    elif job==4 or (nation,job) in [(2,3),(0,1)]:
        # A side-tied kerchief follows the chest on the diagonal.
        band(1.487,.099,.105,.034,edge)
        ball(-.057,-.108,1.463,.03,.021,.024,edge)
        for j in [0,1]:
            def kerchief(u,v):
                x=-.056+.032*j+(.042+.009*j)*(u-.5)+.092*v-.067*v*v
                return (x,-.119-.088*sin(1.63*v)-.01*j+.007*cos(u*5),1.467-(.115+.039*j)*v+.02*u*v)
            grid(6,8,kerchief,edge,True)
            strip([kerchief(t/6,.9) for t in range(7)],.002,shirt)
    else:
        c=edge if job in (1,3,4) else 44
        band(1.472,.101,.104,.033,c)
        band(1.49,.092,.095,.022,c)
        ball(0,-.11,1.447,.035,.024,.027,c)
        for s in [-1,1]:
            grid(4,7,lambda u,v:(s*(.034*v)+(.028+.028*v)*(u-.5),-.128-.087*sin(v*1.66),1.456-(.157+s*.024)*v),c,True)
def headwear(style,cloth,edge):
    global tag
    tag='hat'
    if style==0:return
    if style<=3:
        # Distinct felt blocks. Broad flat, turned back, and narrow round.
        w=[0,.225,.186,.165][style]
        def brim(u,v):
            a=u*2*pi
            r=.086+(w-.086)*v
            return (sin(a)*r,-cos(a)*(r+.017),1.678+.012*cos(a)+(.018*sin(2*a)+(.058 if style==2 else .018)*sin(a)**2-.01)*v*v)
        grid(36,5,brim,cloth)
        strip([brim(j/48,1) for j in range(49)],.005,edge)
        top=1.794 if style==3 else 1.824 if style==1 else 1.81
        shellwork([(1.67,.108,.131),(1.709,.113,.13),(top-.024,.096,.109),(top-.006,.091,.103),(top,.076,.086),(top-.005,.001,.001)],cloth,28,.014)
        band(1.718,.115,.132,.029,edge)
        if style==2:ball(-.105,-.057,1.72,.012,.023,.018,7)
    elif style<=5:
        # Knitted crown with a doubled rib, individual coloured stripes.
        lean=.059 if style==5 else .008
        shellwork([(1.67,.11,.126),(1.718,.12,.137),(1.773,.112,.131,lean*.32,.008),(1.818,.08,.085,lean,.013),(1.835,.04,.052,lean*1.37,.03),(1.835,.001,.001,lean*1.65,.03)],cloth,26,.027)
        band(1.701,.123,.139,.065,cloth)
        band(1.683,.124,.142,.013,edge)
        band(1.716,.125,.142,.007,edge)
        if style==4:ball(.008,.03,1.845,.024,.024,.018,cloth)
    else:
        shellwork([(1.67,.103,.122),(1.728,.115,.129),(1.77,.108,.117),(1.791,.067,.081),(1.8,.001,.001)],cloth,28,.035)
        band(1.695,.117,.138,.045,cloth)
        band(1.683,.118,.138,.011,edge)
        ball(.075,.107,1.68,.04,.045,.041,cloth)
        grid(4,9,lambda u,v:(.079+.055*v+.043*u,.124+.017*sin(v*8),1.67-.169*v),cloth)
# Hat / crown / shirt / jacket / edging / belt / breeches / stocking / shoe / upper cut / leg cut.
patterns=[
 [(2,8,44,10,18,4,35,45,4,0,0),(5,13,48,0,11,20,10,38,5,1,1),(0,4,1,35,6,4,18,3,4,3,3),(6,57,0,20,39,5,49,8,9,2,4),(3,30,44,41,15,35,37,1,5,2,2)],
 [(1,52,0,24,52,5,8,3,4,4,2),(6,13,0,0,46,51,35,39,4,1,4),(3,9,49,25,14,4,9,45,5,3,0),(0,8,44,14,32,25,40,3,4,2,3),(6,58,0,0,31,5,46,44,9,1,1)],
 [(3,16,44,17,7,4,18,44,4,0,0),(0,4,2,18,13,29,50,45,4,3,1),(6,59,0,0,10,5,11,0,4,1,3),(4,17,1,9,18,52,34,43,4,4,2),(3,59,44,42,41,13,36,2,5,2,4)],
 [(2,8,2,20,8,4,9,43,4,4,0),(4,14,44,9,52,11,49,8,5,3,4),(5,20,1,0,2,4,11,1,4,1,2),(3,32,44,39,13,6,35,17,4,0,1),(4,11,48,10,2,21,18,0,4,2,3)]]

def sew(name):
    mesh=bpy.data.meshes.new(name)
    mesh.from_pydata(V,[],F)
    mesh.update()
    obj=bpy.data.objects.new(name,mesh)
    bpy.context.collection.objects.link(obj)
    mesh.materials.append(mat)
    uv=mesh.uv_layers.new(name='Cloth')
    for loop in mesh.loops:uv.data[loop.index].uv=UV[loop.vertex_index]
    for f in mesh.polygons:f.use_smooth=softs[f.index]
    # Derive only the deformation field from the unclothed master.
    targets=np.zeros((len(V),3),float)
    weights=np.zeros((len(V),len(bones)),float)
    for i,p in enumerate(V):
        pt,_,t,_=shell.find_nearest(p)
        ids=tri[t]
        co=np.clip(barycentric_transform(pt,*[verts[k] for k in ids],*xyz),0,1)
        weights[i]=co@links[ids]
        targets[i]=co@female[ids]
    vs=np.asarray(V)
    x,y,z=vs.T
    tags=np.asarray(K)
    for side,bank in ((1,'Left'),(-1,'Right')):
        sleeve=tags==('arm'+str(side))
        # Smooth continuous weight fields over cuffs and the underarm fold.
        u=np.abs(x)
        def fade(s,e):
            f=np.clip((u-s)/(e-s),0,1)
            return f*f*(3-2*f)
        a=fade(.145,.252);b=fade(.383,.504);c=fade(.612,.688)
        weights[sleeve]=0
        for bone,percent in [('UpperChest',1-a),(bank+'UpperArm',a-b),(bank+'LowerArm',b-c),(bank+'Hand',c)]:
            weights[sleeve,bones.index(bone)]=percent[sleeve]
        leg=tags==('leg'+str(side))
        for j,key in enumerate(bones):
            if key.startswith('Left' if side==-1 else 'Right'):
                weights[leg,j]=0
    for j,k in enumerate(bones):
        if any(s in k for s in ('Thumb','Index','Middle','Ring','Little')):
            weights[:,j]=0
        if 'Arm' in k or 'Hand' in k:
            weights[tags=='chest',j]=0
    hat=tags=='hat'
    weights[hat,:]=0
    weights[hat,bones.index('Head')]=1
    targets[hat]=0
    neck=(tags=='chest')&(z>1.405)
    weights[neck]=0
    weights[neck,bones.index('UpperChest')]=1
    targets[neck]=0
    # Separate moving apron leaves and keep the belt on the hips.
    belt=(tags=='chest')&(z<1.06)
    weights[belt]=0
    weights[belt,bones.index('Hips')]=1
    edges=np.array([list(e.vertices) for e in mesh.edges])
    l,r=np.r_[edges[:,0],edges[:,1]],np.r_[edges[:,1],edges[:,0]]
    deg=np.bincount(l,minlength=len(V))[:,None]
    for _ in range(3):
        for buf in (weights,targets):
            nb=np.zeros_like(buf)
            np.add.at(nb,l,buf[r])
            buf+=.54*(nb/np.maximum(deg,1)-buf)
    # Join the weight fields across UV seams.
    index=np.unique(vs.round(5),axis=0,return_inverse=True)[1].ravel()
    for buf in (weights,targets):
        avg=np.zeros_like(buf)
        np.add.at(avg,index,buf)
        buf[:]=avg[index]/np.bincount(index)[index,None]
    weights[weights.sum(axis=1)<.001,bones.index('Hips')]=1
    order=np.argpartition(-weights,3,axis=1)[:,:4]
    vals=np.take_along_axis(weights,order,axis=1)
    vals/=vals.sum(axis=1)[:,None]
    groups=[obj.vertex_groups.new(name=k) for k in bones]
    for i,(ix,ws) in enumerate(zip(order.tolist(),vals.tolist())):
        for j,val in zip(ix,ws):
            if val:groups[j].add([i],val,'REPLACE')
    obj.shape_key_add(name='Basis',from_mix=False)
    def key(k,v):
        s=obj.shape_key_add(name=k,from_mix=False)
        s.data.foreach_set('co',v.astype(np.float32).ravel())
    key('FemaleFit',vs+np.clip(targets,-.03,.03)*.83)
    for s,fac in [('L',1),('R',-1)]:
        shift=np.zeros_like(vs)
        pull=((tags=='apron')|((tags=='chest')&(z<1.015)))*np.clip((1.012-z)/.2,0,1)*np.clip(fac*x*13+.5,0,1)
        shift[:,1]=-.027*pull
        shift[:,2]=.05*pull
        for angle in [26,48,66,85,95,106]:
            key('Flex'+s+str(angle),vs+shift*(angle/106)**2)
    obj.parent=rig
    obj.modifiers.new('02U','ARMATURE').object=rig
    obj['origin']='Merchant-only cut / fitted from bare 02U'
    assert all(1<=len(v.groups)<=4 and abs(sum(g.weight for g in v.groups)-1)<.0001 for v in mesh.vertices)
    return obj
allcuts=[]
for n,w in enumerate(patterns):
    for j,(style,hat,shirt,coat,edge,belt,cloth,sock,shoe,mode,kind) in enumerate(w):
        V=[];K=[];UV=[];F=[];softs=[]
        legs(kind,cloth,sock,edge,shoe)
        torso(mode,shirt,coat,edge,belt,j,n)
        sleeves(mode,shirt,coat,edge)
        headwear(style,hat,edge)
        obj=sew('Trade'+str(n)+str(j))
        allcuts.append(obj)
        print(obj.name,len(V),'vertices',len(obj.data.loop_triangles),'triangles',flush=True)
bpy.ops.object.select_all(action='DESELECT')
rig.hide_set(False);rig.select_set(True)
for o in allcuts:o.select_set(True)
bpy.context.view_layer.objects.active=rig
rig.data.pose_position='POSE'
bpy.context.view_layer.update()
assert len(bpy.context.selected_objects)==21
bpy.ops.export_scene.fbx(filepath=str(out/'MerchantCuts.fbx'),use_selection=True,axis_forward='-Z',axis_up='Y',apply_scale_options='FBX_SCALE_NONE',use_mesh_modifiers=False,bake_anim=False,add_leaf_bones=False,path_mode='STRIP')
texture.image.pack()
for i,o in enumerate(allcuts):
    o.hide_set(i!=0);o.hide_render=i!=0
body.hide_set(False);body.hide_render=False
bpy.ops.wm.save_as_mainfile(filepath=str(root/'MerchantVoyageSrc/Temp/Trade/MerchantCuts.blend' if (root/'MerchantVoyageSrc/Temp/Trade').exists() else out.parent/'MerchantCuts.blend'),compress=True)
