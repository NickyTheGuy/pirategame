using System.Collections.Generic;
using UnityEngine;
using System.Threading.Tasks;

namespace PirateGame
{
    internal sealed partial class WindwardMap
    {
        // Plane tests run in chart coordinates. Retain a small margin to avoid
        // losing overhanging crowns and to cover the next camera update.
        readonly Plane[] floraPlanes=new Plane[6];
        Vector3 lastLook;
        float lastFov,lastAspect;
        Vector3 lastUp;
        bool Visible(Vector3 p,float radius)
        {
            foreach(var plane in floraPlanes)
                if(plane.GetDistanceToPoint(p)<-radius)return false;
            return true;
        }

        readonly Dictionary<int,GameObject> groundCards=new();
        readonly Dictionary<int,List<Plant>> blocks=new();
        readonly Dictionary<int,GameObject> farBlocks=new();
        readonly Dictionary<int,float> tops=new();
        // A whole patch may be skipped only when a terrain cross-section
        // rises above every ray from the eye to its expanded upper corners.
        bool BehindRidge(Vector3 view,Vector3 centre,float top,float distance)
        {
            if(distance<450||view.y>160)return false;
            for(float r=48;r<distance*.65f && r<=384;r*=2)
            {
                float t=r/distance;
                float ceiling=Mathf.Lerp(view.y,top,t)+.55f;
                var mid=Vector3.Lerp(view,centre,t);
                float extent=(TreeBlock*.5f+28)*t+1;
                int left=Mathf.FloorToInt((mid.x-extent)/Cell),right=Mathf.CeilToInt((mid.x+extent)/Cell);
                int back=Mathf.FloorToInt((mid.z-extent)/Cell),front=Mathf.CeilToInt((mid.z+extent)/Cell);
                if(left<0||right>=Width||back<0||front>=Height)continue;
                bool hidden=true;
                for(int j=back;j<=front&&hidden;j++)
                for(int i=left;i<=right;i++)
                    if(HeightAt(i,j)<ceiling){hidden=false;break;}
                if(hidden)return true;
            }
            return false;
        }
        Material lowerCards;
        static readonly float[] plantWidths={1.727f,2.0892f,3.738f,1.712f,2.0172f,2.5749f,2.0429f,1.7438f,1.6531f,0.7746f,2.154f,1.4427f,1.6036f,2.2682f,2.0447f,1.0438f,3.1481f,1.2302f,0.8068f,0.7234f,1.2373f,1.1425f,1.2051f,1.0615f,0.714f,1.4307f,1.002f,1.1884f,0.8008f,1.4967f};
        static int SpriteIndex(int type)=>type<38?type-20:type-32;
        static float NearLimit(Plant p)
        {
            float limit=p.type<10?120:p.type<20?140:p.type<28?60:p.type<38?42:p.type<50?18:32;
            return limit*Mathf.Clamp(.78f+.22f*p.scale,.84f,1.15f);
        }
        void DropPatch(GameObject patch)
        {
            if(!patch)return;
            var m=patch.GetComponent<MeshFilter>().sharedMesh;
            if(meshes.Remove(m))Destroy(m);
            patch.SetActive(false);
            Destroy(patch);
        }

        // Keep only cheap placement records for unvisited forest blocks.
        // Loaded blocks just outside the view are disabled and cached until distant.
        // Prefer near visible blocks, then warm the neighbouring arc while idle.
        readonly List<int> queuedBlocks=new();
        readonly HashSet<int> drawBlocks=new();
        readonly List<int> warmBlocks=new();
        Vector3 blockView,blockLook;
        float blockFov,blockAspect;
        float BlockDistance(int id)
        {
            float dx=(id%Width+.5f)*TreeBlock-blockView.x;
            float dz=(id/Width+.5f)*TreeBlock-blockView.z;
            return dx*dx+dz*dz;
        }
        int CompareBlocks(int a,int b)=>BlockDistance(b).CompareTo(BlockDistance(a));
        void UploadBlock()
        {
            var queue=queuedBlocks.Count>0?queuedBlocks:warmBlocks;
            int k=queue.Count-1;
            if(k<0)return;
            int id=queue[k];
            queue.RemoveAt(k);
            var patch=CanopyPatch(blocks[id],false);
            if(!drawBlocks.Contains(id))patch.SetActive(false);
            farBlocks.Add(id,patch);
        }
        void StreamBlocks(Vector3 view)
        {
            oldCells.Clear();
            bool arrival=farBlocks.Count==0||(view-blockView).sqrMagnitude>250*250;
            blockView=view;
            drawBlocks.Clear();
            warmBlocks.Clear();
            queuedBlocks.Clear();
            foreach(var pair in blocks)
            {
                int id=pair.Key;
                Vector3 p=new((id%Width+.5f)*TreeBlock,view.y,(id/Width+.5f)*TreeBlock);
                float sqr=(p-view).sqrMagnitude;
                bool loaded=farBlocks.TryGetValue(id,out var patch);
                if(sqr>6700f*6700f){if(loaded)oldCells.Add(id);continue;}
                float top=tops[id];
                float pad=60+Mathf.Sqrt(sqr)*.42f;
                var bounds=new Bounds(new Vector3(p.x,top*.5f,p.z),new Vector3(TreeBlock+pad,top+pad,TreeBlock+pad));
                bool draw=sqr<6450f*6450f && GeometryUtility.TestPlanesAABB(floraPlanes,bounds)
                    && !BehindRidge(view,p,top,Mathf.Sqrt(sqr));
                if(draw)drawBlocks.Add(id);
                if(loaded)
                {
                    if(patch.activeSelf!=draw)patch.SetActive(draw);
                }
                else if(arrival&&sqr<6450f*6450f)
                {
                    // Do the large initial transfers during the island load.
                    patch=CanopyPatch(pair.Value,false);
                    if(!draw)patch.SetActive(false);
                    farBlocks.Add(id,patch);
                }
                else if(draw)queuedBlocks.Add(id);
                else if(sqr<6300*6300)warmBlocks.Add(id);
            }
            if(warmBlocks.Count>1)warmBlocks.Sort(CompareBlocks);
            if(queuedBlocks.Count>1)queuedBlocks.Sort(CompareBlocks);
            UploadBlock();
            foreach(int id in oldCells){DropPatch(farBlocks[id]);farBlocks.Remove(id);}
        }

        readonly HashSet<int> visibleGround=new();
        readonly List<int> pendingGround=new();
        Vector3 groundOrigin=new(-9999,-9999,-9999);
        int sortX,sortZ;
        int RankCell(int id)
        {
            int dx=id%Width-sortX,dz=id/Width-sortZ;
            return dx*dx+dz*dz;
        }
        int CompareCells(int a,int b)=>RankCell(a).CompareTo(RankCell(b));
        // Generate only placement data off-thread. The main thread owns all
        // meshes, visibility changes and instances. Limit work after fast turns.
        readonly Dictionary<int,Task<List<Plant>>> preparing=new();
        // Prepare low-cost views on all sides before the first walk or after
        // teleporting. A turn then changes visibility without waiting for jobs.
        const int GroundRadius=192, CellRadius=12;
        void PrepareArrival(Vector3 viewer)
        {
            int x=(int)(viewer.x/Cell),z=(int)(viewer.z/Cell);
            var keys=new List<int>();
            for(int j=Mathf.Max(1,z-CellRadius);j<=Mathf.Min(Height-3,z+CellRadius);j++)
            for(int i=Mathf.Max(1,x-CellRadius);i<=Mathf.Min(Width-3,x+CellRadius);i++)
            {
                int key=Square(i,j);
                float dx=(i+.5f)*Cell-viewer.x,dz=(j+.5f)*Cell-viewer.z;
                if(dx*dx+dz*dz<=GroundRadius*GroundRadius&&!herbs.ContainsKey(key)&&!preparing.ContainsKey(key))keys.Add(key);
            }
            var results=new List<Plant>[keys.Count];
            Parallel.For(0,keys.Count,new ParallelOptions{MaxDegreeOfParallelism=6},k=>
                results[k]=Ground(keys[k]%Width,keys[k]/Width));
            for(int k=0;k<keys.Count;k++)StoreGround(keys[k],results[k]);
        }
        void StoreGround(int key,List<Plant> plants)
        {
            herbs.Add(key,plants);
            if(plants.Count>0)groundCards.Add(key,CanopyPatch(plants,true));
        }
        void QueueCells()
        {
            while(preparing.Count<2&&pendingGround.Count>0)
            {
                int k=pendingGround.Count-1;
                int key=pendingGround[k];
                pendingGround.RemoveAt(k);
                preparing.Add(key,Task.Run(()=>Ground(key%Width,key/Width)));
            }
        }
        bool FinishCell()
        {
            int done=-1;
            foreach(var job in preparing)
                if(job.Value.IsCompleted){done=job.Key;break;}
            if(done<0)return false;
            var low=preparing[done].GetAwaiter().GetResult();
            preparing.Remove(done);
            if(!visibleGround.Contains(done))return false;
            StoreGround(done,low);
            return RankCell(done)<=36;
        }
        double streamMS;
        // Cache an expanded sphere independently of yaw. Rebuild after 3 m;
        // exact range and view tests still run for every candidate.
        struct Candidate
        {
            public long id;
            public Plant plant;
            public float range, radius, lift;
        }
        readonly List<Candidate> candidates=new(12000);
        Vector3 candidateOrigin=new(-9999,-9999,-9999);
        bool warmed;
        void LateUpdate()
        {
            if(!islandDetail)return;
            if(!warmed&&flora&&Flying&&(walking||bench))
            {
                warmed=true;
                // Exercise actual shader variants and buffers offscreen during
                // island entry. Never present an artificial camera orientation.
                var cam=vegetationEye?vegetationEye:Camera.main;
                if(cam)
                {
                    PrimeRelief(land.InverseTransformPoint(cam.transform.position));
                    var original=cam.transform.rotation;
                    var target=cam.targetTexture;
                    var active=RenderTexture.active;
                    var rt=RenderTexture.GetTemporary(512,288,24);
                    try
                    {
                        cam.targetTexture=rt;
                        foreach(int angle in new[]{90,180,270,0})
                        {
                            cam.transform.rotation=original*Quaternion.Euler(0,angle,0);
                            StreamVisible();
                            cam.Render();
                        }
                    }
                    finally
                    {
                        cam.transform.rotation=original;
                        cam.targetTexture=target;
                        RenderTexture.active=active;
                        RenderTexture.ReleaseTemporary(rt);
                    }
                    // Reserve common plants before the first sprint through the grove.
                    for(int k=0;k<420;k++)PrimePool();
                    Debug.Log($"Island walk display {Screen.width}x{Screen.height} {Screen.fullScreenMode}");
                }
            }
            if(!bench){StreamVisible();return;}
            double start=Time.realtimeSinceStartupAsDouble;
            StreamVisible();
            streamMS=1000*(Time.realtimeSinceStartupAsDouble-start);
        }
        void StreamVisible()
        {
            if(!flora)return;
            if(!vegetationEye)vegetationEye=Camera.main;
            if(!vegetationEye)return;
            var cam=vegetationEye;
            var viewer=land.InverseTransformPoint(cam.transform.position);
            var look=land.InverseTransformDirection(cam.transform.forward);
            #if UNITY_EDITOR
            flora.surveyPoint=new Vector2(viewer.x,viewer.z);
            #endif
            var up=land.InverseTransformDirection(cam.transform.up);
            UpdateRelief(viewer);
            if(viewer.y<200&&(farBlocks.Count==0||(viewer-lastFlora).sqrMagnitude>GroundRadius*GroundRadius))
                PrepareArrival(viewer);
            bool nearReady=FinishCell()|FinishCell();
            if(!nearReady&&(lastFlora-viewer).sqrMagnitude<.2025f&&Vector3.Dot(lastLook,look)>.997f&&lastFov==cam.fieldOfView&&lastAspect==cam.aspect&&Vector3.Dot(lastUp,up)>.997f)
            {
                if(viewer.y<150&&queuedBlocks.Count==0)PrimePool();
                UploadBlock();
                QueueCells();
                return;
            }
            lastUp=up;lastAspect=cam.aspect;
            lastLook=look;lastFov=cam.fieldOfView;lastFlora=viewer;
            GeometryUtility.CalculateFrustumPlanes(cam.projectionMatrix*cam.worldToCameraMatrix*land.localToWorldMatrix,floraPlanes);
            distant.SetFloat("_Survey",Flying?1:0);
            if(farBlocks.Count==0||(viewer-blockView).sqrMagnitude>36||Vector3.Dot(look,blockLook)<.996f||
               blockFov!=cam.fieldOfView||blockAspect!=cam.aspect)
            {
                blockLook=look;blockFov=cam.fieldOfView;blockAspect=cam.aspect;
                StreamBlocks(viewer);
            }
            else UploadBlock();
            int x=(int)(viewer.x/Cell),z=(int)(viewer.z/Cell);
            // Coverage is radial. Rebuild the ground job queue only when
            // moving three metres or resolving a teleport, never just for yaw.
            bool refreshGround=(viewer-groundOrigin).sqrMagnitude>=9f;
            wanted.Clear();
            if(refreshGround)
            {
                groundOrigin=viewer;
                oldCells.Clear();
                foreach(int key in herbs.Keys)
                    if(Mathf.Abs(key%Width-x)>14||Mathf.Abs(key/Width-z)>14)oldCells.Add(key);
                foreach(int key in oldCells)
                {
                    herbs.Remove(key);
                    if(groundCards.Remove(key,out var patch)&&patch)
                    {
                        if(idleGround.Count<96){patch.SetActive(false);idleGround.Push(patch);}
                        else DropPatch(patch);
                    }
                }
                visibleGround.Clear();
                pendingGround.Clear();
                sortX=x;sortZ=z;
            }
            if(refreshGround||nearReady||(viewer-candidateOrigin).sqrMagnitude>=9f)
            {
                candidates.Clear();
                candidateOrigin=viewer;
                if(viewer.y<300)
                for(int j=Mathf.Max(1,z-CellRadius);j<=Mathf.Min(Height-3,z+CellRadius);j++)
                for(int i=Mathf.Max(1,x-CellRadius);i<=Mathf.Min(Width-3,x+CellRadius);i++)
                {
                    float dx=(i+.5f)*Cell-viewer.x,dz=(j+.5f)*Cell-viewer.z;
                    float dist=dx*dx+dz*dz;
                    if(dist>GroundRadius*GroundRadius)continue;
                    int key=Square(i,j);
                    long first=(long)key<<24;
                    if(dist<180*180&&forest.TryGetValue(key,out var trees))
                        for(int k=0;k<trees.Count;k++)
                        {
                            var tree=trees[k];
                            float range=NearLimit(tree)+.65f;
                            if((tree.point-viewer).sqrMagnitude>(range+4)*(range+4))continue;
                            float size=flora.spans[tree.type]*tree.scale;
                            candidates.Add(new Candidate{id=first+((long)k<<8)+tree.type,plant=tree,
                                range=range,radius=6f+size*.78f+range*.09f,lift=size*.42f});
                        }
                    var centre=new Vector3((i+.5f)*Cell,HeightAt(i,j),(j+.5f)*Cell);
                    // Cache placement records around the player to avoid a cold start on reversal.
                    if(Mathf.Abs(centre.y-viewer.y)>200)continue;
                    if(refreshGround)visibleGround.Add(key);
                    if(!herbs.TryGetValue(key,out var low))
                    {
                        if(refreshGround&&!preparing.ContainsKey(key))pendingGround.Add(key);
                        continue;
                    }
                    if(dist>86*86)continue;
                    for(int k=0;k<low.Count;k++)
                    {
                        var item=low[k];
                        float range=NearLimit(item)+.55f;
                        float sqr=(item.point-viewer).sqrMagnitude;
                        if(sqr>(range+4)*(range+4))continue;
                        float radius=item.type<38?2.8f*item.scale:1.35f*item.scale;
                        long id=first+((long)k<<8)+item.type;
                        candidates.Add(new Candidate{id=id,plant=item,range=range,radius=radius});
                    }
                }
            }
            foreach(var c in candidates)
            {
                if((c.plant.point-viewer).sqrMagnitude>c.range*c.range)continue;
                float radius=c.radius;
                if(c.plant.type>=20)radius+=live.ContainsKey(c.id)?5f+c.range*.16f:2.5f+c.range*.12f;
                if(Visible(c.plant.point+Vector3.up*c.lift,radius))Activate(c.id,c.plant);
            }
            if(refreshGround)pendingGround.Sort(CompareCells);
            QueueCells();
            if(refreshGround)foreach(var pair in groundCards)
            {
                bool show=visibleGround.Contains(pair.Key);
                if(pair.Value&&pair.Value.activeSelf!=show)pair.Value.SetActive(show);
            }
            expired.Clear();
            foreach(var pair in live)if(!wanted.Contains(pair.Key))expired.Add(pair.Key);
            foreach(long id in expired)
            {
                var go=live[id];go.SetActive(false);live.Remove(id);
                var pool=stock[(int)(id&255)];
                if(pool.Count<256)pool.Push(go);else Destroy(go);
            }
        }
    }
}
