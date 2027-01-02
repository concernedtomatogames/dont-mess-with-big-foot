using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace DontMess.Editor
{
    /// <summary>
    /// Makes Bigfoot's animations for his own body: short legs, huge feet and a big belly. The upper body of his walk and his
    /// run comes from the clips made for people. His legs are new, so that a foot on the ground never slides, and the rest
    /// of the moves are poses written here.
    /// </summary>
    public static partial class BigFootClips
    {
        const string Source = "Assets/Animations/BigFoot/";
        public const string Folder = "Assets/Animations/BigFoot/Fitted/";

        public static readonly string[] Names =
        {
            "Stand", "Idle", "Scratch", "Walk", "Run", "Step", "Search", "Notice", "Throw", "Celebrate", "Stomp",
            "Water", "Yogurt", "WatchTv", "Dance", "Sleep", "Berries", "Honey", "Mushrooms", "WashFeet", "SkipStone",
        };

        [MenuItem("Tools/Big Foot/Rebuild Animations")]
        public static void Rebuild()
        {
            Directory.CreateDirectory(Folder);
            AssetDatabase.Refresh();
            using var puppet = new Puppet();
            Make(puppet, "Stand", BigFootMoves.WalkCycle, true, _ => Apply(puppet, new Pose()));
            Make(puppet, "Idle", BigFootMoves.Idle, true, time => Apply(puppet, Idle(time)));
            Make(puppet, "Scratch", BigFootMoves.Scratch, false, time => Apply(puppet, Scratch(time)));
            Make(puppet, "Walk", BigFootMoves.WalkCycle, true, Steps(puppet, Walking, "confident-walking"));
            Make(puppet, "Run", BigFootMoves.RunCycle, true, Steps(puppet, Running, "run"));
            Make(puppet, "Step", BigFootMoves.StepCycle, true, time => StepInPlace(puppet, time));
            Make(puppet, "Search", BigFootMoves.Search, true, time => Apply(puppet, Search(time)));
            Make(puppet, "Notice", BigFootMoves.Notice, false, time => Apply(puppet, At(Notice, time)));
            Make(puppet, "Throw", BigFootMoves.Throw, false, time => Apply(puppet, At(Throw, time)));
            Make(puppet, "Celebrate", BigFootMoves.Celebrate, false, time => Apply(puppet, At(Celebrate, time)));
            Make(puppet, "Stomp", BigFootMoves.Stomp, false, time => Apply(puppet, At(Stomp, time)));
            MakeRoutine(puppet);
            AssetDatabase.SaveAssets();
        }

        public static AnimationClip Load(string name) =>
            AssetDatabase.LoadAssetAtPath<AnimationClip>(Folder + name + ".anim")
            ?? throw new FileNotFoundException("No clip called " + name + ". Use Tools > Big Foot > Rebuild Animations.");

        /// <summary>Records it, with the arms opened wherever they would go into his belly.</summary>
        static void Make(Puppet puppet, string name, float length, bool loop, Action<float> pose)
        {
            int frames = Mathf.RoundToInt(length * Puppet.FrameRate);
            var open = new float[2, frames + 1];
            for (int frame = 0; frame <= frames; frame++)
            {
                puppet.Rest();
                pose(loop && frame == frames ? 0f : length * frame / frames);
                for (int side = 0; side < 2; side++)
                {
                    while (puppet.InsideBelly(side) > 0f && open[side, frame] < 50f)
                    {
                        puppet.OpenArm(side, 1f);
                        open[side, frame]++;
                    }
                }
            }

            puppet.Record(Folder + name + ".anim", length, loop, time =>
            {
                pose(time);
                for (int side = 0; side < 2; side++)
                {
                    puppet.OpenArm(side, Opening(open, side, Mathf.RoundToInt(time / length * frames), frames, loop));
                }
            });
        }

        /// <summary>Opens before it has to and closes after, so the arm doesn't jump.</summary>
        static float Opening(float[,] open, int side, int frame, int frames, bool loop)
        {
            const int reach = 5;
            float total = 0f;
            for (int near = -reach; near <= reach; near++)
            {
                float most = 0f;
                for (int i = near - reach; i <= near + reach; i++)
                {
                    int at = loop ? ((frame + i) % frames + frames) % frames : Mathf.Clamp(frame + i, 0, frames);
                    most = Mathf.Max(most, open[side, at]);
                }

                total += most;
            }

            return total / (2 * reach + 1);
        }

        // --- Walking and running ---

        struct Gait
        {
            public float Speed;
            public float Cycle;
            /// <summary>The share of the time that a foot is on the ground.</summary>
            public float Ground;
            /// <summary>Where the heel lands, in front of the hips.</summary>
            public float Front;
            public float LandRoll;
            public float LeaveRoll;
            public float SwingRoll;
            public float Lift;
            public float Width;
            public float HipsLow;
            public float HipsHigh;
            /// <summary>When the hips are lowest, as a share of the time that a foot is on the ground.</summary>
            public float LowAt;
            public float Sway;
            public float Yaw;
            public float FaceForward;
            public float HeadPitch;
        }

        static readonly Gait Walking = new()
        {
            Speed = Speeds.BigFootWalk, Cycle = BigFootMoves.WalkCycle, Ground = BigFootMoves.WalkGround, Front = 0.5f,
            LandRoll = -16f, LeaveRoll = 38f, SwingRoll = 25f, Lift = 0.13f, Width = 0.38f, HipsLow = -0.13f, HipsHigh = -0.075f,
            LowAt = 0.08f, Sway = 0.075f, Yaw = 7f, FaceForward = 0.7f, HeadPitch = 0f,
        };

        static readonly Gait Running = new()
        {
            Speed = Speeds.BigFootRun, Cycle = BigFootMoves.RunCycle, Ground = BigFootMoves.RunGround, Front = 0.42f,
            LandRoll = -10f, LeaveRoll = 50f, SwingRoll = 72f, Lift = 0.3f, Width = 0.3f, HipsLow = -0.2f, HipsHigh = -0.03f,
            LowAt = 0.45f, Sway = 0.05f, Yaw = 10f, FaceForward = 0.75f, HeadPitch = 4f,
        };

        static Action<float> Steps(Puppet puppet, Gait gait, string clipName)
        {
            AnimationClip clip = BigFootCharacter.LoadClip(Source + clipName + ".fbx");
            float start = LeftFootInFront(puppet, clip);
            return time =>
            {
                float phase = time / gait.Cycle;
                puppet.Sample(clip, (start + phase) % 1f * clip.length);
                float low = gait.Ground * gait.LowAt;
                float height = Mathf.Lerp(gait.HipsLow, gait.HipsHigh, 0.5f - 0.5f * Mathf.Cos(4f * Mathf.PI * (phase - low)));
                // Over the foot that carries him.
                float sway = -gait.Sway * Mathf.Cos(2f * Mathf.PI * (phase - gait.Ground * 0.5f));
                puppet.MoveHips(new Vector3(sway, height, 0f));
                puppet.FaceForward(gait.FaceForward, gait.HeadPitch);
                for (int side = 0; side < 2; side++)
                {
                    FootStep(puppet, gait, side, Mathf.Repeat(phase + side * 0.5f, 1f));
                }
            };
        }

        static void FootStep(Puppet puppet, Gait gait, int side, float phase)
        {
            float back = gait.Speed * gait.Cycle;
            float x = side == 0 ? -gait.Width : gait.Width;
            float home = puppet.Stand(side).z;
            if (phase < gait.Ground)
            {
                float share = phase / gait.Ground;
                float roll = gait.LandRoll * Mathf.SmoothStep(1f, 0f, share / 0.2f)
                    + gait.LeaveRoll * Mathf.Pow(Mathf.InverseLerp(0.5f, 1f, share), 1.6f);
                puppet.Foot(side, new Vector3(x, 0f, home + gait.Front - back * phase), roll, 4f);
                return;
            }

            float air = (phase - gait.Ground) / (1f - gait.Ground);
            Vector3 leaves = Puppet.AnkleFromSole(gait.LeaveRoll) + Vector3.forward * (gait.Front - back * gait.Ground);
            Vector3 lands = Puppet.AnkleFromSole(gait.LandRoll) + Vector3.forward * gait.Front;
            // It leaves and lands with the speed of the ground.
            float pull = -back * (1f - gait.Ground);
            float z = Hermite(leaves.z, pull * 0.6f, lands.z, pull, air);
            float bump = Mathf.Sin(Mathf.PI * air);
            float y = Mathf.Lerp(leaves.y, lands.y, Mathf.SmoothStep(0f, 1f, air)) + gait.Lift * bump * bump;
            float swing = air < 0.35f
                ? Mathf.Lerp(gait.LeaveRoll, gait.SwingRoll, Mathf.SmoothStep(0f, 1f, air / 0.35f))
                : Mathf.Lerp(gait.SwingRoll, gait.LandRoll, Mathf.SmoothStep(0f, 1f, (air - 0.35f) / 0.65f));
            var ankle = new Vector3(0f, y, z);
            ankle.y += Mathf.Max(0f, 0.015f * bump - Puppet.Lowest(ankle, swing));
            puppet.Foot(side, ankle - Puppet.AnkleFromSole(swing) + new Vector3(x, 0f, home), swing, 4f);
        }

        static float Hermite(float from, float fromSpeed, float to, float toSpeed, float t)
        {
            float t2 = t * t;
            float t3 = t2 * t;
            return (2f * t3 - 3f * t2 + 1f) * from + (t3 - 2f * t2 + t) * fromSpeed + (3f * t2 - 2f * t3) * to + (t3 - t2) * toSpeed;
        }

        /// <summary>The share of the clip where the left foot is furthest ahead. The new legs start there too.</summary>
        static float LeftFootInFront(Puppet puppet, AnimationClip clip)
        {
            const int samples = 120;
            // The main swing of both legs, which ignores the small moves.
            Vector2 wave = Vector2.zero;
            for (int i = 0; i < samples; i++)
            {
                puppet.Rest();
                puppet.Sample(clip, clip.length * i / samples);
                float ahead = puppet.Bone(HumanBodyBones.LeftFoot).position.z - puppet.Bone(HumanBodyBones.RightFoot).position.z;
                float angle = 2f * Mathf.PI * i / samples;
                wave += ahead * new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            }

            return Mathf.Repeat(Mathf.Atan2(wave.y, wave.x) / (2f * Mathf.PI), 1f);
        }

        /// <summary>Lifts one foot and then the other, to turn around on the spot.</summary>
        static void StepInPlace(Puppet puppet, float time)
        {
            float phase = time / BigFootMoves.StepCycle;
            float wave = Mathf.Sin(2f * Mathf.PI * phase);
            var pose = new Pose();
            // The left foot goes up first, so his weight goes to the right one.
            pose.Hips = new Vector3(0.09f * wave, -0.07f + 0.02f * Mathf.Abs(wave), 0f);
            pose.HipsTurn = new Vector3(2f, 0f, -3f * wave);
            pose.Chest = new Vector3(4f, 0f, 3f * wave);
            pose.LeftHand += new Vector3(0f, 0.03f * wave, 0.08f * wave);
            pose.RightHand += new Vector3(0f, -0.03f * wave, -0.08f * wave);
            float left = Mathf.Max(0f, wave);
            float right = Mathf.Max(0f, -wave);
            pose.LeftFoot = new Vector3(0f, 0.13f * left, 0f);
            pose.RightFoot = new Vector3(0f, 0.13f * right, 0f);
            pose.Rolls = new Vector2(12f * left, 12f * right);
            Apply(puppet, pose);
        }

        // --- Poses ---

        /// <summary>A whole pose. The numbers it starts with are how he stands, with his arms away from his belly.</summary>
        sealed record Pose
        {
            /// <summary>From where his hips are in the rest pose.</summary>
            public Vector3 Hips = new(0f, -0.035f, 0f);
            /// <summary>Degrees: forward, to the right, and leaning to the left.</summary>
            public Vector3 HipsTurn;
            public Vector3 Chest = new(3f, 0f, 0f);
            public Vector3 Head;
            public Vector3 LeftHand = new(-0.83f, 1.4f, 0.1f);
            public Vector3 RightHand = new(0.83f, 1.4f, 0.1f);
            public Vector3 LeftElbow = new(-0.8f, 0f, -1f);
            public Vector3 RightElbow = new(0.8f, 0f, -1f);
            /// <summary>The twist, the bend and the curl of the fingers. See <see cref="Puppet.Hand"/>.</summary>
            public Vector3 LeftGrip = new(35f, 0f, 0.3f);
            public Vector3 RightGrip = new(35f, 0f, 0.3f);
            /// <summary>From where each foot stands.</summary>
            public Vector3 LeftFoot;
            public Vector3 RightFoot;
            /// <summary>How much each heel goes up, in degrees.</summary>
            public Vector2 Rolls;

            public float[] ToArray() => new Vector3[] { Hips, HipsTurn, Chest, Head, LeftHand, RightHand, LeftElbow, RightElbow, LeftGrip,
                RightGrip, LeftFoot, RightFoot, Rolls }.SelectMany(one => new[] { one.x, one.y, one.z }).ToArray();

            public static Pose From(float[] v)
            {
                int next = 0;
                Vector3 Take() => new(v[next++], v[next++], v[next++]);
                return new Pose
                {
                    Hips = Take(), HipsTurn = Take(), Chest = Take(), Head = Take(), LeftHand = Take(), RightHand = Take(),
                    LeftElbow = Take(), RightElbow = Take(), LeftGrip = Take(), RightGrip = Take(), LeftFoot = Take(),
                    RightFoot = Take(), Rolls = Take(),
                };
            }
        }

        static void Apply(Puppet puppet, Pose pose)
        {
            Quaternion hips = Quaternion.Euler(pose.HipsTurn);
            puppet.Hips(pose.Hips, hips);
            puppet.Back(hips, Quaternion.Euler(pose.Chest), Quaternion.Euler(pose.Head));
            puppet.Foot(0, puppet.Stand(0) + pose.LeftFoot, pose.Rolls.x);
            puppet.Foot(1, puppet.Stand(1) + pose.RightFoot, pose.Rolls.y);
            puppet.Hand(0, pose.LeftHand, pose.LeftElbow, pose.LeftGrip.x, pose.LeftGrip.y, pose.LeftGrip.z);
            puppet.Hand(1, pose.RightHand, pose.RightElbow, pose.RightGrip.x, pose.RightGrip.y, pose.RightGrip.z);
        }

        static readonly Dictionary<object, float[][]> Numbers = new();

        /// <summary>Goes smoothly through the poses. It stops where it changes direction, so nothing swings too far.</summary>
        static Pose At((float time, Pose pose)[] keys, float time)
        {
            if (!Numbers.TryGetValue(keys, out float[][] values))
            {
                Numbers[keys] = values = keys.Select(one => one.pose.ToArray()).ToArray();
            }

            int next = 1;
            while (next < keys.Length - 1 && keys[next].time < time)
            {
                next++;
            }

            float span = keys[next].time - keys[next - 1].time;
            float share = Mathf.Clamp01((time - keys[next - 1].time) / span);
            var result = new float[values[0].Length];
            for (int i = 0; i < result.Length; i++)
            {
                result[i] = Hermite(values[next - 1][i], Slope(i, next - 1) * span, values[next][i], Slope(i, next) * span, share);
            }

            return Pose.From(result);

            float Slope(int channel, int key)
            {
                if (key == 0 || key == keys.Length - 1)
                {
                    return 0f;
                }

                float before = (values[key][channel] - values[key - 1][channel]) / (keys[key].time - keys[key - 1].time);
                float after = (values[key + 1][channel] - values[key][channel]) / (keys[key + 1].time - keys[key].time);
                return before * after <= 0f ? 0f : 2f * before * after / (before + after);
            }
        }

        static float Wave(float time, float length, float times = 1f, float shift = 0f) =>
            Mathf.Sin(2f * Mathf.PI * (time / length * times + shift));

        static Pose Idle(float time)
        {
            float breath = Wave(time, BigFootMoves.Idle, 2f);
            float sway = Wave(time, BigFootMoves.Idle);
            var pose = new Pose();
            pose.Hips += new Vector3(0.035f * sway, -0.008f - 0.008f * breath, 0f);
            pose.HipsTurn = new Vector3(0f, 0f, -1.2f * sway);
            pose.Chest += new Vector3(-1.8f * breath, 1.5f * sway, 1f * sway);
            pose.Head = new Vector3(1.2f * breath, 5f * Wave(time, BigFootMoves.Idle, 1f, 0.2f), -2.5f * sway);
            pose.LeftHand += new Vector3(-0.012f * breath, 0.014f * breath, 0.02f * sway);
            pose.RightHand += new Vector3(0.012f * breath, 0.014f * breath, -0.02f * sway);
            return pose;
        }

        /// <summary>A gentleman scratches his belly when nobody looks.</summary>
        static Pose Scratch(float time)
        {
            var stand = new Pose();
            Pose belly = stand with
            {
                Hips = new Vector3(-0.05f, -0.04f, 0f),
                HipsTurn = new Vector3(-3f, 0f, 2f),
                Chest = new Vector3(-6f, -4f, -2f),
                Head = new Vector3(-8f, 14f, 9f),
                RightHand = new Vector3(0.52f, 1.36f, 0.72f),
                RightElbow = new Vector3(1f, 0.1f, 0f),
                RightGrip = new Vector3(-20f, 10f, 0.45f),
            };
            float reach = Mathf.SmoothStep(0f, 1f, time / 0.5f) * Mathf.SmoothStep(1f, 0f, (time - 2.2f) / (BigFootMoves.Scratch - 2.2f));
            Pose pose = Mix(stand, belly, reach);
            float share = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 0.7f, time)) * Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(1.9f, 2.2f, time));
            float rub = Mathf.Sin((time - 0.5f) * 2f * Mathf.PI * 2.6f) * share;
            pose.RightHand += new Vector3(-0.05f * rub, 0.09f * rub, 0f);
            pose.RightGrip += new Vector3(0f, -14f * rub, 0f);
            pose.Head += new Vector3(0f, 0f, 1.5f * rub);
            return pose;
        }

        static Pose Mix(Pose from, Pose to, float share)
        {
            float[] a = from.ToArray();
            float[] b = to.ToArray();
            return Pose.From(a.Select((value, i) => Mathf.Lerp(value, b[i], share)).ToArray());
        }

        /// <summary>Sniffs the air to one side and to the other.</summary>
        static Pose Search(float time)
        {
            float side = Wave(time, BigFootMoves.Search);
            // Stays a while on each side.
            float look = Mathf.Clamp(side * 1.5f, -1f, 1f);
            float sniff = Mathf.Max(0f, Wave(time, BigFootMoves.Search, 14f)) * Mathf.InverseLerp(0.6f, 0.95f, Mathf.Abs(side));
            return new Pose
            {
                Hips = new Vector3(0.1f * look, -0.12f, -0.03f),
                HipsTurn = new Vector3(8f, 10f * look, -2f * look),
                Chest = new Vector3(20f - 3f * sniff, 26f * look, 0f),
                Head = new Vector3(-6f - 9f * sniff, 52f * look, 6f * look),
                LeftHand = new Vector3(-0.92f, 1.45f + 0.05f * look, 0.34f + 0.1f * look),
                RightHand = new Vector3(0.92f, 1.45f - 0.05f * look, 0.34f - 0.1f * look),
                LeftElbow = new Vector3(-1f, 0.2f, -0.5f),
                RightElbow = new Vector3(1f, 0.2f, -0.5f),
                LeftGrip = new Vector3(-20f, 25f, 0.1f),
                RightGrip = new Vector3(-20f, 25f, 0.1f),
                Rolls = new Vector2(Mathf.Max(0f, look) * 14f, Mathf.Max(0f, -look) * 14f),
            };
        }

        static readonly (float, Pose)[] Notice =
        {
            (0f, new Pose()),
            (0.16f, new Pose
            {
                Hips = new Vector3(0f, -0.24f, -0.04f), HipsTurn = new Vector3(10f, 0f, 0f), Chest = new Vector3(16f, 0f, 0f),
                Head = new Vector3(-8f, 0f, 0f), LeftHand = new Vector3(-0.85f, 1.3f, -0.05f), RightHand = new Vector3(0.85f, 1.3f, -0.05f),
            }),
            (0.4f, new Pose
            {
                Hips = new Vector3(0f, 0.3f, 0f), HipsTurn = new Vector3(-6f, 0f, 0f), Chest = new Vector3(-12f, 0f, 0f),
                Head = new Vector3(-4f, 0f, 0f), LeftHand = new Vector3(-1.05f, 2.85f, 0.15f), RightHand = new Vector3(1.05f, 2.85f, 0.15f),
                LeftElbow = new Vector3(-1f, -0.4f, 0f), RightElbow = new Vector3(1f, -0.4f, 0f),
                LeftGrip = new Vector3(40f, 25f, 0f), RightGrip = new Vector3(40f, 25f, 0f),
                LeftFoot = new Vector3(-0.08f, 0.3f, 0f), RightFoot = new Vector3(0.08f, 0.3f, 0f), Rolls = new Vector2(28f, 28f),
            }),
            (0.62f, new Pose
            {
                Hips = new Vector3(0f, -0.2f, 0f), HipsTurn = new Vector3(10f, 0f, 0f), Chest = new Vector3(18f, 0f, 0f),
                Head = new Vector3(-2f, 0f, 0f), LeftHand = new Vector3(-1.0f, 1.75f, 0.45f), RightHand = new Vector3(1.0f, 1.75f, 0.45f),
                LeftElbow = new Vector3(-1f, 0.3f, -0.4f), RightElbow = new Vector3(1f, 0.3f, -0.4f),
                LeftGrip = new Vector3(0f, 0f, 0.7f), RightGrip = new Vector3(0f, 0f, 0.7f),
            }),
            (BigFootMoves.Notice, new Pose
            {
                Hips = new Vector3(0f, -0.14f, 0.04f), HipsTurn = new Vector3(14f, 0f, 0f), Chest = new Vector3(26f, 0f, 0f),
                Head = new Vector3(0f, 0f, 0f), LeftHand = new Vector3(-0.95f, 1.45f, 0.5f), RightHand = new Vector3(0.95f, 1.45f, 0.1f),
                LeftElbow = new Vector3(-1f, 0.2f, -0.6f), RightElbow = new Vector3(1f, 0.2f, -0.6f),
                LeftGrip = new Vector3(0f, 0f, 0.8f), RightGrip = new Vector3(0f, 0f, 0.8f),
            }),
        };

        /// <summary>The cup is in his right hand, and his left one points at the victim first.</summary>
        static readonly (float, Pose)[] Throw = MakeThrow();

        static (float, Pose)[] MakeThrow()
        {
            var step = new Vector3(0f, 0f, 0.34f);
            var back = new Pose
            {
                Hips = new Vector3(0.1f, -0.1f, -0.08f), HipsTurn = new Vector3(-3f, 24f, 0f), Chest = new Vector3(-10f, 48f, -4f),
                Head = new Vector3(-2f, 6f, 0f),
                LeftHand = new Vector3(-0.4f, 1.84f, 0.84f), RightHand = new Vector3(0.62f, 2.42f, -0.68f),
                LeftElbow = new Vector3(-1f, -0.5f, 0f), RightElbow = new Vector3(1f, -0.4f, -0.2f),
                LeftGrip = new Vector3(0f, 10f, 0f), RightGrip = new Vector3(20f, 35f, 0.55f),
                LeftFoot = step,
            };
            Pose furthest = back with
            {
                Hips = new Vector3(0.12f, -0.14f, -0.12f), Chest = new Vector3(-14f, 54f, -6f),
                LeftHand = new Vector3(-0.44f, 1.9f, 0.84f), RightHand = new Vector3(0.56f, 2.5f, -0.76f),
            };
            var release = new Pose
            {
                Hips = new Vector3(-0.08f, -0.1f, 0.14f), HipsTurn = new Vector3(6f, -8f, 0f), Chest = new Vector3(14f, -14f, 6f),
                Head = new Vector3(0f, 0f, 0f),
                LeftHand = new Vector3(-0.95f, 1.75f, 0.3f), RightHand = new Vector3(0.42f, 2.62f, 0.66f),
                LeftElbow = new Vector3(-1f, 0f, -0.6f), RightElbow = new Vector3(1f, 0.6f, 0.3f),
                LeftGrip = new Vector3(0f, 0f, 0.3f), RightGrip = new Vector3(10f, 5f, 0.2f),
                LeftFoot = step, Rolls = new Vector2(0f, 22f),
            };
            var through = new Pose
            {
                Hips = new Vector3(-0.1f, -0.2f, 0.18f), HipsTurn = new Vector3(14f, -20f, 0f), Chest = new Vector3(34f, -40f, 4f),
                Head = new Vector3(4f, -2f, 0f),
                LeftHand = new Vector3(-0.95f, 1.55f, -0.45f), RightHand = new Vector3(0.08f, 1.5f, 1.22f),
                LeftElbow = new Vector3(-1f, 0.4f, -0.4f), RightElbow = new Vector3(1f, 0.5f, 0.3f),
                LeftGrip = new Vector3(0f, 0f, 0.3f), RightGrip = new Vector3(0f, -15f, 0.15f),
                LeftFoot = step, Rolls = new Vector2(0f, 40f),
            };
            return new[]
            {
                (0f, new Pose()),
                (0.13f, new Pose
                {
                    Hips = new Vector3(0.09f, -0.09f, 0f), HipsTurn = new Vector3(0f, 9f, 0f), Chest = new Vector3(0f, 18f, 0f),
                    LeftHand = new Vector3(-0.8f, 1.6f, 0.5f), RightHand = new Vector3(1.0f, 1.65f, -0.2f),
                    LeftFoot = new Vector3(0f, 0.1f, 0.2f), Rolls = new Vector2(8f, 0f), RightGrip = new Vector3(0f, 0f, 0.55f),
                }),
                (0.32f, back),
                (0.56f, furthest),
                (BigFootMoves.ThrowRelease, release),
                (0.86f, through),
                (1.08f, through with { Hips = new Vector3(-0.09f, -0.18f, 0.16f), Chest = new Vector3(30f, -34f, 3f) }),
                // Around his belly, not through it.
                (1.22f, new Pose
                {
                    Hips = new Vector3(-0.02f, -0.13f, 0.1f), HipsTurn = new Vector3(6f, -9f, 0f), Chest = new Vector3(18f, -20f, 1f),
                    LeftHand = new Vector3(-0.9f, 1.48f, -0.18f), RightHand = new Vector3(0.82f, 1.62f, 0.78f),
                    RightElbow = new Vector3(1f, 0.3f, -0.3f), LeftFoot = new Vector3(0f, 0.04f, 0.27f), Rolls = new Vector2(4f, 16f),
                }),
                (1.36f, new Pose
                {
                    Hips = new Vector3(0.05f, -0.08f, 0.04f), Chest = new Vector3(8f, -6f, 0f),
                    LeftFoot = new Vector3(0f, 0.09f, 0.14f), Rolls = new Vector2(8f, 0f),
                }),
                (BigFootMoves.Throw, new Pose()),
            };
        }

        /// <summary>His right foot goes up high, comes down on the photo and grinds it into the ground.</summary>
        static readonly (float, Pose)[] Stomp = MakeStomp();

        static (float, Pose)[] MakeStomp()
        {
            var raised = new Pose
            {
                Hips = new Vector3(-0.16f, -0.05f, -0.04f), HipsTurn = new Vector3(-8f, 0f, 5f), Chest = new Vector3(4f, 0f, 4f),
                Head = new Vector3(20f, 0f, 0f), LeftHand = new Vector3(-1.0f, 2.35f, 0.25f), RightHand = new Vector3(1.0f, 2.35f, 0.25f),
                LeftElbow = new Vector3(-1f, -0.5f, 0f), RightElbow = new Vector3(1f, -0.5f, 0f),
                LeftGrip = new Vector3(0f, 0f, 0.9f), RightGrip = new Vector3(0f, 0f, 0.9f),
                RightFoot = new Vector3(0f, 0.5f, 0.26f), Rolls = new Vector2(0f, -8f),
            };
            var hit = new Pose
            {
                Hips = new Vector3(0.05f, -0.2f, 0.1f), HipsTurn = new Vector3(10f, 0f, -3f), Chest = new Vector3(24f, 0f, -4f),
                Head = new Vector3(30f, 0f, 0f), LeftHand = new Vector3(-1.0f, 1.4f, -0.1f), RightHand = new Vector3(1.0f, 1.4f, -0.1f),
                LeftGrip = new Vector3(0f, 0f, 0.9f), RightGrip = new Vector3(0f, 0f, 0.9f),
                RightFoot = new Vector3(0f, 0f, 0.36f),
            };
            Pose Grind(float side) => hit with
            {
                Hips = new Vector3(0.05f + 0.05f * side, -0.17f, 0.1f), HipsTurn = new Vector3(10f, 12f * side, -3f),
                Chest = new Vector3(22f, 16f * side, -4f),
            };
            return new[]
            {
                (0f, new Pose()),
                (0.3f, raised),
                (0.48f, raised with { RightFoot = new Vector3(0f, 0.6f, 0.3f), Head = new Vector3(24f, 0f, 0f) }),
                (BigFootMoves.StompHit, hit),
                (0.8f, Grind(1f)),
                (0.98f, Grind(-1f)),
                (1.14f, Grind(0.6f)),
                (1.32f, new Pose
                {
                    Hips = new Vector3(-0.07f, -0.08f, 0.04f), Chest = new Vector3(8f, 0f, 0f), Head = new Vector3(10f, 0f, 0f),
                    RightFoot = new Vector3(0f, 0.09f, 0.18f), Rolls = new Vector2(0f, 8f),
                }),
                (BigFootMoves.Stomp, new Pose()),
            };
        }

        /// <summary>Two jumps of joy, then he shows his muscles and wiggles his hips.</summary>
        static readonly (float, Pose)[] Celebrate = MakeCelebrate();

        static (float, Pose)[] MakeCelebrate()
        {
            var crouch = new Pose
            {
                Hips = new Vector3(0f, -0.26f, -0.03f), HipsTurn = new Vector3(8f, 0f, 0f), Chest = new Vector3(18f, 0f, 0f),
                Head = new Vector3(-10f, 0f, 0f), LeftHand = new Vector3(-0.95f, 1.35f, -0.15f), RightHand = new Vector3(0.95f, 1.35f, -0.15f),
                LeftGrip = new Vector3(0f, 0f, 0.8f), RightGrip = new Vector3(0f, 0f, 0.8f),
            };
            var jump = new Pose
            {
                Hips = new Vector3(0f, 0.4f, 0f), HipsTurn = new Vector3(-5f, 0f, 0f), Chest = new Vector3(-12f, 0f, 0f),
                Head = new Vector3(-20f, 0f, 0f), LeftHand = new Vector3(-0.72f, 3.28f, 0.05f), RightHand = new Vector3(0.72f, 3.28f, 0.05f),
                LeftElbow = new Vector3(-1f, 0f, 0f), RightElbow = new Vector3(1f, 0f, 0f),
                LeftGrip = new Vector3(20f, 12f, 0f), RightGrip = new Vector3(20f, 12f, 0f),
                LeftFoot = new Vector3(-0.1f, 0.42f, -0.1f), RightFoot = new Vector3(0.1f, 0.42f, -0.1f), Rolls = new Vector2(35f, 35f),
            };
            Pose land = crouch with
            {
                Chest = new Vector3(8f, 0f, 0f), Head = new Vector3(-12f, 0f, 0f),
                LeftHand = new Vector3(-0.98f, 2.45f, 0.1f), RightHand = new Vector3(0.98f, 2.45f, 0.1f),
                LeftElbow = new Vector3(-1f, -0.6f, 0f), RightElbow = new Vector3(1f, -0.6f, 0f),
                LeftGrip = new Vector3(20f, 0f, 0.15f), RightGrip = new Vector3(20f, 0f, 0.15f),
            };
            return new[]
            {
                (0f, new Pose()), (0.2f, crouch), (0.46f, jump), (0.7f, land), (0.94f, jump), (1.18f, land),
                (1.42f, Flex(1f)), (1.68f, Flex(-1f)), (1.94f, Flex(1f)), (2.2f, Flex(-1f)), (2.46f, Flex(1f)), (2.72f, Flex(-1f)),
                (3.1f, Flex(0f)), (BigFootMoves.Celebrate, new Pose()),
            };

            static Pose Flex(float side) => new()
            {
                Hips = new Vector3(0.17f * side, -0.12f, 0f), HipsTurn = new Vector3(0f, -10f * side, -8f * side),
                Chest = new Vector3(-9f, 6f * side, 6f * side), Head = new Vector3(-9f, 8f * side, -9f * side),
                LeftHand = new Vector3(-0.93f + 0.05f * side, 2.52f - 0.07f * side, 0.12f),
                RightHand = new Vector3(0.93f + 0.05f * side, 2.52f + 0.07f * side, 0.12f),
                LeftElbow = new Vector3(-1f, -0.9f, 0f), RightElbow = new Vector3(1f, -0.9f, 0f),
                LeftGrip = new Vector3(-75f, 0f, 0.6f), RightGrip = new Vector3(-75f, 0f, 0.6f),
                Rolls = new Vector2(Mathf.Max(0f, side) * 20f, Mathf.Max(0f, -side) * 20f),
            };
        }
    }
}
