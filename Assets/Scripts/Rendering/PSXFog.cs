using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Exponential squared depth fog with a layer of static screen noise.
// Use it instead of the built-in Lighting window fog; enabling both stacks two layers.
[Serializable, VolumeComponentMenu("PSX/Fog")]
[SupportedOnRenderPipeline(typeof(UniversalRenderPipelineAsset))]
public sealed class PSXFog : VolumeComponent
{
    public BoolParameter enable = new BoolParameter(false);

    [Tooltip("Fog colour")]
    public ColorParameter color = new ColorParameter(new Color(0.05f, 0.055f, 0.06f), false, false, true);

    [Tooltip("No fog closer than this many metres to the camera")]
    public MinFloatParameter startDistance = new MinFloatParameter(2f, 0f);

    // Opacity = 1 - e^-(density * metres past the start)^2. At 0.06, 17 m past the start is about 60 % fog
    [Tooltip("Fog density. At 0.06, 17 m past the start distance is about 60 % fog and 33 m is almost opaque")]
    public ClampedFloatParameter density = new ClampedFloatParameter(0.06f, 0f, 1f);

    [Tooltip("Maximum opacity. 1 = distant objects disappear into the fog colour")]
    public ClampedFloatParameter maxOpacity = new ClampedFloatParameter(1f, 0f, 1f);

    [Tooltip("Noise inside the fog. 0 = smooth fog")]
    public ClampedFloatParameter noiseStrength = new ClampedFloatParameter(0.15f, 0f, 1f);

    [Tooltip("Size of one noise cell in render pixels")]
    public ClampedIntParameter noiseScale = new ClampedIntParameter(2, 1, 16);

    public bool IsActive() => enable.value && density.value > 0f && maxOpacity.value > 0f;
}
