Shader "Custom/StrokeReveal"
{
    Properties
    {
        _Color ("Màu nét chữ", Color) = (1, 0, 0, 1) // Mặc định màu đỏ tươi
        _Progress ("Tiến độ nét vẽ (0 đến 1)", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }

        // PASS 1: Giữ nguyên nét chữ màu ĐỎ TƯƠI như cũ
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            fixed4 _Color;
            float _Progress;

            v2f vert (appdata v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                clip(_Progress - i.uv.x);
                return _Color;
            }
            ENDCG
        }

        // PASS 2: Phát bóng riêng cho model chữ đổ xuống mặt thẻ/sàn bên dưới
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }

            CGPROGRAM
            #pragma vertex vertShadow
            #pragma fragment fragShadow
            #pragma multi_compile_shadowcaster
            #include "UnityCG.cginc"

            float _Progress;

            struct v2f_shadow
            {
                V2F_SHADOW_CASTER;
                float2 uv : TEXCOORD1;
            };

            v2f_shadow vertShadow (appdata_base v)
            {
                v2f_shadow o;
                TRANSFER_SHADOW_CASTER_NORMALOFFSET(o)
                o.uv = v.texcoord;
                return o;
            }

            float4 fragShadow (v2f_shadow i) : SV_Target
            {
                clip(_Progress - i.uv.x);
                SHADOW_CASTER_FRAGMENT(i)
            }
            ENDCG
        }
    }
}