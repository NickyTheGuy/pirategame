"""Bind a Merchant Shipyard drawing to the naval mesh and gun rig formats."""
import json, struct
import numpy as np

class MerchantRig:
    def __init__(self,key,out,plan):
        self.key,self.out,self.plan=key,out,plan
        self.rows=[]
        self.flags=0
        self.panels=[]
        self.masts=sorted(plan['mast'],key=lambda m:m['y'])
        self.guns=[g for g in plan['guns'] if not g['lid']]

    def bind(self,ob,v,ids,start,points,tri,surfaces):
        name=ob.name
        def tag(kind,group=0,extra=b''):
            self.rows.append(struct.pack('<iiBBff',start,len(points),kind,group,0,0)+extra)
        if name.startswith(('Carvel |','Sheer |','Transom |','Stem |','Lid |')):
            surfaces[0].append(tri+start)
        elif name.startswith('Cloth •'):
            # Each panel has its own grid, including triangular and sprit sails.
            group=ob.original.users_collection[0].name
            mast=next(i for i,m in enumerate(self.masts) if m['role'] in group)
            front=int('Fore' in group or 'Jib' in name or 'staysail' in name)
            points['f1'][:,3]+=128 if front else 64
            surfaces[2+front].append(tri+start)
            assert len(np.unique(tri))==len(points),name
            self.panels.append((front,mast,len(points),tri.size,start))
        elif name.startswith('Pennant |'):
            # The fly has a pair of sewn edge tubes after its 25 x 13 grid.
            u,w=ids%25,ids//25
            for side in range(2):
                extra=ids>=325+side*100
                u[extra]=np.minimum(24,(ids[extra]-325-side*100)//4)
                w[extra]=side*12
            tag(200+self.flags,0,np.rint(np.column_stack((u/24,w/12))*255).astype('u1').tobytes())
            self.flags+=1
        elif name.startswith(('Carriage |','Swivel |')):
            gun=self.plan['guns'][int(name.split(' | ')[1])-1]
            # The muzzle cap is 1.144 m outboard of the bore pivot.
            gun['x']=round(float(np.max(v[:,0]*gun['side'])-1.144)*gun['side'],4)
            tag(1+self.guns.index(gun),1)
            surfaces[1].append(tri+start)
        elif name.startswith(('Hold |','Waist |','After deck |','Forecastle |','Mast |','Stern |','Bow |','Hatch ','Frame |','Bowsprit |')) or 'yard' in name or 'gaff' in name:
            surfaces[1].append(tri+start)

    def save(self,verts,check):
        assert not check
        assert self.flags and self.panels and all('x' in g for g in self.guns)
        panels=sorted(self.panels,key=lambda p:(p[0],p[-1]))
        for index,(_,mast,n,_,start) in enumerate(panels):
            self.rows.append(struct.pack('<iiBBff',start,n,110+index,mast+1,0,0))
        target=self.out/'Rig'
        target.mkdir(exist_ok=True)
        (target/(self.key+'.bytes')).write_bytes(struct.pack('<ii',len(verts),len(self.rows))+b''.join(self.rows))
        # Intermediate measurements stay outside Resources.
        cache=self.out.parents[3]/'Temp'/'MerchantBake'
        cache.mkdir(parents=True,exist_ok=True)
        (cache/(self.key+'.json')).write_text(json.dumps(dict(panels=panels,guns=self.guns)))
