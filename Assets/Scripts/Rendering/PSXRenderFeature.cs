using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// PS1 style rendering, added to PC_Renderer and Mobile_Renderer:
//   1. Vertex snapping and affine texture mapping: written per camera as _PSXVertexSnap / _PSXAffine,
//      applied in the vertex and fragment functions of PSX/Unlit
//   2. Four full screen passes from PSXPost.shader: fog, pixelation, colour depth with dithering, CRT
// Every parameter comes from the volume stack; project defaults live in Assets/Settings/DefaultVolumeProfile.
public class PSXRenderFeature : ScriptableRendererFeature
{
    // Referenced directly instead of Shader.Find so builds include it
    [SerializeField] private Shader _postShader;
    // Fog draws before transparents: glass, particles and flames write no depth and would get the fog of what is behind them
    [SerializeField] private RenderPassEvent _fogEvent = RenderPassEvent.BeforeRenderingTransparents;
    // Off in the Scene view by default: jittering vertices make placing objects harder
    [SerializeField] private bool _vertexSnapInSceneView;
    [SerializeField] private bool _pixelationInSceneView;
    [SerializeField] private LayerMask _uiLayers = 1 << 5;

    private static readonly int VertexSnapId = Shader.PropertyToID("_PSXVertexSnap");
    private static readonly int AffineId = Shader.PropertyToID("_PSXAffine");
    private static readonly int TargetSizeId = Shader.PropertyToID("_PSXTargetSize");
    private static readonly int FogColorId = Shader.PropertyToID("_PSXFogColor");
    private static readonly int FogParamsId = Shader.PropertyToID("_PSXFogParams");
    private static readonly int FogNoiseScaleId = Shader.PropertyToID("_PSXFogNoiseScale");
    private static readonly int ColorParamsId = Shader.PropertyToID("_PSXColorParams");
    private static readonly int BreathParamsId = Shader.PropertyToID("_PSXBreathParams");
    private static readonly int UIBreathId = Shader.PropertyToID("_PSXUIBreath");
    private static readonly int CrtParams0Id = Shader.PropertyToID("_PSXCrtParams0");
    private static readonly int CrtParams1Id = Shader.PropertyToID("_PSXCrtParams1");
    private static readonly int PixelCellId = Shader.PropertyToID("_PSXPixelCell");
    private static readonly int UIBlockId = Shader.PropertyToID("_PSXUIBlock");

    // Matches the pass order in PSXPost.shader
    private const int FogShaderPass = 0;
    private const int ColorShaderPass = 1;
    private const int CrtShaderPass = 2;
    private const int PixelationShaderPass = 3;
    private const int UIBlocksShaderPass = 4;
    private const int UIShaderPass = 5;

    private Material _material;
    private PSXFullscreenPass _fogPass;
    private PSXFullscreenPass _colorPass;
    private PSXFullscreenPass _crtPass;
    private PSXFullscreenPass _pixelationPass;
    private PSXUIPass _uiPass;

    public override void Create()
    {
        CoreUtils.Destroy(_material);
        _material = null;
        if (_postShader == null)
            return;
        _material = CoreUtils.CreateEngineMaterial(_postShader);
        _fogPass = new PSXFullscreenPass("PSX Fog", _material, FogShaderPass, _fogEvent, true);
        // Pixelation, colour and CRT run after all post processing, in this enqueue order
        _pixelationPass = new PSXFullscreenPass("PSX Pixelation", _material, PixelationShaderPass, RenderPassEvent.AfterRenderingPostProcessing, false);
        _colorPass = new PSXFullscreenPass("PSX Color", _material, ColorShaderPass, RenderPassEvent.AfterRenderingPostProcessing, false);
        _crtPass = new PSXFullscreenPass("PSX CRT", _material, CrtShaderPass, RenderPassEvent.AfterRenderingPostProcessing, false);
        _uiPass = new PSXUIPass(_material, UIBlocksShaderPass, UIShaderPass);
    }

    public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
    {
        CameraData cameraData = renderingData.cameraData;
        CameraType cameraType = cameraData.cameraType;
        RenderTextureDescriptor target = cameraData.cameraTargetDescriptor;
        VolumeStack stack = VolumeManager.instance.stack;

        // Game and Scene view only; material previews and reflection probes stay clean
        bool postAllowed = _material != null && cameraData.postProcessEnabled
            && (cameraType == CameraType.Game || cameraType == CameraType.SceneView);

        // With pixelation on, every per pixel effect uses the block resolution so they stay aligned
        PSXPixelation pixelation = stack.GetComponent<PSXPixelation>();
        bool pixelate = postAllowed && pixelation != null && pixelation.IsActive()
            && (cameraType == CameraType.Game || _pixelationInSceneView);
        Vector2 pixelSize = pixelate ? GetPixelatedSize(pixelation, target) : new Vector2(target.width, target.height);

        bool snapAllowed = cameraType == CameraType.Game || (cameraType == CameraType.SceneView && _vertexSnapInSceneView);
        SetVertexGlobals(snapAllowed ? stack.GetComponent<PSXVertex>() : null, pixelSize);

        PSXColor color = stack.GetComponent<PSXColor>();
        bool colorOn = postAllowed && color != null && color.IsActive();
        Vector4 uiBreath = Vector4.zero;
        float clock = Application.isPlaying ? Time.unscaledTime : Time.realtimeSinceStartup;
        if (colorOn)
        {
            float level = 1f / Mathf.Max(color.colorLevels.value - 1, 1);
            uiBreath = new Vector4(color.uiBreathStrength.value * level, color.uiBreathSpeed.value, color.uiBreathScale.value * target.height / pixelSize.y, clock);
        }
        Shader.SetGlobalVector(UIBreathId, uiBreath);

        if (_material != null && (cameraType == CameraType.Game || cameraType == CameraType.SceneView)
            && (cameraData.camera.cullingMask & _uiLayers.value) != 0)
        {
            int uiCell = pixelate ? GetUICell(pixelation, target, pixelSize) : 1;
            _material.SetVector(UIBlockId, new Vector4(uiCell, 1f / uiCell, target.width, target.height));
            _uiPass.Setup(_uiLayers, uiCell);
            renderer.EnqueuePass(_uiPass);
        }

        if (!postAllowed)
            return;

        _material.SetVector(TargetSizeId, new Vector4(pixelSize.x, pixelSize.y, 1f / pixelSize.x, 1f / pixelSize.y));

        PSXFog fog = stack.GetComponent<PSXFog>();
        if (fog != null && fog.IsActive())
        {
            // The fog colour is not a shader property, so SetVector does no colour space conversion
            Color fogColor = QualitySettings.activeColorSpace == ColorSpace.Linear ? fog.color.value.linear : fog.color.value;
            _material.SetVector(FogColorId, fogColor);
            _material.SetVector(FogParamsId, new Vector4(fog.startDistance.value, fog.density.value, fog.maxOpacity.value, fog.noiseStrength.value));
            _material.SetFloat(FogNoiseScaleId, fog.noiseScale.value);
            renderer.EnqueuePass(_fogPass);
        }

        if (pixelate)
        {
            _material.SetVector(PixelCellId, new Vector4(target.width / pixelSize.x, target.height / pixelSize.y, target.width, target.height));
            renderer.EnqueuePass(_pixelationPass);
        }

        if (colorOn)
        {
            _material.SetVector(ColorParamsId, new Vector4(color.colorLevels.value, color.ditherStrength.value, color.ditherScale.value, 0f));
            _material.SetVector(BreathParamsId, new Vector4(color.breathStrength.value, color.breathSpeed.value, color.breathScale.value, clock));
            renderer.EnqueuePass(_colorPass);
        }

        PSXCrt crt = stack.GetComponent<PSXCrt>();
        if (crt != null && crt.IsActive())
        {
            _material.SetVector(CrtParams0Id, new Vector4(crt.scanlineStrength.value, crt.scanlineCount.value, crt.scanlineSpeed.value, crt.noise.value));
            _material.SetVector(CrtParams1Id, new Vector4(crt.curvature.value, crt.vignette.value, crt.chromaticAberration.value, crt.apertureGrille.value));
            renderer.EnqueuePass(_crtPass);
        }
    }

    // Block resolution, never higher than the render height: blocks can only merge pixels
    private static Vector2 GetPixelatedSize(PSXPixelation pixelation, RenderTextureDescriptor target)
    {
        float rows = Mathf.Min(pixelation.verticalResolution.value, target.height);
        float cell = target.height / rows;
        if (pixelation.integerScale.value)
            cell = Mathf.Max(1f, Mathf.Round(cell));
        return new Vector2(target.width / cell, target.height / cell);
    }

    private static int GetUICell(PSXPixelation pixelation, RenderTextureDescriptor target, Vector2 pixelSize)
    {
        int cell = Mathf.RoundToInt(target.height / pixelSize.y);
        return Mathf.Max(cell, Mathf.RoundToInt(target.height / (float)pixelation.uiVerticalResolution.value));
    }

    // Written for every camera, zero when off: globals keep the previous camera's values otherwise
    private static void SetVertexGlobals(PSXVertex vertex, Vector2 pixelSize)
    {
        Vector4 snap = Vector4.zero;
        Vector4 affine = Vector4.zero;
        if (vertex != null && vertex.IsActive())
        {
            float cell = vertex.snapPixels.value;
            snap = new Vector4(pixelSize.x / cell * 0.5f, pixelSize.y / cell * 0.5f, 1f, 0f);
            affine = new Vector4(vertex.affineMapping.value, 0f, 0f, 0f);
        }
        Shader.SetGlobalVector(VertexSnapId, snap);
        Shader.SetGlobalVector(AffineId, affine);
    }

    protected override void Dispose(bool disposing)
    {
        Shader.SetGlobalVector(VertexSnapId, Vector4.zero);
        Shader.SetGlobalVector(AffineId, Vector4.zero);
        Shader.SetGlobalVector(UIBreathId, Vector4.zero);
        CoreUtils.Destroy(_material);
        _material = null;
    }
}
