using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Unity.Netcode;
using UnityEngine;
using static DontMess.Playtest.MenuScenario;
using static DontMess.Playtest.StudioScenario;
using Object = UnityEngine.Object;

namespace DontMess.Playtest
{
    /// <summary>
    /// Everyone packs a camera that they have unlocked, clothes and three distractions, and has exactly that in the forest. With two
    /// players also: who is ready, going back to the wall, and a second trip in which the host doesn't wait.
    /// </summary>
    public sealed class PackingScenario : Scenario
    {
        // By place in the group. Two of the same are allowed.
        static readonly DistractionSet[] Wanted =
        {
            new() { First = DistractionKind.Banana, Second = DistractionKind.Banana, Third = DistractionKind.Treat },
            new() { First = DistractionKind.Cutout, Second = DistractionKind.Toy, Third = DistractionKind.Toy },
        };

        public override bool UsesMenu => true;

        public override bool UsesStudio => true;

        public override float TimeLimit => 120f;

        static bool IsHost => NetworkManager.Singleton.IsHost;

        static IEnumerable<Studio.Member> Members => Enumerable.Range(0, Studio.Current.Count).Select(i => Studio.Current[i]);

        static DistractionSet WantedBy(int place) => Wanted[place % Wanted.Length];

        static Outfit ClothesOf(int place) => place % 2 == 0 ? Outfit.Hat : Outfit.Gardener;

        public override IEnumerator Run(PlaytestRunner test)
        {
            EarnTheZoomCamera(test);
            EarnTheClothes(test);
            yield return MeetInStudio(test);
            yield return BeInStudio(test, 0, 1);
            yield return GoToPack(test);
            DistractionSet first = Progress.Player.Bag;
            test.Check(first.Equals(DistractionSet.ForPlace(test.Player)), "the first bag of this place, not " + Words(first));
            test.Check(CameraModel.Chosen == CameraKind.Standard, "the standard camera at first, not " + CameraModel.Chosen);

            if (test.Bot.Device == BotDevice.Gamepad)
            {
                yield return PackWithTheRows(test);
            }
            else
            {
                yield return PackWithTheCards(test);
            }

            yield return test.WaitUntil(() => Members.All(one => one.Camera == CameraKind.Zoom && one.Bag.Equals(WantedBy(one.Slot))), 5f,
                "to see what everyone packed, not " + string.Join("; ", Members.Select(one => one.Camera + " " + Words(one.Bag))));
            if (test.Players > 1)
            {
                yield return ChangeTheirMinds(test);
            }

            yield return test.Wait(0.5f);
            yield return test.SharedShot("packing");
            if (test.Players == 1)
            {
                // The words are longer, and must fit too.
                GameText.Language = Language.Spanish;
                yield return test.Wait(0.5f);
                yield return test.SharedShot("packing-in-spanish");
                GameText.Language = Language.English;
            }

            if (IsHost)
            {
                yield return test.WaitUntil(() => Members.Count(one => one.IsReady) == test.Players - 1, 15f, "the others to be ready");
                test.Check(Studio.Current.IsPacking, "the van to wait for the host");
                // Long enough for the others to see the page too.
                yield return test.Wait(1f);
                yield return Press(test, "Packing/Ready");
            }

            yield return ArriveInForest(test);
            yield return HaveEverything(test);
            yield return test.SharedShot("packed-in-forest");
            foreach (Photographer one in Photographer.All)
            {
                Outfit clothes = one.GetComponent<PhotographerLook>().Outfit;
                test.Check(clothes == ClothesOf(one.Slot), "the photographer " + one.Slot + " with the clothes they packed, not " + clothes);
                if (one != Photographer.Local)
                {
                    Transform body = one.transform;
                    yield return test.CloseUp("clothes-" + clothes, body.TransformPoint(new Vector3(-0.9f, 1.5f, 1.9f)), body.position + 1.05f * Vector3.up);
                }
            }

            if (test.Players > 1)
            {
                yield return LeaveWithoutWaiting(test);
            }
        }

        // The four photos of Couch Potato.
        static void EarnTheZoomCamera(PlaytestRunner test)
        {
            for (ulong i = 0; i < 4; i++)
            {
                Progress.Player.Bank(new BankedPhoto
                {
                    Match = 1, Id = i + 1, Author = 1, Activity = BigFootActivity.WatchingTv, ShowsBigFoot = true, Night = i == 0, Points = 350, Stars = 3,
                }, 1);
            }

            test.Check(Progress.Player.Has(Unlocks.ZoomCamera) && !Progress.Player.Has(Unlocks.NightCamera), "only the Zoom camera unlocked");
        }

        // The photos of Morning Jog and Green Thumb.
        static void EarnTheClothes(PlaytestRunner test)
        {
            for (ulong i = 0; i < 6; i++)
            {
                Progress.Player.Bank(new BankedPhoto
                {
                    Match = 1, Id = i + 11, Author = 1, Activity = i < 3 ? BigFootActivity.Running : BigFootActivity.Watering, ShowsBigFoot = true, Points = 300, Stars = 3,
                }, 1);
            }

            test.Check(Progress.Player.Has(Unlocks.SimpleHat) && Progress.Player.Has(Unlocks.Gardener), "the hat and the gardener outfit unlocked");
        }

        static IEnumerator PackWithTheRows(PlaytestRunner test)
        {
            yield return ChooseNext(test, "Packing/Camera");
            for (int i = 0; i < 2 && Outfits.Chosen != ClothesOf(test.Player); i++)
            {
                yield return ChooseNext(test, "Packing/Outfit");
            }

            DistractionSet wanted = WantedBy(test.Player);
            for (int slot = 0; slot < DistractionSet.Slots; slot++)
            {
                for (int i = 0; i < (int)DistractionKind.Treat && Progress.Player.Bag[slot] != wanted[slot]; i++)
                {
                    yield return ChooseNext(test, "Packing/Slot" + (slot + 1));
                }
            }
        }

        /// <summary>Each click fills the next slot, and a locked camera stays where it is.</summary>
        static IEnumerator PackWithTheCards(PlaytestRunner test)
        {
            yield return Press(test, "Packing/ZoomCamera");
            yield return Press(test, "Packing/NightCamera");
            Progress.Player.Choose(Outfits.ItemOf(ClothesOf(test.Player)));
            test.Check(CameraModel.Chosen == CameraKind.Zoom, "the camera that they have, not " + CameraModel.Chosen);
            DistractionSet wanted = WantedBy(test.Player);
            for (int slot = 0; slot < DistractionSet.Slots; slot++)
            {
                yield return Press(test, "Packing/" + wanted[slot]);
            }
        }

        static IEnumerator ChangeTheirMinds(PlaytestRunner test)
        {
            bool IsAnyoneReady() => Members.Any(one => one.IsReady);
            if (IsHost)
            {
                yield return test.WaitUntil(IsAnyoneReady, 10f, "the other one to be ready");
                yield return test.WaitUntil(() => !IsAnyoneReady(), 10f, "the other one to change something else");
                yield return Press(test, "Packing/Back");
            }
            else
            {
                // The host is still on their way through the same rows.
                yield return test.Wait(1f);
                yield return Press(test, "Packing/Ready");
                yield return test.WaitUntil(IsAnyoneReady, 2f, "to be ready");
                yield return test.Wait(1f);
                test.Check(Studio.Current.IsPacking, "the van to wait for everyone");
                yield return Press(test, "Packing/Ready");
                yield return test.WaitUntil(() => !IsAnyoneReady(), 2f, "not to be ready any more");
            }

            yield return test.WaitUntil(() => Menu.Current.Page == MenuPage.Studio, 15f, "to go back to the wall, not to " + Menu.Current.Page);
            yield return GoToPack(test);
            test.Check(!IsAnyoneReady() && Progress.Player.Bag.Equals(WantedBy(test.Player)), "the same bag, and nobody ready");
            if (!IsHost)
            {
                yield return Press(test, "Packing/Ready");
            }
        }

        static IEnumerator HaveEverything(PlaytestRunner test)
        {
            bool Has(Photographer one)
            {
                var hand = one.GetComponent<DistractionHand>();
                DistractionSet wanted = WantedBy(one.Slot);
                return Enumerable.Range(0, DistractionSet.Slots).All(slot => hand[slot] == wanted[slot])
                    && one.GetComponent<CameraInHand>().Model.Kind == CameraKind.Zoom;
            }

            yield return test.WaitUntil(() => Photographer.All.All(Has), 3f, "everyone with what they packed");
            yield return test.WaitUntil(() => DistractionBar.Current.IsVisible, 10f, "the slots on the screen");
            // The bar writes it in its next frame.
            yield return test.WaitUntil(() => DistractionBar.Current.Words(0).Contains(GameText.NameOf(WantedBy(test.Player).First)), 0.5f,
                "the first thing in the first slot, not " + DistractionBar.Current.Words(0));
        }

        /// <summary>The bag is the same as last time, and whoever isn't ready comes along anyway.</summary>
        static IEnumerator LeaveWithoutWaiting(PlaytestRunner test)
        {
            yield return test.Wait(1f);
            if (IsHost)
            {
                Object.FindAnyObjectByType<MatchLoop>().GoToStudio();
            }

            yield return test.WaitUntil(() => Menu.Current.Page == MenuPage.Studio && Photographer.All.Count == 0, 10f, "the studio again");
            yield return GoToPack(test);
            if (IsHost)
            {
                yield return Press(test, "Packing/Ready");
                yield return test.WaitUntil(() => Members.Any(one => one.IsReady), 2f, "the host to be ready");
                yield return test.Wait(1f);
                test.Check(Studio.Current.IsPacking, "the van to wait for everyone");
                yield return Press(test, "Packing/Ready");
            }

            yield return ArriveInForest(test);
            yield return HaveEverything(test);
            yield return test.Wait(1f);
        }

        static string Words(DistractionSet bag) => bag.First + " " + bag.Second + " " + bag.Third;
    }
}
