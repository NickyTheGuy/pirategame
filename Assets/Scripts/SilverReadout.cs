using System.Globalization;
using UnityEngine;
using UnityEngine.UIElements;

namespace PirateGame
{
    internal sealed class SilverReadout : VisualElement
    {
        internal const int Clearance=50;
        internal static Texture2D Coin => Resources.Load<Texture2D>("PieceOfEight");
        internal static string Amount(int pieces) => pieces.ToString("N0",CultureInfo.InvariantCulture);
        readonly Label total=new() { pickingMode=PickingMode.Ignore };
        int shown=-1;
        bool visibleNow;

        internal SilverReadout()
        {
            pickingMode=PickingMode.Ignore;
            style.display=DisplayStyle.None;
            style.position=Position.Absolute;
            style.transformOrigin=new TransformOrigin(Length.Percent(100),0);
            style.height=38;
            style.minWidth=80;
            style.paddingLeft=27;
            style.paddingRight=13;
            style.justifyContent=Justify.Center;
            style.backgroundColor=(Color)new Color32(11,37,47,224);
            style.borderTopWidth=style.borderBottomWidth=style.borderLeftWidth=style.borderRightWidth=1;
            style.borderTopColor=style.borderBottomColor=style.borderLeftColor=style.borderRightColor=(Color)new Color32(207,172,103,224);
            style.borderTopLeftRadius=style.borderBottomLeftRadius=style.borderTopRightRadius=style.borderBottomRightRadius=6;
            var icon=new Image {image=Coin,pickingMode=PickingMode.Ignore,scaleMode=ScaleMode.ScaleToFit};
            icon.style.position=Position.Absolute;
            icon.style.left=-20;
            icon.style.top=-4;
            icon.style.width=icon.style.height=44;
            Add(icon);
            total.style.marginTop=total.style.marginBottom=total.style.marginLeft=total.style.marginRight=0;
            total.style.fontSize=21;
            total.style.unityFontStyleAndWeight=FontStyle.Bold;
            total.style.unityTextAlign=TextAnchor.MiddleCenter;
            total.style.color=(Color)new Color32(255,240,206,255);
            Add(total);
        }

        internal void Fit(Rect bounds)
        {
            float scale=Mathf.Clamp(Mathf.Min(bounds.width/1100f,bounds.height/690f),.7f,1.4f);
            style.scale=new Scale(new Vector2(scale,scale));
            style.top=style.right=18*scale;
        }

        internal void Show(bool active,int pieces)
        {
            if(active!=visibleNow)
            {
                visibleNow=active;
                style.display=active ? DisplayStyle.Flex : DisplayStyle.None;
            }
            if(!active || pieces==shown) return;
            shown=pieces;
            total.text=Amount(pieces);
        }
    }
}
