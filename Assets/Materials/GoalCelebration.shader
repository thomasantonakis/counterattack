Shader "Counterattack/GoalCelebration"
{
    Properties
    {
        [PerRendererData] _MainTex ("Illustration", 2D) = "white" {}
        _Plain ("Plain kit reference", 2D) = "white" {}
        _PlainOffset ("Reference alignment", Vector) = (0,0,0,0)
        _Shorts ("Shorts", Color) = (0.153,0.169,0.235,1)
        _Pattern ("Vertical, horizontal, Roma", Vector) = (0,0,0,0)
        _Band0 ("Left or top", Color) = (1,1,1,1)
        _Band1 ("Left middle or upper middle", Color) = (0,0,0,1)
        _Band2 ("Centre", Color) = (1,1,1,1)
        _Band3 ("Right middle or lower middle", Color) = (0,0,0,1)
        _Band4 ("Right or bottom", Color) = (1,1,1,1)
        _Bottom ("Lower Roma stripe", Color) = (1,1,1,1)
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
            #pragma target 3.0
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex, _Plain;
            float4 _Pattern, _Band0, _Band1, _Band2, _Band3, _Band4, _Bottom;
            float4 _Body, _Trim, _Stripe, _Shorts, _PlainOffset;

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
                // Coordinates in the cropped artwork, measured from the crown.
                float2 refUV = i.uv + _PlainOffset.xy;
                float x = refUV.x * 1920 - 23;
                float y = 866 - refUV.y * 1080;
                bool first = x < (y<500 ? 686 : 625);
                float3 baseColor = _Body.rgb;
                float3 ink = _Trim.rgb;
                float chest = 390 + 14*smoothstep(230,320,x) - 3*smoothstep(390,450,x) + 6*smoothstep(450,490,x);
                if (_Pattern.x + _Pattern.y > 0)
                {
                    // Three inked stripes and the two intervening spaces.
                    bool vertical = _Pattern.x > 0;
                    float centre = vertical ? (first ? 359 : 844-.37*(y-500)+max(0,420-y)*.17) : (first ? 500 : 546);
                    float d = (vertical ? x : y) - centre;
                    float gap = vertical ? (first ? 52 : 33) : (first ? 71 : 60);
                    baseColor = d<0 ? _Band1.rgb : _Band3.rgb;
                    ink = d < -gap ? _Band0.rgb : d>gap ? _Band4.rgb : _Band2.rgb;
                    if (vertical)
                    {
                        // Trace inside the outer inked stripes so the PNG defines the visible
                        // edge. Joined bands (e.g. Feyenoord) continue across the sleeve.
                        float startX = first
                            ? 278 - 20*smoothstep(265,304,y) - .059*max(0,y-300)
                            : 859 - .59*(y-340) + .47*max(0,y-439) - .29*max(0,y-501)
                              + .16*max(0,y-650) - 5*smoothstep(553,594,y);
                        float endX = first ? 447 + 15*smoothstep(290,325,y) : centre+64;
                        if ((x<startX && any(_Band0.rgb != _Band1.rgb)) ||
                            (x>endX && any(_Band3.rgb != _Band4.rgb))) baseColor = _Body.rgb;
                    }
                }
                else if (_Pattern.z > 0)
                {
                    float middle = first ? chest : 448+.056*(x-840);
                    if (y>middle && y<middle+40 && (first ? x>215 && x<550 : x>760 && x<1020))
                        ink = _Bottom.rgb;
                }
                else if (_Stripe.z > 0)
                {
                    float neck = first ? 270 : 332;
                    float centre = first ? 352+5*sin((y-280)*.016)+8*smoothstep(630,760,y) :
                        918-.36*(y-330)+.23*max(0,y-590)+5*sin((y-320)*.031);
                    float scale = first ? 324 : 278;
                    float u = (x-centre)/scale;
                    float mid = first ? chest : 445+.056*(x-840)+3*sin((x-800)*.04);
                    float v = (y-mid)/scale;
                    float reach = abs(_Stripe.x*_Stripe.y)>.1 && y<450 && mixAmount>.5 ? .87 : .54;
                    if (abs(u)<reach && (y>=neck || mixAmount>.5))
                    {
                        float fold = first ? 1+.075*sin((x-260)*.023) : 1+.07*sin((x-790)*.038);
                        float crease = first ? 3*sin(y*.066)+2*sin(y*.119) : 4*sin(y*.055)+2*sin(y*.113);
                        float dist = abs(_Stripe.x*(u+.55*crease/scale)-_Stripe.y*v);
                        float edge = _Stripe.z*(1+abs(_Stripe.y)*(fold-1));
                        mixAmount = smoothstep(edge-.002,edge+.002,dist);
                    }
                }
                float fabric = smoothstep(4, 17, blue);
                float3 original = src.rgb;
                #ifndef UNITY_COLORSPACE_GAMMA
                    original = GammaToLinearSpace(original);
                    light = GammaToLinearSpace(float3(light,light,light)).r;
                #endif
                // On patterned shirts the stripe and shorts share the same ink.
                // Read the unstriped drawing at the same point to recover the hem.
                float3 refRGB = tex2D(_Plain, refUV).rgb;
                float shorts = step(refUV.y, 150.0 / 1080) *
                    (1 - smoothstep(25, 84, (refRGB.b - refRGB.r) * 255));
                float3 nextRow = tex2D(_Plain, refUV - float2(0,1.0/1080)).rgb;
                if (y>=716 && (nextRow.b-nextRow.r)*255<35) ink = _Shorts.rgb;
                float3 shirt = lerp(ink, baseColor, mixAmount);
                float3 kit = lerp(shirt, _Shorts.rgb, shorts) * light;
                return float4(lerp(original, kit, fabric), src.a);
            }
            ENDCG
        }
    }
}
