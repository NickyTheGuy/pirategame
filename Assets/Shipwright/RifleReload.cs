using UnityEngine;

namespace PirateGame.Shipwright
{
    internal sealed partial class PirateModel
    {
        // Metres from the grip on the service musket. The far model contains
        // the same moving parts as the first person model.
        static Vector3 Lip=>new(0,.035f,FirearmView.Length(Item.Musket));
        static Vector3 Channel=>new(0,.0068f,Lip.z-.07f);
        static Mesh cartridge;
        Transform rod,hammer,panCover,packet;
        internal float ReloadPhase { get; private set; }
        internal bool HasPacket=>uniform ? firearm?.ShowingPaper==true : packet && packet.gameObject.activeInHierarchy;
        internal float RodGap=>uniform ? firearm.ToolGap : Vector3.ProjectOnPlane(GripPoint(TriggerWrist,TriggerSide)-rod.position,rod.forward).magnitude;
        internal float RodTravel=>uniform ? firearm.RodDistance : Vector3.Distance(rod.position,musket.TransformPoint(Channel));
        float gripGap;
        internal float SupportGap=>uniform ? pirate.ContactError(false) : gripGap;

        void FitMusket(Transform model)
        {
            rod=FirearmView.Pivot(model,musket,"Rammer",Channel);
            hammer=FirearmView.Pivot(model,musket,"Cock",new(.03f,.015f,.071f));
            panCover=FirearmView.Pivot(model,musket,"Steel",new(.025f,.03f,.134f));
        }

        float AtDrill(float start,float end)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(start,end,ReloadPhase));

        // Support the lock with the thumb just before reaching for the paper,
        // then settle the same hand on the cock as the rod goes home.
        float OffStock => AtDrill(.03f,.066f)-AtDrill(.968f,1);
        float AtLock => OffStock-AtDrill(.095f,.125f)+AtDrill(.95f,.968f);

        // The replicated discharge time is the only clock. Even after a duck,
        // a change of rail or a late join the rod returns with the reload.
        bool WorkMusket(Vector3 carry,Quaternion barrel,float since)
        {
            float t=ReloadPhase;
            float fall=Mathf.Clamp01((since-.014f)/.032f)*(1-.52f*AtDrill(.056f,.093f))*(1-AtDrill(.924f,.966f));
            float open=Mathf.Clamp01((since-.028f)/.026f)*(1-AtDrill(.277f,.305f));
            if(t==0 && since>=DeckSession.MusketReload) fall=open=0;
            float cockAngle=Mathf.Lerp(-12,23,fall);
            hammer.localRotation=Quaternion.Inverse(hammer.parent.localRotation)*Quaternion.Euler(cockAngle,0,0);
            panCover.localRotation=Quaternion.Inverse(panCover.parent.localRotation)*Quaternion.Euler(72*open,0,0);
            bool paper=t>=.14f && t<.486f;
            if(paper && !packet)
            {
                if(!cartridge) cartridge=FirearmView.CartridgeMesh();
                packet=FirearmView.MakeCartridge(musket,cartridge,gunstock);
                packet.localScale=new Vector3(1.2f,1.3f,1.2f);
            }
            if(packet && packet.gameObject.activeSelf!=paper) packet.gameObject.SetActive(paper);
            float work=AtDrill(.03f,.085f)-AtDrill(.943f,1);
            if(work<=0)
            {
                rod.SetPositionAndRotation(musket.TransformPoint(Channel),musket.rotation);
                return false;
            }

            // Prime at waist height. Rotate about the sliding left palm,
            // keeping the toe of the stock beside the boot as the muzzle rises.
            int mirror=-TriggerSide;
            var right=Root.right*mirror;
            var up=Root.up;
            var forward=Root.forward;
            Vector3 At(Vector3 p)=>Root.position+right*p.x+up*p.y+forward*p.z;
            float cast=AtDrill(.30f,.395f)-AtDrill(.916f,.95f);
            float draw=AtDrill(.48f,.53f)-AtDrill(.69f,.726f)+AtDrill(.75f,.80f)-AtDrill(.88f,.916f);
            // Sweep the butt clear of the loading elbow on the way to the box.
            float fetchBox=AtDrill(.068f,.124f)-AtDrill(.16f,.21f);
            var low=Root.rotation*Quaternion.Euler(-15,(ServiceGrip ? 46-16*fetchBox : 46)*mirror,26*mirror);
            var high=Root.rotation*Quaternion.LookRotation(new Vector3((-.30f-.11f*draw)*mirror,1,.105f),Vector3.back);
            var turn=Quaternion.Slerp(low,high,cast);
            var support=Vector3.Lerp(new(0,.016f,.353f),new(0,.016f,.782f),cast);
            var lowHand=At(new(-.163f,1.11f,ServiceGrip ? .274f+.049f*fetchBox : .248f))+low*new Vector3(0,.016f,.353f);
            var highHand=At(new(-.074f,1.452f-(ServiceGrip ? .079f : .058f)*draw,.322f-.022f*draw))+high*(new Vector3(0,.016f,.782f)-Lip);
            var brace=Vector3.Lerp(lowHand,highHand,cast)+up*(.067f*4*cast*(1-cast));
            var axis=Quaternion.Slerp(barrel,turn,work);
            var grip=Vector3.Lerp(carry,brace-turn*support,work);
            musket.SetPositionAndRotation(grip,axis);
            var left=musket.TransformPoint(Vector3.Lerp(SupportGrip,support,work));
            // Slide around the fore-end as the barrel goes vertical.
            var leftWrist=ServiceGrip ? axis*Quaternion.AngleAxis(-55*cast,Vector3.forward)*SupportRotation
                : Quaternion.Slerp(axis*SupportRotation,Root.rotation*Quaternion.Euler(0,-30*mirror,223*mirror),cast);
            BraceStock(left,leftWrist);
            gripGap=Vector3.Distance(left,GripPoint(SupportWrist,-TriggerSide));

            Vector3 Arc(Vector3 a,Vector3 b,float f,Vector3 bow)=>Vector3.Lerp(a,b,f)+4*f*(1-f)*bow;
            var mouth=musket.TransformPoint(Lip);
            var track=musket.TransformPoint(Channel);
            var working=new Vector3(.023f,.072f,.075f);
            float reach=work;
            if(ServiceGrip)
            {
                // The sculpt touches the rear of the cock at half-cock (4.8°).
                // Track that point on the arc as the lock moves under the thumb.
                var radius=new Vector3(0,.0462f,-.0098f);
                working=new Vector3(.018f,.027f,.034f)+Quaternion.Euler(cockAngle-4.8f,0,0)*radius-radius;
                reach=OffStock;
            }
            var palm=Quaternion.Slerp(axis*SmallRotation,
                Root.rotation*Quaternion.Euler(0,0,135*mirror),ServiceGrip ? reach-AtLock : work);
            var hand=Arc(grip,musket.TransformPoint(working),reach,ServiceGrip ? axis*Vector3.right*.046f : Vector3.zero);
            rod.SetPositionAndRotation(track,axis);
            if(t<.51f)
            {
                // Follow the rifleman's lid as his hips move. Other roles
                // take their cartridge from the front of the coat.
                var pocket=cartridgeBox ? cartridgeBox.position+up*.028f+forward*.037f
                    : At(new(-.294f,.834f,.103f));
                float fetch=AtDrill(.095f,.14f);
                hand=Arc(hand,pocket,fetch,-right*.125f);
                if(t>=.14f)
                {
                    float tear=AtDrill(.188f,.204f);
                    float prime=AtDrill(.208f,ReloadBeat.Prime);
                    float lift=AtDrill(.298f,ReloadBeat.Charge);
                    float insert=AtDrill(ReloadBeat.Charged,.486f);
                    var lips=neck.bone.position+forward*.14f-right*.038f+up*.026f;
                    if(ServiceGrip)
                    {
                        var head=neck.bone.rotation*Quaternion.Inverse(neck.RestInModel);
                        lips=neck.bone.position+head*new Vector3(.012f,.03f,.156f);
                    }
                    var pan=musket.TransformPoint(new(.026f,.033f,.116f));
                    var tip=Arc(pocket+up*.051f,lips,AtDrill(.14f,.187f),forward*.166f);
                    tip-=(right*.058f+up*.039f)*tear;
                    tip=Arc(tip,pan+up*.052f,prime,-right*.054f);
                    tip+=(forward*.046f-right*.022f)*AtDrill(ReloadBeat.Primed,.295f);
                    tip=Arc(tip,mouth+musket.forward*Mathf.Lerp(.055f,-.076f,insert),lift,up*.093f-right*.14f);
                    var paperAxis=Quaternion.AngleAxis(180*(1-AtDrill(.19f,.224f)),Root.right)*up;
                    paperAxis=Vector3.Slerp(paperAxis,musket.forward,lift);
                    if(ServiceGrip)
                    {
                        // The tied end goes to the lips while the rest of the
                        // cartridge points down and out, clear of the chin.
                        float atMouth=AtDrill(.15f,.183f)-AtDrill(.20f,.226f);
                        paperAxis=Vector3.Slerp(paperAxis,(forward*.9f-up-right*.4f).normalized,atMouth);
                    }
                    hand=tip+paperAxis*Mathf.Lerp(.05f,.105f,insert);
                    if(ServiceGrip && paper)
                    {
                        var clutch=Quaternion.LookRotation(-paperAxis,-right-forward*.54f)*Quaternion.Euler(0,0,-31*mirror);
                        palm=Quaternion.Slerp(palm,clutch,AtDrill(.14f,.174f)*(1-AtDrill(.448f,.486f)));
                    }
                    if(paper) packet.SetPositionAndRotation(tip,Quaternion.FromToRotation(Vector3.up,paperAxis));
                }
                palm=Quaternion.Slerp(palm,Root.rotation*Quaternion.Euler(-28,0,11*mirror),
                    fetch*(1-AtDrill(.14f,.183f)));
            }
            var pole=-right*.76f-up*.74f-forward*(1-.94f*cast);
            if(t>=.476f && t<.949f)
            {
                // Reuse the player's two pulls, turn clear of the bayonet,
                // seating stroke, second tap and return to the pipes.
                var motion=FirearmView.RodMotion(t,true,-right,forward,musket.forward,mouth,track,Channel.z);
                rod.SetPositionAndRotation(motion.head,motion.turn*axis);
                float hold=AtDrill(.476f,ReloadBeat.Grip)-AtDrill(ReloadBeat.Stowed,.949f);
                hand=Arc(hand,motion.hold,hold,-right*.068f);
                // The long axis of the furled fingers follows the ramrod through
                // the half-turn. Keep the wrist on the near side of the shaft.
                var grasp=Root.rotation*Quaternion.Euler(0,0,151+23*motion.roll);
                if(ServiceGrip)
                {
                    // The normal of the turnover plane remains perpendicular
                    // to the rod even when it points toward the camera.
                    var normal=Vector3.Cross(musket.forward,-right+forward*.48f);
                    grasp=Quaternion.LookRotation(rod.forward,normal);
                    var flare=-right-up*.22f-forward*.65f;
                    grasp=FitGrip(armL,foreL,handL,1,motion.hold,grasp,ref flare);
                    pole=Vector3.Lerp(pole,flare,hold);
                }
                palm=Quaternion.Slerp(palm,grasp,hold);
            }
            // Carry the elbow out from the coat as the wrist rises over the muzzle.
            var wrist=hand-palm*Palm(TriggerSide)*Root.localScale.x;
            Bend((ServiceGrip ? armL : armR).bone,(ServiceGrip ? foreL : foreR).bone,
                TriggerWrist,wrist,pole,palm);
            if(ServiceGrip && t>.095f && t<.174f)
            {
                // The cartridge box is attached to the moving hip. Before
                // pinching the paper, follow the elbow down to its lid.
                float free=AtDrill(.095f,.126f)-AtDrill(.14f,.174f);
                Relax(TriggerSide,Mathf.Lerp(120,28,free));
                palm=HandFrame(TriggerSide);
                wrist=hand-palm*Palm(TriggerSide)*Root.localScale.x;
                Bend(armL.bone,foreL.bone,handL,wrist,pole,palm);
            }
            return true;
        }
    }
}
