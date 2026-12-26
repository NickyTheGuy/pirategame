using UnityEngine;

namespace PirateGame.Shipwright
{
    // Local secondary motion after the body, weapon and fall solvers. Only the
    // free ends are weighted to these joints. Hatbands and roots stay on Neck.
    [DefaultExecutionOrder(300)]
    internal sealed class CrewMotion : MonoBehaviour
    {
        const float Cutoff=16, FadeFrom=11;
        SkinnedMeshRenderer skin;
        Transform head;
        Camera viewer;
        Anchor scalp,torso,belt;
        bool tracking,hasBody,separateBelt;
        Spring left,right,beard,brim,drape,gear;

        struct Spring
        {
            Transform tip;
            Quaternion basis,rest;
            Vector3 angle,speed;
            float frequency,limit;

            internal Spring(Transform bone,Transform root,float rate,float max)
            {
                this=default;
                if(!bone) return;
                tip=bone;
                rest=bone.localRotation;
                basis=Quaternion.Inverse(bone.parent.rotation)*root.rotation;
                frequency=rate;
                limit=max;
            }

            internal void Reset()
            {
                if(tip) tip.localRotation=rest;
                angle=speed=default;
            }

            internal void Step(Vector3 impulse,Vector3 target,float dt,float weight,bool againstBody=false)
            {
                if(!tip) return;
                // Damped torsion spring. Integrate the velocity impulse once,
                // then substep at low frame rates to keep the motion bounded.
                speed+=impulse*(limit/15f);
                int steps=Mathf.CeilToInt(dt*90);
                float h=dt/steps;
                for(int i=0;i<steps;i++)
                {
                    speed+=((target*limit-angle)*frequency-speed*1.24f)*(frequency*h);
                    angle+=speed*h;
                }
                if(angle.sqrMagnitude>limit*limit)
                {
                    angle=angle.normalized*limit;
                    speed-=angle*Mathf.Max(0,Vector3.Dot(speed,angle)/(limit*limit));
                }
                // Limit travel into the body at a scarf or belt mounting.
                if(againstBody && angle.x>1)
                {
                    angle.x=1;
                    speed.x=Mathf.Min(0,speed.x);
                }
                tip.localRotation=basis*Quaternion.Euler(angle*weight)*Quaternion.Inverse(basis)*rest;
            }
        }

        // Sample the actual parent after animation. Scarves and pendants use
        // a separate anchor so a glance alone cannot tug the coat.
        struct Anchor
        {
            Transform bone;
            Quaternion bind,previous;
            Vector3 position,velocity,spin;
            float height;

            internal Anchor(Transform source,Transform root,float offset)
            {
                this=default;
                bone=source;
                bind=Quaternion.Inverse(source.rotation)*root.rotation;
                height=offset;
            }

            internal bool Sample(bool tracking,float dt,out Vector3 inertia,out Vector3 turnImpulse,out Vector3 lean)
            {
                var rotation=bone.rotation*bind;
                var p=bone.position+rotation*new Vector3(0,height,0);
                var delta=tracking ? Quaternion.Inverse(previous)*rotation : Quaternion.identity;
                var travel=p-position;
                position=p;
                previous=rotation;
                if(!tracking || travel.sqrMagnitude>.64f || Mathf.Abs(delta.w)<.82f)
                {
                    velocity=spin=inertia=turnImpulse=lean=default;
                    return false;
                }
                var local=Quaternion.Inverse(rotation);
                var next=travel/dt;
                var turn=new Vector3(delta.x,delta.y,delta.z)*(Mathf.Sign(delta.w)*2*Mathf.Rad2Deg/dt);
                inertia=Vector3.Cross(Vector3.up,local*(next-velocity))*150;
                turnImpulse=(spin-turn)*.56f;
                velocity=next;
                spin=turn;
                lean=Vector3.Cross(Vector3.down,local*Vector3.down)*.78f;
                return true;
            }
        }

        internal void Bind(SkinnedMeshRenderer renderer,Transform root,Transform neck,
                           Transform l,Transform r,Transform chin,float length,
                           Transform hat,Transform fabric,Transform accessory,float give)
        {
            skin=renderer;
            head=neck;
            scalp=new Anchor(neck,root,.123f);
            left=new Spring(l,root,16,14*length);
            right=new Spring(r,root,18,13*length);
            beard=new Spring(chin,root,23,7);
            brim=new Spring(hat,root,19,give);
            drape=new Spring(fabric,root,17,14);
            gear=new Spring(accessory,root,21,9);
            hasBody=fabric || accessory;
            if(hasBody) torso=new Anchor(fabric ? fabric.parent : accessory.parent,root,.18f);
            // A sword and a cartridge pouch hang from the pelvis while
            // the neckline follows the chest. Sample both only on those rigs.
            separateBelt=fabric && accessory && fabric.parent!=accessory.parent;
            if(separateBelt) belt=new Anchor(accessory.parent,root,.04f);
        }

        void OnDisable()=>Rest();

        void Rest()
        {
            if(!tracking) return;
            left.Reset();
            right.Reset();
            beard.Reset();
            brim.Reset();
            drape.Reset();
            gear.Reset();
            tracking=false;
        }

        void LateUpdate()
        {
            if(!skin.isVisible || skin.forceRenderingOff || !skin.enabled)
            {
                Rest();
                return;
            }
            if(!viewer || !viewer.isActiveAndEnabled) viewer=Camera.main;
            if(viewer) Step(Time.deltaTime,viewer.transform.position);
        }

        internal void Step(float dt,Vector3 eye)
        {
            var p=head.position;
            float distance=(p-eye).sqrMagnitude;
            if(distance>=Cutoff*Cutoff || dt>.1f)
            {
                Rest();
                return;
            }
            if(dt<=0) return;
            // Acceleration and rotation predict the lag at the loose ends.
            // Rebase all anchors together on a teleport or after culling.
            bool ready=scalp.Sample(tracking,dt,out var inertia,out var spin,out var lean);
            Vector3 shift=default,turn=default,tilt=default;
            if(hasBody) ready &= torso.Sample(tracking,dt,out shift,out turn,out tilt);
            Vector3 kick=default,twist=default,bend=default;
            if(separateBelt) ready &= belt.Sample(tracking,dt,out kick,out twist,out bend);
            if(!ready)
            {
                Rest();
                tracking=true;
                return;
            }
            var impulse=Vector3.ClampMagnitude(inertia+spin,460);
            float weight=Mathf.InverseLerp(Cutoff*Cutoff,FadeFrom*FadeFrom,distance);
            left.Step(impulse,lean,dt,weight);
            right.Step(impulse,lean,dt,weight);
            beard.Step(impulse,lean,dt,weight);
            brim.Step(Vector3.ClampMagnitude(spin-inertia,460),-lean*.32f,dt,weight);
            if(!hasBody) return;
            var swing=Vector3.ClampMagnitude(shift+turn,460);
            drape.Step(swing,tilt,dt,weight,true);
            if(separateBelt) gear.Step(Vector3.ClampMagnitude(kick+twist,460),bend,dt,weight,true);
            else gear.Step(swing,tilt,dt,weight,true);
        }
    }
}
