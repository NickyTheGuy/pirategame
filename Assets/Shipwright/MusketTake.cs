using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace PirateGame.Shipwright
{
    // PG-Test only. Animation generated with Uthana (uthana.com).
    // The private companion data lives next to the player, outside Assets.
    internal sealed class MusketTake
    {
        internal struct Part
        {
            internal Vector3 Position, Scale;
            internal Quaternion Rotation;
            internal bool Active => Scale.sqrMagnitude > .000001f;

            internal static Part Between(Part a, Part b, float t)
            {
                if (a.Active != b.Active) return t < .5f ? a : b;
                return new Part
                {
                    Position = Vector3.Lerp(a.Position, b.Position, t),
                    Rotation = Quaternion.Slerp(a.Rotation, b.Rotation, t),
                    Scale = Vector3.Lerp(a.Scale, b.Scale, t)
                };
            }
        }

        // One scratch frame per player. Sampling allocates nothing.
        internal sealed class Frame
        {
            internal string[] Bones;
            internal Vector3 Hips;
            internal readonly Quaternion[] Rotations = new Quaternion[BoneCount];
            // Stock is relative to the 0.93-scale character. All other parts
            // are relative to the normalized stock (+Z muzzle, +Y sights).
            internal Part Stock, Cock, Steel, Trigger, Rammer, Cartridge;
        }

        const int BoneCount = 53;
        const int Rate = 60;
        const int FloatsPerFrame = 3 + BoneCount * 4 + 6 * 10;
        static Dictionary<string, MusketTake> library;
        static bool attempted;
        readonly Frame[] frames;
        internal string[] Bones { get; }
        internal float Duration => (frames.Length - 1) / (float)Rate;

        internal static MusketTake Get(string clip)
        {
            if (!attempted)
            {
                attempted = true;
                string path = Path.Combine(Application.dataPath, "..", "PG-Test.musket");
                if (!File.Exists(path)) return null;
                try
                {
                    library = Load(path);
                    Debug.Log("PG-Test loaded four musket takes for PirateMaster 02U at 60 Hz.");
                }
                catch (Exception e) when (e is IOException || e is ArgumentException ||
                                          e is UnauthorizedAccessException || e is InvalidDataException)
                {
                    Debug.LogWarning("PG-Test musket data unavailable. " + e.Message);
                }
            }
            return clip != null && library != null && library.TryGetValue(clip, out var value) ? value : null;
        }

        static Dictionary<string, MusketTake> Load(string path)
        {
            using var r = new BinaryReader(File.OpenRead(path));
            if (new string(r.ReadChars(8)) != "PGTMUS01" || r.ReadInt32() != BoneCount ||
                r.ReadInt32() != Rate || r.ReadInt32() != 4)
                throw new InvalidDataException("Unexpected musket header.");
            var names = new string[BoneCount];
            var seen = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < BoneCount; i++)
            {
                names[i] = Name(r);
                if (!seen.Add(names[i])) throw new InvalidDataException("Duplicate joint.");
            }
            if (!seen.Contains("Hips") || !seen.Contains("Root"))
                throw new InvalidDataException("Missing root or hips.");
            var clips = new Dictionary<string, MusketTake>(StringComparer.Ordinal);
            for (int i = 0; i < 4; i++)
            {
                string name = Name(r);
                int count = r.ReadInt32();
                int expected = name switch { "Fire" => 401, "Reload" => 721, "Rest" => 321, "Idle" => 241, _ => 0 };
                if (count != expected || expected == 0 ||
                    r.BaseStream.Length - r.BaseStream.Position < count * FloatsPerFrame * sizeof(float))
                    throw new InvalidDataException("Invalid musket sample count.");
                clips.Add(name, new MusketTake(r, names, count));
            }
            if (r.BaseStream.Position != r.BaseStream.Length)
                throw new InvalidDataException("Unexpected trailing motion data.");
            return clips;
        }

        static string Name(BinaryReader r)
        {
            int n = r.ReadByte();
            if (n < 1 || n > 63) throw new InvalidDataException("Invalid motion label.");
            return new string(r.ReadChars(n));
        }

        static float Value(BinaryReader r)
        {
            float v = r.ReadSingle();
            if (!(v >= -10f && v <= 10f)) throw new InvalidDataException("Invalid motion sample.");
            return v;
        }

        static Vector3 Point(BinaryReader r) => new Vector3(Value(r), Value(r), Value(r));
        static Quaternion Turn(BinaryReader r)
        {
            var q = new Quaternion(Value(r), Value(r), Value(r), Value(r));
            if (Mathf.Abs(Quaternion.Dot(q, q) - 1f) > .002f)
                throw new InvalidDataException("Invalid motion rotation.");
            return q;
        }
        static Part ReadPart(BinaryReader r) => new Part
        {
            Position = Point(r), Rotation = Turn(r), Scale = Point(r)
        };

        MusketTake(BinaryReader r, string[] names, int count)
        {
            Bones = names;
            frames = new Frame[count];
            for (int j = 0; j < count; j++)
            {
                var f = new Frame { Bones = names, Hips = Point(r) };
                for (int i = 0; i < BoneCount; i++) f.Rotations[i] = Turn(r);
                f.Stock = ReadPart(r);
                f.Cock = ReadPart(r);
                f.Steel = ReadPart(r);
                f.Trigger = ReadPart(r);
                f.Rammer = ReadPart(r);
                f.Cartridge = ReadPart(r);
                frames[j] = f;
            }
        }

        internal void Sample(float seconds, Frame f)
        {
            float at = Mathf.Clamp(seconds * Rate, 0, frames.Length - 1);
            int i = Mathf.FloorToInt(at);
            float t = at - i;
            var a = frames[i];
            var b = frames[Math.Min(i + 1, frames.Length - 1)];
            f.Bones = Bones;
            f.Hips = Vector3.Lerp(a.Hips, b.Hips, t);
            for (int k = 0; k < BoneCount; k++)
                f.Rotations[k] = Quaternion.Slerp(a.Rotations[k], b.Rotations[k], t);
            f.Stock = Part.Between(a.Stock, b.Stock, t);
            f.Cock = Part.Between(a.Cock, b.Cock, t);
            f.Steel = Part.Between(a.Steel, b.Steel, t);
            f.Trigger = Part.Between(a.Trigger, b.Trigger, t);
            f.Rammer = Part.Between(a.Rammer, b.Rammer, t);
            f.Cartridge = Part.Between(a.Cartridge, b.Cartridge, t);
        }
    }
}
