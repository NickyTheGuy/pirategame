using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PirateGame
{
    public sealed class DeckSession : MonoBehaviour
    {
        const string InputMessage = "deck.input";
        const string StateMessage = "deck.crew";
        const float Speed = 4.5f;
        const float EyeHeight = 1.65f;
        const float Gravity = 20f;

        struct Command
        {
            public Vector2 Move;
            public float Yaw;
            public byte Jump;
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
            public float LastInput, VerticalSpeed;
            public bool JumpHeld;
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
        float joinedAt;
        bool sawJump, sawWalk;
        bool solo;
        public bool Playing { get; private set; }
        public bool InMenu { get; set; }
        bool atStation;

        public void SetStationLock(bool locked)
        {
            atStation = locked;
            command.Move = Vector2.zero;
            command.Jump = 0;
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
            Leave();
        }

        public void RegisterMessages()
        {
            if (network.IsServer)
                network.CustomMessagingManager.RegisterNamedMessageHandler(InputMessage, ReceiveInput);
            else
                network.CustomMessagingManager.RegisterNamedMessageHandler(StateMessage, ReceiveCrew);
        }

        public void Leave()
        {
            Playing = solo = InMenu = atStation = false;
            foreach (var sailor in crew.Values)
                if (sailor.Model) Destroy(sailor.Model.gameObject);
            crew.Clear();
            if (!eyes) return;
            Cursor.lockState = CursorLockMode.None;
            eyes.transform.SetPositionAndRotation(new Vector3(-1.55f, 1.85f, -5.8f), Quaternion.Euler(6, -3, 0));
        }

        public void Play(bool offline)
        {
            solo = offline;
            Playing = true;
            command = default;
            pitch = 9;
            joinedAt = nextSend = Time.time;
            sawJump = sawWalk = false;
            if (solo)
            {
                crew[LocalId] = new Sailor { Pose = Spawn(LocalId) };
                Debug.Log("Solo voyage started");
            }
            if (eyes)
            {
                eyes.transform.SetPositionAndRotation(Spawn(LocalId).Feet + Vector3.up * EyeHeight,
                    Quaternion.Euler(pitch, 0, 0));
                Cursor.lockState = CursorLockMode.Locked;
            }
        }

        static Pose Spawn(ulong id)
        {
            int slot = (int)((id - 1) % 6);
            var spawn = new Vector3(slot % 2 == 0 ? -1.3f : 1.3f, 0, -5 + slot / 2 * 1.6f);
            return new Pose { Feet = spawn };
        }

        void Connection(NetworkManager sender, ConnectionEventData e)
        {
            if (solo) return;
            if (sender.IsServer && e.EventType == ConnectionEvent.ClientConnected)
                crew[e.ClientId] = new Sailor { Pose = Spawn(e.ClientId) };
            if (e.EventType == ConnectionEvent.PeerDisconnected ||
                e.EventType == ConnectionEvent.ClientDisconnected)
            {
                if (crew.Remove(e.ClientId, out var sailor) && sailor.Model) Destroy(sailor.Model.gameObject);
            }
        }

        void ReceiveInput(ulong id, FastBufferReader reader)
        {
            if (!crew.TryGetValue(id, out var sailor) || !reader.TryBeginRead(13)) return;
            reader.ReadValueSafe(out Vector2 move);
            reader.ReadValueSafe(out float yaw);
            reader.ReadValueSafe(out byte jump);
            if (!(move.sqrMagnitude <= 1.01f && Mathf.Abs(yaw) <= 360)) return;
            sailor.Input = new Command { Move = move, Yaw = yaw, Jump = jump };
            sailor.LastInput = Time.time;
        }

        void FixedUpdate()
        {
            if (solo)
            {
                if (InMenu) return;
                var player = crew[LocalId];
                player.Input = command;
                player.LastInput = Time.time;
                command.Jump = 0;
            }
            else if (!network.IsServer || !network.IsListening || crew.Count == 0) return;
            foreach (var sailor in crew.Values)
            {
                if (Time.time - sailor.LastInput > .25f) sailor.Input.Move = Vector2.zero;
                var input = sailor.Input;
                ref var pose = ref sailor.Pose;
                pose.Yaw = input.Yaw;
                var direction = Quaternion.Euler(0, input.Yaw, 0) * new Vector3(input.Move.x, 0, input.Move.y);
                if (input.Jump != 0 && !sailor.JumpHeld && pose.Feet.y == 0) sailor.VerticalSpeed = 5.2f;
                sailor.JumpHeld = input.Jump != 0;
                sailor.VerticalSpeed -= Gravity * Time.fixedDeltaTime;
                pose.Feet += (direction * Speed + Vector3.up * sailor.VerticalSpeed) * Time.fixedDeltaTime;
                pose.Feet = DeckLayout.Constrain(pose.Feet);
                if (pose.Feet.y == 0) sailor.VerticalSpeed = 0;
            }
            if (solo || Time.fixedTime < nextSend) return;
            nextSend = Time.fixedTime + .039f;
            using var packet = new FastBufferWriter(4 + crew.Count * 24, Allocator.Temp);
            packet.WriteValueSafe(crew.Count);
            foreach (var pair in crew)
            {
                packet.WriteValueSafe(pair.Key);
                packet.WriteValueSafe(pair.Value.Pose.Feet);
                packet.WriteValueSafe(pair.Value.Pose.Yaw);
            }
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
        }

        void Update()
        {
            if (!Playing) return;
            command.Move = Vector2.zero;
            if (InMenu || atStation) command.Jump = 0;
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
                if (t > .3f && t < .55f) command.Jump = 1;
            }
            else if (eyes) ReadControls();

            if (!solo && network.IsConnectedClient && Time.time >= nextSend)
            {
                nextSend = Time.time + .025f;
                using var packet = new FastBufferWriter(13, Allocator.Temp);
                packet.WriteValueSafe(command.Move);
                packet.WriteValueSafe(command.Yaw);
                packet.WriteValueSafe(command.Jump);
                network.CustomMessagingManager.SendNamedMessage(InputMessage, NetworkManager.ServerClientId,
                    packet, NetworkDelivery.UnreliableSequenced);
                command.Jump = 0;
            }
            if (!eyes) return;
            float blend = 1 - Mathf.Exp(-24 * Time.deltaTime);
            foreach (var pair in crew)
            {
                var pose = pair.Value.Pose;
                if (pair.Key == LocalId)
                {
                    if (atStation) continue;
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
            if (keys.spaceKey.wasPressedThisFrame) command.Jump = 1;
        }

        void OnDisable()
        {
            if (eyes) Cursor.lockState = CursorLockMode.None;
        }
    }
}
