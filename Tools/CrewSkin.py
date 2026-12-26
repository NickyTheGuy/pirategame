"""Bake the skinned head material with Blender Cycles via JackalGunner.py -- CrewSkin.
All source swatches come from the original crew art. Keep those maps unchanged.
"""
from math import cos, sin, pi, tanh, exp
import bpy

def fade(t,a,b):
    u=max(0,min(1,(t-a)/(b-a)))
    return u*u*(3-2*u)

def fold(t,w):
    return abs((t+w)%(4*w)-2*w)-w

# Median pigments sampled from the same crew swatches as the scalp.
# Values are in sRGB. Copper and white hair need less contrast than black.
pigments=[(40,27,21),(121,60,25),(162,144,127),(43,26,18),(30,20,17),
          (106,71,46),(113,56,23),(173,157,141),(44,29,21)]

def fibres(index):
    # Use the narrow band above the covered crown for a continuous comb of
    # fibres. Bending groups of hairs together avoids evenly spaced stripes.
    # The geometry below exists only during the bake.
    from random import Random
    rng=Random(701+index)
    values=[rng.uniform(-1,1) for _ in range(1024)]
    def noise(x):
        i=int(x)
        t=x-i
        return values[i%1024]+(values[(i+1)%1024]-values[i%1024])*t*t*(3-2*t)
    r,g,b=pigments[index]
    strength=.55 if r>150 else .74 if r>90 else 1
    def pigment(x,t):
        a=x+4*sin(4.8*t+.029*x)+2.1*t*noise(10+x*.033)
        a+=1.1*sin(6*t+.112*x)+.8*noise(90+x*.093+2*t)
        # Broad shadows, ribbons of uneven width, then fine individual lines.
        dark=noise(13.7+a/16)
        band=noise(355+a/4.6)
        grain=noise(48+a/1.61)
        glint=noise(210+(a+3*t*band)/1.12)
        light=.78+.21*t-.26*(1-t)**4+strength*(.25*dark+.40*band+.72*grain+.39*glint)
        light=max(.21,light)
        # Short, pale hairs catch the light at different heights. Vary the
        # bend as well as the value so they never form one bright band.
        gleam=noise(89+(a+1.75*t*grain)/1.65)
        shine=max(0,gleam-.35)**1.45*142+max(0,grain-.30)**2*60
        shine*=(.64+.36*sin(pi*t+1.2*dark)**2)*min(1,48/r+.21)
        if r>90: light+=.19
        warm=noise(170+a/9+1.5*t)
        tone=(r*light+shine+5*warm,g*light+shine*.86,b*light+shine*.75-3*warm)
        return tuple(((min(248,max(6,c))+14.025)/269.025)**2.4 for c in tone)+(1,)
    n=653
    grid=[(x,j/21) for j in range(22) for x in range(n)]
    dest=[((index%3+.02+.96*x/(n-1))/3,(index//3+.936+.049*t)/3) for x,t in grid]
    colours=[pigment(x,t) for x,t in grid]
    return n,dest,colours

def bake(out,names,fit_head,skin_uv,face_profile,jaw_height,sample,registration,hairline):
    scene=bpy.context.scene
    scene.render.engine='CYCLES'
    scene.cycles.samples=1
    scene.render.bake.margin=6
    scene.render.bake.margin_type='EXTEND'
    scene.render.bake.use_clear=False
    sheet=bpy.data.images.new('CrewSkin',width=2048,height=2048,alpha=False)
    for index,role in enumerate(names):
        stops=fit_head(index)
        cx,top,_,_,_,_,_,edge,_,_=registration[index]
        source='GunnerHide' if index==4 else 'JackalFaces' if index<4 else 'MarineCloth' if index==5 else 'PatrolFaces'
        def uv(x,y):
            return ((cx+x)/1254,1-(top+y)/1254)
        def coat(a,row):
            # Project the portrait orthographically across the face. The
            # landmarks and width match the cross sections used by the rig.
            t=abs(a)
            h0=max(12,row-1)
            h=jaw_height(a,h0)
            w=face_profile(h)[0]
            # Keep sampling along the underside as it curves inward. Holding
            # the last facial row here would pull stripes down the throat.
            below=max(0,13-row)+108*max(0,1-row)
            v=sample(stops,h)[0]+min(34,1.5*below)
            h-=below
            x=abs(w*sin(a))*(2.04 if index==0 else 2)
            limit=edge-max(0,v-414)*(.12 if index in (1,4,6) else .25)
            if x>limit-10: x=limit-10+10*tanh((x-limit+10)/10)
            # The two exposed crowns have moving highlights on sculpted hair.
            # Stop the old portrait hair from forming a second dark fringe.
            bare=index in (4,8)
            rise=[46,44,50,44,0,44,47,48,0][index]
            v=max(16,v-rise*fade(h,173,212))
            if bare:
                v=max(v,120+16*fade(t,.55,.91))
            front=uv(x if a>0 else -x,v)
            # Carry cheek and whisker grain around the ear with overlapping
            # projections. Exclude brows, moustache tips and painted ears.
            band=[127,112,119,110,130,122,125,124,115][index]
            y=[311,299,289,302,302,331,307,312,323][index]
            u=band+fold(168*(t-1.18)+.53*h+4*sin(.204*h+12*t)+2*cos(.23*h-19*t),17)
            mid=uv(u,y+fold(1.84*(h-109)-61*t+3*cos(.139*h+22*t)+3*sin(.17*h-18*t),18))
            e=[.807,.85,.79,.78,.9,.87,.83,.73,.74][index]-.12*exp(-.5*((h-29)/18)**2)
            lateral=fade(t,e-.16,e+.29)
            if index==2: lateral=max(lateral,fade(t,.55,.91)*(1-fade(abs(h-73),7,25)))
            whisker=uv([131,130,0,0,152,0,138,0,0][index]+fold(215*t+.27*h,15),
                       437+fold(h*2.13-27*t,18))
            amount=(1-fade(h,66,111))*.95*lateral if index in (0,1,4,6) else 0
            # Blend the portrait's throat with the same skin used in the open
            # shirt. The bearded gunner has no exposed throat on his portrait.
            n=102+fold(a*142+7*sin(row*21+t*3),21)
            throat=uv(n,581+fold(row*238+7*sin(t*4),18))
            grain=((152+fold(140*a,123))/1254,1-(775+fold(249*row+4*sin(a*5),128))/1254)
            under=1-fade(row,.72,1.12)
            shirt=1-fade(row,.47,.77) if index in (0,1,8) else .26
            if index==4: shirt=1
            # Feather the undercut from the temples, past the ears and down
            # the nape. Break up the edge in the direction of the comb.
            fleck=2.6*sin(56*a-.069*h)+1.8*cos(118*a-.14*h)+2*sin(25*a)
            ridge=hairline(index,a)
            if bare:
                # Feather the short undergrowth through the overlapping wisps.
                roots=fade(h+.64*fleck,ridge-7,ridge+11)
            else: roots=fade(h+fleck,ridge-13,ridge+15)
            sideburn=fade(t+.003*fleck,.99,1.28)*(1-fade(t,1.45,1.78))
            roots=max(roots,sideburn*fade(h,89 if index in (1,4,6) else 113,169))
            if index in (1,4,6):
                # The beard starts in stubble, well above its first free tips.
                beard=fade(t,.31,.91)*(1-fade(t,1.31,1.58))
                roots=max(roots,beard*(1-fade(h+fleck,46+26*t,74+26*t)))
            roots*=fade(row,.7,1.1)
            u=fold(177*a-23*sin(.018*h+2*a)+.24*h,134)
            y=fold(1.59*h+22*sin(a*2.3),131)
            col=(0,1,2,3,0,0,1,2,0)[index]
            hair=((157+313.5*col+u)/1254,1-(784-y)/1254)
            if index==4: hair=((470+u)/1254,1-(1097-y)/1254)
            if index==5: hair=((260+u*.31)/1254,1-(48-y*.23)/1254)
            return front,mid,whisker,throat,grain,hair,(lateral,amount,under,under*shirt,roots)

        # A dense UV cage resolves the folds independently of game topology.
        angles=[i*.02 for i in range(-100,101)]
        angles=[-pi,-2.75,-2.5,-2.25]+angles+[2.25,2.5,2.75,pi]
        rows=[i/58 for i in range(58)]+list(range(1,236,2))+[245,260,275,295]
        n=len(angles)
        data=[coat(a,h) for h in rows for a in angles]
        dest=[skin_uv(index,a,h) for h in rows for a in angles]
        def transfer_grid(n,grid):
            faces=[(j,j+1,j+n+1,j+n) for j in range(len(grid)-n) if (j+1)%n]
            mesh=bpy.data.meshes.new(role+' transfer')
            mesh.from_pydata([(u,v,0) for u,v in grid],[],faces)
            mesh.update()
            obj=bpy.data.objects.new(role,mesh)
            scene.collection.objects.link(obj)
            obj.select_set(True)
            bpy.context.view_layer.objects.active=obj
            mesh.materials.append(material)
            return obj,mesh,[l.vertex_index for l in mesh.loops]

        def transfer(output,grid):
            emit=nodes.new('ShaderNodeEmission')
            link(output,emit.inputs[0])
            link(emit.outputs[0],nodes.get('Material Output').inputs[0])
            nodes.active=target
            layer=mapping('Bake',grid)
            mesh.uv_layers.active=layer
            layer.active_render=True
            bpy.ops.object.bake(type='EMIT',use_clear=False,margin=6,uv_layer='Bake')
            bpy.data.objects.remove(obj,do_unlink=True)
            bpy.data.meshes.remove(mesh)

        material=bpy.data.materials.new(role)
        material.use_nodes=True
        nodes=material.node_tree.nodes
        link=material.node_tree.links.new
        target=nodes.new('ShaderNodeTexImage')
        target.image=sheet
        atlas=bpy.data.images.load(str(out/(source+'.png')),check_existing=True)
        obj,mesh,loops=transfer_grid(n,dest)
        def mapping(name,coords):
            layer=mesh.uv_layers.new(name=name)
            layer.data.foreach_set('uv',[c for i in loops for c in coords[i]])
            return layer
        prev=None
        for k,key in enumerate(('Front','Cheek','Whiskers','Neck','Skin','Roots')):
            mapping(key,[p[k] for p in data])
            tex=nodes.new('ShaderNodeTexImage')
            tex.image=atlas
            if key=='Skin':
                tex.image=bpy.data.images.load(str(out/'GunnerHide.png'),check_existing=True)
            if key=='Roots' and index not in (4,5):
                tex.image=bpy.data.images.load(str(out/'JackalWeave.png'),check_existing=True)
            coords=nodes.new('ShaderNodeUVMap')
            coords.uv_map=key
            link(coords.outputs[0],tex.inputs[0])
            if prev is None:
                prev=tex.outputs[0]
                continue
            name=key+'Weight'
            w=mesh.attributes.new(name=name,type='FLOAT',domain='POINT')
            w.data.foreach_set('value',[p[-1][k-1] for p in data])
            attr=nodes.new('ShaderNodeAttribute')
            attr.attribute_name=name
            mix=nodes.new('ShaderNodeMixRGB')
            link(attr.outputs['Fac'],mix.inputs[0])
            link(prev,mix.inputs[1])
            link(tex.outputs[0],mix.inputs[2])
            prev=mix.outputs[0]
        transfer(prev,dest)
        n,dest,colours=fibres(index)
        obj,mesh,loops=transfer_grid(n,dest)
        tint=mesh.color_attributes.new(name='Fibre',type='FLOAT_COLOR',domain='POINT')
        tint.data.foreach_set('color',[c for rgba in colours for c in rgba])
        attr=nodes.new('ShaderNodeAttribute')
        attr.attribute_name=tint.name
        transfer(attr.outputs['Color'],dest)
        bpy.data.materials.remove(material)
        print('Transferred',role,flush=True)
    sheet.filepath_raw=str(out/'CrewSkin.png')
    sheet.file_format='PNG'
    sheet.save()
