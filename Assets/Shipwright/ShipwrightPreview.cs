using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using Cursor = UnityEngine.Cursor;

namespace PirateGame.Shipwright
{
    // Owns the offline shipwright panel for one voyage.
    [DefaultExecutionOrder(-105)]
    public sealed class ShipwrightPreview : MonoBehaviour
    {
        DeckSession deck;
        UIDocument document;
        PanelSettings settings;
        UpgradeMenu menu;
        bool opened;
        bool savedVisibility;
        CursorLockMode savedLock;

        public bool IsOpen => opened;
        internal UpgradeMenu Menu => menu;
        internal ShipUpgradePanel Panel { get; private set; }
        public void Initialize(DeckSession session) => deck=session;
        public void ResetVoyage()
        {
            Close();
            menu=null;
        }

        void Update()
        {
            var keyboard=Keyboard.current;
            if (!deck || !deck.Playing || deck.InMenu || !deck.IsSolo || !Application.isFocused ||
                keyboard==null || !keyboard.bKey.wasPressedThisFrame) return;
            Toggle();
        }

        public void Toggle()
        {
            if (opened) { Close(); return; }
            if (!deck.Playing || !deck.IsSolo || deck.InMenu || deck.StationLocked) return;
            Open();
        }

        void Open()
        {
            if (!document)
            {
                var root=new GameObject("Shipwright panel");
                root.SetActive(false);
                root.transform.SetParent(transform,false);
                settings=ScriptableObject.CreateInstance<PanelSettings>();
                settings.themeStyleSheet=Resources.Load<ThemeStyleSheet>("Dockside");
                settings.sortingOrder=50;
                document=root.AddComponent<UIDocument>();
                document.panelSettings=settings;
            }
            if (menu==null)
            {
                menu=new UpgradeMenu();
                menu.Install=deck.TryRefit;
            }
            document.gameObject.SetActive(true);
            var ui=document.rootVisualElement;
            ui.style.flexGrow=1;
            Panel=new ShipUpgradePanel(menu);
            ui.Add(Panel);
            savedLock=Cursor.lockState;
            savedVisibility=Cursor.visible;
            deck.SetStationLock(true);
            Cursor.lockState=CursorLockMode.None;
            Cursor.visible=true;
            opened=true;
        }

        void Close()
        {
            if (!opened) return;
            opened=false;
            Panel=null;
            if (document)
            {
                document.rootVisualElement?.Clear();
                document.gameObject.SetActive(false);
            }
            if (deck) deck.SetStationLock(false);
            if (deck && deck.Playing && !deck.InMenu)
            {
                Cursor.lockState=savedLock;
                Cursor.visible=savedVisibility;
            }
        }

        void OnDisable() => Close();
        void OnDestroy()
        {
            if (settings) Destroy(settings);
        }
    }
}
