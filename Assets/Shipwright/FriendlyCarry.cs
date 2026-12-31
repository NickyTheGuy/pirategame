using PG.Enemy1710;
using UnityEngine;

namespace PirateGame.Shipwright
{
    // The waist and shoulder frames are taken from the same skeleton as the
    // coat. Store the neutral rotations before the driver starts turning them.
    internal sealed class FriendlyCarry
    {
        readonly Transform root,hips,chest,shoulderPin,leftKnee;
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
        float stair,rollWeight;
        float caseClearance;
        internal Vector3 SupportElbow=>new(-.36f-caseClearance*1.32f,-1,-.93f);
        internal float Unslung=>Mathf.Lerp(carry,Mathf.Min(carry,.525f),liftSupport ? Mathf.Min(1,stair*2.66f) : stair);
        bool liftSupport;
        internal Transform Stock => rifle.prop.transform;
        internal Transform Belt => holster;
        internal Transform Sheath => scabbard;
        internal Transform BeltPistol => pistol.prop.transform;
        internal float CarryWeight { get; private set; }
        const float LowerSeconds=.65f;
        float lowering,startCradle;
        Vector2 startSlide;
        Pose shoulder,loader;
        bool interrupted;

        internal void Lower(Transform grip,float cradle,Vector2 slide,Transform freeHand)
        {
            // Store the last rendered grip in sailor space so the feet and
            // deck remain free to turn throughout the transfer.
            shoulder=new Pose(root.InverseTransformPoint(grip.position),Quaternion.Inverse(root.rotation)*grip.rotation);
            startCradle=cradle;
            startSlide=slide;
            interrupted=freeHand;
            if(interrupted)
                loader=new Pose(root.InverseTransformPoint(freeHand.position),Quaternion.Inverse(root.rotation)*freeHand.rotation);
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

        internal FriendlyCarry(Transform root,Transform hips,Transform chest,Transform pin,Transform knee)
        {
            this.root=root;
            this.hips=hips;
            this.chest=chest;
            shoulderPin=pin;
            leftKnee=knee;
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
            if(kit.Pistol!=Kit.Pistol) rollWeight=0;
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

        // A fallen sailor can roll onto the belt. Pivot at the hanger
        // instead of driving the tip of the sheath through the deck.
        // The actor's floor follows the ship, even on the lower deck.
        void SetLeather(Transform piece,Vector3 point,Quaternion turn,float reach,float radius,float pressure=0)
        {
            var up=root.up;
            float height=Vector3.Dot(point-root.position,up);
            if(height<reach+radius)
            {
                if(height<radius)
                {
                    point+=up*(radius-height);
                    height=radius;
                }
                var axis=turn*Vector3.forward;
                float slope=Vector3.Dot(axis,up);
                float limit=(radius-height)/reach;
                if(slope<limit)
                {
                    var hinge=Vector3.Cross(axis,up);
                    if(hinge.sqrMagnitude<.0001f) hinge=root.right;
                    float pitch=Mathf.Asin(limit)-Mathf.Asin(Mathf.Max(-1,slope));
                    turn=Quaternion.AngleAxis(pitch*Mathf.Rad2Deg,hinge)*turn;
                }
            }
            // On the loaded hip the contact moves from the flintlock
            // to the leather band, then to the butt. Project those
            // supports and the longest muzzle onto the deck normal.
            if(pressure>0)
            {
                var n=Quaternion.Inverse(turn)*up;
                float side=Mathf.Abs(n.x);
                float hammer=.036f*side-.121f*n.y-.072f*n.z;
                float band=.038f*side-.066f*n.y-.206f*n.z;
                float butt=.032f+.046f*n.y+.036f*n.z;
                float muzzle=.015f*side-.066f*n.y+.025f*Mathf.Abs(n.y)-.432f*n.z;
                float support=Mathf.Max(Mathf.Max(hammer,band),Mathf.Max(butt,muzzle));
                // Limit the stretch of the hanger as the hip rises.
                float settle=.008f+WeaponKit.PistolScale*support-height;
                point+=up*(Mathf.Max(-.020f,settle)*pressure);
            }
            piece.SetPositionAndRotation(point,turn);
        }

        // As he finds his feet, let the free forearm arc around the
        // pistol butt. The fingers and elbow follow the shoulder.
        internal void ClearRecoveringArm(Transform upper,Transform elbow,Transform wrist)
        {
            if(rollWeight<=0 || rollWeight>=.65f || !pistol.prop || Reaching) return;
            var cap=holster.TransformPoint(0,-.050f,-.042f);
            var along=wrist.position-elbow.position;
            var t=Mathf.Clamp01(Vector3.Dot(cap-elbow.position,along)/Mathf.Max(.001f,along.sqrMagnitude));
            float gap=Vector3.Distance(cap,elbow.position+t*along);
            float brush=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.098f,.058f,gap));
            if(brush<=0) return;
            float ease=Mathf.Min(Mathf.InverseLerp(.65f,.50f,rollWeight),Mathf.InverseLerp(0,.10f,rollWeight));
            upper.rotation=Quaternion.AngleAxis(3.5f*brush*ease,root.forward)*upper.rotation;
        }

        // Keep the sword behind the thigh when the knee comes up. The pistol
        // rides on the opposite hip, clear of the lowest bandolier case.
        internal void FitBelt(bool coat,float crouch,float station=0)
        {
            var belt=hips.rotation*beltBind;
            float width=coat ? .254f : .219f;
            if(pistol.prop || Kit.BeltDrawn)
            {
                // As the sailor steps across the cannon, sweep the pistol
                // behind the outside thigh and keep it in its leather.
                var point=hips.position+belt*new Vector3(width+.010f*station,.091f,-.025f-.043f*station);
                var turn=belt*Quaternion.Euler(109+18*crouch,-6,4);
                if(station>0) turn*=Quaternion.Euler(26*station,0,0)*Quaternion.Euler(0,11*station,0);
                // Pivot clear of the thigh once the right hip rolls off
                // the deck. Give the muzzle room as the torso comes up.
                var up=Quaternion.Inverse(belt)*root.up;
                float Ease(float a,float b,float value)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,value));
                if(up.z>.10f && up.x>-.38f)
                {
                    float lift=Ease(.10f,.53f,up.z)*Ease(-.38f,-.08f,up.x);
                    turn*=Quaternion.Euler(0,lift*(21+14*Ease(.15f,.50f,up.y)),0);
                }
                // A downed sailor rolls over the holster. Sweep the muzzle
                // behind the thigh while pinned. Let the leather settle
                // after the first steps back onto the feet.
                float pressure=0;
                if(pistol.prop && !coat && station==0)
                {
                    float height=Vector3.Dot(point-root.position,root.up);
                    float down=Ease(.79f,.28f,up.y)*Ease(.58f,.30f,height);
                    rollWeight=Mathf.Max(down,rollWeight-Time.deltaTime*.41f);
                    if(rollWeight>0)
                    {
                        float pinned=Ease(-.55f,-.90f,up.x);
                        float upright=Ease(.58f,.82f,height);
                        float swing=Mathf.Lerp(1-Ease(.10f,.53f,up.z),1,pinned);
                        float rising=Ease(.32f,.66f,up.y)*Ease(.93f,.62f,up.z);
                        float weight=Ease(0,.40f,rollWeight)*Mathf.Max(swing,rising);
                        float pitch=Mathf.Lerp(Mathf.Lerp(18,6,upright),28,pinned);
                        float yaw=Mathf.Lerp(16,8,Mathf.Max(upright,pinned));
                        // Let the leather slide aft and roll onto its side
                        // while the right hip is pressed against the deck.
                        pressure=down*Ease(.26f,.20f,height)*Ease(-.12f,-.60f,up.x);
                        point-=belt*Vector3.forward*(.020f*pressure);
                        turn*=Quaternion.Euler(Mathf.Lerp(pitch*weight,31,pressure),
                            Mathf.Lerp(yaw*weight,24,pressure),-15*(1+up.z)*pressure);
                    }
                }
                else rollWeight=0;
                float radius=Mathf.Lerp(.115f,.035f,pressure);
                SetLeather(holster,point,turn,.45f*WeaponKit.PistolScale,radius*WeaponKit.PistolScale,pressure);
                if(pistol.prop) pistol.prop.transform.SetPositionAndRotation(holster.position,holster.rotation);
            }
            if(Blade || Kit.BladeDrawn)
            {
                // Slide the hanger aft when the thigh opens towards the
                // scabbard. Use the knee direction, independent of leg twist.
                float Ease(float a,float b,float value)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,value));
                var leg=Quaternion.Inverse(belt)*(leftKnee.position-leftKnee.parent.position).normalized;
                float tilt=Vector3.Dot(root.up,belt*Vector3.forward);
                float open=Ease(.565f,.74f,-leg.x)*Ease(.61f,.32f,leg.z);
                float folded=Ease(-.50f,.12f,leg.y)*Ease(.39f,.535f,-leg.x)*
                    Mathf.Max(Ease(-.09f,-.30f,tilt),Ease(.33f,.50f,leg.y));
                // A sailor resting on their back needs the point outboard.
                // Let the floor clamp act on the final angle and attachment.
                float back=Ease(.25f,.83f,tilt);
                float give=Mathf.Max(back,Mathf.Max(open,folded));
                var point=hips.position+belt*new Vector3(-width-.018f*give,.10f,.08f-.072f*(give-back));
                var turn=belt*Quaternion.Euler(131+25*crouch,9,5);
                if(give>0) turn*=Quaternion.Euler(0,-25*back-3*give,0);
                SetLeather(scabbard,point,turn,.735f,.063f);
                if(Blade && !DrawingBlade && !LostGrip) Blade.SetPositionAndRotation(scabbard.position,scabbard.rotation);
            }
        }

        internal void Pose(bool free,bool coat,float crouch,bool bandolier,float transfer=-1,bool pocket=false,bool struck=false,float narrow=0,bool below=false,WatchIdle idle=default)
        {
            FitBelt(coat,crouch);
            // Staggering with a gun already at port frees the support
            // hand to brace. Keep the stock in the other hand, including
            // the first frames of the forced step. Do not draw a slung gun.
            bool brace=struck && carry>=.52f && !Kit.BeltDrawn && !Kit.BladeDrawn;
            AtRest=rifle.prop && !DrawingBlade && (brace || !Kit.Busy && free);
            hanging=rifle.prop && !AtRest && pocket && carry>0 && !DrawingBlade;
            if(!AtRest) lowering=0;
            caseClearance=0;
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
            // Keep the lock beside the ribs. Wider rigs still need the cuff
            // over the pistol butts when the chest folds into a crouch.
            float depth=coat ? .275f : .253f;
            Vector3 front;
            Quaternion low;
            liftSupport=false;
            if(bandolier)
            {
                if(!cases) cases=root.GetComponent<PG.CrewBases1710.PistolSling>();
                // Level the stock below the face on the paired sling. Take
                // the support cuff past the outside of the left pistol.
                bool pair=cases && cases.Capacity==2;
                bool broad=cases && cases.Capacity==4;
                liftSupport=coat && pair && AtRest && !brace;
                if(liftSupport)
                {
                    float lean=Vector3.Dot(across*Vector3.up,root.forward);
                    depth+=.024f*(1-crouch)*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.205f,.32f,lean));
                }
                float up=1-crouch;
                if(pair) caseClearance=Mathf.Lerp(.18f,1,up)*
                    Mathf.SmoothStep(0,1,Mathf.InverseLerp(.525f,.93f,carry));
                float lift=Mathf.Lerp(broad ? .146f : .121f,broad ? .18f : pair ? -.029f : .155f,up);
                lift+=(pair ? .272f : .30f)*up*crouch+.004f*breath;
                front=frame*new Vector3(.152f+(pair ? .032f : .088f)*up,lift,
                    depth+.128f-(pair ? 0 : .048f)*up+.048f*up*crouch);
                low=frame*Quaternion.Euler(-20-(pair ? 2 : 14)*up-1.1f*breath,
                    -91+(pair ? 7 : 12)*up,12+(pair ? 4 : -5)*up);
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
                if(liftSupport)
                {
                    float space=below ? Mathf.InverseLerp(.36f,.235f,v) : 1;
                    // Clear the pistol butt sideways under the hatch.
                    // Pushing the stock forward would drive the tip into the lip.
                    if(below) point+=root.right*(.039f*4*v);
                    point+=root.TransformDirection(-.02f,below ? 0 : .067f,.105f)*(4*v*space);
                }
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
            // Slide on the wood as the gun lowers. Leave the stair and
            // shoulder grips alone until the stock is across the ribs.
            if(!right) hand.wrist+=Stock.forward*(.146f*caseClearance*(lowering>0 ? CarryWeight : 1));
            if(!right && liftSupport && stair>0)
            {
                float loose=Mathf.InverseLerp(.999f,.876f,Unslung);
                hand.wrist+=root.TransformDirection(-.168f,0,-.122f)*Mathf.SmoothStep(0,1,loose);
            }
            if(lowering>0)
                hand.wrist+=Stock.forward*((right ? startSlide.x : startSlide.y)*(1-CarryWeight));
            if(right && interrupted && lowering>.37f)
            {
                // The left palm still bears the load. Bring the empty hand
                // around the guard from its last position on the rod or lock.
                float catchUp=Mathf.SmoothStep(0,1,Mathf.InverseLerp(1,.37f,lowering));
                var around=root.rotation*new Vector3(.096f,.034f,.035f);
                hand.wrist=Vector3.Lerp(root.TransformPoint(loader.position),hand.wrist,catchUp)+
                    around*(4*catchUp*(1-catchUp));
                hand.turn=Quaternion.Slerp(root.rotation*loader.rotation,hand.turn,catchUp);
                hand.open=hand.load=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.51f,1,catchUp));
            }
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
