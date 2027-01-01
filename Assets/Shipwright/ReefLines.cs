using System;
using UnityEngine;

namespace PirateGame.Shipwright
{
    internal sealed partial class FleetRig
    {
        Vector4[] linePull;

        // The baker appends running lines to each panel's edging. Their
        // sail ends travel with the cloth, their other ends stay on the ship.
        // Keep the original tube radius by moving each ring as one piece.
        void BindLines(byte[] data,int start,int n,int panel)
        {
            byte part=(byte)(150+panel),group=(byte)Sails[panel].group;
            Array.Fill(tags,new Color32(part,group,0,0),start,n);
            int faces=24+20*BitConverter.ToInt32(data,0);
            int Index(int i)=>BitConverter.ToInt32(data,faces+4*i);

            // BakeDock emits contiguous object spans in vertex and face order.
            // Search only across that boundary. Vertices within a span are welded.
            int lo=0,hi=BitConverter.ToInt32(data,4)/3;
            while(lo<hi)
            {
                int mid=(lo+hi)/2;
                if(Index(3*mid)<start+n) lo=mid+1;
                else hi=mid;
            }

            // Each sheet or brail ends in a capped tube of seven sections.
            // A longer boltrope or shorter reef tie fails the cap-to-ring test.
            const int sides=6,sections=7,ring=sides*6,tube=sections*ring+2*(sides-2)*3;
            for(int line=0;line<4;line++)
            {
                int first=3*lo-(line+1)*tube;
                if(first<0 || Index(first)<start) break;
                int cap=Index(first+sections*ring);
                bool matches=false;
                Vector3 end=default,anchor=default;
                for(int side=0;side<sides;side++)
                {
                    int a=Index(first+6*side+1);
                    matches|=a==cap;
                    end+=Point(a);
                    anchor+=Point(Index(first+(sections-1)*ring+6*side));
                }
                if(!matches)break;
                end/=sides;
                anchor/=sides;
                Vector3 delta=reefs[panel].Gather(end,0)-end;
                // The lateen peak and spritsail lifts start on fixed spars
                // within a metre of the yard. Even the smallest clew travels 2.7 m.
                bool fixedLine=delta.sqrMagnitude<1;
                int slot=panel*4+line;
                float slack=(Vector3.Distance(anchor,end)-Vector3.Distance(anchor,end+delta))*.04f;
                linePull??=new Vector4[64];
                linePull[slot]=new Vector4(delta.x,delta.y,delta.z,Mathf.Clamp(slack,0,.28f));
                for(int r=0;r<=sections;r++)
                {
                    // Each quad starts with a vertex on the next ring and
                    // its counterpart on the current ring.
                    int index=first+(r==0 ? 1 : (r-1)*ring);
                    var tag=fixedLine ? default : new Color32(part,group,(byte)(slot+1),(byte)r);
                    for(int s=0;s<sides;s++)tags[Index(index+6*s)]=tag;
                }
            }

            Vector3 Point(int i)
            {
                int p=24+20*i;
                return new Vector3(BitConverter.ToSingle(data,p),BitConverter.ToSingle(data,p+4),BitConverter.ToSingle(data,p+8));
            }
        }

        void UploadLines()
        {
            if(linePull==null)return;
            paint.SetVectorArray("_Pull",linePull);
            linePull=null;
        }
    }
}
