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
        [HideInInspector] _CrowdReaction ("Crowd Reaction Modes and Start Times", Vector) = (0,0,0,0)
        [HideInInspector] _CrowdAwayReaction ("Away Crowd Reaction", Vector) = (0,0,0,0)
        [HideInInspector] _CrowdNeutralReaction ("Neutral Crowd Reaction", Vector) = (0,0,0,0)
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
        float4 _CrowdReaction, _CrowdAwayReaction, _CrowdNeutralReaction;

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

        float JumpHeight(float spectator, float age, float seed)
        {
            // Individual window phases keep launches and landings spread out,
            // even after the initial standing transition.
            float phase = frac(sin((spectator + 9.0) * 29.83 + seed) * 43758.5453) * 1.25;
            float jumpClock = age - 0.55 - phase;
            if (jumpClock <= 0.0) return 0.0;
            float window = floor(jumpClock / 1.25);
            float roll = frac(sin((spectator + 1.0) * 13.41 + window * 71.19 + seed) * 43758.5453);
            if (roll >= 0.32) return 0.0;
            float offset = frac(sin((spectator + 31.0) * 51.27 + window * 19.79 + seed) * 43758.5453);
            float duration = 0.29 + offset * 0.08;
            float takeoff = 0.03 + offset * 0.69;
            float progress = saturate((jumpClock - window * 1.25 - takeoff) / duration);
            float height = 0.063 + (roll / 0.32) * 0.037;
            // Each arc starts and ends with planted feet and leaves time
            // standing before that spectator can jump again.
            return height * (4.0 * progress * (1.0 - progress));
        }

        float4 ReactionPose(float reaction, float spectator, float clock, float age, float started)
        {
            if (reaction < 0.5) return AmbientPose(spectator, clock + _CrowdAmbient.y * _CrowdAmbient.z);

            // A shared rank keeps a subset on their feet from a cheer into a lead.
            // Use independently staggered arm motions within the selected group.
            float rank = frac(sin((spectator + _CrowdAmbient.y * _CrowdAmbient.z) * 12.9898) * 43758.5453);
            float variation = frac(sin((spectator + 37.0) * 78.233) * 43758.5453);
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
                float wave = 0.66 + 0.34 * sin(age * (12.0 + 5.0 * variation) + spectator);
                float jump = JumpHeight(spectator, age, started + _CrowdAmbient.y * _CrowdAmbient.z);
                return float4(1.0, gesture < 3.0 ? wave : 0.0, gesture >= 2.0 ? wave : 0.0, jump);
            }

            if (reaction >= 3.5)
            {
                float foulRank = frac(sin((spectator + 11.0) * 31.31 + started) * 43758.5453);
                if (foulRank >= 0.70) return 0.0;
                float riseStart = variation * 0.15;
                float rise = smoothstep(riseStart, riseStart + 0.28, age);
                float armUp = smoothstep(riseStart + 0.06, riseStart + 0.38, age);
                float sitStart = 1.15 + variation * 0.75;
                float sit = smoothstep(sitStart, sitStart + 0.42, age);
                // Keep one arm raised until the fan starts sitting. The pose
                // blend then lowers the same arm along with the body.
                bool leftArm = foulRank < 0.35;
                return float4(rise * (1.0 - sit), leftArm ? armUp : 0.0,
                    leftArm ? 0.0 : armUp, 0.0);
            }

            if (rank >= 0.90) return 0.0;
            float riseDelay = variation * 0.22;
            float rise = smoothstep(riseDelay, riseDelay + 0.45, age);
            float raise = smoothstep(riseDelay + 0.15, riseDelay + 0.57, age);
            // Everyone brings both hands to their head on the same beat.
            float handsOnHead = smoothstep(0.95, 1.25, age);
            float sitStart = 1.70 + variation * 1.15;
            float sitting = smoothstep(sitStart, sitStart + 0.60, age);
            return float4(rise * (1.0 - sitting), raise, raise, -handsOnHead);
        }

        float4 AnimatedPose(float spectator, float4 reaction)
        {
            float clock = _CrowdAmbient.z > 0.5 ? _Time.y : _CrowdAmbient.y;
            float age = max(0.0, clock - reaction.z);
            float4 next = ReactionPose(reaction.y, spectator, clock, age, reaction.z);
            bool enteringGoal = reaction.y >= 1.5;
            float stagger = enteringGoal ? 0.24 : 0.55;
            float blendDuration = enteringGoal ? 0.34 : 0.65;
            if (age >= stagger + blendDuration || reaction.x == reaction.y) return next;

            float delay = fmod(spectator * 7.0, 19.0) * (stagger / 19.0);
            float blend = smoothstep(delay, delay + blendDuration, age);
            float previousAge = max(0.0, clock - reaction.w);
            float4 previous = ReactionPose(reaction.x, spectator, clock, previousAge, reaction.w);
            return lerp(previous, next, blend);
        }
        float3 UnpackPoseOffset(float packed)
        {
            float upper = floor(packed / 256.0);
            float3 offsets = float3(packed - upper * 256.0, fmod(upper, 256.0), floor(upper / 256.0));
            return (offsets - 128.0) * 0.003;
        }

        struct Input { fixed4 vertexColor; };
        void vert(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            o.vertexColor = v.color;
            // UV0 carries the spectator ID and outfit role. The atlas alpha
            // identifies the spectator's team even on skin and hair vertices.
            float role = v.texcoord.y;
            bool animated = _CrowdAmbient.x > 0.5 && v.texcoord1.x > 1.0;
            bool useTeams = animated && _CrowdAmbient.w > 0.5;
            if (_PaletteEnabled > 0.5 && role > 2.5) o.vertexColor = _SeatColor;
            float side = 1.0;
            if (_PaletteEnabled > 0.5 && role < 2.5 && (role > 0.5 || useTeams))
            {
                fixed4 outfit = tex2Dlod(_OutfitTex, float4((v.texcoord.x + 0.5) / _OutfitWidth,
                    role > 1.5 ? 0.75 : 0.25, 0, 0));
                if (role > 0.5) o.vertexColor = outfit;
                side = outfit.a;
            }

            float4 reaction = _CrowdReaction;
            if (useTeams && side < .75)
                reaction = side < .25 ? _CrowdNeutralReaction : _CrowdAwayReaction;
            float4 pose = animated ? AnimatedPose(v.texcoord.x, reaction) : _CrowdPrototypePose;
            if (v.texcoord1.x > 1.0 && pose.x > 0.0)
            {
                // Three packed offsets in UV1. The raised-arm offset sign
                // encodes the arm, while its magnitude encodes the offset.
                float3 displacement = UnpackPoseOffset(v.texcoord1.x);
                float armCode = v.texcoord1.y;
                float arm = armCode < 0.0 ? pose.y : pose.z;
                if (armCode != 0.0 && arm > 0.0)
                {
                    float3 raised = UnpackPoseOffset(abs(armCode));
                    float3 head = UnpackPoseOffset(v.texcoord1.z);
                    displacement += arm * lerp(raised, head, saturate(-pose.w));
                }
                v.vertex.xyz += pose.x * displacement;
                v.vertex.y += pose.x * max(0.0, pose.w);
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
