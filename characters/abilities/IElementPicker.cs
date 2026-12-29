// An ability that picks an element with ElementWheel while its slot is held.
public interface IElementPicker
{
    bool IsPickingElement { get; }

    // What pointing at nothing keeps - the color of the ring's center.
    Tag? CenterElement { get; }

    // Set by the wheel. Null is the center.
    void PointAt(Tag? element);
}
