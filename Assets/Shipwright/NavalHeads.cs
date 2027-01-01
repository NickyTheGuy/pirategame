using UnityEngine;
using static UnityEngine.Mathf;

namespace PirateGame.Shipwright
{
    internal sealed partial class DeckCarving
    {
        sealed partial class Figure
        {
            internal void Naval()
            {
                if(mesh.fleet=='B')
                {
                    // The three sailing brigs retain the earlier gilded lions.
                    // The first and third exhibition ships have their own birds
                    // and dolphins. Never put both sets on the same beakhead.
                    if(t<=3)
                    {
                        if(mesh.exhibitBow && t!=2)
                        {
                            seat=F(0,t==1 ? 11.718f : 17.03f,2.121f);
                            if(t==1) { size=.546f; Raptor(Gold,Bone,5); }
                            else { size=.831f; Dolphin(); }
                            return;
                        }
                        seat=F(0,t==1 ? 11.841f : t==2 ? 14.341f : 17.191f,2.288f);
                        size=.67f;
                        Lion(3+t);
                        return;
                    }
                    float length=t switch { 4=>33,5=>36,6=>40,7=>44,8=>48,_=>53 };
                    float reach=t switch { 4=>2.66f,5=>2.787f,6=>3.435f,7=>4.04f,8=>4.62f,_=>5.21f };
                    seat=F(0,length*.5f+reach,3.974f);
                    switch(t)
                    {
                        case 4: size=.867f; seat+=Z*.724f; Dolphin(); break;
                        case 5: size=1.023f; seat+=Z*.217f; Steed(Ink,Gilt); break;
                        case 7: Eagle(); break;
                        case 8: Dragon(); break;
                        default:
                            size=t==6 ? .78f : 1.698f;
                            seat=F(0,.569f*length+.9f*size,3.872f);
                            Lion(t==6 ? 7 : 10);
                            break;
                    }
                }
                else
                {
                    float length=t switch {1=>21,2=>24,3=>29,4=>32,5=>36,6=>38,7=>44,8=>48,_=>53};
                    seat=F(0,(t>=4 ? .573f : .505f)*length,t==1 ? .213f : t<4 ? 1.16f : 3.986f);
                    switch(t)
                    {
                        case 1: size=.51f; seat+=Z*.31f; Dolphin(); break;
                        case 2: size=.6f; seat+=Z*.356f; Raptor(Gold,Russet,5); break;
                        case 3: size=.766f; seat+=Z*.202f; Dolphin(); break;
                        case 4: size=.946f; seat+=Z*.624f; Raptor(Bone,Gold,8); break;
                        case 5: size=1.096f; seat+=Z*.31f; Swan(); break;
                        case 6: size=1.124f; seat+=Z*.678f; Steed(Jade,Gilt); break;
                        case 7: size=1.232f; seat+=Z*.749f; Steed(Cream,Ruby); break;
                        case 8: Castilla(); break;
                        case 9: Hispania(); break;
                    }
                }
            }

            void Dolphin()
            {
                // The arched back grows from the forward rim of the badge.
                Carve(F(0,-.493f,-.224f),F(0,-.079f,.486f),F(0,.373f,.682f),F(0,.822f,.282f),
                    X,.321f,.281f,Gold,.43f,.741f,24,18);
                Oval(F(0,.701f,.362f),.291f,.362f,.308f,Gilt,26,14);
                Oval(F(0,1.041f,.139f),.159f,.481f,.117f,Bone,24,11);
                Plume(F(0,.125f,.598f),F(0,-.421f,.373f),X,.175f,Brass,Gilt,.01f);
                for(int k=-1;k<=1;k+=2)
                {
                    var s=X*k;
                    Eye(F(k*.241f,.814f,.333f),s+Z*.242f,.071f,Brass,Ink);
                    Stroke(F(k*.192f,.734f,.196f),F(k*.179f,1.055f,.059f),F(k*.07f,1.451f,.05f),.021f,Walnut);
                    Plume(F(k*.216f,.534f,.308f),F(k*.332f,-.731f,-.507f),s,.142f,Brass,Gilt,.113f);
                    for(int j=0;j<3;j++)
                        Plume(F(k*.228f,.194f,.368f-.091f*j),F(k*.138f,-.631f-.151f*j,-.191f*j),s,
                            .096f,Gold,field,.091f);
                }
            }

            void Swan()
            {
                Oval(F(0,.146f,.04f),.39f,.719f,.424f,Gilt,28);
                Carve(F(0,.472f,.112f),F(0,1.372f,.171f),F(0,-.052f,1.252f),F(0,.91f,1.196f),
                    X,.157f,.156f,Cream,1.227f,.91f,29,16);
                Oval(F(0,.981f,1.183f),.19f,.269f,.203f,Bone,22);
                Carve(F(0,1.105f,1.202f),F(0,1.254f,1.171f),F(0,1.32f,1.046f),
                    F(0,1.493f,1.034f),X,.064f,.115f,Russet,1,.315f);
                for(int k=-1;k<=1;k+=2)
                {
                    var s=X*k;
                    Eye(F(k*.164f,1.074f,1.204f),s,.049f,Brass,Ebony);
                    for(int j=0;j<10;j++)
                    {
                        float u=j/9f;
                        Plume(F(k*.217f,.444f,.107f-u*.21f),F(k*(.37f+.192f*u),-1.204f,.85f-1.102f*u),
                            s,.121f,j%2==0 ? Cream : Bone,Gilt,.173f);
                    }
                }
            }

            void Steed(Color32 coat,Color32 crest)
            {
                // Hippocamp with a swept crest, carved snaffle and a pair of
                // gilt reins that turn back into the outer faces of the badge.
                Carve(F(0,-.401f,-.29f),F(0,.429f,-.752f),F(0,.069f,.669f),F(0,.596f,.707f),
                    X,.38f,.328f,coat,.756f,.749f,24,22);
                Oval(F(0,.594f,.639f),.317f,.381f,.432f,coat,28,-16);
                Oval(F(0,.878f,.536f),.235f,.544f,.237f,coat,26,32);
                Oval(F(0,1.247f,.284f),.217f,.236f,.186f,coat,22,22);
                Oval(F(0,1.109f,.171f),.177f,.277f,.094f,Brass,22,27);
                for(int k=-1;k<=1;k+=2)
                {
                    var s=k*X;
                    Plume(F(k*.149f,.516f,.902f),F(k*.116f,-.127f,.426f),s,.101f,coat,Gold,.042f);
                    Eye(F(k*.271f,.753f,.779f),s+Z*.193f,.071f,Gold,Ebony);
                    Stroke(F(k*.283f,.512f,.893f),F(k*.372f,.79f,.942f),F(k*.195f,.994f,.67f),.036f,Gold);
                    Oval(F(k*.164f,1.371f,.322f),.047f,.071f,.037f,Ebony,14,26);
                    Stroke(F(k*.175f,1.018f,.209f),F(k*.221f,1.263f,.109f),F(k*.07f,1.408f,.164f),.019f,Pitch);
                    for(int j=0;j<(t==7 ? 10 : 7);j++)
                    {
                        float u=j/(t==7 ? 9f : 6f);
                        Plume(F(k*.121f,.544f-.443f*u,.914f-u*.817f),
                            F(k*(.145f+.191f*u),-.736f-.497f*u,.412f-.864f*u),
                            s,.105f,j%2==0 ? crest : Gold,Gilt,.188f);
                    }
                    var bit=F(k*.196f,1.044f,.256f);
                    Oval(bit,.05f,.099f,.105f,Gilt);
                    Stroke(bit,F(k*.476f,.683f,.65f),F(k*.188f,.403f,.922f),.031f,Gold,.891f);
                    Carve(bit,F(k*.631f,.812f,-.212f),F(k*.438f,.126f,-.724f),
                        F(k*.191f,-.396f,-.199f),s,.035f,.024f,Gold,.94f,.901f,21);
                    for(int j=0;j<t-3;j++)
                        Plume(F(k*.281f,.303f,.201f-j*.085f),F(k*.188f,-.547f,-.113f-.13f*j),s,.083f,crest,Gilt);
                }
            }

            void Lion(int locks)
            {
                // Build on the existing lion block. The short watch lions
                // have the same socket but a shorter muzzle than the royals.
                bool watch=t<=3;
                if(watch) seat-=Z*(t==2 ? .146f : .192f)+Y*.079f;
                Oval(F(0,.536f,.168f),.528f,.533f,.506f,Gold,28);
                Oval(F(0,.826f,-.251f),.329f,.297f,.143f,Brass,22);
                Oval(F(0,.905f,-.166f),.323f,.304f,.104f,Ebony,20);
                for(int k=-1;k<=1;k+=2)
                {
                    var s=k*X;
                    Oval(F(k*.202f,.963f,-.012f),.259f,.243f,.195f,Gilt,24);
                    Eye(F(k*.328f,.912f,.293f),s+Z*1.31f,.112f,Pitch,t>=6 ? Jade : Honey);
                    Carve(F(k*.083f,1.052f,.341f),F(k*.316f,1.095f,.451f),F(k*.567f,.739f,.571f),
                        F(k*.494f,.43f,.39f),s,.079f,.091f,Brass);
                    for(int j=0;j<locks;j++)
                    {
                        float u=j/(locks-1f);
                        var p=F(k*(.386f+.133f*Sin(PI*u)),.479f-.181f*u,.61f-.887f*u);
                        var v=F(k*(.248f+.129f*Sin(PI*u)),-.656f-.402f*Sin(PI*u),.276f-.9f*u);
                        Plume(p,v,s,.148f,j%2==0 ? Brass : Gold,Gilt,.186f);
                        if(t>=6) Plume(p+Z*.237f,v*.669f-Y*.122f,s,.114f,j%2==0 ? Gold : Honey,Gilt,.171f);
                    }
                    for(int j=0;j<3;j++)
                    {
                        var root=F(k*(.31f+.036f*j),1.141f-.055f*j,.012f-.033f*j);
                        Stroke(root,F(k*.523f,1.056f,-.066f-.086f*j),F(k*.568f,.651f,-.254f-.121f*j),.018f,Bone);
                    }
                    if(t>=6)
                        Stroke(F(k*.273f,1.02f,-.133f),F(k*.268f,1.167f,-.256f),
                            F(k*.274f,1.217f,-.321f),.046f,Cream);
                }
                Oval(F(0,1.16f,.11f),.187f,.102f,.101f,Ebony,22);
                Stroke(F(0,1.214f,.126f),F(0,1.253f,.029f),F(0,1.174f,-.154f),.026f,Pitch);
            }

            void Eagle()
            {
                for(int k=-1;k<=1;k+=2)
                {
                    var s=X*k;
                    Eye(F(k*.36f,.749f,.355f),s+Z*.77f,.089f,Brass,Ebony);
                    Stroke(F(k*.148f,.904f,.25f),F(k*.291f,1.241f,.273f),
                        F(k*.062f,1.322f,.015f),.032f,Pitch);
                    for(int j=0;j<9;j++)
                    {
                        float u=j/8f;
                        Plume(F(k*.327f,.563f,.54f-u*.662f),F(k*.216f,-.845f,-.021f-.567f*u),
                            s,.108f,j%2==0 ? Bone : Cream,Gold,.133f);
                        Plume(F(k*.436f,-.047f,.266f-u*.526f),
                            F(k*.392f,-1.499f,.733f-1.513f*u),s,.169f,j%2==0 ? Gold : Brass,Gilt,.217f);
                    }
                    Oval(F(k*.63f,-.228f,-.055f),.15f,.252f,.242f,Gold);
                    Oval(F(k*.733f,-.214f,-.066f),.087f,.153f,.156f,field);
                }
            }

            void Dragon()
            {
                for(int k=-1;k<=1;k+=2)
                {
                    var s=X*k;
                    Eye(F(k*.525f,.679f,.887f),s+Z,.122f,Gold,Ruby);
                    Carve(F(k*.147f,.53f,1.114f),F(k*.538f,.303f,1.347f),
                        F(k*.722f,-.416f,1.594f),F(k*.67f,-1.202f,1.782f),s,.134f,.137f,Gilt,1,.032f,21);
                    for(int j=0;j<7;j++)
                    {
                        float u=j/6f;
                        Plume(F(k*.444f,.477f,1.056f-.659f*u),
                            F(k*.47f,-1.073f,.398f-1.206f*u),s,.117f,j%2==0 ? Jade : Gold,Gilt,.173f);
                    }
                    for(int j=0;j<6;j++)
                        Plume(F(k*.346f,1.479f-j*.134f,.469f),F(k*.099f,-.253f,-.186f),s,.084f,Brass,Gilt,.047f);
                    Stroke(F(k*.231f,1.673f,.583f),F(k*.439f,1.42f,.744f),F(k*.45f,.635f,.68f),.044f,Brass);
                    for(int j=0;j<9;j++)
                        Plume(F(k*.364f,-.036f-.117f*j,.596f-.118f*j),F(k*.184f,-.434f,.069f),
                            s,.131f,j%2==0 ? Ink : Jade,Gold,.117f);
                }
            }

            void Castilla()
            {
                // Retain the original full-body leap and its asymmetrical paws.
                for(int k=-1;k<=1;k+=2)
                {
                    var s=k*X;
                    for(int j=0;j<4;j++)
                    {
                        var p=F(k*(.414f+.025f*j),1.763f-.037f*j,.443f-.039f*j);
                        Carve(p,p+s*.277f+Y*.062f,F(k*.836f,1.349f,.288f-j*.137f),
                            F(k*.847f,1.006f,.071f-j*.188f),s,.026f,.024f,Cream);
                    }
                    for(int j=0;j<9;j++)
                    {
                        float u=j/8f;
                        var p=F(k*(.514f+.192f*Sin(PI*u)),.926f,1.204f-1.168f*u);
                        Plume(p,F(k*.326f,-1.334f,.34f-u*.981f),s,.121f,
                            j%3==0 ? Russet : Brass,Gilt,.279f);
                    }
                    var claw=F(k*.506f,1.413f,k>0 ? -.558f : -.929f);
                    for(int j=0;j<4;j++)
                        Plume(claw+F(k*.12f,-j*.073f,-j*.075f),F(k*.15f,-.428f,-.191f),
                            s,.084f,Brass,Gilt,.066f);
                    // Rosette fastenings on the original castle badges.
                    for(int j=0;j<12;j++)
                    {
                        float a=2*PI*j/12;
                        var p=F(k*.887f,-1.219f+.497f*Cos(a),-.516f+.497f*Sin(a));
                        Oval(p,.045f,.039f,.039f,Gilt,12);
                    }
                }
            }

            void Hispania()
            {
                // Embroider the actual wind folds of the mantle. The fitted
                // pearls and acanthus leaves follow Mascarones.py's surface.
                seat+=F(0,.334f,-.616f);
                for(int k=-1;k<=1;k+=2)
                {
                    var s=k*X;
                    Vector3 Robe(float u,float v)
                    {
                        float high=1.33f-1.559f*u+.514f*Sin(3.7f*u);
                        float low=.88f-3.079f*Sin(u*1.808f)+.423f*u*u+.221f*Sin(11*u);
                        float fold=.097f*Sin(19*v+3.156f*u)+.088f*Cos(8.792f*u+17*v);
                        return F(k*(.388f+.213f*u+1.023f*Sin(u*2.118f)+fold+.332f*v*u+.27f*u*u*u),
                            .172f-u*(4.286f+.288f*Sin(v*PI*3))+.083f*Cos(v*7),Lerp(high,low,v));
                    }
                    for(int j=0;j<21;j++)
                    {
                        float u=.107f+.041f*j;
                        var p=Robe(u,.134f)+s*.021f;
                        Oval(p,.043f,.045f,.044f,j%3==0 ? Jade : Gilt,12);
                        var a=Robe(u,.861f)+s*.012f;
                        var b=Robe(u+.024f,j%2==0 ? .713f : .769f)+s*.014f;
                        Plume(a,b-a,s,.059f,j%2==0 ? Gold : Brass,Cream,.055f);
                    }
                    // Raised pauldrons below the existing helmet and mantle.
                    for(int j=0;j<6;j++)
                    {
                        float a=PI*j/5;
                        Plume(F(k*(.526f+.196f*Cos(a)),.666f+.083f*Sin(a),1.268f+.147f*Sin(a)),
                            F(k*(.193f+.064f*Cos(a)),.117f,-.396f-.151f*Sin(a)),
                            Z,.092f,Gold,Gilt,.079f);
                    }
                }
            }
        }
    }
}
