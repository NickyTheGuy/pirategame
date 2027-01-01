using PirateGame.Shipwright;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        const string MoveMessage="cargo.move", BagMessage="cargo.contents";
        internal Inventory Chest { get; private set; } = Inventory.Ship(0);
        Inventory remoteBag;
        int remoteSilver;
        internal int Silver => solo ? (crew.TryGetValue(LocalId,out var me) ? me.Purse.Balance : 0) : remoteSilver;
        internal Inventory Bag => solo ? (crew.TryGetValue(LocalId,out var me) ? me.Bag : null) : remoteBag;
        internal bool InventoryOpen { get; private set; }
        internal bool ManagingCrew { get; private set; }
        internal Hand ManagedHire { get; private set; }
        internal bool Owns(Hand hire) => hire!=null && (solo || hire.Owner==LocalId);
        internal bool ChestOpen { get; private set; }
        internal int Equipped { get; private set; } = -1;
        internal Item InHand => Equipped<0 || Bag==null ? Item.Empty : Bag[Equipped].Kind;
        bool receivedChest, waitingMove;
        internal SpyglassView Spyglass { get; private set; }
        internal bool UsingSpyglass => Spyglass?.Active==true;
        InventoryPanel inventoryPanel;
        SilverReadout silverReadout;
        internal bool ShowSilver => Playing && !MenuVisible && !Shipyard.IsOpen && !UsingSpyglass &&
            !Surveying && !DuelMode && !RehearsingCombat && Bag!=null;
        PanelSettings inventorySettings;
        internal HeldToolView ToolView { get; private set; }
        internal Item HeldTool=>ToolView?.Kind ?? Item.Empty;
        internal bool LanternLit=>ToolView?.Lit==true;
        Bounds chestBounds;
        float showKeysUntil;

        // Deck-space bounds of the existing Sea chest mesh, forward of the stair.
        bool InReachOfChest(Vector3 feet) => !OnJackal ?
            Mathf.Abs(feet.y-sailing.Hull.chest.y)<.03f && (feet-sailing.Hull.chest).sqrMagnitude<=2.35f*2.35f :
            Mathf.Abs(feet.y-DeckLayout.Hold)<.03f && feet.z>=1.25f &&
            (new Vector2(feet.x-.534f,feet.z-3.55f)).sqrMagnitude<=2.35f*2.35f;

        Bounds ActiveChest => OnJackal ? chestBounds : new Bounds(sailing.Hull.chest+Vector3.up*.36f,chestBounds.size);
        internal bool FocusedChest => eyes && !Carrying && Playing && !StationLocked && InReachOfChest(LocalFeet) &&
            ActiveChest.IntersectRay(new Ray(eyes.transform.position,eyes.transform.forward),out float d) && d<3.2f;

        void InitInventory()
        {
            chestBounds=view.Ship.Find("Sea chest").GetComponent<Renderer>().bounds;
            chestBounds.Expand(.14f);
            var root=new GameObject("Inventory");
            root.SetActive(false);
            root.transform.SetParent(transform,false);
            inventorySettings=ScriptableObject.CreateInstance<PanelSettings>();
            inventorySettings.themeStyleSheet=Resources.Load<ThemeStyleSheet>("Dockside");
            inventorySettings.sortingOrder=60;
            var doc=root.AddComponent<UIDocument>();
            doc.panelSettings=inventorySettings;
            root.SetActive(true);
            doc.rootVisualElement.style.flexGrow=1;
            inventoryPanel=new InventoryPanel(this);
            doc.rootVisualElement.Add(inventoryPanel);
            silverReadout=new SilverReadout();
            doc.rootVisualElement.Add(silverReadout);
            doc.rootVisualElement.RegisterCallback<GeometryChangedEvent>(e=>silverReadout.Fit(e.newRect));
        }

        void ResetInventory()
        {
            CloseInventory();
            remoteBag=null;
            remoteSilver=0;
            Chest=Inventory.Ship(0);
            receivedChest=waitingMove=false;
            Spyglass?.Dispose();
            Spyglass=null;
            Equipped=-1;
            ToolView?.Dispose();
            ToolView=null;
            showKeysUntil=0;
            inventoryPanel?.Hide();
            silverReadout?.Show(false,0);
        }

        internal bool OpenInventory(bool ship,bool manage=false)
        {
            if(manage && (ship || !CrewReady || LocalHealth.Disabled || Hull.Lost)) return false;
            if(!Playing || Carrying || InMenu || StationLocked || (Shipyard && Shipyard.IsOpen) || Bag==null ||
               (ship && (!InReachOfChest(LocalFeet) || (!solo && !receivedChest)))) return false;
            command.Move=Vector2.zero;
            command.Buttons=0;
            InventoryOpen=true;
            ChestOpen=ship;
            ManagingCrew=manage;
            if(manage) SyncManagedHire();
            else inventoryPanel?.Show();
            RefreshCursor();
            return true;
        }

        void SyncManagedHire()
        {
            var selected=ManagedHire==null ? null : Hands.Find(ManagedHire.Id);
            if(!Owns(selected))
            {
                selected=null;
                foreach(var hand in Hands.Roster)
                    if(Owns(hand)) { selected=hand; break; }
            }
            ManagedHire=selected;
            inventoryPanel?.Show();
        }

        internal void SelectHire(Hand hire)
        {
            if(!ManagingCrew || !Owns(hire) || Hands.Find(hire.Id)!=hire || waitingMove) return;
            ManagedHire=hire;
            inventoryPanel?.Show();
        }

        internal void CloseInventory()
        {
            if(!InventoryOpen) return;
            ManagingCrew=ChestOpen=InventoryOpen=false;
            ManagedHire=null;
            inspecting=0;
            inventoryPanel?.Hide();
            RefreshCursor();
        }

        internal void Equip(int slot)
        {
            if(Carrying || inspecting!=0 || Bag==null || (uint)slot>=Bag.KeyCount) return;
            if(!Bag[slot].Empty)
            {
                bool wasDrawn=Stack.Drawn(InHand);
                Equipped=Equipped==slot ? -1 : slot;
                if(wasDrawn || Stack.Drawn(InHand)) RequestFirearm(FirearmAction.Select);
            }
            showKeysUntil=Time.unscaledTime+2.6f;
            inventoryPanel?.Refresh();
        }

        internal void LowerHandTools()
        {
            Spyglass?.Lower();
            ToolView?.Select(Item.Empty);
        }

        void ToggleCrewInventory()
        {
            bool closing=ManagingCrew;
            CloseInventory();
            if(!closing) OpenInventory(false,true);
        }

        void InventoryInput()
        {
            if(InventoryOpen && (Carrying || StationLocked || ManagingCrew && (LocalHealth.Disabled || Hull.Lost) || (ChestOpen && !InReachOfChest(LocalFeet)) ||
                inspecting!=0 && (OpenCargo?.Data.Place!=Stowage.Rack || !cargo.NearShelf(LocalFeet,OpenCargo.Data.Slot)))) CloseInventory();
            var keys=Keyboard.current;
            var mouse=Mouse.current;
            if(keys!=null && Application.isFocused && !paused && !StationLocked && !Shipyard.IsOpen)
            {
                if(keys.digit9Key.wasPressedThisFrame) ToggleCrewInventory();
                else if(keys.iKey.wasPressedThisFrame || inspecting!=0 && keys.eKey.wasPressedThisFrame)
                {
                    if(InventoryOpen) CloseInventory();
                    else OpenInventory(false);
                }
                else if(!InventoryOpen && (keys.eKey.wasPressedThisFrame || (!WeaponDrawn && mouse?.leftButton.wasPressedThisFrame==true))
                    && UnityEngine.Cursor.lockState==CursorLockMode.Locked && !FocusedRevive && !UseCargo() && FocusedChest)
                    OpenInventory(true);
                int keyCount=(ManagingCrew ? ManagedHire?.Bag : Bag)?.KeyCount ?? 0;
                for(int i=0;i<keyCount;i++)
                    if((i==8 ? keys.digit0Key : keys[Key.Digit1+i]).wasPressedThisFrame)
                    {
                        if(InventoryOpen) inventoryPanel.Number(i);
                        else Equip(i);
                    }
            }
            bool free=!StationLocked && !InMenu && !Shipyard.IsOpen;
            bool available=free && Application.isFocused && Stack.HandTool(InHand) &&
                crew.TryGetValue(LocalId,out var player) && !HandsBusy(LocalId,player);
            if(available && InHand==Item.Spyglass && (RightHeld || !UsingWorkHands))
            {
                Spyglass??=new SpyglassView(eyes,LocalFace);
                Spyglass.Move(RightHeld,Time.deltaTime,Options.Fov,Bag?.Attire ?? 0,handMotion);
            }
            else Spyglass?.Lower();
            var tool=available && InHand!=Item.Spyglass && !UsingWorkHands ? InHand : Item.Empty;
            if(tool!=Item.Empty) ToolView??=new HeldToolView(eyes,LocalFace);
            ToolView?.Move(tool,Options.Fov,Bag?.Attire ?? 0,handMotion);
            silverReadout.Show(ShowSilver,Silver);
        }

        // Read the bearing after this frame's mouse turn and ship interpolation.
        // Camera pitch, recoil and waves must not change the reading.
        void ShowQuickKeys()
        {
            if(InventoryOpen) return;
            float bearing=Mathf.Repeat(display.Heading+command.Yaw,360);
            if(HeldTool==Item.Compass) ToolView.SetBearing(bearing);
            if(!StationLocked && !InMenu && !Shipyard.IsOpen && !Resuming && !UsingSpyglass && Bag!=null &&
                (showKeysUntil>Time.unscaledTime || InHand==Item.Compass))
                inventoryPanel.Quick(Mathf.RoundToInt(bearing)%360);
            else inventoryPanel.Hide();
        }

        // Ordinary moves use pack and sea chest IDs. Parcel requests withdraw goods or salvage an empty container.
        // In crew management the second inventory is an owned hire, never a remote player.
        struct MoveRequest : INetworkSerializeByMemcpy
        {
            public int From, To, PersonalRevision, ChestRevision, ParcelId, ParcelRevision, Recruit, HireRevision;
            public bool Single,Salvage;
            public bool UsesChest => Recruit==0 && (From>=Inventory.Personal || To>=Inventory.Personal);
        }

        bool ApplyMove(ulong id,MoveRequest request)
        {
            if(cargo.Load(id)!=null || !crew.TryGetValue(id,out var sailor) || sailor.Health.Disabled || Hull.Lost || sailing.Ship.Pilot==id ||
               Battery.Held(id)>=0 || request.PersonalRevision!=sailor.Bag.Revision ||
               request.From<0 || request.To<0) return false;
            var other=Chest;
            if(request.Recruit!=0)
            {
                var hire=Hands.Find(request.Recruit);
                if(hire==null || (!solo && hire.Owner!=id) || request.HireRevision!=hire.Bag.Revision ||
                   request.Salvage || request.ParcelId!=0) return false;
                other=hire.Bag;
            }
            if(request.Salvage)
                return request.ParcelId>0 && request.From==0 && request.To==0 && !request.Single &&
                    cargo.BreakDown(request.ParcelId,request.ParcelRevision,sailor.Bag,Chest,sailor.Pose.Feet);
            if(request.ParcelId!=0)
                return request.To==0 && cargo.Withdraw(request.ParcelId,request.ParcelRevision,request.From,
                    sailor.Bag,sailor.Pose.Feet,request.Single);
            if(request.UsesChest && (request.ChestRevision!=Chest.Revision ||
               !InReachOfChest(sailor.Pose.Feet))) return false;
            bool src=request.From>=Inventory.Personal, dst=request.To>=Inventory.Personal;
            if(!Inventory.Move(src ? other : sailor.Bag,src ? request.From-Inventory.Personal : request.From,
                dst ? other : sailor.Bag,dst ? request.To-Inventory.Personal : request.To,request.Single)) return false;
            if(sailor.Key==request.From || sailor.Key==request.To)
                SelectFirearm(sailor,Stack.Drawn(sailor.Bag[sailor.Key].Kind) ? sailor.Key : -1);
            return true;
        }

        internal bool MoveItem(int from,int to,bool single=false)
        {
            if(inspecting!=0 || !InventoryOpen || waitingMove || Bag==null) return false;
            var request=new MoveRequest {From=from,To=to,Single=single,
                PersonalRevision=Bag.Revision,ChestRevision=Chest.Revision};
            if(ManagingCrew)
            {
                if(ManagedHire==null) return false;
                request.Recruit=ManagedHire.Id;
                request.HireRevision=ManagedHire.Bag.Revision;
            }
            if(request.UsesChest && !ChestOpen) return false;
            return SubmitMove(request);
        }

        internal bool TakeGood(int slot,bool single=false)
        {
            var box=OpenCargo;
            if(!InventoryOpen || box==null || waitingMove || Bag==null ||
                (uint)slot>=Inventory.ParcelSlots || box.Contents[slot].Empty) return false;
            return SubmitMove(new MoveRequest { From=slot,Single=single,PersonalRevision=Bag.Revision,
                ParcelId=box.Data.Id,ParcelRevision=box.Data.Revision });
        }

        internal bool BreakDownCargo()
        {
            var box=OpenCargo;
            if(!InventoryOpen || box==null || waitingMove || Bag==null || !box.Empty) return false;
            return SubmitMove(new MoveRequest {Salvage=true,PersonalRevision=Bag.Revision,
                ParcelId=box.Data.Id,ParcelRevision=box.Data.Revision});
        }

        bool SubmitMove(MoveRequest request)
        {
            if(solo)
            {
                if(!ApplyMove(LocalId,request)) return false;
                if(request.Salvage) { CloseInventory(); return true; }
                if(InHand==Item.Empty) Equipped=-1;
                if(Stack.Drawn(InHand)) RequestFirearm(FirearmAction.Select);
                inventoryPanel?.Refresh();
                return true;
            }
            if(!network.IsConnectedClient) return false;
            using var data=new FastBufferWriter(FastBufferWriter.GetWriteSize<MoveRequest>(),Allocator.Temp);
            data.WriteValueSafe(request);
            waitingMove=true;
            network.CustomMessagingManager.SendNamedMessage(MoveMessage,NetworkManager.ServerClientId,data,
                NetworkDelivery.ReliableSequenced);
            return true;
        }

        void ReceiveMove(ulong id,FastBufferReader reader)
        {
            if(!network.IsServer || !crew.TryGetValue(id,out var sailor) ||
               !reader.TryBeginRead(FastBufferWriter.GetWriteSize<MoveRequest>())) return;
            reader.ReadValueSafe(out MoveRequest request);
            bool success=ApplyMove(id,request);
            if(request.ParcelId!=0) SendCargo();
            if(request.Recruit!=0) SendRoster();
            SendBag(id,sailor,success ? (byte)1 : (byte)2);
        }

        void SendInventories()
        {
            foreach(var pair in crew)
            {
                var sailor=pair.Value;
                int chest=InReachOfChest(sailor.Pose.Feet) ? Chest.Revision : -1;
                if(sailor.SentBag!=sailor.Bag.Revision || sailor.SentChest!=chest || sailor.SentSilver!=sailor.Purse.Balance)
                    SendBag(pair.Key,sailor,0);
            }
        }

        void SendBag(ulong id,Sailor sailor,byte reply)
        {
            bool near=InReachOfChest(sailor.Pose.Feet);
            using var w=new FastBufferWriter(18+3*(Inventory.Personal+Chest.Capacity),Allocator.Temp);
            w.WriteValueSafe(reply);
            w.WriteValueSafe(near);
            w.WriteValueSafe(sailor.Purse.Balance);
            sailor.Bag.Write(w);
            if(near)
            {
                w.WriteValueSafe(Chest.Loot);
                Chest.Write(w);
            }
            network.CustomMessagingManager.SendNamedMessage(BagMessage,id,w,NetworkDelivery.ReliableSequenced);
            sailor.SentBag=sailor.Bag.Revision;
            sailor.SentSilver=sailor.Purse.Balance;
            sailor.SentChest=near ? Chest.Revision : -1;
        }

        void ReceiveBag(ulong sender,FastBufferReader reader)
        {
            if(solo || sender!=NetworkManager.ServerClientId) return;
            int previousBag=remoteBag?.Revision ?? -1, previousChest=receivedChest ? Chest.Revision : -1;
            reader.ReadValueSafe(out byte reply);
            reader.ReadValueSafe(out receivedChest);
            reader.ReadValueSafe(out remoteSilver);
            remoteBag ??= Inventory.Sailor();
            remoteBag.Read(reader);
            if(receivedChest)
            {
                reader.ReadValueSafe(out int loot);
                Chest.ResizeLoot(loot);
                Chest.Read(reader);
            }
            if(reply!=0)
            {
                waitingMove=false;
                if(Stack.Drawn(InHand)) RequestFirearm(FirearmAction.Select);
            }
            if(InHand==Item.Empty) Equipped=-1;
            if(ChestOpen && !receivedChest) CloseInventory();
            // A ship can sink while a sailor is dragging an item. A balance-only
            // notification must not cancel that drag or change the selected cargo.
            if(reply==0 && previousBag==remoteBag.Revision && previousChest==(receivedChest ? Chest.Revision : -1))
                inventoryPanel?.Refresh();
            else inventoryPanel?.Reconcile(reply==2);
        }
    }
}
