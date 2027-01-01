using System.Collections;
using System.Collections.Generic;
using PirateGame.Gunnery;
using PirateGame.Shipwright;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        sealed partial class DeckMix
        {
            // Shorten the wait in the existing audio drill. Leave eligibility,
            // position, mixing and interruption to the normal playback path.
            internal void DueForCheck(bool navy)
            {
                delay=0;
                preferWatch=navy;
            }
            internal bool Chatting => chatter && chatter.isPlaying;

            static void CheckBlend(Ambience bed)
            {
                var a=bed.previous;
                var b=bed.current;
                Verify(a && b && a.isPlaying && b.isPlaying && a.clip!=b.clip && b.volume>0 &&
                    a.outputAudioMixerGroup==VoyageMix.World && b.outputAudioMixerGroup==VoyageMix.World,
                    "two different ambient takes crossfade on World");
            }

            internal IEnumerator CheckNavigation()
            {
                var events=new List<string>();
                Heard=events.Add;
                int Count(string key) => events.FindAll(x=>x.StartsWith(key,System.StringComparison.Ordinal)).Count;
                var map=d.windward;
                Verify(map && rigWind.current && rigWind.current.isPlaying && !breakers.current,"wind only offshore");
                var kb=Application.isBatchMode ? InputSystem.AddDevice<Keyboard>() : Keyboard.current;
                InputSystem.QueueStateEvent(kb,new KeyboardState(Key.M));
                yield return new WaitForSeconds(1.2f);
                Verify(map.ChartVisible && chartOut && Count("ChartOpen")==1 && Count("ChartFold")==0,"hold chart");
                InputSystem.QueueStateEvent(kb,new KeyboardState());
                yield return new WaitForSeconds(.25f);
                Verify(!map.ChartVisible && Count("ChartFold")==1,"fold chart once");
                if(Application.isBatchMode) InputSystem.RemoveDevice(kb);
                d.Equip(0);
                d.testSight=true;
                yield return new WaitForSeconds(.35f);
                d.testSight=false;
                yield return new WaitForSeconds(.45f);
                Verify(Count("GlassRaise")==1 && Count("GlassLower")==1 && Count("GlassStop")==0,"partial raise");
                d.testSight=true;
                yield return new WaitForSeconds(1.18f);
                Verify(d.Spyglass.AtFullZoom && Count("GlassStop")==1,"one click at full zoom");
                d.testSight=false;
                yield return new WaitForSeconds(.31f);
                d.testSight=true;
                yield return new WaitForSeconds(.7f);
                Verify(Count("GlassRaise")==3 && Count("GlassLower")==2 && Count("GlassStop")==2,"reverse twice");
                d.testSight=false;
                d.Equip(1);
                yield return new WaitForSeconds(.12f);
                Verify(!glass.isPlaying && !raising && lift==0 && Count("GlassLower")==2,"stow on swap");
                Debug.Log("PG-Test chart, spyglass hold, reversal, full stop and interruption passed");

                // Follow the normal heading from the opening anchorage. Advance
                // past the empty kilometre, leaving contact to the solo simulation.
                var start=d.sailing.Ship;
                var route=start;
                route.Position=Vector2.up*810;
                route.Heading=0;
                route.Canvas=1;
                route.Setting=3;
                route.Speed=Sailing.FullSpeed;
                route.Anchored=false;
                d.sailing.Ship=route;
                yield return new WaitForSeconds(2);
                Verify(breakers.current && breakers.current.isPlaying && breakers.level>0 &&
                    Vector3.Dot(pan,Vector3.forward)>.25f,"surf on the approach");
                float outer=breakers.level;
                for(int i=0;i<4;i++)
                {
                    foreach(var bed in new[]{rigWind,breakers})
                        bed.current.time=bed.current.clip.length-1.42f;
                    yield return new WaitForSeconds(.23f);
                    CheckBlend(rigWind);
                    CheckBlend(breakers);
                }
                d.InMenu=true;
                yield return new WaitForSeconds(.17f);
                Verify(!rigWind.current.isPlaying && !breakers.current.isPlaying &&
                    !breakers.previous.isPlaying && !rigWind.previous.isPlaying,"pause both sides of blends");
                d.InMenu=false;
                yield return new WaitForSeconds(.24f);
                Verify(rigWind.current.isPlaying && breakers.current.isPlaying,"resume wind and surf");
                for(int i=0;i<140 && !grounded;i++) yield return new WaitForSeconds(.25f);
                Verify(grounded && Count("KeelGrind")==1 && breakers.level>outer,"stronger surf then one grounding");
                var point=d.sailing.Ship.Position;
                yield return new WaitForSeconds(2.7f);
                Verify(Count("KeelGrind")==1 && (point-d.sailing.Ship.Position).magnitude<1,"no repeated grounding");
                Verify(Count("BowSlap")>0,"moving bow met a crest");
                d.sailing.Ship=start;
                yield return new WaitForSeconds(2.4f);
                Verify(!grounded && !breakers.current.isPlaying && !breakers.previous.isPlaying,"clear after retreat");
                route.Position=point;
                d.sailing.Ship=route;
                yield return new WaitForSeconds(.8f);
                Verify(Count("KeelGrind")==2,"fresh approach can ground again");
                d.sailing.Ship=start;
                Heard=null;
                Debug.Log($"PG-Test coastal direction, rotating crossfades, pause, {Count("BowSlap")} waves and two groundings passed");
                yield return new WaitForSeconds(2.45f);
                // Fresh choices for a labelled, complete first round.
                yield return new DeckMix(d).RecordNavigation();
            }

            IEnumerator RecordNavigation()
            {
                var end=new WaitForEndOfFrame();
                var set=new HashSet<AudioClip>();
                Time.captureFramerate=30;
                using var mix=new CannonPlaytest.Mix("PG-Test-Navigation");
                VoyageMix.Level("Master",100);
                VoyageMix.Level("World",100);
                VoyageMix.Level("Crew",0);
                AudioListener.volume=1;
                int frame=0;
                foreach(NavigationCue cue in System.Enum.GetValues(typeof(NavigationCue)))
                {
                    CheckShuffle("DeckAudio/"+cue,3);
                    AudioClip last=null;
                    for(int n=0;n<6;n++)
                    {
                        if(n%3==0) set.Clear();
                        Verify(!NavigationAt(cue,Ear+Vector3.right*100,.2f,16,2),"out of range");
                        var v=NavigationAt(cue,Ear,.23f,16,2,true);
                        Verify(v && v.outputAudioMixerGroup==VoyageMix.World && v.clip!=last &&
                            v.clip.name.StartsWith(cue.ToString(),System.StringComparison.Ordinal) &&
                            set.Add(v.clip),"unique navigation take "+cue+" "+n);
                        last=v.clip;
                        if(n>=3) { v.Stop(); continue; }
                        Debug.Log($"PG-Test navigation {frame} {v.clip.name}");
                        int frames=Mathf.CeilToInt((v.clip.length+(n==2 ? .57f : .22f))*30);
                        bool bed=cue==NavigationCue.RigWind || cue==NavigationCue.ShoreBreak;
                        for(int j=0;j<frames;j++)
                        {
                            if(bed) v.volume=.23f*Mathf.Clamp01(Mathf.Min(j/4f,(v.clip.length*30-j)/6));
                            yield return end;
                            mix.Render();
                            frame++;
                        }
                    }
                }
                AudioListener.volume=0;
                Debug.Log("PG-Test 9 navigation rotations, skipped events and 27 listener takes passed");
            }

            internal void CheckRig()
            {
                // Exercise the replicated phases independently of crew pathfinding.
                // The boarding and morale drills cover the voyage that produces them.
                var f=d.fight;
                f.Begin(Boarding.Phase.Haul,3);
                Grapple(f,true);
                Grapple(f,true);
                f.Clock=.4f;
                Grapple(f,true);
                Grapple(f,true);
                Grapple(default,true);
                Grapple(default,true);
                f.Clock=1;
                Grapple(f,false);
                Grapple(f,true);
                Grapple(default,false);
                var panels=new CanvasState();
                Verify(panels.Observe(1,0,3,0,false)==0 && panels.Observe(1,0,3,2,true)==2 &&
                    panels.Observe(1,0,3,2,true)==0 && panels.Observe(1,0,3,0,true)==2 &&
                    panels.Observe(1,1,3,2,true)==0 && panels.Observe(1,1,1,0,true)==0,
                    "sail loss, restoration, replacement and removal");
            }

            internal void StepInHold()
            {
                var feet=new Vector3(0,d.OnJackal ? DeckLayout.Hold : PirateWalk.Hold,0);
                var t=new StepTrack { Ready=true,Last=feet-Vector3.forward,LastMove=Time.time,Distance=.8f };
                Walk(ref t,feet,true,true,false);
            }

            // A fresh solo listener. Interleave inaudible events between the
            // audible ones, including at the boundary between two shuffles.
            internal IEnumerator CheckEffects()
            {
                var end=new WaitForEndOfFrame();
                var set=new HashSet<AudioClip>();
                Time.captureFramerate=30;
                using var mix=new CannonPlaytest.Mix("PG-Test-Impacts");
                VoyageMix.Level("Master",100);
                VoyageMix.Level("World",100);
                VoyageMix.Level("Crew",0);
                AudioListener.volume=1;
                int frame=0;
                IEnumerator Record(AudioClip clip,int index)
                {
                    Debug.Log($"PG-Test impact {frame} {clip.name}");
                    int frames=Mathf.CeilToInt((clip.length+(index==2 ? .57f : .22f))*30);
                    for(int j=0;j<frames;j++)
                    {
                        yield return end;
                        mix.Render();
                        frame++;
                    }
                }
                foreach(Effect effect in System.Enum.GetValues(typeof(Effect)))
                {
                    CheckShuffle("DeckAudio/"+effect,3);
                    AudioClip last=null;
                    for(int n=0;n<6;n++)
                    {
                        if(n%3==0) set.Clear();
                        var ear=Ear;
                        Verify(!EffectAt(effect,ear+Vector3.right*100,.2f),"outside range");
                        var v=EffectAt(effect,ear+d.eyes.transform.forward*1.4f,.22f);
                        Verify(v && v.outputAudioMixerGroup==VoyageMix.World && v.clip!=last &&
                            v.clip.name.StartsWith(effect.ToString(),System.StringComparison.Ordinal) &&
                            set.Add(v.clip),"unique World take "+effect+" "+n);
                        last=v.clip;
                        // Record one full round. Confirm the next without
                        // repeating it in the listening copy.
                        if(n>=3) { v.Stop(); continue; }
                        yield return Record(v.clip,n);
                    }
                }
                // Two carriages share a bank, and two repair sources share the
                // same kit. Missed events must leave the next audible draw alone.
                var bank=new CannonAudio();
                var kit=d.damage.Fittings;
                var guns=new CannonAudio.Gun[2];
                var tools=new AudioSource[2];
                for(int i=0;i<2;i++)
                {
                    var bed=new GameObject("PG-Test tools").transform;
                    bed.SetParent(d.eyes.transform,false);
                    bed.localPosition=Vector3.forward;
                    guns[i]=new CannonAudio.Gun(bank,bed,bed);
                    tools[i]=bed.gameObject.AddComponent<AudioSource>();
                    tools[i].outputAudioMixerGroup=VoyageMix.World;
                }
                foreach(string cue in new[]{"Tamp","Mallet","Bucket"})
                {
                    AudioClip last=null;
                    for(int n=0;n<6;n++)
                    {
                        if(n%3==0) set.Clear();
                        int i=n%2;
                        var source=tools[i];
                        AudioClip clip;
                        if(cue=="Tamp")
                        {
                            var gun=guns[i];
                            gun.Begin(0,1,i,false);
                            gun.Step(GunCycle.Reload-GunLoading.Elapsed(4.74f,GunCycle.Reload),GunCycle.Reload,true,true,100);
                            gun.Step(GunCycle.Reload-GunLoading.Elapsed(5.39f,GunCycle.Reload),GunCycle.Reload,true,true,100);
                            gun.Begin(0,2,i,false);
                            gun.Step(GunCycle.Reload-GunLoading.Elapsed(4.74f,GunCycle.Reload),GunCycle.Reload,true,true,0);
                            source=TampSource(source.transform);
                            clip=source.clip;
                        }
                        else
                        {
                            AudioClip PlayTool() => cue=="Mallet" ? kit.Strike(source,i==0 ? .75f : 1) : kit.Bail(source);
                            source.enabled=false;
                            Verify(!PlayTool(),"disabled tool source");
                            source.enabled=true;
                            clip=PlayTool();
                        }
                        Verify(source.isPlaying && source.outputAudioMixerGroup==VoyageMix.World &&
                            clip.name.StartsWith(cue,System.StringComparison.Ordinal) && clip!=last &&
                            set.Add(clip),"shared "+cue+" rotation "+n);
                        last=clip;
                        Debug.Log($"PG-Test work {cue} {n} {clip.name}");
                        if(n<3) yield return Record(clip,n);
                        source.Stop();
                    }
                }
                foreach(var source in tools) Destroy(source.gameObject);
                AudioListener.volume=0;
                CheckMeleeSources();
                Debug.Log("PG-Test 33 effect rotations, skipped events and 99 listener takes passed");
            }

            // Alternate player contacts and crew cues on the same listener.
            // The two recorded rounds above have left each shuffle at a boundary.
            void CheckMeleeSources()
            {
                var played=new List<string>();
                Heard=played.Add;
                var player=d.crew[d.LocalId];
                foreach(var (effect,cue) in new[]{(Effect.Cut,CombatCue.MissedCut),
                    (Effect.Thrust,CombatCue.MissedThrust),(Effect.Strike,CombatCue.Cut)})
                {
                    played.Clear();
                    var shot=new Discharge{Shooter=d.LocalId,Melee=true,Origin=Ear,Point=Ear,
                        Kind=effect==Effect.Thrust ? Item.Musket : Item.Cutlass,
                        Surface=effect==Effect.Strike ? PistolSurface.Character : PistolSurface.Air};
                    var round=new HashSet<string>();
                    for(int n=0;n<6;n++)
                    {
                        if(n%3==0) round.Clear();
                        Combat(cue,Ear+Vector3.right*100);
                        if(n%2==0) Contact(player,shot);
                        else Combat(cue,Ear);
                        Verify(played.Count==n+1 && played[n].StartsWith(effect.ToString(),System.StringComparison.Ordinal) &&
                            round.Add(played[n]) && (n==0 || played[n]!=played[n-1]),"player and crew share "+effect);
                    }
                    Debug.Log($"PG-Test shared melee {effect} {string.Join(" ",played)}");
                }
                Heard=null;
            }

            internal IEnumerator CheckBattle()
            {
                // Two snapshots straddling the ear. Replaying the terminal
                // snapshot, an old segment or a shot stopped short must be quiet.
                var shots=new GunBattery.State[1];
                Flight[] tracks=null;
                for(uint n=1;n<=3;n++)
                {
                    var ear=d.Sea.ToWorld(Ear);
                    var left=ear+Vector3.left;
                    left.y=Mathf.Max(left.y,2);
                    var line=new GunBattery.State{Shot=n,Flying=true,Position=left-Vector3.forward*5};
                    shots[0]=line;
                    Track(shots,ref tracks,ear);
                    shots[0].Position=left+Vector3.forward*5;
                    Track(shots,ref tracks,ear);
                    Verify(!tracks[0].Active,"near miss consumed once");
                    Track(shots,ref tracks,ear);
                    var prior=new Flight{Shot=n,Point=line.Position,Active=true};
                    var old=prior;
                    Verify(!Passed(ref old,shots[0],ear,1,out _),"stale ball");
                    line.Flying=false;
                    line.Impact=GunCycle.Impact.Wood;
                    line.Position=left-Vector3.forward;
                    Verify(!Passed(ref prior,line,ear,.1f,out _),"ball stopped short");
                    yield return new WaitForSeconds(.33f);
                }
                // The earlier leak drill already opened the first breach.
                for(int hits=1;hits<=2;hits++)
                {
                    d.SetPracticeHits(hits);
                    yield return new WaitForSeconds(.33f);
                }
                for(int i=0;i<3;i++)
                {
                    d.Hull.ReadWater(new[]{7f,47f,88f}[i]);
                    yield return new WaitForSeconds(.54f);
                    var loop=bilge[i];
                    Verify(loop && loop.loop && loop.isPlaying && loop.volume>bilge[(i+1)%3].volume &&
                        loop.volume>bilge[(i+2)%3].volume && loop.outputAudioMixerGroup==VoyageMix.World,
                        "water level "+i);
                }
                d.InMenu=true;
                yield return new WaitForSeconds(.17f);
                foreach(var v in bilge) Verify(!v.isPlaying,"flood pause");
                d.InMenu=false;
                yield return new WaitForSeconds(.17f);
                foreach(var v in bilge) Verify(v.isPlaying,"flood resume");
                d.SetPracticeHits(0);
                yield return null;
                yield return null;
                foreach(var v in bilge) Verify(!v.isPlaying,"dry hold after reset");
            }
        }

        static AudioSource TampSource(Transform bed) =>
            System.Array.Find(bed.GetComponents<AudioSource>(),
                s=>s.clip && s.clip.name is "Tamp" or "Tamp2" or "Tamp3");

        static void CheckShuffle(string path,int size)
        {
            var takes=new VoiceTakes(path,size);
            var cycle=new HashSet<AudioClip>();
            var recent=new Queue<AudioClip>();
            for(int i=0;i<8*size;i++)
            {
                if(i%size==0) cycle.Clear();
                var clip=takes.Next();
                Verify(clip && !recent.Contains(clip) && cycle.Add(clip),"voice spacing "+path);
                recent.Enqueue(clip);
                if(recent.Count>size/2) recent.Dequeue();
            }
        }

        // Run on a fresh graphical solo client. Mute does not disable play requests.
        IEnumerator CheckDeckSounds()
        {
            helmTest=true;
            if(HasFlag("-navigationCheck"))
            {
                yield return new WaitForSeconds(.5f);
                yield return deckMix.CheckNavigation();
                Application.Quit(0);
                yield break;
            }
            if(HasFlag("-impactCheck"))
            {
                yield return new WaitForSeconds(.5f);
                // Keep normal ship ambience from drawing the drill's next take.
                yield return new DeckMix(this).CheckEffects();
                Application.Quit(0);
                yield break;
            }
            var heard=new Dictionary<string,int>();
            var deckRound=new HashSet<string>();
            string lastStep=null;
            int drySteps=0;
            int Count(string name) => heard.TryGetValue(name,out var n) ? n : 0;
            deckMix.Heard=name=>{
                heard[name]=Count(name)+1;
                if(name is "Step" or "Step2" or "Step3" or "Step4")
                {
                    if(drySteps%4==0) deckRound.Clear();
                    Verify(name!=lastStep && deckRound.Add(name),"shared upper deck footstep rotation");
                    lastStep=name;
                    drySteps++;
                }
                bool world=name=="Whiz" || name.StartsWith("Cut") || name.StartsWith("Thrust") || name.StartsWith("Strike");
                if(!world && !name.StartsWith("Aye") && !name.StartsWith("Flood") && !name.StartsWith("PirateBanter") &&
                   !name.StartsWith("WatchTalk") && !name.StartsWith("Charla") && !name.StartsWith("RaidCry")) return;
                var group=world ? VoyageMix.World : VoyageMix.Crew;
                Verify(System.Array.Exists(GetComponentsInChildren<AudioSource>(),
                    source=>source.clip && source.clip.name==name && source.outputAudioMixerGroup==group),
                    name+" mixer group");
            };
            int Calls(string prefix)
            {
                int total=0;
                foreach(var pair in heard)
                    if(pair.Key.StartsWith(prefix,System.StringComparison.Ordinal)) total+=pair.Value;
                return total;
            }
            CheckShuffle("Boarding/Cheer",4);
            CheckShuffle("DeckAudio/Step",4);
            CheckShuffle("DeckAudio/RoundPass",3);
            CheckShuffle("DeckAudio/HullSplit",3);
            CheckShuffle("DeckAudio/Wreck",2);
            CheckShuffle("DeckAudio/PirateBanter",10);
            CheckShuffle("DeckAudio/RaidCry",6);
            CheckShuffle("SailorAudio/PirateHurt",SailorAudio.Hits);
            CheckShuffle("SailorAudio/Hurt",SailorAudio.Hits);
            CheckShuffle("SailorAudio/Herida",SailorAudio.SpanishHits);
            CheckShuffle("SailorAudio/Aliento",SailorAudio.Falls);
            if(!PatrolBoard && !HasFlag("-boardingDrill") && !HasFlag("-pairedBoardingDrill") &&
               !HasFlag("-soloBoardingDrill")) SetBoardingDrill();
            bool StartAudioFight() => OnJackal ? FixtureGrapple(LocalId) : ApplyGrapple(LocalId,false);
            if(HasFlag("-soundCheck"))
            {
                // Give the sea ten seconds. Stage the last casualties as in
                // the boarding drill so the recording always includes a cheer.
                Time.captureFramerate=30;
                Reactions.Heard=deckMix.Heard;
                bool wounded=false;
                command.Yaw=60;
                var end=new WaitForEndOfFrame();
                using var mix=new CannonPlaytest.Mix("Boarding");
                for(int frame=0;frame<1500;frame++)
                {
                    if(frame==52 || frame==186) deckMix.DueForCheck(frame==186);
                    if(frame==300) Verify(StartAudioFight(),"start recorded boarding");
                    if(!wounded && fight.Stage==Boarding.Phase.Storm && fight.Clock>=1)
                    {
                        Range.Watch[fight.Ship][0].Health.Damage(1);
                        wounded=true;
                    }
                    if(fight.Stage==Boarding.Phase.Storm && fight.Clock>=7)
                    {
                        var guards=Range.Watch[fight.Ship];
                        for(int i=0;i<guards.Length;i++) guards[i].Health.Damage(100);
                    }
                    yield return end;
                    mix.Render();
                    if(fight.Finished && fight.Clock>4.2f) break;
                }
                Verify(fight.Finished && Count("BoardingDrums")==1 &&
                    !transform.Find("BoardingDrums").GetComponent<AudioSource>().isPlaying,"one beat through boarding");
                bool spanish=Range.Brigs[fight.Ship].Spanish;
                Verify(Calls("PirateBanter")==1 && Calls("Charla")== (spanish ? 1 : 0) &&
                    Calls("WatchTalk")== (spanish ? 0 : 1),"one quiet line from each crew");
                Verify(Calls("RaidCry")==1 && !deckMix.Chatting,"pirate reply ends by victory");
                void CheckWatch(bool active,string warning,string order,string rally,string hurt,string fall)
                {
                    int count=active ? 1 : 0;
                    Verify(Calls(warning)==count && Calls(order)==count && Calls(rally)==count,"orders for "+warning);
                    Verify((Calls(hurt)>0)==active && (Calls(fall)>0)==active,"reactions for "+warning);
                }
                CheckWatch(!spanish,"Repel","Brace","Rally","Hurt","LastBreath");
                CheckWatch(spanish,"Alerta","Defensa","Animo","Herida","Aliento");
                Verify(Calls("Cheer")==1 && Calls("Hurrah")+Calls("Victoria")==0,"only the winning pirates cheer");
                Verify(Calls("Yield")+Calls("Rendicion")==0,"no surrender without survivors");
                Debug.Log($"Deck audio recording passed, {fight.Stage}");
                Application.Quit(0);
                yield break;
            }
            yield return new WaitForSeconds(.5f);
            Verify(Calls("Arms")==0 && Count("Draw")==0,"silent join");
            var water=transform.Find("HullWater").GetComponent<AudioSource>();
            var drums=transform.Find("BoardingDrums").GetComponent<AudioSource>();
            Verify(water.loop && water.isPlaying && water.volume>0 && !drums.isPlaying,"water alone before grapple");
            Equip(Inventory.Melee);
            yield return new WaitForSeconds(.15f);
            RequestFirearm(FirearmAction.Fire);
            yield return new WaitForSeconds(.68f);
            RequestFirearm(FirearmAction.Fire);
            yield return new WaitForSeconds(.68f);
            Verify(Calls("Cut")==2 && Count("Draw")==1,"one sweep per cut");
            Equip(Inventory.Melee);
            yield return new WaitForSeconds(.38f);
            Equip(3);
            yield return new WaitForSeconds(.45f);
            RequestFirearm(FirearmAction.Fire);
            yield return new WaitForSeconds(.74f);
            Verify(Calls("Thrust")==1 && Count("Sheathe")==1,"one thrust and one stow");
            Equip(3);
            var start=LocalFeet+new Vector3(.58f,1.48f,-4);
            Verify(PassedEar(start,start+Vector3.forward*8,LocalFeet,out _) &&
                !PassedEar(start,start+Vector3.forward*3,LocalFeet,out _) &&
                !PassedEar(start+Vector3.right*3,start+Vector3.forward*8+Vector3.right*3,LocalFeet,out _),
                "a flyby needs both clearance and proximity");
            PassBy(start,start+Vector3.forward*8,LocalId);
            Verify(Count("Whiz")==0,"no near miss on a direct hit");
            PassBy(start,start+Vector3.forward*8,0);
            Verify(Count("Whiz")==1,"one flyby");
            command.Buttons=DeckLayout.Jump;
            yield return new WaitForSeconds(1.1f);
            Verify(Count("Scuff")==1 && Count("Land")==1,"jump takeoff and landing");
            deckMix.DueForCheck(false);
            yield return new WaitForSeconds(.2f);
            Verify(Calls("PirateBanter")==1 && deckMix.Chatting,"one nearby pirate speaking");
            GiveOrder(CrewAction.Fire,Watch.Poses[0].Recruit);
            yield return new WaitForSeconds(.2f);
            Verify(Calls("Aye")==1 && !deckMix.Chatting,"order interrupts chatter and gets one reply");
            yield return new WaitForSeconds(2.9f);
            // Use the same simulated leak as H in a solo voyage. A swell can
            // lift that opening above the waterline before the first inflow.
            SetPracticeHits(1);
            float deadline=Time.time+8;
            while(Hull.Water<=.01f && Time.time<deadline) yield return null;
            Verify(Hull.Water>.01f,"water reaches the hold");
            yield return new WaitForSeconds(1.1f);
            Verify(Calls("Flood")==1,"water warning once");
            SetPracticeHits(0);
            var chest=new Parcel{Data=new Parcel.State{Id=1,Origin=-1,Slot=-1,Place=Stowage.Loose,
                Kind=Freight.TreasureChest,Feet=LocalFeet}};
            cargo.Items.Add(chest);
            yield return null;
            int drops=Count("Drop");
            Verify(cargo.Take(chest,LocalId),"lift treasure");
            yield return null;
            cargo.Drop(chest,LocalFeet,0,true);
            yield return null;
            Verify(cargo.Take(chest,LocalId),"pick it up again");
            yield return null;
            cargo.Stow(chest);
            yield return null;
            Verify(Count("Lift")==2 && Count("Drop")==drops+1 && Count("Rack")==1 && Count("Coins")==4,
                "one rattle per movement and one rack arrival");
            var bed=new GameObject("Impact sound check").transform;
            var gun=new CannonAudio.Gun(new CannonAudio(),bed,bed);
            void CheckImpact(GunCycle.Impact surface,string expected)
            {
                var shot=new GunBattery.State{Impact=surface,Position=Sea.ToWorld(LocalFeet),Velocity=Vector3.right*80};
                gun.Impact(bed,Sea,eyes.transform.position,shot,false,0);
                Verify(gun.Striking && bed.GetChild(0).GetComponent<AudioSource>().clip.name==expected,expected);
            }
            CheckImpact(GunCycle.Impact.Canvas,"Tear");
            CheckImpact(GunCycle.Impact.Spar,"Spar");
            CheckImpact(GunCycle.Impact.Wood,"HullCrack");
            // Cross both cues in one update, then repeat with separate updates
            // on a powder-room reload. The slide must not replace the second hit.
            AudioClip lastTamp=null;
            void CheckTamp(float duration,bool together)
            {
                void Step(float clock,bool staffed=true) =>
                    gun.Step(duration-GunLoading.Elapsed(clock,duration),duration,staffed,true,0);
                gun.Begin(0,1,0,false);
                Step(4.74f);
                var hit=TampSource(bed);
                Verify(hit && hit.isPlaying && hit.clip!=lastTamp && Mathf.Abs(hit.pitch-1)<.001f,"first tamp");
                var first=hit.clip;
                Step(5.35f);
                if(!together) Step(5.40f);
                Step(5.44f);
                var sources=bed.GetComponents<AudioSource>();
                var slide=System.Array.Find(sources,s=>s.clip && s.clip.name=="Withdraw");
                Verify(hit && hit.isPlaying && hit.clip!=first && Mathf.Abs(hit.pitch-1.09f)<.001f &&
                    slide && slide.isPlaying,"second tamp overlaps withdrawal");
                lastTamp=hit.clip;
                Debug.Log($"PG-Test {duration}s reload {first.name} then {lastTamp.name} under withdrawal");
                gun.Pause(true);
                Verify(!hit.isPlaying && !slide.isPlaying,"pause both rammer sounds");
                gun.Pause(false);
                Verify(hit.isPlaying && slide.isPlaying,"resume both rammer sounds");
                Step(5.45f,false);
                Step(5.45f);
                Verify(!hit.isPlaying && !slide.isPlaying,"stand by stops both without replay");
            }
            CheckTamp(GunCycle.Reload,true);
            CheckTamp(GunCycle.Reload*.8f,false);
            Destroy(bed.gameObject);
            Verify(Count("Gull1")+Count("Gull2")+Count("Gull3")+Count("Gull4")==1,"one passing seabird");
            Verify(Count("BoardingDrums")==0 && StartAudioFight(),"grapple from quiet deck");
            yield return new WaitForSeconds(.45f);
            Verify(drums.loop && drums.isPlaying && drums.volume>0 && Count("BoardingDrums")==1,"one boarding beat");
            InMenu=true;
            yield return new WaitForSeconds(.2f);
            Verify(!water.isPlaying && !drums.isPlaying,"pause both loops");
            InMenu=false;
            yield return new WaitForSeconds(.2f);
            Verify(water.isPlaying && drums.isPlaying && Count("BoardingDrums")==1,"resume without restarting");
            CastOff();
            yield return new WaitForSeconds(.8f);
            Verify(water.isPlaying && !drums.isPlaying,"interruption leaves only sea");
            Verify(Calls("HullSplit")==1,"one breach during leak drill");
            yield return deckMix.CheckBattle();
            Verify(Count("RoundPass")==1 && Count("RoundPass2")==1 && Count("RoundPass3")==1,"flyby rotation");
            Verify(Count("HullSplit")==1 && Count("HullSplit2")==1 && Count("HullSplit3")==1,"split rotation");
            Debug.Log("PG-Test battle rotation, swept shots, breaches and flood mix passed");
            Verify(Calls("HookCatch")+Calls("HookRelease")==0,"cancelling before the catch stays quiet");
            int steps=Calls("WetStep");
            deckMix.StepInHold();
            Verify(Calls("WetStep")==steps,"dry boards");
            SetPracticeHits(1);
            Hull.ReadWater(18);
            yield return new WaitForSeconds(.4f);
            steps=Calls("WetStep");
            deckMix.StepInHold();
            Verify(Calls("WetStep")==steps+1,"splash below the water surface");
            int seals=Calls("SealHull"),patches=Calls("PatchBreak");
            var hole=Hull.Cuts[0];
            bool WorkOnPatch(float time)=>Hull.Work(LocalId,hole.X,OnJackal ? HullDamage.Floor : PirateWalk.Hold,
                hole.Z,HullDamage.Repair,time,hole.Index+1);
            Verify(!WorkOnPatch(.2f),"partial patch");
            yield return new WaitForSeconds(.15f);
            Verify(Calls("SealHull")==seals && WorkOnPatch(Hull.PatchSeconds),"only complete repairs seal");
            yield return new WaitForSeconds(.3f);
            Verify(Calls("SealHull")==seals+1,"one seal");
            SetPracticeHits(7);
            yield return new WaitForSeconds(.3f);
            Verify(Calls("PatchBreak")==patches+1,"same plank reopened");
            SetPracticeHits(0);
            yield return new WaitForSeconds(.2f);
            Verify(Calls("SealHull")==seals+1,"reset stays quiet");
            Debug.Log("PG-Test interrupted repair, seal, patch failure and wet step passed");
            int dropped=Calls("AnchorDrop"),raised=Calls("AnchorLift");
            sailing.Ship.Anchored=!sailing.Ship.Anchored;
            yield return new WaitForSeconds(.3f);
            sailing.Ship.Anchored=!sailing.Ship.Anchored;
            yield return new WaitForSeconds(.3f);
            Verify(Calls("AnchorDrop")==dropped+1 && Calls("AnchorLift")==raised+1,"one anchor cue per change");
            if(OnJackal)
            {
                var rig=Range.JackalHull;
                int torn=Calls("SailRip"),restored=Calls("SailSet");
                var first=rig.State(0);
                for(int i=0;i<3;i++) rig.Tear(new PatrolRange.Contact { Panel=0 });
                yield return new WaitForSeconds(.2f);
                Verify(Calls("SailRip")==torn,"partial damage is not a sail loss");
                rig.Tear(new PatrolRange.Contact { Panel=0 });
                yield return new WaitForSeconds(.35f);
                Verify(Calls("SailRip")==torn+1,"complete sail loss");
                rig.Sync(0,first);
                yield return new WaitForSeconds(.35f);
                Verify(Calls("SailSet")==restored+1,"one restored panel");
            }
            Verify(StartAudioFight(),"second grapple");
            yield return new WaitForSeconds(.2f);
            Verify(drums.isPlaying && Count("BoardingDrums")==2,"beat returns once");
            deckMix.CheckRig();
            Verify(Calls("HookCatch")==1 && Calls("LineTight")==1,"one catch followed by tension");
            Verify(Calls("HookRelease")==1,"one release");
            Debug.Log("PG-Test interrupted cast, grapple phases, mid-haul join and sail changes passed");
            Verify(drySteps>=8,"at least two upper deck footstep rounds");
            Debug.Log($"PG-Test shared upper deck rotation passed for {drySteps} steps");
            deckMix.Heard=null;
            Leave();
            Verify(!Playing && !water.isPlaying && !drums.isPlaying,"leave voyage during boarding");
            Debug.Log("Deck audio passed");
            Application.Quit(0);
        }
    }
}
