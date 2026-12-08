using Godot;
using System.Collections.Generic;

// How far along a hold-to-confirm press is, by action, for the hint bar's chip to fill. Whoever times
// a hold reports it here; a chip for a hold nobody times shows its empty outline.
public static class HoldProgress
{
    private static readonly Dictionary<string, float> _byAction = new();

    public static void Set(string action, float fraction) => _byAction[action] = Mathf.Clamp(fraction, 0f, 1f);

    public static void Clear(string action) => _byAction.Remove(action);

    public static float Of(string action) => _byAction.GetValueOrDefault(action);
}
