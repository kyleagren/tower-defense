using Godot;
using System.Collections.Generic;

// The straight cylinder that Beam and Flame hit with: how far it reaches, and who is in it.
public static class BeamShape
{
    // Generous: a wide beam down a packed lane can hold many enemies, and each can report more than
    // one shape.
    private const int MaxResults = 64;

    // Stops at the first terrain along it, the same rule as line of sight.
    public static float LengthToTerrain(Node3D context, Vector3 origin, Vector3 direction, float range)
    {
        PhysicsRayQueryParameters3D query = PhysicsRayQueryParameters3D.Create(origin, origin + direction * range, PhysicsLayers.World);
        Godot.Collections.Dictionary hit = context.GetWorld3D().DirectSpaceState.IntersectRay(query);
        return hit.Count == 0 ? range : origin.DistanceTo((Vector3)hit["position"]);
    }

    // Each living enemy once. Yielded one at a time, so an enemy killed by an earlier one's hit is
    // skipped.
    public static IEnumerable<Enemy> EnemiesInside(Node3D context, Vector3 origin, Vector3 direction, float length, float halfWidth)
    {
        // The cylinder's axis is its local Y, turned onto the beam's -Z and centered halfway out.
        Basis basis = Basis.LookingAt(direction, Vector3.Up) * new Basis(Vector3.Right, -Mathf.Pi / 2f);
        PhysicsShapeQueryParameters3D query = new PhysicsShapeQueryParameters3D
        {
            Shape = new CylinderShape3D { Radius = halfWidth, Height = length },
            Transform = new Transform3D(basis, origin + direction * length / 2f),
            CollisionMask = PhysicsLayers.Enemies
        };

        HashSet<Enemy> found = new HashSet<Enemy>();

        foreach (Godot.Collections.Dictionary result in context.GetWorld3D().DirectSpaceState.IntersectShape(query, MaxResults))
        {
            // An enemy with a head hitbox reports once per shape.
            if (result["collider"].As<Node3D>() is Enemy enemy && !enemy.IsDead && found.Add(enemy))
            {
                yield return enemy;
            }
        }
    }
}
