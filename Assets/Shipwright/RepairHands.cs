using UnityEngine;

namespace PirateGame.Shipwright
{
    // The close camera has cropped copies of the same two sleeves and grip
    // shapes used for the hook and bottle. Place the grips on the wood first,
    // then turn the cuffs and gather the linen around the camera-space elbows.
    internal sealed partial class PirateModel
    {
        internal void FrameWork(Transform eye,Vector3 right,Quaternion rightPalm,float rightCurl,
            Vector3 left,Quaternion leftPalm,float leftCurl,float rightTight=1,float leftTight=1,
            float spread=0,float brace=0,float lean=0)
        {
            Root.SetPositionAndRotation(eye.TransformPoint(0,-1.48f,0),eye.rotation);
            if(freeHands>=0) SetGrip(freeHands,100);
            void Put(int side,Joint hand,Vector3 centre,Quaternion palm,float curl)
            {
                var pad=PalmPad;
                pad.x*=side;
                var offset=Vector3.Lerp(pad,Palm(side),Mathf.InverseLerp(45,95,curl));
                hand.bone.SetPositionAndRotation(centre-palm*(offset*Root.localScale.x),palm*hand.RestInModel);
                Shape(side,curl,side>0 ? rightTight : leftTight);
            }
            Put(1,handL,right,rightPalm,rightCurl);
            Put(-1,handR,left,leftPalm,leftCurl);
            FitWorkSleeves(eye,spread,brace,lean);
        }

        void FitWorkSleeves(Transform eye,float spread=0,float brace=0,float lean=0)
        {
            FrameSleeves(eye,spread,brace:brace,lean:lean);
            void Gather(int index,Transform upper,Transform lower,Transform wrist)
            {
                var before=lower.position-upper.position;
                var after=wrist.position-lower.position;
                float fold=Mathf.InverseLerp(.99f,-.32f,Vector3.Dot(before.normalized,after.normalized));
                if(index>=0) SetGrip(index,fold*100);
            }
            Gather(sleeveL,upperL,lowerL,handL.bone);
            Gather(sleeveR,upperR,lowerR,handR.bone);
        }
    }

    internal sealed partial class RepairTools
    {
        Transform timber,cleat,bail,spill;
        readonly Transform[] nails=new Transform[5];
        PirateModel arms;
        Mesh armMesh,surface,stream;
        float lastPatch,lastStroke,release,entry;
        Transform opening;
        HullDamage.Hole cut;
        int task;
        internal bool Active => task!=0;
        static readonly Vector3 top=new(0,.271f,0);
        static readonly Vector3 face=new(0,.27f,.0925f);
        static float S(float value,float from,float to) =>
            Mathf.SmoothStep(0,1,Mathf.InverseLerp(from,to,value));

        void FitTools(Transform parent,BreachView.Kit kit)
        {
            timber=new GameObject("Patch in hand").transform;
            timber.SetParent(parent,false);
            BreachView.Piece(timber,"Brace",kit.Plank,Vector3.zero,new Vector3(.5f,.165f,.038f));
            BreachView.Piece(timber,"Oakum",kit.Shadow,new Vector3(0,0,.026f),new Vector3(.478f,.154f,.014f));
            foreach(int sign in new[]{-1,1})
                BreachView.Piece(timber,"Staple",kit.Iron,new Vector3(-.172f,.065f*sign,-.051f),
                    new Vector3(.028f,.018f,.077f));
            cleat=BreachView.Piece(timber,"Brace grip",kit.Split,new Vector3(-.172f,0,-.074f),
                new Vector3(.031f,.065f,.031f),0,PrimitiveType.Cylinder);
            for(int i=0;i<nails.Length;i++)
            {
                var mark=new Vector3(i switch{0=>.145f,1=>.024f,2=>.157f,3=>-.039f,_=>.071f},
                    i%3==0 ? .042f : i%3==1 ? .017f : -.043f,-.026f);
                nails[i]=BreachView.Piece(timber,"Nail "+(i+1),kit.Iron,mark,new Vector3(.025f,.025f,.016f),
                    0,PrimitiveType.Sphere);
            }
            timber.gameObject.SetActive(false);

            // A hinged bail can stay in the hand as the bottom of the pail
            // swings forward. Rest the crossbar on both forged side pieces.
            bail=new GameObject("Bucket bail").transform;
            bail.SetParent(parent,false);
            foreach(int sign in new[]{-1,1})
            {
                BreachView.Piece(bail,"Iron lug",kit.Iron,new Vector3(sign*.127f,0,0),
                    new Vector3(.028f,.028f,.028f),0,PrimitiveType.Sphere);
                BreachView.Piece(bail,"Bail end",kit.Iron,new Vector3(sign*.127f,top.y*.5f,0),
                    new Vector3(.013f,top.y*.5f,.013f),0,PrimitiveType.Cylinder);
            }
            BreachView.Piece(bail,"Bail grip",kit.Plank,top,new Vector3(.029f,.134f,.029f),90,PrimitiveType.Cylinder);
            bail.gameObject.SetActive(false);
            load.localScale=Vector3.one;
            surface=load.GetComponent<MeshFilter>().sharedMesh=new Mesh { name="Bucket water" };
            spill=BreachView.Piece(pail,"Pour",kit.Water,Vector3.zero,Vector3.one);
            stream=spill.GetComponent<MeshFilter>().sharedMesh=new Mesh { name="Spilling water" };
        }

        public void Reset()
        {
            task=0;
            cut=null;
            opening=null;
            if(arms!=null) arms.Root.gameObject.SetActive(false);
            timber.gameObject.SetActive(false);
            mallet.gameObject.SetActive(false);
            pail.gameObject.SetActive(false);
            bail.gameObject.SetActive(false);
        }

        public void Animate(DeckSession deck,bool quiet,float patch,float stroke,Transform target,HullDamage.Hole active)
        {
            bool busy=quiet || !deck.UsingWorkHands;
            int next=busy ? 0 : patch>0 ? 1 : stroke>0 ? 2 : 0;
            if(next==0 && task==0) return;
            if(arms==null)
            {
                arms=new PirateModel(PirateModel.Player,mallet.parent,armsOnly:true);
                armMesh=arms.FirstPersonArms();
            }
            if(next!=0)
            {
                if(next!=task || next==1 && opening!=target)
                {
                    arms.Dress(deck.Bag?.Outfit ?? 0,attire:deck.Bag?.Attire ?? 0,face:deck.LocalFace);
                    task=next;
                    lastStroke=lastPatch=entry=0;
                    opening=target;
                    cut=active;
                }
                else if(release>0) entry*=1-S(release,0,1);
                entry=Mathf.MoveTowards(entry,1,Time.deltaTime/.20f);
                release=0;
            }
            else
            {
                release=busy ? 1 : Mathf.MoveTowards(release,1,Time.deltaTime/.19f);
                if(release>=1) { Reset(); return; }
            }
            arms.Root.gameObject.SetActive(task!=0);
            timber.gameObject.SetActive(task==1);
            mallet.gameObject.SetActive(task==1);
            pail.gameObject.SetActive(task==2);
            bail.gameObject.SetActive(task==2);
            float down=1-S(entry,0,1)*(1-S(release,0,1));
            if(task==1)
            {
                // The final knock also completes the patch, so its progress is
                // already back at zero on that simulation tick.
                int before=(int)(lastPatch*5);
                if(patch>0) lastPatch=patch;
                else if(cut?.Patched==true) lastPatch=1;
                int after=(int)(lastPatch*5);
                Patch(after>before ? after*.2f : lastPatch,down);
            }
            else
            {
                if(stroke>0)
                {
                    // Interpolate between fixed ticks. The seam is the dip
                    // back below the frame, not the top of the pour.
                    float t=stroke<lastStroke ? stroke : Mathf.Min(lastStroke+Time.deltaTime/HullDamage.StrokeSeconds,stroke);
                    lastStroke=Mathf.Max(stroke-.029f,t);
                }
                Bucket(lastStroke,down,Quaternion.Inverse(deck.Sea.Rotation)*Vector3.down,
                    JackalScuppers.Catch(deck,deck.transform.TransformPoint(deck.LocalFeet),eyes.forward));
            }
        }

        void Patch(float progress,float down)
        {
            // Each integer crossing is also the impact cue in BreachView.
            float clock=progress*5;
            int nail=Mathf.Clamp(Mathf.CeilToInt(clock)-1,0,nails.Length-1);
            float beat=clock-nail;
            float wind=S(beat,.045f,.58f);
            float drive=S(beat,.61f,1);
            float raised=wind-drive;
            float recoil=4*S(beat,0,.23f)*(1-S(beat,0,.23f));
            float pull=raised+.12f*recoil;
            float roll=Mathf.Sin(clock*Mathf.PI)*2;
            var deck=eyes.TransformPoint(-.018f,-.071f-.016f*raised,.58f+.005f*drive);
            var orientation=eyes.rotation*Quaternion.Euler(3,-8,-4+roll);
            // When close, brace directly on the hull. The repair rules also
            // allow work several metres away. Set the nails in hand there,
            // rather than extending an arm beyond the shoulder's reach.
            if(opening)
            {
                var seat=opening.TransformPoint(0,0,.066f);
                var line=seat-eyes.position;
                float facing=S(Vector3.Dot(eyes.forward,line.normalized),.82f,.985f);
                float near=(1-S(line.magnitude,.62f,.84f))*facing;
                near*=S(Vector3.Dot(eyes.forward,-opening.forward),.3f,.75f);
                // Sight the brace against the opening before the last blows.
                // Stop at arm's length if the worker is at a distant station.
                var reach=eyes.position+line.normalized*.606f;
                deck=Vector3.Lerp(deck,reach,facing*(.43f+.56f*S(progress,.53f,.96f)));
                deck=Vector3.Lerp(deck,seat,near);
                orientation=Quaternion.Slerp(orientation,Quaternion.LookRotation(-opening.forward,eyes.up),near);
            }
            var lower=eyes.TransformVector(0,-.68f*down,-.09f*down);
            timber.SetPositionAndRotation(deck+lower,orientation);
            for(int i=0;i<nails.Length;i++)
            {
                var p=nails[i].localPosition;
                p.z=-.033f+.012f*S(clock,i+.935f,i+1);
                nails[i].localPosition=p;
            }
            var head=Vector3.Lerp(nails[Mathf.Max(0,nail-1)].position,nails[nail].position,S(beat,.16f,.60f));
            head-=timber.forward*.008f;
            head+=eyes.TransformVector(.106f*pull,.126f*pull,-.111f*pull);
            var angle=orientation*Quaternion.Euler(-28*pull,12*pull,9+12*raised);
            mallet.SetPositionAndRotation(head-angle*face,angle);
            var grip=mallet.TransformPoint(0,.035f,0);
            var blade=Quaternion.LookRotation(cleat.up,eyes.TransformPoint(-.26f,-.25f,-.04f)-cleat.position);
            var turn=Quaternion.LookRotation(mallet.up,eyes.TransformPoint(.36f,-.29f,-.06f)-grip);
            arms.FrameWork(eyes,grip,turn,100,cleat.position,blade,100,.41f+.12f*drive,.71f);
        }

        void Bucket(float t,float down,Vector3 downOnDeck,Vector3 catchAt)
        {
            // The loaded pail trails the wrist on the way up. The free hand
            // takes its weight at the rim and pushes the bottom out to pour.
            float dip=S(t,.0f,.115f)-S(t,.115f,.246f);
            float lift=S(t,.132f,.529f)-S(t,.80f,.997f);
            float tip=S(t,.538f,.79f)-S(t,.815f,.995f);
            float support=S(t,.228f,.468f)-S(t,.868f,.99f);
            float check=S(t,.44f,.525f)-S(t,.525f,.614f);
            var hand=eyes.TransformPoint(.221f-.141f*lift+.083f*tip,
                -.308f-.064f*dip+.421f*lift-.046f*tip+.013f*check-.42f*down,.491f+.052f*lift-.095f*tip);
            // Empty over the side. The bail swings towards the holder as
            // the other palm rolls the base up and away, clear of the cuff.
            var level=eyes.rotation*Quaternion.Euler(0,-6*tip,-6*lift+4*check-93*tip);
            var handle=level*Quaternion.Euler(-9+4*lift-48*tip,0,0);
            var hinge=hand-handle*top;
            bail.SetPositionAndRotation(hinge,handle);
            var angle=level*Quaternion.Euler(-11-11*dip+3*lift+24*tip,0,0);
            pail.SetPositionAndRotation(hinge-angle*Vector3.up*.068f,angle);
            // Grip the near end, and let the wood turn inside the hand as
            // the pail swings. Aiming the palm at the shoulder would send
            // the arm through the bail when the pail rolls over.
            hand+=bail.right*.024f;
            var tilt=Quaternion.AngleAxis(4-19*lift+22*tip,Vector3.right);
            var grasp=Quaternion.LookRotation(-bail.right,level*tilt*Vector3.back);
            var bottom=pail.TransformPoint(-.026f,-.143f,-.039f);
            var lower=Vector3.Lerp(eyes.TransformPoint(-.268f,-.638f,.37f),bottom,support);
            lower-=pail.up*(.111f*4*support*(1-support));
            // Turn on the base without lifting the palm off it. As the
            // bucket tips, let the fingers sweep towards the far rim.
            var palm=Quaternion.LookRotation(-pail.right,-pail.forward)*
                Quaternion.AngleAxis(16-31*tip,Vector3.right);
            arms.FrameWork(eyes,hand,grasp,100,lower,palm,30,spread:1.21f*tip);
            Water(t,tip,downOnDeck,catchAt);
        }

        const int sides=32,rows=12,ribs=8,spray=10;
        readonly Vector3[] pool=new Vector3[sides+1],waterfall=new Vector3[(rows+1)*ribs+4*spray];
        readonly int[] fan=new int[sides*3],strip=new int[rows*ribs*6+12*spray];

        // A handful of small drops break the column as it meets the
        // lining. Use the same hull-relative gravity and the same stroke
        // as the pail instead of an independent particle clock.
        void BreakStream(Vector3 at,Vector3 gravity,float t,float force)
        {
            var across=Vector3.Cross(gravity,Mathf.Abs(gravity.z)<.9f ? Vector3.forward : Vector3.right).normalized;
            var depth=Vector3.Cross(across,gravity);
            for(int i=0;i<spray;i++)
            {
                float f=Mathf.Repeat((t-.69f)*(6.8f+i%3)+.618034f*i,1);
                var dir=across*Mathf.Cos(i*2.4f)+depth*Mathf.Sin(i*2.4f);
                float peak=.046f+.019f*(i%4);
                var centre=at+(dir*(.024f+.078f*f)-gravity*(4*peak*f*(1-f)))*force;
                int k=(rows+1)*ribs+i*4;
                float width=force*(.009f-.006f*f);
                waterfall[k]=centre-gravity*(width*1.89f);
                waterfall[k+1]=centre+across*width;
                waterfall[k+2]=centre+(-.5f*across+.866f*depth)*width;
                waterfall[k+3]=centre+(-.5f*across-.866f*depth)*width;
                int v=rows*ribs*6+i*12;
                for(int j=0;j<3;j++)
                {
                    strip[v++]=k;
                    strip[v++]=k+j+1;
                    strip[v++]=k+(j+1)%3+1;
                }
                strip[v++]=k+1;
                strip[v++]=k+3;
                strip[v]=k+2;
            }
        }

        void Water(float t,float tip,Vector3 downOnDeck,Vector3 catchAt)
        {
            // Clip a horizontal free surface to the staves and the bottom.
            // The stream starts on its lowest rim in the very same frame.
            var gravity=pail.InverseTransformDirection(downOnDeck);
            var across=new Vector3(gravity.x,0,gravity.z);
            var high=across.sqrMagnitude<.00001f ? Vector3.forward : across.normalized;
            var side=Vector3.Cross(Vector3.up,high);
            float slope=across.magnitude/Mathf.Max(.002f,-gravity.y);
            float fill=S(t,.04f,.29f)-S(t,.65f,.787f);
            bool wet=fill>.01f && gravity.y<-.002f;
            load.gameObject.SetActive(wet);
            if(wet)
            {
                const float radius=.106f;
                float height=Mathf.Min(Mathf.Lerp(-.09f,.069f,fill),.11f-slope*radius);
                float chord=Mathf.Clamp((-.10f-height)/Mathf.Max(.0001f,slope),-radius,radius);
                float arc=Mathf.Acos(chord/radius);
                float middle=(chord+radius)*.5f;
                pool[0]=high*middle+Vector3.up*(height+middle*slope);
                for(int i=0;i<sides;i++)
                {
                    float a=arc*(2f*i/(chord<=-radius ? sides : sides-1)-1);
                    float z=radius*Mathf.Cos(a);
                    pool[i+1]=side*(radius*Mathf.Sin(a))+high*z+Vector3.up*(height+z*slope);
                    fan[i*3+1]=i+1;
                    fan[i*3+2]=(i+1)%sides+1;
                }
                surface.vertices=pool;
                surface.triangles=fan;
                surface.RecalculateNormals();
            }
            float pour=(S(t,.59f,.699f)-S(t,.75f,.831f))*S(tip,.09f,.30f);
            spill.gameObject.SetActive(pour>.02f);
            if(pour<=.02f) return;
            var lip=Vector3.up*.112f+high*.111f;
            var impulse=Vector3.up*.337f+high*.18f;
            float fall=.69f;
            bool collected=false;
            if(catchAt!=default)
            {
                // Take the stream off the real downhill rim. Its arc
                // responds to deck roll even as the worker tips the pail.
                var delta=pail.InverseTransformPoint(catchAt)-lip;
                float drop=Vector3.Dot(gravity,delta);
                if(drop>.035f && delta.sqrMagnitude<1.68f)
                {
                    float flight=Mathf.Clamp(.175f+.217f*drop,.19f,.336f);
                    fall=4.905f*flight*flight;
                    impulse=delta-gravity*fall;
                    collected=true;
                    var width=Vector3.Cross(gravity,impulse);
                    if(width.sqrMagnitude>.0001f) side=width.normalized;
                }
            }
            float length=S(t,.589f,.717f);
            for(int i=0;i<=rows;i++)
            {
                float u=i/(float)rows*length;
                var path=lip+impulse*u+gravity*(u*u*fall);
                var depth=Vector3.Cross(impulse+gravity*(2*fall*u),side).normalized;
                float width=.046f*pour*(1-.67f*u);
                for(int j=0;j<ribs;j++)
                {
                    int start=i*ribs+j;
                    float a=2*Mathf.PI*j/ribs;
                    waterfall[start]=path+width*(side*Mathf.Cos(a)+depth*(.31f*Mathf.Sin(a)));
                    if(i==rows) continue;
                    int index=start*6,adjacent=i*ribs+(j+1)%ribs;
                    strip[index]=strip[index+3]=start;
                    strip[index+1]=adjacent;
                    strip[index+2]=strip[index+4]=adjacent+ribs;
                    strip[index+5]=start+ribs;
                }
            }
            BreakStream(lip+impulse+gravity*fall,gravity,t,collected ? S(length,.87f,1)*Mathf.Sqrt(pour) : 0);
            stream.vertices=waterfall;
            stream.triangles=strip;
            stream.RecalculateNormals();
        }
    }
}
