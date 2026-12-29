using Godot;
using System.Collections.Generic;

// Only the host runs Rituals, so everything their casts put in the world reaches the other machines
// through here. The host decides every target, jump and hit; the others replay what it sends as
// visuals that never deal damage - so a chain jumps to the same enemies on every screen.
public partial class SpellEffects : Node
{
    private LevelContext _level;

    // Host only: numbers each projectile sent out, so its turns and its end find the right copy.
    private int _projectileCount;

    // The copies of the host's projectiles, by the number it gave them.
    private readonly Dictionary<int, Projectile> _projectileCopies = new();

    // Host only: numbers each sweep sent out, so an infusion finds the right copy.
    private int _sweepCount;

    // The copies of the host's sweeps, by the number it gave them.
    private readonly Dictionary<int, GroundSweep> _sweepCopies = new();

    // The copies of the host's standing walls, by the name of the Ritual that raised each.
    private readonly Dictionary<string, Wall> _wallCopies = new();

    // The copies of the host's flames, by the name of the Ritual each pours from.
    private readonly Dictionary<string, Flame> _flameCopies = new();

    // The copies of the host's force fields, by the name of the Ritual that raised each.
    private readonly Dictionary<string, ForceField> _fieldCopies = new();

    public override void _Ready()
    {
        _level = LevelContext.Current;
        _level.SpellEffects = this;
    }

    public void ShowArc(PackedScene scene, Vector3 from, Vector3 to)
    {
        SpawnArc(scene, from, to);
        Rpc(MethodName.ReceiveArc, scene.ResourcePath, from, to);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Unreliable)]
    private void ReceiveArc(string scenePath, Vector3 from, Vector3 to)
    {
        SpawnArc(GD.Load<PackedScene>(scenePath), from, to);
    }

    private void SpawnArc(PackedScene scene, Vector3 from, Vector3 to)
    {
        ArcVisual visual = scene.Instantiate<ArcVisual>();
        _level.LevelRoot.AddChild(visual);
        visual.Show(from, to);
    }

    public void ShowSwirl(PackedScene scene, Vector3 position, float radius, Color color)
    {
        SpawnSwirl(scene, position, radius, color);
        Rpc(MethodName.ReceiveSwirl, scene.ResourcePath, position, radius, color);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Unreliable)]
    private void ReceiveSwirl(string scenePath, Vector3 position, float radius, Color color)
    {
        SpawnSwirl(GD.Load<PackedScene>(scenePath), position, radius, color);
    }

    private void SpawnSwirl(PackedScene scene, Vector3 position, float radius, Color color)
    {
        SwirlVortex vortex = scene.Instantiate<SwirlVortex>();
        _level.LevelRoot.AddChild(vortex);
        vortex.Show(position, radius, color);
    }

    public void ShowSlash(PackedScene scene, Vector3 center, Vector3 facing, float tilt, float extraHold)
    {
        SpawnSlash(scene, center, facing, tilt, extraHold);
        Rpc(MethodName.ReceiveSlash, scene.ResourcePath, center, facing, tilt, extraHold);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Unreliable)]
    private void ReceiveSlash(string scenePath, Vector3 center, Vector3 facing, float tilt, float extraHold)
    {
        SpawnSlash(GD.Load<PackedScene>(scenePath), center, facing, tilt, extraHold);
    }

    private void SpawnSlash(PackedScene scene, Vector3 center, Vector3 facing, float tilt, float extraHold)
    {
        SlashVisual visual = scene.Instantiate<SlashVisual>();
        _level.LevelRoot.AddChild(visual);
        visual.Show(center, facing, tilt, extraHold);
    }

    public void ShowExplosion(PackedScene scene, Vector3 center, float radius)
    {
        SpawnExplosion(scene, center, radius);
        Rpc(MethodName.ReceiveExplosion, scene.ResourcePath, center, radius);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Unreliable)]
    private void ReceiveExplosion(string scenePath, Vector3 center, float radius)
    {
        SpawnExplosion(GD.Load<PackedScene>(scenePath), center, radius);
    }

    private void SpawnExplosion(PackedScene scene, Vector3 center, float radius)
    {
        ExplosionVisual visual = scene.Instantiate<ExplosionVisual>();
        _level.LevelRoot.AddChild(visual);
        visual.Show(center, radius);
    }

    // Host only, once the volley is in place. One message for the whole volley: each machine lays it
    // out again through ProjectileCastEffect.Layout, numbering the copies in the same order.
    public void LaunchVolley(List<Projectile> volley, PackedScene scene, Transform3D launch, ProjectileCastData data)
    {
        int firstId = _projectileCount + 1;

        foreach (Projectile projectile in volley)
        {
            _projectileCount++;
            projectile.ReplicaId = _projectileCount;
        }

        Projectile first = volley[0];
        Rpc(MethodName.ReceiveVolleyLaunched, firstId, scene.ResourcePath, launch, data.ProjectileCount, data.Rows,
            data.SpreadAngleDegrees, data.IsNova, first.Speed, first.Radius, first.Length, first.Crosswise);
    }

    public void InfuseProjectile(Projectile projectile, Tag element)
    {
        Rpc(MethodName.ReceiveProjectileInfused, projectile.ReplicaId, (int)element);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void ReceiveProjectileInfused(int id, int element)
    {
        if (_projectileCopies.TryGetValue(id, out Projectile copy))
        {
            copy.ShowInfusion((Tag)element);
        }
    }

    public void TurnProjectile(Projectile projectile)
    {
        Rpc(MethodName.ReceiveProjectileTurned, projectile.ReplicaId, projectile.GlobalTransform);
    }

    public void EndProjectile(Projectile projectile)
    {
        Rpc(MethodName.ReceiveProjectileEnded, projectile.ReplicaId);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void ReceiveVolleyLaunched(int firstId, string scenePath, Transform3D launch, int count, int rows,
        float spreadAngleDegrees, bool isNova, float speed, float radius, float length, bool crosswise)
    {
        PackedScene scene = GD.Load<PackedScene>(scenePath);
        int id = firstId;

        foreach (Transform3D start in ProjectileCastEffect.Layout(launch, count, rows, spreadAngleDegrees, isNova))
        {
            Projectile copy = scene.Instantiate<Projectile>();
            copy.InitializeCopy(speed, radius, length, crosswise);
            _level.LevelRoot.AddChild(copy);
            copy.GlobalTransform = start;
            int copyId = id++;
            _projectileCopies[copyId] = copy;
            copy.TreeExiting += () => _projectileCopies.Remove(copyId);
        }
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void ReceiveProjectileTurned(int id, Transform3D transform)
    {
        if (_projectileCopies.TryGetValue(id, out Projectile copy))
        {
            copy.GlobalTransform = transform;
        }
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void ReceiveProjectileEnded(int id)
    {
        if (_projectileCopies.Remove(id, out Projectile copy))
        {
            copy.QueueFree();
        }
    }

    // Host only, once the volume is in place. Bombardments and ground effects alike.
    public void ShowVolume(PackedScene scene, Vector3 position, float radius, float duration, string name = "")
    {
        Rpc(MethodName.ReceiveVolume, scene.ResourcePath, position, radius, duration, name);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void ReceiveVolume(string scenePath, Vector3 position, float radius, float duration, string name)
    {
        EffectVolume copy = GD.Load<PackedScene>(scenePath).Instantiate<EffectVolume>();

        if (name != "")
        {
            copy.Name = name;
        }

        _level.LevelRoot.AddChild(copy);
        copy.InitializeCopy(position, radius, duration);
    }

    // Host only, for a volume shown under a name.
    public void InfuseVolume(Tempest volume, Tag element)
    {
        Rpc(MethodName.ReceiveVolumeInfused, volume.Name, (int)element);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void ReceiveVolumeInfused(string name, int element)
    {
        if (_level.LevelRoot.GetNodeOrNull(name) is Tempest copy)
        {
            copy.Infuse((Tag)element);
        }
    }

    // Host only: ends a named volume's copies before their time is up.
    public void EndVolume(string name)
    {
        Rpc(MethodName.ReceiveEndVolume, name);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void ReceiveEndVolume(string name)
    {
        _level.LevelRoot.GetNodeOrNull(name)?.QueueFree();
    }

    // Host only, once the impact is placed. Each machine counts down and lands its own copy.
    public void ShowImpact(PackedScene scene, Vector3 point, Vector3 from, float radius, float delay)
    {
        Rpc(MethodName.ReceiveImpact, scene.ResourcePath, point, from, radius, delay);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void ReceiveImpact(string scenePath, Vector3 point, Vector3 from, float radius, float delay)
    {
        DelayedImpact copy = GD.Load<PackedScene>(scenePath).Instantiate<DelayedImpact>();
        _level.LevelRoot.AddChild(copy);
        copy.InitializeCopy(point, from, radius, delay);
    }

    // Host only, once the beam is in place.
    public void ShowBeam(PackedScene scene, Vector3 origin, Vector3 direction, float length, float halfWidth, float duration)
    {
        Rpc(MethodName.ReceiveBeam, scene.ResourcePath, origin, direction, length, halfWidth, duration);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void ReceiveBeam(string scenePath, Vector3 origin, Vector3 direction, float length, float halfWidth, float duration)
    {
        Beam copy = GD.Load<PackedScene>(scenePath).Instantiate<Beam>();
        _level.LevelRoot.AddChild(copy);
        copy.InitializeCopy(origin, direction, length, halfWidth, duration);
    }

    // Host only. Each machine's copy of the Ritual already knows the flame's size and duration.
    public void ShowFlame(Ritual caster, Vector3 direction)
    {
        Rpc(MethodName.ReceiveFlame, caster.Name, direction);
    }

    public void AimFlame(Ritual caster, float yaw, float pitch)
    {
        Rpc(MethodName.ReceiveFlameAimed, caster.Name, yaw, pitch);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void ReceiveFlame(string casterName, Vector3 direction)
    {
        Ritual caster = _level.RitualRoster.GetNodeOrNull<Ritual>(casterName);

        if (caster == null)
        {
            return;
        }

        SpellCastContext context = caster.ResolveWithOwner();
        Flame copy = context.Flame.Scene.Instantiate<Flame>();
        caster.SpawnPoint.AddChild(copy);
        copy.Initialize(context, direction, caster);
        _flameCopies[casterName] = copy;
    }

    // Sent often, so a dropped one is soon replaced.
    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.UnreliableOrdered)]
    private void ReceiveFlameAimed(string casterName, float yaw, float pitch)
    {
        if (_flameCopies.TryGetValue(casterName, out Flame copy) && IsInstanceValid(copy))
        {
            copy.ReceiveAim(yaw, pitch);
        }
    }

    // Host only. Each machine's copy of the Ritual already knows the field's size and charges.
    public void RaiseField(Ritual caster)
    {
        Rpc(MethodName.ReceiveFieldRaised, caster.Name);
    }

    public void ShowFieldAnswer(Ritual caster, Vector3 point, int chargesLeft)
    {
        Rpc(MethodName.ReceiveFieldAnswer, caster.Name, point, chargesLeft);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void ReceiveFieldRaised(string casterName)
    {
        Ritual caster = _level.RitualRoster.GetNodeOrNull<Ritual>(casterName);

        if (caster != null)
        {
            _fieldCopies[casterName] = ForceField.Raise(caster);
        }
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void ReceiveFieldAnswer(string casterName, Vector3 point, int chargesLeft)
    {
        if (_fieldCopies.TryGetValue(casterName, out ForceField copy) && IsInstanceValid(copy))
        {
            copy.ShowAnswer(point, chargesLeft);
        }
    }

    // Host only, before the sweep's first hit.
    public void ShowSweep(GroundSweep sweep, PackedScene scene, Vector3 start, Vector3 direction, float speed, float radius, float duration)
    {
        _sweepCount++;
        sweep.ReplicaId = _sweepCount;
        Rpc(MethodName.ReceiveSweep, _sweepCount, scene.ResourcePath, start, direction, speed, radius, duration);
    }

    public void InfuseSweep(GroundSweep sweep, Tag element)
    {
        Rpc(MethodName.ReceiveSweepInfused, sweep.ReplicaId, (int)element);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void ReceiveSweep(int id, string scenePath, Vector3 start, Vector3 direction, float speed, float radius, float duration)
    {
        GroundSweep copy = GD.Load<PackedScene>(scenePath).Instantiate<GroundSweep>();
        _level.LevelRoot.AddChild(copy);
        copy.InitializeCopy(start, direction, speed, radius, duration);
        _sweepCopies[id] = copy;
        copy.TreeExiting += () => _sweepCopies.Remove(id);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void ReceiveSweepInfused(int id, int element)
    {
        if (_sweepCopies.TryGetValue(id, out GroundSweep copy))
        {
            copy.Infuse((Tag)element);
        }
    }

    public void SettleSweep(FrozenOrb orb, Vector3 position)
    {
        Rpc(MethodName.ReceiveSweepSettled, orb.ReplicaId, position);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void ReceiveSweepSettled(int id, Vector3 position)
    {
        if (_sweepCopies.TryGetValue(id, out GroundSweep copy) && copy is FrozenOrb orb)
        {
            orb.SettleAt(position);
        }
    }

    // Host only. Each machine's copy of the Ritual already holds the wall's placement.
    public void RaiseWall(Ritual caster)
    {
        Rpc(MethodName.ReceiveWallRaised, caster.Name);
    }

    public void BreakWall(Ritual caster)
    {
        Rpc(MethodName.ReceiveWallBroken, caster.Name);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void ReceiveWallRaised(string casterName)
    {
        Ritual caster = _level.RitualRoster.GetNodeOrNull<Ritual>(casterName);

        if (caster == null)
        {
            return;
        }

        WallCastData data = caster.ResolveWithOwner().Wall;
        Wall wall = data.CreateWall();
        caster.SpawnPoint.AddChild(wall);
        wall.Initialize(data.Start, data.End, data, caster);
        _wallCopies[casterName] = wall;
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void ReceiveWallBroken(string casterName)
    {
        if (_wallCopies.Remove(casterName, out Wall wall) && IsInstanceValid(wall))
        {
            wall.Break();
        }
    }
}
