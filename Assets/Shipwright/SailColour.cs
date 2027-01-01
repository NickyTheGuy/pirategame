using System;
using System.Collections.Generic;
using UnityEngine;

namespace PirateGame.Shipwright
{
    internal sealed partial class FleetRig
    {
        // Retain a small sample of each sail before its texture leaves CPU
        // memory. The shot is in deck metres, including the current hoist.
        // A painted crest or stripe can have a different value on its other side.
        readonly struct Thread
        {
            internal readonly Vector3 Rest;
            internal readonly Color32 Colour;
            internal Thread(Vector3 point,Color32 colour) => (Rest,Colour)=(point,colour);
        }

        List<(SailReef reef,int group,Vector3 min,Vector3 max,Thread[] points)> swatches;
        internal bool HasSailSamples=>swatches?.Count>0;
        Color mainDye=Color.white,foreDye=Color.white;

        // The fixed naval canvas has no hoist rows in the rig file.
        // Its layer number identifies the contiguous sail panels. Each
        // authored panel contains thousands of points on a regular weave.
        void NavalSails(byte[] data,int vertices)
        {
            for(int i=0;i<vertices;i+=31)
            {
                int layer=data[24+20*i+15];
                if(layer<64)continue;
                int first=i;
                while(first>0 && data[24+20*(first-1)+15]==layer)first--;
                while(i<vertices && data[24+20*i+15]==layer)i++;
                SampleSail(data,first,i-first,default,layer>=128 ? 1 : 0);
            }
        }

        void SampleSail(byte[] data,int start,int count,SailReef reef,int group)
        {
            // Same packed header, vertex stride, repeating UVs and sRGB
            // layers as ShipMesh and the two Woodwork shaders.
            int width=BitConverter.ToInt32(data,12);
            int pixels=24+20*BitConverter.ToInt32(data,0)
                +4*(BitConverter.ToInt32(data,4)+BitConverter.ToInt32(data,8));
            int Texel(int offset)
            {
                float u=Mathf.HalfToFloat(BitConverter.ToUInt16(data,offset));
                return Mathf.FloorToInt((u-Mathf.Floor(u))*width);
            }
            // Preserve the narrow tonal hems, crests and stripes on
            // the player's sails. Naval panels have a uniform flax weave.
            var row=new Thread[fleet=='P' ? count : (count+16)/17];
            var min=Vector3.positiveInfinity;
            var max=Vector3.negativeInfinity;
            for(int i=0;i<row.Length;i++)
            {
                int index=row.Length==count ? i : (int)(((2L*i+1)*count)/(2*row.Length));
                int v=24+20*(start+index);
                var at=new Vector3(BitConverter.ToSingle(data,v),BitConverter.ToSingle(data,v+4),
                    BitConverter.ToSingle(data,v+8));
                var c=new Color32(data[v+12],data[v+13],data[v+14],255);
                int layer=(data[v+15]&63)-1;
                if(layer>=0)
                {
                    int j=pixels+4*((layer*width+Texel(v+18))*width+Texel(v+16));
                    c.r=(byte)((c.r*data[j]+127)/255);
                    c.g=(byte)((c.g*data[j+1]+127)/255);
                    c.b=(byte)((c.b*data[j+2]+127)/255);
                }
                row[i]=new Thread(at,c);
                min=Vector3.Min(min,at);
                max=Vector3.Max(max,at);
            }
            (swatches??=new()).Add((reef,group,min,max,row));
        }

        internal Color SailColour(Vector3 hit)
        {
            float best=float.PositiveInfinity;
            Color ink=Color.white,dye=Color.white;
            if(swatches==null) return fleet=='P' ? ShipFittings.PirateCanvas.linear : ink;
            for(int i=0;i<swatches.Count;i++)
            {
                var panel=swatches[i];
                var tint=panel.group==0 ? mainDye : foreDye;
                if(tint.a<=0)continue;
                float amount=fleet=='P' ? panel.reef.Scale(Hoist) : 1;
                // A rotated bundle can cross the original bounds. The inverse
                // gather is linear, so shrink the rest-space lower bound by
                // the smallest of the three scales before rejecting a panel.
                var at=hit;
                if(amount<1)
                {
                    var local=panel.reef.ToLocal.MultiplyPoint3x4(hit);
                    local.x/=Mathf.Lerp(panel.reef.Width,1,amount);
                    local.y/=amount;
                    local.z/=amount;
                    at=panel.reef.Rest(local);
                }
                var nearest=Vector3.Min(panel.max,Vector3.Max(panel.min,at));
                if((nearest-at).sqrMagnitude*amount*amount>=best)continue;
                foreach(var thread in panel.points)
                {
                    var p=amount<1 ? panel.reef.Gather(thread.Rest,amount) : thread.Rest;
                    float d=(p-hit).sqrMagnitude;
                    if(d>=best)continue;
                    best=d;
                    ink=thread.Colour;
                    dye=tint;
                }
            }
            float grain=ink.linear.grayscale;
            return fleet=='P' ? dye.linear*(.67f+.92f*grain) : Color.white*Mathf.Lerp(.72f,1,grain);
        }
    }
}
