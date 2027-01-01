using System.Collections;
using PirateGame.Gunnery;
using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        // Exercise both faces of every solid, including the narrow posts and
        // the open space under the pin rail, in the actual range physics scene.
        void SurveyCover()
        {
            int solid=0, small=0;
            foreach(char fleet in "PBS")
            for(int tier=1;tier<=9;tier++)
            {
                var key=fleet.ToString()+tier;
                var plan=StorePlan.Get(key);
                uint used=0;
                foreach(var item in plan.Items)
                {
                    if(item.bit==0) { small++; continue; }
                    Verify((used&item.bit)==0,"independent cover "+key);
                    used|=item.bit;
                    solid++;
                    bool rail=item.kind==StorePlan.Kind.PinRail, roll=item.kind==StorePlan.Kind.Canvas;
                    var axis=item.rotation*(rail ? Vector3.forward : Vector3.right);
                    var centre=item.at+Vector3.up*(item.scale*(rail ? .787f : roll ? .214f : .48f));
                    var other=Vector3.Cross(axis,Vector3.up);
                    foreach(var dir in new[]{-axis,axis,-other,other,(axis+other).normalized,Vector3.down})
                    {
                        var start=centre-dir;
                        float reach=2;
                        var hit=Range.JackalHull.Cover.Trace(plan,~item.bit,start,dir,ref reach,out var normal);
                        Verify(hit==(roll ? PistolSurface.Cloth : PistolSurface.Wood) && reach<1 &&
                            Vector3.Dot(dir,normal)<0,$"{key} {item.kind} face {dir} at {item.at} {hit} {reach}");
                        uint result=Range.JackalHull.Cover.Smash(plan,~item.bit,start,centre+dir);
                        Verify(result==uint.MaxValue && !plan.Blocks(item.at,item.at,result),"broken "+key);
                    }
                    float span=2;
                    var gap=item.at+Vector3.up*item.scale*(rail ? .14f : 1.14f);
                    Verify(Range.JackalHull.Cover.Trace(plan,~item.bit,gap-axis,axis,ref span,out _)==PistolSurface.Air,
                        "clear sight past "+key+" "+item.kind);
                }
            }
            Debug.Log($"PG-Test cover survey passed on 27 designs, {solid} breakable and {small} loose");
        }

        GunCycle CoverBall(Vector3 start,Vector3 direction)
        {
            var sea=AuthorityFrame;
            var ball=new GunCycle();
            ball.Fire(sea.ToWorld(start),sea.Rotation*Quaternion.LookRotation(direction),Vector2.zero);
            ball.LaunchTime=sea.Time;
            return ball;
        }

        void CheckCask()
        {
            var me=crew[LocalId];
            var hull=Range.JackalHull;
            var sea=AuthorityFrame;
            hull.Move(sea,sea,sailing.Ship.Canvas);
            var start=new Vector3(2.25f,.45f,-2.94f);
            var dir=Vector3.forward;
            var mark=new Vector3(2.25f,0,-1.07f);
            var saved=me.Pose.Feet;
            me.Pose.Feet=mark;
            var dummy=new PatrolRange.Watchman { Feet=mark, Gun=-1 };
            Range.Practice=new[]{dummy};
            foreach(var gun in new[]{Item.Flintlock,Item.Musket})
            {
                var hit=Range.FirearmHit(start,dir,sea,Battery,gun,false);
                Verify(hit.Surface==PistolSurface.Wood && hit.Ship<0 && hit.Store==1 && hit.Point.z< -2.15f &&
                    Range.Practice[0].Health.HP==100,"covered "+gun+" "+hit);
                var high=Range.FirearmHit(start+Vector3.up,dir,sea,Battery,gun,false);
                Verify(high.Surface==PistolSurface.Character && Range.Practice[0].Health.HP<100 &&
                    !ImpactAnchor.At(high,sea,Range,Battery,PirateTier).Present,"exposed "+gun);
                Range.Practice[0]=dummy;
            }
            Verify(FirstPirate(sea,start,dir,3)==0 && FirstPirate(sea,start+Vector3.up,dir,3)==LocalId,
                "enemy rifle line and exposed shoulder");
            var bucket=new Vector3(1.55f,.16f,-2.75f);
            Verify(Range.TraceFirearm(bucket,dir,sea,Battery,.75f).Surface==PistolSurface.Air,"pail gives no cover");
            var roll=new Vector3(-1.5f,.17f,-1.55f);
            var canvas=Range.TraceFirearm(roll,Vector3.left,sea,Battery,1);
            Verify(canvas.Surface==PistolSurface.Cloth && canvas.Store!=0 && canvas.Ship<0,"canvas cover");

            var guide=CoverBall(start,dir);
            Verify(guide.Step(.09f,hull)==GunCycle.Impact.Character && hull.BrokenStores==0,"guide preserves cover");
            var reverse=CoverBall(new Vector3(2.25f,.45f,-.3f),-dir);
            Verify(reverse.StepLive(.09f,hull)==GunCycle.Impact.Character && hull.BrokenStores==0,
                "terminal contact before the cask");
            var ball=CoverBall(start,dir);
            Verify(ball.StepLive(.09f,hull)==GunCycle.Impact.Character && ball.Contact.Sailor==LocalId &&
                ball.Velocity==guide.Velocity && ball.Position==guide.Position && hull.BrokenStores==1,
                $"live ball {ball.Contact.Kind} sailor {ball.Contact.Sailor}, speed {ball.Velocity} vs {guide.Velocity}, position {ball.Position} vs {guide.Position}, broken {hull.BrokenStores}");
            Verify(FirstPirate(sea,start,dir,3)==LocalId &&
                Range.FirearmHit(start,dir,sea,Battery,Item.Musket,false).Surface==PistolSurface.Character,
                "both crews can shoot through breach");
            Verify(DeckLayout.Clear(2.25f,-1.95f,false,Battery.EmptyMask,broken:hull.BrokenStores),
                "clear cask footprint");
            Verify(Range.TraceFirearm(roll,Vector3.left,sea,Battery,1).Surface==PistolSurface.Cloth,
                "port roll still intact");
            me.Pose.Feet=saved;
            Range.Practice=null;
            Debug.Log("PG-Test cover gunfire, terminal contact, preview and movement passed");
        }

        void BreakBrigCask()
        {
            var sea=AuthorityFrame;
            var pose=Range.Brigs[0].At(sea.Time);
            var point=pose.position+pose.rotation*new Vector3(-2.05f,.45f,-6.8f);
            var dir=pose.rotation*Vector3.forward;
            var start=sea.ToDeck(point);
            var line=Quaternion.Inverse(sea.Rotation)*dir;
            var hit=Range.TraceFirearm(start,line,sea,Battery,1.4f);
            Verify(hit.Surface==PistolSurface.Wood && hit.Ship==0 && hit.Store==1 && (hit.Point-start).magnitude<.6f,"patrol cask "+hit);
            var ball=CoverBall(start,line);
            ball.StepLive(.044f,Range);
            Verify(Range.Brigs[0].BrokenStores==1 && Range.Brigs[1].BrokenStores==0,"separate patrol hulls");
            Verify(Range.TraceFirearm(start,line,sea,Battery,.7f).Surface==PistolSurface.Air,"patrol breach");
        }

        IEnumerator CoverTest()
        {
            helmTest=true;
            yield return new WaitForSeconds(.6f);
            SurveyCover();
            var me=crew[LocalId];
            me.Pose.Feet=new Vector3(.96f,0,-3.28f);
            command.Yaw=44;
            pitch=30;
            yield return new WaitForSeconds(.45f);
            view.Capture("PG-Test-Cover",1600);
            CheckCask();
            BreakBrigCask();
            yield return new WaitForEndOfFrame();
            yield return new WaitForSeconds(.17f);
            yield return new WaitForEndOfFrame();
            view.Capture("PG-Test-Splinters",1600);
            yield return new WaitForSeconds(1.6f);
            Verify(view.ActiveStores.Broken==1,"cask removed in play");
            view.Capture("PG-Test-Breach",1600);
            Shipyard.Toggle();
            if(!Shipyard.Menu.ManagingShips) Shipyard.Menu.Click(305,42);
            yield return null;
            Verify(BoardPirate(9),"board flagship");
            yield return null;
            var hull=Range.JackalHull;
            hull.Move(AuthorityFrame,AuthorityFrame,sailing.Ship.Canvas);
            var pair=CoverBall(new Vector3(3.05f,6.32f,-20.86f),Vector3.forward);
            pair.StepLive(.088f,hull);
            uint barrels=3u<<22;
            Verify(hull.BrokenStores==barrels,"paired casks on flagship "+hull.BrokenStores);
            yield return null;
            foreach(int tier in new[]{1,9})
            {
                Shipyard.Toggle();
                Verify(BoardPirate(tier),"return to T"+tier);
                yield return new WaitForEndOfFrame();
                Verify(hull.BrokenStores==(tier==1 ? 1u : barrels) && view.ActiveStores.Broken==hull.BrokenStores,
                    "damage stays aboard T"+tier);
            }
            Range.Reset();
            Verify(hull.BrokenStores==0 && Range.Brigs[0].BrokenStores==0,"fresh voyage intact");
            Debug.Log("PG-Test cover passed, patrol isolation, multiple breaks, transfers and reset");
            Application.Quit();
        }

        // -coverTest server and two -sprintTest -coverTest clients. The clients
        // keep walking into the intact props until the authority fires past them.
        IEnumerator CoverServer()
        {
            while(true)
            {
                int ready=0;
                foreach(var sailor in crew.Values)
                {
                    var p=sailor.Pose.Feet;
                    if(Mathf.Abs(p.x)>1.52f && Mathf.Abs(p.z+1.95f)<.34f) ready++;
                }
                if(ready==2) break;
                yield return null;
            }
            yield return new WaitForSeconds(.7f);
            var hull=Range.JackalHull;
            Verify(hull.BrokenStores==0,"both blocked before shot");
            var barrel=CoverBall(new Vector3(2.25f,.45f,-2.94f),Vector3.forward);
            var roll=CoverBall(new Vector3(-2.25f,.18f,-2.82f),Vector3.forward);
            barrel.StepLive(.05f,hull);
            roll.StepLive(.05f,hull);
            Verify(hull.BrokenStores==3 && barrel.Flying && roll.Flying,"two live breaches");
            BreakBrigCask();
            Debug.Log("PG-Test cover server passed, both shots continued");
        }

        IEnumerator WalkThroughBreach(float side,Vector3 contact)
        {
            Verify(contact.x*side>1.52f && contact.x*side<1.85f,"held before round shot "+contact);
            float limit=Time.realtimeSinceStartup+10;
            while((LocalFeet.x*side<2.12f || Range.Brigs[0].BrokenStores==0) &&
                  Time.realtimeSinceStartup<limit) yield return null;
            movementInput=default;
            Verify(LocalFeet.x*side>=2.12f && Range.JackalHull.BrokenStores==3 &&
                Range.Brigs[0].BrokenStores==1 && Range.Brigs[1].BrokenStores==0,"received clear deck "+LocalFeet);
            yield return new WaitForEndOfFrame();
            Verify(view.ActiveStores.Broken==3,"visible clear deck");
            Debug.Log($"PG-Test cover client passed {LocalId} from {contact:F2} to {LocalFeet:F2}");
            Application.Quit();
        }
    }
}
