using System;
using UnityEngine;

namespace PirateGame.Shipwright
{
    internal sealed partial class DeckCarving
    {
        // Measured on the full resolution mesh. Each row names the first
        // starboard and port triangles of a fall and the TOP of solid stock
        // at its foot, between gunports and clear of the boarding gate.
        // Refit only complete sweeps, never the collapsed display triangles.
        void SheetLeads(Span<Vertex> mesh,Span<int> faces,Color32[] tags)
        {
            switch(faces.Length/3)
            {
                case 176350: // P2
                    Belay(mesh,faces,tags,138246,0,new(1.732f,1.176f,-9.749f));
                    break;
                case 207642: // P3
                    Belay(mesh,faces,tags,166922,0,new(1.65f,1.176f,-11.624f));
                    Belay(mesh,faces,tags,172366,0,new(2.947f,1.176f,-3.626f));
                    break;
                case 229210: // P4
                    Belay(mesh,faces,tags,174570,0,new(2.531f,1.388f,-13.599f));
                    Belay(mesh,faces,tags,179326,179142,new(3.32f,1.388f,4.216f));
                    break;
                case 311294: // P5
                    Belay(mesh,faces,tags,235034,234850,new(3.277f,3.908f,-8.732f));
                    Belay(mesh,faces,tags,244602,244418,new(3.82f,1.388f,4.322f));
                    Belay(mesh,faces,tags,254858,0,new(2.376f,3.908f,-14.979f));
                    break;
                case 328102: // P6
                    Belay(mesh,faces,tags,248878,248694,new(4.233f,4.178f,-7.386f));
                    Belay(mesh,faces,tags,258446,258262,new(4.703f,1.388f,5.118f));
                    Belay(mesh,faces,tags,265314,0,new(1.874f,4.178f,-15.957f));
                    break;
                case 359330: // P7
                    Belay(mesh,faces,tags,272262,272078,new(3.821f,3.812f,-8.434f));
                    Belay(mesh,faces,tags,281830,281646,new(4.478f,1.302f,5.253f));
                    Belay(mesh,faces,tags,292086,0,new(2.856f,3.812f,-17.499f));
                    break;
                case 401790: // P8
                    Belay(mesh,faces,tags,225062,0,new(4.864f,1.388f,7.02f));
                    Belay(mesh,faces,tags,225154,0,new(0.76f,2.78f,-14.784f));
                    Belay(mesh,faces,tags,299534,299350,new(4.851f,1.388f,7.247f));
                    Belay(mesh,faces,tags,309010,0,new(2.41f,4.168f,-21.977f));
                    break;
                case 627196: // P9
                    Belay(mesh,faces,tags,445366,445182,new(5.279f,4.322f,-9.556f));
                    Belay(mesh,faces,tags,457542,457358,new(5.186f,4.322f,10.084f));
                    break;
                case 608602: // B4
                    Belay(mesh,faces,tags,506678,506310,new(3.935f,1.305f,5.875f));
                    Belay(mesh,faces,tags,506770,506402,new(2.272f,4.005f,14.091f));
                    Belay(mesh,faces,tags,606682,606014,new(3.688f,4.005f,-6.567f));
                    Belay(mesh,faces,tags,606774,606106,new(3.995f,1.305f,3.51f));
                    break;
                case 747670: // B5
                    Belay(mesh,faces,tags,548832,548464,new(4.527f,1.305f,2.18f));
                    Belay(mesh,faces,tags,584678,584310,new(4.451f,1.305f,6.407f));
                    break;
                case 942200: // B6
                    Belay(mesh,faces,tags,651128,650760,new(4.785f,1.305f,3.86f));
                    Belay(mesh,faces,tags,940280,939612,new(4.729f,1.305f,6.74f));
                    Belay(mesh,faces,tags,940372,939704,new(2.686f,4.005f,17.08f));
                    break;
                case 1067710: // B7
                    Belay(mesh,faces,tags,738146,737778,new(5.505f,1.063f,2.58f));
                    Belay(mesh,faces,tags,773992,773624,new(5.407f,1.063f,8.023f));
                    Belay(mesh,faces,tags,774084,773716,new(2.869f,4.005f,18.98f));
                    break;
                case 1428404: // B8
                    Belay(mesh,faces,tags,1406132,1405464,new(5.506f,4.005f,-9.158f));
                    Belay(mesh,faces,tags,1406224,1405556,new(5.899f,1.305f,4.26f));
                    Belay(mesh,faces,tags,1419380,1418712,new(2.236f,4.005f,22.015f));
                    break;
                case 1755104: // B9
                    Belay(mesh,faces,tags,1129598,1129230,new(6.434f,4.005f,-8.73f));
                    Belay(mesh,faces,tags,1129690,1129322,new(6.891f,1.305f,2.65f));
                    Belay(mesh,faces,tags,1165536,1165168,new(6.775f,1.305f,9.433f));
                    Belay(mesh,faces,tags,1165628,1165260,new(3.802f,4.005f,22.82f));
                    break;
                case 119072: // S1
                    Belay(mesh,faces,tags,84092,0,new(1.255f,0.7f,-10.062f));
                    Belay(mesh,faces,tags,91440,0,new(0.778f,0f,0.522f));
                    break;
                case 201354: // S2
                    Belay(mesh,faces,tags,154112,0,new(2.87f,1.245f,7.2f));
                    Belay(mesh,faces,tags,159784,0,new(2.8f,1.245f,7.567f));
                    Belay(mesh,faces,tags,160064,0,new(1.882f,1.245f,-11.95f));
                    break;
                case 257740: // S3
                    Belay(mesh,faces,tags,192892,0,new(3.382f,1.245f,8.7f));
                    Belay(mesh,faces,tags,193172,0,new(2.547f,1.245f,-14.05f));
                    Belay(mesh,faces,tags,207536,207444,new(3.801f,1.245f,3.422f));
                    break;
                case 491594: // S4
                    Belay(mesh,faces,tags,356096,355728,new(3.862f,3.967f,-8.293f));
                    Belay(mesh,faces,tags,356188,355820,new(4.14f,1.345f,2.137f));
                    Belay(mesh,faces,tags,386066,385698,new(4.064f,1.345f,5.632f));
                    break;
                case 732038: // S5
                    Belay(mesh,faces,tags,536076,535708,new(4.157f,4.005f,-7.332f));
                    Belay(mesh,faces,tags,536168,535800,new(4.64f,1.345f,4.092f));
                    Belay(mesh,faces,tags,572014,571646,new(4.601f,1.345f,5.65f));
                    Belay(mesh,faces,tags,572106,571738,new(2.633f,4.005f,15.063f));
                    break;
                case 876560: // S6
                    Belay(mesh,faces,tags,628228,627860,new(4.614f,4.005f,-7.449f));
                    Belay(mesh,faces,tags,628320,627952,new(5.127f,1.345f,3.535f));
                    Belay(mesh,faces,tags,664166,663798,new(5.023f,1.345f,6.992f));
                    Belay(mesh,faces,tags,664258,663890,new(2.638f,4.005f,16.455f));
                    break;
                case 1107888: // S7
                    Belay(mesh,faces,tags,747792,747424,new(5.788f,4.033f,-7.994f));
                    Belay(mesh,faces,tags,747884,747516,new(6.404f,1.083f,2.595f));
                    Belay(mesh,faces,tags,783730,783362,new(6.149f,1.345f,6.65f));
                    break;
                case 1416242: // S8
                    Belay(mesh,faces,tags,954586,954218,new(5.798f,4.005f,-8.297f));
                    Belay(mesh,faces,tags,954678,954310,new(6.151f,1.345f,4.256f));
                    Belay(mesh,faces,tags,990524,990156,new(6.395f,1.066f,10.567f));
                    break;
                case 1988594: // S9
                    Belay(mesh,faces,tags,1119412,1119044,new(7.071f,1.345f,3.074f));
                    Belay(mesh,faces,tags,1155258,1154890,new(6.923f,1.345f,9.593f));
                    break;
            }
            // The mizzen clew on the larger warships used to lead straight
            // through the stern badge. Reeve it over the nearest clear
            // rail. The taller badges need a strap further along the foot
            // of the sail. Display versions use the same measured stations.
            switch(faces.Length/3)
            {
                case 608602: case 382878: // B4
                    Lateen(mesh,faces,tags,608602,543772,328640,86,4.387f,-16.5f,
                        new(0.33f,4.387f,-17.15f),new(0.643f,3.74f,-16.5f));
                    break;
                case 747670: case 470121: // B5
                    Lateen(mesh,faces,tags,747670,621778,372894,90,4.55f,-18f,
                        new(0.326f,4.543f,-18.31f),new(0.643f,3.74f,-18f));
                    break;
                case 942200: case 581312: // B6
                    Lateen(mesh,faces,tags,942200,722828,423340,90,5.07f,-20f,
                        new(0.322f,5.043f,-19.894f),new(2.924f,4.005f,-19.53f));
                    break;
                case 1067710: case 657283: // B7
                    Lateen(mesh,faces,tags,1067710,817060,480145,82,5.8f,-22f,
                        new(0.322f,5.76f,-21.82f),new(0.643f,3.74f,-22f));
                    break;
                case 1428404: case 886446: // B8
                    Lateen(mesh,faces,tags,1428404,1040726,620077,74,6.41f,-24f,
                        new(0.322f,6.352f,-23.748f),new(0.643f,3.74f,-24f));
                    break;
                case 1755104: case 1082956: // B9
                    Lateen(mesh,faces,tags,1755104,1219460,733211,78,7.21f,-26.5f,
                        new(0.318f,7.095f,-25.662f),new(0.643f,3.74f,-26.5f));
                    break;
                case 491594: case 301940: // S4
                    Lateen(mesh,faces,tags,491594,423166,254913,84,4.387f,-16f,
                        new(0.33f,4.387f,-16.65f),new(2.46f,4.005f,-15.72f));
                    break;
                case 732038: case 452256: // S5
                    Lateen(mesh,faces,tags,732038,609114,369141,90,4.55f,-18f,
                        new(0.326f,4.543f,-18.31f),new(2.87f,4.005f,-17.72f));
                    break;
                case 876560: case 533993: // S6
                    Lateen(mesh,faces,tags,876560,707234,418447,90,5.07f,-19f,
                        new(0.326f,5.057f,-19.293f),new(3.188f,4.005f,-18.72f));
                    break;
                case 1107888: case 686021: // S7
                    Lateen(mesh,faces,tags,1107888,826798,491256,82,5.8f,-22f,
                        new(0.33f,5.8f,-22.65f),new(4.106f,4.005f,-21.72f));
                    break;
                case 1416242: case 906658: // S8
                    Lateen(mesh,faces,tags,1416242,1044448,631784,74,6.41f,-24f,
                        new(0.33f,6.41f,-24.65f),new(4.42f,4.005f,-23.28f));
                    break;
                case 1988594: case 1266205: // S9
                    Lateen(mesh,faces,tags,1988594,1209182,735826,78,7.21f,-26.5f,
                        new(0.326f,7.172f,-26.658f),new(4.975f,4.005f,-26.22f));
                    break;
            }
        }

        void Lateen(Span<Vertex> mesh,Span<int> faces,Color32[] tags,int full,int first,
            int display,int reduced,float height,float stern,Vector3 strap,Vector3 seat)
        {
            var tube=faces.Length==3*full ? faces.Slice(3*first,276) : faces.Slice(3*display,3*reduced);
            // The mooring weld joins up to four corners to the sail's bolt
            // rope. Give only this short span private vertices. The plate,
            // flags, cloth and distant index ranges retain their bindings.
            var a=new Vector3(.33f,height+rise,stern-.65f);
            var b=new Vector3(.317f,3.63f+rise,stern);
            Span<Vector3> old=stackalloc Vector3[8];
            Span<Vector3> next=stackalloc Vector3[8];
            for(int r=0;r<8;r++)
            {
                float u=r/7f;
                float sag=.04f*Mathf.Sin(Mathf.PI*u);
                old[r]=Vector3.Lerp(a,b,u)-Y*sag;
                next[r]=Vector3.Lerp(strap,seat+Y*.13f,u)+Y*(rise-sag);
            }
            var copies=new System.Collections.Generic.Dictionary<int,int>(48);
            var turn=Quaternion.FromToRotation(b-a,next[7]-next[0]);
            foreach(int i in tube)
            {
                if(copies.ContainsKey(i)) continue;
                var p=mesh[i];
                if(p.colour.r!=197) return;
                float distance=.104f*.104f;
                int ring=-1;
                for(int r=0;r<8;r++)
                {
                    float d=(p.p-old[r]).sqrMagnitude;
                    if(d<distance) { distance=d; ring=r; }
                }
                if(ring<0) return;
                copies.Add(i,ring);
            }
            for(int i=0;i<tube.Length;i++)
            {
                int original=tube[i];
                int r=copies[original];
                if(r<8)
                {
                    var p=mesh[original];
                    p.p=next[r]+turn*(p.p-old[r]);
                    copies[original]=mesh.Length+vertices.Count;
                    vertices.Add(p);
                    normals.Add(tags[original]);
                }
                tube[i]=copies[original];
            }
            SheetBlock(seat);
        }

        void SheetBlock(Vector3 foot)
        {
            var socket=foot+Y*.13f;
            Round(foot-Y*.037f,foot+Y*.045f,.091f,.085f,Iron,8);
            Round(foot+Y*.031f,socket+Y*.048f,.059f,.064f,Walnut,8);
            Round(socket-X*.074f,socket+X*.074f,.078f,.078f,Oak,10);
            Round(socket-X*.083f,socket+X*.083f,.025f,.025f,Brass,8);
        }

        void Belay(Span<Vertex> mesh,Span<int> faces,Color32[] tags,int starboard,int port,Vector3 seat)
        {
            for(int side=1;side>=-1;side-=2)
            {
                int first=side>0 ? starboard : port;
                if(first==0) return;
                var tube=faces.Slice(3*first);
                if(!Sweep(tube,6,7)) continue;
                var a=Section(mesh,tube,1,6);
                var b=Section(mesh,tube,216,6);
                if(side*b.x<.2f || b.y>6 || a.y<1 || Mathf.Abs(a.z-b.z)>26) continue;
                var foot=new Vector3(side*seat.x,seat.y,seat.z);
                var socket=foot+Y*.13f;
                var turn=Quaternion.FromToRotation(b-a,socket-a);
                for(int j=0;j<8;j++)
                {
                    int offset=j==0 ? 1 : 36*(j-1);
                    var center=Section(mesh,tube,offset,6);
                    var newCenter=center+(socket-b)*(j/7f);
                    for(int h=0;h<6;h++)
                    {
                        int i=tube[offset+6*h];
                        ref var point=ref mesh[i];
                        point.p=newCenter+turn*(point.p-center);
                        // A bound clew follows the panel as it reefs. At
                        // the belaying block the last ring stays stationary.
                        if(tags[i].r>=150 && tags[i].r<170)
                            tags[i].a=(byte)Mathf.RoundToInt(255*j/7f);
                    }
                }
                SheetBlock(foot);
            }
        }
    }
}
