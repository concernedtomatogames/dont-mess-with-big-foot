using System.Collections;
using UnityEngine;

namespace DontMess.Playtest
{
    /// <summary>Moves the bot's photographer with the sticks, or with the keys and the mouse, like a person would.</summary>
    public static class Walker
    {
        const float DegreesPerMousePixel = 0.08f;
        const float CloseEnough = 0.4f;

        /// <summary>Turns the view until the point is in its center.</summary>
        public static IEnumerator LookAt(this PlaytestRunner test, Vector3 point, float seconds = 3f)
        {
            float limit = Time.realtimeSinceStartup + seconds;
            while (true)
            {
                Vector2 left = DegreesTo(point);
                if (left.magnitude < 1f)
                {
                    break;
                }

                test.Check(Time.realtimeSinceStartup < limit, "to look at " + point + ", still " + left + " degrees away");
                Turn(test.Bot, left);
                yield return null;
            }

            Turn(test.Bot, Vector2.zero);
            yield return null;
        }

        /// <summary>Turns a bit towards the point in this frame.</summary>
        /// <returns>How many degrees are left, to the side.</returns>
        public static float TurnTo(this PlaytestRunner test, Vector3 point)
        {
            Vector2 left = DegreesTo(point);
            Turn(test.Bot, left);
            return left.x;
        }

        /// <summary>Keeps something that moves in the center of the view, without falling behind. Call it in every frame.</summary>
        /// <param name="velocity">How it moves, in meters per second.</param>
        public static void Track(this PlaytestRunner test, Vector3 point, Vector3 velocity)
        {
            Vector2 left = DegreesTo(point);
            if (test.Bot.Device == BotDevice.KeyboardAndMouse)
            {
                Turn(test.Bot, left);
                return;
            }

            const float ahead = 0.1f;
            const float eagerness = 8f;
            // PlayerControls squares the stick, so half a push is only a quarter of the speed.
            const float fullSpeed = 170f;
            const float deadZone = 0.125f;
            Vector2 drift = (DegreesTo(point + velocity * ahead) - left) / ahead;
            Vector2 speed = left * eagerness + drift;
            float push = speed.magnitude < 0.5f ? 0f : deadZone + (0.925f - deadZone) * Mathf.Sqrt(Mathf.Min(speed.magnitude / fullSpeed, 1f));
            test.Bot.LookStick(speed.normalized * push);
        }

        /// <summary>Walks in a straight line and looks ahead. The way must be free.</summary>
        public static IEnumerator GoTo(this PlaytestRunner test, Vector2 place, bool sprint = false, float seconds = 20f)
        {
            float limit = Time.realtimeSinceStartup + seconds;
            Transform me = Photographer.Local.transform;
            if (sprint)
            {
                test.Bot.Press(BotButton.Sprint);
            }

            while (true)
            {
                Vector2 left = place - new Vector2(me.position.x, me.position.z);
                if (left.magnitude < CloseEnough)
                {
                    break;
                }

                test.Check(Time.realtimeSinceStartup < limit, "to walk to " + place + ", stuck at " + me.position);
                Vector2 turn = DegreesTo(new Vector3(place.x, Camera.main.transform.position.y, place.y));
                Turn(test.Bot, turn);
                // First turn, then walk.
                test.Bot.Move(Mathf.Abs(turn.x) < 25f ? Vector2.up : Vector2.zero);
                yield return null;
            }

            test.Bot.Release(BotButton.Sprint);
            test.Bot.Move(Vector2.zero);
            Turn(test.Bot, Vector2.zero);
            yield return null;
        }

        static Vector2 DegreesTo(Vector3 point)
        {
            Transform eyes = Camera.main.transform;
            Vector3 wanted = Quaternion.LookRotation(point - eyes.position).eulerAngles;
            Vector3 now = eyes.eulerAngles;
            return new Vector2(Mathf.DeltaAngle(now.y, wanted.y), -Mathf.DeltaAngle(now.x, wanted.x));
        }

        static void Turn(Bot bot, Vector2 degrees)
        {
            if (bot.Device == BotDevice.Gamepad)
            {
                // Slower when it is close, and never inside the stick's dead zone.
                Vector2 stick = Vector2.ClampMagnitude(degrees / 25f, 1f);
                bot.LookStick(degrees == Vector2.zero ? Vector2.zero : stick.normalized * Mathf.Max(stick.magnitude, 0.25f));
            }
            else
            {
                bot.MoveMouse(Vector2.ClampMagnitude(degrees * 0.3f, 12f) / DegreesPerMousePixel);
            }
        }
    }
}
