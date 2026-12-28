using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        readonly bool spacingTest=HasFlag("-spacingTest");
        int spacingTick;
        float nearestCrew=100, nearestGuard=100;

        System.Collections.IEnumerator TrafficChecks()
        {
            helmTest=true;
            yield return null;
            SetBoardingDrill();
            var player=crew[LocalId];
            var hires=Watch.Poses;
            // Put a player on the direct line. A distance check alone would
            // allow a deadlock here forever.
            player.Pose.Feet=new Vector3(1.39f,0,-2.12f);
            hires[0].Feet=new Vector3(1.39f,0,-3.65f);
            hires[1].Feet=new Vector3(-1.45f,0,-3);
            var goal=new Vector3(1.39f,0,-.52f);
            for(int tick=0;tick<160 && WalkTo(0,goal,.02f);tick++)
            {
                CheckSpacing();
                var feet=hires[0].Feet;
                Verify(!StorePlan.Pirate(1).Blocks(feet,feet),"pass captain without cutting through cask");
            }
            Verify(hires[0].Feet==goal,"hire goes around stationary captain");
            player.Input.Move=Vector2.up;
            player.Input.Yaw=0;
            player.Pose.Feet=hires[0].Feet-Vector3.forward*.93f;
            for(int tick=0;tick<20;tick++) GiveWay(0,ref hires[0],.02f);
            Verify(Mathf.Abs(hires[0].Feet.x-player.Pose.Feet.x)>.64f,"idle hire yields to captain");
            player.Input=default;
            player.Pose.Feet=new Vector3(.46f,0,-3.35f);
            // A late order can catch the captain on the other side of
            // the stern after the gunner has already taken the narrow lane.
            Range.Watch[0][0].Feet.x=.74f;
            Verify(ApplyGrapple(LocalId,false),"traffic grapple");
            for(int tick=0;tick<1300 && !fight.Bridged;tick++) Simulate(.02f);
            Verify(fight.Bridged,"both hands ready for traffic check");
            UpdateCrossing();
            var guards=Range.Watch[fight.Ship];
            for(int n=0;n<guards.Length;n++)
            {
                var expected=!AtStern(n) ? TaskAtSea.Kneel : guards[n].Rifle ? TaskAtSea.Aim : TaskAtSea.Block;
                Verify(guards[n].Action==expected && (guards[n].Feet-Perimeter(n)).sqrMagnitude<.04f,
                    $"defender {n} {guards[n].Action} at {guards[n].Feet:F2} missed post {Perimeter(n):F2}");
            }
            Verify(portEscort>=0 && starboardEscort>=0 && guards[portEscort].Rifle &&
                guards[starboardEscort].Role==Gunnery.PatrolRange.WatchRole.Gunner,"small watch protects captain");
            // The remaining traffic exercises stage everyone in the waist.
            watchCaptain=-1;
            guards[0].Feet=new Vector3(-1.24f,0,fight.Gate-1.48f);
            guards[1].Feet=new Vector3(-1.24f,0,fight.Gate);
            var post=new Vector3(-1.24f,0,fight.Gate+1.48f);
            for(int tick=0;tick<180 && guards[0].Feet!=post;tick++)
            {
                MoveGuard(0,post,.02f,false);
                CheckSpacing();
            }
            Verify(guards[0].Feet==post,$"guard passes a stationary crewmate at {guards[0].Feet}");
            // Block just the aft lane, then reverse a hire mid-crossing.
            player.Pose.Feet=crossing.Plank(.52f)+Vector3.forward*LaneOffset(0);
            hires[1].Feet=new Vector3(-1.45f,0,-3);
            for(int tick=0;tick<200 && advance[0]<.7f;tick++) { Cross(0,.02f,sprint:true); CheckSpacing(); }
            Verify(advance[0]>=.7f,$"hire uses the open side of the plank at {hires[0].Feet} {advance[0]} {passing[0]}");
            for(int tick=0;tick<200 && advance[0]>0;tick++) { Cross(0,-.02f,sprint:true); CheckSpacing(); }
            Verify(advance[0]==0,"return past a blocked lane");
            // Two equally close defenders should draw separate hires.
            guards[0].Feet=new Vector3(-1.18f,0,fight.Gate-1.3f);
            guards[1].Feet=new Vector3(-1.18f,0,fight.Gate+1.3f);
            advance[0]=advance[1]=1;
            opponent[0]=PickOpponent(0,fight.Entry);
            opponent[1]=PickOpponent(1,fight.Entry);
            Verify(opponent[0]>=0 && opponent[1]>=0 && opponent[0]!=opponent[1],"different opponents");
            guards[opponent[0]].Health.Damage(100);
            Verify(PickOpponent(0,fight.Entry)!=opponent[0],"replace fallen opponent");
            player.Pose.Feet=new Vector3(.46f,0,-3.35f);
            Verify(HoldEntry(out _,out _),"stay at the landing without the captain");
            player.Pose.Feet=crossing.Here(fight.Entry);
            Verify(!HoldEntry(out _,out _),"advance with the captain");
            hires[0].Feet=crossing.Here(LandingPost(0));
            hires[1].Feet=crossing.Here(LandingPost(1));
            hires[0].Health.Damage(70);
            Verify(FallBack(0,LandingPost(0),fight.Entry+Vector3.right,out var retreat) &&
                retreat.x<fight.Entry.x,"wounded hire finds cover behind ally");
            Verify(ApplyFirearm(LocalId,new FirearmInput {Action=FirearmAction.Select,Slot=Inventory.Melee}),"draw for parry");
            Verify(ApplyFirearm(LocalId,new FirearmInput {Action=FirearmAction.Parry,Slot=Inventory.Melee,
                Revision=player.Bag.Revision}),"raise blade");
            int j=opponent[1];
            guards[j].Feet=fight.Entry+Vector3.right*BayonetMeasure;
            var incoming=player.Pose.Feet-crossing.Here(guards[j].Feet);
            player.Pose.Yaw=Bearing(-incoming);
            float now=AuthorityFrame.Time;
            StepFirearm(LocalId,player,.15f);
            void Thrust(Vector3 dir)
            {
                stabs[j]=new Strike { Target=LocalId, Direction=dir, Contact=now };
                Verify(FinishThrust(j,now) && !FinishThrust(j,now),"one contact per thrust");
            }
            Thrust(incoming);
            Verify(guards[j].Action==TaskAtSea.Recoil && player.Health.HP==100,"bayonet knocked aside");
            Thrust(Vector3.forward);
            Verify(player.Health.HP==100,"sidestep evades a committed thrust");
            Thrust(incoming);
            Verify(player.Health.HP==65,"unguarded thrust lands");
            Verify(!ThrustConnects(Vector3.forward,Vector3.forward*1.1f) &&
                !ThrustConnects(Vector3.forward,new(.56f,0,1.78f)) &&
                ThrustConnects(Vector3.forward,Vector3.forward*BayonetMeasure),"inside, off-line and at measure");
            player.Input.Buttons=GuardButton;
            player.LastInput=Time.time;
            StepFirearm(LocalId,player,.18f);
            Thrust(incoming);
            Verify(player.Health.HP==39 && player.Weapon.Guarding,"held guard reduces 35 to 26");
            player.Pose.Yaw+=180;
            Thrust(incoming);
            Verify(player.Health.HP==4,"held guard cannot stop a rear attack");
            player.LastInput=Time.time-.3f;
            StepFirearm(LocalId,player,.02f);
            Verify(!player.Weapon.Guarding,"stale input drops guard");
            player.Input.Buttons=0;
            // Close the distance without changing the line of attack.
            guards[j].Feet=fight.Entry+Vector3.right*1.16f;
            incoming=player.Pose.Feet-crossing.Here(guards[j].Feet);
            guards[j].Action=TaskAtSea.ButtStrike;
            Thrust(incoming);
            Verify(player.Health.HP==1 && player.Health.Staggered && defence[j].Kick.Active,"stock leaves 1 HP");
            Verify(!ApplyFirearm(LocalId,new FirearmInput {Action=FirearmAction.Fire,Slot=Inventory.Melee,
                Revision=player.Bag.Revision,Direction=Vector3.forward}),"no swing during stagger");
            var shove=player.Health.Step(.3f);
            var kick=defence[j].Kick.Step(.3f);
            Verify(!player.Health.Disabled && Mathf.Abs(shove.magnitude-.34f)<.001f &&
                Mathf.Abs(kick.magnitude-.19f)<.001f && Vector3.Dot(crossing.Direction(shove),kick)<0,
                "stock opens space in opposite directions");
            Thrust(incoming);
            Verify(player.Health.HP==1 && !player.Health.Dead,"repeated stock cannot kill");
            player.Health=default;
            player.Pose.Yaw=Bearing(-incoming);
            player.Weapon.Guarding=true;
            Thrust(incoming);
            Verify(player.Health.HP==89 && player.Health.Remaining<.2f &&
                player.Health.Step(.2f).magnitude<shove.magnitude && !player.Health.Disabled,"brace softens stock");
            player.Weapon.Guarding=true;
            player.Pose.Yaw+=180;
            Thrust(incoming);
            Verify(player.Health.HP==74 && player.Health.Remaining>.25f,"rear stock bypasses guard");
            player.Health=default;
            player.Health.Damage(85);
            Thrust(incoming);
            Verify(player.Health.HP==1,"exact 15 HP survives stock");
            player.Health.Damage(1);
            Verify(player.Health.Dead && !player.Health.Staggered,"other damage can still kill");
            player.Health=default;
            player.Pose.Yaw=Bearing(-incoming);
            player.Weapon.Remaining=.2f;
            defence[j].Kick=default;
            Thrust(incoming);
            Verify(guards[j].Action==TaskAtSea.Recoil && !defence[j].Kick.Active && player.Health.HP==100 &&
                !player.Health.Disabled,"parry stops stock damage, shove and stun");
            player.Health=default;
            // The split may have picked a pistol carrier. The reload drill needs the musket.
            CheckDuel(System.Array.FindIndex(guards,g=>g.Rifle),now);
            Hull.ReadWater(.5f);
            UpdateCrossing();
            Verify(repairTeam==1 || repairTeam==2,"one hand for standing water without a leak");
            Hull.ReadWater(0);
            UpdateCrossing();
            Verify(!SaveShip,"dry hold releases the repairer");
            Drill(new Vector3(.7f,0,-4.65f));
            UpdateCrossing();
            Verify(repairTeam==1 || repairTeam==2,"one hand for a single leak");
            Hull.ReadWater(45);
            UpdateCrossing();
            Verify(repairTeam==3,"two hands for high water");
            Debug.Log("Traffic checks passed");
            Application.Quit();
        }

        void CheckDuel(int j,float now)
        {
            var guards=Range.Watch[fight.Ship];
            ref var guard=ref guards[j];
            ref var hand=ref Watch.Poses[1];
            ref var d=ref defence[j];
            var here=fight.Entry;
            var away=here+Vector3.right*1.18f;
            for(int i=0;i<guards.Length;i++) guards[i].Feet=Perimeter(i);
            crew[LocalId].Pose.Feet=new Vector3(.46f,0,-3.35f);
            Watch.Poses[0].Feet=new Vector3(1.4f,0,2.6f);
            hand.Feet=crossing.Here(here);
            guard.Feet=away;
            // Let the cut commit before stepping. Resolve it once against the new position.
            swords[1].Blow=TaskAtSea.Backcut;
            cuts[1]=new Strike { Target=(ulong)(j+1), Direction=away-here, Contact=now+.26f };
            Verify(AvoidBlade(j,crossing.Here(away),now),"bayonet sees a committed cut");
            for(int n=0;n<13;n++)
                TakeStep(ref d.Feet,ref guard.Feet,ref guard.Action,j,now+.02f*n,.02f,true);
            int hp=guard.Health.HP;
            Verify(fight.OpenDeck(guard.Feet) && (guard.Feet-away).magnitude>.7f &&
                FinishCut(1,here,now+.27f) && guard.Health.HP==hp,"sidestep actually evades cut");
            Verify(!FinishCut(1,here,now+.29f),"cut cannot hit twice");
            guard.Feet=away;
            guard.Facing=(short)Bearing(here-away);
            guard.Action=TaskAtSea.Block;
            cuts[1]=new Strike { Target=(ulong)(j+1), Direction=away-here, Contact=now };
            Verify(FinishCut(1,here,now) && guard.Health.HP==hp-26,"bayonet guard receives a reduced cut");
            guard.Health=default;
            hand.Action=TaskAtSea.GuardStep;
            hand.Facing=Bearing(crossing.Here(away)-hand.Feet);
            Verify(ThrustDamage(CrewWatch.Id(1),hand.Feet-crossing.Here(away))==26,"hire guards during a step");
            var saved=hand;
            cuts[1]=new Strike { Target=(ulong)(j+1), Direction=away-here, Contact=now+.2f };
            StrikeBoarder(CrewWatch.Id(1),hand.Feet-crossing.Here(away));
            Verify(hand.Health.HP==saved.Health.HP-11 && hand.Health.Staggered &&
                !FinishCut(1,here,now+.21f),"stock staggers a guarding hire and interrupts the next cut");
            hand=saved;
            // Alongside the aft gun the far side of the carriage is open,
            // but cutting through its near corner leaves a dodge stuck.
            var start=new Vector3(-1.04f,0,-2.18f);
            guard.Feet=start;
            hand.Feet=crossing.Here(new Vector3(-1.65f,0,-1.03f));
            d.Feet=default;
            Verify(PlanStep(ref d.Feet,start,crossing.There(hand.Feet),now,j,true,j),"escape down the gun lane");
            for(int n=0;n<13;n++)
                TakeStep(ref d.Feet,ref guard.Feet,ref guard.Action,j,now+.02f*n,.02f,true);
            Verify((guard.Feet-start).magnitude>.7f && fight.OpenDeck(guard.Feet),"finish the step past the gun");
            // A hire with a spent guard can beat a thrust by getting out of range.
            away=here+Vector3.right*BayonetMeasure;
            guard.Feet=away;
            hand.Feet=crossing.Here(here);
            braceAgain[1]=now+2;
            stabs[j]=new Strike {Target=CrewWatch.Id(1),Direction=hand.Feet-crossing.Here(away),Contact=now+.33f};
            for(int n=0;n<17;n++)
                GuardHire(1,crossing.There(hand.Feet),now+.02f*n,.02f);
            hp=hand.Health.HP;
            Verify((hand.Feet-crossing.Here(here)).magnitude>.7f &&
                FinishThrust(j,now+.34f) && hand.Health.HP==hp,"hire evades rather than parries");
            hand.Feet=crossing.Here(here);
            guard.Feet=new Vector3(1.06f,0,fight.Gate+2.53f);
            var feet=crossing.Here(guard.Feet);
            d=new Defender { Empty=true, Withdrawing=true, Shelter=guard.Feet };
            Verify(LoadBehindLine(j,feet,now,.02f,true) && guard.Action==TaskAtSea.LoadMusket,"safe reload");
            hand.Feet=crossing.Here(guard.Feet-Vector3.forward);
            Verify(!LoadBehindLine(j,feet,now+1,.02f,true) && d.Empty && !d.Withdrawing,"abandon cartridge under pressure");
            hand.Feet=crossing.Here(here);
            d.Withdrawing=true;
            // The guard picked during the traffic drill can carry a pistol or a musket.
            float sight=now+4+guard.ReloadSeconds;
            Verify(LoadBehindLine(j,feet,now+4,.02f,true) && LoadBehindLine(j,feet,sight-1,.02f,true) &&
                d.Empty && !LoadBehindLine(j,feet,sight,.02f,true) && !d.Empty,"full reload after interruption");
            var eye=feet+Vector3.up*1.43f;
            var ray=hand.Feet+Vector3.up*1.24f-eye;
            int screen=(j+1)%guards.Length;
            guards[screen].Health=default;
            guards[screen].Feet=Vector3.Lerp(guard.Feet,here,.5f);
            Verify(!CoverShot(j,CrewWatch.Id(1),eye,ray,sight),"crewmate masks the shot");
            for(int i=0;i<guards.Length;i++) if(i!=j) guards[i].Feet=Perimeter(i);
            guard.FiredAt=0;
            Verify(CoverShot(j,CrewWatch.Id(1),eye,ray,sight) && guard.FiredAt==0 &&
                CoverShot(j,CrewWatch.Id(1),eye,ray,sight+.4f) && guard.FiredAt==0 &&
                CoverShot(j,CrewWatch.Id(1),eye,ray,sight+.6f) && guard.FiredAt>0 && d.Empty &&
                !CoverShot(j,CrewWatch.Id(1),eye,ray,sight+1),"settle, fire and expend one cartridge");
            d.Withdrawing=true;
            Verify(LoadBehindLine(j,feet,sight+2,.02f,true),"begin loading behind allies");
            for(int i=0;i<guards.Length;i++) if(i!=j) guards[i].Health.Damage(100);
            Verify(!LoadBehindLine(j,feet,sight+3,.02f,true) && d.Empty && guard.Action==TaskAtSea.Fence,
                "last defender returns to melee when the line falls");
        }

        void CheckSpacing()
        {
            void Check(Vector3 a,Vector3 b,int ship,int first,int second)
            {
                var d=a-b;
                if(Mathf.Abs(d.y)>=CharacterBody.Height) return;
                d.y=0;
                float gap=d.magnitude;
                if(ship<0) nearestCrew=Mathf.Min(gap,nearestCrew);
                else nearestGuard=Mathf.Min(gap,nearestGuard);
                // Leave 1 cm for the independent motion of the two hulls.
                if(gap<CharacterBody.Spacing-.01f)
                    Verify(false,$"Overlap at tick {spacingTick} {fight.Stage} ship {ship} slots {first}/{second} {a:F3} {b:F3} gap {gap:F3}");
            }
            for(int i=0;i<Crew.Capacity;i++)
            {
                var p=Watch.Poses[i];
                if(p.Recruit==0 || p.Health.Dead) continue;
                var a=Watch.BodyAt(i);
                foreach(var sailor in crew.Values)
                    if(!sailor.Health.Dead) Check(a,sailor.Pose.Feet,-1,i,-1);
                for(int j=0;j<i;j++)
                    if(Watch.Poses[j].Recruit!=0 && !Watch.Poses[j].Health.Dead)
                        Check(a,Watch.BodyAt(j),-1,i,j);
                if(fight.Bridged)
                    foreach(var guard in Range.Watch[fight.Ship])
                        if(!guard.Health.Dead) Check(a,crossing.Here(guard.Feet),-1,i,-2);
            }
            if(fight.Bridged)
                foreach(var sailor in crew.Values)
                    if(!sailor.Health.Dead)
                        foreach(var guard in Range.Watch[fight.Ship])
                            if(!guard.Health.Dead) Check(sailor.Pose.Feet,crossing.Here(guard.Feet),-1,-1,-2);
            for(int ship=0;ship<Range.Watch.Length;ship++)
            {
                var watch=Range.Watch[ship];
                for(int i=0;i<watch.Length;i++)
                    if(!watch[i].Health.Dead)
                        for(int j=0;j<i;j++)
                            if(!watch[j].Health.Dead) Check(Range.BodyAt(watch[i]),Range.BodyAt(watch[j]),ship,i,j);
            }
            if(++spacingTick%250==0)
                Debug.Log($"Spacing {spacingTick} {fight.Stage} {LocalFeet:F2} {Watch.Poses[0].Feet:F2} {trips[0].Goal} {Watch.Poses[1].Feet:F2} {trips[1].Goal} min {nearestCrew:F3} {nearestGuard:F3}");
        }
    }
}
