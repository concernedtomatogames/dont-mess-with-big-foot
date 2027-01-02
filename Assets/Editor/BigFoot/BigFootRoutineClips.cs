using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DontMess.Editor
{
    /// <summary>
    /// The animations of his daily routine. All of them repeat without a seam. What he holds isn't here: the cup is in the game
    /// already, and a watering can and something to stir with still need a model.
    /// </summary>
    public static partial class BigFootClips
    {
        static void MakeRoutine(Puppet puppet)
        {
            Make(puppet, "Water", BigFootMoves.Water, true, time => Apply(puppet, Water(time)));
            Make(puppet, "Yogurt", BigFootMoves.Yogurt, true, time => Apply(puppet, MakeYogurt(time)));
            Make(puppet, "Dance", BigFootMoves.Dance, true, time => Apply(puppet, Dance(time)));
            foreach ((string name, (float, Pose)[] keys) in new[] { ("Berries", BerryKeys()), ("Honey", HoneyKeys()), ("Mushrooms", MushroomKeys()) })
            {
                Make(puppet, name, BigFootMoves.Gather, true, time => Apply(puppet, Gather(keys, time)));
            }

            Make(puppet, "WashFeet", BigFootMoves.WashFeet, true, time => Apply(puppet, WashFeet(time)));
            Make(puppet, "SkipStone", BigFootMoves.SkipStone, true, time => Apply(puppet, At(SkipStoneKeys, time)));

            float seat = SeatHeight(puppet);
            Make(puppet, "WatchTv", BigFootMoves.WatchTv, true, time => Sit(puppet, seat, WatchTv(time)));
            Make(puppet, "Sleep", BigFootMoves.Sleep, true, time => Sit(puppet, seat, Sleep(time)));
        }

        /// <summary>Goes from 0 to 1 and back between two moments.</summary>
        static float During(float time, float from, float to, float blend = 0.35f) =>
            Mathf.SmoothStep(0f, 1f, (time - from) / blend) * Mathf.SmoothStep(1f, 0f, (time - to + blend) / blend);

        /// <summary>Pours from one side of the bed to the other, very carefully, with a hand on his hip.</summary>
        static Pose Water(float time)
        {
            float side = Wave(time, BigFootMoves.Water);
            float drops = Wave(time, BigFootMoves.Water, 12f);
            return new Pose
            {
                Hips = new Vector3(0.07f * side, -0.09f, -0.02f),
                HipsTurn = new Vector3(8f, 6f * side, -2f * side),
                Chest = new Vector3(18f, 15f * side, 3f * side),
                Head = new Vector3(26f, 22f * side, -7f),
                LeftHand = new Vector3(-0.8f, 1.18f, 0.02f),
                LeftElbow = new Vector3(-1f, 0.1f, -0.4f),
                LeftGrip = new Vector3(20f, 25f, 0.7f),
                RightHand = new Vector3(0.36f + 0.24f * side, 1.46f + 0.02f * drops, 0.95f - 0.05f * side * side),
                RightElbow = new Vector3(0.5f, -1f, 0f),
                RightGrip = new Vector3(-10f, -24f + 7f * drops, 0.85f),
                Rolls = new Vector2(10f * Mathf.Max(0f, side), 10f * Mathf.Max(0f, -side)),
            };
        }

        /// <summary>
        /// Stirs the bucket, fills a cup at the tap and tastes it. The moments are in <see cref="BigFootMoves"/>, because the cup
        /// comes and goes with them.
        /// </summary>
        static Pose MakeYogurt(float time)
        {
            const float tap = BigFootMoves.YogurtCup;
            const float full = BigFootMoves.YogurtFull;
            const float tasted = BigFootMoves.YogurtTasted;
            Pose pose = At(YogurtKeys, time);

            // The hand goes around in the bucket, and his whole body with it.
            float stirs = During(time, 0.2f, tap - 0.35f);
            float around = time * 2f * Mathf.PI * 1.6f;
            pose.RightHand += stirs * new Vector3(0.1f * Mathf.Cos(around), 0f, 0.08f * Mathf.Sin(around));
            pose.Hips += stirs * new Vector3(0.03f * Mathf.Cos(around), 0f, 0.02f * Mathf.Sin(around));
            pose.Chest += stirs * new Vector3(0f, 0f, 3f * Mathf.Cos(around));

            // He licks his lips, and it is good.
            float likes = During(time, full + 1.9f, tasted, 0.3f);
            pose.Head += likes * new Vector3(0f, 0f, 9f * Mathf.Sin((time - full) * 2f * Mathf.PI * 1.8f));
            pose.Hips += likes * new Vector3(0.05f * Mathf.Sin((time - full) * 2f * Mathf.PI * 1.8f), 0f, 0f);
            return pose;
        }

        // --- At the lake ---

        /// <summary>He lifts one foot out of the water, scrubs it, and then the other one.</summary>
        static Pose WashFeet(float time)
        {
            const float half = BigFootMoves.WashFeet / 2f;
            bool isRight = time >= half;
            float own = isRight ? time - half : time;
            float up = During(own, 0.1f, half - 0.1f, 0.55f);
            float scrubs = During(own, 0.55f, half - 0.55f, 0.25f) * Mathf.Sin((own - 0.55f) * 2f * Mathf.PI * 2.5f);
            // 1 for the right foot, which is on his right.
            float side = isRight ? 1f : -1f;
            var scrubbing = new Vector3(side * 0.5f, 1.02f + 0.07f * scrubs, 1f + 0.06f * scrubs);
            var balancing = new Vector3(-side * 1.02f, 1.75f, 0.2f);
            var foot = new Vector3(side * 0.04f, 0.4f, 0.42f);
            var still = new Pose();
            Pose washing = still with
            {
                Hips = new Vector3(-side * 0.16f, -0.1f, -0.12f), HipsTurn = new Vector3(8f, 0f, side * 4f), Chest = new Vector3(26f, side * 10f, 0f),
                Head = new Vector3(26f, side * 10f, side * -5f),
                LeftHand = isRight ? balancing : scrubbing, RightHand = isRight ? scrubbing : balancing,
                LeftElbow = new Vector3(-1f, 0.2f, -0.2f), RightElbow = new Vector3(1f, 0.2f, -0.2f),
                LeftGrip = new Vector3(0f, 15f, 0.3f), RightGrip = new Vector3(0f, 15f, 0.3f),
                LeftFoot = isRight ? Vector3.zero : foot, RightFoot = isRight ? foot : Vector3.zero,
                Rolls = isRight ? new Vector2(0f, -14f + 8f * scrubs) : new Vector2(-14f + 8f * scrubs, 0f),
            };
            return Mix(still, washing, up);
        }

        static readonly (float, Pose)[] SkipStoneKeys = MakeSkipStone();

        /// <summary>From the side and low, as it has to be, and then he watches it with a hand on his hip.</summary>
        static (float, Pose)[] MakeSkipStone()
        {
            var looks = new Pose
            {
                Hips = new Vector3(0f, -0.06f, 0f), Chest = new Vector3(8f, 6f, 0f), Head = new Vector3(20f, 12f, 0f),
                RightHand = new Vector3(0.5f, 1.6f, 0.9f), RightElbow = new Vector3(1f, -0.3f, 0f), RightGrip = new Vector3(-60f, 10f, 0.7f),
            };
            var back = new Pose
            {
                Hips = new Vector3(0.12f, -0.2f, -0.06f), HipsTurn = new Vector3(6f, 24f, -4f), Chest = new Vector3(14f, 44f, -10f), Head = new Vector3(4f, -40f, 4f),
                LeftHand = new Vector3(-0.66f, 1.6f, 0.8f), LeftElbow = new Vector3(-1f, 0f, 0f),
                RightHand = new Vector3(1.15f, 1.25f, -0.45f), RightElbow = new Vector3(1f, 0f, -0.6f), RightGrip = new Vector3(20f, 30f, 0.7f),
                LeftFoot = new Vector3(0f, 0f, 0.3f),
            };
            var release = new Pose
            {
                Hips = new Vector3(-0.08f, -0.24f, 0.12f), HipsTurn = new Vector3(10f, -14f, -4f), Chest = new Vector3(20f, -18f, -10f), Head = new Vector3(0f, 14f, 4f),
                LeftHand = new Vector3(-1f, 1.5f, -0.1f),
                RightHand = new Vector3(0.9f, 1.1f, 0.95f), RightElbow = new Vector3(1f, 0f, -0.3f), RightGrip = new Vector3(0f, -10f, 0.2f),
                LeftFoot = new Vector3(0f, 0f, 0.3f), Rolls = new Vector2(0f, 24f),
            };
            Pose through = release with
            {
                HipsTurn = new Vector3(10f, -26f, -2f), Chest = new Vector3(20f, -36f, -4f), Head = new Vector3(0f, 36f, 2f),
                RightHand = new Vector3(0.2f, 1.5f, 1.2f), RightElbow = new Vector3(1f, 0.3f, 0.2f),
            };
            var watches = new Pose
            {
                Hips = new Vector3(0f, -0.05f, 0f), Chest = new Vector3(-3f, 0f, 0f), Head = new Vector3(-4f, 0f, 6f),
                LeftHand = new Vector3(-0.8f, 1.18f, 0.02f), LeftElbow = new Vector3(-1f, 0.1f, -0.4f), LeftGrip = new Vector3(20f, 25f, 0.7f),
            };
            return new[]
            {
                (0f, looks), (0.3f, looks), (0.85f, back), (1f, back), (BigFootMoves.SkipRelease, release), (1.45f, through), (2f, watches),
                (2.9f, watches), (BigFootMoves.SkipStone, looks),
            };
        }

        // --- What he gathers ---

        // One goes to the other hand, for the yogurt, and the next one to his mouth.
        const float Keeps = 1.75f;
        const float PicksAgain = 2.75f;
        const float Eats = 4.1f;
        const float Eaten = 5.2f;

        /// <summary>He likes it so much that he chews with his whole head.</summary>
        static Pose Gather((float, Pose)[] keys, float time)
        {
            Pose pose = At(keys, time);
            float likes = During(time, Eats + 0.15f, Eaten + 0.15f, 0.25f);
            float chews = Mathf.Sin((time - Eats) * 2f * Mathf.PI * 2.6f);
            pose.Head += likes * new Vector3(5f * chews, 0f, 4f * Mathf.Sin((time - Eats) * 2f * Mathf.PI * 1.3f));
            pose.Hips += likes * new Vector3(0f, -0.012f * chews, 0f);
            return pose;
        }

        /// <summary>Reaches, pulls, keeps it, reaches again, pulls, and eats that one.</summary>
        static (float, Pose)[] GatherKeys(Pose reach, Pose pull, Pose keep, Pose reachAgain, Pose pullAgain, Pose eat) => new[]
        {
            (0f, reach), (0.55f, reach), (0.85f, pull), (Keeps, keep), (Keeps + 0.25f, keep), (PicksAgain, reachAgain), (PicksAgain + 0.4f, reachAgain),
            (PicksAgain + 0.7f, pullAgain), (Eats, eat), (Eaten, eat), (BigFootMoves.Gather, reach),
        };

        /// <summary>With his mouth full and his other hand against his belly, where he keeps the rest.</summary>
        static Pose Eat() => new()
        {
            Hips = new Vector3(0f, -0.05f, -0.03f), HipsTurn = new Vector3(-1f, 0f, 0f), Chest = new Vector3(-4f, 4f, 0f), Head = new Vector3(-8f, 0f, 0f),
            LeftHand = new Vector3(-0.42f, 1.34f, 0.92f), LeftElbow = new Vector3(-1f, 0.1f, 0f), LeftGrip = new Vector3(-60f, -10f, 0.45f),
            RightHand = new Vector3(0.34f, 2.12f, 0.74f), RightElbow = new Vector3(0.9f, -1f, 0f), RightGrip = new Vector3(-60f, 15f, 0.6f),
        };

        /// <summary>Very carefully, with two fingers, from a bush as high as his belly.</summary>
        static (float, Pose)[] BerryKeys()
        {
            Pose eat = Eat();
            Pose reach = eat with
            {
                Hips = new Vector3(0.03f, -0.12f, -0.02f), HipsTurn = new Vector3(12f, -4f, 0f), Chest = new Vector3(26f, -8f, 0f), Head = new Vector3(26f, 10f, 0f),
                RightHand = new Vector3(0.36f, 1.12f, 1.2f), RightElbow = new Vector3(1f, 0.2f, 0f), RightGrip = new Vector3(0f, 12f, 0.35f),
            };
            Pose pull = reach with { Chest = new Vector3(19f, -4f, 0f), RightHand = new Vector3(0.44f, 1.3f, 1.04f), RightGrip = new Vector3(0f, 10f, 0.75f) };
            Pose keep = reach with
            {
                HipsTurn = new Vector3(5f, 0f, 0f), Chest = new Vector3(10f, 0f, 0f), Head = new Vector3(30f, -12f, 0f),
                RightHand = new Vector3(0.24f, 1.62f, 1.1f), RightGrip = new Vector3(20f, -10f, 0.5f),
            };
            Pose again = reach with
            {
                Hips = new Vector3(0.1f, -0.16f, -0.02f), HipsTurn = new Vector3(13f, 8f, 0f), Chest = new Vector3(28f, 12f, 0f), Head = new Vector3(28f, 24f, 0f),
                RightHand = new Vector3(0.66f, 0.96f, 1.12f),
            };
            Pose pullAgain = again with { Chest = new Vector3(20f, 8f, 0f), RightHand = new Vector3(0.64f, 1.22f, 1.0f), RightGrip = new Vector3(0f, 10f, 0.75f) };
            return GatherKeys(reach, pull, keep, again, pullAgain, eat);
        }

        /// <summary>One hand holds the hive, and the other one goes in and comes out full of honey.</summary>
        static (float, Pose)[] HoneyKeys()
        {
            Pose holds = Eat() with
            {
                LeftHand = new Vector3(-0.5f, 1.3f, 1.04f), LeftElbow = new Vector3(-1f, 0.2f, 0f), LeftGrip = new Vector3(0f, 20f, 0.3f),
            };
            Pose reach = holds with
            {
                Hips = new Vector3(0f, -0.14f, 0f), HipsTurn = new Vector3(13f, -3f, 0f), Chest = new Vector3(27f, -8f, 0f), Head = new Vector3(24f, 6f, 8f),
                RightHand = new Vector3(0.16f, 1.02f, 1.24f), RightElbow = new Vector3(1f, 0.5f, 0f), RightGrip = new Vector3(0f, 0f, 0.3f),
            };
            // It is very sticky.
            Pose pull = reach with
            {
                Hips = new Vector3(0f, -0.08f, -0.08f), HipsTurn = new Vector3(4f, 0f, 0f), Chest = new Vector3(10f, 3f, 0f), Head = new Vector3(18f, 8f, -6f),
                RightHand = new Vector3(0.34f, 1.34f, 0.98f), RightGrip = new Vector3(-40f, 5f, 0.45f),
            };
            Pose looks = pull with { Chest = new Vector3(3f, 2f, 0f), Head = new Vector3(6f, 8f, 6f), RightHand = new Vector3(0.4f, 1.84f, 0.88f) };
            Pose again = reach with { Chest = new Vector3(29f, -10f, 0f), RightHand = new Vector3(0.1f, 0.94f, 1.24f) };
            Pose eat = holds with { Chest = new Vector3(-2f, 4f, 0f), LeftHand = new Vector3(-0.56f, 1.36f, 0.98f) };
            return GatherKeys(reach, pull, looks, again, pull, eat);
        }

        /// <summary>His belly is in the way, so he bends down with a hand on his knee.</summary>
        static (float, Pose)[] MushroomKeys()
        {
            Pose eat = Eat();
            Pose reach = eat with
            {
                Hips = new Vector3(0f, -0.34f, -0.3f), HipsTurn = new Vector3(30f, 0f, 0f), Chest = new Vector3(56f, 4f, 0f), Head = new Vector3(40f, 4f, 0f),
                LeftHand = new Vector3(-0.72f, 0.82f, 0.62f), LeftElbow = new Vector3(-1f, 0.4f, 0f), LeftGrip = new Vector3(0f, 25f, 0.35f),
                RightHand = new Vector3(0.24f, 0.52f, 1.12f), RightElbow = new Vector3(1f, 0.3f, 0f), RightGrip = new Vector3(0f, 5f, 0.35f),
            };
            Pose pull = reach with
            {
                Hips = new Vector3(0f, -0.28f, -0.27f), Chest = new Vector3(47f, 6f, 0f), RightHand = new Vector3(0.3f, 0.78f, 1.1f), RightGrip = new Vector3(0f, 5f, 0.8f),
            };
            Pose smells = eat with
            {
                Hips = new Vector3(0f, -0.1f, -0.06f), HipsTurn = new Vector3(6f, 0f, 0f), Chest = new Vector3(8f, 2f, 0f), Head = new Vector3(14f, 6f, 5f),
                LeftHand = new Vector3(-0.78f, 1.2f, 0.4f), RightHand = new Vector3(0.38f, 1.86f, 0.86f),
            };
            Pose again = reach with { Chest = new Vector3(56f, 14f, 0f), Head = new Vector3(40f, 16f, 0f), RightHand = new Vector3(0.46f, 0.5f, 1.08f) };
            Pose pullAgain = pull with { Chest = new Vector3(47f, 12f, 0f), RightHand = new Vector3(0.46f, 0.78f, 1.06f) };
            return GatherKeys(reach, pull, smells, again, pullAgain, eat with { LeftHand = new Vector3(-0.8f, 1.2f, 0.36f), LeftGrip = new Vector3(20f, 25f, 0.5f) });
        }

        static readonly (float, Pose)[] YogurtKeys = MakeYogurtKeys();

        static (float, Pose)[] MakeYogurtKeys()
        {
            const float tap = BigFootMoves.YogurtCup;
            const float full = BigFootMoves.YogurtFull;
            var stir = new Pose
            {
                Hips = new Vector3(0f, -0.11f, 0.02f), HipsTurn = new Vector3(12f, 0f, 0f), Chest = new Vector3(24f, -6f, 0f),
                Head = new Vector3(28f, 4f, 0f),
                LeftHand = new Vector3(-0.66f, 1.12f, 0.86f), LeftElbow = new Vector3(-1f, 0.2f, -0.2f), LeftGrip = new Vector3(0f, 25f, 0.2f),
                RightHand = new Vector3(0.21f, 1.4f, 1.06f), RightElbow = new Vector3(1f, 0.3f, 0f), RightGrip = new Vector3(0f, -48f, 0.35f),
            };
            // The cup under the tap, and the other hand on its handle.
            Pose fill = stir with
            {
                Chest = new Vector3(20f, 10f, 0f), Head = new Vector3(18f, 8f, -6f),
                LeftHand = new Vector3(-0.02f, 1.98f, 0.94f), LeftElbow = new Vector3(-1f, -0.5f, 0f), LeftGrip = new Vector3(0f, -10f, 0.75f),
                RightHand = new Vector3(0.3f, 1.42f, 0.9f), RightElbow = new Vector3(0.4f, -1f, 0f), RightGrip = new Vector3(-80f, 5f, 0.35f),
            };
            Pose pull = fill with { LeftHand = new Vector3(-0.02f, 1.8f, 0.92f), Head = new Vector3(24f, 8f, -9f) };
            var lift = new Pose
            {
                Hips = new Vector3(0f, -0.05f, -0.03f), HipsTurn = new Vector3(-2f, 0f, 0f), Chest = new Vector3(-3f, 0f, 0f), Head = new Vector3(4f, 6f, 5f),
                LeftHand = new Vector3(-1.11f, 1.38f, 0.18f), LeftElbow = new Vector3(-1f, 0.1f, -0.4f), LeftGrip = new Vector3(20f, 25f, 0.6f),
                RightHand = new Vector3(0.46f, 1.92f, 0.72f), RightElbow = new Vector3(0.8f, -1f, 0f), RightGrip = new Vector3(-70f, 35f, 0.35f),
            };
            Pose drink = lift with
            {
                Chest = new Vector3(-10f, 0f, 0f), Head = new Vector3(-22f, 4f, 0f), RightHand = new Vector3(0.4f, 2.2f, 0.66f),
                RightGrip = new Vector3(-70f, 10f, 0.35f),
            };
            Pose enjoy = lift with { Head = new Vector3(-8f, 0f, 0f), RightHand = new Vector3(0.62f, 1.8f, 0.72f), LeftHand = new Vector3(-0.66f, 1.54f, 0.8f) };
            // The left hand goes around his belly on its way down from the tap.
            Pose around = fill with
            {
                Hips = new Vector3(0f, -0.08f, 0f), HipsTurn = new Vector3(5f, 0f, 0f), Chest = new Vector3(8f, 5f, 0f),
                LeftHand = new Vector3(-0.8f, 1.8f, 0.95f), LeftGrip = new Vector3(10f, 5f, 0.6f),
                RightHand = new Vector3(0.38f, 1.68f, 0.86f), RightElbow = new Vector3(0.6f, -1f, 0f), RightGrip = new Vector3(-75f, 20f, 0.35f),
            };
            return new[]
            {
                (0f, stir), (tap - 0.35f, stir), (tap + 0.35f, fill), (tap + 0.75f, pull), (full - 0.35f, pull), (full, fill), (full + 0.3f, around),
                (full + 0.6f, lift),
                (full + 1.05f, drink), (full + 1.65f, drink), (full + 2.1f, enjoy), (BigFootMoves.YogurtTasted - 0.25f, enjoy),
                (BigFootMoves.Yogurt, stir),
            };
        }

        /// <summary>Two beats for each step. First he points at the sky, and then he waves both arms.</summary>
        static Pose Dance(float time)
        {
            float side = Wave(time, BigFootMoves.Dance, 4f);
            float down = Mathf.Abs(Wave(time, BigFootMoves.Dance, 4f, 0.125f));
            // 1 in the middle of the first half, and 0 in the middle of the second one.
            float points = Mathf.SmoothStep(0f, 1f, 0.5f + 1.6f * Wave(time, BigFootMoves.Dance));
            float up = 0.5f + 0.5f * side;
            var pointing = new Pose
            {
                LeftHand = new Vector3(-0.8f, 1.18f, 0.02f), LeftElbow = new Vector3(-1f, 0.1f, -0.4f), LeftGrip = new Vector3(20f, 25f, 0.7f),
                RightHand = Vector3.Lerp(new Vector3(0.5f, 1.5f, 0.85f), new Vector3(1.0f, 2.9f, 0.2f), up),
                RightElbow = new Vector3(1f, -0.3f, 0.2f), RightGrip = new Vector3(0f, 0f, 0.6f),
                Head = new Vector3(-10f * up, 16f * side, -5f * side),
            };
            var waving = new Pose
            {
                LeftHand = new Vector3(-0.85f + 0.22f * side, 2.72f - 0.16f * side, 0.12f), LeftElbow = new Vector3(-1f, -0.4f, 0f),
                RightHand = new Vector3(0.85f + 0.22f * side, 2.72f + 0.16f * side, 0.12f), RightElbow = new Vector3(1f, -0.4f, 0f),
                LeftGrip = new Vector3(0f, 18f * side, 0f), RightGrip = new Vector3(0f, -18f * side, 0f),
                Head = new Vector3(-12f, 0f, -11f * side),
            };
            Pose pose = Mix(waving, pointing, points);
            pose.Hips = new Vector3(0.16f * side, -0.08f - 0.07f * down, 0f);
            pose.HipsTurn = new Vector3(0f, -13f * side, -8f * side);
            pose.Chest = new Vector3(-4f, 9f * side, 7f * side);
            pose.Rolls = new Vector2(Mathf.Max(0f, side) * 24f, Mathf.Max(0f, -side) * 24f);
            return pose;
        }

        // --- Sitting: on the couch, or on the ground against a tree. The seat is at height 0. ---

        /// <summary>His legs are too short for the couch, so they stick out like a toy's, and he sees his own feet.</summary>
        static void Sit(Puppet puppet, float seat, Pose pose)
        {
            Quaternion hips = Quaternion.Euler(pose.HipsTurn);
            puppet.Hips(new Vector3(pose.Hips.x, seat + pose.Hips.y, pose.Hips.z), hips);
            puppet.Back(hips, Quaternion.Euler(pose.Chest), Quaternion.Euler(pose.Head));
            puppet.Foot(0, new Vector3(-0.44f, 0f, 1.18f) + pose.LeftFoot, -74f + pose.Rolls.x, 6f, true);
            puppet.Foot(1, new Vector3(0.44f, 0f, 1.18f) + pose.RightFoot, -74f + pose.Rolls.y, 6f, true);
            puppet.Hand(0, pose.LeftHand, pose.LeftElbow, pose.LeftGrip.x, pose.LeftGrip.y, pose.LeftGrip.z);
            puppet.Hand(1, pose.RightHand, pose.RightElbow, pose.RightGrip.x, pose.RightGrip.y, pose.RightGrip.z);
        }

        /// <summary>How low his hips go until he touches the seat, measured on his skin.</summary>
        static float SeatHeight(Puppet puppet)
        {
            // The cushion gives in a little under him.
            const float sinks = 0.04f;
            SkinnedMeshRenderer body = puppet.Figure.GetComponentsInChildren<SkinnedMeshRenderer>().OrderByDescending(one => one.sharedMesh.vertexCount).First();
            string[] bones = body.bones.Select(one => one.name).ToArray();
            // Not the fur of his legs, which hangs over the edge.
            bool[] sits = body.sharedMesh.boneWeights.Select(one => bones[one.boneIndex0].EndsWith("Hips") || bones[one.boneIndex0].EndsWith("Spine")).ToArray();
            var mesh = new Mesh();
            var corners = new List<Vector3>();
            float seat = -0.65f;
            // His legs change a bit with the height, so once isn't exact.
            for (int attempt = 0; attempt < 3; attempt++)
            {
                puppet.Rest();
                Sit(puppet, seat, SitStill());
                body.BakeMesh(mesh, true);
                mesh.GetVertices(corners);
                Matrix4x4 toWorld = body.transform.localToWorldMatrix;
                float lowest = Enumerable.Range(0, corners.Count).Where(i => sits[i]).Min(i => toWorld.MultiplyPoint3x4(corners[i]).y);
                seat -= lowest + sinks;
            }

            Object.DestroyImmediate(mesh);
            return seat;
        }

        static Pose SitStill() => new()
        {
            Hips = Vector3.zero, HipsTurn = new Vector3(-12f, 0f, 0f), Chest = new Vector3(-8f, 0f, 0f), Head = new Vector3(-2f, 0f, 0f),
            LeftHand = new Vector3(-0.9f, 0.72f, 0.3f), LeftElbow = new Vector3(-1f, 0.1f, -0.5f), LeftGrip = new Vector3(0f, 10f, 0.2f),
            RightHand = new Vector3(0.9f, 0.72f, 0.3f), RightElbow = new Vector3(1f, 0.1f, -0.5f), RightGrip = new Vector3(0f, 10f, 0.2f),
        };

        /// <summary>Scratches his belly, and then something in the show is very funny.</summary>
        static Pose WatchTv(float time)
        {
            float breath = Wave(time, BigFootMoves.WatchTv, 3f);
            float scratches = During(time, 0.6f, 2.9f, 0.45f);
            float laughs = During(time, 4.1f, 6.7f, 0.4f);
            Pose pose = SitStill();
            Pose belly = pose with
            {
                RightHand = new Vector3(0.5f, 0.78f, 0.74f), RightElbow = new Vector3(1f, 0.2f, 0f), RightGrip = new Vector3(-20f, 10f, 0.45f),
            };
            pose = Mix(pose, belly, Mathf.Max(scratches, laughs));
            float rub = Mathf.Sin((time - 0.6f) * 2f * Mathf.PI * 2.4f) * scratches;
            pose.RightHand += new Vector3(-0.04f * rub, 0.08f * rub, 0f);
            float shake = Mathf.Sin(time * 2f * Mathf.PI * 5f) * laughs;
            pose.Hips += new Vector3(0f, 0.012f * shake, 0f);
            pose.Chest += new Vector3(-1.5f * breath - 7f * laughs + 3f * shake, 0f, 0f);
            pose.Head += new Vector3(breath - 16f * laughs + 4f * shake, 0f, 5f * laughs);
            pose.LeftHand += new Vector3(0f, 0.01f * breath + 0.05f * Mathf.Max(0f, shake), 0f);
            // His feet follow the music.
            pose.Rolls = new Vector2(5f * Wave(time, BigFootMoves.WatchTv, 6f), -5f * Wave(time, BigFootMoves.WatchTv, 6f));
            return pose;
        }

        /// <summary>One long breath, with both hands on his belly and his head on his chest.</summary>
        static Pose Sleep(float time)
        {
            float breath = Wave(time, BigFootMoves.Sleep);
            Pose pose = SitStill();
            pose.HipsTurn = new Vector3(-16f, 0f, 0f);
            pose.Chest = new Vector3(-6f - 3.5f * breath, 0f, 4f);
            pose.Head = new Vector3(24f - 7f * breath, 6f, 15f);
            pose.LeftHand = new Vector3(-0.42f, 0.74f + 0.03f * breath, 0.78f + 0.03f * breath);
            pose.RightHand = new Vector3(0.42f, 0.8f + 0.03f * breath, 0.78f + 0.03f * breath);
            pose.LeftElbow = new Vector3(-1f, 0.1f, 0f);
            pose.RightElbow = new Vector3(1f, 0.1f, 0f);
            pose.LeftGrip = pose.RightGrip = new Vector3(-15f, 12f, 0.35f);
            // His feet fall to the sides.
            pose.Rolls = new Vector2(8f, 8f);
            return pose;
        }
    }
}
