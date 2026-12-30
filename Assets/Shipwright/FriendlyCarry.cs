using PG.Enemy1710;
using UnityEngine;

namespace PirateGame.Shipwright
{
    // The waist and shoulder frames are taken from the same skeleton as the
    // coat. Store the neutral rotations before the driver starts turning them.
    internal sealed class FriendlyCarry
    {
        readonly Transform root,hips,chest;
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
        Transform scabbard,holster,sling;
        float carry=-1;
        internal bool Reaching => AtRest && carry>.85f;
        internal Transform Stock => rifle.prop.transform;
        internal Transform Belt => holster;
        internal Transform BeltPistol => pistol.prop.transform;
        internal float CarryWeight { get; private set; }
        const float LowerSeconds=.65f;
        float lowering,startCradle;
        Pose shoulder;

        internal void Lower(Transform grip,float cradle)
        {
            // Store the last rendered grip in sailor space so the feet and
            // deck remain free to turn throughout the transfer.
            shoulder=new Pose(root.InverseTransformPoint(grip.position),Quaternion.Inverse(root.rotation)*grip.rotation);
            startCradle=cradle;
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

        internal FriendlyCarry(Transform root,Transform hips,Transform chest)
        {
            this.root=root;
            this.hips=hips;
            this.chest=chest;
            beltBind=Quaternion.Inverse(hips.rotation)*root.rotation;
            strapBind=Quaternion.Inverse(chest.rotation)*root.rotation;
            scale=1/PirateModel.BodyScale;
        }

        internal void Equip(WeaponKit kit)
        {
            if(kit.Musket!=Kit.Musket)
            {
                carry=-1;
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
            Leather(ref sling,WeaponLeather.Fit.Sling,rifle.prop && !AtRest,scale);
        }

        // Keep the sword behind the thigh when the knee comes up. The pistol
        // rides on the opposite hip, clear of the lowest bandolier case.
        internal void Pose(bool free,bool coat,float crouch,bool bandolier,float transfer=-1,WatchIdle idle=default)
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
            AtRest=rifle.prop && !Kit.Busy && free && !DrawingBlade;
            if(!AtRest) lowering=0;
            CarryWeight=0;
            if(!rifle.prop) return;
            // Sweep around the outside of the right shoulder. Reversing a
            // short action retraces the arc instead of restarting the transfer.
            float goal=AtRest ? 1 : 0;
            carry=transfer>=0 ? transfer : carry<0 ? goal : Mathf.MoveTowards(carry,goal,Time.deltaTime*2.8f);
            bool strapped=carry<.15f;
            if(sling.gameObject.activeSelf!=strapped) sling.gameObject.SetActive(strapped);
            var across=chest.rotation*strapBind;
            var frame=Quaternion.Slerp(root.rotation,across,.73f-.32f*crouch);
            float breath=Mathf.Sin(Time.time*1.84f);
            // A relaxed port. The lock sits across the lower chest and the
            // barrel crosses the left shoulder, clear of the raised knee.
            float clearance=(coat ? .275f : .253f)+(bandolier ? .115f : 0);
            var front=frame*new Vector3(.152f,-.10f+.196f*crouch+.004f*breath,clearance+.013f*crouch);
            var low=frame*Quaternion.Euler(-31+11*crouch-1.1f*breath,-73-18*crouch,12-12*crouch);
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
            var turn=Quaternion.Slerp(high,low,t);
            var upright=frame*Quaternion.Euler(-81,-5,9);
            var angle=Quaternion.Slerp(turn,upright,arc);
            if(Reaching)
            {
                lowering=Mathf.MoveTowards(lowering,0,Time.deltaTime/LowerSeconds);
                CarryWeight=Mathf.SmoothStep(1,0,lowering);
                if(lowering>0)
                {
                    float w=CarryWeight;
                    var outboard=root.TransformDirection(.056f,0,.042f)*(1-startCradle);
                    point=Vector3.Lerp(root.TransformPoint(shoulder.position),point,w)+outboard*(4*w*(1-w));
                    angle=Quaternion.Slerp(root.rotation*shoulder.rotation,angle,w);
                }
            }
            Stock.SetPositionAndRotation(point,angle);
            if(AtRest)
            {
                restPoint=rifle.prop.transform.localPosition;
                restAngle=rifle.prop.transform.localRotation;
            }
            if(strapped) sling.SetPositionAndRotation(point,angle);
        }

        internal HandHold Hold(bool right)
        {
            if(!right) return new HandHold(HandShape.Support,Stock);
            if(CarryWeight==1) return new HandHold(HandShape.Carry,Stock);
            var hand=new HandHold(HandShape.Musket,Stock);
            hand.Cradle(Stock,Mathf.SmoothStep(startCradle,1,Mathf.InverseLerp(.06f,.94f,CarryWeight)));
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
        }
    }
}
