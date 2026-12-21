using System;
using UnityEditor;
using UnityEngine;
using PirateGame;

public static class DeckWalkChecks
{
    // The headless smoke test skips DeckView. Exercise its real Play Mode startup here.
    [MenuItem("Pirate Game/Checks/Deck startup")]
    public static void CheckStartup()
    {
        var voyage = UnityEngine.Object.FindAnyObjectByType<VoyageConnection>();
        if (!Application.isPlaying || !voyage || !voyage.Deck || voyage.Deck.Playing || voyage.Waiting)
            throw new InvalidOperationException("Run this check at the main menu in Play Mode.");
        var deck = voyage.Deck;
        if (!voyage.GetComponent<VoyageMenu>() || !deck.GetComponent<DeckView>() ||
            !deck.GetComponent<DeckView>().Ship || !deck.GetComponent<PirateGame.Gunnery.GunView>())
            throw new InvalidOperationException("Deck startup did not reach the menu, ship and cannon views.");

        try
        {
            deck.Play(true);
            int index = deck.NearbyGun;
            if (index < 0) throw new InvalidOperationException("No gun accessible at spawn.");
            deck.GunCommand(index, PirateGame.Gunnery.GunBattery.Action.Take);
            if (deck.LocalGun != index) throw new InvalidOperationException("Cannot take the spawn gun.");
            deck.GunCommand(index, PirateGame.Gunnery.GunBattery.Action.Leave);
            if (deck.StationLocked) throw new InvalidOperationException("Cannot leave the gun.");
        }
        finally
        {
            voyage.ReturnToMenu();
        }
        Debug.Log("PASS Play Mode deck startup, solo spawn, gun access and menu return");
    }

    [MenuItem("Pirate Game/Check Red Jackal walk")]
    public static void Check()
    {
        var model = Resources.Load<GameObject>("RedJackal");
        if (!model || !model.transform.Find("Socket_Helm") || !model.transform.Find("Socket_Starboard aft"))
            throw new InvalidOperationException("Red Jackal or station markers missing");
        CheckMotion();
        Debug.Log("PASS Red Jackal walk, ladder, helm, obstructions and spawn positions");
    }

    public static void CheckMotion()
    {
        var motion = new DeckLayout.Motion();
        var feet = DeckLayout.Spawn(1);
        void Require(bool ok, string step)
        {
            if (!ok) throw new InvalidOperationException($"Red Jackal {step} at {feet}");
        }
        void Walk(Vector3 direction, int ticks, byte buttons = 0)
        {
            for (int i = 0; i < ticks; i++)
                motion.Step(ref feet, direction, i == 0 ? buttons : (byte)0, .02f);
        }

        for (ulong id = 1; id <= 6; ++id)
        {
            feet = DeckLayout.Spawn(id);
            Walk(Vector3.forward, 4);
            Require(feet.z > DeckLayout.Spawn(id).z + .3f, "spawn");
        }
        feet = DeckLayout.Spawn(1);
        Walk(Vector3.back, 14);
        Require(feet.y == .225f, "first step");
        Walk(Vector3.back, 12);
        Require(feet.y == .45f && feet.z >= -8.13f, "wheel clearance");
        Walk(Vector3.left, 5);
        Walk(Vector3.back, 32);
        Require(feet.z < -9.4f && feet.z > -10.1f, "pass wheel");
        Walk(Vector3.right, 10);
        Walk(Vector3.forward, 15);
        Require(feet.z < -9.2f, "wheel collision");
        Walk(Vector3.up * 0, 35, DeckLayout.Jump);
        Require(feet.y == .45f, "land on platform");

        feet = new Vector3(1.4f,0,-6.1f);
        Walk(Vector3.forward, 20);
        Require(feet.z < -5.45f, "aft gun");
        feet = new Vector3(0,0,-1.3f);
        Walk(Vector3.forward, 24);
        Require(feet.z <= -.73f, "mast");
        Walk(Vector3.zero, 18, DeckLayout.Ladder);
        Require(feet.y == 0, "remote ladder request");

        foreach (int side in new[] { -1, 1 })
        {
            feet = DeckLayout.Spawn(1);
            Walk(Vector3.forward, 54);
            Walk(Vector3.right * side, side < 0 ? 7 : 25);
            Walk(Vector3.forward, 34);
            Require(DeckLayout.NearLadder(feet), "reach hatch");
            Walk(Vector3.right * -side, 12);
            Require(Mathf.Abs(feet.x) >= 1.19f, "open hatch guard");
            Walk(Vector3.zero, 120, DeckLayout.Ladder);
            Require(feet.y == DeckLayout.Hold, "descent");
            Walk(Vector3.right, 9);
            Walk(Vector3.back, 46);
            Walk(Vector3.left, 25);
            Require(feet.z < -2.5f && feet.x >= -.49f, "bench");
            Walk(Vector3.zero, 4, DeckLayout.Jump);
            Require(feet.y == DeckLayout.Hold, "headroom");
            Walk(Vector3.right, 14);
            Walk(Vector3.forward, 46);
            Require(DeckLayout.NearLadder(feet), "return to ladder");
            Walk(Vector3.zero, 120, DeckLayout.Ladder);
            Require(feet.y == 0 && feet.z > 3.3f, "ascent");
            Walk(Vector3.forward, 60);
            Require(feet.z > 6 && feet.z <= 6.31f, "bow");
        }
    }
}
