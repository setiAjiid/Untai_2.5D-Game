// Pencahayaan toon Untai untuk Custom Function node di SG_UntaiToon.shadergraph.
//
// - Diffuse: 2 atau 3 pita dari main light (N.L dikali bayangan URP), tepi pita dilembutkan smoothstep.
// - Ambient: probe/SH adegan dikali ShadowTint, ditambah SSAO bila fitur SSAO menyala.
// - Specular: sorot berpita yang kekuatannya mengikuti Smoothness (kain hampir tanpa sorot, logam tegas).
// - Pantulan lingkungan untuk logam dan bahan kilap, rim hangat tipis, lalu Emission (HDR, untuk Bloom).
// Input memakai nama yang sama dengan URP Lit sehingga material Fase A cukup diganti shader-nya.

#ifndef UNTAI_TOON_LIGHTING_INCLUDED
#define UNTAI_TOON_LIGHTING_INCLUDED

#ifndef SHADERGRAPH_PREVIEW
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#endif

float UntaiToonRamp(float lit, float steps, float softness)
{
    float s = max(softness, 0.002);
    if (steps > 2.5)
    {
        // Tiga pita: bayangan, separuh terang, terang penuh.
        return 0.5 * smoothstep(0.1 - s, 0.1 + s, lit) + 0.5 * smoothstep(0.5 - s, 0.5 + s, lit);
    }
    return smoothstep(0.25 - s, 0.25 + s, lit);
}

void UntaiToon_float(
    float4 BaseColor, UnityTexture2D BaseMap, UnityTexture2D NormalMap, float BumpScale,
    float Smoothness, float Metallic, float4 Emission,
    float4 ShadowTint, float Steps, float Softness,
    float4 RimColor, float RimStrength, float RimWidth,
    float4 UV, float3 PositionWS, float3 NormalWS, float3 TangentWS, float3 BitangentWS, float3 ViewDirWS,
    out float3 Color)
{
    float2 uv = UV.xy * BaseMap.scaleTranslate.xy + BaseMap.scaleTranslate.zw;
    float3 albedo = BaseColor.rgb * SAMPLE_TEXTURE2D(BaseMap.tex, BaseMap.samplerstate, uv).rgb;

    float3 normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(NormalMap.tex, NormalMap.samplerstate, uv), BumpScale);
    float3x3 tbn = float3x3(normalize(TangentWS), normalize(BitangentWS), normalize(NormalWS));
    float3 N = normalize(mul(normalTS, tbn));
    float3 V = normalize(ViewDirWS);

    float3 L, lightColor, ambient, env;
    float shadow, indirectAO = 1.0, directAO = 1.0;
#ifdef SHADERGRAPH_PREVIEW
    L = normalize(float3(0.5, 0.7, -0.5));
    lightColor = 1.0;
    shadow = 1.0;
    ambient = 0.35;
    env = 0.25;
#else
    Light light = GetMainLight(TransformWorldToShadowCoord(PositionWS));
    L = light.direction;
    lightColor = light.color;
    shadow = light.shadowAttenuation * light.distanceAttenuation;
    ambient = SampleSH(N);
    #if defined(_SCREEN_SPACE_OCCLUSION)
        float4 screenPos = ComputeScreenPos(TransformWorldToHClip(PositionWS));
        AmbientOcclusionFactor ao = GetScreenSpaceAmbientOcclusion(screenPos.xy / screenPos.w);
        indirectAO = ao.indirectAmbientOcclusion;
        directAO = ao.directAmbientOcclusion;
    #endif
    env = GlossyEnvironmentReflection(reflect(-V, N), 1.0 - Smoothness, indirectAO);
#endif

    float ndl = saturate(dot(N, L));
    float ramp = UntaiToonRamp(ndl * shadow, Steps, Softness);

    // Diffuse: logam hampir tanpa diffuse, warnanya datang dari specular dan pantulan.
    float3 diffuse = albedo * (1.0 - Metallic) * (ambient * ShadowTint.rgb * indirectAO + lightColor * ramp * directAO);

    // Specular berpita: tepi sorot ditajamkan, kekuatan naik kuadratik terhadap Smoothness.
    float3 specColor = lerp(float3(0.04, 0.04, 0.04), albedo, Metallic);
    float3 H = normalize(L + V);
    float specPower = exp2(10.0 * Smoothness + 1.0);
    float spec = pow(saturate(dot(N, H)), specPower) * ramp;
    float s = max(Softness, 0.002);
    spec = smoothstep(0.5 - s, 0.5 + s, spec);
    float3 specular = specColor * lightColor * spec * (Smoothness * Smoothness * 2.0);

    // Pantulan lingkungan: Fresnel Schlick sederhana dilemahkan bahan kasar.
    float ndv = saturate(dot(N, V));
    float3 fresnel = specColor + (1.0 - specColor) * pow(1.0 - ndv, 5.0) * Smoothness;
    float3 reflection = env * fresnel * Smoothness;

    // Rim hangat tipis, lebih kuat di sisi yang menghadap cahaya.
    float rimEdge = 1.0 - ndv;
    float rim = smoothstep(1.0 - RimWidth, 1.0 - RimWidth + max(2.0 * s, 0.02), rimEdge);
    rim *= 0.35 + 0.65 * saturate(dot(N, L) * 0.5 + 0.5);
    float3 rimLight = RimColor.rgb * RimStrength * rim;

    Color = diffuse + specular + reflection + rimLight + Emission.rgb;
}

void UntaiToon_half(
    half4 BaseColor, UnityTexture2D BaseMap, UnityTexture2D NormalMap, half BumpScale,
    half Smoothness, half Metallic, half4 Emission,
    half4 ShadowTint, half Steps, half Softness,
    half4 RimColor, half RimStrength, half RimWidth,
    half4 UV, float3 PositionWS, half3 NormalWS, half3 TangentWS, half3 BitangentWS, half3 ViewDirWS,
    out half3 Color)
{
    float3 c;
    UntaiToon_float(BaseColor, BaseMap, NormalMap, BumpScale, Smoothness, Metallic, Emission,
        ShadowTint, Steps, Softness, RimColor, RimStrength, RimWidth,
        UV, PositionWS, NormalWS, TangentWS, BitangentWS, ViewDirWS, c);
    Color = (half3)c;
}

#endif
