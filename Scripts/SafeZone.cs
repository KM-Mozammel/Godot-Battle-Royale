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
    private bool _isGameOver = false;

    public override void _Ready()
    {
        // 💡 সেফটি চেক: গেম শুরু না হওয়া পর্যন্ত (বা নেটওয়ার্ক না থাকলে) SafeZone অদৃশ্য ও নিস্ক্রিয় থাকবে
        if (!Multiplayer.HasMultiplayerPeer() || Multiplayer.MultiplayerPeer.GetConnectionStatus() != MultiplayerPeer.ConnectionStatus.Connected)
        {
            Hide();
            SetProcess(false);
            SetPhysicsProcess(false);
            return;
        }

        Show();
        SetProcess(true);
        SetPhysicsProcess(true);

        CurrentRadius = InitialRadius;
        UpdateZoneScale();

        // শুধুমাত্র সার্ভার/হোস্ট ড্যামেজ এবং শ্রাঙ্ক টাইমার পরিচালনা করবে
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
        if (_isGameOver || !Multiplayer.HasMultiplayerPeer() || !Multiplayer.IsServer()) return;

        float newRadius = Mathf.Max(CurrentRadius * 0.7f, 5.0f);

        // Sub-Center Randomization
        float maxOffset = CurrentRadius - newRadius;
        Vector2 randomDir = new Vector2((float)GD.RandRange(-1, 1), (float)GD.RandRange(-1, 1)).Normalized();
        Vector3 newCenter = GlobalPosition + new Vector3(randomDir.X * maxOffset, 0, randomDir.Y * maxOffset);

        CurrentRadius = newRadius;
        GlobalPosition = newCenter;

        Rpc(nameof(SyncZoneRpc), CurrentRadius, GlobalPosition);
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
        if (_isGameOver || !Multiplayer.HasMultiplayerPeer() || !Multiplayer.IsServer()) return;

        var players = GetTree().GetNodesInGroup("Players");
        foreach (Node node in players)
        {
            if (IsInstanceValid(node) && node.IsInsideTree() && node is Player player)
            {
                Vector2 playerPos = new Vector2(player.GlobalPosition.X, player.GlobalPosition.Z);
                Vector2 zonePos = new Vector2(ZoneCenter.X, ZoneCenter.Z);

                if (playerPos.DistanceTo(zonePos) > CurrentRadius)
                {
                    player.TakeDamage(ZoneDamage);
                }
            }
        }
    }

    // MainManager থেকে গেম ওভার হলে এটি কল হবে
    public void StopZoneTimers()
    {
        _isGameOver = true;
        if (IsInstanceValid(_damageTimer)) _damageTimer.Stop();
        if (IsInstanceValid(_shrinkTimer)) _shrinkTimer.Stop();
    }
}