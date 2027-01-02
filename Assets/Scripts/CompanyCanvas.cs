using PirateGame.Gunnery;
using PirateGame.Shipwright;
using Unity.Netcode;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        // A ship in sight sends one byte per intact sail, then four bytes
        // per actual tear. Next position corrects a missing packet or repair.
        // No cargo, fittings inventory or crew orders leave their own deck.
        void WriteCanvas(FastBufferWriter packet)
        {
            packet.WriteValueSafe(target.Masts);
            for(int i=0;i<target.Panels;i++)
            {
                var sheet=target.State(i);
                int part=OnJackal ? (int)Part.Merchant : (int)Outfit.Sail(Outfit.Plan.Group(i));
                packet.WriteValueSafe((byte)(part*8+sheet.Hits));
                for(int j=0;j<sheet.Hits;j++) packet.WriteValueSafe(sheet.Wound(j));
            }
        }

        sealed partial class Neighbour
        {
            internal FleetFit fit;
            internal MastState masts;
            internal ClassicMasts jackalRig;
            internal sealed class Sheet
            {
                internal Transform fold;
                internal SailReef reef;
                internal SailLoad load;
                internal Renderer whole,rope,tatters;
                internal Mesh torn;
                internal PatrolCanvas grid;
                internal PatrolBrig.Sail damage;
            }
            internal Sheet[] panels;
            PatrolCanvas.Cutter cutter;
            MaterialPropertyBlock clothBlock;

            void HangJackal(Transform jackal,ShipFinish finish)
            {
                clothBlock=new MaterialPropertyBlock();
                panels=new Sheet[2];
                for(int i=0;i<2;i++)
                {
                    string name=ShipFittings.Sails[i];
                    var cloth=jackal.Find(name);
                    var rope=jackal.Find(name+" boltrope");
                    var panel=panels[i]=new Sheet {
                        whole=cloth.GetComponent<Renderer>(),
                        grid=new PatrolCanvas(cloth.GetComponent<MeshFilter>(),i==0 ? 3 : 0),
                        torn=new Mesh {name=name+" cut"}
                    };
                    panel.reef=SailReef.Jackal(panel.grid,i);
                    panel.fold=panel.reef.Mount(name+" fold",Root);
                    panel.load.Lace(panel.reef,Root,finish.Paint("Cord"));
                    cloth.SetParent(panel.fold,true);
                    if(rope)
                    {
                        panel.rope=rope.GetComponent<Renderer>();
                        rope.SetParent(panel.fold,true);
                    }
                    var loose=new GameObject(name+" torn");
                    loose.transform.SetParent(panel.fold,false);
                    loose.AddComponent<MeshFilter>().sharedMesh=panel.torn;
                    panel.tatters=loose.AddComponent<MeshRenderer>();
                    panel.tatters.sharedMaterial=panel.whole.sharedMaterial;
                    panel.tatters.enabled=false;
                }
            }

            internal void ReceiveCanvas(FastBufferReader r)
            {
                r.ReadValueSafe(out masts);
                bool dress=false;
                int total=fit?.Plan.Count ?? 2;
                for(int i=0;i<total;i++)
                {
                    if(!r.TryBeginRead(1)) return;
                    r.ReadValueSafe(out byte bits);
                    var part=(Part)(bits>>3);
                    int count=bits&7;
                    if(count>4 || part>Part.Storm || !r.TryBeginRead(4*count)) return;
                    PatrolBrig.Sail sail=default;
                    for(int k=0;k<count;k++)
                    {
                        r.ReadValueSafe(out uint hole);
                        sail.Tear(hole);
                    }
                    if(fit!=null)
                    {
                        int group=fit.Plan.Group(i);
                        if(fit.Damage[i].Matches(sail) && fit.Sail(group)==part) continue;
                        fit.Parts[fit.Main+group]=part;
                        fit.Damage[i]=sail;
                        dress=true;
                    }
                    else
                    {
                        var sheet=panels[i];
                        if(sheet.damage.Matches(sail)) continue;
                        sheet.damage=sail;
                        sheet.whole.enabled=count==0;
                        sheet.tatters.enabled=count!=0;
                        if(sheet.rope) sheet.rope.enabled=count<3;
                        if(count>0) (cutter??=new PatrolCanvas.Cutter()).Cut(sheet.grid,sail,sheet.torn,sheet.reef.ToLocal);
                    }
                }
                if(dress) Model.Cloth(fit);
            }

            internal void Trim(float time,Quaternion rotation,float speed,float rangeSquared)
            {
                if(Model!=null)
                {
                    Model.Rig.ShowMasts(FleetWater.Player(Tier),masts,Root,time);
                    Model.Rig.SetSail(State.Canvas,time,rotation,speed);
                    if(rangeSquared<165*165) Model.Rig.Wave(time,rotation,speed,Mathf.Sqrt(rangeSquared));
                }
                else
                {
                    jackalRig.Show(masts,time);
                    var wind=Quaternion.Inverse(rotation)*SeaWind.Current.Velocity-Vector3.forward*speed;
                    foreach(var sheet in panels)
                        sheet.load.Show(sheet.reef,sheet.fold,sheet.whole,sheet.tatters,clothBlock,time,
                            wind,ShipFittings.Hoist(State.Canvas),sheet.damage.Hits,Root.rotation);
                }
            }
        }
    }
}
