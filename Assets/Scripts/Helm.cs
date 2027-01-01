using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using Order = PirateGame.Sailing.Order;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        const string HelmMessage = "deck.helm";
        Sailing sailing = new();
        internal bool Piloting => Playing && sailing.Ship.Pilot != 0 && sailing.Ship.Pilot == LocalId;
        internal bool FocusedHelm => Playing && !Carrying && !CargoUsed && !BoardingActive && !StationLocked && sailing.Ship.Pilot == 0 &&
            sailing.AtWheel(LocalFeet) && (sailing.Hull?.LookingAtWheel(eyes.transform) ?? view.WheelInSight(eyes.transform));

        static readonly Vector3 HelmStance=new(0,.45f,-9.565f);
        Vector3 PilotStance => sailing.Hull?.helm ?? HelmStance;
        float orbit, elevation, heartbeat;
        int lastDirection;
        bool chase;
        Sailing.State display;
        internal Ocean.Frame Sea { get; private set; } = new(new Sailing.State());
        internal Ocean.Frame AuthorityFrame
        {
            get
            {
                var ship=sailing.Ship;
                FloatHull(ref ship);
                return new Ocean.Frame(ship);
            }
        }
        internal Sailing.State SailingSnapshot => sailing.Ship;
        void FloatHull(ref Sailing.State ship)
        {
            if(OnJackal)return;
            ship.Motion.x+=ShipWaterline;
            if(Hull.Lost || ship.Foundering>0)return;
            var frame=new Ocean.Frame(ship);
            float flooded=Mathf.Clamp01(Hull.Water/Shipwright.HullDamage.Capacity);
            ship.Motion.x+=Vessel.Support.Lift(frame.Origin+Vector3.up*(1.45f*flooded),
                frame.Rotation,frame.Time)*(1-flooded);
        }
        bool aligned;

        void OrderHelm(Order order, int direction = 0)
        {
            var request = new Sailing.Request { Turn = sailing.Ship.Turn, Order = order, Direction = direction };
            if (solo) ApplyHelm(LocalId, request);
            else if (network.IsConnectedClient)
            {
                using var packet = new FastBufferWriter(16, Allocator.Temp);
                packet.WriteValueSafe(request);
                network.CustomMessagingManager.SendNamedMessage(HelmMessage, NetworkManager.ServerClientId,
                    packet, NetworkDelivery.ReliableSequenced);
            }
        }

        void ReceiveHelm(ulong id, FastBufferReader reader)
        {
            if (!reader.TryBeginRead(FastBufferWriter.GetWriteSize<Sailing.Request>())) return;
            reader.ReadValueSafe(out Sailing.Request request);
            ApplyHelm(id, request);
        }

        void ApplyHelm(ulong id, Sailing.Request request)
        {
            if (cargo.Load(id)!=null || BoardingActive || Hull.Lost || !crew.TryGetValue(id, out var sailor) || sailor.Health.Disabled || Battery.Held(id) >= 0 ||
                (request.Order == Order.Take && OnJackal && Blocked(id,PilotStance,PilotStance)) ||
                !sailing.Apply(id, sailor.Pose.Feet, request)) return;
            if (request.Order != Order.Take && request.Order != Order.Release) return;
            if (request.Order == Order.Take)
            {
                sailor.BeforeHelm = sailor.Pose.Feet;
                sailor.Pose.Feet = PilotStance;
            }
            else if (!OnJackal || !Blocked(id,sailor.BeforeHelm,sailor.BeforeHelm)) sailor.Pose.Feet = sailor.BeforeHelm;
            Hull.Release(id);
            sailor.Input.Move = Vector2.zero;
            sailor.Input.Buttons = 0;
            sailor.Pose.Lowered = 0;
        }

        void ReadHelm()
        {
            var keys = Keyboard.current;
            var mouse = Mouse.current;
            int steer = 0;
            if (!UsingDeveloperPanel && !InMenu && Application.isFocused && keys != null && mouse != null)
            {
                if (keys.eKey.wasPressedThisFrame)
                {
                    OrderHelm(Order.Release);
                    return;
                }
                if (mouse.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked) RefreshCursor();
                if (Cursor.lockState == CursorLockMode.Locked)
                {
                    var delta = Options.Mouse(mouse.delta.ReadValue()) * .11f;
                    orbit = Mathf.Repeat(orbit + delta.x, 360);
                    elevation = Mathf.Clamp(elevation - delta.y, 7, 58);
                    if (keys.wKey.wasPressedThisFrame) OrderHelm(Order.Raise);
                    if (keys.sKey.wasPressedThisFrame) OrderHelm(Order.Lower);
                    if (keys.digit0Key.wasPressedThisFrame || keys.numpad0Key.wasPressedThisFrame)
                        OrderHelm(Order.Anchor);
                    steer = keys.spaceKey.isPressed ? 2 : (keys.dKey.isPressed ? 1 : 0) - (keys.aKey.isPressed ? 1 : 0);
                }
            }
            if (steer != lastDirection || (steer != 0 && Time.unscaledTime >= heartbeat))
            {
                OrderHelm(Order.Steer, steer);
                heartbeat = Time.unscaledTime + .1f;
                lastDirection = steer;
            }
        }

        void HelmView()
        {
            var ship = sailing.Ship;
            float blend = aligned ? 1 - Mathf.Exp(-18 * Time.deltaTime) : 1;
            aligned = true;
            display.Position = Vector2.Lerp(display.Position, ship.Position, blend);
            display.Heading = Mathf.LerpAngle(display.Heading, ship.Heading, blend);
            display.Motion = Vector3.Lerp(display.Motion, ship.Motion, blend);
            display.Seconds = Mathf.Lerp(display.Seconds, ship.Seconds, blend);
            var frame=display;
            FloatHull(ref frame);
            Sea = new Ocean.Frame(frame);
            PresentBoarding();
            view.ShowVoyage(ship, Sea, Piloting && !MenuVisible && !Hull.Lost);
            if (solo && windward) windward.Follow(Sea);
            if (!crew.TryGetValue(LocalId, out var me)) return;
            if (Hull.Lost)
            {
                // Watch the wreck settle from just above the water instead of riding it underwater.
                var wreckAxes = Quaternion.Inverse(Sea.Rotation) * Quaternion.Euler(0, display.Heading, 0);
                var camera = wreckAxes * new Vector3(19, 6 - display.Motion.x, -19);
                eyes.fieldOfView = 52;
                eyes.transform.SetPositionAndRotation(camera, wreckAxes * Quaternion.Euler(8, -45, 0));
                return;
            }
            if (chase != Piloting)
            {
                chase = Piloting;
                lastDirection = 0;
                if (!chase)
                {
                    eyes.transform.SetPositionAndRotation(me.Pose.Feet + Vector3.up * EyeHeight,
                        Quaternion.Euler(pitch, command.Yaw, 0));
                    eyes.fieldOfView = Options.Fov;
                    if (me.Model) me.Model.gameObject.SetActive(false);
                    return;
                }
                LowerHandTools();
                orbit = 0;
                elevation = 19;
                if (!me.Model) me.Figure = view.MakeSailor(LocalId, me.Pose.Feet);
                me.Model.gameObject.SetActive(true);
                me.Model.SetPositionAndRotation(PilotStance, Quaternion.identity);
            }
            if (!chase) return;
            float speed = ship.Speed / (sailing.Hull?.speed ?? Sailing.FullSpeed);
            float size = (sailing.Hull?.length ?? 19f)/19f;
            float distance = Mathf.Lerp(29,37,speed)*size*(OnJackal ? 1 : 1.14f);
            // Stabilize the chase view against the sea. The gun sight stays rigidly on its bore.
            var level = Quaternion.Inverse(Sea.Rotation) * Quaternion.Euler(0, display.Heading, 0);
            var rotation = level * Quaternion.Euler(elevation, orbit, 0);
            var position = level * Vector3.up * ((OnJackal ? 4.5f : 6.6f)*size - display.Motion.x * .65f) - rotation * Vector3.forward * distance;
            float follow = 1 - Mathf.Exp(-10 * Time.deltaTime);
            eyes.fieldOfView = Mathf.Lerp(eyes.fieldOfView, 54, follow);
            eyes.transform.SetPositionAndRotation(Vector3.Lerp(eyes.transform.position, position, follow),
                Quaternion.Slerp(eyes.transform.rotation, rotation, follow));
        }
    }
}
