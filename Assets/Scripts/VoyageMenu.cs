using UnityEngine;
using UnityEngine.InputSystem;

namespace PirateGame
{
    // Set InMenu before the station controls and the helm instruments read it.
    [DefaultExecutionOrder(-110)]
    public sealed class VoyageMenu : MonoBehaviour
    {
        static readonly Color Ink = new Color32(59, 36, 20, 255);
        static readonly Color Accent = new Color32(114, 61, 29, 255);
        TitleDrawing front;
        Texture2D empty, ticked;
        VoyageConnection voyage;
        DeckSession Deck => voyage.Deck;
        Font title;
        GUIStyle label;
        int width, height;
        bool settings;
        PauseDrawing drawing;
        readonly (string action, string key)[] Bindings =
        {
            ("Move / sprint", "W A S D / Hold Shift"), ("Crouch", "Hold Left Ctrl"), ("Look", "Mouse"), ("Jump", "Space"),
            ("Interact", "E / Left click"), ("Leave station", "E"), ("Aim", "Mouse / arrows"), ("Fire / swing cutlass", "Left click"), ("Cutlass parry / guard", "Tap / hold right click"),
            ("Patch hull", "Hold E / R / LMB"), ("Mend sail at mast", "Hold E / R / LMB"), ("Bail / pump", "Hold Q"), ("Hull / sails", "Tab"), ("Chart (solo)", "Hold M"),
            ("Practice hit", "H"), ("Shipwright / crew", "B"), ("Grapple / cast off", "G"), ("Orbit / pan", "Drag / right drag"),
            ("Inventory / equipment", "I / 1 – 5"), ("Sea chest", "E / Left click"),
            ("Revive with rum", "Hold E / LMB"),
            ("Quick move / move one", "Right click / Shift"),
            ("Pistol aim / reload", "Right click / R"), ("Spyglass", "Hold right click"),
            ("Musket thrust / reload", "Left click / R"), ("Musket aim / empty guard", "Hold right click"),
            ("Shipwright zoom", "Scroll"), ("Steer / orbit", "A D / mouse"),
            ("Set sails", "W / S"), ("Drop / raise anchor", "0"), ("Center wheel", "Hold Space"),
            ("Pause / resume", "Esc"), ("Fullscreen", "F11")
        };
        float lastEscape = -1, lastFullscreen = -1;

        public void Initialize(VoyageConnection connection)
        {
            voyage = connection;
            drawing = new PauseDrawing(Deck, Bindings);
#if UNITY_STANDALONE_OSX && !UNITY_EDITOR
            // macOS can remember a window's render size even after entering fullscreen.
            if (Screen.fullScreen && System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-screen-width") < 0)
                UseDesktopResolution();
#endif
            title = Font.CreateDynamicFontFromOSFont(new[] { "Georgia", "Times New Roman", "Liberation Serif" }, 64);
            empty = PauseLettering.Checkbox(false);
            ticked = PauseLettering.Checkbox(true);
        }

        void Update()
        {
            var keys = Keyboard.current;
            if (keys != null && Application.isFocused)
            {
                if (keys.f11Key.wasPressedThisFrame) Shortcut(KeyCode.F11);
                if (keys.escapeKey.wasPressedThisFrame) Shortcut(KeyCode.Escape);
            }
            if (Deck.Playing) return;
            front ??= new TitleDrawing();
            var mouse = Mouse.current;
            int clicked = front.Pointer(mouse?.position.ReadValue() ?? Vector2.zero,
                mouse?.leftButton.wasPressedThisFrame == true, mouse?.leftButton.wasReleasedThisFrame == true,
                mouse != null && Application.isFocused && !settings && !voyage.Waiting);
            switch (clicked)
            {
                case TitleDrawing.Solo: Deck.Play(true); break;
                case TitleDrawing.Join: voyage.Join(); break;
                case TitleDrawing.Settings: OpenSettings(); break;
                case TitleDrawing.Quit: Application.Quit(); break;
            }
        }

        // Window key messages and the Input System can report the same press.
        void Shortcut(KeyCode key)
        {
            if (key == KeyCode.F11 && Time.unscaledTime - lastFullscreen > .15f)
            {
                lastFullscreen = Time.unscaledTime;
                ToggleFullscreen();
            }
            if (key != KeyCode.Escape || Time.unscaledTime - lastEscape < .15f) return;
            lastEscape = Time.unscaledTime;
            if (Deck.InventoryOpen) { Deck.CloseInventory(); return; }
            if (settings) { settings = false; return; }
            if (Deck.Shipyard && Deck.Shipyard.IsOpen) { Deck.Shipyard.Toggle(); return; }
            if (voyage.Waiting) voyage.ReturnToMenu();
            else if (Deck.Playing)
            {
                if (drawing.ReadingKeys) { drawing.Back(); return; }
                if (Deck.InMenu && !Deck.Resuming) Deck.Resuming = true;
                else
                {
                    Deck.Resuming = false;
                    SetMenu(true);
                }
            }
        }

        void SetMenu(bool open)
        {
            Deck.InMenu = open;
            Deck.RefreshCursor();
        }

        void LateUpdate()
        {
            if (!Deck.Playing)
            {
                if (voyage.Waiting) settings = false;
                drawing.Close();
                front ??= new TitleDrawing();
                Deck.LookToShore(Time.unscaledTime);
                front.Show(settings || voyage.Waiting);
                return;
            }
            front?.Close();
            if (Deck.DrawingVisible && !Deck.Shipyard.IsOpen)
            {
                var mouse = Mouse.current;
                int clicked = drawing.Pointer(mouse?.position.ReadValue() ?? Vector2.zero,
                    mouse?.leftButton.wasPressedThisFrame == true, mouse?.leftButton.wasReleasedThisFrame == true,
                    mouse != null && Application.isFocused && !Deck.Resuming && !settings);
                if (clicked == PauseLettering.Resume) Deck.Resuming = true;
                if (clicked == PauseLettering.Adjust) OpenSettings();
                if (clicked == PauseLettering.Abandon) Application.Quit();
                bool visible = drawing.Show(Deck.Resuming, settings);
                if (Deck.Resuming && Deck.InMenu && (!visible || drawing.ReadyToPlay))
                    SetMenu(false);
                if (visible) return;
            }
            Deck.Resuming = false;
            drawing.Close();
        }

        static void UseDesktopResolution()
        {
#if UNITY_STANDALONE_OSX && !UNITY_EDITOR
            // In fullscreen currentResolution reports the scaled render size on macOS.
            var desktop = Screen.mainWindowDisplayInfo;
#else
            var desktop = Screen.currentResolution;
#endif
            Screen.SetResolution(desktop.width, desktop.height, FullScreenMode.FullScreenWindow);
        }

        void ToggleFullscreen()
        {
            if (Application.isEditor) return;
            if (!Screen.fullScreen)
            {
                width = Screen.width;
                height = Screen.height;
                UseDesktopResolution();
            }
            else
            {
                var desktop = Screen.currentResolution;
                Screen.SetResolution(Mathf.Min(width > 0 ? width : 1280, desktop.width * 9 / 10),
                    Mathf.Min(height > 0 ? height : 720, desktop.height * 9 / 10), FullScreenMode.Windowed);
            }
        }

        void OnGUI()
        {
            if (!voyage) return;
            if (Event.current.type == EventType.KeyDown && Application.isFocused)
                Shortcut(Event.current.keyCode);
            if (!settings && !voyage.Waiting) return;
            label ??= new GUIStyle(GUI.skin.label) { padding = new RectOffset() };
            var previous = GUI.matrix;
            const float firstRow = 100, rowHeight = 17;
            float footer = firstRow + Bindings.Length * rowHeight + 12;
            float menuHeight = settings ? footer + 104 : 178;
            float scale = Mathf.Min(Screen.width / 896f, Screen.height / (menuHeight + 52));
            if (!settings) scale = Mathf.Min(scale, Screen.height / 800f);
            float x = settings ? (Screen.width - 780*scale)/2 : Screen.width*.08f;
            GUI.matrix = Matrix4x4.TRS(new Vector3(x, (Screen.height - menuHeight * scale) / 2, 0),
                Quaternion.identity, Vector3.one * scale);
            if (settings)
            {
                Text(new Rect(0,0,420,70),"Settings",48,Ink,serif:true);
                if (!Application.isEditor && Checkbox(13,"Fullscreen",Screen.fullScreen,460))
                    ToggleFullscreen();
                for (int i=0; i<Bindings.Length; i++)
                {
                    float y = firstRow + i*rowHeight;
                    Text(new Rect(0,y,230,21),Bindings[i].action,16,Ink);
                    Text(new Rect(214,y,187,21),Bindings[i].key,16,Accent,TextAnchor.MiddleRight);
                }
                if (Checkbox(footer,"Cannon guide (debug)",Deck.DebugShotGuide))
                    Deck.DebugShotGuide = !Deck.DebugShotGuide;
                MeleeSettings(firstRow);
                if (Button(footer+48,"←  Back")) settings = false;
            }
            else
            {
                Text(new Rect(0,0,500,54), "Waiting for server…", 36, Ink, serif:true);
                Text(new Rect(0,58,440,34), voyage.Endpoint, 20, Accent);
                if (Button(110,"←  Cancel")) voyage.ReturnToMenu();
            }
            GUI.matrix = previous;
        }

        internal void OpenSettings() => settings=true;

        void MeleeSettings(float top)
        {
            var m=Deck.Melee;
            GUI.BeginGroup(new Rect(460,top,320,596));
            Text(new Rect(0,0,320,36),"Melee",29,Accent,serif:true);
            if(Checkbox(42,"Hitstop",m.Hitstop)) m.Hitstop=!m.Hitstop;
            if(Checkbox(86,"Camera kick",m.Camera)) m.Camera=!m.Camera;
            if(Checkbox(130,"Directional reactions",m.Reactions)) m.Reactions=!m.Reactions;
            if(Deck.Playing && !Deck.IsSolo)
                Text(new Rect(0,174,320,44),"Knockback · Server controlled",19,Ink);
            else if(Checkbox(174,"Knockback (solo)",m.Knockback)) m.Knockback=!m.Knockback;
            if(Checkbox(218,"Input buffer (0.15 s)",m.Buffer)) m.Buffer=!m.Buffer;
            if(Checkbox(262,"Block and parry sparks",m.Sparks)) m.Sparks=!m.Sparks;
            if(Checkbox(306,"Blade trails",m.Trails)) m.Trails=!m.Trails;
            if(Checkbox(350,"Blood and cuts",m.Blood)) m.Blood=!m.Blood;
            Text(new Rect(0,414,320,36),"Melee sounds",29,Accent,serif:true);
            if(Checkbox(456,"Flesh hit",m.Flesh)) m.Flesh=!m.Flesh;
            if(Checkbox(500,"Blade clash",m.Blade)) m.Blade=!m.Blade;
            if(Checkbox(544,"Miss",m.Miss)) m.Miss=!m.Miss;
            GUI.EndGroup();
        }

        bool Checkbox(float top, string caption, bool value, float left = 0)
        {
            var box = new Rect(left, top, 320, 44);
            bool hover = box.Contains(Event.current.mousePosition);
            GUI.DrawTexture(new Rect(left,top+5,34,34), value ? ticked : empty);
            Text(new Rect(left+40, top, 280, 44), caption, 22, hover ? Accent : Ink, serif:true);
            return GUI.Button(box, GUIContent.none, GUIStyle.none);
        }

        bool Button(float top, string caption)
        {
            var r = new Rect(0, top, 220, 55);
            Text(r, caption, 29, r.Contains(Event.current.mousePosition) ? Accent : Ink, serif:true);
            return GUI.Button(r, GUIContent.none, GUIStyle.none);
        }

        void Text(Rect r, string value, int size, Color color, TextAnchor anchor = TextAnchor.MiddleLeft, bool serif = false)
        {
            label.font = serif ? title : null;
            label.fontSize = size;
            label.alignment = anchor;
            label.normal.textColor = color;
            GUI.Label(r, value, label);
        }

        void OnDisable()
        {
            front?.Close();
            drawing?.Close();
        }

        void OnDestroy()
        {
            front?.Dispose();
            drawing?.Dispose();
            Destroy(empty);
            Destroy(ticked);
            Destroy(title);
        }
    }
}
