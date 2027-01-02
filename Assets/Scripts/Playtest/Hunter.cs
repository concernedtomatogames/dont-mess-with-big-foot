using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;

namespace DontMess.Playtest
{
    /// <summary>
    /// Plays the match like a person who isn't very careful: finds Bigfoot, photographs him, gets hit, picks up the photos and
    /// takes them to the van. It only presses buttons, but it always knows where Bigfoot is.
    /// </summary>
    public sealed class Hunter
    {
        const float PhotoRange = 13f;
        // As tall as he should be in the photo, as a share of its side.
        const float WantedHeight = 0.62f;
        const float ZoomStep = 1.25f;
        const float FarFromPhotos = 45f;
        const float GivesUpPhotoAfter = 12f;
        const float LongestStop = 40f;
        // Without a camera it stays this far from him, near enough to fetch what the others lose.
        const float SafeDistance = 26f;
        const float RunsAway = 30f;
        // Nobody throws everything at once.
        const float BetweenThrows = 12f;
        // Photos move once when they fall, again when someone picks them up, and again at the van.
        const int MovesInHand = 2;
        const int MovesInVan = 3;

        readonly PlaytestRunner test;
        readonly Guide guide;
        readonly Photographer me;
        readonly PhotoHand hand;
        readonly CameraInHand camera;
        readonly Film film;
        readonly CameraDamage damage;
        readonly CameraFlash flash;
        readonly DistractionHand pockets;
        readonly List<string> story = new();
        readonly Dictionary<ulong, float> searched = new();
        readonly float startedAt = Time.time;
        readonly Vector3 vanSide;
        int hits;
        bool showedRecovery;
        float mayThrowAt;
        // To which side it goes around him, when there is nothing new to see from here.
        float around = 50f;
        // Where it runs to without a camera.
        Vector3 refuge;
        float refugeUntil;
        Vector3 lastPlace;
        float lastMoved = Time.time;

        public Hunter(PlaytestRunner test)
        {
            this.test = test;
            guide = new Guide(test);
            me = Photographer.Local;
            hand = me.GetComponent<PhotoHand>();
            camera = me.GetComponent<CameraInHand>();
            film = me.GetComponent<Film>();
            damage = me.GetComponent<CameraDamage>();
            flash = me.GetComponent<CameraFlash>();
            pockets = me.GetComponent<DistractionHand>();
            // Everyone has their own place next to it.
            vanSide = new Vector3(me.transform.position.x, 0f, -103.6f);
        }

        public float Seconds => Time.time - startedAt;

        /// <summary>It also throws what it has in its pockets, when it helps.</summary>
        public bool UsesDistractions { get; set; }

        /// <summary>What this one threw.</summary>
        public int Thrown { get; private set; }

        /// <summary>What happened so far, for the log.</summary>
        public string Story => string.Join("; ", story);

        static BigFoot BigFoot => BigFoot.Current;

        static ProofMeter Meter => ProofMeter.Current;

        public static bool SomeoneWasHit => Photographer.All.Any(one => one.Stun.Hits > 0);

        /// <summary>A photo that was on the ground is now in the van.</summary>
        public static bool BankedFromTheGround => Enumerable.Range(0, Meter.Count).Any(i => Meter[i].Moves >= MovesInVan);

        // The whole loop must happen before anyone may end it.
        bool MayBank => SomeoneWasHit && (BankedFromTheGround || Enumerable.Range(0, hand.Count).Any(i => hand[i].Moves >= MovesInHand));

        bool HasEnoughTogether =>
            Meter.Points + Photographer.All.Select(one => one.GetComponent<PhotoHand>()).Sum(PointsIn) >= Meter.Target;

        // For the rest of the match, so what they have is all that they will have.
        bool CannotShoot => damage.IsBroken && !damage.CanBeRepaired;

        // One crack doesn't matter yet, and there is only one repair.
        bool NeedsVan => film.IsEmpty || (damage.CanBeRepaired && damage.Cracks >= CameraDamage.Most - 1);

        /// <summary>Does the next small thing. Call it until the match is over.</summary>
        public IEnumerator Next()
        {
            int frame = Time.frameCount;
            CheckProgress();
            if (me.Stun.Hits != hits)
            {
                hits = me.Stun.Hits;
                Tell("hit");
            }

            if (me.Stun.IsStunned)
            {
                test.Bot.ReleaseEverything();
                yield return null;
            }
            else if (me.Stun.HasYogurtOnLens)
            {
                yield return Wipe();
            }
            else if (MatchFlow.Current.Stage == MatchStage.Finale)
            {
                yield return Escape();
            }
            else if (UsesDistractions && Time.time >= mayThrowAt && ChooseToThrow() is var (kind, place) && kind != DistractionKind.None)
            {
                yield return ThrowAt(kind, place);
            }
            else if (hand.Count < PhotoHand.MaxPhotos && FindPhoto() is { } photo)
            {
                yield return PickUp(photo);
            }
            else if (hand.Count > 0 && MayBank && (hand.Count == PhotoHand.MaxPhotos || HasEnoughTogether || CannotShoot))
            {
                yield return Bank();
            }
            else if (NeedsVan)
            {
                yield return VisitVan();
            }
            else if (!damage.IsBroken && hand.Count < PhotoHand.MaxPhotos && CanPhotograph(Reach(PhotoRange - 3f * (me.Slot % 2))))
            {
                if (IsNew())
                {
                    yield return Photograph();
                }
                else
                {
                    yield return GoAround();
                }
            }
            else if (damage.IsBroken && Vector3.Distance(BigFoot.transform.position, me.transform.position) < SafeDistance)
            {
                // Not to the van, where he would hit everyone who stands there.
                if (Time.time > refugeUntil || Vector3.Distance(refuge, me.transform.position) < 3f)
                {
                    refuge = FindRefuge();
                    refugeUntil = Time.time + 6f;
                }

                guide.Step(refuge, true, 0.5f);
                yield return null;
            }
            else
            {
                // With full hands and nothing lost yet, it goes to look for trouble.
                bool isFar = Vector3.Distance(BigFoot.transform.position, me.transform.position) > 30f;
                guide.Step(BigFoot.transform.position, isFar || hand.Count == PhotoHand.MaxPhotos);
                yield return null;
            }

            if (Time.frameCount == frame)
            {
                // Something interrupted it at once. Without a new frame it would try again forever, and no news would arrive.
                yield return null;
            }
        }

        /// <summary>A place that people can walk to, as straight away from him as possible.</summary>
        Vector3 FindRefuge()
        {
            Vector3 at = me.transform.position;
            Vector3 away = at - BigFoot.transform.position;
            away.y = 0f;
            for (int i = 0; i < 12; i++)
            {
                // First straight, and then more and more to one side and to the other.
                float turn = (i + 1) / 2 * (i % 2 == 0 ? 30f : -30f);
                if (NavMesh.SamplePosition(at + Quaternion.Euler(0f, turn, 0f) * away.normalized * RunsAway, out NavMeshHit free, 5f, NavMesh.AllAreas))
                {
                    return free.position;
                }
            }

            return vanSide;
        }

        // Nothing keeps a bot in one place for long. If something does, a person would be trapped there too.
        void CheckProgress()
        {
            Vector3 at = me.transform.position;
            if (Vector3.Distance(at, lastPlace) > 2f)
            {
                lastPlace = at;
                lastMoved = Time.time;
            }

            if (Time.time - lastMoved > LongestStop)
            {
                test.Check(false, $"to keep moving, but this player is stuck at {at} after: {Story}");
            }
        }

        /// <summary>A treat for a dog that barks at them, and anything else for a Bigfoot who is after them.</summary>
        (DistractionKind kind, Vector3 place) ChooseToThrow()
        {
            Vector3 at = me.transform.position;
            Dog dog = Dog.Current;
            if (dog != null && Has(DistractionKind.Treat) && dog.State == DogState.Bark && !dog.IsFriendOf(me)
                && Vector3.Distance(dog.transform.position, at) < 11f)
            {
                return (DistractionKind.Treat, dog.transform.position);
            }

            Vector3 he = BigFoot.transform.position;
            float distance = Vector3.Distance(he, at);
            if (BigFoot.Target != me || BigFoot.State != BigFootState.Chase || distance is < 4f or > 16f
                || !BigFootSenses.IsClear(at + 1.6f * Vector3.up, he + 1.2f * Vector3.up))
            {
                return default;
            }

            foreach (DistractionKind kind in new[] { DistractionKind.Banana, DistractionKind.Cutout, DistractionKind.Toy })
            {
                if (Has(kind))
                {
                    // The toy goes far to his side, so he turns away from them.
                    Vector3 aside = kind == DistractionKind.Toy ? 12f * Vector3.Cross(Vector3.up, (he - at).normalized) : Vector3.zero;
                    return (kind, he + aside);
                }
            }

            return default;
        }

        bool Has(DistractionKind kind) => Enumerable.Range(0, DistractionSet.Slots).Any(slot => pockets[slot] == kind);

        IEnumerator ThrowAt(DistractionKind kind, Vector3 place)
        {
            mayThrowAt = Time.time + BetweenThrows;
            test.Bot.ReleaseEverything();
            yield return For(0.5f, () => !camera.IsRaised);
            for (int i = 0; i <= DistractionSet.Slots && pockets.InHand != kind && !me.Stun.IsStunned; i++)
            {
                yield return test.Bot.Tap(BotButton.Next);
                yield return null;
            }

            for (float limit = Time.time + 0.7f; Time.time < limit && !me.Stun.IsStunned;)
            {
                test.TurnTo(place + 1.4f * Vector3.up);
                yield return null;
            }

            test.Bot.LookStick(Vector2.zero);
            if (pockets.InHand != kind)
            {
                yield break;
            }

            yield return test.Bot.Tap(BotButton.Primary);
            yield return For(1f, () => !Has(kind));
            if (!Has(kind))
            {
                Thrown++;
                Tell("threw a " + kind);
            }
        }

        IEnumerator Wipe()
        {
            test.Bot.ReleaseEverything();
            yield return test.Bot.Tap(BotButton.WipeLens);
            yield return For(1.5f, () => !me.Stun.HasYogurtOnLens);
        }

        DroppedPhoto FindPhoto()
        {
            DroppedPhoto best = null;
            float nearest = FarFromPhotos;
            foreach (DroppedPhoto one in DroppedPhoto.All)
            {
                float distance = Vector3.Distance(one.transform.position, me.transform.position);
                searched.TryGetValue(one.Photo.Id, out float spent);
                if (one.Photo.Points > 0 && !one.IsRuined && distance < nearest && spent < GivesUpPhotoAfter)
                {
                    (best, nearest) = (one, distance);
                }
            }

            return best;
        }

        IEnumerator PickUp(DroppedPhoto photo)
        {
            ulong id = photo.Photo.Id;
            searched.TryGetValue(id, out float spent);
            Vector3 place = photo.transform.position;
            Vector3 way = place - me.transform.position;
            way.y = 0f;
            if (way.magnitude > 1.7f)
            {
                // The way there doesn't count, only the time next to it.
                searched[id] = spent + (way.magnitude < 5f ? Time.deltaTime : 0f);
                guide.Step(place, way.magnitude > 4f);
                yield return null;
                yield break;
            }

            float start = Time.time;
            test.Bot.ReleaseEverything();
            int before = hand.Count;
            for (float limit = Time.time + 1.2f; Time.time < limit && !Interrupted && DroppedPhoto.Find(id) is { IsRuined: false }
                && (hand.InReach == null || hand.InReach.Photo.Id != id);)
            {
                test.TurnTo(place);
                yield return null;
            }

            test.Bot.LookStick(Vector2.zero);
            if (hand.InReach != null && !Interrupted)
            {
                if (!showedRecovery)
                {
                    showedRecovery = true;
                    yield return test.Shot("recover");
                }

                yield return test.Bot.Tap(BotButton.Interact);
                yield return For(1f, () => hand.Count != before);
                if (hand.Count > before)
                {
                    Tell("photo from the ground");
                }
            }

            searched[id] = spent + Time.time - start;
        }

        IEnumerator Bank()
        {
            if (!hand.CanBank)
            {
                // From side to side while he is after them.
                bool chased = BigFoot.Target == me && BigFoot.State is BigFootState.Chase or BigFootState.Throw;
                guide.Step(vanSide, true, chased ? 0.75f : 0f);
                yield return null;
                yield break;
            }

            test.Bot.ReleaseEverything();
            yield return test.Bot.Tap(BotButton.Interact);
            yield return For(2f, () => hand.Count == 0);
            if (hand.Count == 0)
            {
                Tell("banked, " + Meter.Points + " points");
            }
        }

        /// <summary>New film, and the repair if it is worth it.</summary>
        IEnumerator VisitVan()
        {
            if (!Van.Current.IsInReach(me.transform.position))
            {
                guide.Step(vanSide, true);
                yield return null;
                yield break;
            }

            test.Bot.ReleaseEverything();
            if (!film.IsFull)
            {
                yield return test.Bot.Tap(BotButton.Interact);
                yield return For(1f, () => film.IsFull);
                Tell("new film");
            }

            if (damage.CanBeRepaired)
            {
                test.Bot.Press(BotButton.Interact);
                yield return For(VanStop.RepairTime + 2f, () => damage.Cracks == 0 || me.Stun.IsStunned);
                test.Bot.ReleaseEverything();
                Tell(damage.Cracks == 0 ? "camera repaired" : "repair interrupted");
                lastMoved = Time.time;
            }
        }

        /// <summary>Starts the van and stays next to it.</summary>
        IEnumerator Escape()
        {
            if (!Van.Current.IsInReach(me.transform.position))
            {
                guide.Step(vanSide, true, 0.5f);
                yield return null;
                yield break;
            }

            test.Bot.ReleaseEverything();
            lastMoved = Time.time;
            if (!MatchFlow.Current.IsEngineRunning)
            {
                // With photos in the hand, the first press banks them.
                yield return test.Bot.Tap(BotButton.Interact);
                yield return For(0.5f, () => MatchFlow.Current.IsEngineRunning);
                Tell(MatchFlow.Current.IsEngineRunning ? "van started" : "pressed at the van");
            }

            yield return null;
        }

        IEnumerator Photograph()
        {
            Bot bot = test.Bot;
            bot.ReleaseEverything();
            if (flash.IsOn != PhotoLight.IsNight)
            {
                yield return bot.Tap(BotButton.Flash);
            }

            bot.Press(BotButton.Crouch);
            bot.Press(BotButton.RaiseCamera);
            int zoomed = 0;
            float hidden = 0f;
            for (float limit = Time.time + 6f; Time.time < limit && !Interrupted && hand.Count < PhotoHand.MaxPhotos && hidden < 0.5f;)
            {
                hidden = CanPhotograph(Reach(PhotoRange + 7f)) ? 0f : hidden + Time.deltaTime;
                Transform he = BigFoot.transform;
                Vector3 middle = he.position + 1.5f * Vector3.up;
                float off = Vector3.Angle(Camera.main.transform.forward, middle - Camera.main.transform.position);
                test.Track(middle, he.forward * BigFoot.Speed);
                yield return null;
                if (!camera.IsAtTheEye)
                {
                    continue;
                }

                int wanted = WantedZoom(Vector3.Distance(Camera.main.transform.position, middle));
                if (wanted != zoomed)
                {
                    yield return bot.Tap(wanted > zoomed ? BotButton.Next : BotButton.Previous);
                    zoomed += Math.Sign(wanted - zoomed);
                    continue;
                }

                if (!camera.IsLensBusy && hidden == 0f && off < 0.06f * camera.FieldOfView)
                {
                    PhotoScore last = camera.LastScore;
                    yield return bot.Tap(BotButton.Primary);
                    yield return For(0.5f, () => camera.LastScore != last);
                    if (camera.LastScore != last)
                    {
                        Tell(camera.LastScore.Activity + " for " + camera.LastScore.Points);
                        // The next one from here would be the same.
                        break;
                    }
                }
            }

            bot.ReleaseEverything();
            yield return null;
        }

        /// <summary>
        /// There is no photo yet of him doing this, here and from this side. A person remembers that, and nobody takes the same photo
        /// twice, because the second one is worth nothing.
        /// </summary>
        bool IsNew()
        {
            PhotoRules rules = camera.Rules;
            Vector3 he = BigFoot.transform.position;
            Vector3 side = me.transform.position - he;
            side.y = 0f;
            return PhotoRepeats.Known(me.OwnerClientId).All(one =>
            {
                Vector3 before = one.View.Camera - one.View.BigFoot;
                before.y = 0f;
                return one.Activity != BigFootBody.Current.Activity || one.IsNight != PhotoLight.IsNight
                    || Vector3.Distance(one.View.BigFoot, he) > rules.samePlace || Vector3.Angle(before, side) > rules.sameSide;
            });
        }

        /// <summary>To another side of him.</summary>
        IEnumerator GoAround()
        {
            Vector3 he = BigFoot.transform.position;
            Vector3 side = me.transform.position - he;
            side.y = 0f;
            Vector3 goal = he + Quaternion.Euler(0f, around, 0f) * side.normalized * Mathf.Clamp(side.magnitude, 7f, PhotoRange - 4f);
            Vector3 from = me.transform.position;
            for (float limit = Time.time + 1.5f; Time.time < limit && !Interrupted;)
            {
                guide.Step(goal, false);
                yield return null;
            }

            if (Vector3.Distance(from, me.transform.position) < 1f)
            {
                // Something is in the way on that side.
                around = -around;
            }
        }

        /// <summary>At night a photo is only good as far as the flash lights.</summary>
        float Reach(float range) => PhotoLight.IsNight ? Mathf.Min(range, camera.Model.FlashRange - 1f) : range;

        /// <summary>He is near and nothing hides him from someone who crouches.</summary>
        bool CanPhotograph(float range)
        {
            Vector3 eyes = me.transform.position + PhotographerMovement.CrouchingEyes * Vector3.up;
            Vector3 he = BigFoot.transform.position;
            return Vector3.Distance(eyes, he) < range
                && BigFootSenses.IsClear(eyes, he + 1.2f * Vector3.up) && BigFootSenses.IsClear(eyes, he + 2.4f * Vector3.up);
        }

        int WantedZoom(float distance)
        {
            // How tall he would be in the photo without zoom. He is 3 m tall.
            float view = Mathf.Tan(camera.FieldOfView * 0.5f * Mathf.Deg2Rad) * camera.Zoom;
            float height = 3f / (2f * distance * view * PhotoFrame.Side);
            return Mathf.Clamp(Mathf.FloorToInt(Mathf.Log(WantedHeight / height, ZoomStep)), 0, 4);
        }

        bool Interrupted => me.Stun.IsStunned || Meter.IsFull;

        IEnumerator For(float seconds, Func<bool> done)
        {
            for (float limit = Time.time + seconds; Time.time < limit && !done();)
            {
                yield return null;
            }
        }

        void Tell(string what) => story.Add(FormattableString.Invariant($"{Seconds:0} s: {what}"));

        static int PointsIn(PhotoHand one) => Enumerable.Range(0, one.Count).Sum(i => one[i].Points);
    }
}
