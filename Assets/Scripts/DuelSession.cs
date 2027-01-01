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
        // Isolate the drill at session creation. Never register voyage action handlers here.
        internal static readonly bool DuelLaunch=HasFlag("-duelDrill") || HasFlag("-duelTest");
        internal bool DuelMode => sessionScene == DeveloperScene.Duel;
        static readonly bool TestingDuel=HasFlag("-duelTest");
        const string DuelOrder="duel.order", DuelState="duel.state", DuelHit="duel.result";
        const float CueDelayThresholdMs=75;
        Duel duel=DuelLaunch ? new Duel() : null;
        PirateModel regular;
        int duelSequence, lastResult;
        float nextOrder;
        bool waitForRelease;
        Duel.Input previousInput;
        Duel.Contact firstContact, lastContact;
        bool AtSword => duel.State.Captain==LocalId;

        void RegisterDuel()
        {
            var messages=network.CustomMessagingManager;
            if(network.IsServer) messages.RegisterNamedMessageHandler(DuelOrder,ReceiveDuelInput);
            else
            {
                messages.RegisterNamedMessageHandler(DuelState,ReceiveDuel);
                messages.RegisterNamedMessageHandler(DuelHit,ReceiveResult);
            }
        }

        void BeginDuel()
        {
            duel ??= new Duel();
            freeTestCursor=TestingDuel;
            RefreshCursor();
            // A single local tuning variable for the timing comparison. Keep peers on the shared revision.
            if(solo && !TestingDuel)
            {
                var args=System.Environment.GetCommandLineArgs();
                int option=System.Array.IndexOf(args,"-duelParryMs");
                if(option>=0 && option+1<args.Length && int.TryParse(args[option+1],out int ms))
                    duel.ParrySeconds=Mathf.Clamp(ms,100,300)*.001f;
            }
            if(solo) ResetDuel(LocalId);
            if(TestingDuel) StartCoroutine(HasFlag("-duelReconnect") ? DuelReconnect() : DuelTrial());
        }

        void EndDuel()
        {
            if(regular!=null) Destroy(regular.Root.gameObject);
            regular=null;
            duel.State=default;
            duel.Report=null;
            previousInput=default;
            firstContact=lastContact=default;
            duelSequence=lastResult=0;
        }

        void ResetDuel(ulong id)
        {
            duel.Reset(id);
            duel.EmptyGuns=Battery.EmptyMask;
            duel.Report=ReportDuel;
            foreach(var pair in crew)
            {
                pair.Value.Health=default;
                pair.Value.Impact=default;
                pair.Value.Steps=default;
                pair.Value.Pose=pair.Key==id ? new Pose { Feet=duel.State.Player.Feet } : Observer();
            }
            if(solo) ResetDuelView();
            else SendDuel(NetworkDelivery.ReliableSequenced);
            Debug.Log($"PG-Test Duel round {duel.State.Round} captain {id} revision {Duel.Revision}, state {FastBufferWriter.GetWriteSize<Duel.Snapshot>()} bytes");
        }

        static Pose Observer() => new() { Feet=new Vector3(1.40f,0,-6.58f), Yaw=322 };
        void ResetDuelView()
        {
            lastResult=0;
            firstContact=lastContact=default;
            waitForRelease=true;
            previousInput=default;
            nextOrder=0;
            command.Yaw=AtSword ? 0 : Observer().Yaw;
            pitch=AtSword ? 12 : 9;
            if(steel) steel.ClearMelee();
            if(regular!=null) Destroy(regular.Root.gameObject);
            regular=null;
            foreach(var p in crew.Values)
            {
                p.Impact=default;
                p.Display?.Dispose();
                p.Display=null;
                p.Steps=default;
            }
            if(TestingDuel) Debug.Log($"PG-Test Duel view {LocalId} round {duel.State.Round} captain {duel.State.Captain}");
        }

        void ApplyOrder(ulong id,Duel.Input input)
        {
            if(id!=duel.State.Captain || !crew.ContainsKey(id) || input.Round!=duel.State.Round ||
                input.Sequence<=duel.State.Ack || !(input.Walk.sqrMagnitude<=1.01f) ||
                !(Mathf.Abs(input.Pitch)<=85) || !(Mathf.Abs(input.Yaw)<=360) ||
                input.Edge>Duel.Press.Step) return;
            if(input.Reset)
            {
                ulong next=id;
                foreach(var other in crew.Keys)
                    if(other!=id) { next=other; break; }
                ResetDuel(next);
                return;
            }
            if(TestingDuel && input.Edge==Duel.Press.Defend)
                Debug.Log($"PG-Test guard received {input.Round} sequence {input.Sequence} tick {duel.State.Tick} time {duel.State.Time:F3} cue {duel.CueLead:F3}");
            duel.Submit(input);
        }

        void ReceiveDuelInput(ulong sender,FastBufferReader data)
        {
            if(!network.IsServer || !data.TryBeginRead(FastBufferWriter.GetWriteSize<Duel.Input>())) return;
            data.ReadValue(out Duel.Input key);
            ApplyOrder(sender,key);
        }

        void OrderDuel(Duel.Input key)
        {
            if(!AtSword || duel.State.Round==0) return;
            key.Round=duel.State.Round;
            key.NoBuffer=!Melee.Buffer;
            key.Sequence=++duelSequence;
            bool changed=key.Edge!=Duel.Press.None || key.Reset || key.Start || key.Clear!=previousInput.Clear ||
                key.Attack!=previousInput.Attack || key.Guard!=previousInput.Guard;
            if(!solo && !changed && Time.unscaledTime<nextOrder) return;
            previousInput=key;
            nextOrder=Time.unscaledTime+.025f;
            if(TestingDuel && key.Edge==Duel.Press.Defend)
                Debug.Log($"PG-Test guard pressed {key.Round} sequence {key.Sequence} tick {duel.State.Tick} time {duel.State.Time:F3}");
            if(solo) { ApplyOrder(LocalId,key); return; }
            using var data=new FastBufferWriter(FastBufferWriter.GetWriteSize<Duel.Input>(),Allocator.Temp);
            data.WriteValueSafe(key);
            network.CustomMessagingManager.SendNamedMessage(DuelOrder,NetworkManager.ServerClientId,data,
                NetworkDelivery.ReliableSequenced);
        }

        void FixedDuel()
        {
            if(crew.Count==0 || (!solo && (!network.IsServer || !network.IsListening))) return;
            if(solo && InMenu) return;
            float dt=Time.fixedDeltaTime;
            sailing.Step(dt,0);
            duel.Knockback=Melee.Knockback;
            // Use only the captain's server-measured trip time. Allow for the outbound
            // wind-up cue and returning command, never rewind an active blade.
            if(!solo && duel.State.Regular.Phase==Duel.Action.Ready)
            {
                var rtt=network.NetworkConfig.NetworkTransport.GetCurrentRtt(duel.State.Captain);
                duel.CueLead=Mathf.Clamp((rtt-CueDelayThresholdMs)*.001f,0,Duel.MaxCueLead);
            }
            duel.Tick(dt);
            SyncDuelCrew();
            if(!solo && Time.fixedTime>=nextSend)
            {
                nextSend=Time.fixedTime+.039f;
                SendDuel(NetworkDelivery.UnreliableSequenced);
            }
        }

        void SyncDuelCrew()
        {
            var state=duel.State;
            if(!crew.TryGetValue(state.Captain,out var captain))
                captain=crew[state.Captain]=new Sailor();
            if(view && !AtSword && !captain.Model) captain.Figure=view.MakeSailor(state.Captain,state.Player.Feet);
            captain.Pose=new Pose { Feet=state.Player.Feet, Yaw=state.Player.Yaw,
                Lowered=state.Player.Lowered+state.Player.LeanDrop };
            captain.Health=state.Player.Health;
            if(!solo && !network.IsServer && !AtSword)
            {
                if(!crew.TryGetValue(LocalId,out var observer)) observer=crew[LocalId]=new Sailor();
                observer.Pose=Observer();
                observer.Health=default;
            }
        }

        void SendDuel(NetworkDelivery delivery)
        {
            duel.State.Viewers=crew.Count;
            using var data=new FastBufferWriter(1200,Allocator.Temp);
            data.WriteValueSafe(duel.State);
            data.WriteValueSafe(sailing.Ship);
            network.CustomMessagingManager.SendNamedMessageToAll(DuelState,data,delivery);
        }

        void ReceiveDuel(ulong sender,FastBufferReader data)
        {
            if(!Playing || solo || sender!=NetworkManager.ServerClientId) return;
            data.ReadValueSafe(out Duel.Snapshot next);
            var last=duel.State;
            if(next.Round<last.Round || (next.Round==last.Round && next.Tick<=last.Tick)) return;
            data.ReadValueSafe(out sailing.Ship);
            duel.State=next;
            if(last.Round!=next.Round)
            {
                if(last.Captain!=next.Captain && last.Captain!=LocalId && crew.Remove(last.Captain,out var old))
                {
                    old.Display?.Dispose();
                    if(old.Model) Destroy(old.Model.gameObject);
                }
                ResetDuelView();
            }
            SyncDuelCrew();
        }

        void ReportDuel(Duel.Contact result)
        {
            if(TestingDuel)
                Debug.Log($"PG-Test Duel {result.Round}/{result.Serial} tick {result.Tick} {duel.State.Time:F2}s " +
                    $"{(result.British ? "bayonet" : "cutlass")} {result.Outcome} {result.Part} {result.Point:F2} " +
                    $"damage {result.Damage} HP {duel.State.Player.Health.HP}/{duel.State.Regular.Health.HP} stamina {duel.State.Player.Energy:F1}");
            if(solo) { PresentDuel(result); return; }
            using var data=new FastBufferWriter(80,Allocator.Temp);
            data.WriteValueSafe(result);
            network.CustomMessagingManager.SendNamedMessageToAll(DuelHit,data,NetworkDelivery.ReliableSequenced);
        }

        void ReceiveResult(ulong sender,FastBufferReader data)
        {
            if(!Playing || solo || sender!=NetworkManager.ServerClientId) return;
            data.ReadValueSafe(out Duel.Contact result);
            PresentDuel(result);
        }

        void PresentDuel(Duel.Contact result)
        {
            if(result.Round!=duel.State.Round || result.Serial<=lastResult) return;
            lastResult=result.Serial;
            if(TestingDuel)
                Debug.Log($"PG-Test Duel seen {result.Round}/{result.Serial} {result.Outcome} by {LocalId}");
            if(result.Serial==1) firstContact=result;
            lastContact=result;
            if(!view) return;
            var cue=result.Outcome switch {
                Duel.Result.Miss => result.British ? CombatCue.MissedThrust : CombatCue.MissedCut,
                Duel.Result.Parried => CombatCue.Parry,
                Duel.Result.Block or Duel.Result.Clash => CombatCue.BlockedThrust,
                Duel.Result.Butt => CombatCue.Stock,
                Duel.Result.Wood => CombatCue.Wood,
                _ => result.British ? CombatCue.Stab : CombatCue.Cut };
            deckMix.Combat(cue,result.Point);
            bool metal=cue is CombatCue.BlockedThrust or CombatCue.Parry;
            if(metal && Melee.Sparks) steel.Clash(result.Point,cue==CombatCue.Parry,eyes.transform.rotation);
            if(result.Outcome!=Duel.Result.Miss && crew.TryGetValue(duel.State.Captain,out var player))
                player.Impact=new MeleeImpact(metal,result.British ? -1 : 1,cue==CombatCue.Parry);
        }

        void UpdateDuel()
        {
            if(duel.State.Round==0) return;
            if(!TestingDuel && eyes) ReadDuel();
            if(!eyes || !crew.TryGetValue(LocalId,out var me)) return;
            HelmView();
            float height=Mathf.SmoothStep(EyeHeight-me.Pose.Lowered,.42f,(me.Health.FallenFor-.13f)/.76f);
            var kick=Melee.Camera && !InMenu ? me.Impact.Kick(LocalFlinch(me)) : Quaternion.identity;
            var level=Quaternion.Inverse(Sea.Rotation)*Quaternion.Euler(0,display.Heading,0);
            eyes.transform.SetPositionAndRotation(me.Pose.Feet+Vector3.up*height,
                Quaternion.Slerp(Quaternion.identity,level,.42f)*Quaternion.Euler(pitch,command.Yaw,0)*kick);
        }

        void ReadDuel()
        {
            var mouse=Mouse.current;
            var keys=Keyboard.current;
            if(UsingDeveloperPanel || InMenu || !Application.isFocused || mouse==null || keys==null || Cursor.lockState!=CursorLockMode.Locked)
            {
                waitForRelease=true;
                OrderDuel(new Duel.Input { Clear=true });
                if(!InMenu && mouse!=null && mouse.leftButton.wasPressedThisFrame) RefreshCursor();
                return;
            }
            var delta=Options.Mouse(mouse.delta.ReadValue())*.11f;
            command.Yaw=Mathf.Repeat(command.Yaw+delta.x,360);
            pitch=Mathf.Clamp(pitch-delta.y,-85,85);
            if(!AtSword) return;
            bool attack=mouse.leftButton.isPressed, guard=mouse.rightButton.isPressed;
            if(waitForRelease && (attack || guard || keys.leftAltKey.isPressed)) return;
            waitForRelease=false;
            var edge=keys.leftAltKey.wasPressedThisFrame ? Duel.Press.Step :
                mouse.rightButton.wasPressedThisFrame ? Duel.Press.Defend :
                mouse.leftButton.wasPressedThisFrame ? Duel.Press.Attack : Duel.Press.None;
            OrderDuel(new Duel.Input {
                Walk=new Vector2(keys.dKey.ReadValue()-keys.aKey.ReadValue(),keys.wKey.ReadValue()-keys.sKey.ReadValue()).normalized,
                Attack=attack, Guard=guard, Edge=edge, Yaw=command.Yaw, Pitch=pitch,
                Sprint=keys.shiftKey.isPressed, Duck=keys.leftCtrlKey.isPressed,
                Start=keys.fKey.wasPressedThisFrame, Reset=keys.rKey.wasPressedThisFrame });
        }

        internal void DuelHud()
        {
            if(!DuelMode || !Playing || !view || InMenu || duel.State.Round==0) return;
            var state=duel.State;
            var f=state.Player;
            float scale=Mathf.Clamp(Screen.height/900f,.85f,1.6f);
            var old=GUI.matrix;
            GUI.matrix=Matrix4x4.Scale(new Vector3(scale,scale,1));
            float width=Screen.width/scale, height=Screen.height/scale;
            if(AtSword && f.Counter>0 && !state.Over)
            {
                bool outside=Vector3.Distance(f.Feet,state.Regular.Feet)>1.50f;
                GUI.Box(new Rect(width*.5f-92,height-112,184,26),outside ? "Move in to counter" : "Counter");
            }
            if(!TestingDuel && AtSword && (f.Energy<99.99f || f.Posture<=40) && !state.Over)
            {
                float y=height-101;
                var tint=GUI.color;
                GUI.color=new Color(.04f,.10f,.13f,.94f);
                GUI.DrawTexture(new Rect(22,y,166,10),Texture2D.whiteTexture);
                GUI.color=f.Energy<22 ? new Color(1,.53f,.26f) : new Color(.43f,.85f,.76f);
                GUI.DrawTexture(new Rect(25,y+3,1.60f*f.Energy,4),Texture2D.whiteTexture);
                GUI.color=tint;
                if(f.Posture<=40) GUI.Box(new Rect(22,y-30,166,26),f.Posture>0 ? "Guard strained" : "Guard broken");
            }
            if(!TestingDuel && (!state.Started || state.Over))
            {
                string hint=!AtSword ? "Observing   /   Swap on reset" :
                    state.Over ? (f.Health.Dead ? "Defeated" : "Victory") + "    /    R   Reset" :
                    "F   Begin duel      ·      Esc   Controls";
                GUI.Box(new Rect(width*.5f-140,height-68,280,30),hint);
            }
            GUI.matrix=old;
        }

        void DrawDuel()
        {
            var state=duel.State;
            if(state.Round==0 || !crew.TryGetValue(state.Captain,out var captain)) return;
            var a=state.Player;
            var b=state.Regular;
            var reactionA=Melee.Reactions ? CombatMotion.DuelFlinch(a,b) : default;
            var reactionB=Melee.Reactions ? CombatMotion.DuelFlinch(b,a) : default;
            if(captain.Model)
                captain.Figure.Show(a.Feet,a.Yaw,a.Health,1,reactionA,
                    a.Lowered+a.LeanDrop);
            if(a.Health.Dead)
                captain.Display?.Draw(Item.Empty,false,0,0,0,Sea,false);
            else
            {
                captain.Display??=new FirearmView(eyes,AtSword ? null : captain.Figure,transform);
                captain.Display.DuelSword(CombatMotion.DisplayBlade(a,Melee.Hitstop,reactionA),a,state.Round);
                if(Melee.Trails && !InMenu) captain.Display.TraceEdge(steel);
            }
            regular??=new PirateModel(PirateModel.British(PatrolRange.WatchRole.Gunner),transform);
            regular.ShowCuts(b.Wounds,Melee.Blood);
            if(b.Health.Dead) regular.Fall(b.Health,b.Feet,b.Yaw,null,-1);
            else
            {
                regular.Stand();
                regular.Root.SetPositionAndRotation(b.Feet,b.Facing);
                var action=b.Phase switch {
                    Duel.Action.Broken or Duel.Action.Flinch => TaskAtSea.Stunned,
                    Duel.Action.Strike when b.Technique==Duel.Move.Stock => TaskAtSea.ButtStrike,
                    Duel.Action.Strike when b.Technique==Duel.Move.Low => TaskAtSea.LowThrust,
                    Duel.Action.Strike => TaskAtSea.Thrust,
                    _ => TaskAtSea.Ready };
                regular.Pose(action,Sea.Time,Time.deltaTime,weapon:Item.Musket,actionStart:Sea.Time-b.Age,
                    meleeFlinch:reactionB);
                regular.DuelGrip(CombatMotion.DisplayBlade(b,Melee.Hitstop,reactionB));
                if(b.Live && Melee.Trails && !InMenu && b.Technique!=Duel.Move.Stock)
                    steel.Trace(regular.Musket,Item.Musket);
            }
            Reactions.Observe(regular,b.Health,true);
            Reactions.Player(ref captain.Sounds,a.Health,captain.Figure?.body,(int)state.Captain,AtSword);
            steel.DrawMelee(eyes.transform,Melee.Sparks,Melee.Trails);
        }
    }
}
