using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// PS1 colour depth: a few levels per channel, broken up with the PS1 4x4 dither table.
// Runs after all post processing, so it quantizes the final displayed colour.
[Serializable, VolumeComponentMenu("PSX/Color Depth")]
[SupportedOnRenderPipeline(typeof(UniversalRenderPipelineAsset))]
public sealed class PSXColor : VolumeComponent
{
    public BoolParameter enable = new BoolParameter(false);

    // The PS1 frame buffer was 15 bit, 5 bits or 32 levels per channel
    [Tooltip("Levels kept per channel. The PS1 used 32")]
    public ClampedIntParameter colorLevels = new ClampedIntParameter(32, 2, 256);

    [Tooltip("Dither strength. 0 = hard banding, 1 = the original PS1 amount")]
    public ClampedFloatParameter ditherStrength = new ClampedFloatParameter(1f, 0f, 1f);

    [Tooltip("Size of one dither cell in render pixels")]
    public ClampedIntParameter ditherScale = new ClampedIntParameter(1, 1, 4);

    [Tooltip("Slow drift of the dither threshold, in levels. Still pixels near a level edge breathe between two levels")]
    public ClampedFloatParameter breathStrength = new ClampedFloatParameter(0f, 0f, 1f);

    [Tooltip("Breaths per second")]
    public ClampedFloatParameter breathSpeed = new ClampedFloatParameter(0.5f, 0f, 4f);

    [Tooltip("Size of one breathing patch in pixels")]
    public ClampedFloatParameter breathScale = new ClampedFloatParameter(2f, 1f, 32f);

    [Tooltip("Extra breathing on UI drawn with PSX/UI, in levels")]
    public ClampedFloatParameter uiBreathStrength = new ClampedFloatParameter(0f, 0f, 2f);

    [Tooltip("UI breaths per second")]
    public ClampedFloatParameter uiBreathSpeed = new ClampedFloatParameter(0.9f, 0f, 4f);

    [Tooltip("Size of one UI breathing patch in pixels")]
    public ClampedFloatParameter uiBreathScale = new ClampedFloatParameter(4f, 1f, 64f);

    public bool IsActive() => enable.value;
}
