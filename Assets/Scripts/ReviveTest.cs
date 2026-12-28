using System.Collections;
using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        readonly bool reviveTest=HasFlag("-reviveTest"), physicianTest=HasFlag("-physicianTest");
        bool testTreat;
        int rescueStage;
        int pours,slaps,shouts,physicianCalls;

        void StageRevive()
        {
            if(rescueStage==0)
            {
                Hands.Hire(Hands.Offers[0]);
                Watch.Sync(Hands,Battery,Hull);
                ref var patient=ref Watch.Poses[0];
                patient.Feet=new Vector3(.23f,0,-5.07f);
                patient.Facing=216;
                patient.Health.Damage(100);
                foreach(var pair in crew)
                {
                    var player=pair.Value;
                    player.Pose.Feet=new Vector3(pair.Key==1 ? -.68f : .8f,0,-4.76f);
                    for(int j=0;j<2;j++)
                        Verify(Inventory.Move(Chest,Chest.RumInHold(),player.Bag,FreePack,true),"withdraw two bottles");
                }
                if(!solo) SendRoster();
                rescueStage++;
            }
            if(solo || rescueStage!=1 || Watch.Poses[0].Health.Dead) return;
            Verify(Watch.Poses[0].Health.HP==50 && crew[1].Bag[1].Count+crew[2].Bag[1].Count==3,
                "only one rescuer pays");
            var casualty=crew[2];
            casualty.Pose.Feet=new Vector3(.23f,0,-5.07f);
            casualty.Pose.Yaw=216;
            casualty.Health.Damage(100);
            ReleaseSailor(2,casualty);
            rescueStage++;
        }

        IEnumerator PhysicianTrial()
        {
            var player=crew[LocalId];
            Hands.Hire(Hands.Offers[3]);
            Hands.Hire(Hands.Offers[0]);
            Watch.Sync(Hands,Battery,Hull);
            Verify(Hands.Find(Watch.Poses[0].Recruit).Specialty==Duty.Surgeon,"physician aboard");
            int slot=Chest.RumInHold();
            Verify(Chest[slot].Count==8,"ship starts with eight bottles");
            player.Health.Damage(100);
            yield return new WaitForSeconds(3);
            Verify(Inventory.Move(Chest,slot,player.Bag,FreePack),"withdraw the whole supply");
            yield return new WaitForSeconds(10);
            Verify(player.Health.Dead && Watch.Poses[0].Aid.Seconds==0 && Bag[FreePack].Count==8,
                "no automatic recovery or taking private rum");
            Verify(Inventory.Move(player.Bag,FreePack,Chest,slot),"return the supply");
            float until=Time.time+16;
            while(player.Health.Dead && Time.time<until) yield return null;
            Verify(player.Health.HP==50 && Chest[slot].Count==7,"physician saves solo player");
            Watch.Poses[1].Health.Damage(100);
            until=Time.time+16;
            while(Watch.Poses[1].Health.Dead && Time.time<until) yield return null;
            Verify(Watch.Poses[1].Health.HP==50 && Chest[slot].Count==6,"physician saves other hire");
            yield return new WaitForEndOfFrame();
            if(view) Verify(physicianCalls==1,"physician addresses only the player");
            player.Pose.Feet=new Vector3(-.24f,DeckLayout.Hold,-3.4f);
            player.Health.Damage(100);
            until=Time.time+24;
            while(player.Health.Dead && Time.time<until) yield return null;
            Verify(player.Health.HP==50 && Chest[slot].Count==5,
                "physician descends to hold "+Watch.Poses[0].Feet);
            yield return new WaitForEndOfFrame();
            Watch.Poses[0].Health.Damage(100);
            player.Health.Damage(100);
            yield return new WaitForSeconds(6);
            Verify(player.Health.Dead && Chest[slot].Count==5,"fallen physician cannot treat");
            if(view) Verify(pours>=3 && slaps==3 && shouts==0 && physicianCalls==2,
                "one physician line per successful player rescue");
            Debug.Log("Physician test passed");
            Application.Quit();
        }

        IEnumerator ReviveTrial()
        {
            int slapFrame=-1;
            if(view && (reviveTest || physicianTest))
                Reactions.OnPlay=(cue,distance)=>
                {
                    if(cue==SailorAudio.Cue.Pour) pours++;
                    else if(cue==SailorAudio.Cue.Slap)
                    {
                        slaps++;
                        slapFrame=Time.frameCount;
                    }
                    else if(cue==SailorAudio.Cue.UpFool) shouts++;
                    else if(cue==SailorAudio.Cue.GotYouCap) physicianCalls++;
                    else return;
                    Debug.Log($"Revive sound {cue} at {distance:F1} m, time {Time.time:F3}");
                };
            if(physicianTest) { yield return PhysicianTrial(); yield break; }
            if(solo) { rescueStage=0; StageRevive(); }
            float until=Time.realtimeSinceStartup+65;
            while(reviveTest && (Bag==null || Bag[FreePack].Count!=2 || Watch.Poses[0].Health.FallenFor<1.6f) &&
                Time.realtimeSinceStartup<until) yield return null;
            Verify(!reviveTest || Bag!=null && Bag[FreePack].Kind==Item.RumBottle,"pack rum");
            var direction=new Vector3(.23f,.25f,-3.92f)-LocalFeet-Vector3.up*EyeHeight;
            pitch=Quaternion.LookRotation(direction).eulerAngles.x;
            command.Yaw=Mathf.Repeat(Bearing(direction),360);
            if(!reviveTest) yield break;
            Verify(!FocusedRevive && !Bag.SpendRum(FreePack),"packed rum cannot revive");
            Verify(OpenInventory(false) && MoveItem(FreePack,1),"put on hotbar");
            while(waitingMove && Time.realtimeSinceStartup<until) yield return null;
            CloseInventory();
            Verify(!FocusedRevive && Bag[1].Kind==Item.RumBottle,"undrawn stack cannot revive");
            Equip(1);
            Verify(FocusedRevive,$"aim at downed hire {LocalFeet} {command.Yaw} {pitch} {InHand} {Watch.Poses[0].Feet} {Watch.Poses[0].Health.FallenFor}");
            if(solo)
            {
                var head=Watch.Poses[0].Feet;
                Verify(Patient(LocalId,head+Vector3.up*DeckLayout.Hold,command.Yaw,pitch)==0 &&
                    Patient(LocalId,LocalFeet+Vector3.left*4,command.Yaw,pitch)==0,"separate deck and reach");
                testTreat=true;
                // The first equip can stall a frame before the authority sees input.
                // Cancel during the actual stream, even on a cold graphics cache.
                while(crew[LocalId].Aid.Seconds<RumBottle.PourAt+.22f && Time.realtimeSinceStartup<until)
                    yield return null;
                yield return new WaitForEndOfFrame();
                Verify(Reviving && Watch.Poses[0].Health.Dead,"started");
                var stream=crew[LocalId].Sounds.stream;
                if(view) Verify(stream && pours==1 && slaps==0 && shouts==0,"pour before contact");
                pitch=-15;
                yield return new WaitForSeconds(.2f);
                Verify(!Reviving && Bag[1].Count==2,"looking away cancels");
                if(view) Verify(!stream.isPlaying && slaps==0 && shouts==0,"stop interrupted pour");
                pitch=Quaternion.LookRotation(direction).eulerAngles.x;
                yield return new WaitForSeconds(.3f);
                Verify(Reviving,"retry");
                testTreat=false;
                yield return new WaitForSeconds(.2f);
                Verify(!Reviving && Bag[1].Count==2,"release cancels");
                testTreat=true;
                yield return new WaitForSeconds(.3f);
                Verify(Reviving,"start before holster");
                Equip(1);
                testTreat=false;
                yield return new WaitForSeconds(.2f);
                Verify(!Reviving && !FocusedRevive && Bag[1].Count==2,"holster cancels");
                Equip(1);
            }
            bool film=view && solo && HasFlag("-filmRevive");
            // Capture every 20 ms simulation step, including cheek contact.
            if(film) Time.captureFramerate=50;
            int frame=0;
            yield return new WaitForSeconds(.65f);
            Transform wrist=null,roll=null,bottle=null;
            Transform slapHand=null,slapRoll=null;
            Quaternion hold=default,before=default;
            RumTarget mark=default;
            float slapBend=0,lastTime=0,lastX=0,speed=0,recoil=0;
            float miss=float.MaxValue,alignment=0,travel=0,rebound=0;
            float bend=0;
            if(view)
            {
                var body=firstPerson.Root.GetComponentInChildren<SkinnedMeshRenderer>();
                var bones=body.bones;
                wrist=System.Array.Find(bones,b=>b.name=="HandR");
                roll=System.Array.Find(bones,b=>b.name=="RollR");
                slapHand=System.Array.Find(bones,b=>b.name=="HandL");
                slapRoll=System.Array.Find(bones,b=>b.name=="RollL");
                bottle=firstPerson.Root.Find("Rum in hand");
                hold=Quaternion.Inverse(wrist.rotation)*bottle.rotation;
                Verify(body.GetBlendShapeWeight(body.sharedMesh.GetBlendShapeIndex("HandleR"))>70 &&
                    body.GetBlendShapeWeight(body.sharedMesh.GetBlendShapeIndex("BottleR"))==100,"fitted bottle grip");
                if(solo)
                {
                    InMenu=true;
                    yield return new WaitForEndOfFrame();
                    Verify(bottle.gameObject.activeInHierarchy,"bottle hand visible in pause exposure");
                    InMenu=false;
                    yield return new WaitForEndOfFrame();
                }
                view.Capture("InHand");
                GetComponent<PirateGame.Gunnery.GunView>().HideSightForCapture();
                var grip=firstPerson.ThrowHand;
                CrewPlaytest.Picture(view,"RumThumb",grip+eyes.transform.rotation*new Vector3(.10f,.04f,-.14f),grip);
                CrewPlaytest.Picture(view,"RumFingers",grip+eyes.transform.rotation*new Vector3(.14f,-.02f,.11f),grip);
            }
            testTreat=true;
            bool paid=false;
            float started=Time.time;
            float[] moments={.9f,2.54f,4.52f,PirateModel.SlapAt,PirateModel.SlapAt+.058f,4.9f,5.16f,5.66f};
            int shot=0;
            while(Time.time-started<6.3f && Time.realtimeSinceStartup<until)
            {
                yield return new WaitForEndOfFrame();
                // Time the observer's captures to the rescuer's server clock too.
                foreach(var sailor in crew.Values)
                    if(sailor.Aid.Seconds>0) started=Time.time-sailor.Aid.Seconds;
                float t=Time.time-started;
                if(view && Reviving)
                {
                    Verify(Vector3.Distance(roll.position,wrist.position)<.0001f,"cuff follows wrist");
                    Verify(Vector3.Distance(firstPerson.ThrowHand,bottle.position)<.0001f &&
                        Quaternion.Angle(wrist.rotation*hold,bottle.rotation)<.1f,"bottle follows hand");
                    bend=Mathf.Max(bend,Quaternion.Angle(roll.rotation,wrist.rotation));
                    Verify(Vector3.Distance(slapRoll.position,slapHand.position)<.0001f,"slapping cuff follows wrist");
                    float age=t-PirateModel.SlapAt;
                    if(film && age>=-.58f && age<=.2f)
                    {
                        var patient=displayHands.Body(0);
                        var palm=firstPerson.SlapPalm;
                        float x=eyes.transform.InverseTransformPoint(palm).x;
                        slapBend=Mathf.Max(slapBend,Quaternion.Angle(slapRoll.rotation,slapHand.rotation));
                        if(age<0)
                        {
                            before=patient.Throat.rotation;
                            mark=patient.AimRum(LocalFeet);
                        }
                        else
                        {
                            float offset=x-eyes.transform.InverseTransformPoint(mark.Cheek).x;
                            if(age<.05f && miss==float.MaxValue)
                            {
                                miss=Vector3.Distance(palm,mark.Cheek);
                                alignment=Vector3.Dot(firstPerson.CastingAngle*Vector3.right,mark.Normal);
                                Verify(slapFrame==Time.frameCount,"slap starts on the frame the palm meets the cheek");
                                Debug.Log($"Revive contact frame {frame} at {t:F3} seconds");
                            }
                            if(age<.1f)
                            {
                                recoil=Mathf.Max(recoil,Quaternion.Angle(before,patient.Throat.rotation));
                                travel=Mathf.Max(travel,-offset);
                            }
                            else rebound=Mathf.Max(rebound,offset);
                        }
                        if(age>-.12f && age<.05f && t>lastTime)
                            speed=Mathf.Max(speed,(lastX-x)/(t-lastTime));
                        lastTime=t;
                        lastX=x;
                    }
                }
                if(solo && t<4.95f) Verify(Watch.Poses[0].Health.Dead && Bag[1].Count==2,"five seconds required");
                if(film && shot>=2 && shot<=4 && t>=moments[shot])
                {
                    var frameOfHand=firstPerson.CastingAngle;
                    var centre=slapHand.position+frameOfHand*new Vector3(-.007f,-.082f,.013f);
                    var eye=eyes.transform.position;
                    CrewPlaytest.Picture(view,"Close"+shot,Vector3.MoveTowards(centre,eye,.196f),centre);
                    CrewPlaytest.Picture(view,"Back"+shot,centre+frameOfHand*new Vector3(.194f,.014f,.002f),centre);
                }
                if(view && shot<moments.Length && t>=moments[shot]) view.Capture("Revive"+shot++);
                if(film) view.Capture("Rum"+(frame++).ToString("D3"));
                if(Bag[1].Count==1) paid=true;
                if(!solo && !Watch.Poses[0].Health.Dead) break;
            }
            testTreat=false;
            if(film)
            {
                Time.captureFramerate=0;
                Debug.Log($"Slap wrist bend {slapBend:F1} degrees, palm speed {speed:F2} m/s, cheek offset {miss:F3} m, alignment {alignment:F2}, travel {travel:F3} m, rebound {rebound:F3} m, recoil {recoil:F1} degrees");
                Verify(miss<.015f && alignment>.95f,"palm lands flat against side of cheek");
                // Starting on the right frame is only useful if the recording
                // itself has no appreciable delay before the smack.
                var slap=Resources.Load<AudioClip>("ReviveAudio/Slap");
                var samples=new float[slap.samples*slap.channels];
                Verify(slap.GetData(samples,0),"read slap waveform");
                int peak=0;
                for(int i=1;i<samples.Length;i++)
                    if(Mathf.Abs(samples[i])>Mathf.Abs(samples[peak])) peak=i;
                float attack=peak/(float)(slap.frequency*slap.channels);
                Verify(Mathf.Abs(samples[peak])>0 && attack<.003f,$"slap peak at {attack*1000:F2} ms");
                Verify(speed>3.5f && travel>.015f && travel<.05f && rebound>.08f && recoil>34,
                    "quick cheek slap, short follow-through and snap back");
            }
            if(view && bend>0) Debug.Log($"Rum grip peak wrist bend {bend:F1} degrees");
            Verify(Watch.Poses[0].Health.HP==50 && (!solo || paid && Bag[1].Count==1),"hire returns on one bottle");
            if(solo)
            {
                // Repeat against a forward fall and spend the last bottle.
                Watch.Poses[0].Feet=new Vector3(.23f,0,-5.07f);
                Watch.Poses[0].Facing=324;
                Watch.Poses[0].Health.Damage(100,Quaternion.Euler(0,324,0)*Vector3.forward);
                yield return new WaitForSeconds(1.65f);
                testTreat=true;
                yield return new WaitForSeconds(2.6f);
                if(view) view.Capture("TurnedOver");
                yield return new WaitForSeconds(2.8f);
                Verify(Watch.Poses[0].Health.HP==50 && Equipped==-1 && Bag[1].Empty &&
                    !Reviving && !FocusedRevive,"last bottle, no repeat on a living hand");
                testTreat=false;
                if(view)
                {
                    Verify(!bottle.gameObject.activeSelf,"release after last bottle");
                    var sources=eyes.GetComponentsInChildren<AudioSource>();
                    Verify(System.Array.Exists(sources,s=>s.clip && s.clip.name.StartsWith("UpFool",System.StringComparison.Ordinal) && s.isPlaying),
                        "captain finishes the line after the last bottle disappears");
                }
            }
            else
            {
                while(!crew[2].Health.Dead && Time.realtimeSinceStartup<until) yield return null;
                Verify(crew[2].Health.Dead,"second player down");
                testTreat=LocalId==1;
                while(crew[2].Health.Dead && Time.realtimeSinceStartup<until) yield return null;
                Verify(crew[2].Health.HP==50 && crew[2].Pose.Feet.z< -5,"human revived in place");
                yield return new WaitForSeconds(.3f);
            }
            if(view) Verify(pours==(solo ? 3 : 2) && slaps==2 && shouts==2 && physicianCalls==0,
                $"two player revivals, heard {pours} pours, {slaps} slaps and {shouts} shouts");
            Debug.Log("Revive test passed");
            Application.Quit();
        }
    }
}
