using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using static PirateGame.CombatMotion;

namespace PirateGame
{
    internal sealed partial class CombatStage
    {
        bool browsing;
        int focus,group;
        int groups,motions;
        readonly List<Graphic> widgets=new();
        readonly List<int> chapters=new();
        Font serif,sans;
        Canvas panel;
        int drawn;
        Vector2 pointer;
        bool press,drag;
        float scale;
        int scroll;
        static readonly Color Ink=new Color32(9,28,39,255),Paper=new Color32(255,244,218,255),
            Gold=new Color32(248,194,101,255),Teal=new Color32(118,210,200,255);
        void NextGroup(int d)
        {
            int n=Index;
            do n=(n+d+Moves.Count)%Moves.Count;
            while(Moves[n].Group==Current.Group);
            Choose(StartOf(n));
        }
        int StartOf(int n)
        {
            while(n>0 && Moves[n-1].Group==Moves[n].Group) n--;
            return n;
        }
        internal void Browse()
        {
            Hide=false;
            browsing=!browsing;
            group=StartOf(Index);
            groups=Mathf.Max(0,chapters.IndexOf(group)-5);
            motions=Mathf.Max(0,Index-group-5);
        }
        CombatActor Selected=>focus==1 ? Partner : focus==2 ? Third : Lead;
        void Suit(int dir)=>Selected.Dress(Selected.Suit+dir,Selected.Face);
        void Identity(int dir)=>Selected.Dress(Selected.Suit,Selected.Face+dir);
        // Follow the selected actor's hand without seeking or stopping the loop.
        internal int HandView;
        void Viewpoint() { HandView=0; First=!First; browsing=false; }
        void InspectHand() { First=browsing=false; HandView=(HandView+1)%3; }
        void Restart() { Time=0; Paused=false; }
        void CycleStep(int d)
        {
            int count=Directions.Length+1;
            Footwork=(Footwork+1+d+count)%count-1;
        }
        void NextTake()
        {
            if(!Locked) Locked=true;
            else if(Take<TakeCount-1) Take++;
            else { Take=0; Locked=false; }
        }
        void Rate()=>Speed=Speed==1 ? .5f : Speed==.5f ? .25f : 1;
        internal void Controls(Keyboard k,float dt)
        {
            if(k.rightArrowKey.wasPressedThisFrame) Choose(Index+1);
            if(k.leftArrowKey.wasPressedThisFrame) Choose(Index-1);
            if(k.upArrowKey.wasPressedThisFrame) NextGroup(-1);
            if(k.downArrowKey.wasPressedThisFrame) NextGroup(1);
            if(k.tabKey.wasPressedThisFrame) Browse();
            if(k.hKey.wasPressedThisFrame) { Hide=!Hide; browsing=false; }
            if(k.rKey.wasPressedThisFrame) Restart();
            if(k.spaceKey.wasPressedThisFrame) Paused=!Paused;
            if(k.vKey.wasPressedThisFrame) Viewpoint();
            if(k.jKey.wasPressedThisFrame) InspectHand();
            if(k.tKey.wasPressedThisFrame) Rate();
            if(Current.HasTakes && k.uKey.wasPressedThisFrame) NextTake();
            if(Current.CanMove && k.mKey.wasPressedThisFrame) CycleStep(k.shiftKey.isPressed ? -1 : 1);
            if(Current.CanMove && k.nKey.wasPressedThisFrame) Sprint=!Sprint;
            if(k.cKey.wasPressedThisFrame) Suit(k.shiftKey.isPressed ? -1 : 1);
            if(k.fKey.wasPressedThisFrame) Identity(k.shiftKey.isPressed ? -1 : 1);
            if(k.gKey.wasPressedThisFrame) Selected.Grade=(Selected.Grade+1)%3;
            if(k.digit1Key.wasPressedThisFrame) Height=-1;
            if(k.digit2Key.wasPressedThisFrame) Height=0;
            if(k.digit3Key.wasPressedThisFrame) Height=1;
            if(k.aKey.isPressed) Azimuth-=dt*79;
            if(k.dKey.isPressed) Azimuth+=dt*79;
            if(HandView!=0)
            {
                float tilt=(k.wKey.isPressed ? 1 : 0)-(k.sKey.isPressed ? 1 : 0);
                Elevation=Mathf.Clamp(Elevation+tilt*dt*72,-85,85);
            }
            if(!browsing)
            {
                float scroll=Mouse.current?.scroll.ReadValue().y ?? 0;
                Zoom=Mathf.Clamp(Zoom-Mathf.Clamp(scroll*.01f,-.09f,.09f),.56f,1.3f);
            }
            if(k.commaKey.wasPressedThisFrame || k.periodKey.wasPressedThisFrame)
            {
                Paused=true;
                Time=Mathf.Clamp(Time+(k.periodKey.wasPressedThisFrame ? 1 : -1)/60f,0,Duration);
            }
        }

        void CreatePanel(Transform root)
        {
            for(int i=0;i<Moves.Count;i++) if(StartOf(i)==i) chapters.Add(i);
            panel=new GameObject("Rehearsal controls",typeof(Canvas)).GetComponent<Canvas>();
            panel.transform.SetParent(root,false);
            panel.renderMode=RenderMode.ScreenSpaceCamera;
            panel.worldCamera=camera;
            panel.sortingOrder=100;
            panel.pixelPerfect=true;
            sans=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            serif=Font.CreateDynamicFontFromOSFont(new[]{"Georgia","Times New Roman","Liberation Serif"},32);
        }

        // Reuse the same label and fill objects, even when a list is open or
        // the two cameras have different near planes.
        Graphic Widget(bool label,Rect area,Color color)
        {
            if(drawn<widgets.Count && label!=(widgets[drawn] is Text))
            {
                int slot=drawn+1;
                while(slot<widgets.Count && label!=(widgets[slot] is Text)) slot++;
                if(slot<widgets.Count)
                {
                    var reuse=widgets[slot];
                    widgets.RemoveAt(slot);
                    widgets.Insert(drawn,reuse);
                    reuse.transform.SetSiblingIndex(drawn);
                }
            }
            if(drawn==widgets.Count || label!=(widgets[drawn] is Text))
            {
                var obj=new GameObject("Control",typeof(RectTransform));
                obj.transform.SetParent(panel.transform,false);
                var widget=label ? (Graphic)obj.AddComponent<Text>() : obj.AddComponent<Image>();
                widget.raycastTarget=false;
                widget.rectTransform.anchorMin=widget.rectTransform.anchorMax=widget.rectTransform.pivot=Vector2.up;
                widget.transform.SetSiblingIndex(drawn);
                widgets.Insert(drawn,widget);
            }
            var item=widgets[drawn++];
            if(!item.enabled) item.enabled=true;
            var box=item.rectTransform;
            box.anchoredPosition=new Vector2(area.x,-area.y)*scale;
            box.sizeDelta=area.size*scale;
            item.color=color;
            return item;
        }
        void Fill(Rect area,Color color)=>Widget(false,area,color);

        bool Button(float x,float y,float width,string text,bool active=false,int size=17,bool title=false)
        {
            var rect=new Rect(x,y,width,35);
            bool hover=rect.Contains(pointer);
            Fill(rect,hover ? new Color(.2f,.37f,.41f) : active ? new Color(.13f,.29f,.32f) : Color.clear);
            var label=(Text)Widget(true,rect,title || active ? Gold : Paper);
            label.font=title ? serif : sans;
            label.alignment=title ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter;
            label.resizeTextForBestFit=true;
            label.resizeTextMinSize=Mathf.RoundToInt(12*scale);
            label.resizeTextMaxSize=label.fontSize=Mathf.RoundToInt(size*scale);
            label.text=text;
            return hover && press;
        }

        internal void Dispose()
        {
            Object.Destroy(serif);
            Lead.Dispose();
            Partner.Dispose();
            Third.Dispose();
        }

        void SyncPanel()=>panel.planeDistance=camera.nearClipPlane+.002f;

        internal void Panel(bool menu=false)
        {
            var mouse=Application.isFocused ? Mouse.current : null;
            Vector2 pos=mouse?.position.ReadValue() ?? new Vector2(-10,-10);
            float unit=Mathf.Min(Screen.width/1152f,Screen.height/648f);
            Paint(menu,new Vector2(pos.x,Screen.height-pos.y)/unit,mouse?.leftButton.wasPressedThisFrame ?? false,
                mouse?.leftButton.isPressed ?? false,mouse?.scroll.ReadValue().y ?? 0);
        }

        internal void Paint(bool menu,Vector2 cursor,bool click,bool held=false,float wheel=0)
        {
            panel.enabled=!Hide && !menu;
            if(!panel.enabled) { drag=false; return; }
            SyncPanel();
            scale=Mathf.Min(Screen.width/1152f,Screen.height/648f);
            pointer=cursor;
            press=click;
            scroll=wheel==0 ? 0 : wheel>0 ? -3 : 3;
            drawn=0;
            float w=Screen.width/scale,h=Screen.height/scale,x=(w-1120)/2;
            if(B.Tool==Weapon.Empty || focus==2 && C.Tool==Weapon.Empty) focus=0;
            Fill(new Rect(x,12,1120,46),Ink);
            if(Button(x+6,17,115,browsing ? "Close list" : $"Moves   {Index+1}",true)) Browse();
            if(Button(x+129,17,218,Current.Group, false,20,true)) Browse();
            if(Button(x+348,17,42,"<",false,23)) Choose(Index-1);
            if(Button(x+393,17,323,Current.Name,false,17)) Restart();
            if(Button(x+717,17,42,">",false,23)) Choose(Index+1);
            if(Current.CanMove)
            {
                if(Button(x+772,17,58,"Low",Height<0)) Height=-1;
                if(Button(x+830,17,67,"Level",Height==0)) Height=0;
                if(Button(x+897,17,58,"High",Height>0)) Height=1;
            }
            if(Button(x+970,17,144,First ? "Full body" : "First person",true)) Viewpoint();
            float y=h-57;
            Fill(new Rect(x,y,1120,46),Ink);
            if(Button(x+7,y+6,80,Paused ? "Play" : "Pause",Paused)) Paused=!Paused;
            if(Button(x+87,y+6,79,"Replay")) Restart();
            if(Button(x+166,y+6,68,Speed+"x",Speed!=1)) Rate();
            var track=new Rect(x+245,y+7,258,32);
            Fill(new Rect(track.x,y+22,track.width,3),new Color(.23f,.34f,.37f));
            Fill(new Rect(track.x,y+21,track.width*Time/Duration,5),Teal);
            if(press) drag=track.Contains(pointer);
            if(!held && !press) drag=false;
            if(drag)
            {
                Time=Mathf.Clamp01((pointer.x-track.x)/track.width)*Duration;
                Paused=true;
            }
            if(B.Tool!=Weapon.Empty && Button(x+518,y+6,83,focus==0 ? "Lead" : focus==1 ? "Partner" : "Third",true))
                focus=(focus+1)%(C.Tool==Weapon.Empty ? 2 : 3);
            if(Button(x+609,y+6,36,"<",false,21)) Suit(-1);
            if(Button(x+645,y+6,261,Selected.Name,false,17)) Suit(1);
            if(Button(x+906,y+6,36,">",false,21)) Suit(1);
            if(Button(x+946,y+6,68,"Face")) Identity(1);
            if(Button(x+1016,y+6,96,Selected.GradeName,true)) Selected.Grade=(Selected.Grade+1)%3;
            if(Current.HasTakes && !browsing)
            {
                Fill(new Rect(x+444,60,154,42),Ink);
                if(Button(x+448,64,146,Locked ? $"Take {Take+1}" : $"Auto   {Take+1}",Locked)) NextTake();
            }
            if(Current.CanMove && !browsing)
            {
                Fill(new Rect(x+602,60,355,42),Ink);
                if(Button(x+605,64,42,"<",false,20)) CycleStep(-1);
                if(Button(x+647,64,165,Footwork<0 ? "Standing" : StepNames[Footwork],Moving)) CycleStep(1);
                if(Button(x+812,64,42,">",false,20)) CycleStep(1);
                if(Button(x+854,64,100,Sprint ? "Sprint" : "Step",Sprint)) Sprint=!Sprint;
            }
            if(browsing) IndexPanel(x,h);
            else
            {
                Fill(new Rect(x+966,60,152,42),Ink);
                if(Button(x+970,64,144,HandView==1 ? "Right hand   J" : HandView==2 ? "Left hand   J" : "Hands   J",HandView!=0))
                    InspectHand();
            }
            for(int i=drawn;i<widgets.Count;i++) widgets[i].enabled=false;
        }

        int Page(float x,float w,int first,int count,int rows,float y)
        {
            if(count<=rows) return 0;
            if(pointer.x>=x && pointer.x<x+w) first+=scroll;
            if(Button(x,y,48,"<",false,20)) first-=rows;
            if(Button(x+w-48,y,48,">",false,20)) first+=rows;
            return Mathf.Clamp(first,0,Mathf.Max(0,count-rows));
        }

        void IndexPanel(float x,float h)
        {
            int rows=Mathf.FloorToInt((h-196)/36);
            float y=77+rows*36;
            Fill(new Rect(x,69,554,rows*36+51),Ink);
            groups=Page(x+6,196,groups,chapters.Count,rows,y);
            for(int i=groups;i<Mathf.Min(groups+rows,chapters.Count);i++)
            {
                int n=chapters[i];
                if(Button(x+6,76+(i-groups)*36,196,Moves[n].Group,n==group,17))
                {
                    group=n; motions=0;
                }
            }
            int end=group;
            while(end<Moves.Count && Moves[end].Group==Moves[group].Group) end++;
            motions=Page(x+210,338,motions,end-group,rows,y);
            for(int i=group+motions;i<Mathf.Min(group+motions+rows,end);i++)
            {
                if(!Button(x+210,76+(i-group-motions)*36,338,Moves[i].Name,i==Index,17)) continue;
                Choose(i); browsing=false; Paused=false;
            }
        }
    }
}
