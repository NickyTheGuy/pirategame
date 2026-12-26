using UnityEngine;

namespace PirateGame
{
    // -solo -jackalTest only. Feed controls into the ordinary fixed tick, never teleport.
    sealed class JackalWalkTest
    {
        public string Capture;
        int tick;
        public void Tick(Vector3 feet, ref Vector2 move, ref byte buttons, ref float yaw, ref float pitch)
        {
            move = Vector2.zero;
            yaw = 0;
            pitch = 9;
            buttons = 0;
            int t = tick++;
            if (t < 15) { yaw = -36; pitch = 26; }
            else if (t < 30) { yaw = 180; pitch = 14; }
            else if (t < 56) move = Vector2.down;
            else if (t < 60) move = Vector2.left;
            else if (t < 77) move = Vector2.down;
            else if (t < 88) move = Vector2.right;
            else if (t < 125) pitch = 3;
            else if (t < 136) move = Vector2.left;
            else if (t < 156) move = Vector2.up;
            else if (t < 158) move = Vector2.right;
            else if (t < 231) move = Vector2.up;
            else if (t < 238) move = Vector2.left;
            else if (t < 271) move = Vector2.up;
            else if (t < 308) { yaw = 85; pitch = 49; }
            else if (t < 314) move = Vector2.down;
            else if (t < 330) move = Vector2.right;
            else if (t >= 428 && t < 437) move = Vector2.right;
            // Round the mast, then step into the aisle between the rack and workshop.
            else if (t >= 437 && t < 483)
                move = feet.z <= -.8f && feet.x > .5f ? Vector2.left : Vector2.down;
            else if (t >= 483 && t < 505) { yaw = 188; pitch = 12; }
            else if (t >= 505 && t < 530) { yaw = 268; pitch = 19; }
            else if (t >= 530 && t < 576)
                move = feet.z >= -1.1f && feet.x < .8f ? Vector2.right : Vector2.up;
            else if (t >= 576 && t < 585) move = Vector2.left;
            // Look back down the stairs across the old camera-height cutoff.
            else if (t >= 585 && t < 624)
            {
                yaw = 180;
                pitch = 50;
                move = Vector2.down;
                if (t == 598) Capture = "StairsLow";
                if (t == 610) Capture = "StairsHigh";
            }
            else if (t >= 696 && t < 731) move = Vector2.up;
            else if (t >= 731) { yaw = 180; pitch = 12; }

            if (t == 12) Capture = "Interact";
            if (t == 25) Capture = "Steps";
            if (t == 119) Check(feet.z < -9.3f && feet.y == .45f, "Helm", feet);
            if (t == 302) Check(feet.z > 1 && feet.y == 0, "Hatch", feet);
            if (t == 436) Capture = "HoldBow";
            if (t == 501) Capture = "HoldStern";
            if (t == 522) Check(feet.y == DeckLayout.Hold && feet.z < -2.5f, "Workshop", feet);
            if (t == 770) Check(feet.y == 0 && feet.z > 6, "Bow", feet);
            if (t == 790) { Debug.Log("Red Jackal round trip complete"); Application.Quit(); }
        }

        void Check(bool passed, string point, Vector3 feet)
        {
            Capture = point;
            if (!passed) Debug.LogError($"Walk failed at {point} {feet}");
            else Debug.Log($"Reached {point} {feet}");
        }
    }
}
