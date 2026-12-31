using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;

/// <summary>
/// Writes a decision trace as readable JSON, exactly as serialising the whole document does. The file is written after every
/// decision, so the text of an entry is kept and only a new or changed one is serialised.
/// </summary>
public sealed class RoomAIDecisionTraceText
{
    private const string EmptyList = "\"decisions\": []";
    private readonly Dictionary<RoomAIDecisionTraceEntry, string> written = new();
    private RoomAIDecisionTraceDocument current;

    /// <summary>The text goes out in pieces: one string of the whole file would be about a megabyte of garbage per decision.</summary>
    public void Write(TextWriter file, RoomAIDecisionTraceDocument document)
    {
        if (document != current)
        {
            Forget();
            current = document;
        }
        List<RoomAIDecisionTraceEntry> decisions = document.decisions;
        if (decisions == null || decisions.Count == 0)
        {
            file.Write(JsonConvert.SerializeObject(document, Formatting.Indented));
            return;
        }

        string frame;
        document.decisions = new List<RoomAIDecisionTraceEntry>();
        try { frame = JsonConvert.SerializeObject(document, Formatting.Indented); }
        finally { document.decisions = decisions; }
        int list = frame.LastIndexOf(EmptyList, StringComparison.Ordinal) + EmptyList.Length - 1;
        // A decision that cannot be written must not leave half a file behind.
        foreach (RoomAIDecisionTraceEntry entry in decisions) TextOf(entry);
        file.Write(frame.Substring(0, list));
        for (int i = 0; i < decisions.Count; i++)
        {
            if (i > 0) file.Write(',');
            file.Write(Environment.NewLine);
            file.Write(TextOf(decisions[i]));
        }
        file.Write(Environment.NewLine + "  " + frame.Substring(list));
    }

    /// <summary>An entry that was written before has changed.</summary>
    public void Changed(RoomAIDecisionTraceEntry entry) => written.Remove(entry);

    /// <summary>Lets go of a finished match.</summary>
    public void Forget()
    {
        written.Clear();
        current = null;
    }

    private string TextOf(RoomAIDecisionTraceEntry entry)
    {
        if (entry == null) return "    null";
        if (written.TryGetValue(entry, out string text)) return text;
        // Line breaks inside values are escaped, so every line here is one of the layout.
        text = "    " + JsonConvert.SerializeObject(entry, Formatting.Indented).Replace(Environment.NewLine, Environment.NewLine + "    ");
        return written[entry] = text;
    }
}
