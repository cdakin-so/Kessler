Shader "Kessler/FisheyeLens"
{
    Properties
    {
        [NoScaleOffset] _MainTex ("Camera", 2D) = "white" {}
        _Center ("Lens Center", Vector) = (0.5, 0.5, 0, 0)
        _LensRadius ("Lens Radius (fraction of screen height)", Range(0.05, 1.0)) = 0.47
        _Warp ("Hemisphere Warp", Range(0, 1)) = 0.55
        _Curvature ("Bend Intensity", Range(0.5, 4.0)) = 1.0
        _DiagnosticSolidRed ("Diagnostic Solid Red", Float) = 0
    }
    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "Queue" = "Background"
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
            Name "FisheyeLens"
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            float4 _Center;
            float _LensRadius;
            float _Warp;
            float _Curvature;
            float _DiagnosticSolidRed;

            // DrawProcedural (used by Blitter/cmd.DrawProcedural) supplies ONLY
            // SV_VertexID — POSITION attributes are undefined. Build the full-screen
            // triangle from vertexID exactly like core Blit.hlsl does.
            struct Attributes { uint vertexID : SV_VertexID; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                // Same math as GetFullScreenTriangleTexCoord/VertexPosition in
                // com.unity.render-pipelines.core: v0=(0,0) v1=(2,0) v2=(0,2),
                // mapped to clip space (-1,1) (3,1) (-1,-3).
                float2 uv = float2((v.vertexID << 1) & 2, v.vertexID & 2);
                o.positionCS = float4(uv * float2(2.0, -2.0) + float2(-1.0, 1.0), 0.0, 1.0);
                o.uv = uv;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                // TEMP DIAGNOSTIC via material float: red proves the pass output
                // reaches the display. Feature sets this from its inspector toggle.
                if (_DiagnosticSolidRed > 0.5)
                    return half4(1, 0, 0, 1);

                float2 uv = i.uv;

                float aspect = _ScreenParams.x / _ScreenParams.y;
                // Aspect-corrected, height-normalized coordinates centered on lens.
                float2 p = (uv - _Center.xy) * float2(aspect, 1);
                float rl = max(_LensRadius, 0.05); // height-normalized radius
                float r = length(p);

                if (r > rl)
                {
                    float edge = smoothstep(rl, rl * 0.985, r);
                    return half4(0, 0, 0, edge);
                }

                float rn = r / rl;

                // Curvature-controlled bend: exponent boosts derivative near rim
                // (more bend per unit distance from center). tan() then maps this
                // to the dome/hemisphere curvature. _Curvature 1 = baseline, 2+ =
                // stronger bend concentrated near edge.
                float rnCurved = pow(rn, _Curvature);
                float rnSample = tan(rnCurved * 0.785398163);
                rnSample = saturate(rnSample);
                rnSample = lerp(rn, rnSample, _Warp);

                float scale = (rn > 1e-6) ? (rnSample / rn) : 0.0;
                float2 sp = p * scale;
                sp.x /= aspect;
                sp += _Center.xy;

                half4 col = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, sp);

                // Physical-lens feel: vignette toward the rim.
                col.rgb *= 1.0 - 0.35 * pow(rn, 3.0);
                // Soft bezel ring.
                half edgeIn = smoothstep(rl, rl * 0.97, r);
                return half4(col.rgb * edgeIn, 1);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
