using System;
using UnityEngine;

namespace PirateGame.Shipwright
{
    // Names and pivots are shared by the imported hull, its hold modules and the inspection pass.
    internal static class ShipFittings
    {
        public const string Workshop = "Refit 01 - shipwright bench";
        public const string Socket = "Socket_Refit_01";
        public static readonly string[] Sails = { "Gaff mainsail", "Flying jib" };
        public static Vector3 BarrelScale(Part gun) => gun == Part.Light ? new Vector3(.79f,.78f,.78f)
            : gun == Part.Heavy ? new Vector3(.84f,1.19f,1.19f) : Vector3.one;
        // The weave and light still read on black linen, including in shade.
        internal static readonly Color PirateCanvas = new Color32(38,40,45,255);

        // Ease the first and last few centimetres of the haul. This is a
        // function of the actual canvas, so a reversed order retraces it.
        internal static float Hoist(float canvas)
        {
            const float end=.09f;
            float t=Mathf.Clamp01(canvas);
            float edge=Mathf.Min(t,1-t);
            if(edge>=end) return t;
            float pull=edge*edge*(2*end-edge)/(end*end);
            return t<.5f ? pull : 1-pull;
        }

        internal static Transform Jackal()
        {
            var root = UnityEngine.Object.Instantiate(Resources.Load<GameObject>("RedJackal")).transform;
            root.name = "Red Jackal";
            var helm = root.Find("Socket_Helm");
            var starboard = root.Find("Socket_Starboard aft");
            if (!helm || !starboard) throw new InvalidOperationException("Missing Red Jackal sockets");
            if (helm.position.z > 0) root.Rotate(Vector3.up, 180, Space.World);
            if (starboard.position.x < 0) root.localScale = Vector3.Scale(root.localScale, new Vector3(-1,1,1));
            if (Vector3.Distance(helm.position, new Vector3(0,.45f,-9.565f)) > .02f)
                throw new InvalidOperationException("Red Jackal FBX is out of scale");
            return root;
        }

        public static Matrix4x4 Align(Transform model)
        {
            Vector3 p = model.Find(Socket).localPosition;
            return Matrix4x4.Scale(new Vector3(-Mathf.Sign(p.x),1,-Mathf.Sign(p.z)));
        }

        public static bool Visible(string name, bool kit, Refit plan, out Color tint)
        {
            tint=Color.white;
            if (kit) return name==plan[Berth.LowerDeck].ToString();
            if (name==Workshop) return plan[Berth.LowerDeck]==Part.Workshop;
            for (int i=0;i<Sails.Length;i++)
                if (name.StartsWith(Sails[i],StringComparison.Ordinal))
                {
                    var sail=plan[(Berth)i];
                    if (name==Sails[i]) tint=PirateCanvas;
                    return sail!=Part.Empty;
                }
            for (int i=0;i<4;i++)
                if (name.StartsWith(Gunnery.GunBattery.Label(i)+" - ", StringComparison.Ordinal))
                    return false; // The textured mount replaces the ship export.
            return true;
        }

        public static bool Inside(string name) => name==Workshop || name=="Sole"
            || name=="Port - shell" || name=="Port - curved oak frames"
            || name=="Provision casks" || name=="Mast step" || name=="Spare line";
    }
}
