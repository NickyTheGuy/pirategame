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
    readonly List<(SkinnedMeshRenderer render,int index,int side,int stop)> keys=new();
    readonly float[,] values=new float[2,7];
    void Awake(){
        bends=GetComponent<MasterBendDriver>();
        foreach(var r in GetComponentsInChildren<SkinnedMeshRenderer>(true)){
            var m=r.sharedMesh;int previous=keys.Count;
            for(int side=0;side<2;side++){
                string prefix=side==0?"FlexL":"FlexR";
                for(int i=1;i<stops.Length;i++){
                    int k=m.GetBlendShapeIndex(prefix+(int)stops[i]);
                    if(k>=0)keys.Add((r,k,side,i));
                }
            }
            if(keys.Count!=previous)GarmentCount++;
        }
    }
    void LateUpdate(){
        for(int side=0;side<2;side++){
            var j=bends.Joints[side*6];
            float angle=Quaternion.Angle(j.SourceBind,j.Source.localRotation);
            for(int i=1;i<stops.Length;i++){
                float t=Mathf.InverseLerp(stops[i-1],stops[i],angle);
                if(i+1<stops.Length)t=Mathf.Min(t,1f-Mathf.InverseLerp(stops[i],stops[i+1],angle));
                values[side,i]=t*100f;
            }
        }
        foreach(var k in keys){
            float weight=values[k.side,k.stop];
            if(Mathf.Abs(k.render.GetBlendShapeWeight(k.index)-weight)>.0001f)
                k.render.SetBlendShapeWeight(k.index,weight);
        }
        LastFrame=Time.frameCount;
    }
}

}
