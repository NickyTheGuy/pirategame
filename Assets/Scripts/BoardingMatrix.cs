using System.Collections;
using PirateGame.Gunnery;
using PirateGame.Shipwright;
using UnityEngine;
using Phase=PirateGame.Boarding.Phase;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        bool steppingMatrix;

        // -solo -boardingMatrix. Advance production ticks between rendered poses.
        // Reverse the heading as well as the side to exercise both landing orders.
        IEnumerator BoardingMatrix()
        {
            yield return new WaitForSecondsRealtime(1);
            steppingMatrix=helmTest=true;
            Time.captureFramerate=5;
            var me=crew[LocalId];
            int trials=0,blocked=0,issues=0,lanes=0;
            bool pictures=HasFlag("-matrixPictures");
            var frame=new WaitForEndOfFrame();
            // Exercise the densest batteries first.
            for(int tier=9;tier>=1;tier--)
            {
                sailing.Ship=default;
                me.Health=default;
                while(Hands.Roster.Count>0) Hands.Dismiss(Hands.Roster[0]);
                Watch.Sync(Hands,Battery,Hull);
                if(tier!=PirateTier)
                {
                    Shipyard.Toggle();
                    Verify(BoardPirate(tier),"matrix transfer T"+tier);
                    Shipyard.Menu.ChangeShip();
                }
                int count=gangways?.Hands ?? 2;
                var deckMask=OnJackal ? null : new PirateWalk(Vessel,0,Outfit);
                for(int nation=0;nation<2;nation++)
                for(int enemy=1;enemy<=9;enemy++)
                {
                    int code=10*nation+enemy,slot=PatrolRange.Berth(code);
                    string pair="T"+tier+"-"+(nation==0 ? "B" : "S")+enemy;
                    Range.Deploy(code,true);
                    StrikeSails(slot);
                    Verify(Range.SailsDown(slot) && Range.Brigs[slot].ShipTier==enemy,pair+" opponent");
                    for(int layout=0;layout<4;layout++)
                    {
                        int side=(layout&1)==0 ? 1 : -1,ahead=layout<2 ? 1 : -1;
                        bool paired=layout==1 || layout==2;
                        string label=pair+"-"+layout;
                        string fault="";
                        void Check(bool ok,string detail)
                        {
                            if(!ok) fault+=" "+detail;
                        }
                        Range.Deploy(code,true);
                        Range.Muster(slot);
                        Enemy=new PatrolBattery();
                        sailing.Ship=default;
                        me.Health=default;
                        cargo.Reset();
                        HideCargo();
                        int hires=count-(paired ? 1 : 0);
                        while(Hands.Roster.Count>hires) Hands.Dismiss(Hands.Roster[0]);
                        while(Hands.Roster.Count<hires) Verify(Hands.Hire(Hands.Offers[0]),"matrix hire");
                        Watch=new CrewWatch(this,Hands.Limit);
                        if(!OnJackal) Watch.Stations(Outfit);
                        Watch.Sync(Hands,Battery,Hull);
                        var order=new Boarding {Side=side,Ahead=ahead,Ship=slot,Commission=(byte)code};
                        order.Alongside(Range.Brigs[slot],out var at,out float yaw,gangways);
                        var bow=PatrolBrig.Forward(yaw);
                        var right=new Vector2(bow.y,-bow.x);
                        var target=Range.Brigs[slot].Position;
                        float along=Mathf.Clamp(Vector2.Dot(at-target,bow),-5,5);
                        sailing.Ship.Position=target+bow*along+right*(Vector2.Dot(at-target,right)-side*2);
                        sailing.Ship.Heading=yaw+side*8;
                        if(OnJackal)
                        {
                            Verify(!ApplyGrapple(LocalId,false),pair+" starting hull cannot board");
                            blocked++;
                            break;
                        }
                        if(enemy>tier+1)
                        {
                            Verify(!Boarding.Find(sailing.Ship,Range,out _,gangways),pair+" tier gate");
                            blocked++;
                            break;
                        }
                        int post=layout==1 ? 0 : count-1;
                        me.Pose.Feet=paired ? gangways?.Paths[post/2].Station(side,post%2) ?? order.Station(post) :
                            Vessel?.spawn ?? new Vector3(.46f,0,-3.35f);
                        if(!OnJackal) deckWalk=new PirateWalk(Vessel,0,Outfit);
                        trials++;
                        bool accepted=ApplyGrapple(LocalId,false);
                        Check(accepted && fight.Ship==slot && fight.Side==side && fight.Ahead==ahead &&
                            fight.Paired==paired,"order");
                        int samples=0;
                        float grip=0,pickup=0;
                        for(int tick=0;tick<1500 && fight.Active && !fight.Bridged;tick++)
                        {
                            Simulate(.02f);
                            if(fight.Stage==Phase.Cast && fight.Clock==0)
                            {
                                aligned=false;
                                yield return null;
                                yield return frame;
                            }
                            bool sample=samples switch {
                                0=>fight.Stage==Phase.Cast && fight.Clock>=Boarding.Pickup,
                                1=>fight.Stage==Phase.Cast && fight.Clock>=1.46f,
                                2=>fight.Stage==Phase.Haul && fight.Progress>=.5f,
                                3=>fight.Stage==Phase.Lay && fight.Clock>=.66f,
                                4=>fight.Stage==Phase.Lay && fight.Clock>=1.56f,
                                5=>fight.Stage==Phase.Lay && fight.Clock>=2.42f,
                                6=>fight.Stage==Phase.Lay && fight.Clock>=2.76f,
                                _=>false };
                            if(!sample) continue;
                            aligned=false;
                            yield return null;
                            yield return frame;
                            for(int p=0;p<count;p++)
                            {
                                if(samples==0 || samples==2) Check(Caster(p)!=null,"caster"+p);
                                if(samples==0 && !OnJackal && Caster(p) is PirateModel caster)
                                {
                                    var feet=Station(p);
                                    Check(deckMask.Clear(feet.x,feet.z,0),"rack clearance"+p);
                                    var rack=gangways.Paths[p/2].Chain(side,p%2);
                                    var hook=rack+PirateModel.SeatedHook(side);
                                    var hold=caster.CastingHand+caster.CastingAngle*Vector3.forward*PirateModel.HookGrip;
                                    pickup=Mathf.Max(pickup,Vector3.Distance(hold,hook));
                                }
                                if(samples<3 || samples>5) continue;
                                var plank=MatrixBoard(p/2);
                                int hire=OnJackal ? (paired ? 0 : p) : berthAt[p];
                                var body=p==fight.CaptainPost ? firstPerson : displayHands.Body(hire);
                                if(!OnJackal)
                                {
                                    var feet=WorkAt(p);
                                    Check(deckMask.Clear(feet.x,feet.z,0),"lift clearance"+p);
                                }
                                if(!plank || !plank.gameObject.activeInHierarchy || body==null)
                                    Check(false,"missing carrier or board "+p);
                                else grip=Mathf.Max(grip,GripError(body,plank,Boarding.CarrierEdge(p)));
                            }
                            if(pictures && layout==0 && enemy==tier && nation==0)
                                MatrixPicture(label+"-"+samples,count/2);
                            samples++;
                        }
                        Check(samples==7 && fight.Bridged,$"stopped {fight.Stage} {fight.Clock:F2} samples={samples}");
                        if(fight.Stage==Phase.Muster)
                            for(int i=0;i<Watch.Poses.Length;i++) if(Carrier(i))
                                Debug.Log($"PG-Test {label} hand {i} at {Watch.Poses[i].Feet:F2} heading to {WorkAt(PostFor(i)):F2}");
                        Check(grip<.04f,"grip");
                        Check(pickup<.1f,"pickup");
                        if(fight.Bridged)
                        {
                            Simulate(.02f);
                            fight.Alongside(Range.Brigs[slot],out at,out yaw,gangways);
                            Check(Vector2.Distance(at,sailing.Ship.Position)<.01f &&
                                Mathf.Abs(Mathf.DeltaAngle(yaw,sailing.Ship.Heading))<.01f,"alignment");
                            for(int j=0;j<count/2;j++)
                            {
                                Check(MatrixWalk(j,out var stop),"walk"+j+"@"+stop);
                                lanes++;
                            }
                            for(int t=0;t<46;t++) Simulate(.02f);
                            aligned=false;
                            yield return null;
                            yield return frame;
                            if(pictures && layout==0) MatrixPicture(label,count/2);
                            for(int j=0;j<count/2;j++)
                            {
                                var board=MatrixBoard(j);
                                Vector3 end=board.TransformPoint(Vector3.forward*(side*.5f));
                                Check(Vector3.Distance(end,crossing.Far(j))<.23f,"tip"+j);
                            }
                            // The last runner waits for the lead, then has to cross
                            // up to eight metres of plank plus both sets of steps.
                            bool Landed(int i) => !Carrier(i) || advance[i]>=1 || Watch.Poses[i].Health.Disabled;
                            for(int t=0;t<250;t++)
                            {
                                int i=0;
                                while(i<Watch.Poses.Length && Landed(i)) i++;
                                if(i==Watch.Poses.Length) break;
                                Simulate(.02f);
                            }
                            for(int i=0;i<Watch.Poses.Length;i++) if(Carrier(i) && !Landed(i))
                            {
                                Check(false,$"advance{i}={advance[i]:F2}");
                                var from=Watch.Poses[i].Feet;
                                var end=Landing(i);
                                var near="";
                                void Neighbour(string id,Vector3 at,TaskAtSea what)
                                {
                                    if(Mathf.Min((from-at).sqrMagnitude,(end-at).sqrMagnitude)<1.8f)
                                        near+=$" {id} {what} {crossing.There(at):F2}";
                                }
                                var guards=Range.Watch[fight.Ship];
                                for(int k=0;k<guards.Length;k++)
                                    if(guards[k].Combatant) Neighbour("W"+k,crossing.Here(guards[k].Feet),guards[k].Action);
                                for(int k=0;k<Watch.Poses.Length;k++)
                                    if(i!=k && Watch.Poses[k].Recruit!=0 && !Watch.Poses[k].Health.Dead)
                                        Neighbour("C"+k,Watch.Poses[k].Feet,Watch.Poses[k].Action);
                                Neighbour("player",me.Pose.Feet,default);
                                Debug.Log($"PG-Test landing {label} C{i} {advance[i]:F2} {crossing.There(from):F2} to {crossing.There(end):F2} near{near}");
                            }
                        }
                        if(fight.Active) CastOff();
                        if(fault!="") issues++;
                        Debug.Log($"PG-Test matrix {label} lanes={count/2} grip={grip:F4} pickup={pickup:F4}"+(fault=="" ? " OK" : " ERROR"+fault));
                        yield return null;
                    }
                }
            }
            Debug.Log($"PG-Test matrix totals {trials} orders {lanes} lanes {blocked} rejected {issues} errors");
            Verify(trials==408 && blocked==60 && issues==0,"boarding matrix");
            Debug.Log("PG-Test boarding matrix passed");
            Application.Quit();
        }

        Transform MatrixBoard(int lane) => OnJackal ? view.Ship.Find("Boarding gear/Boarding plank") :
            transform.Find("Boarding lane "+(lane+1)+"/Boarding plank");

        void MatrixPicture(string name,int count)
        {
            var mid=(crossing.Near(0)+crossing.Far(count-1))*.5f;
            float run=Mathf.Abs(crossing.Far(0).x-crossing.Near(0).x);
            var aim=mid+Vector3.left*.7f;
            CrewPlaytest.Picture(view,"PG-Test-"+name,aim+new Vector3(-.5f,Mathf.Max(7+count,run+6.8f),0),aim,1920);
        }

        bool MatrixWalk(int lane,out string stop)
        {
            var start=OnJackal ? new Vector3(fight.Side*Boarding.StepFoot,0,Boarding.Lane) :
                gangways.Paths[lane].Base(fight.Side);
            var near=crossing.Near(lane);
            var far=crossing.Far(lane);
            var entry=OnJackal ? crossing.Here(fight.Entry) : crossing.Entry(lane);
            var feet=start;
            var walk=OnJackal ? null : new PirateWalk(Vessel,0,Outfit){Crossing=crossing};
            var motion=new DeckLayout.Motion {Crossing=crossing};
            foreach(var goal in new[]{near,far,entry,far,near,start})
            {
                for(int k=0;k<180;k++)
                {
                    var d=goal-feet;
                    d.y=0;
                    if(d.sqrMagnitude<.00016f) break;
                    var input=Vector3.ClampMagnitude(d/(DeckLayout.Speed*.02f),1);
                    if(OnJackal) motion.Step(ref feet,input,0,.02f);
                    else walk.Step(ref feet,input,0,.02f,default);
                }
                if((feet-goal).sqrMagnitude>.06f)
                {
                    stop=$"{feet:F2}->{goal:F2}";
                    return false;
                }
            }
            stop="";
            return true;
        }
    }
}
