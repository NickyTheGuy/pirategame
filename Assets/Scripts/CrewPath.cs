using UnityEngine;

namespace PirateGame
{
    // Probe in the ship's own frame. The caller owns deck geometry, body
    // positions and the final move. No path state goes into a crew snapshot.
    internal interface IDeckPassage
    {
        bool Clear(Vector3 from, Vector3 to, bool detour);
    }

    internal struct CrewPath
    {
        int side;
        Vector3 lastGoal;
        float clearMetres, sidewaysMetres;
        const float LookAhead=.78f;

        internal Vector3 Step<T>(T deck, Vector3 from, Vector3 goal, float stride)
            where T : struct, IDeckPassage
        {
            var delta=goal-from;
            float length=delta.magnitude;
            if(length<.0001f) return goal;
            if((goal-lastGoal).sqrMagnitude>1) this=default;
            lastGoal=goal;
            var forward=delta/length;
            float travel=Mathf.Min(stride,length);
            var next=from+forward*travel;
            if(deck.Clear(from,from+forward*Mathf.Min(LookAhead,length),false))
            {
                clearMetres+=travel;
                if(clearMetres>.45f) side=0;
                sidewaysMetres=0;
                return next;
            }

            // Start turning before touching shoulders. Keep the chosen side
            // until clear, even when the shorter direction changes every tick.
            clearMetres=0;
            forward.y=0;
            forward.Normalize();
            if(forward==Vector3.zero) return from;
            var right=Vector3.Cross(Vector3.up,forward);
            int preferred=side==0 ? 1 : side;
            // If a wall pins two sailors together, allow a short backing step.
            // Never orbit a blocked job or drift off a narrow landing.
            if(sidewaysMetres>1.55f)
            {
                if(!deck.Clear(from,next,false)) return from;
                sidewaysMetres=0;
                side=-preferred;
                return next;
            }
            for(int pass=0;pass<2;pass++)
            {
                float probe=pass==0 ? Mathf.Min(LookAhead,length) : travel;
                for(int turn=1;turn<=(pass==0 ? 4 : 6);turn++)
                {
                    var along=forward*Mathf.Cos(turn*Mathf.PI/8);
                    var across=right*Mathf.Sin(turn*Mathf.PI/8);
                    for(int candidate=0;candidate<2;candidate++)
                    {
                        int sign=candidate==0 ? preferred : -preferred;
                        var dir=along+across*sign;
                        if(!deck.Clear(from,from+dir*probe,true)) continue;
                        if(probe>travel && !deck.Clear(from,from+dir*travel,true)) continue;
                        side=sign;
                        sidewaysMetres=turn>=4 ? sidewaysMetres+travel : 0;
                        return from+dir*travel;
                    }
                }
                if(deck.Clear(from,next,false)) return next;
            }
            return from;
        }
    }
}
