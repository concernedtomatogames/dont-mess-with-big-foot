using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace DontMess.Editor
{
    /// <summary>
    /// Pictures of every clip on Bigfoot's body, from the front and the side, and numbers about his feet, thumbs and hand.
    /// "-executeMethod DontMess.Editor.ClipSheet.Run -out folder [-clips path;path]". Needs a graphics device.
    /// </summary>
    public static class ClipSheet
    {
        static int Columns = 8;
        static int Cell = 240;
        static float[] times;

        public static void Fitted(string names)
        {
            (Columns, Cell, times) = (8, 240, null);
            Draw("Logs/Clips", names.Split(',').Select(name => BigFootClips.Folder + name + ".anim").ToArray());
        }

        /// <summary>"Name@0.1;0.5,Other@0;1": four big pictures of each.</summary>
        public static void Close(string what)
        {
            foreach (string one in what.Split(','))
            {
                string[] parts = one.Split('@');
                times = parts[1].Split(';').Select(t => float.Parse(t, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
                (Columns, Cell) = (times.Length, 1920 / times.Length);
                Draw("Logs/Clips", new[] { BigFootClips.Folder + parts[0] + ".anim" });
            }
        }

        static void Draw(string folder, string[] paths)
        {
            Directory.CreateDirectory(folder);

            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(45f, 150f, 0f);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.65f, 0.65f, 0.65f);
            var camera = new GameObject("Camera").AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 2.2f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.55f, 0.75f, 0.8f);

            var report = new StringBuilder();
            Bones(report);
            foreach (string path in paths)
            {
                AnimationClip clip = path.EndsWith(".anim")
                    ? AssetDatabase.LoadAssetAtPath<AnimationClip>(path) : BigFootCharacter.LoadClip(path.Replace('\\', '/'));
                Sheet(clip, Path.GetFileNameWithoutExtension(path), camera, folder, report);
            }

            File.WriteAllText(Path.Combine(folder, "clips.txt"), report.ToString());
        }

        static void Bones(StringBuilder report)
        {
            var figure = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(BigFootCharacter.PrefabPath));
            var animator = figure.GetComponent<Animator>();
            report.AppendLine("human scale " + animator.humanScale);
            for (HumanBodyBones bone = 0; bone < HumanBodyBones.LastBone; bone++)
            {
                Transform one = animator.GetBoneTransform(bone);
                if (one != null)
                {
                    report.AppendLine($"  {bone} {one.position:0.000} euler {one.eulerAngles:0}");
                }
            }

            var skin = (SkinnedMeshRenderer)figure.GetComponent<LODGroup>().GetLODs()[0].renderers[0];
            var mesh = new Mesh();
            skin.BakeMesh(mesh, true);
            Vector3[] points = mesh.vertices.Select(skin.transform.localToWorldMatrix.MultiplyPoint3x4).ToArray();
            Vector3[] foot = points.Where(p => p.x > 0.05f && p.y < 0.05f).ToArray();
            report.AppendLine($"  sole from z {foot.Min(p => p.z):0.00} to {foot.Max(p => p.z):0.00}, x {foot.Min(p => p.x):0.00} to {foot.Max(p => p.x):0.00}, y {foot.Min(p => p.y):0.000}");
            for (float y = 0.9f; y < 2.2f; y += 0.1f)
            {
                Vector3[] belly = points.Where(p => Mathf.Abs(p.y - y) < 0.05f && Mathf.Abs(p.x) < 0.75f).ToArray();
                report.AppendLine($"  belly at {y:0.0}: x {belly.Max(p => p.x):0.00}, z {belly.Min(p => p.z):0.00} to {belly.Max(p => p.z):0.00}");
            }

            Object.DestroyImmediate(figure);
        }

        static void Sheet(AnimationClip clip, string name, Camera camera, string folder, StringBuilder report)
        {
            var figure = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(BigFootCharacter.PrefabPath));
            var animator = figure.GetComponent<Animator>();
            var skin = (SkinnedMeshRenderer)figure.GetComponent<LODGroup>().GetLODs()[0].renderers[0];
            Object.DestroyImmediate(figure.GetComponent<LODGroup>());
            foreach (SkinnedMeshRenderer other in figure.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                other.enabled = false;
            }

            // Unity only moves a skin once per frame, and here everything happens in the same one.
            var statue = new GameObject("Statue", typeof(MeshFilter), typeof(MeshRenderer));
            statue.GetComponent<MeshRenderer>().sharedMaterial = skin.sharedMaterial;

            var target = new RenderTexture(Cell, Cell, 24);
            var sheet = new Texture2D(Cell * Columns, Cell * 2, TextureFormat.RGB24, false);
            var lines = new List<string>();
            for (int i = 0; i < Columns; i++)
            {
                float time = times != null ? times[i] : clip.length * i / Columns;
                Pose(figure, clip, time);
                var baked = new Mesh();
                skin.BakeMesh(baked, true);
                statue.GetComponent<MeshFilter>().sharedMesh = baked;
                statue.transform.SetPositionAndRotation(skin.transform.position, skin.transform.rotation);
                Vector3[] points = baked.vertices.Select(skin.transform.localToWorldMatrix.MultiplyPoint3x4).ToArray();
                Vector3 hand = animator.GetBoneTransform(HumanBodyBones.RightHand).position;
                Vector3 left = animator.GetBoneTransform(HumanBodyBones.LeftHand).position;
                lines.Add($"  {time:0.00}s low {points.Min(p => p.y):0.000} hips {animator.GetBoneTransform(HumanBodyBones.Hips).position:0.00} "
                    + $"footL {animator.GetBoneTransform(HumanBodyBones.LeftFoot).position:0.00} footR {animator.GetBoneTransform(HumanBodyBones.RightFoot).position:0.00} "
                    + $"handR {hand:0.00} handL {left:0.00}");
                for (int row = 0; row < 2; row++)
                {
                    camera.transform.SetPositionAndRotation(
                        new Vector3(0f, 1.7f, animator.GetBoneTransform(HumanBodyBones.Hips).position.z) + (row == 0 ? new Vector3(0f, 0f, 8f) : new Vector3(8f, 0f, 0f)),
                        row == 0 ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.Euler(0f, -90f, 0f));
                    camera.targetTexture = target;
                    camera.Render();
                    RenderTexture.active = target;
                    sheet.ReadPixels(new Rect(0, 0, Cell, Cell), i * Cell, (1 - row) * Cell);
                }
            }

            sheet.Apply();
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), sheet.EncodeToPNG());
            report.AppendLine($"{name}: \"{clip.name}\" {clip.length:0.00} s, average speed {clip.averageSpeed:0.00}, human {clip.isHumanMotion}, loop {clip.isLooping}");
            lines.ForEach(line => report.AppendLine(line));
            RenderTexture.active = null;
            camera.targetTexture = null;
            Object.DestroyImmediate(figure);
            Object.DestroyImmediate(statue);
        }

        /// <summary>Without the movement of the root, like in the game.</summary>
        static void Pose(GameObject figure, AnimationClip clip, float time)
        {
            clip.SampleAnimation(figure, time);
            figure.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        }
    }
}
