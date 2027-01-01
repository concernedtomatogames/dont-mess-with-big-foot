using UnityEngine;

namespace DontMess
{
    /// <summary>
    /// The group posing in the studio, in front of the red curtain: the player of this computer first, and their friends behind.
    /// Everyone sees what the others change while they change it.
    /// </summary>
    public sealed class LineUp : MonoBehaviour
    {
        [Tooltip("The first one is for the player of this computer.")]
        [SerializeField] StudioFigure[] people;

        /// <summary>What this player tries on now, also if it isn't theirs yet. Null if they aren't choosing.</summary>
        public Look? Preview { get; set; }

        /// <summary>The one of the player at this computer.</summary>
        public StudioFigure Mine => people[0];

        void Update()
        {
            Studio studio = Studio.Current;
            bool knowsMe = studio != null && studio.TryGetMe(out _);
            int friends = 0;
            for (int i = 0; knowsMe && i < studio.Count; i++)
            {
                Studio.Member member = studio[i];
                string name = GameText.NameOf(member.Name, member.Slot);
                if (member.Client == studio.NetworkManager.LocalClientId)
                {
                    people[0].Show(Preview ?? member.Look, member.Slot, name);
                }
                else if (friends < people.Length - 1)
                {
                    people[++friends].Show(member.Look, member.Slot, name);
                }
            }

            people[0].gameObject.SetActive(knowsMe);
            for (int i = 1; i < people.Length; i++)
            {
                people[i].gameObject.SetActive(i <= friends);
            }
        }
    }
}
