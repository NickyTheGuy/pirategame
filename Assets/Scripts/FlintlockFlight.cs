using System.Collections.Generic;
using PirateGame.Gunnery;
using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        // SI units. Quadratic drag fitted to the velocity lost over the first
        // 30 m (pistol) or 100 m (musket). The accuracy cones are play tuning.
        internal struct FlintlockBall
        {
            internal const float PistolSpeed=350, MusketSpeed=450;
            internal const float PistolCone=.65f, AimedPistolCone=.30f, MusketCone=.14f, GuardPistolCone=4.5f;
            internal Vector3 Position, Velocity;
            internal float Remaining;
            readonly float drag;

            internal FlintlockBall(Vector3 position,Vector3 direction,Vector3 motion,bool musket,float range)
            {
                Position=position;
                Velocity=motion+direction*(musket ? MusketSpeed : PistolSpeed);
                Remaining=range;
                drag=musket ? .0045f : .0059f;
            }

            internal void Advance(float dt)
            {
                // Exact speed loss on a straight segment, gravity split across both ends.
                Velocity.y-=.5f*GunCycle.Gravity*dt;
                float speed=Velocity.magnitude;
                float factor=1+speed*drag*dt;
                float distance=Mathf.Min(Remaining,Mathf.Log(factor)/drag);
                Position+=Velocity*(distance/speed);
                Remaining-=distance;
                Velocity/=factor;
                Velocity.y-=.5f*GunCycle.Gravity*dt;
            }
        }

        struct LiveBullet
        {
            internal FlintlockBall Ball;
            internal Discharge Shot;
            internal Vector3 Source;
            internal int Ship, Guard;
        }
        readonly List<LiveBullet> bullets=new();

        void FireSmallArm(ulong id,Sailor player,Vector3 aim,bool sighted)
        {
            var frame=AuthorityFrame;
            var eye=player.Pose.Eye;
            var kind=player.Weapon.Kind;
            bool musket=Stack.IsMusket(kind);
            float spread=musket ? FlintlockBall.MusketCone :
                sighted ? FlintlockBall.AimedPistolCone : FlintlockBall.PistolCone;
            var direction=Scatter(aim,spread);
            var shot=new Discharge { Shooter=id, Kind=kind, Origin=eye, Direction=direction };
            bullets.Add(new LiveBullet {
                Ship=-1, Guard=-1, Shot=shot, Source=frame.ToWorld(eye),
                Ball=new FlintlockBall(frame.ToWorld(eye),frame.Rotation*direction,frame.AtMuzzle(eye),musket,100)
            });
            Watch.Hear(eye,eye,CrewReaction.Sound.SmallArm,id);
            ReportShot(shot);
        }

        // Enemy eyes arrive in our deck coordinates. Inherit the motion of
        // the firing vessel, including roll, even while both decks are moving.
        void FireFromWatch(Ocean.Frame frame,int ship,int guard,Vector3 eye,Vector3 direction,bool musket)
        {
            var source=frame.ToWorld(eye);
            ref var brig=ref Range.Brigs[ship];
            var now=brig.At(frame.Time);
            const float interval=.02f;
            var prior=brig.At(frame.Time-interval);
            var local=Quaternion.Inverse(now.rotation)*(source-now.position);
            var motion=(source-(prior.position+prior.rotation*local))/interval;
            bullets.Add(new LiveBullet {
                Ship=ship, Guard=guard, Source=source,
                Ball=new FlintlockBall(source,frame.Rotation*direction,motion,musket,BoardShotRange)
            });
        }

        // Called by the authority after movement. A spent chamber, a switch
        // to another weapon or the shooter's death cannot recall a round.
        void StepBullets(Ocean.Frame frame,float dt)
        {
            int keep=0;
            for(int i=0;i<bullets.Count;i++)
            {
                var round=bullets[i];
                var start=round.Ball.Position;
                round.Ball.Advance(dt);
                var from=frame.ToDeck(start);
                var leg=frame.ToDeck(round.Ball.Position)-from;
                float length=leg.magnitude;
                if(length<.00001f) continue;
                var dir=leg/length;
                if(round.Ship<0)
                {
                    var hit=Range.BulletHit(from,dir,frame,Battery,round.Shot.Kind,length,round.Shot.Origin.y>0);
                    Range.PassShot(start,frame.ToWorld(hit.Point),frame.Time,CrewReaction.Sound.SmallArm);
                    if(hit.Surface!=PistolSurface.Air || round.Ball.Remaining<=0)
                    {
                        var shot=round.Shot;
                        shot.Impact=true;
                        shot.Origin=frame.ToDeck(round.Source);
                        shot.Point=hit.Point;
                        shot.Surface=hit.Surface;
                        shot.Normal=hit.Normal;
                        Watch.Hear(shot.Origin,hit.Point,CrewReaction.Sound.SmallArm,shot.Shooter);
                        ReportShot(shot,ImpactAnchor.At(hit,frame,Range,Battery,PirateTier));
                        continue;
                    }
                }
                else
                {
                    bool boarding=round.Guard>=0;
                    float limit=length;
                    if(boarding && fight.Bridged && round.Ship==fight.Ship)
                        limit=FriendlyLine(round.Guard,crossing.There(from),crossing.Direction(dir),length);
                    if(limit<.00001f) continue;
                    var victim=PirateContact(frame,from,dir,limit,out var end,out var surface);
                    if(surface!=PistolSurface.Air || limit<length || round.Ball.Remaining<=0)
                    {
                        // Only a confirmed stop has a material. Sight checks and
                        // range expiry are silent. Zero denotes the patrol watch.
                        if(surface!=PistolSurface.Air)
                            ReportShot(new Discharge { Impact=true, Point=end, Surface=surface });
                        var source=frame.ToDeck(round.Source);
                        PassBy(source,end,victim);
                        Watch.Hear(source,end,CrewReaction.Sound.SmallArm);
                        if(victim!=0 && (boarding || crew.TryGetValue(victim,out var player) && player.Pose.Feet.y>=0))
                            WoundBoarder(victim,RifleLine.Damage,dir);
                        continue;
                    }
                }
                bullets[keep++]=round;
            }
            if(keep<bullets.Count) bullets.RemoveRange(keep,bullets.Count-keep);
        }
    }
}
