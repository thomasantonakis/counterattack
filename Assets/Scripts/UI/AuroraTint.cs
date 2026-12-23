using UnityEngine;
using UnityEngine.UI;

// Fade the kit colour into the dark centre of the scoreboard.
public sealed class AuroraTint : BaseMeshEffect
{
    public bool away;

    public override void ModifyMesh(VertexHelper mesh)
    {
        if (!IsActive()) return;
        var rect = graphic.rectTransform.rect;
        var vertex = new UIVertex();
        for (int i = 0; i < mesh.currentVertCount; i++)
        {
            mesh.PopulateUIVertex(ref vertex, i);
            float x = Mathf.InverseLerp(rect.xMin, rect.xMax, vertex.position.x);
            vertex.color = Color.Lerp(Color.clear, (Color)vertex.color * .46f, away ? x : 1 - x);
            mesh.SetUIVertex(vertex, i);
        }
    }
}
