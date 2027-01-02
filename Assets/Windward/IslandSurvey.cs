using UnityEngine;
using UnityEngine.InputSystem;

namespace PirateGame
{
    internal sealed partial class WindwardMap
    {
        internal bool Flying { get; private set; }
        internal DeveloperScene View { get; private set; }
        Vector3 observer, oldPosition;
        Quaternion oldRotation;
        float oldFar, oldFov, yaw, pitch, speed;
        int stop;
        bool hideHelp,showStats;
        int sampleFrames;
        float sampleSeconds,worstFrame;
        string statusText="";
        Camera eye;
        DeckView scene;

        internal void LookToShore(Camera camera, DeckView view, float t)
        {
            // Look south along the three cays west of Puerto Alondra.
            var offset = new Vector3(5888 - Start.x + 9*Mathf.Sin(.069f*t), 0,
                26056 - Start.y + 10*Mathf.Sin(.093f*t));
            var centre = ChartRotationInverse * offset;
            var sea = new Ocean.Frame(new Sailing.State { Seconds = t });
            float rise = Ocean.Rise(centre,t);
            float bearing = 161 + 1.5f*Mathf.Sin(.123f*t);
            camera.fieldOfView = 35;
            camera.transform.SetPositionAndRotation(centre + Vector3.up*(Ocean.Level + 5.8f + .44f*rise),
                ChartRotationInverse * Quaternion.Euler(.45f + .23f*Mathf.Sin(t*.89f),bearing,.38f*Mathf.Sin(t*.68f)));
            view.SurveyWater(sea,centre,true);
        }

        internal void BeginSurvey(Camera camera, DeckView view, DeveloperScene destination = DeveloperScene.IslandView)
        {
            if (!Flying)
            {
                eye = camera;
                scene = view;
                oldPosition = eye.transform.position;
                oldRotation = eye.transform.rotation;
                oldFov = eye.fieldOfView;
                oldNearClip=eye.nearClipPlane;
                oldFar = eye.farClipPlane;
                eye.farClipPlane = 42000;
                coast.SetFloat("_Survey", 1);
                eye.fieldOfView = 65;
                Flying = true;
            }
            if(walking)StopWalking();
            closeView=false;
            SetIslandDetail(destination==DeveloperScene.IslandView);
            View = destination;
            hideHelp = false;
            if (destination == DeveloperScene.FleetDock)
            {
                // Look down the channel between the two exhibition lines.
                var start = Locate(new Vector2(0,-110));
                InspectAt(new Vector3(start.x,142,start.y), Bearing, 24);
            }
            else if (destination == DeveloperScene.OpenOcean)
                InspectAt(new Vector3(43800,6,25400),90,6);
            else Visit(1);
            if(destination!=DeveloperScene.IslandView)return;
            var args=System.Environment.GetCommandLineArgs();
            if(System.Array.IndexOf(args,"-forestBench")>=0){StartCoroutine(BenchmarkForest());return;}
            if(System.Array.IndexOf(args,"-checkIslandWalk")>=0)CheckIslandWalk();
            if(System.Array.IndexOf(args,"-islandWalk")>=0)
            {
                LandAtStop();
                Debug.Log($"Island walk started {walking} at {observer}");
                return;
            }
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-barkView")>=0)
                ViewHardwood();
        }

        bool closeView;
        void ViewHardwood()
        {
            if(!flora)return;
            var s=Stops[stop];
            Vector2 target=stop==1?new Vector2(13452,19477):new Vector2(s.east,s.north);
            float best=float.PositiveInfinity;
            Vector3 centre=default;
            foreach(var cell in forest.Values)foreach(var tree in cell)
            {
                if(tree.type>=10)continue;
                Vector3 p=tree.point;
                float d=(new Vector2(p.x,p.z)-target).sqrMagnitude;
                if(d>=best)continue;
                best=d;
                centre=p;
            }
            if(float.IsInfinity(best))return;
            var dir=Quaternion.Euler(0,274,0)*Vector3.forward;
            var from=centre+dir*2.65f;
            from.y=Mathf.Max(2,Bed(from.x,from.z)+1.18f);
            var angles=Quaternion.LookRotation(centre+Vector3.up*.62f-from).eulerAngles;
            InspectAt(from,angles.y,Mathf.DeltaAngle(0,angles.x));
            closeView=true;
            Debug.Log($"Hardwood view {s.name} at {centre}");
        }

        internal void Visit(int index)
        {
            if(walking)StopWalking();
            closeView=false;
            stop = (index + Stops.Length) % Stops.Length;
            var target = Stops[stop];
            float range = Mathf.Max(350, target.radius * 1.45f);
            yaw = 0;
            pitch = 40;
            observer = new Vector3(target.east, range * .86f, target.north - range);
        }

        internal void InspectAt(Vector3 position, float heading, float elevation)
        {
            observer = position;
            yaw = heading;
            pitch = elevation;
        }

        internal void EndSurvey()
        {
            if (!Flying) return;
            if(walking)StopWalking();
            SetIslandDetail(false);
            View=DeveloperScene.Game;
            Flying = false;
            eye.transform.SetPositionAndRotation(oldPosition, oldRotation);
            eye.fieldOfView = oldFov;
            eye.farClipPlane = oldFar;
            coast.SetFloat("_Survey", 0);
            scene.EndSurvey();
        }

        internal void Fly(Ocean.Frame frame)
        {
            if(showStats)
            {
                sampleFrames++;
                sampleSeconds+=Time.unscaledDeltaTime;
                worstFrame=Mathf.Max(worstFrame,Time.unscaledDeltaTime);
                if(sampleSeconds>=.5f)
                {
                    statusText=$"{sampleFrames/sampleSeconds:F0} FPS    Peak {worstFrame*1000:F1} ms    {live.Count} nearby models";
                    sampleFrames=0;sampleSeconds=worstFrame=0;
                }
            }
            var keys = Keyboard.current;
            var mouse = Mouse.current;
            if (!bench && !deck.InMenu && !deck.UsingDeveloperPanel && Application.isFocused && keys != null)
            {
                if(View==DeveloperScene.IslandView)
                {
                    if(keys.f3Key.wasPressedThisFrame)showStats=!showStats;
                    if(keys.f7Key.wasPressedThisFrame||keys.f8Key.wasPressedThisFrame)
                    {
                        bool onFoot=walking;
                        Visit(stop+(keys.f7Key.wasPressedThisFrame?-1:1));
                        if(onFoot)LandAtStop();
                    }
                    if(keys.f10Key.wasPressedThisFrame)
                    {
                        ViewHardwood();
                        if(walking)StartWalking(new Vector2(observer.x,observer.z),false);
                    }
                    if(keys.f5Key.wasPressedThisFrame)
                    {
                        if(walking)StopWalking();
                        else StartWalking(new Vector2(observer.x,observer.z),false);
                    }
                }
                if (keys.f9Key.wasPressedThisFrame) hideHelp = !hideHelp;
                if (mouse != null && Cursor.lockState == CursorLockMode.Locked)
                {
                    var delta = deck.Options.Mouse(mouse.delta.ReadValue()) * .11f;
                    yaw = Mathf.Repeat(yaw + delta.x, 360);
                    pitch = Mathf.Clamp(pitch - delta.y, -89, 89);
                }
                if(walking)WalkFrame(keys);
                else
                {
                    speed = closeView ? (keys.shiftKey.isPressed ? 8 : keys.altKey.isPressed ? .4f : 1.6f)
                        : keys.shiftKey.isPressed ? 1400 : keys.altKey.isPressed ? 18 : 180;
                    Vector3 move = new(keys.dKey.ReadValue()-keys.aKey.ReadValue(),
                        keys.spaceKey.ReadValue()-keys.ctrlKey.ReadValue(),
                        keys.wKey.ReadValue()-keys.sKey.ReadValue());
                    observer += Quaternion.Euler(0,yaw,0) * move.normalized * (speed * Mathf.Min(.05f, Time.unscaledDeltaTime));
                    observer.x = Mathf.Clamp(observer.x,0,East);
                    observer.z = Mathf.Clamp(observer.z,0,North);
                    observer.y = Mathf.Clamp(observer.y,2,4500);
                }
            }
            // The ship remains at deck-space zero. Rotate chart coordinates back into sea space.
            var sea = ChartRotationInverse * new Vector3(observer.x-Start.x,0,observer.z-Start.y);
            var position = frame.ToDeck(sea + Vector3.up * (Ocean.Level + observer.y));
            var rotation = Quaternion.Inverse(frame.Rotation) * ChartRotationInverse * Quaternion.Euler(pitch,yaw,0);
            eye.transform.SetPositionAndRotation(position,rotation);
            scene.SurveyWater(frame,sea);
        }

        void SurveyHelp()
        {
            if(deck.DeveloperOpen||View!=DeveloperScene.IslandView)return;
            if(showStats)GUI.Box(new Rect(12,Screen.height-44,358,31),statusText);
            if (hideHelp) return;
            var target = Stops[stop];
            if(walking)
            {
                GUI.Box(new Rect((Screen.width-670)/2,14,670,64),
                    $"ON FOOT    {target.name}    ·    {stop+1}/{Stops.Length}    ·    Voyage paused\n"+
                    "Mouse look    WASD walk    Shift run    Space jump    Ctrl crouch    M chart\n"+
                    "F3 stats    F5 fly    F7 / F8 islands    F10 hardwood    F9 hide    F6 ship");
                return;
            }
            float distance = Vector2.Distance(new Vector2(observer.x,observer.z),new Vector2(target.east,target.north));
            GUI.Box(new Rect((Screen.width-640)/2,14,640,62),
                $"ISLAND VIEW     {stop+1} / {Stops.Length}    {target.name}   ·   {distance/1000:F1} km away   ·   {observer.y:F0} m high   ·   {speed:F0} m/s\n" +
                "F5 walk    Mouse look    WASD move    Space up    Ctrl down    Shift fast    Alt slow\n" +
                "F7 / F8 islands    F10 hardwood    M chart    F9 hide    F6 return to ship    •    Voyage paused");
        }
    }
}
