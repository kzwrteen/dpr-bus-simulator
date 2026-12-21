Shader "Debaltsevo/Matte"
{
    Properties { _Color ("Color", Color) = (1,1,1,1) }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 140
        CGPROGRAM
        #pragma surface surf Lambert addshadow
        fixed4 _Color;
        struct Input { float3 worldPos; };
        void surf(Input IN, inout SurfaceOutput o)
        {
            fixed n = frac(sin(dot(floor(IN.worldPos.xz * 16), float2(12.9898, 78.233))) * 43758.5453);
            o.Albedo = _Color.rgb * (0.982 + 0.036 * n);
            o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
