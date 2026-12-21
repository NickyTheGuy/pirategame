using System.Collections.Generic;
using Unity.Collections;
using PirateGame.Gunnery;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PirateGame
{
    public sealed class DeckSession : MonoBehaviour
    {
        const string InputMessage = "deck.input";
        const string StateMessage = "deck.crew";
        const string GunMessage = "deck.cannon";
        const float EyeHeight = 1.65f;

        struct Command
        {
            public Vector2 Move;
            public float Yaw;
            public byte Buttons;
        }

        struct Pose
        {
            public Vector3 Feet;
            public float Yaw;
        }

        class Sailor
        {
            public Pose Pose;
            public Command Input;
            public float LastInput;
            public DeckLayout.Motion Motion;
            public Transform Model;
        }

        readonly Dictionary<ulong, Sailor> crew = new();
        NetworkManager network;
        Camera eyes;
        DeckView view;
        Command command;
        float pitch = 9;
        float nextSend;
        bool walkTest;
        JackalWalkTest route;
        float joinedAt;
        bool sawJump, sawWalk;
        bool solo;
        public bool Playing { get; private set; }
        public bool InMenu { get; set; }
        bool atStation;
        public GunBattery Battery { get; private set; } = new();
        public int LocalGun => Playing ? Battery.Held(LocalId) : -1;
        public int NearbyGun => Playing && !atStation && crew.TryGetValue(LocalId, out var me)
            && !me.Motion.Climbing ? Battery.Nearest(me.Pose.Feet) : -1;
        public bool StationLocked => atStation || LocalGun >= 0;
        public bool IsSolo => solo;

        public Shipwright.ShipwrightPreview Shipyard { get; private set; }

        public bool TryRefit(Shipwright.Refit plan)
        {
            if (!Playing || !solo || LocalGun>=0 || !crew.TryGetValue(LocalId,out var sailor)) return false;
            var p=sailor.Pose.Feet;
            if (sailor.Motion.Climbing || !DeckLayout.StationClear(p.x,p.z,p.y<0,plan.EmptyMask)) return false;
            Battery.Fit(plan);
            if(view) view.Fit(plan);
            return true;
        }

        public void SetStationLock(bool locked)
        {
            atStation = locked;
            command.Move = Vector2.zero;
            command.Buttons = 0;
            nextSend = 0;
        }

        ulong LocalId => solo ? 1UL : network.LocalClientId;

        public void Begin(NetworkManager manager)
        {
            network = manager;
            network.OnConnectionEvent += Connection;
            if (network.IsServer) return;
            walkTest = System.Array.Exists(System.Environment.GetCommandLineArgs(), a => a == "-walkTest");
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            eyes = Camera.main;
            view = gameObject.AddComponent<DeckView>();
            view.Create(eyes);
            gameObject.AddComponent<GunView>().Initialize(this, view, eyes);
            Shipyard=gameObject.AddComponent<Shipwright.ShipwrightPreview>();
            Shipyard.Initialize(this);
            Leave();
        }

        public void RegisterMessages()
        {
            if (network.IsServer)
            {
                network.CustomMessagingManager.RegisterNamedMessageHandler(InputMessage, ReceiveInput);
                network.CustomMessagingManager.RegisterNamedMessageHandler(GunMessage, ReceiveGun);
            }
            else
                network.CustomMessagingManager.RegisterNamedMessageHandler(StateMessage, ReceiveCrew);
        }

        public void Leave()
        {
            Playing = solo = InMenu = atStation = false;
            Battery = new GunBattery();
            if (Shipyard) Shipyard.ResetVoyage();
            if (view) view.Fit(new Shipwright.Refit());
            foreach (var sailor in crew.Values)
                if (sailor.Model) Destroy(sailor.Model.gameObject);
            crew.Clear();
            if (!eyes) return;
            Cursor.lockState = CursorLockMode.None;
            eyes.fieldOfView = 75;
            eyes.transform.SetPositionAndRotation(new Vector3(-1.55f, 1.85f, -5.8f), Quaternion.Euler(6, -3, 0));
        }

        public void Play(bool offline)
        {
            solo = offline;
            Playing = true;
            command = default;
            route = null;
            pitch = 9;
            joinedAt = nextSend = Time.time;
            sawJump = sawWalk = false;
            if (solo)
            {
                crew[LocalId] = new Sailor { Pose = Spawn(LocalId) };
                Debug.Log("Solo voyage started");
                if (System.Array.Exists(System.Environment.GetCommandLineArgs(), a => a == "-jackalTest"))
                    route = new JackalWalkTest();
            }
            if (solo && view && System.Array.Exists(System.Environment.GetCommandLineArgs(), a => a == "-refitTest"))
                StartCoroutine(Shipwright.RefitPlaytest.Run(this,view));
            if (System.Array.Exists(System.Environment.GetCommandLineArgs(), a => a == "-cannonTest"))
                StartCoroutine(CannonPlaytest.Run(this, view));
            if (eyes)
            {
                eyes.transform.SetPositionAndRotation(Spawn(LocalId).Feet + Vector3.up * EyeHeight,
                    Quaternion.Euler(pitch, 0, 0));
                Cursor.lockState = CursorLockMode.Locked;
            }
        }

        static Pose Spawn(ulong id) => new Pose { Feet = DeckLayout.Spawn(id) };

        public string LadderHint
        {
            get
            {
                if (!Playing || InMenu || StationLocked || !crew.TryGetValue(LocalId, out var player)) return null;
                var feet = player.Pose.Feet;
                if (!DeckLayout.NearLadder(feet)) return null;
                return feet.y < 0 ? "[F]  Climb to deck" : "[F]  Climb below";
            }
        }

        void Connection(NetworkManager sender, ConnectionEventData e)
        {
            if (solo) return;
            if (sender.IsServer && e.EventType == ConnectionEvent.ClientConnected)
                crew[e.ClientId] = new Sailor { Pose = Spawn(e.ClientId) };
            if (e.EventType == ConnectionEvent.PeerDisconnected ||
                e.EventType == ConnectionEvent.ClientDisconnected)
            {
                if (sender.IsServer) Battery.Release(e.ClientId);
                if (crew.Remove(e.ClientId, out var sailor) && sailor.Model) Destroy(sailor.Model.gameObject);
            }
        }

        public void GunCommand(int index, GunBattery.Action kind, float traverse = 0, float elevation = 0)
        {
            if (!Playing || InMenu || atStation || index < 0 || index >= GunBattery.Count) return;
            var request = new GunBattery.Request
            {
                Index = index, Kind = kind, Turn = Battery.Guns[index].Turn,
                Traverse = traverse, Elevation = elevation
            };
            if (solo) ApplyGun(LocalId, request);
            else if (network.IsConnectedClient)
            {
                using var packet = new FastBufferWriter(32, Allocator.Temp);
                packet.WriteValueSafe(request);
                network.CustomMessagingManager.SendNamedMessage(GunMessage, NetworkManager.ServerClientId,
                    packet, NetworkDelivery.ReliableSequenced);
            }
        }

        void ReceiveGun(ulong id, FastBufferReader reader)
        {
            if (!reader.TryBeginRead(FastBufferWriter.GetWriteSize<GunBattery.Request>())) return;
            reader.ReadValueSafe(out GunBattery.Request request);
            ApplyGun(id, request);
        }

        void ApplyGun(ulong id, GunBattery.Request request)
        {
            if (!crew.TryGetValue(id, out var sailor) || sailor.Motion.Climbing) return;
            if (!Battery.Apply(id, sailor.Pose.Feet, request)) return;
            if (request.Kind == GunBattery.Action.Take || request.Kind == GunBattery.Action.Leave)
            {
                sailor.Input.Move = Vector2.zero;
                sailor.Input.Buttons = 0;
            }
        }

        void ReceiveInput(ulong id, FastBufferReader reader)
        {
            if (!crew.TryGetValue(id, out var sailor) || !reader.TryBeginRead(13)) return;
            reader.ReadValueSafe(out Vector2 move);
            reader.ReadValueSafe(out float yaw);
            reader.ReadValueSafe(out byte buttons);
            if (!(move.sqrMagnitude <= 1.01f && Mathf.Abs(yaw) <= 360)) return;
            sailor.Input = new Command { Move = move, Yaw = yaw, Buttons = buttons };
            sailor.LastInput = Time.time;
        }

        void FixedUpdate()
        {
            if (solo)
            {
                if (InMenu) return;
                var player = crew[LocalId];
                if (route != null)
                    route.Tick(player.Pose.Feet, ref command.Move, ref command.Buttons, ref command.Yaw, ref pitch);
                player.Input = command;
                player.LastInput = Time.time;
                command.Buttons = 0;
            }
            else if (!network.IsServer || !network.IsListening) return;
            Battery.Step(Time.fixedDeltaTime);
            if (crew.Count == 0) return;
            foreach (var entry in crew)
            {
                var sailor = entry.Value;
                int gun = Battery.Held(entry.Key);
                if (gun >= 0)
                {
                    sailor.Pose.Yaw = GunBattery.Side(gun) * 90 + Battery.Guns[gun].Traverse;
                    continue;
                }
                if (Time.time - sailor.LastInput > .25f)
                {
                    sailor.Input.Move = Vector2.zero;
                    sailor.Input.Buttons = 0;
                }
                var input = sailor.Input;
                ref var pose = ref sailor.Pose;
                pose.Yaw = input.Yaw;
                var direction = Quaternion.Euler(0, input.Yaw, 0) * new Vector3(input.Move.x, 0, input.Move.y);
                sailor.Motion.Step(ref pose.Feet, direction, input.Buttons, Time.fixedDeltaTime, Battery.EmptyMask);
            }
            if (solo || Time.fixedTime < nextSend) return;
            nextSend = Time.fixedTime + .039f;
            using var packet = new FastBufferWriter(4 + crew.Count * 24 + GunBattery.Count * FastBufferWriter.GetWriteSize<GunBattery.State>(), Allocator.Temp);
            packet.WriteValueSafe(crew.Count);
            foreach (var pair in crew)
            {
                packet.WriteValueSafe(pair.Key);
                packet.WriteValueSafe(pair.Value.Pose.Feet);
                packet.WriteValueSafe(pair.Value.Pose.Yaw);
            }
            foreach (var gun in Battery.Guns) packet.WriteValueSafe(gun);
            network.CustomMessagingManager.SendNamedMessageToAll(StateMessage, packet, NetworkDelivery.UnreliableSequenced);
        }

        void ReceiveCrew(ulong sender, FastBufferReader reader)
        {
            if (!Playing || solo || sender != NetworkManager.ServerClientId) return;
            reader.ReadValueSafe(out int count);
            for (int i = 0; i < count; ++i)
            {
                reader.ReadValueSafe(out ulong id);
                reader.ReadValueSafe(out Vector3 feet);
                reader.ReadValueSafe(out float yaw);
                if (!crew.TryGetValue(id, out var sailor))
                {
                    crew[id] = sailor = new Sailor();
                    if (view && id != network.LocalClientId) sailor.Model = view.MakeSailor(id, feet);
                    if (eyes && id == network.LocalClientId) eyes.transform.position = feet + Vector3.up * EyeHeight;
                }
                sailor.Pose = new Pose { Feet = feet, Yaw = yaw };
            }
            for (int i = 0; i < GunBattery.Count; i++)
                reader.ReadValueSafe(out Battery.Guns[i]);
        }

        void Update()
        {
            if (!Playing) return;
            command.Move = Vector2.zero;
            if (InMenu || StationLocked) command.Buttons = 0;
            else if (walkTest)
            {
                if (crew.TryGetValue(LocalId, out var player))
                {
                    var feet = player.Pose.Feet;
                    sawJump |= feet.y > .3f;
                    if (!sawWalk && sawJump && feet.y == 0 && feet.z > -3)
                    {
                        sawWalk = true;
                        Debug.Log("Deck walk and jump confirmed");
                    }
                }
                float t = Time.time - joinedAt;
                if (t < 1.5f) command.Move = Vector2.up;
                if (t > .3f && t < .55f) command.Buttons = DeckLayout.Jump;
            }
            else if (route == null && eyes) ReadControls();

            if (!solo && network.IsConnectedClient && Time.time >= nextSend)
            {
                nextSend = Time.time + .025f;
                using var packet = new FastBufferWriter(13, Allocator.Temp);
                packet.WriteValueSafe(command.Move);
                packet.WriteValueSafe(command.Yaw);
                packet.WriteValueSafe(command.Buttons);
                network.CustomMessagingManager.SendNamedMessage(InputMessage, NetworkManager.ServerClientId,
                    packet, NetworkDelivery.UnreliableSequenced);
                command.Buttons = 0;
            }
            if (!eyes) return;
            float blend = 1 - Mathf.Exp(-24 * Time.deltaTime);
            foreach (var pair in crew)
            {
                var pose = pair.Value.Pose;
                if (pair.Key == LocalId)
                {
                    if (StationLocked) continue;
                    eyes.transform.position = Vector3.Lerp(eyes.transform.position, pose.Feet + Vector3.up * EyeHeight, blend);
                    eyes.transform.rotation = Quaternion.Euler(pitch, command.Yaw, 0);
                }
                else if (pair.Value.Model)
                {
                    var model = pair.Value.Model;
                    model.position = Vector3.Lerp(model.position, pose.Feet, blend);
                    model.rotation = Quaternion.Euler(0, pose.Yaw, 0);
                }
            }
        }

        void LateUpdate()
        {
            if (route != null && view && route.Capture != null)
            {
                view.Capture(route.Capture);
                route.Capture = null;
            }
        }

        void ReadControls()
        {
            var keys = Keyboard.current;
            var mouse = Mouse.current;
            if (keys == null || mouse == null || !Application.isFocused) return;
            if (mouse.leftButton.wasPressedThisFrame) Cursor.lockState = CursorLockMode.Locked;
            if (Cursor.lockState != CursorLockMode.Locked) return;
            var delta = mouse.delta.ReadValue() * .11f;
            command.Yaw = Mathf.Repeat(command.Yaw + delta.x, 360);
            pitch = Mathf.Clamp(pitch - delta.y, -85, 85);
            command.Move = new Vector2(keys.dKey.ReadValue() - keys.aKey.ReadValue(),
                keys.wKey.ReadValue() - keys.sKey.ReadValue()).normalized;
            if (keys.spaceKey.wasPressedThisFrame) command.Buttons |= DeckLayout.Jump;
            if (keys.fKey.wasPressedThisFrame) command.Buttons |= DeckLayout.Ladder;
        }

        void OnDisable()
        {
            if (eyes) Cursor.lockState = CursorLockMode.None;
        }
    }
}
