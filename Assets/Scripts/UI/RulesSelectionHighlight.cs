using System.Text;
using UnityEngine;
using UnityEngine.UI;

public sealed class RulesSelectionHighlight : MaskableGraphic
{
    private RulesViewer.Entry[] entries;
    private Vector2Int start;
    private Vector2Int end;

    internal void SetRange(RulesViewer.Entry[] document, Vector2Int anchor, Vector2Int caret)
    {
        bool reversed = anchor.x > caret.x || anchor.x == caret.x && anchor.y > caret.y;
        Vector2Int first = reversed ? caret : anchor;
        Vector2Int last = reversed ? anchor : caret;
        if (entries == document && start == first && end == last) return;
        entries = document;
        start = first;
        end = last;
        SetVerticesDirty();
    }

    internal void Clear()
    {
        entries = null;
        SetVerticesDirty();
    }

    internal string GetSelectedText()
    {
        if (entries == null || start == end) return string.Empty;
        var selected = new StringBuilder();
        for (int block = start.x; block <= end.x; block++)
        {
            string text = entries[block].text.GetParsedText();
            int first = block == start.x ? start.y : 0;
            int last = block == end.x ? end.y : text.Length;
            if (block > start.x) selected.AppendLine();
            selected.Append(text, first, last - first);
        }
        return selected.ToString();
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        if (entries == null || start == end) return;

        for (int block = start.x; block <= end.x; block++)
        {
            var entry = entries[block];
            var info = entry.text.textInfo;
            int first = block == start.x ? start.y : 0;
            int last = block == end.x ? end.y : info.characterCount;
            // Each article entry is a direct child of the content and shares its scale.
            Vector3 offset = entry.rect.localPosition;
            for (int i = 0; i < info.lineCount; i++)
            {
                var line = info.lineInfo[i];
                int left = Mathf.Max(first, line.firstCharacterIndex);
                int right = Mathf.Min(last - 1, line.lastVisibleCharacterIndex);
                if (left > right) continue;

                float xMin = offset.x + info.characterInfo[left].origin;
                float xMax = offset.x + info.characterInfo[right].xAdvance;
                float yMin = offset.y + line.descender;
                float yMax = offset.y + line.ascender;
                if (xMax <= xMin) continue;
                int vertex = mesh.currentVertCount;
                mesh.AddVert(new Vector3(xMin, yMin), color, Vector2.zero);
                mesh.AddVert(new Vector3(xMin, yMax), color, Vector2.zero);
                mesh.AddVert(new Vector3(xMax, yMax), color, Vector2.zero);
                mesh.AddVert(new Vector3(xMax, yMin), color, Vector2.zero);
                mesh.AddTriangle(vertex, vertex + 1, vertex + 2);
                mesh.AddTriangle(vertex, vertex + 2, vertex + 3);
            }
        }
    }
}
