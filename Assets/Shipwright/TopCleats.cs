using UnityEngine;

namespace PirateGame.Shipwright
{
    internal sealed partial class DeckCarving
    {
        // Measured at the six-sided upper shroud ends in the fitted rigs.
        // Each ship has main, fore and mizzen. Pairs are (height, station)
        // at the aftermost foot and the mast head, relative to the waist.
        static readonly Vector4[] ShroudEnds={
            new(13.759f,-3.565f,23.119f,-3.113f), new(12.717f,9.220f,21.002f,9.885f), new(10.147f,-12.635f,16.107f,-12.297f), // B4
            new(15.159f,-3.815f,25.327f,-3.385f), new(14.020f,10.130f,23.017f,10.785f), new(11.182f,-13.700f,17.635f,-13.400f), // B5
            new(17.242f,-4.150f,28.614f,-3.770f), new(15.958f,11.347f,26.015f,11.980f), new(12.732f,-15.130f,19.916f,-14.893f), // B6
            new(19.346f,-4.490f,31.932f,-4.155f), new(17.917f,12.560f,29.042f,13.175f), new(14.293f,-16.565f,22.219f,-16.382f), // B7
            new(19.222f,-4.835f,33.148f,-4.559f), new(17.634f,13.775f,29.938f,14.360f), new(13.578f,-18.015f,22.320f,-17.900f), // B8
            new(22.386f,-5.280f,38.138f,-5.073f), new(20.579f,15.280f,34.494f,15.840f), new(15.935f,-19.840f,25.792f,-19.813f), // B9
            new(15.712f,-3.550f,24.790f,-3.078f), new(14.807f,8.848f,22.899f,9.515f), new(12.588f,-12.435f,18.550f,-12.095f), // S4
            new(14.999f,-3.375f,25.075f,-2.943f), new(14.022f,10.205f,23.017f,10.855f), new(11.493f,-13.870f,18.093f,-13.578f), // S5
            new(16.768f,-3.890f,27.867f,-3.500f), new(15.705f,10.955f,25.622f,11.590f), new(12.890f,-14.645f,20.149f,-14.410f), // S6
            new(18.817f,-4.070f,31.097f,-3.730f), new(17.675f,12.215f,28.667f,12.830f), new(14.472f,-16.755f,22.482f,-16.590f), // S7
            new(19.078f,-4.495f,32.922f,-4.210f), new(17.816f,13.720f,30.218f,14.310f), new(14.152f,-18.255f,23.165f,-18.161f), // S8
            new(22.248f,-4.850f,37.923f,-4.639f), new(20.844f,15.435f,34.902f,15.990f), new(16.633f,-20.110f,26.822f,-20.108f), // S9
        };

        internal void TopCleats()
        {
            if(fleet=='P' || tier<4) return;
            int start=3*(tier-4+(fleet=='S' ? 6 : 0));
            for(int j=0;j<3;j++)
            {
                var ends=ShroudEnds[start+j];
                // Sails.py and Navios.py spread four shrouds along each side
                // of a round fighting top. The after one lands outside its rim.
                for(int sign=-1;sign<=1;sign+=2)
                {
                    float x=sign*(1.31f-.2f*j);
                    var foot=new Vector3(x,ends.x,ends.y);
                    var outward=new Vector3(x,0,-.823f).normalized;
                    Beam(foot-.43f*outward,foot+.113f*outward,.192f,.164f,Oak,.028f);
                    var head=new Vector3(sign*.219f,ends.z,ends.w);
                    ShroudEye(Vector3.Lerp(foot,head,.09f/(head.y-foot.y)));
                }
                // A bound collar takes both sides of the fan. The lower
                // mizzen is also too narrow to reach its two rope ends.
                ShroudCollar(new Vector3(0,ends.z,ends.w));
                if(j==2) ShroudCollar(new Vector3(0,ends.x-.569f,ends.y+.823f),.05f);
            }
        }

        void ShroudCollar(Vector3 head,float below=.078f) =>
            Turn(head-below*Y,.101f,.264f,Iron,HoopSection,24);

        // An open iron eye let into the timber. Run the original rope
        // through the eye, leaving the standing rig and sail bindings intact.
        void ShroudEye(Vector3 centre)
        {
            const int sides=12,cuts=6;
            for(int i=0;i<=sides;i++)
            {
                float angle=2*Mathf.PI*(i%sides)/sides;
                var radial=X*Mathf.Cos(angle)+Z*Mathf.Sin(angle);
                for(int j=0;j<cuts;j++)
                {
                    float arc=2*Mathf.PI*j/cuts;
                    var normal=radial*Mathf.Cos(arc)+Y*Mathf.Sin(arc);
                    Point(centre+.057f*radial+.018f*normal,Iron,0,normal);
                }
                if(i>0) Strip(vertices.Count-2*cuts,cuts);
            }
        }
    }
}
