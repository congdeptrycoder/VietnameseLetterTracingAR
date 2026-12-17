Shader "Custom/ARShadowCatcher"
{
    Properties
    {
        _ShadowColor ("Màu và độ đậm bóng", Color) = (0, 0, 0, 0.42)
    }
    SubShader
    {
        Tags { "Queue"="Transparent-1" "IgnoreProjector"="True" "RenderType"="Transparent" }

        Pass
        {
            Tags { "LightMode" = "ForwardBase" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdbase
            #include "UnityCG.cginc"
            #include "AutoLight.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                SHADOW_COORDS(0)
            };

            fixed4 _ShadowColor;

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
}
