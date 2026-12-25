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
    }
}
