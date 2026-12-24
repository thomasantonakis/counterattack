Shader "CounterAttack/Match Illustration"
{
    Properties
    {
        [PerRendererData] _MainTex ("Player", 2D) = "white" {}
        _Light ("Spotlight", Color) = (0.392, 0.471, 0.529, 1)
        _Dark ("Edge", Color) = (0.149, 0.208, 0.267, 1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _Light, _Dark;
            struct Varyings { float4 position : SV_POSITION; float2 uv : TEXCOORD0; float4 tint : COLOR; };
            Varyings vert(appdata_full v)
            {
                Varyings o;
                o.position = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy;
                o.tint = v.color;
                return o;
            }
            float4 frag(Varyings i) : SV_Target
            {
                float2 p = i.uv - .5;
                float2 q = abs(p) - .445;
                float edge = length(max(q, 0)) + min(max(q.x, q.y), 0) - .055;
                float aa = max(fwidth(edge), .001);
                float alpha = 1 - smoothstep(-aa, aa, edge);
                float3 bg = lerp(_Light.rgb, _Dark.rgb, smoothstep(0, .68, length(p - float2(.1,.02))));
                bg = lerp(bg, _Light.rgb, .65 * smoothstep(-.007, -.003, edge));
                float4 player = tex2D(_MainTex, saturate(p / .91 + .5));
                return float4(lerp(bg, player.rgb, player.a), alpha) * i.tint;
            }
            ENDCG
        }
    }
}
