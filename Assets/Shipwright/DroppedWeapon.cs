using PG.Enemy1710;
using PirateGame.Gunnery;
using UnityEngine;

namespace PirateGame.Shipwright
{
    internal sealed partial class PirateModel
    {
        DroppedWeapon dropped;

        internal bool WeaponOnDeck => dropped!=null && dropped.Visible;

        void LoseWeapon(in CharacterHealth health,Vector3 feet,PatrolRange range,int ship,
            Transform playerFrame,FirearmView display)
        {
            // Reuse the original prop. No pickup, rigidbody, inventory
            // change, second weapon or additional network message.
            EnemyWeapon held=display?.Carried;
            if(uniform) held=uniform.Held;
            else if(!held && pirate && pirate.Gear.DrawingBlade && pirate.Gear.Blade)
                held=pirate.Gear.Blade.GetComponent<EnemyWeapon>();
            bool release=held && held.parts!=null && Root.parent && held.gameObject.activeInHierarchy;
            if(release)
            {
                dropped??=new DroppedWeapon();
                var travel=playerFrame ? playerFrame.InverseTransformDirection(health.Travel) : health.Travel;
                dropped.Release(held,Root,feet,travel,range,ship,Recruit,playerFrame,HomeDeck);
                if(!uniform) pirate.Gear.LostGrip=true;
            }
            if(uniform)
            {
                StandDown();
                if(release) held.gameObject.SetActive(true);
            }
        }

        void RecoverWeapon()
        {
            if(dropped==null) return;
            dropped.Restore(uniform);
            if(!uniform && pirate) pirate.Gear.LostGrip=false;
        }

        sealed class DroppedWeapon
        {
            Transform item,holder;
            Vector3 grip;
            Quaternion orientation;
            internal bool Visible => item && item.gameObject.activeInHierarchy;
            Vector3 size,centre,half,start,finish;
            Quaternion initial,rest;
            float land,sign;
            const float Gravity=9.81f, Lift=.69f;

            // Evaluate in the falling sailor's parent deck. The sea can
            // pitch and roll under both the weapon and the body during flight.
            internal void Release(EnemyWeapon weapon,Transform actor,Vector3 feet,Vector3 travel,
                PatrolRange range,int ship,int id,Transform playerFrame,DeckSession voyage)
            {
                item=weapon.transform;
                holder=item.parent;
                grip=item.localPosition;
                orientation=item.localRotation;
                size=item.localScale;
                var deck=actor.parent;
                initial=Quaternion.Inverse(deck.rotation)*item.rotation;
                var bounds=GripBounds(weapon);
                float scale=item.lossyScale.x/deck.lossyScale.x;
                centre=bounds.center*scale;
                half=bounds.extents*scale;
                start=deck.InverseTransformPoint(item.position)+initial*centre;
                item.SetParent(actor,true);
                sign=(id&1)==0 ? 1 : -1;

                // Prefer the side the weapon was already on. Turn the
                // long axis along a clear stretch of planks near the feet.
                Vector3 direction=Vector3.ProjectOnPlane(start-feet,Vector3.up);
                if(direction.sqrMagnitude<.01f) direction=actor.localRotation*Vector3.right*sign;
                direction=(direction.normalized+.23f*travel).normalized;
                if(direction.sqrMagnitude<.5f) direction=Vector3.forward;
                var axis=direction;
                bool clear=false;
                for(int i=0;i<8;i++)
                {
                    axis=Quaternion.Euler(0,(i%2==0 ? 1 : -1)*((i+1)/2)*43*sign,0)*direction;
                    clear=playerFrame ? RoomToFall(playerFrame.position,playerFrame.rotation*axis,null,-1,voyage) :
                        RoomToFall(feet,axis,range,ship,voyage);
                    if(clear) break;
                }
                if(!clear) axis=direction;
                float length=Mathf.Max(half.z,.16f);
                finish=feet+axis*(clear ? Mathf.Min(.77f,1.25f-length) : .26f);
                finish.y=feet.y+half.x+.004f;
                var forward=Quaternion.Euler(0,sign*(clear && length<.62f ? 23 : 4),0)*axis;
                if(Vector3.Dot(initial*Vector3.forward,forward)<-.14f) forward=-forward;
                rest=Quaternion.LookRotation(forward,sign*Vector3.Cross(forward,Vector3.up));
                land=(Lift+Mathf.Sqrt(Lift*Lift+2*Gravity*Mathf.Max(0,start.y-finish.y)))/Gravity;
            }

            static Bounds GripBounds(EnemyWeapon weapon)
            {
                var box=new Bounds(Vector3.zero,Vector3.one*.026f);
                var matrix=weapon.transform.worldToLocalMatrix;
                foreach(var piece in weapon.parts)
                {
                    if(!piece || !piece.sharedMesh) continue;
                    var m=matrix*piece.transform.localToWorldMatrix;
                    var b=piece.sharedMesh.bounds;
                    for(int i=0;i<8;i++)
                    {
                        var corner=new Vector3((i&1)==0 ? b.min.x : b.max.x,(i&2)==0 ? b.min.y : b.max.y,
                            (i&4)==0 ? b.min.z : b.max.z);
                        box.Encapsulate(m.MultiplyPoint3x4(corner));
                    }
                }
                return box;
            }

            internal void Place(Transform actor,float age)
            {
                if(!item) return;
                float elapsed=Mathf.Max(0,age-.027f);
                float phase=Mathf.Clamp01(elapsed/land);
                float bounce=Mathf.Clamp01((elapsed-land)/.21f);
                float skip=4*bounce*(1-bounce);
                float slide=phase*.91f+.09f*bounce*(2-bounce);
                Vector3 p=Vector3.Lerp(start,finish,slide);
                var spin=Quaternion.Slerp(initial,rest,phase)*
                    Quaternion.Euler(0,0,sign*(Mathf.Sin(phase*Mathf.PI)*73+17*skip));
                // Support the actual oriented bounds through the tumble so
                // a long bayonet or an axe head cannot sweep through the deck.
                Vector3 up=Quaternion.Inverse(spin)*Vector3.up;
                float rim=Mathf.Abs(up.x)*half.x+Mathf.Abs(up.y)*half.y+Mathf.Abs(up.z)*half.z;
                p.y=Mathf.Max(finish.y-half.x+rim,start.y+elapsed*(Lift-.5f*Gravity*elapsed))+.05f*skip;
                var deck=actor.parent;
                item.SetPositionAndRotation(deck.TransformPoint(p-spin*centre),deck.rotation*spin);
            }

            internal void Restore(bool stowed)
            {
                if(!item) return;
                if(stowed) item.gameObject.SetActive(false);
                item.SetParent(holder,false);
                item.localScale=size;
                item.SetLocalPositionAndRotation(grip,orientation);
                item=null;
            }
        }
    }
}
