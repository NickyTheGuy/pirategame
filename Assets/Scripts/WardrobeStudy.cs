using System.Collections;
using PirateGame.Gunnery;
using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        // Three trios on the same patch of deck. Use the character's normal
        // stride, player weapon, work and boarding solvers for every take.
        IEnumerator WardrobeStudy()
        {
            helmTest=true;
            if(HasFlag("-handStudy"))
            {
                yield return HandStudy();
                yield break;
            }
            if(HasFlag("-hairStudy") || HasFlag("-tailorStudy"))
            {
                yield return HairStudy();
                yield break;
            }
            const int fps=24, frames=9*fps;
            bool film=HasFlag("-filmWardrobe");
            Time.captureFramerate=fps;
            yield return new WaitForSeconds(.8f);
            GetComponent<GunView>().HideSightForCapture();
            var end=new WaitForEndOfFrame();
            var stage=new GameObject("Wardrobe study").transform;
            stage.SetPositionAndRotation(new Vector3(.23f,0,-2.86f),Quaternion.Euler(0,115,0));
            var crew=new[]{0,PirateModel.Player,1, 2,3,6, 4,5,7};
            var actor=view.MakeSailor(2,stage.position);
            var gun=new FirearmView(eyes,actor,transform);
            var cast=new PirateModel[3];
            var mesh=new Mesh();
            int count=0;
            for(int scene=0;scene<3;scene++)
            {
                for(int i=0;i<3;i++)
                {
                    int role=crew[3*scene+i];
                    cast[i]=role==PirateModel.Player ? actor.Rig : new PirateModel(role,stage,i+1);
                }
                for(int frame=-8;frame<frames;frame++)
                {
                    float t=(float)frame/fps;
                    float walk=Mathf.Clamp(t,0,2.6f),z=(walk-2.6f)*.87f;
                    float action=t-3;
                    for(int i=0;i<3;i++)
                    {
                        int role=crew[scene*3+i];
                        var feet=new Vector3((1-i)*1.14f,0,z);
                        var model=cast[i];
                        bool moving=t<2.6f;
                        if(role==PirateModel.Player)
                        {
                            float yaw=29*Mathf.SmoothStep(0,1,action+.55f);
                            actor.Show(stage.TransformPoint(feet),stage.eulerAngles.y+yaw,default,1);
                            if(action>=0)
                            {
                                float reload=ReloadTime(Item.Flintlock);
                                gun.Draw(Item.Flintlock,action>.68f && action<.68f+reload,
                                    Mathf.Clamp(.68f+reload-action,0,reload),0,3*Mathf.Sin(action*3),Sea,false);
                            }
                            continue;
                        }
                        var pose=new WatchPose { Feet=feet, Action=moving ? TaskAtSea.Walk : TaskAtSea.Ready };
                        var weapon=role==7 ? Item.Musket : Item.Empty;
                        float age=action-.19f*i;
                        if(age>=0)
                        {
                            pose.Facing=role switch {0=>-18,2=>-21,6=>27,5=>-16,7=>-35,_=>12};
                            if(role==0 || role==6) pose.Action=TaskAtSea.Bail;
                            if(role==2) pose.Action=TaskAtSea.Repair;
                            if(role==1 || role==3)
                            {
                                float duck=age-(role==1 ? .8f : 1.45f);
                                if(duck>=0 && duck<1.24f) pose.Reaction=new CrewReaction {
                                    Cause=CrewReaction.Sound.Splinters,Bearing=42,Remaining=1.24f-duck };
                                if(role==1 && age>3.1f) pose.Action=TaskAtSea.Cheer;
                            }
                            if(role>=4 && role!=6)
                            {
                                weapon=Item.Musket;
                                pose.Action=TaskAtSea.Aim;
                                if(role==4 && age>1.2f && age<3.2f)
                                {
                                    pose.Action=TaskAtSea.Thrust;
                                    pose.ActionStart=11.2f;
                                }
                                if(role!=4 && age>=1.1f && age<4.5f)
                                {
                                    bool rise=age>=3.8f;
                                    pose.Action=rise ? TaskAtSea.Rise : TaskAtSea.Kneel;
                                    pose.ActionStart=rise ? 13.8f : 11.1f;
                                }
                            }
                        }
                        model.Follow(pose,10+age,1f/fps,default,frame==-8,weapon:weapon);
                    }
                    yield return end;
                    if(frame<0) continue;
                    bool sample=frame%24==12 || frame==106 || frame==128;
                    if(!film && !sample) continue;
                    float pan=.23f*Mathf.Sin(t*.74f);
                    var focus=new Vector3(0,.925f,z+.04f);
                    var eye=focus+new Vector3(pan,.23f,film ? 2.43f : 2.29f);
                    CrewPlaytest.Picture(view,film ? $"Take{count:D4}" : $"Study{scene}_{frame:D3}",
                        stage.TransformPoint(eye),stage.TransformPoint(focus),film ? 1920 : 1280);
                    count++;
                    if(!sample) continue;
                    for(int i=0;i<cast.Length;i++)
                    {
                        var renderer=cast[i].Root.GetComponentInChildren<SkinnedMeshRenderer>();
                        renderer.BakeMesh(mesh,true);
                        Verify(mesh.bounds.size.sqrMagnitude<32 && mesh.bounds.size.y>.6f,"finite crew silhouette");
                    }
                }
                if(scene==0)
                {
                    gun.Dispose();
                    Destroy(actor.Root.gameObject);
                }
                foreach(var m in cast) Destroy(m.Root.gameObject);
            }
            Destroy(mesh);
            Destroy(stage.gameObject);
            Time.captureFramerate=0;
            Debug.Log($"Wardrobe study passed, nine rigs, {count} frames");
            Application.Quit();
        }

        // -solo -wardrobeStudy -hairStudy. The opt-in film records a close
        // view of a turn, stop and recovery at the same cadence as the cast.
        IEnumerator HairStudy()
        {
            const int fps=30;
            Time.captureFramerate=fps;
            yield return new WaitForSeconds(.8f);
            GetComponent<GunView>().HideSightForCapture();
            var end=new WaitForEndOfFrame();
            var stage=new GameObject("Hair study").transform;
            stage.SetPositionAndRotation(new Vector3(.23f,0,-2.86f),Quaternion.Euler(0,122,0));
            for(int role=0;role<PirateModel.RigCount;role++)
                yield return HairTake(stage,end,role,fps);
            Destroy(stage.gameObject);
            Time.captureFramerate=0;
            Debug.Log(HasFlag("-tailorStudy") ? "Outfit study passed for both crews" : "Hair study passed for both crews");
            Application.Quit();
        }

        IEnumerator HairTake(Transform stage,WaitForEndOfFrame end,int role,int fps)
        {
            var model=new PirateModel(role,stage,1);
            var motion=model.Root.GetComponent<CrewMotion>();
            var renderer=model.Root.GetComponentInChildren<SkinnedMeshRenderer>();
            var bones=renderer.bones;
            bool outfit=HasFlag("-tailorStudy");
            if(outfit)
            {
                var mesh=renderer.sharedMesh;
                Verify(mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Color),"baked clothing contacts");
                Verify(renderer.sharedMaterial.shader.name=="PirateGame/CrewWear","crew shader active");
                long triangles=0;
                for(int i=0;i<mesh.subMeshCount;i++) triangles+=mesh.GetIndexCount(i)/3;
                Debug.Log($"{model.Root.name} outfit {mesh.vertexCount} vertices, {triangles} triangles, {mesh.subMeshCount} materials, {bones.Length} joints");
            }
            Transform Find(string name)=>System.Array.Find(bones,b=>b.name==name);
            var lockTip=Find("LockL");
            var beard=Find("Beard");
            var head=Find("Neck");
            Verify(motion && lockTip && head,"hair joints present");
            var trim=new[]{Find("Brim"),Find("Drape"),Find("Gear")};
            if(outfit) Verify(trim[1] || trim[2],"fabric or accessory joint present");
            var bind=new Quaternion[trim.Length];
            var peak=new float[trim.Length];
            for(int i=0;i<trim.Length;i++) if(trim[i]) bind[i]=trim[i].localRotation;
            var home=lockTip.localRotation;
            var chin=beard ? beard.localRotation : Quaternion.identity;
            float swing=0,whiskers=0;
            bool film=HasFlag(outfit ? "-filmTailor" : "-filmHair");
            for(int frame=-12;frame<4*fps;frame++)
            {
                float t=(float)frame/fps;
                float walk=Mathf.Clamp(t,0,1.35f);
                var pose=new WatchPose {
                    Feet=new Vector3(0,0,(walk-1.35f)*1.3f),
                    Facing=t<.92f ? -7 : t<2.1f ? 44 : t<2.98f ? -26 : -7,
                    Action=t<1.35f ? TaskAtSea.Walk : TaskAtSea.Ready };
                model.Follow(pose,10+t,1f/fps,default,frame==-12);
                var at=head.position+Vector3.up*(outfit ? -.15f : .096f);
                var eye=at+stage.rotation*(outfit ? new Vector3(.285f,.1f,1.235f) : new Vector3(.165f,.04f,.532f));
                eyes.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(at-eye));
                yield return end;
                swing=Mathf.Max(swing,Quaternion.Angle(home,lockTip.localRotation));
                if(beard) whiskers=Mathf.Max(whiskers,Quaternion.Angle(chin,beard.localRotation));
                if(outfit)
                    for(int i=0;i<trim.Length;i++)
                        if(trim[i]) peak[i]=Mathf.Max(peak[i],Quaternion.Angle(bind[i],trim[i].localRotation));
                if(frame>=0 && (film || frame%15==0))
                    CrewPlaytest.Picture(view,outfit ? $"Outfit{role}_{frame:D3}" : $"Hair{role}_{frame:D3}",eye,at,outfit ? 1280 : 960);
            }
            Debug.Log($"{model.Root.name} peak swing {swing:F2} degrees, beard {whiskers:F2}");
            Verify(swing>.35f && swing<14.1f && (!beard || whiskers>.12f && whiskers<7.1f),"bounded follow through");
            motion.Step(1f/fps,head.position+Vector3.right*50);
            Verify(Quaternion.Angle(home,lockTip.localRotation)<.1f,"distant hair rests");
            if(outfit)
                for(int i=0;i<trim.Length;i++)
                {
                    if(!trim[i]) continue;
                    Debug.Log($"{model.Root.name} {trim[i].name} swing {peak[i]:F2} degrees");
                    Verify(peak[i]>.08f && peak[i] <15,"outfit swing bounded");
                    Verify(Quaternion.Angle(bind[i],trim[i].localRotation)<.1f,"distant outfit rests");
                }
            var neutral=head.localRotation;
            foreach(int rate in new[]{30,60,120})
            {
                float step=1f/rate;
                motion.Step(step,head.position);
                head.localRotation=neutral*Quaternion.Euler(0,30,0);
                motion.Step(step,head.position);
                head.localRotation=neutral;
                for(int i=0;i<2*rate;i++) motion.Step(step,head.position);
                var still=lockTip.localRotation;
                for(int i=0;i<rate;i++) motion.Step(step,head.position);
                Verify(Quaternion.Angle(still,lockTip.localRotation)<.1f,"no drift when still");
                motion.Step(.25f,head.position);
                Verify(Quaternion.Angle(home,lockTip.localRotation)<.1f,"no lag after hitch");
            }
            const int count=10000;
            var focus=head.position;
            for(int i=0;i<100;i++) motion.Step(1f/60,focus);
            var watch=System.Diagnostics.Stopwatch.StartNew();
            long start=System.GC.GetAllocatedBytesForCurrentThread();
            for(int i=0;i<count;i++) motion.Step(1f/60,focus);
            long allocated=System.GC.GetAllocatedBytesForCurrentThread()-start;
            watch.Stop();
            Debug.Log($"{model.Root.name} {count} warm joint updates in {watch.Elapsed.TotalMilliseconds:F2} ms, {allocated} managed bytes");
            Destroy(model.Root.gameObject);
        }
    }
}
