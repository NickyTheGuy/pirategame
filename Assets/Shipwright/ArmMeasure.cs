using System;
using System.Collections.Generic;
using UnityEngine;

namespace PirateGame.Shipwright
{
    internal sealed partial class JackalRig
    {
        // Only for individual film checks, after the final pose. This deliberately
        // measures the rendered mesh, including the actor's scale and body shape.
        internal float RightElbowMm() => ArmRingMm("RightUpperArm","RightLowerArm");
        internal float RightWristMm() => ArmRingMm("RightLowerArm","RightHand");

        float ArmRingMm(string from,string to)
        {
            var body=clothes.Surface;
            var mesh=body.sharedMesh;
            if(!mesh || !mesh.isReadable) return -1;
            var bones=body.bones;
            int a=Array.FindIndex(bones,t=>t && t.name==from);
            int b=Array.FindIndex(bones,t=>t && t.name==to);
            if(a<0 || b<0) return -1;
            var bind=mesh.bindposes;
            var center=bind[b].inverse.MultiplyPoint3x4(Vector3.zero);
            var shaft=center-bind[a].inverse.MultiplyPoint3x4(Vector3.zero);
            float length2=shaft.sqrMagnitude;
            var native=mesh.vertices;
            var ring=new List<int>(20);
            for(int i=0;i<native.Length;i++)
            {
                var dp=native[i]-center;
                if(dp.sqrMagnitude>.12f*length2 || Mathf.Abs(Vector3.Dot(dp,shaft))>.012f*length2) continue;
                bool seam=false;
                foreach(int j in ring)
                    if((native[j]-native[i]).sqrMagnitude<1e-7f*length2) { seam=true; break; }
                if(!seam) ring.Add(i);
            }
            if(ring.Count!=20) return -1;

            var output=new Mesh();
            try
            {
                body.BakeMesh(output,false);
                var baked=output.vertices;
                var mean=Vector3.zero;
                foreach(int i in ring) mean+=baked[i];
                mean/=ring.Count;
                double xx=0,yy=0,zz=0,xy=0,xz=0,yz=0;
                foreach(int i in ring)
                {
                    var v=body.transform.TransformVector(baked[i]-mean)*1000;
                    xx+=v.x*v.x; yy+=v.y*v.y; zz+=v.z*v.z;
                    xy+=v.x*v.y; xz+=v.x*v.z; yz+=v.y*v.z;
                }
                // The middle singular value measures the short in-plane axis of
                // the 20-point ring irrespective of its bend or camera direction.
                double q=(xx+yy+zz)/3;
                xx-=q; yy-=q; zz-=q;
                double p=Math.Sqrt((xx*xx+yy*yy+zz*zz+2*(xy*xy+xz*xz+yz*yz))/6);
                if(p<1e-9) return 0;
                double r=(xx*yy*zz+2*xy*yz*xz-xx*yz*yz-yy*xz*xz-zz*xy*xy)/(2*p*p*p);
                double angle=Math.Acos(Math.Max(-1,Math.Min(1,r)))/3;
                double mid=q+2*p*Math.Cos(angle-2*Math.PI/3);
                return (float)Math.Sqrt(8*Math.Max(0,mid)/ring.Count);
            }
            finally { Destroy(output); }
        }
    }
}
