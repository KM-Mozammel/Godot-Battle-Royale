using Godot;

public partial class SafeZone : MeshInstance3D
{
    [Export] public float InitialRadius = 50.0f;
    [Export] public float ShrinkInterval = 10.0f;
    [Export] public int ZoneDamage = 10;

    public Vector3 ZoneCenter => GlobalPosition;
    public float CurrentRadius { get; private set; }

    private Timer _damageTimer;
    private Timer _shrinkTimer;

    public override void _Ready()
    {
        CurrentRadius = InitialRadius;
        UpdateZoneScale();

        if (Multiplayer.IsServer())
        {
            _damageTimer = new Timer();
            _damageTimer.WaitTime = 1.0f;
            _damageTimer.Autostart = true;
            _damageTimer.Timeout += OnDamageTick;
            AddChild(_damageTimer);

            _shrinkTimer = new Timer();
            _shrinkTimer.WaitTime = ShrinkInterval;
            _shrinkTimer.Autostart = true;
            _shrinkTimer.Timeout += ShrinkZone;
            AddChild(_shrinkTimer);
        }
    }

    private void ShrinkZone()
    {
        if (Multiplayer.MultiplayerPeer == null || !Multiplayer.IsServer()) return;

        float newRadius = Mathf.Max(CurrentRadius * 0.7f, 5.0f);

        // পুরনো জোনের পরিধির ভেতরের যেকোনো পয়েন্টকে নতুন কেন্দ্রবিন্দু (Sub-center) বানানোর লজিক
        float maxOffset = CurrentRadius - newRadius;
        Vector2 randomDir = new Vector2((float)GD.RandRange(-1, 1), (float)GD.RandRange(-1, 1)).Normalized();
        Vector3 newCenter = GlobalPosition + new Vector3(randomDir.X * maxOffset, 0, randomDir.Y * maxOffset);

        CurrentRadius = newRadius;
        GlobalPosition = newCenter;

        // সব ক্লায়েন্টকে নতুন রেডিয়াস ও পজিশন পাঠানো
        Rpc(nameof(SyncZoneRpc), CurrentRadius, GlobalPosition);

        GD.Print($"[Server] Safe Zone Shrinked! New Radius: {CurrentRadius}, New Center: {GlobalPosition}");
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void SyncZoneRpc(float newRadius, Vector3 newPosition)
    {
        CurrentRadius = newRadius;
        GlobalPosition = newPosition;
        UpdateZoneScale();
    }

    private void UpdateZoneScale()
    {
        Scale = new Vector3(CurrentRadius * 2, Scale.Y, CurrentRadius * 2);
    }

    private void OnDamageTick()
    {
        // ১. নেটওয়ার্ক কানেকশন বন্ধ হয়ে গেলে বা পিয়ার না থাকলে প্রসেস করবে না
        if (Multiplayer.MultiplayerPeer == null || !Multiplayer.IsServer()) return;

        var players = GetTree().GetNodesInGroup("Players");
        foreach (Node node in players)
        {
            // ২. নোডটি মেমোরিতে ভ্যালিড আছে কিনা চেক করা (Disconnection crash প্রতিরোধে)
            if (IsInstanceValid(node) && node is Player player)
            {
                Vector2 playerPos = new Vector2(player.GlobalPosition.X, player.GlobalPosition.Z);
                Vector2 zonePos = new Vector2(ZoneCenter.X, ZoneCenter.Z);

                if (playerPos.DistanceTo(zonePos) > CurrentRadius)
                {
                    GD.Print($"[Server] Player {player.Name} is OUTSIDE the safe zone!");
                    player.TakeDamage(ZoneDamage);
                }
            }
        }
    }

    // গেম শেষ হলে টাইমার ক্লিনআপ করার পদ্ধতি
    public void StopZoneTimers()
    {
        if (_damageTimer != null) _damageTimer.Stop();
        if (_shrinkTimer != null) _shrinkTimer.Stop();
    }
}