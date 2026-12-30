using System;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;

namespace PirateGame.Gunnery
{
    public sealed partial class GunEffects
    {
        // Sample immersion on the deck thread, so the wake solver and the
        // waterline see this frame's pressure immediately. Build the two lips
        // and their spray independently for each hull using that same sample.
        sealed class Shoulders : IDisposable
        {
            readonly GunEffects owner;
            readonly AutoResetEvent ready=new(false);
            readonly WaitCallback solve;
            Exception error;
            bool running;
            internal Pose Hull;
            internal HullWaterline Shape;
            internal Ocean.Frame Sea;
            internal FleetWater.Profile Profile;
            internal float Speed,Port,Starboard;
            internal bool Cutting;

            internal readonly (float z,float width,float along)[] Sections=new (float,float,float)[Stations+1];
            internal readonly Vector3[] Points=new Vector3[Stations+1];
            internal readonly float[] Heights=new float[Stations+1];
            internal readonly (Vector3 toe,float surface,float wet,float ripple)[] Lip=
                new (Vector3,float,float,float)[Stations+1];

            internal Shoulders(GunEffects owner)
            {
                this.owner=owner;
                solve=Solve;
                owner.OwnBuffers();
            }

            internal void Start()
            {
                if(!ThreadPool.QueueUserWorkItem(solve))Solve(null);
                running=true;
            }

            void Solve(object _)
            {
                try { Draw(); }
                catch(Exception e) { error=e; }
                finally { ready.Set(); }
            }

            internal void Draw()
            {
                var join=Cutting ? owner.BowProfile(Hull,Shape,Sea.Time,Profile) : default;
                if(Cutting)owner.Cut(Hull,Shape,-1,Sea,Speed,Port,Profile,join);
                if(Sea.Time<owner.portBow.Hit+.97f)owner.DrawSheet(owner.portBow,Sea);
                if(Cutting)owner.Cut(Hull,Shape,1,Sea,Speed,Starboard,Profile,join);
                if(Sea.Time<owner.starboardBow.Hit+.97f)owner.DrawSheet(owner.starboardBow,Sea);
            }

            internal void Finish()
            {
                if(!running)return;
                ready.WaitOne();
                running=false;
                if(error==null)return;
                var failed=error;
                error=null;
                throw new InvalidOperationException("Cannot build bow spray",failed);
            }

            public void Dispose()
            {
                Finish();
                ready.Dispose();
            }
        }

        Shoulders shoulders;

        // Ordinary emitters still share the main thread's staging lists.
        void OwnBuffers()
        {
            vertices=new List<Vector3>(2048);
            uv=new List<Vector3>(2048);
            colors=new List<Color>(2048);
            indices=new List<int>(3072);
        }

        internal void FinishBow()
        {
            shoulders.Finish();
            shoulders.Profile=default;
            seawater=0;
            if(washCount>0)DeckSpray(shoulders.Shape,shoulders.Sea.Time);
            Upload();
        }
    }
}
