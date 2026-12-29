using System;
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
        Texture2D table;
        Vector4[] data=new Vector4[Heads+Size*16];
        int cursor;
        Vector2 centre;

        internal FleetWater(Material sea)
        {
            this.sea=sea;
            sea.SetTexture("_Planking",Resources.Load<Texture2DArray>("Planking"));
        }

        internal void Begin(Vector3 eye)
        {
            centre=new Vector2(eye.x,eye.z);
            Array.Clear(data,0,Heads);
            cursor=Heads;
        }

        // Array order matches Planking.waterlines. The Jackal has its own
        // analytic shell with a different rake at each end.
        internal static int Player(int tier) => tier==1 ? -1 : 18+tier-2;
        internal static int Navy(in PatrolBrig ship) => (ship.Spanish ? 9 : 0)+ship.ShipTier-1;

        int CellAt(float offset) => Mathf.FloorToInt(offset/Cell)+Size/2;

        internal void Add(Vector3 position,Quaternion rotation,HullWaterline hull,int slice,float speed)
        {
            var at=new Vector2(position.x,position.z)-centre;
            // Allow for pitch, heel, the lifted bow and the diverging sheet.
            float reach=hull.Length*.55f+5;
            int x0=Mathf.Max(0,CellAt(at.x-reach)), x1=Mathf.Min(Size-1,CellAt(at.x+reach));
            int y0=Mathf.Max(0,CellAt(at.y-reach)), y1=Mathf.Min(Size-1,CellAt(at.y+reach));
            if (x0>x1 || y0>y1) return;
            if (cursor+4+(x1-x0+1)*(y1-y0+1)>data.Length)
                Array.Resize(ref data,data.Length*2);

            // A record has three rows of the inverse pose followed by the
            // hull parameters. Cell links store the record and previous link.
            int record=cursor;
            var inverse=Matrix4x4.TRS(position,rotation,Vector3.one).inverse;
            for (int row=0;row<3;row++) data[cursor++]=inverse.GetRow(row);
            data[cursor++]=new Vector4(slice,hull.Length,hull.Beam,Mathf.Max(0,speed));
            for (int y=y0;y<=y1;y++)
            for (int x=x0;x<=x1;x++)
            {
                ref var head=ref data[y*Size+x];
                data[cursor]=new Vector4(record,head.x,0,0);
                head.x=cursor++;
            }
        }

        internal void Publish()
        {
            if (!table || table.height!=data.Length/Size)
            {
                if (table) UnityEngine.Object.Destroy(table);
                table=new Texture2D(Size,data.Length/Size,TextureFormat.RGBAFloat,false,true)
                    {name="Ships touching the sea",filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
                sea.SetTexture("_HullGrid",table);
            }
            table.SetPixelData(data,0);
            table.Apply(false,false);
            sea.SetVector("_HullCells",new Vector4(centre.x,centre.y,1f/Cell,Size/2));
        }

        public void Dispose() => UnityEngine.Object.Destroy(table);
    }
}
