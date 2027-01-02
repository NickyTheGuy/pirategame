using PirateGame.Shipwright;
using Unity.Collections;
using Unity.Jobs;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PirateGame.Gunnery
{
    internal sealed partial class PatrolRange
    {
        // The three anchored practice brigs remain in place. Moving berths
        // rotate on replacement, independently of the collision hull index.
        static readonly int[][] commissions={
            new[]{1,20,21,11,22,23,12,24,25,13,26,27,28,29,30,31,32},
            new[]{40,14,33,5,34,16,35,4,36,15,37,6,38,2,39,41,42},
            new[]{7,43,18,44,9,45,17,46,8,47,19,48,3,49}
        };
        internal readonly WarshipModel[] Ships=new WarshipModel[PatrolBrig.Count];
        readonly WarshipModel.Loader loader=new();
        readonly ShotMask[] masks=new ShotMask[PatrolBrig.Count];

        bool Possible(int slot,Vector3 a,Vector3 b)
        {
            var mask=masks[slot];
            if(mask==null || mask.Possible(a,b))return true;
            // The other member of the pair uses the same physics layer.
            var other=masks[slot^1];
            return other!=null && other.Possible(a,b);
        }
        readonly GameObject[] probes=new GameObject[PatrolBrig.Count];
        readonly MeshCollider[,] warshipCloth=new MeshCollider[PatrolBrig.Count,PatrolBrig.MaxSails];
        int waitingForHook=-1;
        bool deployed;
        internal int Orders(int slot,int generation)
        {
            int lane=slot/2;
            return !deployed || Moored(slot) ? lane+1 : Commission(lane,generation);
        }
        static int Commission(int lane,int generation)=>commissions[lane][generation%commissions[lane].Length];

        internal void PassingMerchant(int code)
        {
            // Stage only this trader. Bringing the entire naval patrol
            // alongside would put the player in cannon range during a hail.
            ref var trader=ref Brigs[Berth(code)];
            waitingForHook=-1;
            trader.Position=new Vector2(47,-19);
            trader.Heading=trader.TurnRate=0;
            trader.Speed=4;
        }

        internal static int Berth(int code)=>code>=WarshipPlan.FirstMerchant ?
            (WarshipPlan.Get(code).length<18 ? 1 : WarshipPlan.Get(code).length<27 ? 3 : 5) :
            code<=3 ? 2*code-1 : 1+2*((code%10-1)/3);
        internal void Deploy(int code=0,bool bridge=false)
        {
            deployed=true;
            int chosen=code!=0 ? Berth(code) : -1;
            for(int i=1;i<Brigs.Length;i+=2)
            {
                int id=i==chosen ? code : Orders(i,0);
                // A named drill keeps its other escorts at the established
                // opening positions. Free voyages start with the sugar ship.
                if(code!=0 && i==3 && i!=chosen) id=14;
                if(Brigs[i].Code==id) continue;
                // The berth can be reused by a new commission without
                // passing through the foundering timer. Don't carry the
                // previous frame, planks or any leaks into its successor.
                if(hulls[i].Revision!=0)
                {
                    hulls[i]=new HullDamage();
                    Brigs[i].Scars.Clear();
                    Brigs[i].Trim=Brigs[i].LastHit=0;
                    Brigs[i].FounderedAt=float.PositiveInfinity;
                    Brigs[i].SampleHull(hulls[i],0);
                }
                ChartGuns(WarshipPlan.Get(id));
                Brigs[i].Commission(i,id);
                Muster(i);
                Sync(i);
            }
            if(!bridge || chosen<0) return;
            ref var b=ref Brigs[chosen];
            var plan=b.Plan;
            float beam=plan?.Rail ?? (chosen==1 ? 3.06f : chosen==3 ? 3.84f : 4.29f);
            float across=beam+Boarding.Rail+(plan?.Span ?? 2.2f)+1.6f;
            var station=new Vector2(across,Boarding.Lane-(plan?.gate ?? Gate(chosen/2)));
            waitingForHook=chosen;
            if(b.MerchantCode!=0)
            {
                b.Position=station;
                b.Heading=b.Speed=b.TurnRate=0;
                return;
            }
            ref var lead=ref Brigs[1];
            lead.Position=station+Vector2.up*(Formation.Gap*(chosen/2));
            lead.Heading=lead.Speed=lead.TurnRate=0;
            LineUp();
        }

        internal static System.ReadOnlySpan<Vector2> Sections(in PatrolBrig b) =>
            b.Plan!=null ? b.Plan.sections : Waterline(b.HullIndex);
        int TargetLayers(int i)=>Brigs[i].Plan!=null ? 1<<(5+i/2) : 1<<SparLayer(i/2) | 1<<ShipLayer(i);
        readonly MeshCollider[] timberSurface=new MeshCollider[PatrolBrig.Count];
        internal Collider Skin(int slot)=>timberSurface[slot];

        bool ShipTrace(int i,Vector3 from,Vector3 direction,float distance,float radius,out RaycastHit hit)
        {
            var plan=Brigs[i].Plan;
            // Original brigs have individually recut collision panels.
            return TimberTrace.Trace(geometry,TargetLayers(i),from,direction,distance,radius,
                plan==null ? null : Timber(i),plan,timberSurface[i],out hit,this,i);
        }

        bool ICanvasGaps.OpenSheet(int i,Collider face,Vector3 p,float radius)
        {
            ref var ship=ref Brigs[i];
            if(panels.TryGetValue(face,out int panel))
            {
                if(!ship.Supported(panel)) return true;
                if(ship.Plan==null) return false;
                var sail=ship.Cloth(panel);
                for(int k=0;k<sail.Hits;k++)
                    if(TornCanvas.Clear(p,TornCanvas.Point(sail.Wound(k)),TornCanvas.Naval,radius)) return true;
                return false;
            }
            // One baked surface can carry multiple masts. Filter the actual
            // ship's lost spars, never disable its sister's shared mesh.
            if(ship.Masts.Broken && !hull.Contains(face))
            {
                int slice=FleetWater.Navy(ship);
                if(ship.Plan==null)
                {
                    string part=face.name;
                    if(!part.Contains("lower mast") && !part.Contains("yard, lifts") &&
                        !part.Contains("gaff, boom")) return false;
                    int side=part.StartsWith("Fore") ? 1 : part.StartsWith("Main") ? 0 : MastState.Nearest(slice,p);
                    // The lower length stays on deck, including its shot surface.
                    return ship.Masts.Hits(side)==4 && (!part.Contains("lower mast") || p.y>MastState.Hinge);
                }
                if(MastState.Bowsprit(slice,p)) return false;
                // A mizzen or foremast can rise from a raised deck. Keep
                // its stump solid while shots above it pass through.
                if(p.y<=MastState.Hinge) return false;
                int shaft=MastState.Shaft(slice,p);
                if(shaft>=0) return ship.Masts.Hits(shaft)==4 && p.y>FleetSpars.On(slice)[shaft].Snap;
                var station=p;
                if(ship.MerchantCode==0 && ship.ShipTier>=4)
                {
                    float yaw=ship.ShipTier switch {4=>.407f,5=>.417f,6=>.45f,7=>.49f,8=>.432f,_=>.5f};
                    station.z+=p.x*Mathf.Tan(yaw);
                }
                if(ship.Masts.Hits(MastState.Nearest(slice,station))==4) return true;
            }
            return false;
        }

        internal bool DeckBelow(int slot,Vector3 from,out RaycastHit hit) =>
            ShipTrace(slot,from,Vector3.down,2.06f,0,out hit);

        internal bool SparSurface(int slot,Vector3 from,Vector3 direction,out RaycastHit hit) =>
            ShipTrace(slot,from,direction,.56f,0,out hit)
                && !hull.Contains(hit.collider) && !panels.ContainsKey(hit.collider);

        internal bool ClearDeckShot(int i,Vector3 point,Vector3 direction,float distance)=>
            !ShipTrace(i,point,direction,distance,0,out _);

        // The next commission is fixed as soon as a ship founders. Use the
        // sinking interval to load it, but attach no collider or visible hull
        // until the normal clear-berth check or an authoritative snapshot.
        sealed class Relief
        {
            internal readonly WarshipPlan plan;
            internal readonly WarshipModel model;
            NativeArray<EntityId> ids;
            JobHandle bake;
            internal Relief(WarshipPlan plan,WarshipModel.Loader loader)
            {
                this.plan=plan;
                model=new WarshipModel(plan.key,loader);
            }

            internal void Advance()
            {
                if(ids.IsCreated || !model.Prepare())return;
                int count=0;
                foreach(var mesh in model.Probes)if(mesh)count++;
                ids=new NativeArray<EntityId>(count,Allocator.Persistent);
                int index=0;
                foreach(var mesh in model.Probes)if(mesh)ids[index++]=mesh.GetEntityId();
                bake=new CookMeshes {Meshes=ids}.Schedule(count,1);
                JobHandle.ScheduleBatchedJobs();
            }

            internal void Release(bool keep)
            {
                if(ids.IsCreated)
                {
                    bake.Complete();
                    ids.Dispose();
                }
                if(!keep)model.Dispose();
            }
        }

        readonly Relief[] relief=new Relief[PatrolBrig.Count];
        internal WarshipPlan Upcoming(int i)=>relief[i]?.plan;

        void ClearRelief()
        {
            for(int i=1;i<relief.Length;i+=2)
            {
                relief[i]?.Release(false);
                relief[i]=null;
            }
        }

        internal void PrepareRelief(bool remote)
        {
            // Clients receive commissions in snapshots rather than Deploy.
            // Predict assets only. Bind checks the actual plan on arrival.
            if(!deployed && !(remote && (Ships[1]!=null || Ships[3]!=null || Ships[5]!=null)))return;
            for(int i=1;i<Brigs.Length;i+=2)
            {
                ref var ship=ref Brigs[i];
                if(relief[i]==null && float.IsPositiveInfinity(ship.FounderedAt))continue;
                var plan=Moored(i) || float.IsPositiveInfinity(ship.FounderedAt) ? null :
                    WarshipPlan.Get(Commission(i/2,ship.Generation+1));
                if(plan==ship.Plan)plan=null;
                if(relief[i]?.plan!=plan)
                {
                    relief[i]?.Release(false);
                    if(!remote)ChartGuns(plan);
                    relief[i]=plan==null ? null : new Relief(plan,loader);
                }
                relief[i]?.Advance();
            }
        }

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
                timberSurface[i]=null;
                for(int p=0;p<PatrolBrig.MaxSails;p++) warshipCloth[i,p]=null;
            }
            masks[i]?.Dispose();
            Ships[i]?.Dispose();
            Ships[i]=null;
            masks[i]=null;
        }

        void Bind(int i)
        {
            var p=Brigs[i].Plan;
            if(p!=null && Ships[i]?.Root.name==p.key) return;
            var ready=relief[i];
            relief[i]=null;
            ready?.Release(ready.plan==p);
            Retire(i);
            if(p==null) return;
            var m=Ships[i]=ready?.plan==p ? ready.model : new WarshipModel(p.key,loader);
            m.Finish();
            masks[i]=new ShotMask(m.Probes);
            var root=probes[i]=new GameObject(p.title+" firing surfaces"){layer=5+i/2};
            SceneManager.MoveGameObjectToScene(root,scene);
            for(int k=0;k<m.Probes.Length;k++)
            {
                if(!m.Probes[k]) continue;
                var surface=root.AddComponent<MeshCollider>();
                surface.sharedMesh=m.Probes[k];
                if(k==0) { hull.Add(surface); timberSurface[i]=surface; }
                if(k>=2)
                {
                    int panel=k-2;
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
            gunRoutes[index]=new GunRoute[n];
            for(int i=0;i<n;i++)
            {
                var post=p.posts[i];
                crew[i]=new Watchman {Feet=post.at,Role=post.role,Gun=-1,
                    Facing=(short)(i==0 ? 0 : post.at.x<0 ? -90 : 90),
                    Weapon=Firearm(post.role==WatchRole.Rifleman,Brigs[index].Grade)};
            }
        }

        // The two bow chasers share a deck on the galliot. A shipwright
        // helps with the starboard piece without changing the commissioned roster.
        static int HandAt(WarshipPlan.Gun g) => g.bow && g.side>0 ? 1 : g.hand;

        internal int Serving(PatrolBattery battery,int gun)
        {
            var plan=Brigs[2*PatrolBattery.Tier(gun)+1].Plan;
            if(plan==null) return Gunner(gun);
            uint port=battery.Guns[gun].Turn;
            if(port>=plan.guns.Length || plan.guns[port].side!=PatrolBattery.Side(gun)) return -1;
            return HandAt(plan.guns[port]);
        }

        internal GunLoading Loading(PatrolBattery battery,int gun,GunBattery.State? display=null)
        {
            var plan=Brigs[2*PatrolBattery.Tier(gun)+1].Plan;
            var state=display ?? battery.Guns[gun];
            return plan!=null && state.Turn<plan.guns.Length
                ? GunLoading.Naval(plan.guns[state.Turn],state) : GunLoading.British(battery,gun,state);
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
                if(at%n!=first || !Watch[ship][HandAt(g)].Available) continue;
                if(station<0) station=i;
                if(at==pick){station=i;break;}
            }
            return station>=0;
        }

        // Plot short detours on this deck only. The two guns of a pair are
        // on opposite beams. A blocked path must never jump a stair or mast.
        struct GunRoute
        {
            internal Vector3 goal;
            internal float retry;
            internal System.Collections.Generic.List<Vector3> path;
        }
        readonly GunRoute[][] gunRoutes=new GunRoute[PatrolBrig.Count][];
        const int Width=65, Depth=67, Cells=Width*Depth;
        const float Pitch=.23f;
        readonly int[] viaGun=new int[Cells],openGun=new int[Cells];
        static readonly int[] Steps={1,-1,Width,-Width};

        void WalkGunDeck(int ship,int slot,Vector3 from,Vector3 goal,float dt,GunCrossing crossing)
        {
            ref var r=ref gunRoutes[ship][slot];
            var path=r.path??=new System.Collections.Generic.List<Vector3>();
            if(goal!=r.goal)
            {
                path.Clear();
                r.goal=goal;
                r.retry=0;
            }
            if(path.Count==0)
            {
                if((r.retry-=dt)>0) return;
                PathToGun(ship,slot,from,goal,path,crossing);
                if(path.Count==0){r.retry=.47f;return;}
            }
            int k=path.Count-1;
            var dest=Vector3.MoveTowards(from,path[k],CrewWatch.SprintSpeed*dt);
            if(dest==from){path.RemoveAt(k);return;}
            if(!Move(ship,slot,dest))
            {
                path.Clear();
                r.retry=.21f;
                return;
            }
            if(dest==path[k]) path.RemoveAt(k);
        }

        void PathToGun(int ship,int slot,Vector3 from,Vector3 goal,System.Collections.Generic.List<Vector3> path,GunCrossing crossing)
        {
            var line=Watch[ship];
            var plan=Brigs[ship].Plan;
            var stores=StorePlan.Navy(Brigs[ship].Code);
            uint broken=Brigs[ship].BrokenStores;
            // Centre the search on the crossing. Anchor the first cell to
            // the feet so the first step cannot clip a corner on a mast.
            var grid=new GunGrid(from,goal);
            var o=grid.Origin;
            Vector3 Cell(int k)=>grid.Cell(k);
            int source=grid.source;
            if((uint)source>=Cells)return;
            if(broken!=0 || (crossing!=null && !crossing.Matches(from,goal)))crossing=null;
            System.Array.Fill(viaGun,-1);
            // Block only nearby live bodies, using the same spacing as Move.
            for(int i=0;i<line.Length;i++)
            {
                if(i==slot || line[i].Health.Dead) continue;
                var p=BodyAt(line[i]);
                if(Mathf.Abs(p.y-from.y)>CharacterBody.Height || from.y>=p.y+CharacterBody.Height ||
                    from.y<=p.y-CharacterBody.Height) continue;
                int x=Mathf.RoundToInt((p.x-o.x)/Pitch),z=Mathf.RoundToInt((p.z-o.z)/Pitch);
                for(int a=Mathf.Max(0,z-3);a<=Mathf.Min(z+3,Depth-1);a++)
                for(int b=Mathf.Max(0,x-3);b<=Mathf.Min(x+3,Width-1);b++)
                {
                    int at=a*Width+b;
                    // CharacterBody.Blocks for a stationary point. All cells
                    // share the same height and the step has zero length.
                    var cell=Cell(at);
                    if(new Vector2(cell.x-p.x,cell.z-p.z).sqrMagnitude<.68f*.68f)viaGun[at]=-2;
                }
            }
            viaGun[source]=source;
            int start=0,end=0,last=-1;
            openGun[end++]=source;
            while(start<end)
            {
                int k=openGun[start++];
                if(crossing!=null)
                {
                    int mask=crossing.ways[k];
                    if((mask&GunCrossing.Arrived)!=0){last=k;break;}
                    for(int s=0;s<Steps.Length;s++)
                    {
                        if((mask&(1<<s))==0)continue;
                        int j=k+Steps[s];
                        if(viaGun[j]!=-1)continue;
                        viaGun[j]=k;
                        openGun[end++]=j;
                    }
                    continue;
                }
                var here=Cell(k);
                if((here-goal).sqrMagnitude<.27f*.27f){last=k;break;}
                foreach(int step in Steps)
                {
                    int j=k+step;
                    if(j<0 || j>=Cells || viaGun[j]!=-1 || Mathf.Abs(k%Width-j%Width)>1) continue;
                    var there=Cell(j);
                    if(!plan.Floor(there,out float y,broken:broken) || Mathf.Abs(y-from.y)>.02f)
                    {viaGun[j]=-2;continue;}
                    if(stores.Blocks(here,there,broken)) continue;
                    viaGun[j]=k;
                    openGun[end++]=j;
                }
            }
            if(last<0) return;
            if(plan.Floor(goal,out float floor,broken:broken) && Mathf.Abs(floor-from.y)<.02f) path.Add(goal);
            for(int k=last;k!=source;k=viaGun[k])
                if(k==last || path.Count==0 ||
                    Vector3.Cross(Cell(k)-Cell(viaGun[k]),path[path.Count-1]-Cell(k)).sqrMagnitude>.00001f)
                    path.Add(Cell(k));
        }

        void ServePorts(int index,WarshipPlan p,float dt,bool fighting)
        {
            int lane=index/2;
            var crew=Watch[index];
            var order=Lines[index];
            var chart=ReadyCrossings(p.code);
            int start=PatrolBattery.Start(lane),end=PatrolBattery.Start(lane+1);
            // Turn is the same physical port used by the shot, shader and clients.
            // Do not let the next round rotate a channel until its push is over.
            if(fighting)
                for(int i=start;i<end;i++)
                {
                    ref var s=ref watchBattery.Guns[i];
                    if(s.Ready && NavalPort(i,out int port,s.Shot)) s.Turn=(uint)port;
                }
            for(int port=0;port<p.guns.Length;port++)
            {
                var g=p.guns[port];
                int j=HandAt(g);
                ref var h=ref crew[j];
                if(h.Health.Disabled) continue;
                int prior=h.Gun;
                bool busy=prior>=0 && !watchBattery.Guns[prior].Ready;
                if(!fighting && !busy){h.Gun=-1;continue;}
                int side=g.bow ? g.side : fighting ? WorkingSide(order,prior,watchBattery,h.Feet.x)
                    : PatrolBattery.Side(prior);
                if(side!=g.side) continue;
                var goal=p.working[port];
                var before=h.Feet;
                if((goal-before).sqrMagnitude>.09f)
                {
                    WalkGunDeck(index,j,before,goal,dt,chart?[port]);
                }
                var walk=h.Feet-before;
                h.Gun=-1;
                h.Action=TaskAtSea.Ready;
                h.Facing=(short)(g.bow ? 0 : side*90);
                if(walk.sqrMagnitude>.00001f)
                {
                    h.Action=TaskAtSea.Walk;
                    h.Facing=(short)Mathf.RoundToInt(Mathf.Atan2(walk.x,walk.z)*Mathf.Rad2Deg);
                }
                if((h.Feet-goal).sqrMagnitude>.32f*.32f) continue;
                for(int i=start;i<end;i++)
                {
                    if(PatrolBattery.Side(i)!=side || Serving(watchBattery,i)!=j) continue;
                    h.Gun=(sbyte)i;
                    h.Action=TaskAtSea.Gun;
                    h.Facing=(short)((g.bow ? 0 : side*90)+watchBattery.Guns[i].Traverse);
                    break;
                }
            }
        }

        void SailWatch(int index,WarshipPlan p,Vector2 delta,float across,float now,float dt)
        {
            var crew=Watch[index];
            var line=Lines[index];
            ref var ship=ref Brigs[index];
            if(Mathf.Abs(across)>2) line.Side=across<0 ? -1 : 1;
            bool engaged=EngagedAt(index);
            bool close=engaged && delta.sqrMagnitude<32*32 && ship.Afloat(now);
            for(int j=0;j<crew.Length;j++)
            {
                ref var h=ref crew[j];
                if(h.Action==TaskAtSea.Surrender) continue;
                h.Reaction.Step(dt);
                if(h.Health.Disabled)
                {
                    h.Gun=-1;
                    if(!ship.Boarded || !h.Health.Staggered)
                        Move(index,j,h.Feet+h.Health.Step(dt));
                    continue;
                }
                if(ship.Boarded){h.Gun=-1;continue;}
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
            if(index%2==1 && watchBattery!=null && !ship.Boarded && ship.Afloat(now))
                ServePorts(index,p,dt,engaged && !mooredDrill);
        }
    }
}
