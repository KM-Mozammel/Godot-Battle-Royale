using Godot;

public partial class LootItem : Area3D
{
	[Export] public int HealAmount = 25;
	private bool _isPickedUp = false;

	public override void _Ready()
	{
		// ১. সার্ভার লজিক: কেবল সার্ভারেই পলিগন / বডি এন্ট্রি কানেক্ট করা নিরাপদ
		BodyEntered += OnBodyEntered;

		// ২. ক্লায়েন্ট ভিজ্যুয়াল সেফটি চেক
		var mesh = GetNodeOrNull<MeshInstance3D>("MeshInstance3D");

		long peerId = Multiplayer.GetUniqueId();
		bool isServer = Multiplayer.IsServer();
		string role = isServer ? "HOST" : $"CLIENT ({peerId})";

		if (mesh != null)
		{
			GD.Print($"    -> Mesh Position  : {mesh.Position}");
			GD.Print($"    -> Mesh Scale     : {mesh.Scale}");
			mesh.Visible = true;
		}
		else
		{
			GD.PrintErr($"    -> MeshInstance3D MISSING on {role}!");
		}

		Visible = true;
	}

	private void OnBodyEntered(Node3D body)
	{
		// সার্ভার ছাড়া অন্য কেউ পিকআপ লজিক প্রসেস করবে না
		if (!Multiplayer.IsServer()) return;
		if (_isPickedUp) return;

		// প্লেয়ার গ্রুপ বা প্লেয়ার টাইপ চেক
		if (body.IsInGroup("Players") || body is Player)
		{
			if (body is Player player)
			{
				// প্লেয়ারের যদি লাইফ কম থাকে
				if (player.CurrentHealth < player.MaxHealth)
				{
					_isPickedUp = true;
					player.Heal(HealAmount);
					GD.Print($"[Server] {player.Name} picked up item! Healed: {HealAmount}");

					// ডুপ্লিকেট ইন্টারঅ্যাকশন এড়াতে কলিশন সাথে সাথে ডিসেবল করা
					SetDeferred(Area3D.PropertyName.Monitoring, false);

					// MultiplayerSpawner যাতে নিখুঁতভাবে নোডটি নেটওয়ার্ক থেকে ডিলিট করে
					QueueFree();
				}
			}
		}
	}
}
