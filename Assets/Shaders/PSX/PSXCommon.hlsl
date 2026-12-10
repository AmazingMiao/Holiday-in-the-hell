#ifndef PSX_COMMON_INCLUDED
#define PSX_COMMON_INCLUDED

// Globals written once per camera by PSXRenderFeature from the PSX Vertex volume component.
//   _PSXVertexSnap: xy = half the snap grid size in cells (clip xy / w is -1..1), z = 1 when snapping is on.
//   _PSXAffine:     x = affine texture mapping strength, 0 = perspective correct, 1 = PS1 affine.
// Without the renderer feature both stay zero, so the shaders render like stock URP.
float4 _PSXVertexSnap;
float4 _PSXAffine;

// Snaps the vertex to a low precision screen grid, the PS1 vertex jitter.
// Only xy change, so depth and fog distance stay identical between the colour and depth passes.
float4 PSXSnapPositionCS(float4 positionCS)
{
    if (_PSXVertexSnap.z > 0.5 && positionCS.w > 0.0 && _PSXVertexSnap.x > 0.0 && _PSXVertexSnap.y > 0.0)
    {
        float2 ndc = positionCS.xy / positionCS.w;
        ndc = round(ndc * _PSXVertexSnap.xy) / _PSXVertexSnap.xy;
        positionCS.xy = ndc * positionCS.w;
    }
    return positionCS;
}

// Orthographic cameras have no perspective division to undo.
float PSXAffineWeight()
{
    return saturate(_PSXAffine.x) * (1.0 - unity_OrthoParams.w);
}

// Affine mapping: the vertex UV is scaled by w and the fragment divides by the per-pixel w,
// which cancels the perspective correction the rasterizer applies to every interpolator.
float2 PSXAffineVertexUV(float2 uv, float4 positionCS)
{
    return uv * lerp(1.0, max(positionCS.w, 1e-4), PSXAffineWeight());
}

float2 PSXAffineFragmentUV(float2 uv, float4 positionSS)
{
    float w = LinearEyeDepth(positionSS.z, _ZBufferParams);
    return uv / lerp(1.0, max(w, 1e-4), PSXAffineWeight());
}

// Wraps an existing vertex function (URP passes name the clip position positionCS).
// Depth passes snap only: their UVs are used for alpha clipping and keep the stock mapping.
#define PSX_SNAP_VERTEX(wrapperName, vertexFunction, AttributesType, VaryingsType) \
    VaryingsType wrapperName(AttributesType input) \
    { \
        VaryingsType output = vertexFunction(input); \
        output.positionCS = PSXSnapPositionCS(output.positionCS); \
        return output; \
    }

#define PSX_AFFINE_VERTEX(wrapperName, vertexFunction, AttributesType, VaryingsType) \
    VaryingsType wrapperName(AttributesType input) \
    { \
        VaryingsType output = vertexFunction(input); \
        output.positionCS = PSXSnapPositionCS(output.positionCS); \
        output.uv = PSXAffineVertexUV(output.uv, output.positionCS); \
        return output; \
    }

#ifdef _WRITE_RENDERING_LAYERS
    #define PSX_AFFINE_FORWARD_FRAGMENT(wrapperName, fragmentFunction, VaryingsType) \
        void wrapperName(VaryingsType input, out half4 outColor : SV_Target0, out uint outRenderingLayers : SV_Target1) \
        { \
            input.uv = PSXAffineFragmentUV(input.uv, input.positionCS); \
            fragmentFunction(input, outColor, outRenderingLayers); \
        }
#else
    #define PSX_AFFINE_FORWARD_FRAGMENT(wrapperName, fragmentFunction, VaryingsType) \
        void wrapperName(VaryingsType input, out half4 outColor : SV_Target0) \
        { \
            input.uv = PSXAffineFragmentUV(input.uv, input.positionCS); \
            fragmentFunction(input, outColor); \
        }
#endif

#define PSX_AFFINE_RETURN_FRAGMENT(wrapperName, fragmentFunction, VaryingsType, OutputType) \
    OutputType wrapperName(VaryingsType input) \
    { \
        input.uv = PSXAffineFragmentUV(input.uv, input.positionCS); \
        return fragmentFunction(input); \
    }

#endif
