using UnityEngine;

namespace PirateGame.Shipwright
{
    // The shelf above each box is self-supporting. Taking a lower crate first
    // must never leave a chest suspended above the floor.
    internal static class CargoRack
    {
        internal static Transform Build(Transform parent,ShipFinish finish)
        {
            var root=new GameObject("Prize rack").transform;
            root.SetParent(parent,false);
            void Beam(float x,float y,float z,float w,float h,float d,string paint) =>
                BoardingView.Bar(root,new Vector3(x,y,z),new Vector3(w,h,d),finish.Paint(paint));
            for(int j=0;j<2;j++)
            {
                float y=j*PrizeHold.Shelf;
                Beam(0,y+.0275f,0,2.6f,.055f,.655f,"Teak");
                Beam(0,y+.025f,.329f,2.6f,.037f,.012f,"Ash");
                for(int i=-1;i<=1;i++)
                {
                    float x=i*PrizeHold.Pitch;
                    Beam(x,y+.026f,.338f,.113f,.040f,.009f,"Brass");
                    Beam(x,y+.265f,-.336f,.071f,.52f,.045f,"Oak");
                }
            }
            for(int i=-1;i<=1;i+=2)
                for(int j=-1;j<=1;j+=2)
                {
                    Beam(i*1.295f,.69f,j*.29f,.05f,1.38f,.07f,"Oak");
                    Beam(i*1.295f,1.35f,j*.29f,.061f,.071f,.082f,"Iron");
                }
            Beam(0,1.29f,-.336f,2.62f,.094f,.046f,"Teak");
            Beam(0,.61f,-.336f,2.62f,.094f,.046f,"Teak");
            return root;
        }
    }
}
