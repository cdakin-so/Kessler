using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;

namespace Kessler.RenderFeatures
{
    /// <summary>
    /// URP renderer feature that runs the Kessler/FisheyeLens full-screen pass:
    /// warps the scene into a hemispherical lens with a circular bezel.
    /// Add it to the UniversalRendererData used by the Main Camera, then tune
    /// warp/lensRadius in the inspector.
    /// </summary>
    public class FisheyeLensFeature : ScriptableRendererFeature
    {
        [Tooltip("0 = flat, 1 = full hemispherical warp.")]
        [SerializeField, Range(0f, 1f)] float warp = 0.55f;

        [Tooltip("0 = off, 1 = max debug bulge.")]
        [SerializeField, Range(0f, 1f)] float diagnostic = 0f;

        [Tooltip("Lens radius as a fraction of screen height.")]
        [SerializeField, Range(0.1f, 0.6f)] float lensRadius = 0.47f;

        [Tooltip("Bend intensity: higher = more curvature concentrated near rim (1 = baseline, 2+ = stronger).")]
        [SerializeField, Range(0.5f, 4f)] float curvature = 1.5f;

        [Tooltip("Diagnostic: output solid red instead of the warp to verify the pass reaches the display.")]
        [SerializeField] bool diagnosticSolidRed = true;

        [Tooltip("Lens shader. Assign Kessler/FisheyeLens once; a direct reference is always packed into builds (Shader.Find alone gets stripped).")]
        [SerializeField] Shader lensShader;

        // (No longer force-setting the red diagnostic on asset load; you can still
        // toggle it from the Renderer2D inspector to verify pass output if needed.)

        FisheyeLensPass fisheyePass;
        Material material;

        public override void Create()
        {
            fisheyePass = new FisheyeLensPass
            {
                // Standard event used for the 2D mapping fallback...
                renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing
            };
            // CRITICAL for the 2D Renderer: ScriptableRenderPass2D overrides injection
            // with RenderPassEvent2D, which runs *between* the 2D renderer's own passes
            // (sprites, lights, ...). AfterRenderingPostProcessing means: run after every
            // sprite/light pass but before the final blit to the backbuffer. The old
            // BeforeRenderingPostProcessing mapping ran BEFORE sprites drew - warping an
            // almost-empty buffer - and then corrupted the color handoff (black screen).
            fisheyePass.renderPassEvent2D = RenderPassEvent2D.AfterRenderingPostProcessing;
            fisheyePass.ConfigureInput(ScriptableRenderPassInput.Color);
            fisheyePass.requiresIntermediateTexture = true;
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            var cam = renderingData.cameraData.camera;
            if (!cam.orthographic) return; // game camera only; overlay/UI cams skip

            if (material == null)
            {
                // Prefer the serialized reference: direct references are never
                // stripped from builds. Shader.Find only works where the shader
                // happens to be loaded (editor, or once another material uses it).
                var shader = lensShader != null
                    ? lensShader
                    : Shader.Find("Kessler/FisheyeLens");
                if (shader == null)
                {
                    Debug.LogError("FisheyeLens shader not assigned (and Shader.Find failed) - feature disabled. Assign 'Kessler/FisheyeLens' in the Renderer2D inspector.");
                    return;
                }
                material = new Material(shader) { name = "Kessler FisheyeLens (runtime)" };
            }

            material.SetFloat(Shader.PropertyToID("_Warp"), Mathf.Lerp(warp, 1f, diagnostic));
            material.SetFloat(Shader.PropertyToID("_LensRadius"), Mathf.Lerp(lensRadius, 0.1f, diagnostic));
            material.SetFloat(Shader.PropertyToID("_Curvature"), curvature);
            material.SetFloat(Shader.PropertyToID("_DiagnosticSolidRed"), diagnosticSolidRed ? 1f : 0f);

            fisheyePass.Setup(material, renderingData.cameraData.camera);
            renderer.EnqueuePass(fisheyePass);
        }

        protected override void Dispose(bool disposingExplicitly)
        {
            if (material != null)
            {
                Object.DestroyImmediate(material);
                material = null;
            }
        }


        class FisheyeLensPass : ScriptableRenderPass2D
        {
            Material mat;
            Camera cam;

            public void Setup(Material m, Camera camera)
            {
                mat = m;
                cam = camera;
            }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                if (mat == null) return;

                var resourceData = frameData.Get<UniversalResourceData>();
                var source = resourceData.activeColorTexture;

                // (Fisheye probe logging removed once warp was verified working.)

                // Never blit a texture onto itself (feedback = no-op).
                // Official URP pattern (BlitAndSwapColorRendererFeature): render into a
                // fresh texture, then hand it to downstream passes as the new active color.
                var desc = renderGraph.GetTextureDesc(source);
                desc.name = "Kessler FisheyeLens Output";
                desc.clearBuffer = false;
                var destination = renderGraph.CreateTexture(desc);

                // Shader pass index must be >= 0; -1 silently draws nothing.
                var para = new RenderGraphUtils.BlitMaterialParameters(
                    source, destination, mat, 0);
                para.sourceTexturePropertyID = Shader.PropertyToID("_MainTex");
                renderGraph.AddBlitPass(para, "Kessler FisheyeLens");
                // Hand the warped image to post-processing/final blit instead of the
                // unwarped original.
                resourceData.cameraColor = destination;
            }
        }
    }
}