using PirateGame.Shipwright;
using UnityEngine;
using UnityEngine.UIElements;

namespace PirateGame
{
    internal sealed partial class InventoryPanel
    {
        // The five spaces normally used for equipment show the container instead.
        // The lower two rows retain the player's actual pack indices.
        const int Turntable=-4, TakeOne=-5, TakeStack=-6, Salvage=-7;
        // Keep the destructive action away from both Take buttons.
        static readonly Rect SalvageButton=new(468,512,180,49);
        static readonly Rect Studio=new(38,116,368,368);
        static readonly Rect OneButton=new(588,512,157,49), StackButton=new(761,512,187,49);
        readonly GoodsPreview preview=new();
        readonly Image displayGood=Picture();
        int chosen=None;

        internal static Vector2 PrizeSlot(int id) => id<Inventory.ParcelSlots ?
            new Vector2(468+id*Pitch,151) :
            new Vector2(468+(id-Inventory.PackStart)%5*Pitch,297+(id-Inventory.PackStart)/5*Pitch);

        void SelectGood()
        {
            if(hover>=0 && At(hover).Empty) hover=None;
            if(chosen<0 || At(chosen).Empty)
            {
                chosen=None;
                for(int i=0;i<Inventory.ParcelSlots;i++)
                    if(!At(i).Empty) { chosen=i; break; }
            }
            displayGood.image=preview.Select(chosen<0 ? Item.Planks : At(chosen).Kind);
            displayGood.style.left=Studio.x;
            displayGood.style.top=Studio.y;
            displayGood.style.width=Studio.width;
            displayGood.style.height=Studio.height;
            displayGood.style.display=DisplayStyle.Flex;
        }

        int TakeCount(Stack goods) => Mathf.Min(deck.Bag.RoomFor(goods),goods.Count);
        int ToChest(Parcel parcel) =>
            Mathf.Max(0,parcel.PlankYield-deck.Bag.RoomFor(new Stack(Item.Planks)));

        int PrizeHit(Vector2 point)
        {
            if(Studio.Contains(point)) return Turntable;
            if(chosen<0) return SalvageButton.Contains(point) && ToChest(deck.OpenCargo)<=deck.SalvageSpace ?
                Salvage : None;
            if(OneButton.Contains(point) && TakeCount(At(chosen))>1) return TakeOne;
            if(StackButton.Contains(point) && TakeCount(At(chosen))>0) return TakeStack;
            for(int i=0;i<Inventory.ParcelSlots;i++)
                if(!At(i).Empty && new Rect(PrizeSlot(i),new Vector2(Size,Size)).Contains(point)) return i;
            return None;
        }

        void PrizeDown(int id,int button,bool one)
        {
            if(id==Salvage && button==0)
            {
                if(!deck.BreakDownCargo()) { error="Try again"; Refresh(); }
                return;
            }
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
            Group(c,chosen<0 ? "Empty" : "Contents",468,124,480,parcel.Contents,0,Inventory.ParcelSlots);
            Group(c,"Pack",468,270,480,deck.Bag,Inventory.PackStart,Inventory.Pack);
            for(int i=0;i<Count;i++)
            {
                if(!VisibleSlot(i)) continue;
                var p=PrizeSlot(i);
                Cell(c,i,(int)p.x,(int)p.y,Size);
            }

            int tint=hover==Turntable ? Brass : Muted;
            c.Line(352,454,364,458,2,tint);
            c.Line(364,458,378,458,2,tint);
            c.Line(378,458,390,454,2,tint);
            c.Line(352,454,360,451,2,tint);
            c.Line(352,454,356,461,2,tint);
            c.Line(390,454,382,451,2,tint);
            c.Line(390,454,386,461,2,tint);

            if(chosen<0)
            {
                int wood=parcel.PlankYield, chest=ToChest(parcel);
                c.Text(222,534,30,wood==1 ? "1 plank" : $"{wood} planks",Paper,false,true,true);
                int shortfall=chest-deck.SalvageSpace;
                bool fits=shortfall<=0;
                c.Box(468,512,180,49,!fits ? Rim : hover==Salvage ? Paper : Brass);
                c.Text(558,536,19,"Break down",fits ? Deep : Muted,true,true);
                string route=chest==0 ? $"Pack +{wood}" : wood==chest ? $"Sea chest +{chest}" :
                    $"Pack +{wood-chest}     Sea chest +{chest}";
                string message=fits ? error ?? route :
                    shortfall==1 ? "Make room for 1 plank" : $"Make room for {shortfall} planks";
                c.Text(798,536,18,message,fits && error==null ? Aqua : Red,true,true);
                return;
            }
            var goods=At(chosen);
            c.Text(222,534,30,goods.Name,Paper,false,true,true);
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
