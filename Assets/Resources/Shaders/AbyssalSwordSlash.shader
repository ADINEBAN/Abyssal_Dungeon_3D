Shader "AbyssalDungeon/SwordSlash"
{
    Properties
    {
        _MainTex ("Calligraphic Slash Mask (R:Core G:Accent B:Ink A:Noise)", 2D) = "white" {}
        [HDR] _MainColor ("Razor Blade Core Color", Color) = (2.25, 2.35, 2.55, 1.0)
        [HDR] _EdgeColor ("Outer Accent Fringe Color", Color) = (1.65, 0.24, 0.28, 1.0)
        _InkColor ("Dark Ink Wake Color", Color) = (0.04, 0.03, 0.08, 0.72)
        _Progress ("Slash Sweep Progress (0..1)", Range(0, 1)) = 0.35
        _Opacity ("Master Opacity", Range(0, 2)) = 1.0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent+15"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
        }
        LOD 150

        Pass
        {
            Name "CalligraphicSwordSlashForward"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _MainColor;
                half4 _EdgeColor;
                half4 _InkColor;
                half _Progress;
                half _Opacity;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
                half4 color       : COLOR;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv          : TEXCOORD0;
                half4 color        : COLOR;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = TRANSFORM_TEX(IN.uv, _MainTex);
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                // uv.x: 0 (trailing tail) -> 1 (razor leading tip)
                // uv.y: 0 (inner concave edge) -> 1 (outer cutting blade edge)
                float u = saturate(IN.uv.x);
                float v = saturate(IN.uv.y);

                half4 m = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, float2(u, v));
                half coreMask = m.r;
                half accMask  = m.g;
                half inkMask  = m.b;
                half noiseVal = m.a;

                float prog = saturate((float)_Progress);

                // 1. Rapid whip-reveal from tail (0) -> leading blade tip (1) in first 34% of swing
                float headT = smoothstep(0.0, 0.34, prog);
                float headPos = lerp(0.18, 1.08, headT);
                float headMask = 1.0 - smoothstep(headPos - 0.085, headPos + 0.015, u);

                // 2. Trailing wind-strand erosion sweeping forward over remaining lifetime
                float tailT = smoothstep(0.14, 1.0, prog);
                float tailPos = lerp(-0.10, 1.08, tailT) + ((float)noiseVal - 0.5) * 0.24 * tailT;
                float tailMask = smoothstep(tailPos - 0.14, tailPos + 0.035, u);

                // Sharp dry-brush fragmentation near final 35% of life (breaks into fine calligraphic wind needles!)
                float erode = smoothstep(0.58, 1.0, prog);
                float strandCut = smoothstep(erode * 0.72, erode * 0.72 + 0.18, (float)noiseVal + (float)coreMask * 0.38);

                float sweep = saturate(headMask * tailMask * lerp(1.0, strandCut, erode));

                // 3. Crisp leading-tip glint right behind the advancing cutting head
                float tipDist = abs(u - min(0.96, headPos - 0.04));
                half tipFlash = (half)exp(-tipDist * 18.0) * (1.0h - (half)smoothstep(0.55, 0.95, prog)) * 0.75h;

                // 4. Overall smooth fade-out at end of arc life
                half lifeFade = (1.0h - (half)smoothstep(0.68, 1.0, prog)) * _Opacity * IN.color.a;

                // 5. Layered calligraphic ink -> vivid outer accent rim -> blinding silver-white steel blade core
                half aInk  = saturate(inkMask * _InkColor.a * (half)sweep * (1.0h - (half)erode * 0.55h));
                half aAcc  = saturate(accMask * (half)sweep * 0.96h);
                half aCore = saturate(coreMask * (half)sweep * 1.05h);

                // Composite back-to-front cleanly so dark ink wake gives massive contrast behind the glowing razor steel!
                half3 rgb = _InkColor.rgb;
                half outA = aInk;

                half3 accRgb = _EdgeColor.rgb * (1.05h + tipFlash * 0.55h);
                rgb = lerp(rgb, accRgb, saturate(aAcc / max(1e-3h, max(outA, aAcc))));
                outA = max(outA, aAcc);

                half3 coreRgb = _MainColor.rgb * (1.12h + tipFlash);
                rgb = lerp(rgb, coreRgb, saturate(aCore / max(1e-3h, max(outA, aCore))));
                outA = max(outA, aCore);

                outA = saturate(outA * lifeFade);
                return half4(rgb, outA);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
