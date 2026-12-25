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
        internal bool HasPacket=>packet && packet.gameObject.activeInHierarchy;
        internal float RodGap=>Vector3.ProjectOnPlane(GripPoint(handR,-1)-rod.position,rod.forward).magnitude;
        internal float RodTravel=>Vector3.Distance(rod.position,musket.TransformPoint(Channel));
        internal float SupportGap { get; private set; }

        void FitMusket(Transform model)
        {
            rod=FirearmView.Pivot(model,musket,"Rammer",Channel);
            hammer=FirearmView.Pivot(model,musket,"Cock",new(.03f,.015f,.071f));
            panCover=FirearmView.Pivot(model,musket,"Steel",new(.025f,.03f,.134f));
        }

        float AtDrill(float start,float end)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(start,end,ReloadPhase));

        // The replicated discharge time is the only clock. Even after a duck,
        // a change of rail or a late join the rod returns with the reload.
        bool WorkMusket(Vector3 carry,Quaternion barrel,float since)
        {
            float t=ReloadPhase;
            float fall=Mathf.Clamp01((since-.014f)/.032f)*(1-.52f*AtDrill(.056f,.093f))*(1-AtDrill(.924f,.966f));
            float open=Mathf.Clamp01((since-.028f)/.026f)*(1-AtDrill(.277f,.305f));
            if(t==0 && since>=DeckSession.MusketReload) fall=open=0;
            hammer.localRotation=Quaternion.Inverse(hammer.parent.localRotation)*Quaternion.Euler(Mathf.Lerp(-12,23,fall),0,0);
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
            var right=Root.right;
            var up=Root.up;
            var forward=Root.forward;
            Vector3 At(Vector3 p)=>Root.position+Root.rotation*p;
            float cast=AtDrill(.30f,.395f)-AtDrill(.916f,.95f);
            float draw=AtDrill(.48f,.53f)-AtDrill(.69f,.726f)+AtDrill(.75f,.80f)-AtDrill(.88f,.916f);
            var low=Root.rotation*Quaternion.Euler(-15,46,26);
            var high=Root.rotation*Quaternion.LookRotation(new Vector3(-.30f-.11f*draw,1,.105f),Vector3.back);
            var turn=Quaternion.Slerp(low,high,cast);
            var support=Vector3.Lerp(new(0,.016f,.353f),new(0,.016f,.782f),cast);
            var lowHand=At(new(-.163f,1.11f,.248f))+low*new Vector3(0,.016f,.353f);
            var highHand=At(new(-.074f,1.452f-.058f*draw,.322f-.022f*draw))+high*(new Vector3(0,.016f,.782f)-Lip);
            var brace=Vector3.Lerp(lowHand,highHand,cast)+up*(.067f*4*cast*(1-cast));
            var axis=Quaternion.Slerp(barrel,turn,work);
            var grip=Vector3.Lerp(carry,brace-turn*support,work);
            musket.SetPositionAndRotation(grip,axis);
            var left=musket.TransformPoint(Vector3.Lerp(SupportGrip,support,work));
            var leftWrist=Quaternion.Slerp(axis*Quaternion.Euler(0,0,236),Root.rotation*Quaternion.Euler(0,-30,223),cast);
            Reach(armL.bone,foreL.bone,handL,1,left,leftWrist,1);
            SupportGap=Vector3.Distance(left,GripPoint(handL,1));

            Vector3 Arc(Vector3 a,Vector3 b,float f,Vector3 bow)=>Vector3.Lerp(a,b,f)+4*f*(1-f)*bow;
            var mouth=musket.TransformPoint(Lip);
            var track=musket.TransformPoint(Channel);
            var working=musket.TransformPoint(new(.023f,.072f,.075f));
            var palm=Quaternion.Slerp(axis*Quaternion.Euler(0,0,Mathf.Lerp(-21,124,shoulder)),
                Root.rotation*Quaternion.Euler(0,0,135),work);
            var hand=Vector3.Lerp(grip,working,work);
            rod.SetPositionAndRotation(track,axis);
            if(t<.51f)
            {
                var pocket=At(new(-.294f,.834f,.103f));
                float fetch=AtDrill(.095f,.14f);
                hand=Arc(hand,pocket,fetch,-right*.125f);
                if(t>=.14f)
                {
                    float tear=AtDrill(.188f,.204f);
                    float prime=AtDrill(.208f,ReloadBeat.Prime);
                    float lift=AtDrill(.298f,ReloadBeat.Charge);
                    float insert=AtDrill(ReloadBeat.Charged,.486f);
                    var lips=neck.bone.position+forward*.14f-right*.038f+up*.026f;
                    var pan=musket.TransformPoint(new(.026f,.033f,.116f));
                    var tip=Arc(pocket+up*.051f,lips,AtDrill(.14f,.187f),forward*.166f);
                    tip-=(right*.058f+up*.039f)*tear;
                    tip=Arc(tip,pan+up*.052f,prime,-right*.054f);
                    tip+=(forward*.046f-right*.022f)*AtDrill(ReloadBeat.Primed,.295f);
                    tip=Arc(tip,mouth+musket.forward*Mathf.Lerp(.055f,-.076f,insert),lift,up*.093f-right*.14f);
                    var paperAxis=Quaternion.AngleAxis(180*(1-AtDrill(.19f,.224f)),right)*up;
                    paperAxis=Vector3.Slerp(paperAxis,musket.forward,lift);
                    hand=tip+paperAxis*Mathf.Lerp(.05f,.105f,insert);
                    if(paper) packet.SetPositionAndRotation(tip,Quaternion.FromToRotation(Vector3.up,paperAxis));
                }
                palm=Quaternion.Slerp(palm,Root.rotation*Quaternion.Euler(-45,0,24),
                    fetch*(1-AtDrill(.14f,.183f)));
            }
            if(t>=.476f && t<.949f)
            {
                // Reuse the player's two pulls, turn clear of the bayonet,
                // seating stroke, second tap and return to the pipes.
                var motion=FirearmView.RodMotion(t,true,-right,forward,musket.forward,mouth,track,Channel.z);
                rod.SetPositionAndRotation(motion.head,motion.turn*axis);
                float hold=AtDrill(.476f,ReloadBeat.Draw)-AtDrill(ReloadBeat.Stowed,.949f);
                hand=Arc(hand,motion.hold,hold,-right*.068f);
                palm=Quaternion.Slerp(palm,Root.rotation*Quaternion.Euler(0,0,151+23*motion.roll),hold);
            }
            // Carry the elbow out from the coat as the wrist rises over the muzzle.
            var wrist=hand-palm*Palm(-1)*Root.localScale.x;
            var pole=-right*.76f-up*.74f-forward*(1-.94f*cast);
            Bend(armR.bone,foreR.bone,handR,wrist,pole,palm);
            return true;
        }
    }
}
