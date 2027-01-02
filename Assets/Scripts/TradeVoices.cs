using UnityEngine;
using PirateGame.Shipwright;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        internal enum TradeCue { Hail, Work, Flee, Board, Hold, Yield }
        static readonly AudioClip[,] tradeLines=new AudioClip[4,6];
        static AudioClip TradeLine(int code,TradeCue cue)
        {
            var nation=MerchantCrew.Nation(code);
            ref var clip=ref tradeLines[(int)nation,(int)cue];
            if(!clip)
            {
                string path="TradeVoices/"+MerchantCrew.Tongue(nation)+cue;
                clip=Resources.Load<AudioClip>(path);
                if(!clip)throw new System.InvalidOperationException("Missing audio "+path);
            }
            return clip;
        }

        sealed partial class DeckMix
        {
            struct Hail
            {
                internal int code,generation;
                internal bool greeted,warned,working;
            }
            readonly Hail[] traders=new Hail[PatrolBrig.Count];
            AudioSource traderVoice;
            int traderSlot,tradePost;
            bool warned;

            void EndHail()
            {
                if(traderVoice)traderVoice.Stop();
                traderVoice=null;
            }

            bool TraderPosition(int slot,int post,out Vector3 at)
            {
                at=default;
                var b=d.Range.Brigs[slot];
                if(b.MerchantCode==0 || b.Boarded || !b.Afloat(d.Sea.Time) || !d.WatchReady(slot) ||
                    post>=d.Range.Watch[slot].Length) return false;
                ref var guard=ref d.Range.Watch[slot][post];
                if(guard.Health.Disabled || guard.Feet.y<-.65f)return false;
                var frame=d.fight.Relative(d.Sea,b);
                at=frame.position+frame.rotation*(guard.Feet+Vector3.up*1.52f);
                return true;
            }

            void PassingCalls()
            {
                if(!ready || d.Hull.Lost || d.fight.Active || d.DuelMode || d.RehearsingCombat)
                {
                    EndHail();
                    return;
                }
                if(traderVoice)
                {
                    ref var line=ref traders[traderSlot];
                    ref var b=ref d.Range.Brigs[traderSlot];
                    if(!traderVoice.isPlaying || line.code!=b.Code || line.generation!=b.Generation ||
                        warned!=b.Fleeing || !TraderPosition(traderSlot,tradePost,out var at))EndHail();
                    else{traderVoice.transform.position=SourcePosition(at);return;}
                }
                for(int i=1;i<traders.Length;i+=2)
                {
                    ref var b=ref d.Range.Brigs[i];
                    if(b.MerchantCode==0 || b.Boarded)continue;
                    ref var state=ref traders[i];
                    if(state.code!=b.Code || state.generation!=b.Generation)
                        state=new Hail{code=b.Code,generation=b.Generation};
                    if(!b.Fleeing)state.warned=false;
                    if(b.Fleeing ? state.warned || b.Dismasted : state.working || speech || Time.time<nextCall)continue;
                    var cue=b.Fleeing ? TradeCue.Flee : state.greeted ? TradeCue.Work : TradeCue.Hail;
                    int post=cue==TradeCue.Work ? 1 : 0;
                    if(!TraderPosition(i,post,out var at))continue;
                    float range=cue==TradeCue.Flee ? 84 : cue==TradeCue.Work ? 32 : 62;
                    if((d.eyes.transform.position-SourcePosition(at)).sqrMagnitude>=range*range)continue;
                    var clip=TradeLine(b.Code,cue);
                    traderVoice=Play(clip,at,b.Fleeing ? .78f : .55f,range:range,near:9);
                    if(!traderVoice)continue;
                    traderSlot=i;
                    tradePost=post;
                    warned=b.Fleeing;
                    if(b.Fleeing){state.greeted=state.working=state.warned=true;}
                    else if(state.greeted)state.working=true;
                    else state.greeted=true;
                    nextCall=Time.time+clip.length+4;
                    return;
                }
            }
        }
    }
}
