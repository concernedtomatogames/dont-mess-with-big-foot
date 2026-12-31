using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace DontMess
{
    /// <summary>
    /// Copies the square of the photo from the frame that the camera is drawing now. It happens after the colors are final
    /// and before the interface is drawn, so the scene isn't drawn twice and no lines end up in the photo.
    /// </summary>
    public sealed class PhotoCapture : ScriptableRenderPass
    {
        /// <summary>The side of the photo in pixels.</summary>
        public const int Size = 512;

        static readonly int Blur = Shader.PropertyToID("_Blur");
        static readonly int Sun = Shader.PropertyToID("_Sun");

        readonly Material material;
        Camera camera;
        RTHandle target;

        PhotoCapture(Material material)
        {
            this.material = material;
            renderPassEvent = RenderPassEvent.AfterRenderingPostProcessing;
            // The screen itself can't be read. This makes the camera draw this one frame to a texture first.
            requiresIntermediateTexture = true;
        }

        /// <summary>Call it before the camera draws this frame. The image is ready when the frame ends.</summary>
        /// <param name="blur">How far the photo is smeared, as a share of its side.</param>
        /// <param name="sun">Where the sun is in the photo, if it is in it.</param>
        public static RenderTexture Take(Camera camera, Material material, Vector2 blur, Vector2? sun)
        {
            var image = new RenderTexture(Size, Size, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = "Photo" };
            image.Create();
            material.SetVector(Blur, blur);
            material.SetVector(Sun, Viewfinder.ForShader(sun));
            var pass = new PhotoCapture(material) { camera = camera, target = RTHandles.Alloc(image) };
            RenderPipelineManager.beginCameraRendering += pass.OnCamera;
            RenderPipelineManager.endContextRendering += pass.OnEnd;
            return image;
        }

        void OnCamera(ScriptableRenderContext context, Camera drawing)
        {
            if (drawing == camera)
            {
                camera.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(this);
            }
        }

        void OnEnd(ScriptableRenderContext context, System.Collections.Generic.List<Camera> cameras)
        {
            if (cameras.Contains(camera))
            {
                RenderPipelineManager.beginCameraRendering -= OnCamera;
                RenderPipelineManager.endContextRendering -= OnEnd;
                // Only the handle. The image belongs to the photo.
                target.Release();
            }
        }

        sealed class PassData
        {
            public TextureHandle Source;
            public Material Material;
            public Vector4 Part;
        }

        public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
        {
            var resources = frame.Get<UniversalResourceData>();
            if (resources.isActiveTargetBackBuffer)
            {
                Debug.LogError("The photo can't be copied straight from the screen");
                return;
            }

            using IRasterRenderGraphBuilder builder = graph.AddRasterRenderPass("Photo", out PassData data);
            data.Source = resources.activeColorTexture;
            data.Material = material;
            data.Part = PhotoFrame.ScaleAndOffset(camera.aspect);
            builder.UseTexture(data.Source);
            builder.SetRenderAttachment(graph.ImportTexture(target), 0);
            builder.AllowPassCulling(false);
            builder.SetRenderFunc(static (PassData own, RasterGraphContext context) =>
                Blitter.BlitTexture(context.cmd, own.Source, own.Part, own.Material, 0));
        }
    }
}
