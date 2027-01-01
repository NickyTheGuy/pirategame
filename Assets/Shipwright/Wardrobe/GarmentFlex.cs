namespace PG.CrewBases1710 {
using System.Collections.Generic;
using UnityEngine;

/// Add pre-skinned cloth displacements after the animator and the 02U bend driver.
/// Angles are measured from bind on each side, independent of clip name/time.
[DefaultExecutionOrder(10100)]
[RequireComponent(typeof(MasterBendDriver))]
public sealed class GarmentFlex : MonoBehaviour {
    static readonly float[] stops={5,26,48,66,85,95,106};
    public int LastFrame {get;private set;}=-1;
    public int GarmentCount {get;private set;}
    MasterBendDriver bends;
    readonly SashFold fold=new();
    SkinnedMeshRenderer slops;
    int seat;
    TrouserFold.Compression[] calves;
    readonly GarmentLift[] lift=new GarmentLift[2];
    // This driver owns the FlexL / FlexR channels. Group them by bend
    // angle so unchanged stops need no renderer calls.
    readonly List<int[]> channels=new();
    readonly List<SkinnedMeshRenderer> garments=new();
    readonly List<int> worn=new();
    readonly List<Mesh> lastMesh=new();
    bool dirty=true;
    readonly float[,] values=new float[2,7];
    readonly Quaternion[] previous=new Quaternion[2];
    SkinnedMeshRenderer kit;
    int[] kitChannels;
    internal void SetKit(SkinnedMeshRenderer joined){
        kit=joined;
        kitChannels=Channels(joined.sharedMesh);
        dirty=true;
    }
    static int[] Channels(Mesh m){
        int[] map=null;
        for(int side=0;side<2;side++){
            string prefix=side==0?"FlexL":"FlexR";
            for(int i=1;i<stops.Length;i++){
                int k=m.GetBlendShapeIndex(prefix+(int)stops[i]);
                if(k<0)continue;
                // Zero denotes an absent channel, including on one-sided items.
                (map??=new int[2*stops.Length])[side*stops.Length+i]=k+1;
            }
        }
        return map;
    }
    void Awake(){
        bends=GetComponent<MasterBendDriver>();
        foreach(var r in GetComponentsInChildren<SkinnedMeshRenderer>(true)){
            if(r.name=="Striped-Slops"){
                seat=r.sharedMesh.GetBlendShapeIndex(TrouserFold.Open);
                if(seat>=0){
                    slops=r;
                    calves=TrouserFold.Calves(r,seat);
                }
            }
            var map=Channels(r.sharedMesh);
            if(map==null)continue;
            channels.Add(map);
            garments.Add(r);
            lastMesh.Add(null);
            GarmentCount++;
        }
    }
    void OnEnable()=>OutfitChanged();
    internal void OutfitChanged()=>dirty=true;
    // The first pose may be set while Unity is already running LateUpdate.
    internal void DressNow(){
        bends.Apply();
        Apply();
    }
    int deferred=-1;
    internal void OutsideView(bool hidden){
        // A manual camera can reveal a sailor after the two normal callbacks.
        // Always bring the helpers up to date before sampling the cloth.
        if(!bends)bends=GetComponent<MasterBendDriver>();
        bends.OutsideView(hidden);
        if(!hidden && deferred==Time.frameCount)Apply();
    }
    void LateUpdate(){
        if(bends.Hidden){deferred=Time.frameCount;return;}
        Apply();
    }
    void Apply(){
        deferred=-1;
        // Keep the catalogue for a future outfit, but only animate worn pieces.
        // Reapply every channel on equip, including zeroes from a previous pose.
        bool refresh=dirty;
        if(dirty){
            worn.Clear();
            for(int i=0;i<garments.Count;i++)
                if(garments[i].enabled)worn.Add(i);
            fold.Dress(GetComponent<CrewWardrobe>(),garments,kit);
            dirty=false;
        }
        LastFrame=Time.frameCount;
        if(worn.Count==0 && !(slops && slops.enabled))return;
        foreach(int i in worn){
            var current=garments[i].sharedMesh;
            if(current==lastMesh[i])continue;
            lastMesh[i]=current;
            refresh=true;
        }
        for(int side=0;side<2;side++){
            var rotation=bends.Hip(side);
            if(!refresh && rotation.Equals(previous[side]))continue;
            previous[side]=rotation;
            float angle=lift[side].Angle(bends,side,rotation);
            // Only the two endpoints of the current interval can contribute.
            // Still visit every old channel to release it on a large step.
            int upper=1;
            while(upper<stops.Length-1 && angle>stops[upper])upper++;
            for(int i=1;i<stops.Length;i++){
                float weight=0;
                if(i==upper || i==upper-1){
                    float t=Mathf.InverseLerp(stops[i-1],stops[i],angle);
                    if(i+1<stops.Length)t=Mathf.Min(t,1f-Mathf.InverseLerp(stops[i],stops[i+1],angle));
                    weight=t*100f;
                }
                if(!refresh && values[side,i]==weight)continue;
                values[side,i]=weight;
                if(kit && kit.enabled && kitChannels!=null){
                    int index=kitChannels[side*stops.Length+i]-1;
                    if(index>=0 && Mathf.Abs(kit.GetBlendShapeWeight(index)-weight)>.0001f)
                        kit.SetBlendShapeWeight(index,weight);
                }
                foreach(int item in worn){
                    int index=channels[item][side*stops.Length+i]-1;
                    var render=garments[item];
                    if(index>=0 && Mathf.Abs(render.GetBlendShapeWeight(index)-weight)>.0001f)
                        render.SetBlendShapeWeight(index,weight);
                }
            }
        }
        fold.Pose(lift[0],lift[1],values);
        TrouserFold.Pose(slops,seat,lift[0],lift[1],calves);
    }
}

}
