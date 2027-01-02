using System.Collections.Generic;
using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame
{
    // One map in the prize's local frame. Everybody following the captain
    // can share a shortest-path tree, including during recall.
    internal sealed class BoardingPassage
    {
        const float Grid=.44f;
        readonly List<Vector3> places=new();
        readonly List<List<int>> neighbours=new();
        readonly Dictionary<Vector3Int,int> cells=new();
        readonly WarshipPlan ship;
        readonly int[] toward,queue;
        int last=-1;
        static Vector3Int Key(Vector3 p) => Vector3Int.RoundToInt(p/Grid);
        int Add(Vector3 p)
        {
            int i=places.Count;
            places.Add(p);
            neighbours.Add(new List<int>(4));
            cells[Key(p)]=i;
            return i;
        }
        void Connect(int a,int b)
        {
            if(a<0 || b<0 || a==b) return;
            neighbours[a].Add(b);
            neighbours[b].Add(a);
        }
        public BoardingPassage(WarshipPlan plan)
        {
            ship=plan;
            foreach(var deck in plan.decks)
            {
                int width=Mathf.CeilToInt(plan.beam/(2*Grid));
                for(int z=Mathf.CeilToInt(deck.start/Grid);z*Grid<=deck.end;z++)
                for(int x=-width;x<=width;x++)
                {
                    var p=new Vector3(x*Grid,deck.y,z*Grid);
                    if(!ship.Floor(p,out float y) || Mathf.Abs(y-deck.y)>.08f) continue;
                    int node=Add(p);
                    var key=Key(p);
                    if(cells.TryGetValue(key+Vector3Int.left,out int left)) Connect(node,left);
                    if(cells.TryGetValue(key+Vector3Int.back,out int back)) Connect(node,back);
                }
            }
            // Repeated flights can share the same x/z. Link them to the
            // adjacent deck at each end, never through the open hatch.
            foreach(var stairs in plan.stairs)
            {
                var forward=Vector3.forward*Mathf.Sign(stairs.end-stairs.start);
                int previous=Nearest(stairs.Rim-forward*(stairs.top<=0 ? .79f : .38f));
                int landing=Nearest(stairs.Foot+forward*.38f);
                if(previous<0 || landing<0) continue;
                // The centre cell between the rail cheeks can be the
                // nearest one when approaching from the side. Link it to
                // the actual rim too, so the file never has to reverse
                // through the next sailor to get onto the first board.
                int lip=Nearest(stairs.Rim-forward*.10f);
                int foot=Nearest(stairs.Foot+forward*.10f);
                bool Close(int cell,Vector3 point)=>cell>=0 &&
                    Mathf.Abs(places[cell].y-point.y)<.01f &&
                    Mathf.Abs(places[cell].x-point.x)<=.302f &&
                    Mathf.Abs(places[cell].z-point.z)<.46f;
                for(int i=0;i<=8;i++)
                {
                    int step=Add(Vector3.Lerp(stairs.Rim,stairs.Foot,i/8f));
                    Connect(previous,step);
                    if(i==0 && lip!=previous && Close(lip,stairs.Rim)) Connect(lip,step);
                    if(i==8 && foot!=landing && Close(foot,stairs.Foot)) Connect(step,foot);
                    previous=step;
                }
                Connect(previous,landing);
            }
            toward=new int[places.Count];
            queue=new int[places.Count];
        }

        int Nearest(Vector3 p)
        {
            var key=Key(p);
            if(cells.TryGetValue(key,out int exact)) return exact;
            float best=2.25f;
            int pick=-1;
            for(int y=-1;y<=1;y++)
            for(int z=-2;z<=2;z++)
            for(int x=-2;x<=2;x++)
            {
                if(!cells.TryGetValue(key+new Vector3Int(x,y,z),out int id)) continue;
                float d=(places[id]-p).sqrMagnitude;
                if(d>=best) continue;
                best=d;
                pick=id;
            }
            return pick;
        }

        void MapTo(int end)
        {
            if(last!=end)
            {
                System.Array.Fill(toward,-1);
                int read=0,count=1;
                queue[0]=last=end;
                toward[end]=end;
                while(read<count)
                {
                    int at=queue[read++];
                    foreach(int other in neighbours[at])
                    {
                        if(toward[other]>=0) continue;
                        toward[other]=at;
                        queue[count++]=other;
                    }
                }
            }
        }

        // A casualty stays put. Keep the whole route for each physician
        // so rounding near a gun port cannot send them back and forth.
        readonly Dictionary<int,Queue<Vector3>> rescues=new();
        public Vector3 RescueStep(int slot,Vector3 from,Vector3 goal,float distance)
        {
            if(!rescues.TryGetValue(slot,out var path)) rescues[slot]=path=new();
            if(path.Count==0 || (from-path.Peek()).sqrMagnitude>1.5f)
            {
                path.Clear();
                int end=Nearest(goal),start=Nearest(from);
                if(end>=0 && start>=0)
                {
                    MapTo(end);
                    if(toward[start]>=0)
                        for(int node=start;node!=end;node=toward[node]) path.Enqueue(places[node]);
                    path.Enqueue(places[end]);
                }
                path.Enqueue(goal);
            }
            while(path.Count>0 && distance>0)
            {
                var next=path.Peek();
                float gap=Vector3.Distance(from,next);
                if(gap>distance) return Vector3.MoveTowards(from,next,distance);
                from=path.Dequeue();
                distance-=gap;
            }
            return from;
        }

        // The shared map is static. When a file of waiting sailors blocks
        // the direct route, search the same stair and deck connections in
        // the other direction, sweeping each edge past the actual crew.
        // Save one continuous route so a short detour may turn away first.
        readonly List<Vector3> backtrack=new();
        int[] previous;
        internal bool DivertRescue(int slot,Vector3 from,Vector3 goal,
            System.Func<Vector3,Vector3,bool> clear)
        {
            int start=Nearest(from),end=Nearest(goal);
            if(start<0 || end<0 || start==end) return false;
            previous??=new int[places.Count];
            System.Array.Fill(previous,-1);
            previous[start]=start;
            queue[0]=start;
            int read=0,count=1,pick=start;
            float best=(goal-from).sqrMagnitude;
            while(read<count && pick!=end)
            {
                int at=queue[read++];
                var a=at==start ? from : places[at];
                foreach(int other in neighbours[at])
                {
                    if(previous[other]>=0 || !clear(a,places[other])) continue;
                    previous[other]=at;
                    queue[count++]=other;
                    float gap=(places[other]-goal).sqrMagnitude;
                    if(gap>=best && other!=end) continue;
                    best=gap;
                    pick=other;
                    if(other==end) break;
                }
            }
            if(pick==start) return false;
            backtrack.Clear();
            for(int at=pick;at!=start;at=previous[at]) backtrack.Add(places[at]);
            var path=rescues[slot];
            path.Clear();
            for(int i=backtrack.Count-1;i>=0;i--) path.Enqueue(backtrack[i]);
            return true;
        }

        public void EndRescue(int slot) => rescues.Remove(slot);

        // A valid floor under every tread is not sufficient. Verify that
        // a landing can reach the open deck without using another level.
        internal bool OpensOntoDeck(Vector3 landing)
        {
            // A 0.44 m voxel can contain both a lip and the next
            // descending node. Test the exact flight endpoint.
            int start=places.FindLastIndex(p=>(p-landing).sqrMagnitude<.00001f);
            if(start<0) return false;
            var seen=new HashSet<int>{start};
            var front=new Queue<int>();
            front.Enqueue(start);
            while(front.Count>0)
            {
                int current=front.Dequeue();
                if((places[current]-landing).sqrMagnitude>1.76f*1.76f) return true;
                foreach(int other in neighbours[current])
                {
                    if(Mathf.Abs(places[other].y-landing.y)>.01f || !seen.Add(other)) continue;
                    front.Enqueue(other);
                }
            }
            return false;
        }

        // Choose a reachable stance by the inboard face of a trade rack.
        // In a well both banks can share a single central carrying lane.
        internal bool Berth(Vector3 entry,Vector3 crate,float floor,out Vector3 stance)
        {
            stance=default;
            int start=Nearest(entry);
            if(start<0) return false;
            MapTo(start);
            float best=float.PositiveInfinity;
            var face=new Vector3(crate.x-Mathf.Sign(crate.x)*.85f,floor,crate.z);
            for(int i=0;i<places.Count;i++)
            {
                if(toward[i]<0 || Mathf.Abs(places[i].y-floor)>.01f)continue;
                var p=places[i];
                float x=p.x-crate.x,z=p.z-crate.z;
                if(x*x+z*z>1.66f*1.66f)continue;
                float score=(p-face).sqrMagnitude;
                if(score>=best)continue;
                best=score;
                stance=p;
            }
            return best<float.PositiveInfinity;
        }

        public Vector3 Next(Vector3 from,Vector3 goal)
        {
            int end=Nearest(goal),start=Nearest(from);
            if(end<0 || start<0 || start==end) return goal;
            MapTo(end);
            int next=toward[start];
            if(next<0) return goal;
            // The lip and the last tread can round to the same cell.
            // Look past a close waypoint instead of stepping back onto it.
            while(next!=end && (places[next]-from).sqrMagnitude<.36f*.36f) next=toward[next];
            return places[next];
        }
    }
}
