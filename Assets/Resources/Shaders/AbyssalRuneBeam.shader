Shader "AbyssalDungeon/RuneBeam"
{
    Properties
    {
        _MainTex ("Rune / Flow Texture", 2D) = "white" {}
        [HDR] _CoreColor ("Hot Core HDR Color", Color) = (2.6, 2.3, 1.55, 1.0)
        [HDR] _MidColor ("Mid Energy HDR Color", Color) = (1.75, 1.18, 0.28, 1.0)
        [HDR] _OuterColor ("Outer Halo Color", Color) = (1.05, 0.38, 0.08, 1.0)
        _TileU ("Length UV Tiling", Float) = 2.6
        _FlowSpeed ("Flow Speed (Start -> End)", Float) = 1.65
        _PulseSpeed ("Pulse Packet Speed", Float) = 1.25
        _CoreSharpness ("Core Sharpness", Range(1.5, 10.0)) = 5.6
        _HaloPower ("Halo Softness Power", Range(0.6, 4.0)) = 1.55
        _RuneStrength ("Rune Pattern Strength", Range(0.0, 1.5)) = 0.65
        _Reveal ("Beam Reveal (0..1)", Range(0.0, 1.0)) = 1.0
        _Dissolve ("Seal Dissolve (0..1)", Range(0.0, 1.0)) = 0.0
        _Opacity ("Master Opacity", Range(0.0, 3.0)) = 1.0
        _Surge ("Impact Surge Boost", Range(0.0, 2.0)) = 0.0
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
            Name "RuneBeamAdditiveForward"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha One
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
                half4 _CoreColor;
                half4 _MidColor;
                half4 _OuterColor;
                float _TileU;
                float _FlowSpeed;
                float _PulseSpeed;
                half _CoreSharpness;
                half _HaloPower;
                half _RuneStrength;
                half _Reveal;
                half _Dissolve;
                half _Opacity;
                half _Surge;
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
                float2 rawUv       : TEXCOORD0;
                half4 color        : COLOR;
                float3 posWS       : TEXCOORD1;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionHCS = posInputs.positionCS;
                OUT.posWS = posInputs.positionWS;
                OUT.rawUv = IN.uv;
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                // LineRenderer Stretch UV: x = 0 (pillar crystal) -> 1 (gate seal), y = 0..1 across width
                float u = saturate(IN.rawUv.x);
                float v = saturate(IN.rawUv.y);
                float d = abs(v * 2.0 - 1.0); // 0 at centerline, 1 at outer ribbon border

                // Subtle organic lateral ripple so the energy filament feels alive, never rigid
                float ripple = sin(u * 18.0 - _Time.y * 5.2) * 0.055 + sin(u * 31.0 - _Time.y * 8.4) * 0.025;
                float dWave = saturate(abs((v + ripple * (1.0 - d * 0.7)) * 2.0 - 1.0));

                // Smooth zero-border cross-section profile (razor core + glowing mid + feather-soft halo)
                half borderFade = (half)(1.0 - smoothstep(0.80, 1.0, d));
                float invD = max(1e-4, saturate(1.0 - d));
                float invDWave = max(1e-4, saturate(1.0 - dWave));
                half outerHalo  = (half)pow(invD, _HaloPower) * borderFade;
                half midBody    = (half)pow(invDWave, 2.35) * borderFade;
                half hotCore    = (half)pow(invDWave, _CoreSharpness) * borderFade;

                // Dual scrolling energy texture & plasma harmonics flowing Start -> End (continuous UV avoids mip seams)
                float2 flowUv1 = float2(u * _TileU - _Time.y * _FlowSpeed, saturate(v * 0.82 + 0.09));
                float2 flowUv2 = float2(u * (_TileU * 1.55) - _Time.y * (_FlowSpeed * 1.42) + 0.37, saturate(1.0 - (v * 0.78 + 0.11)));
                half4 tex1 = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, flowUv1);
                half4 tex2 = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, flowUv2);
                half texEnergy = saturate(max(tex1.r, max(tex1.g, tex1.b)) * tex1.a * 0.75h + max(tex2.r, max(tex2.g, tex2.b)) * tex2.a * 0.45h);

                // Flowing harmonic plasma streaks along beam length
                float streakA = 0.5 + 0.5 * sin((u * 9.0 - _Time.y * (_FlowSpeed * 2.1)) * 6.28318 + d * 2.4);
                float streakB = 0.5 + 0.5 * sin((u * 15.0 - _Time.y * (_FlowSpeed * 3.2)) * 6.28318 - v * 3.1);
                half plasma = (half)lerp(0.68, 1.32, streakA * 0.65 + streakB * 0.35);

                // Rhythmic golden pulse packets racing from crystal toward gate keystone
                float packetPhase = frac(u * 1.35 - _Time.y * _PulseSpeed);
                half pulsePacket = (half)pow(max(1e-4, saturate(1.0 - abs(packetPhase * 2.0 - 1.0))), 4.5) * 0.85h;

                // Soft tapered ends so beam blends cleanly into endpoint flares
                half endFade = (half)(smoothstep(0.0, 0.045, u) * (1.0 - smoothstep(0.955, 1.0, u)));

                // Ignition sweep from pillar (0) -> gate (1) with bright leading tip
                half revealMask = 1.0h;
                half tipFlare = 0.0h;
                if (_Reveal < 0.999h)
                {
                    float head = max(0.001, (float)_Reveal);
                    revealMask = (half)(1.0 - smoothstep(max(0.0, head - 0.085), head + 0.005, u));
                    float tipDist = abs(u - head);
                    tipFlare = (half)exp(-tipDist * 34.0) * (1.0h - smoothstep(0.92h, 1.0h, _Reveal)) * 1.45h;
                }

                // Graceful fiery dissolve erosion when the puzzle room clears
                half dissolveMask = 1.0h;
                half dissolveEdgeGlow = 0.0h;
                if (_Dissolve > 0.001h)
                {
                    half noiseVal = saturate(texEnergy * 0.55h + (half)(streakA * 0.28 + streakB * 0.17) + (1.0h - (half)d) * 0.25h);
                    half threshold = _Dissolve * 1.18h;
                    dissolveMask = smoothstep(threshold, threshold + 0.22h, noiseVal) * saturate(1.0h - _Dissolve * 0.92h);
                    dissolveEdgeGlow = smoothstep(threshold - 0.06h, threshold + 0.08h, noiseVal) * (1.0h - dissolveMask) * (1.0h - _Dissolve) * 1.6h;
                }

                // Distance fade matching AbyssalEnvAdditive
                half distFade = 1.0h - smoothstep(48.0h, 95.0h, (half)length(_WorldSpaceCameraPos - IN.posWS));

                // Layer multi-stop HDR color: deep amber outer halo -> antique gold runes -> white-gold core
                half runeAccent = texEnergy * _RuneStrength * midBody;
                half3 haloRgb = _OuterColor.rgb * outerHalo * (0.65h + 0.35h * plasma);
                half3 midRgb  = _MidColor.rgb * (midBody * plasma * 0.82h + runeAccent * 1.35h);
                half3 coreRgb = _CoreColor.rgb * (hotCore * (1.15h + pulsePacket + _Surge * 0.85h) + tipFlare * midBody + dissolveEdgeGlow * outerHalo);

                half3 finalRgb = (haloRgb + midRgb + coreRgb) * (1.0h + _Surge * 0.55h) * IN.color.rgb * distFade;
                half bodyAlpha = (outerHalo * 0.55h + midBody * 0.85h + hotCore + runeAccent * 0.65h + tipFlare * 0.5h) * dissolveMask;
                half alpha = saturate((bodyAlpha + dissolveEdgeGlow * outerHalo * 0.85h)
                    * endFade * revealMask * _Opacity * distFade * IN.color.a);

                return half4(finalRgb, alpha);
            }
            ENDHLSL
        }
    }
    FallBack "Sprites/Default"
}
