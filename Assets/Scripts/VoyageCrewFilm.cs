using System.Collections;
using System.IO;
using PirateGame.Gunnery;
using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        int filmStow=-1,filmBelow=-1;
        int filmRepair=-1,filmBail=-1;

        // Read the finished repair and hand-held brace in the same coordinates.
        // The permanent boards exist before completion, hidden by BreachView.
        // A positive overlap here means the two boards occupy the same space.
        void FilmBrace(StreamWriter csv,int frame)
        {
            var cut=damage.GetComponentInChildren<BreachView>(true);
            var model=displayHands?.Body(0);
            if(!cut || model==null) return;
            Renderer brace=null;
            foreach(var part in model.Root.GetComponentsInChildren<Renderer>(true))
                if(part.name=="Brace" && part.transform.parent.name=="Patch in hand") { brace=part; break; }
            var boards=cut.transform.Find("Shored timbers");
            if(!boards) return;
            csv.Write($"{frame},{Hull.Leaks},{(brace && brace.gameObject.activeInHierarchy ? 1 : 0)},{(boards.gameObject.activeInHierarchy ? 1 : 0)}");
            // This drill has one breach. Save the actual five knock cues
            // and the stroke of its assigned shipwright beside the tool.
            float progress=0;
            foreach(var seam in Hull.Sections)
                if(seam.Worker==CrewWatch.Id(0)) progress=seam.Progress;
#if PG_TEST_PRE_VOYAGE
            // The earlier watch had no replicated bucket stroke.
            csv.Write(System.FormattableString.Invariant($",{progress:F7},"));
#else
            var worker=Watch.Poses[0];
            float bail=worker.Action==TaskAtSea.Bail ? worker.Bucket/65535f : 0;
            csv.Write(System.FormattableString.Invariant($",{progress:F7},{bail:F7}"));
#endif
            if(!brace) { csv.WriteLine(",,,,,,,,,"); return; }
            var timber=brace.transform.parent;
            var p=cut.transform.InverseTransformPoint(timber.position);
            float error=1000*Vector3.Distance(p,.066f*Vector3.forward);
            float angle=Vector3.Angle(timber.forward,-cut.transform.forward);
            float low=0,high=0;
            foreach(Transform plank in boards)
            {
                if(plank.name!="Patch") continue;
                float shared=FilmOverlap(brace,plank.GetComponent<Renderer>());
                if(plank.localPosition.y<0) low=shared; else high=shared;
            }
            var mallet=timber.parent.Find("Shipwright's mallet");
            // Shoring replaces the loose timber on the final nail. Preserve
            // that last target on the seam while the mallet remains visible.
            if(!mallet || !mallet.gameObject.activeInHierarchy) { csv.WriteLine(",,,,,,,,,"); return; }
            var head=mallet.TransformPoint(0,.27f,.0925f);
            float miss=float.MaxValue;
            int nail=0;
            for(int i=1;i<=5;i++)
            {
                var point=timber.Find("Nail "+i).position-timber.forward*.008f;
                float gap=1000*Vector3.Distance(point,head);
                if(gap<miss) { miss=gap; nail=i; }
            }
            csv.WriteLine(System.FormattableString.Invariant($",{p.x:F5},{p.y:F5},{p.z:F5},{error:F3},{angle:F3},{low:F3},{high:F3},{nail},{miss:F3}"));
        }

        // Conservative obstruction test on the actual moving mesh bounds
        // against the upper plank of the home or prize rack. Handles count.
        // Positive values demand a visual check. A rounded chest does not
        // necessarily fill the corners of its oriented bounds.
        static float FilmUpperShelf(Renderer box,Transform rack,int columns=CargoRack.Standard)
        {
            // The combined mesh also includes tall uprights and the lower
            // boards. Test only the box occupied by the real upper boards.
            if(!rack || !rack.gameObject.activeInHierarchy) return 0;
            return FilmOverlap(box,rack,CargoRack.Plank(columns,1));
        }

        static float FilmOverlap(Renderer box,Renderer shelf) =>
            FilmOverlap(box,shelf.transform,shelf.localBounds);

        static float FilmOverlap(Renderer box,Transform b,Bounds shelf)
        {
            var a=box.transform;
            var ea=box.localBounds.extents;
            var eb=shelf.extents;
            var delta=a.TransformPoint(box.localBounds.center)-b.TransformPoint(shelf.center);
            var ax=a.TransformVector(Vector3.right*ea.x);
            var ay=a.TransformVector(Vector3.up*ea.y);
            var az=a.TransformVector(Vector3.forward*ea.z);
            var bx=b.TransformVector(Vector3.right*eb.x);
            var by=b.TransformVector(Vector3.up*eb.y);
            var bz=b.TransformVector(Vector3.forward*eb.z);
            float overlap=float.MaxValue;
            void Test(Vector3 v)
            {
                if(v.sqrMagnitude<1e-10f || overlap<=0) return;
                v.Normalize();
                float Length(Vector3 side)=>Mathf.Abs(Vector3.Dot(v,side));
                overlap=Mathf.Min(overlap,Length(ax)+Length(ay)+Length(az)+Length(bx)+Length(by)+Length(bz)-Length(delta));
            }
            void Edge(Vector3 v)
            {
                Test(v);
                Test(Vector3.Cross(v,b.right));
                Test(Vector3.Cross(v,b.up));
                Test(Vector3.Cross(v,b.forward));
            }
            Test(b.right); Test(b.up); Test(b.forward);
            Edge(a.right); Edge(a.up); Edge(a.forward);
            return 1000*Mathf.Max(0,overlap);
        }

        void FilmWork(StreamWriter work,StreamWriter goods,int frame)
        {
            for(int i=0;i<Watch.Poses.Length;i++)
            {
                if(Watch.Poses[i].Recruit==0) continue;
                var model=displayHands?.Body(i);
                if(model!=null && model.Wardrobe)
                    model.Wardrobe.FilmPose(work,frame,"C"+i,CrewWatch.Id(i),model.Root.position);
            }
            foreach(var member in crew)
            {
                var model=member.Value.Figure?.Rig;
                if(model!=null && model.Wardrobe)
                    model.Wardrobe.FilmPose(work,frame,"P"+member.Key,member.Key,model.Root.position);
            }
            if(goods==null) return;
            foreach(var box in cargo.Items)
            {
                var b=box.Data;
                if(!parcels.TryGetValue(b.Id,out var item) || !item) continue;
                var p=item.position;
                var q=item.rotation;
                goods.Write(System.FormattableString.Invariant($"{frame},{b.Id},{b.Kind},{b.Place},{b.Carrier},{b.Slot},{item.gameObject.activeInHierarchy}"));
                goods.Write(System.FormattableString.Invariant($",{p.x:F5},{p.y:F5},{p.z:F5},{q.x:F6},{q.y:F6},{q.z:F6},{q.w:F6}"));
                var parts=item.GetComponentsInChildren<Renderer>();
                if(parts.Length==0 || !item.gameObject.activeInHierarchy) { goods.WriteLine(",,,,,,,,"); continue; }
                var bounds=parts[0].bounds;
                float here=0,there=0;
                foreach(var renderer in parts)
                {
                    bounds.Encapsulate(renderer.bounds);
                    here=Mathf.Max(here,FilmUpperShelf(renderer,homeShelf));
                    here=Mathf.Max(here,FilmUpperShelf(renderer,portShelf,portColumns));
                    there=Mathf.Max(there,FilmUpperShelf(renderer,enemyShelf));
                }
                var lo=bounds.min;
                var hi=bounds.max;
                goods.Write(System.FormattableString.Invariant($",{lo.x:F5},{lo.y:F5},{lo.z:F5},{hi.x:F5},{hi.y:F5},{hi.z:F5}"));
                goods.WriteLine(System.FormattableString.Invariant($",{here:F3},{there:F3}"));
            }
        }

        IEnumerator VoyageCrewFilm(string shot,FilmFrames shoot)
        {
            var me=crew[LocalId];
            Hands=new Crew(1710);
            void Hire(Duty duty)
            {
                Verify(Hands.Hire(Hands.Offers[(int)duty]),"hire "+duty);
                Watch.Sync(Hands,Battery,Hull);
            }
            switch(shot)
            {
                case "Prize":
                case "Ashore":
                case "Delivery":
                {
                    // The existing delivery test starts one tick before a
                    // staged victory. Let real porters choose both loads and
                    // walk every step from the hold to the receiving deck.
                    var args=System.Environment.GetCommandLineArgs();
                    int index=System.Array.IndexOf(args,"-voyageHull");
                    if(index>=0)
                    {
                        if(index+1>=args.Length || !int.TryParse(args[index+1],out int tier))
                            throw new System.ArgumentException("Expected a delivery hull tier");
                        yield return FilmCommission(tier);
                    }
                    else
                    {
                        HirePorters();
                        PrizeFixture(0);
                        me.Pose.Feet=new Vector3(-.78f,0,-3.61f);
                    }
                    Equip(0);
                    var end=new WaitForEndOfFrame();
                    for(int n=0;n<200 && (cargo.Items.Count<6 || !crossing.Won);n++) yield return end;
                    Debug.Log($"PG-Test manifest {cargo.Items.Count} at {fight.Stage} span {crossing.Won}");
                    Verify(cargo.Items.Count==6 && crossing.Won,"prize manifest");
                    // Move the small chest to second in the queue. Leave
                    // quantities, source slots and cargo locations intact.
                    var chest=cargo.Items[4];
                    var crate=cargo.Items[0];
                    cargo.Items[4]=cargo.Items[1];
                    cargo.Items[1]=chest;
                    if(shot=="Delivery")
                    {
                        int take=System.Array.IndexOf(args,"-voyageRackTake");
                        if(take>=0 && take+1<args.Length && int.TryParse(args[take+1],out int delivery))
                            yield return FilmRackPass(shoot,delivery);
                        else yield return FilmDelivery(shoot);
                        break;
                    }
                    bool above=shot=="Ashore";
                    bool Ready()=>above ? crate.Held && chest.Held && trips[0].Goal<=Stop.Gate :
                        trips[0].Goal>=Stop.Bottom && advance[0]>=1;
                    for(int n=0;n<1450 && !Ready();n++) yield return end;
                    Verify(Ready(),"porters at the prize");
                    int boxAt=-1,chestAt=-1,bridgeAt=-1,onDeck=-1,frame=-1;
                    yield return shoot(above ? 585 : 304,f=>
                    {
                        frame=f;
                        if(boxAt<0 && crate.Held) boxAt=f;
                        if(chestAt<0 && chest.Held) chestAt=f;
                        if(bridgeAt<0 && crate.Held && advance[0]<.98f) bridgeAt=f;
                        if(onDeck<0 && crate.Held && chest.Held && advance[0]<=0 && advance[1]<=0) onDeck=f;
                        FilmLook(Watch.Poses[0].Feet+Vector3.up*.87f);
                    },0,()=>above ? onDeck>=0 && frame>=onDeck+74 : chestAt>=0 && frame>=chestAt+82);
                    Debug.Log($"PG-Test staged prize crate {boxAt}, chest {chestAt}, crossing {bridgeAt}, landed {onDeck}");
                    Verify(boxAt>=0 && chestAt>=0 && (!above || bridgeAt>=0 && onDeck>bridgeAt),"two loaded carriers");
                    break;
                }
                case "Porter":
                case "Shelf":
                case "Coffer":
                case "Berth":
                case "Locker":
                case "Bay":
                case "Rings":
                case "Cradle":
                {
                    me.Pose.Feet=new Vector3(.13f,0,-5.91f);
                    bool hold=shot is "Shelf" or "Berth" or "Locker" or "Bay";
                    var kind=shot is "Coffer" or "Berth" or "Locker" or "Rings" ? Freight.TreasureChest : Freight.NavalStores;
                    var crate=new Parcel(TradeGoods.Load(kind,0,1,1)) {Data=new Parcel.State
                        {Id=1,Origin=-1,Source=1,Slot=-1,Kind=kind,
                         Feet=new Vector3(-.32f,0,-3.35f),Place=Stowage.Loose}};
                    cargo.Items.Add(crate);
                    Hire(Duty.Sailor);
                    FilmLook(crate.Data.Feet+Vector3.up*.72f);
                    int lift=-1,rack=-1,frame=0;
                    var end=new WaitForEndOfFrame();
                    if(hold)
                    {
                        for(int i=0;i<1080 && Watch.Poses[0].Feet.y>-.48f;i++) yield return end;
                        Verify(crate.Held,"previously picked up on deck");
                    }
                    yield return shoot(hold ? 554 : 1007,f=>
                    {
                        frame=f;
                        if(crate.Held && lift<0) lift=f;
                        if(crate.Data.Place==Stowage.Rack && rack<0) filmStow=rack=f;
                        var hand=Watch.Poses[0];
                        var aim=hand.Feet+Vector3.up*.97f;
                        aim.y=Mathf.Max(.47f,aim.y);
                        FilmLook(aim);
                    },0,()=>rack>=0 && frame>=rack+(hold ? 146 : 49));
                    Debug.Log($"PG-Test porter lift {lift}, shelf {rack}, {crate.Data.Place}");
                    Verify(lift>=0 && rack>lift && !crate.Held,"crew pickup and delivery");
                    break;
                }
                case "Gunner":
                case "Larboard":
                case "Starboard":
                {
                    me.Pose.Feet=shot=="Gunner" ? new Vector3(.85f,0,-6.55f) : new Vector3(.79f,0,-2.53f);
                    if(shot=="Starboard")
                    {
                        // Keep the near starboard mooring. With the other
                        // target out of range the normal hire makes both
                        // shots from the opposite battery.
                        Range.Brigs[0].Position=new Vector2(-500,0);
                        me.Pose.Feet=new Vector3(-.85f,0,-6.55f);
                    }
                    Hire(Duty.Gunner);
                    var aim=Watch.Poses[0].Feet+Vector3.up;
                    FilmLook(aim);
                    int post=-1,first=-1,last=-1,firstPost=-1;
                    yield return shoot(452+Mathf.CeilToInt(Battery.ReloadTime*60),f=>
                    {
                        if(f==27) GiveOrder(CrewAction.Fire,Watch.Poses[0].Recruit);
                        int held=Battery.Held(CrewWatch.Id(0));
                        var target=Watch.Poses[0].Feet+Vector3.up*.96f;
                        if(held>=0)
                        {
                            post=held;
                            var gun=Battery.Guns[post];
                            if(gun.Shot==1 && first<0) { first=f; firstPost=post; }
                            if(gun.Shot>=2 && last<0) last=f;
                            target=Vector3.Lerp(target,GunBattery.Pivot(post),.37f);
                        }
                        aim=Vector3.Lerp(aim,target,.086f);
                        FilmLook(aim);
                    },10);
                    Debug.Log($"PG-Test gunner post {post}, first {first}, second {last}");
                    Verify(post>=0 && first>=0 && last>first,"crew fired, reloaded and fired again");
                    if(shot=="Starboard") Verify(firstPost==post && GunBattery.Side(post)>0,"both shots from starboard");
                    break;
                }
                case "Carpenter":
                {
                    me.Pose.Feet=new Vector3(.78f,DeckLayout.Hold,2.87f);
                    Hire(Duty.Shipwright);
                    var focus=new Vector3(.43f,DeckLayout.Hold+1.12f,1.16f);
                    FilmLook(focus);
                    GiveOrder(CrewAction.Repair,Watch.Poses[0].Recruit);
                    HitHull(159,new Vector3(2,-1.59f,.08f),55);
                    int repair=-1,bail=-1;
                    // Skip the transit on the upper deck, out of sight.
                    var end=new WaitForEndOfFrame();
                    for(int i=0;i<720 && Watch.Poses[0].Feet.y>-.39f;i++) yield return end;
                    yield return shoot(424,f=>
                    {
                        var hand=Watch.Poses[0];
                        if(hand.Action==TaskAtSea.Repair && repair<0) filmRepair=repair=f;
                        if(hand.Action==TaskAtSea.Bail && bail<0) filmBail=bail=f;
                        var target=hand.Feet+Vector3.up*(hand.Action==TaskAtSea.Repair ? .83f : .99f);
                        if(hand.Action==TaskAtSea.Repair) target.x+=.25f;
                        focus=Vector3.Lerp(focus,target,.091f);
                        FilmLook(focus);
                    },0);
                    Debug.Log($"PG-Test shipwright repair {repair}, bail {bail}, leaks {Hull.Leaks}, water {Hull.Water:F2}");
                    Verify(repair>=0 && bail>repair && Hull.Leaks==0,"shipwright patched and bailed");
                    break;
                }
                case "Doctor":
                {
                    me.Pose.Feet=new Vector3(.03f,0,-5.59f);
                    Hire(Duty.Surgeon);
                    Hire(Duty.Sailor);
                    var start=Watch.Poses[1].Feet;
                    FilmLook(start+Vector3.up);
                    int aid=-1,awake=-1;
                    int slot=Chest.RumInHold();
                    int stock=Chest[slot].Count;
                    yield return shoot(677,f=>
                    {
                        if(f==29) Watch.Poses[1].Health.Damage(100,Vector3.left);
                        var hand=Watch.Poses[1];
                        if(Watch.Poses[0].Aid.Seconds>0 && aid<0) aid=f;
                        if(hand.Health.HP==50 && awake<0) awake=f;
                        var target=Vector3.Lerp(hand.Feet,Watch.Poses[0].Feet,.23f);
                        target.y+=1-.55f*Fade(36,81,f)+(awake>=0 ? .55f*Fade(awake,awake+37,f) : 0);
                        FilmLook(target);
                    },12);
                    Debug.Log($"PG-Test physician treating at {aid}, awake {awake}, rum {Chest[slot].Count}");
                    Verify(aid>0 && awake>aid && Chest[slot].Count==stock-1,"surgeon used a bottle to save the crewman");
                    break;
                }
                case "Splinters":
                {
                    me.Pose.Feet=new Vector3(-.19f,0,-5.55f);
                    Hire(Duty.Gunner);
                    Hire(Duty.Sailor);
                    FilmLook(new Vector3(-.41f,1,-1.85f));
                    bool flinch=false,duck=false;
                    yield return shoot(237,f=>
                    {
                        // The existing splinter trial's incoming ball hits the
                        // port planks. Let the impact and each crewman resolve.
                        if(f==50) Enemy.TestShot(0,AuthorityFrame,new Vector3(-2.6f,-1.47f,-1.7f),Vector3.right);
                        var a=Watch.Poses[0].Reaction;
                        var b=Watch.Poses[1].Reaction;
                        duck|=a.Timber && a.Cause==CrewReaction.Sound.Splinters;
                        flinch|=b.Timber && b.Cause==CrewReaction.Sound.SplinterFlinch;
                    },0);
                    Verify(duck && flinch && !Watch.Poses[0].Reaction.Timber && !Watch.Poses[1].Reaction.Timber,
                        "splinter shield, flinch, return");
                    break;
                }
                case "Shock":
                {
                    me.Pose.Feet=new Vector3(.08f,0,-5.46f);
                    Hire(Duty.Gunner);
                    Hire(Duty.Sailor);
                    FilmLook(new Vector3(0,.98f,-2.67f));
                    bool down=false,resumed=false;
                    yield return shoot(397,f=>
                    {
                        // Authority-level hit requests, with no fabricated
                        // attacker. Both actors move and recover on their own.
                        if(f==34)
                        {
                            Watch.Hit(CrewWatch.Id(0),Vector3.right,Battery,Hull);
                            Watch.Poses[1].Health.ButtStrike(false,Watch.Poses[1].Facing,Vector3.forward);
                        }
                        var a=Watch.Poses[0];
                        down|=a.Health.Disabled;
                        resumed|=down && !a.Health.Disabled && a.Health.HP==10;
                        if(f==235)
                        {
                            Watch.Poses[0].Health.Damage(100,Vector3.forward);
                            Watch.Poses[1].Health.Damage(100,Vector3.back);
                        }
                        var centre=(a.Feet+Watch.Poses[1].Feet)*.5f;
                        centre.y+=.93f-.49f*Fade(236,295,f);
                        FilmLook(centre);
                    },0);
                    Verify(down && resumed && Watch.Poses[0].Health.Dead && Watch.Poses[1].Health.Dead,
                        "impact, recovery, two falls");
                    break;
                }
            }
        }

        void FilmWorkCamera(string shot,int frame)
        {
            Vector3 from,at;
            float fov=56;
            // The observer changes decks at the stair, during one uninterrupted
            // simulation. Porter stays on the original gameplay camera.
            if((shot is "Rings" or "Cradle" or "Coffer") && Watch.Poses[0].Feet.y<-.48f && filmBelow<0)
            {
                filmBelow=frame;
                Debug.Log($"PG-Test porter camera below at {frame}");
            }
            if(filmBelow>=0)
                shot=shot switch { "Rings"=>"Berth","Cradle"=>"Shelf","Coffer"=>"Locker",_=>shot };
            // The camera keys were authored at 60 fps with the first shot at frame 111.
            if(shot is "Starboard" or "Battery" or "Breech" or "Heave" or "Cheeks")
            {
                int post=Battery.Held(CrewWatch.Id(0));
                if(post>=0 && Battery.Guns[post].Shot>0)
                {
                    var gun=Battery.Guns[post];
                    float pose=GunLoading.Clock(gun.Remaining,Battery.ReloadTime);
                    frame=111+Mathf.RoundToInt(60*((gun.Shot-1)*GunLoading.End+pose));
                }
            }
            int approach=frame-Mathf.Max(filmBelow,0);
            // The approach time varies with the shipwright's route. Wait
            // for the real brace and bail actions before swinging the lens.
            int patch=filmRepair<0 ? -1 : frame-filmRepair;
            int lift=filmBail<0 ? -1 : frame-filmBail;
            float lower=filmStow<0 ? 0 : Fade(filmStow-1,filmStow+16,frame)-Fade(filmStow+25,filmStow+59,frame);
            switch(shot)
            {
                case "Starboard":
                {
                    // The authority stays at its post while the rendered
                    // gunner moves fore and aft around the wheel.
                    float join=Fade(18,83,frame);
                    int beat=frame<591 ? frame : frame-480;
                    float load=Fade(129,211,beat)-Fade(450,516,beat);
                    float settle=Fade(51,166,frame);
                    from=new Vector3(.12f-.33f*settle,1.62f-.28f*settle,-1.09f-.77f*settle);
                    at=Vector3.Lerp(new Vector3(-1.28f,.86f,-3.02f),new Vector3(.51f+1.32f*load,.91f-.05f*load,-4.14f),join);
                    fov=57-13*settle+8*(Fade(441,476,beat)-Fade(518,573,beat));
                    break;
                }
                case "Battery":
                {
                    float near=Fade(140,260,frame)-Fade(520,585,frame);
                    float peek=Fade(250,517,frame);
                    from=new Vector3(.58f-.77f*peek,1.7f-.42f*near,-2.73f-.28f*near);
                    at=new Vector3(-1.27f,.94f,-4.22f);
                    break;
                }
                case "Breech":
                {
                    float aft=Fade(447,510,frame)-Fade(536,586,frame);
                    from=new Vector3(-.04f+.32f*aft,2.33f,-6.45f);
                    at=new Vector3(-1.09f+1.28f*aft,.88f,-3.88f);
                    fov=48;
                    break;
                }
                case "Heave":
                case "Cheeks":
                {
                    float aft=Fade(449,511,frame)-Fade(536,588,frame);
                    from=new Vector3(-.78f+.62f*aft,1.16f,-1.47f);
                    at=new Vector3(-1.11f+1.05f*aft,.81f,-4.16f);
                    fov=51+7*(Fade(450,475,frame)-Fade(511,535,frame));
                    if(shot=="Cheeks")
                    {
                        float close=Fade(469,518,frame)-Fade(579,636,frame);
                        var load=GunLoading.Jackal(Battery,0);
                        var centre=(load.Cheek(-1)+load.Cheek(1))*.5f;
                        at=Vector3.Lerp(at,centre+new Vector3(.091f,.018f,0),close);
                        from=Vector3.Lerp(new Vector3(1.05f,1.73f,-6.31f),
                            centre+new Vector3(.68f,-.091f,-.484f),close);
                        fov-=3*close;
                    }
                    break;
                }
                case "Surgeon":
                {
                    float drift=Fade(143,429,frame);
                    from=new Vector3(1.07f-.79f*drift,1.12f-.32f*drift,-1.09f);
                    at=new Vector3(.36f,.87f-.49f*Fade(41,100,frame)+.53f*Fade(462,526,frame),-3.12f);
                    break;
                }
                case "Bunk":
                case "Rouse":
                case "Roll":
                {
                    float lean=Fade(164,269,frame)-Fade(454,558,frame);
                    float turn=Fade(13,451,frame);
                    float up=Fade(457,533,frame);
                    from=shot=="Bunk" ? new Vector3(.62f-.69f*turn,1.38f-.51f*lean,-2.26f-.24f*lean) :
                        new Vector3(-1.47f+.64f*lean,1.03f-.41f*lean,-3.21f+.21f*turn);
                    from+=shot=="Bunk" ? new Vector3(.24f,.16f,.53f)*up : new Vector3(.39f,.42f,1.28f)*up;
                    at=new Vector3(-.08f+.18f*lean,.78f-.42f*lean,-4.49f+.32f*lean);
                    at+=new Vector3(0,.29f,.47f)*up;
                    fov=shot=="Bunk" ? 51-11*lean : 61-17*lean;
                    if(shot=="Roll")
                    {
                        float close=Fade(243,310,frame)-Fade(442,527,frame);
                        from=new Vector3(.49f-.64f*close,2.51f-.95f*close,-2.37f-.92f*close+.58f*up);
                        at=new Vector3(.05f,.31f+.69f*up,-4.71f+.58f*close+.37f*up);
                        fov=49+4*up;
                    }
                    break;
                }
                case "Caulk":
                {
                    float place=Fade(42,106,frame)-Fade(111,159,patch);
                    float bucket=Fade(121,179,patch);
                    float back=Fade(46,104,lift);
                    from=new Vector3(1.94f+.16f*place,-1.32f-.09f*place,-1.44f+.49f*bucket);
                    at=new Vector3(1.74f+.48f*place-.51f*bucket-.87f*back,-1.41f-.13f*place+.37f*back,.12f+1.06f*bucket+.98f*back);
                    fov=68-11*place-8*bucket;
                    break;
                }
                case "Damage":
                {
                    float second=Fade(114,164,patch);
                    float home=Fade(55,107,lift);
                    // Look over the near lip, then ease around to see the
                    // water land in the catch. Caulk keeps a level angle.
                    from=new Vector3(2.045f-.305f*second,-.56f-.08f*second-.70f*home,1.246f+1.464f*second);
                    at=new Vector3(2.07f-.49f*second-1.67f*home,-1.47f+.06f*second+.33f*home,.08f+1.13f*second+.69f*home);
                    fov=61+6*second;
                    break;
                }
                case "Shelf":
                case "Berth":
                {
                    float near=Fade(0,57,approach);
                    float rise=Fade(38,125,approach);
                    float side=Fade(86,146,approach);
                    from=new Vector3(1.42f-.81f*near,-1.04f,-1.11f-2.69f*rise);
                    from+=(shot=="Shelf" ? new Vector3(-.53f,-.09f,0) : new Vector3(-.37f,-.23f,.14f))*side;
                    at=Watch.Poses[0].Feet+Vector3.up*.99f+new Vector3(.27f,-.28f,-.18f)*lower;
                    at.y=Mathf.Min(at.y,-.94f);
                    break;
                }
                case "Locker":
                case "Bay":
                {
                    float near=Fade(96,175,approach);
                    float follow=Fade(122,167,approach);
                    float turn=Fade(44,92,approach);
                    from=new Vector3(1.87f-1.33f*near,-.93f-.24f*near,.46f+1.48f*turn-2.39f*near);
                    at=Vector3.Lerp(Watch.Poses[0].Feet+Vector3.up*.98f,new Vector3(.64f,-1.26f,-1.91f),follow);
                    at.y=Mathf.Min(at.y,-.88f);
                    at+=new Vector3(.19f,-.41f,-.04f)*lower;
                    fov=66-6*near;
                    break;
                }
                case "Rings":
                case "Cradle":
                {
                    float rise=Fade(47,106,frame);
                    float walk=Fade(125,300,frame);
                    from=new Vector3(.86f+.97f*rise-.92f*walk,.92f+.69f*rise+.57f*walk,-4.59f+.25f*rise+4.85f*walk);
                    at=Vector3.Lerp(new Vector3(-.23f,.61f,-3.32f),Watch.Poses[0].Feet+Vector3.up,Fade(38,87,frame));
                    at.y=Mathf.Max(.57f,at.y);
                    fov=56;
                    break;
                }
                case "Coffer":
                {
                    float walk=Fade(171,292,frame);
                    from=new Vector3(-.78f-.69f*walk,1.22f+.53f*walk,-1.37f+3.26f*walk);
                    at=Watch.Poses[0].Feet+Vector3.up*.85f;
                    at.y=Mathf.Max(.48f,at.y);
                    fov=58;
                    break;
                }
                case "Prize":
                {
                    var hold=fight.Hold;
                    float drift=Fade(0,179,frame);
                    from=crossing.Here(new Vector3(-1.57f-.22f*drift,hold.Floor+1.32f,hold.Foot+.49f-.85f*drift));
                    at=crossing.Here(new Vector3(-.16f+.32f*drift,hold.Floor+.93f,hold.Rack+.58f));
                    fov=61;
                    break;
                }
                case "Ashore":
                {
                    float first=Fade(0,107,frame);
                    float second=Fade(172,307,frame);
                    from=new Vector3(4.31f-.52f*second,2.66f+.64f*second,4.82f);
                    at=new Vector3(6.51f-2.03f*first-2.85f*second,1.11f+.15f*first,1.43f+.91f*second);
                    fov=52+6*first-4*second;
                    break;
                }
                default:
                    from=new Vector3(.01f,1.16f,-4.58f);
                    at=new Vector3(-1.22f,.94f,-2.68f);
                    break;
            }
            eyes.transform.SetPositionAndRotation(from,Quaternion.LookRotation(at-from));
            eyes.fieldOfView=shot=="Shelf" || shot=="Berth" ? 62 : fov;
        }
    }
}

namespace PirateGame.Shipwright
{
    internal sealed partial class JackalRig
    {
        internal void FilmPose(StreamWriter csv,int frame,string actor,ulong id,Vector3 rootAt)
        {
            if(!hips || sleeves[0]==null || sleeves[1]==null) return;
            csv.Write($"{frame},{actor},{id},");
#if !PG_TEST_PRE_VOYAGE
            if(Motion) csv.Write(System.FormattableString.Invariant($"{Motion.Id},{Motion.Progress:F5}"));
            else
#endif
            csv.Write(",");
            var p=hips.position;
            var right=PalmContact(true);
            var left=PalmContact(false);
            csv.Write(System.FormattableString.Invariant($",{rootAt.x:F5},{rootAt.y:F5},{rootAt.z:F5},{p.x:F5},{p.y:F5},{p.z:F5}"));
            csv.WriteLine(System.FormattableString.Invariant($",{right.x:F5},{right.y:F5},{right.z:F5},{left.x:F5},{left.y:F5},{left.z:F5}"));
        }

        // Read the actual posed hand, after the sleeve solver and helpers.
        // The palm target applies only to the planted part of a heave. A
        // rammer comparison instead uses ShaftContact during a full grip.
        internal void FilmPalms(StreamWriter csv,int frame,int gun,Transform deck)
        {
            for(int i=0;i<2;i++)
            {
                bool right=i==0;
                int sign=right ? 1 : -1;
                var s=sleeves[i];
                var point=PalmContact(right);
                var target=deck.TransformPoint(loading.Cheek(sign));
                var shaft=deck.TransformPoint(loading.Handle(sign));
                float padGap=1000*Vector3.Distance(point,target);
                float shaftGap=1000*Vector3.Distance(ShaftContact(right),shaft);
                var wrist=s.hand.position;
                var elbow=s.fore.position;
                var palm=s.hand.rotation*s.palmFrame;
                float bend=Vector3.Angle(wrist-elbow,palm*Vector3.up);
                float flex=Vector3.Angle(elbow-s.upper.position,wrist-elbow);
                float tilt=Vector3.Angle(palm*Vector3.forward,deck.rotation*loading.PushForward);
                csv.Write(System.FormattableString.Invariant($"{frame},{gun},{loading.Time:F4},{(right ? "R" : "L")},{loading.Push:F5},{padGap:F4},{shaftGap:F4},{loading.Grip:F5},{bend:F3},{flex:F3},{tilt:F3}"));
                csv.Write(System.FormattableString.Invariant($",{point.x:F5},{point.y:F5},{point.z:F5},{target.x:F5},{target.y:F5},{target.z:F5}"));
                // The arm reaches full weight before the fingers have
                // closed. Record both phases independently for each hand.
                csv.WriteLine(System.FormattableString.Invariant($",{wrist.x:F5},{wrist.y:F5},{wrist.z:F5},{elbow.x:F5},{elbow.y:F5},{elbow.z:F5},{loading.Fingers(sign):F5},{loading.Side}"));
            }
        }
    }
}
