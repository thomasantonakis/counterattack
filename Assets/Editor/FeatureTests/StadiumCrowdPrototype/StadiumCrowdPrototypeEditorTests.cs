using System.Collections.Generic;
using CounterAttack.Editor;
using CounterAttack.Online;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

[Category("StadiumCrowdPrototype")]
public sealed class StadiumCrowdPrototypeEditorTests
{
    [Test]
    public void BothStadiumTiersHavePackedPosesOnEverySpectatorSection()
    {
        const string stadiumPath = "Assets/Environment/RoomStadium/RoomStadium.prefab";
        GameObject stadium = AssetDatabase.LoadAssetAtPath<GameObject>(stadiumPath);
        Assert.That(stadium, Is.Not.Null);
        var controller = stadium.GetComponent<StadiumCrowdController>();
        Assert.That(controller, Is.Not.Null);
        int lower = 0, upper = 0;
        foreach (var section in controller.Sections)
        {
            Assert.That(StadiumCrowdController.SupportsCrowdAnimation(section), Is.True, section.spectators.name);
            Mesh mesh = section.spectators.GetComponent<MeshFilter>().sharedMesh;
            Assert.That(mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord2), Is.False);
            Assert.That(mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord3), Is.False);
            if (section.upperTier) upper++; else lower++;
        }

        Assert.That(lower, Is.EqualTo(32));
        Assert.That(upper, Is.EqualTo(32));
    }

    [Test]
    public void AuthoredSectionHasPlantedFeetIndependentArmsAndRoomToHop()
    {
        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(RoomStadiumEditorTools.PrototypeMeshPath);
        Assert.That(mesh, Is.Not.Null);
        var poses = new List<Vector3>();
        var outfitRoles = new List<Vector2>();
        mesh.GetUVs(0, outfitRoles);
        mesh.GetUVs(1, poses);
        Assert.That(poses.Count, Is.EqualTo(mesh.vertexCount));
        Assert.That(outfitRoles.Count, Is.EqualTo(mesh.vertexCount));

        var left = new HashSet<int>();
        var right = new HashSet<int>();
        var planted = new HashSet<int>();
        Vector3[] vertices = mesh.vertices;
        for (int i = 0; i < vertices.Length; i++)
        {
            int id = (int)outfitRoles[i].x;
            Vector3 stand = RoomStadiumEditorTools.UnpackPoseOffset(poses[i].x);
            float arm = poses[i].y;
            Vector3 raise = arm == 0f ? Vector3.zero : RoomStadiumEditorTools.UnpackPoseOffset(arm);
            Vector3 head = arm == 0f ? Vector3.zero : RoomStadiumEditorTools.UnpackPoseOffset(poses[i].z);
            if (stand == Vector3.zero) planted.Add(id);
            if (arm < 0f && raise.y > .05f) left.Add(id);
            if (arm > 0f && raise.y > .05f) right.Add(id);
            if (arm != 0f && head.y > .05f) Assert.That(head, Is.Not.EqualTo(raise));
            if (!mesh.bounds.Contains(vertices[i] + stand + head)
                || !mesh.bounds.Contains(vertices[i] + stand + raise + Vector3.up * .10f))
                Assert.Fail($"Pose data or bounds are invalid at vertex {i}.");
        }

        Assert.That(planted, Is.Not.Empty);
        Assert.That(left, Is.EquivalentTo(planted));
        Assert.That(right, Is.EquivalentTo(planted));
    }

    [TestCase(true, true, 1, 2, StadiumCrowdReaction.Cheer)]
    [TestCase(false, false, 1, 1, StadiumCrowdReaction.Cheer)]
    [TestCase(false, true, 1, 2, StadiumCrowdReaction.Ambient)]
    [TestCase(true, false, 2, 1, StadiumCrowdReaction.Ambient)]
    [TestCase(true, null, 2, 1, StadiumCrowdReaction.Leading)]
    [TestCase(false, null, 1, 2, StadiumCrowdReaction.Leading)]
    [TestCase(false, null, 2, 1, StadiumCrowdReaction.Ambient)]
    [TestCase(true, null, 1, 1, StadiumCrowdReaction.Ambient)]
    [TestCase(false, null, 1, 1, StadiumCrowdReaction.Ambient)]
    public void PicksReactionFromCreditedTeamDuringGoalAndScoreAfterCleanup(
        bool supportersHome, bool? creditedHome, int homeGoals, int awayGoals, StadiumCrowdReaction expected)
    {
        Assert.That(StadiumCrowdController.ResolveReaction(supportersHome, creditedHome, homeGoals, awayGoals),
            Is.EqualTo(expected));
    }

    [Test]
    public void GuestRetainsTheCreditedTeamDuringGoalReturnAndClearsOnCleanup()
    {
        var publication = new OnlineGroundPassState
        {
            goalMotion = true,
            stage = "goal.resolving",
            instruction = new OnlineInstructionObservation { owner = "Away" }
        };
        bool? creditedHome = MatchManager.ResolveOnlineReplicaGoalTeam(publication, null);
        Assert.That(creditedHome, Is.False);

        publication.stage = "blocked";
        publication.instruction.owner = "Home";
        creditedHome = MatchManager.ResolveOnlineReplicaGoalTeam(publication, creditedHome);
        Assert.That(creditedHome, Is.False);

        publication.goalMotion = false;
        Assert.That(MatchManager.ResolveOnlineReplicaGoalTeam(publication, creditedHome), Is.Null);
    }

    [Test]
    public void AmbientShaderRotatesTheActiveSpectatorsBetweenCycles()
    {
        using var section = new CrowdRender();
        Color32[] seated = section.Render(clock: null);
        Color32[] first = section.Render(2f);
        Color32[] later = section.Render(14f);
        Color32[] nextCycle = section.Render(42f);

        Assert.That(ChangedPixels(seated, first), Is.GreaterThan(25));
        Assert.That(ChangedPixels(seated, later), Is.GreaterThan(25));
        Assert.That(ChangedPixels(first, later), Is.GreaterThan(25));
        Assert.That(ChangedPixels(first, nextCycle), Is.GreaterThan(25));
        Assert.That(ChangedPixels(first, section.Render(2f)), Is.LessThan(10));
    }

    [Test]
    public void GoalShaderBlendsIntoReactionAndSettlesIntoTheLeadingPose()
    {
        using var section = new CrowdRender();
        const float clock = 4f;
        const StadiumCrowdReaction ambient = StadiumCrowdReaction.Ambient;
        const StadiumCrowdReaction cheer = StadiumCrowdReaction.Cheer;
        const StadiumCrowdReaction leading = StadiumCrowdReaction.Leading;
        Color32[] baseline = section.Render(clock, ambient);
        Color32[] beginning = section.Render(clock, cheer, ambient, clock);
        Color32[] cheering = section.Render(clock, cheer);
        Color32[] disappointment = section.Render(clock, StadiumCrowdReaction.Disappointment, start: clock - 1.5f);
        Color32[] settled = section.Render(clock, leading, cheer, clock - 2f);
        Color32[] steadyLead = section.Render(clock, leading);

        Assert.That(ChangedPixels(baseline, beginning), Is.LessThan(10));
        Assert.That(ChangedPixels(cheering, disappointment), Is.GreaterThan(25));
        Assert.That(ChangedPixels(cheering, steadyLead), Is.GreaterThan(25));
        Assert.That(ChangedPixels(settled, steadyLead), Is.LessThan(10));
    }

    [Test]
    public void DisappointmentRaisesArmsMovesHandsToHeadsAndSettlesIntoSeats()
    {
        using var section = new CrowdRender();
        const StadiumCrowdReaction disappointment = StadiumCrowdReaction.Disappointment;
        Color32[] seated = section.Render(null);
        Color32[] armsUp = section.Render(.85f, disappointment);
        Color32[] handsOnHeads = section.Render(1.50f, disappointment);
        Color32[] sitting = section.Render(2.40f, disappointment);
        Color32[] settled = section.Render(3.60f, disappointment);

        Assert.That(ChangedPixels(seated, armsUp), Is.GreaterThan(25));
        Assert.That(ChangedPixels(armsUp, handsOnHeads), Is.GreaterThan(25));
        Assert.That(ChangedPixels(handsOnHeads, sitting), Is.GreaterThan(25));
        Assert.That(ChangedPixels(sitting, settled), Is.GreaterThan(25));
        Assert.That(ChangedPixels(seated, settled), Is.LessThan(10));
    }

    [Test]
    public void CheeringArmsMoveVisiblyWithinAFractionOfASecond()
    {
        using var section = new CrowdRender();
        const StadiumCrowdReaction cheer = StadiumCrowdReaction.Cheer;
        // The first jump window has not opened yet.
        Assert.That(ChangedPixels(section.Render(.40f, cheer), section.Render(.50f, cheer)),
            Is.GreaterThan(25));
    }

    [Test]
    public void CheerJumpsMoveFeetAtDifferentTimesWellIntoTheCelebration()
    {
        using var section = new CrowdRender(feetOnly: true);
        const StadiumCrowdReaction cheer = StadiumCrowdReaction.Cheer;
        Color32[] planted = section.Render(null);
        Color32[] jumping = section.Render(1.40f, cheer);
        Color32[] laterJumps = section.Render(3.48f, cheer);

        Assert.That(ChangedPixels(planted, section.Render(.53f, cheer)), Is.LessThan(10));
        Assert.That(ChangedPixels(planted, jumping), Is.GreaterThan(25));
        Assert.That(ChangedPixels(planted, laterJumps), Is.GreaterThan(25));
        Assert.That(ChangedPixels(jumping, laterJumps), Is.GreaterThan(25));
    }

    [Test]
    public void FoulProtestTemporarilyOverridesTheScoreButYieldsToAGoal()
    {
        Assert.That(StadiumCrowdController.ResolveReaction(true, null, 2, 1, foulActive: true),
            Is.EqualTo(StadiumCrowdReaction.Angry));
        Assert.That(StadiumCrowdController.ResolveReaction(false, null, 2, 1, foulActive: true),
            Is.EqualTo(StadiumCrowdReaction.Angry));
        Assert.That(StadiumCrowdController.ResolveReaction(true, true, 2, 1, foulActive: true),
            Is.EqualTo(StadiumCrowdReaction.Cheer));
        Assert.That(StadiumCrowdController.ResolveReaction(true, null, 2, 1),
            Is.EqualTo(StadiumCrowdReaction.Leading));
    }

    [Test]
    public void FoulProtestHoldsThePoseUntilSupportersSitAtDifferentTimes()
    {
        using var section = new CrowdRender();
        const StadiumCrowdReaction angry = StadiumCrowdReaction.Angry;
        Color32[] seated = section.Render(null);
        Color32[] held = section.Render(.75f, angry);
        Color32[] firstFansSitting = section.Render(1.48f, angry);
        Color32[] moreFansSitting = section.Render(1.86f, angry);

        Assert.That(ChangedPixels(seated, held), Is.GreaterThan(25));
        Assert.That(ChangedPixels(held, section.Render(1.10f, angry)), Is.LessThan(10));
        Assert.That(ChangedPixels(held, firstFansSitting), Is.GreaterThan(25));
        Assert.That(ChangedPixels(firstFansSitting, moreFansSitting), Is.GreaterThan(25));
        Assert.That(ChangedPixels(seated, moreFansSitting), Is.GreaterThan(25));
        Assert.That(ChangedPixels(seated, section.Render(2.4f, angry)), Is.LessThan(10));
    }

    [Test]
    public void GuestFoulSequenceIgnoresOtherBannersAndRepeatPublications()
    {
        var banners = new OnlineRoomBannerPublication
        {
            events = new[]
            {
                new OnlineRoomBannerEvent { sequence = 4, kind = MatchBannerEvent.Foul },
                new OnlineRoomBannerEvent { sequence = 5, kind = MatchBannerEvent.YellowCard },
                new OnlineRoomBannerEvent { sequence = 6, kind = MatchBannerEvent.Foul },
                new OnlineRoomBannerEvent { sequence = 7, kind = MatchBannerEvent.Substitution }
            }
        };
        long latest = MatchManager.ResolveOnlineFoulSequence(banners, 4);
        Assert.That(latest, Is.EqualTo(6));
        Assert.That(MatchManager.ResolveOnlineFoulSequence(banners, latest), Is.EqualTo(latest));
        Assert.That(MatchManager.ResolveOnlineFoulSequence(null, latest), Is.EqualTo(latest));
    }

    [TestCase(GameplayAudioEvents.IncidentKind.OffTarget, true, true)]
    [TestCase(GameplayAudioEvents.IncidentKind.OffTarget, false, false)]
    [TestCase(GameplayAudioEvents.IncidentKind.Save, true, false)]
    [TestCase(GameplayAudioEvents.IncidentKind.Save, false, true)]
    [TestCase(GameplayAudioEvents.IncidentKind.BlockedShot, false, null)]
    public void DisappointmentFollowsTheShooterForMissesAndSaves(
        GameplayAudioEvents.IncidentKind kind, bool incidentTeamHome, bool? shootingTeamHome)
    {
        Assert.That(StadiumCrowdController.ShooterForMissedShot(kind, incidentTeamHome), Is.EqualTo(shootingTeamHome));
        if (shootingTeamHome.HasValue)
            Assert.That(StadiumCrowdController.ResolveReaction(shootingTeamHome.Value, null, 2, 1, missedShotActive: true),
                Is.EqualTo(StadiumCrowdReaction.Disappointment));
    }

    [Test]
    public void GuestIdentifiesMissesFromTheShootingSideAndSavesFromTheOpposition()
    {
        var before = new MatchManager.TeamStats { totalShotsOffTarget = 1, totalAttemptsSaved = 2 };
        var miss = new MatchManager.TeamStats { totalShotsOffTarget = 2, totalAttemptsSaved = 2 };
        var save = new MatchManager.TeamStats { totalShotsOffTarget = 1, totalAttemptsSaved = 3 };
        Assert.That(MatchManager.HasNewMissedShot(before, miss, before, before), Is.True);
        Assert.That(MatchManager.HasNewMissedShot(before, before, before, save), Is.True);
        Assert.That(MatchManager.HasNewMissedShot(before, save, before, miss), Is.False);
        Assert.That(MatchManager.HasNewMissedShot(before, before, before, before), Is.False);
    }

    [Test]
    public void OutfitAtlasSelectsHomeAwayAndNeutralShaderReactions()
    {
        using var section = new CrowdRender();
        const StadiumCrowdReaction cheer = StadiumCrowdReaction.Cheer;
        const StadiumCrowdReaction angry = StadiumCrowdReaction.Angry;
        Color32[] neutral = section.Render(1f, cheer, supporterSide: 0);
        Color32[] away = section.Render(1f, cheer, supporterSide: 128);
        Color32[] home = section.Render(1f, cheer, supporterSide: 255);

        Assert.That(ChangedPixels(neutral, away), Is.LessThan(10));
        Assert.That(ChangedPixels(home, away), Is.GreaterThan(25));
        Assert.That(ChangedPixels(home, section.Render(1f, supporterSide: 128, away: cheer)), Is.LessThan(10));
        Assert.That(ChangedPixels(neutral, section.Render(1f, supporterSide: 0, neutral: angry)), Is.GreaterThan(25));
    }

    private sealed class CrowdRender : System.IDisposable
    {
        private readonly Mesh mesh;
        private readonly bool ownsMesh;
        private readonly Material material = new Material(Shader.Find("CounterAttack/Stadium Vertex Color"));
        private readonly PreviewRenderUtility preview = new PreviewRenderUtility();
        private Texture2D outfit;

        public CrowdRender(bool feetOnly = false)
        {
            Mesh authored = AssetDatabase.LoadAssetAtPath<Mesh>(RoomStadiumEditorTools.PrototypeMeshPath);
            ownsMesh = feetOnly;
            mesh = feetOnly ? Object.Instantiate(authored) : authored;
            if (feetOnly)
            {
                // Render just the planted feet so arm motion cannot satisfy a jump check.
                var standing = new List<Vector3>();
                mesh.GetUVs(1, standing);
                int[] allTriangles = mesh.triangles;
                var feetTriangles = new List<int>();
                for (int i = 0; i < allTriangles.Length; i += 3)
                {
                    if (RoomStadiumEditorTools.UnpackPoseOffset(standing[allTriangles[i]].x) != Vector3.zero
                        || RoomStadiumEditorTools.UnpackPoseOffset(standing[allTriangles[i + 1]].x) != Vector3.zero
                        || RoomStadiumEditorTools.UnpackPoseOffset(standing[allTriangles[i + 2]].x) != Vector3.zero) continue;
                    feetTriangles.Add(allTriangles[i]);
                    feetTriangles.Add(allTriangles[i + 1]);
                    feetTriangles.Add(allTriangles[i + 2]);
                }
                mesh.SetTriangles(feetTriangles, 0, calculateBounds: false);
            }
            Vector3 center = mesh.bounds.center;
            Vector3 towardPitch = new Vector3(-center.x, 0f, -center.z).normalized;
            preview.camera.transform.position = center + towardPitch * 6f + Vector3.up * 2f;
            preview.camera.transform.LookAt(center);
            preview.camera.orthographic = true;
            preview.camera.orthographicSize = mesh.bounds.size.magnitude * .45f;
        }

        public Color32[] Render(float? clock, StadiumCrowdReaction reaction = StadiumCrowdReaction.Ambient,
            StadiumCrowdReaction previous = StadiumCrowdReaction.Ambient, float start = 0f,
            byte? supporterSide = null, StadiumCrowdReaction away = StadiumCrowdReaction.Ambient,
            StadiumCrowdReaction neutral = StadiumCrowdReaction.Ambient)
        {
            if (supporterSide.HasValue)
            {
                outfit ??= new Texture2D(1, 2, TextureFormat.RGBA32, false, true) { filterMode = FilterMode.Point };
                var colour = new Color32(210, 210, 210, supporterSide.Value);
                outfit.SetPixels32(new[] { colour, colour });
                outfit.Apply();
                material.SetTexture("_OutfitTex", outfit);
            }
            material.SetFloat("_PaletteEnabled", supporterSide.HasValue ? 1f : 0f);
            material.SetVector(StadiumCrowdController.AmbientId,
                new Vector4(clock.HasValue ? 1f : 0f, clock.GetValueOrDefault(), 0f, supporterSide.HasValue ? 1f : 0f));
            material.SetVector(StadiumCrowdController.ReactionId, new Vector4((float)previous, (float)reaction, start, 0f));
            material.SetVector(StadiumCrowdController.AwayReactionId, new Vector4(0f, (float)away, start, 0f));
            material.SetVector(StadiumCrowdController.NeutralReactionId, new Vector4(0f, (float)neutral, start, 0f));
            preview.BeginStaticPreview(new Rect(0f, 0f, 320f, 240f));
            preview.DrawMesh(mesh, Matrix4x4.identity, material, 0);
            preview.Render();
            Texture2D texture = preview.EndStaticPreview();
            try { return texture.GetPixels32(); }
            finally { Object.DestroyImmediate(texture); }
        }

        public void Dispose()
        {
            preview.Cleanup();
            Object.DestroyImmediate(material);
            if (ownsMesh) Object.DestroyImmediate(mesh);
            if (outfit != null) Object.DestroyImmediate(outfit);
        }
    }

    private static int ChangedPixels(Color32[] a, Color32[] b)
    {
        int count = 0;
        for (int i = 0; i < a.Length; i++)
        {
            int difference = Mathf.Abs(a[i].r - b[i].r)
                + Mathf.Abs(a[i].g - b[i].g) + Mathf.Abs(a[i].b - b[i].b);
            if (difference > 15) count++;
        }
        return count;
    }

    [Test]
    public void StadiumShaderImportsWithThePrototypePoseDefaultingToSeated()
    {
        Shader shader = Shader.Find("CounterAttack/Stadium Vertex Color");
        Assert.That(shader, Is.Not.Null);
        Assert.That(ShaderUtil.ShaderHasError(shader), Is.False);
        var material = new Material(shader);
        try
        {
            Assert.That(material.HasProperty("_CrowdPrototypePose"), Is.True);
            Assert.That(material.GetVector("_CrowdPrototypePose"), Is.EqualTo(Vector4.zero));
        }
        finally
        {
            Object.DestroyImmediate(material);
        }
    }
}
