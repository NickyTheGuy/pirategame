using UnityEngine;
using UnityEngine.InputSystem;

namespace PirateGame
{
    // Set InMenu before the station controls and the helm instruments read it.
    [DefaultExecutionOrder(-110)]
    public sealed class VoyageMenu : MonoBehaviour
    {
        static readonly Color Ink = new Color32(9, 28, 39, 255);
        static readonly Color Gold = new Color32(248, 194, 101, 255);
        static readonly Color Paper = new Color32(255, 244, 218, 255);
        VoyageConnection voyage;
        DeckSession Deck => voyage.Deck;
        Texture2D shade;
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
            shade = new Texture2D(128, 1) { wrapMode = TextureWrapMode.Clamp };
            for (int i = 0; i < 128; i++)
            {
                Color c = Ink;
                c.a = Mathf.SmoothStep(.98f, 0, Mathf.InverseLerp(24, 127, i));
                shade.SetPixel(i, 0, c);
            }
            shade.Apply();
        }

        void Update()
        {
            var keys = Keyboard.current;
            if (keys == null || !Application.isFocused) return;
            if (keys.f11Key.wasPressedThisFrame) Shortcut(KeyCode.F11);
            if (keys.escapeKey.wasPressedThisFrame) Shortcut(KeyCode.Escape);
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
            if (Deck.Playing && !settings && Deck.DrawingVisible && !Deck.Shipyard.IsOpen)
            {
                var mouse = Mouse.current;
                int clicked = drawing.Pointer(mouse?.position.ReadValue() ?? Vector2.zero,
                    mouse?.leftButton.wasPressedThisFrame == true, mouse?.leftButton.wasReleasedThisFrame == true,
                    mouse != null && Application.isFocused && !Deck.Resuming);
                if (clicked == PauseLettering.Resume) Deck.Resuming = true;
                if (clicked == PauseLettering.Abandon) Application.Quit();
                bool visible = drawing.Show(Deck.Resuming);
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
            if (Deck.Playing && !settings) return;
            label ??= new GUIStyle(GUI.skin.label) { padding = new RectOffset() };
            var previous = GUI.matrix;
            const float firstRow = 113, rowHeight = 16;
            float footer = firstRow + Bindings.Length * rowHeight + 5;
            float menuHeight = settings ? footer + 112 : 510;
            float scale = Mathf.Min(Screen.width / 880f, Screen.height / Mathf.Max(720, menuHeight + 24));
            float x = Mathf.Min(Screen.width * .085f, 140 * scale);
            // Keep the gold bindings legible over the moving rigging.
            // Keep the gold bindings legible over the moving rigging.
            float shadeWidth = x + (settings ? 1140 : 780) * scale;
            if(settings) Fill(new Rect(0,0,x+780*scale,Screen.height),Ink);
            float edge=settings ? x+780*scale : 0;
            GUI.DrawTexture(new Rect(edge,0,shadeWidth-edge,Screen.height),shade);
            GUI.matrix = Matrix4x4.TRS(new Vector3(x, (Screen.height - menuHeight * scale) / 2, 0),
                Quaternion.identity, Vector3.one * scale);

            Compass();
            if (settings)
            {
                Text(new Rect(0,48,420,72),"Settings",48,Paper,serif:true);
                for (int i=0; i<Bindings.Length; i++)
                {
                    float y = firstRow + i*rowHeight;
                    Text(new Rect(0,y,230,21),Bindings[i].action,16,Paper);
                    Text(new Rect(214,y,187,21),Bindings[i].key,16,Gold,TextAnchor.MiddleRight);
                }
                if (Checkbox(footer,"Cannon guide (debug)",Deck.DebugShotGuide))
                    Deck.DebugShotGuide = !Deck.DebugShotGuide;
                MeleeSettings(firstRow);
                if (Button(footer+48,"Back",false)) settings = false;
                GUI.matrix = previous;
                return;
            }
            Text(new Rect(0, 50, 520, 98), "Pirate Game", 73, Paper, serif: true);
            if (voyage.Waiting)
            {
                Text(new Rect(0, 163, 420, 38), "Waiting for server" + new string('.', 1 + (int)(Time.unscaledTime * 2) % 3), 26, Paper);
                Text(new Rect(0, 208, 440, 34), voyage.Endpoint, 19, Gold);
                if (Button(264, "Cancel", false)) voyage.ReturnToMenu();
            }
            else
            {
                if (Button(178, "Singleplayer", true)) Deck.Play(true);
                if (Button(258, "Multiplayer", false)) voyage.Join();
            }

            if (!voyage.Waiting && Button(338,"Settings",false)) OpenSettings();
            if (!Application.isEditor)
            {
                if (Checkbox(420,"Fullscreen",Screen.fullScreen)) ToggleFullscreen();
                var quit = new Rect(0, 470, 110, 42);
                Text(quit, "Quit game", 19, quit.Contains(Event.current.mousePosition) ? Gold : Paper);
                if (GUI.Button(quit, GUIContent.none, GUIStyle.none)) Application.Quit();
            }
            GUI.matrix = previous;
        }

        internal void OpenSettings() => settings=true;

        void MeleeSettings(float top)
        {
            var m=Deck.Melee;
            GUI.BeginGroup(new Rect(460,top,320,596));
            Text(new Rect(0,0,320,36),"Melee",29,Gold,serif:true);
            if(Checkbox(42,"Hitstop",m.Hitstop)) m.Hitstop=!m.Hitstop;
            if(Checkbox(86,"Camera kick",m.Camera)) m.Camera=!m.Camera;
            if(Checkbox(130,"Directional reactions",m.Reactions)) m.Reactions=!m.Reactions;
            if(Deck.Playing && !Deck.IsSolo)
                Text(new Rect(0,174,320,44),"Knockback · Server controlled",19,Paper);
            else if(Checkbox(174,"Knockback (solo)",m.Knockback)) m.Knockback=!m.Knockback;
            if(Checkbox(218,"Input buffer (0.15 s)",m.Buffer)) m.Buffer=!m.Buffer;
            if(Checkbox(262,"Block and parry sparks",m.Sparks)) m.Sparks=!m.Sparks;
            if(Checkbox(306,"Blade trails",m.Trails)) m.Trails=!m.Trails;
            if(Checkbox(350,"Blood and cuts",m.Blood)) m.Blood=!m.Blood;
            Text(new Rect(0,414,320,36),"Melee sounds",29,Gold,serif:true);
            if(Checkbox(456,"Flesh hit",m.Flesh)) m.Flesh=!m.Flesh;
            if(Checkbox(500,"Blade clash",m.Blade)) m.Blade=!m.Blade;
            if(Checkbox(544,"Miss",m.Miss)) m.Miss=!m.Miss;
            GUI.EndGroup();
        }

        bool Checkbox(float top, string caption, bool value)
        {
            var box = new Rect(0, top, 320, 44);
            bool hover = box.Contains(Event.current.mousePosition);
            Fill(new Rect(1, top+11, 21, 21), Gold);
            Fill(new Rect(3, top+13, 17, 17), Ink);
            if (value) Fill(new Rect(6, top+16, 11, 11), Gold);
            Text(new Rect(36, top, 284, 44), caption, 21, hover ? Gold : Paper);
            return GUI.Button(box, GUIContent.none, GUIStyle.none);
        }

        void Compass()
        {
            var original = GUI.matrix;
            var center = new Vector3(34, 25, 0);
            for (int i = 0; i < 8; i++)
            {
                GUI.matrix = original * Matrix4x4.TRS(center, Quaternion.Euler(0, 0, 45 * i), Vector3.one);
                float length = i % 2 == 0 ? 29 : 18;
                for (int j = 0; j < 6; j++)
                    Fill(new Rect(-3 + j * .5f, -length * (j + 1) / 6, 6 - j, length / 6 + .3f), Gold);
            }
            GUI.matrix = original;
            Fill(new Rect(79, 24, 241, 1), Gold);
        }

        bool Button(float top, string caption, bool primary)
        {
            var r = new Rect(0, top, 320, 64);
            bool hover = r.Contains(Event.current.mousePosition);
            Fill(r, hover ? Paper : Gold);
            if (!primary) Fill(new Rect(2, top + 2, 316, 60), hover ? new Color(.12f,.28f,.33f) : Ink);
            var color = primary ? Ink : Paper;
            Text(new Rect(22, top, 250, 64), caption, 25, color);
            Text(new Rect(269, top - 3, 30, 64), "›", 36, color, TextAnchor.MiddleRight);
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

        static void Fill(Rect rect, Color color)
        {
            GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, color, 0, 0);
        }

        void OnDisable() => drawing?.Close();

        void OnDestroy()
        {
            drawing?.Dispose();
            Destroy(shade);
            Destroy(title);
        }
    }
}
