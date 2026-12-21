using UnityEditor;
using UnityEngine;

namespace PirateGame.Shipwright
{
    public sealed class ShipUpgradesWindow : EditorWindow
    {
        readonly UpgradeMenu menu = new UpgradeMenu();

        [MenuItem("Pirate Game/Shipwright/Ship upgrades")]
        public static void Open()
        {
            bool existing=HasOpenInstances<ShipUpgradesWindow>();
            var window = GetWindow<ShipUpgradesWindow>("Ship upgrades 3D");
            window.minSize = new Vector2(850,515);
            if (!existing)
            {
                var host=EditorGUIUtility.GetMainWindowPosition();
                float fit=Mathf.Min(1.15f,host.width*.85f/UpgradeMenu.Width,host.height*.85f/UpgradeMenu.Height);
                var size=new Vector2(UpgradeMenu.Width,UpgradeMenu.Height)*fit;
                window.position=new Rect(host.center-size/2,size);
            }
            window.Show();
        }

        public void CreateGUI()
        {
            rootVisualElement.Clear();
            rootVisualElement.Add(new ShipUpgradePanel(menu));
        }
    }
}
