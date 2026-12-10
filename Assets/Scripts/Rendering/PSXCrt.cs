using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// CRT television filter: scanlines, grain, curvature, vignette, RGB shift and aperture grille.
// Heavy for the whole game; meant for menus, death screens or cutscenes through a local or temporary volume.
[Serializable, VolumeComponentMenu("PSX/CRT")]
[SupportedOnRenderPipeline(typeof(UniversalRenderPipelineAsset))]
public sealed class PSXCrt : VolumeComponent
{
    public BoolParameter enable = new BoolParameter(false);

    [Tooltip("How much the scanlines darken the dark rows")]
    public ClampedFloatParameter scanlineStrength = new ClampedFloatParameter(0.3f, 0f, 1f);

    [Tooltip("Scanlines over the whole screen. 0 = one per two render rows")]
    public MinFloatParameter scanlineCount = new MinFloatParameter(0f, 0f);

    [Tooltip("Scanline scroll speed in rows per second, negative scrolls up. 0 = still")]
    public FloatParameter scanlineSpeed = new FloatParameter(0f);

    [Tooltip("Grain that changes every frame")]
    public ClampedFloatParameter noise = new ClampedFloatParameter(0.06f, 0f, 1f);

    [Tooltip("Barrel curvature. Corners bent out of the screen turn black")]
    public ClampedFloatParameter curvature = new ClampedFloatParameter(0.12f, 0f, 1f);

    [Tooltip("Vignette. 1 = black corners")]
    public ClampedFloatParameter vignette = new ClampedFloatParameter(0.35f, 0f, 1f);

    [Tooltip("RGB shift: red moves right and blue moves left by this many render pixels")]
    public ClampedFloatParameter chromaticAberration = new ClampedFloatParameter(1f, 0f, 8f);

    [Tooltip("Strength of the RGB aperture grille stripes")]
    public ClampedFloatParameter apertureGrille = new ClampedFloatParameter(0.2f, 0f, 1f);

    public bool IsActive() => enable.value;
}
