using System.Collections;
using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        // -solo -cargoStudy uses the existing blocked work bay and the normal camera.
        // Parent to the bench so fitting another room also hides the samples.
        IEnumerator CargoStudy()
        {
            var bench=view.Ship.Find(ShipFittings.Workshop);
            var hidden=System.Array.FindAll(bench.GetComponentsInChildren<Renderer>(),r=>r.enabled);
            var display=new GameObject("Cargo samples");
            const float centre=-2.965f;
            bool test=HasFlag("-cargoTest");
            void Place(string name,int column,float height=0,float angle=0)
            {
                var asset=Resources.Load<GameObject>("Cargo/"+name);
                var instance=Instantiate(asset,display.transform).transform;
                instance.position=new Vector3(-1.19f,DeckLayout.Hold+height,centre+.872f*column);
                instance.rotation=Quaternion.Euler(0,90+angle,0)*instance.rotation;
                if (!test) return;
                var part=instance.GetComponentInChildren<MeshRenderer>();
                var b=part.bounds;
                Verify(part.sharedMaterial==Resources.Load<Material>("Cargo/Cooperage") &&
                    part.sharedMaterial.mainTexture==Resources.Load<Texture2D>("Cargo/Cargo"),name+" finish");
                Verify(Mathf.Abs(b.min.y-instance.position.y)<.001f && b.max.x<-.8f &&
                    b.min.z> -4.28f && b.max.z< -1.65f && b.size.z<.872f,name+" bay clearance");
                Debug.Log("Cargo "+name+" "+b);
            }

            Place("Rum",-1);
            Place("NavalStores",0);
            Place("Munitions",1);
            Place("CashCrops",-1,.598f);
            // The barrel-lid chests sit between the battens, on the recessed boards.
            Place("TreasureChest",0,.584f,-7);
            Place("TreasureChest",1,.584f,9);
            display.transform.SetParent(bench,true);
            foreach (var part in hidden) part.enabled=false;
            crew[LocalId].Pose.Feet=new Vector3(.4f,DeckLayout.Hold,centre);
            command.Yaw=270;
            pitch=34;
            if (test)
            {
                yield return new WaitForSeconds(1);
                view.Capture("CargoHold",1920);
                view.Capture("CargoSmall",960);
                var plan=new Refit();
                plan.Fit(Berth.LowerDeck,Part.Hold);
                Verify(TryRefit(plan) && !display.activeInHierarchy && Chest.Loot==Inventory.BaseLoot+Inventory.HoldBonus,"refit over cargo study");
                plan.Revert();
                Verify(TryRefit(plan) && display.activeInHierarchy && Chest.Loot==Inventory.BaseLoot,"return to cargo study");
                Leave();
            }
            while (Playing && solo) yield return null;
            foreach (var part in hidden) part.enabled=true;
            Destroy(display);
            if (test)
            {
                yield return null;
                Verify(!display && bench.gameObject.activeInHierarchy,"leave cargo study");
                Debug.Log("Cargo study passed");
                Application.Quit();
            }
        }
    }
}
