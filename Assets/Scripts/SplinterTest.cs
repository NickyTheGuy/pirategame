using System.Collections;
using PirateGame.Gunnery;
using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame.Gunnery
{
    public sealed partial class GunBattery
    {
        // Start the last few metres of a shot beside the moored brig.
        // The normal battery tick resolves contact, damage and shot snapshots.
        internal void TestPlank(Pose pose,float time)
        {
            var ball=cycles[0];
            ball.Fire(pose.position+pose.rotation*new Vector3(6,-.12f,-2.96f),
                pose.rotation*Quaternion.LookRotation(Vector3.left),Vector2.zero);
            ball.LaunchTime=time;
            Guns[0].Shot++;
        }
    }
}

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        readonly bool splinterDrill=HasFlag("-splinterTest");
        float splinterTime;

        void StageSplinters()
        {
            if(crew.Count<(solo ? 1 : 2)) return;
            if(splinterTime==0)
            {
                Hands.Hire(Hands.Offers[1]);
                Hands.Hire(Hands.Offers[0]);
                Watch.Sync(Hands,Battery,Hull);
                if(!solo) SendRoster();
            }
            splinterTime+=Time.fixedDeltaTime;
            if(splinterTime>=.84f && Enemy.Guns[0].Shot==0)
                Enemy.TestShot(0,AuthorityFrame,new Vector3(-2.6f,-1.47f,-1.7f),Vector3.right);
            if(splinterTime>=3.12f && Battery.Guns[0].Shot==0)
                Battery.TestPlank(Range.Brigs[0].At(AuthorityFrame.Time),AuthorityFrame.Time);
        }

        // Compare five separate, equal-strength first hits on the sunlit
        // strakes, after both watches have recovered from the live shots.
        IEnumerator CompareCannonHoles()
        {
            Range.Deploy(4);
            yield return null;
            yield return new WaitForEndOfFrame();
            foreach(int slot in new[]{2,PatrolRange.Berth(4)})
            {
                var ship=Range.Brigs[slot];
                string name="PG-Test-B"+ship.Code+"-CannonHoles";
                var cuts=Range.Timber(slot).Cuts;
                Verify(cuts.Count==0,"fresh planking "+name);
                float time=AuthorityFrame.Time;
                var pose=ship.At(time);
                Vector3 centre=default;
                for(int i=0;i<5;i++)
                {
                    var start=pose.position+pose.rotation*new Vector3(8,-.51f,(i-2)*1.18f-2.15f);
                    var end=start+pose.rotation*Vector3.left*5;
                    Verify(Range.Sweep(start,end,time,time,out var hit) && hit.Index==slot &&
                        hit.Kind==GunCycle.Impact.Wood && hit.Mark.Normal.x>.8f,"outer plank "+name+" "+i);
                    // Untimed drill shots keep the volley multiplier out of the comparison.
                    Range.Apply(hit,strength:HullDamage.DrillDamage);
                    Verify(cuts.Count==i+1 && cuts[i].Hits==1 && cuts[i].Open && !cuts[i].Critical,
                        "individual bore "+name+" "+i);
                    centre+=hit.Mark.Point;
                }
                centre/=5;
                // Both the recut meshes and fitted materials update in LateUpdate.
                yield return null;
                yield return new WaitForEndOfFrame();
                pose=Range.Brigs[slot].At(Sea.Time);
                var turn=Quaternion.Inverse(Sea.Rotation)*pose.rotation;
                var camera=eyes.transform;
                var save=new UnityEngine.Pose(camera.position,camera.rotation);
                float fov=eyes.fieldOfView;
                var offset=new Vector3(5.2f,.26f,0);
                camera.SetPositionAndRotation(Sea.ToDeck(pose.position)+turn*(centre+offset),
                    turn*Quaternion.LookRotation(-offset));
                eyes.fieldOfView=30;
                eyes.aspect=2560f/1080;
                view.Capture(name,2560,1080);
                eyes.ResetAspect();
                eyes.fieldOfView=fov;
                camera.SetPositionAndRotation(save.position,save.rotation);
                Debug.Log($"PG-Test five separate cannon holes on {ship.Code} at {centre:F2}");
            }
        }

        IEnumerator SplinterTest()
        {
            helmTest=true;
            bool clip=view && solo && HasFlag("-splinterClip");
            if(clip)
            {
                Time.captureFramerate=24;
                System.IO.Directory.CreateDirectory("Builds/Splinters");
            }
            if(view) GetComponent<GunView>().HideSightForCapture();
            int frame=0;
            float limit=Time.realtimeSinceStartup+100;
            bool jackal=false,brig=false;
            var end=view ? new WaitForEndOfFrame() : null;
            using var mix=clip && HasFlag("-soundCheck") ? new CannonPlaytest.Mix() : null;
            while(Time.realtimeSinceStartup<limit)
            {
                yield return end;
                mix?.Render();
                if(Watch.Poses[1].Recruit==0) continue;
                var a=Watch.Poses[0];
                var b=Watch.Poses[1];
                var hands=Range.Watch[0];
                var gunner=hands[2];
                var incoming=Enemy.Guns[0];
                var outgoing=Battery.Guns[0];
                var pose=Range.Brigs[0].At(Sea.Time);
                Vector3 Here(Vector3 p) => Sea.ToDeck(pose.position+pose.rotation*p);
                bool across=incoming.ImpactTime>0 && Sea.Time-incoming.ImpactTime>1.5f;
                var from=across ? Here(new Vector3(-1.24f,1.72f,-.39f)) : new Vector3(-.19f,1.5f,-5.55f);
                var at=across ? Here(new Vector3(1.58f,.94f,-2.03f)) : new Vector3(-.41f,1,-1.85f);
                if(clip) CrewPlaytest.Picture(view,$"Splinters/Frame{frame++:0000}",from,at);
                if(!jackal && incoming.Impact!=GunCycle.Impact.None && Sea.Time-incoming.ImpactTime>.2f)
                {
                    Debug.Log($"Jackal {incoming.Impact} at {Sea.ToDeck(incoming.Position)}, near {a.Feet} {a.Reaction.Cause}, far {b.Feet} {b.Reaction.Cause}");
                    if(view)
                    {
                        view.Capture("SplinterDeck");
                        CrewPlaytest.Picture(view,"SplinterJackal",from,at);
                        CrewPlaytest.Picture(view,"JackalCover",new Vector3(-.37f,1.18f,-3.56f),a.Feet+Vector3.up*.91f);
                    }
                    Verify(incoming.Impact==GunCycle.Impact.Wood && a.Reaction.Timber &&
                        a.Reaction.Cause==CrewReaction.Sound.Splinters && b.Reaction.Timber &&
                        b.Reaction.Cause==CrewReaction.Sound.SplinterFlinch,"close duck and outer flinch");
                    Verify(!gunner.Reaction.Timber && a.Health.HP==100 && b.Health.HP==100,"no distant response or injury");
                    jackal=true;
                }
                if(!brig && outgoing.Impact!=GunCycle.Impact.None && Sea.Time-outgoing.ImpactTime>.2f)
                {
                    Debug.Log($"British {outgoing.Impact} at {Quaternion.Inverse(pose.rotation)*(outgoing.Position-pose.position)}, gunner {gunner.Feet} {gunner.Reaction.Cause}");
                    if(view)
                    {
                        CrewPlaytest.Picture(view,"SplinterBritish",from,at);
                        CrewPlaytest.Picture(view,"BritishCover",Here(gunner.Feet+new Vector3(-1.55f,1.2f,.31f)),
                            Here(gunner.Feet+Vector3.up*.86f));
                    }
                    Verify(outgoing.Impact==GunCycle.Impact.Wood && gunner.Reaction.Timber &&
                        gunner.Reaction.Cause==CrewReaction.Sound.Splinters && gunner.Health.HP==100 &&
                        !hands[0].Reaction.Timber && !Range.Watch[1][2].Reaction.Timber,"only nearby British watch");
                    brig=true;
                }
                if(!brig || Sea.Time-outgoing.ImpactTime<1.66f) continue;
                Verify(jackal && !gunner.Reaction.Timber && !a.Reaction.Timber && !b.Reaction.Timber,"both watches recovered");
                if(clip) Time.captureFramerate=0;
                if(solo && view && !clip) yield return CompareCannonHoles();
                Debug.Log($"Splinter test passed, both hulls, near and far reactions, recovery. Frames {frame}");
                Application.Quit();
                yield break;
            }
            Verify(false,"splinter drill timeout");
        }
    }
}
