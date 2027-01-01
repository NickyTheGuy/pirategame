using System;
using UnityEngine;

namespace PirateGame.Shipwright
{
    // Deck metres. Keep the edge on the spar fixed and take in both the
    // depth and the belly. One rigid frame per sail also lets PhysX scale
    // the cooked shot mesh without recooking it or introducing shear.
    internal readonly struct SailReef
    {
        internal readonly Vector3 Anchor, Axis, Normal;
        internal readonly Vector3 Throat,Peak;
        internal readonly Quaternion Rotation;
        internal enum Seam { Head, Foot, Forestay, Lateen }
        internal readonly Seam Fixed;
        internal readonly float Span,Width;
        readonly float bundle, lead;

        SailReef(Vector3 a,Vector3 b,Vector3 loose,float order,Seam seam,float width=1,Vector3 throat=default)
        {
            Anchor=(a+b)*.5f;
            Width=width;
            Fixed=seam;
            Throat=throat;
            Peak=loose;
            Axis=(b-a).normalized;
            Rotation=Quaternion.FromToRotation(Vector3.right,Axis);
            var cross=Vector3.Cross(Axis,loose-a);
            Span=cross.magnitude;
            Normal=cross.normalized;
            // Keep a gathered roll of about a third of a metre, even on
            // the largest courses. The high, light sails come in first.
            bundle=Mathf.Clamp(.34f/Span,.019f,.105f);
            lead=order;
        }

        internal float Scale(float hoist)=>Mathf.Lerp(bundle,1,hoist+lead*hoist*(1-hoist));

        internal Vector3 Gather(Vector3 p,float amount)
        {
            var fixedEdge=Anchor+Axis*(Width*Vector3.Dot(p-Anchor,Axis));
            return Vector3.LerpUnclamped(fixedEdge,p,amount);
        }

        internal Vector3 Rest(Vector3 local)=>Anchor+Rotation*local;
        internal Matrix4x4 ToLocal=>Matrix4x4.TRS(Anchor,Rotation,Vector3.one).inverse;

        internal Transform Mount(string name,Transform parent)
        {
            var fold=new GameObject(name).transform;
            fold.SetPositionAndRotation(Anchor,Rotation);
            fold.SetParent(parent,true);
            return fold;
        }

        internal void Set(Transform fold,float hoist)
        {
            float h=Scale(hoist);
            // The imported sloop can have a reflected parent.
            var s=fold.localScale;
            fold.localScale=new Vector3(Mathf.Sign(s.x)*Mathf.Lerp(Width,1,h),Mathf.Sign(s.y)*h,Mathf.Sign(s.z)*h);
        }

        internal static SailReef Jackal(Gunnery.PatrolCanvas grid,int i) => i==0
            ? new SailReef(grid.Sample(0,0),grid.Sample(1,0),grid.Sample(1,1),.42f,Seam.Foot,throat:grid.Sample(0,1))
            : new SailReef(grid.Sample(1,0),grid.Sample(1,1),grid.Sample(0,0),-.22f,Seam.Forestay);

        // Both sides of the canvas have a UV lattice. Read just the four
        // corner pairs from the packed mesh, after the helm clearance edit.
        internal static SailReef Read(byte[] data,int start,int n)
        {
            System.Span<Vector3> corners=stackalloc Vector3[4];
            System.Span<int> seen=stackalloc int[4];
            corners.Clear();
            seen.Clear();
            for(int i=start;i<start+n;i++)
            {
                int p=24+i*20;
                int u=BitConverter.ToUInt16(data,p+16),v=BitConverter.ToUInt16(data,p+18);
                const int one=0x3c00; // half precision
                if((u!=0 && u!=one) || (v!=0 && v!=one))continue;
                int k=(u==one ? 1 : 0)+(v==one ? 2 : 0);
                corners[k]+=new Vector3(BitConverter.ToSingle(data,p),BitConverter.ToSingle(data,p+4),
                    BitConverter.ToSingle(data,p+8));
                seen[k]++;
            }
            for(int i=0;i<4;i++)
            {
                if(seen[i]==0)throw new InvalidOperationException("Missing sail corner");
                corners[i]/=seen[i];
            }
            var tack=corners[0]; var clew=corners[1];
            var throat=corners[2]; var peak=corners[3];
            if((peak-throat).sqrMagnitude<1)
            {
                if(tack.z>0 && clew.z>0) // jib on a forestay
                    return new SailReef(clew,peak,tack,-.16f,Seam.Forestay);
                if(clew.y-tack.y>2) // triangular topsail above a gaff
                    return new SailReef(tack,clew,throat,-.76f,Seam.Foot);
                return new SailReef(tack,throat,clew,.14f,Seam.Lateen); // lateen
            }
            // Drivers gather at their boom. The great settee hangs from
            // its much longer sloping yard, as do the transverse squares.
            if(peak.y-throat.y>1 && (clew-tack).sqrMagnitude>(peak-throat).sqrMagnitude)
                return new SailReef(tack,clew,peak,.48f,Seam.Foot,throat:throat);
            float order=Mathf.Lerp(.58f,-.83f,Mathf.InverseLerp(5,24,tack.y));
            // Draw the flared foot of a square inward along its yard.
            float width=Mathf.Min(1,Vector3.Distance(throat,peak)/Vector3.Distance(tack,clew));
            return new SailReef(throat,peak,clew,order,Seam.Head,width);
        }
    }

    // A damped response to normal wind pressure. Large panels take longer
    // to fill and lose pressure when struck. Only the small movement between
    // sewn edges is cosmetic. The haul itself follows the voyage snapshot.
    internal struct SailLoad
    {
        float pressure,velocity,last;
        bool ready;
        float lineHeight;
        LineRenderer[] halyards;

        // The fixed gaff supports a movable head. Three short lengths of
        // hemp pay out from the spar as the sail comes down onto the boom.
        internal void Lace(SailReef reef,Transform parent,Material hemp)
        {
            if(reef.Throat==Vector3.zero)return;
            halyards=new LineRenderer[3];
            for(int i=0;i<halyards.Length;i++)
            {
                var line=halyards[i]=new GameObject("Gaff halyard").AddComponent<LineRenderer>();
                line.transform.SetParent(parent,true);
                line.useWorldSpace=false;
                line.sharedMaterial=hemp;
                line.widthMultiplier=.036f;
                line.generateLightingData=true;
                line.textureMode=LineTextureMode.Tile;
                line.positionCount=5;
                line.enabled=false;
            }
        }

        void Haul(SailReef reef,float amount,bool visible)
        {
            for(int i=0;i<halyards.Length;i++)
            {
                var line=halyards[i];
                line.enabled=visible;
                if(!visible)continue;
                var end=Vector3.Lerp(reef.Throat,reef.Peak,.025f+.475f*i);
                var top=end+Vector3.up*.14f;
                var bottom=reef.Gather(end,amount);
                for(int j=0;j<5;j++)
                {
                    float t=j*.25f;
                    var fall=Vector3.down*(.05f*(1-amount)*4*t*(1-t));
                    line.SetPosition(j,Vector3.Lerp(top,bottom,t)+fall);
                }
            }
        }

        internal void Show(SailReef reef,Transform fold,Renderer intact,Renderer torn,
            MaterialPropertyBlock block,float time,Vector3 wind,float hoist,int hits,Quaternion deck)
        {
            reef.Set(fold,hoist);
            var load=Update(reef,wind,time,hoist,fold.gameObject.activeSelf ? hits : -1);
            var n=deck*reef.Normal;
            block.SetVector("_Belly",new Vector4(n.x,n.y,n.z,load.w));
            block.SetFloat("_Spread",reef.Scale(hoist));
            block.SetVector("_BaseColor",ShipFittings.PirateCanvas.linear);
            intact.SetPropertyBlock(block);
            torn.SetPropertyBlock(block);
        }

        internal Vector4 Update(SailReef reef,Vector3 wind,float time,float hoist,int hits)
        {
            if(halyards!=null)
            {
                float height=hits>=0 && hits<3 ? reef.Scale(hoist) : 0;
                if(lineHeight!=height) Haul(reef,height,height>0);
                lineHeight=height;
            }
            float speed=Vector3.Dot(wind,reef.Normal);
            float target=speed*Mathf.Abs(speed)/(100+speed*speed)*hoist*(1-.25f*hits);
            float dt=time-last;
            if(!ready || dt<0 || dt>.5f)
            {
                pressure=target;
                velocity=0;
                ready=true;
            }
            else if(dt>0)
            {
                float response=.22f+.021f*reef.Span;
                pressure=Mathf.SmoothDamp(pressure,target,ref velocity,response,Mathf.Infinity,dt);
            }
            last=time;
            var n=reef.Normal;
            return new Vector4(n.x,n.y,n.z,pressure);
        }
    }
}
