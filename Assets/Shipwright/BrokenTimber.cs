using UnityEngine;

namespace PirateGame.Shipwright
{
    // One local section through a plank. Left and right are measured along
    // the grain. The same sampled outline drives the saw, the visible rim,
    // the shadow and the next shot through a broken rail.
    internal readonly struct BrokenTimber
    {
        internal const int Rows=16;
        internal readonly Vector3 Point,Face,Along;
        internal readonly int Seed;
        internal readonly float Low,High,Depth,Deck;
        internal readonly bool Rail,Patched,Repeated,Open;
        readonly float scale;
        readonly int variation;
        internal bool Through=>!Patched && (Rail || Repeated || scale>1);
        internal bool Hole=>!Patched && (Rail || Open || Repeated);

        internal BrokenTimber(HullDamage.Hole hit,PirateHull own,WarshipPlan ship,int classic=-1)
        {
            Point=new Vector3(hit.X,hit.Y,hit.Z);
            Seed=hit.Index;
            variation=TimberVariation.Seed(Seed,Point);
            Patched=hit.Patched;
            Repeated=hit.Hits>1;
            Open=hit.Open;
            float deck=0,width;
            if(ship!=null)
            {
                foreach(var d in ship.decks)
                    if(d.y>deck && hit.Z>=d.start && hit.Z<=d.end) deck=d.y;
                width=ship.waist.Rail(hit.Z);
            }
            else if(classic>=0)
            {
                var place=new Boarding{Ship=2*classic};
                deck=place.QuarterFloor(hit.Z);
                width=place.Beam;
            }
            else if(own!=null)
            {
                if(hit.Z<own.quarter || hit.Z>own.forecastle) deck=own.QuarterHeight;
                if(own.tier==9 && hit.Z<-own.length*.338f) deck=own.helm.y;
                width=own.HalfWidth(hit.Z,deck);
            }
            else
            {
                if(hit.Z<-7.22f) deck=.45f;
                width=2.82f;
            }
            Deck=deck;
            var normal=new Vector3(hit.Nx,0,hit.Nz);
            float side=hit.X<0 ? -1 : 1;
            bool outside=Mathf.Abs(hit.X)>Mathf.Max(.84f,width*.68f);
            // The lower sill is backed by the deck beams. It takes two hits.
            Rail=outside && hit.Y>deck+.46f && hit.Y<deck+1.69f;
            // Don't aim a cutter straight through the deck when the ball
            // strikes a cap or a bevel. Follow the rake on the flanks.
            if(normal.sqrMagnitude<.22f || Rail && Mathf.Abs(normal.x)<.57f)
                normal=new Vector3(side,0,0);
            if(outside && normal.x*side<0) normal=-normal;
            Face=normal.normalized;
            Along=new Vector3(Face.z,0,-Face.x);
            scale=Rail ? 1 : hit.Scale;
            float extent=(Repeated ? .245f : Open ? .144f : .093f)*scale;
            Low=Rail ? Mathf.Max(deck+.115f-hit.Y,Repeated ? -.54f : -.36f) : -extent;
            High=Rail ? Mathf.Max(.24f,deck+1.76f-hit.Y) : extent;
            Depth=Rail ? .74f : .62f;
        }

        internal Vector2 Rim(int row)
        {
            float t=row/(float)Rows;
            float rise=Rail ? Mathf.Sqrt(t) : Mathf.Sqrt(Mathf.Max(0,4*t*(1-t)));
            float span=Rail ? (Repeated ? .91f : .64f)*rise :
                (Repeated ? .35f : Open ? .203f : .115f)*rise*scale;
            // Long torn fibres alternate with the brittle ends of adjacent
            // boards. Two independent edges keep the break asymmetric.
            float phase=Seed*1.91f;
            float a=1+.19f*Mathf.Sin(row*2.72f+phase)+.12f*Mathf.Sin(row*.66f-phase);
            float b=1+.23f*Mathf.Sin(row*2.38f-phase)+.09f*Mathf.Sin(row*.82f+phase);
            if(!Through && !Patched)
            {
                a*=TimberVariation.Chip(variation,2*t-1,-1);
                b*=TimberVariation.Chip(variation,2*t-1,1);
            }
            return new Vector2(-span*a,span*b);
        }

        internal Vector2 At(float y)
        {
            float t=Mathf.Clamp01((y-Low)/(High-Low))*Rows;
            int i=Mathf.Min((int)t,Rows-1);
            return Vector2.LerpUnclamped(Rim(i),Rim(i+1),t-i);
        }

        internal bool Clear(Vector3 point,float radius)
        {
            if(!Through) return false;
            var delta=point-Point;
            if(delta.y<=Low+radius || delta.y>=High-radius || Mathf.Abs(Vector3.Dot(delta,Face))>Depth)
                return false;
            float x=Vector3.Dot(delta,Along);
            bool Fits(Vector2 pair,float r)=>x>pair.x+r && x<pair.y-r;
            if(!Fits(At(delta.y),radius)) return false;
            if(radius<=0) return true;
            if(!Fits(At(delta.y-radius),0) || !Fits(At(delta.y+radius),0)) return false;
            // Include every intervening splinter tip, even on narrow cuts.
            int first=Mathf.CeilToInt((delta.y-Low-radius)*Rows/(High-Low));
            int last=Mathf.FloorToInt((delta.y-Low+radius)*Rows/(High-Low));
            for(int i=first;i<=last;i++)
            {
                float h=Low+i*(High-Low)/Rows-delta.y;
                if(!Fits(Rim(i),Mathf.Sqrt(Mathf.Max(0,radius*radius-h*h)))) return false;
            }
            return true;
        }
    }
}
