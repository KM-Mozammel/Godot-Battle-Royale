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

	[Export] public AudioStream FireSfx;
	[Export] public AudioStream DamageSfx;

	private AudioStreamPlayer3D _audioPlayer;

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
			CreateCrosshairUI();
		}

		if (IsMultiplayerAuthority())
		{
			GD.Print($"[PLAYER DEBUG] Local Player '{Name}' spawned at GlobalPosition: {GlobalPosition}");
			if (_camera != null)
			{
				GD.Print($"[PLAYER DEBUG] Camera GlobalPosition: {_camera.GlobalPosition}");
			}
		}

		_audioPlayer = new AudioStreamPlayer3D();
		_audioPlayer.MaxDistance = 50.0f; // ৫০ মিটারের বাইরে সাউন্ড শোনা যাবে না
		AddChild(_audioPlayer);
	}

	private void CreateCrosshairUI()
	{
		// স্ক্রিনের ঠিক মাঝখানে একটি ছোট প্লাস চিহ্ন (+) ক্রসহেয়ার হিসেবে বসাবে
		var canvas = new CanvasLayer();
		var label = new Label();
		label.Text = "+";
		label.HorizontalAlignment = HorizontalAlignment.Center;
		label.VerticalAlignment = VerticalAlignment.Center;
		label.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

		canvas.AddChild(label);
		AddChild(canvas);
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
		query.Exclude = new Godot.Collections.Array<Rid> { GetRid() };

		var result = spaceState.IntersectRay(query);
		Vector3 hitPoint = rayEnd;

		if (result.Count > 0)
		{
			hitPoint = (Vector3)result["position"];
			Node collider = (Node)result["collider"];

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

		// RpcMode.AnyPeer দেওয়ার কারণে এখন আর Authority এরর আসবে না
		Rpc(nameof(ShowBulletImpactRpc), rayStart, hitPoint);
	}

	// AnyPeer এ পরিবর্তন করা হয়েছে
	[Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
	private void ShowBulletImpactRpc(Vector3 start, Vector3 end)
	{
		if (!IsInsideTree()) return;

		// ট্রাসার লাইন স্পন করা
		var tracer = new BulletTracer();
		GetTree().Root.AddChild(tracer);
		tracer.Setup(start, end);

		// ফায়ারিং ৩ডি সাউন্ড প্লে করা
		if (FireSfx != null && _audioPlayer != null)
		{
			_audioPlayer.Stream = FireSfx;
			_audioPlayer.Play();
		}
	}
	// [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
	// private void ShowBulletImpactRpc(Vector3 start, Vector3 end)
	// {
	// 	// নোডটি Scene Tree-তে আছে কিনা তা চেক করে এরর এড়ানো
	// 	if (!IsInsideTree()) return;

	// 	var meshInst = new MeshInstance3D();
	// 	var sphereMesh = new SphereMesh { Radius = 0.08f, Height = 0.16f };
	// 	meshInst.Mesh = sphereMesh;

	// 	GetTree().Root.AddChild(meshInst);
	// 	meshInst.GlobalPosition = end;

	// 	GetTree().CreateTimer(0.5f).Timeout += () =>
	// 	{
	// 		if (GodotObject.IsInstanceValid(meshInst))
	// 		{
	// 			meshInst.QueueFree();
	// 		}
	// 	};
	// }

	public void TakeDamage(int damage)
	{
		if (!Multiplayer.IsServer()) return;

		CurrentHealth = Mathf.Max(CurrentHealth - damage, 0);
		GD.Print($"[Server] {Name} took damage! HP left: {CurrentHealth}");

		Rpc(nameof(SyncHealthRpc), CurrentHealth);

		if (CurrentHealth <= 0)
		{
			GD.Print($"[Server] Player {Name} died!");

			long targetPeerId = (long)GetMultiplayerAuthority();

			// 💡 int[] GetPeers() ব্যবহার করে ক্লিন চেক
			bool isPeerConnected = false;
			if (targetPeerId == 1) // Host নিজে
			{
				isPeerConnected = true;
			}
			else
			{
				int[] connectedPeers = Multiplayer.GetPeers();
				foreach (int peerId in connectedPeers)
				{
					if (peerId == targetPeerId)
					{
						isPeerConnected = true;
						break;
					}
				}
			}

			// ক্লায়েন্ট এখনো কানেক্টেড থাকলে তাকে Death UI দেখানোর RPC পাঠানো
			if (isPeerConnected)
			{
				RpcId(targetPeerId, nameof(ClientShowDeathUiRpc));
			}

			RemoveFromGroup("Players");

			if (GetParent() is MainManager mainManager)
			{
				mainManager.CheckVictoryCondition();
			}

			// 0.1s ডিলে দিয়ে Despawn করা যেন RPC মেসেজ ক্লায়েন্ট পেয়ে যায়
			GetTree().CreateTimer(0.1f).Timeout += () =>
			{
				if (GodotObject.IsInstanceValid(this))
				{
					DespawnNetworked();
				}
			};
		}
	}

	private async void DespawnNetworked()
	{
		// ইনপুট এবং ফিজিক্স প্রসেস বন্ধ
		SetProcessInput(false);
		SetPhysicsProcess(false);

		// ১. সিঙ্ক্রোনাইজার বন্ধ ও রিমুভ
		var sync = GetNodeOrNull<MultiplayerSynchronizer>("MultiplayerSynchronizer");
		if (sync != null && IsInstanceValid(sync))
		{
			sync.SetProcess(false);
			sync.SetPhysicsProcess(false);
			sync.QueueFree();
		}

		// ২. ১ ফ্রেম অপেক্ষা
		if (IsInsideTree())
		{
			await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
		}

		// ৩. নোড রিমুভ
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

	[Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
	private void ClientShowDeathUiRpc()
	{
		// সিনের যে স্থানেই থাকুক HUDManager খুঁজে বের করা
		HUDManager hud = GetTree().Root.FindChild("HUDManager", recursive: true, owned: false) as HUDManager;

		if (hud != null)
		{
			hud.ShowDeathScreen();
		}
		else
		{
			GD.PrintErr("❌ [ERROR] HUDManager node not found when showing Death Screen!");
		}
	}

}
