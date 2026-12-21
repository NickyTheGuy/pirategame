using UnityEngine;

namespace PirateGame
{
    public static class DeckLayout
    {
        public const float Stern = -7, Bow = 8;

        public static float WidthAt(float z) => 3.15f - .08f * Mathf.Max(0, -z - 3)
            - .19f * Mathf.Max(0, z - 1) - .32f * Mathf.Max(0, z - 4);

        // Deck-local metres. Keep a shoulder's clearance from the rails and mast.
        public static Vector3 Constrain(Vector3 feet)
        {
            feet.z = Mathf.Clamp(feet.z, Stern + .5f, Bow - .5f);
            float limit = WidthAt(feet.z) - .48f;
            feet.x = Mathf.Clamp(feet.x, -limit, limit);
            var offset = new Vector2(feet.x, feet.z);
            if (offset.magnitude < .74f)
            {
                offset = offset == Vector2.zero ? Vector2.right : offset.normalized;
                feet.x = offset.x * .74f;
                feet.z = offset.y * .74f;
            }
            feet.y = Mathf.Max(0, feet.y);
            return feet;
        }
    }
}
