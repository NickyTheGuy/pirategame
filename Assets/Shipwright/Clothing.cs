using UnityEngine;

namespace PirateGame.Shipwright
{
    internal sealed partial class PirateModel
    {
        // Cloth follows the resulting pose, including the hands-on-weapon solve.
        // The additional joints are children of Hips and never steer a limb.
        readonly Joint hemL,hemR,ventL,ventR;
        readonly int sleeveL,sleeveR;
        float liftL,liftR,trailL,trailR,pleatTwist,lastFacing;
        bool draped;

        void Sleeves()
        {
            Roll(rollL,handL,foreL.bone.position);
            Roll(rollR,handR,foreR.bone.position);
            void Gather(int index,Joint upper,Joint lower,Joint wrist)
            {
                var a=lower.bone.position-upper.bone.position;
                var b=wrist.bone.position-lower.bone.position;
                float fold=Mathf.InverseLerp(.99f,-.32f,Vector3.Dot(a.normalized,b.normalized));
                SetGrip(index,100*fold);
            }
            Gather(sleeveL,armL,foreL,handL);
            Gather(sleeveR,armR,foreR,handR);
        }

        void Drape(float dt)
        {
            // A clothed crew member keeps the old skeleton as a motion driver.
            // Its rendered replacement has its own cuffs and garment bends.
            // The old roll bones and hem are not part of the retargeted pose.
            if(grips!=null) return;
            Sleeves();
            if(!hemR.bone) return;

            // The bind pose already has a slight bend and a wide stance.
            Vector3 Thigh(Joint leg,Joint knee) =>
                Root.InverseTransformDirection(knee.bone.position-leg.bone.position).normalized;
            var a=Thigh(legL,kneeL);
            var b=Thigh(legR,kneeR);
            float Pitch(Vector3 v)=>Mathf.Atan2(v.z,-v.y)*Mathf.Rad2Deg-3.37f;
            float left=Pitch(a),right=Pitch(b);
            bool apron=hemL.bone && !ventL.bone;
            bool sash=!hemL.bone;
            float facing=Root.eulerAngles.y;
            float turn=Mathf.DeltaAngle(lastFacing,facing);
            bool snap=!draped || dt<=0 || dt>.2f || Mathf.Abs(turn)>75;
            float relax=snap ? 1 : 1-Mathf.Exp(-dt*(apron ? 14 : sash ? 8 : 10));
            float swing=snap ? 0 : Mathf.Clamp(-.041f*turn/dt,-9,9);
            pleatTwist=Mathf.Lerp(pleatTwist,swing,relax);
            lastFacing=facing;
            draped=true;

            // Fabric comes up with the leading knee immediately. It can only
            // trail on release, so a quick change of lead cannot pierce it.
            void Panel(Joint hem,Joint vent,ref float lift,ref float trail,Vector3 thigh,float angle,float other,int side)
            {
                float spread=Mathf.Asin(Mathf.Clamp(side*thigh.x,-1,1))*Mathf.Rad2Deg-6;
                float front=Mathf.Max(0,angle);
                if(apron) front=Mathf.Max(front,.61f*other);
                float goal=Mathf.Min(87,front*(sash ? 1.15f : apron ? .99f : .98f));
                lift=Mathf.Max(goal,Mathf.Lerp(lift,goal,relax));
                float flare=Mathf.Clamp(spread,-3,14)*.79f+Mathf.Min(4,lift*.09f);
                hem.Turn(-lift,pleatTwist*(apron ? .34f : 1),side*flare);
                if(!vent.bone) return;
                // Centre-back seams stay near the seat. The lower vent parts
                // behind a retreating leg and swings back under its own weight.
                float back=Mathf.Clamp(-angle*.85f+front*.13f,0,41);
                trail=Mathf.Max(back,Mathf.Lerp(trail,back,relax));
                vent.Turn(trail,pleatTwist*.8f,side*flare*.36f);
            }
            if(hemL.bone) Panel(hemL,ventL,ref liftL,ref trailL,a,left,right,1);
            Panel(hemR,ventR,ref liftR,ref trailR,b,right,left,-1);
        }

        void FoldDown(float age)
        {
            Sleeves();
            if(!hemR.bone) return;
            // Fade the last stride before deck contact. Repeated fall samples
            // and late joiners both end on the original resting silhouette.
            float keep=1-Ease(age,.05f,.44f);
            if(hemL.bone) hemL.Turn(-liftL*keep);
            hemR.Turn(-liftR*keep);
            if(ventL.bone) ventL.Turn(trailL*keep);
            if(ventR.bone) ventR.Turn(trailR*keep);
            draped=false;
        }
    }
}
