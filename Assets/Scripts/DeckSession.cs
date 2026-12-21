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

        public void Begin(NetworkManager manager)
        {
            network = manager;
            network.OnConnectionEvent += Connection;
            if (network.IsServer)
            {
                network.CustomMessagingManager.RegisterNamedMessageHandler(InputMessage, ReceiveInput);
                return;
            }
            network.CustomMessagingManager.RegisterNamedMessageHandler(StateMessage, ReceiveCrew);
            walkTest = System.Array.Exists(System.Environment.GetCommandLineArgs(), a => a == "-walkTest");
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            eyes = Camera.main;
            view = gameObject.AddComponent<DeckView>();
            view.Create(eyes);
            eyes.transform.SetPositionAndRotation(new Vector3(-1.3f, EyeHeight, -5), Quaternion.Euler(pitch, 0, 0));
        }

        void Connection(NetworkManager sender, ConnectionEventData e)
        {
            if (e.EventType == ConnectionEvent.ClientConnected)
            {
                if (sender.IsServer)
                {
                    int slot = (int)((e.ClientId - 1) % 6);
                    var spawn = new Vector3(slot % 2 == 0 ? -1.3f : 1.3f, 0, -5 + slot / 2 * 1.6f);
                    crew[e.ClientId] = new Sailor { Pose = new Pose { Feet = spawn } };
                }
                else
                {
                    joinedAt = Time.time;
                    if (eyes) Cursor.lockState = CursorLockMode.Locked;
                }
            }
            if (e.EventType == ConnectionEvent.PeerDisconnected ||
                e.EventType == ConnectionEvent.ClientDisconnected)
            {
                if (crew.Remove(e.ClientId, out var sailor) && sailor.Model) Destroy(sailor.Model.gameObject);
                if (!sender.IsServer && e.EventType == ConnectionEvent.ClientDisconnected)
                {
                    Cursor.lockState = CursorLockMode.None;
                    enabled = false;
                }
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
            if (!network.IsServer || !network.IsListening || crew.Count == 0) return;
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
            if (Time.fixedTime < nextSend) return;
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
            if (sender != NetworkManager.ServerClientId) return;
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
                if (walkTest && id == network.LocalClientId)
                {
                    sawJump |= feet.y > .3f;
                    if (!sawWalk && sawJump && feet.y == 0 && feet.z > -3)
                    {
                        sawWalk = true;
                        Debug.Log("Deck walk and jump confirmed");
                    }
                }
            }
        }

        void Update()
        {
            if (!network.IsConnectedClient || network.IsServer) return;
            command.Move = Vector2.zero;
            if (walkTest)
            {
                float t = Time.time - joinedAt;
                if (t < 1.5f) command.Move = Vector2.up;
                if (t > .3f && t < .55f) command.Jump = 1;
            }
            else if (eyes) ReadControls();

            if (Time.time >= nextSend)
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
                if (pair.Key == network.LocalClientId)
                {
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
            if (keys.escapeKey.wasPressedThisFrame) Cursor.lockState = CursorLockMode.None;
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
