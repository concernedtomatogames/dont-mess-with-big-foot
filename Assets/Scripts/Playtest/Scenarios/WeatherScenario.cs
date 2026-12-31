using System.Collections;
using UnityEngine;

namespace DontMess.Playtest
{
    /// <summary>
    /// The match has the level that the host brought. Then the host goes through all of them, and everyone checks what each
    /// one does to the sky, the eyes and the ears. In the rain they also look through the camera.
    /// </summary>
    public sealed class WeatherScenario : Scenario
    {
        // On the path, in front of where the players appear.
        static readonly Vector3 Stage = new(-6.5f, 0f, -85f);

        public override float TimeLimit => 130f;

        // So the clock starts at the hour of the level.
        public override bool ClockRuns => true;

        public override IEnumerator Run(PlaytestRunner test)
        {
            yield return test.WaitForEveryone();
            yield return test.WaitUntil(() => MatchLevel.Current != null && MatchClock.Current != null && BigFoot.Current != null, 10f, "the match");
            MatchLevel level = MatchLevel.Current;
            MatchClock clock = MatchClock.Current;
            int first = LevelChoice.FromOptions(LaunchOptions.Current);
            test.Check(level.Number == first, "level " + first + ", not " + level.Number);
            if (!LaunchOptions.Current.Has("hour"))
            {
                float late = clock.Hour - level.Settings.startHour;
                test.Check(late >= 0f && late < 1.5f, "to start at " + level.Settings.startHour + ", not at " + clock.Hour);
            }

            yield return test.WaitUntilSmooth();
            if (test.Player == 0)
            {
                BigFoot.Current.PutAt(Stage, 180f);
            }

            yield return test.WaitUntil(() => Vector3.Distance(BigFoot.Current.transform.position, Stage) < 2f, 5f, "Bigfoot on the path");
            yield return test.LookAt(Stage + 2.5f * Vector3.up);
            for (int number = 1; number <= GroupProgress.LevelCount; number++)
            {
                if (test.Player == 0)
                {
                    level.Set(number);
                    clock.Set(Mathf.Max(10f, level.Settings.startHour), 0f);
                }

                yield return test.WaitUntil(() => level.Number == number && clock.HoursPerSecond == 0f
                    && Mathf.Abs(clock.Hour - Mathf.Max(10f, level.Settings.startHour)) < 0.01f, 10f, "level " + number);
                // Until the rain falls everywhere and the lens is wet.
                yield return test.Wait(2.5f);
                Check(test, level.Settings, clock.Hour);
                yield return test.SharedShot("level-" + number);
                if (number == 2)
                {
                    yield return LookThroughTheCamera(test);
                }
            }

            if (test.Player == 0)
            {
                level.Set(1);
            }

            yield return test.WaitUntil(() => level.Number == 1, 10f, "the first level again");
            yield return test.Wait(0.5f);
            test.Check(RainView.Current.InTheAir == 0 && RainView.Current.OnLens == 0f, "the rain to stop");
            yield return test.Wait(1f);
        }

        static void Check(PlaytestRunner test, LevelSettings level, float hour)
        {
            Weather weather = level.weather;
            test.Check(Mathf.Abs(RenderSettings.fogEndDistance - weather.FogEnd) < 0.01f, "fog up to " + weather.FogEnd + " m, not " + RenderSettings.fogEndDistance);
            float hidden = Camera.main.farClipPlane - weather.FogEnd;
            test.Check(hidden >= 0f && hidden < 10f, "nothing drawn behind the fog");
            Color sky = RenderSettings.skybox.GetColor("_Horizon");
            Color fog = RenderSettings.fogColor.linear;
            test.Check(Mathf.Abs(sky.r - fog.r) + Mathf.Abs(sky.g - fog.g) + Mathf.Abs(sky.b - fog.b) < 0.03f, "fog with the color of the sky");

            RainView rain = RainView.Current;
            test.Check(weather.rain > 0f ? rain.InTheAir > 300 : rain.InTheAir == 0, "the rain of the level, not " + rain.InTheAir + " drops");
            test.Check(Mathf.Abs(rain.OnLens - weather.rain) < 0.01f, "a lens as wet as the weather, not " + rain.OnLens);

            float clearSight = BigFootSenses.SightAt(hour, default);
            float sight = BigFootSenses.SightAt(hour);
            test.Check(weather.fog > 0f ? sight < clearSight * 0.7f : sight == clearSight, "Bigfoot to see " + (weather.fog > 0f ? "less" : "well") + ", not " + sight + " m");
            float steps = Noises.OfSteps(Stance.Standing, 2f);
            test.Check(weather.rain > 0f ? steps < Noises.Walking * 0.5f : steps == Noises.Walking, "steps that carry less only in the rain, not " + steps + " m");
            int target = ProofMeter.TargetFor(test.Players, level.proof);
            test.Check(ProofMeter.Current.Target == target, "a target of " + target + ", not " + ProofMeter.Current.Target);
        }

        static IEnumerator LookThroughTheCamera(PlaytestRunner test)
        {
            var camera = Photographer.Local.GetComponent<CameraInHand>();
            var hand = Photographer.Local.GetComponent<PhotoHand>();
            test.Bot.Press(BotButton.RaiseCamera);
            yield return test.WaitUntil(() => camera.IsAtTheEye && !camera.IsLensBusy, 2f, "the camera at the eye");
            yield return test.LookAt(BigFoot.Current.transform.position + 1.5f * Vector3.up);
            yield return test.Shot("lens");
            yield return test.Bot.Tap(BotButton.Primary);
            yield return test.WaitUntil(() => hand.Count == 1 && PhotoAlbum.PrintOf(null, hand[0]).IsDeveloped, 5f, "a photo");
            yield return test.Shot("photo");
            test.Bot.ReleaseEverything();
            yield return test.Wait(0.6f);
            yield return test.LookAt(Stage + 2.5f * Vector3.up);
        }
    }
}
