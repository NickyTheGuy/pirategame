using System.Collections;
using PirateGame.Gunnery;
using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        void CheckRiflemen()
        {
            for(int i=0;i<PatrolBrig.Count;i++)
            {
                int rifles=0,gunners=0;
                Verify(!Range.Brigs[i].Boarded,"boarding off on a normal voyage");
                foreach(var hand in Range.Watch[i])
                {
                    bool sentry=hand.Role==PatrolRange.WatchRole.Rifleman;
                    if(sentry) rifles++;
                    if(hand.Role==PatrolRange.WatchRole.Gunner) gunners++;
                    Verify(hand.Weapon==(sentry ? Item.Musket : Item.Flintlock) &&
                        (sentry ? hand.InHand(true)==Item.Musket : hand.InHand(true)!=Item.Musket) &&
                        hand.InHand(false)==(sentry ? Item.Musket : Item.Empty),"service musket loadout");
                    if(sentry) Verify(hand.Gun<0 && hand.Action!=TaskAtSea.Gun,"rifleman left the guns free");
                }
                Verify(rifles==(i<2 ? 1 : i<4 ? 3 : 7) && gunners==(i<2 ? 1 : i<4 ? 3 : 6) &&
                    Range.Watch[i].Length==2+rifles+gunners,"watch size "+i);
            }
            Debug.Log("Riflemen checked on all six ships, 1/3/7 with service muskets");
        }

        // Stage the actual deck rigs together for a costume and hand study.
        IEnumerator PatrolStudy()
        {
            var roles=new[]{PatrolRange.WatchRole.Gunner,PatrolRange.WatchRole.Captain,
                PatrolRange.WatchRole.Shipwright,PatrolRange.WatchRole.Rifleman};
            var models=new PirateModel[roles.Length];
            var start=new Vector3(.23f,0,-2.86f);
            var facing=Quaternion.Euler(0,115,0);
            void Shot(string name,Vector3 offset,Vector3 focus)
                => CrewPlaytest.Picture(view,name,start+facing*(focus+offset),start+facing*focus);
            for(int i=0;i<roles.Length;i++)
            {
                var m=models[i]=new PirateModel(PirateModel.British(roles[i]),transform,i+1);
                m.Root.SetPositionAndRotation(start+facing*new Vector3((1.5f-i)*.92f,0,0),facing);
                m.Pose(TaskAtSea.Ready,3.43f-i*.92f,.3f,weapon:i==3 ? Item.Musket : Item.Empty);
                Verify(m.CarryingProp==(i<3),"watch props");
            }
            var frame=new WaitForEndOfFrame();
            yield return frame;
            Shot("Patrol",new(0,.16f,2.26f),new(0,.907f,0));
            Shot("PatrolClose",new(.08f,.14f,2.18f),new(0,1.13f,0));
            Shot("Spyglass",new(.57f,.13f,.43f),new(.76f,.97f,.26f));
            for(int i=0;i<roles.Length;i++)
            {
                float x=(1.5f-i)*.92f;
                Shot(roles[i]+"Face",new(.212f,.083f,.686f),new(x,1.425f,.04f));
                Shot(roles[i]+"Dress",new(.331f,.16f,1.27f),new(x,1.2f,.04f));
                float y=i==2 ? 1.115f : i==3 ? 1.053f : .94f;
                Shot(roles[i]+"Hand",new(i==1 ? -.29f : .33f,.125f,.47f),new(x+.24f,y,.226f));
            }
            foreach(var m in models)
            {
                m.Pose(TaskAtSea.Ready,4,.3f,weapon:Item.Musket);
                Verify(!m.CarryingProp && m.MusketGap<.015f && m.TriggerWeight==0,
                        "watch props stowed, grips seated and index outside guard");
            }
            yield return frame;
            Shot("PatrolArmed",new(-.08f,.22f,2.28f),new(0,.96f,0));
            void Detail(int i,string shot,Vector3 at,Vector3 offset)
            {
                var stock=models[i].Musket;
                CrewPlaytest.Picture(view,roles[i]+shot,stock.TransformPoint(at+offset),stock.TransformPoint(at));
            }
            // Check the actual skinned vertices in weapon space. Correct wrist
            // transforms alone cannot catch a loose hand or a misplaced finger.
            var skin=new Mesh();
            bool contacts=true;
            void Contact(int i,bool aiming)
            {
                var m=models[i];
                var rig=m.Root.GetComponentInChildren<SkinnedMeshRenderer>();
                // localToWorldMatrix will apply the model's 0.93 scale once.
                rig.BakeMesh(skin,true);
                var toStock=m.Musket.worldToLocalMatrix*rig.transform.localToWorldMatrix;
                var vertices=skin.vertices;
                float Gap(float x,float y,float z)
                {
                    var goal=new Vector3(x,y,z);
                    float nearest=float.PositiveInfinity;
                    foreach(var v in vertices)
                        nearest=Mathf.Min(nearest,(toStock.MultiplyPoint3x4(v)*1000-goal).sqrMagnitude);
                    return Mathf.Sqrt(nearest);
                }
                float trigger=Gap(3,-34,89);
                float hand=aiming ? 350 : 292;
                // A hand can be seated while its wrist bends back on itself.
                // Compare the forearm to the line into the middle knuckle.
                float Bend(string side, Vector3 knuckle)
                {
                    var forearm=System.Array.Find(rig.bones,b=>b.name=="Fore"+side);
                    var wrist=System.Array.Find(rig.bones,b=>b.name=="Hand"+side);
                    return Vector3.Angle(wrist.position-forearm.position,
                        m.Musket.TransformPoint(knuckle*.001f)-wrist.position);
                }
                float rear=Bend("L",new(42,-24,7)),front=Bend("R",new(9,-22,hand+12));
                Debug.Log($"{roles[i]} aiming {aiming}, wrist angles {rear:F1} and {front:F1} degrees");
                if(!aiming) Verify(rear<50 && front<50,roles[i]+" carry wrist alignment");
                if(aiming && HasFlag("-saveAim"))
                {
                    // Save the posed surface in character space for comparison
                    // with the same drill on a previous build.
                    var toBody=m.Root.worldToLocalMatrix*rig.transform.localToWorldMatrix;
                    using var file=new System.IO.BinaryWriter(System.IO.File.Create("Builds/"+roles[i]+"Aim.bin"));
                    foreach(var vertex in vertices)
                    {
                        var p=toBody.MultiplyPoint3x4(vertex);
                        file.Write(p.x); file.Write(p.y); file.Write(p.z);
                    }
                }
                float thumb=Gap(-17,19,hand+49);
                float palm=Gap(0,2,hand+2);
                float finger=Gap(17,20,hand+12);
                Debug.Log($"{roles[i]} aiming {aiming}, nearest vertices in mm. Trigger {trigger:F1}, thumb {thumb:F1}, palm {palm:F1}, finger {finger:F1}");
                contacts&=(aiming ? trigger<5 : trigger>14) && thumb<6 && palm<6 && finger<6;
            }
            for(int i=0;i<roles.Length;i++)
            {
                Contact(i,false);
                Detail(i,"Carry",new(0,0,.075f),new(.272f,-.041f,.074f));
                Detail(i,"Cradle",new(0,-.008f,.283f),new(-.205f,-.145f,.126f));
                float x=(1.5f-i)*.92f;
                Shot(roles[i]+"Port",new(.21f,.06f,.73f),new(x,1.14f,.263f));
                Shot(roles[i]+"Side",new(-.56f,.095f,.57f),new(x,1.14f,.263f));
            }
            foreach(var m in models) m.Pose(TaskAtSea.Aim,4.3f,.3f,weapon:Item.Musket);
            yield return frame;
            for(int i=0;i<roles.Length;i++)
            {
                var m=models[i];
                Verify(m.MusketGap<.015f && m.TriggerWeight>99,"aiming grips "+roles[i]);
                Contact(i,true);
                Detail(i,"Lock",new(0,-.012f,.026f),new(.233f,-.052f,.078f));
                Detail(i,"Palm",new(0,0,.344f),new(-.196f,-.085f,.176f));
                Detail(i,"Pads",new(0,0,.344f),new(.195f,.054f,.125f));
                Detail(i,"Aim",new(0,-.04f,.114f),new(.54f,.073f,.323f));
            }
            for(int i=0;i<roles.Length;i++)
            {
                var m=models[i];
                m.Pose(TaskAtSea.Ready,4.6f,.3f,weapon:i==3 ? Item.Musket : Item.Empty);
                Verify(m.TriggerWeight==0 && m.CarryingProp==(i<3),"release after aim "+roles[i]);
                Destroy(m.Root.gameObject);
            }
            Destroy(skin);
            Verify(contacts,"skinned hands meet the musket in carry and aim");
        }

        // Sample the actual gunner between port arms and the shoulder.
        // At 24 fps the whole raise only lasts six frames.
        IEnumerator RaiseStudy()
        {
            const int rate=192;
            var stage=new GameObject("Gunner raise").transform;
            stage.SetPositionAndRotation(new Vector3(.23f,0,-2.86f),Quaternion.Euler(0,115,0));
            var gunner=new PirateModel(PirateModel.British(PatrolRange.WatchRole.Gunner),stage,1);
            var bones=gunner.Root.GetComponentInChildren<SkinnedMeshRenderer>().bones;
            Transform Bone(string name)=>System.Array.Find(bones,b=>b.name==name);
            var rear=Bone("ForeL");
            var wrist=Bone("HandL");
            // Bounds of the wood behind the grip on IssueFar, in metres.
            // Use a tapered forearm up to the heel of the hand. The hand
            // itself is supposed to touch the stock.
            var wood=new Bounds();
            wood.SetMinMax(new(-.028f,-.157f,-.332f),new(.028f,.008f,-.065f));
            var end=new WaitForEndOfFrame();
            float worst=0, closest=1;
            int previousRate=Time.captureFramerate;
            Time.captureFramerate=rate;
            for(int i=-16;i<=60;i++)
            {
                var pose=new WatchPose { Facing=i>0 ? 12 : 0, Action=i>0 ? TaskAtSea.Aim : TaskAtSea.Ready };
                gunner.Follow(pose,10+(i-1f)/rate,1f/rate,default,weapon:Item.Musket);
                yield return end;
                if(i<0) continue;
                worst=Mathf.Max(worst,gunner.MusketGap);
                var stock=gunner.Musket;
                var elbow=stock.InverseTransformPoint(rear.position);
                var hand=stock.InverseTransformPoint(wrist.position);
                for(int j=0;j<=16;j++)
                {
                    float t=j/20f;
                    var arm=Vector3.Lerp(elbow,hand,t);
                    float radius=Mathf.Lerp(.077f,.044f,Mathf.InverseLerp(.25f,.8f,t));
                    closest=Mathf.Min(closest,Mathf.Sqrt(wood.SqrDistance(arm))-radius);
                }
                void Shot(string angle,Vector3 eye,Vector3 focus)=>CrewPlaytest.Picture(view,
                    $"{angle}{i:D2}",stage.TransformPoint(eye),stage.TransformPoint(focus));
                Shot("Front",new(-.08f,1.31f,1.24f),new(0,1.17f,.21f));
                Shot("Left",new(-.94f,1.33f,.62f),new(0,1.19f,.22f));
                Shot("Right",new(.91f,1.38f,.64f),new(.12f,1.19f,.2f));
            }
            Time.captureFramerate=previousRate;
            Verify(gunner.TriggerWeight>99,"gunner reaches full aim");
            Destroy(stage.gameObject);
            Verify(worst<.015f,"gunner keeps both grips through raise");
            Verify(closest>0,"gunner forearm clears the butt through raise");
            Debug.Log($"Raise study passed, grip {worst*1000:F1} mm, estimated clearance {closest*1000:F1} mm");
        }

        // Ready and Aim can keep the last pose as the entire ship rolls.
        // Measure the rendered wrists in the current stock frame. The
        // support hand slides between the lock and its normal firing grip.
        static float ReadyMusketGap(PirateModel model)
        {
            var stock=model.Musket;
            if(!model.MusketDrawn || !model.Kit.Held) return float.PositiveInfinity;
            var support=model.Wardrobe.PalmAt(false);
            var at=HandShape.Support.wrist;
            at.z=Mathf.Clamp(stock.InverseTransformPoint(support).z,.145f,at.z);
            float foreEnd=Vector3.Distance(support,stock.TransformPoint(at));
            return Mathf.Max(model.TriggerGap,foreEnd);
        }

        IEnumerator RiflemanTest()
        {
            helmTest=true;
            var guns=GetComponent<GunView>();
            if(view) guns.HideSightForCapture();
            var frame=view ? new WaitForEndOfFrame() : null;
            yield return new WaitForSeconds(.8f);
            yield return frame;
            CheckRiflemen();
            if(view && solo && HasFlag("-raiseStudy")) yield return RaiseStudy();
            if(view && solo && HasFlag("-patrolStudy"))
            {
                yield return PatrolStudy();
                yield return frame;
            }
            float worst=0;
            void CheckHands(int ship)
            {
                if(!view) return;
                for(int i=0;i<Range.Watch[ship].Length;i++)
                {
                    var hand=Range.Watch[ship][i];
                    var model=guns.WatchModel(ship,i);
                    // A cannon knockdown stows the weapon while the sailor
                    // is alive. A brief stock stagger keeps it in hand.
                    bool ready=!hand.Health.Dead && (!hand.Health.Disabled || hand.Health.Staggered);
                    bool drawn=ready && hand.InHand(Range.Brigs[ship].Boarded)==Item.Musket;
                    Verify(model.MusketDrawn==drawn,$"weapon visibility {ship}/{i}");
                    if(drawn) worst=Mathf.Max(worst,ReadyMusketGap(model));
                }
            }
            void Photo(int ship,string name,Vector3 from,Vector3 to,float angle)
            {
                var pose=Range.Brigs[ship].At(Sea.Time);
                FleetPhoto(name,pose.position+pose.rotation*from,pose.position+pose.rotation*to,angle);
            }
            CheckHands(0);
            var post=Range.Watch[0][^1].Feet;
            Photo(0,"Rifleman",post+new Vector3(2.95f,1.54f,-.52f),post+Vector3.up*1.12f,47);
            Photo(0,"RiflemanGrip",post+new Vector3(1.5f,1.24f,-.72f),post+Vector3.up*1.18f,34);
            Photo(0,"RiflemanDeck",new(8,3.7f,-3),new(0,1,0),46);
            var brig=Range.Brigs[0].At(Sea.Time);
            FleetPhoto("RiflemanAbeam",Sea.ToWorld(new Vector3(-1.7f,EyeHeight,-3)),
                brig.position+brig.rotation*(post+Vector3.up),17);

            // Bring all three anchored watches inside the crew detail radius.
            sailing.Ship.Position=new Vector2(-60,0);
            yield return new WaitForSeconds(.4f);
            yield return frame;
            for(int i=0;i<6;i+=2) CheckHands(i);
            Photo(2,"RiflemenII",new(13,9,-3),new(0,0,-1),55);
            Photo(4,"RiflemenIII",new(16,13,-4),new(0,0,-1.5f),53);
            var hull=Range.Brigs[0].At(Sea.Time);
            var near=hull.position+hull.rotation*(post+Vector3.up*1.4f);
            Range.PassShot(near+hull.rotation*Vector3.right*4,near,Sea.Time,CrewReaction.Sound.Incoming);
            Verify(Range.Watch[0][^1].Reaction.Active,"rifleman reacted");
            yield return new WaitForSeconds(.18f);
            yield return frame;
            CheckHands(0);
            Photo(0,"RiflemanDuck",post+new Vector3(3,1.52f,-.72f),post+Vector3.up,48);
            // Only this drill sets the future boarding flag. Exercise both
            // transitions twice and leave neighbouring vessels alone.
            for(int tick=0;tick<4;tick++)
            {
                Range.Brigs[0].Boarded=tick%2==0;
                yield return new WaitForSeconds(.4f);
                yield return frame;
                CheckHands(0);
                CheckHands(2);
                if(tick==2) Photo(0,"BoardingCheck",new(8,3.7f,-3),new(0,1,0),46);
            }
            Range.Watch[0][^1].Health.CannonHit(Vector3.forward);
            yield return new WaitForSeconds(.3f);
            yield return frame;
            CheckHands(0);
            Range.Watch[0][^1].Health.Damage(10);
            yield return null;
            yield return frame;
            CheckHands(0);
            Range.Brigs[0].Boarded=true;
            CannonPlaytest.Flood(ref Range.Brigs[0],Sea.Time-PatrolBrig.ResetSeconds-1);
            sailing.Ship.Position=Vector2.zero;
            yield return new WaitForSeconds(.5f);
            yield return frame;
            Verify(Range.Brigs[0].Generation==1 && Range.Watch[0][^1].Health.HP==100,"fresh rifleman");
            CheckRiflemen();
            CheckHands(0);
            Debug.Log($"Worst musket grip gap {worst*1000:F1} mm");
            Verify(worst<.015f,"both hands on the stock");
            Debug.Log("Rifleman test passed");
            Application.Quit();
        }
    }
}
