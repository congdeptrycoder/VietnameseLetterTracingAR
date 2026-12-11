Shader "Custom/ARShadowCatcher"
{
    Properties
    {
        _ShadowColor ("Màu và độ đậm bóng", Color) = (0, 0, 0, 0.18)
    }
    SubShader
    {
        Tags { "Queue"="Geometry+1" "RenderType"="Opaque" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite On

        CGPROGRAM
        #pragma surface surf MatteShadow keepalpha noambient novertexlights nolightmap noforwardadd

        fixed4 _ShadowColor;

        struct Input
        {
            float2 uv_MainTex;
        };

        half4 LightingMatteShadow (SurfaceOutput s, half3 lightDir, half atten)
        {
            half4 c;
            c.rgb = _ShadowColor.rgb;
            c.a = (1.0 - atten) * _ShadowColor.a;
            return c;
        }

        void surf (Input IN, inout SurfaceOutput o)
        {
            o.Albedo = _ShadowColor.rgb;
            o.Alpha = 0.0;
        }
        ENDCG
    }
}