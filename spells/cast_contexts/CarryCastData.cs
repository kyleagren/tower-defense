public class CarryCastData
{
    // 0 for no limit.
    public int MaxEnemies;
    // Kilograms. Anything heavier stays on the ground.
    public float MaxMass;
    // How long after being let go before an enemy can be lifted again.
    public float RecoveryDuration;
    // How far out it drags enemies in from, as a multiple of the sweep's radius.
    public float PullRadius;
    // Meters per second where the lift begins, weakening further out.
    public float PullSpeed;
    // How close to the center an enemy must get to be lifted, as a share of the sweep's radius.
    public float LiftRadius;
    // How much it slows enemies too heavy to lift, from 0 to 1.
    public float HeavySlow;
    // In seconds, for a slow that outlasts contact.
    public float HeavySlowDuration;
}
