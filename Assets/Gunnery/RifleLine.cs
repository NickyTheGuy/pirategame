using UnityEngine;

namespace PirateGame.Gunnery
{
    // One order to fire per ship per engagement. Muster replaces this with
    // the rest of the watch. Only the authority needs the individual sights.
    internal sealed class RifleLine
    {
        internal const float RangeMetres=20, SpreadDegrees=3.4f;
        internal const float OpeningAim=1.5f, Reacquire=.32f;
        internal const int Damage=25;
        internal int Side=1;
        // Independent of the riflemen, who can turn almost immediately.
        internal int BatterySide;
        internal float Crossing;
        internal readonly int First;
        internal bool Opened;

        internal struct Sight
        {
            internal ulong Target;
            internal float Held;
            internal Vector3 Eye, Aim;
            internal bool Ready;
        }
        internal readonly Sight[] Sights;

        internal RifleLine(int first,int length)
        {
            First=first;
            Sights=new Sight[length];
        }

        internal void StandDown(bool disengaged)
        {
            if(disengaged) Opened=false;
            System.Array.Clear(Sights,First,Sights.Length-First);
        }

        internal bool Order(PatrolRange.Watchman[] watch,bool atPorts=false)
        {
            int living=0,ready=0;
            for(int i=First;i<watch.Length;i++)
            {
                if(watch[i].Health.Dead || atPorts && watch[i].Action!=Shipwright.TaskAtSea.Aim) continue;
                living++;
                if(Sights[i].Ready) ready++;
            }
            if(ready==0 || (!Opened && ready*2<living)) return false;
            Opened=true;
            return true;
        }
    }
}
