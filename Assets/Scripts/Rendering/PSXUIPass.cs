using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

public class PSXUIPass : ScriptableRenderPass
{
    private class DrawData
    {
        public RendererListHandle List;
    }

    private class BlitData
    {
        public TextureHandle Source;
        public TextureHandle Blocks;
        public Material Material;
        public int ShaderPass;
    }

    private static readonly int UITextureId = Shader.PropertyToID("_PSXUITex");
    private static readonly List<ShaderTagId> Tags = new List<ShaderTagId>
    {
        new ShaderTagId("SRPDefaultUnlit"),
        new ShaderTagId("UniversalForward"),
        new ShaderTagId("UniversalForwardOnly")
    };

    private readonly Material _material;
    private readonly int _blocksPass;
    private readonly int _compositePass;
    private LayerMask _layers;
    private int _cell = 1;

    public PSXUIPass(Material material, int blocksPass, int compositePass)
    {
        _material = material;
        _blocksPass = blocksPass;
        _compositePass = compositePass;
        renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing;
        profilingSampler = new ProfilingSampler("PSX UI");
        requiresIntermediateTexture = true;
    }

    public void Setup(LayerMask layers, int cell)
    {
        _layers = layers;
        _cell = Mathf.Max(1, cell);
    }

    public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
    {
        UniversalResourceData resourceData = frameData.Get<UniversalResourceData>();
        if (resourceData.isActiveTargetBackBuffer)
            return;

        UniversalRenderingData renderingData = frameData.Get<UniversalRenderingData>();
        UniversalCameraData cameraData = frameData.Get<UniversalCameraData>();
        UniversalLightData lightData = frameData.Get<UniversalLightData>();

        TextureHandle source = resourceData.activeColorTexture;
        TextureDesc colorDesc = renderGraph.GetTextureDesc(source);

        TextureDesc uiDesc = colorDesc;
        uiDesc.name = "PSX UI";
        uiDesc.format = GraphicsFormat.R8G8B8A8_SRGB;
        uiDesc.msaaSamples = MSAASamples.None;
        uiDesc.filterMode = FilterMode.Point;
        uiDesc.clearBuffer = true;
        uiDesc.clearColor = Color.clear;
        TextureHandle ui = renderGraph.CreateTexture(uiDesc);

        DrawingSettings drawing = RenderingUtils.CreateDrawingSettings(Tags, renderingData, cameraData, lightData, SortingCriteria.CommonTransparent);
        FilteringSettings filtering = new FilteringSettings(RenderQueueRange.all, _layers);
        RendererListHandle list = renderGraph.CreateRendererList(new RendererListParams(renderingData.cullResults, drawing, filtering));

        using (var builder = renderGraph.AddRasterRenderPass<DrawData>("PSX UI Draw", out DrawData data, profilingSampler))
        {
            data.List = list;
            builder.UseRendererList(list);
            builder.SetRenderAttachment(ui, 0, AccessFlags.Write);
            builder.AllowGlobalStateModification(true);
            builder.SetRenderFunc(static (DrawData d, RasterGraphContext context) => context.cmd.DrawRendererList(d.List));
        }

        TextureHandle blocks = ui;
        if (_cell > 1)
        {
            TextureDesc blockDesc = uiDesc;
            blockDesc.name = "PSX UI Blocks";
            blockDesc.sizeMode = TextureSizeMode.Explicit;
            blockDesc.width = Mathf.CeilToInt(uiDesc.width / (float)_cell);
            blockDesc.height = Mathf.CeilToInt(uiDesc.height / (float)_cell);
            blockDesc.clearBuffer = false;
            blocks = renderGraph.CreateTexture(blockDesc);

            using (var builder = renderGraph.AddRasterRenderPass<BlitData>("PSX UI Blocks", out BlitData data, profilingSampler))
            {
                data.Source = ui;
                data.Material = _material;
                data.ShaderPass = _blocksPass;
                builder.UseTexture(ui);
                builder.SetRenderAttachment(blocks, 0);
                builder.SetRenderFunc(static (BlitData d, RasterGraphContext context) =>
                    Blitter.BlitTexture(context.cmd, d.Source, new Vector4(1f, 1f, 0f, 0f), d.Material, d.ShaderPass));
            }
        }

        TextureDesc outDesc = colorDesc;
        outDesc.name = "PSX UI Composite";
        outDesc.clearBuffer = false;
        TextureHandle destination = renderGraph.CreateTexture(outDesc);

        using (var builder = renderGraph.AddRasterRenderPass<BlitData>("PSX UI Composite", out BlitData data, profilingSampler))
        {
            data.Source = source;
            data.Blocks = blocks;
            data.Material = _material;
            data.ShaderPass = _compositePass;
            builder.UseTexture(source);
            builder.UseTexture(blocks);
            builder.SetRenderAttachment(destination, 0);
            builder.SetRenderFunc(static (BlitData d, RasterGraphContext context) =>
            {
                d.Material.SetTexture(UITextureId, d.Blocks);
                Blitter.BlitTexture(context.cmd, d.Source, new Vector4(1f, 1f, 0f, 0f), d.Material, d.ShaderPass);
            });
        }

        resourceData.cameraColor = destination;
    }
}
