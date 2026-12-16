// Outline inverted hull Untai. Dipakai renderer "Outline" yang dibuat komponen ToonOutline sebagai salinan renderer
// model (mesh atau skinned mesh yang sama, tulang yang sama). Permukaan belakang mesh digeser sepanjang normalnya di
// ruang layar sehingga ketebalan garis konstan dalam piksel (diskalakan ke tinggi layar 1080p), tidak bergantung jarak.
// Pass DepthOnly dan DepthNormals ikut menulis kedalaman garis supaya Depth of Field dan SSAO tidak mengaburkannya.
Shader "Untai/Toon Outline"
{
    Properties
    {
        _OutlineColor ("Outline Color", Color) = (0.24, 0.14, 0.08, 1)
        _OutlineWidth ("Outline Width (px @1080p)", Range(0, 8)) = 2.2
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _OutlineColor;
            float _OutlineWidth;
        CBUFFER_END

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 normalWS : TEXCOORD0;
            float fogFactor : TEXCOORD1;
            UNITY_VERTEX_OUTPUT_STEREO
        };

        Varyings OutlineVertex(Attributes input)
        {
            Varyings output = (Varyings)0;
            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

            float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
            float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
            float4 positionCS = TransformWorldToHClip(positionWS);

            // Arah normal di ruang clip, lalu geser sebanyak _OutlineWidth piksel (relatif ke tinggi 1080).
            float2 dirCS = mul((float3x3)UNITY_MATRIX_VP, normalWS).xy;
            float len = length(dirCS);
            dirCS = len > 1e-5 ? dirCS / len : float2(0, 0);
            float pixels = _OutlineWidth * (_ScreenParams.y / 1080.0);
            positionCS.xy += dirCS * pixels * 2.0 / _ScreenParams.xy * positionCS.w;

            output.positionCS = positionCS;
            output.normalWS = normalWS;
            output.fogFactor = ComputeFogFactor(positionCS.z);
            return output;
        }
        ENDHLSL

        Pass
        {
            Name "Outline"
            Tags { "LightMode" = "UniversalForward" }
            Cull Front
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma vertex OutlineVertex
            #pragma fragment OutlineFragment
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            half4 OutlineFragment(Varyings input) : SV_Target
            {
                half3 color = MixFog(_OutlineColor.rgb, input.fogFactor);
                return half4(color, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            Cull Front
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex OutlineVertex
            #pragma fragment DepthFragment
            #pragma multi_compile_instancing

            half DepthFragment(Varyings input) : SV_Target
            {
                return input.positionCS.z;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            Cull Front
            ZWrite On

            HLSLPROGRAM
            #pragma vertex OutlineVertex
            #pragma fragment DepthNormalsFragment
            #pragma multi_compile_instancing

            half4 DepthNormalsFragment(Varyings input) : SV_Target
            {
                // Hull adalah sisi belakang mesh, jadi normal dibalik agar menghadap kamera seperti permukaan aslinya.
                return half4(NormalizeNormalPerPixel(-input.normalWS), 0.0);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
