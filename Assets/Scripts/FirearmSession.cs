using PirateGame.Gunnery;
using PirateGame.Shipwright;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        const string FirearmRequest="firearm.action", FirearmReport="firearm.shot";
        internal const float ReloadSeconds=15f, MusketReload=12f, ThrustSeconds=.62f, ContactDelay=.16f;
        internal static float ReloadTime(Item kind) => Stack.IsMusket(kind) ? MusketReload : ReloadSeconds;
        internal const float CutSeconds=.60f, CutContact=.23f;
        internal bool WeaponDrawn => Stack.IsWeapon(InHand);
        internal bool GripVisible => crew.TryGetValue(LocalId,out var me) && me.Display?.Visible==true;
        const byte GuardButton=64;
        bool testGuard;
        bool RightHeld => testSight || Mouse.current?.rightButton.isPressed==true;
        internal bool SightingFirearm => Stack.IsFirearm(InHand) && RightHeld &&
            (!Stack.IsMusket(InHand) || !Bag[Equipped].Spent);
        static bool CanGuard(Item kind,bool spent) => Stack.IsCutlass(kind) || Stack.IsMusket(kind) && spent;
        internal const float ParrySeconds=.38f;
        const float ParryRecovery=.78f;
        enum FirearmAction : byte { Select, Fire, Reload, Parry, CancelBuffer }

        struct FirearmInput : INetworkSerializeByMemcpy
        {
            public int Slot, Revision;
            public FirearmAction Action;
            public bool Aiming, Buffer;
            public Vector3 Direction;
        }

        // Only this small part of the private loadout is visible to other players.
        struct FirearmState : INetworkSerializeByMemcpy
        {
            public Item Kind;
            // Fourth byte before Remaining. The second pair of strokes takes a
            // different path to the same hit, including on the observer's rig.
            public bool Spent, Backhand;
            byte pose;
            public bool SecondPair { get=>(pose&1)!=0; set=>pose=(byte)((pose&~1)|(value ? 1 : 0)); }
            public bool Guarding { get=>(pose&2)!=0; set=>pose=(byte)((pose&~2)|(value ? 2 : 0)); }
            public bool Stock { get=>(pose&4)!=0; set=>pose=(byte)((pose&~4)|(value ? 4 : 0)); }
            public int Take { get=>(pose>>3)&3; set=>pose=(byte)((pose&~24)|((value&3)<<3)); }
            // Three bits encode the visible tool. Keep the previous values for
            // the lowered and raised spyglass, lantern and hammer.
            public bool GlassRaised=>(pose>>5)==3;
            public Item Tool=>(pose>>5) switch {
                1=>Item.Compass, 2 or 3=>Item.Spyglass, 4=>Item.Lantern, 6=>Item.Hammer, _=>Item.Empty
            };
            public void SetTool(Item tool,bool raised)
            {
                int code=tool switch {
                    Item.Compass=>1, Item.Spyglass=>raised ? 3 : 2, Item.Lantern=>4, Item.Hammer=>6, _=>0
                };
                pose=(byte)((pose&31)|(code<<5));
            }
            public float Remaining, Pitch, Thrust;
        }

        struct Discharge : INetworkSerializeByMemcpy
        {
            public ulong Shooter;
            public bool Melee, Impact;
            public Item Kind;
            public PistolSurface Surface;
            public bool Stock;
            public Vector3 Origin, Direction, Point, Normal;
        }

        void RequestFirearm(FirearmAction action)
        {
            if(Bag==null || !Playing) return;
            // A duplicate click on discharge or a held trigger during reloading
            // must not turn an attempted shot into an unintended bayonet jab.
            if(action==FirearmAction.Fire && Stack.IsMusket(InHand) && RightHeld &&
                Bag[Equipped].Spent && !crew[LocalId].Weapon.Guarding) return;
            var input=new FirearmInput {
                Slot=Stack.Drawn(InHand) ? Equipped : -1, Action=action, Revision=Bag.Revision, Aiming=SightingFirearm,
                Buffer=Melee.Buffer,
                Direction=eyes ? eyes.transform.rotation*(Quaternion.Inverse(cameraKick)*Vector3.forward)
                    : Quaternion.Euler(pitch,command.Yaw,0)*Vector3.forward
            };
            if(solo) ApplyFirearm(LocalId,input);
            else if(network.IsConnectedClient)
            {
                using var w=new FastBufferWriter(FastBufferWriter.GetWriteSize<FirearmInput>(),Allocator.Temp);
                w.WriteValueSafe(input);
                network.CustomMessagingManager.SendNamedMessage(FirearmRequest,NetworkManager.ServerClientId,w,NetworkDelivery.ReliableSequenced);
            }
        }

        void ReceiveFirearm(ulong sender,FastBufferReader reader)
        {
            if(!network.IsServer || !reader.TryBeginRead(FastBufferWriter.GetWriteSize<FirearmInput>())) return;
            reader.ReadValueSafe(out FirearmInput input);
            ApplyFirearm(sender,input);
        }

        static void SelectFirearm(Sailor player,int key)
        {
            player.Buffered=null;
            player.Aid=default;
            player.Key=key;
            // A hand tool uses the selected slot, but has no weapon state.
            player.Weapon=key<0 || Stack.HandTool(player.Bag[key].Kind) ? default : new FirearmState {
                Kind=player.Bag[key].Kind, Spent=player.Bag[key].Spent };
        }

        bool ApplyFirearm(ulong id,FirearmInput input)
        {
            if(!crew.TryGetValue(id,out var player)) return false;
            if(input.Action==FirearmAction.CancelBuffer)
            {
                player.Buffered=null;
                return true;
            }
            if(player.Health.Disabled || Hull.Lost || WorkingCaptain(id) || cargo.Load(id)!=null) return false;
            int k=input.Slot;
            if(input.Action==FirearmAction.Select)
            {
                if(k!=-1 && ((uint)k>=player.Bag.KeyCount || !Stack.Drawn(player.Bag[k].Kind))) return false;
                if(player.Key!=k) SelectFirearm(player,k);
                return true;
            }
            if((uint)k>=player.Bag.KeyCount || player.Key!=k || player.Bag.Revision!=input.Revision ||
                sailing.Ship.Pilot==id || Battery.Held(id)>=0 || player.Aid.Target!=0 ||
                !Stack.IsWeapon(player.Bag[k].Kind)) return false;
            bool cutting=Stack.IsCutlass(player.Weapon.Kind);
            bool melee=cutting || Stack.IsMusket(player.Weapon.Kind) && !input.Aiming;
            if(input.Action==FirearmAction.Fire && !(Mathf.Abs(input.Direction.sqrMagnitude-1)<.002f)) return false;
            if(player.MeleeCooldown>0)
            {
                // The most recent valid press wins. Never queue gunfire, reloads
                // or a second action behind a buffered press.
                if(!input.Buffer || player.MeleeCooldown>MeleeEffects.BufferSeconds+.0001f ||
                    !(input.Action==FirearmAction.Fire && melee || input.Action==FirearmAction.Parry && cutting))
                    return false;
                player.Buffered=input;
                return true;
            }
            if(input.Action==FirearmAction.Parry)
            {
                if(!Stack.IsCutlass(player.Weapon.Kind)) return false;
                // The existing replicated weapon timer is unused by a cutlass.
                player.Weapon.Take=player.NextGuard;
                player.NextGuard=(player.NextGuard+1)%CombatMotion.TakeCount;
                player.Weapon.Remaining=ParrySeconds;
                player.MeleeCooldown=ParryRecovery;
                return true;
            }
            if(input.Action==FirearmAction.Reload)
            {
                if(!Stack.IsFirearm(player.Weapon.Kind) || !player.Bag[k].Spent || player.Weapon.Remaining>0) return false;
                player.Weapon.Remaining=ReloadTime(player.Weapon.Kind);
                player.Weapon.Guarding=false;
                return true;
            }
            if(input.Action!=FirearmAction.Fire) return false;
            if(melee)
            {
                player.Weapon.Remaining=0;
                player.Weapon.Guarding=false;
                player.Weapon.Thrust=player.MeleeCooldown=cutting ? CutSeconds : ThrustSeconds;
                player.Weapon.Take=player.NextTake;
                player.NextTake=(player.NextTake+1)%CombatMotion.TakeCount;
                if(cutting)
                {
                    player.Weapon.Backhand=(player.NextStroke&1)!=0;
                    player.Weapon.SecondPair=player.NextStroke>=2;
                    player.NextStroke=(player.NextStroke+1)%4;
                }
                player.ThrustAim=input.Direction.normalized;
                player.Weapon.Stock=!cutting && Range.InsideBayonet(player.Pose.Eye,
                    player.ThrustAim,AuthorityFrame,Battery,player.Pose.Lowered);
                return true;
            }
            if(player.Bag[k].Spent || player.Weapon.Remaining>0) return false;
            player.Bag.SetSpent(k,true);
            player.Weapon.Spent=true;
            FireSmallArm(id,player,input.Direction.normalized,input.Aiming);
            return true;
        }

        static bool Parry(Sailor player,Vector3 incoming)
        {
            if(player.Health.Disabled || !Stack.IsCutlass(player.Weapon.Kind) ||
                player.Weapon.Remaining<=0 || player.Weapon.Remaining>ParrySeconds-.06f) return false;
            incoming.y=0;
            var forward=Quaternion.Euler(0,player.Pose.Yaw,0)*Vector3.forward;
            if(Vector3.Dot(forward,-incoming.normalized)<.5f) return false;
            player.Weapon.Remaining=0;
            player.MeleeCooldown=.1f;
            return true;
        }

        void ResolveMelee(ulong id,Sailor player,Vector3 dir)
        {
            var origin=player.Pose.Eye;
            bool stock=player.Weapon.Stock;
            var hit=Range.FirearmHit(origin,dir,AuthorityFrame,Battery,player.Weapon.Kind,true,
                player.Weapon.Backhand,player.Weapon.SecondPair,stock,player.Pose.Lowered);
            if(stock && hit.Surface==PistolSurface.Character) player.Kick=new Backstep(dir);
            ReportShot(new Discharge { Shooter=id, Melee=true, Kind=player.Weapon.Kind, Origin=origin, Direction=dir,
                Point=hit.Point, Normal=hit.Normal, Surface=hit.Surface, Stock=stock });
        }

        // Optional trailer on the existing reliable impact. Protocol 52 readers
        // can still consume the unchanged discharge and ignore cosmetic data.
        void ReportShot(Discharge shot,ImpactAnchor mark=default)
        {
            if(solo) ShowShot(shot,mark);
            else
            {
                int bytes=FastBufferWriter.GetWriteSize<Discharge>();
                if(mark.Present) bytes+=FastBufferWriter.GetWriteSize<ImpactAnchor>();
                using var w=new FastBufferWriter(bytes,Allocator.Temp);
                w.WriteValueSafe(shot);
                if(mark.Present) w.WriteValueSafe(mark);
                ToCrew(FirearmReport,w,NetworkDelivery.ReliableSequenced);
            }
        }

        void ReceiveDischarge(ulong sender,FastBufferReader reader)
        {
            if(sender!=NetworkManager.ServerClientId || solo || !Playing ||
               !reader.TryBeginRead(FastBufferWriter.GetWriteSize<Discharge>())) return;
            reader.ReadValueSafe(out Discharge shot);
            ImpactAnchor mark=default;
            if(shot.Impact && reader.TryBeginRead(FastBufferWriter.GetWriteSize<ImpactAnchor>()))
                reader.ReadValueSafe(out mark);
            ShowShot(shot,mark);
        }

        void StepFirearm(ulong id,Sailor player,float dt)
        {
            player.MeleeCooldown=player.MeleeCooldown<=dt+.0001f ? 0 : player.MeleeCooldown-dt;
            if(player.Key<0 || player.Weapon.Kind==Item.Empty) { player.Buffered=null; return; }
            ref var state=ref player.Weapon;
            state.Pitch=player.Input.Pitch;
            state.Guarding=false;
            if(id==sailing.Ship.Pilot || Battery.Held(id)>=0 || player.Health.Disabled || WorkingCaptain(id) ||
                cargo.Load(id)!=null || player.Aid.Target!=0)
            {
                player.Buffered=null;
                state.Stock=false;
                state.Remaining=state.Thrust=0;
                return;
            }
            if(state.Thrust>0)
            {
                float contact=Stack.IsCutlass(state.Kind) ? CutSeconds-CutContact : ThrustSeconds-ContactDelay;
                float previous=state.Thrust;
                state.Thrust=player.MeleeCooldown;
                if(previous>contact && state.Thrust<=contact)
                    ResolveMelee(id,player,player.ThrustAim);
                if(state.Thrust==0) state.Stock=false;
            }
            if(player.Buffered is FirearmInput pending && player.MeleeCooldown==0)
            {
                player.Buffered=null;
                if(ApplyFirearm(id,pending)) return;
            }
            if(state.Remaining>0)
            {
                state.Remaining=state.Remaining<=dt+.0001f ? 0 : state.Remaining-dt;
                if(state.Remaining==0 && !Stack.IsCutlass(state.Kind))
                {
                    player.Bag.SetSpent(player.Key,false);
                    state.Spent=false;
                }
            }
            // Parry is a single press. Holding after the timed window gives
            // ordinary protection without restarting either clock.
            state.Guarding=(player.Input.Buttons&GuardButton)!=0 && Time.time-player.LastInput<=.25f &&
                state.Thrust==0 && CanGuard(state.Kind,state.Spent) &&
                (state.Remaining==0 || Stack.IsCutlass(state.Kind) && state.Remaining<=ParrySeconds-.06f);
        }

        void FirearmControls(Keyboard keys,Mouse mouse)
        {
            if(!WeaponDrawn || waitingMove || Shipyard.IsOpen || keys.eKey.isPressed || keys.qKey.isPressed) return;
            if(mouse.rightButton.isPressed && CanGuard(InHand,Bag[Equipped].Spent)) command.Buttons|=GuardButton;
            if(Stack.IsCutlass(InHand) && mouse.rightButton.wasPressedThisFrame) RequestFirearm(FirearmAction.Parry);
            else if(Stack.IsFirearm(InHand) && keys.rKey.wasPressedThisFrame) RequestFirearm(FirearmAction.Reload);
            else if(mouse.leftButton.wasPressedThisFrame) RequestFirearm(FirearmAction.Fire);
        }

        void ShowShot(Discharge shot,ImpactAnchor mark)
        {
            if(shot.Impact && shot.Shooter==0)
            {
                if(view) deckMix?.Bullet(shot.Surface,shot.Point);
                return;
            }
            if(view && shot.Impact && mark.Present)
                GetComponent<GunView>().MarkImpact(mark,shot.Surface,Stack.IsMusket(shot.Kind));
            if(!crew.TryGetValue(shot.Shooter,out var player)) return;
            if(!shot.Melee && !shot.Impact)
            {
                player.Shots++;
                player.LastHit=PistolSurface.Air;
                if(!view) return;
                // A reliable launch can precede the next crew snapshot.
                if(shot.Shooter!=LocalId && player.Weapon.Kind!=shot.Kind)
                    player.Weapon=new FirearmState{ Kind=shot.Kind, Spent=true };
                DrawFirearm(shot.Shooter,player);
                player.Display?.Fire(shot.Kind,shot.Origin,shot.Direction,PistolSurface.Air,default,default,Sea);
                return;
            }
            if(shot.Melee) player.Thrusts++;
            player.LastHit=shot.Surface;
            if(!view) return;
            var travel=Vector3.zero;
            if(shot.Melee && shot.Surface==PistolSurface.Blade)
            {
                var returning=shot.Shooter!=LocalId && player.Weapon.Backhand && Stack.IsCutlass(shot.Kind);
                shot.Point=MeetGuard(shot.Point,out travel,out _,returning ? player.Display : null);
            }
            if(shot.Melee && shot.Surface is PistolSurface.Character or PistolSurface.Blade or PistolSurface.Metal)
            {
                player.Impact=new MeleeImpact(shot.Surface!=PistolSurface.Character,player.Weapon.Backhand ? 1 : -1);
                player.Contact=new BladeContact(shot.Point,shot.Surface!=PistolSurface.Character,Melee.Hitstop,travel:travel);
            }
            deckMix?.Contact(player,shot);
            if((!shot.Melee || Stack.IsCutlass(shot.Kind)) && shot.Surface==PistolSurface.Character && shot.Shooter==LocalId)
                GetComponent<GunView>().ConfirmHit();
            if(shot.Surface==PistolSurface.Water)
            {
                shot.Point=Sea.ToWorld(shot.Point);
                view.Splash(shot.Point,shot.Melee ? .12f : .24f);
            }
            if(shot.Impact)
            {
                player.Display?.BulletImpact(shot.Surface,shot.Point,shot.Normal);
                return;
            }
            DrawFirearm(shot.Shooter,player);
            if(shot.Surface==PistolSurface.Blade)
            {
                if(Melee.Sparks) steel.Clash(shot.Point,false,eyes.transform.rotation);
            }
            else if(!shot.Stock && (Melee.Blood || shot.Surface!=PistolSurface.Character))
                player.Display?.Strike(shot.Surface,shot.Point,shot.Normal);
        }

        bool HandsBusy(ulong id,Sailor player) =>
            Hull.Lost || player.Health.Disabled && !player.Health.Staggered || WorkingCaptain(id) ||
            sailing.Ship.Pilot==id || Battery.Held(id)>=0 || player.Aid.Target!=0 || cargo.Load(id)!=null;

        void DrawFirearm(ulong id,Sailor player)
        {
            bool local=id==LocalId;
            // Escape captures after LateUpdate. Keep the last visible grip,
            // including a half-raised gun or either hand partway through a reload.
            if(local && paused && !Resuming)
            {
                player.Display?.StopHandlingSound();
                return;
            }
            var state=player.Weapon;
            if(local)
            {
                FollowFootfalls(player);
                if(state.Kind!=InHand) { state.Remaining=state.Thrust=0; state.Guarding=false; }
                state.Kind=WeaponDrawn ? InHand : Item.Empty;
                if(WeaponDrawn) state.Spent=Bag[Equipped].Spent;
            }
            bool unavailable=HandsBusy(id,player) ||
                local && (InventoryOpen || StationLocked && !player.Health.Staggered || Shipyard.IsOpen ||
                    UsingWorkHands);
            bool rest=local && !unavailable && handParcel==0 && !LoweringRum && InHand==Item.Empty && Bag!=null &&
                Stack.IsMusket(Bag[Inventory.Rifle].Kind) && !player.Health.Disabled &&
                (command.Buttons&(HullDamage.Repair|HullDamage.Bail|ReviveButton))==0;
            if(rest)
                state=new FirearmState { Kind=Bag[Inventory.Rifle].Kind,Spent=Bag[Inventory.Rifle].Spent };
            if(unavailable) state.Kind=Item.Empty;
            if(state.Kind==Item.RumBottle) state.Kind=Item.Empty;
            if(state.Kind!=Item.Empty && player.Display==null)
            {
                if(!local && !player.Model) return;
                player.Display=new FirearmView(eyes,local ? null : player.Figure,transform,WardrobeItems.PlayerFace(id));
            }
            if(player.Display==null) return;
            player.Display.Impact=Melee.Hitstop ? player.Impact : default;
            player.Display.Contact=player.Contact;
            if(local) player.Display.GuardAhead=FacingGuard(state);
            player.Display.Take=state.Take;
            if(local) player.Display.CaptainFrame(handMotion,Melee.Reactions ? LocalFlinch(player) : default,
                !unavailable && InHand==Item.Empty && !UsingSpyglass && !player.Health.Disabled,Equipped,Bag?.Attire ?? 0);
            player.Display.Draw(state.Kind,state.Spent,state.Remaining,state.Thrust,state.Pitch,Sea,
                local && SightingFirearm && !player.Health.Disabled,state.Backhand,state.SecondPair,state.Guarding,state.Stock,
                rest);
        }
    }
}
