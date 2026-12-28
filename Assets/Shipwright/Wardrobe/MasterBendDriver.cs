namespace PG.CrewBases1710 {
using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;

/// Capture the imported reference pose before evaluating the Animator.
/// Apply after both animation and any IK that edits the upper or lower legs.
/// Use only for clips that leave these twelve secondary transforms undriven.
[DefaultExecutionOrder(10000)]
[DisallowMultipleComponent]
public sealed class MasterBendDriver : MonoBehaviour
{
    public readonly struct Joint
    {
        public readonly Transform Source, Helper;
        public readonly Quaternion SourceBind, HelperBind;
        public readonly float Fraction;
        public Joint(Transform source, Transform helper, float fraction)
        {
            Source = source; Helper = helper; Fraction = fraction;
            SourceBind = source.localRotation; HelperBind = helper.localRotation;
            if (source.parent != helper.parent ||
                (source.position - helper.position).sqrMagnitude > 1e-8f ||
                Mathf.Abs(Quaternion.Dot(SourceBind, HelperBind)) < 0.999999f)
                throw new InvalidOperationException("Check rest pose and axes of " + helper.name);
        }
    }

    readonly List<Joint> joints = new List<Joint>(12);
    public IReadOnlyList<Joint> Joints => joints;
    public int Passes { get; private set; }
    public int LastFrame { get; private set; } = -1;

    void Awake()
    {
        var lookup = GetComponentsInChildren<Transform>(true).ToLookup(x => x.name);
        foreach (var side in new[] { "Left", "Right" })
        foreach (var group in new[] { "Hip", "Knee" })
        {
            var source = lookup[side + (group == "Hip" ? "UpperLeg" : "LowerLeg")].Single();
            for (int i = 1; i <= 3; ++i)
                joints.Add(new Joint(source, lookup[side + group + "Bend" + i].Single(), i * .25f));
        }
    }

    // Raising the shortest local rotation to a fraction also handles the
    // small-angle range without switching to a linear interpolation.
    static Quaternion Fractional(Quaternion q, float f)
    {
        float r = Mathf.Sqrt(q.x * q.x + q.y * q.y + q.z * q.z);
        if (r < 1e-8f) return Quaternion.identity;
        float half = Mathf.Atan2(r, Mathf.Abs(q.w)) * f;
        float k = Mathf.Sign(q.w) * Mathf.Sin(half) / r;
        return new Quaternion(q.x * k, q.y * k, q.z * k, Mathf.Cos(half));
    }

    void LateUpdate()
    {
        foreach (var j in joints)
        {
            var delta = Quaternion.Inverse(j.SourceBind) * j.Source.localRotation;
            j.Helper.localRotation = j.HelperBind * Fractional(delta, j.Fraction);
        }
        Passes++;
        LastFrame = Time.frameCount;
    }
}

}
