using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// PS1 vertex jitter and affine texture warping, read per camera by PSXRenderFeature.
// Only shaders that use PSXCommon.hlsl react to it: PSX/Unlit.
[Serializable, VolumeComponentMenu("PSX/Vertex")]
[SupportedOnRenderPipeline(typeof(UniversalRenderPipelineAsset))]
public sealed class PSXVertex : VolumeComponent
{
    public BoolParameter enable = new BoolParameter(false);

    // The PS1 snapped to whole pixels at 320x240; at modern resolutions about 2 render pixels reads the same
    [Tooltip("Size of one snap grid cell in render pixels. Larger values jitter more, about 2 is close to the PS1")]
    public ClampedFloatParameter snapPixels = new ClampedFloatParameter(2f, 0.5f, 8f);

    [Tooltip("Affine texture mapping. 0 = perspective correct, 1 = PS1 style warping on large polygons")]
    public ClampedFloatParameter affineMapping = new ClampedFloatParameter(1f, 0f, 1f);

    public bool IsActive() => enable.value;
}
