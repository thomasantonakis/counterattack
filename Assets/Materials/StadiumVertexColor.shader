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
        [HideInInspector] _CrowdReaction ("Crowd Previous Reaction, Reaction, and Start", Vector) = (0,0,0,0)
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
        float4 _CrowdReaction;

        float AmbientStart(float cluster, float cycle)
        {
            // Rotate the slots and their stagger every cycle. Groups of three
            // occupied seats still rise close together.
            float slot = fmod(cluster * 7.0 + cycle * 3.0, 10.0);
            float offset = fmod(floor(cluster / 10.0) * 11.0 + cycle * 7.0, 17.0);
            return slot * 4.0 + offset * (4.0 / 17.0);
        }

        float4 AmbientPose(float spectator, float clock)
        {
            float cluster = floor(spectator / 3.0);
            float cycle = floor(clock / 40.0);
            float cycleTime = clock - cycle * 40.0;
            float delay = fmod(spectator, 3.0) * 0.13;
            float age = cycleTime - AmbientStart(cluster, cycle) - delay;
            // A late group from the preceding cycle may still be on its feet.
            if (age < 0.0)
            {
                cycle -= 1.0;
                age = cycleTime + 40.0 - AmbientStart(cluster, cycle + 170.0) - delay;
            }
            float duration = 3.0 + fmod(cluster * 13.0 + cycle * 5.0 + 850.0, 17.0) * (2.0 / 16.0);
            if (age < 0.0 || age >= duration) return 0.0;

            float stand = smoothstep(0.0, 0.65, age)
                * (1.0 - smoothstep(duration - 0.7, duration, age));
            float wave = smoothstep(0.45, 1.1, age)
                * (0.62 + 0.25 * sin(age * (5.0 + fmod(spectator, 4.0)) + spectator));
            float gesture = fmod(spectator + cluster + cycle + 170.0, 5.0);
            return float4(stand, gesture < 3.0 ? wave : 0.0, gesture >= 2.0 ? wave : 0.0, 0.0);
        }

        float4 ReactionPose(float reaction, float spectator, float clock, float age)
        {
            if (reaction < 0.5) return AmbientPose(spectator, clock + _CrowdAmbient.y * _CrowdAmbient.z);

            // A shared rank keeps a subset on their feet from a cheer into a lead.
            // Use independently staggered arm motions within the selected group.
            float rank = frac(sin((spectator + _CrowdAmbient.y * _CrowdAmbient.z) * 12.9898) * 43758.5453);
            float variation = frac(sin((spectator + 37.0) * 78.233) * 43758.5453);
            float delay = variation * 0.55;
            float elapsed = max(0.0, age - delay);
            float gesture = fmod(spectator + floor(variation * 17.0), 5.0);
            if (reaction < 1.5)
            {
                if (rank >= 0.60) return 0.0;
                float wave = 0.85 * smoothstep(0.05, 0.8, sin(clock * 2.1 + variation * 6.283));
                return float4(1.0, gesture < 3.0 ? wave : 0.0, gesture >= 2.0 ? wave : 0.0, 0.0);
            }

            if (reaction < 2.5)
            {
                if (rank >= 0.97) return 0.0;
                float wave = 0.78 + 0.22 * sin(clock * (5.0 + 2.0 * variation) + spectator);
                float hopLength = variation < 0.07 ? 0.75 : 0.38;
                float hopAge = elapsed - 0.75;
                float hop = variation < 0.15 && hopAge > 0.0 && hopAge < hopLength
                    ? 0.045 * abs(sin(hopAge * (3.141593 / 0.38))) : 0.0;
                return float4(1.0, gesture < 3.0 ? wave : 0.0, gesture >= 2.0 ? wave : 0.0, hop);
            }

            if (rank >= 0.50) return 0.0;
            float gestureHeight = 0.38 + 0.18 * sin(clock * 2.4 + spectator);
            return float4(1.0, gesture < 2.0 ? gestureHeight : 0.0,
                gesture >= 2.0 ? gestureHeight : 0.0, 0.0);
        }

        float4 AnimatedPose(float spectator)
        {
            float clock = _CrowdAmbient.z > 0.5 ? _Time.y : _CrowdAmbient.y;
            float age = max(0.0, clock - _CrowdReaction.z);
            float4 next = ReactionPose(_CrowdReaction.y, spectator, clock, age);
            if (age >= 1.2 || _CrowdReaction.x == _CrowdReaction.y) return next;

            float delay = fmod(spectator * 7.0, 19.0) * (0.55 / 19.0);
            float blend = smoothstep(delay, delay + 0.65, age);
            float4 previous = ReactionPose(_CrowdReaction.x, spectator, clock, age + 2.0);
            return lerp(previous, next, blend);
        }
        struct Input { fixed4 vertexColor; };
        void vert(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            o.vertexColor = v.color;
            float4 pose = _CrowdPrototypePose;
            if (_CrowdAmbient.x > 0.5 && v.texcoord1.w > 0.5)
                pose = AnimatedPose(v.texcoord.x);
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
