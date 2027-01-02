using PirateGame.Gunnery;
using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        sealed partial class DeckMix
        {
            // One shuffle per effect at the listener, shared across all sources.
            // Play only draws a take once the sound can start.
            enum Effect
            {
                ShotTimber, ShotIron, ShotCanvas, ShotWater, ShotCoat, ShotBlade,
                PatchBreak, SealHull, WetStep, SailRip, SailSet,
                HookCatch, LineTight, HookRelease, AnchorDrop, AnchorLift,
                BladeBlock, BladeParry, StockBlow, StockWood, BayonetHit,
                Wood, Rope, Taut, Wheel, Hollow, Plank,
                Cut, Thrust, Strike
            }

            readonly VoiceTakes[] variations=System.Array.ConvertAll(System.Enum.GetNames(typeof(Effect)),
                name=>new VoiceTakes("DeckAudio/"+name,3));

            AudioSource EffectAt(Effect effect,Vector3 at,float gain,bool local=false,float range=16,float near=2.4f,float pitch=1) =>
                Play(clip:null,at,gain,pitch,local,range,vocal:false,near:near,choices:variations[(int)effect]);

            internal void Bullet(PistolSurface surface,Vector3 at)
            {
                Effect sound;
                switch(surface)
                {
                    case PistolSurface.Wood: sound=Effect.ShotTimber; break;
                    case PistolSurface.Metal: sound=Effect.ShotIron; break;
                    case PistolSurface.Cloth: sound=Effect.ShotCanvas; break;
                    case PistolSurface.Water: sound=Effect.ShotWater; break;
                    case PistolSurface.Character: sound=Effect.ShotCoat; break;
                    case PistolSurface.Blade: sound=Effect.ShotBlade; break;
                    default: return;
                }
                EffectAt(sound,at,.24f,range:29,near:3.4f);
            }

            // A missing sail fitting and a replaced brig are not repairs. Compare
            // only fitted panels on the same hull in consecutive snapshots.
            struct CanvasState
            {
                internal int generation,code,installed,lost;
                internal int Observe(int vessel,int serial,int fitted,int down,bool fresh)
                {
                    int changed=fresh && code==vessel && generation==serial
                        ? (lost^down) & installed & fitted : 0;
                    generation=serial;
                    code=vessel;
                    installed=fitted;
                    lost=down;
                    return changed;
                }
            }

            CanvasState homeSails;
            readonly CanvasState[] sails=new CanvasState[PatrolBrig.Count];
            HullDamage lastHull;
            float lastRigTime;
            bool caught,lineTight;
            Vector3 rack;

            void SailChange(bool lost,Vector3 at) =>
                EffectAt(lost ? Effect.SailRip : Effect.SailSet,at,lost ? .31f : .23f,range:78,near:8);

            void RigSounds()
            {
                var sea=d.Sea;
                bool fresh=ready && lastHull==d.Hull && sea.Time>=lastRigTime && sea.Time-lastRigTime<.45f;
                lastHull=d.Hull;
                lastRigTime=sea.Time;
                var range=d.Range;
                var home=range.JackalHull;
                int fitted=0,down=0;
                for(int p=0;p<home.Panels;p++)
                {
                    if(!home.Fitted(p) || home.Masts.Hits(home.MastFor(p))==4) continue;
                    fitted|=1<<p;
                    if(home.State(p).Health==0) down|=1<<p;
                }
                int changed=homeSails.Observe(d.PirateTier,0,fitted,down,fresh && !d.Hull.Lost);
                for(int p=0;p<home.Panels;p++)
                    if((changed & 1<<p)!=0)
                    {
                        var point=home.Panel(p).Item2.Anchor;
                        SailChange((down & 1<<p)!=0,point);
                    }

                for(int i=0;i<range.Brigs.Length;i++)
                {
                    ref var ship=ref range.Brigs[i];
                    fitted=down=0;
                    for(int p=0;p<ship.SailCount;p++)
                    {
                        if(!range.WorkingSail(i,p) || !ship.Supported(p)) continue;
                        fitted|=1<<p;
                        if(ship.Cloth(p).Health==0) down|=1<<p;
                    }
                    changed=sails[i].Observe(ship.Code,ship.Generation,fitted,down,fresh && ship.Afloat(sea.Time));
                    if(changed==0) continue;
                    var pose=ship.At(sea.Time);
                    for(int p=0;p<ship.SailCount;p++)
                    {
                        if((changed & 1<<p)==0) continue;
                        var point=ship.Plan==null ? range.Canvas(p,i).Sample(.5f,.5f) :
                            range.Ships[i].Probes[2+p].bounds.center;
                        SailChange((down & 1<<p)!=0,sea.ToDeck(pose.position+pose.rotation*point));
                    }
                }
                Grapple(d.fight,fresh);
            }

            void Grapple(Boarding f,bool fresh)
            {
                // The original chain pays out at cast. The hook bites at the far
                // rail, then the line loads at our rack. Both crews share one cue.
                if(!f.Caught)
                {
                    if(caught && fresh) EffectAt(Effect.HookRelease,rack,.23f,range:35,near:6);
                    caught=lineTight=false;
                    return;
                }
                if(!caught || !fresh)
                {
                    var routes=d.gangways;
                    rack=routes==null ? Boarding.Chain(f.Side,0) : routes.Paths[0].Chain(f.Side,0);
                    caught=true;
                    lineTight=!fresh || f.Stage!=Boarding.Phase.Haul || f.Clock>=.6f;
                    if(lineTight) return;
                    var span=new BoardingDeck(f,d.Sea,d.Range.Brigs[f.Ship],routes);
                    var at=routes==null ? f.Hook(0) : routes.Hook(f,0,0);
                    EffectAt(Effect.HookCatch,span.Here(at),.32f,range:45,near:10);
                }
                if(!lineTight && f.Stage==Boarding.Phase.Haul && f.Clock>=.35f)
                {
                    lineTight=true;
                    EffectAt(Effect.LineTight,rack,.24f,range:35,near:6);
                }
            }
        }
    }
}
