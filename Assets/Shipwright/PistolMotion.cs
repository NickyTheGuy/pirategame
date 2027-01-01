using UnityEngine;

namespace PirateGame.Shipwright
{
    internal sealed partial class JackalRig
    {
        // The holster or bandolier and drawn gun are two views of the same slot.
        // Run one clock in either direction, including a change of mind mid-draw.
        const float SlingSeconds=56f/60, ReachSeconds=.32f, GripSeconds=.11f, RaiseSeconds=43f/60;
        const float HandSeconds=.35f, TurnSeconds=.31f;
        Item beltItem,carriedMusket;
        Transform pistolGrip,seatedPistol;
        int spareSlot=-1,vacantSlot=-1;
        Item removed;
        float travel,transfer,lift,turnTime;
        int pistolFrame=-1;
        bool drawing,wasLifting,turnedToBelt;
        Pose pistolAim,returningHip;
        float exchange;
        readonly Quaternion[] beltStart=new Quaternion[10];

        internal bool MovingPistol => beltItem!=Item.Empty && (lift<1 || !drawing);
        internal bool ReachingBelt => MovingPistol && lift<=0;
        internal bool LoweringPistol => MovingPistol && !drawing && lift>0;
        internal float BeltPhase => .25f*transfer+.75f*lift;
        internal bool ReturningBelt => !drawing;
        internal bool SparePistol => spareSlot>=0;

        // The short harness pull runs across the shirt, not the long arc
        // from a hip holster. Match the camera's .20 s lift and .18 s seat.
        // Moving the long arm out of the way is a separate, reversible beat.
        float ReachTime=>carriedMusket==Item.Empty ? ReachSeconds : SlingSeconds;
        float RaiseTime=>SparePistol ? .20f : RaiseSeconds;
        float PullAt=>ReachTime+GripSeconds;

        // Read the existing public wardrobe change. Never guess from the
        // finish alone. A rack can have gaps or several identical pistols.
        void TrackSeat(ushort before,ushort after)
        {
            vacantSlot=-1;
            removed=Item.Empty;
            if((before&7)!=(after&7)) return;
            for(int i=0;i<(after&7);i++)
            {
                var item=Inventory.Seated(before,i);
                if(item==Item.Empty || Inventory.Seated(after,i)!=Item.Empty) continue;
                if(vacantSlot>=0) { vacantSlot=-1; return; }
                vacantSlot=i;
                removed=item;
            }
        }

        bool AtSeat(WeaponKit kit) => SparePistol ?
            sling && spareSlot<sling.Capacity && Inventory.Seated(sling.Appearance,spareSlot)==beltItem :
            kit.Pistol==beltItem;

        void ReleaseSeat()
        {
            if(seatedPistol)
                seatedPistol.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
            seatedPistol=null;
        }

        void CancelPistol()
        {
            ReleaseSeat();
            spareSlot=-1;
            beltItem=Item.Empty;
            travel=lift=transfer=exchange=0;
            drawing=loadingPistol=wasLoading=wasLifting=false;
            turnTime=TurnSeconds;
            handTime=HandSeconds;
        }

        // A shot can arrive ahead of a crew snapshot. Never wait for the
        // cosmetic draw to finish before placing the flash or recoil.
        internal bool FinishPistolDraw()
        {
            if(!MovingPistol || !drawing) return false;
            exchange=0;
            travel=PullAt+RaiseTime;
            lift=transfer=1;
            wasLifting=true;
            return true;
        }

        internal void PistolPose(Item kind,Transform grip,bool loading,bool switched)
        {
            var kit=Gear.Kit;
            bool pistol=kind is Item.Flintlock or Item.FineFlintlock or Item.OfficerFlintlock;
            int seat=pistol && kit.Busy && !kit.BeltDrawn && removed==kind ? vacantSlot : -1;
            bool draw=pistol && (kit.BeltDrawn || seat>=0);
            bool stow=kind==Item.Empty && !kit.Busy && beltItem!=Item.Empty && AtSeat(kit);
            if(!draw && !stow)
            {
                CancelPistol();
                return;
            }
            if(draw && (beltItem!=kind || spareSlot!=seat))
            {
                // The public slot can change while the belt pistol is still
                // going home. Keep it in hand down to the holster, then
                // reach the vacant case without lifting the rifle again.
                bool swapping=seat>=0 && !SparePistol && LoweringPistol && kit.Pistol==beltItem;
                CancelPistol();
                spareSlot=seat;
                beltItem=kind;
                carriedMusket=kit.Musket;
                pistolGrip=grip;
                drawing=true;
                if(swapping)
                {
                    var hip=Gear.BeltPistol;
                    returningHip=new Pose(transform.InverseTransformPoint(hip.position),
                        Quaternion.Inverse(transform.rotation)*hip.rotation);
                    exchange=ReachSeconds;
                    travel=ReachTime;
                }
                else if(switched || carriedMusket!=Item.Empty && !Gear.AtRest) FinishPistolDraw();
            }
            if(carriedMusket!=kit.Musket)
            {
                if(stow) { CancelPistol(); return; }
                carriedMusket=kit.Musket;
                drawing=true;
                FinishPistolDraw();
            }
            drawing=draw;
            loadingPistol=draw && loading;
            if(loadingPistol) FinishPistolDraw();
            float reach=ReachTime;
            float duration=PullAt+RaiseTime;
            float dt=pistolFrame==Time.frameCount ? 0 : Time.deltaTime;
            pistolFrame=Time.frameCount;
            if(!draw || kit.Pistol==Item.Empty) exchange=0;
            if(exchange>0)
            {
                exchange=Mathf.Max(0,exchange-dt);
                dt=0;
            }
            // Bring the hip pistol up before a normal first shot, even
            // when the sailor also has to sling a musket. Retain the
            // return and bandolier clocks on the same reversible path.
            if(draw && !SparePistol && carriedMusket!=Item.Empty) dt*=duration/1.23f;
            if(SparePistol && !draw && travel>PullAt)
                dt+=Mathf.Min(travel-PullAt,dt*(.2f/.18f))*.1f;
            travel=Mathf.MoveTowards(travel,draw ? duration : 0,dt);
            transfer=Mathf.Clamp01(travel/reach);
            lift=Mathf.InverseLerp(PullAt,duration,travel);
            if(!draw && travel==0) CancelPistol();
        }

        static float EaseBelt(float a,float b,float u) => Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,u));

        // Sample the actual previous pose before gait and the driver overwrite it.
        Transform BeltBone(int i) => i<torso.Length ? torso[i] :
            i==torso.Length ? sleeves[1].upper : i==torso.Length+1 ? sleeves[1].fore : sleeves[1].hand;

        void PreparePistolPose()
        {
            ReleaseSeat();
            if(beltItem==Item.Empty) return;
            if(!pistolGrip || pistolFrame<Time.frameCount-1 ||
                drawing && !(SparePistol ? Gear.Kit.Busy && vacantSlot==spareSlot : Gear.Kit.BeltDrawn) ||
                !drawing && (Gear.Kit.Busy || !AtSeat(Gear.Kit)))
            {
                CancelPistol();
                return;
            }
            bool lifting=lift>0;
            if(lifting!=wasLifting)
            {
                for(int i=0;i<beltStart.Length;i++) beltStart[i]=BeltBone(i).localRotation;
                turnTime=0;
            }
            else turnTime+=Time.deltaTime;
            wasLifting=lifting;
            if(drawing) pistolAim=new Pose(pistolGrip.localPosition,pistolGrip.localRotation);
            if(loadingPistol!=wasLoading)
            {
                var left=sleeves[1];
                lastLeft=new Pose(transform.InverseTransformPoint(left.hand.position),
                    Quaternion.Inverse(transform.rotation)*left.hand.rotation);
                lastHold=left.hold;
                handTime=0;
                wasLoading=loadingPistol;
            }
        }

        void TurnToBelt()
        {
            // The saved pose already contains the glance. Turn the new pose
            // before blending so the head doesn't nod twice at the handoff.
            float glance=EaseBelt(.36f,.97f,transfer)*(1-EaseBelt(0,.78f,lift));
            float roll=Mathf.Sin(transfer*Mathf.PI);
            torso[1].localRotation*=Quaternion.Euler(1.8f*glance,-6*roll,2.6f*roll);
            torso[3].localRotation*=Quaternion.Euler(13.5f*glance,(SparePistol ? 2 : 13)*glance,2*glance);
            if(turnTime<TurnSeconds)
            {
                float t=EaseBelt(0,TurnSeconds,turnTime);
                for(int i=0;i<beltStart.Length;i++)
                {
                    var joint=BeltBone(i);
                    joint.localRotation=Quaternion.Slerp(beltStart[i],joint.localRotation,t);
                }
            }
        }

        bool loadingPistol,wasLoading;
        float handTime=HandSeconds;
        Pose lastLeft;
        HandHold lastHold;

        void EaseLoadingHand()
        {
            if(handTime>=HandSeconds) return;
            handTime+=Time.deltaTime;
            float t=EaseBelt(0,HandSeconds,handTime);
            var left=sleeves[1];
            var point=transform.TransformPoint(lastLeft.position);
            var turn=transform.rotation*lastLeft.rotation;
            if(loadingPistol)
            {
                left.target=Vector3.Lerp(point,left.target,t);
                left.hold.turn=Quaternion.Slerp(turn,left.hold.turn,t);
                left.hold.load=Mathf.Lerp(1,left.hold.load,t);
                left.hold.open=Mathf.Lerp(1,left.hold.open,t);
            }
            else
            {
                var hold=lastHold;
                hold.wrist=Vector3.Lerp(point,left.hand.position,t);
                hold.turn=Quaternion.Slerp(turn,left.hand.rotation,t);
                hold.load=Mathf.Lerp(hold.load,1,t);
                hold.open=Mathf.Lerp(hold.open,1,t);
                JoinWeapon(false,hold);
                left.Join(transform.TransformDirection(-.18f,-1,-.23f),0);
                FreeArm(false);
            }
        }

        void FitPistol()
        {
            if(SparePistol) sling.FitToKnees();
            var belt=SparePistol ? sling.Seat(spareSlot) : Gear.Belt;
            var basis=belt.rotation;
            var at=belt.position-basis*WeaponKit.PistolOffset;
            if(lift>0)
            {
                float advance=EaseBelt(.22f,1,lift);
                var up=SparePistol ? -belt.forward*.190f+transform.TransformDirection(.025f,0,.062f) :
                    transform.TransformDirection(.069f,.181f,.077f);
                var parent=pistolGrip.parent;
                at=Vector3.Lerp(at+up*EaseBelt(0,.46f,lift),parent.TransformPoint(pistolAim.position),advance)
                    +transform.TransformDirection(.031f,-.031f,.059f)*(4*advance*(1-advance));
                basis=Quaternion.Slerp(basis,parent.rotation*pistolAim.rotation,EaseBelt(.26f,.92f,lift));
            }
            if(drawing) pistolGrip.SetPositionAndRotation(at,basis);
            else if(SparePistol)
            {
                seatedPistol=sling.SeatedGun(spareSlot);
                seatedPistol.SetPositionAndRotation(at+basis*WeaponKit.PistolOffset,basis);
            }
            else Gear.BeltPistol.SetPositionAndRotation(at+basis*WeaponKit.PistolOffset,basis);

            var right=new HandHold(HandShape.Pistol,belt);
            right.wrist=at+basis*HandShape.Pistol.wrist;
            right.turn=basis*HandShape.Pistol.turn;
            var r=sleeves[0];
            var l=sleeves[1];
            float p=transfer;
            bool slinging=carriedMusket!=Item.Empty;
            if(exchange>0)
            {
                float seat=EaseBelt(ReachSeconds,.20f,exchange);
                var hip=Gear.BeltPistol;
                hip.SetPositionAndRotation(Vector3.Lerp(transform.TransformPoint(returningHip.position),
                    hip.position,seat),Quaternion.Slerp(transform.rotation*returningHip.rotation,hip.rotation,seat));
                float reach=EaseBelt(.20f,0,exchange);
                right.wrist=Vector3.Lerp(hip.position+hip.rotation*(HandShape.Pistol.wrist-WeaponKit.PistolOffset),
                    right.wrist,reach)+transform.TransformDirection(.055f,0,.075f)*(4*reach*(1-reach));
                right.turn=Quaternion.Slerp(hip.rotation*HandShape.Pistol.turn,right.turn,reach);
                right.load=right.open=4*reach*(1-reach);
            }
            else if(p<1 && !slinging)
            {
                float reach=EaseBelt(0,1,p);
                right.wrist=Vector3.Lerp(r.hand.position,right.wrist,reach)
                    +transform.TransformDirection(.055f,0,.04f)*(4*reach*(1-reach));
                right.turn=Quaternion.Slerp(r.hand.rotation,right.turn,reach);
                right.load=right.open=1-reach;
            }
            else if(p<1)
            {
                var grip=new HandHold(HandShape.Carry,Gear.Stock);
                // Take the lower stock while the shoulder is still
                // supporting the upper swivel. Retrace it on a quick draw.
                float pass=EaseBelt(1-FriendlyCarry.CatchStock,.996f,p);
                grip.wrist=Vector3.Lerp(grip.wrist,right.wrist,pass)
                    +transform.TransformDirection(.07f,.034f,.109f)*(4*pass*(1-pass));
                var turn=Quaternion.LookRotation(transform.TransformDirection(0,.75f,.62f),
                    transform.TransformDirection(.54f,-.56f,.66f));
                grip.turn=Quaternion.Slerp(grip.turn,turn,EaseBelt(.62f,.835f,p));
                grip.turn=Quaternion.Slerp(grip.turn,right.turn,EaseBelt(.74f,.99f,p));
                if(pass>.5f) grip.shape=HandShape.Pistol;
                grip.load=grip.open=4*pass*(1-pass);
                right=grip;
            }
            JoinWeapon(true,right);
            float drop=EaseBelt(.23f,.74f,p);
            var pole=Vector3.Lerp(new Vector3(1.21f,-1,-1.13f),new Vector3(1.25f,-.27f,-1.42f),drop);
            pole=Vector3.Lerp(pole,new Vector3(1.02f,-1.67f,-.67f),EaseBelt(.34f,.73f,lift));
            r.Join(transform.TransformDirection(pole),(slinging ? 1 : p)*(1-EaseBelt(.69f,1,lift)));
            if(!drawing) FreeArm(true);
            if(!drawing && lift>0) EaseLoadingHand();
            if(slinging && p<.46f)
            {
                var support=Gear.Hold(false);
                float release=EaseBelt(.012f,.46f,p);
                support.wrist=Vector3.Lerp(support.wrist,l.hand.position,release)
                    +transform.TransformDirection(-.056f,.026f,.079f)*(4*release*(1-release));
                support.turn=Quaternion.Slerp(support.turn,l.hand.rotation,release);
                support.load=support.open=release;
                JoinWeapon(false,support);
                CradleSupport(1-release);
                l.Join(transform.TransformDirection(Gear.SupportElbow),1-release);
                FreeArm(false);
            }
        }
    }
}
