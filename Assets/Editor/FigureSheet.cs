using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace DontMess.Editor
{
    /// <summary>
    /// Pictures of everyone in everything they can wear, on foot and in the wheelchair, to see if something goes through something.
    /// "-executeMethod DontMess.Editor.FigureSheet.Run -out folder -sheets clothes,angles,hands,glasses -quit". Needs a graphics device.
    /// </summary>
    public static class FigureSheet
    {
        // Far enough from each other to be alone in their picture.
        const float Apart = 20f;

        static AnimationClip breathing;
        static Camera eyes;
        static int placed;

        static T[] All<T>() where T : Enum => (T[])Enum.GetValues(typeof(T));

        public static void Run()
        {
            string folder = LaunchOptions.Current.Get("out", "Logs/Figures");
            Directory.CreateDirectory(folder);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            breathing = BigFootCharacter.LoadClip("Assets/Animations/BigFoot/breathing.fbx");
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.1f;
            sun.transform.rotation = Quaternion.Euler(40f, 155f, 0f);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.62f, 0.62f, 0.62f);
            eyes = new GameObject("Camera").AddComponent<Camera>();
            eyes.clearFlags = CameraClearFlags.SolidColor;
            eyes.backgroundColor = new Color(0.72f, 0.78f, 0.80f);
            eyes.fieldOfView = 26f;
            eyes.farClipPlane = 10f;
            eyes.nearClipPlane = 0.05f;
            placed = 0;
            string sheets = LaunchOptions.Current.Get("sheets", "clothes,angles");
            string[] people = LaunchOptions.Current.Get("people", "").Split(',', StringSplitOptions.RemoveEmptyEntries);
            foreach (CharacterKind who in All<CharacterKind>())
            {
                if (people.Length > 0 && Array.IndexOf(people, who.ToString()) < 0)
                {
                    continue;
                }

                if (sheets.Contains("clothes"))
                {
                    Clothes(folder, who);
                }

                if (sheets.Contains("angles"))
                {
                    Angles(folder, who);
                }

                if (sheets.Contains("hands"))
                {
                    Hands(folder, who);
                }

                if (sheets.Contains("glasses"))
                {
                    GlassesAndHats(folder, who);
                }
            }
        }

        /// <summary>A row for each way to go and outfit, with every hat.</summary>
        static void Clothes(string folder, CharacterKind who)
        {
            var cells = new List<Texture2D>();
            int color = 0;
            foreach (bool sits in new[] { false, true })
            {
                foreach (Outfit outfit in All<Outfit>())
                {
                    foreach (Hat hat in All<Hat>())
                    {
                        var look = new Look { Character = who, Hat = hat, Outfit = outfit, InWheelchair = sits, Color = (byte)(color++ % ClothesColor.All.Count) };
                        Transform person = InStudio(look, 0.6f * color);
                        cells.Add(Picture(person, hat == Hat.Felt ? 30f : hat == Hat.Straw ? -30f : 0f, sits ? 0.72f : 0.95f, 4.6f, 300, 340));
                    }
                }
            }

            Save(Path.Combine(folder, who + "-clothes.png"), cells, All<Hat>().Length);
        }

        /// <summary>A row for each way to go and outfit: in the studio from four sides, and in the forest standing and crouching.</summary>
        static void Angles(string folder, CharacterKind who)
        {
            var cells = new List<Texture2D>();
            foreach (bool sits in new[] { false, true })
            {
                foreach (Outfit outfit in All<Outfit>())
                {
                    var look = new Look { Character = who, Hat = outfit == Outfit.Gardener ? Hat.Straw : Hat.None, Outfit = outfit, InWheelchair = sits, Color = (byte)((int)who + 1) };
                    Transform person = InStudio(look, 1f);
                    float height = sits ? 0.72f : 0.95f;
                    foreach (float angle in new[] { 40f, -40f, 180f })
                    {
                        cells.Add(Picture(person, angle, height, 4.4f, 320, 340));
                    }

                    foreach (float crouch in new[] { 0f, 1f })
                    {
                        person = InForest(look, crouch);
                        foreach (float angle in new[] { 25f, -75f })
                        {
                            cells.Add(Picture(person, angle, height - 0.1f * crouch, 4.4f, 320, 340));
                        }
                    }
                }
            }

            Save(Path.Combine(folder, who + "-angles.png"), cells, 7);
        }

        /// <summary>The hands from near, bare and with gloves, at some moments of what they do.</summary>
        static void Hands(string folder, CharacterKind who)
        {
            var cells = new List<Texture2D>();
            foreach (bool sits in new[] { false, true })
            {
                foreach (Outfit outfit in new[] { Outfit.Plain, Outfit.Gardener })
                {
                    var look = new Look { Character = who, Outfit = outfit, InWheelchair = sits, Color = 7 };
                    float height = sits ? 0.84f : 1.12f;
                    foreach (float time in new[] { 1f, 3.2f, 6.3f })
                    {
                        Transform person = InStudio(look, time);
                        cells.Add(Picture(person, 0f, height, 1.9f, 380, 340));
                        cells.Add(Picture(person, time == 1f ? 50f : -50f, height, 1.9f, 380, 340));
                    }
                }
            }

            Save(Path.Combine(folder, who + "-hands.png"), cells, 6);
        }

        /// <summary>The head from near: a row for each pair, without a hat from two sides and then with every hat.</summary>
        static void GlassesAndHats(string folder, CharacterKind who)
        {
            var cells = new List<Texture2D>();
            foreach (Glasses glasses in All<Glasses>())
            {
                foreach (Hat hat in All<Hat>())
                {
                    var look = new Look { Character = who, Hat = hat, Glasses = glasses, Color = 7 };
                    Transform person = InForest(look, 0f);
                    cells.Add(Picture(person, hat == Hat.None ? 0f : 28f, 1.5f, 1.7f, 340, 320));
                    if (hat == Hat.None)
                    {
                        cells.Add(Picture(person, -80f, 1.5f, 1.7f, 340, 320));
                    }
                }
            }

            Save(Path.Combine(folder, who + "-glasses.png"), cells, All<Hat>().Length + 1);
        }

        static Transform InStudio(Look look, float time)
        {
            StudioFigure person = LineUpBuilder.BuildPerson(null, 0);
            person.transform.SetPositionAndRotation(Apart * placed++ * Vector3.right, Quaternion.identity);
            person.Prepare();
            person.Show(look, 0, "");
            person.GetComponentInChildren<Canvas>().gameObject.SetActive(false);
            Breathe(person.Figure.transform, time);
            person.Pose(time);
            return person.transform;
        }

        static Transform InForest(Look look, float crouch)
        {
            var person = new GameObject("Person").transform;
            person.position = Apart * placed++ * Vector3.right;
            var figure = ((GameObject)PrefabUtility.InstantiatePrefab(CameraAssets.Load<GameObject>(FigurePrefab.Path), person)).GetComponent<Figure>();
            HeldItems items = CameraAssets.AddItems(figure.transform);
            var bones = new PhotographerBody.Skeleton(figure.transform);
            figure.Wear(look, 0);
            figure.Face.Show(new Expression { Calm = FigureFace.UsualCalm, MouthClosed = 1f });
            Breathe(figure.transform, 1f);
            PhotographerBody.Place(bones, items, crouch, 0f, 0f, 0f, 0f, Array.Empty<PhotoPrint>(), figure.Chair);
            return person;
        }

        static void Breathe(Transform figure, float time)
        {
            breathing.SampleAnimation(figure.gameObject, time % breathing.length);
            figure.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
        }

        /// <param name="angle">From their front towards their left, in degrees.</param>
        static Texture2D Picture(Transform person, float angle, float height, float distance, int width, int tall)
        {
            Vector3 middle = person.position + height * Vector3.up;
            Vector3 way = Quaternion.Euler(-7f, -angle, 0f) * Vector3.forward;
            eyes.transform.SetPositionAndRotation(middle + distance * way, Quaternion.LookRotation(-way));
            RenderTexture target = RenderTexture.GetTemporary(width, tall, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB, 4);
            eyes.targetTexture = target;
            eyes.Render();
            RenderTexture.active = target;
            var picture = new Texture2D(width, tall, TextureFormat.RGB24, false);
            picture.ReadPixels(new Rect(0, 0, width, tall), 0, 0);
            RenderTexture.active = null;
            eyes.targetTexture = null;
            RenderTexture.ReleaseTemporary(target);
            return picture;
        }

        static void Save(string path, List<Texture2D> cells, int columns)
        {
            int width = cells[0].width, tall = cells[0].height, rows = (cells.Count + columns - 1) / columns;
            var sheet = new Texture2D(columns * width, rows * tall, TextureFormat.RGB24, false);
            for (int i = 0; i < cells.Count; i++)
            {
                sheet.SetPixels(i % columns * width, (rows - 1 - i / columns) * tall, width, tall, cells[i].GetPixels());
                Object.DestroyImmediate(cells[i]);
            }

            File.WriteAllBytes(path, sheet.EncodeToPNG());
            Object.DestroyImmediate(sheet);
            Debug.Log("Saved " + path);
        }
    }
}
