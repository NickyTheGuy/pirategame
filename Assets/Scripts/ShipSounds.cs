using System.Collections.Generic;
using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        sealed partial class DeckMix
        {
            AudioSource wash,water,sail,drums,speech;
            readonly VoiceTakes aye=new("DeckAudio/Aye",4), arms=new("DeckAudio/Arms",4);
            readonly VoiceTakes charge=new("DeckAudio/Charge",5), heave=new("DeckAudio/Heave",4);
            readonly VoiceTakes flood=new("DeckAudio/Flood",4), laughter=new("DeckAudio/Laugh",4);
            readonly VoiceTakes prize=new("DeckAudio/Prize",3), repel=new("DeckAudio/Repel",4);
            readonly VoiceTakes brace=new("DeckAudio/Brace",4), rally=new("DeckAudio/Rally",13);
            readonly VoiceTakes cheer=new("Boarding/Cheer",4), hurrah=new("Boarding/Hurrah",3);
            readonly VoiceTakes yieldCalls=new("DeckAudio/Yield",3), rendicion=new("DeckAudio/Rendicion",3);
            readonly VoiceTakes alerta=new("DeckAudio/Alerta",2), defensa=new("DeckAudio/Defensa",2);
            readonly VoiceTakes animo=new("DeckAudio/Animo",10), victoria=new("Boarding/Victoria",3);
            float cheerAt=-1;
            AudioSource guardCall;
            Boarding.Phase lastStage;
            int nextGuard;
            float nextRally;
            readonly System.Random birds=new();
            float birdDelay;
            int lastBird;
            int speaker,voiceId;
            float wheel,nextWheel,nextTimber,nextRope,nextCall,nextFlood;
            int setting,caller,spokenCarriers;
            bool wet,storm,hauling,anchored;
            Dictionary<int,Stowage> loads=new(),current=new();

            void ResetShip()
            {
                EndHail();
                System.Array.Clear(traders,0,traders.Length);
                ResetNavigation();
                if(wash) wash.Stop();
                if(water) water.Stop();
                if(sail) sail.Stop();
                if(drums) drums.Stop();
                speech=null;
                chatter=null;
                loads.Clear();
                current.Clear();
                nextCall=nextFlood=nextWheel=nextPass=0;
                spokenCarriers=0;
                lastStage=Boarding.Phase.Free;
                cheerAt=-1;
                guardCall=null;
                caller=0;
            }

            void PauseShip(bool stop)
            {
                PauseNavigation(stop);
                if(!wash) return;
                if(stop) { wash.Pause(); water.Pause(); sail.Pause(); drums.Pause(); }
                else { wash.UnPause(); water.UnPause(); sail.UnPause(); drums.UnPause(); }
            }

            AudioSource Loop(string name)
            {
                var v=new GameObject(name).AddComponent<AudioSource>();
                v.outputAudioMixerGroup=VoyageMix.World;
                v.transform.SetParent(d.transform,false);
                v.playOnAwake=false;
                v.dopplerLevel=0;
                v.loop=true;
                v.priority=165;
                v.clip=clips[name];
                return v;
            }

            void Seabirds(float open)
            {
                // Count only unpaused time. Keep the sky quiet through the
                // fight and leave space after the final cheer or a crew call.
                if(open<.8f || d.fight.Active || d.Hull.Lost || d.Range.Engaged) return;
                birdDelay-=Time.deltaTime;
                if(birdDelay>0 || speech || chatter) return;
                lastBird=(lastBird+birds.Next(1,4))%4;
                float angle=(float)birds.NextDouble()*2*Mathf.PI;
                var overhead=new Vector3(7*Mathf.Sin(angle),5,7*Mathf.Cos(angle));
                var feet=d.Piloting ? d.PilotStance : d.LocalFeet;
                Play("Gull"+(lastBird+1),feet+overhead,.104f,.86f+.14f*(float)birds.NextDouble(),false,25);
                birdDelay=birds.Next(15,33);
            }

            void BoardingBeat(bool fighting)
            {
                // Victory can leave the ships tied together for looting.
                // Fade through the first cheer, even if the lines stay fast.
                const float level=.106f;
                if(drums.volume==0)
                {
                    if(!fighting) return;
                    drums.volume=.036f;
                    drums.Play();
                    Heard?.Invoke("BoardingDrums");
                    if(trace) Debug.Log($"Deck sound BoardingDrums at {d.Sea.Time:F2}s");
                }
                drums.volume=Mathf.MoveTowards(drums.volume,fighting ? level : 0,
                    level*Time.deltaTime/(fighting ? .38f : .56f));
                if(drums.volume==0)
                {
                    drums.Stop();
                    if(trace) Debug.Log($"Deck sound BoardingDrums stopped at {d.Sea.Time:F2}s");
                }
            }

            void ShipSounds()
            {
                float now=Time.time;
                var state=d.sailing.Ship;
                if(!ready)
                {
                    if(!wash)
                    {
                        wash=Loop("Wash");
                        water=Loop("HullWater");
                        sail=Loop("Sail");
                        drums=Loop("BoardingDrums");
                    }
                    wash.volume=water.volume=sail.volume=drums.volume=0;
                    wash.Play();
                    water.Play();
                    sail.Play();
                    birdDelay=4;
                    lastBird=birds.Next(4);
                    wheel=state.Wheel;
                    setting=state.Setting;
                    anchored=state.Anchored;
                    nextTimber=now+2.4f;
                    nextRope=now+6.8f;
                    ResetChatter();
                }
                // Keep the water well behind voices and the existing breach hiss.
                bool away=deck.Away(d.LocalFeet);
                float height=away ? deck.There(d.LocalFeet).y : d.LocalFeet.y;
                float open=Mathf.InverseLerp(-2.2f,0,height);
                float speed=Mathf.Clamp01(state.Speed/Sailing.FullSpeed);
                float blend=1-Mathf.Exp(-3*Time.deltaTime);
                bool fighting=d.fight.Active && !d.fight.Finished && !d.Hull.Lost;
                BoardingBeat(fighting);
                Navigation(open,fighting,away);
                Seabirds(open);
                // Close laps give way to the faster wash under sail.
                float sea=(.24f+.76f*open)*(fighting ? .55f : 1);
                water.volume=Mathf.Lerp(water.volume,(.082f-.026f*speed)*sea,blend);
                wash.volume=Mathf.Lerp(wash.volume,(.032f+.042f*speed)*sea,blend);
                sail.volume=Mathf.Lerp(sail.volume,state.Canvas*.035f*open*(away ? .23f : 1),blend);
                sail.pitch=.82f+speed*.25f;
                float turn=Mathf.Abs(state.Wheel-wheel);
                if(turn>.0001f && now>=nextWheel)
                {
                    EffectAt(Effect.Wheel,new Vector3(0,1.3f,-8.68f),.087f,d.Piloting,pitch:state.Wheel>wheel ? 1.07f : .93f);
                    nextWheel=now+.79f;
                }
                wheel=state.Wheel;
                if(anchored!=state.Anchored)
                {
                    anchored=state.Anchored;
                    EffectAt(anchored ? Effect.AnchorDrop : Effect.AnchorLift,new Vector3(0,1,7),.27f,d.Piloting,26);
                }
                if(setting!=state.Setting)
                {
                    EffectAt(Effect.Taut,new Vector3(0,2.5f,0),.135f,range:23,pitch:state.Setting>setting ? 1.07f : .9f);
                    setting=state.Setting;
                    nextRope=now+5;
                }
                if(now>=nextTimber)
                {
                    EffectAt(Effect.Wood,new Vector3(Mathf.Sin(now)*1.8f,-.7f,Mathf.Cos(now)*4),.046f,pitch:.87f+.19f*Mathf.Abs(Mathf.Sin(now)));
                    nextTimber=now+8+3*Mathf.Sin(now);
                }
                if(now>=nextRope && state.Canvas>.05f)
                {
                    EffectAt(Effect.Rope,new Vector3(1.7f,2,-2.3f),.067f,pitch:.89f+.24f*speed);
                    nextRope=now+11+3*Mathf.Cos(now);
                }
                RigSounds();
                CargoSounds();
            }

            // Cargo snapshots replace their parcel objects. Track location by ID,
            // so walking into inspection range cannot play a second delivery.
            void CargoSounds()
            {
                current.Clear();
                foreach(var box in d.cargo.Items)
                {
                    var b=box.Data;
                    current[b.Id]=b.Place;
                    if(!loads.TryGetValue(b.Id,out var before) || before==b.Place) continue;
                    var at=Location(box,deck);
                    if(box.Held)
                    {
                        if(d.crew.TryGetValue(b.Carrier,out var player)) at=player.Pose.Feet;
                        for(int i=0;i<hands.Length;i++)
                        {
                            if(b.Carrier!=CrewWatch.Id(i)) continue;
                            at=d.Watch.Poses[i].Feet;
                            if((spokenCarriers & (1<<i))==0 && !d.Watch.Poses[i].Health.Disabled && Time.time>=nextCall)
                            {
                                Call(i,i==1 && box.Small ? prize : heave);
                                spokenCarriers|=1<<i;
                            }
                        }
                        at+=Vector3.up*.7f;
                    }
                    Play(box.Held ? "Lift" : b.Place==Stowage.Rack ? "Rack" : "Drop",at,.16f,box.Small ? 1.13f : .96f);
                    if(box.Small) Play("Coins",at,.095f);
                }
                (loads,current)=(current,loads);
            }

            void FollowSpeaker()
            {
                if(!speech) return;
                ref var p=ref d.Watch.Poses[speaker];
                if(!speech.isPlaying || p.Recruit!=voiceId || p.Health.Disabled)
                {
                    speech.Stop();
                    speech=null;
                }
                else speech.transform.position=SourcePosition(p.Feet+Vector3.up*1.51f);
            }

            void Call(int i,VoiceTakes lines)
            {
                var line=lines.Next();
                var p=d.Watch.Poses[i];
                speaker=i;
                voiceId=p.Recruit;
                speech=Play(line,p.Feet+Vector3.up*1.51f,.24f,1,false,27);
                nextCall=Time.time+Mathf.Max(2.7f,line.length+1);
                caller=(i+1)%hands.Length;
            }

            // A victory with no survivors goes straight to the cheer. Give
            // one nearby disarmed survivor room to speak before the response.
            float SurrenderCall(Boarding f,bool spanish,int trade)
            {
                if(!f.Bridged || !d.WatchReady(f.Ship)) return 0;
                float closest=float.PositiveInfinity;
                Vector3 speakerAt=default;
                foreach(var guard in d.Range.Watch[f.Ship])
                {
                    if(guard.Health.Disabled || guard.InHand(true)!=Item.Empty) continue;
                    var at=deck.Here(guard.Feet+Vector3.up*1.2f);
                    float distance=(d.LocalFeet-at).sqrMagnitude;
                    if(distance>=closest) continue;
                    closest=distance;
                    speakerAt=at;
                }
                if(float.IsInfinity(closest)) return 0;
                var plea=trade!=0 ? TradeLine(trade,TradeCue.Yield) : (spanish ? rendicion : yieldCalls).Next();
                guardCall=Play(plea,speakerAt,.57f,range:48);
                return guardCall ? plea.length : 0;
            }

            void BoardingCalls(Boarding f)
            {
                bool changed=lastStage!=f.Stage;
                lastStage=f.Stage;
                if(changed) cheerAt=-1;
                if(!ready || !f.Active) return;
                bool spanish=d.Range.Brigs[f.Ship].Spanish;
                int trade=d.Range.Brigs[f.Ship].MerchantCode;
                if(f.Finished)
                {
                    bool won=f.Stage==Boarding.Phase.Victory;
                    if(changed && f.Clock<.6f)
                    {
                        if(guardCall) guardCall.Stop();
                        float wait=won ? SurrenderCall(f,spanish,trade) : 0;
                        cheerAt=f.Clock+wait;
                        nextCall=Time.time+wait;
                    }
                    if(cheerAt<0 || f.Clock<cheerAt) return;
                    cheerAt=-1;
                    if(!won && trade!=0)return;
                    var winners=won ? cheer : spanish ? victoria : hurrah;
                    var clip=winners.Next();
                    Play(clip,default,.35f,local:true);
                    nextCall=Time.time+clip.length;
                    return;
                }
                // Answer from a living defender on the moving brig. Leave
                // space for the pirates at muster, haul and the first charge.
                if(d.Hull.Lost || !d.WatchReady(f.Ship)) return;
                if(trade!=0)
                {
                    if(!changed || f.Stage is not (Boarding.Phase.Cast or Boarding.Phase.Storm))return;
                    bool boarding=f.Stage==Boarding.Phase.Cast;
                    var line=d.Range.Watch[f.Ship];
                    int post=boarding ? 1 : 0;
                    if(line[post].Health.Disabled)post=System.Array.FindIndex(line,h=>!h.Health.Disabled);
                    if(post<0)return;
                    var cross=f.Bridged ? deck : new BoardingDeck(f,d.AuthorityFrame,d.Range.Brigs[f.Ship],d.gangways);
                    var call=TradeLine(trade,boarding ? TradeCue.Board : TradeCue.Hold);
                    guardCall=Play(call,cross.Here(line[post].Feet+Vector3.up*1.51f),.55f,range:44,near:5);
                    return;
                }
                VoiceTakes orders;
                if(f.Stage==Boarding.Phase.Storm)
                {
                    if(changed) nextRally=f.Clock+3;
                    if(f.Clock<nextRally || speech) return;
                    nextRally=f.Clock+6+nextGuard%3;
                    orders=spanish ? animo : rally;
                }
                else if(changed && f.Stage==Boarding.Phase.Cast) orders=spanish ? alerta : repel;
                else if(changed && f.Stage==Boarding.Phase.Lay) orders=spanish ? defensa : brace;
                else return;
                var watch=d.Range.Watch[f.Ship];
                for(int n=0;n<watch.Length;n++)
                {
                    int i=(nextGuard+n)%watch.Length;
                    if(watch[i].Health.Disabled) continue;
                    nextGuard=(i+1)%watch.Length;
                    var span=f.Bridged ? deck : new BoardingDeck(f,d.AuthorityFrame,d.Range.Brigs[f.Ship],d.gangways);
                    guardCall=Play(orders.Next(),span.Here(watch[i].Feet+Vector3.up*1.51f),.43f,range:42);
                    break;
                }
            }

            void CrewCalls()
            {
                int available=-1,reply=-1;
                for(int j=0;j<hands.Length;j++)
                {
                    int i=(caller+j)%hands.Length;
                    ref var t=ref hands[i];
                    var p=d.Watch.Poses[i];
                    bool hired=t.Recruit!=p.Recruit;
                    if(hired) t=new StepTrack{Recruit=p.Recruit};
                    if(p.Recruit==0) continue;
                    var hand=d.Hands.Find(p.Recruit);
                    if(!p.Health.Disabled)
                    {
                        if(available<0) available=i;
                        if(hand!=null && (hired || t.KnowsOrder && hand.Order!=t.Order)) reply=i;
                    }
                    if(hand!=null) { t.Order=hand.Order; t.KnowsOrder=true; }
                }

                var f=d.fight;
                PassingCalls();
                BoardingCalls(f);
                bool flooding=d.Hull.Water>.01f;
                bool rushing=f.Stage==Boarding.Phase.Storm;
                bool pull=f.Stage==Boarding.Phase.Haul;
                float now=Time.time;
                if(ready && available>=0 && !d.Hull.Lost && now>=nextCall)
                {
                    if(flooding && !wet && now>=nextFlood)
                    {
                        Call(available,flood);
                        nextFlood=now+30;
                    }
                    else if(f.Active && !boarding) Call(available,arms);
                    else if(rushing && !storm) Call(available,charge);
                    else if(pull && !hauling) Call(available,heave);
                    else if(reply>=0 && !f.Active) Call(reply,aye);
                }
                if(!traderVoice)Chatter(f);
                if(!f.Active) spokenCarriers=0;
                wet=flooding;
                storm=rushing;
                hauling=pull;
            }
        }
    }
}
