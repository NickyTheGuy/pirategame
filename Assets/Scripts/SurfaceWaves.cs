using UnityEngine;
using PirateGame.Shipwright;

namespace PirateGame
{
    // A client-local height field in sea coordinates. The authority uses Ocean
    // for gun sweeps and buoyancy. No GPU readback or network state.
    internal sealed class SurfaceWaves
    {
        const int Size = 512;
        const float Cell = .25f, Tick = 1f / 30; // metres, seconds
        const float WaveSpeed = 2.85f; // m/s, Courant number 0.38 on this grid
        readonly Material sea;
        internal readonly Shipwright.LooseTimber Wreckage;
        readonly ComputeShader solver,grid;
        readonly RenderTexture nodes;
        readonly int radius,build;
        // Each company supplies its own motion history and spray.
        // Keep the closest sources if a crowded port fills the GPU table.
        const int Slots=32;
        readonly Vector4[] hulls = new Vector4[Slots];
        readonly Vector4[] loads = new Vector4[Slots];
        readonly Vector4[] sections = new Vector4[Slots];
        readonly Vector4[] sectionsAtSea = new Vector4[Slots];
        readonly Vector4[] descent = new Vector4[Slots],press = new Vector4[Slots];
        readonly float[] range=new float[Slots];
        int active;
        // A broadside can put dozens of balls into the same area between
        // steps. The two solvers must consume their own batch exactly once.
        readonly Vector4[] strikes = new Vector4[96], collars = new Vector4[192];
        RenderTexture field, next;
        // Keep fine contact waves at 25 cm. A separate, coarser field
        // remembers aeration and surface disturbance along each actual track.
        const float TraceCell = 1.5f, TraceTick = .125f;
        RenderTexture trace, following, momentum, nextMomentum;
        float traced;
        Vector2 traceCentre;
        readonly int advance, remember;
        readonly Vector4[] mouths=new Vector4[96];
        int count,delayed,blasts;
        float last = -1;
        Vector2 centre;

        internal SurfaceWaves(Material material,Shipwright.LooseTimber wreckage,int radius)
        {
            sea = material;
            this.radius=radius;
            HideGrid();
            Wreckage=wreckage;
            sea.SetTexture("_Wash", Texture2D.blackTexture);
            Shader.SetGlobalTexture("_PlankWash",Texture2D.blackTexture);
            Shader.SetGlobalVector("_PlankPatch",Vector4.zero);
            sea.SetTexture("_Trail", Texture2D.blackTexture);
            if (!SystemInfo.supportsComputeShaders ||
                !SystemInfo.SupportsRandomWriteOnRenderTextureFormat(RenderTextureFormat.ARGBHalf)) return;
            grid=Object.Instantiate(Resources.Load<ComputeShader>("SeaGrid"));
            build=grid.FindKernel("BuildSea");
            grid.SetFloat("_SeaRadius",radius);
            grid.SetVectorArray("_Waves",Ocean.Waves);
            grid.SetVectorArray("_WaveShape",WindWaves.Shape);
            grid.SetVectorArray("_WindBands",Ocean.Wind);
            nodes=Buffer(2*radius+1);
            nodes.name="Sea surface at current frame";
            nodes.filterMode=FilterMode.Point;
            solver = Object.Instantiate(Resources.Load<ComputeShader>("SurfaceWaves"));
            advance = solver.FindKernel("Advance");
            remember = solver.FindKernel("Remember");
            solver.SetTexture(advance,"_Planking",Resources.Load<Texture2DArray>("Planking"));
            trace = Buffer();
            following = Buffer();
            momentum = Buffer();
            nextMomentum = Buffer();
            solver.SetVector("_TraceStep", new Vector4(TraceCell, TraceTick, 0, 0));
            field = Buffer();
            next = Buffer();
            solver.SetFloat("_Step", Tick);
            solver.SetFloat("_Cell", Cell);
            solver.SetFloat("_Acceleration", WaveSpeed * WaveSpeed / (Cell * Cell));
        }

        static RenderTexture Buffer(int size=Size)
        {
            var map = new RenderTexture(size, size, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear)
            {
                enableRandomWrite = true, wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear, name = "Local waves"
            };
            map.Create();
            return map;
        }

        // All supported devices already run the local wash simulation.
        // Build after its last step, even on frames between two solver ticks.
        // Surface vertices and wet planks consume the result without readback.
        internal void BuildGrid(Vector4 voyage,Matrix4x4 toDeck,FleetWater hulls)
        {
            if(!grid) return;
            float remainder=Mathf.Clamp(voyage.z-last,0,Tick);
            grid.SetFloat("_WashDt",remainder);
            grid.SetVector("_Voyage",voyage);
            grid.SetVector("_SeaState",SeaWind.Current.Surface);
            grid.SetMatrix("_SeaToDeck",toDeck);
            grid.SetVector("_Patch",Patch);
            grid.SetTexture(build,"_Wash",field);
            grid.SetTexture(build,"_Nodes",nodes);
            hulls.BindSurface(grid,build);
            grid.Dispatch(build,(nodes.width+7)/8,(nodes.height+7)/8,1);
            Shader.SetGlobalFloat("_WashDt",remainder);
            Shader.SetGlobalFloat("_SeaRadius",radius);
            Shader.SetGlobalTexture("_SeaNodes",nodes);
        }

        internal void HideGrid()
        {
            Shader.SetGlobalFloat("_SeaRadius",0);
            Shader.SetGlobalFloat("_WashDt",0);
        }

        internal void Markers(Vector4[] positions)
        {
            if (solver) solver.SetVectorArray("_Marks", positions);
        }

        // A low discharge loads the wave in front of the muzzle. The
        // impulse lives in sea space, independent of the later ball entry.
        internal void Blast(Vector3 muzzle,Vector3 bore,float time)
        {
            if(!solver || blasts==mouths.Length) return;
            Vector3 at=muzzle+1.94f*bore;
            if(Mathf.Abs(at.x-centre.x)>69 || Mathf.Abs(at.z-centre.y)>69) return;
            float height=at.y-Ocean.Level-Ocean.Rise(at,time);
            if(height>=4.85f) return;
            float load=1-Mathf.SmoothStep(0,1,(height-.27f)/4.58f);
            var axis=new Vector2(bore.x,bore.z).normalized*load;
            mouths[blasts++]=new Vector4(at.x,at.z,axis.x,axis.y);
        }

        internal void Strike(Vector3 point,float impulse,float span=1)
        {
            if(!solver || impulse<=0) return;
            var offset=new Vector2(point.x,point.z)-centre;
            var hit=new Vector4(point.x,point.z,impulse,span);
            if(count<strikes.Length && Mathf.Abs(offset.x)<70 && Mathf.Abs(offset.y)<70)
                strikes[count++]=hit;
            // Keep the small chips in the fine field. A distant gunshot,
            // hatch or falling yard must still leave a moving white ring.
            if(delayed<collars.Length && impulse>=.38f && offset.sqrMagnitude<395*395)
                collars[delayed++]=hit;
        }

        // Seconds per e-fold of foam and of the weaker surface trace.
        // See docs/hull-entry.md for measurements, assumptions and examples.
        internal static Vector2 Decay(float length, float beam, float speed)
        {
            float load = Mathf.Max(0,speed) / 9 * Mathf.Sqrt((beam/5.7f)*(length/18));
            float foam = 1.4f + 3.4f*(1-Mathf.Exp(-1.2f*load));
            return new Vector2(foam,1.8f*foam);
        }

        readonly System.Collections.Generic.List<Gunnery.GunEffects> sprayJobs=new();
        internal void QueueSpray(Gunnery.GunEffects spray)=>sprayJobs.Add(spray);

        internal void FinishSpray()
        {
            // Release every reader of the frame's baked waterline profiles
            // even when another job or mesh upload encounters an error.
            System.Exception failure=null;
            foreach(var spray in sprayJobs)
            {
                try { spray.FinishBow(); }
                catch(System.Exception e) { failure??=e; }
            }
            sprayJobs.Clear();
            if(failure!=null)throw failure;
        }

        internal void Begin() => active=0;

        int Reserve(float distance)
        {
            if(active<Slots) return active++;
            int far=0;
            for(int i=1;i<Slots;i++) if(range[i]>range[far]) far=i;
            return distance<range[far] ? far : -1;
        }

        // Sample each shoulder against the travelling surface in sea space.
        // Spray and the wake solver consume the same port/starboard entry.
        internal void Hull(bool aboard, Pose pose, HullWaterline shape, float speed, float sinking,
            Ocean.Frame seaFrame, Transform viewer, Gunnery.GunEffects spray, FleetWater.Profile profile,
            FleetRig rig=null, Color mainsail=default)
        {
            float distance=(pose.position-seaFrame.Origin).sqrMagnitude;
            float wet=Mathf.Clamp01(1-3*sinking);
            var impact=spray.BowSpray(viewer,seaFrame,pose,shape,distance<14400 ? speed*wet : 0,
                profile,sinking,this,aboard,rig,mainsail);
            if(!solver || distance>442*442 || sinking>=.79f) return;
            int i=Reserve(distance);
            if(i<0) return;
            range[i]=distance;
            var forward=pose.rotation*Vector3.forward;
            var centreLine=pose.position+pose.rotation*new Vector3(0,shape.Level,shape.Middle);
            hulls[i]=new Vector4(centreLine.x,centreLine.z,forward.x,forward.z);
            descent[i]=new Vector4(sinking,pose.position.y-Ocean.Level,forward.y,
                (pose.rotation*Vector3.right).y);
            press[i]=spray.Press;
            loads[i]=new Vector4(speed/Sailing.FullSpeed,wet,impact.x,impact.y);
            var decay = Decay(shape.Length,shape.Beam,speed);
            sections[i] = new Vector4(19 / shape.Length, 5.7f / shape.Beam, 1/decay.x, 1/decay.y);
            // The fine disturbance follows the keel section at each station.
            // Start the older arms on the same hull, a quarter length forward.
            float shoulder=profile.Width(shape.Middle+shape.Length*.26f,shape.Level);
            sectionsAtSea[i]=new Vector4(profile.Slice,shape.Middle,shape.Level,shoulder/shape.Beam);
        }

        internal void Advance(Ocean.Frame frame)
        {
            if (!solver) return;
            var focus = new Vector2(Mathf.Round(frame.Origin.x / Cell), Mathf.Round(frame.Origin.z / Cell)) * Cell;
            float now = frame.Time;
            var coarse = new Vector2(Mathf.Round(frame.Origin.x / TraceCell), Mathf.Round(frame.Origin.z / TraceCell)) * TraceCell;
            // Don't draw a line across a respawn, reconnect or discontinuity.
            if (last < 0 || now < last || now - last > .25f || (focus - centre).sqrMagnitude > 16)
            {
                var previous = RenderTexture.active;
                RenderTexture.active = field;
                GL.Clear(false, true, Color.clear);
                RenderTexture.active = trace;
                GL.Clear(false, true, Color.clear);
                RenderTexture.active = momentum;
                GL.Clear(false, true, Color.clear);
                RenderTexture.active = previous;
                traceCentre = coarse;
                traced = now;
                centre = focus;
                last = now;
                count = delayed = blasts = 0;
                BindField();
            }
            if (now - last < Tick) return;
            solver.SetInt("_Craft",active);
            solver.SetVectorArray("_Press",press);
            solver.SetVectorArray("_Sections", sections);
            solver.SetVectorArray("_Hulls", hulls);
            solver.SetVectorArray("_CrossSection", sectionsAtSea);
            solver.SetVectorArray("_Loads", loads);
            solver.SetVectorArray("_Descent",descent);
            if(delayed>0 && now-traced>=TraceTick) solver.SetVectorArray("_Collars",collars);
            while (now - traced >= TraceTick)
            {
                var shift = (coarse - traceCentre) / TraceCell;
                solver.SetVector("_TraceGrid", new Vector4(coarse.x,coarse.y,shift.x,shift.y));
                solver.SetInt("_Bursts",delayed);
                delayed=0;
                solver.SetTexture(remember,"_Old",trace);
                solver.SetTexture(remember,"_Next",following);
                solver.SetTexture(remember,"_Drift",momentum);
                solver.SetTexture(remember,"_NewDrift",nextMomentum);
                solver.Dispatch(remember,Size/8,Size/8,1);
                (momentum,nextMomentum) = (nextMomentum,momentum);
                (trace,following) = (following,trace);
                traceCentre = coarse;
                traced += TraceTick;
            }
            if (count > 0) solver.SetVectorArray("_Strikes", strikes);
            if(blasts>0) solver.SetVectorArray("_Mouths",mouths);
            while (now - last >= Tick)
            {
                Vector2 shift = (focus - centre) / Cell;
                solver.SetVector("_Grid", new Vector4(focus.x, focus.y, shift.x, shift.y));
                solver.SetInt("_Hits", count);
                solver.SetInt("_Blasts",blasts);
                solver.SetFloat("_Seconds", last + Tick);
                solver.SetTexture(advance, "_Old", field);
                solver.SetTexture(advance, "_Next", next);
                solver.Dispatch(advance, Size / 8, Size / 8, 1);
                (field, next) = (next, field);
                last += Tick;
                centre = focus;
                count = blasts = 0;
            }
            BindField();
        }

        Vector4 Patch => new(centre.x,centre.y,1f/(Cell*Size),1f/Size);

        void BindField()
        {
            sea.SetTexture("_Trail",trace);
            sea.SetVector("_TracePatch",new Vector4(traceCentre.x,traceCentre.y,1f/(TraceCell*Size),0));
            sea.SetTexture("_Wash", field);
            var patch=Patch;
            sea.SetVector("_Patch",patch);
            // The damp planks sample the same buffer as the open sea.
            // Publish it here so a solver step cannot leave the film
            // reading the opposite side of the double buffer.
            Shader.SetGlobalTexture("_PlankWash",field);
            Shader.SetGlobalVector("_PlankPatch",patch);
            Wreckage?.Surface(field,patch);
        }

        internal void Dispose()
        {
            if(field && Shader.GetGlobalTexture("_PlankWash")==field)
            {
                Shader.SetGlobalTexture("_PlankWash",null);
                Shader.SetGlobalVector("_PlankPatch",Vector4.zero);
            }
            if(nodes && Shader.GetGlobalTexture("_SeaNodes")==nodes)
            {
                HideGrid();
                Shader.SetGlobalTexture("_SeaNodes",null);
            }
            Object.Destroy(grid);
            Object.Destroy(nodes);
            Object.Destroy(momentum);
            Object.Destroy(nextMomentum);
            Object.Destroy(trace);
            Object.Destroy(following);
            Object.Destroy(field);
            Object.Destroy(next);
            Object.Destroy(solver);
        }
    }
}
