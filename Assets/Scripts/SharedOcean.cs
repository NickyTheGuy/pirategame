using System;
using System.Collections.Generic;
using System.IO;
using PirateGame.Gunnery;
using PirateGame.Shipwright;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        // One authoritative patrol simulation. Each pirate ship owns its crew,
        // hull, cargo and a private local physics scene for shots at that deck.
        sealed class SharedOcean
        {
            readonly DeckSession root;
            readonly NetworkManager net;
            readonly Dictionary<ulong,DeckSession> ships=new(), aboard=new();
            readonly Dictionary<ulong,ProfileData> online=new();
            readonly Dictionary<int,ProfileData> directory=new();
            readonly Dictionary<int,ulong> present=new();
            readonly Dictionary<ulong,ulong> invitations=new();
            readonly string path;
            readonly Book profiles;
            internal readonly JackalTarget Original;
            int revision;
            float seconds,positionsAt;
            [Serializable] sealed class Book { public List<ProfileData> players=new(); }
            [Serializable] sealed class ProfileData
            {
                public string identity;
                public int code;
                public int silver;
                public List<int> friends=new(), pending=new();
            }

            internal SharedOcean(DeckSession deck)
            {
                root=deck;
                net=deck.network;
                Original=root.Range.JackalHull;
                string folder=companyTest || deck.moraleTest ? Application.temporaryCachePath : Application.persistentDataPath;
                path=Path.Combine(folder,"Crew-"+deck.GetComponent<VoyageConnection>().Endpoint.Split(':')[1]+
                    (companyTest || deck.moraleTest ? "-PG-Test" : "")+".json");
                profiles=File.Exists(path) ? JsonUtility.FromJson<Book>(File.ReadAllText(path)) : new Book();
                foreach(var p in profiles.players) directory.Add(p.code,p);
            }

            void Save()
            {
                File.WriteAllText(path+".tmp",JsonUtility.ToJson(profiles));
                if(File.Exists(path)) File.Replace(path+".tmp",path,null);
                else File.Move(path+".tmp",path);
            }

            internal void Register()
            {
                var bus=net.CustomMessagingManager;
                bus.RegisterNamedMessageHandler(Profile,Login);
                bus.RegisterNamedMessageHandler(Social,Request);
                void Route(string name,Action<DeckSession,ulong,FastBufferReader> act) =>
                    bus.RegisterNamedMessageHandler(name,(id,r)=>{
                        if(!aboard.TryGetValue(id,out var boat)) return;
                        boat.Activate();
                        act(boat,id,r);
                    });
                Route(PrizeAction,(s,id,r)=>s.ReceiveCargoAction(id,r));
                Route(MoveMessage,(s,id,r)=>s.ReceiveMove(id,r));
                Route(Orders,(s,id,r)=>s.TakeOrder(id,r));
                Route(FirearmRequest,(s,id,r)=>s.ReceiveFirearm(id,r));
                Route(InputMessage,(s,id,r)=>s.ReceiveInput(id,r));
                Route(GunMessage,(s,id,r)=>s.ReceiveGun(id,r));
                Route(HelmMessage,(s,id,r)=>s.ReceiveHelm(id,r));
                Route(GrappleMessage,(s,id,r)=>s.ReceiveGrapple(id,r));
            }

            DeckSession Launch(ulong id)
            {
                var ship=root.gameObject.AddComponent<DeckSession>();
                ship.enabled=false;
                ship.serverBoat=true;
                ship.owner=id;
                // One atomic profile write covers all shares, including visiting sailors.
                ship.savePurses=()=>{
                    foreach(var pair in ship.crew) online[pair.Key].silver=pair.Value.Purse.Balance;
                    Save();
                };
                ship.network=net;
                ship.Range=root.Range;
                ship.Enemy=root.Enemy;
                ship.shotScene=SceneManager.CreateScene("Pirate "+id,new CreateSceneParameters(LocalPhysicsMode.Physics3D));
                ship.target=new JackalTarget(ship.shotScene){Deck=ship,CheckCrew=ship.CheckCrew};
                ship.Battery=new GunBattery(root.Range);
                ship.Watch=new CrewWatch(ship);
                ship.Melee.Knockback=root.Melee.Knockback;
                ship.repairPreview=root.repairPreview;
                ship.ChangeVessel(1);
                ship.sailing.Ship.Seconds=seconds;
                for(int n=0;;n++)
                {
                    var at=new Vector2(n*24,0);
                    bool clear=true;
                    foreach(var other in ships.Values)
                        if((other.sailing.Ship.Position-at).sqrMagnitude<22*22) clear=false;
                    if(clear) { ship.sailing.Ship.Position=at; break; }
                }
                ships.Add(id,ship);
                return ship;
            }

            internal void Connection(ConnectionEventData e)
            {
                ulong id=e.ClientId;
                if(e.EventType==ConnectionEvent.ClientConnected)
                {
                    using var w=new FastBufferWriter(1,Allocator.Temp);
                    w.WriteValueSafe(false);
                    net.CustomMessagingManager.SendNamedMessage(Profile,id,w);
                    return;
                }
                if(e.EventType!=ConnectionEvent.ClientDisconnected || !online.Remove(id,out var person)) return;
                present.Remove(person.code);
                invitations.Remove(id);
                var ship=aboard[id];
                ship.Activate();
                if(ship.crew.TryGetValue(id,out var p))
                {
                    ship.SetDown(ship.cargo.Load(id),p.Pose.Feet,p.Pose.Yaw);
                    ship.ReleaseSailor(id,p);
                }
                ship.crew.Remove(id);
                aboard.Remove(id);
                if(ship.owner!=id)
                {
                    ship.Hands.TransferOrders(id,ship.owner);
                    ship.Announce(++revision,id);
                }
                var own=ships[id];
                if(own.BoardingActive) own.CastOff();
                foreach(var guest in new List<ulong>(own.crew.Keys)) Move(guest,ships[guest]);
                ships.Remove(id);
                root.Range.UseHull(Original);
                Destroy(own);
                foreach(var guest in new List<ulong>(invitations.Keys))
                    if(invitations[guest]==id) invitations.Remove(guest);
                AnnounceAll();
            }

            void Login(ulong id,FastBufferReader r)
            {
                if(online.ContainsKey(id) || !r.TryBeginRead(16)) return;
                r.ReadValueSafe(out ulong first);
                r.ReadValueSafe(out ulong second);
                string identity;
                using(var sha=System.Security.Cryptography.SHA256.Create())
                    identity=Convert.ToBase64String(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(first.ToString("X16")+second.ToString("X16"))));
                var p=profiles.players.Find(entry=>entry.identity==identity);
                if(p!=null && present.ContainsKey(p.code))
                {
                    // Two local game windows must never take over one another's profile.
                    using var w=new FastBufferWriter(1,Allocator.Temp);
                    w.WriteValueSafe(true);
                    net.CustomMessagingManager.SendNamedMessage(Profile,id,w);
                    return;
                }
                if(p==null)
                {
                    p=new ProfileData {identity=identity};
                    do p.code=UnityEngine.Random.Range(100000,1000000); while(directory.ContainsKey(p.code));
                    directory.Add(p.code,p);
                    profiles.players.Add(p);
                    Save();
                }
                online.Add(id,p);
                present.Add(p.code,id);
                var ship=Launch(id);
                ship.crew[id]=ship.JoinDeck(id);
                if((companyTest || root.moraleTest) && !HasFlag("-silverReload")) p.silver=0;
                ship.crew[id].Purse=new Purse(p.silver);
                if(companyTest)
                {
                    ship.crew[id].Pose.Feet=HelmStance;
                    if(id==1) ship.CompanyDamage();
                }
                aboard[id]=ship;
                ship.Announce(++revision);
                Debug.Log("Co-op captain joined T1, player "+id);
                AnnounceAll();
            }

            void Move(ulong id,DeckSession dest)
            {
                var from=aboard[id];
                var p=from.crew[id];
                from.ReleaseSailor(id,p);
                from.crew.Remove(id);
                if(from.owner!=id) from.Hands.TransferOrders(id,from.owner);
                if(from.crew.Count!=0) from.Announce(++revision,id);
                dest.Activate();
                dest.crew[id]=p;
                aboard[id]=dest;
                SelectFirearm(p,-1);
                var health=p.Health;
                dest.Respawn(id,p);
                p.Health=health;
                dest.Announce(++revision);
                if(companyTest && dest.crew.Count==2 && !HasFlag("-silverReload")) dest.StageSilverBreach(2);
                invitations.Remove(id);
            }

            static bool Busy(DeckSession ship,ulong traveller=0)
            {
                if(ship.BoardingActive || ship.Hull.Lost) return true;
                foreach(var pair in ship.crew)
                {
                    if(traveller!=0 && traveller!=pair.Key) continue;
                    if(pair.Value.Health.Disabled || ship.cargo.Load(pair.Key)!=null ||
                        ship.sailing.Ship.Pilot==pair.Key || ship.Battery.Held(pair.Key)>=0) return true;
                }
                return false;
            }

            void Request(ulong id,FastBufferReader r)
            {
                if(!online.TryGetValue(id,out var p) || !r.TryBeginRead(5)) return;
                r.ReadValueSafe(out byte kind);
                r.ReadValueSafe(out int code);
                var action=(ContactAction)kind;
                var ship=aboard[id];
                if(action==ContactAction.Ship)
                {
                    if(ship.owner!=id || code<1 || code>9 || ship.PirateTier==code) return;
                    if(Busy(ship)) { SendFriends(id,2); return; }
                    bool firstHold=companyTest && (code==2 || code==9) && ship.plans[code]==null;
                    ship.ChangeVessel(code);
                    if(companyTest && code==2) ship.CompanyDamage();
                    if(companyTest && code==9)
                    {
                        while(ship.Hands.Roster.Count<ship.Hands.Limit) ship.Hands.Hire(ship.Hands.Offers[0]);
                        ship.Watch.Sync(ship.Hands,ship.Battery,ship.Hull);
                    }
                    if(firstHold) ship.StageCompanyCargo();
                    ship.Announce(++revision);
                    Debug.Log($"Co-op player {id} selected T{code}");
                }
                else if(action==ContactAction.Leave)
                {
                    if(ship.owner==id) return;
                    if(Busy(ship,id)) { SendFriends(id,2); return; }
                    Move(id,ships[id]);
                }
                else
                {
                    if(code==p.code || !directory.TryGetValue(code,out var other)) { SendFriends(id,1); return; }
                    switch(action)
                    {
                        case ContactAction.Add:
                            if(other.pending.Contains(p.code) || other.friends.Contains(p.code) ||
                                p.pending.Contains(code) || other.pending.Count>=64) { SendFriends(id,1); return; }
                            other.pending.Add(p.code);
                            Save();
                            break;
                        case ContactAction.Accept:
                        case ContactAction.Decline:
                            if(!p.pending.Remove(code)) return;
                            if(action==ContactAction.Accept)
                            {
                                p.friends.Add(code);
                                other.friends.Add(p.code);
                            }
                            Save();
                            break;
                        case ContactAction.Remove:
                            if(!p.friends.Remove(code)) return;
                            other.friends.Remove(p.code);
                            Save();
                            break;
                        case ContactAction.Invite:
                            if(ship.owner!=id || !p.friends.Contains(code) || !present.TryGetValue(code,out ulong guest) ||
                                aboard[guest].owner!=guest || aboard[guest].crew.Count!=1) { SendFriends(id,2); return; }
                            invitations[guest]=id;
                            break;
                        case ContactAction.Join:
                        case ContactAction.Refuse:
                            if(!invitations.TryGetValue(id,out ulong captain) || online[captain].code!=code) return;
                            if(action==ContactAction.Join)
                            {
                                if(!p.friends.Contains(code) || aboard[captain].owner!=captain || ship.owner!=id ||
                                    ship.crew.Count!=1 || Busy(ship) || Busy(ships[captain],id)) { SendFriends(id,2); return; }
                                Move(id,ships[captain]);
                            }
                            else invitations.Remove(id);
                            break;
                        default: return;
                    }
                }
                AnnounceAll();
            }

            void AnnounceAll()
            {
                foreach(var id in online.Keys) SendFriends(id,0);
            }

            void SendFriends(ulong id,byte error)
            {
                var p=online[id];
                using var w=new FastBufferWriter(32+directory.Count*8,Allocator.Temp);
                w.WriteValueSafe(p.code);
                w.WriteValueSafe(online[aboard[id].owner].code);
                w.WriteValueSafe(error);
                w.WriteValueSafe((companyTest || root.moraleTest) &&
                    online.TryGetValue(id==1 ? 2UL : 1UL,out var peerProfile) ? peerProfile.code : 0);
                foreach(var entry in directory.Values)
                {
                    int code=entry.code;
                    bool active=present.TryGetValue(code,out ulong peer);
                    Relation state=p.pending.Contains(code) ? Relation.Request :
                        entry.pending.Contains(p.code) ? Relation.Sent :
                        !p.friends.Contains(code) ? Relation.None :
                        !active ? Relation.Offline :
                        aboard[peer]==aboard[id] ? Relation.Aboard :
                        invitations.TryGetValue(id,out var source) && source==peer ? Relation.Invited :
                        invitations.TryGetValue(peer,out var to) && to==id ? Relation.Waiting : Relation.Online;
                    if(state==Relation.None) continue;
                    w.WriteValueSafe(code);
                    w.WriteValueSafe((byte)state);
                }
                net.CustomMessagingManager.SendNamedMessage(Contacts,id,w,NetworkDelivery.ReliableFragmentedSequenced);
            }

            // Server boat components are stepped by the ocean and have no Update of their own.
            internal void Flush()
            {
                foreach(var ship in ships.Values)
                {
                    if(!ship.snapshotDue) continue;
                    ship.Activate();
                    ship.FlushCrew();
                }
            }

            internal void Tick()
            {
                if(aboard.Count==0) return;
                // The patrol targets the closest occupied ship. Step it once
                // regardless of the number of captains or joined players.
                DeckSession lead=null;
                float nearest=float.PositiveInfinity;
                foreach(var ship in ships.Values)
                {
                    if(ship.crew.Count==0 || ship.Hull.Lost) continue;
                    float d=(ship.sailing.Ship.Position-root.Range.Brigs[1].Position).sqrMagnitude;
                    if(d<nearest){nearest=d;lead=ship;}
                }
                bool share=Time.fixedTime>=positionsAt;
                if(share) positionsAt=Time.fixedTime+.08f;
                void Step(DeckSession ship)
                {
                    ship.Activate();
                    ship.leadShip=ship==lead;
                    ship.sailing.Ship.Seconds=seconds;
                    if(!ship.BoardingActive)
                        foreach(var other in ships.Values)
                            if(other!=ship && other.crew.Count>0 && !other.Hull.Lost)
                                PatrolRange.Separate(ref ship.sailing.Ship,ship.shape,other.sailing.Ship,other.shape);
                    ship.FixedUpdate();
                    if(share)
                        foreach(var other in ships.Values)
                            if(other!=ship && other.crew.Count>0 &&
                                (ship.sailing.Ship.Position-other.sailing.Ship.Position).sqrMagnitude<600*600)
                                ship.BroadcastPosition(other);
                }
                if(lead!=null) Step(lead);
                foreach(var ship in ships.Values)
                    if(ship!=lead && ship.crew.Count>0) Step(ship);
                seconds+=Time.fixedDeltaTime;
            }
        }
    }
}
