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
    readonly Quaternion[] last=new Quaternion[4];
    int current;
    void OnEnable() => current=0;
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
    void LateUpdate()
    {
        // Awake adds three helpers per source. Read each leg rotation once.
        for (int i = 0; i < joints.Count; i += 3)
        {
            var source = joints[i];
            // Only the source drives these three helpers. A held pose needs
            // neither a second solve nor three writes to the skin hierarchy.
            var rotation=source.Source.localRotation;
            int group=i/3;
            if((current & (1<<group))!=0 && rotation.Equals(last[group])) continue;
            last[group]=rotation;
            current|=1<<group;
            var q = Quaternion.Inverse(source.SourceBind) * rotation;
            float r = Mathf.Sqrt(q.x * q.x + q.y * q.y + q.z * q.z);
            float angle = Mathf.Atan2(r, Mathf.Abs(q.w));
            for (int k = i; k < i + 3; k++)
            {
                var j = joints[k];
                if (r < 1e-8f)
                {
                    j.Helper.localRotation = j.HelperBind;
                    continue;
                }
                float half = angle * j.Fraction;
                float scale = Mathf.Sign(q.w) * Mathf.Sin(half) / r;
                j.Helper.localRotation = j.HelperBind *
                    new Quaternion(q.x * scale, q.y * scale, q.z * scale, Mathf.Cos(half));
            }
        }
        Passes++;
        LastFrame = Time.frameCount;
    }
}

}
