using System.Collections;
using PirateGame.Gunnery;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        IEnumerator StoresTest()
        {
            helmTest = true;
            Verify(view.DisplaysStocked(), "all display ships have stores");
            void Photo(string label, Vector3 p, Vector3 focus)
            {
                var original = new UnityEngine.Pose(eyes.transform.position, eyes.transform.rotation);
                eyes.transform.SetPositionAndRotation(p,Quaternion.LookRotation(focus-p));
                view.Capture("PG-Test-"+label,1920);
                eyes.transform.SetPositionAndRotation(original.position,original.rotation);
            }
            void Check(Transform root, string key)
            {
                var gear = root.Find(key + " deck stores");
                Verify(gear && gear.gameObject.activeInHierarchy && !gear.GetComponent<MeshRenderer>().forceRenderingOff,
                    "visible stores " + key);
                Verify(!gear.GetComponent<Collider>() && gear.GetComponent<MeshFilter>().sharedMesh.vertexCount > 0,
                    "visual mesh " + key);
                Debug.Log("PG-Test deck stores " + key + " on " + root.name);
            }
            // Return to the Jackal and refit the flagship to exercise reuse.
            foreach (int tier in new[] { 1,2,3,4,5,6,7,8,9,1,9 })
            {
                if (tier != PirateTier)
                {
                    Shipyard.Toggle();
                    if (!Shipyard.Menu.ManagingShips) Shipyard.Menu.Click(305, 42);
                    yield return null;
                    Verify(BoardPirate(tier), "change to pirate T" + tier);
                }
                yield return null;
                yield return new WaitForEndOfFrame();
                Check(view.PlayerDeck, "P" + tier);
                string label = "P" + tier;
                switch (tier)
                {
                    case 2: Photo(label, new(-.6f,1.63f,1.45f), new(-.1f,.48f,4.18f)); break;
                    case 3: Photo(label, new(-.54f,1.62f,1.58f), new(-1.32f,.38f,4.2f)); break;
                    case 4: Photo(label, new(-.7f,2.57f,-10.1f), new(-.54f,1.1f,-12.9f)); break;
                    case 5: Photo(label, new(-.5f,4.16f,-10.1f), new(.21f,3,-6.8f)); break;
                    case 9: Photo(label, new(-1.15f,7.52f,-22.3f), new(-1.89f,6.47f,-18.8f)); break;
                    default: view.Capture("PG-Test-" + label, 1600); break;
                }
                if (tier == 1)
                    Photo("Jackal",new(0,1.6f,-4.1f),new(0,.43f,-1.15f));
            }
            Photo("Casks",new(3.53f,7.46f,-21.55f),new(2.77f,6.28f,-19.52f));
            Photo("Tools",new(-1.34f,7.46f,-20.47f),new(-2.96f,6.1f,-19.58f));
            Photo("Battery",new(1.68f,4.53f,-13.72f),new(2.25f,3.44f,-8.3f));
            Photo("Forecastle",new(.68f,4.53f,12.22f),new(.15f,3.4f,16.52f));
            Shipyard.Toggle();
            Verify(BoardPirate(1), "back to Jackal");
            for (int fleet = 0; fleet < 2; fleet++)
            for (int tier = 1; tier <= 9; tier++)
            {
                int code = fleet * 10 + tier, slot = PatrolRange.Berth(code);
                Range.Deploy(code, true);
                yield return null;
                yield return new WaitForEndOfFrame();
                string key = (fleet == 0 ? "B" : "S") + tier;
                var root = GetComponent<GunView>().PatrolDeck(slot);
                Check(root, key);
                float height = tier < 4 ? (fleet == 0 ? new[] { 0,.45f,.9f,1.1f }[tier] : 0) : 2.44f;
                float length = Range.Brigs[slot].Plan?.length ?? new[] { 0,21,26,30 }[tier];
                if (tier >= 4)
                    Photo(key,root.TransformPoint(-1.65f,height+2.21f,-length*.365f),
                        root.TransformPoint(-.35f,height+.13f,-length*.46f));
                else
                    Photo(key,root.TransformPoint(0,height+2.8f,-length*.49f),
                        root.TransformPoint(0,height+.15f,-length*.355f));
            }
            Debug.Log("PG-Test deck stores passed");
            Application.Quit();
        }
    }

    public sealed partial class DeckView
    {
        internal Transform PlayerDeck => fitted?.Root ?? Ship;
        internal bool DisplaysStocked()
        {
            for (int i = 0; i < exhibits.Count; i++)
            {
                var ship = exhibits[i].ship;
                var key = (i % 2 == 0 ? "B" : "S") + (1 + i / 2);
                if (!ship.Stores || ship.Stores.transform.parent != ship.Root ||
                    ship.Stores.name != key + " deck stores") return false;
            }
            return exhibits.Count == 18;
        }
    }
}
