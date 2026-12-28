using System;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PirateGame
{
    // One mixer for the whole player. Attenuating the bus also updates loops,
    // overlapping one-shots and sources that were already playing at pause.
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup] // Shared mixer asset, levels reset on each player launch.
    internal static class VoyageMix
    {
        internal static readonly AudioMixer Mixer = Resources.Load<AudioMixer>("Voyage");
        internal static readonly AudioMixerGroup World = Mixer.FindMatchingGroups("World")[0];
        internal static readonly AudioMixerGroup Crew = Mixer.FindMatchingGroups("Crew")[0];

        internal static void Level(string bus, int percent)
        {
            float db = percent == 0 ? -80 : 20 * Mathf.Log10(percent * .01f);
            if (!Mixer.SetFloat(bus, db)) Debug.LogError("Missing voyage mixer level " + bus);
        }
    }

    internal sealed class PlayerOptions
    {
        internal int Look = 100, Aim = 100, Fov = 75, Scale = 100, FrameLimit;
        internal int Master = 100, World = 100, Crew = 100;
        internal bool Invert, Sync;
        internal static readonly int[] Limits = { 30, 45, 60, 75, 90, 120, 144, 165, 180, 240, 0 };
        const string Prefix = "PirateGame.Settings.";
        bool dirty;
        string prefix;
        UniversalRenderPipelineAsset pipeline;
        float initialScale;

        internal Vector2 Mouse(Vector2 delta, bool aiming = false)
        {
            if (Invert) delta.y = -delta.y;
            return delta * ((aiming ? Aim : Look) * .01f);
        }

        internal void Load(MeleeEffects effects, string storage = Prefix)
        {
            prefix = storage;
            int Read(string key, int fallback, int low = 0, int high = 100) =>
                Mathf.Clamp(PlayerPrefs.GetInt(prefix + key, fallback), low, high);
            bool Flag(string key, bool fallback) => Read(key, fallback ? 1 : 0, 0, 1) != 0;

            Look = Read(nameof(Look), 100, 10, 200);
            Aim = Read(nameof(Aim), 100, 10, 200);
            Invert = Flag(nameof(Invert), false);
            Fov = Read(nameof(Fov), 75, 55, 100);
            Scale = Read(nameof(Scale), 100, 50, 150);
            Sync = Flag(nameof(Sync), QualitySettings.vSyncCount > 0);
            FrameLimit = Read(nameof(FrameLimit), 0, 0, 240);
            if (Array.IndexOf(Limits, FrameLimit) < 0) FrameLimit = 0;
            Master = Read(nameof(Master), 100);
            World = Read(nameof(World), 100);
            Crew = Read(nameof(Crew), 100);
            effects.Camera = Flag(nameof(effects.Camera), true);
            effects.Trails = Flag(nameof(effects.Trails), true);
            effects.Blood = Flag(nameof(effects.Blood), true);
            pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (pipeline) initialScale = pipeline.renderScale;
            ApplyPacing();
            VoyageMix.Level(nameof(Master), Master);
            VoyageMix.Level(nameof(World), World);
            VoyageMix.Level(nameof(Crew), Crew);
        }

        internal void ApplyPacing()
        {
            QualitySettings.vSyncCount = Sync ? 1 : 0;
            Application.targetFrameRate = Sync || FrameLimit == 0 ? -1 : FrameLimit;
        }

        // Draw the menus at native resolution. Defer reallocating the scene
        // buffers until play resumes, even for a long continuous drag.
        internal void RenderScale(bool playing)
        {
            float scale = playing ? Scale * .01f : initialScale;
            if (pipeline && !Mathf.Approximately(pipeline.renderScale, scale))
                pipeline.renderScale = scale;
        }

        internal void Changed() => dirty = true;

        // Fullscreen is stored by Unity's window manager, which also handles
        // F11 and the native window buttons. Don't override explicit launch sizes.
        internal void Save(MeleeEffects effects)
        {
            if (!dirty || prefix == null) return;
            void Store(string key, int value) => PlayerPrefs.SetInt(prefix + key, value);
            Store(nameof(Look), Look);
            Store(nameof(Aim), Aim);
            Store(nameof(Invert), Invert ? 1 : 0);
            Store(nameof(Fov), Fov);
            Store(nameof(Scale), Scale);
            Store(nameof(Sync), Sync ? 1 : 0);
            Store(nameof(FrameLimit), FrameLimit);
            Store(nameof(Master), Master);
            Store(nameof(World), World);
            Store(nameof(Crew), Crew);
            Store(nameof(effects.Camera), effects.Camera ? 1 : 0);
            Store(nameof(effects.Trails), effects.Trails ? 1 : 0);
            Store(nameof(effects.Blood), effects.Blood ? 1 : 0);
            PlayerPrefs.Save();
            dirty = false;
        }
    }

    public sealed partial class DeckSession
    {
        internal readonly PlayerOptions Options = new();

        internal void SetWalkFov(int degrees)
        {
            Options.Fov = degrees;
            if (eyes && !titleView && !Surveying && !Piloting && LocalGun < 0 && !Hull.Lost && !UsingSpyglass)
                eyes.fieldOfView = degrees;
        }
    }
}
