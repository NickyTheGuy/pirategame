using PirateGame.Shipwright;
using UnityEngine;
using UnityEngine.UIElements;

namespace PirateGame
{
    internal sealed partial class InventoryPanel
    {
        // The five spaces normally used for equipment show the container instead.
        // The lower two rows retain the player's actual pack indices.
        const int Turntable=-4, TakeOne=-5, TakeStack=-6;
        static readonly Rect Studio=new(38,116,368,368);
        static readonly Rect OneButton=new(588,512,157,49), StackButton=new(761,512,187,49);
        readonly GoodsPreview preview=new();
        readonly Image displayGood=Picture();
        int chosen=None;

        internal static Vector2 PrizeSlot(int id) => id<Inventory.ParcelSlots ?
            new Vector2(468+id*Pitch,151) :
            new Vector2(468+(id-Inventory.Keys)%5*Pitch,297+(id-Inventory.Keys)/5*Pitch);

        void SelectGood()
        {
            if(hover>=0 && At(hover).Empty) hover=None;
            if(chosen<0 || At(chosen).Empty)
            {
                chosen=None;
                for(int i=0;i<Inventory.ParcelSlots;i++)
                    if(!At(i).Empty) { chosen=i; break; }
            }
            if(chosen<0)
            {
                displayGood.style.display=DisplayStyle.None;
                return;
            }
            displayGood.image=preview.Select(At(chosen).Kind);
            displayGood.style.left=Studio.x;
            displayGood.style.top=Studio.y;
            displayGood.style.width=Studio.width;
            displayGood.style.height=Studio.height;
            displayGood.style.display=DisplayStyle.Flex;
        }

        int TakeCount(Stack goods)
        {
            int space=0;
            for(int i=Inventory.Keys;i<Inventory.Personal;i++)
                if(At(i).Empty || At(i).Kind==goods.Kind) space+=goods.Limit-At(i).Count;
            return Mathf.Min(space,goods.Count);
        }

        int PrizeHit(Vector2 point)
        {
            if(chosen<0) return None;
            if(Studio.Contains(point)) return Turntable;
            if(OneButton.Contains(point) && TakeCount(At(chosen))>1) return TakeOne;
            if(StackButton.Contains(point) && TakeCount(At(chosen))>0) return TakeStack;
            for(int i=0;i<Inventory.ParcelSlots;i++)
                if(!At(i).Empty && new Rect(PrizeSlot(i),new Vector2(Size,Size)).Contains(point)) return i;
            return None;
        }

        void PrizeDown(int id,int button,bool one)
        {
            if(id==Turntable && button==0) pressed=Turntable;
            if(id>=0) chosen=id;
            if(id==TakeOne || id==TakeStack || id>=0 && button==1)
            {
                if(TakeCount(At(chosen))>0 && !deck.TakeGood(chosen,id==TakeOne || one))
                    error="Try again";
            }
            Refresh();
        }

        void DrawPrize(Chart c,Parcel parcel)
        {
            c.Box(435,114,1,446,Rim);
            c.Box(37,115,370,370,Rim);
            c.Box(38,116,368,368,Deep);
            Group(c,"Contents",468,124,480,parcel.Contents,0,Inventory.ParcelSlots);
            Group(c,"Pack",468,270,480,deck.Bag,Inventory.Keys,Inventory.Pack);
            for(int i=0;i<Count;i++)
            {
                var p=PrizeSlot(i);
                Cell(c,i,(int)p.x,(int)p.y,Size);
            }
            if(chosen<0)
            {
                c.Text(222,300,28,"Empty",Muted,false,true,true);
                return;
            }
            var goods=At(chosen);
            c.Text(222,534,30,goods.Name,Paper,false,true,true);
            int tint=hover==Turntable ? Brass : Muted;
            c.Line(352,454,364,458,2,tint);
            c.Line(364,458,378,458,2,tint);
            c.Line(378,458,390,454,2,tint);
            c.Line(352,454,360,451,2,tint);
            c.Line(352,454,356,461,2,tint);
            c.Line(390,454,382,451,2,tint);
            c.Line(390,454,386,461,2,tint);

            int count=TakeCount(goods);
            if(count==0)
            {
                c.Text(708,536,20,"Pack full",Red,true,true);
                return;
            }
            if(error!=null) c.Text(468,536,16,error,Red,true);
            if(count>1)
            {
                c.Box((int)OneButton.x,512,157,49,hover==TakeOne ? Paper : Brass);
                c.Box((int)OneButton.x+2,514,153,45,Ink);
                c.Text(666,536,19,"Take one",hover==TakeOne ? Paper : Brass,true,true);
            }
            c.Box((int)StackButton.x,512,187,49,hover==TakeStack ? Paper : Brass);
            c.Text(854,536,19,goods.Count==1 ? "Take" : $"Take ×{count}",Deep,true,true);
        }
    }
}
