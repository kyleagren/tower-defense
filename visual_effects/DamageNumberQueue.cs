using Godot;
using System;
using System.Collections.Generic;

// Holds damage numbers until the end of the step they were dealt in, so a burst of hits only builds
// the ones the on-screen cap would leave standing.
public class DamageNumberQueue
{
    private readonly record struct Entry(PackedScene Scene, Node Parent, Vector3 Position, float Amount, Color Color, Color Outline, bool IsCrit);

    private readonly Queue<Entry> _waiting = new();
    private bool _showQueued;

    public void Add(PackedScene scene, Node parent, Vector3 position, float amount, Color color, Color outline, bool isCrit)
    {
        _waiting.Enqueue(new Entry(scene, parent, position, amount, color, outline, isCrit));

        if (_waiting.Count > FloatingCombatText.MaxActive)
        {
            _waiting.Dequeue();
        }

        if (!_showQueued)
        {
            _showQueued = true;
            Callable.From((Action)ShowWaiting).CallDeferred();
        }
    }

    private void ShowWaiting()
    {
        _showQueued = false;

        while (_waiting.TryDequeue(out Entry entry))
        {
            // The level can unload in between.
            if (!GodotObject.IsInstanceValid(entry.Parent) || !entry.Parent.IsInsideTree())
            {
                continue;
            }

            FloatingCombatText text = entry.Scene.Instantiate<FloatingCombatText>();
            entry.Parent.AddChild(text);
            text.Show(entry.Position, entry.Amount, entry.Color, entry.Outline, entry.IsCrit);
        }
    }
}
