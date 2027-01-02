using System;
using Unity.Collections;
using UnityEngine;
using PirateGame.Shipwright;

namespace PirateGame
{
    // Sea-space contact is visual only. A small grid in the viewing deck's
    // frame lets a fragment check just the ships in its cell, including a
    // neighbour, a moored display, or both hulls at a boarding.
    internal sealed class FleetWater : IDisposable
    {
        const int Size=64, Heads=Size*Size, Cell=40;
        readonly Material sea;
        readonly Texture2DArray planking;
        Texture2D table;
        Vector4[] data=new Vector4[Heads+Size*16];
        int cursor;
        Vector2 centre;

        internal FleetWater(Material sea)
        {
            this.sea=sea;
            planking=Resources.Load<Texture2DArray>("Planking");
            sea.SetTexture("_Planking",planking);
        }

        internal void Begin(Vector3 eye)
        {
            centre=new Vector2(eye.x,eye.z);
            Array.Clear(data,0,Heads);
            cursor=Heads;
        }

        // The surface and spray sample the same baked half-beams. Keep the
        // native view for this frame only. The texture owns the memory.
        internal readonly struct Profile
        {
            readonly NativeArray<ushort> pixels;
            internal readonly int Slice;
            internal Profile(Texture2DArray widths,int slice)
            {
                Slice=slice;
                pixels=widths.GetPixelData<ushort>(0,slice);
            }

            internal float Width(float z,float y)
            {
                float u=Mathf.Clamp01(.5f+z/60)*511, v=Mathf.Clamp01(-y/14)*127;
                int x=Mathf.Min(510,(int)u), row=Mathf.Min(126,(int)v);
                int a=row*512+x;
                float low=Mathf.Lerp(Mathf.HalfToFloat(pixels[a]),Mathf.HalfToFloat(pixels[a+1]),u-x);
                float high=Mathf.Lerp(Mathf.HalfToFloat(pixels[a+512]),Mathf.HalfToFloat(pixels[a+513]),u-x);
                return Mathf.Lerp(low,high,v-row);
            }

            internal float Stem(HullWaterline hull,float y)
            {
                float left=hull.Middle+hull.Length*.27f, right=hull.Middle+hull.Length*.55f;
                for (int k=0;k<8;k++)
                {
                    float z=(left+right)*.5f;
                    if (Width(z,y)>.08f) left=z;
                    else right=z;
                }
                return left;
            }
        }
        internal Profile Section(int slice) => new(planking,slice);
        void Bind(Vector4 cells)
        {
            // Brightwork on both ship families reads these same records.
            Shader.SetGlobalVector("_HullCells",cells);
            sea.SetVector("_HullCells",cells);
            Gunnery.GunEffects.SprayMask(table,planking,cells);
        }
        internal void Hide() => Bind(Vector4.zero);

        internal void BindSurface(ComputeShader grid,int kernel)
        {
            grid.SetTexture(kernel,"_HullGrid",table);
            grid.SetTexture(kernel,"_Planking",planking);
            grid.SetVector("_HullCells",new Vector4(centre.x,centre.y,1f/Cell,Size/2));
        }

        // Array order matches Planking.waterlines.
        internal static int Player(int tier) => 18+tier-1;
        internal static int Navy(in PatrolBrig ship) => ship.MerchantCode!=0 ? ship.Plan.Slice : (ship.Spanish ? 9 : 0)+ship.ShipTier-1;

        int CellAt(float offset) => Mathf.FloorToInt(offset/Cell)+Size/2;

        internal void Add(Vector3 position,Quaternion rotation,HullWaterline hull,int slice,float speed,
            Gunnery.GunEffects spray=null,WetPlanks film=null)
        {
            var at=new Vector2(position.x,position.z)-centre;
            // Allow for pitch, heel, the lifted bow and the diverging sheet.
            float reach=hull.Length*.55f+5;
            int x0=Mathf.Max(0,CellAt(at.x-reach)), x1=Mathf.Min(Size-1,CellAt(at.x+reach));
            int y0=Mathf.Max(0,CellAt(at.y-reach)), y1=Mathf.Min(Size-1,CellAt(at.y+reach));
            if (x0>x1 || y0>y1) return;
            if(spray) film=spray.Film;
            int rows=film!=null && film.Visible ? film.Lines.Length : 0;
            if (cursor+6+rows+(x1-x0+1)*(y1-y0+1)>data.Length)
                Array.Resize(ref data,data.Length*2);

            // A record has three rows of the inverse pose followed by the
            // dimensions and the four signed entry rates. Cell links store
            // the record and previous link.
            int record=cursor;
            var inverse=Matrix4x4.TRS(position,rotation,Vector3.one).inverse;
            for (int row=0;row<3;row++) data[cursor++]=inverse.GetRow(row);
            data[cursor++]=new Vector4(slice,hull.Length,hull.Beam,Mathf.Max(0,speed));
            data[cursor++]=spray ? spray.Press : default;
            int stain=0;
            if(rows>0)
            {
                stain=cursor;
                float pitch=(rows-1)/hull.Length;
                data[cursor++]=new Vector4(pitch,(rows-1)*.5f-hull.Middle*pitch,rows-1,film.Time);
                Array.Copy(film.Lines,0,data,cursor,rows);
                cursor+=rows;
            }
            for (int y=y0;y<=y1;y++)
            for (int x=x0;x<=x1;x++)
            {
                ref var head=ref data[y*Size+x];
                data[cursor]=new Vector4(record,head.x,stain,0);
                head.x=cursor++;
            }
        }

        // The lens can be below sea level in a perfectly dry hold. Match
        // HullContact's exclusion even when standing aboard a second ship.
        internal bool Sheltered(Vector3 eye)
        {
            int x=CellAt(eye.x-centre.x),z=CellAt(eye.z-centre.y);
            if((uint)x>=Size || (uint)z>=Size) return false;
            var p=new Vector4(eye.x,eye.y,eye.z,1);
            for(int link=(int)data[z*Size+x].x;link>=Heads;link=(int)data[link].y)
            {
                int record=(int)data[link].x;
                Vector4 hull=data[record+3];
                float station=Vector4.Dot(data[record+2],p);
                float beam=Mathf.Abs(Vector4.Dot(data[record],p));
                if(Mathf.Abs(station)>hull.y*.5f+2 || beam>hull.z*.5f+4) continue;
                float y=Vector4.Dot(data[record+1],p);
                if(y< -14) continue;
                float width=Section((int)hull.x).Width(station,y);
                // Same 12 mm overlap as InsidePlanking in HullContact.hlsl.
                if(width>0 && beam<width+.030f) return true;
            }
            return false;
        }

        internal void Publish(Ocean.Frame frame)
        {
            Shader.SetGlobalMatrix("_PlankToSea",Matrix4x4.TRS(frame.Origin,frame.Rotation,Vector3.one));
            if (!table || table.height!=data.Length/Size)
            {
                if (table) UnityEngine.Object.Destroy(table);
                table=new Texture2D(Size,data.Length/Size,TextureFormat.RGBAFloat,false,true)
                    {name="Ships touching the sea",filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
                sea.SetTexture("_HullGrid",table);
                Shader.SetGlobalTexture("_HullGrid",table);
                Shader.SetGlobalTexture("_Planking",planking);
            }
            table.SetPixelData(data,0);
            table.Apply(false,false);
            Bind(new Vector4(centre.x,centre.y,1f/Cell,Size/2));
        }

        public void Dispose()
        {
            if(table && Shader.GetGlobalTexture("_HullGrid")==table)
            {
                Shader.SetGlobalVector("_HullCells",Vector4.zero);
                Shader.SetGlobalTexture("_HullGrid",null);
                Shader.SetGlobalTexture("_Planking",null);
            }
            UnityEngine.Object.Destroy(table);
        }
    }
}
