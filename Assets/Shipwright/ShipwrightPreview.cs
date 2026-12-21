using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using Cursor = UnityEngine.Cursor;

namespace PirateGame.Shipwright
{
    // Optional UI in the existing offline deck scene. No networking or alternate game loop.
    [DefaultExecutionOrder(-105)]
    public sealed class ShipwrightPreview : MonoBehaviour
    {
        const string Flag = "-shipwrightPreview";
        DeckSession deck;
        UIDocument document;
        PanelSettings settings;
        UpgradeMenu menu;
        bool opened;
        bool savedVisibility;
        CursorLockMode savedLock;

#if UNITY_EDITOR
        const string PlayMenu="Pirate Game/Shipwright/Enable B on deck";
        [UnityEditor.MenuItem(PlayMenu)]
        static void Toggle()
        {
            bool on=!UnityEditor.SessionState.GetBool(PlayMenu,false);
            UnityEditor.SessionState.SetBool(PlayMenu,on);
            UnityEditor.Menu.SetChecked(PlayMenu,on);
        }

        [UnityEditor.MenuItem(PlayMenu,true)]
        static bool Check()
        {
            UnityEditor.Menu.SetChecked(PlayMenu,UnityEditor.SessionState.GetBool(PlayMenu,false));
            return !Application.isPlaying;
        }
#endif

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Launch()
        {
#if !UNITY_SERVER || UNITY_EDITOR
            var args=System.Environment.GetCommandLineArgs();
            bool Has(string option) => System.Array.IndexOf(args,option)>=0;
            bool requested=Has(Flag);
#if UNITY_EDITOR
            requested |= UnityEditor.SessionState.GetBool(PlayMenu,false);
#endif
            if (!requested || Application.isBatchMode || Has("-server") || Has("-walkTest") ||
                Has("-gunnerPreview") || SystemInfo.graphicsDeviceType==UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            new GameObject("Shipwright dockside UI").AddComponent<ShipwrightPreview>();
#endif
        }

        void Update()
        {
            var network=NetworkManager.Singleton;
            if (!deck && network) deck=network.GetComponent<DeckSession>();
            if (!deck || !deck.Playing || deck.InMenu || !network || network.IsListening)
            {
                Close();
                if (!deck || !deck.Playing || (network && network.IsListening)) menu=null;
                return;
            }
            var keyboard=Keyboard.current;
            if (!Application.isFocused || keyboard==null || !keyboard.bKey.wasPressedThisFrame) return;
            if (opened) { Close(); return; }
            // The gunnery preview has its own station lock with no owner token.
            // Never take it from another preview.
            if (FindAnyObjectByType<Gunnery.GunnerPreview>())
            {
                Debug.Log("Close the gunnery preview before using the dockside UI.");
                return;
            }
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
                menu.OpenCrew();
            }
            document.gameObject.SetActive(true);
            var ui=document.rootVisualElement;
            ui.style.flexGrow=1;
            ui.Add(new ShipUpgradePanel(menu));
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
