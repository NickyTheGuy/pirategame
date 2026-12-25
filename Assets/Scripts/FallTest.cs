using System.Collections;
using PirateGame.Gunnery;
using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        // Opt-in only. Inspect the skinned vertices, including the long coats,
        // in both fall directions. Gameplay never reads back a mesh.
        void StudyContact()
        {
            var mesh=new Mesh();
            var verts=new System.Collections.Generic.List<Vector3>();
            for(int r=0;r<PirateModel.RigCount;r++)
            {
                var m=new PirateModel(r,transform);
                var b=m.Root.GetComponentInChildren<SkinnedMeshRenderer>();
                var weights=b.sharedMesh.boneWeights;
                var bones=b.bones;
                Vector3 feet=new Vector3(-.76f,0,-2.45f);
                foreach(int sign in new[] {-1,1})
                {
                    m.Follow(new WatchPose { Feet=feet,Facing=90 },0,.1f,default,true);
                    CharacterHealth h=default;
                    h.Damage(100,Vector3.right*sign);
                    float min=10;
                    string worst="";
                    float[] lows=new float[bones.Length];
                    for(int f=0;f<=48;f++)
                    {
                        m.Fall(h,feet,90,null,-1);
                        b.BakeMesh(mesh);
                        mesh.GetVertices(verts);
                        var toWorld=b.transform.localToWorldMatrix;
                        System.Array.Fill(lows,10f);
                        for(int i=0;i<verts.Count;i++)
                        {
                            float d=toWorld.MultiplyPoint3x4(verts[i]).y;
                            int k=weights[i].boneIndex0;
                            if(d<min) { min=d; worst=bones[k].name+" @"+f; }
                            lows[k]=Mathf.Min(lows[k],d);
                        }
                        h.Step(1/30f);
                    }
                    int chest=System.Array.FindIndex(bones,bone=>bone.name=="Chest");
                    var log=$"Contact {r} {sign} min={min:F3} {worst} resting chest={lows[chest]:F3}";
                    Debug.Log(log);
                    Verify(m.Settled && min>-.08f && Mathf.Abs(lows[chest])<.065f,log);
                    // A late observer must reach the same resting pose in one frame.
                    var head=System.Array.Find(bones,bone=>bone.name=="Neck");
                    var settled=head.position;
                    m.Stand();
                    h.Step(10);
                    m.Fall(h,feet,90,null,-1);
                    Verify(m.Settled && (head.position-settled).sqrMagnitude<.00001f,"late observer");
                    m.Stand();
                }
                Destroy(m.Root.gameObject);
            }
            Destroy(mesh);
        }

        IEnumerator FallTest()
        {
            helmTest=true;
            float limit=Time.realtimeSinceStartup+45;
            while((Bag==null || !crew.ContainsKey(LocalId)) && Time.realtimeSinceStartup<limit) yield return null;
            Verify(Bag!=null && crew.ContainsKey(LocalId),"joined the fall drill");
            var me=crew[LocalId];
            var practice=Range.Practice;
            var feet=practice[0].Feet;
            me.Pose.Feet=feet-Vector3.forward*2.22f;
            Equip(3);
            command.Yaw=0;
            pitch=10;
            yield return new WaitForSeconds(.7f);
            Time.captureFramerate=30;
            bool film=HasFlag("-allFrames");
            bool side=HasFlag("-sideView");
            for(int frame=0;frame<210;frame++)
            {
                if(frame==25)
                {
                    RequestFirearm(FirearmAction.Fire);
                    Verify(practice[0].Health.HP==50 && practice[0].Reaction.Cause==CrewReaction.Sound.Wounded,
                        "first hit triggers a flinch");
                }
                if(frame==85)
                {
                    Verify(!practice[0].Reaction.Active && !practice[0].Health.Disabled,"recovered from pistol wound");
                    Equip(4);
                }
                if(frame==105)
                {
                    RequestFirearm(FirearmAction.Fire);
                    Verify(practice[0].Health.Dead && me.Shots==2,"finishing hit");
                }
                if(frame>106)
                {
                    float turn=Mathf.SmoothStep(0,1,(frame-108)/34f);
                    float approach=Mathf.SmoothStep(0,1,(frame-137)/58f);
                    me.Pose.Feet=feet+new Vector3(1.1f*approach,0,-2.22f+1.84f*approach);
                    command.Yaw=6*turn-32*approach;
                    pitch=10+19*turn+23*approach;
                }
                if(view) yield return new WaitForEndOfFrame();
                else yield return null;
                if(view && frame==43 && HasFlag("-riflemanDrill"))
                    Verify(practiceModel.Wounded && practiceModel.MusketGap<.015f,"wounded rifleman kept both grips");
                if(view && (film || frame%3==0))
                {
                    view.Capture("Fall"+frame.ToString("D3"));
                    if(side)
                    {
                        var cam=eyes.transform;
                        var pose=new UnityEngine.Pose(cam.position,cam.rotation);
                        var grip=cam.Find("Firearm grip");
                        bool drawn=grip && grip.gameObject.activeSelf;
                        if(drawn) grip.gameObject.SetActive(false);
                        float follow=Mathf.SmoothStep(0,1,(frame-109)/30f);
                        cam.position=feet+new Vector3(2.42f,1.24f,-.8f);
                        cam.LookAt(feet+new Vector3(.14f*follow,.8f-.4f*follow,.38f*follow));
                        view.Capture("Side"+frame.ToString("D3"));
                        cam.SetPositionAndRotation(pose.position,pose.rotation);
                        if(drawn) grip.gameObject.SetActive(true);
                    }
                }
            }
            Time.captureFramerate=0;
            Verify(!Blocked(LocalId,feet,feet) && practice[0].Health.Dead,"fallen body is passable");
            if(view) Verify(practiceModel.Settled && practiceModel.Root.gameObject.activeInHierarchy &&
                practiceModel.Wounded && !practiceModel.MusketDrawn,
                "body and wound persisted");
            StepPractice(CharacterHealth.RespawnSeconds);
            Verify(practice[0].Health.HP==100 && (!view || (!practiceModel.Settled && !practiceModel.Wounded)),
                "new sailor is upright and unmarked");
            if(view && HasFlag("-riflemanDrill")) Verify(practiceModel.MusketDrawn,"replacement rifleman armed");
            if(view && HasFlag("-poseStudy")) StudyContact();
            Debug.Log("Fall test passed");
            Application.Quit();
        }
    }
}
