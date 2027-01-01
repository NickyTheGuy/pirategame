using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace PirateGame.Shipwright
{
    internal sealed partial class DeckCarving
    {
        // The hold sole and its walkable area both stop at these bulkheads.
        // Strip the applied doors, leaving the planking, ten ribs and lamps.
        internal void RemoveFalseDoors(byte[] data,HorizonRig.Layout layout)
        {
            if(fleet!='P' || tier<2 || tier>9 || layout.near!=3*BowTable(fleet,tier).full.total) return;
            // First triangles of the aft door leaves in Freebooters/Body.py.
            int aft=tier switch {
                2=>43612,3=>45932,4=>49524,5=>52456,
                6=>57728,7=>60056,8=>65848,_=>78268
            };
            int count=BitConverter.ToInt32(data,0);
            var points=MemoryMarshal.Cast<byte,Vertex>(data.AsSpan(24,count*20));
            var faces=MemoryMarshal.Cast<byte,int>(data.AsSpan(24+count*20,layout.near*4));
            for(int end=0;end<2;end++)
            {
                int leaf=aft+end*1540;
                // The lamp cages sit between the two jambs and the lintel
                // in the original stream. Preserve both 452-triangle runs.
                Omit(leaf,480);
                Omit(leaf+932,12);
                Omit(leaf+1396,12);

                // Pick up the real rib span and position from the final rib.
                // The crosspiece carries the original lamps on forged hangers.
                var bounds=new Bounds(points[faces[3*(leaf-12)]].p,Vector3.zero);
                for(int i=3*(leaf-12);i<3*leaf;i++) bounds.Encapsulate(points[faces[i]].p);
                var inward=end==0 ? Z : -Z;
                var centre=new Vector3(0,-.692f,bounds.center.z)+.076f*inward;
                var span=X*(bounds.max.x+.052f);
                Beam(centre-span,centre+span,.107f,.264f,Oak,.016f);
                for(int sign=-1;sign<=1;sign+=2)
                {
                    var foot=centre+sign*.887f*X+.058f*inward;
                    Box(foot,.119f,.235f,.032f,Iron,.01f);
                    var pin=foot+.096f*Y;
                    Round(pin,pin+.254f*inward,.024f,.022f,Iron);
                    Round(foot-.091f*Y,pin+.126f*inward,.017f,.02f,Iron);
                    Round(pin+.225f*inward,pin+.261f*inward,.035f,.026f,Brass);
                }
            }

            // Each original gallery panel carried six solid boxes of painted
            // glass over its backing. CutWindows opens the backing itself.
            // Keep omissions in ascending order for its single forward scan.
            switch(tier)
            {
                case 5: Panes(108582,5,156); break;
                case 6: Panes(123842,3,156); break;
                case 7: Panes(132634,6,156); break;
                case 8: Panes(170842,7,156); break;
                case 9:
                    Panes(220914,9,156); // Lower transom
                    Panes(232346,5,132); // Upper quarter galleries
                    Panes(235950,5,132);
                    Panes(523846,2,108); // Lower quarter galleries
                    Panes(528634,2,108);
                    Panes(582226,9,156); // Upper transom
                    break;
            }

            void Panes(int first,int panels,int stride)
            {
                for(int i=0;i<panels;i++) Omit(first+i*stride,6*12);
            }

            void Omit(int first,int length)
            {
                for(int t=first;t<first+length;t++) covered.Add(t*3);
            }
        }
    }
}
