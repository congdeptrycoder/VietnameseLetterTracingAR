Shader "Custom/StrokeShadow"
{
    Properties
    {
        _Color ("Màu và độ đậm bóng", Color) = (0, 0, 0, 0.28)
        _Progress ("Tiến độ nét vẽ (0 đến 1)", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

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
            float4 _CardOrigin;
            float4 _CardUp;
            float4 _ShadowOffset;

            v2f vert (appdata v)
            {
                v2f o;
                float3 worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                float3 up = normalize(_CardUp.xyz);
                float dist = dot(worldPos - _CardOrigin.xyz, up);
                float3 projected = worldPos - dist * up + up * 0.0006 + _ShadowOffset.xyz;
                o.vertex = mul(UNITY_MATRIX_VP, float4(projected, 1.0));
                o.uv = v.uv;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                clip(_Progress >= 0.9999 ? 1.0 : (_Progress <= 0.0001 ? -1.0 : (_Progress - i.uv.x)));
                return _Color;
            }
            ENDCG
        }
    }
}
