Shader "Hidden/PSX/Post"
{
    // Full screen PSX passes, blitted by PSXRenderFeature (source in _BlitTexture, parameters from the volume stack).
    //   Pass 0 Fog: exponential squared depth fog with static screen noise
    //   Pass 1 Color: colour depth quantization with PS1 ordered dithering
    //   Pass 2 CRT: scanlines, grain, curvature, vignette, RGB shift, aperture grille
    //   Pass 3 Pixelation: cuts the image into blocks and keeps one pixel per block
    // A "pixel" below is a pixelation block when pixelation is on, otherwise a render pixel (after Render Scale).
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off Blend Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
        #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

        // xy = current pixel resolution (blocks when pixelating, else render size), zw = 1 / xy
        float4 _PSXTargetSize;

        // Integer pixel the screen uv falls in, so dithering, grain and the grille line up with the blocks
        float2 PSXPixelCoord(float2 uv)
        {
            return floor(uv * _PSXTargetSize.xy);
        }

        float PSXHash(float2 p)
        {
            p = frac(p * float2(0.1031, 0.1030));
            p += dot(p, p.yx + 33.33);
            return frac((p.x + p.y) * p.x);
        }

        float PSXValueNoise(float2 p)
        {
            float2 i = floor(p);
            float2 f = frac(p);
            float2 u = f * f * (3.0 - 2.0 * f);
            float a = PSXHash(i);
            float b = PSXHash(i + float2(1, 0));
            float c = PSXHash(i + float2(0, 1));
            float d = PSXHash(i + float2(1, 1));
            return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
        }
        ENDHLSL

        Pass
        {
            Name "PSX Fog"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragFog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            float4 _PSXFogColor;
            // x = start distance (m), y = density, z = max opacity, w = noise strength
            float4 _PSXFogParams;
            // Size of one noise cell in render pixels
            float _PSXFogNoiseScale;

            half4 FragFog(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                half4 color = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, uv);
                // Planar depth like the PS1, not radial distance. The sky sits on the far plane and gets full fog
                float eyeDepth = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
                float d = max(eyeDepth - _PSXFogParams.x, 0.0) * _PSXFogParams.y;
                float fog = 1.0 - exp(-d * d);
                // Noise is scaled by the fog amount so close, clear areas stay clean
                float noise = PSXValueNoise(input.positionCS.xy / max(_PSXFogNoiseScale, 1.0)) * 2.0 - 1.0;
                fog = saturate(fog + noise * _PSXFogParams.w * fog);
                color.rgb = lerp(color.rgb, _PSXFogColor.rgb, fog * _PSXFogParams.z);
                return color;
            }
            ENDHLSL
        }

        Pass
        {
            Name "PSX Color"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragColor

            // x = levels per channel, y = dither strength, z = dither cell size (render pixels)
            float4 _PSXColorParams;

            // PS1 4x4 dither table: -4..+3 is added to the 8 bit colour before truncating to 5 bits (32 levels).
            // Divided by 8 it is an offset in levels, so it works for any level count
            static const float PSXDitherTable[16] =
            {
                -4,  0, -3,  1,
                 2, -2,  3, -1,
                -3,  1, -4,  0,
                 3, -1,  2, -2
            };

            float4 _PSXBreathParams;

            float2 PSXBreathShift(float slice)
            {
                slice = fmod(slice, 4096.0);
                return float2(PSXHash(float2(slice, 3.7)), PSXHash(float2(slice, 11.3))) * 512.0;
            }

            float PSXBreath(float2 pixel)
            {
                float t = _PSXBreathParams.w * _PSXBreathParams.y;
                float slice = floor(t);
                float k = smoothstep(0.0, 1.0, t - slice);
                float2 p = pixel / max(_PSXBreathParams.z, 1.0);
                float n = lerp(PSXValueNoise(p + PSXBreathShift(slice)), PSXValueNoise(p + PSXBreathShift(slice + 1.0)), k);
                return (n - 0.5) * 2.0 * _PSXBreathParams.x;
            }

            half4 FragColor(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                half4 color = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, input.texcoord);
                float3 c = saturate(color.rgb);
                #if !defined(UNITY_COLORSPACE_GAMMA)
                    // The PS1 quantized in display (gamma) space; linear space steps would be far too coarse in the darks
                    c = LinearToSRGB(c);
                #endif
                uint2 cell = (uint2)(PSXPixelCoord(input.texcoord) / max(_PSXColorParams.z, 1.0)) & 3;
                float offset = PSXDitherTable[cell.y * 4 + cell.x] / 8.0 * _PSXColorParams.y + PSXBreath(PSXPixelCoord(input.texcoord));
                float steps = max(_PSXColorParams.x - 1.0, 1.0);
                c = saturate(floor(c * steps + 0.5 + offset) / steps);
                #if !defined(UNITY_COLORSPACE_GAMMA)
                    c = SRGBToLinear(c);
                #endif
                return half4(c, color.a);
            }
            ENDHLSL
        }

        Pass
        {
            Name "PSX CRT"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragCrt

            // x = scanline strength, y = scanline count (0 = one per two render rows), z = scroll speed, w = grain
            float4 _PSXCrtParams0;
            // x = curvature, y = vignette, z = RGB shift (render pixels), w = aperture grille strength
            float4 _PSXCrtParams1;

            half4 FragCrt(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                // Barrel curvature: the further from the centre the more it bends; outside the tube is black
                float2 centered = input.texcoord * 2.0 - 1.0;
                centered *= 1.0 + centered.yx * centered.yx * _PSXCrtParams1.x;
                float2 uv = centered * 0.5 + 0.5;
                if (any(uv < 0.0) || any(uv > 1.0))
                    return half4(0, 0, 0, 1);

                float2 shift = float2(_PSXCrtParams1.z * _PSXTargetSize.z, 0);
                half3 color;
                color.r = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, uv + shift).r;
                color.g = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, uv).g;
                color.b = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, uv - shift).b;
                #if !defined(UNITY_COLORSPACE_GAMMA)
                    // Scanlines, grain and the grille work in display space; in linear space grain blows up in the darks
                    color = LinearToSRGB(saturate(color));
                #endif

                float rows = _PSXCrtParams0.y > 0.0 ? _PSXCrtParams0.y * 2.0 : _PSXTargetSize.y;
                float wave = sin((uv.y * rows + _Time.y * _PSXCrtParams0.z) * PI);
                color *= 1.0 - _PSXCrtParams0.x * saturate(wave);

                float grain = PSXHash(PSXPixelCoord(uv) + floor(_Time.y * 60.0) * 17.0) - 0.5;
                color += grain * _PSXCrtParams0.w;

                // Aperture grille: columns cycle R / G / B, the other two channels are dimmed and the average is restored
                uint column = (uint)PSXPixelCoord(uv).x % 3;
                half dim = 1.0 - _PSXCrtParams1.w;
                half3 mask = column == 0 ? half3(1, dim, dim) : (column == 1 ? half3(dim, 1, dim) : half3(dim, dim, 1));
                color *= mask * (3.0 / (1.0 + 2.0 * dim));

                float vignette = saturate(1.0 - dot(centered, centered) * 0.5);
                color *= lerp(1.0, vignette, _PSXCrtParams1.y);
                color = saturate(color);
                #if !defined(UNITY_COLORSPACE_GAMMA)
                    color = SRGBToLinear(color);
                #endif
                return half4(color, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "PSX Pixelation"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragPixelation

            // xy = render pixels per block (can be fractional), zw = render size
            float4 _PSXPixelCell;

            half4 FragPixelation(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                // Find the block, then take the render pixel at its centre. With even block sizes the centre lands on a
                // pixel edge; floor always picks the same one so the image never flickers between two pixels
                float2 block = floor(input.texcoord * _PSXTargetSize.xy);
                float2 center = floor((block + 0.5) * _PSXPixelCell.xy);
                center = min(center, _PSXPixelCell.zw - 1.0);
                float2 uv = (center + 0.5) / _PSXPixelCell.zw;
                return SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, uv);
            }
            ENDHLSL
        }

        Pass
        {
            Name "PSX UI Blocks"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragUIBlocks

            float4 _PSXUIBlock;

            half4 FragUIBlocks(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                int cell = (int)_PSXUIBlock.x;
                int2 size = (int2)_PSXUIBlock.zw;
                int2 origin = (int2)floor(input.texcoord * ceil(_PSXUIBlock.zw / _PSXUIBlock.x)) * cell;
                half4 sum = 0;
                [loop] for (int j = 0; j < cell; j++)
                {
                    [loop] for (int i = 0; i < cell; i++)
                        sum += LOAD_TEXTURE2D_X(_BlitTexture, min(origin + int2(i, j), size - 1));
                }
                return sum / (half)(cell * cell);
            }
            ENDHLSL
        }

        Pass
        {
            Name "PSX UI"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragUI

            TEXTURE2D(_PSXUITex);
            float4 _PSXUIBlock;

            half4 FragUI(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                int2 block = (int2)floor(floor(input.texcoord * _PSXUIBlock.zw) / _PSXUIBlock.x);
                half4 ui = LOAD_TEXTURE2D(_PSXUITex, block);
                half4 color = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, input.texcoord);
                color.rgb = ui.rgb + color.rgb * (1.0 - ui.a);
                return color;
            }
            ENDHLSL
        }
    }
}
