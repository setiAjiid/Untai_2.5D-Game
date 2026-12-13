// Shader teks dunia (TextMesh) untuk URP yang ikut menulis depth.
//
// Shader bawaan TextMesh ("GUI/Text Shader") transparan dan tidak menulis depth, jadi Depth of Field di VP_Untai
// membaca kedalaman latar di belakang huruf (dinding jauh Z 38) dan mengaburkan label seolah ikut jauh. Shader ini
// digambar di antrean opaque (AlphaTest+49, setelah semua geometri) dan punya pass DepthOnly / DepthNormalsOnly
// dengan alpha clip, sehingga piksel huruf tercatat di _CameraDepthTexture pada kedalaman label itu sendiri (bidang
// main, tajam). Warna tetap seperti GUI/Text Shader: rgb dari warna vertex, alpha = alpha glyph x alpha vertex.
// Dimuat lewat Shader.Find oleh Untai.Core.WorldText; berada di Resources supaya ikut ter-build.
Shader "Untai/World Text"
{
    Properties
    {
        _MainTex ("Font Texture", 2D) = "white" {}
        _Cutoff ("Depth Alpha Cutoff", Range(0, 1)) = 0.35
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "TransparentCutout"
            "Queue" = "AlphaTest+49"
            "IgnoreProjector" = "True"
            "PreviewType" = "Plane"
        }
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_MainTex);
        SAMPLER(sampler_MainTex);

        CBUFFER_START(UnityPerMaterial)
            float4 _MainTex_ST;
            half _Cutoff;
        CBUFFER_END

        struct Attributes
        {
            float4 positionOS : POSITION;
            half4 color       : COLOR;
            float2 uv         : TEXCOORD0;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            half4 color       : COLOR;
            float2 uv         : TEXCOORD0;
            float3 normalWS   : TEXCOORD1;
            UNITY_VERTEX_INPUT_INSTANCE_ID
            UNITY_VERTEX_OUTPUT_STEREO
        };

        Varyings Vert(Attributes input)
        {
            Varyings o = (Varyings)0;
            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_TRANSFER_INSTANCE_ID(input, o);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
            o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
            o.color = input.color;
            o.uv = TRANSFORM_TEX(input.uv, _MainTex);
            // Mesh TextMesh menghadap -Z lokal (ke kamera); tidak punya normal sendiri.
            o.normalWS = TransformObjectToWorldDir(float3(0, 0, -1));
            return o;
        }

        half GlyphAlpha(Varyings input)
        {
            return SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv).a * input.color.a;
        }
        ENDHLSL

        Pass
        {
            Name "Unlit"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                half a = GlyphAlpha(input);
                // Piksel tepi tipis tetap dibaurkan halus; yang nyaris kosong dibuang agar tidak menulis depth.
                clip(a - 0.02h);
                return half4(input.color.rgb, a);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            half Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                clip(GlyphAlpha(input) - _Cutoff);
                return input.positionCS.z;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormalsOnly"
            Tags { "LightMode" = "DepthNormalsOnly" }
            ZWrite On

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #pragma multi_compile_instancing

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                clip(GlyphAlpha(input) - _Cutoff);
                float3 n = normalize(input.normalWS);
            #if defined(_GBUFFER_NORMALS_OCT)
                float2 oct = saturate(PackNormalOctQuadEncode(n) * 0.5 + 0.5);
                return half4(PackFloat2To888(oct), 0.0);
            #else
                return half4(n, 0.0);
            #endif
            }
            ENDHLSL
        }
    }

    Fallback "GUI/Text Shader"
}
