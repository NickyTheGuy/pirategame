using UnityEngine;
using System;

namespace PirateGame.Shipwright
{
    internal sealed partial class JackalRig
    {
        // The regular player never reads back skin data. Re-use the existing
        // solo film harness to check the five Blender poses on a rendered actor.
        static readonly bool filmChecks=Array.IndexOf(Environment.GetCommandLineArgs(),"-voyageFilm")>=0;
        float priorFrame;
        string priorName;
        void CheckMusketPose()
        {
            if(!filmChecks || !Motion.Observer) return;
            float f=Motion.MusketFrame;
            var clip=Motion.MusketName;
            bool change=priorName!=clip;
            bool Pass(float mark) => !change && priorFrame<mark && f>=mark;
            bool sample=change || (clip=="Fire" && (Pass(88)||Pass(101)||Pass(105)||Pass(144))) ||
                (clip=="Reload" && (Pass(36)||Pass(132)||Pass(394)||Pass(446)||Pass(608)||Pass(674)));
            priorName=clip;
            priorFrame=f;
            if(!sample) return;
            float Bend(Sleeve arm) => Vector3.Angle(arm.hand.position-arm.fore.position,arm.hand.up);
            var pos=transform.InverseTransformPoint(sleeves[0].hand.position);
            Debug.Log(FormattableString.Invariant($"PG-Test musket sample {Time.frameCount} {clip} {f:F2} right={Bend(sleeves[0]):F2} left={Bend(sleeves[1]):F2} elbowMM={RightElbowMm():F2} wristMM={RightWristMm():F2} blend={Motion.Weight:F2} hand={pos:F3}"));
        }
    }
}
