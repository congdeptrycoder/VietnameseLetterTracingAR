Shader "Custom/ARShadowCatcher"
{
    Properties
    {
        _ShadowColor ("Màu và độ đậm bóng", Color) = (0, 0, 0, 0.45)
    }
    SubShader
    {
        Tags { "Queue"="Transparent-1" "IgnoreProjector"="True" "RenderType"="Transparent" }
        LOD 100

        Pass
        {
            Name "FORWARD"
            Tags { "LightMode"="ForwardBase" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdbase
            #include "UnityCG.cginc"
            #include "AutoLight.cginc"

            fixed4 _ShadowColor;

            struct appdata
            {
                float4 vertex : POSITION;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                SHADOW_COORDS(0)
            };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                TRANSFER_SHADOW(o);
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                fixed atten = SHADOW_ATTENUATION(i);
                fixed shadowAlpha = saturate(1.0 - atten) * _ShadowColor.a;
                return fixed4(_ShadowColor.rgb, shadowAlpha);
            }
            ENDCG
        }
    }
    Fallback Off
}
