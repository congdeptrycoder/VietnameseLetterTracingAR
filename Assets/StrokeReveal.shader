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

        // PASS 1: Hiển thị nét chữ 3D màu đỏ tươi nổi khối mượt mà theo tiến độ _Progress
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 worldNormal : TEXCOORD1;
            };

            fixed4 _Color;
            float _Progress;

            v2f vert (appdata v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.worldNormal = UnityObjectToWorldNormal(v.normal);
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                clip(_Progress >= 0.9999 ? 1.0 : (_Progress <= 0.0001 ? -1.0 : (_Progress - i.uv.x)));

                float3 n = normalize(i.worldNormal);
                float3 fakeLight = normalize(float3(0.25, 0.92, -0.30));
                float ndotl = saturate(dot(n, fakeLight));
                float shade = lerp(0.84, 1.05, ndotl);

                return fixed4(saturate(_Color.rgb * shade), _Color.a);
            }
            ENDCG
        }

        // PASS 2: Phát bóng riêng cho model chữ 3D đổ xuống mặt thẻ/sàn bên dưới theo thời gian thực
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
                clip(_Progress >= 0.9999 ? 1.0 : (_Progress <= 0.0001 ? -1.0 : (_Progress - i.uv.x)));
                SHADOW_CASTER_FRAGMENT(i)
            }
            ENDCG
        }
    }
}
