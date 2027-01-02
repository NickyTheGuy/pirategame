"""Blender -b -t 5 -P Tools/BakeWarships.py -- <art root> [B4 S1 ...].
From the project's Fleet Dock baker. Preserve the walking decks, full gun
stations and separate damage surfaces. The watch is issued at runtime.
"""
from pathlib import Path
import bpy, gzip, numpy as np, sys, struct


args=sys.argv[sys.argv.index('--')+1:]
sys.path.insert(0,str(Path(__file__).resolve().parent))
from FleetRig import Rig
from MerchantRig import MerchantRig
check='--rig-only' in args
if check:args.remove('--rig-only')
art=Path(args[0]).resolve()
out=Path(__file__).resolve().parents[1]/'Assets/Shipwright/Resources/Warships'
out.mkdir(parents=True, exist_ok=True)
folders={'B':'AdmiraltyFleet','S':'ArmadaFleet'}

def field(items, key, size, dtype=np.float32):
    a=np.empty((len(items),size),dtype)
    items.foreach_get(key,a.reshape(-1))
    return a

def material(mat):
    if not mat:return np.array([120,72,39,0],np.uint8)
    if mat.name in palette:return palette[mat.name]
    nodes=mat.node_tree.nodes if mat.node_tree else []
    bs=next((n for n in nodes if n.type=='BSDF_PRINCIPLED'),None)
    tex=next((n.image for n in nodes if n.type=='TEX_IMAGE' and n.image and n.image.size[0]>0),None)
    rgb=np.asarray((bs.inputs[0].default_value if bs else mat.diffuse_color)[:3])
    idx=0
    if tex and (bs is None or bs.inputs[0].is_linked):
        if tex.name not in slices:
            # Resampling in a disposable process leaves the source blend intact.
            tex.scale(res,res)
            rgba=np.empty((res,res,4),np.float32)
            tex.pixels.foreach_get(rgba.ravel())
            pixels=np.rint(np.clip(rgba,0,1)*255).astype(np.uint8)
            slices[tex.name]=pixels.tobytes()
        idx=list(slices).index(tex.name)+1
        rgb=np.ones(3)
    c=np.r_[np.rint(np.clip(rgb,0,1)**(1/2.2)*255), idx].astype(np.uint8)
    palette[mat.name]=c
    return c

def build(key):
    global res,slices,palette
    import json
    station=art/('BritishFleet47' if key[0]=='B' else 'ArmadaFleet')/('T'+key[1]+'.json')
    merchant=key.startswith('M')
    if merchant:station=art/'Plans'/(key[1:]+'.json')
    plan=json.loads(station.read_text(encoding='utf-8'))
    height=0 if merchant else plan['z'][1]
    folder=art/('Models' if merchant else folders[key[0]])
    stem=key[1:] if merchant else 'T'+key[1]
    bpy.ops.wm.open_mainfile(filepath=str(folder/(stem+'.blend')))
    scene=bpy.context.scene
    res=256
    palette,slices={},{}
    parts=[];near=[];far=[];offset=0
    surfaces=[[],[],[],[]]
    rig=MerchantRig(key,out,plan) if merchant else Rig(key,out)
    for inst in bpy.context.evaluated_depsgraph_get().object_instances:
        ob=inst.object
        if ob.type!='MESH' or not inst.show_self or ob.hide_render:continue
        if merchant and ob.name.startswith('Freight '):continue
        if ob.name.startswith(('Watch |','Service musket','Side steps and rope','Flax |')):continue
        if ob.parent and ob.parent.type=='ARMATURE' or any(m.type=='ARMATURE' for m in ob.modifiers):continue
        me=ob.data
        if not me.loop_triangles: continue
        v=field(me.vertices,'co',3)
        transform=np.asarray(inst.matrix_world,dtype=np.float32)
        v=(v@transform[:3,:3].T+transform[:3,3])[:,[0,2,1]]
        v[:,1]-=height
        if np.ptp(v,axis=0).max()<.08:continue
        loops=field(me.loop_triangles,'loops',3,np.int32)
        if np.linalg.det(transform[:3,:3])>0:loops=loops[:,::-1]
        vi=field(me.loops,'vertex_index',1,np.int32).ravel()
        cols=np.asarray([material(m) for m in me.materials] or [material(None)])
        if merchant and ob.name.startswith('Cloth •'):
            # A zero texture index would erase the artist's panel UVs and
            # interpolate exactly at the shader's linen/wood threshold.
            if 'Merchant linen' not in slices:
                pixels=np.full((res,res,4),255,np.uint8)
                pixels[1::2,:,:3]-=5
                pixels[:,1::2,:3]-=3
                slices['Merchant linen']=pixels.tobytes()
            cols[:,3]=list(slices).index('Merchant linen')+1
        col=cols[field(me.loop_triangles,'material_index',1,np.int32).ravel()]
        uv=field(me.uv_layers.active.data,'uv',2) if me.uv_layers.active and np.any(cols[:,3]) else np.zeros((len(vi),2),np.float32)
        uv[~np.isfinite(uv)]=0
        uv=np.clip(uv,-2048,2048)
        # One color and texture index per vertex. Weld shared face corners.
        record=np.empty(len(vi),dtype='3f4,4u1,2f2')
        record['f0']=np.rint(v[vi]*200)*.005
        record['f1'][loops.ravel()]=np.repeat(col,3,axis=0)
        record['f2']=uv
        record['f2'][record['f1'][:,3]==0]=0
        _,keep,remap=np.unique(record.view('V20'),return_index=True,return_inverse=True)
        points=record[keep]
        tri=remap.ravel()[loops]
        tri=tri[(np.diff(np.sort(tri,axis=1),axis=1)>0).all(axis=1)]
        name=ob.name
        # Clear the two gates above the upper walking surface.
        if name.startswith(('Upper |','Weather |')) and 'planks' not in name:
            loc=points['f0'][tri]
            centre=np.mean(loc,axis=1)
            gate=(np.abs(centre[:,2]-plan['gate'])<.78) & (np.abs(centre[:,0])>plan['B']*.31) & (centre[:,1]>.01)
            tri=tri[~gate]
        which=np.rint(points['f0']*4).astype(np.int32)
        _,back=np.unique(np.ascontiguousarray(which).view('V12').ravel(),return_inverse=True)
        far.append(tri[(np.diff(np.sort(back.ravel()[tri],axis=1),axis=1)>0).all(axis=1)]+offset)
        if merchant:
            rig.bind(ob,v,vi[keep],offset,points,tri,surfaces)
        elif 'gun strakes' in name or name.startswith(('Rising floors','Stem, sternpost','Lower wales')):
            surfaces[0].append(tri+offset)
        elif any(q in name for q in ('fitted planks','companionway','barrel pitch','carriage','rails and timberheads')) or name.startswith(('Steps, bands','Capstan','Palo y','Helm |','Yard |')):
            surfaces[1].append(tri+offset)
        elif name.startswith('Canvas |'):
            fore=name.split('| ')[1].startswith(('Jib','Fore','Sprit','Driver 2','Sobrecebadera'))
            surfaces[2+fore].append(tri+offset)
            points['f1'][:,3]+=128 if fore else 64
        if not merchant:rig.bind(ob,v,vi[keep],offset,points,tri)
        near.append(tri+offset)
        parts.append(points)
        offset+=len(points)
    verts=np.concatenate(parts)
    rig.save(verts,check)
    if check:return
    faces=np.concatenate(near).astype('<u4').ravel()
    distant=np.concatenate(far).astype('<u4').ravel() if far else np.empty(0,'<u4')
    print(key,len(verts),len(faces)//3,len(distant)//3,len(slices),list(slices)[:6],flush=True)
    with gzip.GzipFile(str(out/(key+'.bytes')),'wb',compresslevel=3,mtime=0) as file:
        file.write(struct.pack('<5if',len(verts),len(faces),len(distant),res,len(slices),float(scene['Sea' if merchant else 'Waterline'])-height))
        file.write(verts.tobytes())
        file.write(faces.tobytes())
        file.write(distant.tobytes())
        for data in slices.values():file.write(data)
        if surfaces:
            for section in surfaces:
                idx=np.concatenate(section) if section else np.empty(0,dtype=np.int32)
                base,indices=np.unique(idx,return_inverse=True)
                xyz=verts['f0'][base].astype('<f4')
                file.write(struct.pack('<2i',len(base),indices.size))
                file.write(xyz.tobytes())
                file.write(indices.astype('<u4').tobytes())

for key in (args[1:] or [f'{f}{i}' for f in folders for i in range(4 if f=='B' else 1,10)]):
    build(key)
