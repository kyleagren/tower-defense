using Godot;

// One cell of an ItemGridView. Reacts to the mouse over its half of the gaps around it, so there's
// nowhere between two cells that belongs to neither.
public partial class GridCell : Button
{
    public float Gap { get; init; }

    public override bool _HasPoint(Vector2 point)
    {
        return new Rect2(Vector2.Zero, Size).Grow(Gap / 2f).HasPoint(point);
    }
}
