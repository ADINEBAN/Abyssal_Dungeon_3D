Shader "AbyssalDungeon/GlassAfterimage"
{
    Properties
    {
        _GlassTint ("Interior Glass Tint", Color) = (0.78, 0.90, 1.00, 0.11)
        _RimColor ("Glass Fresnel Rim Color", Color) = (0.94, 0.98, 1.00, 0.82)
        _GlassSpecColor ("Glass Specular Glint", Color) = (1.00, 1.00, 1.00, 1.0)
        _FresnelPower ("Fresnel Sharpness", Range(1.0, 5.0)) = 2.35
        _Fade ("Lifetime Fade (1..0)", Range(0.0, 1.0)) = 1.0
        _BaseY ("World Base Y", Float) = 0.0
        _CharHeight ("Character Height", Float) = 1.9
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent+2"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
        }
        LOD 150

        // Pass 0: Depth prepass writes ONLY frontmost silhouette depth so internal limbs/capes never X-ray double-blend!
        Pass
        {
            Name "GlassDepthPrepass"
            Tags { "LightMode" = "SRPDefaultUnlit" }

            ColorMask 0
            ZWrite On
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma vertex vertDepth
            #pragma fragment fragDepth
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
            };

            Varyings vertDepth(Attributes IN)
            {
                Varyings OUT;
                OUT.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                return OUT;
            }

            half4 fragDepth(Varyings IN) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }

        // Pass 1: Translucent Crystal Glass Shell (Fresnel Rim + Dual Specular Glints + Smooth Dissolve Fade)
        Pass
        {
            Name "GlassPhantomForward"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _GlassTint;
                half4 _RimColor;
                half4 _GlassSpecColor;
                half _FresnelPower;
                half _Fade;
                float _BaseY;
                float _CharHeight;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 posWS       : TEXCOORD0;
                half3  normalWS    : TEXCOORD1;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs nrmInputs = GetVertexNormalInputs(IN.normalOS);
                OUT.positionHCS = posInputs.positionCS;
                OUT.posWS = posInputs.positionWS;
                OUT.normalWS = (half3)nrmInputs.normalWS;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                half3 N = normalize(IN.normalWS);
                half3 V = (half3)normalize(_WorldSpaceCameraPos - IN.posWS);

                half ndotv = saturate(abs(dot(N, V)));
                half fresnel = (half)pow(max(1e-4, 1.0 - (float)ndotv), (float)_FresnelPower);
                half sharpEdge = (half)pow(max(1e-4, 1.0 - (float)ndotv), (float)(_FresnelPower * 2.1));

                // Dual crystal glass reflections (cathedral top-right key + cool back-left rim)
                half3 L1 = normalize(half3(0.38h, 0.84h, 0.38h));
                half3 L2 = normalize(half3(-0.60h, 0.42h, -0.68h));
                half3 H1 = normalize(L1 + V);
                half3 H2 = normalize(L2 + V);
                half spec1 = (half)pow(max(1e-4, (float)saturate(dot(N, H1))), 32.0) * 0.78h;
                half spec2 = (half)pow(max(1e-4, (float)saturate(dot(N, H2))), 18.0) * 0.36h;
                half glassSpec = spec1 + spec2;

                // Subtle glossy diagonal glass refraction sheen band
                float relH = saturate((IN.posWS.y - _BaseY) / max(0.35, _CharHeight));
                float sheenWave = sin((relH * 3.8 + IN.posWS.x * 0.9 - _Time.y * 2.4) * 3.14159);
                half sheen = (half)pow(max(1e-4, sheenWave * 0.5 + 0.5), 6.0) * 0.16h * (0.35h + fresnel * 0.65h);

                // Smooth upward glass evaporation during final fadeout
                half dissolveCutoff = saturate((1.0h - _Fade) * 1.15h - 0.18h);
                half heightFade = smoothstep(dissolveCutoff - 0.24h, dissolveCutoff + 0.14h, (half)relH);
                half fadeCurve = _Fade * _Fade * (3.0h - 2.0h * _Fade);
                half masterFade = fadeCurve * lerp(1.0h, heightFade, 0.55h);

                // Compose crystal-clear interior + luminous frosted glass contour + crisp specular highlights
                half3 interiorRgb = _GlassTint.rgb * (0.72h + 0.28h * (half)relH);
                half3 rimRgb = _RimColor.rgb * (fresnel * 1.05h + sharpEdge * 0.55h);
                half3 specRgb = _GlassSpecColor.rgb * (glassSpec + sheen);

                half3 finalRgb = lerp(interiorRgb, rimRgb, saturate(fresnel * 1.15h)) + specRgb;

                // Ultra-transparent clear glass center, crisp readable translucent rim
                half alpha = (_GlassTint.a + fresnel * _RimColor.a + sharpEdge * 0.22h + glassSpec * 0.48h + sheen * 0.5h) * masterFade;
                alpha = saturate(alpha);

                return half4(finalRgb, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
