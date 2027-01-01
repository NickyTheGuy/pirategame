using System;
using PirateGame.Gunnery;
using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        // Damage and boarding prizes stay aboard. Crew and the sea chest travel.
        readonly FleetFit[] plans=new FleetFit[10];
        readonly HullDamage[] hullsByTier=new HullDamage[10];
        readonly GunBattery[] gunsByTier=new GunBattery[10];
        int homeLoot;
        internal FleetFit Outfit => plans[PirateTier];
        internal PirateHull Vessel => sailing.Hull;
        DockModel simulationHull;
        float ShipWaterline => view ? view.WaterlineOffset :
            simulationHull==null ? 0 : Ocean.Level-simulationHull.Waterline;

        void ClearShips()
        {
            cargo.ClearVoyage();
            Array.Clear(plans,0,plans.Length);
            Array.Clear(hullsByTier,0,hullsByTier.Length);
            Array.Clear(gunsByTier,0,gunsByTier.Length);
        }

        // Freebooters/Crew: gunners, shipwrights, relief sailors, physicians.
        // Prefixes of the same travelling crew meet every tier's complement.
        internal static readonly int[,] Complement={
            {1,1,0,0},{3,1,0,1},{5,1,1,1},{7,2,1,1},{10,2,2,1},
            {12,3,3,1},{15,3,3,1},{20,4,4,2},{26,6,4,2}
        };
        static readonly Duty[] Specialties={Duty.Gunner,Duty.Shipwright,Duty.Sailor,Duty.Surgeon};
        void StaffPlaytest()
        {
            if(!solo || !HasFlag("-fullWatch"))return;
            for(int n=0;n<PirateTier;n++)
                for(int i=0;i<Specialties.Length;i++)
                {
                    int have=0;
                    foreach(var h in Hands.Roster) if(h.Specialty==Specialties[i]) have++;
                    while(have<Complement[n,i] && Hands.Hire(Hands.Offers[(int)Specialties[i]])) have++;
                }
        }

        void Transfer(PirateHull next)
        {
            int previous=PirateTier;
            if(OnJackal) homeLoot=Chest.Loot;
            hullsByTier[previous]=Hull;
            gunsByTier[previous]=Battery;
            Watch.Stop(Battery,Hull);
            foreach(var id in crew.Keys) Hull.Release(id);
            foreach(var p in Watch.Poses)
                if(Hands.Find(p.Recruit) is Hand hand) hand.TransferHealth=p.Health;
            for(int i=0;i<trips.Length;i++) EndDelivery(i);
            ConfigureBoarding(next);
            sailing.Hull=next;
            int tier=PirateTier;
            if(next!=null) plans[tier]??=new FleetFit(next);
            Hull=hullsByTier[tier]??=new HullDamage { Ship=next };
            Battery=gunsByTier[tier]??=new GunBattery(Range,next);
            Hands.Embark(next?.hires ?? Crew.Capacity);
            Watch=new CrewWatch(this,Hands.Limit);
            if(view) view.FitHull(next);
            else
            {
                simulationHull?.Dispose();
                simulationHull=next==null ? null : new DockModel(next.title,
                    DockModel.Unpack(DockModel.Source("P"+tier)),null,"P"+tier,collisionOnly:true);
            }
            Range.JackalHull.Change(Outfit,view ? view.FittedModel : simulationHull);
            if(next!=null) ApplyFleet();
            else
            {
                Chest.ResizeLoot(Math.Max(Math.Max(Inventory.BaseLoot,homeLoot),Chest.Used(Chest.LootStart,Chest.Loot)));
                sailing.TurnScale=1;
            }
            sailing.Fitted=Range.JackalHull.Drive;
            if(view) GetComponent<GunView>().SwitchBattery();
            StaffPlaytest();
            Watch.Sync(Hands,Battery,Hull);
        }

        int ChestSpace(bool hold) => Math.Max(Inventory.BaseLoot,Vessel.cargo)+(hold ? Inventory.HoldBonus : 0);

        internal string InstallFleet(Part[] choices)
        {
            if(OnJackal || !solo || !Shipyard.IsOpen || BoardingActive || LocalGun>=0 || Piloting ||
                Carrying || Hull.Lost || LocalHealth.Disabled || choices.Length!=Outfit.Parts.Length)
                return "Finish your current task first.";
            for(int i=0;i<choices.Length;i++)
            {
                var part=choices[i];
                if(part==Part.Empty) continue;
                bool gun=i<Outfit.Main, bay=i>=Outfit.FirstRoom;
                if(Refit.Info(part).Group!=(gun ? Group.Battery : bay ? Group.Room : Group.Sail))
                    return "That fitting needs another socket.";
                if(Outfit.Parts[i]!=Part.Empty || !(gun || bay)) continue;
                var pos=gun ? Vessel.cannons[i] : Vessel.rooms[i-Outfit.FirstRoom];
                if(Mathf.Abs(pos.y-LocalFeet.y)<.36f && Mathf.Abs(pos.z-LocalFeet.z)<(gun ? .72f : 1.4f)
                    && LocalFeet.x*Mathf.Sign(pos.x)>Mathf.Abs(pos.x)-.93f) return "Step clear of the fitting.";
            }
            int space=ChestSpace(Array.IndexOf(choices,Part.Hold)>=0);
            if(!Chest.ResizeLoot(space)) return "Move excess loot out first.";
            Watch.Stop(Battery,Hull);
            Array.Copy(choices,Outfit.Parts,choices.Length);
            ApplyFleet();
            sailing.Fitted=Range.JackalHull.Drive;
            return "Refit applied";
        }

        void ApplyFleet()
        {
            Battery.Equip(Outfit);
            Watch.Stations(Outfit);
            Hull.FitFleet(Outfit);
            Range.JackalHull.UpdateCanvas();
            sailing.TurnScale=Outfit.Handling;
            int space=ChestSpace(Outfit.Has(Part.Hold));
            Chest.ResizeLoot(Math.Max(space,Chest.Used(Chest.LootStart,Chest.Loot)));
            if(view) view.ApplyFleet(Outfit);
        }
    }

    public sealed partial class DeckView
    {
        internal DockModel FittedModel=>fitted;
        Transform rooms;
        bool dressed;
        PatrolBrig.Sail main,fore;
        internal void ApplyFleet(FleetFit fit)
        {
            if(rooms) { rooms.gameObject.SetActive(false); Destroy(rooms.gameObject); }
            rooms=new GameObject("Room fittings").transform;
            rooms.SetParent(fitted.Root,false);
            for(int i=0;i<fit.Hull.rooms.Length;i++)
            {
                var type=fit.Room(i);
                if(type==Shipwright.Part.Empty) continue;
                var original=type==Shipwright.Part.Workshop ? Ship.Find(ShipFittings.Workshop) : kit.Find(type.ToString());
                var socket=type==Shipwright.Part.Workshop ? Ship.Find(ShipFittings.Socket) : kit.Find(ShipFittings.Socket);
                Vector3 p=fit.Hull.rooms[i];
                var mount=new GameObject("Bay "+(i+1)).transform;
                mount.SetParent(rooms,false);
                var copy=Instantiate(original,original.parent,false);
                copy.SetParent(mount,true);
                copy.position-=socket.position;
                copy.gameObject.SetActive(true);
                mount.SetLocalPositionAndRotation(p,Quaternion.Euler(0,p.x<0 ? 0 : 180,0));
            }
            dressed=false;
            DressCanvas();
        }

        void DressCanvas()
        {
            if(fitted==null) return;
            var fit=session.Outfit;
            if(dressed && main.Matches(fit.Damage[0]) && fore.Matches(fit.Damage[1])) return;
            dressed=true;
            main=fit.Damage[0];
            fore=fit.Damage[1];
            fitted.Cloth(fit);
        }
    }
}
