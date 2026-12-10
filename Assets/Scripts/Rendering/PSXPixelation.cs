using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Cuts the image into low resolution blocks and keeps one pixel per block (no averaging, hard edges).
// Runs after all post processing so resampling effects cannot blur the blocks. While it is on, vertex snapping,
// dithering and the CRT work in block pixels. It saves no GPU time: Render Scale on the pipeline asset does that.
[Serializable, VolumeComponentMenu("PSX/Pixelation")]
[SupportedOnRenderPipeline(typeof(UniversalRenderPipelineAsset))]
public sealed class PSXPixelation : VolumeComponent
{
    public BoolParameter enable = new BoolParameter(false);

    // Most PS1 games ran at 240 lines; the width follows the aspect ratio with square pixels
    [Tooltip("Rows of pixels over the screen height. The width follows the aspect ratio")]
    public ClampedIntParameter verticalResolution = new ClampedIntParameter(240, 32, 1080);

    // When the render height is not a multiple of the rows, some blocks are 2 pixels and some 3
    [Tooltip("Use a whole number of render pixels per block so all blocks match; the row count may differ slightly")]
    public BoolParameter integerScale = new BoolParameter(true);

    [Tooltip("Rows of UI pixels over the screen height, rounded to whole render pixels and never finer than the scene blocks")]
    public ClampedIntParameter uiVerticalResolution = new ClampedIntParameter(330, 32, 1080);

    public bool IsActive() => enable.value;
}
