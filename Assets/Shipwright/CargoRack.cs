using UnityEngine;

namespace PirateGame.Shipwright
{
    // Both levels stand on their own frame. A crate can come out of
    // either tier without leaving the load above it unsupported.
    internal static class CargoRack
    {
        internal const int Standard=3;
        internal static float Radius(int columns) => PrizeHold.Pitch*columns*.5f+.051f;

        // The carrying diagnostics use the same bounds as the shelf boards.
        internal static Bounds Plank(int columns,int row) =>
            new(new Vector3(0,row*PrizeHold.Shelf+.0275f,0),
                new Vector3(PrizeHold.Pitch*columns+.062f,.055f,.655f));

        internal static Transform Build(Transform parent,DeckStores stores,int columns=Standard)
        {
            var rack=new GameObject("Prize rack");
            rack.transform.SetParent(parent,false);
            rack.AddComponent<MeshFilter>().sharedMesh=stores.PrizeRack(columns);
            rack.AddComponent<MeshRenderer>().sharedMaterial=stores.Paint;
            return rack.transform;
        }
    }

    internal sealed partial class DeckCarving
    {
        internal static Mesh PrizeRack(int columns)
        {
            var rack=new DeckCarving('P',1,0);
            rack.ShelfFrame(columns);
            var mesh=rack.EndMesh("Cargo");
            mesh.name="Prize rack "+columns;
            mesh.UploadMeshData(true);
            return mesh;
        }

        void ShelfFrame(int columns)
        {
            const float pitch=PrizeHold.Pitch;
            float end=columns*pitch*.5f;
            // Rear standards take the load at each division, keeping the
            // open front clear of the sailor's hands and the rope handles.
            for(int j=0;j<=columns;j++)
            {
                float x=j*pitch-end;
                if(j>0 && j<columns)
                {
                    var joint=new Vector3(x,0,-.335f);
                    Beam(joint,joint+1.349f*Y,.062f,.044f,Walnut,.007f);
                    for(int row=0;row<2;row++)
                    {
                        var at=joint+Y*(row*PrizeHold.Shelf+.113f);
                        Beam(at,at+Y*.125f,.071f,.052f,Iron,.006f);
                        Round(at+.065f*Y+.026f*Z,at+.065f*Y+.029f*Z,.012f,.008f,Brass,8);
                    }
                }
                if(j==columns) continue;
                for(int row=0;row<2;row++)
                {
                    float y=row*PrizeHold.Shelf;
                    var low=new Vector3(x+.042f,y+.061f,-.334f);
                    var high=new Vector3(x+pitch-.042f,y+.569f,-.334f);
                    if(((j+row)&1)!=0) (low.x,high.x)=(high.x,low.x);
                    Beam(low,high,.037f,.068f,Oak,.007f);
                    var a=new Vector3(x+.035f,y+.61f,-.335f);
                    Beam(a,a+X*(pitch-.07f),.048f,.096f,Walnut,.011f);
                }
            }

            for(int row=0;row<2;row++)
            {
                var plank=CargoRack.Plank(columns,row);
                var p=plank.center;
                float length=plank.extents.x;
                float course=plank.size.z*.25f;
                // Four long boards, a rolled lip and a dark nail plate.
                // The top and underside remain at the original heights.
                for(int i=0;i<4;i++)
                {
                    var at=p+Z*(course*(i-1.5f));
                    Beam(at-X*length,at+X*length,course,plank.size.y,i%2==0 ? Oak : Walnut,.006f);
                }
                var edge=p+Z*.329f;
                Beam(edge-X*length,edge+X*length,.013f,.043f,Honey,.004f);
                for(int col=0;col<columns;col++)
                {
                    var label=edge+X*((col+.5f)*pitch-end)+Z*.008f;
                    Box(label,.151f,.04f,.006f,Iron,.006f);
                    Box(label+.004f*Z,.096f,.032f,.004f,Brass,.004f);
                    for(int side=-1;side<=1;side+=2)
                    {
                        var pin=label+X*(side*.061f)+Z*.003f;
                        Round(pin,pin+.005f*Z,.0095f,.006f,Brass,8);
                    }
                    // Punch a tally in the brass for each bay.
                    int number=col+1;
                    float step=.009f;
                    for(int strike=0;strike<number;strike++)
                        Box(label+X*((strike-(number-1)*.5f)*step)+Z*.006f,
                            .0035f,.018f,.0018f,Walnut);
                }
            }

            for(int sign=-1;sign<=1;sign+=2)
            {
                var axis=sign*X;
                var side=axis*(CargoRack.Radius(columns)-.025f);
                for(int row=0;row<2;row++)
                {
                    var foot=side+Y*(row*PrizeHold.Shelf+.066f);
                    Beam(foot-Z*.265f,foot+Z*.265f+Y*.51f,.042f,.072f,Oak,.008f);
                }
                foreach(int face in new[]{-1,1})
                {
                    var post=side+Z*(face*.29f);
                    Beam(post,post+Y*1.38f,.05f,.07f,Oak,.009f);
                    for(int j=0;j<3;j++)
                    {
                        var sleeve=post+Y*(j==0 ? .049f : j==1 ? .7075f : 1.344f);
                        Beam(sleeve-Y*.04f,sleeve+Y*.04f,.061f,.082f,Iron,.007f);
                        var nail=sleeve+Z*(face*.041f);
                        Round(nail,nail+Z*(face*.009f),.015f,.01f,Brass,8);
                    }
                    for(int j=0;j<2;j++)
                    {
                        var flute=post+Z*(face*.034f)+Y*(j*PrizeHold.Shelf+.113f);
                        Round(flute,flute+Y*.49f,.008f,.008f,Honey,8);
                    }
                }
            }
        }
    }
}
