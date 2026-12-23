using Godot;

public class BombardmentCastData
{
    public PackedScene Scene;
    public float Radius;
    public ScaledStat Duration = 0f;
    // Null for one that lifts nobody.
    public CarryCastData Carry;
}
