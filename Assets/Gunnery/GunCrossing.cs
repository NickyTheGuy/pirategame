using System.Threading.Tasks;
using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame.Gunnery
{
    internal sealed partial class PatrolRange
    {
        // Reproduce the original grid, including the offset of each individual
        // gunner's feet. Never round a route onto a neighbouring gun's grid.
        readonly struct GunGrid
        {
            readonly Vector3 origin;
            internal readonly int source;

            internal GunGrid(Vector3 from,Vector3 goal)
            {
                int col=Width/2+Mathf.RoundToInt(from.x/Pitch);
                int row=Depth/2+Mathf.RoundToInt((from.z-goal.z)*.5f/Pitch);
                row=Mathf.Clamp(row,1,Depth-2);
                origin=from-new Vector3(col*Pitch,0,row*Pitch);
                source=col+Width*row;
            }

            internal Vector3 Cell(int k)=>origin+new Vector3(k%Width*Pitch,0,k/Width*Pitch);
            internal Vector3 Origin=>origin;
        }

        // A new watch can cross the ship together. One byte per cell records
        // which of the four directed steps are clear of the deck and stores.
        // The live search still visits neighbours in order and checks bodies.
        sealed class GunCrossing
        {
            readonly Vector3 post,target;
            internal readonly byte[] ways=new byte[Cells];
            internal const int Arrived=16;
            internal bool Matches(Vector3 from,Vector3 goal)=>post.Equals(from) && target.Equals(goal);

            GunCrossing(WarshipPlan plan,StorePlan stores,Vector3 from,Vector3 goal,Vector3[] cells,bool[] open)
            {
                post=from;
                target=goal;
                var grid=new GunGrid(from,goal);
                for(int k=0;k<Cells;k++)
                {
                    var at=cells[k]=grid.Cell(k);
                    open[k]=plan.Floor(at,out float y) && Mathf.Abs(y-from.y)<=.02f;
                }
                // A forced spawn may leave an obstacle, even if its starting
                // cell could not normally be entered.
                open[grid.source]=true;
                for(int k=0;k<Cells;k++)
                {
                    if(!open[k])continue;
                    var here=cells[k];
                    int mask=(here-goal).sqrMagnitude<.27f*.27f ? Arrived : 0;
                    for(int s=0;s<Steps.Length;s++)
                    {
                        int j=k+Steps[s];
                        if((uint)j>=Cells || !open[j] || Mathf.Abs(k%Width-j%Width)>1)continue;
                        if(!stores.Blocks(here,cells[j]))mask|=1<<s;
                    }
                    ways[k]=(byte)mask;
                }
            }

            internal static GunCrossing[] Chart(WarshipPlan plan,StorePlan stores)
            {
                var routes=new GunCrossing[plan.guns.Length];
                var cells=new Vector3[Cells];
                var open=new bool[Cells];
                for(int port=0;port<routes.Length;port++)
                {
                    var post=plan.posts[HandAt(plan.guns[port])].at;
                    var goal=plan.working[port];
                    if((goal-post).sqrMagnitude>.09f && (uint)new GunGrid(post,goal).source<Cells)
                        routes[port]=new GunCrossing(plan,stores,post,goal,cells,open);
                }
                return routes;
            }
        }

        readonly Task<GunCrossing[]>[] crossings=new Task<GunCrossing[]>[WarshipPlan.Capacity];

        void ChartGuns(WarshipPlan plan)
        {
            if(plan==null || crossings[plan.code]!=null)return;
            // Materialize stowage on the main thread. These plans are read-only
            // after fitting. Workers never read a live brig, crew or collider.
            var stores=StorePlan.Navy(plan.code);
            crossings[plan.code]=Task.Run(()=>GunCrossing.Chart(plan,stores));
        }

        GunCrossing[] ReadyCrossings(int code)
        {
            var work=crossings[code];
            if(work==null || !work.IsCompleted)return null;
            if(!work.IsFaulted)return work.Result;
            crossings[code]=null;
            Debug.LogException(work.Exception);
            return null;
        }
    }
}
