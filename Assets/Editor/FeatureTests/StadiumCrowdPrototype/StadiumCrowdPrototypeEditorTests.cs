using System.Collections.Generic;
using CounterAttack.Editor;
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
        var outfitRoles = new List<Vector2>();
        mesh.GetUVs(0, outfitRoles);
        mesh.GetUVs(1, standing);
        mesh.GetUVs(2, gestures);
        Assert.That(standing.Count, Is.EqualTo(mesh.vertexCount));
        Assert.That(gestures.Count, Is.EqualTo(mesh.vertexCount));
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
            if (standing[i].w != 1
                || !mesh.bounds.Contains(vertices[i] + stand + Vector3.up * .045f)
                || !mesh.bounds.Contains(vertices[i] + stand + raise + Vector3.up * .045f))
                Assert.Fail($"Pose data or bounds are invalid at vertex {i}.");
        }

        Assert.That(planted, Is.Not.Empty);
        Assert.That(left, Is.EquivalentTo(planted));
        Assert.That(right, Is.EquivalentTo(planted));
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
