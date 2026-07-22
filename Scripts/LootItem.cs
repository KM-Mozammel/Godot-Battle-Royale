using Godot;

public partial class LootItem : Area3D
{
	[Export] public int HealAmount = 25;
	private bool _isPickedUp = false;

	public override void _Ready()
	{
		BodyEntered += OnBodyEntered;
	}

	private void OnBodyEntered(Node3D body)
	{
		if (!Multiplayer.IsServer()) return;
		if (_isPickedUp) return;

		// Group check বা Type check
		if (body.IsInGroup("Players") || body is Player)
		{
			if (body is Player player)
			{
				// প্লেয়ারের যদি ড্যামেজ খেয়ে থাকে (CurrentHealth < MaxHealth)
				if (player.CurrentHealth < player.MaxHealth)
				{
					_isPickedUp = true;
					player.Heal(HealAmount);
					GD.Print($"[Server] {player.Name} picked up item! Healed: {HealAmount}");
					QueueFree();
				}
				else
				{
					GD.Print($"[Server] {player.Name} tried to pick loot, but health is already full!");
				}
			}
		}
	}
}
