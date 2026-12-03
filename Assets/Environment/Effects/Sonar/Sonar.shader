// Sonar animado para los puntos de interés: disco con anillos, cruz, barrido giratorio
// con estela y un pulso que se expande. Todo se dibuja con matemáticas (no usa texturas),
// así que se ve nítido a cualquier distancia. Va sobre un Quad acostado en la casilla.
Shader "FlashPoint/Sonar"
{
    Properties
    {
        [HDR] _Color ("Color", Color) = (0.25, 1.6, 1.8, 1)
        _BackgroundAlpha ("Opacidad del fondo", Range(0, 1)) = 0.3
        _SweepSpeed ("Vueltas del barrido por segundo", Float) = 0.5
        _PingSpeed ("Pulsos por segundo", Float) = 0.7
        _TimeOffset ("Desfase de tiempo", Float) = 0
        _Fade ("Visibilidad", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "Sonar"
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _BackgroundAlpha;
                float _SweepSpeed;
                float _PingSpeed;
                float _TimeOffset;
                half _Fade;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv;
                return o;
            }

            // Línea suave de grosor w alrededor de d = 0
            float Line(float d, float w, float aa)
            {
                return 1.0 - smoothstep(w, w + aa, abs(d));
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 p = i.uv * 2.0 - 1.0;   // -1..1, centro del disco en 0
                float r = length(p);
                float aa = max(fwidth(r), 1e-4) * 1.5;
                float t = _Time.y + _TimeOffset;

                float disc = 1.0 - smoothstep(1.0 - aa, 1.0, r);
                if (disc <= 0.0) discard;

                // Anillos fijos y cruz
                float rings = Line(r - 0.95, 0.025, aa)
                            + Line(r - 0.64, 0.008, aa) * 0.6
                            + Line(r - 0.32, 0.008, aa) * 0.6;
                float crossLines = max(Line(p.x, 0.006, aa), Line(p.y, 0.006, aa)) * 0.35;

                // Barrido giratorio: d = 0 en la línea y crece hacia atrás (estela)
                float angle = atan2(p.y, p.x) / 6.2831853 + 0.5;          // 0..1
                float sweep = frac(t * _SweepSpeed);
                float d = frac(sweep - angle);
                float trail = pow(1.0 - d, 8.0) * 0.55;
                float sweepLine = (1.0 - smoothstep(0.0, 0.012, d)) * step(r, 0.95);

                // Pulso que se expande desde el centro y se desvanece
                float ping = frac(t * _PingSpeed);
                float pingRing = Line(r - ping, 0.02, aa) * (1.0 - ping);

                // Punto central
                float centerDot = 1.0 - smoothstep(0.045, 0.045 + aa, r);

                float glow = saturate(rings + crossLines + trail + sweepLine + pingRing + centerDot);

                half3 col = lerp(_Color.rgb * 0.12, _Color.rgb, glow);
                half alpha = saturate(_BackgroundAlpha + glow) * disc * _Fade * _Color.a;
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}
