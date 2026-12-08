#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace CounterAttack.Editor
{
    /// <summary>Authors persistent stadium geometry. No runtime construction or camera-facing images.</summary>
    public static class RoomStadiumEditorTools
    {
        private const string Folder = "Assets/Environment/RoomStadium";
        private const string PrefabPath = Folder + "/RoomStadium.prefab";
        private const int Rows = 14;
        private const int Sections = 32;
        private const int PrototypeSection = StadiumCrowdController.AmbientPrototypeSection;
        private static Renderer ambientPreviewRenderer;
        private static MaterialPropertyBlock ambientPreviewProperties;
        private static double ambientPreviewStarted;
        private static StadiumCrowdReaction animatedPreviewReaction;
        private static readonly string PrototypeSpectators = $"Spectators {PrototypeSection + 1:00}";
        internal static readonly string PrototypeMeshPath =
            Folder + "/Meshes/Lower_Tier_-_14_Rows_" + PrototypeSpectators.Replace(' ', '_') + ".asset";
        private const int RingSegments = 256;
        private const float RowDepth = 0.24f;
        private const float RowRise = 0.105f;
        private const float CoreX = 13f;
        private const float CoreZ = 11.3f;
        private const float Radius = 4.5f;
        private const float StadiumScale = 0.85f;
        private static readonly Color Concrete = new Color(0.37f, 0.39f, 0.41f);
        private static readonly Color Riser = new Color(0.24f, 0.26f, 0.28f);
        private static readonly Color SeatBlue = new Color(0.045f, 0.12f, 0.23f);
        private static readonly Color Metal = new Color(0.24f, 0.29f, 0.33f);
        private static readonly Color[] Clothes = {
            new Color(.035f,.055f,.08f), new Color(.10f,.15f,.22f),
            new Color(.16f,.24f,.35f), new Color(.32f,.36f,.40f),
            new Color(.62f,.64f,.62f), new Color(.74f,.73f,.68f),
            new Color(.16f,.18f,.13f), new Color(.32f,.13f,.10f),
            new Color(.14f,.25f,.43f), new Color(.40f,.30f,.17f)
        };
        private static readonly Color[] Skin = {
            new Color(.67f,.46f,.32f), new Color(.84f,.65f,.48f),
            new Color(.40f,.26f,.18f), new Color(.57f,.36f,.24f)
        };

        [MenuItem("CounterAttack/Room/Realign Stadium Aisles")]
        public static void RealignAisles() => RebuildCrowd();

        [MenuItem("CounterAttack/Room/Refresh Crowd Appearance")]
        public static void RebuildCrowd()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Refresh the stadium crowd in Edit Mode.");
            Material material = AssetDatabase.LoadAssetAtPath<Material>(Folder + "/Stadium.mat");
            if (material == null || AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) == null)
                throw new InvalidOperationException("Build the stadium before realigning its aisles.");

            // Update the existing mesh assets in place. Preserve the scene, prefab
            // overrides, other authoring work, and all mesh GUID references.
            var temporary = new GameObject("Temporary Stadium Aisle Authoring");
            temporary.hideFlags = HideFlags.HideAndDontSave;
            try
            {
                var metadata = new List<StadiumCrowdSection>();
                BuildTier(Container(temporary.transform, "Lower Tier - 14 Rows"), 0f, .12f,
                    material, 1024, out int lowerCount, metadata);
                BuildTier(Container(temporary.transform, "Upper Tier - 14 Rows"),
                    Rows * RowDepth + .85f, .12f + Rows * RowRise + .48f,
                    material, 2048, out int upperCount, metadata);
                foreach (var filter in temporary.GetComponentsInChildren<MeshFilter>())
                    AssetDatabase.SaveAssetIfDirty(filter.sharedMesh);
                var contents = PrefabUtility.LoadPrefabContents(PrefabPath);
                try
                {
                    ConfigureController(contents, metadata);
                    PrefabUtility.SaveAsPrefabAsset(contents, PrefabPath);
                }
                finally { PrefabUtility.UnloadPrefabContents(contents); }
                Debug.Log($"Stadium crowd refreshed: {lowerCount + upperCount:N0} spectators; 4% empty seats; attending crowd 33% long-haired women, 13% bald, 54% short-haired (rounded to whole people per tier). Four skin colours. Scene changes preserved.");
            }
            finally
            {
                Object.DestroyImmediate(temporary);
            }
        }

        [MenuItem("CounterAttack/Room/Bake Stadium Crowd Animation")]
        public static void BakeCrowdAnimation()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Bake crowd animation in Edit Mode.");

            const string lower = "Lower_Tier_-_14_Rows";
            const string upper = "Upper_Tier_-_14_Rows";
            void Bake(string tier, int section, Geometry geometry)
            {
                string path = $"{Folder}/Meshes/{tier}_Spectators_{section + 1:00}.asset";
                Mesh target = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if (target == null)
                    throw new InvalidOperationException($"Build the stadium before baking {path}.");
                geometry.BakeAnimationInto(target);
                AssetDatabase.SaveAssetIfDirty(target);
            }

            BuildTier(null, 0f, .12f, null, 1024, out _, bakeAnimation: (section, geometry) => Bake(lower, section, geometry));
            BuildTier(null, Rows * RowDepth + .85f, .12f + Rows * RowRise + .48f, null, 2048, out _,
                bakeAnimation: (section, geometry) => Bake(upper, section, geometry));
        }

        [MenuItem("CounterAttack/Room/Crowd Prototype/Seated")]
        public static void PreviewSeated() => PreviewPose(Vector4.zero);

        [MenuItem("CounterAttack/Room/Crowd Prototype/Standing")]
        public static void PreviewStanding() => PreviewPose(new Vector4(1, 0, 0, 0));

        [MenuItem("CounterAttack/Room/Crowd Prototype/Left Arm")]
        public static void PreviewLeftArm() => PreviewPose(new Vector4(1, 1, 0, 0));

        [MenuItem("CounterAttack/Room/Crowd Prototype/Right Arm")]
        public static void PreviewRightArm() => PreviewPose(new Vector4(1, 0, 1, 0));

        [MenuItem("CounterAttack/Room/Crowd Prototype/Both Arms and Hop")]
        public static void PreviewHop() => PreviewPose(new Vector4(1, 1, 1, .045f));

        [MenuItem("CounterAttack/Room/Crowd Prototype/Ambient Animation")]
        public static void PreviewAmbient() => PreviewAnimated(StadiumCrowdReaction.Ambient);

        [MenuItem("CounterAttack/Room/Crowd Prototype/Goal Cheer")]
        public static void PreviewCheer() => PreviewAnimated(StadiumCrowdReaction.Cheer);

        [MenuItem("CounterAttack/Room/Crowd Prototype/Shot Disappointment")]
        public static void PreviewDisappointment() => PreviewAnimated(StadiumCrowdReaction.Disappointment);

        [MenuItem("CounterAttack/Room/Crowd Prototype/Leading Supporters")]
        public static void PreviewLeading() => PreviewAnimated(StadiumCrowdReaction.Leading);

        [MenuItem("CounterAttack/Room/Crowd Prototype/Foul Anger")]
        public static void PreviewFoulAnger() => PreviewAnimated(StadiumCrowdReaction.Angry);

        private static void PreviewAnimated(StadiumCrowdReaction reaction)
        {
            Renderer renderer = GetPrototypeRenderer();
            StopAmbientPreview();
            ambientPreviewRenderer = renderer;
            animatedPreviewReaction = reaction;
            ambientPreviewProperties = new MaterialPropertyBlock();
            ambientPreviewStarted = EditorApplication.timeSinceStartup;
            EditorApplication.update += TickAmbientPreview;
            AssemblyReloadEvents.beforeAssemblyReload += StopAmbientPreview;
            TickAmbientPreview();
        }

        private static void TickAmbientPreview()
        {
            if (ambientPreviewRenderer == null || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                StopAmbientPreview();
                return;
            }

            double elapsed = EditorApplication.timeSinceStartup - ambientPreviewStarted;
            float clock = (float)(animatedPreviewReaction is StadiumCrowdReaction.Disappointment or StadiumCrowdReaction.Angry
                ? elapsed % 5.0 : elapsed);
            SetAmbientPreviewClock(clock, true);
            SceneView.RepaintAll();
        }

        private static void StopAmbientPreview()
        {
            EditorApplication.update -= TickAmbientPreview;
            AssemblyReloadEvents.beforeAssemblyReload -= StopAmbientPreview;
            if (ambientPreviewRenderer != null)
                SetAmbientPreviewClock(0f, false);
            ambientPreviewRenderer = null;
            ambientPreviewProperties = null;
        }

        private static void SetAmbientPreviewClock(float clock, bool enabled)
        {
            ambientPreviewRenderer.GetPropertyBlock(ambientPreviewProperties);
            ambientPreviewProperties.SetVector("_CrowdPrototypePose", Vector4.zero);
            ambientPreviewProperties.SetVector(StadiumCrowdController.AmbientId,
                new Vector4(enabled ? 1f : 0f, clock, 0f, 0f));
            bool settlingFoul = animatedPreviewReaction == StadiumCrowdReaction.Angry
                && clock >= StadiumCrowdController.FoulReactionSeconds;
            Vector4 reaction = settlingFoul
                ? new Vector4((float)StadiumCrowdReaction.Angry, 0f, StadiumCrowdController.FoulReactionSeconds, 0f)
                : new Vector4(0f, (float)animatedPreviewReaction, 0f, 0f);
            ambientPreviewProperties.SetVector(StadiumCrowdController.ReactionId, enabled ? reaction : Vector4.zero);
            ambientPreviewRenderer.SetPropertyBlock(ambientPreviewProperties);
        }

        private static void PreviewPose(Vector4 pose)
        {
            Renderer renderer = GetPrototypeRenderer();
            StopAmbientPreview();
            var properties = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(properties);
            properties.SetVector("_CrowdPrototypePose", pose);
            properties.SetVector(StadiumCrowdController.AmbientId, Vector4.zero);
            renderer.SetPropertyBlock(properties);
            SceneView.RepaintAll();
        }

        private static Renderer GetPrototypeRenderer()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Preview the crowd prototype in Edit Mode.");

            var section = GameObject.Find($"StadiumCrowd/Lower Tier - 14 Rows/{PrototypeSpectators}");
            var renderer = section != null ? section.GetComponent<Renderer>() : null;
            if (!StadiumCrowdController.SupportsCrowdAnimation(new StadiumCrowdSection
                { section = PrototypeSection, spectators = renderer }))
                throw new InvalidOperationException("Open Room in Edit Mode and bake stadium crowd animation first.");

            return renderer;
        }

        [MenuItem("CounterAttack/Room/Build Stadium")]
        public static void Build()
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != "Assets/Scenes/Room.unity")
                throw new InvalidOperationException("Open Room in Edit Mode before building its stadium.");
            Shader shader = Shader.Find("CounterAttack/Stadium Vertex Color");
            if (shader == null) throw new InvalidOperationException("Stadium shader has not imported.");
            EnsureFolder(Folder + "/Meshes");
            var existing = GameObject.Find("StadiumCrowd");
            if (existing != null)
            {
                if (PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(existing) != PrefabPath)
                    throw new InvalidOperationException("StadiumCrowd already exists and is not the generated stadium prefab.");
                Undo.DestroyObjectImmediate(existing);
            }

            Material shared = AssetDatabase.LoadAssetAtPath<Material>(Folder + "/Stadium.mat");
            if (shared == null)
            {
                shared = new Material(shader);
                AssetDatabase.CreateAsset(shared, Folder + "/Stadium.mat");
            }
            shared.shader = shader;
            shared.color = Color.white;
            EditorUtility.SetDirty(shared);
            var root = new GameObject("StadiumCrowd");
            root.layer = 2;
            Undo.RegisterCreatedObjectUndo(root, "Build Room stadium");
            var architecture = Container(root.transform, "Architecture");
            var lower = Container(root.transform, "Lower Tier - 14 Rows");
            var upper = Container(root.transform, "Upper Tier - 14 Rows");
            var trim = new Geometry();
            var metadata = new List<StadiumCrowdSection>();

            // Every tier uses exactly the same closed perimeter, row depth and rise.
            BuildTier(lower, 0f, .12f, shared, 1024, out int lowerCount, metadata);
            float upperDepth = Rows * RowDepth + .85f;
            float upperHeight = .12f + Rows * RowRise + .48f;
            BuildTier(upper, upperDepth, upperHeight, shared, 2048, out int upperCount, metadata);
            float outerDepth = upperDepth + Rows * RowDepth;
            float outerHeight = upperHeight + Rows * RowRise;

            var ring = new Geometry();
            RingSurface(ring, Rows * RowDepth, upperDepth, .12f + Rows * RowRise, Concrete);
            RingWall(ring, Rows * RowDepth, .12f + Rows * RowRise, upperHeight, new Color(.13f,.16f,.19f));
            RingWall(ring, outerDepth, .05f, outerHeight + .32f, Riser);
            RingSurface(ring, outerDepth, outerDepth + .25f, outerHeight + .32f, Metal);
            RingWall(ring, -.08f, .06f, .30f, new Color(.13f,.17f,.21f));
            SaveGeometry("Concourse and Bowl Walls", ring, architecture, shared);

            // Rings of handrails and regularly spaced upright supports.
            for (int i = 0; i < RingSegments; i++)
            {
                float t = i / (float)RingSegments, next = (i + 1f) / RingSegments;
                trim.Beam(Point(t, -.06f, .42f), Point(next, -.06f, .42f), .018f, Metal);
                trim.Beam(Point(t, Rows * RowDepth + .03f, upperHeight + .10f),
                    Point(next, Rows * RowDepth + .03f, upperHeight + .10f), .018f, Metal);
                if (i % 2 == 0)
                {
                    trim.Beam(Point(t,-.06f,.12f), Point(t,-.06f,.42f), .017f, Metal);
                    trim.Beam(Point(t,Rows*RowDepth+.03f,upperHeight-.35f),
                        Point(t,Rows*RowDepth+.03f,upperHeight+.10f), .017f, Metal);
                }
            }
            SaveGeometry("Perimeter and Concourse Railings", trim, architecture, shared);

            var apron = new Geometry();
            // Four disjoint rectangles leave pitch geometry and red action labels exposed.
            Color asphalt = new Color(.16f,.18f,.20f);
            apron.Box(new Vector3(0,-.025f,14.1f), new Vector3(27.5f,.14f,5.9f), asphalt);
            apron.Box(new Vector3(0,-.025f,-14.1f), new Vector3(27.5f,.14f,5.9f), asphalt);
            apron.Box(new Vector3(-15.7f,-.025f,0), new Vector3(3.9f,.14f,34.1f), asphalt);
            apron.Box(new Vector3(15.7f,-.025f,0), new Vector3(3.9f,.14f,34.1f), asphalt);
            var apronRenderer = SaveGeometry("Pitch Perimeter Apron", apron, architecture, shared);
            // Tighten the bowl while preserving the apron opening around the pitch.
            root.transform.localScale = Vector3.one * StadiumScale;
            apronRenderer.transform.localScale = Vector3.one / StadiumScale;

            // Recolour only the existing blocker material; keep colliders/scripts untouched.
            Material blocker = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Generated/OutOfBoundsBlocker.mat");
            if (blocker != null)
            {
                Undo.RecordObject(blocker, "Stadium apron colour");
                blocker.color = asphalt;
                EditorUtility.SetDirty(blocker);
            }
            ConfigureController(root, metadata);
            PrefabUtility.SaveAsPrefabAssetAndConnect(root, PrefabPath, InteractionMode.AutomatedAction);
            EditorSceneManager.MarkSceneDirty(scene);
            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"Room stadium authored: {lowerCount + upperCount:N0} seated spectators, two continuous {Rows}-row tiers, {Sections} sections per tier. All geometry saved in {PrefabPath}.");
        }

        private static void ConfigureController(GameObject root, List<StadiumCrowdSection> metadata)
        {
            foreach (var section in metadata)
            {
                string seatPath = section.seats.transform.parent.name + "/" + section.seats.name;
                string crowdPath = section.spectators.transform.parent.name + "/" + section.spectators.name;
                section.seats = root.transform.Find(seatPath).GetComponent<Renderer>();
                section.spectators = root.transform.Find(crowdPath).GetComponent<Renderer>();
            }
            var controller = root.GetComponent<StadiumCrowdController>();
            if (controller == null) controller = root.AddComponent<StadiumCrowdController>();
            controller.Configure(metadata.ToArray());
            EditorUtility.SetDirty(controller);
        }

        private static void BuildTier(Transform parent, float depth, float height, Material mat, int seed, out int population,
            List<StadiumCrowdSection> metadata = null, Action<int, Geometry> bakeAnimation = null)
        {
            var structure = new Geometry();
            for (int row = 0; row < Rows; row++)
            {
                float d = depth + row * RowDepth, h = height + row * RowRise;
                RingSurface(structure, d, d + RowDepth, h, Concrete);
                RingWall(structure, d + RowDepth, h, h + RowRise, Riser);
            }
            if (bakeAnimation == null)
                SaveGeometry(parent.name + " Concrete", structure, parent, mat);
            population = 0;
            var rng = new System.Random(seed);
            int capacity = 0;
            for (int section = 0; section < Sections; section++)
                for (int row = 0; row < Rows; row++)
                    capacity += SeatSlots(section, depth + (row + .55f) * RowDepth);
            // Exact tier-wide quotas, shuffled independently of spectator geometry.
            // Women are counted only among attendees, never among empty seats.
            int[] occupancy = StadiumCrowdController.AllocateAndShuffle(capacity, new[] {96, 4}, rng);
            int attendance = 0;
            foreach (int category in occupancy) if (category == 0) attendance++;
            int[] hairstyles = StadiumCrowdController.AllocateAndShuffle(attendance, new[] {33, 13, 54}, rng);
            int seatIndex = 0;
            for (int section = 0; section < Sections; section++)
            {
                var people = new Geometry(bakePoses: true);
                var seats = new Geometry();
                var tops = new List<Color32>();
                var trousers = new List<Color32>();
                seats.PartData = new Vector2(0, 3);
                for (int row = 0; row < Rows; row++)
                {
                    float d = depth + (row + .55f) * RowDepth;
                    float h = height + row * RowRise;
                    // Six straight sections and two corner sections per side. Their
                    // boundaries stay at fixed coordinates/angles through both tiers.
                    float sectionLength = SectionLength(section, d);
                    const float aisleWidth = .38f;
                    float usableLength = sectionLength - aisleWidth;
                    int slots = SeatSlots(section, d);
                    for (int slot = 0; slot < slots; slot++)
                    {
                        // Equal half-aisles on each boundary, identical on every
                        // straight row, rather than dropping unequal end seats.
                        float fraction = (aisleWidth * .5f + (slot + .5f) * usableLength / slots) / sectionLength;
                        float t = (section + fraction) / Sections;
                        Vector3 p = Point(t,d,h);
                        Vector3 inward = -Outward(t,d);
                        Quaternion q = Quaternion.LookRotation(inward,Vector3.up);
                        if (bakeAnimation == null)
                        {
                            seats.Box(p + Vector3.up * .10f, new Vector3(.12f,.025f,.12f), SeatBlue, q);
                            seats.Box(p + Vector3.up * .18f - inward*.052f,new Vector3(.12f,.14f,.025f),SeatBlue,q);
                        }
                        if (occupancy[seatIndex++] != 0) continue;
                        Spectator(people, p, q, rng, tops, trousers, hairstyles[population]);
                        population++;
                    }
                }
                if (bakeAnimation != null)
                {
                    bakeAnimation(section, people);
                    continue;
                }

                var seatRenderer = SaveGeometry($"Seats {section+1:00}", seats, parent, mat);
                var crowdRenderer = SaveGeometry($"Spectators {section+1:00}", people, parent, mat, false);
                metadata?.Add(new StadiumCrowdSection {
                    section = section, upperTier = depth > 0,
                    seats = seatRenderer, spectators = crowdRenderer,
                    neutralTops = tops.ToArray(), neutralTrousers = trousers.ToArray()
                });
            }
        }

        private static int SeatSlots(int section, float depth) =>
            Mathf.Max(1, Mathf.FloorToInt((SectionLength(section, depth) - .38f) / .17f));

        private static void Spectator(Geometry mesh, Vector3 p, Quaternion q, System.Random rng,
            List<Color32> tops, List<Color32> pants, int hairstyle)
        {
            float scale = .90f + (float)rng.NextDouble() * .18f;
            Color shirt = Clothes[rng.Next(Clothes.Length)];
            Color skin = Skin[rng.Next(Skin.Length)];
            Color trousers = Clothes[rng.Next(4)];
            int id = tops.Count;
            tops.Add(shirt); pants.Add(trousers);
            // A seated body is about .35 units tall; a standing adult would be .45–.47.
            Vector3 P(float x,float y,float z) => p + q * (new Vector3(x,y,z) * scale);
            int bodyStart = mesh.VertexCount;
            mesh.PartData = new Vector2(id, 1);
            mesh.Ellipsoid(P(0,.225f,0), new Vector3(.061f,.092f,.039f)*scale,shirt,q);
            mesh.PartData = new Vector2(id, 0);
            mesh.Ellipsoid(P(0,.335f,.006f),new Vector3(.028f,.035f,.029f)*scale,skin,q);
            Color hair = rng.NextDouble() < .20 ? new Color(.43f,.40f,.34f) : new Color(.055f,.043f,.035f);
            // 0: long-haired woman, 1: bald, 2: short hair. Hair stays in
            // the neutral vertex-colour role so team palettes never recolour it.
            if (hairstyle != 1)
                mesh.Ellipsoid(P(0,.355f,.002f),new Vector3(.029f,.019f,.029f)*scale,hair,q);
            if (hairstyle == 0)
            {
                // Shoulder-length back and side locks leave the face exposed
                // toward +Z (the pitch) and read clearly from behind the stands.
                mesh.Ellipsoid(P(0,.310f,-.019f),new Vector3(.032f,.061f,.019f)*scale,hair,q);
                foreach (float side in new[] {-1f, 1f})
                    mesh.Ellipsoid(P(side*.026f,.311f,.003f),new Vector3(.012f,.055f,.025f)*scale,hair,q);
            }
            Vector3 rise = q * (new Vector3(0, .11f, .075f) * scale);
            mesh.RecordPose(bodyStart, rise);
            foreach (float side in new[] {-1f,1f})
            {
                mesh.PartData = new Vector2(id, 2);
                Vector3 hip = P(side*.03f,.145f,.015f);
                Vector3 knee = P(side*.035f,.13f,.095f);
                Vector3 ankle = P(side*.035f,.035f,.11f);
                Vector3 standingKnee = P(side*.035f,.145f,.108f);
                mesh.PosedBeam(hip, knee, hip + rise, standingKnee, .042f*scale, trousers);
                mesh.PosedBeam(knee, ankle, standingKnee, ankle, .032f*scale, trousers);
                mesh.PartData = new Vector2(id, 0);
                mesh.Box(P(side*.035f,.022f,.125f),new Vector3(.035f,.025f,.055f)*scale,new Color(.035f,.035f,.037f),q);
                mesh.PartData = new Vector2(id, 1);
                Vector3 shoulder = P(side*.052f,.265f,.002f);
                Vector3 elbow = P(side*.068f,.19f,.045f);
                Vector3 wrist = P(side*.037f,.165f,.082f);
                Vector3 raisedElbow = P(side*.105f,.317f,.028f) + rise;
                Vector3 raisedWrist = P(side*.117f,.376f,.066f) + rise;
                Vector3 headPoseElbow = P(side*.081f,.321f,.026f) + rise;
                Vector3 headPoseWrist = P(side*.023f,.363f,.022f) + rise;
                float arm = side < 0f ? 1f : 2f;
                mesh.PosedBeam(shoulder, elbow, shoulder + rise, elbow + rise,
                    .026f*scale, shirt, arm, shoulder + rise, raisedElbow, shoulder + rise, headPoseElbow);
                mesh.PosedBeam(elbow, wrist, elbow + rise, wrist + rise,
                    .023f*scale, shirt, arm, raisedElbow, raisedWrist, headPoseElbow, headPoseWrist);
            }
        }

        // Anchor each straight aisle to a fixed X/Z coordinate, not a fraction of
        // each row's growing circumference (which made the old aisles diagonal).
        // Rounded corners use fixed radial angles and share their end normals
        // with the adjoining straight stands.
        private static Vector3 Point(float t,float depth,float y)
        {
            float r = Radius + depth;
            float section = Mathf.Repeat(t, 1f) * Sections;
            int side = Mathf.FloorToInt(section / 8f);
            float withinSide = section - side * 8f;
            Vector2 result;
            if (withinSide < 6f)
            {
                float fraction = withinSide / 6f;
                result = side switch {
                    0 => new Vector2(Mathf.Lerp(-CoreX,CoreX,fraction),CoreZ+r),
                    1 => new Vector2(CoreX+r,Mathf.Lerp(CoreZ,-CoreZ,fraction)),
                    2 => new Vector2(Mathf.Lerp(CoreX,-CoreX,fraction),-CoreZ-r),
                    _ => new Vector2(-CoreX-r,Mathf.Lerp(-CoreZ,CoreZ,fraction))
                };
            }
            else
            {
                float angle = (90f - side * 90f - (withinSide - 6f) * 45f) * Mathf.Deg2Rad;
                Vector2 center = side switch {
                    0=>new Vector2(CoreX,CoreZ),1=>new Vector2(CoreX,-CoreZ),
                    2=>new Vector2(-CoreX,-CoreZ),_=>new Vector2(-CoreX,CoreZ)
                };
                result = center + new Vector2(Mathf.Cos(angle),Mathf.Sin(angle)) * r;
            }
            return new Vector3(result.x,y,result.y);
        }

        private static float SectionLength(int section, float depth)
        {
            int side = section / 8;
            return section % 8 < 6
                ? (side % 2 == 0 ? CoreX * 2f : CoreZ * 2f) / 6f
                : (Radius + depth) * Mathf.PI * .25f;
        }

        private static Vector3 Outward(float t,float depth)
        {
            Vector3 p=Point(t,depth,0);
            return new Vector3(p.x-Mathf.Clamp(p.x,-CoreX,CoreX),0,p.z-Mathf.Clamp(p.z,-CoreZ,CoreZ)).normalized;
        }

        private static void RingSurface(Geometry mesh,float a,float b,float y,Color color)
        {
            for(int i=0;i<RingSegments;i++)
            {
                float t=i/(float)RingSegments, n=(i+1f)/RingSegments;
                mesh.Quad(Point(t,a,y),Point(t,b,y),Point(n,b,y),Point(n,a,y),color);
            }
        }
        private static void RingWall(Geometry mesh,float d,float a,float b,Color color)
        {
            for(int i=0;i<RingSegments;i++)
            {
                float t=i/(float)RingSegments,n=(i+1f)/RingSegments;
                mesh.Quad(Point(t,d,a),Point(n,d,a),Point(n,d,b),Point(t,d,b),color);
                mesh.Quad(Point(t,d,b),Point(n,d,b),Point(n,d,a),Point(t,d,a),color);
            }
        }
        private static Transform Container(Transform parent,string name)
        {
            var go=new GameObject(name); go.layer=2; go.transform.SetParent(parent,false); return go.transform;
        }
        private static MeshRenderer SaveGeometry(string name,Geometry data,Transform parent,Material material,bool shadows=true)
        {
            string key=parent.name.Replace(" ","_")+"_"+name.Replace(" ","_");
            string path=Folder+"/Meshes/"+key+".asset";
            Mesh created=data.ToMesh(key);
            Mesh asset=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(asset==null) { AssetDatabase.CreateAsset(created,path); asset=created; }
            else
            {
                // CopySerialized updates CPU serialization but can leave the live
                // native vertex/index streams stale. Use the Mesh API so existing
                // prefab instances immediately render new geometry and UV roles.
                asset.Clear();
                asset.name = key;
                asset.indexFormat = created.indexFormat;
                asset.vertices = created.vertices;
                asset.normals = created.normals;
                asset.colors32 = created.colors32;
                asset.uv = created.uv;
                var poseData = new List<Vector3>();
                created.GetUVs(1, poseData);
                asset.SetUVs(1, poseData);
                asset.triangles = created.triangles;
                asset.bounds = created.bounds;
                asset.UploadMeshData(false);
                Object.DestroyImmediate(created);
                EditorUtility.SetDirty(asset);
            }
            var go=Container(parent,name).gameObject;
            go.AddComponent<MeshFilter>().sharedMesh=asset;
            var renderer=go.AddComponent<MeshRenderer>(); renderer.sharedMaterial=material;
            renderer.shadowCastingMode=shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            renderer.receiveShadows=true;
            return renderer;
        }
        private static void EnsureFolder(string path)
        {
            if(AssetDatabase.IsValidFolder(path)) return;
            int split=path.LastIndexOf('/'); string parent=path.Substring(0,split);
            EnsureFolder(parent); AssetDatabase.CreateFolder(parent,path.Substring(split+1));
        }

        // A Float32 stores three 8-bit signed offsets exactly. Using one UV
        // channel for all three poses keeps the extra mesh data to 12 bytes per vertex.
        private const float PoseOffsetStep = .003f;
        private static float PackPoseOffset(Vector3 delta)
        {
            int x = Mathf.RoundToInt(delta.x / PoseOffsetStep) + 128;
            int y = Mathf.RoundToInt(delta.y / PoseOffsetStep) + 128;
            int z = Mathf.RoundToInt(delta.z / PoseOffsetStep) + 128;
            if ((uint)x > 255 || (uint)y > 255 || (uint)z > 255)
                throw new InvalidOperationException($"Crowd pose offset is out of range: {delta}.");
            return x + (y << 8) + (z << 16);
        }

        internal static Vector3 UnpackPoseOffset(float packed)
        {
            int bits = (int)Mathf.Abs(packed);
            return new Vector3((bits & 255) - 128, ((bits >> 8) & 255) - 128, ((bits >> 16) & 255) - 128)
                * PoseOffsetStep;
        }

        private sealed class Geometry
        {
            private readonly List<Vector3> vertices=new();
            private readonly List<int> triangles=new();
            private readonly List<Color32> colors=new();
            private readonly List<Vector2> partData=new();
            private readonly List<Vector3> poseData;

            public Geometry(bool bakePoses = false)
            {
                if (!bakePoses) return;
                poseData = new List<Vector3>();
            }

            public int VertexCount => vertices.Count;
            public Vector2 PartData { get; set; }

            public void RecordPose(int start, Vector3 rise)
            {
                if (poseData == null) return;
                FillStationaryVertices(start);
                float standing = PackPoseOffset(rise);
                for (int i = start; i < vertices.Count; i++)
                    poseData.Add(new Vector3(standing, 0f, 0f));
            }

            public void PosedBeam(Vector3 a, Vector3 b, Vector3 standingA, Vector3 standingB,
                float width, Color color, float arm = 0f, Vector3 raisedA = default, Vector3 raisedB = default,
                Vector3 headPoseA = default, Vector3 headPoseB = default)
            {
                int start = VertexCount;
                Beam(a, b, width, color);
                if (poseData == null) return;

                FillStationaryVertices(start);
                Quaternion seatedRotation = Quaternion.FromToRotation(Vector3.up, b - a);
                Quaternion standingRotation = Quaternion.FromToRotation(Vector3.up, standingB - standingA);
                Quaternion raisedRotation = Quaternion.FromToRotation(Vector3.up, raisedB - raisedA);
                Quaternion headPoseRotation = Quaternion.FromToRotation(Vector3.up, headPoseB - headPoseA);
                Vector3 center = (a + b) * .5f;
                float length = Vector3.Distance(a, b);
                for (int i = start; i < VertexCount; i++)
                {
                    Vector3 local = Quaternion.Inverse(seatedRotation) * (vertices[i] - center);
                    local.y /= length;
                    Vector3 standing = PositionInBeam(local, standingA, standingB, standingRotation);
                    Vector3 standDelta = standing - vertices[i];
                    Vector3 armDelta = arm == 0f ? Vector3.zero
                        : PositionInBeam(local, raisedA, raisedB, raisedRotation) - standing;
                    float standingOffset = PackPoseOffset(standDelta);
                    float raisedOffset = arm == 0f ? 0f : PackPoseOffset(armDelta) * (arm == 1f ? -1f : 1f);
                    float headOffset = arm == 0f ? 0f
                        : PackPoseOffset(PositionInBeam(local, headPoseA, headPoseB, headPoseRotation) - standing);
                    poseData.Add(new Vector3(standingOffset, raisedOffset, headOffset));
                }
            }

            private static Vector3 PositionInBeam(Vector3 local, Vector3 a, Vector3 b, Quaternion rotation)
            {
                local.y *= Vector3.Distance(a, b);
                return (a + b) * .5f + rotation * local;
            }

            private void FillStationaryVertices(int end)
            {
                var stationary = new Vector3(PackPoseOffset(Vector3.zero), 0f, 0f);
                while (poseData.Count < end)
                    poseData.Add(stationary);
            }

            public void BakeAnimationInto(Mesh target)
            {
                var oldRoles = new List<Vector2>();
                target.GetUVs(0, oldRoles);
                if (!vertices.ToArray().AsSpan().SequenceEqual(target.vertices)
                    || !partData.ToArray().AsSpan().SequenceEqual(oldRoles.ToArray()))
                    throw new InvalidOperationException($"Regenerated vertices or outfits do not match {target.name}.");

                ApplyPoseData(target);
                EditorUtility.SetDirty(target);
            }

            private void ApplyPoseData(Mesh mesh)
            {
                if (poseData == null) return;
                FillStationaryVertices(VertexCount);
                mesh.SetUVs(1, poseData);
                // Replace the prototype's previous, uncompressed channels.
                mesh.SetUVs(2, Array.Empty<Vector4>());
                mesh.SetUVs(3, Array.Empty<Vector4>());
                // Allow the complete standing, arm raise and hop inside the section bounds.
                mesh.RecalculateBounds();
                Bounds bounds = mesh.bounds;
                bounds.Expand(.66f);
                mesh.bounds = bounds;
            }
            public void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color color)
            {
                int i=vertices.Count; vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
                for(int j=0;j<4;j++) { colors.Add(color); partData.Add(PartData); }
                triangles.AddRange(new[]{i,i+1,i+2,i,i+2,i+3});
            }
            public void Box(Vector3 p,Vector3 size,Color color,Quaternion? rotation=null)
            {
                Quaternion q=rotation??Quaternion.identity; Vector3 h=size*.5f;
                Vector3 V(float x,float y,float z)=>p+q*Vector3.Scale(h,new Vector3(x,y,z));
                int start=vertices.Count;
                vertices.AddRange(new[]{V(-1,-1,-1),V(1,-1,-1),V(1,-1,1),V(-1,-1,1),
                    V(-1,1,-1),V(1,1,-1),V(1,1,1),V(-1,1,1)});
                for(int j=0;j<8;j++) { colors.Add(color); partData.Add(PartData); }
                int[] faces={4,7,6,4,6,5,3,0,1,3,1,2,0,4,5,0,5,1,2,6,7,2,7,3,3,7,4,3,4,0,1,5,6,1,6,2};
                foreach(int i in faces) triangles.Add(start+i);
            }
            public void Beam(Vector3 a,Vector3 b,float width,Color color)
            {
                Vector3 d=b-a;
                Box((a+b)*.5f,new Vector3(width,d.magnitude,width),color,Quaternion.FromToRotation(Vector3.up,d));
            }
            public void Ellipsoid(Vector3 p,Vector3 scale,Color color,Quaternion rotation)
            {
                const int slices=6, rings=3;
                Vector3 V(int x,int y)
                {
                    float a=x*Mathf.PI*2/slices,b=-Mathf.PI*.5f+y*Mathf.PI/rings;
                    return p+rotation*Vector3.Scale(scale,new Vector3(Mathf.Cos(a)*Mathf.Cos(b),Mathf.Sin(b),Mathf.Sin(a)*Mathf.Cos(b)));
                }
                int start=vertices.Count;
                for(int y=0;y<=rings;y++) for(int x=0;x<=slices;x++)
                { vertices.Add(V(x,y)); colors.Add(color); partData.Add(PartData); }
                for(int y=0;y<rings;y++) for(int x=0;x<slices;x++)
                {
                    int a=start+y*(slices+1)+x,b=a+slices+1;
                    triangles.AddRange(new[]{a,b,b+1,a,b+1,a+1});
                }
            }
            public Mesh ToMesh(string name)
            {
                var mesh=new Mesh {name=name,indexFormat=vertices.Count>65535 ? IndexFormat.UInt32:IndexFormat.UInt16};
                mesh.SetVertices(vertices); mesh.SetColors(colors); mesh.SetUVs(0,partData); mesh.SetTriangles(triangles,0);
                mesh.RecalculateNormals(); mesh.RecalculateBounds();
                ApplyPoseData(mesh);
                return mesh;
            }
        }
    }
}
#endif
