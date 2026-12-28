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
        self.sails=0
        self.flags=0
        if self.war:
            self.guns=next(s['guns'] for s in json.loads((out/'Plans.json').read_text(encoding='utf-8'))['plans'] if s['key']==key)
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

    def save(self,verts,check):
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
