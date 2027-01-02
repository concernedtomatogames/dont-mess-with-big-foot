using UnityEngine;

namespace DontMess
{
    /// <summary>
    /// Bigfoot's body on every computer: plays what he does, keeps his feet on uneven ground and turns his head to what he
    /// looks at.
    /// </summary>
    [RequireComponent(typeof(Animator), typeof(BigFoot))]
    // Before BigFootFace, whose eyes go where the head has not arrived yet.
    [DefaultExecutionOrder(-1)]
    public sealed partial class BigFootAnimation : MonoBehaviour
    {
        public const string SpeedName = "Speed";
        public const string RateName = "Rate";

        static readonly int SpeedId = Animator.StringToHash(SpeedName);
        static readonly int RateId = Animator.StringToHash(RateName);
        static readonly int Idle = Animator.StringToHash("Idle");
        static readonly int Scratch = Animator.StringToHash("Scratch");
        static readonly int Move = Animator.StringToHash("Move");
        static readonly int Step = Animator.StringToHash("Step");
        static readonly int Search = Animator.StringToHash("Search");
        static readonly int Notice = Animator.StringToHash("Notice");
        static readonly int Throw = Animator.StringToHash("Throw");
        static readonly int Celebrate = Animator.StringToHash("Celebrate");
        static readonly int Stomp = Animator.StringToHash("Stomp");
        static readonly int Water = Animator.StringToHash("Water");
        static readonly int Yogurt = Animator.StringToHash("Yogurt");
        static readonly int WatchTv = Animator.StringToHash("WatchTv");
        static readonly int Dance = Animator.StringToHash("Dance");
        static readonly int Sleep = Animator.StringToHash("Sleep");
        static readonly int Berries = Animator.StringToHash("Berries");
        static readonly int Honey = Animator.StringToHash("Honey");
        static readonly int Mushrooms = Animator.StringToHash("Mushrooms");

        static readonly int WashFeet = Animator.StringToHash("WashFeet");
        static readonly int SkipStone = Animator.StringToHash("SkipStone");

        const float MovesOver = 0.35f;
        const float TurnsOver = 40f;
        // He scratches himself at most this often, in seconds.
        const double HabitEvery = 7.0;
        const float MostNeck = 62f;
        // His feet only follow the ground when someone can see it.
        const float CareDistance = 45f;
        const float MostStep = 0.45f;
        // A foot that stays further behind than this lets go of the ground.
        const float MostHold = 0.35f;

        [Tooltip("The cup he holds before he throws it.")]
        [SerializeField] GameObject cup;
        [Tooltip("Where the cup is when he lets go of it, from his feet. The clips decide it.")]
        [SerializeField] Vector3 releasePoint;
        [Tooltip("The middle of the foot that hits a photo, from where he stands. The clips decide it.")]
        [SerializeField] Vector3 stompPoint;

        BigFoot self;
        BigFootBody body;
        Animator animator;
        Transform hips;
        Transform neck;
        Transform head;
        readonly Transform[] feet = new Transform[2];
        readonly Transform[] toes = new Transform[2];
        readonly Limb[] legs = new Limb[2];
        // Where each foot landed, and how far from its place in the clip that keeps it.
        readonly Vector3[] landed = new Vector3[2];
        readonly Vector3[] holds = new Vector3[2];
        readonly bool[] isHeld = new bool[2];
        readonly float[] lifts = new float[2];
        readonly Vector3[] slopes = { Vector3.up, Vector3.up };
        Vector3 lastPosition;
        float lastTurn;
        float speed;
        Vector3 cupSize;
        float turning;
        float drop;
        Vector2 gaze;
        float gazeShare;
        int playing;
        double shownStart = double.NegativeInfinity;

        /// <summary>Where his face points.</summary>
        public Vector3 Looks => Quaternion.Euler(0f, gaze.x * gazeShare, 0f) * transform.forward;

        /// <summary>Something has his attention, and his head follows it.</summary>
        public bool IsLooking { get; private set; }

        /// <summary>How many degrees his head still has to turn to face it: x to his right and y down.</summary>
        public Vector2 LeftToTurn { get; private set; }

        public float Speed => speed;

        public Vector3 ReleasePoint => releasePoint;

        public Vector3 StompPoint => stompPoint;

        void Awake()
        {
            self = GetComponent<BigFoot>();
            body = GetComponent<BigFootBody>();
            animator = GetComponent<Animator>();
            hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            neck = animator.GetBoneTransform(HumanBodyBones.Neck);
            head = animator.GetBoneTransform(HumanBodyBones.Head);
            feet[0] = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            feet[1] = animator.GetBoneTransform(HumanBodyBones.RightFoot);
            toes[0] = animator.GetBoneTransform(HumanBodyBones.LeftToes);
            toes[1] = animator.GetBoneTransform(HumanBodyBones.RightToes);
            // He is still in the pose of his model.
            legs[0] = new Limb(transform, animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg),
                animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg), feet[0], Vector3.back);
            legs[1] = new Limb(transform, animator.GetBoneTransform(HumanBodyBones.RightUpperLeg),
                animator.GetBoneTransform(HumanBodyBones.RightLowerLeg), feet[1], Vector3.back);
            cupSize = cup.transform.localScale;
            cup.SetActive(false);
        }

        void OnEnable()
        {
            lastPosition = transform.position;
            lastTurn = transform.eulerAngles.y;
        }

        void Update()
        {
            if (!self.IsSpawned)
            {
                return;
            }

            Measure();
            body.Activity = ActivityNow();
            animator.SetFloat(SpeedId, speed);
            animator.SetFloat(RateId, BigFootMoves.StepRate(speed));
            Choose();
            cup.SetActive((self.State == BigFootState.Throw && self.Since < BigFootMoves.ThrowRelease)
                || (self.State == BigFootState.MakingYogurt && BigFootMoves.HasCup(self.Since)));
            cup.transform.localScale = cupSize * (self.IsBerserk ? YogurtRecipe.Size(YogurtKind.Giant) : 1f);
        }

        // For the points of a photo.
        BigFootActivity ActivityNow() => self.State switch
        {
            BigFootState.Notice or BigFootState.Chase or BigFootState.Throw => BigFootActivity.Chasing,
            BigFootState.Celebrate => BigFootActivity.Celebrating,
            _ => BigFootStates.ActivityOf(self.State) ?? (speed > MovesOver ? BigFootActivity.Walking : BigFootActivity.Standing),
        };

        // From his place, because only the host knows how fast he wants to go.
        void Measure()
        {
            float seconds = Mathf.Max(Time.deltaTime, 1e-4f);
            Vector3 step = transform.position - lastPosition;
            lastPosition = transform.position;
            step.y = 0f;
            // Over the network, his place moves unevenly from frame to frame. Only a jump to another place doesn't count.
            float now = step.magnitude / seconds;
            if (step.magnitude > 1f && now > Speeds.BigFootRun * 3f)
            {
                now = speed;
            }

            float turn = transform.eulerAngles.y;
            float turned = Mathf.Abs(Mathf.DeltaAngle(lastTurn, turn)) / seconds;
            lastTurn = turn;
            float share = 1f - Mathf.Exp(-14f * seconds);
            speed = Mathf.Lerp(speed, now, share);
            turning = Mathf.Lerp(turning, turned, share);
        }

        void Choose()
        {
            switch (self.State)
            {
                case BigFootState.Notice:
                    PlayOnce(Notice, 0.1f);
                    return;
                case BigFootState.Throw:
                    PlayOnce(Throw, 0.12f);
                    return;
                case BigFootState.Celebrate:
                    PlayOnce(Celebrate, 0.15f);
                    return;
                case BigFootState.Stomp:
                    PlayOnce(Stomp, 0.12f);
                    return;
                // These go on and on, and everyone sees the same moment of them.
                case BigFootState.Watering:
                    PlayOnce(Water, 0.4f);
                    return;
                case BigFootState.MakingYogurt:
                    PlayOnce(Yogurt, 0.4f);
                    return;
                case BigFootState.WatchingTv:
                    PlayOnce(WatchTv, 0.5f);
                    return;
                case BigFootState.Dancing:
                    PlayOnce(Dance, 0.4f);
                    return;
                case BigFootState.Sleeping:
                    PlayOnce(Sleep, 0.6f);
                    return;
                case BigFootState.WashFeet:
                    PlayOnce(WashFeet, 0.4f);
                    return;
                case BigFootState.SkipStone:
                    PlayOnce(SkipStone, 0.4f);
                    return;
                case BigFootState.Gathering:
                    // The place says what it is, so it doesn't have to go over the network.
                    PlayOnce(RoutineSpot.Nearest(BigFootState.Gathering, transform.position)?.Ingredient switch
                    {
                        Ingredient.Mushrooms => Mushrooms,
                        Ingredient.Honey => Honey,
                        _ => Berries,
                    }, 0.4f);
                    return;
            }

            if (ChooseDistracted())
            {
                return;
            }

            if (speed > MovesOver)
            {
                Play(Move, 0.2f);
            }
            else if (turning > TurnsOver)
            {
                Play(Step, 0.15f);
            }
            else if (self.State == BigFootState.Suspicious)
            {
                Play(Search, 0.3f);
            }
            else
            {
                Play(HasAnItch() ? Scratch : Idle, 0.3f);
            }
        }

        // The clock of the match decides, so everyone sees the same.
        bool HasAnItch()
        {
            double time = self.NetworkManager.ServerTime.Time;
            var turn = (long)(time / HabitEvery);
            return self.State == BigFootState.Wander && turn * 7919 % 5 < 2 && time - turn * HabitEvery < BigFootMoves.Scratch;
        }

        void Play(int state, float blend)
        {
            if (playing != state)
            {
                playing = state;
                animator.CrossFadeInFixedTime(state, blend);
            }
        }

        // Starts where the others are, also for someone who sees him for the first time in the middle of it.
        void PlayOnce(int state, float blend)
        {
            double start = self.NetworkManager.ServerTime.Time - self.Since;
            if (playing != state || System.Math.Abs(start - shownStart) > 0.01)
            {
                playing = state;
                shownStart = start;
                animator.CrossFadeInFixedTime(state, blend, 0, Mathf.Max(0f, self.Since));
            }
        }

        void LateUpdate()
        {
            if (!self.IsSpawned)
            {
                return;
            }

            TurnHead();
            Camera view = Camera.main;
            // Sitting down, his feet hang wherever the clip has them.
            if (!self.State.IsSeated() && view != null && (view.transform.position - transform.position).sqrMagnitude < CareDistance * CareDistance)
            {
                StandOnTheGround();
                HoldTheGround();
            }
        }

        void TurnHead()
        {
            Photographer target = self.Target;
            bool cares = self.State is BigFootState.Notice or BigFootState.Chase or BigFootState.Throw or BigFootState.Suspicious
                or BigFootState.Argue;
            // His search has its own way of looking around.
            if (playing == Search)
            {
                cares = false;
            }

            Vector3 at = target != null ? target.transform.position + Vector3.up * 1.2f : self.Attention + Vector3.up;
            Vector3 way = transform.InverseTransformDirection(at - head.position);
            float side = Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg;
            float down = -Mathf.Atan2(way.y, new Vector2(way.x, way.z).magnitude) * Mathf.Rad2Deg;
            var wanted = new Vector2(Mathf.Clamp(side, -MostNeck, MostNeck), Mathf.Clamp(down, -20f, 32f));
            // Something behind him is not worth breaking his neck.
            float share = cares && Mathf.Abs(side) < 130f ? 1f : 0f;
            float pace = 1f - Mathf.Exp(-7f * Time.deltaTime);
            gaze = Vector2.Lerp(gaze, wanted, pace);
            gazeShare = Mathf.Lerp(gazeShare, share, pace);
            IsLooking = share > 0f;
            LeftToTurn = new Vector2(side, down) - gaze * gazeShare;
            if (gazeShare < 0.01f)
            {
                return;
            }

            Quaternion turn = Quaternion.AngleAxis(gaze.x * gazeShare, transform.up)
                * Quaternion.AngleAxis(gaze.y * gazeShare * 0.8f, transform.right);
            Quaternion headBefore = head.rotation;
            neck.rotation = Quaternion.Slerp(Quaternion.identity, turn, 0.45f) * neck.rotation;
            head.rotation = turn * headBefore;
        }

        /// <summary>
        /// A foot stays where it landed until the clip lifts it. The network moves him a bit unevenly on the other computers, and
        /// he also turns while he walks. Without this, his feet would slide.
        /// </summary>
        void HoldTheGround()
        {
            AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(0);
            bool walks = state.shortNameHash == Move && !animator.IsInTransition(0) && speed > MovesOver;
            for (int side = 0; side < 2; side++)
            {
                Vector3 place = toes[side].position;
                bool stays = walks && BigFootMoves.IsOnTheGround(side, state.normalizedTime, speed);
                if (stays && !isHeld[side])
                {
                    landed[side] = place + holds[side];
                }

                isHeld[side] = stays;
                if (stays)
                {
                    Vector3 hold = landed[side] - place;
                    hold.y = 0f;
                    if (hold.sqrMagnitude > MostHold * MostHold)
                    {
                        hold = Vector3.ClampMagnitude(hold, MostHold);
                        landed[side] = place + hold;
                    }

                    holds[side] = hold;
                }
                else
                {
                    holds[side] *= Mathf.Exp(-14f * Time.deltaTime);
                }

                if (holds[side].sqrMagnitude > 1e-6f)
                {
                    legs[side].Shift(holds[side]);
                }
            }
        }

        void StandOnTheGround()
        {
            float pace = 1f - Mathf.Exp(-16f * Time.deltaTime);
            float floor = transform.position.y;
            for (int side = 0; side < 2; side++)
            {
                Vector3 above = feet[side].position;
                above.y = floor + 1f;
                float lift = 0f;
                Vector3 slope = Vector3.up;
                if (Physics.Raycast(above, Vector3.down, out RaycastHit hit, 2f, 1 << Layers.World, QueryTriggerInteraction.Ignore))
                {
                    lift = Mathf.Clamp(hit.point.y - floor, -MostStep, MostStep);
                    slope = hit.normal;
                }

                lifts[side] = Mathf.Lerp(lifts[side], lift, pace);
                slopes[side] = Vector3.Slerp(slopes[side], slope, pace);
            }

            // Low enough for the foot that is further down.
            float lowest = Mathf.Min(lifts[0], lifts[1]);
            drop = Mathf.Lerp(drop, lowest, pace);
            hips.position += Vector3.up * drop;
            for (int side = 0; side < 2; side++)
            {
                legs[side].Shift(Vector3.up * (lifts[side] - drop));
                feet[side].rotation = Quaternion.FromToRotation(Vector3.up, slopes[side]) * feet[side].rotation;
            }
        }
    }
}
