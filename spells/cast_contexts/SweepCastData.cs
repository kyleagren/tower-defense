using Godot;

public class SweepCastData
{
    public PackedScene Scene;
    public float Radius;
    // Metres per second; how far it gets is Speed x Duration.
    public ScaledStat Speed = 0f;
    public ScaledStat Duration = 0f;
    // How often it hits an enemy that stays inside it. 0 hits each only once.
    public float TickInterval;
    // Null for a sweep that lifts nobody.
    public CarryCastData Carry;
}
