using System.Collections;
using UnityEngine;

namespace DontMess.Playtest
{
    /// <summary>
    /// Bigfoot walks towards someone, far away and then close, and then he chases them. Nobody listens: it checks what the game
    /// wants to play.
    /// </summary>
    public sealed class SoundScenario : Scenario
    {
        public override float TimeLimit => 90f;

        public override IEnumerator Run(PlaytestRunner test)
        {
            yield return test.WaitForEveryone();
            yield return test.WaitUntil(() => BigFoot.Current != null, 10f, "to see Bigfoot");
            BigFoot him = BigFoot.Current;
            Transform me = Photographer.Local.transform;
            Footsteps steps = Footsteps.Current;
            StepShake shake = StepShake.Current;
            Music music = Music.Current;
            test.Check(steps != null && shake != null && music != null, "the sounds in the scene");
            yield return test.Wait(1f);
            test.Check(music.Fear == 0f, "calm music");

            him.MakePuppet(true);
            him.PutAt(me.position + 32f * me.forward, me.eulerAngles.y + 180f);
            him.Perform(BigFootState.Wander);
            yield return test.Wait(0.5f);
            int before = steps.BigFootSteps;
            him.WalkTo(me.position + 24f * me.forward, Speeds.BigFootWalk);
            yield return test.Wait(3f);
            int walked = steps.BigFootSteps - before;
            Debug.Log("Playtest: " + walked + " steps in 3 seconds of walk");
            test.Check(walked >= 4 && walked <= 8, "about 6 steps in 3 seconds, not " + walked);
            test.Check(shake.Strength == 0f, "nothing to shake from far away");

            him.PutAt(me.position + 12f * me.forward, me.eulerAngles.y + 180f);
            him.WalkTo(me.position + 5f * me.forward, Speeds.BigFootWalk);
            yield return test.WaitUntil(() => shake.Strength > 0.2f, 5f, "a step that shakes the view");

            him.MakePuppet(false);
            yield return test.WaitUntil(() => music.Fear >= 1f, 12f, "the music of the chase");
            // He hits them, celebrates, and leaves them in peace for a while.
            yield return test.WaitUntil(() => music.Fear <= 0f, 25f, "calm music again");
        }
    }
}
