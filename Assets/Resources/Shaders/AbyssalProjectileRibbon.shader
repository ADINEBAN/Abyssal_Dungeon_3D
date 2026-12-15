Shader "AbyssalDungeon/ProjectileRibbon"
{
    Properties
    {
        [HDR] _CoreColor ("Arrowhead & Center Core Color", Color) = (2.40, 2.45, 2.55, 1.0)
        [HDR] _RibbonColorA ("Primary Helix Ribbon Color", Color) = (0.32, 1.95, 1.15, 1.0)
        [HDR] _RibbonColorB ("Secondary Helix Ribbon Color", Color) = (0.18, 1.35, 1.75, 1.0)
        _FlowSpeed ("Energy Flow Speed", Float) = 4.2
        _Opacity ("Master Opacity", Range(0, 2)) = 1.0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent+16"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
        }
        LOD 150

        Pass
        {
            Name "ProjectileHelixRibbonForward"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _CoreColor;
                half4 _RibbonColorA;
                half4 _RibbonColorB;
                float _FlowSpeed;
                half _Opacity;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv          : TEXCOORD0;
                half4  color       : COLOR;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                // uv.x: 0 (leading razor tip) -> 1 (trailing needle tail)
                // uv.y: 0..1 across ribbon width
                // IN.color.r = core weight (1 on razor tip & centerline, 0 on outer helices)
                // IN.color.g = ribbon-B blend weight (0 = Ribbon A, 1 = Ribbon B)
                // IN.color.a = clean geometric alpha taper
                float u = saturate(IN.uv.x);
                float v = saturate(IN.uv.y);
                float edgeDist = abs(v * 2.0 - 1.0); // 0 center of ribbon -> 1 ribbon border

                // Razor-sharp inner ribbon body + crisp glowing center spine
                half bodyMask = (half)(1.0 - smoothstep(0.62, 1.0, edgeDist));
                half spineMask = (half)pow(max(1e-4, 1.0 - edgeDist), 3.0);

                // Smooth energetic shimmer streaming from tip -> tail
                float pulse = 0.84 + 0.16 * sin((u * 9.5 - _Time.y * _FlowSpeed) * 6.28318);

                // Tip fades smoothly along tail without hard cutoffs
                half tailFade = (half)(1.0 - smoothstep(0.76, 1.0, u));

                half3 helixRgb = lerp(_RibbonColorA.rgb, _RibbonColorB.rgb, IN.color.g);
                // Brighten center spine of each helical ribbon for crisp cel/painterly highlight (matches concept!)
                helixRgb = lerp(helixRgb, _CoreColor.rgb * 0.92h, spineMask * 0.42h);
                half3 finalRgb = lerp(helixRgb, _CoreColor.rgb, IN.color.r) * (half)pulse;

                half alpha = saturate(bodyMask * tailFade * IN.color.a * _Opacity);
                return half4(finalRgb, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
