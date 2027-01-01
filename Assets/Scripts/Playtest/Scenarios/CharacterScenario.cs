using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;
using static DontMess.Playtest.MenuScenario;
using static DontMess.Playtest.StudioScenario;

namespace DontMess.Playtest
{
    /// <summary>
    /// Everyone chooses who they are, a color and what they wear, and all the others see it, in the studio and in the forest. One
    /// player alone also sees what somebody new sees, tries on what isn't theirs yet, and poses for a picture of every character.
    /// </summary>
    public sealed class CharacterScenario : Scenario
    {
        // By place in the group. Two of the same are allowed.
        static readonly (Look Look, string Name)[] Wanted =
        {
            (Of(CharacterKind.DiscoChampion, "purple", Hat.None, Glasses.Aviators, Outfit.Scarf, true), "Travolta"),
            (Of(CharacterKind.Explorer, "sky", Hat.Bucket, Glasses.Hearts, Outfit.Plain), "Señora Ñandú"),
            (Of(CharacterKind.Birdwatcher, "green", Hat.Straw, Glasses.Round, Outfit.Gardener, true), ""),
            (Of(CharacterKind.Adventurer, "red", Hat.Beanie, Glasses.Square, Outfit.Scarf), "Mr. Brave"),
            (Of(CharacterKind.Explorer, "burgundy", Hat.Felt, Glasses.CatEye, Outfit.Scarf, true), "Lost Lucy"),
            (Of(CharacterKind.DiscoChampion, "teal", Hat.Beanie, Glasses.None, Outfit.Gardener), ""),
        };

        readonly bool isCrowd;

        /// <param name="isCrowd">Only one player, with five others who aren't there, to measure the frames with everyone in view.</param>
        public CharacterScenario(bool isCrowd) => this.isCrowd = isCrowd;

        public override bool UsesMenu => true;

        public override bool UsesStudio => true;

        public override float TimeLimit => 150f;

        static IEnumerable<Studio.Member> Members => Enumerable.Range(0, Studio.Current.Count).Select(i => Studio.Current[i]);

        static LineUp LineUp => UnityEngine.Object.FindAnyObjectByType<LineUp>();

        static Look Of(CharacterKind character, string color, Hat hat, Glasses glasses, Outfit outfit, bool sits = false) =>
            new() { Character = character, Color = ClothesColor.PlaceOf(color), Hat = hat, Glasses = glasses, Outfit = outfit, InWheelchair = sits };

        // The wheelchair is there for those who chose it, and only for them.
        static bool HasItsChair(Figure one) => one.GetComponentsInChildren<Wheelchair>().Length == (one.Look.InWheelchair ? 1 : 0);

        // Whoever writes nothing has the name of their bot, and the bots don't arrive in order.
        static bool IsNameOf(int place, string name) => Wanted[place].Name.Length > 0 ? name == Wanted[place].Name
            : Enumerable.Range(0, Session.MaxPlayers).Any(one => PlaytestRunner.NameOf(one) == name);

        public override IEnumerator Run(PlaytestRunner test)
        {
            if (isCrowd)
            {
                yield return StandInACrowd(test);
                yield break;
            }

            bool isAlone = test.Players == 1;
            if (isAlone)
            {
                Menu.Current.IntroduceCharacter();
                yield return MeetInStudio(test);
                yield return test.WaitUntil(() => Menu.Current.Page == MenuPage.Character, 25f, "somebody new to choose first, not " + Menu.Current.Page);
                yield return test.Wait(1f);
                test.Check(Looks.OwnGlasses(CharacterKind.Birdwatcher) == Glasses.Round && LineUp.Mine.Figure.Look.Glasses == Glasses.None, "no glasses at first");
                yield return Turn(test, "Character/Who", () => LineUp.Mine.Figure.Look.Character == CharacterKind.Birdwatcher);
                test.Check(LineUp.Mine.Figure.Look.Glasses == Glasses.Round, "her own glasses, not " + LineUp.Mine.Figure.Look.Glasses);
                yield return Turn(test, "Character/Who", () => LineUp.Mine.Figure.Look.Character == CharacterKind.Adventurer);
                test.Check(LineUp.Mine.Figure.Look.Glasses == Glasses.None, "her glasses to stay with her");
                yield return TryWhatIsLocked(test);
                yield return Press(test, "Character/Back");
                yield return BeInStudio(test, 0, 1);
            }
            else
            {
                yield return MeetInStudio(test);
                yield return BeInStudio(test, 0, 1);
                test.Check(Members.Select(one => one.Look.ColorFor(one.Slot)).Distinct().Count() == test.Players, "nobody like somebody else at first");
            }

            EarnTheClothes(test);
            yield return Press(test, "Studio/Character");
            test.Check(Studio.Current.TryGetMe(out Studio.Member me), "to be in the group");
            (Look wanted, string name) = Wanted[me.Slot];
            yield return Write(test, name);
            yield return Turn(test, "Character/Who", () => Looks.Chosen.Character == wanted.Character);
            yield return Turn(test, "Character/Color", () => Looks.Chosen.Color == wanted.Color);
            yield return Turn(test, "Character/Moves", () => Looks.Chosen.InWheelchair == wanted.InWheelchair);
            yield return Press(test, "Character/Clothes");
            test.Check(Menu.Current.Page == MenuPage.Clothes, "the clothes after the character, not " + Menu.Current.Page);
            yield return Turn(test, "Clothes/Hat", () => Looks.Chosen.Hat == wanted.Hat);
            yield return Turn(test, "Clothes/Glasses", () => Looks.Chosen.Glasses == wanted.Glasses);
            yield return Turn(test, "Clothes/Outfit", () => Looks.Chosen.Outfit == wanted.Outfit);

            yield return test.WaitUntil(() => Members.All(one => one.Look.Equals(Wanted[one.Slot].Look) && IsNameOf(one.Slot, one.Name.ToString())), 20f,
                "to see what everyone chose, not " + string.Join("; ", Members.Select(one => one.Name + ": " + one.Look)));
            // For the last one to finish turning around.
            yield return test.Wait(2f);
            StudioFigure[] group = LineUp.GetComponentsInChildren<StudioFigure>();
            test.Check(group.Length == test.Players, "everyone posing, not " + group.Length);
            test.Check(group.All(one => HasItsChair(one.Figure)), "the wheelchairs in the studio");
            test.Check(LineUp.Mine.Figure.Look.Equals(wanted) && IsNameOf(me.Slot, LineUp.Mine.Name), "me in front");
            yield return Press(test, "Clothes/Back");
            yield return test.Wait(1.5f);
            yield return test.SharedShot("group");
            if (isAlone)
            {
                yield return Pose(test);
            }

            yield return Press(test, "Character/Back");
            if (NetworkManager.Singleton.IsHost)
            {
                // Somebody could still be looking at the group.
                yield return test.Wait(4f);
            }

            yield return GoToForest(test);
            bool IsDressed(Photographer one) => one.GetComponentInChildren<Figure>().Look.Equals(isAlone ? Looks.Chosen : Wanted[one.Slot].Look);
            yield return test.WaitUntil(() => Photographer.All.All(IsDressed), 3f, "everyone in the forest as they were in the studio");
            test.Check(Photographer.All.All(one => HasItsChair(one.GetComponentInChildren<Figure>())), "the wheelchairs in the forest");
            foreach (Photographer one in Photographer.All)
            {
                string printed = FrontPage.Current.NameOf(one.OwnerClientId);
                test.Check(IsNameOf(one.Slot, printed), "the name of " + one.Slot + " for the newspaper, not " + printed);
                if (one != Photographer.Local)
                {
                    Transform body = one.transform;
                    yield return test.CloseUp("forest-" + one.Slot, body.TransformPoint(new Vector3(-0.9f, 1.5f, 1.9f)), body.position + 1.05f * Vector3.up);
                }
            }

            yield return test.SharedShot("forest");
        }

        static IEnumerator StandInACrowd(PlaytestRunner test)
        {
            yield return MeetInStudio(test);
            yield return BeInStudio(test, 0, 1);
            EarnTheClothes(test);
            Look mine = Wanted[0].Look;
            Progress.Player.Name = Wanted[0].Name;
            Progress.Player.Color = ClothesColor.All[mine.Color].Id;
            Progress.Player.InWheelchair = mine.InWheelchair;
            test.Check(Progress.Player.Choose(Looks.ItemOf(mine.Character)) && Progress.Player.Choose(Looks.ItemOf(mine.Glasses))
                && Progress.Player.Choose(Looks.ItemOf(mine.Outfit)), "to be " + mine);
            Studio.Current.Bring();
            yield return Press(test, "Studio/Character");
            Transform crowd = new GameObject("Crowd").transform;
            StudioFigure[] places = LineUp.GetComponentsInChildren<StudioFigure>(true);
            for (int i = 1; i < places.Length; i++)
            {
                StudioFigure friend = UnityEngine.Object.Instantiate(places[i], places[i].transform.position, places[i].transform.rotation, crowd);
                friend.gameObject.SetActive(true);
                string name = Wanted[i].Name.Length > 0 ? Wanted[i].Name : PlaytestRunner.NameOf(i);
                friend.Show(Wanted[i].Look, i, name);
            }

            for (int i = 0; i < 4; i++)
            {
                yield return test.Wait(3.3f);
                yield return test.Shot("crowd-" + i);
            }

            yield return CompareGlasses(test);

            // The words are longer, and must fit too.
            GameText.Language = Language.Spanish;
            yield return test.Wait(0.5f);
            yield return test.Shot("in-spanish");
            yield return Press(test, "Character/Clothes");
            yield return test.Wait(1.5f);
            yield return test.Shot("clothes-in-spanish");
            GameText.Language = Language.English;
        }

        /// <summary>Takes everyone's glasses off and on again many times, so that whatever else the computer does slows both halves the same.</summary>
        static IEnumerator CompareGlasses(PlaytestRunner test)
        {
            Renderer[] glasses = UnityEngine.Object.FindObjectsByType<Renderer>()
                .Where(one => one.enabled && one.sharedMaterial != null && one.sharedMaterial.name == "Glasses").ToArray();
            test.Check(glasses.Length == Wanted.Count(one => one.Look.Glasses != Glasses.None), "the glasses of everyone, not " + glasses.Length);
            List<float>[] frames = { new(), new() };
            for (int turn = 0; turn < 24; turn++)
            {
                int worn = turn % 2;
                foreach (Renderer one in glasses)
                {
                    one.enabled = worn == 1;
                }

                // The first frames still belong to the other half.
                yield return null;
                yield return null;
                yield return null;
                for (float end = Time.unscaledTime + 0.5f; Time.unscaledTime < end;)
                {
                    yield return null;
                    frames[worn].Add(1000f * Time.unscaledDeltaTime);
                }
            }

            string Half(List<float> some) => some.Count + " frames, average " + some.Average().ToString("0.00") + " ms, half under "
                + some.OrderBy(one => one).ElementAt(some.Count / 2).ToString("0.00") + " ms";
            Debug.Log("Glasses off: " + Half(frames[0]) + ". Glasses on: " + Half(frames[1]) + ".");
        }

        /// <summary>It can be seen, with what has to be done for it, but whoever leaves keeps what they had.</summary>
        static IEnumerator TryWhatIsLocked(PlaytestRunner test)
        {
            yield return Press(test, "Character/Clothes");
            yield return Turn(test, "Clothes/Hat", () => LineUp.Mine.Figure.Look.Hat == Hat.Straw);
            test.Check(Looks.Chosen.Hat == Hat.None, "to keep no hat, not " + Looks.Chosen.Hat);
            Text note = Menu.Current.transform.Find("Clothes/Needs/Label").GetComponent<Text>();
            test.Check(note.isActiveAndEnabled && note.text.Contains(GameText.Of(Albums.GreenThumb)), "to know how to get it, not: " + note.text);
            yield return test.Wait(1.2f);
            yield return test.Shot("locked");
            yield return Press(test, "Clothes/Done");
            yield return test.WaitUntil(() => LineUp.Mine.Figure.Look.Hat == Hat.None, 1f, "the hat to stay in the studio");
            yield return Press(test, "Studio/Character");
        }

        /// <summary>Pictures of everyone, in many clothes and moments of what they do.</summary>
        static IEnumerator Pose(PlaytestRunner test)
        {
            Look[] looks =
            {
                Of(CharacterKind.Adventurer, "teal", Hat.None, Glasses.None, Outfit.Plain),
                Of(CharacterKind.Birdwatcher, "yellow", Hat.None, Glasses.Round, Outfit.Plain),
                Of(CharacterKind.DiscoChampion, "red", Hat.None, Glasses.Aviators, Outfit.Plain),
                Of(CharacterKind.Explorer, "blue", Hat.None, Glasses.None, Outfit.Plain),
                Of(CharacterKind.Adventurer, "olive", Hat.Felt, Glasses.Square, Outfit.Scarf),
                Of(CharacterKind.Birdwatcher, "burgundy", Hat.Beanie, Glasses.Hearts, Outfit.Scarf, true),
                Of(CharacterKind.DiscoChampion, "sky", Hat.Bucket, Glasses.CatEye, Outfit.Plain),
                Of(CharacterKind.Explorer, "green", Hat.Straw, Glasses.Aviators, Outfit.Gardener, true),
                Of(CharacterKind.Adventurer, "cream", Hat.Bucket, Glasses.Aviators, Outfit.Gardener, true),
                Of(CharacterKind.Birdwatcher, "navy", Hat.Felt, Glasses.None, Outfit.Plain),
                Of(CharacterKind.DiscoChampion, "charcoal", Hat.Straw, Glasses.Hearts, Outfit.Gardener, true),
                Of(CharacterKind.Explorer, "purple", Hat.Beanie, Glasses.Square, Outfit.Scarf),
            };
            for (int i = 0; i < looks.Length; i++)
            {
                if (i == 4)
                {
                    yield return Press(test, "Character/Clothes");
                }

                test.Check(Progress.Player.Choose(Looks.ItemOf(looks[i].Character)) && Progress.Player.Choose(Looks.ItemOf(looks[i].Hat))
                    && Progress.Player.Choose(Looks.ItemOf(looks[i].Glasses)) && Progress.Player.Choose(Looks.ItemOf(looks[i].Outfit)), "to have " + looks[i]);
                Progress.Player.Color = ClothesColor.All[looks[i].Color].Id;
                Progress.Player.InWheelchair = looks[i].InWheelchair;
                UnityEngine.Object.FindAnyObjectByType<CharacterPage>().Write();
                Studio.Current.Bring();
                // Each one at two moments of what they do.
                string name = $"{i + 1:00}-{looks[i].Character}";
                yield return test.Wait(1.3f);
                yield return test.Shot(name);
                if (i < 4)
                {
                    yield return test.Wait(2.1f);
                    yield return test.Shot(name + "-later");
                    yield return test.Wait(1.9f);
                    yield return test.Shot(name + "-much-later");
                }
            }

            yield return Press(test, "Clothes/Back");
        }

        static IEnumerator Turn(PlaytestRunner test, string path, Func<bool> isThere)
        {
            for (int i = 0; i < ClothesColor.All.Count && !isThere(); i++)
            {
                yield return ChooseNext(test, path);
            }

            test.Check(isThere(), path + " to get to what this place wants");
        }

        static IEnumerator Write(PlaytestRunner test, string name)
        {
            if (name.Length == 0)
            {
                yield break;
            }

            var field = Menu.Current.transform.Find("Character/Name").GetComponent<InputField>();
            field.ActivateInputField();
            yield return null;
            yield return null;
            field.text = name;
            field.DeactivateInputField();
            yield return null;
            test.Check(Progress.Player.Name == name, "the name in the save, not " + Progress.Player.Name);
        }

        /// <summary>The photos of Morning Jog and Green Thumb.</summary>
        internal static void EarnTheClothes(PlaytestRunner test)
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
    }
}
