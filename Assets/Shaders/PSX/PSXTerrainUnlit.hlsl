#ifndef PSX_TERRAIN_UNLIT_INCLUDED
#define PSX_TERRAIN_UNLIT_INCLUDED

void PSXTerrainUnlitFragment(
    Varyings IN
    , out half4 outColor : SV_Target0
#ifdef _WRITE_RENDERING_LAYERS
    , out uint outRenderingLayers : SV_Target1
#endif
    )
{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);
#ifdef _ALPHATEST_ON
    ClipHoles(IN.uvMainAndLM.xy);
#endif

    float2 splatUV = (IN.uvMainAndLM.xy * (_Control_TexelSize.zw - 1.0f) + 0.5f) * _Control_TexelSize.xy;
    half4 splatControl = SAMPLE_TEXTURE2D(_Control, sampler_Control, splatUV);
    half alpha = dot(splatControl, 1.0h);

    half weight;
    half4 mixedDiffuse;
    half4 defaultSmoothness;
    half3 normalTS = half3(0.0h, 0.0h, 1.0h);
    SplatmapMix(IN.uvMainAndLM, IN.uvSplat01, IN.uvSplat23, splatControl, weight, mixedDiffuse, defaultSmoothness, normalTS);

    half4 color = half4(mixedDiffuse.rgb, alpha);
#if defined(_SCREEN_SPACE_OCCLUSION)
    color.rgb *= GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(IN.clipPos)).directAmbientOcclusion;
#endif
    SplatmapFinalColor(color, InitializeInputDataFog(float4(IN.positionWS, 1.0), IN.fogFactor));
    outColor = half4(color.rgb, 1.0h);

#ifdef _WRITE_RENDERING_LAYERS
    outRenderingLayers = EncodeMeshRenderingLayer();
#endif
}

#endif
