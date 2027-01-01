// Keep the underlying occupancy and movement fills intact, including during reselection.
internal sealed class RepositionHighlights
{
    private HexCell origin;
    private HexCell destination;

    internal void Select(PlayerToken player)
    {
        Hover(null);
        if (origin != null) origin.SetRepositionHighlight(false);
        origin = player != null ? player.GetCurrentHex() : null;
        if (origin != null) origin.SetRepositionHighlight(true);
    }

    internal void Hover(HexCell target)
    {
        if (origin == null || target == origin) target = null;
        if (destination == target) return;
        if (destination != null) destination.SetRepositionHighlight(false);
        destination = target;
        if (destination != null) destination.SetRepositionHighlight(true);
    }
}
