using System.Collections;
using PirateGame.Gunnery;
using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        // -solo -wardrobeStudy -handStudy. Exercise the same rig repeatedly
        // so a stuck grip, cropped cuff or tool left after a job is visible.
        IEnumerator HandStudy()
        {
            yield return new WaitForSeconds(.75f);
            GetComponent<GunView>().HideSightForCapture();
            var end=new WaitForEndOfFrame();
            var stage=new GameObject("Hand study").transform;
            stage.SetPositionAndRotation(new(.23f,0,-2.86f),Quaternion.Euler(0,115,0));
            var box=new GameObject("Load").transform;
            var crate=Instantiate(Resources.Load<GameObject>("Cargo/NavalStores"),box,false);
            var chest=Instantiate(Resources.Load<GameObject>("Cargo/TreasureChest"),box,false);
            box.gameObject.SetActive(false);
            var skin=new Mesh();
            int samples=0;
            bool film=HasFlag("-filmHands");
            const int fps=60;
            for(int role=0;role<PirateModel.RigCount;role++)
            {
                // This pass exercises the original skin used for camera
                // sleeves. A dressed model retires this renderer and its
                // Roll bones as soon as the replacement has been bound.
                var model=new PirateModel(role,stage,role+1,armsOnly:true);
                var body=model.Root.GetComponentInChildren<SkinnedMeshRenderer>();
                var mesh=body.sharedMesh;
                var bones=body.bones;
                Transform Joint(string name)=>System.Array.Find(bones,b=>b.name==name);
                var hands=new[]{Joint("HandL"),Joint("HandR")};
                var rolls=new[]{Joint("RollL"),Joint("RollR")};
                var last=new Quaternion[2];
                var home=new Vector3(.23f,0,0);
                model.Root.localPosition=home;
                void Shot(string label,Vector3 aim,Vector3 offset)
                    => CrewPlaytest.Picture(view,label,aim+stage.rotation*offset,aim,960);
                model.Pose(TaskAtSea.Ready,2,.5f);
                yield return end;
                Shot($"Rest{role}",model.CastingHand,new(.26f,.10f,.26f));
                foreach(var task in new[]{TaskAtSea.Walk,TaskAtSea.Repair,TaskAtSea.Bail,TaskAtSea.Cast,TaskAtSea.Haul,
                    TaskAtSea.Plank,TaskAtSea.Charge,TaskAtSea.Slash,TaskAtSea.Backcut,TaskAtSea.Chop,
                    TaskAtSea.Fence,TaskAtSea.Dodge,TaskAtSea.Circle,TaskAtSea.Guard,TaskAtSea.Block,TaskAtSea.GuardStep,TaskAtSea.Cheer,
                    TaskAtSea.Rush,TaskAtSea.Thrust,TaskAtSea.LowThrust,TaskAtSea.ButtStrike,TaskAtSea.Recoil,TaskAtSea.Kneel,TaskAtSea.Rise,
                    TaskAtSea.Aim,TaskAtSea.Gun,TaskAtSea.Stunned,TaskAtSea.Ready})
                {
                    bool rifle=Stabbing(task) || (Blocking(task) && role is >=4 and <=7) || task is TaskAtSea.Recoil or TaskAtSea.Aim or
                        TaskAtSea.Rush or TaskAtSea.Kneel or TaskAtSea.Rise;
                    if(rifle && role is not (>=4 and <=7)) continue;
                    int length=Mathf.RoundToInt(fps*(task switch {
                        TaskAtSea.Cast=>Boarding.CastSeconds,TaskAtSea.Plank=>Boarding.PlankSeconds,
                        TaskAtSea.Aim=>MusketReload,TaskAtSea.Gun=>GunCycle.Reload,
                        TaskAtSea.Thrust=>1.6f,_=>1.35f }));
                    float peak=0,step=0;
                    int where=0,when=0;
                    if(task==TaskAtSea.Aim || task==TaskAtSea.Kneel)
                        model.Pose(TaskAtSea.Aim,1.99f,.5f,weapon:Item.Musket);
                    if(task==TaskAtSea.Gun) model.Pose(TaskAtSea.Ready,1.99f,.5f);
                    for(int k=0;k<=length;k++)
                    {
                        float age=k/(float)fps;
                        if(task==TaskAtSea.Gun)
                        {
                            int station=role%4;
                            var pivot=GunBattery.Pivot(station);
                            var state=new GunBattery.State { Remaining=GunCycle.Reload-age };
                            var load=new GunLoading(pivot,state,GunCycle.Reload,GunBattery.Reach);
                            var post=new Vector3(pivot.x-1.48f*GunBattery.Side(station),0,pivot.z);
                            model.Follow(new WatchPose { Action=task,Feet=post },age,1f/fps,load,k==0);
                            if(load.Time>=GunLoading.Lift && load.Time<=GunLoading.SetDown)
                                Verify(model.HandsAt(100),"hold through both tamps");
                            if(k==length) model.Root.SetLocalPositionAndRotation(home,Quaternion.identity);
                        }
                        else model.Pose(task,2+age,1f/fps,weapon:rifle ? Item.Musket : Item.Empty,
                            actionStart:2,firedAt:task==TaskAtSea.Aim ? 2 : 0);
                        for(int i=0;i<2;i++)
                        {
                            var hand=hands[i];
                            Verify((hand.position-rolls[i].position).sqrMagnitude<1e-8f,"wrist pivots coincide");
                            float angle=Quaternion.Angle(hand.rotation,rolls[i].rotation);
                            if(angle>peak) { peak=angle; where=k; }
                            if(k>0)
                            {
                                float change=Quaternion.Angle(last[i],hand.rotation);
                                if(change>step) { step=change; when=k; }
                            }
                            last[i]=hand.rotation;
                            samples++;
                        }
                        if(Cutting(task) || !rifle && Blocking(task) || task is TaskAtSea.Guard or TaskAtSea.Charge)
                            Verify(body.GetBlendShapeWeight(mesh.GetBlendShapeIndex("HandleR"))>75,"cutlass grip");
                        if(task==TaskAtSea.Ready) Verify(!model.MusketDrawn,"release after interruption");
                        bool selected=role==2 && !rifle || role==7 && rifle;
                        if(!selected || task==TaskAtSea.Gun || k%(film ? 2 : task==TaskAtSea.Aim ? 24 : 15)!=0) continue;
                        yield return end;
                        var focus=task switch {
                            TaskAtSea.Cast or TaskAtSea.Cheer=>model.CastingHand,
                            TaskAtSea.Aim=>hands[0].position,
                            TaskAtSea.Bail or TaskAtSea.Haul or TaskAtSea.Plank=>(model.ThrowHand+model.CastingHand)*.5f,
                            _=>model.ThrowHand };
                        var eye=task switch {
                            TaskAtSea.Aim=>new Vector3(.39f,.17f,.18f),
                            TaskAtSea.Bail=>new(-.32f,.38f,.93f),
                            TaskAtSea.Repair=>new(-.68f,.12f,.47f),
                            TaskAtSea.Slash=>new(-.57f,.28f,.91f),
                            TaskAtSea.Plank or TaskAtSea.Haul=>new(.42f,.45f,.48f),
                            TaskAtSea.Cast or TaskAtSea.Cheer=>new(.38f,.14f,.32f),
                            _=>new(-.42f,.15f,.32f) };
                        if(task==TaskAtSea.ButtStrike)
                            Shot($"ButtStrike{k:D3}",stage.TransformPoint(home+Vector3.up*1.12f),new(1.38f,.28f,2.32f));
                        else if(Blocking(task))
                        {
                            string name=rifle ? "Musket" : "Cutlass";
                            Shot($"{name}{task}{k:D3}",stage.TransformPoint(home+Vector3.up*.97f),new(1.38f,.28f,2.32f));
                        }
                        else Shot($"{task}{k:D3}",focus,eye);
                    }
                    Debug.Log($"Hand study {role} {task} bend {peak:F1} at {where}, step {step:F1} at {when}");
                    // Catch a change of roll direction at a half turn. These
                    // are regression limits for this fixed-rate rig study.
                    Verify(step<30,$"abrupt wrist rotation on {role} {task} frame {when}");
                    Verify(peak<90,$"folded wrist on {role} {task} frame {where}");
                }
                if(role is >=4 and <=7)
                {
                    // Close to minimum body spacing and open out again while
                    // guarding and thrusting. Both palms must follow the stock.
                    foreach(var move in new[]{TaskAtSea.Block,TaskAtSea.Thrust,TaskAtSea.LowThrust,TaskAtSea.ButtStrike})
                    {
                        float worst=0,bend=0,step=0;
                        int wrist=0,frame=0;
                        for(int k=0;k<=120;k++)
                        {
                            float gap=Mathf.Lerp(.64f,2.1f,.5f+.5f*Mathf.Cos(k*Mathf.PI/60));
                            model.Pose(move,2+k/60f,1f/60,weapon:Item.Musket,actionStart:2,bladeSpace:gap);
                            worst=Mathf.Max(worst,model.MusketGap);
                            for(int i=0;i<2;i++)
                            {
                                var rot=hands[i].rotation;
                                float angle=Quaternion.Angle(rot,rolls[i].rotation);
                                if(angle>bend) { bend=angle; wrist=i; frame=k; }
                                if(k>0) step=Mathf.Max(step,Quaternion.Angle(last[i],rot));
                                last[i]=rot;
                                samples++;
                            }
                        }
                        Debug.Log($"Close guard {role} {move} gap {worst:F4} bend {bend:F1} wrist {wrist} frame {frame} step {step:F1}");
                        Verify(worst<.015f && bend<90 && step<30,$"close bayonet grip {role} {move}");
                    }
                    model.Pose(TaskAtSea.LoadMusket,12+.24f*MusketReload,.25f,weapon:Item.Musket,firedAt:2,actionStart:12);
                    Verify(model.HasPacket,"boarding reload starts after retreat");
                    model.Pose(TaskAtSea.Rush,12+.25f*MusketReload,1f/fps,weapon:Item.Musket,firedAt:2);
                    Verify(!model.HasPacket && model.MusketDrawn,"drop cartridge when pressed");
                    model.Pose(TaskAtSea.Aim,2+.24f*MusketReload,.25f,weapon:Item.Musket,firedAt:2);
                    Verify(model.HasPacket,"cartridge in hand");
                    model.Pose(TaskAtSea.Stunned,2+.25f*MusketReload,1f/fps);
                    Verify(!model.HasPacket && !model.MusketDrawn,"release on interrupted reload");
                    model.Pose(TaskAtSea.Ready,5,.5f);
                }
                foreach(var cause in new[]{CrewReaction.Sound.Splinters,CrewReaction.Sound.Cannon})
                {
                    var alert=new CrewReaction { Cause=cause,Bearing=25 };
                    for(alert.Remaining=alert.Duration;alert.Active;alert.Step(1f/fps))
                    {
                        model.Pose(TaskAtSea.Ready,2+alert.Duration-alert.Remaining,1f/fps,alert);
                        Verify(!model.CarryingProp,"put down prop to shield head");
                        if(role==2 && Mathf.Abs(alert.Duration-alert.Remaining-.2f)<.005f)
                        {
                            yield return end;
                            Shot($"Protect{cause}",model.Throat.position,new(.41f,.23f,.8f));
                        }
                    }
                }
                foreach(bool small in new[]{false,true})
                {
                    box.gameObject.SetActive(true);
                    crate.SetActive(!small);
                    chest.SetActive(small);
                    model.LiftCargo(box,small);
                    var height=small ? .078f : .269f;
                    var width=small ? .255f : .402f;
                    float Gap(Vector3 grip,float x)=>Vector3.Distance(grip,box.TransformPoint(x,height,0));
                    float gap=Mathf.Max(Gap(model.CastingHand,-width),Gap(model.ThrowHand,width));
                    Debug.Log($"Cargo grip {role} small {small} {gap*1000:F1} mm");
                    Verify(gap<.005f,"cargo handles in both hands");
                    if(role==2 || role==PirateModel.Player)
                    {
                        yield return end;
                        Shot($"Cargo{role}_{small}",model.CastingHand,new(.39f,.16f,.16f));
                    }
                    box.gameObject.SetActive(false);
                    model.Pose(TaskAtSea.Ready,2,.2f);
                    Verify(body.GetBlendShapeWeight(mesh.GetBlendShapeIndex("HandleL"))==0 &&
                        body.GetBlendShapeWeight(mesh.GetBlendShapeIndex("HandleR"))==0,"release cargo");
                }
                body.BakeMesh(skin,true);
                Verify(skin.bounds.size.sqrMagnitude<32,"finite hand study mesh");
                Destroy(model.Root.gameObject);
            }
            Destroy(stage.gameObject);
            Destroy(box.gameObject);
            Destroy(skin);
            Debug.Log($"Hand study passed, {samples} wrist samples");
            Application.Quit();
        }
    }
}
