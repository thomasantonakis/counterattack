Shader "Counterattack/GoalCelebration"
{
    Properties
    {
        [PerRendererData] _MainTex ("Illustration", 2D) = "white" {}
        _Stripe ("Stripe direction and half width", Vector) = (0,0,0,0)
        _Body ("Shirt", Color) = (0.275,0.361,0.663,1)
        _Trim ("Pattern", Color) = (0.153,0.169,0.235,1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _Body, _Trim, _Stripe;

            float4 frag(v2f_img i) : SV_Target
            {
                // Source textures are raw palette data, even in linear projects.
                float4 src = tex2D(_MainTex, i.uv);
                float3 rgb = src.rgb * 255;
                // Both garments are blue. Blue excess separates #465ca9
                // from #272b3c through folds and antialiased stripe edges.
                float blue = rgb.b - rgb.r;
                float mixAmount = smoothstep(25, 84, blue);
                float light = saturate(rgb.b / lerp(60, 169, mixAmount));
                // Trace each torso in half-resolution, top-down image coordinates.
                // Match Tools/GoalStudio so the preview uses the same stripe geometry.
                if (_Stripe.z > 0)
                {
                    float x = i.uv.x * 960;
                    float y = (1 - i.uv.y) * 540;
                    bool first = x < 310;
                    float neck = first ? 249 : 280;
                    float v = (y - neck) / (first ? 260 : 213);
                    float u = first ? (x - 186 - 5*v)/162 : (x - 471 + 62*v)/139;
                    float hem = first ? 501 + max(0, x-128)*.12 : 485 + max(0, x-380)*.13;
                    float reach = abs(_Stripe.x*_Stripe.y)>.1 && v<.4 && mixAmount>.5 ? .87 : .54;
                    if (abs(u)<reach && (y>=neck || mixAmount>.5) && y<hem)
                    {
                        float dist = abs(_Stripe.x*u - _Stripe.y*(v-.44)*(first ? 1.6 : 1.53));
                        mixAmount = smoothstep(_Stripe.z-.004, _Stripe.z+.004, dist);
                    }
                }
                float fabric = smoothstep(4, 17, blue);
                float3 original = src.rgb;
                #ifndef UNITY_COLORSPACE_GAMMA
                    original = GammaToLinearSpace(original);
                    light = GammaToLinearSpace(float3(light,light,light)).r;
                #endif
                float3 kit = lerp(_Trim.rgb, _Body.rgb, mixAmount) * light;
                return float4(lerp(original, kit, fabric), src.a);
            }
            ENDCG
        }
    }
}
