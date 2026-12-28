using UnityEngine;
using UnityEngine.InputSystem;

namespace PirateGame
{
    // Set InMenu before the station controls and the helm instruments read it.
    [DefaultExecutionOrder(-110)]
    public sealed partial class VoyageMenu : MonoBehaviour
    {
        TitleDrawing front;
        MenuSheet sheet;
        VoyageConnection voyage;
        internal DeveloperPanel DeveloperControls => developer;
        DeveloperPanel developer;
        DeckSession Deck => voyage.Deck;
        int width, height;
        PauseDrawing drawing;
        MenuPointer pointer;
        bool pointerActive;
        readonly bool sceneMenuTest = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-sceneMenuTest") >= 0;
        int departure = -1;
        float lastEscape = -1, lastFullscreen = -1;
#if UNITY_STANDALONE_OSX && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")]
        static extern void PGDisplaySize(int fullscreen, out int pixelWidth, out int pixelHeight);
        [System.Runtime.InteropServices.DllImport("__Internal")]
        static extern int PGFullscreenArea(out int pixelWidth, out int pixelHeight);
        [System.Flags]
        enum MenuEvent { Press = 1, Release = 2, Escape = 4 }
        [System.Runtime.InteropServices.DllImport("__Internal")]
        static extern MenuEvent PGReadMenuInput(int wantsEscape, out Vector2 down, out Vector2 up);
        bool frameAvailable;

        void SizeMacWindow(bool fullscreen)
        {
            PGDisplaySize(fullscreen ? 1 : 0, out int w, out int h);
            if (w > 0 && h > 0 && (Screen.fullScreen != fullscreen || Screen.width != w || Screen.height != h))
                Screen.SetResolution(w, h, fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
        }
#endif

        internal bool InkReady => sheet.Ready;

        public void Initialize(VoyageConnection connection, bool opening = false)
        {
            voyage = connection;
            developer = new DeveloperPanel(Deck);
            sheet = new MenuSheet(Deck, ToggleFullscreen, opening);
            if (opening)
            {
                // Show the real sheet immediately. No half-built deck or
                // active play buttons until the voyage is ready.
                enabled = false;
                front = new TitleDrawing(sheet, voyage.Address);
                front.Cover();
            }
            else FinishOpening();
#if UNITY_STANDALONE_OSX && !UNITY_EDITOR
            frameAvailable = !Application.isBatchMode && System.IO.File.Exists(
                System.IO.Path.Combine(Application.dataPath, "Resources/WindowPaper.png"));
#endif
        }

        internal void FinishOpening()
        {
            bool testing = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-settingsTest") >= 0;
            if (testing) Deck.Options.Load(Deck.Melee, TestStorage);
            else Deck.Options.Load(Deck.Melee);
            Deck.SetWalkFov(Deck.Options.Fov);
            drawing = new PauseDrawing(Deck, sheet);
            enabled = true;
            if (testing) StartCoroutine(CheckSettings());
        }

        void Update()
        {
            var mouse = Mouse.current;
            pointerActive = mouse != null && Application.isFocused;
            var point = mouse?.position.ReadValue() ?? Vector2.zero;
            Vector2? press = mouse?.leftButton.wasPressedThisFrame == true ? point : null;
            bool released = mouse?.leftButton.wasReleasedThisFrame == true;
#if UNITY_STANDALONE_OSX && !UNITY_EDITOR
            if (frameAvailable && Screen.fullScreen && PGFullscreenArea(out int w, out int h) != 0 &&
                (w != Screen.width || h != Screen.height))
                Screen.SetResolution(w, h, FullScreenMode.FullScreenWindow);
            if (frameAvailable)
            {
                bool wantsEscape = Deck.Playing || sheet.Open || departure >= 0 || voyage.Waiting;
                var events = PGReadMenuInput(wantsEscape ? 1 : 0, out var down, out var up);
                if (Application.isFocused && (events & MenuEvent.Escape) != 0) Shortcut(KeyCode.Escape);
                // The polled mouse can already have moved when the click arrives.
                // Use the event positions for both ends of a native click.
                var size = new Vector2(Screen.width, Screen.height);
                press = (events & MenuEvent.Press) != 0 ? down * size : null;
                released = (events & MenuEvent.Release) != 0;
                if (released) point = up * size;
                else if (press.HasValue) point = press.Value;
            }
#endif
            var keys = Keyboard.current;
            if (keys != null && Application.isFocused)
            {
                if (keys.f11Key.wasPressedThisFrame) Shortcut(KeyCode.F11);
                if (keys.escapeKey.wasPressedThisFrame) Shortcut(KeyCode.Escape);
            }
            if (Deck.Playing && (!Deck.DuelMode || Deck.IsSolo) && !Deck.MenuVisible &&
                !Deck.Shipyard.IsOpen && keys != null && Application.isFocused)
            {
                if (keys.shiftKey.isPressed && keys.dKey.wasPressedThisFrame &&
                    !keys.wKey.isPressed && !keys.sKey.isPressed && !keys.aKey.isPressed)
                {
                    developer.Toggle();
                    // The mouse sample above still belongs to the old cursor mode.
                    return;
                }
                if (Deck.IsSolo && !Deck.Surveying && !Deck.DuelMode && keys.hKey.wasPressedThisFrame)
                    Deck.SetPracticeHits(Deck.Hull.PracticeHits % Shipwright.HullDamage.MaxPracticeHits + 1);
            }
            if (Deck.DeveloperOpen)
            {
                developer.Handle(point, press, released, pointerActive || sceneMenuTest, mouse?.scroll.ReadValue().y ?? 0);
                return;
            }
            pointer = new MenuPointer(point, press, released);
            if (testPointer.HasValue) { pointer = testPointer.Value; pointerActive = true; }
            if (sheet.Visible) sheet.Pointer(pointer, pointerActive);
            if (Deck.Playing) return;
            front ??= new TitleDrawing(sheet, voyage.Address);
            if (departure >= 0 && front.CanDepart(departure) && !voyage.Waiting)
            {
                if (departure == TitleDrawing.Solo) Deck.Play(true);
                else voyage.Join();
                return;
            }
            int clicked = front.Pointer(pointer, pointerActive && !sheet.Visible && (departure < 0 || voyage.Waiting));
            switch (clicked)
            {
                case TitleDrawing.Solo:
                case TitleDrawing.Join: departure = clicked; break;
                case TitleDrawing.Settings: OpenSettings(); break;
                case TitleDrawing.Quit: Application.Quit(); break;
                case TitleDrawing.Cancel:
                    departure = -1;
                    voyage.ReturnToMenu();
                    break;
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
            if (Deck.DeveloperOpen) { if (!developer.DismissMenu()) developer.Toggle(); return; }
            if (Deck.InventoryOpen) { Deck.CloseInventory(); return; }
            if (sheet.Open) { sheet.Back(); return; }
            if (Deck.Shipyard && Deck.Shipyard.IsOpen) { Deck.Shipyard.Toggle(); return; }
            if (!Deck.Playing && departure >= 0) departure = -1;
            if (voyage.Waiting) voyage.ReturnToMenu();
            else if (Deck.Playing)
            {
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
            Deck.Options.RenderScale(Deck.Playing && !Deck.DrawingVisible && !Deck.Arriving);
            if (!Deck.Playing)
            {
                if (voyage.Waiting) sheet.Reset();
                drawing.Close();
                front ??= new TitleDrawing(sheet, voyage.Address);
                // Render the already assembled deck once under opaque paper.
                // The first visible stroke on the title still sees the islands.
                Deck.FrameTitle(Time.unscaledTime, prepareDeck: !front.Prepared);
                front.Show(voyage.Waiting, departure >= 0);
                return;
            }
            if (departure >= 0 && !Deck.InMenu && !Deck.Shipyard.IsOpen && front.RevealDeck(Deck.ViewReady))
            {
                Deck.Arriving = true;
                return;
            }
            departure = -1;
            Deck.Arriving = false;
            front?.Close();
            if (Deck.DrawingVisible && !Deck.Shipyard.IsOpen)
            {
                int clicked = drawing.Pointer(pointer, pointerActive && !Deck.Resuming && !sheet.Visible);
                if (clicked == PauseLettering.Resume) Deck.Resuming = true;
                if (clicked == PauseLettering.Keys) sheet.Show(options: false);
                if (clicked == PauseLettering.Settings) OpenSettings();
                if (clicked == PauseLettering.Abandon) Application.Quit();
                bool visible = drawing.Show(Deck.Resuming);
                if (Deck.Resuming && Deck.InMenu && (!visible || drawing.ReadyToPlay))
                    SetMenu(false);
                if (visible) return;
            }
            Deck.Resuming = false;
            sheet.Reset();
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
            }
#if UNITY_STANDALONE_OSX && !UNITY_EDITOR
            if (frameAvailable)
            {
                SizeMacWindow(!Screen.fullScreen);
                return;
            }
#endif
            if (!Screen.fullScreen) UseDesktopResolution();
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
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR && !UNITY_SERVER
            WindowsPaperFrame.DrawShadow();
#endif
            if (Event.current.type == EventType.KeyDown && Application.isFocused)
                Shortcut(Event.current.keyCode);
            developer?.Draw();
            if (Deck.DuelMode && Deck.Playing && !Deck.MenuVisible) Deck.DuelHud();
        }

        internal void OpenSettings() => sheet.Show(options: true);
        internal bool SettingsWritten => sheet.Written;

        void OnDisable()
        {
            departure = -1;
            if (voyage && Deck)
            {
                Deck.Arriving = false;
                Deck.Options.RenderScale(false);
            }
            sheet?.Reset();
            front?.Close();
            drawing?.Close();
        }

        void OnDestroy()
        {
            front?.Dispose();
            drawing?.Dispose();
            developer?.Dispose();
            sheet?.Dispose();
        }
    }
}
