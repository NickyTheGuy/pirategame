using UnityEngine;

namespace PirateGame.Shipwright
{
    // Red Jackal has a pair of bucket stations abreast of the foot of
    // the companionway. The catches are on the hull side of the walking
    // bounds. A shallow fall takes the stream to a covered outboard slit.
    internal static class JackalScuppers
    {
        const float Abeam=1.21f, Offset=.218f, Bottom=-1.375f;

        internal static Transform Fit(Transform deck,BreachView.Kit kit)
        {
            var pair=new GameObject("Jackal bailing scuppers").transform;
            pair.SetParent(deck,false);
            for(int side=-1;side<=1;side+=2)
            {
                var frame=new GameObject(side<0 ? "Port catch" : "Starboard catch").transform;
                frame.SetParent(pair,false);
                frame.localPosition=new Vector3(side*1.976f,Bottom,Abeam-side*Offset);
                frame.localRotation=Quaternion.Euler(0,side*90,0);
                Transform Member(string name,Material paint,float x,float y,float z,
                    float width,float height,float depth,float angle=0)
                {
                    var piece=BreachView.Piece(frame,name,paint,new Vector3(x,y,z),
                        new Vector3(width,height,depth));
                    piece.localRotation=Quaternion.Euler(angle,0,0);
                    return piece;
                }
                Member("Fall",kit.Plank,0,-.027f,.332f,.502f,.04f,.678f,3);
                Member("Tarred lining",kit.Shadow,0,-.006f,.342f,.436f,.011f,.66f,3);
                Member("Lip",kit.Plank,0,.028f,0,.509f,.079f,.033f);
                Member("Iron binding",kit.Iron,0,.067f,0,.516f,.016f,.038f);
                Member("Flap",kit.Shadow,0,.043f,.53f,.44f,.139f,.045f);
                Member("Sill",kit.Plank,0,.122f,.56f,.515f,.041f,.186f);
                Member("Hinge",kit.Iron,0,.106f,.473f,.397f,.023f,.028f);
                for(int s=-1;s<=1;s+=2)
                {
                    Member("Cheek",kit.Plank,s*.236f,.025f,.327f,.035f,.119f,.646f);
                    Member("Knee",kit.Plank,s*.188f,-.135f,.41f,.051f,.059f,.406f,26);
                    Member("Clasp",kit.Iron,s*.193f,.028f,-.017f,.041f,.085f,.012f);
                    BreachView.Piece(frame,"Clench",kit.Split,new Vector3(s*.193f,.029f,-.023f),
                        new Vector3(.018f,.018f,.011f),0,PrimitiveType.Sphere);
                }
                for(int i=-2;i<=2;i++)
                    Member("Grating",kit.Iron,i*.074f,.046f,.49f,.012f,.108f,.018f);
            }
            return pair;
        }

        // Use the same deck coordinates for local, remote and hired hands.
        // Bailing from other parts of a hold is still legal. Do not steer
        // water across the room, through another worker or behind the camera.
        internal static Vector3 Catch(DeckSession deck,Vector3 feet,Vector3 forward)
        {
            if(!deck || !deck.OnJackal || !VoyageMotion.Available) return default;
            var p=deck.transform.InverseTransformPoint(feet);
            float side=Mathf.Sign(p.x);
            if(Mathf.Abs(p.y-DeckLayout.Hold)>.18f || Mathf.Abs(Mathf.Abs(p.x)-1.1f)>.338f ||
                Mathf.Abs(p.z-Abeam)>.343f || Vector3.Dot(forward,deck.transform.right)*side<.80f) return default;
            return deck.transform.TransformPoint(side*2.269f,Bottom-.012f,Abeam-side*Offset);
        }
    }
}
