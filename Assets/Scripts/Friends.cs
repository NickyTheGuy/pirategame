using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace PirateGame
{
    internal enum ContactAction : byte { Add,Accept,Decline,Invite,Join,Refuse,Leave,Ship,Remove }
    internal enum Relation : byte { None,Invited,Request,Aboard,Online,Waiting,Sent,Offline }

    public sealed partial class DeckSession
    {
        internal int friendCode,captainCode;
        int testPeer;
        int localProfile;
        internal string socialError;
        internal readonly List<(int code,Relation relation)> friends=new();
        static readonly bool companyTest=HasFlag("-companyTest");

        void Identify(ulong sender,FastBufferReader reader)
        {
            if(solo || sender!=NetworkManager.ServerClientId) return;
            reader.ReadValueSafe(out bool secondWindow);
            string key="PirateProfile."+GetComponent<VoyageConnection>().Endpoint;
            if(companyTest || moraleTest) key+=".PG-Test."+LocalId;
            if(secondWindow) localProfile++;
            else localProfile=0;
            if(localProfile>0) key+=".Window"+localProfile;
            if(!Guid.TryParse(PlayerPrefs.GetString(key),out var token))
            {
                token=Guid.NewGuid();
                PlayerPrefs.SetString(key,token.ToString());
                PlayerPrefs.Save();
            }
            byte[] data=token.ToByteArray();
            using var w=new FastBufferWriter(16,Allocator.Temp);
            w.WriteValueSafe(BitConverter.ToUInt64(data,0));
            w.WriteValueSafe(BitConverter.ToUInt64(data,8));
            network.CustomMessagingManager.SendNamedMessage(Profile,sender,w);
        }

        internal void SocialOrder(ContactAction action,int code=0)
        {
            if(solo || !network.IsConnectedClient || friendCode==0) return;
            using var w=new FastBufferWriter(5,Allocator.Temp);
            w.WriteValueSafe((byte)action);
            w.WriteValueSafe(code);
            network.CustomMessagingManager.SendNamedMessage(Social,NetworkManager.ServerClientId,w);
        }

        void ReadFriends(ulong sender,FastBufferReader reader)
        {
            if(solo || sender!=NetworkManager.ServerClientId) return;
            reader.ReadValueSafe(out friendCode);
            reader.ReadValueSafe(out captainCode);
            reader.ReadValueSafe(out byte error);
            reader.ReadValueSafe(out testPeer);
            socialError=error==1 ? "Check the code and existing requests." :
                error==2 ? "Leave stations and finish active tasks before switching ships." : "";
            friends.Clear();
            while(reader.Position+5<=reader.Length)
            {
                reader.ReadValueSafe(out int code);
                reader.ReadValueSafe(out byte status);
                friends.Add((code,(Relation)status));
            }
            friends.Sort((a,b)=>a.relation!=b.relation ? a.relation.CompareTo(b.relation) : a.code.CompareTo(b.code));
            if(Shipyard) Shipyard.SyncRoster(false);
        }
    }
}
