using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        sealed partial class DeckMix
        {
            // One interruptible voice per listener, independent of crew size.
            readonly System.Random talk=new();
            readonly VoiceTakes banter=new("DeckAudio/PirateBanter",10), raid=new("DeckAudio/RaidCry",6);
            readonly VoiceTakes watchTalk=new("DeckAudio/WatchTalk",10), charla=new("DeckAudio/Charla",10);
            AudioSource chatter;
            float delay;
            bool preferWatch,underFire;
            int quietLines;
            // Ship -1 is a hire. Other slots can be replaced by a different ship.
            (int ship,int index,int identity,int hp) talking;

            void ResetChatter()
            {
                delay=talk.Next(12,19);
                preferWatch=talk.Next(2)==0;
                underFire=false;
                quietLines=0;
            }

            void StopChatter()
            {
                if(chatter) chatter.Stop();
                chatter=null;
            }

            // Patrol AI runs on the host. A client can also hear the exchange
            // through the existing shot snapshots, including a late join.
            bool InGunfight()
            {
                if(d.Range.Engaged) return true;
                var guns=d.Enemy.Guns;
                for(int i=0;i<guns.Length;i++)
                    if(guns[i].Shot!=0 && !guns[i].Ready) return true;
                return false;
            }

            void Chatter(Boarding fight)
            {
                bool storming=fight.Stage==Boarding.Phase.Storm;
                bool battle=storming || !fight.Active && InGunfight();
                bool quiet=!fight.Active && !battle && d.Hull.Leaks==0 && d.Hull.Water<=.01f;
                if(!ready || d.Hull.Lost || d.DuelMode || d.RehearsingCombat || d.Range.Inspecting ||
                    !quiet && !battle || fight.Recalling)
                {
                    StopChatter();
                    if(ready) delay=Mathf.Max(delay,9);
                    underFire=false;
                    return;
                }
                if(underFire!=battle)
                {
                    StopChatter();
                    underFire=battle;
                    delay=storming ? 5.7f : battle ? talk.Next(3,7) : talk.Next(14,23);
                }
                if(chatter)
                {
                    if(!chatter.isPlaying || !FollowChatter()) StopChatter();
                    return;
                }
                delay-=Time.deltaTime;
                if(delay>0 || Time.time<nextCall || speech || guardCall && guardCall.isPlaying) return;
                // Between rallies, give the pirates room for a short answer.
                // Boarders and defenders already call during the approach.
                if(storming && nextRally-fight.Clock<2.5f) return;
                bool spoke=storming ? Speak(false,true) :
                    Speak(preferWatch,battle) || Speak(!preferWatch,battle);
                delay=!spoke ? 2 : battle ? talk.Next(8,15) : talk.Next(22,39);
            }

            bool FollowChatter()
            {
                var (vessel,i,id,hp)=talking;
                Vector3 at;
                if(vessel<0)
                {
                    if(i>=hands.Length) return false;
                    ref var p=ref d.Watch.Poses[i];
                    if(p.Recruit!=id || p.Health.HP<hp || p.Health.Disabled || p.Aid.Target!=0) return false;
                    at=p.Feet+Vector3.up*1.51f;
                }
                else
                {
                    ref var brig=ref d.Range.Brigs[vessel];
                    if(!d.WatchReady(vessel) || brig.Generation!=id || brig.Boarded ||
                       !brig.Afloat(d.Sea.Time) || i>=d.Range.Watch[vessel].Length) return false;
                    ref var p=ref d.Range.Watch[vessel][i];
                    if(!p.Available || p.Health.HP<hp) return false;
                    var frame=d.fight.Relative(d.Sea,brig);
                    at=frame.position+frame.rotation*(p.Feet+Vector3.up*1.51f);
                }
                chatter.transform.position=SourcePosition(at);
                return true;
            }

            bool Speak(bool navy,bool battle)
            {
                // Pick among audible sailors before drawing a take. A ship with
                // forty hands gets the same chance to speak as the small one.
                int first=navy ? talk.Next(PatrolBrig.Count) : -1;
                float range=navy ? (battle ? 46 : 29) : 23;
                for(int n=0;n<(navy ? PatrolBrig.Count : 1);n++)
                {
                    int slot=(first+n)%PatrolBrig.Count;
                    var frame=UnityEngine.Pose.identity;
                    bool spanish=false;
                    int count=hands.Length;
                    if(navy)
                    {
                        ref var brig=ref d.Range.Brigs[slot];
                        if(brig.MerchantCode!=0 || !d.WatchReady(slot) || brig.Boarded || !brig.Afloat(d.Sea.Time) ||
                            battle && d.Range.Moored(slot)) continue;
                        frame=d.fight.Relative(d.Sea,brig);
                        spanish=brig.Spanish;
                        count=d.Range.Watch[slot].Length;
                    }
                    int start=talk.Next(count);
                    for(int j=0;j<count;j++)
                    {
                        int i=(start+j)%count;
                        Vector3 at;
                        if(navy)
                        {
                            ref var p=ref d.Range.Watch[slot][i];
                            if(!p.Available || p.Feet.y<-.65f || !battle && p.Reaction.Active) continue;
                            at=frame.position+frame.rotation*(p.Feet+Vector3.up*1.51f);
                            talking=(slot,i,d.Range.Brigs[slot].Generation,p.Health.HP);
                        }
                        else
                        {
                            ref var p=ref d.Watch.Poses[i];
                            if(p.Recruit==0 || p.Health.Disabled || p.Aid.Target!=0 ||
                                !battle && (p.Reaction.Active || p.Action is not (TaskAtSea.Ready or TaskAtSea.Walk))) continue;
                            at=p.Feet+Vector3.up*1.51f;
                            talking=(-1,i,p.Recruit,p.Health.HP);
                        }
                        if((SourcePosition(at)-d.eyes.transform.position).sqrMagnitude>=range*range) continue;
                        var lines=navy ? (spanish ? (battle ? animo : charla) : (battle ? rally : watchTalk)) :
                            battle ? raid : ++quietLines%4==0 ? laughter : banter;
                        float gain=navy ? (battle ? .43f : .23f) : battle ? .21f : lines==laughter ? .105f : .132f;
                        chatter=Play(lines.Next(),at,gain,range:range);
                        preferWatch=!navy;
                        return chatter;
                    }
                }
                return false;
            }
        }
    }
}
