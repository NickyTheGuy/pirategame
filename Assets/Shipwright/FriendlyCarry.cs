using PG.Enemy1710;
using UnityEngine;

namespace PirateGame.Shipwright
{
    // The waist and shoulder frames are taken from the same skeleton as the
    // coat. Store the neutral rotations before the driver starts turning them.
    internal sealed class FriendlyCarry
    {
        readonly Transform root,hips,chest,shoulderPin;
        internal const float CatchStock=.472f;
        readonly Quaternion beltBind,strapBind;
        readonly float scale;
        internal WeaponKit Kit { get; private set; }
        internal Transform Blade { get; private set; }
        internal bool AtRest { get; private set; }
        Vector3 restPoint;
        Quaternion restAngle;
        internal Pose LastRest => new(root.TransformPoint(restPoint),root.rotation*restAngle);
        internal bool DrawingBlade;
        internal bool LostGrip;
        readonly Slot pistol=new(),sword=new(),rifle=new();
        Transform scabbard,holster,sling,keeper;
        PG.CrewBases1710.PistolSling cases;
        float carry=-1;
        internal bool Reaching => (AtRest || hanging) && carry>0;
        bool hanging;
        float stair;
        internal float Unslung=>Mathf.Lerp(carry,Mathf.Min(carry,.525f),stair);
        internal Transform Stock => rifle.prop.transform;
        internal Transform Belt => holster;
        internal Transform Sheath => scabbard;
        internal Transform BeltPistol => pistol.prop.transform;
        internal float CarryWeight { get; private set; }
        const float LowerSeconds=.65f;
        float lowering,startCradle;
        Vector2 startSlide;
        Pose shoulder;

        internal void Lower(Transform grip,float cradle,Vector2 slide)
        {
            // Store the last rendered grip in sailor space so the feet and
            // deck remain free to turn throughout the transfer.
            shoulder=new Pose(root.InverseTransformPoint(grip.position),Quaternion.Inverse(root.rotation)*grip.rotation);
            startCradle=cradle;
            startSlide=slide;
            lowering=1;
        }

        sealed class Slot
        {
            Item kind;
            internal EnemyWeapon prop;
            internal Transform Fit(Item item,Transform parent,float scale)
            {
                if(kind==item) return prop ? prop.transform : null;
                if(prop)
                {
                    prop.gameObject.SetActive(false);
                    Object.Destroy(prop.gameObject);
                }
                kind=item;
                prop=null;
                if(item==Item.Empty) return null;
                prop=WeaponKit.Mount(item,parent,true);
                prop.transform.localScale=Vector3.one*scale;
                return prop.transform;
            }
        }

        internal FriendlyCarry(Transform root,Transform hips,Transform chest,Transform pin)
        {
            this.root=root;
            this.hips=hips;
            this.chest=chest;
            shoulderPin=pin;
            beltBind=Quaternion.Inverse(hips.rotation)*root.rotation;
            strapBind=Quaternion.Inverse(chest.rotation)*root.rotation;
            scale=1/PirateModel.BodyScale;
        }

        internal void Equip(WeaponKit kit)
        {
            if(kit.Musket!=Kit.Musket)
            {
                carry=-1;
                stair=0;
                lowering=0;
            }
            Kit=kit;
            pistol.Fit(kit.Pistol,root,WeaponKit.PistolScale*scale);
            Blade=sword.Fit(kit.Cutlass,root,scale);
            rifle.Fit(kit.Musket,root,scale);
            void Leather(ref Transform piece,WeaponLeather.Fit fit,bool active,float size)
            {
                if(!piece && active)
                {
                    piece=WeaponLeather.Make(fit,root);
                    piece.localScale=Vector3.one*size;
                }
                if(piece && piece.gameObject.activeSelf!=active) piece.gameObject.SetActive(active);
            }
            Leather(ref scabbard,WeaponLeather.Fit.Scabbard,Blade || kit.BladeDrawn,scale);
            Leather(ref holster,WeaponLeather.Fit.Holster,pistol.prop || kit.BeltDrawn,scale*WeaponKit.PistolScale);
            Leather(ref sling,WeaponLeather.Fit.Sling,rifle.prop,scale);
            Leather(ref keeper,WeaponLeather.Fit.Keeper,rifle.prop,scale);
        }

        // Keep the sword behind the thigh when the knee comes up. The pistol
        // rides on the opposite hip, clear of the lowest bandolier case.
        internal void Pose(bool free,bool coat,float crouch,bool bandolier,float transfer=-1,bool pocket=false,bool struck=false,float narrow=0,bool below=false,WatchIdle idle=default)
        {
            var belt=hips.rotation*beltBind;
            float width=coat ? .254f : .219f;
            if(pistol.prop || Kit.BeltDrawn)
            {
                holster.SetPositionAndRotation(hips.position+belt*new Vector3(width,.091f,-.025f),
                    belt*Quaternion.Euler(109+18*crouch,-6,4));
                if(pistol.prop) pistol.prop.transform.SetPositionAndRotation(holster.position,holster.rotation);
            }
            if(Blade || Kit.BladeDrawn)
            {
                scabbard.SetPositionAndRotation(hips.position+belt*new Vector3(-width,.10f,.08f),
                    belt*Quaternion.Euler(131+25*crouch,9,5));
                if(Blade && !DrawingBlade && !LostGrip) Blade.SetPositionAndRotation(scabbard.position,scabbard.rotation);
            }
            // Staggering with a gun already at port frees the support
            // hand to brace. Keep the stock in the other hand, including
            // the first frames of the forced step. Do not draw a slung gun.
            bool brace=struck && carry>=.52f && !Kit.BeltDrawn && !Kit.BladeDrawn;
            AtRest=rifle.prop && !DrawingBlade && (brace || !Kit.Busy && free);
            hanging=rifle.prop && !AtRest && pocket && carry>0 && !DrawingBlade;
            if(!AtRest) lowering=0;
            CarryWeight=0;
            if(!rifle.prop) return;
            // Sweep around the outside of the right shoulder. Reversing a
            // short action retraces the arc instead of restarting the transfer.
            float goal=brace ? .562f : AtRest ? 1 : 0;
            float speed=brace ? 1.29f : AtRest ? 1.72f : 2.8f;
            carry=transfer>=0 ? transfer : carry<0 ? goal : Mathf.MoveTowards(carry,goal,Time.deltaTime*speed);
            stair=Mathf.MoveTowards(stair,AtRest && !brace ? narrow : 0,Time.deltaTime*(AtRest ? 2.62f : 4.25f));
            bool strapped=carry<.532f;
            if(keeper.gameObject.activeSelf!=strapped) keeper.gameObject.SetActive(strapped);
            if(sling.gameObject.activeSelf!=strapped) sling.gameObject.SetActive(strapped);
            var across=chest.rotation*strapBind;
            var frame=Quaternion.Slerp(root.rotation,across,.73f-.32f*crouch);
            float breath=Mathf.Sin(Time.time*1.84f);
            // Keep the lock beside the ribs. When cases are worn, bring
            // the cuff over their mouths instead of reaching around them.
            float depth=coat ? .275f : .253f;
            Vector3 front;
            Quaternion low;
            if(bandolier)
            {
                if(!cases) cases=root.GetComponent<PG.CrewBases1710.PistolSling>();
                // The two inward-facing pistols leave a gap for the cuff.
                // The other cuts carry a case farther out along the ribs.
                bool pair=cases && cases.Capacity==2;
                bool broad=cases && cases.Capacity==4;
                float up=1-crouch;
                float lift=Mathf.Lerp(broad ? .146f : .121f,broad ? .18f : pair ? .105f : .155f,up);
                lift+=(pair ? .272f : .30f)*up*crouch+.004f*breath;
                front=frame*new Vector3(.152f+(pair ? .122f : .088f)*up,lift,
                    depth+.128f-(pair ? .055f : .048f)*up+.048f*up*crouch);
                low=frame*Quaternion.Euler(-20-(pair ? 10 : 14)*up-1.1f*breath,
                    -91+(pair ? 24 : 12)*up,12+(pair ? 4 : -5)*up);
            }
            else
            {
                front=frame*new Vector3(.152f,-.10f+.196f*crouch+.004f*breath,depth+.013f*crouch);
                low=frame*Quaternion.Euler(-37+17*crouch-1.1f*breath,-80-11*crouch,0);
            }
            if(AtRest && idle.Survey!=0)
            {
                float relax=Mathf.Abs(idle.Survey);
                front+=frame*new Vector3(.018f,-.061f,.016f)*relax;
                low*=Quaternion.Euler(-6*relax,5*relax,-16*relax);
            }
            if(AtRest && idle.Inspect>0)
            {
                front+=frame*new Vector3(-.046f,.129f,.039f)*idle.Inspect;
                low*=Quaternion.Euler(10*idle.Inspect,-6*idle.Inspect,19*idle.Roll);
            }
            var back=across*new Vector3(-.181f,-.411f,coat ? -.226f : -.201f);
            var high=across*Quaternion.Euler(-57,90,88);
            float t=Mathf.SmoothStep(0,1,carry);
            float arc=4*t*(1-t);
            var point=chest.position+Vector3.Lerp(back,front,t)+frame*new Vector3(.467f,.128f,0)*arc;
            // The port and sling rotations are close to antipodal. Choose
            // the outside arc explicitly. A single Slerp changes sides when
            // the two shoulders twist through the half turn on a moving deck.
            float turn=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.084f,.51f,carry));
            var upright=frame*Quaternion.Euler(-81,-5,9);
            var angle=Quaternion.Slerp(high,upright,turn);
            float settle=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.526f,.99f,carry));
            angle=Quaternion.Slerp(angle,low,settle);
            point-=across*Vector3.forward*(.139f*4*turn*(1-turn));
            // Lift the swivel over the outside shoulder. Reaching behind
            // the waist while the sling is still taut folds the wrist
            // back under the small of the stock. The keeper takes the
            // weight until the trigger hand comes around the side.
            float hoist=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.149f,.461f,carry))*
                Mathf.SmoothStep(1,0,Mathf.InverseLerp(.461f,.774f,carry));
            point+=frame*new Vector3(.024f,.134f,.072f)*hoist;
            if(Reaching)
            {
                lowering=Mathf.MoveTowards(lowering,0,Time.deltaTime/LowerSeconds);
                CarryWeight=Mathf.SmoothStep(1,0,lowering);
                if(lowering>0)
                {
                    float w=CarryWeight;
                    var outboard=root.TransformDirection(.056f,0,.042f)*(1-startCradle);
                    // Lift the heel off the bandolier before passing it
                    // across the chest. Both endpoints stay at their sockets.
                    float release=Mathf.InverseLerp(0,.024f,w);
                    float lift=release*(2-release)*
                        Mathf.SmoothStep(1,0,Mathf.InverseLerp(.096f,.29f,w));
                    point=Vector3.Lerp(root.TransformPoint(shoulder.position),point,w)+outboard*(4*w*(1-w))
                        +root.rotation*new Vector3(.009f*4*w*(1-w),0,.089f*lift);
                    angle=Quaternion.Slerp(root.rotation*shoulder.rotation,angle,w);
                }
            }
            if(stair>0)
            {
                float v=Mathf.SmoothStep(0,1,stair)*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.04f,.49f,carry));
                var ready=root.position+root.rotation*new Vector3(.37f,1,.17f);
                float under=below ? .09f : 0;
                point=Vector3.Lerp(point,ready,v)+(root.right*.047f-root.forward*under)*(4*v*(1-v));
                angle=Quaternion.Slerp(angle,root.rotation*Quaternion.Euler(-81,-5,9),v);
            }
            Stock.SetPositionAndRotation(point,angle);
            if(AtRest)
            {
                restPoint=rifle.prop.transform.localPosition;
                restAngle=rifle.prop.transform.localRotation;
            }
            if(strapped)
            {
                sling.SetPositionAndRotation(point,angle);
                // The upper swivel stays on the shoulder until the palm
                // takes the weight. Fold the tab back into the swivel,
                // leaving the rest of the lift to the trigger hand.
                var swivel=point+angle*new Vector3(0,-.012f,.498f);
                var pin=shoulderPin.position+across*new Vector3(-.056f,.077f,-.069f);
                float loose=Mathf.SmoothStep(1,0,Mathf.InverseLerp(CatchStock,.528f,carry));
                // The two keepers fold flush along the wood as the sling
                // goes slack. Do not pop both brass bands out of the shot.
                float band=Mathf.SmoothStep(1,.011f,Mathf.InverseLerp(.422f,.532f,carry));
                sling.localScale=new Vector3(band,band,1)*scale;
                var length=pin-swivel;
                var up=Vector3.ProjectOnPlane(across*Vector3.up,length);
                if(up.sqrMagnitude<.0001f) up=across*Vector3.forward;
                keeper.SetPositionAndRotation(swivel,length.sqrMagnitude>.00001f ?
                    Quaternion.LookRotation(length,up) : angle);
                keeper.localScale=new Vector3(1,1,Mathf.Max(.001f,length.magnitude*loose))*scale;
            }
        }

        internal HandHold Hold(bool right)
        {
            if(right && CarryWeight==1) return new HandHold(HandShape.Carry,Stock);
            var hand=new HandHold(right ? HandShape.Musket : HandShape.Support,Stock);
            if(right) hand.Cradle(Stock,Mathf.SmoothStep(startCradle,1,Mathf.InverseLerp(.06f,.94f,CarryWeight)));
            if(lowering>0)
                hand.wrist+=Stock.forward*((right ? startSlide.x : startSlide.y)*(1-CarryWeight));
            return hand;
        }

        internal void Inspect(Matrix4x4 model,UnityEngine.Rendering.CommandBuffer draw,Material shader,MaterialPropertyBlock props)
        {
            void Show(Transform piece)
            {
                if(!piece || !piece.gameObject.activeSelf) return;
                var mesh=piece.GetComponent<MeshFilter>().sharedMesh;
                var materials=piece.GetComponent<MeshRenderer>().sharedMaterials;
                for(int i=0;i<materials.Length;i++)
                {
                    props.SetVector("_Paint",materials[i].color);
                    props.SetTexture("_MainTex",materials[i].mainTexture);
                    draw.DrawMesh(mesh,model*piece.localToWorldMatrix,shader,i,0,props);
                }
            }
            Show(holster);
            Show(scabbard);
            Show(sling);
            Show(keeper);
        }
    }
}
