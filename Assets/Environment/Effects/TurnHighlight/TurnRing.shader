// Anillo de luz en el piso para el liquidador que tiene el turno: un aro brillante que
// pulsa y un resplandor suave hacia adentro. Se dibuja con matemáticas, sin texturas.
Shader "FlashPoint/TurnRing"
{
    Properties
    {
        [HDR] _Color ("Color", Color) = (2.4, 1.9, 0.4, 1)
        _Radius ("Radio del aro", Range(0.1, 1)) = 0.78
        _Width ("Grosor del aro", Range(0.005, 0.3)) = 0.06
        _InnerGlow ("Resplandor interior", Range(0, 1)) = 0.35
        _PulseSpeed ("Pulsos por segundo", Float) = 1.2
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
            Name "TurnRing"
            Blend SrcAlpha One   // aditivo: se ve como luz sobre el piso
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Radius;
                half _Width;
                half _InnerGlow;
                float _PulseSpeed;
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

            half4 frag(Varyings i) : SV_Target
            {
                float r = length(i.uv * 2.0 - 1.0);
                float pulse = 0.5 + 0.5 * sin(_Time.y * _PulseSpeed * 6.2831853);

                // Aro: brillo fuerte en el radio y caída suave hacia los lados
                float ringDist = abs(r - _Radius);
                float ring = exp(-pow(ringDist / _Width, 2.0)) * (0.75 + 0.25 * pulse);
                // Halo exterior suave que crece con el pulso
                float halo = exp(-pow(ringDist / (_Width * (3.0 + 2.0 * pulse)), 2.0)) * 0.35;
                // Resplandor interior
                float inner = saturate(1.0 - r / _Radius) * _InnerGlow * (0.6 + 0.4 * pulse);

                float a = saturate(ring + halo + inner) * smoothstep(1.0, 0.92, r) * _Fade * _Color.a;
                return half4(_Color.rgb, a);
            }
            ENDHLSL
        }
    }
}
