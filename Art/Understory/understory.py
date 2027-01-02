from pathlib import Path
from math import *
import bpy as b, numpy as np, random
from mathutils import Vector as V
root=Path(__file__).resolve().parent
out=root.parents[1]/'Assets'/'Understory'
out.mkdir(exist_ok=True)
b.ops.wm.read_factory_settings(use_empty=True)
names=["SwordFern","ButtonFern","CopperFern","SilverFern","NestFern","ElephantEar","SplitLeaf","PrayerLeaf","PaddleLeaf","ArrowLeaf"]
colors=[(43,96,38),(82,135,46),(158,78,33),(26,79,48),(49,112,51),(130,166,51),(81,130,103),(78,114,49),
        (33,91,56),(64,124,53),(95,146,59),(36,94,61),(22,78,41),(56,109,70),(67,105,34),(149,151,60)]
N=2048
S=N//4
ng=np.random.default_rng(1280)
rgb=np.empty((N,N,3),'f')
height=np.empty((N,N),'f')
rough=height.copy()
y,x=np.mgrid[0:S,0:S].astype('f')/S
u=abs(x*2-1)
def noise(w,h):
    a=ng.standard_normal((h+1,w+1))
    i=(x*w).astype(int);j=(y*h).astype(int)
    p=x*w-i;q=y*h-j
    return (1-q)*(a[j,i]*(1-p)+a[j,i+1]*p)+q*(a[j+1,i]*(1-p)+a[j+1,i+1]*p)
for tile,color in enumerate(colors):
    slot=tile%16
    variant=tile//16
    area=np.s_[tile//4*S:(tile//4+1)*S,tile%4*S:(tile%4+1)*S]
    grain=noise(430,349)
    tissue=noise(13,15)+.46*noise(56,92)+.23*grain
    mid=np.exp(-((u/(.026-.015*y))**2))
    phase=(y-.19*u+.079*u*u)*(7+slot%5)+.025*tissue
    vein=np.exp(-((phase-np.round(phase))/.039)**2)*(1-u*.69)
    margin=np.clip((u-.918)*13+.08*tissue,0,1)
    if slot<14:
        # Uneven secondary veins with fine cross connections and raised shoulders.
        cloud=noise(5,7)
        wax=noise(21,27)
        warp=noise(7,9)
        side=np.sign(x-.5)
        def ridge(t,width):
            return np.exp(-((t-np.round(t))/width)**2)
        phase=(y-(.135+.027*variant+.036*side*(-1)**variant)*u-.045*u*u)*(6+slot%4+variant*.87)+.084*warp+.009*tissue
        minor=u*24+.56*np.sin(phase*3.14)+.28*wax+.08*grain
        vein=ridge(phase,.032)*(1-.78*u)
        lace=ridge(minor,.104)*(.65+.35*np.cos(phase*6.28))
        if 8<=slot<=10:
            axis=x+.017*np.sin(y*4)*u+.0009*warp
            vein=ridge(axis*(21+variant*3),.072)*.49
            lace=ridge(axis*69,.16)
            tissue=.64*tissue+.87*noise(91,5)
            # Paddle leaves have parallel veins branching out from the central rib.
            axis=y-.123*u-.022*u*u+.002*warp+.0006*tissue
            vein=ridge(axis*(42+slot),.104)*(.92-.51*u)
            lace=ridge(axis*107,.165)
            tissue=.61*tissue+1.4*np.sin(axis*47*pi)
        if slot>=11:
            # The basal veins fan out towards the two lobes.
            phase=(y-.265*u+.065*u*u)*(6.2+.53*(slot-11))+.049*warp+.007*tissue
            vein=ridge(phase,.027)*(.99-.62*u)
            fan=ridge((y+.15*u)/(u+.19)*3.4+.031*warp,.045)
            vein+=fan*np.clip((.32-y)*5,0,1)*u
        # Fine tributaries follow the local direction of the side veins.
        tissue+=.35*noise(85,66)
        pores=noise(278,243)
        if slot<8 or slot>=11:
            branch=u*(16+slot%4)+.69*np.abs(phase-np.round(phase))+.095*wax+.04*pores
            net=ridge(branch,.085)*(.45+.55*np.cos(phase*3.14)**2)
            lace=.35*lace+net
        else:
            lace+=.45*ridge(axis*111+.14*cloud,.145)
        rim=np.clip((u-.922)*36+.27*tissue,0,1)
        age=np.clip(.38*cloud+.31*tissue+.16*grain+.65*u+1.4*y**9-1.49,0,1)
        spot=np.clip((noise(49,64)+.27*grain+.29*cloud-2.24)*2,0,1)
        dry=np.maximum(spot,age)*(.86 if slot in (1,2,5,7,10) else .44)
        tint=[104,32,9] if slot==2 else [93,61,24] if 8<=slot<=10 else [64,60,22]
        shade=6*tissue+3*grain+7*cloud+21*y-14*(1-y)**5+12*rim+10*lace
        leaf=np.array(color)*[.95+.041*variant,.96+.027*variant,1.05-.036*variant]+shade[...,None]+(mid+.36*vein)[...,None]*tint
        leaf+=(cloud+.6*wax)[...,None]*[5,1,-4]
        if slot==7:
            feather=np.clip((np.cos(phase*2*pi)+.23*tissue+.18)*1.15,0,1)*np.clip(1-u**3+.12*cloud,0,1)
            leaf+=feather[...,None]*[51,57,25]+mid[...,None]*[69,-30,11]
        if slot>=11:
            leaf+=(mid+.73*vein)[...,None]*[38,43,19]
            leaf+=((1-u)**3)[...,None]*[9,17,12]
            if slot==13:leaf+=np.clip((.51-u+.064*cloud)*3,0,1)[...,None]*[34,42,24]
        if slot==6:leaf+=np.clip(1-u*1.65,0,1)[...,None]*[44,49,34]
        leaf+=np.sin(dry*pi)[...,None]*[24,9,-5]
        rgb[area]=leaf*(1-dry[...,None])+dry[...,None]*[105,60,26]
        height[area]=1.56*mid+.51*vein+.142*lace+.039*grain+.083*tissue+.19*wax-.29*dry+.21*rim
        rough[area]=np.clip((.61 if slot in (6,7) else .36)+.037*tissue+.04*cloud+.16*dry+.068*mid,.23,.82)

    else:
        # Split grain, eroded grooves and salt-bleached high spots.
        seam=x*39+.32*noise(11,4)+.087*noise(39,16)+.036*grain
        cracks=np.exp(-((seam-np.round(seam))/.074)**2)*np.clip(.5+.54*noise(15,7),0,1)
        fibre=11*noise(184,13)+9*noise(63,6)+7*noise(19,4)+grain*6
        relief=fibre-51*cracks+6*tissue
        rgb[area]=color+relief[...,None]
        height[area]=relief*.021
        rough[area]=np.clip(.74+.04*tissue+.14*cracks,.47,.93)
gy,gx=np.gradient(height)
normal=np.stack((-gx,-gy,np.ones_like(gx)),2)
normal/=np.linalg.norm(normal,axis=2,keepdims=True)
mat=b.data.materials.new('Understory')
mat.use_nodes=True
nodes=mat.node_tree.nodes
link=mat.node_tree.links.new
bs=nodes.get('Principled BSDF')
for i,(kind,data,pin) in enumerate([('Color',rgb/255,'Base Color'),('Normal',normal*.5+.5,'Normal'),('Roughness',rough[...,None],'Roughness')]):
    im=b.data.images.new('Understory'+kind,N,N,alpha=False)
    if i: im.colorspace_settings.name='Non-Color'
    buf=np.ones((N,N,4),'f')
    buf[:,:,:3]=np.clip(data,0,1)
    im.pixels.foreach_set(buf.ravel())
    im.filepath_raw=str(out/(im.name+'.png'))
    im.file_format='PNG'
    im.save()
    node=nodes.new('ShaderNodeTexImage')
    node.image=im
    node.location=(-800,340-350*i)
    src=node.outputs[0]
    if i==1:
        bump=nodes.new('ShaderNodeNormalMap')
        bump.location=(-460,-70)
        link(src,bump.inputs[1])
        src=bump.outputs[0]
    link(src,bs.inputs[pin])
    if not i: albedo=src
# Thin tissue scatters light. Use atlas coordinates to keep wood opaque.
def op(kind,a,c):
    n=nodes.new('ShaderNodeMath')
    n.operation=kind
    link(a,n.inputs[0])
    n.inputs[1].default_value=c
    return n.outputs[0]
uvnode=nodes.new('ShaderNodeTexCoord')
sep=nodes.new('ShaderNodeSeparateXYZ')
link(uvnode.outputs['UV'],sep.inputs[0])
tiles=4
row=op('FLOOR',op('MULTIPLY',sep.outputs[1],tiles),0)
idxnode=nodes.new('ShaderNodeMath')
idxnode.operation='ADD'
link(op('MULTIPLY',row,tiles),idxnode.inputs[0])
link(op('MULTIPLY',sep.outputs[0],tiles),idxnode.inputs[1])
thin=op('LESS_THAN',op('MODULO',idxnode.outputs[0],16),14)
trans=nodes.new('ShaderNodeBsdfTranslucent')
link(albedo,trans.inputs[0])
mix=nodes.new('ShaderNodeMixShader')
link(op('MULTIPLY',thin,.22),mix.inputs[0])
link(bs.outputs[0],mix.inputs[1])
link(trans.outputs[0],mix.inputs[2])
link(mix.outputs[0],nodes.get('Material Output').inputs[0])
Z=V((0,0,1))
def radial(a):return V((cos(a),sin(a),0))
def grid(rows,tile,ts=None,flip=False):
    w=len(rows[0])
    for j,row in enumerate(rows):
        for k,p in enumerate(row):
            n=len(verts)
            verts.append(V((p.x,p.y,max(0,p.z))))
            u0=k/(w-1)
            v0=ts[j] if ts else j/(len(rows)-1)
            uv.append(((tile%4+.025+.95*(1-u0 if flip else u0))/4,(tile//4+.025+.95*v0)/4))
            if j and k:faces.append((n-w-1,n-w,n,n-1))
def wood(path,r,end,slot=14,segments=5):
    count=3 if lod else segments+4 if close and slot==14 else segments
    rows=[]
    X=(path[-1]-path[0]).orthogonal().normalized()
    for i,p in enumerate(path):
        d=(path[min(i+1,len(path)-1)]-path[max(0,i-1)]).normalized()
        Y=d.cross(X).normalized()
        X=Y.cross(d)
        radius=r+(end-r)*i/(len(path)-1)
        rows.append([p+(X*cos(tau*k/count)+Y*sin(tau*k/count))*radius for k in range(count+1)])
    grid(rows,slot)
    if close and slot==14:
        for endring,center in [(rows[0][::-1],path[0]),(rows[-1],path[-1])]:
            grid([endring,[center+(q-center)*.01 for q in endring]],15)
from mathutils.bvhtree import BVHTree
from itertools import product
from collections import defaultdict
def accept(rows,tile,ts,flip):
        points=[V((v.x,v.y,max(0,v.z))) for row in rows for v in row]
        cells=list(product(*(range(floor(min(axis)/cell),floor(max(axis)/cell)+1)
                             for axis in zip(*points))))
        w=len(rows[0])
        tris=[tri for n in range(w,len(points)) if n%w
              for tri in ((n-w-1,n-w,n),(n-w-1,n,n-1))]
        tree=BVHTree.FromPolygons(points,tris,all_triangles=True)
        nearby=set().union(*(space[c] for c in cells))
        if any(tree.overlap(other) for other in nearby):return False
        for c in cells:space[c].add(tree)

        # Freeze the tested diagonals so export cannot change the surface.
        start=len(verts)
        first=len(faces)
        grid(rows,tile,ts,flip)
        faces[first:]=[(start+i,start+j,start+k) for i,j,k in tris]
        return True

def fern():
    count,pairs,length,reach,rise,sweep,wide,palette=[
        (15,26,.76,.126,.91,.26,.014,[0,1,4]),
        (13,12,.39,.044,.81,.42,.018,[0,4,5]),
        (14,17,.93,.18,1.03,.43,.025,[0,1,2]),
        (12,21,.68,.142,.78,.14,.019,[6,6,3])][idx]
    # Young fronds rise in the centre. Old ones lean and bend under their tips.
    for j in range(count):
        rng=random.Random(5100+j+idx*137)
        R=rng.uniform
        a=j*2.39996+R(-.26,.26)
        D=radial(a); B=Z.cross(D)
        f=(j+.5)/count
        L=length*R(.8,1.13)*(.87+.17*sin(pi*f))
        skew=R(-.21,.21)
        arch=R(.88,1.12)
        roll=R(-.59,.59)
        phase=R(0,tau)
        base=D*(.014+.035*f)*length
        tone=rng.choice(palette)
        if idx==2:tone=2 if j<3 else 1 if j<6 else rng.choice([0,4])
        elif idx==3:tone=6 if j%5 else 3
        elif j<2:tone=5
        elif f>.65:tone=rng.choice([0,4])
        def point(t):
            forward=(.17+.94*f)*t**1.43
            drift=skew*t*t+.029*t*sin(5*t+phase)
            height=rise*(t*(1+.67*f)-f*(.91*t*t+.58*arch*t**3))
            return base+L*(D*forward+B*drift+Z*height)
        n=[32,17,10][level]
        path=[point(k/n) for k in range(n+1)]
        wood(path,L*.008,L*.00098,14,5)
        steps=[17,5,3][level]
        m=round(pairs*R(.87,1.04))
        start=R(.105,.204)
        for h in range(m):
            for sign in (1,-1):
                if lod and h%2:continue
                seed=random.Random(idx*100000+j*2000+h*2+(sign>0))
                U=seed.uniform
                t=start+(.989-start)*(h+.47+.21*sign+U(-.115,.115))/m
                # Attach to the actual segmented rachis at each level.
                k=int(t*n)
                root=path[k].lerp(path[k+1],t*n-k)
                T=(point(t+.001)-point(t-.001)).normalized()
                N=T.cross(B).normalized()
                theta=roll*t+.18*sin(t*6+phase)
                transverse=N.cross(T)*cos(theta)+N*sin(theta)
                normal=T.cross(transverse)
                d=(transverse*sign+T*(sweep+.98*t**4+U(-.09,.09))+normal*U(.08,.29)).normalized()
                side=normal.cross(d).normalized()
                color=tone
                if seed.random()<.135 and tone in (0,4):color=4 if tone==0 else 0
                if f>.72 and t>.83 and seed.random()<.23:color=1
                length0=reach*(.105+.895*sin(pi*t)**.69)*U(.84,1.1)*(.83+.17*L/length)
                width=wide*(.27+.73*sin(pi*t)**.55)*U(.86,1.11)*(1.58 if lod else 1)
                bend=U(.06,.22)
                droop=U(.11,.34)+.08*f
                curl=U(-.23,.23)
                ts=[.5-.5*cos(pi*k/steps) for k in range(steps+1)]
                for scale in (1,.81,.61):
                    rows=[]
                    for u0 in ts:
                        mid=root+length0*scale*(d*u0+T*bend*u0*u0-normal*droop*u0**2.4)
                        profile=sin(pi*u0)**(.47 if idx==1 else .7)
                        w=width*scale*(.018+profile)*(.56+.91*u0 if idx==1 else 1.31-.73*u0)
                        row=[]
                        for v in ((1,-1) if lod else (1,0,-1)):
                            ripple=sin((12 if idx==3 else 9)*pi*u0+phase+v*1.35)
                            edge=1+(.145 if idx==3 else .045)*ripple+.065*v*sign
                            row.append(mid+w*(side*v*edge+normal*(.19*v*v+curl*v*u0+.063*v*v*ripple)))
                        rows.append(row)
                    if min(q.z for row in rows for q in row)>.001 and accept(rows,color,ts,sign<0):break
    # A partially unfurled crozier with a tightening spiral.
    for j in range(2 if idx==2 else 1):
        D=radial(-1.1+idx*.61+j*2.6)
        H=length*rise*(.78-.25*j)
        r=.038*length
        stem=[D*(.018+.085*t*t)*length+Z*H*t for t in (0,.18,.37,.6,.81,1)]
        n=(49,26,13)[level]
        spiral=[stem[-1]+D*r+(Z*sin(a)-D*cos(a))*r*(1-.78*a/9.1) for a in [9.1*k/n for k in range(n+1)]]
        wood(stem+spiral[1:],length*.0058,length*.0045,14,7)
        # Tightly folded pairs of emerging pinnae follow the inside of the curl.
        transverse=Z.cross(D)
        for k in range(1,n,2 if close else 1):
            tangent=(spiral[k+1]-spiral[k-1]).normalized()
            inward=transverse.cross(tangent)
            for sign in (1,-1):
                size=length*(.012-.005*k/n)
                rows=[]
                us=[0,.27,.64,.91,1] if close else [0,.58,1]
                for u in us:
                    mid=spiral[k]+size*(transverse*sign*(u-.45*u*u)+inward*.73*u+tangent*.46*u*u)
                    rows.append([mid+tangent*size*v*(.03+.29*sin(pi*u)**.54) for v in (1,-1)])
                accept(rows,5,us,sign<0)

def broad():
    count,stem,span,ratio,palette=[
        (26,.065,.64,.111,[0,1,4,5]),
        (12,.79,.62,.42,[3,4,6]),
        (14,.57,.59,.394,[3,4,0]),
        (18,.29,.33,.274,[7,7,7,3]),
        (13,.86,.98,.165,[8,9,10]),
        (15,.46,.4,.35,[6,3,4])][idx-4]
    for j in range(count):
        rng=random.Random(860+j+idx*97)
        R=rng.uniform
        f=(j+.55)/count
        a=j*2.4+R(-.14,.14)
        if idx==8:a=(j%2)*pi+R(-.55,.55)
        D=radial(a); B=Z.cross(D)
        H=stem*R(.89,1.1)*(1-.62*f)
        offset=(.04+f*.51)*stem
        def petiole(t):return Z*H*t+D*offset*t**1.65
        p=petiole(1)
        length=span*R(.82,1.1)
        tile=rng.choice(palette)
        twist=R(-.39,.39)
        slope=(1.41 if idx in (4,8) else .99)-f*(1.1 if idx in (4,8) else 1.16)
        if idx==4:
            slope+=R(-.16,.16)
            twist*=1.62
            tile=5 if j<3 else rng.choice([0,1,4])
        steps=[48 if idx==6 else 34,24 if idx==6 else 15,10][level]
        if idx==4 and close:steps=57
        if idx>=5:
            steps=[86 if idx==6 else 67,32 if idx==6 else 24,13][level]
            phase=R(0,tau)
            skew=R(-.113,.113)
            slope+=R(-.135,.135)
            twist+=R(-.19,.19)
            weight=R(.84,1.13)*(.37+.67*f)
            tile=rng.choice({5:[11,11,3],6:[12,12,4],7:[7,7,7,3],8:[8,9,10],9:[13,13,11]}[idx])
            if idx==8:tile=10 if j<3 else 9 if j<7 else 8
            cuts={}
            for sign in (-1,1):
                cuts[sign]=[(.18+.146*m+R(-.024,.024),R(.023,.043),R(.43,.77)) for m in range(5)]
                if idx==8:cuts[sign]=[(R(.31,.88),R(.009,.015),R(.19,.49)) for _ in range(int(f*4))]
        ts=[.5-.5*cos(pi*i/steps) for i in range(steps+1)]
        across=([11,5,2] if idx>=5 else [6,3,1])[level]
        for scale,tilt in [(1,0),(1,.19),(.89,-.08),(.83,.27),(.67,.36),(.55,-.08)]:
            L=length*scale
            uv_scale=[]
            rows=[]
            for t in ts:
                angle=slope+tilt
                arch=.32 if idx in (4,8) else .245
                if idx==4:arch=.22+.41*f+.065*sin(j*3)
                mid=p+L*(D*(cos(angle)*t+.19*t*t)+Z*(sin(angle)*t+arch*t*(1-1.57*t))+B*twist*.28*t*t)
                T=(D*(cos(angle)+.38*t)+Z*(sin(angle)+arch*(1-3.14*t))).normalized()
                if idx>=5:
                    sag=weight*(.4 if idx==8 else .295)
                    lift=.16+.095*sin(phase)
                    mid=p+L*(D*(cos(angle)*t+.103*t*t)+Z*(sin(angle)*t+lift*t*(1-t)-sag*t**3)+B*(twist*.245*t*t+skew*t*(1-t)))
                    T=(D*(cos(angle)+.206*t)+Z*(sin(angle)+lift*(1-2*t)-3*sag*t*t)+B*(twist*.49*t+skew*(1-2*t))).normalized()
                side=B*cos(twist*t)+T.cross(B)*sin(twist*t)
                if idx>=5:
                    roll=twist*t+.12*sin(phase+4*t)
                    N=T.cross(B).normalized()
                    side=N.cross(T)*cos(roll)+N*sin(roll)
                up=T.cross(side)
                profile=sin(pi*t)**(.52 if idx in (5,6,8) else .76)
                if idx in (5,9):profile*=1.54-1.14*t
                if idx==4:profile*=(.69+.72*t)*(1+.062*sin(35*t+j))
                row=[]
                for k in range(across,-across-1,-1):
                    v=k/across
                    wave=sin(19*t+v*2+j)
                    edge=1+.034*wave
                    if idx==4:wave+=.81*sin(43*t+2*v+j)*t
                    if idx==4:
                        w=L*ratio*(.009+profile)*edge
                        row.append(mid+w*(side*v+up*(.125*abs(v)+(.095*wave+.05)*v*v)))
                        continue
                    sign=1 if v>=0 else -1
                    u=abs(v)
                    width=profile
                    if idx==5:width=sin(pi*t)**.58*(1.37-.86*t)
                    if idx==9:width=sin(pi*t)**.64*(.91-.54*t+.73*exp(-((t-.218)/.15)**2))
                    if idx==7:width=sin(pi*t)**.695*(1.17-.35*t)
                    if idx==8:width=sin(pi*t)**.47*(.79+.31*t)
                    edge=1+skew*sign*sin(pi*t)+.024*sin(22*t+phase+sign)+.011*sin(45*t+sign*phase)
                    envelope=edge
                    if idx in (6,8):
                        for centre,spread,depth in cuts[sign]:
                            edge*=1-depth*exp(-((t-centre)/spread)**2)
                    uv_scale.append(edge/envelope)
                    w=L*ratio*(.006+width)*edge
                    # Flowing midrib, asymmetric cupping and a trailing edge.
                    fold=.155*u-.29*u*u*weight+.069*sin(17*t+phase+sign)*u*u
                    fold+=.025*sin((t-.15*u)*tau*(7 if idx!=8 else 21)+phase)*u
                    if idx==7:fold+=.11*u*u
                    back=0
                    if idx in (5,9):back=(.43 if idx==5 else .66)*exp(-((t-.147)/.17)**2)
                    row.append(mid+w*(side*v+up*fold-T*back*u*u))
                rows.append(row)
            if min(q.z for row in rows for q in row)<.003:continue
            if accept(rows,tile,ts,j%2):
                n=[9,5,3][level]
                path=[petiole(k/n) for k in range(n+1)]
                if idx==4:
                    wood(path,.006+stem*.016,.004+stem*.005,14,8)
                else:
                    # Keep veins continuous across the uncut portion of the blade.
                    center=(tile%4+.5)/4
                    for index,factor in enumerate(uv_scale,len(uv)-len(uv_scale)):
                        x0,y0=uv[index]
                        uv[index]=(center+(x0-center)*factor,y0)
                    lengthwise=rows[1][across]-p
                    radius=.004+stem*.005
                    path[-1]=p-Z*radius*.54
                    path.insert(-1,petiole(.97)-lengthwise.normalized()*radius*.52)
                    wood(path,.006+stem*.016,radius*.73,14,8)
                    if not lod:
                        wood([path[-1]]+[rows[k][across]-Z*radius*.2 for k in range(2,steps//5+1,2)],radius*.72,.00048,14,4)
                break

for idx,name in enumerate(names):
    b.ops.object.select_all(action='DESELECT')
    pair=[]
    cell=.11
    for level in range(3):
        space=defaultdict(set)
        close=level==0
        lod=level==2
        verts,faces,uv=[],[],[]
        if idx<4:fern()
        else:broad()
        mesh=b.data.meshes.new(name+str(level))
        mesh.from_pydata(verts,[],faces)
        assert not mesh.validate()
        layer=mesh.uv_layers.new()
        for loop in mesh.loops:layer.data[loop.index].uv=uv[loop.vertex_index]
        mesh.materials.append(mat)
        mesh.polygons.foreach_set('use_smooth',[True]*len(faces))
        ob=b.data.objects.new(name+'_LOD'+str(level),mesh)
        b.context.collection.objects.link(ob)
        ob.select_set(True)
        pair.append(ob)
        mesh.calc_loop_triangles()
        print(ob.name,len(mesh.loop_triangles),ob.dimensions[:],min(p.z for p in verts),flush=True)
    b.ops.export_scene.fbx(filepath=str(out/(name+'.fbx')),use_selection=True,object_types={'MESH'},path_mode='STRIP')
    for ob in pair:ob.location=((idx%5-2)*3.4,(idx//5-.5)*3,0)
    for ob in pair[1:]:ob.hide_render=ob.hide_viewport=True
b.ops.file.pack_all()
b.context.preferences.filepaths.save_version=0
b.ops.wm.save_as_mainfile(filepath=str(root/'Understory.blend'))
