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
            [Tooltip("From the nearest to the farthest level of detail. The last part of each mesh is the hands.")]
            public SkinnedMeshRenderer[] levels;
        }

        /// <summary>A hat, glasses or an outfit, made for one character. It is only one of the three.</summary>
        [Serializable]
        struct Garment
        {
            public CharacterKind character;
            public Hat hat;
            public Glasses glasses;
            public Outfit outfit;
            public GameObject model;
            [Tooltip("Nothing of the hands can be seen under it, so they aren't drawn: bent fingers would come out of a glove.")]
            public bool hidesHands;

            public readonly bool IsPartOf(Look look) => character == look.Character && (hat != Hat.None ? hat == look.Hat
                : glasses != Glasses.None ? glasses == look.Glasses : outfit == look.Outfit);
        }

        static readonly int BaseMap = Shader.PropertyToID("_BaseMap");

        [SerializeField] Body[] bodies;
        [SerializeField] Garment[] wardrobe;
        [SerializeField] Wheelchair chair;

        FigureFace face;
        RenderTexture dyed;
        MaterialPropertyBlock block;
        (CharacterKind, int)? painted;
        bool isDressed;

        public Look Look { get; private set; }

        /// <summary>The one they sit on, or null if they go on foot. Something else has to sit them down.</summary>
        public Wheelchair Chair => Look.InWheelchair ? chair : null;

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
                chair.gameObject.SetActive(look.InWheelchair);
                Face.PressHair(look.Hat != Hat.None);
                bool hidesHands = false;
                foreach (Garment one in wardrobe)
                {
                    bool isWorn = one.IsPartOf(look);
                    one.model.SetActive(isWorn);
                    hidesHands |= isWorn && one.hidesHands;
                }

                foreach (Body one in bodies)
                {
                    bool isThem = one.character == look.Character;
                    foreach (SkinnedMeshRenderer level in one.levels)
                    {
                        level.gameObject.SetActive(isThem);
                        if (isThem)
                        {
                            // A part without a material isn't drawn.
                            Material skin = level.sharedMaterial;
                            level.sharedMaterials = hidesHands ? new[] { skin } : new[] { skin, skin };
                        }
                    }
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
