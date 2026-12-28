using System;
using System.Collections;
using PirateGame.Gunnery;
using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        static readonly bool PatrolBoard=HasFlag("-patrolBoard");
        static int PatrolChoice
        {
            get
            {
                var args=Environment.GetCommandLineArgs();
                int pos=Array.IndexOf(args,PatrolBoard ? "-patrolBoard" : "-patrolVoyage");
                if(pos<0) return 0;
                var id=pos+1<args.Length ? args[pos+1].ToUpperInvariant() : "";
                return id.Length==2 && (id[0]=='S'||id[0]=='B') && id[1]>='1' && id[1]<='9'
                    ? (id[0]=='S' ? 10 : 0)+(id[1]-'0') : 14;
            }
        }
        // Exercises with fixed station numbers use the original gunnery range.
        static bool UseWarships=>PatrolChoice!=0 || HasFlag("-warshipTest") ||
            !HasFlag("-classicPatrol") && !HasFlag("-fleetTest") && !HasFlag("-rifleFireTest") &&
            !HasFlag("-broadsideTest") && !HasFlag("-riflemanTest") && !HasFlag("-patrolTest") &&
            !HasFlag("-brigTest") && !HasFlag("-boardingTest") && !HasFlag("-sailTest") &&
            !HasFlag("-watchDrill") && !HasFlag("-watchFit") && !HasFlag("-mooredDrill");

        void CheckCommission(int slot)
        {
            var ship=Range.Brigs[slot];
            var plan=ship.Plan;
            var line=Range.Watch[slot];
            var grade=ship.ShipTier<=3 ? 1 : ship.ShipTier<=6 ? 2 : 3;
            int[] count=new int[4];
            foreach(var h in line)
            {
                count[(int)h.Role]++;
                Verify(h.Weapon==PatrolRange.Firearm(h.Rifle,grade),"issued gun");
                Verify(!h.Rifle || h.InHand(true)==h.InHand(false),"fixed bayonet");
            }
            Verify(count[0]==1 && count[1]>0 && count[2]>0 && count[3]>0,"all stations");
            if(plan!=null)
            {
                Verify(line.Length==plan.posts.Length && Range.Ships[slot].Probes[0],"watch and timber");
                Verify(Mathf.Abs(Range.Ships[slot].Waterline-plan.water)<.01f,"waterline "+plan.key);
                foreach(var gun in plan.guns) Verify(line[gun.hand].Role==PatrolRange.WatchRole.Gunner,"assigned broadside");
                foreach(var s in plan.stairs)
                    for(int k=0;k<=25;k++){
                        var at=Vector3.Lerp(s.Rim,s.Foot,k/25f);
                        Verify(plan.Floor(at,out float y) && Mathf.Abs(y-at.y)<.07f,"stair "+plan.key+" "+at);
                    }
            }
            Debug.Log($"PG-Test {ship.Fleet} T{ship.ShipTier} {plan?.title} grade {grade} crew {line.Length} C/W/G/R {string.Join("/",count)}");
        }

        IEnumerator WarshipTest()
        {
            helmTest=true;
            yield return new WaitForSeconds(1);
            if(!solo)
            {
                float until=Time.realtimeSinceStartup+60;
                while((!WatchReady(5) || !WatchReady(3) || Range.Brigs[5].Plan==null) && Time.realtimeSinceStartup<until) yield return null;
                Verify(Range.Brigs[5].Plan!=null,"commission snapshot");
                var start=Range.Brigs[5].Position;
                yield return new WaitForSeconds(4);
                for(int slot=1;slot<6;slot+=2) CheckCommission(slot);
                Verify(Vector2.Distance(start,Range.Brigs[5].Position)>1,"moving fleet");
                Debug.Log("PG-Test network warships passed on "+LocalId);
            }
            else
            {
                for(int f=0;f<2;f++) for(int tier=1;tier<=9;tier++)
                {
                    int id=10*f+tier,slot=PatrolRange.Berth(id);
                    Range.Deploy(id,true);
                    CheckCommission(slot);
                    Verify(Boarding.Find(sailing.Ship,Range,out var test) && test.Ship==slot,"hooks "+id);
                    test.Alongside(Range.Brigs[slot],out var centre,out var heading);
                    var state=sailing.Ship;
                    state.Position=centre; state.Heading=heading;
                    test.Bridged=true;
                    var span=new BoardingDeck(test,new Ocean.Frame(state),Range.Brigs[slot]);
                    for(int i=0;i<=25;i++){
                        var point=span.Plank(i/25f);
                        Verify(span.Floor(point,out float y) && Mathf.Abs(y-point.y)<.29f,"bridge "+id+" "+point);
                    }
                    Verify(test.OpenDeck(test.Entry),"entry "+id);
                    yield return new WaitForEndOfFrame();
                    var guns=GetComponent<GunView>();
                    for(int j=0;j<Range.Watch[slot].Length;j++)
                    {
                        var model=guns.WatchModel(slot,j);
                        if(model==null) continue;
                        var kit=model.Kit;
                        var ship=Range.Brigs[slot];
                        string grade=ship.Grade==1?"Service":ship.Grade==2?"Fine":"Officer";
                        Verify(kit.Current.fleet==ship.Fleet && kit.Current.tier==ship.Grade &&
                            kit.Weapon(false).combatGrade==grade && kit.Weapon(true).combatGrade==grade,"visible grade");
                    }
                }
                Debug.Log("PG-Test warships passed on both fleets T1–9");
            }
            Application.Quit();
        }

        IEnumerator RaidTest()
        {
            helmTest=true;
            int i=PatrolRange.Berth(PatrolChoice);
            yield return new WaitForSeconds(1.2f);
            CheckCommission(i);
            view.Capture("PG-Test-Alongside",1600);
            Verify(ApplyGrapple(LocalId,false) && fight.Ship==i,"selected patrol");
            float stop=AuthorityFrame.Time+45;
            var last=Boarding.Phase.Free;
            bool landed=false,shots=false,cut=false;
            float since=0;
            while(AuthorityFrame.Time<stop)
            {
                yield return new WaitForEndOfFrame();
                if(last!=fight.Stage)
                {
                    last=fight.Stage;
                    Debug.Log("PG-Test boarding "+last+" at "+AuthorityFrame.Time);
                    if(last==Boarding.Phase.Lay) view.Capture("PG-Test-Hooks",1600);
                }
                if(!fight.Bridged) continue;
                if(since==0){since=AuthorityFrame.Time;view.Capture("PG-Test-Plank",1600);}
                foreach(var h in Range.Watch[i]){
                    shots|=h.FiredAt>since;
                    cut|=!h.Rifle && Stack.IsCutlass(h.InHand(true));
                }
                if(!landed && (advance[0]>=1 || advance[1]>=1))
                {
                    landed=true;view.Capture("PG-Test-Crossing",1600);
                }
                if(AuthorityFrame.Time-since>7 || fight.Finished) break;
            }
            Debug.Log($"PG-Test advance {advance[0]} {advance[1]} shots {shots} melee {cut}");
            Verify(landed && shots,"board and engage");
            view.Capture("PG-Test-Fight",1600);
            Debug.Log("PG-Test patrol boarding passed");
            Application.Quit();
        }
    }
}
