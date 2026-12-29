using PirateGame.Gunnery;
using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame
{
    // Reserve buoyancy at the gunports. A long hull bridges the troughs between
    // crests. Sample the lower battery before applying deliberate flood or sink.
    internal sealed class FleetSupport
    {
        readonly Vector3[] row,ports;
        internal FleetSupport(WarshipPlan plan)
        {
            float lowest=float.MaxValue;
            foreach(var g in plan.guns) lowest=Mathf.Min(lowest,g.at.y);
            var points=new System.Collections.Generic.List<Vector3>();
            foreach(var g in plan.guns)
                if(g.at.y<lowest+.5f)
                    points.Add(g.at+(g.bow ? Vector3.forward : g.side*Vector3.right)*(GunBattery.Reach*g.scale));
            row=points.ToArray();
            ports=new Vector3[row.Length];
        }

        internal FleetSupport(PirateHull ship)
        {
            var points=new System.Collections.Generic.List<Vector3>();
            foreach(var p in ship.cannons)
                if(p.y<.5f) points.Add(p+new Vector3(Mathf.Sign(p.x)*(.24f+GunBattery.Reach),.79f,0));
            row=points.ToArray();
            ports=new Vector3[row.Length];
        }

        // A broadside queries the same pose repeatedly, including the previous tick.
        readonly (float time,float roughness,Vector3 centre,Quaternion rotation,float value)[] cache=
            new (float,float,Vector3,Quaternion,float)[4];
        int cursor;
        internal float Lift(Vector3 centre,Quaternion rotation,float time)
        {
            var weather=SeaWind.Current;
            float roughness=weather.Roughness;
            foreach(var hit in cache)
                if(hit.time==time && hit.roughness==roughness &&
                    hit.centre.Equals(centre) && hit.rotation.Equals(rotation)) return hit.value;
            for(int i=0;i<row.Length;i++)ports[i]=centre+rotation*row[i];
            // Allow for barrel diameter, a depressed bore and the crest of the wake.
            float rise=WindWaves.Reserve(ports,time,weather.Swell,weather.Chop,Ocean.Level);
            cache[cursor++ & 3]=(time,roughness,centre,rotation,rise);
            return rise;
        }
        internal static bool Clear(Vector3 muzzle,float time)=>muzzle.y>Ocean.Level+Ocean.Rise(muzzle,time)+.14f;
    }
}
