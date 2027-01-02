using System.Collections;
using System.Linq;
using UnityEngine;

namespace DontMess.Playtest
{
    /// <summary>
    /// Bigfoot takes berries, honey and mushrooms, and everyone sees it and takes a photo of it. Then he makes his special
    /// yogurts with them.
    /// </summary>
    public sealed class GatherScenario : Scenario
    {
        // Longer than anyone needs for a photo. The host ends it.
        const float Lasts = 45f;

        public override float TimeLimit => 160f;

        public override IEnumerator Run(PlaytestRunner test)
        {
            yield return test.WaitForEveryone();
            yield return test.WaitUntil(() => BigFoot.Current != null && MatchClock.Current != null, 10f, "Bigfoot");
            yield return test.WaitUntilSmooth();
            BigFoot him = BigFoot.Current;
            bool isHost = test.Player == 0;
            if (isHost)
            {
                him.Life.MindsNobody = true;
                him.MakePuppet(false);
                MatchClock.Current.Set(14f, 0f);
                yield return test.Wait(0.3f);
                test.Check(him.SpecialYogurts == YogurtSupply.Batch, "only the batch of the day before, not " + him.SpecialYogurts);
            }

            RoutineSpot machine = RoutineSpot.All.First(one => one.Activity == BigFootState.MakingYogurt);
            foreach (Ingredient what in Routine.Recipe)
            {
                RoutineSpot spot = RoutineSpot.All.Where(one => one.Activity == BigFootState.Gathering && one.Ingredient == what)
                    .OrderBy(one => Vector3.Distance(one.transform.position, machine.transform.position)).FirstOrDefault();
                test.Check(spot != null, what + " in the scene. Use Tools > Big Foot > Rebuild Routine In Scene");
                if (isHost)
                {
                    him.PutAt(spot.transform.TransformPoint(new Vector3(0f, 0f, -1.1f)), spot.transform.eulerAngles.y + 60f);
                    him.Life.GoDo(spot, Lasts);
                }

                yield return RoutineScenario.Photograph(test, him, spot, ClearView(spot), 1.3f, what.ToString());
                GameObject held = him.GetComponent<BigFootTools>().InHand;
                test.Check(what == Ingredient.Honey ? held == null : held != null && held.name == "Basket", "a basket for everything but honey, not " + held);
                if (held != null)
                {
                    yield return test.CloseUp("basket-" + what, him.transform.TransformPoint(new Vector3(-1.9f, 1.4f, 1.3f)), him.transform.TransformPoint(new Vector3(-0.2f, 0.9f, 0.3f)));
                }

                if (isHost)
                {
                    test.Check(!him.Life.Has(what), "the " + what + " only when he is done");
                    him.Life.Finish();
                    test.Check(him.Life.Has(what), "the " + what + " with him");
                }

                yield return test.WaitUntil(() => him.State != BigFootState.Gathering, 5f, "him to go away with the " + what);
            }

            if (isHost)
            {
                him.PutAt(machine.transform.TransformPoint(new Vector3(0f, 0f, -1.1f)), machine.transform.eulerAngles.y + 60f);
                him.Life.GoDo(machine, Lasts);
            }

            yield return test.WaitUntil(() => him.State == BigFootState.MakingYogurt, 25f, "him to make yogurt");
            yield return test.Wait(2f);
            if (isHost)
            {
                him.Life.Finish();
                test.Check(him.SpecialYogurts == 2 * YogurtSupply.Batch, "another batch of special yogurts, not " + him.SpecialYogurts);
                test.Check(!Routine.Recipe.Any(him.Life.Has), "nothing left of what he took");
            }

            yield return test.WaitUntil(() => him.State != BigFootState.MakingYogurt, 5f, "him to leave his machine");
        }

        /// <summary>A place next to him without a tree in the way. It is the same on every computer.</summary>
        static Vector3 ClearView(RoutineSpot spot)
        {
            foreach (Vector3 from in new[] { new Vector3(3f, 0f, 1.4f), new Vector3(-3f, 0f, 1.4f), new Vector3(3.2f, 0f, -0.4f), new Vector3(-3.2f, 0f, -0.4f) })
            {
                Vector3 him = spot.transform.position + 1.4f * Vector3.up;
                // Also where the second player stands.
                if (new[] { 0f, -1.1f }.All(side => !Physics.CheckSphere(spot.transform.TransformPoint(from + side * Vector3.right) + 1.2f * Vector3.up, 0.4f, Layers.BlocksSight)
                    && !Physics.Linecast(spot.transform.TransformPoint(from + side * Vector3.right) + 1.5f * Vector3.up, him, Layers.BlocksSight)))
                {
                    return from;
                }
            }

            return new Vector3(3f, 0f, 1.4f);
        }
    }
}
