using Godot;
using System;

public partial class Player : CharacterBody3D
{
	[Export] public float Speed = 5.0f;
	[Export] public float JumpVelocity = 4.5f;
	[Export] public int MaxHealth = 100;

	public int CurrentHealth { get; private set; }

	private Camera3D _camera;
	private Label3D _healthDisplay;

	public override void _Ready()
	{
		AddToGroup("Players");

		_camera = GetNodeOrNull<Camera3D>("Camera3D");
		_healthDisplay = GetNodeOrNull<Label3D>("HealthLabel");

		CurrentHealth = MaxHealth;
		UpdateHealthUI();

		bool isLocalPlayer = IsMultiplayerAuthority();

		if (_camera != null)
		{
			_camera.Current = isLocalPlayer;
		}

		SetProcessInput(true);
		SetPhysicsProcess(isLocalPlayer);

		if (IsMultiplayerAuthority())
		{
			Input.MouseMode = Input.MouseModeEnum.Captured;
		}
	}

	public override void _Input(InputEvent @event)
	{
		if (!IsMultiplayerAuthority()) return;

		if (@event is InputEventMouseButton mouseBtn && mouseBtn.Pressed && mouseBtn.ButtonIndex == MouseButton.Left)
		{
			if (_camera == null) return;

			// ক্যামেরার Global Transform থেকে সঠিক Forward Vector নেওয়া
			Vector3 camOrigin = _camera.GlobalPosition;

			// Transform.Basis.Z হলো পেছনের দিক, তাই '-' দিলে সোজা সামনের দিক পাওয়া যাবে
			Vector3 camForward = -_camera.GlobalTransform.Basis.Z.Normalized();

			RpcId(1, nameof(RequestFireRpc), camOrigin, camForward);
		}
	}

	public override void _PhysicsProcess(double delta)
	{
		if (!IsMultiplayerAuthority()) return;

		Vector3 velocity = Velocity;

		if (!IsOnFloor())
		{
			velocity += GetGravity() * (float)delta;
		}

		if (Input.IsActionJustPressed("ui_accept") && IsOnFloor())
		{
			velocity.Y = JumpVelocity;
		}

		Vector2 inputDir = Input.GetVector("ui_left", "ui_right", "ui_up", "ui_down");
		Vector3 direction = (Transform.Basis * new Vector3(inputDir.X, 0, inputDir.Y)).Normalized();

		if (direction != Vector3.Zero)
		{
			velocity.X = direction.X * Speed;
			velocity.Z = direction.Z * Speed;
		}
		else
		{
			velocity.X = Mathf.MoveToward(Velocity.X, 0, Speed);
			velocity.Z = Mathf.MoveToward(Velocity.Z, 0, Speed);
		}

		Velocity = velocity;
		MoveAndSlide();
	}

	[Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
	private void RequestFireRpc(Vector3 camOrigin, Vector3 camForward)
	{
		if (!Multiplayer.IsServer()) return;

		var spaceState = GetWorld3D().DirectSpaceState;
		Vector3 rayStart = camOrigin;
		Vector3 rayEnd = rayStart + (camForward * 100.0f);

		var query = PhysicsRayQueryParameters3D.Create(rayStart, rayEnd);

		// নিজের শরীরের সব Collision RID বাদ দেওয়া
		query.Exclude = new Godot.Collections.Array<Rid> { GetRid() };

		var result = spaceState.IntersectRay(query);

		if (result.Count > 0)
		{
			Node collider = (Node)result["collider"];
			GD.Print($"[Server] {Name} HIT -> {collider.Name}");

			// যদি অন্য কোনো প্লেয়ারকে বা তার চাইল্ড Collision-কে হিট করে
			Player victim = collider as Player;
			if (victim == null && collider.GetParent() is Player parentPlayer)
			{
				victim = parentPlayer;
			}

			if (victim != null && victim != this)
			{
				victim.TakeDamage(25);
			}
		}
		else
		{
			GD.Print($"[Server] {Name} Fired from {rayStart} towards {rayEnd} but MISSED.");
		}
	}

	public void TakeDamage(int damage)
	{
		if (!Multiplayer.IsServer()) return;

		CurrentHealth = Mathf.Max(CurrentHealth - damage, 0);
		GD.Print($"[Server] {Name} took damage! HP left: {CurrentHealth}");

		Rpc(nameof(SyncHealthRpc), CurrentHealth);

		if (CurrentHealth <= 0)
		{
			GD.Print($"[Server] Player {Name} died!");

			if (GetParent() is MainManager mainManager)
			{
				mainManager.CheckVictoryCondition();
			}

			// C++ Engine Cache Error সম্পূর্ণ বন্ধ করার নিরাপদ উপায়
			DespawnNetworked();
		}
	}

	private async void DespawnNetworked()
	{
		// ১. প্লেয়ারকে "Players" গ্রুপ থেকে সরিয়ে নেওয়া
		if (IsInGroup("Players"))
		{
			RemoveFromGroup("Players");
		}

		// ২. MultiplayerSynchronizer টিকে আগে নোড ট্রি থেকে রিমুভ ও ফ্রি করে দেওয়া
		// এটি স্পনার প্লেয়ার ডিলিট করার আগেই নেটওয়ার্ক সিঙ্ক্রোনাইজেশন নিরাপদভাবে বন্ধ করে দেয়
		var sync = GetNodeOrNull<MultiplayerSynchronizer>("MultiplayerSynchronizer");
		if (sync != null && IsInstanceValid(sync))
		{
			sync.SetProcess(false);
			sync.SetPhysicsProcess(false);
			sync.QueueFree(); // সিঙ্ক্রোনাইজার আগে ডিলিট হবে
		}

		// ৩. ১ ফ্রেম অপেক্ষা করা যেন সিঙ্ক্রোনাইজার মেমোরি থেকে পুরোপুরি ক্লিন হয়
		if (IsInsideTree())
		{
			await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
		}

		// ৪. এবার প্লেয়ার নোডকে ফ্রি করা
		if (IsInstanceValid(this))
		{
			QueueFree();
		}
	}

	public void Heal(int amount)
	{
		if (!Multiplayer.IsServer()) return;

		CurrentHealth = Mathf.Min(CurrentHealth + amount, MaxHealth);
		Rpc(nameof(SyncHealthRpc), CurrentHealth);
	}

	[Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
	private void SyncHealthRpc(int newHealth)
	{
		CurrentHealth = newHealth;
		UpdateHealthUI();
	}

	private void UpdateHealthUI()
	{
		if (_healthDisplay != null)
		{
			_healthDisplay.Text = $"HP: {CurrentHealth}";
		}
	}

	[Export] public float MouseSensitivity = 0.003f;

	public override void _UnhandledInput(InputEvent @event)
	{
		if (!IsMultiplayerAuthority()) return;

		// ESC চাপলে মাউস কার্সার ফ্রি করার ব্যবস্থা (UI ইন্টারঅ্যাকশনের জন্য)
		if (@event.IsActionPressed("ui_cancel"))
		{
			Input.MouseMode = Input.MouseModeEnum.Visible;
		}

		if (@event is InputEventMouseButton mouseBtn && mouseBtn.Pressed && mouseBtn.ButtonIndex == MouseButton.Left)
		{
			if (Input.MouseMode == Input.MouseModeEnum.Visible)
			{
				Input.MouseMode = Input.MouseModeEnum.Captured;
			}
		}

		// মাউস দিয়ে ক্যামেরা ও প্লেয়ার ঘোরানোর লজিক
		if (@event is InputEventMouseMotion mouseMotion)
		{
			// প্লেয়ারকে Y-axis এ ঘোরানো (ডানে-বামে)
			RotateY(-mouseMotion.Relative.X * MouseSensitivity);

			// ক্যামেরাকে X-axis এ ঘোরানো (উপরে-নিচে)
			if (_camera != null)
			{
				Vector3 camRot = _camera.Rotation;
				camRot.X -= mouseMotion.Relative.Y * MouseSensitivity;
				// ক্যামেরা যেন বেশি উপরে বা নিচে উল্টে না যায় (Clamping)
				camRot.X = Mathf.Clamp(camRot.X, Mathf.DegToRad(-80), Mathf.DegToRad(80));
				_camera.Rotation = camRot;
			}
		}
	}
}
