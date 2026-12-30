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

    Joint[] joints;
    readonly Quaternion[] inverseBind=new Quaternion[4];
    readonly Quaternion[] last=new Quaternion[4];
    int current;
    void OnEnable() => current=0;
    public IReadOnlyList<Joint> Joints => joints ?? Array.Empty<Joint>();
    public int Passes { get; private set; }
    public int LastFrame { get; private set; } = -1;
    // Flex runs after the bend driver. Reuse this frame's local
    // source samples unless the driver missed the frame on reactivation.
    internal Quaternion HipBind(int side) => joints[side*6].SourceBind;
    internal Quaternion Hip(int side) => LastFrame==Time.frameCount && current!=0
        ? last[side*2] : joints[side*6].Source.localRotation;

    void Awake()
    {
        var lookup = GetComponentsInChildren<Transform>(true).ToLookup(x => x.name);
        joints = new Joint[12];
        int next=0;
        foreach (var side in new[] { "Left", "Right" })
        foreach (var group in new[] { "Hip", "Knee" })
        {
            var source = lookup[side + (group == "Hip" ? "UpperLeg" : "LowerLeg")].Single();
            inverseBind[next/3]=Quaternion.Inverse(source.localRotation);
            for (int i = 1; i <= 3; ++i)
                joints[next++] = new Joint(source, lookup[side + group + "Bend" + i].Single(), i * .25f);
        }
    }

    // Split the shortest rotation at 1/4, 1/2 and 3/4 without evaluating
    // three separate angle pairs per joint. sin(2a)=2 sin(a) cos(a)
    // gives the vector scales. These denominators stay well away from
    // zero through the whole range, including a straight leg.
    static void Split(Quaternion q,out Quaternion first,out Quaternion half,out Quaternion third)
    {
        float r2=q.x*q.x+q.y*q.y+q.z*q.z;
        if(r2<1e-16f)
        {
            first=half=third=Quaternion.identity;
            return;
        }
        float inv=1/Mathf.Sqrt(q.w*q.w+r2);
        float c2=Mathf.Sqrt(.5f*(1+Mathf.Abs(q.w)*inv));
        float c4=Mathf.Sqrt(.5f*(1+c2));
        float t2=Mathf.Sign(q.w)*inv/(2*c2);
        float t4=t2/(2*c4);
        float t3=t4*(1+2*c2);
        first=new Quaternion(q.x*t4,q.y*t4,q.z*t4,c4);
        half=new Quaternion(q.x*t2,q.y*t2,q.z*t2,c2);
        third=new Quaternion(q.x*t3,q.y*t3,q.z*t3,c4*(2*c2-1));
    }

    internal bool Hidden { get; private set; }
    int deferred=-1;

    // These helpers are leaves of the skin hierarchy. Gameplay, hands and
    // equipment read the driver bones, which still update on every pose.
    internal void OutsideView(bool hidden)
    {
        Hidden=hidden;
        if(!hidden && deferred==Time.frameCount) Apply();
    }

    void LateUpdate()
    {
        if(Hidden) { deferred=Time.frameCount; return; }
        Apply();
    }

    internal void Apply()
    {
        deferred=-1;
        // Awake adds three helpers per source. Read each leg rotation once.
        for (int i = 0; i < joints.Length; i += 3)
        {
            ref readonly var source = ref joints[i];
            // Only the source drives these three helpers. A held pose needs
            // neither a second solve nor three writes to the skin hierarchy.
            var rotation=source.Source.localRotation;
            int group=i/3;
            if((current & (1<<group))!=0 && rotation.Equals(last[group])) continue;
            last[group]=rotation;
            current|=1<<group;
            Split(inverseBind[group]*rotation,out var first,out var half,out var third);
            ref readonly var mid=ref joints[i+1];
            ref readonly var far=ref joints[i+2];
            source.Helper.localRotation=source.HelperBind*first;
            mid.Helper.localRotation=mid.HelperBind*half;
            far.Helper.localRotation=far.HelperBind*third;
        }
        Passes++;
        LastFrame = Time.frameCount;
    }
}

}
