using Godot;

// Motes that start at a field's rim and spiral in, reaching the middle as their lifetime ends.
public static class InwardMotes
{
    // A fresh copy of the scene's material, since that one is shared by every field.
    public static void Size(GpuParticles3D motes, float radius)
    {
        float lifetime = (float)motes.Lifetime;
        float pull = 2f * radius / (lifetime * lifetime);

        ParticleProcessMaterial material = (ParticleProcessMaterial)motes.ProcessMaterial.Duplicate();
        material.EmissionRingRadius = radius;
        material.EmissionRingInnerRadius = radius * 0.85f;
        material.RadialAccelMin = -pull;
        material.RadialAccelMax = -pull * 0.85f;
        material.TangentialAccelMin = pull * 0.3f;
        material.TangentialAccelMax = pull * 0.5f;

        motes.ProcessMaterial = material;
        motes.VisibilityAabb = new Aabb(new Vector3(-radius, -1f, -radius), new Vector3(radius * 2f, 4f, radius * 2f));
    }
}
