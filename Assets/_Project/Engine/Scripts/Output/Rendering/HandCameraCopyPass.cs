using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

namespace ArHunt
{
    /// <summary>
    /// Keeps a half-size copy of what the camera target holds right after the AR background has been drawn and
    /// before any virtual object is: the live camera picture, as the global texture _HandCameraColor. The hand's
    /// depth pass reads it to decide the hand's edge pixel by pixel (HandForegroundDepth.shader).
    /// Its event is one after the AR background's (both are recorded before the opaque objects), so it needs no
    /// entry in the renderer asset: the hand's view enqueues it for its own camera while it is wanted. It makes
    /// the camera render through an intermediate texture (a camera target cannot be read back otherwise).
    /// </summary>
    public sealed class HandCameraCopyPass : ScriptableRenderPass
    {
        public static readonly int TextureId = Shader.PropertyToID("_HandCameraColor");

        public HandCameraCopyPass()
        {
            renderPassEvent = RenderPassEvent.BeforeRenderingOpaques + 1;
            requiresIntermediateTexture = true;
        }

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            var resources = frameData.Get<UniversalResourceData>();
            if (resources.isActiveTargetBackBuffer)
                return;
            var source = resources.activeColorTexture;
            if (!source.IsValid())
                return;
            var description = renderGraph.GetTextureDesc(source);
            description.name = "_HandCameraColor";
            description.width = Mathf.Max(1, description.width / 2);
            description.height = Mathf.Max(1, description.height / 2);
            description.depthBufferBits = DepthBits.None;
            description.msaaSamples = MSAASamples.None;
            description.clearBuffer = false;
            var copy = renderGraph.CreateTexture(description);
            using var builder = renderGraph.AddBlitPass(
                source,
                copy,
                Vector2.one,
                Vector2.zero,
                passName: "Hand camera copy",
                returnBuilder: true
            );
            // Nothing in the graph reads the copy by handle (the opaque pass reads it as a global): keep the pass.
            builder.AllowPassCulling(false);
            builder.SetGlobalTextureAfterPass(copy, TextureId);
        }
    }
}
