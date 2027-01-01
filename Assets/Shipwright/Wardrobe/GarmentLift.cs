using UnityEngine;

namespace PG.CrewBases1710
{
    // The hip stops are forward folds. A turn about the thigh leaves the
    // knee in place, and a stride backwards should not hike up the front.
    internal struct GarmentLift
    {
        Vector3 knee, down, forward;
        internal float Tuck,Front,Down;

        internal float Angle(MasterBendDriver bends,int side,Quaternion rotation)
        {
            if(knee==Vector3.zero)
            {
                // On 02U, the offsets between joints are constant. Use the
                // saved bind rotation even if the first sample is crouched.
                var joints=bends.Joints;
                knee=joints[side*6+3].Source.localPosition.normalized;
                down=bends.HipBind(side)*knee;
                var across=joints[6].Source.localPosition-joints[0].Source.localPosition;
                forward=Vector3.Cross(down,across).normalized;
            }
            var leg=rotation*knee;
            float vertical=Mathf.Clamp(Vector3.Dot(down,leg),-1f,1f);
            float front=Vector3.Dot(forward,leg);
            float swing=Mathf.Acos(vertical)*Mathf.Rad2Deg;
            // A wide stance still gathers some fabric at the side seam.
            // Project the swing onto the front and 60% of the lateral axis.
            float plane=1f-vertical*vertical;
            float lateral=Mathf.Max(0f,plane-front*front);
            Front=front;
            Down=vertical;
            // Gather only on a deep open squat, never a turn in place.
            Tuck=Mathf.InverseLerp(.31f,.03f,front)*Mathf.InverseLerp(-.15f,-.45f,vertical);
            float lift=Mathf.Sqrt((Mathf.Max(0f,front)*Mathf.Max(0f,front)+.36f*lateral)/Mathf.Max(.0001f,plane));
            // Near inversion the direction is ill-defined. Ease into the
            // last fold before the leg passes the vertical in a fall.
            return Mathf.Lerp(swing*lift,106f,Mathf.InverseLerp(-.75f,-.97f,vertical));
        }

        // Bend the loose ribbons over a raised thigh instead of lifting
        // them as rigid boards. Preserve the attachment at the knot and
        // the spacing of the layers across a circular arc. Baked once per
        // stop, so slow playback, a seek and a held pose agree.
        static Vector3 Drape(Vector3 arm,float swing,out Quaternion rotation)
        {
            const float length=.00325f, start=.16f;
            float u=-arm.z/length;
            float free=Mathf.Max(0,u-start)*length;
            float lift=Mathf.Sin(swing*Mathf.Deg2Rad);
            float bend=38f*Mathf.Deg2Rad*lift*lift;
            float radius=(1-start)*length/bend;
            float phase=free/radius;
            float height=arm.y-.00032f*u*u; // slope of the unposed ribbon
            float peel=bend*Mathf.Lerp(.55f,.25f,Mathf.InverseLerp(42f,79f,swing));
            var curve=new Vector3(0,radius-(radius-height)*Mathf.Cos(phase),
                -(radius-height)*Mathf.Sin(phase));
            rotation=Quaternion.AngleAxis((phase-peel)*Mathf.Rad2Deg,Vector3.right);
            return arm+Quaternion.AngleAxis(-peel*Mathf.Rad2Deg,Vector3.right)*curve
                -new Vector3(0,height,-free);
        }

        static Vector3 CoatRoom(Vector3 p,bool leftSide)
        {
            float left=.32f+.36f*Mathf.InverseLerp(.0009f,-.0009f,p.x);
            float back=Mathf.InverseLerp(-.0001f,.0011f,p.y)*(leftSide ? left : 1f-left);
            float cap=.00014f+.00022f*Mathf.InverseLerp(.0107f,.01035f,p.z);
            float depth=Mathf.Clamp(.002055f-new Vector2(.69f*p.x,p.y).magnitude,.00012f,.00035f);
            return back*new Vector3(.05f*p.x,Mathf.Min(cap,depth),0);
        }

        // Only the immutable template is fitted, once per sash. The original
        // tie uses the half-thigh helper, while the knot moves with Hips.
        // Bind both to the waist and pivot the tails about the knot through
        // the same flex channels, including on joined outfits.
        internal static void Anchor(Mesh mesh,Mesh source,string partName)
        {
            if(partName is not ("Gold-Sash" or "Olive-Sash" or "Black-Sash") ||
               mesh.bindposeCount!=2 || source.GetBlendShapeIndex("FlexL26")<0)return;
            var weights=mesh.boneWeights;
            var pos=mesh.vertices;
            // Imported 02U coordinates in 100 m units, Z up, -Y forward.
            var knot=new Vector3(-.00152f,-.00192f,.00994f);
            float best=float.PositiveInfinity;
            int pin=-1;
            for(int i=0;i<pos.Length;i++)
            {
                var w=weights[i];
                if(w.weight0<.99999f)return;
                if(w.boneIndex0!=0)continue;
                float d=(pos[i]-knot).sqrMagnitude;
                if(d<best){pin=i;best=d;}
            }
            if(pin<0 || best>.0002f*.0002f)return;
            var normals=mesh.normals;
            var tangents=mesh.tangents;
            var dv=new Vector3[pos.Length];
            var dn=new Vector3[pos.Length];
            var dt=tangents.Length==pos.Length ? new Vector3[pos.Length] : null;
            mesh.ClearBlendShapes();
            for(int i=0;i<source.blendShapeCount;i++)
            {
                string channel=source.GetBlendShapeName(i);
                float swing=0;
                if(channel.StartsWith("FlexL") && int.TryParse(channel.Substring(5),out int degrees))
                    swing=Mathf.Clamp(degrees-6,0,90);
                // Deep flexion brings the back of the coat through the sash.
                // Leave the top edge under the baldric.
                bool rearGold=partName=="Gold-Sash" && channel is
                    ("FlexL85" or "FlexL95" or "FlexL106" or "FlexR85" or "FlexR95" or "FlexR106");
                var turn=Quaternion.AngleAxis(-swing,Vector3.right);
                for(int j=0;j<source.GetBlendShapeFrameCount(i);j++)
                {
                    source.GetBlendShapeFrameVertices(i,j,dv,dn,dt);
                    for(int v=0;v<pos.Length;v++)
                    {
                        if(weights[v].boneIndex0==0)
                        {
                            if(rearGold)dv[v]+=CoatRoom(pos[v],channel[4]=='L');
                            continue;
                        }
                        var arm=pos[v]-knot;
                        var curved=arm;
                        var facing=turn;
                        if(partName=="Olive-Sash" && swing>0)
                        {
                            curved=Drape(arm,swing,out var bend);
                            facing=turn*bend;
                        }
                        dv[v]=dv[pin]+(turn*curved-arm);
                        dn[v]=facing*normals[v]-normals[v];
                        if(dt!=null)
                        {
                            Vector3 tangent=tangents[v];
                            dt[v]=facing*tangent-tangent;
                        }
                    }
                    mesh.AddBlendShapeFrame(channel,source.GetBlendShapeFrameWeight(i,j),dv,dn,dt);
                }
            }
            SashFold.Add(mesh,partName,weights,pos,pin);
            for(int i=0;i<weights.Length;i++)weights[i].boneIndex0=0;
            mesh.boneWeights=weights;
        }
    }

    // The rolled linen shirt needs less clearance than the layered outfits.
    // Gather the back on wide stances and lower the knot over a raised thigh.
    // The extra channels travel with the sash into joined deck kits.
    internal sealed class SashFold
    {
        const string Fold="FlexLinenFold";
        SkinnedMeshRenderer sash;
        int first, joinedIndex;
        Transform wrist,hips;
        Matrix4x4 hipBind;
        SkinnedMeshRenderer joined;
        bool fitted;

        internal static void Add(Mesh mesh,string part,BoneWeight[] weights,Vector3[] pos,int pin)
        {
            if(part!="Olive-Sash")return;
            var delta=new Vector3[pos.Length];
            for(int i=0;i<pos.Length;i++)
            {
                var p=pos[i];
                float rear=Mathf.InverseLerp(-.00065f,.00060f,p.y);
                delta[i]=rear*new Vector3(-.24f*p.x,-.11f*p.y,-.00022f);
            }
            mesh.AddBlendShapeFrame(Fold,100f,delta,null,null);
            // The two front folds are reduced independently over the plain
            // shirt. Carry the knot adjustment into the attached tie.
            foreach(string side in new[]{"L","R"})
            {
                int end=mesh.GetBlendShapeIndex("Flex"+side+"85");
                mesh.GetBlendShapeFrameVertices(end,0,delta,null,null);
                float anchor=delta[pin].z;
                for(int i=0;i<pos.Length;i++)
                {
                    bool loose=weights[i].boneIndex0==1;
                    float drop=.26f*(loose ? anchor : delta[i].z);
                    if(loose && side=="L")
                    {
                        float u=Mathf.InverseLerp(.00994f,.00669f,pos[i].z);
                        drop+=.00028f*u*u;
                    }
                    delta[i]=new Vector3(0,0,-drop);
                }
                mesh.AddBlendShapeFrame(Fold+side,100f,delta,null,null);
            }
            // Lift the knot and both ribbons as a unit when both knees
            // rise. Feather the attachment into the wrapped band.
            var center=new Vector3(-.00152f,-.00163f,.01012f);
            for(int i=0;i<pos.Length;i++)
            {
                float u=weights[i].boneIndex0==1 ? 1f : Mathf.InverseLerp(.00185f,.00060f,(pos[i]-center).magnitude);
                delta[i]=new Vector3(.000225f,-.00045f,.000135f)*(u*u*(3-2*u));
            }
            mesh.AddBlendShapeFrame(Fold+"Clear",100f,delta,null,null);
            // Both thighs can rise above the belt in a fall. Return the
            // bottom of the wrap to the trousers without pulling the knot
            // or its tails back through the raised leg. The 02U olive wrap
            // ends at vertex 1759, followed by the knot and loose ends.
            System.Array.Clear(delta,0,delta.Length);
            if(pos.Length==3342 && pin>=1760 && pin<1900)
            {
                for(int i=0;i<1760;i++)
                {
                    if(weights[i].boneIndex0!=0)continue;
                    var p=pos[i];
                    float low=Mathf.InverseLerp(.01113f,.00983f,p.z);
                    float front=Mathf.InverseLerp(.00056f,-.00126f,p.y);
                    float side=Mathf.InverseLerp(0,-.001f,p.x);
                    delta[i]=low*front*new Vector3(-.13f*p.x,.00044f*low,-.00121f-.00038f*side);
                }
            }
            mesh.AddBlendShapeFrame(Fold+"Hem",100f,delta,null,null);

            // In a wide squat the hand can pass under the fringe. Turn the
            // free cloth back around the knot, borrowing its raised shape
            // between the two nearest thigh stops so the ends retain length.
            var high=new Vector3[pos.Length];
            var normal=mesh.normals;
            var nHigh=new Vector3[pos.Length];
            var nLow=new Vector3[pos.Length];
            mesh.GetBlendShapeFrameVertices(mesh.GetBlendShapeIndex("FlexL66"),0,delta,nLow,null);
            mesh.GetBlendShapeFrameVertices(mesh.GetBlendShapeIndex("FlexL85"),0,high,nHigh,null);
            var pivot=pos[pin]+.5f*(delta[pin]+high[pin]);
            // The foot rises at the same time. Guide the fringe inside the
            // ankle as it comes back instead of sweeping across the shin.
            var turn=Quaternion.AngleAxis(-36f,Vector3.up)*Quaternion.AngleAxis(30f,Vector3.right);
            for(int i=0;i<pos.Length;i++)
            {
                if(weights[i].boneIndex0==0){delta[i]=nLow[i]=Vector3.zero;continue;}
                var arm=pos[i]+.5f*(delta[i]+high[i])-pivot;
                var facing=normal[i]+.5f*(nLow[i]+nHigh[i]);
                delta[i]=turn*arm-arm;
                nLow[i]=turn*facing-facing;
            }
            mesh.AddBlendShapeFrame(Fold+"Return",100f,delta,nLow,null);
        }

        internal void Dress(CrewWardrobe wardrobe,System.Collections.Generic.List<SkinnedMeshRenderer> items,SkinnedMeshRenderer kit)
        {
            sash=null;
            if(!wardrobe)return;
            var worn=wardrobe.Worn;
            if(!worn.TryGetValue("Sash",out var tie) || tie!="Olive-Sash")return;
            foreach(var r in items)
            {
                if(!r.enabled || r.name!="Olive-Sash")continue;
                first=r.sharedMesh.GetBlendShapeIndex(Fold);
                if(first<0)return;
                sash=r;
                joined=kit && kit.enabled ? kit : null;
                joinedIndex=joined ? joined.sharedMesh.GetBlendShapeIndex(Fold) : -1;
                fitted=worn.TryGetValue("Shirt",out var shirt) && shirt=="Linen-Rolled" &&
                    worn.TryGetValue("Breeches",out var pants) && pants=="Striped-Slops" &&
                    !worn.ContainsKey("Waistcoat") && !worn.ContainsKey("Coat");
                wrist=fitted && wardrobe.Surface ? System.Array.Find(wardrobe.Surface.bones,b=>b && b.name=="LeftHand") : null;
                hips=r.bones[0];
                hipBind=r.sharedMesh.bindposes[0].inverse;
                break;
            }
        }

        internal void Pose(GarmentLift left,GarmentLift right,float[,] values)
        {
            if(!sash)return;
            // A single raised knee must not pinch the rear band. Both
            // thighs have to open for this fold to gather the cloth.
            float wide=Mathf.Min(left.Tuck,right.Tuck);
            Set(0,100f*wide*wide*(3-2*wide));
            for(int j=0;j<2;j++)
            {
                float front=j==0?left.Front:right.Front;
                float down=j==0?right.Down:left.Down;
                float high=Mathf.InverseLerp(.89f,.98f,front)*Mathf.InverseLerp(.62f,.93f,down);
                Set(j+1,high*high*(3-2*high)*(values[j,3]*.31f+values[j,4]+values[j,5]+values[j,6]));
            }
            float clear=Mathf.InverseLerp(.02f,-.30f,left.Down)*Mathf.InverseLerp(.80f,.33f,right.Down)
                *Mathf.InverseLerp(.15f,.50f,left.Front);
            // The left knee can reach the knot from outside during a deep
            // staggered squat, even with very little forward thigh swing.
            // Keep the tie clear until that leg has started to straighten.
            float highKnee=Mathf.InverseLerp(-.61f,-.74f,left.Down)*Mathf.InverseLerp(-.40f,-.055f,right.Down);
            clear=Mathf.Max(clear,highKnee);
            Set(3,100f*clear*clear*(3-2*clear));
            // Ease the overlap away when the knees separate to the sides
            // or come together in front of the waistband. Spread the fold over
            // the lift so a quick chest pickup cannot flip it in two frames.
            float hem=Mathf.InverseLerp(.18f,-.25f,Mathf.Max(left.Down,right.Down))
                *Mathf.InverseLerp(.19f,.64f,Mathf.Max(left.Front,right.Front))
                *Mathf.InverseLerp(.88f,.47f,Mathf.Min(left.Front,right.Front));
            // The wrap lifts from both sides in a crouch. Keep its lower
            // edge over the waistband even when the knees fan apart.
            // Combine the two fitted lifts so a single step stays free.
            float lift=BandLift(values,0)*BandLift(values,1);
            float overlap=Mathf.SmoothStep(0f,.62f,Mathf.InverseLerp(.05f,.625f,lift));
            Set(4,100f*Mathf.Lerp(overlap,1f,hem*hem*(3-2*hem)));
            // Return the fringe only while both thighs are raised apart
            // and the wrist is in front of the knot. Use bind coordinates
            // so the turn is independent of actor size, facing and seeking.
            float bend=0;
            if(wrist && hips)
            {
                float spread=Mathf.Min(Splay(left),Splay(right));
                var hand=hipBind.MultiplyPoint3x4(hips.InverseTransformPoint(wrist.position));
                bend=Fade(.28f,.55f,spread)*Fade(.42f,-.10f,Mathf.Max(left.Down,right.Down))
                    *Fade(-.00340f,-.00256f,hand.x)*Fade(.0111f,.01038f,hand.z)
                    *Fade(-.0018f,-.0036f,hand.y);
            }
            Set(5,100f*bend);
        }
        static float Splay(GarmentLift leg)=>1f-leg.Front*leg.Front-leg.Down*leg.Down;
        static float Fade(float a,float b,float v)=>Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(a,b,v));
        static float BandLift(float[,] values,int side)
        {
            // Channel weights are percentages at 26, 48, 66, 85, 95 and
            // 106 degrees. The wrap reaches full height at the fifth stop.
            return .01f*(.26f*values[side,1]+.52f*values[side,2]+.75f*values[side,3]+
                .95f*values[side,4]+values[side,5]+values[side,6]);
        }
        void Set(int channel,float value)
        {
            if(!fitted)value=0;
            if(Mathf.Abs(sash.GetBlendShapeWeight(first+channel)-value)>.001f)
                sash.SetBlendShapeWeight(first+channel,value);
            if(joined && joinedIndex>=0 && Mathf.Abs(joined.GetBlendShapeWeight(joinedIndex+channel)-value)>.001f)
                joined.SetBlendShapeWeight(joinedIndex+channel,value);
        }
    }
}