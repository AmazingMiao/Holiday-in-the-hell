#ifndef PSX_BILLBOARD_INCLUDED
#define PSX_BILLBOARD_INCLUDED

float3x3 PSXBillboardInverse(float3x3 m)
{
    float3 r0 = cross(m[1], m[2]);
    float3 r1 = cross(m[2], m[0]);
    float3 r2 = cross(m[0], m[1]);
    return transpose(float3x3(r0, r1, r2)) / dot(m[0], r0);
}

void PSXBillboard(inout float3 positionOS, out float3 normalOS)
{
    float4x4 m = GetObjectToWorldMatrix();
    float3x3 basis = (float3x3)m;
    float3 pivot = float3(m._m03, m._m13, m._m23);
    float3 axisX = float3(m._m00, m._m10, m._m20);
    float width = length(axisX);
    float height = length(float3(m._m01, m._m11, m._m21));

    float3 toCamera = GetCameraPositionWS() - pivot;
    toCamera.y = 0.0;
    float distance = length(toCamera);
    float3 facing = distance > 1e-4 ? toCamera / distance : float3(0.0, 0.0, -1.0);
    float3 right = float3(-facing.z, 0.0, facing.x);
    float mirror = axisX.z < 0.0 ? -1.0 : 1.0;

    float3 offsetWS = right * (positionOS.x * width * mirror)
        + float3(0.0, positionOS.y * height, 0.0)
        + facing * (positionOS.z * width);

    positionOS = mul(PSXBillboardInverse(basis), offsetWS);
    normalOS = mul(facing, basis);
}

#if defined(_ALPHATEST_ON)
    #define PSX_BILLBOARD_AFFINE_VERTEX_UV(output) output.uv = PSXAffineVertexUV(output.uv, output.positionCS);
    #define PSX_BILLBOARD_AFFINE_FRAGMENT_UV(input) input.uv = PSXAffineFragmentUV(input.uv, input.positionCS);
#else
    #define PSX_BILLBOARD_AFFINE_VERTEX_UV(output)
    #define PSX_BILLBOARD_AFFINE_FRAGMENT_UV(input)
#endif

#define PSX_BILLBOARD_VERTEX(wrapperName, vertexFunction, AttributesType, VaryingsType, positionField) \
    VaryingsType wrapperName(AttributesType input) \
    { \
        UNITY_SETUP_INSTANCE_ID(input); \
        float3 billboardNormalOS; \
        PSXBillboard(input.positionField.xyz, billboardNormalOS); \
        return vertexFunction(input); \
    }

#define PSX_BILLBOARD_DEPTH_VERTEX(wrapperName, vertexFunction, AttributesType, VaryingsType, positionField) \
    VaryingsType wrapperName(AttributesType input) \
    { \
        UNITY_SETUP_INSTANCE_ID(input); \
        float3 billboardNormalOS; \
        PSXBillboard(input.positionField.xyz, billboardNormalOS); \
        VaryingsType output = vertexFunction(input); \
        output.positionCS = PSXSnapPositionCS(output.positionCS); \
        PSX_BILLBOARD_AFFINE_VERTEX_UV(output) \
        return output; \
    }

#define PSX_BILLBOARD_DEPTH_NORMALS_VERTEX(wrapperName, vertexFunction, AttributesType, VaryingsType, positionField, normalField) \
    VaryingsType wrapperName(AttributesType input) \
    { \
        UNITY_SETUP_INSTANCE_ID(input); \
        PSXBillboard(input.positionField.xyz, input.normalField); \
        VaryingsType output = vertexFunction(input); \
        output.positionCS = PSXSnapPositionCS(output.positionCS); \
        PSX_BILLBOARD_AFFINE_VERTEX_UV(output) \
        return output; \
    }

#define PSX_BILLBOARD_DEPTH_FRAGMENT(wrapperName, fragmentFunction, VaryingsType) \
    half wrapperName(VaryingsType input) : SV_TARGET \
    { \
        PSX_BILLBOARD_AFFINE_FRAGMENT_UV(input) \
        return fragmentFunction(input); \
    }

#ifdef _WRITE_RENDERING_LAYERS
    #define PSX_BILLBOARD_DEPTH_NORMALS_FRAGMENT(wrapperName, fragmentFunction, VaryingsType) \
        void wrapperName(VaryingsType input, out half4 outNormalWS : SV_Target0, out uint outRenderingLayers : SV_Target1) \
        { \
            PSX_BILLBOARD_AFFINE_FRAGMENT_UV(input) \
            fragmentFunction(input, outNormalWS, outRenderingLayers); \
        }
#else
    #define PSX_BILLBOARD_DEPTH_NORMALS_FRAGMENT(wrapperName, fragmentFunction, VaryingsType) \
        void wrapperName(VaryingsType input, out half4 outNormalWS : SV_Target0) \
        { \
            PSX_BILLBOARD_AFFINE_FRAGMENT_UV(input) \
            fragmentFunction(input, outNormalWS); \
        }
#endif

#endif
