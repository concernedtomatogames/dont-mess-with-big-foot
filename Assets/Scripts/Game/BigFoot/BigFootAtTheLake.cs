using UnityEngine;

namespace DontMess
{
    /// <summary>
    /// What is seen around Bigfoot while he plays at the edge of the lake: the stone that skips over the water, and the drops when
    /// he washes his feet. It follows the clock of the match, so everyone sees the same throw.
    /// </summary>
    [DefaultExecutionOrder(6)] // After BigFootAnimation and BigFootTricks have moved his hands and feet.
    [RequireComponent(typeof(BigFoot))]
    public sealed class BigFootAtTheLake : MonoBehaviour
    {
        /// <summary>How far each jump of the stone goes, in meters, and how long it takes, in seconds.</summary>
        static readonly (float length, float time)[] Jumps = { (5f, 0.45f), (3.4f, 0.36f), (2.5f, 0.3f), (1.7f, 0.25f), (1f, 0.2f) };
        const float JumpHeight = 0.16f;
        const float SpinSpeed = 900f;
        const float DripEvery = 0.45f;
        const int DropsOfAStone = 9;
        const int DropsOfAFoot = 4;

        [SerializeField] Transform stone;
        [Tooltip("In his right hand.")]
        [SerializeField] Vector3 inHand;
        [Tooltip("Where he lets go of it, from his feet. The clip decides it.")]
        [SerializeField] Vector3 releasePoint;

        BigFoot self;
        Transform hand;
        readonly Transform[] feet = new Transform[2];
        int touched;
        float nextDrip;

        /// <summary>For the playtests: how often a stone has touched the water.</summary>
        public int Touches { get; private set; }

        void Awake()
        {
            self = GetComponent<BigFoot>();
            var animator = GetComponent<Animator>();
            hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            feet[0] = animator.GetBoneTransform(HumanBodyBones.LeftToes);
            feet[1] = animator.GetBoneTransform(HumanBodyBones.RightToes);
            stone.gameObject.SetActive(false);
        }

        void LateUpdate()
        {
            bool throws = self.IsSpawned && self.State == BigFootState.SkipStone && Lake.Current != null;
            bool isSeen = throws && MoveStone(Mathf.Repeat(self.Since, BigFootMoves.SkipStone));
            if (stone.gameObject.activeSelf != isSeen)
            {
                stone.gameObject.SetActive(isSeen);
            }

            if (self.IsSpawned && self.State == BigFootState.WashFeet && Lake.Current != null && Time.time >= nextDrip)
            {
                nextDrip = Time.time + DripEvery;
                // The one in the air.
                Drip(feet[0].position.y > feet[1].position.y ? feet[0].position : feet[1].position, DropsOfAFoot);
            }
        }

        /// <returns>False if there is no stone now.</returns>
        bool MoveStone(float time)
        {
            if (time is < BigFootMoves.SkipRelease or >= BigFootMoves.SkipNext)
            {
                touched = 0;
                stone.SetPositionAndRotation(hand.TransformPoint(inHand), hand.rotation);
                return true;
            }

            float flown = time - BigFootMoves.SkipRelease;
            int jump = JumpAt(flown, out float share, out float before);
            while (touched < jump)
            {
                Drip(OnTheWater(EndOf(touched)), DropsOfAStone);
                touched++;
                Touches++;
            }

            if (jump >= Jumps.Length)
            {
                return false;
            }

            Vector3 place = OnTheWater(before + Jumps[jump].length * share);
            place.y = jump == 0
                ? Mathf.Lerp(transform.TransformPoint(releasePoint).y, place.y, share * share)
                : place.y + 4f * share * (1f - share) * JumpHeight * Jumps[jump].length;
            stone.SetPositionAndRotation(place, Quaternion.Euler(0f, flown * SpinSpeed, 0f));
            return true;
        }

        /// <summary>Which jump it is in, how much of it is done and how many meters came before.</summary>
        static int JumpAt(float flown, out float share, out float before)
        {
            before = 0f;
            for (int i = 0; i < Jumps.Length; i++)
            {
                if (flown < Jumps[i].time)
                {
                    share = flown / Jumps[i].time;
                    return i;
                }

                flown -= Jumps[i].time;
                before += Jumps[i].length;
            }

            share = 0f;
            return Jumps.Length;
        }

        static float EndOf(int jump)
        {
            float length = 0f;
            for (int i = 0; i <= jump; i++)
            {
                length += Jumps[i].length;
            }

            return length;
        }

        Vector3 OnTheWater(float away)
        {
            Vector3 place = transform.TransformPoint(releasePoint) + transform.forward * away;
            place.y = Lake.Current.Level;
            return place;
        }

        static void Drip(Vector3 place, int amount)
        {
            if (YogurtSplash.Current != null)
            {
                YogurtSplash.Current.Drip(place, Lake.Current.Drops, amount);
            }
        }
    }
}
