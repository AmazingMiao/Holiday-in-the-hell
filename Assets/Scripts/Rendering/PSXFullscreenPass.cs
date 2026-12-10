using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

// One full screen PSX pass: the camera colour goes through a pass of the material into a new texture,
// which then becomes the camera colour (saves a copy back). Render Graph only, compatibility mode is off.
public class PSXFullscreenPass : ScriptableRenderPass
{
    private class PassData
    {
        public TextureHandle Source;
        public Material Material;
        public int ShaderPass;
    }

    private readonly string _name;
    private readonly Material _material;
    private readonly int _shaderPass;
    private readonly bool _needsDepth;

    public PSXFullscreenPass(string name, Material material, int shaderPass, RenderPassEvent passEvent, bool needsDepth)
    {
        _name = name;
        _material = material;
        _shaderPass = shaderPass;
        _needsDepth = needsDepth;
        renderPassEvent = passEvent;
        profilingSampler = new ProfilingSampler(name);
        requiresIntermediateTexture = true;
        if (needsDepth)
            ConfigureInput(ScriptableRenderPassInput.Depth);
    }

    public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
    {
        UniversalResourceData resourceData = frameData.Get<UniversalResourceData>();
        if (resourceData.isActiveTargetBackBuffer)
            return;

        TextureHandle source = resourceData.activeColorTexture;
        TextureDesc desc = renderGraph.GetTextureDesc(source);
        desc.name = _name;
        desc.clearBuffer = false;
        TextureHandle destination = renderGraph.CreateTexture(desc);

        using (var builder = renderGraph.AddRasterRenderPass<PassData>(_name, out PassData data, profilingSampler))
        {
            data.Source = source;
            data.Material = _material;
            data.ShaderPass = _shaderPass;
            builder.UseTexture(source);
            // Fog reads _CameraDepthTexture; declaring it keeps the depth copy alive for this pass
            if (_needsDepth && resourceData.cameraDepthTexture.IsValid())
                builder.UseTexture(resourceData.cameraDepthTexture);
            builder.SetRenderAttachment(destination, 0);
            builder.SetRenderFunc(static (PassData d, RasterGraphContext context) =>
                Blitter.BlitTexture(context.cmd, d.Source, new Vector4(1f, 1f, 0f, 0f), d.Material, d.ShaderPass));
        }

        resourceData.cameraColor = destination;
    }
}
