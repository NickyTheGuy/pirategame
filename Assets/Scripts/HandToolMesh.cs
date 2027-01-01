using System.Collections.Generic;
using UnityEngine;

namespace PirateGame
{
    // Metres from the centre of the grip. Both cameras share the same mesh.
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup] // Shared immutable geometry, recreated if Unity unloads it.
    internal sealed partial class HandToolMesh
    {
        const float Clearance=.026f;
        internal static readonly Vector3 Flame=new(0,-.22f-Clearance,0);
        static Mesh hammer,lantern;
        static Material finish;
        internal static Material Finish
        {
            get
            {
                if(!finish) finish=FirearmView.HandMaterial(0,false);
                return finish;
            }
        }

        internal static Mesh For(Item kind)
        {
            if(kind==Item.Compass) return Compass;
            if(kind==Item.Lantern)
            {
                if(!lantern) lantern=new HandToolMesh().Build(true);
                return lantern;
            }
            if(!hammer) hammer=new HandToolMesh().Build(false);
            return hammer;
        }

        readonly List<Vector3> vertices=new();
        readonly List<Vector3> normals=new();
        readonly List<Color> colours=new();
        readonly List<int> triangles=new();
        readonly Color gold=new(.98f,.57f,.142f),brass=new(.66f,.30f,.065f),
            bronze=new(.265f,.098f,.029f),iron=new(.074f,.063f,.055f),
            wood=new(.29f,.085f,.022f,.5f);

        void Vertex(Vector3 at,Vector3 normal,Color colour)
        {
            vertices.Add(at);
            normals.Add(normal);
            colours.Add(colour);
        }

        void Face(int a,int b,int c)
        {
            triangles.Add(a);
            triangles.Add(b);
            triangles.Add(c);
        }

        // Turn the foot, hood, handle and rivets on their own axes.
        // Each change of bevel leaves a crisp edge in the highlights.
        Vector3 origin=Vector3.zero;
        Quaternion rotation=Quaternion.identity;
        float height=0,radius=0;
        int sides=24;
        void Begin(Vector3 point,Vector3 up,int count,float start=0,float width=0)
        {
            origin=point;
            rotation=Quaternion.FromToRotation(Vector3.up,up.normalized);
            sides=count;
            height=start;
            radius=width;
        }

        Vector3 Radial(float a)=>new(Mathf.Sin(a),0,Mathf.Cos(a));
        void Turn(float end,float outer,Color paint)
        {
            int first=vertices.Count;
            for(int i=0;i<sides;i++)
            {
                var radial=Radial(2*Mathf.PI*i/sides);
                var normal=rotation*(radial*(end-height)-Vector3.up*(outer-radius)).normalized;
                Vertex(origin+rotation*(radial*radius+Vector3.up*height),normal,paint);
                Vertex(origin+rotation*(radial*outer+Vector3.up*end),normal,paint);
                int j=first+2*i,k=first+2*((i+1)%sides);
                if(radius>0) Face(j,k,j+1);
                if(outer>0) Face(j+1,k,k+1);
            }
            height=end;
            radius=outer;
        }

        void Rod(Vector3 a,Vector3 b,float r,Color paint)
        {
            Begin(a,b-a,6,0,r);
            Turn((b-a).magnitude,r,paint);
        }

        // The handle passes up through the head. Both faces have end grain,
        // a beveled rim and a riveted hoop to stop the oak from splitting.
        void Hammer()
        {
            Color ash=new(.57f,.254f,.078f,.5f),oak=new(.38f,.133f,.036f,.5f),
                end=new(.68f,.362f,.141f,.5f),steel=new(.185f,.183f,.17f);
            Begin(Vector3.zero,Vector3.up,16,-.141f);
            Turn(-.141f,.018f,wood);
            Turn(-.137f,.023f,oak);
            Turn(-.127f,.023f,oak);
            Turn(-.125f,.022f,brass);
            Turn(-.121f,.022f,gold);
            Turn(-.119f,.021f,brass);
            Turn(-.085f,.0175f,ash);
            Turn(.071f,.0175f,oak);
            Turn(.146f,.021f,ash);
            Turn(.151f,.024f,iron);
            Turn(.16f,.024f,brass);
            Turn(.164f,.025f,gold);
            Turn(.185f,.026f,iron);
            Turn(.19f,.029f,steel);

            var centre=.235f*Vector3.up;
            Begin(centre,Vector3.forward,8,-.0925f);
            rotation=Quaternion.AngleAxis(22.5f,Vector3.forward)*rotation;
            void EndGrain(float z,bool outwards)
            {
                for(int i=0;i<14;i++)
                {
                    int ring=outwards ? i+1 : 13-i;
                    Turn(z,.048f*ring/14f,Color.Lerp(end,oak,.12f+.09f*Mathf.Cos(i*2.6f)));
                }
            }
            EndGrain(-.0925f,true);
            Turn(-.09f,.056f,ash);
            Turn(.09f,.056f,oak);
            Turn(.0925f,.048f,ash);
            EndGrain(.0925f,false);
            foreach(float sign in new[]{-1f,1f})
            {
                var hoop=centre+sign*.063f*Vector3.forward;
                Begin(hoop,Vector3.forward,8,-.014f,.055f);
                rotation=Quaternion.AngleAxis(22.5f,Vector3.forward)*rotation;
                Turn(-.011f,.060f,steel);
                Turn(.011f,.060f,iron);
                Turn(.014f,.055f,steel);
                for(int i=0;i<8;i++)
                {
                    var side=Quaternion.AngleAxis(45*i,Vector3.forward)*Vector3.right;
                    Begin(hoop,side,8,.054f,.005f);
                    Turn(.057f,.005f,brass);
                    Turn(.059f,.003f,gold);
                    Turn(.059f,0,brass);
                }
            }
            Begin(centre,Vector3.up,12,.044f,.02f);
            Turn(.056f,.02f,wood);
            Turn(.058f,.017f,ash);
            Turn(.058f,0,end);
        }

        void Lantern()
        {
            // Raised brass foot and recessed oil reservoir.
            Begin(Vector3.zero,Vector3.up,24,-.338f);
            Turn(-.338f,.081f,iron);
            Turn(-.335f,.092f,brass);
            Turn(-.33f,.092f,gold);
            Turn(-.326f,.085f,bronze);
            Turn(-.324f,.081f,iron);
            Turn(-.31f,.081f,bronze);
            Turn(-.306f,.09f,brass);
            Turn(-.301f,.092f,gold);
            Turn(-.297f,.092f,iron);
            Turn(-.292f,.087f,brass);
            Turn(-.292f,0,bronze);

            // Overhanging lip, sloping roof and a vented chimney.
            Begin(Vector3.zero,Vector3.up,24,-.148f);
            Turn(-.148f,.088f,bronze);
            Turn(-.145f,.091f,brass);
            Turn(-.138f,.091f,iron);
            Turn(-.136f,.099f,bronze);
            Turn(-.131f,.099f,gold);
            Turn(-.127f,.093f,brass);
            Turn(-.124f,.09f,iron);
            Turn(-.089f,.04f,bronze);
            Turn(-.087f,.042f,gold);
            Turn(-.083f,.042f,brass);
            Turn(-.081f,.035f,iron);
            Turn(-.064f,.035f,new Color(.68f,.12f,.012f,.23f));
            Turn(-.063f,.044f,iron);
            Turn(-.059f,.044f,brass);
            Turn(-.056f,.041f,gold);
            Turn(-.046f,.018f,bronze);
            Turn(-.044f,0,brass);

            const float sector=Mathf.PI/4;
            for(int i=0;i<8;i++)
            {
                var left=Radial((i-.5f)*sector);
                var right=Radial((i+.5f)*sector);
                var normal=Radial(i*sector);
                var post=left*.084f;
                Begin(post,Vector3.up,8,-.294f,.008f);
                Turn(-.282f,.008f,brass);
                Turn(-.279f,.005f,gold);
                Turn(-.161f,.005f,iron);
                Turn(-.158f,.008f,gold);
                Turn(-.146f,.008f,brass);
                Rod(.091f*left-.125f*Vector3.up,.04f*left-.089f*Vector3.up,.0027f,brass);
                Rod(.035f*left-.083f*Vector3.up,.035f*left-.062f*Vector3.up,.005f,iron);

                // The emissive material code is constant across each pane.
                // Keep the edges darker where they meet the metal channels.
                Vector3 Pane(float u,float v)=>Vector3.Lerp(left,right,u)*.084f+
                    Vector3.up*Mathf.Lerp(-.293f,-.147f,v);
                for(int row=0;row<=6;row++)
                    for(int col=0;col<=4;col++)
                    {
                        float u=col*.25f,v=row/6f;
                        float x=2*u-1,y=2*v-1;
                        float warmth=(1-.45f*x*x)*(1-y*y);
                        var glow=new Color(.76f+.24f*warmth,.103f+.69f*warmth*warmth,
                            .008f+.316f*Mathf.Pow(warmth,5),.23f);
                        int j=vertices.Count;
                        Vertex(Pane(u,v),normal,glow);
                        if(row==0 || col==0) continue;
                        Face(j-6,j-5,j);
                        Face(j-6,j,j-1);
                    }

                // A diamond guard keeps the bright centre of each pane clear.
                var rail=normal*.002f;
                for(int corner=0;corner<2;corner++)
                {
                    var edge=Pane(corner,.5f)+rail;
                    Rod(edge,Pane(.5f,0)+rail,.0018f,bronze);
                    Rod(edge,Pane(.5f,1)+rail,.0018f,bronze);
                }
            }

            // Leave space under the thumb even with a closed fist.
            for(int i=0;i<vertices.Count;i++) vertices[i]-=Clearance*Vector3.up;
            Begin(Vector3.zero,Vector3.right,16,-.087f);
            Turn(-.087f,.016f,wood);
            Turn(.087f,.016f,wood);
            Turn(.087f,0,wood);
            foreach(float sign in new[]{-1f,1f})
            {
                var side=sign*Vector3.right;
                Begin(Vector3.zero,side,12,.064f,.016f);
                Turn(.066f,.018f,gold);
                Turn(.071f,.018f,brass);
                Turn(.074f,.017f,bronze);
                Turn(.086f,.017f,iron);
                Turn(.09f,.013f,brass);
                Turn(.09f,0,gold);

                // Splayed iron bail with a stepped pivot through the roof rim.
                var hinge=.099f*side-(.14f+Clearance)*Vector3.up;
                var bend=.107f*side-.023f*Vector3.up;
                Rod(.084f*side+.002f*Vector3.up,bend-.003f*Vector3.up,.006f,iron);
                Rod(bend+.002f*Vector3.up,hinge,.006f,iron);
                Begin(hinge,side,12,-.014f,.012f);
                Turn(.005f,.012f,bronze);
                Turn(.007f,.011f,gold);
                Turn(.007f,.007f,iron);
                Turn(.011f,.006f,brass);
                Turn(.012f,0,gold);
            }
        }

        Mesh Build(bool lamp)
        {
            if(lamp) Lantern();
            else Hammer();
            return FinishMesh(lamp ? "Brass ship lantern" : "Oak repair hammer");
        }

        Mesh FinishMesh(string name)
        {
            var mesh=new Mesh { name=name };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetColors(colours);
            mesh.SetTriangles(triangles,0);
            mesh.UploadMeshData(true);
            return mesh;
        }
    }
}
