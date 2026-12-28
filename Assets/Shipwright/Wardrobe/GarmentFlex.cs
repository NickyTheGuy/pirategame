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
    // This driver owns the FlexL / FlexR channels. Group them by bend
    // angle so unchanged stops need no renderer calls.
    readonly List<(SkinnedMeshRenderer render,int index)>[,] keys=new List<(SkinnedMeshRenderer,int)>[2,7];
    readonly List<SkinnedMeshRenderer> garments=new();
    readonly List<Mesh> lastMesh=new();
    readonly float[,] values=new float[2,7];
    void Awake(){
        bends=GetComponent<MasterBendDriver>();
        foreach(var r in GetComponentsInChildren<SkinnedMeshRenderer>(true)){
            var m=r.sharedMesh;bool flex=false;
            for(int side=0;side<2;side++){
                string prefix=side==0?"FlexL":"FlexR";
                for(int i=1;i<stops.Length;i++){
                    int k=m.GetBlendShapeIndex(prefix+(int)stops[i]);
                    if(k<0)continue;
                    (keys[side,i]??=new()).Add((r,k));
                    flex=true;
                }
            }
            if(!flex)continue;
            garments.Add(r);
            lastMesh.Add(null);
            GarmentCount++;
        }
    }
    void OnEnable(){
        for(int i=0;i<garments.Count;i++)lastMesh[i]=null;
    }
    void LateUpdate(){
        // Wardrobe changes and near/far mesh swaps can reset weights.
        bool refresh=false;
        for(int i=0;i<garments.Count;i++){
            var current=garments[i].sharedMesh;
            if(current==lastMesh[i])continue;
            lastMesh[i]=current;
            refresh=true;
        }
        for(int side=0;side<2;side++){
            var j=bends.Joints[side*6];
            float angle=Quaternion.Angle(j.SourceBind,j.Source.localRotation);
            for(int i=1;i<stops.Length;i++){
                float t=Mathf.InverseLerp(stops[i-1],stops[i],angle);
                if(i+1<stops.Length)t=Mathf.Min(t,1f-Mathf.InverseLerp(stops[i],stops[i+1],angle));
                float weight=t*100f;
                if(!refresh && values[side,i]==weight)continue;
                values[side,i]=weight;
                var group=keys[side,i];
                if(group==null)continue;
                foreach(var k in group)
                    if(Mathf.Abs(k.render.GetBlendShapeWeight(k.index)-weight)>.0001f)
                        k.render.SetBlendShapeWeight(k.index,weight);
            }
        }
        LastFrame=Time.frameCount;
    }
}

}
