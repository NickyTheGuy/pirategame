using System;
using UnityEngine.InputSystem;

namespace PirateGame.Shipwright
{
    public sealed partial class UpgradeMenu
    {
        const int FriendsTab=850,AddFriend=851,LeaveCrew=852,FriendPrev=853,FriendNext=854,FriendRow=860;
        internal bool FriendsOpen {get; private set;}
        int friendsPage;
        string digits="";
        const int PageSize=6;

        internal bool TypeFriendCode(Keyboard keys)
        {
            if(!FriendsOpen) return false;
            string before=digits;
            if(keys.backspaceKey.wasPressedThisFrame && digits.Length>0) digits=digits.Substring(0,digits.Length-1);
            for(int i=0;i<10 && digits.Length<6;i++)
                if(keys[i==0 ? Key.Digit0 : Key.Digit1+i-1].wasPressedThisFrame ||
                   keys[Key.Numpad0+i].wasPressedThisFrame) digits+=i;
            if((keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame) && digits.Length==6)
                FriendClick(AddFriend);
            return digits!=before;
        }

        int FriendsPanel(Chart c,float mx=-1,float my=-1)
        {
            int hit=-1;
            void Button(int id,int x,int y,int width,string title,bool active=true,bool primary=false)
            {
                if(c!=null) ButtonFace(c,id,x,y,width,48,title,active,false,primary,19);
                if(active && Inside(mx,my,x,y,width,51)) hit=id;
            }
            c?.Box(0,94,Width,Height-94,Paper);
            c?.Text(46,155,40,"Friends",Ink,true,false,true);
            c?.Text(48,211,20,"YOUR FRIEND CODE",Gold,true);
            c?.Text(48,262,46,session.friendCode.ToString(),Ink,true);
            c?.Line(46,319,402,319,2,Edge);
            c?.Text(48,372,23,"Add a friend",Ink,true);
            c?.Text(48,413,18,"Type their six-digit code",Muted);
            c?.Box(46,445,356,66,Edge);
            c?.Box(48,447,352,62,Panel);
            c?.Text(64,479,34,digits.PadRight(6,'_'),Ink,true);
            Button(AddFriend,46,533,356,"Send request",digits.Length==6,true);
            if(!session.IsCaptain)
            {
                c?.Text(46,661,20,"Captain  "+session.captainCode,Gold,true);
                Button(LeaveCrew,46,697,356,"Return to my ship");
            }
            c?.Line(441,132,441,776,2,Edge);
            var list=session.friends;
            int pages=Math.Max(1,(list.Count+PageSize-1)/PageSize);
            friendsPage=Math.Min(friendsPage,pages-1);
            c?.Text(482,156,27,"Friends and requests",Ink,true,false,true);
            if(pages>1)
            {
                Button(FriendPrev,1112,128,62,"‹",friendsPage>0);
                c?.Text(1216,153,17,(friendsPage+1)+" / "+pages,Ink,true,true);
                Button(FriendNext,1259,128,62,"›",friendsPage+1<pages);
            }
            if(list.Count==0)
            {
                c?.Text(485,243,24,"No requests yet",Gold,true);
                c?.Text(485,287,20,"Share your code with another player on this server.",Muted);
            }
            for(int row=0;row<PageSize;row++)
            {
                int i=friendsPage*PageSize+row;
                if(i>=list.Count) break;
                var (code,state)=list[i];
                int y=202+row*90, id=FriendRow+row*2;
                bool invite=state==Relation.Invited, request=state==Relation.Request;
                c?.Box(480,y,839,78,invite || request ? Active : Panel);
                c?.Text(501,y+39,25,code.ToString(),Ink,true);
                string status=state switch {
                    Relation.Invited=>"Crew invitation",Relation.Request=>"Friend request",
                    Relation.Waiting=>"Invitation sent",Relation.Aboard=>"On your crew",
                    Relation.Online=>"Online",Relation.Offline=>"Offline",_=>"Request sent" };
                c?.Text(657,y+39,20,status,invite || request ? Mint : Muted,true);
                if(invite || request)
                {
                    Button(id,949,y+13,168,invite ? "Join crew" : "Accept",true,true);
                    Button(id+1,1131,y+13,168,"Decline");
                }
                else if(session.IsCaptain && state==Relation.Online)
                    Button(id,1099,y+13,200,"Invite to crew");
            }
            c?.Text(483,775,19,session.socialError ?? "",Gold,true);
            return hit;
        }

        void FriendClick(int id)
        {
            if(id==AddFriend && int.TryParse(digits,out int value))
            {
                session.SocialOrder(ContactAction.Add,value);
                digits="";
            }
            else if(id==LeaveCrew) session.SocialOrder(ContactAction.Leave);
            else if(id==FriendPrev) friendsPage--;
            else if(id==FriendNext) friendsPage++;
            else if(id>=FriendRow)
            {
                var (code,state)=session.friends[friendsPage*PageSize+(id-FriendRow)/2];
                bool yes=(id-FriendRow)%2==0;
                session.SocialOrder(state switch {
                    Relation.Request=>yes ? ContactAction.Accept : ContactAction.Decline,
                    Relation.Invited=>yes ? ContactAction.Join : ContactAction.Refuse,
                    _=>ContactAction.Invite },code);
            }
        }
    }
}
