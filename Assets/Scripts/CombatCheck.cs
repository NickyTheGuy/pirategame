using System.Collections;
using System.IO;
using System.Globalization;
using UnityEngine;
using static PirateGame.CombatMotion;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        static float Clearance(Vector3 point,Vector3 start,Vector3 end)
        {
            var delta=end-start;
            float along=Mathf.Clamp01(Vector3.Dot(point-start,delta)/Mathf.Max(.0001f,delta.sqrMagnitude));
            return Vector3.Distance(point,start+along*delta);
        }

        static float Gap(CombatStage s,CombatActor opponent,bool musket,bool stock)
        {
            var from=opponent.Grip;
            var a=from.TransformPoint(!stock ? new Vector3(.04f,.015f,.48f) : new Vector3(0,0,-.36f));
            var b=from.TransformPoint(!stock ? new Vector3(.049f,.014f,1.588f) : new Vector3(0,.035f,-.15f));
            float gap=10;
            for(int i=0;i<=80;i++)
            {
                float z=.08f+i*(.596f+s.Lead.Grade*.025f)/80;
                var point=s.Lead.Edge(z);
                if(musket) gap=Mathf.Min(gap,Clearance(point,a,b));
                else{
                    float t=Mathf.Clamp(from.InverseTransformPoint(point).z,.07f,.676f+.025f*opponent.Grade);
                    gap=Mathf.Min(gap,Vector3.Distance(point,opponent.Edge(t)));
                }
            }
            return gap;
        }

        static int Takes(Move move)=>move.HasTakes ? TakeCount : 1;

        static int Heights(Move move) => move.CanMove ? 3 : 1;

        static IEnumerator FootworkCheck(CombatStage s)
        {
            int count=0;
            float drift=0;
            var actor=s.Lead;
            s.Footwork=-1;
            for(int i=0;i<s.Moves.Count;i++)
            {
                s.Choose(i);
                var m=s.Current;
                if(!m.CanMove) continue;
                for(int take=0;take<Takes(m);take++)
                for(int level=-1;level<=1;level++)
                for(int grade=0;grade<3;grade++)
                for(int frame=0;frame<=24;frame++)
                {
                    s.Take=take;
                    s.Height=level;
                    actor.Grade=grade;
                    s.Time=.12f+m.Seconds*frame/24;
                    s.Footwork=-1;
                    s.Draw(false);
                    var hand=actor.Grip.position-s.A.Root;
                    var point=actor.Edge(.7f)-s.A.Root;
                    var elbow=actor.Elbow.position-s.A.Root;
                    for(int mode=0;mode<2;mode++)
                    for(int line=0;line<Directions.Length;line++)
                    {
                        s.Sprint=mode==1;
                        s.Footwork=line;
                        s.Draw(false);
                        var p=s.A.Root;
                        bool thrust=s.Sprint && line!=2 && line!=6;
                        if(s.Current.Action!=(thrust ? Kind.Thrust : m.Action) || !DeckLayout.Clear(p.x,p.z,false,0))
                            throw new System.Exception($"PG-Test moving attack {i+1} line {line} mode {mode} at {p}");
                        if(!thrust || m.Action==Kind.Thrust)
                        {
                            drift=Mathf.Max(drift,(actor.Grip.position-p-hand).magnitude);
                            drift=Mathf.Max(drift,(actor.Edge(.7f)-p-point).magnitude);
                            drift=Mathf.Max(drift,(actor.Elbow.position-p-elbow).magnitude);
                        }
                        count++;
                    }
                }
                s.Footwork=-1;
                s.Sprint=false;
                yield return null;
            }
            if(!(drift<.001f)) throw new System.Exception($"PG-Test swing drift {drift}");
            Debug.Log($"PG-Test moving attacks passed {count} poses, drift {drift*1000:F3} mm");
        }

        // A sprint can cover several centimetres per frame. Measure the
        // elbow relative to its own sailor, on both sides of every crossing.
        static IEnumerator ArmCheck(CombatStage s)
        {
            const int rate=360;
            var actors=new[]{s.Lead,s.Partner,s.Third};
            using var log=new StreamWriter("PG-Test-elbows.csv");
            log.WriteLine("move,grade,height,actor,arm,intervals,peakStepMM,peakChangeMM,peakPhase,take");
            int total=0;
            for(int grade=0;grade<3;grade++)
            {
                foreach(var actor in actors) actor.Grade=grade;
                for(int i=0;i<s.Moves.Count;i++)
                {
                    s.Choose(i);
                    var move=s.Current;
                    int count=Mathf.CeilToInt(rate*move.Seconds);
                    int levels=Heights(move);
                    for(int take=0;take<Takes(move);take++)
                    for(int level=0;level<levels;level++)
                    {
                        s.Take=take;
                        s.Height=levels==1 ? 0 : level-1;
                        bool touching=false;
                        int catches=0;
                        var last=new Vector3[6];
                        var delta=new Vector3[6];
                        var step=new float[6];
                        var change=new float[6];
                        var peak=new float[6];
                        for(int j=0;j<=count;j++)
                        {
                            float phase=(float)j/count;
                            s.Time=.12f+move.Seconds*phase;
                            s.Draw(false);
                            if(move.Action==Kind.Chain)
                            {
                                bool crossed=Gap(s,s.Partner,false,false)<.012f;
                                if(crossed && !touching) catches++;
                                touching=crossed;
                                if(j==count && catches!=2)
                                    throw new System.Exception($"PG-Test chained parries grade {grade} caught {catches} times");
                                for(int a=0;a<2;a++)
                                {
                                    var c=actors[a];
                                    var hand=c.Rig.PalmAt(true);
                                    var elbow=c.Elbow.position;
                                    if(a==1 && (elbow.y>c.Shoulder.position.y-.035f ||
                                        c.Model.Root.InverseTransformDirection(elbow-c.Chest.position).x>.31f))
                                        throw new System.Exception($"PG-Test raised attacking elbow grade {grade} take {take+1} at {phase:F4}");
                                    if(Vector3.Angle(hand-elbow,c.Rig.PalmAxis(true))>60 ||
                                       Clearance(c.Head.position+.05f*Vector3.up,elbow,hand)<.20f)
                                        throw new System.Exception($"PG-Test chain arm {a} grade {grade} at {phase:F4}");
                                }
                            }
                            for(int k=0;k<6;k++)
                            {
                                var actor=actors[k/2];
                                if(!actor.Grip.gameObject.activeSelf) continue;
                                var elbow=k%2==0 ? actor.Elbow : actor.OffElbow;
                                var root=actor.Model.Root;
                                var p=Quaternion.Inverse(root.rotation)*(elbow.position-root.position);
                                var d=p-last[k];
                                if(j>0 && d.magnitude>step[k]) { step[k]=d.magnitude; peak[k]=phase; }
                                if(j>1) change[k]=Mathf.Max(change[k],(d-delta[k]).magnitude);
                                last[k]=p;
                                delta[k]=d;
                                if(j!=count) continue;
                                string arm=k%2==0 ? "right" : "left";
                                log.WriteLine(System.FormattableString.Invariant(
                                    $"{i+1},{grade},{s.Height},{k/2},{arm},{count},{1000*step[k]:F2},{1000*change[k]:F2},{peak[k]:F4},{take+1}"));
                                if(!(step[k]<.030f && change[k]<.022f))
                                    throw new System.Exception($"PG-Test elbow jump {i+1} {move.Name} take {take+1} actor {k/2} {arm} at {peak[k]:F4}");
                                total+=count;
                            }
                        }
                    }
                    if(i%12==0) yield return null;
                }
            }
            Debug.Log($"PG-Test elbows passed {total} arm intervals at {rate} Hz");
        }

        IEnumerator MotionCheck(CombatStage s)
        {
            if(HasFlag("-motionArms"))
            {
                yield return FootworkCheck(s);
                yield return ArmCheck(s);
            }
            var end=new WaitForEndOfFrame();
            int total=0,poses=0;
            float worst=0,closest=1,farthest=0,bend=0,offBend=0;
            float elbowStep=0;
            int pads=0;
            bool matrix=HasFlag("-motionMatrix");
            bool full=matrix || HasFlag("-motionRoster");
            int perGrade=CombatActor.Looks*8;
            int looks=matrix ? perGrade*3 : full ? CombatActor.Looks : 1;
            int start=0;
            // Allow a single grade to be checked in its own player, keeping
            // the same look numbers for comparison with a full matrix.
            if(matrix)
            {
                var args=System.Environment.GetCommandLineArgs();
                int option=System.Array.IndexOf(args,"-motionGrade");
                if(option>=0)
                {
                    if(option+1>=args.Length || !int.TryParse(args[option+1],out int number) || number<0 || number>2)
                        throw new System.ArgumentException("Expected -motionGrade 0, 1 or 2");
                    start=perGrade*number;
                    looks=perGrade;
                }
            }
            Debug.Log($"PG-Test combat {s.Moves.Count} moves, {looks} fittings, {Screen.width} x {Screen.height}");
            using var lane=new StreamWriter("PG-Test-lane.csv");
            lane.WriteLine("move,action,actor,x,z");
            using var contacts=new StreamWriter("PG-Test-crossings.csv");
            contacts.WriteLine("move,technique,phase,gap,second,look,take");
            using var log=new StreamWriter("PG-Test-fit.csv");
            log.WriteLine("look,move,action,actor,reach,offReach,head,chest,free,deck,boot");
            for(int look=start;look<start+looks;look++)
            {
                int suit=look%CombatActor.Looks;
                int face=matrix ? look/CombatActor.Looks%8 : (look+3)%8;
                int grade=matrix ? look/(CombatActor.Looks*8) : look%3;
                s.Lead.Dress(suit,face); s.Lead.Grade=grade;
                if(matrix)
                {
                    s.Partner.Dress(suit+17,face+4);
                    s.Third.Dress(suit+25,face+7);
                }
                s.Partner.Grade=s.Third.Grade=grade;
                for(int i=0;i<s.Moves.Count;i++)
                {
                    s.Choose(i);
                    var m=s.Current;
                    int count=full ? 14 : Mathf.CeilToInt(m.Seconds*60);
                    int levels=Heights(m);
                    var data=new float[3,7];
                    var checkedDeck=new bool[3];
                    Vector3 previous=default;
                    for(int row=0;row<3;row++)
                        for(int j=2;j<7;j++) data[row,j]=100;
                    void Scan(CombatActor actor,CombatMotion.Pose p,int row)
                    {
                        if(p.Tool==Weapon.Empty) return;
                        poses++;
                        if(!checkedDeck[row] && !DeckLayout.Clear(p.Root.x,p.Root.z,false,0))
                        {
                            checkedDeck[row]=true;
                            lane.WriteLine(System.FormattableString.Invariant($"{i},{m.Name},{row},{p.Root.x:F3},{p.Root.z:F3}"));
                        }
                        var rig=actor.Rig;
                        var a=actor.Grip.position;
                        float length=p.Tool switch { Weapon.Axe=>.53f,Weapon.Dagger=>.334f,Weapon.Pike=>1.515f,
                            Weapon.Rapier=>1.10f,Weapon.Sabre=>.872f,Weapon.Musket=>1.59f,Weapon.Pistol=>.32f,
                            Weapon.Bottle=>0,_=>.676f+.025f*actor.Grade };
                        var b=actor.Grip.TransformPoint(0,0,length);
                        float gap=Mathf.Max(rig.ContactError(true),rig.ContactError(false));
                        if(!(gap<.002f && a.sqrMagnitude<200 && b.sqrMagnitude<200)) throw new System.Exception($"PG-Test invalid grip {m.Name} {gap}");
                        worst=Mathf.Max(worst,gap);
                        var wrist=rig.PalmAt(true);
                        var free=rig.PalmAt(false);
                        bend=Mathf.Max(bend,Vector3.Angle(wrist-actor.Elbow.position,rig.PalmAxis(true)));
                        offBend=Mathf.Max(offBend,Vector3.Angle(free-actor.OffElbow.position,rig.PalmAxis(false)));
                        // Independent of the IK target. A seated wrist can still
                        // leave the middle finger floating off its handle.
                        void CheckPad(Transform pad,float along)
                        {
                            var q=actor.Grip.InverseTransformPoint(pad.position);
                            float distance=Mathf.Sqrt(q.x*q.x+q.y*q.y);
                            if(!(distance>.009f && distance<.065f && Mathf.Abs(q.z-along)<.062f))
                                throw new System.Exception($"PG-Test finger off handle {m.Name} {i} actor {row} {q:F4}");
                            closest=Mathf.Min(closest,distance);
                            farthest=Mathf.Max(farthest,distance);
                            pads++;
                        }
                        if(p.Air==0 && p.Release==0 && (p.Tool==Weapon.Cutlass || p.Tool>=Weapon.Rapier))
                            CheckPad(actor.Pad,0);
                        if(p.Tool==Weapon.Pike) CheckPad(actor.OffPad,.496f);
                        if(row==0 && m.Action is Kind.Elbow or Kind.Throw or Kind.Shield)
                        {
                            var face=(m.Action==Kind.Elbow ? actor : s.Partner).Head.position+.05f*Vector3.up;
                            float gapToFace=Mathf.Min(Clearance(face,actor.OffElbow.position,free),
                                Clearance(face,free,free+.115f*rig.PalmAxis(false)));
                            if(!(gapToFace>.14f)) throw new System.Exception($"PG-Test arm across face {m.Name} {gapToFace}");
                        }
                        void Min(int n,float value)=>data[row,n]=Mathf.Min(data[row,n],value);
                        data[row,0]=Mathf.Max(data[row,0],(wrist-actor.Shoulder.position).magnitude/actor.Span);
                        data[row,1]=Mathf.Max(data[row,1],(free-actor.OffShoulder.position).magnitude/actor.OffSpan);
                        Min(2,Clearance(actor.Head.position,a,b));
                        Min(3,Clearance(actor.Chest.position,a,b));
                        if(p.Tool!=Weapon.Musket && p.Tool!=Weapon.Pike) Min(4,Clearance(free,a,b));
                        Min(5,Mathf.Min(a.y,b.y));
                        Min(6,Mathf.Min(actor.Left.position.y,actor.Right.position.y));
                    }
                    for(int take=0;take<Takes(m);take++)
                    for(int l=0;l<levels;l++)
                    for(int j=0;j<=count;j++)
                    {
                        s.Take=take;
                        s.Height=levels==1 ? 0 : l-1;
                        s.Time=.12f+m.Seconds*j/count;
                        s.Draw(false);
                        if(!full)
                        {
                            var elbow=s.Lead.Elbow.position;
                            if(j>0)
                            {
                                float travel=Vector3.Distance(elbow,previous);
                                elbowStep=Mathf.Max(elbowStep,travel);
                            }
                            previous=elbow;
                        }
                        Scan(s.Lead,s.A,0);
                        Scan(s.Partner,s.B,1); Scan(s.Third,s.C,2);
                        total++;
                    }
                    if(m.Action==Kind.Measure && m.Line<=1 || m.Action is Kind.Parry or Kind.Brace or Kind.Emergency or Kind.Chain or Kind.Double or Kind.Riposte or Kind.Clash or Kind.Lock or Kind.PointParry)
                    {
                        float beat=m.Action switch { Kind.Chain=>.25f,Kind.Riposte=>.31f,Kind.Clash=>.475f,_=>.50f };
                        for(int take=0;take<Takes(m);take++)
                        for(int tap=0;tap<(m.Action==Kind.Chain ? 2 : 1);tap++)
                        {
                            s.Take=take;
                            s.Time=.12f+m.Seconds*(beat+.5f*tap);
                            s.Draw(false);
                            float gap=Gap(s,s.Partner,s.B.Tool==Weapon.Musket,m.Action==Kind.PointParry && m.Line==2);
                            float other=m.Action==Kind.Double ? Gap(s,s.Third,false,false) : 0;
                            if(!(gap<.012f && other<.012f)) throw new System.Exception($"PG-Test blade gap {m.Name} {gap} / {other}");
                            contacts.WriteLine(System.FormattableString.Invariant($"{i},{m.Name},{beat+.5f*tap:F2},{gap:F4},{other:F4},{look},{take+1}"));
                        }
                    }
                    for(int row=0;row<3;row++)
                    {
                        if(data[row,0]==0) continue;
                        if(checkedDeck[row] && !(row==1 && m.Action is Kind.Mast or Kind.Cannon))
                            throw new System.Exception($"PG-Test obstructed deck {m.Name} actor {row}");
                        if(data[row,0]>1.01f || data[row,1]>1.01f || data[row,2]<.125f || data[row,3]<.15f ||
                            data[row,4]<.07f || data[row,5]<0 || data[row,6]<0)
                            throw new System.Exception($"PG-Test reach or clearance {m.Name} actor {row} look {look}");
                        log.Write($"{look},{i},{m.Group} / {m.Name},{row}");
                        for(int j=0;j<7;j++) log.Write(","+data[row,j].ToString("F4",CultureInfo.InvariantCulture));
                        log.WriteLine();
                    }
                    if(i%(matrix ? 120 : 10)==0) { log.Flush(); yield return null; }
                    if(!full && (m.Action==Kind.Measure || i%7==0 || m.Action is Kind.Lock or Kind.Finish or Kind.PointParry or Kind.Rail or Kind.Mast or Kind.Cannon or Kind.Double or Kind.Kick))
                    {
                        s.Time=.12f+m.Seconds*(m.Action switch {
                            Kind.Finish=>.62f,Kind.Cut=>m.Power==0 ? .38f : .61f,
                            Kind.Mast or Kind.Rail or Kind.Cannon=>.82f, _=>.5f });
                        s.Height=0;
                        s.Draw();
                        yield return end;
                        view.Capture($"PG-Test-{i:D3}",1280); yield return null;
                    }
                }
                if(full && (!matrix || look%50==0))
                {
                    s.Choose(s.Moves.FindIndex(m=>m.Action==Kind.Cut && m.Power==look%3)); s.Time=.44f; s.Draw(); yield return end;
                    view.Capture($"PG-Test-Outfit-{look:D2}",1280); yield return null;
                }
                log.Flush();
                Debug.Log($"PG-Test look {look} {s.Lead.Name} samples {total}");
            }
            s.Height=0;
            if(!full)
            {
                s.First=true;
                foreach(int i in new[]{0,6,18,39,46,64,71,91,92,103,115,119,170,s.Moves.Count-1})
                {
                    s.Choose(i); s.Time=.12f+s.Current.Seconds*.48f; s.Draw();
                    yield return end;
                    view.Capture($"PG-Test-Eye-{i:D3}",1920); yield return null;
                }
            }
            // Exercise the same click paths as the standalone browser at 16:9.
            s.Lead.Dress(9,3);
            s.Hide=false;
            s.First=false;
            int parry=s.Moves.FindIndex(m=>m.Action==Kind.Parry);
            s.Choose(parry); s.Time=.76f;
            yield return null; s.Draw(); s.Paint(false,Vector2.left,false);
            yield return end; view.Capture("PG-Test-Controls",Screen.width);
            yield return null; s.Draw(); s.Paint(false,new(75,32),true);
            yield return end; view.Capture("PG-Test-List",Screen.width);
            yield return null;
            void Click(float x,float y)
            {
                s.Paint(false,new(x,y),true);
                s.Draw();
                s.Paint(false,Vector2.left,false);
            }
            Click(288,127);
            if(s.Index!=parry+1) throw new System.Exception("PG-Test list selection");
            Click(410,612);
            float frozen=s.Time;
            Vector3 point=s.Lead.Grip.position;
            Click(940,612);
            Click(1046,34);
            Click(991,612);
            Click(1082,612);
            if(!s.Paused || !s.First || s.Lead.Suit!=10 || s.Lead.Face!=4 || s.Time!=frozen || s.Index!=parry+1)
                throw new System.Exception("PG-Test paused comparison");
            Click(1046,34); Click(642,612);
            if(Vector3.Distance(s.Lead.Grip.position,point)>.001f) throw new System.Exception("PG-Test scrub drift");
            Click(1046,80);
            if(s.HandView!=1 || !s.Paused || s.Time!=frozen) throw new System.Exception("PG-Test grip camera");
            var wrist=s.Lead.Rig.PalmAt(true);
            float elevation=s.Elevation;
            foreach(float tilt in new[]{-85f,85f,elevation})
            {
                s.Elevation=tilt;
                s.Draw();
                if(!s.Paused || s.Time!=frozen || Vector3.Distance(wrist,s.Lead.Rig.PalmAt(true))>.0001f)
                    throw new System.Exception("PG-Test hand camera tilt moved the wrist");
            }
            yield return end; view.Capture("PG-Test-RightHand",Screen.width);
            yield return null;
            Click(1046,80);
            if(s.HandView!=2 || s.First || s.Time!=frozen) throw new System.Exception("PG-Test off hand camera");
            yield return end; view.Capture("PG-Test-LeftHand",Screen.width);
            yield return null;
            Click(1046,80);
            if(s.HandView!=0 || s.Index!=parry+1) throw new System.Exception("PG-Test hand camera exit");
            Click(63,612);
            s.Time+=.015f;
            Click(940,612); Click(1046,34);
            if(s.Paused || !s.First || Mathf.Abs(s.Time-frozen-.015f)>.00001f || s.Index!=parry+1)
                throw new System.Exception($"PG-Test moving comparison paused={s.Paused} eye={s.First} t={s.Time} began={frozen} move={s.Index}");
            Click(135,612);
            if(s.Time!=0 || s.Paused) throw new System.Exception("PG-Test replay");
            s.Choose(0); s.Time=.43f;
            Click(730,80);
            if(s.Footwork!=0 || s.Current.Action!=Kind.Cut) throw new System.Exception("PG-Test stepping cut");
            Click(915,80);
            if(!s.Sprint || s.Current.Action!=Kind.Thrust || s.Time!=.43f) throw new System.Exception("PG-Test sprint thrust");
            yield return end; view.Capture("PG-Test-Footwork",Screen.width);
            Click(840,80); Click(840,80);
            if(s.Footwork!=2 || s.Current.Action!=Kind.Cut || s.Time!=.43f) throw new System.Exception("PG-Test lateral cut");
            s.Footwork=-1;
            s.Sprint=false;
            s.Choose(s.Moves.FindIndex(m=>m.Action==Kind.Recoil && m.Line==0));
            s.First=false;
            s.Time=s.Duration-.01f;
            s.Advance(.02f);
            if(s.Take!=1) throw new System.Exception("PG-Test take did not advance");
            s.Time=.12f+.6f*s.Current.Seconds;
            s.Draw();
            var reaction=s.Partner.Head.position;
            Click(530,80);
            if(!s.Locked || s.Take!=1) throw new System.Exception("PG-Test lock current take");
            Click(530,80);
            if(s.Take!=2 || Vector3.Distance(reaction,s.Partner.Head.position)<.02f)
                throw new System.Exception("PG-Test unchanged hit reaction");
            yield return end; view.Capture("PG-Test-Take",Screen.width);
            s.Time=.12f+.17f*s.Current.Seconds; s.Draw();
            var wind=s.Lead.Grip.position;
            s.Advance(s.Duration);
            if(s.Take!=2) throw new System.Exception("PG-Test take lock");
            Click(530,80);
            if(s.Locked || s.Take!=0 || Vector3.Distance(wind,s.Lead.Grip.position)<.02f)
                throw new System.Exception("PG-Test unchanged windup");
            Debug.Log("PG-Test take cycle, lock, attack and response passed");
            Debug.Log("PG-Test browse, scrub, switch rig, grade, view and replay passed");
            if(!full) Debug.Log($"PG-Test largest lead elbow step {elbowStep*1000:F1} mm");
            Debug.Log($"PG-Test hand landmarks {pads} radii {closest*1000:F1}-{farthest*1000:F1} mm, peak wrist turn {bend:F1} / {offBend:F1}");
            Debug.Log($"PG-Test combat passed {s.Moves.Count} moves, {total} samples, {poses} actors, {looks} looks, wrist {1000*worst:F3} mm");
        }
    }
}
