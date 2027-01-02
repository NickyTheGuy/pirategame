from pathlib import Path
from math import *
import bpy as b, numpy as np, random
from mathutils import Vector as V
root=Path(__file__).resolve().parent
out=root.parents[1]/'Assets'/'TropicalShrubs'
out.mkdir(exist_ok=True)
b.ops.wm.read_factory_settings(use_empty=True)
# Name, branch height and spread, leaders, side shoots, blades per shoot,
# blade length and half width ratio, palette, crown falloff, lean.
forms=[
 ('BeachGrape',.79,.71,10,5,10,.184,.48,[0,0,1,2],.61,.08),
 ('CoralBloom',1.08,.56,12,6,12,.134,.235,[3,3,4,5],.42,.04),
 ('SilverThicket',.65,.75,14,6,14,.126,.155,[6,6,7],.64,.17),
 ('TorchLeaf',1.37,.42,10,0,26,.49,.134,[8,8,9,10],.56,.04),
 ('GoldenBell',1.23,.72,9,6,11,.175,.18,[4,5,7],.59,.08),
 ('IndigoBerry',1.86,.69,8,7,12,.146,.27,[0,3,3,4],.33,.09),
 ('EmeraldFan',1.10,.68,11,3,10,.286,.286,[3,4,4,5],.54,.08),
 ('WindwardBush',1.63,.69,9,6,13,.161,.17,[1,4,6,7],.48,.86)]
colors=[(45,95,52),(98,134,57),(164,77,39),(25,76,43),(54,115,46),(141,174,44),(101,139,117),(155,170,96),
        (98,23,47),(156,41,54),(200,79,63),(235,44,21),(246,170,22),(53,32,73),(105,73,43),(213,164,89)]
N=4096
S=N//8
ng=np.random.default_rng(625)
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
for tile,color in enumerate(colors*4):
    slot=tile%16
    variant=tile//16
    area=np.s_[tile//8*S:(tile//8+1)*S,tile%8*S:(tile%8+1)*S]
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
        age=np.clip(.38*cloud+.31*tissue+.16*grain+.65*u+1.4*y**9-1.49,0,1)
        spot=np.clip((noise(49,64)+.27*grain+.29*cloud-2.24)*2,0,1)
        dry=np.maximum(spot,age)*(.86 if slot in (1,2,5,7,10) else .44)
        tint=[104,32,9] if slot<3 else [93,61,24] if slot>=8 else [64,60,22]
        shade=6*tissue+3*grain+7*cloud+21*y-14*(1-y)**5+12*rim+10*lace
        leaf=np.array(color)*[.95+.041*variant,.96+.027*variant,1.05-.036*variant]+shade[...,None]+(mid+.36*vein)[...,None]*tint
        leaf+=(cloud+.6*wax)[...,None]*[5,1,-4]
        leaf+=np.sin(dry*pi)[...,None]*[24,9,-5]
        rgb[area]=leaf*(1-dry[...,None])+dry[...,None]*[105,60,26]
        height[area]=1.56*mid+.51*vein+.142*lace+.039*grain+.083*tissue+.19*wax-.29*dry+.21*rim
        rough[area]=np.clip((.61 if slot in (6,7) else .36)+.037*tissue+.04*cloud+.16*dry+.068*mid,.23,.82)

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
mat=b.data.materials.new('Tropical')
mat.use_nodes=True
nodes=mat.node_tree.nodes
link=mat.node_tree.links.new
bs=nodes.get('Principled BSDF')
for i,(kind,data,pin) in enumerate([('Color',rgb/255,'Base Color'),('Normal',normal*.5+.5,'Normal'),('Roughness',rough[...,None],'Roughness')]):
    im=b.data.images.new('Tropical'+kind,N,N,alpha=False)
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
            verts.append(V((p.x,p.y,max(0,p.z))))
            u0=k/(w-1)
            v0=ts[j] if ts else j/(len(rows)-1)
            uv.append(((tile%8+.025+.95*(1-u0 if flip else u0))/8,(tile//8+.025+.95*v0)/8))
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
def sphere(p,size,slot):
    m=3 if lod else 10 if close else 5
    grid([[p+size*(radial(tau*k/m)*sin(a)+Z*cos(a)) for k in range(m+1)] for a in ([pi-.012-j*(pi-.024)/7 for j in range(8)] if close else [pi-.025,2.16,1.04,.025])],slot)
def blade(p,a,L,slant,bow,twist,slot):
    D=radial(a)
    B=Z.cross(D)
    rows=[]
    steps=(2 if idx in (1,2,4) else 3) if lod else 9 if idx in (0,3,6) else 4 if idx in (1,2,5) else 6
    if close: steps=(22,13,12,22,14,15,20,14)[idx]
    seed=random.Random(int(1e7*(a+twist+L)))
    tile=slot+16*seed.randrange(4)
    flip=seed.random()<.5
    phase=seed.uniform(0,tau)
    skew=seed.uniform(-.11,.11)
    power=(.50 if idx==0 else .76)+seed.uniform(-.08,.08)
    ts=[]
    for j in range(steps+1):
        t=(1-cos(pi*j/steps))*.5 if close else j/steps
        ts.append(t)
        along=L*(t*cos(slant)+.22*bow*t*t)
        mid=p+D*along+Z*L*(t*sin(slant)-bow*t*t)+B*(twist*.21*t*t*L)
        profile=sin(pi*t)**power*(1+skew*(2*t-1))
        if idx==3: profile*=1.2-.55*t
        if idx==6: profile*=1+.105*sin(t*24+a)
        width=L*ratio*(.005+profile)*(1.36 if lod else 1)
        side=B*cos(t*twist)+Z*sin(t*twist)
        across=[-1,1] if lod or (not close and idx==2 and sin(a)<0) else [-1,0,1]
        if close and idx in (0,3,6): across=[-1,-.5,0,.5,1]
        up=D.cross(side).normalized()
        row=[]
        for k in across:
            ripple=sin(17*t+phase+k*2.3)
            edge=k*(1+.012*sin(41*t+phase+2*k)*k*k+skew*k*sin(pi*t)+.025*ripple*k*k)
            cup=.11*abs(k)+k*k*(.095+.065*ripple+.04*sin(8*t+a))
            row.append(mid+width*(side*edge+up*cup))
        rows.append(row)
    return [list(reversed(row)) for row in rows],tile,ts,flip

from mathutils.bvhtree import BVHTree
from itertools import product
from collections import defaultdict
def place_leaf(p,a,length,slant,bow,twist,col):
    key=tuple(p)+(a,)
    gen=random.Random(a+length)
    options=[(a,length,slant,twist)]
    for n in range(24):
        spread=min(1,.23+.085*n)
        scale=1 if n<5 else .88 if n<12 else .72 if n<19 else .54
        options.append((a+gen.uniform(-2,2)*spread,length*scale,
                        max(-.62,min(1.47,slant+gen.uniform(-.95,.95)*spread)),
                        twist+gen.uniform(-.35,.35)))
    if not close:
        if key not in chosen:return
        options.insert(0,chosen[key])
    for option in options:
        angle,size,slope,roll=option
        rows,tile,ts,flip=blade(p,angle,size,slope,bow,roll,col)
        points=[V((v.x,v.y,max(0,v.z))) for row in rows for v in row]
        cells=list(product(*(range(floor(min(axis)/cell),floor(max(axis)/cell)+1)
                             for axis in zip(*points))))
        w=len(rows[0])
        tris=[tri for n in range(w,len(points)) if n%w
              for tri in ((n-w-1,n-w,n),(n-w-1,n,n-1))]
        tree=BVHTree.FromPolygons(points,tris,all_triangles=True)
        nearby=set().union(*(space[c] for c in cells))
        if any(tree.overlap(other) for other in nearby):continue
        for c in cells:space[c].add(tree)
        if close:chosen[key]=option
        # Freeze the tested diagonals so export cannot change the surface.
        start=len(verts)
        first=len(faces)
        grid(rows,tile,ts,flip)
        faces[first:]=[(start+i,start+j,start+k) for i,j,k in tris]
        return
def bloom(p,a):
    axis=(radial(a)+Z*.76).normalized()
    E=Z.cross(axis).normalized(); F=axis.cross(E)
    if idx==1:
        for i in range(0,9,5 if lod else 1):
            ray=E*cos(i*2.4)+F*sin(i*2.4)
            tip=p+ray*.018*sqrt(i)+axis*(.078-.003*i)
            wood([p,tip],.003,.005,11,3)
            if lod: grid([[tip+E*x+F*y for x in [-.028,.028]] for y in [-.024,.024]],11)
            else:
                for j in range(4):
                    r=E*cos(j*pi/2+i)+F*sin(j*pi/2+i)
                    v=axis.cross(r)
                    if close:
                        grid([[tip+r*.025*t+axis*(.006*sin(t*2.2)+.002*k*k*t)+v*.010*k*(.13+sin(pi*t)**.52) for k in (1,0,-1)] for t in (0,.18,.42,.69,.89,1)],11)
                        continue
                    grid([[tip+r*dist+axis*lift+v*wide*k for k in [-1,1]] for dist,wide,lift in [(0,.003,0),(.015,.011,.006),(.024,.003,.005)]],11)
    elif idx==4:
        rows=[]
        for t,r in ([(j/10,.006+.019*j/10+.054*(j/10)**4) for j in range(11)] if close else [(0,.006),(.43,.016),(.81,.041),(1,.079)]):
            rows.append([p+axis*(.115*t+.013*t*t*cos(5*a))+(E*cos(a)+F*sin(a))*r*(1+.1*sin(5*a)) for a in [tau*i/(10 if lod else 40 if close else 25) for i in range(11 if lod else 41 if close else 26)]])
        grid(rows,12)
        sphere(p+axis*.078,.014,15)
    elif idx==5:
        q=p+radial(a)*.047-Z*.117
        wood([p,q],.004,.001,14,3)
        for j in range(0,8,4 if lod else 1):
            sphere(p.lerp(q,(j+1)/8)+radial(j*2.4)*.014,.019 if lod else .016,13)
def build():
    rng=random.Random(710+idx)
    R=rng.uniform
    for j in range(leaders):
        a=j*2.39996+R(-.18,.18)
        D=radial(a)
        B=Z.cross(D)
        spread=(j/(leaders-1))**.64
        h=H*(1-falloff*spread**1.6)*R(.89,1.11)
        r=radius*spread*R(.87,1.15)
        skew=R(-.16,.16)
        def stem(t):
            return Z*h*t+D*(.025+r*sin(t*1.59)**1.25)+B*skew*sin(pi*t)+V((lean*t**1.6,0,0))
        wood([stem(k/6) for k in range(7)],.018+.009*H,.006,14,7)
        for k in range(shoots+1):
            side=a+2.4*k+R(-.53,.53)
            start=stem(.27+.63*k/max(1,shoots))
            ray=radial(side)
            length=R(.16,.34)*(.69+H*.24)
            rise=R(.069,.25)
            def branch(t):
                if k==shoots:return stem(.71+.29*t)
                return start+ray*(length*t)+Z*(rise*t+.047*sin(t*pi))+V((lean*.25*t,0,0))
            if k!=shoots:wood([branch(t) for t in [0,.5,1]],.009,.002,14,4)
            for i in range(leaves):
                t=.135+.865*i/(leaves-1)
                angle=side+i*2.4+R(-.3,.3)
                size=L*R(.72,1.13)*(1-.25*t**5)
                slant=R(-.24,.36)+.61*t
                bow=R(.21,.57)
                if idx==3: slant=-.08+1.54*t;bow=.75-.58*t
                if idx==7: angle=atan2(sin(angle),cos(angle)+.91)
                twist=R(-.53,.53)
                col=rng.choice(palette)
                if idx==0 and t<.72 and col==2:col=0
                if idx==6 and t>.94:col=5
                if lod and (i%2==1 if idx in (1,2,4,5) else i%3==1): continue
                place_leaf(branch(t),angle,size,slant,bow,twist,col)
            if idx in (1,4,5) and rng.random()<(.29 if idx==1 else .38):
                bloom(branch(1),side)
for idx,(name,H,radius,leaders,shoots,leaves,L,ratio,palette,falloff,lean) in enumerate(forms):
    b.ops.object.select_all(action='DESELECT')
    pair=[]
    chosen={}
    cell=L*.72
    for level in range(3):
        space=defaultdict(set)
        close=level==0
        lod=level==2
        verts,faces,uv=[],[],[]
        build()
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
    for ob in pair:ob.location=((idx%4-1.5)*3.4,(idx//4-.5)*3,0)
    for ob in pair[1:]:ob.hide_render=ob.hide_viewport=True
b.ops.file.pack_all()
b.context.preferences.filepaths.save_version=0
b.ops.wm.save_as_mainfile(filepath=str(root/'TropicalShrubs.blend'))
