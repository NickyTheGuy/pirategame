using UnityEngine;

namespace PirateGame.Shipwright
{
    // Animation generated with Uthana (uthana.com). The four synchronized takes
    // are an optional local companion to the Voyage player.
    internal sealed partial class VoyageMotion
    {
        MusketTake.Frame pose;
        Transform[] takeBones;
        FirearmView rifleDisplay;
        float riflePitch, raiseTime;
        Pose stockInChest, lastStock, fromStock;
        Pose startMain, startSupport;
        bool takingFromRest, changeGrip;
        int lastStockAt=-10;
        internal bool StudyActive { get; private set; }
        internal string MusketName { get; private set; }
        internal float MusketFrame { get; private set; }

        bool PrepareMusket(int id)
        {
            bool prior=StudyActive;
            StudyActive=false;
            if(id<50 || id>54 || !RifleGrip || MusketTake.Get("Rest")==null) return false;
            if(pose==null)
            {
                var names=MusketTake.Get("Rest").Bones;
                takeBones=new Transform[names.Length];
                for(int i=0;i<names.Length;i++)
                {
                    if(names[i]=="Root") continue;
                    if(!map.TryGetValue(names[i],out takeBones[i]))
                    {
                        Debug.LogWarning("PG-Test missing musket bone "+names[i]);
                        return false;
                    }
                }
                pose=new MusketTake.Frame();
            }
            StudyActive=true;
            if(!prior || id!=Id)
            {
                var gun=GrippedGun;
                bool continuing=prior && lastStockAt==Time.frameCount-1;
                takingFromRest=!prior && Observer && id==50 && model.Wardrobe.Gear.AtRest;
                var start=takingFromRest ? model.Wardrobe.Gear.LastRest : new Pose(gun.position,gun.rotation);
                fromStock=continuing ? lastStock :
                    new Pose(root.InverseTransformPoint(start.position),Quaternion.Inverse(root.rotation)*start.rotation);
                // Both hands already carry the wood at port. Keep their locations
                // on the stock when changing models or entering the reload.
                changeGrip=takingFromRest || Observer && continuing && id==52 && Id<52;
                if(changeGrip)
                {
                    var inverse=Quaternion.Inverse(root.rotation*fromStock.rotation);
                    var origin=root.TransformPoint(fromStock.position);
                    Pose Socket(Transform hand)=>new Pose(inverse*(hand.position-origin),inverse*hand.rotation);
                    startMain=Socket(map["RightHand"]);
                    startSupport=Socket(map["LeftHand"]);
                }
                if(id==51) raiseTime=prior && Id==50 ? 0 : 1.4f;
            }
            return prior && id>=52 && Id is >=52 and <=54;
        }

        void ReadMusket()
        {
            if(Observer && Id==51 && shot>.55f)
                raiseTime=Mathf.Max(raiseTime,model.Wardrobe.SightedRaise);
            float seconds;
            float pitchWeight=0;
            if(Id>=52)
            {
                MusketName="Reload";
                seconds=12*Mathf.Clamp01(reload);
                // Joining mid-reload or receiving a large time correction is
                // a seek. Never blend a tool in one stage with another stage.
                if(Mathf.Abs(seconds-reloadClock)>Mathf.Max(.2f,dt*3))mix=1;
                reloadClock=seconds;
            }
            else if(Id==50 || Observer && Id==51 && shot>.55f && raiseTime<.40f)
            {
                bool idle=draw>=.998f;
                if(Id==51) raiseTime+=dt;
                MusketName=idle ? "Idle" : "Rest";
                seconds=idle ? Mathf.Repeat(clock*tempo+persona*4,4) : Progress*(160f/30f);
                // Skip the empty-handed reach if the sailor already has the gun.
                if(!idle && takingFromRest) seconds=Mathf.Lerp(1.34f,160f/60f,draw);
            }
            else
            {
                MusketName="Fire";
                float delay=Observer ? .40f : 0;
                raiseTime=Mathf.Min(1+delay,raiseTime+dt/.56f);
                float frame;
                if(shot<=.55f)
                {
                    // The original V51 animator compressed even the kick. Preserve the
                    // new four-frame impact and spend the remaining time settling.
                    frame=shot<.12f ? Mathf.Lerp(101,105,shot/.12f) :
                        Mathf.Lerp(105,144.5f,(shot-.12f)/.43f);
                    raiseTime=1+delay;
                }
                else frame=Mathf.Lerp(1,89,Mathf.Clamp01(raiseTime-delay));
                seconds=(frame-1)/30;
                pitchWeight=Ramp(12,65,frame);
            }
            MusketFrame=1+seconds*(MusketName=="Reload" ? 60 : 30);
            if(Id<52)reloadClock=0;
            MusketTake.Get(MusketName).Sample(seconds,pose);
            hips.localPosition=pose.Hips;
            for(int i=0;i<takeBones.Length;i++)
                if(takeBones[i]) takeBones[i].localRotation=pose.Rotations[i];

            // Remember the gun in chest space before the existing foot, stride,
            // aim and reaction layers run. Moving the torso now moves both grips.
            stockInChest=new Pose(chest.InverseTransformPoint(root.TransformPoint(pose.Stock.Position)),
                Quaternion.Inverse(chest.rotation)*root.rotation*pose.Stock.Rotation);
            CacheMusketGrips();
            if(pitchWeight>0)
            {
                var turn=Quaternion.AngleAxis(pitchWeight*Mathf.Clamp(riflePitch,-48,48),root.right);
                chest.rotation=turn*chest.rotation;
            }
        }

        internal void FinishMusket()
        {
            var gun=GrippedGun;
            var p=chest.TransformPoint(stockInChest.position);
            var q=chest.rotation*stockInChest.rotation;
            float progress=takingFromRest ? draw : mix;
            if(progress<1)
            {
                float t=Ramp(0,1,progress);
                p=Vector3.Lerp(root.TransformPoint(fromStock.position),p,t);
                q=Quaternion.Slerp(root.rotation*fromStock.rotation,q,t);
                if(changeGrip)
                {
                    Pose Blend(Pose a,Pose b)=>new Pose(Vector3.Lerp(a.position,b.position,t),
                        Quaternion.Slerp(a.rotation,b.rotation,t));
                    mainGrip=Blend(startMain,mainGrip);
                    forwardGrip=Blend(startSupport,forwardGrip);
                }
            }
            else changeGrip=false;
            gun.SetPositionAndRotation(p,q);
            if(Observer && MusketName=="Fire") model.Wardrobe.SeatAuthoredStock(gun);
            p=gun.position;
            lastStock=new Pose(root.InverseTransformPoint(p),Quaternion.Inverse(root.rotation)*q);
            lastStockAt=Time.frameCount;
            if(Observer) rifleDisplay?.ApplyMusket(pose,Id);
            else model.ApplyMusket(pose,Id);
            SolveMusketGrips(gun);
        }

        internal static void AlignPart(Transform gun,Transform part,MusketTake.Part source)
        {
            if(part && source.Active)
                part.SetPositionAndRotation(gun.TransformPoint(source.Position),gun.rotation*source.Rotation);
        }

        internal static void AlignPaper(Transform gun,Transform paper,MusketTake.Part source)
        {
            if(!paper) return;
            if(paper.gameObject.activeSelf!=source.Active) paper.gameObject.SetActive(source.Active);
            if(source.Active)
            {
                AlignPart(gun,paper,source);
                paper.localScale=source.Scale;
            }
        }
    }

    internal sealed partial class PirateModel
    {
        internal void ApplyMusket(MusketTake.Frame f,int id)
        {
            if(uniform)
            {
                firearm?.ApplyMusket(f,id);
                return;
            }
            if(!musket) return;
            VoyageMotion.AlignPart(musket,rod,f.Rammer);
            VoyageMotion.AlignPaper(musket,packet,f.Cartridge);
            if(id>=52)
            {
                VoyageMotion.AlignPart(musket,hammer,f.Cock);
                VoyageMotion.AlignPart(musket,panCover,f.Steel);
            }
        }
    }
}

namespace PirateGame
{
    using Shipwright;
    internal sealed partial class FirearmView
    {
        internal void ApplyMusket(MusketTake.Frame f,int id)
        {
            VoyageMotion.AlignPaper(root,paper,f.Cartridge);
            VoyageMotion.AlignPart(root,rammer,f.Rammer);
            if(movingRod)
            {
                movingRod.SetPositionAndRotation(rammer.position,rammer.rotation*rodBasis);
                return; // issued lock and trigger keep their own hinge frames
            }
            // Preserve the ordinary spent state and flash outside the load.
            if(id<52) return;
            VoyageMotion.AlignPart(root,cock,f.Cock);
            VoyageMotion.AlignPart(root,steel,f.Steel);
            VoyageMotion.AlignPart(root,trigger,f.Trigger);
        }
    }
}
