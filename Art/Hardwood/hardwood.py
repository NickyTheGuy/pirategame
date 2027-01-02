from pathlib import Path
from math import *
import bpy as b, numpy as np, random
from mathutils import Vector as V
root=Path(__file__).resolve().parent
out=root.parents[1]/'Assets'/'Hardwood'
out.mkdir(exist_ok=True)
b.ops.wm.read_factory_settings(use_empty=True)
names=["Cay","Rainshade","Headland","Greenheart","Gully","Squall","Lantern","Cove","Highwood","Saltbend"]
colors=[(43,96,38),(82,135,46),(128,117,42),(26,79,48),(49,112,51),(130,166,51),(81,130,103),(65,98,43),
        (33,91,56),(64,124,53),(95,146,59),(36,94,61),(22,78,41),(56,109,70),(67,105,34),(149,151,60)]
N=2048
S=N//4
ng=np.random.default_rng(3052)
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
for tile,color in enumerate(colors[:8]):
    slot=tile%16
    variant=tile//16
    area=np.s_[tile//4*S:(tile//4+1)*S,tile%4*S:(tile%4+1)*S]
    grain=noise(430,349)
    tissue=noise(13,15)+.46*noise(56,92)+.23*grain
    mid=np.exp(-((u/(.026-.015*y))**2))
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
    # Fine tributaries follow the local direction of the side veins.
    tissue+=.35*noise(85,66)
    pores=noise(278,243)
    branch=u*(16+slot%4)+.69*np.abs(phase-np.round(phase))+.095*wax+.04*pores
    net=ridge(branch,.085)*(.45+.55*np.cos(phase*3.14)**2)
    lace=.35*lace+net
    rim=np.clip((u-.922)*36+.27*tissue,0,1)
    age=np.clip(.38*cloud+.31*tissue+.16*grain+.65*u+1.4*y**9-1.49,0,1)
    spot=np.clip((noise(49,64)+.27*grain+.29*cloud-2.24)*2,0,1)
    dry=np.maximum(spot,age)*(.86 if slot in (1,2,5,7,10) else .44)
    tint=[64,60,22]
    shade=6*tissue+3*grain+7*cloud+21*y-14*(1-y)**5+12*rim+10*lace
    leaf=np.array(color)*[.95+.041*variant,.96+.027*variant,1.05-.036*variant]+shade[...,None]+(mid+.36*vein)[...,None]*tint
    leaf+=(cloud+.6*wax)[...,None]*[5,1,-4]
    if slot==6:leaf+=np.clip(1-u*1.65,0,1)[...,None]*[44,49,34]
    leaf+=np.sin(dry*pi)[...,None]*[24,9,-5]
    rgb[area]=leaf*(1-dry[...,None])+dry[...,None]*[105,60,26]
    height[area]=1.56*mid+.51*vein+.142*lace+.039*grain+.083*tissue+.19*wax-.29*dry+.21*rim
    rough[area]=np.clip((.61 if slot in (6,7) else .36)+.037*tissue+.04*cloud+.16*dry+.068*mid,.23,.82)

# Full-width bark strip. Long fissures break into smaller plates with pale lichen.
S=N
y,x=np.mgrid[0:N//2,0:N].astype('f')/np.array([N//2,N])[:,None,None]
warp=noise(10,5)+.35*noise(58,19)+.12*noise(182,67)
axis=x*79+.85*warp+.041*noise(530,230)
crack=ridge(axis,.073)*np.clip(.64+.53*noise(53,12),0,1)
plates=noise(86,18)+.44*noise(240,88)
fleck=noise(770,481)
grain=noise(481,53)+.59*fleck
moss=np.clip((noise(14,9)+.52*noise(45,24)+.25*fleck-1.16)*2,0,1)
# Broken lenticels, transverse scars and weather-darkened recesses.
scab=noise(118,178)+.32*fleck
lenticel=np.clip((scab-1.84)*3,0,1)
scar=ridge(39*y+.49*noise(17,12)+.077*plates,.052)*np.clip(plates-.32,0,1)
fissure=np.maximum(crack,scar*.84)
tone=12*plates+8*grain+7*fleck-52*fissure+6*warp+36*lenticel
rgb[N//2:]=[104,84,68]+tone[...,None]+moss[...,None]*[32,48,37]
height[N//2:]=.44*plates+.18*grain-1.62*fissure+.086*fleck+.29*moss+.34*lenticel
rough[N//2:]=np.clip(.76+.043*plates+.10*moss,.46,.97)
gy,gx=np.gradient(height)
normal=np.stack((-gx,-gy,np.ones_like(gx)),2)
normal/=np.linalg.norm(normal,axis=2,keepdims=True)
mat=b.data.materials.new('Hardwood')
mat.use_nodes=True
nodes=mat.node_tree.nodes
link=mat.node_tree.links.new
bs=nodes.get('Principled BSDF')
for i,(kind,data,pin) in enumerate([('Color',rgb/255,'Base Color'),('Normal',normal*.5+.5,'Normal'),('Roughness',rough[...,None],'Roughness')]):
    im=b.data.images.new('Hardwood'+kind,N,N,alpha=False)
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
thin=op('LESS_THAN',op('MODULO',idxnode.outputs[0],16),8)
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
            if tile==14:uv[-1]=(.006+.988*u0,.508+.484*v0)
            if j and k:faces.append((n-w-1,n-w,n,n-1))


# height, radius, first fork, lean, trunk girth factor, scaffolds, sprays
forms=[(10.8,4.3,.35,.07,1,10,6),(9.6,5.35,.28,-.04,1.22,11,6),
       (7.3,3.45,.29,.26,1.06,9,5),(14.2,4.1,.48,-.025,.94,11,6),
       (6.1,2.45,.3,.08,.78,8,5),(9.2,4.3,.27,-.3,1.14,9,5),
       (12,3.7,.38,.11,.96,10,6),(8.4,4.2,.23,-.1,1.04,10,6),
       (15,5.15,.51,.04,1.12,11,6),(6.9,3.7,.21,.34,1.13,8,6)]
def tube(path,r0,r1,n):
    rows=[]
    X=(path[-1]-path[0]).orthogonal().normalized()
    for j,p in enumerate(path):
        t=j/(len(path)-1)
        d=(path[min(j+1,len(path)-1)]-path[max(0,j-1)]).normalized()
        Y=d.cross(X).normalized()
        X=Y.cross(d)
        radius=r0*(1-t)+r1*t
        ring=[]
        for k in range(n+1):
            a=tau*k/n
            rad=radius*(1+.044*sin(5*a+3*t)+.038*cos(3*a-t*2))
            ring.append(p+rad*(X*cos(a)+Y*sin(a)))
        rows.append(ring)
    grid(rows,14)
    if r1>.032:
        grid([rows[-1],[path[-1]+(q-path[-1])*.015 for q in rows[-1]]],14)

def build():
    rand=random.Random(932+idx)
    R=rand.uniform
    r=H*.029*girth
    wind=V((lean*H,0,0))
    def trunk(t):
        return wind*(fork*t)**1.25+Z*H*fork*t+V((sin(5*t+idx)-sin(idx),sin(4*t),0))*r*.27
    # Sweep closed rings all the way from the root tips to the fork.
    # The angle parameter never folds back, even along the narrow ridges.
    steps=(64,30,8)[level]
    sides=(196,98,28)[level]
    assert not verts
    for j in range(steps+1):
        t=(j/steps)**1.68
        c=trunk(t)
        z=c.z
        ring=[]
        for k in range(sides):
            a=tau*(k/sides-.5/7)
            rad=r*(1-.4*t+.32*exp(-z/.47))
            rad*=1+.043*sin(5*a+3*t)+.038*cos(3*a-t*2)
            for h in range(7):
                seed=h*13.7+idx*3.31
                axis=h*tau/7+.097*sin(seed)+.062*cos(seed*4+z*4)*exp(-z*2)
                offset=atan2(sin(a-axis),cos(a-axis))
                # Narrow terminal runs, wider shoulder ridges, then smooth bole.
                span=.092+.132*(1-exp(-z*4))+.014*sin(seed*7)
                ridge=exp(-.5*(offset/span)**2)
                toe=(3.45+1.09*sin(seed*3))*exp(-z/(.122+.032*cos(seed)))
                shoulder=(1.32+.32*cos(seed*5))*exp(-z/(.49+.12*sin(seed)))
                rad+=r*(toe+shoulder)*ridge
            rad+=r*(.032*sin(9*a+6*t)+.021*cos(19*a-8*t)+.012*sin(33*a+sin(28*t)))
            if hero:rad+=r*.008*sin(57*a+.6*sin(31*t))
            ring.append(c+radial(a)*rad)
        # Allocate more of the atlas to the longer faces beside the buttresses.
        arc=[0.]
        for k in range(sides):arc.append(arc[-1]+(ring[(k+1)%sides]-ring[k]).length)
        for k,p in enumerate(ring):
            u=.42*k/sides+.58*arc[k]/arc[-1]
            v=.64*t+.36*(1-exp(-z/.44))/(1-exp(-H*fork/.44))
            verts.append(p)
            uv.append((.006+.988*u,.508+.484*v))
            if j:
                m=(j-1)*sides+k
                n=(j-1)*sides+(k+1)%sides
                faces.append((m,n,n+sides,m+sides))
    # Cap the fork using the final ring, without splitting the side normals.
    faces.append(tuple(range(steps*sides,(steps+1)*sides)))
    assert len(verts)==sides*(steps+1)
    for i in range(leaders):
        f=(i+.5)/leaders
        a=i*2.4+R(-.26,.26)
        D=radial(a); B=Z.cross(D)
        start=trunk(1 if i==0 else 1-.51*f+R(-.065,.04))
        lateral=W*(.09+.66*f**.72)*R(.81,1.09)
        lift=H*(1-fork)*(.82-.49*f**1.5)*R(.9,1.07)+H*fork*.36*f
        curl=R(-.24,.24)
        def branch(t):
            return start+D*lateral*(.63*t+.37*t*t)+B*(.046*W*sin(8*t+idx)*t)+B*W*curl*sin(t*4)*t+Z*lift*(t+.084*sin(5*t))+wind*.61*t
        n=15 if hero else 6
        tube([branch(k/n) for k in range(n+1)],r*R(.29,.44),.036*H/10,(16,10,5)[level])
        for j in range(5):
            u=.36+.16*j
            p=branch(u)
            angle=a+(j%2*2-1)*R(.64,1.83) if j<4 else a
            direction=radial(angle)
            delta=direction*W*R(.18,.39)+Z*H*R(.055,.17)+wind*.13
            q=p+delta
            elbow=p+delta*.48-Z*H*.027+radial(angle+.91)*W*.082
            control=elbow*2-(p+q)*.5
            def limb(t):return p*(1-t)**2+control*2*t*(1-t)+q*t*t
            segments=(7,3,2)[level]
            tube([limb(step/segments) for step in range(segments+1)],.059*H/10,.014*H/10,(9,6,3)[level])
            for h in range(sprays):
                phase=h*2.4+R(-.47,.47)
                base=limb(.61+.39*h/(sprays-1))
                tip=base+radial(phase)*W*R(.088,.238)+Z*H*R(-.026,.103)
                if not lod:tube([base,tip],.019*H/10,.006*H/10,4)
                else:tube([base,tip],.023*H/10,.005*H/10,3)
                hue=rand.choice([0,0,1,3,4,7,4])
                for k in range(3):
                    twig=base.lerp(tip,.51+.245*k)
                    az=phase+k*2.4+R(-.5,.5)
                    end=twig+radial(az)*W*R(.048,.124)+Z*H*R(-.014,.055)
                    if not lod:tube([twig,end],.009,.0025,5 if hero else 3)
                    for l in range(5):
                        t=.18+l*.205
                        anchor=twig.lerp(end,t)
                        ang=az+2.4*l+R(-.36,.36)
                        d=radial(ang); b0=Z.cross(d)
                        size=R(.31,.51)*(H/10)**.46
                        tilt=R(-.39,.74)
                        droop=R(.18,.57)
                        twist=R(-.62,.62)
                        width=R(.205,.355)
                        tile=rand.choice([hue,hue,hue,4,5 if l==4 else 0])
                        if lod and l not in (1,4):continue
                        if lod:anchor=twig if l==1 else twig.lerp(tip,.28)
                        size*=1.54 if lod else 1
                        tilt+=.14*sin(phase+az)
                        droop+=.07*cos(az*3)
                        if l==4 and sin(phase*2+az)>.43:tile=1
                        if l==0 and sin(phase*3+az)>.88:tile=2
                        rows=[]
                        ts=((0,.034,.135,.32,.55,.76,.93,1) if hero else (0,.54,1) if lod else (0,.22,.5,.79,1))
                        for v in ts:
                            center=anchor+size*(d*v+Z*(tilt*v-droop*v*v)+b0*twist*.22*v*v)
                            w=size*width*(.013+sin(pi*v)**.58)
                            side=b0+Z*(twist*v+.12*sin(6*v+az))
                            midfold=.22+.085*sin(12*v+ang)
                            rows.append([center+w*(m*side+Z*midfold*m*m)*(1+.074*m*sin(az+v*8)) for m in ((1,0,-1) if hero else (1,-1))])
                        grid(rows,tile,ts,ang<0)
for idx,(name,form) in enumerate(zip(names,forms)):

    H,W,fork,lean,girth,leaders,sprays=form
    b.ops.object.select_all(action='DESELECT')
    pair=[]
    for level in range(3):
        hero=level==0
        lod=level==2
        verts,faces,uv=[],[],[]
        build()
        mesh=b.data.meshes.new(name+str(level))
        mesh.from_pydata(verts,[],faces)
        assert not mesh.validate()
        layer=mesh.uv_layers.new()
        for loop in mesh.loops:layer.data[loop.index].uv=uv[loop.vertex_index]
        # A UV split uses loop attributes only, never coincident mesh boundaries.
        sides=(196,98,28)[level]
        for j in range((64,30,8)[level]):
            face=mesh.polygons[(j+1)*sides-1]
            for li in (face.loop_start+1,face.loop_start+2):
                layer.data[li].uv.x=.994
        mesh.materials.append(mat)
        mesh.polygons.foreach_set('use_smooth',[True]*len(faces))
        ob=b.data.objects.new(name+'_LOD'+str(level),mesh)
        b.context.collection.objects.link(ob)
        ob.select_set(True)
        pair.append(ob)
        mesh.calc_loop_triangles()
        print(ob.name,len(mesh.loop_triangles),ob.dimensions[:],min(p.z for p in verts),flush=True)
    b.ops.export_scene.fbx(filepath=str(out/(name+'.fbx')),use_selection=True,object_types={'MESH'},path_mode='STRIP')
    for ob in pair:ob.location=((idx%5-2)*13,(idx//5-.5)*13,0)
    for ob in pair[1:]:ob.hide_render=ob.hide_viewport=True
b.ops.file.pack_all()
b.context.preferences.filepaths.save_version=0
b.ops.wm.save_as_mainfile(filepath=str(root/'Hardwood.blend'))
