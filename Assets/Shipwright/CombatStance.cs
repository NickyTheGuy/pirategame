using UnityEngine;

namespace PirateGame.Shipwright
{
    internal sealed partial class DeckGait
    {
        // Feet are targets in deck metres, independent of hull motion and camera.
        // Solve the clothed skeleton before seating both hands on the equipment.
        internal void Rehearse(in CombatMotion.Pose p)
        {
            Quaternion frame=root.rotation;
            float scale=root.lossyScale.x;
            pelvis.joint.position=root.TransformPoint(rest)+frame*p.Hips;
            pelvis.Set(frame*Quaternion.Euler(p.Turn*.32f));
            spine.Set(frame*Quaternion.Euler(p.Turn*.63f));
            chest.Set(frame*Quaternion.Euler(p.Turn*.82f));
            ribs.Set(frame*Quaternion.Euler(p.Turn));
            neck.Set(frame*Quaternion.Euler(p.Look*.6f+p.Turn*.17f));
            head.Set(frame*Quaternion.Euler(p.Look));
            right.collar.Restore();
            left.collar.Restore();
            PlaceFoot(right,p.Right/scale+Vector3.up*.124f,Quaternion.Euler(p.Boot,6,0),12);
            PlaceFoot(left,p.Left/scale+Vector3.up*.124f,Quaternion.Euler(0,-23,0),19);
        }
    }
}
