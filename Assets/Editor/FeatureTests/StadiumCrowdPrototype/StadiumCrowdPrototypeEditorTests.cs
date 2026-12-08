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
    public void AuthoredSectionHasPlantedFeetIndependentArmsAndRoomToHop()
    {
        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(RoomStadiumEditorTools.PrototypeMeshPath);
        Assert.That(mesh, Is.Not.Null);
        var standing = new List<Vector4>();
        var gestures = new List<Vector4>();
        var handsOnHead = new List<Vector3>();
        var outfitRoles = new List<Vector2>();
        mesh.GetUVs(0, outfitRoles);
        mesh.GetUVs(1, standing);
        mesh.GetUVs(2, gestures);
        mesh.GetUVs(3, handsOnHead);
        Assert.That(standing.Count, Is.EqualTo(mesh.vertexCount));
        Assert.That(gestures.Count, Is.EqualTo(mesh.vertexCount));
        Assert.That(handsOnHead.Count, Is.EqualTo(mesh.vertexCount));
        Assert.That(outfitRoles.Count, Is.EqualTo(mesh.vertexCount));

        var left = new HashSet<int>();
        var right = new HashSet<int>();
        var planted = new HashSet<int>();
        Vector3[] vertices = mesh.vertices;
        for (int i = 0; i < vertices.Length; i++)
        {
            int id = (int)outfitRoles[i].x;
            Vector3 stand = standing[i];
            Vector3 raise = gestures[i];
            if (stand == Vector3.zero)
                planted.Add(id);
            if (gestures[i].w == 1 && raise.y > .05f)
                left.Add(id);
            if (gestures[i].w == 2 && raise.y > .05f)
                right.Add(id);
            if (gestures[i].w > 0 && handsOnHead[i].y > .05f)
                Assert.That(handsOnHead[i], Is.Not.EqualTo(raise));
            if (standing[i].w != 1
                || !mesh.bounds.Contains(vertices[i] + stand + handsOnHead[i])
                || !mesh.bounds.Contains(vertices[i] + stand + Vector3.up * .045f)
                || !mesh.bounds.Contains(vertices[i] + stand + raise + Vector3.up * .045f))
                Assert.Fail($"Pose data or bounds are invalid at vertex {i}.");
        }

        Assert.That(planted, Is.Not.Empty);
        Assert.That(left, Is.EquivalentTo(planted));
        Assert.That(right, Is.EquivalentTo(planted));
    }

    [TestCase(true, true, 1, 2, StadiumCrowdReaction.Cheer)]
    [TestCase(false, false, 1, 1, StadiumCrowdReaction.Cheer)]
    [TestCase(false, true, 1, 2, StadiumCrowdReaction.Disappointment)]
    [TestCase(true, false, 2, 1, StadiumCrowdReaction.Disappointment)]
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
        // The hops have ended by this point, so these changes come from the arms.
        Assert.That(ChangedPixels(section.Render(2f, cheer), section.Render(2.10f, cheer)),
            Is.GreaterThan(25));
    }

    private sealed class CrowdRender : System.IDisposable
    {
        private readonly Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(RoomStadiumEditorTools.PrototypeMeshPath);
        private readonly Material material = new Material(Shader.Find("CounterAttack/Stadium Vertex Color"));
        private readonly PreviewRenderUtility preview = new PreviewRenderUtility();

        public CrowdRender()
        {
            Vector3 center = mesh.bounds.center;
            Vector3 towardPitch = new Vector3(-center.x, 0f, -center.z).normalized;
            preview.camera.transform.position = center + towardPitch * 6f + Vector3.up * 2f;
            preview.camera.transform.LookAt(center);
            preview.camera.orthographic = true;
            preview.camera.orthographicSize = mesh.bounds.size.magnitude * .45f;
        }

        public Color32[] Render(float? clock, StadiumCrowdReaction reaction = StadiumCrowdReaction.Ambient,
            StadiumCrowdReaction previous = StadiumCrowdReaction.Ambient, float start = 0f)
        {
            material.SetVector(StadiumCrowdController.AmbientId,
                new Vector4(clock.HasValue ? 1f : 0f, clock.GetValueOrDefault(), 0f, 0f));
            material.SetVector(StadiumCrowdController.ReactionId, new Vector4((float)previous, (float)reaction, start, 0f));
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
