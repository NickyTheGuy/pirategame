using UnityEngine;
using System.Threading;
using PirateGame.Shipwright;
using UnityEngine.InputSystem;
using Action = PirateGame.Gunnery.GunBattery.Action;

namespace PirateGame.Gunnery
{
    [DefaultExecutionOrder(-100)]
    public sealed partial class GunView : MonoBehaviour
    {
        sealed class Mount
        {
            public Transform bed, carriage, pivot, barrel, charge, ball;
            public RammerRack rack,classic;
            public MeshRenderer[] bore;
            public GunTackle tackle;
            public PatrolTrucks trucks, tackles;
            public Light flash;
            public CannonAudio.Gun sound;
            public GunEffects effects, skipSpray;
            public uint shot, impact, skip, turn;
            public WarshipPlan plan;
            public bool used;
            public bool settled, installed, crewReload;
            public float traverse, elevation;
            public Vector3 scale;
        }

        sealed class BrigView
        {
            internal readonly FlagWork flags=new();
            internal Transform ship;
            internal Rudder rudder;
            internal BowerAnchors anchors;
            internal PirateModel[] hands;
            internal PirateModel[] replacements;
            internal WarshipPlan next;
            internal int prepared, retired, reserve;
            internal Transform classic;
            internal int commission;
            internal WarshipModel fitted;
            internal RammerRack[] racks;
            internal StoreBatch stores, classicStores;
            internal RifleReport[] reports;
            internal PatrolFlag ensign, pennant;
            internal readonly System.Collections.Generic.List<Renderer>[] lines = new System.Collections.Generic.List<Renderer>[6];
            internal readonly System.Collections.Generic.List<Renderer> details = new();
            internal bool near=true;
            internal readonly MeshRenderer[] whole = new MeshRenderer[6], torn = new MeshRenderer[6];
            internal PlankDamage planks;
            internal SparDamage scars;
            internal ClassicMasts masts;
        }

        // Each ship has its own cloth and scratch arrays. Run the same solver
        // while the main thread poses the crew. Finish before this frame draws.
        sealed class FlagWork
        {
            readonly AutoResetEvent done=new(false);
            readonly WaitCallback solve;
            FleetRig rig;
            PatrolFlag ensign,pennant;
            Quaternion rotation;
            float time,speed,range;
            bool pending,first,second;
            System.Exception failure;

            internal FlagWork()=>solve=Solve;

            internal void Start(BrigView ship,float now,Quaternion turn,float shipSpeed,float detail)
            {
                // Do not enqueue a worker on the frames between cloth ticks.
                if(pending) Finish();
                rig=ship.fitted?.Rig;
                ensign=ship.ensign;
                pennant=ship.pennant;
                if(!(rig!=null ? rig.FlagsDue(now) : ensign.Due(now) || pennant.Due(now)))return;
                time=now;
                rotation=turn;
                speed=shipSpeed;
                range=detail;
                if(!ThreadPool.QueueUserWorkItem(solve)) Solve(null);
                pending=true;
            }

            void Solve(object unused)
            {
                try
                {
                    if(rig!=null) first=rig.PrepareFlags(time,rotation,speed,range);
                    else
                    {
                        first=ensign.Prepare(time,rotation,speed,range);
                        second=pennant.Prepare(time,rotation,speed,range);
                    }
                }
                catch(System.Exception e){failure=e;}
                finally { done.Set(); }
            }

            internal void Finish()
            {
                if(!pending)return;
                done.WaitOne();
                pending=false;
                if(failure!=null)
                {
                    var error=failure;
                    failure=null;
                    throw error;
                }
                if(rig!=null)
                {
                    if(first)rig.UploadFlags();
                }
                else
                {
                    if(first)ensign.Upload();
                    if(second)pennant.Upload();
                }
            }

            internal void Close()
            {
                if(pending)done.WaitOne();
                done.Dispose();
            }
        }

        // The shot stamp persists across lost fleet packets. Only produce one
        // report for a fresh stamp, never for a late join during the reload.
        internal sealed class RifleReport
        {
            readonly GunEffects effects;
            readonly FirearmSound sound;
            float heard;
            internal void Retire()=>Destroy(effects.gameObject);

            internal RifleReport(Transform parent,Transform stock)
            {
                var emitter=Node(parent,"Rifleman smoke");
                effects=emitter.gameObject.AddComponent<GunEffects>();
                sound=new FirearmSound(stock,emitter,false);
            }

            internal void Draw(Transform eye,Ocean.Frame sea,Transform stock,float firedAt,bool returning,float reload=0,Item kind=Item.Musket)
            {
                bool rifle=Stack.IsMusket(kind);
                var tip=new Vector3(0,rifle ? .035f : .076f,FirearmView.Length(kind));
                var pan=new Vector3(.026f,tip.y-.002f,.116f);
                if(stock && !returning && firedAt!=heard && firedAt>0 && sea.Time-firedAt<.5f)
                {
                    var muzzle=stock.TransformPoint(tip);
                    sound.Fire(kind,muzzle);
                    effects.FirearmShot(muzzle,stock.TransformPoint(pan),stock.forward,stock.right,
                        PistolSurface.Air,default,default,rifle,sea);
                }
                heard=firedAt;
                sound.Draw(kind,reload);
                effects.DrawPistol(eye,sea,stock,tip,pan);
            }
        }

        readonly Mount[] patrol = new Mount[PatrolBattery.Count];
        static readonly int DeckFlash = Shader.PropertyToID("_DeckFlash");
        static readonly int VolleyLight=Shader.PropertyToID("_VolleyLights"), VolleyCount=Shader.PropertyToID("_VolleyCount");
        const int MaxLights=6;
        readonly Vector4[] flashes=new Vector4[MaxLights];
        readonly float[] scores=new float[MaxLights];
        int flashCount;
        CarriageModel carriages;
        readonly Mount[] starter = new Mount[GunBattery.Count];
        readonly System.Collections.Generic.List<Mount> guns = new();
        Mount[] mounts;
        internal bool CheckRopes(bool classic)
        {
            foreach(var m in mounts) if(!m.tackle.CheckEnds()) return false;
            if(classic)
                foreach(var m in patrol)
                    if(!m.trucks.CheckEnds() || !m.tackles.CheckEnds()) return false;
            Debug.Log($"PG-Test rope ends on {mounts.Length} pirate and {(classic ? patrol.Length : 0)} patrol mounts");
            return true;
        }

        internal void SwitchBattery()
        {
            foreach(var mount in mounts)
            {
                mount.sound?.Stop();
                mount.bed.gameObject.SetActive(false);
                mount.rack.Mount.gameObject.SetActive(false);
                mount.ball.gameObject.SetActive(false);
                mount.flash.enabled=false;
                mount.settled=false;
            }
            var battery=session.Battery;
            mounts=session.OnJackal ? starter : new Mount[battery.Guns.Length];
            for(int i=0;i<mounts.Length;i++)
            {
                if(!session.OnJackal)
                {
                    if(guns.Count<=i) guns.Add(Rig(null,i));
                    mounts[i]=guns[i];
                }
                var m=mounts[i];
                m.bed.position=battery.Centre(i);
                m.rack.Fit(m.bed.localPosition);
                m.shot=battery.Guns[i].Shot;
                m.skip=m.impact=m.shot;
                AnimateGun(m,i,battery.Guns[i]);
            }
        }
        readonly BrigView[] brigs = new BrigView[PatrolBrig.Count];
        readonly PatrolFittings patrolFittings = new();
        readonly PowderShade shadow=new();
        DeckStores deckStores;
        DeckView deckView;
        readonly GunEffects[] storeHits=new GunEffects[4];
        readonly StoreDebris[] spillage=new StoreDebris[32];
        int nextStoreHit;
        readonly GunCycle aim = new();
        GunEffects guide;
        CannonAudio sounds;
        bool audioPaused;
        DeckSession session;
        Camera eyes;
        Material paint;
        RammerModel rammers;
        Canvas reticle;
        RectTransform dotRect;
        Texture2D dot, hand, ring;
        UnityEngine.UI.RawImage hitMarker;
        float hitAt=float.NegativeInfinity;
        internal bool HitVisible => hitMarker.enabled && reticle.enabled;
        internal bool WoundVisible(int ship,int post) => brigs[ship].hands[post].Wounded;
        internal bool Fallen(int ship,int post) => brigs[ship].hands[post].Settled;
        internal void ConfirmHit() => hitAt=Time.time+GunEffects.FlashAt;
        internal bool GuideVisible => guide.gameObject.activeSelf;
        internal void HideSightForCapture() => reticle.gameObject.SetActive(false);
        internal void RestoreSight() => reticle.gameObject.SetActive(true);
        internal bool LightingSight=>sightMatch?.Visible==true;
        internal float VentGap(int gun,JackalRig operatorRig=null,bool pirate=true)
        {
            var flash=(pirate ? mounts : patrol)[gun].effects;
            var tip=operatorRig ? operatorRig.MatchTip : sightMatch.Tip;
            return Vector3.Distance(session.Sea.ToWorld(tip),flash.Vent);
        }
        internal bool RammerVisible(int gun) => mounts[gun].rack.Staff.gameObject.activeInHierarchy;
        internal bool RammerParked(int gun) => mounts[gun].rack.Parked;
        internal RammerRack RammerAt(int gun,bool pirate) => (pirate ? mounts : patrol)[gun].rack;
        internal bool FiringSound(int gun) => mounts[gun].sound?.Firing==true;
        internal bool HandlingSound(int gun) => mounts[gun].sound?.Working==true;
        internal bool ImpactSound(int gun) => mounts[gun].sound?.Striking==true;
        internal bool SkipSound(int gun) => mounts[gun].sound?.Skipping==true;
        internal void AimForCapture(float traverse,float elevation)
        {
            aim.Traverse=traverse;
            aim.Elevation=elevation;
        }
        internal Transform PatrolDeck(int slot) => brigs[slot].fitted?.Root ?? brigs[slot].classic;
        internal PirateModel WatchModel(int ship,int slot)
        {
            // A commission can change before the next visual refresh.
            var hands=brigs[ship]?.hands;
            return hands!=null && (uint)slot<hands.Length ? hands[slot] : null;
        }
        internal float GripError(int gun,PirateModel hire=null)
        {
            bool british=hire==null;
            var shaft=RammerAt(gun,!british)?.Staff;
            if(!shaft || !shaft.gameObject.activeInHierarchy) return float.PositiveInfinity;
            if(british)
            {
                var load=session.Range.Loading(session.Enemy,gun);
                int worker=session.Range.Serving(session.Enemy,gun);
                var hands=brigs[2*PatrolBattery.Tier(gun)+1].hands;
                return (uint)worker<hands.Length && hands[worker]!=null ?
                    hands[worker].GripError(shaft,load.Side) : float.PositiveInfinity;
            }
            return hire.GripError(shaft,GunLoading.Jackal(session.Battery,gun).Side);
        }
        internal bool RingVisible => reticle.enabled && image.texture == ring;
        UnityEngine.UI.RawImage image;
        int selected = -1;
        float walkFov, sendAfter;
        Pose walkView;
        bool dirty;
        // DeckCannon is authored facing -Z, with its trunnions 2.158 units above the wheels.
        internal static readonly Vector3 ModelScale = new(.32f, .79f/2.158f, GunBattery.Reach/3.825f);
        internal static readonly Vector3 ModelOffset = new(0, -.79f, -2.67f*ModelScale.z);
        internal static readonly Quaternion ModelFacing = Quaternion.Euler(0,180,0);
        // Correct the baked 11.8 degree pitch after fitting the height and reach independently.
        internal static readonly Quaternion RestPitch = Quaternion.Euler(
            -Mathf.Atan(Mathf.Tan(11.8f*Mathf.Deg2Rad)*ModelScale.y/ModelScale.z)*Mathf.Rad2Deg,0,0);
        internal static bool BarrelPart(string name) => name == "Cannon" || name == "CannonRing";
        internal static Vector3 BoreScale(Vector3 size) => new(size.y,size.z,size.x);

        internal System.Collections.Generic.IEnumerable<object> Initialize(DeckSession deck, DeckView view, Camera camera)
        {
            session = deck;
            deckView = view;
            deckStores = view.Stores;
            eyes = camera;
            sounds=new CannonAudio();
            paint = Resources.Load<Material>("DeckPaint");
            rammers=new RammerModel();
            mounts=starter;
            enabled = false;
            BuildReticle();
            for (int i = 0; i < mounts.Length; i++)
            {
                mounts[i] = Rig(view.Ship, i);
                yield return null;
            }
            for (int i = 0; i < brigs.Length; i++)
            {
                var target = brigs[i] = BuildTarget(view, i);
                yield return null;
                for (int j = 0; j < target.hands.Length; j++)
                {
                    var hand = session.Range.Watch[i][j];
                    var m = target.hands[j] = new PirateModel(PirateModel.British(hand.Role),target.ship,i*16+j,
                        duty:hand.Role,shipTier:target.commission);
                    m.Root.localPosition = hand.Feet;
                    m.Root.localRotation = Quaternion.Euler(0,hand.Facing,0);
                    yield return null;
                }
                target.ship.gameObject.SetActive(false);
            }
            guide = Node(transform, "Shot path").gameObject.AddComponent<GunEffects>();
        }

        static Transform Node(Transform parent, string name)
        {
            var node = new GameObject(name).transform;
            node.SetParent(parent, false);
            return node;
        }

        Mount Rig(Transform ship, int i)
        {
            string label = ship ? GunBattery.Label(i) : "Pirate gun "+(i+1);
            var gun = new Mount();
            if(ship) foreach (string suffix in new[] { " - carriage", " - trucks & breeching", " - barrel pitch" })
                ship.Find(label + suffix).gameObject.SetActive(false);
            gun.bed = Node(transform, label);
            gun.bed.position = session.Battery.Centre(i);
            gun.bed.rotation = session.Battery.Axis(i,0,0);
            gun.carriage = Node(gun.bed, "Recoil");
            gun.pivot = Node(gun.carriage, "Elevation");
            var model = Node(gun.carriage,"DeckCannon");
            model.SetLocalPositionAndRotation(ModelOffset, ModelFacing);
            model.localScale = ModelScale;
            gun.tackle=new GunTackle(model,gun.bed,paint);
            gun.barrel = Node(gun.pivot, "Bore");
            // Preserve the authored trunnion while separating pitch from carriage recoil.
            gun.pivot.localRotation = RestPitch;
            carriages ??= new CarriageModel();
            gun.bore=carriages.Fit(gun.tackle,gun.barrel);
            gun.rack=rammers.Make(transform);
            gun.rack.Fit(gun.bed.localPosition);
            AddEffects(gun,label);
            AnimateGun(gun, i, default);
            return gun;
        }

        void AddEffects(Mount gun, string label)
        {
            // Match the shot carried on watch (83 mm radius at crew scale).
            gun.charge = Part("Fresh shot", gun.pivot, Vector3.zero, Vector3.one*(.166f*.93f), "222431", true);
            gun.ball = Part("Round shot", transform, Vector3.zero, Vector3.one*.215f, "191826", true);
            gun.ball.gameObject.SetActive(false);
            gun.flash = Node(transform, "Muzzle flash").gameObject.AddComponent<Light>();
            gun.flash.enabled = false;
            gun.flash.color = new Color(1,.59f,.215f);
            gun.flash.range = 6.7f;
            gun.effects = Node(transform, label + " effects").gameObject.AddComponent<GunEffects>();
        }

        Mount PatrolMount(Transform ship, Transform model, int index)
        {
            string label = PatrolBattery.Label(index);
            var gun = new Mount { bed = Node(ship,label) };
            gun.bed.localPosition = PatrolBattery.Pivot(index);
            gun.bed.localRotation = GunBattery.Bore(PatrolBattery.Facing(index),0,0);
            gun.carriage = Node(gun.bed,"Recoil");
            gun.pivot = Node(gun.carriage,"Elevation");
            // The British barrel is modelled at four degrees above horizontal.
            gun.pivot.localRotation = Quaternion.Euler(-4,0,0);
            model.Find(label+" | carriage").SetParent(gun.carriage,true);
            PatrolTrucks Fit(string part,bool tackle)
            {
                var mesh=model.Find(label+" | "+part).GetComponent<MeshFilter>();
                mesh.transform.SetParent(gun.carriage,true);
                return new PatrolTrucks(mesh,gun.carriage,tackle);
            }
            gun.trucks=Fit("trucks & breeching",false);
            gun.tackles=Fit("side tackles",true);
            var barrel=model.Find(label+" | barrel pitch");
            if (Vector3.Distance(barrel.position,gun.bed.position)>.015f)
                throw new System.InvalidOperationException("Misaligned "+label+" on "+model.name);
            barrel.SetParent(gun.pivot,true);
            AddEffects(gun,"Patrol "+label);
            return gun;
        }

        BrigView BuildTarget(DeckView view, int index)
        {
            var target = new BrigView { classic = Node(transform, "Brig " + index) };
            target.ship=target.classic;
            var model = PatrolRange.Model(index);
            target.rudder = new Rudder(model,true);
            model.SetParent(target.ship, false);
            foreach (var mesh in model.GetComponentsInChildren<MeshRenderer>())
            {
                var paints = mesh.sharedMaterials;
                string part=mesh.name;
                for (int i = 0; i < paints.Length; i++) paints[i] = view.ShipPaint(paints[i],part);
                mesh.sharedMaterials = paints;
                if (mesh.name.StartsWith("Bower anchors") && session.Range.Moored(index))
                {
                    var gear = mesh.GetComponent<MeshFilter>();
                    if (index == 0) view.Anchors = BowerAnchors.Jackal(gear, view.Ship);
                    target.anchors = new BowerAnchors(gear, index / 2);
                }
                if (mesh.name.StartsWith("Ensign") && mesh.name.EndsWith("1707"))
                    target.ensign = new PatrolFlag(mesh.GetComponent<MeshFilter>(),target.ship,index,false);
                if (mesh.name.StartsWith("Pennant"))
                    target.pennant = new PatrolFlag(mesh.GetComponent<MeshFilter>(),target.ship,index,true);
                int line=PatrolCanvas.Lines(mesh.name);
                if (line>=0) (target.lines[line] ??= new()).Add(mesh);
                if (mesh.name.StartsWith("Interior ") || mesh.name.Contains("ratlines") ||
                    mesh.name.Contains("pin rail") || mesh.name.Contains("side tackles") ||
                    mesh.name.Contains("head robands")) target.details.Add(mesh);
                int panel = PatrolCanvas.Panel(mesh.name);
                if (panel < 0) continue;
                target.whole[panel] = mesh;
                var cloth = Node(target.ship, mesh.name + " torn").gameObject;
                cloth.AddComponent<MeshFilter>().sharedMesh = session.Range.Surface(index,panel);
                target.torn[panel] = cloth.AddComponent<MeshRenderer>();
                target.torn[panel].sharedMaterial = paints[0];
            }
            int tier=index/2;
            for (int i=PatrolBattery.Start(tier);i<PatrolBattery.Start(tier+1);i++)
            {
                var rack=rammers.Make(target.classic);
                rack.Fit(PatrolBattery.Pivot(i));
                if(index%2==0) continue;
                var station=patrol[i]=PatrolMount(target.ship,model,i);
                station.rack=station.classic=rack;
            }
            target.masts=new ClassicMasts(target.classic,index/2);
            patrolFittings.Fit(model,target.details);
            target.planks = new PlankDamage(target.ship, view.Finish);
            target.classicStores=deckStores.Live(target.classic,"B"+(tier+1));
            target.details.Add(target.classicStores.Renderer);
            target.ship=Node(transform,"Watch "+index);
            target.classic.SetParent(target.ship,false);
            target.commission=tier+1;
            target.hands=new PirateModel[session.Range.Watch[index].Length];
            target.reports=new RifleReport[target.hands.Length];
            return target;
        }

        // Snapshot damage carries the broken item bit. Match it to a
        // nearby segment of a live or just-finished shot for the kick.
        // Missing or late tracks use the nearest rail as a fallback.
        Vector3 StoreImpact(Vector3 at,int slot)
        {
            var guns=slot<0 ? session.Enemy.Guns : session.Battery.Guns;
            float best=2.24f;
            Vector3 direction=default;
            for(int i=0;i<guns.Length;i++)
            {
                ref readonly var shot=ref guns[i];
                if(shot.Shot==0 || (!shot.Flying &&
                    (shot.Impact==GunCycle.Impact.None || session.Sea.Time-shot.ImpactTime>.42f)))continue;
                var offset=shot.Position-at;
                float time=Vector3.Dot(offset,shot.Velocity)/Mathf.Max(1,shot.Velocity.sqrMagnitude);
                if(time<-.04f || time>.39f)continue;
                var gap=offset-shot.Velocity*time+Vector3.down*(4.905f*time*time);
                float rank=gap.sqrMagnitude+time*time*3.7f;
                if(rank>=best)continue;
                direction=shot.Velocity.normalized;
                best=rank;
            }
            return direction;
        }

        void DrawStores(StoreBatch batch,uint broken,int slot=-1)
        {
            uint lost=batch.Refresh(broken);
            if(lost==0) return;
            var sea=session.Sea;
            foreach(var item in batch.Plan.Items)
            {
                if((item.bit&lost)==0) continue;
                bool cloth=item.kind==StorePlan.Kind.Canvas;
                var centre=item.at+Vector3.up*((cloth ? .21f : .48f)*item.scale);
                var at=sea.ToWorld(batch.transform.TransformPoint(centre));
                var travel=StoreImpact(at,slot);
                var direction=travel==Vector3.zero ? -Mathf.Sign(item.at.x)*Vector3.right :
                    batch.transform.InverseTransformDirection(Quaternion.Inverse(sea.Rotation)*travel);
                int index=nextStoreHit++;
                ref var splinters=ref spillage[index%spillage.Length];
                splinters??=new StoreDebris(Node(transform,"Loose fittings"));
                splinters.Break(batch,slot,item,direction,sea.Time);
                ref var effect=ref storeHits[index%storeHits.Length];
                if(!effect) effect=Node(transform,"Scattered stores").gameObject.AddComponent<GunEffects>();
                effect.Impact(at,(travel==Vector3.zero ? Vector3.up : travel)*GunCycle.Speed,
                    cloth ? GunCycle.Impact.Canvas : GunCycle.Impact.Wood,Vector3.up);
            }
        }

        // Preparing a sailor never makes them visible or advances their pose.
        // Use an active parent for setup even when the old ship is underwater.
        PirateModel PrepareHand(BrigView b,int slot,int index,WarshipPlan plan)
        {
            var role=plan.posts[index].role;
            var actor=new PirateModel(PirateModel.British(role),transform,slot*16+index,
                duty:role,shipTier:plan.Outfit,fleet:plan.Merchant ? MerchantCrew.Nation(plan.code)==Registry.Spanish ? "Spanish" : "British" :
                    plan.code>10 ? "Spanish" : "British",trade:plan.Merchant ? plan.code : 0);
            actor.Root.gameObject.SetActive(false);
            actor.Root.SetParent(b.ship,false);
            return actor;
        }

        void PrepareWatch(BrigView b,int i,WarshipPlan current,bool visible)
        {
            var next=session.Range.Upcoming(i);
            // The new commission can arrive before its first visible frame.
            if(b.next!=null && b.next==current)return;
            if(next!=b.next)
            {
                if(b.replacements!=null)
                    foreach(var actor in b.replacements)if(actor!=null)Destroy(actor.Root.gameObject);
                b.next=next;
                b.prepared=b.retired=0;
                b.replacements=next==null ? null : new PirateModel[next.posts.Length];
            }
            if(next==null)return;
            if(b.prepared<b.replacements.Length)
            {
                int j=b.prepared++;
                b.replacements[j]=PrepareHand(b,i,j,next);
            }
            // The last four seconds of sinking are already invisible. Spread
            // teardown over those frames instead of freeing a full watch at once.
            if(!visible && b.retired<b.hands.Length)
            {
                int j=b.retired++;
                if(b.hands[j]!=null)Destroy(b.hands[j].Root.gameObject);
                b.hands[j]=null;
            }
        }

        void DrawTargets()
        {
            if(localScars)
            {
                localScars.Follow(PirateHull,session.Hull,0,session.PirateTier);
                localScars.gameObject.SetActive(!session.Range.JackalHull.Masts.Damaged);
            }
            deckView.BeginWatchFrame();
            var sea = session.Sea;
            var cameraPosition = eyes.transform.position;
            var cameraForward = eyes.transform.forward;
            float scale = DeckView.DetailScale(eyes);
            for (int i = 0; i < brigs.Length; i++)
            {
                var b = brigs[i];
                ref var state = ref session.Range.Brigs[i];
                var pose = state.At(sea.Time);
                var pos = sea.ToDeck(pose.position);
                bool visible = session.ShowingDeck && state.Visible(sea.Time) && pos.sqrMagnitude < 400*400;
                if(b.next!=null || session.Range.Upcoming(i)!=null)
                    PrepareWatch(b,i,state.Plan,state.Visible(sea.Time));
                if(b.scars)
                {
                    b.scars.Follow(b.ship,session.Range.Timber(i),state.Generation,state.Code);
                    b.scars.gameObject.SetActive(!state.Masts.Broken);
                }
                if (visible != b.ship.gameObject.activeSelf) b.ship.gameObject.SetActive(visible);
                if (!visible) continue;
                var fitted=session.Range.Ships[i];
                if(b.commission!=state.Code || b.fitted!=fitted || b.hands.Length!=session.Range.Watch[i].Length)
                {
                    b.commission=state.Code;
                    b.ship.name=state.MerchantCode!=0 ? state.Plan.title : state.Fleet+" T"+state.ShipTier;
                    b.classic.gameObject.SetActive(fitted==null);
                    if (b.fitted != fitted)
                    {
                        b.stores = fitted == null || state.Plan.Merchant ? null : deckStores.Live(fitted.Root, state.Plan.key);
                        b.racks=null;
                        if(fitted!=null)
                        {
                            b.racks=new RammerRack[state.Plan.guns.Length];
                            for(int g=0;g<b.racks.Length;g++)
                            {
                                var port=state.Plan.guns[g];
                                var rack=b.racks[g]=rammers.Make(fitted.Root);
                                rack.Fit(port.at,port.scale,port.bow,port.lane);
                            }
                        }
                    }
                    b.fitted=fitted;
                    // The shot follows its firing channel. A rammer belongs
                    // to its port even on ships with more guns than channels.
                    if(i%2==1)
                        for(int g=PatrolBattery.Start(i/2);g<PatrolBattery.Start(i/2+1);g++)
                        {
                            var m=patrol[g];
                            var parent=fitted!=null ? b.ship : m.pivot;
                            m.charge.SetParent(parent,false);
                            m.classic.Park();
                            m.rack=fitted==null ? m.classic : null;
                            m.charge.gameObject.SetActive(false);
                            m.settled=false;
                        }
                    if(fitted!=null)
                    {
                        fitted.Root.SetParent(b.ship,false);
                        fitted.Root.gameObject.SetActive(true);
                    }
                    foreach(var actor in b.hands)
                        if(actor!=null){actor.Root.gameObject.SetActive(false);Destroy(actor.Root.gameObject);}
                    foreach(var report in b.reports) report?.Retire();
                    bool prepared=b.next!=null && b.next==state.Plan;
                    b.hands=prepared ? b.replacements : new PirateModel[session.Range.Watch[i].Length];
                    if(prepared){b.next=null;b.replacements=null;}
                    b.reserve=0;
                    b.reports=new RifleReport[b.hands.Length];
                }
                b.ship.SetPositionAndRotation(pos, Quaternion.Inverse(sea.Rotation) * pose.rotation);
                float distance = Vector3.Distance(cameraPosition,pos);
                float detailRange = distance * scale;
                if(state.MerchantCode!=0) fitted?.Cargo(state,session.ShowingPrize(i),detailRange);
                fitted?.Draw(state,detailRange,session.Range.Timber(i),session.Range.Skin(i));
                fitted?.Rig.ShowMasts(FleetWater.Navy(state),state.Masts,fitted.Root,sea.Time);
                if(fitted==null || detailRange<240)
                {
                    b.flags.Start(b,sea.Time,pose.rotation,state.Speed,detailRange);
                    fitted?.Rig.Battery(state.Plan,session.Enemy,i/2,b.racks);
                }
                b.rudder.Set(state.Helm);
                b.anchors?.Moored(pose.rotation);
                // Keep the crew at their original range. Zoom only changes
                // ship detail and cannot trigger a whole new watch allocation.
                bool near=pos.sqrMagnitude<105*105;
                // A ship approaching the 105 m visibility boundary used to
                // instantiate its whole deck on one frame. Stage one hidden
                // actor per frame. A sudden arrival still draws everyone now.
                if(fitted!=null && b.next==null && pos.sqrMagnitude<150*150 && b.reserve<b.hands.Length)
                {
                    while(b.reserve<b.hands.Length && b.hands[b.reserve]!=null)b.reserve++;
                    if(b.reserve<b.hands.Length)
                    {
                        int j=b.reserve++;
                        b.hands[j]=PrepareHand(b,i,j,state.Plan);
                    }
                }
                bool fittings=detailRange < (b.near ? 110 : 100);
                if (b.stores) b.stores.Renderer.forceRenderingOff = !fittings;
                if(fittings && state.MerchantCode==0 && session.WatchReady(i)) DrawStores(b.stores ? b.stores : b.classicStores,state.BrokenStores,i);
                if (b.near!=fittings)
                {
                    foreach (var part in b.details) part.forceRenderingOff=!fittings;
                    b.near=fittings;
                }
                var eye=b.ship.InverseTransformPoint(cameraPosition);
                var forward=b.ship.InverseTransformDirection(cameraForward);
                for (int j=0;j<b.hands.Length;j++)
                {
                    ref var hand=ref session.Range.Watch[i][j];
                    var model=b.hands[j];
                    bool show=near && (fitted==null || hand.Feet.y>=-.65f ||
                        (eye-hand.Feet).sqrMagnitude<24*24 || Mathf.Abs(eye.y-1.55f-hand.Feet.y)<1.8f);
                    if(!show)
                    {
                        if(model!=null && model.Root.gameObject.activeSelf) model.Root.gameObject.SetActive(false);
                        continue;
                    }
                    bool returning=model==null || !model.Root.gameObject.activeInHierarchy;
                    if(model==null)
                    {
                        model=b.hands[j]=new PirateModel(PirateModel.British(hand.Role),b.ship,i*16+j,
                            duty:hand.Role,shipTier:state.ShipTier,fleet:state.Fleet,trade:state.MerchantCode);
                        model.Root.localPosition=hand.Feet;
                        model.Root.localRotation=Quaternion.Euler(0,hand.Facing,0);
                    }
                    if(!model.Root.gameObject.activeSelf) model.Root.gameObject.SetActive(true);
                    deckView.WatchModels.Add(model);
                    if(returning) model.Stand();
                    model.ShowCuts(hand.Wounds,session.Melee.Blood);
                    if(hand.Health.Dead && model.Settled)
                    {
                        // Finish any cloud already drifting off this watchman's muzzle.
                        b.reports[j]?.Draw(eyes.transform,sea,null,hand.FiredAt,true);
                        continue;
                    }
                    model.ShowWound(hand.Health.Bullet);
                    var target=new WatchPose { Feet=hand.Feet,Facing=hand.Facing,Reaction=hand.Reaction,Health=hand.Health,
                        Action=hand.Health.Disabled ? TaskAtSea.Stunned : hand.Action,ActionStart=hand.ActionStart,Take=(byte)hand.Take };
                    // The split returns the watch to its posts one tick
                    // before SailWatch resumes. Render the same in-flight
                    // reload on that first frame, including late joins.
                    if(!state.Boarded && hand.Rifle && target.Action==TaskAtSea.Ready &&
                        hand.FiredAt>0 && sea.Time>=hand.FiredAt && sea.Time-hand.FiredAt<hand.ReloadSeconds)
                    {
                        target.Action=TaskAtSea.LoadMusket;
                        target.ActionStart=hand.FiredAt;
                    }
                    var loading=hand.Gun>=0 && target.Action==TaskAtSea.Gun
                        ? session.Range.Loading(session.Enemy,hand.Gun,session.DisplayGun(hand.Gun,true)) : default;
                    float dt=session.InMenu && session.IsSolo ? 0 : Time.deltaTime;
                    // A generous margin includes weapons, leaning sailors and
                    // the camera's next step. Keep nearby shadows moving too.
                    var offset = hand.Feet - eye;
                    float sizeRangeSq = offset.sqrMagnitude * scale * scale;
                    bool behind = Vector3.Dot(offset,forward) < -4 && offset.sqrMagnitude > 8*8;
                    int poseHz = behind || sizeRangeSq > 62*62 ? 12 : sizeRangeSq > 30*30 ? 20 : 0;
                    // A settled guard outside both views can share the distant
                    // idle cadence. Shots and weapon changes still interrupt it.
                    bool offscreen=offset.sqrMagnitude>8*8 && deckView.StillOutside(model);
                    if(offscreen) poseHz=12;
                    else if(model.Wardrobe.Hidden) poseHz=0; // First frame back in sight.
                    // A watchman's blade also defines his neighbour's
                    // clearance. Resolve the whole boarding file on one
                    // clock, even when just outside the camera frustum.
                    if(state.Boarded && session.ActionAboard.Bridged && VoyageMotion.Available)
                    {
                        poseHz=0;
                        offscreen=false;
                    }
                    bool gunner=hand.Role==PatrolRange.WatchRole.Gunner;
                    long before=gunner && (session.crowdTest || session.gunnerTest && i==0 && j==2)
                        ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
                    var weapon=state.Peaceful ? Item.Empty : hand.InHand(state.Boarded);
                    model.HomeDeck=session;
                    if(!(gunner && !session.GunnerBaseline && model.TryCutlass(target,weapon,hand.BladeSpace,session.SailingSnapshot.Seconds,dt,returning)) &&
                        model.Follow(target,sea.Time,dt,loading,returning,session.Range,i,weapon,
                        hand.FiredAt,hand.Elevation,hand.BladeSpace*.01f,session.Melee.Reactions,poseHz,offscreen))
                        model.Wardrobe.Resolve();
                    if(before!=0) session.GunnerTicks+=System.Diagnostics.Stopwatch.GetTimestamp()-before;
                    if(returning)model.Wardrobe.DressNow();
                    var held=model.GunDrawn ? model.DeckGun : null;
                    if(hand.FiredAt>0 && held && !returning && sea.Time-hand.FiredAt<.5f)
                        b.reports[j]??=new RifleReport(transform,held);
                    b.reports[j]?.Draw(eyes.transform,sea,held,hand.FiredAt,returning,
                        held ? model.ReloadPhase : 0,hand.Weapon);
                    if(session.WatchReady(i)) session.Reactions.Observe(model,hand.Health,true,returning);
                }
                if(fitted!=null) continue;
                for (int p = 0; p < b.whole.Length; p++)
                {
                    if (!b.whole[p]) continue;
                    bool damaged = state.Cloth(p).Hits > 0;
                    b.whole[p].enabled = !damaged;
                    b.torn[p].enabled = damaged;
                    if (b.lines[p]!=null)
                        foreach (var line in b.lines[p]) line.enabled=state.Cloth(p).Hits<3;
                }
                b.masts.Show(state.Masts,sea.Time);
                b.planks.Sync(state,session.Range.Timber(i));
            }
            if(session.Playing && session.DeckReady) DrawStores(deckView.ActiveStores,session.Range.JackalHull.BrokenStores);
            foreach(var piece in spillage)piece?.Draw(session);
            foreach(var hit in storeHits) if(hit) hit.Draw(eyes.transform,sea);
        }

        Transform Part(string label,Transform parent,Vector3 pos,Vector3 size,string hex,bool round=false,
            PrimitiveType shape=PrimitiveType.Cube)
        {
            var t=GameObject.CreatePrimitive(round?PrimitiveType.Sphere:shape).transform;
            Destroy(t.GetComponent<Collider>());
            t.name=label;
            t.SetParent(parent,false);
            t.localPosition=pos;
            t.localScale=size;
            ColorUtility.TryParseHtmlString("#"+hex,out var color);
            var renderer=t.GetComponent<Renderer>();
            renderer.sharedMaterial=paint;
            var props=new MaterialPropertyBlock();
            props.SetColor("_BaseColor",color);
            renderer.SetPropertyBlock(props);
            return t;
        }


        void BuildReticle()
        {
            reticle=new GameObject("Aim dot",typeof(Canvas)).GetComponent<Canvas>();
            reticle.transform.SetParent(transform,false);
            reticle.renderMode=RenderMode.ScreenSpaceCamera;
            reticle.worldCamera=eyes;
            reticle.planeDistance=eyes.nearClipPlane+.01f;
            image=new GameObject("Interaction",typeof(UnityEngine.UI.RawImage)).GetComponent<UnityEngine.UI.RawImage>();
            dotRect=image.rectTransform;
            dotRect.SetParent(reticle.transform,false);
            image.raycastTarget=false;
            // One soft dark edge keeps the white centre visible against clouds.
            dot=new Texture2D(32,32,TextureFormat.RGBA32,true);
            dot.wrapMode=TextureWrapMode.Clamp;
            for(int y=0;y<32;y++)
                for(int x=0;x<32;x++)
                {
                    float r=new Vector2(x-15.5f,y-15.5f).magnitude;
                    float white=Mathf.Clamp01(12-r);
                    dot.SetPixel(x,y,new Color(white,white,white,Mathf.Clamp01(16-r)*(.6f+.4f*white)));
                }
            dot.Apply(true,true);
            hand = HandIcon();
            ring = SpreadRing();
            image.texture=dot;
            hitMarker=new GameObject("Confirmed shot",typeof(UnityEngine.UI.RawImage)).GetComponent<UnityEngine.UI.RawImage>();
            hitMarker.rectTransform.SetParent(reticle.transform,false);
            hitMarker.raycastTarget=false;
            hitMarker.enabled=false;
            hitMarker.texture=HitIcon();
            reticle.enabled=false;
        }

        // Four short tapered strokes. Leave the point of aim unobstructed and
        // retain a dark edge even against the white cloud from the gun.
        static Texture2D HitIcon()
        {
            var texture=new Texture2D(128,128,TextureFormat.RGBA32,true) { wrapMode=TextureWrapMode.Clamp };
            for(int y=0;y<128;y++)
            for(int x=0;x<128;x++)
            {
                float a=Mathf.Abs(x-63.5f), b=Mathf.Abs(y-63.5f);
                float along=(a+b)*.7071f, across=Mathf.Abs(a-b)*.7071f;
                float dist=Mathf.Max(across-Mathf.Lerp(4.4f,2.2f,Mathf.InverseLerp(23,52,along)),
                    Mathf.Max(23-along,along-52));
                float core=Mathf.Clamp01(.5f-dist);
                texture.SetPixel(x,y,new Color(core,.975f*core,.87f*core,Mathf.Clamp01(4-dist)*(.82f+.18f*core)));
            }
            texture.Apply(true,true);
            return texture;
        }

        void ShowConfirmation(bool active)
        {
            if(!active) hitAt=float.NegativeInfinity;
            float age=Time.time-hitAt;
            hitMarker.enabled=age>=0 && age<.36f;
            if(!hitMarker.enabled) return;
            float settle=Mathf.SmoothStep(1.22f,1,age/.09f);
            hitMarker.rectTransform.sizeDelta=Vector2.one*(Mathf.Clamp(eyes.pixelHeight/16f,40,100)*settle);
            hitMarker.color=new Color(1,1,1,1-Mathf.SmoothStep(0,1,(age-.15f)/.21f));
        }

        static Texture2D SpreadRing()
        {
            var texture = new Texture2D(128,128,TextureFormat.RGBA32,true);
            texture.wrapMode = TextureWrapMode.Clamp;
            for (int y=0; y<128; y++)
            for (int x=0; x<128; x++)
            {
                float edge = Mathf.Abs(new Vector2(x-63.5f,y-63.5f).magnitude - 56);
                float light = Mathf.Clamp01(3.5f-edge);
                texture.SetPixel(x,y,new Color(light,light*.97f,light*.88f,
                    Mathf.Clamp01(7-edge)*(.72f+.28f*light)));
            }
            texture.Apply(true,true);
            return texture;
        }

        // Reserve equal space on both sides so the hand stays centred on the ray.
        static Texture2D HandIcon()
        {
            var icon = new Texture2D(128,64,TextureFormat.RGBA32,true) { wrapMode = TextureWrapMode.Clamp };
            for (int y=0; y<64; y++)
                for (int x=0; x<128; x++)
                {
                    Vector2 p = new Vector2(x-32+.5f,y+.5f)*.5f;
                    float Stroke(float u, float top) =>
                        Vector2.Distance(p, new Vector2(u,Mathf.Clamp(p.y,10,top)))-1.85f;
                    float d = Mathf.Min(Mathf.Min(Stroke(10,28),Stroke(14.7f,22)),
                        Mathf.Min(Stroke(19.4f,20),Stroke(24.1f,17)));
                    d = Mathf.Min(d,Vector2.Distance(p,new Vector2(17,11))-8.7f);
                    float t = Mathf.Clamp01(Vector2.Dot(p-new Vector2(4,16),new Vector2(8,-9))/145);
                    d = Mathf.Min(d,Vector2.Distance(p,new Vector2(4+8*t,16-9*t))-2.1f);
                    // Single E glyph with the same soft outline as the hand.
                    float bar = Mathf.Min(Mathf.Abs(p.y-16),Mathf.Abs(Mathf.Abs(p.y-16)-6));
                    float spine = Mathf.Max(Mathf.Abs(p.x-33),Mathf.Abs(p.y-16)-6);
                    d = Mathf.Min(d,Mathf.Min(spine,Mathf.Max(bar,Mathf.Abs(p.x-37)-4))-1.25f);
                    float fill = Mathf.Clamp01(.5f-d*2);
                    icon.SetPixel(x,y,new Color(fill,fill,fill,Mathf.Clamp01(3-d*2)));
                }
            icon.Apply(true,true);
            return icon;
        }

        internal int FocusedGun()
        {
            if (session.StationLocked || session.BoardingActive || session.Carrying || session.CargoUsed || session.FocusedRevive || session.FocusedCargo) return -1;
            var ray = new Ray(eyes.transform.position,eyes.transform.forward);
            for (int i=0; i<mounts.Length; i++)
            {
                if (session.Battery.Guns[i].Owner != 0 || !session.Battery.InRange(i,session.LocalFeet)) continue;
                if(carriages.Hit(ray,mounts[i].tackle,mounts[i].bore)) return i;
            }
            return -1;
        }

        void Update()
        {
            if (!session || !session.Playing || session.UsingDeveloperPanel || session.InMenu || session.Shipyard.IsOpen) return;
            int held = session.LocalGun;
            if (selected != held) ChangeView(held);
            var keys = Keyboard.current;
            var mouse = Mouse.current;
            if (!Application.isFocused || keys == null || mouse == null) return;
            if (keys.eKey.wasPressedThisFrame && held >= 0)
            {
                session.GunCommand(held, Action.Leave);
                return;
            }
            if (Cursor.lockState != CursorLockMode.Locked)
            {
                if (held >= 0 && mouse.leftButton.wasPressedThisFrame) session.RefreshCursor();
                return;
            }
            if (held < 0)
            {
                if (keys.eKey.wasPressedThisFrame || (!session.WeaponDrawn && mouse.leftButton.wasPressedThisFrame))
                {
                    int gun = FocusedGun();
                    if (gun >= 0) session.GunCommand(gun, Action.Take);
                }
                return;
            }
            var current = session.Battery.Guns[held];
            var delta = session.Options.Mouse(mouse.delta.ReadValue(), aiming: true) * .002f;
            var arrows = new Vector2(keys.rightArrowKey.ReadValue()-keys.leftArrowKey.ReadValue(),
                keys.upArrowKey.ReadValue()-keys.downArrowKey.ReadValue());
            aim.Aim(delta, 1);
            aim.Aim(arrows, Time.deltaTime);
            dirty |= delta != Vector2.zero || arrows != Vector2.zero;
            bool fire = current.Ready && mouse.leftButton.wasPressedThisFrame;
            if (fire || (dirty && (session.IsSolo || Time.time >= sendAfter)))
            {
                session.GunCommand(held, fire ? Action.Fire : Action.Aim, aim.Traverse, aim.Elevation);
                dirty = false;
                sendAfter = Time.time + .035f;
            }
        }

        void ChangeView(int held)
        {
            sightMatch?.Hide();
            if (selected >= 0 && eyes)
            {
                eyes.fieldOfView = session ? session.Options.Fov : walkFov;
                if (session && session.Playing)
                    eyes.transform.SetPositionAndRotation(walkView.position, walkView.rotation);
            }
            selected = held;
            dirty = false;
            if (held < 0) return;
            session.LowerHandTools();
            walkFov = eyes.fieldOfView;
            walkView = new Pose(eyes.transform.position, eyes.transform.rotation);
            aim.Traverse = session.Battery.Guns[held].Traverse;
            aim.Elevation = session.Battery.Guns[held].Elevation;
        }

        void LateUpdate()
        {
            if (!session || !eyes) return;
            if (session.LocalGun != selected) ChangeView(session.LocalGun);
            try { DrawTargets(); }
            finally { foreach(var b in brigs)b?.flags.Finish(); }
            UpdateImpacts();
            bool active = session.Playing && !session.MenuVisible && !session.Shipyard.IsOpen && !session.Hull.Lost;
            guide.gameObject.SetActive(active && selected >= 0 && session.DebugShotGuide);
            reticle.enabled = active && !session.UsingSpyglass && !session.FramingRevive && !session.Surveying && !session.LocalHealth.Disabled && !session.Piloting && !GuideVisible;
            ShowConfirmation(reticle.enabled && selected<0);
            if (reticle.enabled && selected >= 0)
            {
                // A fixed accuracy cue, independent of predicted hits, ship motion and reload.
                image.texture = ring;
                float diameter = eyes.pixelHeight * Mathf.Tan(GunCycle.SpreadDegrees * Mathf.Deg2Rad)
                    / Mathf.Tan(SightFov * .5f * Mathf.Deg2Rad);
                dotRect.sizeDelta = Vector2.one * Mathf.Max(20,diameter * (64f/56f));
            }
            else if (reticle.enabled)
            {
                bool interact = selected < 0 && !session.SightingFirearm &&
                    (session.FocusedRevive || session.FocusedCargo || !session.Carrying && (FocusedGun() >= 0 || session.FocusedRepair || session.FocusedHelm || session.FocusedChest));
                image.texture = interact ? hand : dot;
                float size = Mathf.Clamp(2*Mathf.Round(Screen.height/270f),6,14);
                dotRect.sizeDelta = (interact ? new Vector2(8,4) : Vector2.one) * size;
            }
            bool pause=session.IsSolo && (session.InMenu || session.Shipyard.IsOpen || session.Surveying);
            if(pause!=audioPaused)
            {
                foreach(var gun in mounts) gun.sound?.Pause(pause);
                foreach(var gun in patrol) gun.sound?.Pause(pause);
                audioPaused=pause;
            }
            if (pause) return;
            shadow.Begin(session.Sea,deckView.ToSun);
            bool wasLit=flashCount>0;
            flashCount=0;
            for (int i = 0; i < mounts.Length; ++i)
            {
                var state = session.Battery.Guns[i];
                var gun = mounts[i];
                if (selected == i)
                {
                    state.Traverse = aim.Traverse;
                    state.Elevation = aim.Elevation;
                }
                AnimateGun(gun, i, state);
                if (selected == i) Sight(i, state);
                DrawShot(gun,state,session.Battery.ReloadTime,session.Battery.Length(i),i,false);
            }
            for (int i=0;i<patrol.Length;i++)
            {
                var enemy = patrol[i];
                var incoming = session.Enemy.Guns[i];
                var plan=session.Range.Brigs[2*PatrolBattery.Tier(i)+1].Plan;
                // A channel can be reassigned to a different port on the
                // same hull. Refresh it on a turn, refit, aim or reload.
                bool move=!enemy.settled || !incoming.Ready || enemy.plan!=plan ||
                    enemy.turn!=incoming.Turn || enemy.traverse!=incoming.Traverse ||
                    enemy.elevation!=incoming.Elevation;
                float reach=GunBattery.Reach;
                if(plan!=null && plan.guns.Length==0)
                {
                    // Unarmed merchant. Finish splashes and smoke from the
                    // last commission without binding a nonexistent port.
                    DrawShot(enemy,incoming,GunCycle.Reload,reach,i,true);
                    continue;
                }
                if(plan!=null) reach*=plan.guns[incoming.Turn%plan.guns.Length].scale;
                if(move)
                {
                    enemy.settled=incoming.Ready;
                    enemy.plan=plan;
                    enemy.turn=incoming.Turn;
                    enemy.traverse=incoming.Traverse;
                    enemy.elevation=incoming.Elevation;
                    bool staffed=session.Range.AtGun(i,session.Enemy);
                    var shown=staffed ? session.DisplayGun(i,true) : incoming;
                    if(plan!=null)
                    {
                        var brig=brigs[2*PatrolBattery.Tier(i)+1];
                        int number=(int)(incoming.Turn%plan.guns.Length);
                        var port=plan.guns[number];
                        enemy.bed.SetLocalPositionAndRotation(port.at,
                            Quaternion.Euler(0,(port.bow ? 0 : port.side*90)+incoming.Traverse,0));
                        var loading=GunLoading.Naval(port,shown);
                        if(brig.commission==plan.code && brig.fitted==session.Range.Ships[2*PatrolBattery.Tier(i)+1] && brig.racks!=null)
                        {
                            enemy.rack=brig.racks[number];
                            Tools(enemy,brig.ship,loading,staffed);
                        }
                        enemy.carriage.localPosition=Vector3.back*loading.Recoil;
                    }
                    else
                    {
                        enemy.rack=enemy.classic;
                        enemy.bed.localPosition=PatrolBattery.Pivot(i);
                        AnimateMount(enemy,PatrolBattery.Facing(i),shown,GunCycle.Reload,reach,staffed,true);
                    }
                }
                DrawShot(enemy,incoming,GunCycle.Reload,reach,i,true);
            }
            shadow.Project();
            if(flashCount>0 || wasLit)
            {
                if(flashCount>1) Shader.SetGlobalVectorArray(VolleyLight,flashes);
                Shader.SetGlobalVector(DeckFlash,flashCount>0 ? flashes[0] : default);
                Shader.SetGlobalFloat(VolleyCount,flashCount);
            }
        }

        // The same discharge lights the crew through URP, wet timber and
        // reflections through a small, bounded set of nearby light positions.
        void LightPort(Mount gun,float heat)
        {
            var lamp=gun.flash;
            var p=lamp.transform.position;
            float d2=(p-eyes.transform.position).sqrMagnitude;
            bool lit=d2<55*55;
            if(lit) lamp.intensity=79*heat*(2-heat);
            if(lamp.enabled!=lit) lamp.enabled=lit;
            if(d2>=148*148) return;
            float score=heat/(24+d2);
            int insert=flashCount;
            while(insert>0 && score>scores[insert-1])
            {
                if(insert<MaxLights)
                {
                    flashes[insert]=flashes[insert-1];
                    scores[insert]=scores[insert-1];
                }
                insert--;
            }
            if(insert==MaxLights) return;
            scores[insert]=score;
            flashes[insert]=new Vector4(p.x,p.y,p.z,heat);
            flashCount=Mathf.Min(MaxLights,flashCount+1);
        }

        Transform PirateHull => deckView.FittedModel?.Root ?? deckView.Ship;
        SparDamage localScars;

        internal bool Score(in SparStrike hit)
        {
            if(hit.Grain==Vector3.zero || hit.Normal==Vector3.zero)return false;
            int slot=hit.Slot;
            var range=session.Range;
            // The moving mast carries its own fracture. A fixed decal here
            // would remain in midair after the mast tips or is straightened.
            if(slot<0 ? range.JackalHull.Masts.Damaged : range.Brigs[slot].Masts.Broken) return false;
            var from=hit.Point+hit.Normal*.26f;
            RaycastHit timber=default;
            if(hit.Radius<=0)
            {
                bool found=slot<0 ? range.JackalHull.SparSurface(from,-hit.Normal,out timber)
                    : range.SparSurface(slot,from,-hit.Normal,out timber);
                if(!found || (timber.point-hit.Point).sqrMagnitude>.024f ||
                    Vector3.Dot(hit.Normal,timber.normal)<.41f)return false;
            }

            if(slot<0)
            {
                if(!localScars)localScars=Node(PirateHull,"Split mast").gameObject.AddComponent<SparDamage>();
                localScars.Follow(PirateHull,session.Hull,0,session.PirateTier);
                return localScars.Cut(hit,timber);
            }
            var b=brigs[slot];
            ref var ship=ref range.Brigs[slot];
            if(!b.scars)b.scars=Node(b.ship,"Split mast").gameObject.AddComponent<SparDamage>();
            b.scars.Follow(b.ship,range.Timber(slot),ship.Generation,ship.Code);
            return b.scars.Cut(hit,timber);
        }

        void DrawShot(Mount gun, GunBattery.State state, float reload, float reach,int index,bool british)
        {
            // Once fired, finish the original smoke, splashes and sound even
            // if a reset or a change of ship clears the replicated counter.
            if(!gun.used && state.Shot==0 && !state.Flying) return;
            gun.used=true;
            if (state.Shot==0 && gun.shot!=0)
            {
                gun.sound?.Stop();
                gun.shot=gun.impact=gun.skip=0;
            }
            if (gun.shot != state.Shot)
            {
                gun.shot = state.Shot;
                gun.sound??=new CannonAudio.Gun(sounds,gun.bed,gun.carriage);
                gun.sound.Begin(Vector3.Distance(eyes.transform.position,gun.bed.position),
                    state.Shot,index,state.Remaining>reload-.35f);
                if (state.Remaining > reload - .35f)
                {
                    // Use the launch bearing before the barrel jumps, even if
                    // the first snapshot reaches the observer during recoil.
                    var bore=gun.bed.rotation*Quaternion.Euler(-state.Elevation,0,0)*Vector3.forward;
                    var muzzle=gun.bed.position+bore*reach;
                    var sea=session.Sea;
                    var motion=sea.AtMuzzle(muzzle);
                    if(british)
                    {
                        var brig=session.Range.Brigs[2*PatrolBattery.Tier(index)+1];
                        motion=Quaternion.Euler(0,brig.Heading,0)*Vector3.forward*brig.Speed;
                    }
                    gun.effects.CannonShot(muzzle,bore,motion,sea,british ? index+GunBattery.Count : index,deckView);
                    gun.flash.transform.position=muzzle+bore*.15f;
                }
            }
            if(gun.sound!=null && state.Remaining>0)
                gun.sound.Step(state.Remaining,reload,british ? session.Range.AtGun(index,session.Enemy) : state.Owner!=0,
                    british || gun.crewReload,Vector3.Distance(eyes.transform.position,gun.carriage.position));
            if (state.SkipTime > 0 && gun.skip != state.Shot && session.Sea.Time >= state.SkipTime)
            {
                gun.skip = state.Shot;
                if (session.Sea.Time - state.SkipTime < .4f)
                {
                    if (!gun.skipSpray) gun.skipSpray = Node(transform, "Skipping spray").gameObject.AddComponent<GunEffects>();
                    gun.skipSpray.Skim(state.SkipPoint, state.Velocity, state.SkipTime);
                    gun.sound?.Impact(transform,session.Sea,eyes.transform.position,state,true,index);
                }
            }
            if (gun.skipSpray) gun.skipSpray.Draw(eyes.transform, session.Sea);
            if (state.Impact != GunCycle.Impact.None && gun.impact != state.Shot)
            {
                gun.impact = state.Shot;
                // A miss is stamped at water entry, but confirmed only after
                // the underwater sweep. Count snapshot age from confirmation.
                float delay=state.Impact==GunCycle.Impact.Water
                    ? (float)GunCycle.WaterTransit(state.Velocity.magnitude) : 0;
                if (session.Sea.Time - state.ImpactTime <= .4f+delay)
                {
                    Score(gun.effects.ShotImpact(session,deckView,state,british));
                    gun.sound?.Impact(transform,session.Sea,eyes.transform.position,state,false,index);
                }
            }
            // Fitted naval rigs animate their whole battery in the vertex
            // shader, so neither the ball nor its light can depend on a call
            // to AnimateMount. They belong to the shot on every class.
            float heat=gun.effects.PowderLight;
            if(heat>0 && state.Shot!=0)
            {
                LightPort(gun,heat);
                float length=reach/GunBattery.Reach;
                float girth=british ? length : gun.scale.z;
                float pitch=state.Elevation+GunLoading.PitchKick(GunLoading.Clock(state.Remaining,reload));
                gun.effects.Prime(gun.carriage,session.Sea,pitch,length,girth,british);
            }
            else if(gun.flash.enabled) gun.flash.enabled=false;
            if(gun.ball.gameObject.activeSelf!=state.Flying)
                gun.ball.gameObject.SetActive(state.Flying);
            if(state.Flying) gun.ball.position=session.Sea.ToDeck(state.Position);
            gun.sound?.Follow(session.Sea);
            gun.effects.Draw(eyes.transform,session.Sea,state.Flying,state.Position,state.Velocity,
                selected>=0 && !british,shadow);
        }

        static void Tools(Mount gun,Transform deck,in GunLoading pose,bool staffed)
        {
            bool ball=staffed && pose.Time>GunLoading.Offer && pose.Time<2.88f;
            if(gun.charge.gameObject.activeSelf!=ball) gun.charge.gameObject.SetActive(ball);
            if(ball) gun.charge.position=deck.TransformPoint(pose.Ball);
            if(!staffed) gun.rack.Release(Time.deltaTime);
            else if(pose.Time<=GunLoading.Lift || pose.Time>=GunLoading.SetDown) gun.rack.Park();
            else gun.rack.Grip(deck.TransformPoint(pose.Rod),deck.rotation*pose.Axis,.52f*pose.Drive);
        }

        void AnimateGun(Mount gun, int index, GunBattery.State state)
        {
            var battery=session.Battery;
            bool installed = battery.Installed(index);
            var scale = battery.Scale[index];
            // Leave a resting mount alone until it moves, fires or gets refitted.
            // Always draw the final frame after a reload or an airborne shot.
            if (state.Ready && gun.settled && gun.installed == installed && gun.scale.Equals(scale)
                && gun.traverse == state.Traverse && gun.elevation == state.Elevation) return;
            gun.settled = state.Ready;
            gun.installed = installed;
            gun.traverse = state.Traverse;
            gun.elevation = state.Elevation;
            // Switching batteries can hide a bed without changing its fittings.
            if(gun.bed.gameObject.activeSelf!=installed) gun.bed.gameObject.SetActive(installed);
            if(gun.rack.Mount.gameObject.activeSelf!=installed) gun.rack.Mount.gameObject.SetActive(installed);
            if(!gun.scale.Equals(scale))
            {
                gun.scale = scale;
                gun.barrel.localScale=BoreScale(scale);
                carriages.Refit(gun.bore,scale);
            }
            bool hire=state.Owner>=CrewWatch.Id(session.Hands.Limit-1);
            var shown=hire ? session.DisplayGun(index,false) : state;
            AnimateMount(gun,index,shown,battery.ReloadTime,battery.Length(index),hire,false);
        }

        void AnimateMount(Mount gun,int index,GunBattery.State state,float reload,float reach,bool staffed,bool british)
        {
            float t = GunLoading.Clock(state.Remaining,reload);
            float Blend(float start,float end) => Mathf.SmoothStep(0,1,Mathf.InverseLerp(start,end,t));
            float travel, yaw;
            // If an order releases the hire, let the carriage finish rolling out.
            if(staffed || state.Owner!=0 || state.Remaining<=0) gun.crewReload=staffed;
            if(t<GunLoading.End && (gun.crewReload || british))
            {
                var pose=new GunLoading(gun.bed.localPosition,state,reload,reach,pirate:!british);
                yaw=pose.Traverse;
                travel=pose.Recoil;
                gun.bed.localRotation=british ? GunBattery.Bore(index,yaw,0) : session.Battery.Axis(index,yaw,0);
                gun.carriage.localPosition=Vector3.back*travel;
                gun.pivot.localRotation=Quaternion.Euler(-pose.Elevation,0,0);
                gun.rack.Follow(yaw,travel);
                Tools(gun,gun.bed.parent,pose,staffed);
            }
            else
            {
                // A human keeps control of the sights throughout the reload.
                yaw=state.Traverse;
                travel=GunLoading.Travel(t,reach,false);
                gun.bed.localRotation=british ? GunBattery.Bore(index,yaw,0) : session.Battery.Axis(index,yaw,0);
                gun.carriage.localPosition=Vector3.back*travel;
                gun.pivot.localRotation=Quaternion.Euler(-state.Elevation-GunLoading.PitchKick(t),0,0);
                gun.rack?.Follow(yaw,travel);
                gun.charge.gameObject.SetActive(state.Owner!=0 && t>1.43f && t<2.88f);
                // Approach below the sight line. The shot and the rammer
                // should both clear the lip before coming in along the bore.
                float lift=Blend(1.43f,1.95f);
                float offer=Blend(1.86f,2.25f);
                float side=british ? GunBattery.Side(index) : session.Battery.Facing(index);
                // Bring the shot up beside the barrel, pause at the lip,
                // then let it roll down out of view. Keep the reticle clear.
                gun.charge.localPosition=new Vector3(side*.34f*(1-offer),
                    -.46f+.52f*lift-.06f*offer,reach+.17f-.4f*Blend(2.28f,2.8f));
                if(state.Owner!=0 && t>3.08f && t<6.83f)
                {
                    float align=Blend(3.59f,GunLoading.Align)-Blend(GunLoading.Clear,GunLoading.SetDown);
                    float rise=Blend(3.08f,3.81f)-Blend(6.25f,6.83f);
                    float drive=new GunLoading(gun.bed.localPosition,state,reload,reach).Drive;
                    // Bring the butt into view before the head lines up.
                    // Keep the arc below the ring, even at full traverse.
                    float arc=4*align*(1-align);
                    var axis=Quaternion.Euler(-12*(1-rise)+5*arc,side*48*(1-align),0);
                    var head=new Vector3(side*.26f*(1-align),-.48f*(1-rise)+.054f*arc,
                        reach+.093f+.08f*(1-align)-.62f*drive);
                    var rack=gun.rack.Mount;
                    var end=gun.pivot.TransformPoint(head+axis*Vector3.forward*(GunLoading.RodLength*.5f));
                    float move=Blend(3.08f,3.78f)-Blend(6.21f,6.83f);
                    gun.rack.Grip(Vector3.Lerp(rack.position,end,move)+rack.up*(.42f*move*(1-move)),
                        Quaternion.Slerp(gun.rack.Stowed,gun.pivot.rotation*axis,move),.62f*drive);
                }
                else gun.rack?.Release(Time.deltaTime);
            }
            var snap=GunLoading.Snap(t);
            if(!british) gun.tackle.Move(travel,yaw,snap);
            else
            {
                gun.trucks.Move(travel,yaw,0,snap);
                gun.tackles.Move(travel,yaw,Mathf.DeltaAngle(gun.pivot.localEulerAngles.x,-4));
            }
        }

        Linstock sightMatch;
        const float SightFov = 43;
        void Sight(int i, GunBattery.State state)
        {
            eyes.fieldOfView = SightFov;
            var bore = session.Battery.Axis(i,state.Traverse,state.Elevation);
            var origin = session.Battery.Centre(i);
            // See the top of the breech below the sight without moving
            // the point of aim during the lighting stroke.
            var camera = origin + bore * new Vector3(0,.70f,-1.95f);
            // Keep the camera stable as the predicted contact moves between sail, hull and sea.
            var forward = bore * Vector3.forward;
            float range = 36f / Mathf.Abs(forward.x);
            float flight = GunCycle.Duration(range - session.Battery.Length(i), session.Battery.Speed(i));
            var zero = origin + forward * range + Vector3.down * GunCycle.Drop(flight);
            var sight = Quaternion.LookRotation(zero-camera);
            float age = session.Battery.ReloadTime-state.Remaining;
            // A brief impulse in the view only. Aim and the predicted path stay untouched.
            float kick=GunLoading.SightKick(age);
            var jolt=Quaternion.Euler(-.94f*kick,0,.17f*session.Battery.Facing(i)*kick);
            eyes.transform.SetPositionAndRotation(camera+sight*new Vector3(0,.014f*kick,-.075f*kick),sight*jolt);
            var stroke=MatchStroke.Player(transform,session.Battery,i,state);
            if(stroke.Weight>=MatchStroke.Closed)
            {
                sightMatch??=new Linstock(transform);
                var grip=camera+bore*new Vector3(.41f,-.29f,.44f);
                sightMatch.Pose(grip,stroke.Tip,stroke.Up,stroke.Ignition);
            }
            else sightMatch?.Hide();
            if (guide.gameObject.activeSelf) guide.Trajectory(session, eyes, i, state);
        }

        void OnDisable()
        {
            shadow.Hide();
            Shader.SetGlobalVector(DeckFlash,Vector4.zero);
            Shader.SetGlobalFloat(VolleyCount,0);
            flashCount=0;
            foreach(var gun in mounts) gun?.sound?.Stop();
            foreach(var gun in patrol) gun?.sound?.Stop();
            if (selected >= 0) ChangeView(-1);
            if (reticle) reticle.enabled = false;
            if (guide) guide.gameObject.SetActive(false);
        }

        void OnDestroy()
        {
            CloseImpacts();
            shadow.Close();
            foreach(var piece in spillage)piece?.Close();
            foreach(var mount in starter) mount?.tackle?.Close();
            foreach(var mount in guns) mount.tackle.Close();
            foreach(var mount in patrol)
            {
                mount?.trucks?.Close();
                mount?.tackles?.Close();
            }
            foreach (var brig in brigs)
                if (brig != null)
                {
                    brig.masts?.Close();
                    brig.flags.Close();
                    brig.ensign?.Close();
                    brig.anchors?.Close();
                    brig.pennant?.Close();

                    brig.planks?.Close();
                }
            carriages?.Close();
            patrolFittings.Close();
            rammers?.Close();
            if (dot) Destroy(dot);
            if (hitMarker) Destroy(hitMarker.texture);
            if (ring) Destroy(ring);
            if (hand) Destroy(hand);
        }
    }
}
