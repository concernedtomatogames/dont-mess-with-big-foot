using System;
using System.Collections.Generic;
using UnityEngine;

namespace DontMess
{
    public enum BigFootExpression
    {
        Usual,
        Mad,
        Happy,
        Surprised,
    }

    /// <summary>
    /// Bigfoot's face on every computer: mad while he chases, throws and stomps on photos, surprised when he notices someone or
    /// slips, happy when he celebrates or enjoys himself, and his usual one the rest of the time. He also blinks and looks at
    /// things. All of it are shape keys, made by ArtSource/BigFoot/expressions.py.
    /// </summary>
    [RequireComponent(typeof(BigFoot), typeof(BigFootAnimation))]
    public sealed class BigFootFace : MonoBehaviour
    {
        /// <summary>The shape key of each expression has its name. His usual face has none.</summary>
        public static readonly IReadOnlyList<BigFootExpression> Expressions =
            new[] { BigFootExpression.Mad, BigFootExpression.Happy, BigFootExpression.Surprised };

        public const string BlinkName = "Blink";

        /// <summary>To his own left, right, up and down.</summary>
        public static readonly IReadOnlyList<string> LookNames = new[] { "LookLeft", "LookRight", "LookUp", "LookDown" };

        /// <summary>How long his eyes are gone, in seconds.</summary>
        public const float BlinkTime = 0.14f;

        /// <summary>He blinks once in each of these stretches of time, in seconds, at a moment that looks random.</summary>
        public const float BlinkEvery = 3.2f;

        /// <summary>When nothing else catches his eye, he glances somewhere once in each of these stretches, in seconds.</summary>
        public const float GlanceEvery = 4.3f;

        public const float GlanceTime = 1.4f;

        // Seconds from one face to the other.
        const float ChangeTime = 0.15f;
        // His eyes go all the way to a side for something that is this many degrees from where his face points.
        const float MostTurn = 28f;
        // How fast his eyes move. They arrive long before his head.
        const float EyesPace = 18f;

        readonly List<Level> levels = new();
        readonly float[] shares = new float[Expressions.Count];
        BigFoot self;
        BigFootAnimation figure;
        Vector2 look;
        bool isShown;

        public bool IsBlinking { get; private set; }

        /// <summary>Where his eyes are: x to his right and y up, from -1 to 1.</summary>
        public Vector2 Look => look;

        /// <summary>From 0, not at all, to 1.</summary>
        public float ShareOf(BigFootExpression expression)
        {
            float others = 0f;
            for (int i = 0; i < shares.Length; i++)
            {
                if (Expressions[i] == expression)
                {
                    return shares[i];
                }

                others += shares[i];
            }

            return Mathf.Clamp01(1f - others);
        }

        public static BigFootExpression ExpressionWhen(BigFootState state) => state switch
        {
            BigFootState.Chase or BigFootState.Throw or BigFootState.Stomp or BigFootState.Argue or BigFootState.Rage
                => BigFootExpression.Mad,
            BigFootState.Notice or BigFootState.Slip or BigFootState.InPit => BigFootExpression.Surprised,
            BigFootState.Celebrate or BigFootState.Dancing or BigFootState.Admire or BigFootState.PetDog or BigFootState.Gathering
                or BigFootState.WashFeet or BigFootState.SkipStone => BigFootExpression.Happy,
            _ => BigFootExpression.Usual,
        };

        /// <summary>When he is berserk, nothing leaves him indifferent.</summary>
        public static BigFootExpression ExpressionWhen(BigFootState state, bool isBerserk)
        {
            BigFootExpression expression = ExpressionWhen(state);
            return isBerserk && expression == BigFootExpression.Usual ? BigFootExpression.Mad : expression;
        }

        public static bool IsMadWhen(BigFootState state) => ExpressionWhen(state) == BigFootExpression.Mad;

        /// <summary>Only depends on the clock of the match, so everyone sees the same, also in their photos.</summary>
        public static bool BlinksAt(double time)
        {
            double turn = Math.Floor(time / BlinkEvery);
            // The golden ratio spreads the moments evenly, without a rhythm that anyone would notice.
            double since = time - turn * BlinkEvery - Scattered(turn) * (BlinkEvery - BlinkTime);
            return since >= 0.0 && since < BlinkTime;
        }

        /// <summary>Where his eyes wander by themselves, like <see cref="Look"/>. Also the same for everyone.</summary>
        public static Vector2 GlanceAt(double time)
        {
            double turn = Math.Floor(time / GlanceEvery);
            if (time - turn * GlanceEvery >= GlanceTime)
            {
                return Vector2.zero;
            }

            // Mostly to the sides.
            float angle = (float)Scattered(turn) * 2f * Mathf.PI;
            return new Vector2(Mathf.Cos(angle), 0.6f * Mathf.Sin(angle));
        }

        static double Scattered(double turn) => turn * 0.6180339887 - Math.Floor(turn * 0.6180339887);

        void Awake()
        {
            self = GetComponent<BigFoot>();
            figure = GetComponent<BigFootAnimation>();
            foreach (SkinnedMeshRenderer body in GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (body.sharedMesh.GetBlendShapeIndex(BlinkName) >= 0)
                {
                    levels.Add(new Level(body));
                }
            }
        }

        // After his head has turned.
        void LateUpdate()
        {
            if (!self.IsSpawned)
            {
                return;
            }

            double time = self.NetworkManager.ServerTime.Time;
            bool changed = !isShown;
            BigFootExpression expression = ExpressionWhen(self.State, self.IsBerserk);
            for (int i = 0; i < shares.Length; i++)
            {
                float share = Mathf.MoveTowards(shares[i], expression == Expressions[i] ? 1f : 0f, Time.deltaTime / ChangeTime);
                changed |= share != shares[i];
                shares[i] = share;
            }

            bool blinks = self.State == BigFootState.Sleeping || BlinksAt(time);
            changed |= blinks != IsBlinking;
            IsBlinking = blinks;

            Vector2 next = Vector2.Lerp(look, WantedLook(time), 1f - Mathf.Exp(-EyesPace * Time.deltaTime));
            if ((next - look).sqrMagnitude > 1e-7f)
            {
                look = next;
                changed = true;
            }

            if (changed)
            {
                isShown = true;
                foreach (Level level in levels)
                {
                    level.Show(shares, blinks, look);
                }
            }
        }

        Vector2 WantedLook(double time)
        {
            if (self.State == BigFootState.PetDog)
            {
                return new Vector2(0f, -1f);
            }

            if (!figure.IsLooking)
            {
                return GlanceAt(time);
            }

            Vector2 left = figure.LeftToTurn / MostTurn;
            var wanted = new Vector2(Mathf.Clamp(left.x, -1f, 1f), Mathf.Clamp(-left.y, -1f, 1f));
            // Under his mad brow there is only room to the sides.
            return ExpressionWhen(self.State, self.IsBerserk) == BigFootExpression.Mad ? new Vector2(0.7f * wanted.x, Mathf.Min(wanted.y, 0f)) : wanted;
        }

        readonly struct Level
        {
            readonly SkinnedMeshRenderer body;
            readonly int[] expressions;
            readonly int[] looks;
            readonly int blink;

            public Level(SkinnedMeshRenderer body)
            {
                this.body = body;
                Mesh mesh = body.sharedMesh;
                expressions = new int[Expressions.Count];
                for (int i = 0; i < expressions.Length; i++)
                {
                    expressions[i] = mesh.GetBlendShapeIndex(Expressions[i].ToString());
                }

                looks = new int[LookNames.Count];
                for (int i = 0; i < looks.Length; i++)
                {
                    looks[i] = mesh.GetBlendShapeIndex(LookNames[i]);
                }

                blink = mesh.GetBlendShapeIndex(BlinkName);
            }

            public void Show(float[] shares, bool blinks, Vector2 look)
            {
                for (int i = 0; i < expressions.Length; i++)
                {
                    body.SetBlendShapeWeight(expressions[i], 100f * Mathf.SmoothStep(0f, 1f, shares[i]));
                }

                body.SetBlendShapeWeight(looks[0], 100f * Mathf.Max(0f, -look.x));
                body.SetBlendShapeWeight(looks[1], 100f * Mathf.Max(0f, look.x));
                body.SetBlendShapeWeight(looks[2], 100f * Mathf.Max(0f, look.y));
                body.SetBlendShapeWeight(looks[3], 100f * Mathf.Max(0f, -look.y));
                body.SetBlendShapeWeight(blink, blinks ? 100f : 0f);
            }
        }
    }
}
