using UnityEngine;
using static UnityEngine.Mathf;

namespace PirateGame.Shipwright
{
    internal sealed partial class DeckCarving
    {
        sealed partial class Figure
        {
            internal void Privateer()
            {
                // Socket on the raked cutwater at the ends of the three headrails.
                float length=t switch { 2=>21,3=>24.75f,4=>28.7f,5=>30.9f,6=>34.8f,7=>39.2f,8=>44.8f,_=>52.4f };
                size=t switch { 2=>.581f,3=>.617f,4=>.731f,5=>.931f,6=>1.363f,7=>1.498f,8=>1.537f,_=>1.615f };
                seat=F(0,.5f*length+1.546f*size,.871f+(t==8 ? 2.78f : t==9 ? 2.934f : 0));
                if(t==1) { Jackal(); return; }
                if(t==8) { Vipers(); return; }
                // The gilt shoe returns under the figure to the stem beam.
                Carve(F(0,-.32f,-.39f),F(0,-.12f,-.13f),F(0,.12f,-.32f),F(0,.54f,.01f),
                    X,.145f,.21f,Walnut,.71f,.65f);
                for(int k=-1;k<=1;k+=2)
                    Stroke(F(k*.14f,-.3f,-.32f),F(k*.303f,.07f,-.36f),F(k*.094f,.64f,-.017f),.052f,Gold);
                switch(t)
                {
                    case 2: case 5: Raptor(t==2 ? Ink : Bone,t==2 ? Honey : Ink,t==2 ? 6 : 9); break;
                    case 3: case 7: Fish(t==7); break;
                    case 4: Scorpion(); break;
                    case 6: Boar(); break;
                    case 9: Widow(); break;
                }
            }

            void Jackal()
            {
                seat=F(0,9.095f,1.32f);
                size=1;
                // Preserve the long ears, ruby collar and original gilding.
                Oval(F(0,.489f,-.02f),.151f,.323f,.104f,Honey,20,3);
                Oval(F(0,.764f,-.013f),.097f,.086f,.069f,Ebony);
                for(int k=-1;k<=1;k+=2)
                {
                    var s=X*k;
                    Eye(F(k*.222f,.225f,.053f),s+Z*.356f,.053f,Pitch,Jade);
                    Stroke(F(k*.228f,.059f,.118f),F(k*.298f,.207f,.144f),F(k*.202f,.384f,.055f),.039f,Brass);
                    Stroke(F(k*.189f,.207f,-.098f),F(k*.171f,.62f,-.148f),F(k*.048f,.77f,-.064f),.02f,Ebony);
                    for(int j=0;j<4;j++)
                        Plume(F(k*(.217f+.013f*j),.163f-.041f*j,.044f-.083f*j),
                            F(k*.068f,-.386f-.02f*j,-.117f-.022f*j),s,.079f,j%2==0 ? Brass : Honey,Gilt,.063f);
                    Plume(F(k*.163f,-.048f,.145f),F(k*.093f,-.118f,.467f),s,.075f,Russet,Gold,.025f);
                }
            }

            void Raptor(Color32 mantle,Color32 quills,int feathers)
            {
                Oval(F(0,.228f,.136f),.305f,.57f,.363f,mantle,24,-8);
                Oval(F(0,.532f,.222f),.273f,.326f,.358f,quills,20,-17);
                Oval(F(0,.757f,.411f),.26f,.331f,.282f,mantle,24);
                Oval(F(0,1.057f,.331f),.12f,.206f,.078f,Brass);
                Carve(F(0,.92f,.416f),F(0,1.22f,.473f),F(0,1.42f,.382f),F(0,1.301f,.164f),
                    X,.109f,.163f,Gold,.99f,.046f,17,14);
                for(int k=-1;k<=1;k+=2)
                {
                    var s=X*k;
                    Eye(F(k*.208f,.884f,.459f),s+Z*.363f,.074f,Gold,Pitch);
                    Stroke(F(k*.224f,.649f,.548f),F(k*.317f,.883f,.604f),F(k*.136f,1.04f,.477f),.059f,quills);
                    Stroke(F(k*.131f,1.016f,.368f),F(k*.142f,1.232f,.379f),F(k*.04f,1.307f,.288f),.018f,Ebony);
                    for(int j=0;j<4;j++)
                        Plume(F(k*.196f,.69f,.406f-.069f*j),F(k*.087f,-.353f,-.018f-.067f*j),s,
                            .082f,mantle,j==0 ? Gold : Bone,.076f);
                    var joint=F(k*.543f,.104f,.37f);
                    Carve(F(k*.157f,.393f,.213f),F(k*.328f,.43f,.327f),joint+Y*.117f,joint-Z*.224f,
                        s,.145f,.132f,quills,1,.4f);
                    for(int j=0;j<feathers;j++)
                    {
                        float u=j/(feathers-1f);
                        var v=F(k*(.85f-.498f*u),-.987f+.349f*u,(t==5 ? .51f : .678f)-1.136f*u);
                        Plume(F(k*.374f,.189f,.291f-.171f*u),v,s+Z*.21f,.102f,
                            j%2==0 ? mantle : quills,Gold,.071f);
                    }
                }
            }

            void Fish(bool shark)
            {
                Color32 back=shark ? Ink : Azure;
                Oval(F(0,.37f,.146f),.316f,.854f,.366f,back,30);
                Oval(F(0,.553f,.018f),.294f,.687f,.212f,Bone,24);
                Carve(F(0,.816f,.199f),F(0,1.143f,.241f),F(0,1.163f,.229f),F(0,1.423f,.124f),
                    X,.112f,.227f,back,1,.079f);
                if(!shark) Stroke(F(0,1.131f,.168f),F(0,1.783f,.2f),F(0,2.106f,.28f),.067f,Gilt,.055f);
                Plume(F(0,.346f,.42f),F(0,-.39f,shark ? .676f : .412f),X,.179f,back,Gold,.013f);
                for(int k=-1;k<=1;k+=2)
                {
                    var s=X*k;
                    Eye(F(k*.23f,.893f,.254f),s+Z*.317f,.072f,Gold,Ebony);
                    Stroke(F(k*.257f,.616f,.301f),F(k*.281f,.857f,.384f),F(k*.152f,1.124f,.259f),.033f,Gilt);
                    Plume(F(k*.233f,.531f,.052f),F(k*.707f,-.999f,-.223f),Y,.223f,back,Gilt);
                    for(int j=0;j<(shark ? 5 : 3);j++)
                    {
                        var g=F(k*(.28f+j*.004f),.636f-j*.084f,.283f);
                        Stroke(g,g+s*.066f-Y*.149f,g-Z*.052f-Y*.286f,.023f,Ebony,.47f);
                        Stroke(g-Z*.019f,g+s*.075f-Z*.043f-Y*.164f,g-Z*.073f-Y*.283f,.012f,Gold);
                    }
                    var a=F(k*.251f,.826f,.036f);
                    var b=F(k*.26f,1.087f,-.015f);
                    var c=F(k*.108f,1.223f,.076f);
                    Stroke(a,b,c,.046f,Ebony,.83f);
                    Stroke(c,F(k*.092f,1.249f,.09f),F(0,1.264f,.09f),.033f,Pitch,1);
                    if(!shark) continue;
                    for(int j=0;j<8;j++)
                    {
                        float u=(j+.52f)/8;
                        var p=Vector3.Lerp(Vector3.Lerp(a,b,u),Vector3.Lerp(b,c,u),u)+s*.039f;
                        Stroke(p+Y*.043f,p,p-Y*.029f-Z*.01f,.021f,Cream,.04f);
                    }
                }
            }

            void Scorpion()
            {
                for(int j=0;j<5;j++) Oval(F(0,.53f-.182f*j,.169f),.337f-.028f*j,.24f,.265f-.021f*j,
                    j%2==0 ? field : Russet,20);
                // Curve the segmented tail clear of the underside of the spar.
                Vector3 Tail(float u)=>Cubic(F(0,-.214f,.16f),F(0,-1.04f,1.544f),F(0,.782f,1.658f),F(0,.566f,.88f),u);
                Carve(Tail(0),F(0,-1.04f,1.544f),F(0,.782f,1.658f),Tail(1),X,
                    .104f,.104f,Walnut,.94f,.921f,32);
                for(int j=0;j<=18;j++) Oval(Tail(j/18f),.134f,.148f,.148f,j%2==0 ? Russet : Gold,16);
                Carve(Tail(1),F(0,.557f,.765f),F(0,.601f,.671f),F(0,.704f,.549f),X,.074f,.111f,Bone);
                for(int k=-1;k<=1;k+=2)
                {
                    var s=X*k;
                    Eye(F(k*.183f,.68f,.341f),s+Z,.093f,Gilt,Ebony);
                    for(int j=0;j<4;j++)
                    {
                        var p=F(k*.197f,.44f-.173f*j,.147f);
                        Carve(p,p+s*.414f,p+s*.417f-Y*.21f-Z*(.078f*j),p+s*.26f-Y*.386f-Z*(.121f*j),
                            s,.062f,.063f,j%2==0 ? Gold : Ruby);
                    }
                    var wrist=F(k*.66f,.773f,.227f);
                    Carve(F(k*.239f,.277f,.183f),F(k*.486f,.294f,.12f),wrist-Z*.331f,wrist,s,
                        .097f,.089f,field,1,.95f);
                    Oval(wrist,.194f,.262f,.143f,Ruby,18);
                    for(int sign=-1;sign<=1;sign+=2)
                        Carve(wrist+s*(sign*.091f),wrist+s*(sign*.252f)+Z*.336f,
                            wrist+s*(sign*.13f)+Z*.533f,wrist+s*(sign*.054f)+Z*(.617f-.048f*sign),
                            Y,.076f,.111f,Gold);
                }
            }

            void Boar()
            {
                Oval(F(0,.293f,.242f),.429f,.679f,.495f,Walnut,28);
                Oval(F(0,.81f,.177f),.327f,.508f,.308f,Oak,24,11);
                Oval(F(0,1.221f,.11f),.279f,.132f,.202f,Russet,24);
                for(int j=0;j<7;j++) Plume(F(0,.534f-.114f*j,.625f),F(0,-.187f,.195f+.049f*Sin(j*.71f)),X,
                    .098f,Pitch,Honey,.025f);
                for(int k=-1;k<=1;k+=2)
                {
                    var s=k*X;
                    Oval(F(k*.129f,1.332f,.124f),.065f,.031f,.082f,Ebony);
                    Eye(F(k*.334f,.643f,.398f),s+Z*.514f,.083f,Brass,Ebony);
                    Stroke(F(k*.36f,.313f,.51f),F(k*.469f,.612f,.595f),F(k*.228f,.913f,.361f),.063f,Honey);
                    Plume(F(k*.191f,.282f,.533f),F(k*.319f,-.207f,.451f),Z,.168f,Brass,Russet);
                    Stroke(F(k*.344f,.483f,.07f),F(k*.363f,.886f,-.094f),F(k*.151f,1.217f,-.035f),.038f,Ebony);
                    for(int j=0;j<6;j++)
                        Plume(F(k*.369f,.506f,.41f-.077f*j),F(k*.095f,-.63f,-.076f-.061f*j),s,
                            .104f,j%2==0 ? Oak : Walnut,Honey,.047f);
                    Carve(F(k*.217f,.771f,-.008f),F(k*.534f,.872f,-.083f),F(k*.65f,1.123f,.258f),
                        F(k*.52f,1.01f,.761f),s,.106f,.106f,Gilt,1,.027f,24,16);
                    Oval(F(k*.334f,.845f,.019f),.117f,.114f,.119f,Brass);
                }
            }

            void Vipers()
            {
                // The two snakes spring from the wales, not the cutwater.
                // Their head centres are the last stations of the long necks.
                size=1;
                for(int k=-1;k<=1;k+=2)
                {
                    seat=F(2.044f*k,26.43f,3.249f);
                    var s=k*X;
                    for(int j=-1;j<=1;j+=2)
                    {
                        var n=X*j;
                        Eye(F(j*.37f,.024f,.096f),n,.097f,Gilt,Ruby);
                        Carve(F(j*.192f,-.631f,.012f),F(j*.437f,-.25f,.293f),
                            F(j*.487f,.187f,.202f),F(j*.234f,.552f,.073f),n,.054f,.062f,Gold);
                        Oval(F(j*.163f,.592f,.091f),.054f,.082f,.031f,Pitch,14,19);
                        for(int i=0;i<5;i++)
                        {
                            var p=F(j*(.193f+.014f*i),.272f-.124f*i,-.183f);
                            Stroke(p,p-Y*.136f,p-Y*(.184f-.014f*i)-Z*.023f,.031f,Cream);
                        }
                    }
                    for(int i=0;i<6;i++)
                    {
                        var p=F(k*.246f,-.257f,.144f-.051f*i);
                        Plume(p,F(k*(.452f-.046f*i),-.724f-.071f*i,.591f-.235f*i),s,
                            .119f,i%2==0 ? Jade : field,Gilt,.153f);
                    }
                    for(int i=0;i<4;i++)
                        Plume(F(k*.296f,-.113f,.015f-i*.057f),F(k*.208f,-.556f,.124f-i*.088f),s,
                            .088f,Gold,Jade,.102f);
                    Carve(F(0,-.321f,.165f),F(k*.113f,-.837f,.613f),F(k*.269f,-1.145f,.342f),
                        F(k*.317f,-1.372f,.486f),s,.091f,.132f,Gilt);
                }
            }

            // A swept, sloping bone rim and a stepped dark cup. The pupil
            // is a tiny garnet set at the bottom of the socket.
            void Orbit(Vector3 p,Vector3 side,Vector3 forward,float w,float h)
            {
                const int n=36;
                void Ring(float r,float z,Color32 c,bool first=false)
                {
                    int start=mesh.vertices.Count;
                    for(int i=0;i<n;i++)
                    {
                        float a=2*PI*i/n;
                        float x=Cos(a),y=Sin(a);
                        var v=side*x*w+Y*((y+.32f*x)*h);
                        var normal=(forward+(v.normalized*(r>.91f ? .74f : -.43f))).normalized;
                        mesh.Point(World(p+v*r+forward*(w*z)),c,Finish(c),normal);
                    }
                    if(!first) mesh.Strip(start-n,n);
                }
                Ring(1.053f,-.491f,Bone,true);
                Ring(1.016f,.218f,Bone);
                Ring(.936f,.39f,Cream);
                Ring(.846f,.358f,Bone);
                Ring(.774f,.239f,Pitch);
                Ring(.671f,.147f,Ebony);
                Ring(.297f,.037f,Ebony);
                mesh.Cap(mesh.vertices.Count-n,n);
                Oval(p+forward*(.051f*w),.164f*w,.135f*w,.188f*w,Ruby,14);
                Oval(p+forward*(.158f*w)+Y*(.088f*w),.041f*w,.041f*w,.043f*w,Gilt,10);
            }

            internal void SternMask()
            {
                // Keep the original crossed swords, halo and earrings on
                // the bolt-on trophies. Work from each casting's centre.
                size=t switch {6=>.623f,7=>.757f,8=>.677f,_=>1.238f};
                seat=t switch {6=>F(0,-17.851f,1.388f),7=>F(0,-20.542f,1.55f),
                    8=>F(0,-23.31f,1.571f),_=>F(0,-26.961f,6.551f)};
                for(int k=-1;k<=1;k+=2)
                {
                    var s=k*X;
                    Orbit(F(k*.321f,-.859f,.013f),s,-Z,.291f,.221f);
                    Carve(F(k*.028f,-.892f,.139f),F(k*.299f,-1.073f,.24f),
                        F(k*.53f,-.937f,.503f),F(k*.647f,-.488f,.256f),s,.091f,.068f,Cream);
                    Stroke(F(k*.572f,-.573f,-.114f),F(k*.657f,-.977f,-.258f),
                        F(k*.263f,-.789f,-.413f),.058f,Bone);
                    if(t>=8) for(int j=0;j<5;j++)
                        Plume(F(k*.556f,-.408f,.136f-.073f*j),F(k*(.93f-.073f*j),.105f,.441f-.157f*j),
                            -Z,.093f,j%2==0 ? Gold : field,Gilt,.057f);
                }
                for(int j=-3;j<=3;j++)
                    Oval(F(j*.109f,-.708f+.011f*j*j,-.546f),.061f,.081f,.156f,Cream,16);
            }

            void Widow()
            {
                // A jaw with individual teeth, a heart-shaped nasal cavity,
                // low brow and sloped temples under a jewelled open coronet.
                var skull=F(0,.59f,.208f);
                Oval(skull,.548f,.572f,.553f,Bone,36);
                Oval(F(0,.936f,.106f),.454f,.312f,.374f,Cream,32);
                Oval(F(0,1.017f,-.187f),.326f,.231f,.205f,Walnut,24);
                Oval(F(0,.977f,-.342f),.349f,.271f,.121f,Bone,28);
                for(int k=-1;k<=1;k+=2)
                {
                    var s=k*X;
                    Orbit(F(k*.294f,1.173f,.158f),(s*.868f-Z*.497f).normalized,
                        (s*.497f+Z*.868f).normalized,.245f,.217f);
                    Oval(F(k*.414f,.959f,-.013f),.147f,.204f,.091f,Bone,20,12);
                    Carve(F(k*.06f,1.224f,.255f),F(k*.306f,1.279f,.331f),F(k*.486f,1.158f,.491f),
                        F(k*.498f,.741f,.296f),s,.085f,.082f,Cream,.53f,.53f);
                    Carve(F(k*.395f,.79f,-.018f),F(k*.428f,.82f,-.281f),F(k*.34f,.94f,-.449f),
                        F(k*.119f,1.097f,-.391f),s,.064f,.094f,Bone,1,.67f);
                    Oval(F(k*.053f,1.232f,.019f),.046f,.038f,.085f,Ebony,16);
                    Stroke(F(k*.075f,1.253f,-.016f),F(k*.03f,1.258f,.101f),F(0,1.238f,.139f),.036f,Ebony);
                    for(int j=0;j<4;j++)
                    {
                        float a=(j+.5f)*.327f;
                        var p=F(k*Sin(a)*.306f,1.006f+Cos(a)*.218f,-.134f);
                        Oval(p,.049f,.06f,.089f,Cream,14);
                        Oval(p-Y*.143f-Z*.006f,.051f,.053f,.067f,Bone,14);
                    }
                    // Trailing, overlapping primaries and shorter coverts.
                    // The sockets remain below the re-led pair of forestays.
                    var shoulder=F(k*.375f,.321f,.125f);
                    for(int j=0;j<11;j++)
                    {
                        float u=j*.1f;
                        Plume(shoulder+F(k*.067f,.071f-.19f*u,.194f-.327f*u),
                            F(k*(1.444f-.85f*u),-1.825f+.661f*u,.78f-1.445f*u),
                            s+.55f*Z,.136f,j%2==0 ? Gold : Brass,Cream,.12f);
                    }
                    for(int j=0;j<8;j++)
                    {
                        float u=j/7f;
                        Plume(shoulder+F(k*.072f,.173f,.139f-.261f*u),
                            F(k*(.819f-.363f*u),-.998f+.18f*u,.416f-.899f*u),s+.68f*Z,
                            .123f,field,Gold,.126f);
                    }
                    Oval(shoulder+s*.166f,.09f,.247f,.25f,Gold,24);
                    Oval(shoulder+s*.225f,.069f,.183f,.183f,Walnut,22);
                    Oval(shoulder+s*.278f,.046f,.114f,.139f,Ruby,18);
                    for(int j=0;j<3;j++)
                    {
                        var p=shoulder-Y*.121f+s*.028f;
                        Carve(p,p+s*.312f+Z*.235f-Y*(1.264f-.18f*j),
                            F(k*.548f,-1.261f+.18f*j,-1.491f+.177f*j),
                            F(k*.243f,-.872f+.123f*j,-.782f+.137f*j),s,.076f,.055f,
                            j==1 ? Cream : Gold,.91f,.119f,24);
                    }
                }
                var basePoint=skull+Y*.349f;
                void Band(float y,float r,float d,float h,Color32 tint)=>
                    mesh.Round(World(basePoint+Y*y),World(basePoint+Y*(y+h)),size*r,size*d,tint,48);
                Band(0,.49f,.562f,.151f,Brass);
                Band(.038f,.535f,.549f,.073f,field);
                Band(.119f,.565f,.569f,.043f,Gold);
                for(int j=0;j<12;j++)
                {
                    var n=Quaternion.AngleAxis(j*30,Y)*Z;
                    var p=basePoint+n*.514f+Y*.116f;
                    Plume(p,n*.154f+Y*(j%2==0 ? .547f : .361f),n,.135f,Gold,Gilt,.023f);
                    Oval(p+n*.049f,.072f,.072f,.086f,Gilt,14);
                    Oval(p+n*.093f,.052f,.052f,.066f,j%2==0 ? Ruby : Jade,14);
                    var tip=p+n*.154f+Y*(j%2==0 ? .547f : .361f);
                    Oval(tip,.041f,.041f,.041f,Gilt,12);
                }
            }
        }
    }
}
