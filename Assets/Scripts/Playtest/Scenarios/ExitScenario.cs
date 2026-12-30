using System.Collections;
using UnityEngine;

namespace DontMess.Playtest
{
    /// <summary>Tries to leave by the road. The photographer must think of Bigfoot, turn around and walk back.</summary>
    public sealed class ExitScenario : Scenario
    {
        public override IEnumerator Run(PlaytestRunner test)
        {
            yield return test.WaitForEveryone();
            var movement = Photographer.Local.GetComponent<PhotographerMovement>();
            Transform me = movement.transform;
            float line = ForestExit.Current.transform.position.z;

            // Around the van and down the road, everyone on their own side of it.
            float lane = test.Player * 1.3f;
            yield return test.GoTo(new Vector2(6.5f + lane, -103f));
            yield return test.GoTo(new Vector2(6f + lane, -110f));
            yield return test.GoTo(new Vector2(2.5f + lane, -117f));
            yield return test.LookAt(new Vector3(me.position.x, Camera.main.transform.position.y, line - 60f));
            test.Check(Caption.Current.Text == "", "no caption yet");

            // Running, and without ever letting go.
            test.Bot.Move(Vector2.up);
            test.Bot.Press(BotButton.Sprint);
            yield return test.WaitUntil(() => movement.IsGoingBack, 6f, "to turn around");
            test.Check(Caption.Current.Text == ForestExit.Current.Thought, "to say why");
            float furthest = me.position.z;
            float limit = Time.time + 1.1f;
            while (Time.time < limit)
            {
                furthest = Mathf.Min(furthest, me.position.z);
                yield return null;
            }

            if (test.Players > 1)
            {
                yield return test.SharedShot("turning-back");
            }
            else
            {
                yield return test.Shot("turning-back");
            }

            test.Check(Caption.Current.ShowsEverything, "to have room for the whole thought");
            test.Bot.ReleaseEverything();
            yield return test.WaitUntil(() => !movement.IsGoingBack, 6f, "to be back");
            test.Check(me.position.z > line + 2f, "to be in the forest again");
            test.Check(Vector3.Dot(me.forward, Vector3.forward) > 0.95f, "to look at the forest");
            test.Check(furthest > line - 4f, "to stop soon after the line, not at " + furthest);
            yield return test.Wait(1f);
        }
    }
}
