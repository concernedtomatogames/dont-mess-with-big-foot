using System;
using System.Collections.Generic;
using UnityEngine;

namespace DontMess
{
    /// <summary>
    /// The body of a photographer, in the forest and in the studio. All the characters and everything they can wear are on the same
    /// bones, and it shows the ones of a <see cref="Look"/>.
    /// </summary>
    public sealed class Figure : MonoBehaviour
    {
        [Serializable]
        struct Body
        {
            public CharacterKind character;
            [Tooltip("Gives their clothes another color.")]
            public Material paint;
            [Tooltip("From the nearest to the farthest level of detail.")]
            public SkinnedMeshRenderer[] levels;
        }

        /// <summary>A hat or an outfit, cut for one character. It has only one of the two.</summary>
        [Serializable]
        struct Garment
        {
            public CharacterKind character;
            public Hat hat;
            public Outfit outfit;
            public GameObject model;
        }

        static readonly int BaseMap = Shader.PropertyToID("_BaseMap");

        [SerializeField] Body[] bodies;
        [SerializeField] Garment[] wardrobe;

        FigureFace face;
        RenderTexture dyed;
        MaterialPropertyBlock block;
        (CharacterKind, int)? painted;
        bool isDressed;

        public Look Look { get; private set; }

        /// <summary>The same for all of its bodies, so whoever comes next continues with the face of the last one.</summary>
        public FigureFace Face
        {
            get
            {
                if (face == null)
                {
                    var levels = new List<SkinnedMeshRenderer>();
                    foreach (Body one in bodies)
                    {
                        levels.AddRange(one.levels);
                    }

                    face = new FigureFace(levels);
                }

                return face;
            }
        }

        /// <param name="slot">Their place in the group, for whoever hasn't chosen a color.</param>
        public void Wear(Look look, int slot)
        {
            if (!isDressed || !look.Equals(Look))
            {
                isDressed = true;
                Look = look;
                foreach (Body one in bodies)
                {
                    foreach (SkinnedMeshRenderer level in one.levels)
                    {
                        level.gameObject.SetActive(one.character == look.Character);
                    }
                }

                foreach (Garment one in wardrobe)
                {
                    one.model.SetActive(one.character == look.Character
                        && (one.hat != Hat.None ? one.hat == look.Hat : one.outfit == look.Outfit));
                }
            }

            Dye(look.Character, look.ColorFor(slot));
        }

        void Dye(CharacterKind character, int color)
        {
            if (painted == (character, color))
            {
                return;
            }

            painted = (character, color);
            dyed = dyed != null ? dyed : ClothesPaint.Empty("Clothes of " + name);
            block ??= new MaterialPropertyBlock();
            block.SetTexture(BaseMap, dyed);
            foreach (Body one in bodies)
            {
                if (one.character == character)
                {
                    ClothesPaint.Paint(one.paint, ClothesColor.All[color].Value, dyed);
                    foreach (SkinnedMeshRenderer level in one.levels)
                    {
                        level.SetPropertyBlock(block);
                    }
                }
            }
        }

        void OnDestroy()
        {
            if (dyed != null)
            {
                dyed.Release();
                Destroy(dyed);
            }
        }
    }
}
