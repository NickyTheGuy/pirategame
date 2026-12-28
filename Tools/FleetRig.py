"""Motion bindings for the two fleet bakers, without a second copy of the ship."""
from pathlib import Path
import numpy as np, struct, json, gzip

class Rig:
    def __init__(self,key,out):
        self.key=key
        self.out=out
        self.war=out.name=='Warships'
        self.path=out/'Rig'/(key+'.bytes')
        self.path.parent.mkdir(exist_ok=True)
        self.rows=[]
        self.panels={}
        self.parts={}
        self.eyes={}
        self.trucks=[]
        self.sails=0
        self.flags=0
        if self.war:
            self.guns=next(s['guns'] for s in json.loads((out/'Plans.json').read_text(encoding='utf-8'))['plans'] if s['key']==key)
            self.lines=np.zeros(len(self.guns),int)
        if key.startswith('P'):
            ship=next(s for s in json.loads((out/'Roster.json').read_text(encoding='utf-8'))['ships'] if s['tier']==int(key[1]))
            self.length=ship['length']
            self.helm=ship['helm']['y']
    def bind(self,ob,v,ids,start,points,tri):
        name=ob.name
        flag=name.startswith(('Colours |','Pennant |','Ensign |','Cloth •')) and not any(x in name for x in ('peak halyard','gathered','carved trophy','studding sail'))
        typ=aux=0
        value=shift=0.
        extra=b''
        panel=name.split(' | ')[-1]
        # Take the heel past the taffrail. The cloth, halyard and spar move together.
        if self.key[0]=='P' and name in ('Ensign staff','Colours | No quarter','Halyard | No quarter'):
            shift=-.40
            if name=='Ensign staff':
                assert v[:,2].max()+shift < -self.length*.5
        if name in ('Asta de popa','Ensign | Popa','Driza | Popa'):shift=-.64
        if name in ('Red Ensign and commissioning pennant','Stern staff • shoe and cheeks','Ensign | Red Squadron'):shift=-.96
        if flag:
            typ=200+self.flags
            self.flags+=1
            # Both sides use the same row-major cloth grid, even on textured or forked flags.
            nx=max(ob.data.polygons[0].vertices)
            ny=len(v)//(2*(nx-1))
            nx-=1
            assert nx*ny*2==len(v),(name,len(v),nx,ny)
            u=ids%nx
            w=ids//nx%ny
            # A few early ensigns were modelled fly to pole.
            if v[0,2] < v[nx-1,2]:u=nx-1-u
            extra=np.rint(np.column_stack((u/(nx-1),w/(ny-1)))*255).astype('u1').tobytes()
        elif name.startswith('Canvas |') and self.key[0]=='P':
            typ=150+self.sails
            self.panels[panel]=self.sails
            self.sails+=1
            aux=int(points['f1'][0,3]>=128)
            value=v[:,1].min()
            extra=struct.pack('<i',tri.size)
        elif name.startswith('Roping |') and self.key[0]=='P':
            typ=170+self.panels[panel]
        elif self.key[0]=='P' and name in ('Gaff and boom 1','Gaff and boom 3','Mizzen | sloping lateen yard'):
            typ=149
            panel='Mizzen lateen' if name.startswith('Mizzen') else 'Driver '+name[-1]
        elif self.war and name.endswith((' | carriage',' | barrel pitch',' | trucks & breeching')):
            label,part=name.rsplit(' | ',1)
            loc=(v.min(0)+v.max(0))*.5
            def dist(g):
                p=g['at']
                return np.linalg.norm(loc-[p['x'],p['y'],p['z']])
            gun=min(range(len(self.guns)),key=lambda i:dist(self.guns[i]))
            assert dist(self.guns[gun])<1,(name,loc,gun)
            assert self.parts.setdefault(label,gun)==gun
            typ=gun+1
            aux=int(part=='barrel pitch')
            if part=='trucks & breeching':
                # Identify the artist's material even if the palette changes.
                mask=np.zeros(len(v),bool)
                for face in ob.data.polygons:
                    if ob.data.materials[face.material_index].name.split('.')[0]=='Cord':
                        mask[list(face.vertices)]=True
                self.trucks.append((gun,start,points,mask[ids]))
        elif self.war and name.endswith(' gun strakes'):
            self.tackle(ob,v,ids,start,points)
            return
        elif not shift:return
        if 149<=typ<200:
            # Shorten the foot of the after sail to clear the upper steering deck.
            # Move its yard and edging with it and keep the high attachment fixed.
            scale,offset=1.,0.
            if int(self.key[1])>=5 and panel in ('Mizzen lateen','Driver 1','Driver 3'):
                foot=(self.helm*.5 if self.key=='P9' else self.helm)+1.72
                top={'P5':15.25,'P6':17.32,'P7':18.63,'P8':20.77,'P9':26.36}[self.key]
                scale=(top-self.helm-2.75)/(top-foot)
                offset=top*(1-scale)
            extra=struct.pack('<ff',scale,offset)+extra
        self.rows.append(struct.pack('<iiBBff',start,len(points),typ,aux,value,shift)+extra)

    def tackle(self,ob,v,ids,start,points):
        # The two falls and breech strop were joined to the gun strakes in
        # the art. Work from the original six-sided tube rings before welding,
        # not the packed vertex order, tint or proximity to a neighbouring gun.
        me=ob.data
        slots=[i for i,m in enumerate(me.materials) if m.name.split('.')[0]=='Cord']
        if not slots:return
        faces=np.empty(len(me.polygons),'i4')
        me.polygons.foreach_get('material_index',faces)
        cord=np.zeros(len(v),bool)
        for f in np.flatnonzero(np.isin(faces,slots)):
            cord[list(me.polygons[int(f)].vertices)]=True
        raw=np.flatnonzero(cord).reshape(-1,8,6)
        lookup=np.full(len(v),-1,'i4')
        lookup[ids]=np.arange(len(ids))
        mounts=np.array([list(g['at'].values()) for g in self.guns])
        records=[]
        for run in raw:
            centres=v[run].mean(axis=1)
            a,b=centres[[0,-1]]
            i=int(np.argmin(np.linalg.norm(mounts-a,axis=1)))
            g=self.guns[i]
            k,s=g['side'],g['scale']
            j=np.sign(a[2]-mounts[i,2])
            lug=mounts[i]+[-k*.462*s,-.344*s,j*.405*s]
            high=a[1]-mounts[i,1]+.343*s
            assert abs(abs(a[2]-mounts[i,2])-.423)<.002 and abs(high)<.061,(ob.name,i,a)
            strop=abs(b[2]-mounts[i,2])<.01
            if not strop and high<.01:
                self.eyes[i,j]=b
            u=np.linspace(0,1,8)[:,None]
            end=mounts[i]+[-k*.745*s,-.05*s,0] if strop else b
            rest=(1-u)*(lug+[0,high,0])+u*end
            if strop:rest[:,1]-=.048*s*np.sin(np.pi*u[:,0])
            idx=lookup[run]
            assert (idx>=0).all()
            records.append(self.correction(points,idx,i,4 if strop else 3,
                np.arange(8)[:,None],rest[:,None]+v[run]-centres[:,None]))
            self.lines[i]+=1
        if records:self.patch(start,points,records)

    def correction(self,points,idx,gun,group,t,xyz):
        # Sparse replacements in millimetres. Keep the heavy hull, all
        # triangle buffers and the original damage surfaces byte identical.
        rec=np.empty(idx.shape,dtype=[('f0','<u2'),('f1','4u1'),('f2','<i2',3)])
        rec['f0']=idx
        tags=rec['f1']
        tags[...,0]=0 if group==0 else gun+1
        tags[...,1]=group
        tags[...,2]=t
        tags[...,3]=0
        rec['f2']=np.rint((xyz-points['f0'][idx])*1000)
        return rec.ravel()

    def patch(self,start,points,records):
        edits=np.concatenate(records)
        assert len(points)<65536 and len(np.unique(edits['f0']))==len(edits)
        self.rows.append(struct.pack('<iiBBffi',start,len(points),101,0,0.,0.,len(edits))+edits.tobytes())

    def breeching(self,i,start,points,rope):
        g=self.guns[i]
        base=np.array(list(g['at'].values()))
        s,k=g['scale'],g['side']
        forward=np.array([0,0,1]) if g['bow'] else np.array([k,0,0])
        right=np.cross([0,1,0],forward)
        up=np.array([0,1,0])
        v=(points['f0']-base)/s
        x,z=v@right,v@forward
        edits=[]
        for sign in (-1,1):
            # The two S1 chasers share very little space between them.
            # Seat four separate bolts in the forecastle instead of midair.
            if g['bow']:
                eye=base+sign*.642*right-.748*up+.73*forward
            else:
                eye=self.eyes[i,-k*sign].copy()
                eye[1]=base[1]-.598*s
            ring=np.flatnonzero((~rope)&(x*sign>.65))
            assert len(ring)==84,(self.key,i,len(ring))
            centre=base+s*(sign*.757*right-.433*up+.615*forward)
            edits.append(self.correction(points,ring,i,0,0,points['f0'][ring]+eye-centre))
            cord=np.flatnonzero(rope&(x*sign>0))
            idx=cord[z[cord].argsort()].reshape(13,6)
            assert np.max(np.ptp(z[idx],axis=1))<.06
            startpoint=base+s*(sign*.405*right-.344*up-.462*forward)
            u=np.linspace(0,1,13)[:,None]
            radial=points['f0'][idx]-points['f0'][idx].mean(axis=1,keepdims=True)
            rest=startpoint*(1-u)+eye*u
            rec=self.correction(points,idx,i,2,np.arange(13)[:,None],rest[:,None]+radial)
            rec['f1'][:,3]=np.rint(128+2000*(radial.reshape(-1,3)@right)/s)
            edits.append(rec)
        self.patch(start,points,edits)

    def save(self,verts,check):
        if self.war:
            assert len(self.trucks)==len(self.guns)
            assert np.array_equal(self.lines,[0 if g['bow'] else 6 for g in self.guns]),(self.key,self.lines)
            for truck in self.trucks:self.breeching(*truck)
        if check:
            with gzip.open(self.out/(self.key+'.bytes'),'rb') as src:
                n=struct.unpack('<i',src.read(4))[0]
                src.read(20)
                original=src.read(n*20)
                for i,row in enumerate(self.rows):
                    first,size=struct.unpack_from('<ii',row)
                    span=verts[first:first+size].tobytes()
                    if original[first*20:(first+size)*20]==span:continue
                    # A distant ornament can have different tessellation in another bake.
                    # Rebind only when the complete moving span has an exact, unique match.
                    pos=original.find(span)
                    assert pos>=0 and pos%20==0 and original.find(span,pos+1)<0,(self.key,first,size)
                    self.rows[i]=struct.pack('<i',pos//20)+row[4:]
        else:n=len(verts)
        assert 1<=self.flags<=9 and self.sails<=16
        if self.war:
            assert sorted(self.parts.values())==list(range(len(self.guns))),(self.key,len(self.parts))
        self.path.write_bytes(struct.pack('<ii',n,len(self.rows))+b''.join(self.rows))
        print('Rig',self.out.name,self.key,len(self.parts),self.flags,self.sails,flush=True)
