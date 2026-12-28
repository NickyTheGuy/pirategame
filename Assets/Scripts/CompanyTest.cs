using System.Collections;
using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        IEnumerator PhotographMenu(string name)
        {
            var target=new RenderTexture(Screen.width,Screen.height,24);
            target.Create();
            Shipyard.Settings.targetTexture=target;
            Shipyard.Panel.Refresh();
            yield return RefitPlaytest.Capture(target,name);
            Shipyard.Settings.targetTexture=null;
            Destroy(target);
        }

        IEnumerator CompanyTrial()
        {
            helmTest=true;
            float until=Time.realtimeSinceStartup+100;
            bool first=LocalId==1;
            command.Yaw=first ? 90 : -90;
            while(Time.realtimeSinceStartup<until && (testPeer==0 || !CrewReady ||
                !crew.ContainsKey(LocalId) || neighbours.Count==0)) yield return null;
            Verify(testPeer>0 && friendCode!=testPeer && IsCaptain && OnJackal && crew.Count==1 &&
                neighbours.Count==1,"two independent captains");
            Debug.Log("PG-Test separate T1 ships in sight");
            command.Yaw=first ? 80 : -80;
            pitch=0;
            yield return new WaitForSecondsRealtime(.6f);
            if(view)
            {
                yield return new WaitForEndOfFrame();
                view.Capture("PG-Test-Company");
                Shipyard.Toggle();
                Shipyard.Menu.Click(460,45);
                yield return null;
                yield return new WaitForEndOfFrame();
                Verify(Shipyard.Menu.FriendsOpen,"friends tab");
                yield return PhotographMenu("PG-Test-Friends");
                if(companyTest)
                {
                    var saved=friends.ToArray();
                    friends.Clear();
                    for(int n=0;n<7;n++) friends.Add((200000+n,(Relation)(1+n)));
                    yield return PhotographMenu("PG-Test-FullList");
                    friends.Clear();
                    friends.AddRange(saved);
                }
                Shipyard.Toggle();
            }
            if(companyTest)
            {
                OrderHelm(Sailing.Order.Take);
                while(!Piloting && Time.realtimeSinceStartup<until) yield return null;
                Verify(Piloting,"own wheel");
                OrderHelm(Sailing.Order.Raise);
                ulong peer=first ? 2UL : 1UL;
                while(Time.realtimeSinceStartup<until && (sailing.Ship.Position.y<1 ||
                    !neighbours.TryGetValue(peer,out var other) || other.State.Position.y<1)) yield return null;
                Verify(sailing.Ship.Position.y>=1 && neighbours[peer].State.Position.y>=1,"both vessels moved");
                OrderHelm(Sailing.Order.Lower);
                OrderHelm(Sailing.Order.Release);
                while(Piloting && Time.realtimeSinceStartup<until) yield return null;
                Debug.Log("PG-Test sailed alongside another player");
            }

            if(first)
            {
                foreach(int tier in companyTest ? new[]{2,3,4,5,6,7,8,9,2} : new[]{2})
                {
                    if(view)
                    {
                        Shipyard.Toggle();
                        var menu=Shipyard.Menu;
                        menu.Click(300,43);
                        if(tier==3)
                        {
                            yield return new WaitForEndOfFrame();
                            yield return PhotographMenu("PG-Test-Ships");
                        }
                        menu.Click(UpgradeMenu.CardLeft(tier-1)+100,UpgradeMenu.CardTop(tier-1)+60);
                    }
                    else SocialOrder(ContactAction.Ship,tier);
                    while(Time.realtimeSinceStartup<until && (!CrewReady || PirateTier!=tier ||
                        !crew.ContainsKey(LocalId) || tier==9 && Hands.Roster.Count<38)) yield return null;
                    Verify(CrewReady && PirateTier==tier && Watch.Poses.Length==Vessel.hires &&
                        Battery.Guns.Length==Vessel.guns && (tier!=9 || Hands.Roster.Count==38),"fleet T"+tier);
                    Debug.Log("PG-Test equipped T"+tier);
                }
            }

            bool requested=false,accepted=false,invited=false,joined=false,leaving=false;
            while(Time.realtimeSinceStartup<until)
            {
                yield return null;
                if(!CrewReady || !crew.ContainsKey(LocalId)) continue;
                Relation state=friends.Find(f=>f.code==testPeer).relation;
                if(first && !requested && state==Relation.None)
                {
                    SocialOrder(ContactAction.Add,testPeer);
                    requested=true;
                }
                if(!accepted && state==Relation.Request)
                {
                    SocialOrder(ContactAction.Accept,testPeer);
                    accepted=true;
                }
                if(first && !invited && state==Relation.Online)
                {
                    if(view)
                    {
                        Shipyard.Toggle();
                        Shipyard.Menu.Click(460,45);
                        Shipyard.Menu.Click(1150,240);
                        Shipyard.Toggle();
                    }
                    else SocialOrder(ContactAction.Invite,testPeer);
                    invited=true;
                }
                if(!first && !joined && state==Relation.Invited)
                {
                    SocialOrder(ContactAction.Join,testPeer);
                    joined=true;
                }
                if(!leaving && state==Relation.Aboard && crew.Count==2)
                {
                    Verify(owner==1 && PirateTier==2 && Hands.Limit==Vessel.hires,"two players, full hire capacity");
                    Debug.Log("PG-Test joined captain without using a hire");
                    if(moraleTest) yield break;
                    leaving=true;
                    if(!first)
                    {
                        yield return new WaitForSecondsRealtime(1);
                        SocialOrder(ContactAction.Leave);
                    }
                }
                if(leaving && IsCaptain && crew.Count==1 && state==Relation.Online && neighbours.Count>0)
                {
                    Verify(PirateTier==(first ? 2 : 1),"returned to own ship");
                    Debug.Log("PG-Test crew leave passed");
                    yield return new WaitForSecondsRealtime(1);
                    Application.Quit();
                    yield break;
                }
            }
            Verify(false,"crew timeout "+socialError);
        }
    }
}
