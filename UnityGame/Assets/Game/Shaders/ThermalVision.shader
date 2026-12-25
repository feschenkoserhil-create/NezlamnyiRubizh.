Shader "NezlamnyiRubizh/ThermalVision"
{
    Properties { _MainTex ("Texture", 2D) = "white" {} }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Pass
        {
            ZWrite On
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 normal : TEXCOORD1; float3 world : TEXCOORD2; };
            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                return o;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                float lightFactor = saturate(dot(normalize(i.normal), normalize(_WorldSpaceLightPos0.xyz)) * 0.5 + 0.5);
                float variation = saturate(0.30 + lightFactor * 0.45 + frac(sin(dot(i.world.xz, float2(12.9898,78.233))) * 43758.5453) * 0.18);
                float3 cold = float3(0.015, 0.025, 0.22);
                float3 mid = float3(0.05, 0.85, 0.72);
                float3 hot = float3(1.0, 0.22, 0.025);
                float3 color = variation < 0.58 ? lerp(cold, mid, variation / 0.58) : lerp(mid, hot, (variation - 0.58) / 0.42);
                return float4(color, 1);
            }
            ENDCG
        }
    }
    Fallback Off
}
