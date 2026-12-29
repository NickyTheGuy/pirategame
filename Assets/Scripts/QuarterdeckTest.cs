using PirateGame.Gunnery;
using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        // Run inside the existing escort sweep. Hold the sea and the two
        // decks at the instant the plank landed. Give each guard a clear
        // opportunity on their own ship, then let the normal rush play out.
        void CheckSternSights(int code)
        {
            UpdateCrossing();
            var player=crew[LocalId];
            var crewPose=player.Pose;
            var crewHealth=player.Health;
            var party=(WatchPose[])Watch.Poses.Clone();
            var guards=Range.Watch[fight.Ship];
            var original=(PatrolRange.Watchman[])guards.Clone();
            float began=invasion;
            var sea=AuthorityFrame;
            float now=sea.Time;
            invasion=now-4;
            System.Array.Clear(Watch.Poses,0,party.Length);
            foreach(int slot in new[]{portEscort,starboardEscort})
            {
                ref var guard=ref guards[slot];
                var saved=defence[slot];
                guard.FiredAt=0;
                defence[slot]=new Defender { NearestGap=float.PositiveInfinity };
                player.Health=default;
                player.Pose.Lowered=0;
                var eye=crossing.Here(guard.Feet+Vector3.up*1.43f);
                bool found=false;
                Vector3 line=default;
                for(int row=0;row<19 && !found;row++)
                for(int file=0;file<23 && !found;file++)
                {
                    var at=guard.Feet+new Vector3((file%2==0 ? 1 : -1)*((file+1)/2)*.48f,0,3.42f+row*.47f);
                    if(fight.Plan==null) at.y=fight.QuarterFloor(at.z);
                    if(!fight.OpenDeck(at)) continue;
                    if(fight.Plan!=null && (!fight.Plan.Floor(at,out var floor) || Mathf.Abs(floor-at.y)>.06f)) continue;
                    player.Pose.Feet=crossing.Here(at);
                    line=player.Pose.Feet+Vector3.up*1.24f-eye;
                    float gap=line.magnitude;
                    if(!ClearBarrel(slot,eye,line,gap)) continue;
                    if(FirstPirate(sea,eye,line/gap,gap)!=LocalId) continue;
                    var back=player.Pose.Feet+Vector3.up*EyeHeight;
                    var ray=eye-back;
                    var cover=Range.TraceFirearm(back,ray.normalized,sea,Battery,ray.magnitude);
                    if(cover.Surface!=PistolSurface.Air) continue;
                    var hit=Range.FirearmHit(back,ray.normalized,sea,Battery,Item.Musket,false);
                    found=hit.Surface==PistolSurface.Character && guard.Health.HP<original[slot].Health.HP;
                    original.CopyTo(guards,0);
                    guard.FiredAt=0;
                }
                Verify(found,$"two-way fire on {code} from guard {slot} at {guard.Feet:F1}");
                int other=slot==portEscort ? starboardEscort : portEscort;
                guards[other].Feet=crossing.There(eye+.5f*line)-Vector3.up*1.21f;
                Verify(!DefendPost(slot,now-1.1f) && guard.FiredAt==0,"hold fire behind a comrade");
                guards[other]=original[other];
                Verify(DefendPost(slot,now-.65f) && guard.Action==TaskAtSea.Aim && defence[slot].Sight==LocalId,
                    $"take a clear opportunity {code}/{slot} from {guard.Feet:F1} to {player.Pose.Feet:F1} bridged={crossing.Fight.Bridged} away={crossing.Away(player.Pose.Feet)} action={guard.Action} at {defence[slot].Sight}");
                Verify(DefendPost(slot,now-.22f) && guard.FiredAt==0,"commit before firing");
                Verify(DefendPost(slot,now) && guard.FiredAt==now && defence[slot].Empty,"stern fire "+code);
                Verify(DefendPost(slot,now+.51f) && guard.Action==TaskAtSea.LoadMusket,"reload at the post "+code);
                Verify(guard.Feet==original[slot].Feet,"stay with the captain "+code);
                original.CopyTo(guards,0);
                volleyAim[slot]=default;
                defence[slot]=saved;
            }
            invasion=began;
            player.Pose=crewPose;
            player.Health=crewHealth;
            party.CopyTo(Watch.Poses,0);
            Debug.Log($"PG-Test {code} both escorts held, aimed, fired, reloaded and took return fire");
        }
    }
}
