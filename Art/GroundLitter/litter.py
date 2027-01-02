from pathlib import Path
from math import *
import bpy as b, numpy as np, random
from mathutils import Vector as V
root=Path(__file__).resolve().parent
out=root.parents[1]/'Assets'/'GroundLitter'
out.mkdir(exist_ok=True)
b.ops.wm.read_factory_settings(use_empty=True)
colors=[(143,73,33),(177,112,48),(97,54,29),(106,108,46),(168,139,62),(121,56,27),(85,58,29),(197,143,73),
        (176,132,66),(134,87,40),(192,156,93),(211,76,39),(245,183,54),(75,41,24),(111,75,46),(208,174,124)]
N=2048
S=N//4
ng=np.random.default_rng(940)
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
    if slot<11:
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
        if slot>=8:
            axis=x+.017*np.sin(y*4)*u+.0009*warp
            vein=ridge(axis*(21+variant*3),.072)*.49
            lace=ridge(axis*69,.16)
            tissue=.64*tissue+.87*noise(91,5)
        # Fine tributaries follow the local direction of the side veins.
        tissue+=.35*noise(85,66)
        pores=noise(278,243)
        if slot<8:
            branch=u*(16+slot%4)+.69*np.abs(phase-np.round(phase))+.095*wax+.04*pores
            net=ridge(branch,.085)*(.45+.55*np.cos(phase*3.14)**2)
            lace=.35*lace+net
        else:
            lace+=.45*ridge(axis*111+.14*cloud,.145)
        rim=np.clip((u-.922)*36+.27*tissue,0,1)
        age=np.clip(.38*cloud+.31*tissue+.16*grain+.65*u+1.4*y**9-1.08,0,1)
        spot=np.clip((noise(49,64)+.27*grain+.29*cloud-2.24)*2,0,1)
        dry=np.maximum(spot,age)*(.86 if slot in (1,2,5,7,10) else .44)
        tint=[104,32,9] if slot<3 else [93,61,24] if slot>=8 else [64,60,22]
        shade=6*tissue+3*grain+7*cloud+21*y-14*(1-y)**5+12*rim+10*lace
        leaf=np.array(color)*[.95+.041*variant,.96+.027*variant,1.05-.036*variant]+shade[...,None]+(mid+.36*vein)[...,None]*tint
        leaf+=(cloud+.6*wax)[...,None]*[5,1,-4]
        leaf+=np.sin(dry*pi)[...,None]*[24,9,-5]
        rgb[area]=leaf*(1-dry[...,None])+dry[...,None]*[105,60,26]
        height[area]=1.56*mid+.51*vein+.142*lace+.039*grain+.083*tissue+.19*wax-.29*dry+.21*rim
        rough[area]=np.clip((.61 if slot in (6,7) else .63)+.037*tissue+.04*cloud+.16*dry+.068*mid,.23,.82)

    elif slot in (14,15):
        # Split grain, eroded grooves and salt-bleached high spots.
        seam=x*39+.32*noise(11,4)+.087*noise(39,16)+.036*grain
        cracks=np.exp(-((seam-np.round(seam))/.074)**2)*np.clip(.5+.54*noise(15,7),0,1)
        fibre=11*noise(184,13)+9*noise(63,6)+7*noise(19,4)+grain*6
        relief=fibre-51*cracks+6*tissue
        rgb[area]=color+relief[...,None]
        height[area]=relief*.021
        rough[area]=np.clip(.74+.04*tissue+.14*cracks,.47,.93)
    elif slot==13:
        bloom=noise(12,16)+.43*noise(63,85)
        flecks=np.clip((grain+.55*tissue-1.85)*2,0,1)
        rgb[area]=color+(7*bloom+3*grain+21*flecks+12*y)[...,None]
        height[area]=.065*grain+.17*flecks+.07*tissue
        rough[area]=np.clip(.48+.076*bloom,.32,.78)
    else:
        pleat=noise(81,6)+.5*noise(158,14)
        rgb[area]=color+(5*tissue+5*pleat+20*y)[...,None]+((1-y)**3)[...,None]*[-38,-24,-9]
        height[area]=.085*pleat+.032*grain+.07*tissue
        rough[area]=.53+.05*tissue
gy,gx=np.gradient(height)
normal=np.stack((-gx,-gy,np.ones_like(gx)),2)
normal/=np.linalg.norm(normal,axis=2,keepdims=True)
mat=b.data.materials.new('Litter')
mat.use_nodes=True
nodes=mat.node_tree.nodes
link=mat.node_tree.links.new
bs=nodes.get('Principled BSDF')
for i,(kind,data,pin) in enumerate([('Color',rgb/255,'Base Color'),('Normal',normal*.5+.5,'Normal'),('Roughness',rough[...,None],'Roughness')]):
    im=b.data.images.new('Litter'+kind,N,N,alpha=False)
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
tiles=8 if N==4096 else 4
row=op('FLOOR',op('MULTIPLY',sep.outputs[1],tiles),0)
idxnode=nodes.new('ShaderNodeMath')
idxnode.operation='ADD'
link(op('MULTIPLY',row,tiles),idxnode.inputs[0])
link(op('MULTIPLY',sep.outputs[0],tiles),idxnode.inputs[1])
thin=op('LESS_THAN',op('MODULO',idxnode.outputs[0],16),13)
trans=nodes.new('ShaderNodeBsdfTranslucent')
link(albedo,trans.inputs[0])
mix=nodes.new('ShaderNodeMixShader')
link(op('MULTIPLY',thin,.23 if tiles==8 else .11),mix.inputs[0])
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
            verts.append(V((p.x,p.y,p.z)))
            u0=k/(w-1)
            v0=ts[j] if ts else j/(len(rows)-1)
            uv.append(((tile%4+.025+.95*(1-u0 if flip else u0))/4,(tile//4+.025+.95*v0)/4))
            if j and k:faces.append((n-w-1,n-w,n,n-1))
def wood(path,r,end,slot=14,segments=5):
    count=3 if lod else segments
    rows=[]
    X=(path[-1]-path[0]).orthogonal().normalized()
    for i,p in enumerate(path):
        d=(path[min(i+1,len(path)-1)]-path[max(0,i-1)]).normalized()
        Y=d.cross(X).normalized()
        X=Y.cross(d)
        radius=r+(end-r)*i/(len(path)-1)
        rows.append([p+(X*cos(tau*k/count)+Y*sin(tau*k/count))*radius*(1+.083*sin(tau*3*k/count+i*.27)+.047*sin(tau*7*k/count+i*.51)) for k in range(count+1)])
    grid(rows,slot)
    for ring,centre in [(rows[0][::-1],path[0]),(rows[-1],path[-1])]:
        grid([ring,[centre+(q-centre)*.018 for q in ring]],15)

lod=False
names=["GrapeFall","PalmRibbon","ForkedTwig","SplitHusk","RustLeaves","PalmTip","SeedSpill","Driftwood","BloomFall","OldFrond","CurledBark","ForestFloor"]
def leaf(p,a,L,w,tile,curl=.12):
    d=radial(a); side=Z.cross(d)
    phase=R(0,tau); bend=R(-.17,.17)
    rows=[]
    steps=30 if tile<8 or tile==14 else 15 if tile in (11,12) else 18
    for j in range(steps+1):
        t=(1-cos(pi*j/steps))*.5
        f=sin(pi*t)
        mid=p+L*(d*(t-.6*curl*t**5)+side*bend*f+Z*(curl*t**5+.025*f))-Z*p.z*f
        width=w*(.008+f**(.51 if tile<3 else .82))
        row=[]
        for k in ((1,.76,.5,.25,0,-.25,-.5,-.76,-1) if steps>18 else (1,.5,0,-.5,-1)):
            edge=1+.043*sin(t*23+k+phase)+.018*sin(t*61+phase+3*k)
            if tile==14:
                width=w*(.63+.31*f+.08*sin(13*t+phase))
                edge+=.12*sin(34*t+phase*k)
            if tile in (11,12):
                width=w*(.03+sin(pi*t)**.45)*(.48+.72*t)
            if abs(k)==1 and rng.random()<.06:edge*=.893
            cup=.20+.119*sin(t*13+phase+k)+.057*sin(24*t+phase)
            if tile==14:cup+=.46
            row.append(mid+width*(side*k*edge+Z*(k*k*edge*edge*cup+.09*k*f*sin(10*t+phase))))
        rows.append(row)
    grid(rows,tile)
    if tile<8:wood([p-d*.022,p,rows[10][4]],.0015,.0006,14)
def stick(L,r,slot):
    phase=R(0,tau)
    ps=[]
    for n in range(27):
        t=n/26
        ps.append(V((L*(t-.5),L*(.046*sin(5*t+phase)+.013*sin(14*t+phase)+.003*sin(37*t)),r*(1-.48*t+.28*sin(t*9)**2))))
    wood(ps,r,r*.39,slot,9 if L<.2 else 20)
    for i,side in [(5,1),(12,-1),(19,1),(22,-1)]:
        d=radial(side*R(.56,1.65))
        l=L*R(.055,.25)
        path=[ps[i]+d*l*t+Z*r*(.73*sin(pi*t)+.28*t)+Z.cross(d)*l*.09*sin(4*t) for t in (0,.19,.44,.76,1)]
        wood(path,r*.57,r*.14,slot,11)
        if l>L*.12:
            wood([path[2],path[2]+radial(side*2)*l*.31+Z*r*.39],r*.18,r*.042,14,7)
    for j in range(4 if L<.2 else 16):
        a=R(0,pi)
        q=ps[0]+V((0,cos(a),sin(a)))*r*R(.28,.86)
        wood([q,q+V((-r*R(.15,1.12),0,r*.13))],r*.105,r*.014,slot,4)
def split_husk(p,r):
    # Irregular sloping fracture through the shell and compressed outer husk.
    count=96
    jitter=[R(-.021,.021) for _ in range(count)]
    def surface(k,t):
        a=tau*(k%count)/count
        def chip(center,width):
            return max(0,1-abs(a-center)/width)
        fracture=(.21*cos(a-1.36)+.083*sin(3*a+.5)+.038*cos(8*a)
                  -.18*chip(4.64,.34)-.096*chip(2.49,.15)+jitter[k%count])
        theta=.002+t*(1.46+fracture)
        w=sin(theta)*(1+.039*cos(3*a)+.014*sin(7*a)+.003*sin(26*a))
        return p+r*V((1.08*w*cos(a),.93*w*sin(a),1-cos(theta)))
    outer=[[surface(k,j/12) for k in range(count+1)] for j in range(13)]
    inner=[[p+(v-p)*.897+Z*.007 for v in ring] for ring in outer]
    grid(outer,14)
    def lip(t,lift):
        return [v.lerp(inner[-1][k],t)+Z*lift*(1+.48*sin(k*tau*23/count)+jitter[k%count]*14)
                for k,v in enumerate(outer[-1])]
    edge=lip(.23,.0011)
    core=lip(.72,.0005)
    grid([outer[-1],lip(.07,.00076),edge],14)
    grid([edge,lip(.51,.00095),core],9)
    grid([core,lip(.93,.00028),inner[-1]],13)
    grid(inner[::-1],13)

def nut(p,r,tile):
    rows=[]
    for j in range(11):
        ang=.014+j/10*(pi-.028)
        rows.append([p+r*(radial(a)*sin(ang)*(1+.034*cos(5*a))+Z*(1-cos(ang))) for a in [i*tau/10 for i in range(11)]])
    grid(rows,tile)
def build(i):
    if i in (0,4,11):
        for j in range([3,5,7][(0,4,11).index(i)]):
            a=j*tau/{0:3,4:5,11:7}[i]+R(-.19,.19)
            centre=radial(a)*R(.11,.156) if i==11 else radial(a)*R(.07,.121)
            angle=a+R(-1.42,1.62)
            length=R(.098,.176)
            leaf(centre-radial(angle)*length*.44,angle,length,R(.031,.058),rng.choice([0,1,2] if not i else [3,4,5,6,7]),R(.04,.19))
        for j in range(4):
            q=radial(R(0,tau))*R(.055,.18)
            leaf(q,R(0,tau),R(.014,.047),R(.002,.007),rng.choice([8,9,10]),R(.03,.14))
        if i==11:stick(.19,.006,14)
    elif i in (1,10):
        for j in range(4 if i==1 else 3):
            leaf(V((R(-.19,-.1),j*.079+R(-.017,.017),0)),R(-.21,.22),R(.27,.44) if i==1 else R(.2,.32),R(.009,.018) if i==1 else .025,8+j%3 if i==1 else 14,R(.07,.22) if i==1 else R(.22,.43))
    elif i in (2,7):stick(.42 if i==2 else .53,.008 if i==2 else .026,14 if i==2 else 15)
    elif i==3:split_husk(V(),.079)
    elif i in (5,9):
        L=.5 if i==5 else .78
        def spine(t):return V((L*t,.022*sin(t*5),.006+.003*cos(t*7)))
        wood([spine(k/16) for k in range(17)],.009,.002,9,8)
        for side in [-1,1]:
            for j in range(15):
                t=.13+.055*j+.012*side
                if i==9 and rng.random()<.36:continue
                leaf(spine(t),side*(1.18-.68*t+R(-.1,.1)),L*(.58-.29*t)*R(.72,1.1),.012,rng.choice([8,9,10]),R(.04,.18))
    elif i==6:
        for j in range(15):
            q=radial(j*2.4+R(-.21,.21))*(.031*sqrt(j)*R(.84,1.12))
            r=R(.007,.016)
            nut(q,r,rng.choice([9,13,14]))
            wood([q+Z*r*1.94,q+Z*r*2.16+radial(j)*.004],.0019,.0008,14,5)
    elif i==8:
        for j in range(6):
            p=radial(j*2.4+R(-.31,.31))*(.065*sqrt(j)*R(.90,1.12))
            for k in range(5):leaf(p,k*tau/5+j,R(.031,.046),.013,11 if j%3 else 12,.13)
            nut(p,.006,12)
            for k in range(7):
                d=radial(k*tau/7)
                wood([p+d*.004+Z*.004,p+d*.007+Z*R(.008,.016)],.00052,.0008,12,3)
for i,name in enumerate(names):
    rng=random.Random(940+i);R=rng.uniform
    verts,faces,uv=[],[],[]
    build(i)
    offset=V([(min(a)+max(a))/2 if j<2 else min(a) for j,a in enumerate(zip(*verts))])
    mesh=b.data.meshes.new(name)
    mesh.from_pydata([v-offset for v in verts],[],faces)
    assert not mesh.validate()
    layer=mesh.uv_layers.new()
    for loop in mesh.loops:layer.data[loop.index].uv=uv[loop.vertex_index]
    mesh.materials.append(mat)
    mesh.polygons.foreach_set('use_smooth',[True]*len(faces))
    ob=b.data.objects.new(name,mesh)
    b.context.collection.objects.link(ob)
    b.ops.object.select_all(action='DESELECT')
    ob.select_set(True)
    print(name,len(faces)*2,flush=True)
    b.ops.export_scene.fbx(filepath=str(out/(name+'.fbx')),use_selection=True,object_types={'MESH'},path_mode='STRIP')
    ob.location=((i%4-1.5)*1.1,i//4-1,0)
b.ops.file.pack_all()
b.context.preferences.filepaths.save_version=0
b.ops.wm.save_as_mainfile(filepath=str(root/'GroundLitter.blend'))
