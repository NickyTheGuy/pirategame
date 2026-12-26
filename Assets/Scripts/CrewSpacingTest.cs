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
            for(int tick=0;tick<160 && WalkTo(0,goal,.02f);tick++) CheckSpacing();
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
                Verify(guards[n].Action==TaskAtSea.Kneel,$"defender {n} at {guards[n].Feet:F2} missed post {Perimeter(n):F2}");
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
            Inventory.Move(Chest,0,player.Bag,2);
            Verify(ApplyFirearm(LocalId,new FirearmInput {Action=FirearmAction.Select,Slot=2}),"draw for parry");
            Verify(ApplyFirearm(LocalId,new FirearmInput {Action=FirearmAction.Parry,Slot=2,
                Revision=player.Bag.Revision}),"raise blade");
            int j=opponent[1];
            guards[j].Feet=fight.Entry+Vector3.right;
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
            Drill(new Vector3(.7f,0,-4.65f));
            UpdateCrossing();
            Verify(repairTeam==1 || repairTeam==2,"one hand for a single leak");
            Hull.ReadWater(45);
            UpdateCrossing();
            Verify(repairTeam==3,"two hands for high water");
            Debug.Log("Traffic checks passed");
            Application.Quit();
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
