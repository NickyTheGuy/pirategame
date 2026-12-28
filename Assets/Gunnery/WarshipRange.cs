using PirateGame.Shipwright;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PirateGame.Gunnery
{
    internal sealed partial class PatrolRange
    {
        // The three anchored practice brigs remain in place. Moving berths
        // rotate on replacement, independently of the collision hull index.
        static readonly int[][] commissions={
            new[]{1,11,12,13},new[]{14,5,16,4,15,6,2},new[]{7,18,9,17,8,19,3}
        };
        internal readonly WarshipModel[] Ships=new WarshipModel[PatrolBrig.Count];
        readonly GameObject[] probes=new GameObject[PatrolBrig.Count];
        readonly MeshCollider[,] warshipCloth=new MeshCollider[PatrolBrig.Count,4];
        int waitingForHook=-1;
        bool deployed;
        internal int Orders(int slot,int generation)
        {
            int lane=slot/2;
            return !deployed || Moored(slot) ? lane+1 :
                commissions[lane][generation%commissions[lane].Length];
        }

        internal static int Berth(int code)=>code<=3 ? 2*code-1 : 1+2*((code%10-1)/3);
        internal void Deploy(int code=0,bool bridge=false)
        {
            deployed=true;
            int chosen=code!=0 ? Berth(code) : -1;
            for(int i=1;i<Brigs.Length;i+=2)
            {
                int id=i==chosen ? code : Orders(i,0);
                if(Brigs[i].Code==id) continue;
                Brigs[i].Commission(i,id);
                for(int p=0;p<6;p++) Brigs[i].SetCloth(p,default);
                Muster(i);
                Sync(i);
            }
            if(!bridge || chosen<0) return;
            ref var b=ref Brigs[chosen];
            var plan=b.Plan;
            float beam=plan?.Rail ?? (chosen==1 ? 3.06f : chosen==3 ? 3.84f : 4.29f);
            float across=beam+Boarding.Rail+(plan?.Span ?? 2.2f)+1.6f;
            ref var lead=ref Brigs[1];
            lead.Position=new Vector2(across,Boarding.Lane-(plan?.gate ?? Gate(chosen/2))+Formation.Gap*(chosen/2));
            lead.Heading=lead.Speed=lead.TurnRate=0;
            LineUp();
            waitingForHook=chosen;
        }

        internal static System.ReadOnlySpan<Vector2> Sections(in PatrolBrig b) =>
            b.Plan!=null ? b.Plan.sections : Waterline(b.HullIndex);
        int TargetLayers(int i)=>Brigs[i].Plan!=null ? 1<<(5+i/2) : 1<<SparLayer(i/2) | 1<<ShipLayer(i);
        internal bool ClearDeckShot(int i,Vector3 point,Vector3 direction,float distance)=>
            !geometry.Raycast(point,direction,out _,distance,TargetLayers(i),QueryTriggerInteraction.Ignore);

        void Retire(int i)
        {
            if(probes[i])
            {
                foreach(var c in probes[i].GetComponentsInChildren<Collider>()){
                    c.enabled=false;
                    hull.Remove(c);
                    panels.Remove(c);
                }
                Object.Destroy(probes[i]);
                probes[i]=null;
                warshipCloth[i,1]=warshipCloth[i,3]=null;
            }
            Ships[i]?.Dispose();
            Ships[i]=null;
        }

        void Bind(int i)
        {
            var p=Brigs[i].Plan;
            if(p!=null && Ships[i]?.Root.name==p.key) return;
            Retire(i);
            if(p==null) return;
            var m=Ships[i]=new WarshipModel(p.key,WarshipModel.Unpack(WarshipModel.Source(p.key)),null);
            m.Root.gameObject.SetActive(false);
            var root=probes[i]=new GameObject(p.title+" firing surfaces"){layer=5+i/2};
            SceneManager.MoveGameObjectToScene(root,scene);
            for(int k=0;k<4;k++)
            {
                if(!m.Probes[k]) continue;
                var surface=root.AddComponent<MeshCollider>();
                surface.sharedMesh=m.Probes[k];
                if(k==0) hull.Add(surface);
                if(k>=2)
                {
                    int panel=k==3 ? 1 : 3;
                    panels.Add(surface,panel);
                    warshipCloth[i,panel]=surface;
                }
            }
        }

        internal static Item Firearm(bool rifle,int grade)=>grade switch
        {
            2=>rifle ? Item.FineMusket : Item.FineFlintlock,
            3=>rifle ? Item.OfficerMusket : Item.OfficerFlintlock,
            _=>rifle ? Item.Musket : Item.Flintlock
        };

        void MusterShip(int index,WarshipPlan p)
        {
            int n=p.posts.Length;
            var crew=Watch[index]=new Watchman[n];
            Lines[index]=new RifleLine(p.firstRifle,n);
            patrolPaths[index]=new CrewPath[n];
            for(int i=0;i<n;i++)
            {
                var post=p.posts[i];
                crew[i]=new Watchman {Feet=post.at,Role=post.role,Gun=-1,
                    Facing=(short)(i==0 ? 0 : post.at.x<0 ? -90 : 90),
                    Weapon=Firearm(post.role==WatchRole.Rifleman,Brigs[index].Grade)};
            }
        }

        // A rolling broadside has a bounded number of concurrent shots.
        // Each channel cycles through its file of actual gun ports.
        internal bool NavalPort(int gun,out int station,uint round=0)
        {
            int lane=PatrolBattery.Tier(gun), ship=2*lane+1;
            var plan=Brigs[ship].Plan;
            station=-1;
            int n=(PatrolBattery.Start(lane+1)-PatrolBattery.Start(lane))/2;
            int side=PatrolBattery.Side(gun),first=PatrolBattery.Slot(gun);
            int count=0;
            for(int i=0;i<plan.guns.Length;i++)
                if(plan.guns[i].side==side) count++;
            if(first>=count) return false;
            int pick=first+n*(int)(round%(1+(count-1-first)/n));
            int k=0;
            for(int i=0;i<plan.guns.Length;i++)
            {
                var g=plan.guns[i];
                if(g.side!=side) continue;
                int at=k++;
                if(at%n!=first || Watch[ship][g.hand].Health.Disabled) continue;
                if(station<0) station=i;
                if(at==pick){station=i;break;}
            }
            return station>=0;
        }

        void SailWatch(int index,WarshipPlan p,Vector2 delta,float across,float now,float dt)
        {
            var crew=Watch[index];
            var line=Lines[index];
            ref var ship=ref Brigs[index];
            if(Mathf.Abs(across)>2) line.Side=across<0 ? -1 : 1;
            bool close=Engaged && delta.sqrMagnitude<32*32 && ship.Afloat(now);
            for(int j=0;j<crew.Length;j++)
            {
                ref var h=ref crew[j];
                h.Reaction.Step(dt);
                if(h.Health.Disabled)
                {
                    if(!ship.Boarded || !h.Health.Staggered)
                        Move(index,j,h.Feet+h.Health.Step(dt));
                    continue;
                }
                if(ship.Boarded) continue;
                h.Health.StepMelee(dt,false);
                if(!h.Rifle){h.Action=TaskAtSea.Ready;continue;}
                bool loading=h.FiredAt>0 && now-h.FiredAt<h.ReloadSeconds;
                bool ready=close && h.Feet.y>=0 && h.Feet.x*line.Side>0;
                var action=loading ? TaskAtSea.LoadMusket : ready ? TaskAtSea.Aim : TaskAtSea.Ready;
                if(action!=h.Action)
                {
                    h.Action=action;
                    h.ActionStart=loading ? h.FiredAt : now;
                    h.Facing=(short)(h.Feet.x<0 ? -90 : 90);
                    h.Elevation=0;
                }
            }
        }
    }
}
