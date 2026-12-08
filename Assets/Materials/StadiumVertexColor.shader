Shader "CounterAttack/Stadium Vertex Color"
{
    Properties
    {
        _Color ("Tint", Color) = (1,1,1,1)
        _PaletteEnabled ("Use Match Colours", Float) = 0
        _SeatColor ("Seat Colour", Color) = (1,1,1,1)
        _OutfitTex ("Spectator Outfits", 2D) = "white" {}
        [HideInInspector] _CrowdPrototypePose ("Crowd Prototype Pose", Vector) = (0,0,0,0)
        [HideInInspector] _CrowdAmbient ("Crowd Ambient Mode and Clock", Vector) = (0,0,0,0)
        _OutfitWidth ("Outfit Texture Width", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 150
        CGPROGRAM
        #pragma surface surf Lambert vertex:vert fullforwardshadows addshadow
        #pragma target 3.0
        fixed4 _Color;
        fixed4 _SeatColor;
        float _PaletteEnabled, _OutfitWidth;
        sampler2D _OutfitTex;
        float4 _CrowdPrototypePose;
        float4 _CrowdAmbient;

        float4 AmbientPose(float spectator, float clock)
        {
            // Each cluster contains three consecutive occupied seats. Ten four-second
            // slots spread neighboring clusters across a forty-second cycle.
            float cluster = floor(spectator / 3.0);
            float slot = fmod(cluster * 7.0, 10.0);
            float offset = fmod(floor(cluster / 10.0) * 11.0, 17.0) * (4.0 / 17.0);
            float delay = fmod(spectator, 3.0) * 0.13;
            float age = clock - (slot * 4.0 + offset + delay);
            age -= 40.0 * floor(age / 40.0);
            float duration = 3.0 + fmod(cluster * 13.0, 17.0) * (2.0 / 16.0);
            if (age >= duration) return 0.0;

            float stand = smoothstep(0.0, 0.65, age)
                * (1.0 - smoothstep(duration - 0.7, duration, age));
            float wave = smoothstep(0.45, 1.1, age)
                * (0.62 + 0.25 * sin(age * (5.0 + fmod(spectator, 4.0)) + spectator));
            float gesture = fmod(spectator + cluster, 5.0);
            return float4(stand, gesture < 3.0 ? wave : 0.0, gesture >= 2.0 ? wave : 0.0, 0.0);
        }
        struct Input { fixed4 vertexColor; };
        void vert(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            o.vertexColor = v.color;
            float4 pose = _CrowdPrototypePose;
            if (_CrowdAmbient.x > 0.5 && v.texcoord1.w > 0.5)
                pose = AmbientPose(v.texcoord.x, _CrowdAmbient.y + _Time.y * _CrowdAmbient.z);
            if (v.texcoord1.w > 0.5 && pose.x > 0.0)
            {
                // UV1 stores the seated-to-standing offset. UV2 stores the
                // standing-to-raised offset, with 1 for left and 2 for right.
                float arm = v.texcoord2.w > 1.5 ? pose.z
                    : (v.texcoord2.w > 0.5 ? pose.y : 0.0);
                v.vertex.xyz += pose.x * (v.texcoord1.xyz + arm * v.texcoord2.xyz);
                v.vertex.y += pose.x * pose.w;
            }
            // Authored UV0: x = spectator index, y = body-part role.
            // Resolve only at vertices; shared scene meshes remain unchanged.
            if (_PaletteEnabled > 0.5)
            {
                if (v.texcoord.y > 2.5) o.vertexColor = _SeatColor;
                else if (v.texcoord.y > 0.5)
                    o.vertexColor = tex2Dlod(_OutfitTex, float4((v.texcoord.x + 0.5) / _OutfitWidth,
                        v.texcoord.y > 1.5 ? 0.75 : 0.25, 0, 0));
            }
        }
        void surf(Input IN, inout SurfaceOutput o)
        {
            o.Albedo = IN.vertexColor.rgb * _Color.rgb;
            o.Alpha = 1;
        }
        ENDCG
    }
    Fallback "Diffuse"
}
