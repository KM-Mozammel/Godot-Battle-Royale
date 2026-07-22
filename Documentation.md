# 📄 Technical Game Design Document: Project Outlast

# প্রকল্পের নাম: Project Outlast
# ইঞ্জিন ও ভাষা: Godot Engine 4.x (C#)
# নেটওয়ার্কিং: Local Hotspot / LAN (ENetMultiplayerPeer)
# টার্গেট আর্কিটেকচার: Listen-Server (Host-Authoritative System)

১. কোর নেটওয়ার্কিং ও আর্কিটেকচার (Netcode Specification) মাল্টিপ্লেয়ারে বাগ এবং চিটিং এড়াতে গেমটি Host-Authoritative মডেলে চলবে। 
    Host / Server: প্লেয়ার মুভমেন্টের সঠিকতা পরীক্ষা, হেলথ ক্যালকুলেশন, ড্যামেজ রেজিস্ট্রেশন, লুট স্টেট এবং সেফ জোনের টাইমার নিয়ন্ত্রণ করবে।
    
    Client Devices: কেবল ইউজারের ইনপুট (Input Vector, Click Signals) হোস্টের কাছে পাঠাবে এবং হোস্ট থেকে পাওয়া স্টেট স্ক্রিনে রেন্ডার করবে।

    Node Setup:
        MultiplayerSpawner: প্লেয়ার রি-স্পন এবং ডাইনামিক লুট স্পন সিনক্রোনাইজ করার জন্য।

        MultiplayerSynchronizer: প্লেয়ারের Position, Rotation এবং Health সিনক্রোনাইজ করার জন্য।

২. সিস্টেম অ্যান্ড মেকানিক্স স্পেসিফিকেশন (Detailed Mechanics):
    A. প্লেয়ার ও শুটিং সিস্টেম (RayCast vs Netcode)
        Hit Validation: ক্লায়েন্ট ফায়ার বোতাম চাপলে সরাসরি হোস্টের কাছে একটি RPC কল পাঠাবে ([Rpc(MultiplayerApi.RpcMode.AnyPeer)])।

        Damage Calculation: ফায়ার করার লজিক এবং RayCast3D চেক কেবল হোস্ট-এ চলবে। হোস্ট নিশ্চিত করবে যে প্লেয়ার সত্যিই অন্য কাউকে হিট করেছে কি না, এবং হিট হলে ভিকটিমের Health কমাবে।

    B. নেটওয়ার্কড লুট ও ইনভেন্টরি সিস্টেম:
        Race Condition প্রতিরোধ: দুটি প্লেয়ার একই সাথে কোনো লুটের ওপর দাঁড়ালে যেন দুজনই আইটেম না পায়, তার জন্য Pickup লজিক কেবল সার্ভারে এক্সিকিউট হবে।

        Process Flow:
        ১. প্লেয়ার Area3D-তে প্রবেশ করলে BodyEntered ট্রিপল হবে।
        ২. ক্লায়েন্ট হোস্টকে RPC অনুরোধ পাঠাবে: RequestPickup(itemId, playerId)।
        ৩. হোস্ট চেক করবে আইটেমটি খালি আছে কি না। খালি থাকলে আইটেমটি QueueFree() করবে এবং প্লেয়ারের ইনভেন্টরিতে যুক্ত করবে।

    C. সেফ জোন (Dynamic Safe Zone System):
        Optimization Note: প্রোডাকশন/প্রোটোটাইপে CSGCylinder3D পারফরম্যান্সের জন্য ভারী হতে পারে। এর বদলে একটি হালকা MeshInstance3D (Cylinder Shader) ব্যবহার করা শ্রেয়।

        Dynamic Center Logic: প্রতি ফেজে জোন শুধু ছোট হবে না, বরং পূর্বের জোনের ভেতরে একটি র্যান্ডম নতুন কেন্দ্রবিন্দু (Sub-center) বেছে নেবে।

        Damage Tick: প্রতি ১ সেকেন্ড পর পর হোস্ট প্লেয়ারের পজিশন চেক করবে (GlobalPosition.DistanceTo(ZoneCenter) > Radius) এবং জোনের বাইরে থাকলে ড্যামেজ অ্যাপ্লাই করবে।

৩. গুরুত্বপূর্ণ টেকনিক্যাল এজ কেস ও সমাধান (Edge Cases)
    ১. Host Disconnection: লোকাল হটস্পট গেম হওয়ায় হোস্ট গেম ডিসকানেক্ট করলে ম্যাচ শেষ হয়ে যাবে। প্রোটোটাইপিংয়ের জন্য এটি সাধারণ সীমাবদ্ধতা হিসেবে গণ্য হবে।
    ২. Input Lag & Smooth Movement: ক্লায়েন্ট ডিভাইসে মুভমেন্ট স্মুথ রাখতে MultiplayerSynchronizer-এ Interpolation এনাবল রাখতে হবে।
    ৩. RPC Security & Attributes: ক্লায়েন্ট এবং হোস্টের মধ্যে ডেটা ট্রানজিশন সুরক্ষিত রাখতে Godot 4 C#-এর স্ট্যান্ডার্ড RPC এট্রিবিউট মানতে হবে:

        ```csharp
        // Client to Server
        [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
        public void RequestFireRpc() { ... }

        // Server to All Clients
        [Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
        public void UpdateHealthRpc(int newHealth) { ... }

        ```

    ৪. Despawn Memory Management: লুট পিক-আপের সময় QueueFree() সরাসরি ক্লায়েন্টে না ডেকে MultiplayerSpawner-এর মাধ্যমে নেটওয়ার্ক ডিসকানেক্ট সিনক্রোনাইজ করতে হবে, যাতে Null Reference Exception না ঘটে।


৪. রিভাইজড ডেভেলপমেন্ট রোডম্যাপ (Step-by-Step Sprint Plan):

        [ধাপ ১: লবি ও নেটওয়ার্ক কোর] ──► 
        [ধাপ ২: অথরিটেটিভ মুভমেন্ট] ──► 
        [ধাপ ৩: নেটওয়ার্কড শুটিং ও হেলথ] ──► 
        [ধাপ ৪: সাঙ্কেন লুট ও ইনভেন্টরি] ──► [ধাপ ৫: ডাইনামিক সেফ জোন ও UI]

    🔹 ধাপ ১: নেটওয়ার্ক ও লবি আর্কিটেকচার (Netcode Base):
        একটি সিম্পল UI যেখানে IP দিয়ে Host এবং Join করার অপশন থাকবে।

        ENetMultiplayerPeer দিয়ে কানেকশন ইস্টাবলিশ করা এবং কানেক্টেড পিয়ার আইডি (Peer IDs) ট্র্যাক করা।

    🔹 ধাপ ২: স্পনিং ও প্লেয়ার কন্ট্রোল (Networked Spawning)
        একটি সিম্পল Floor এবং কিছু Marker3D তৈরি করা।

        MultiplayerSpawner ব্যবহার করে কানেক্টেড ক্লায়েন্টদের আলাদা আলাদা Marker3D-তে স্পন করা।

        MultiplayerSynchronizer যুক্ত করে অন্য প্লেয়ারদের হাঁটাচলা স্মুথভাবে দেখা নিশ্চিত করা।

    🔹 ধাপ ৩: শুটিং, ড্যামেজ ও হেলথ (Combat System):
        RayCast3D যুক্ত করা।

        ফায়ার ইনপুট দিলে হোস্টে RPC পাঠানো এবং হোস্ট কর্তৃক ভিকটিমের Health কমিয়ে তা সবার কাছে সিনক্রোনাইজ করা।

    🔹 ধাপ ৪: সার্ভার-কন্ট্রোলড লুট সিস্টেম
        ম্যাপে Area3D সমৃদ্ধ একটি গান বা মেডকিট স্পন করা।

        ইন্টারঅ্যাকশন লজিক লিখে সার্ভারের মাধ্যমে আইটেম তুলে নেওয়া এবং ডুপ্লিকেট পিক-আপ বন্ধ করা।

    🔹 ধাপ ৫: সেফ জোন, ভিক্টোরি কন্ডিশন ও UI
        Tween দিয়ে সেফ জোনের ব্যাসার্ধ (Radius) কমানো।

        জোনের বাইরে থাকা প্লেয়ারের হেলথ ক্ষয় করা।

        সার্ভারে জীবিত প্লেয়ারের সংখ্যা গণনা করা; যখন AlivePlayers == 1 হবে, তখন বিজয়ী ঘোষণা করে ম্যাচ শেষ করা।


🛠️ স্প্রিন্ট ১ (Sprint 1) ডেভেলপমেন্ট ট্যাকটিক্সপ্রোটোটাইপিং শুরু করার জন্য ধাপ ১-এর কাজগুলোকে চারভাগে ভাগ করে এগোনো সুবিধাজনক হবে:
    
    1.Network Manager Setup:
        Task 1.1: একটি Autoload C# স্ক্রিপ্ট (NetworkManager.cs) তৈরি করুন যা ENetMultiplayerPeer দিয়ে HostGame(int port) এবং JoinGame(string ip, int port) মেথড নিয়ন্ত্রণ করবে।
 
    2.Player Scene Template:
        Task 1.2: একটি CharacterBody3D নোড নিয়ে তাতে CollisionShape3D, ক্যামেরা রুট এবং একটি MultiplayerSynchronizer যুক্ত করুন।
 
    3.Spawning Logic:
        Task 1.3: প্রধান সিনের SpawnPoints (যাতে একাধিক Marker3D আছে) প্যারেন্ট নোডটি পয়েন্ট করে একটি MultiplayerSpawner যুক্ত করুন।
    
    4.Authority Binding:
        Task 1.4: প্লেয়ার C# স্ক্রিপ্টে ইনপুট প্রসেসিং লোকাল ইন্সট্যান্সে সীমাবদ্ধ করতে SetProcessInput(IsMultiplayerAuthority()) চেক ব্যবহার করুন।


Doing:
Step 1: Network Manger (Autoload / Singleton)

NetworkManager.cs

```csharp
using Godot;
using System;

public partial class NetworkManager : Node
{
	public const int DefaultPort = 7000;
	public const string DefaultAddress = "127.0.0.1";

	public ENetMultiplayerPeer Peer { get; private set; }

	[Signal]
	public delegate void PlayerConnectedEventHandler(long id);

	[Signal]
	public delegate void PlayerDisconnectedEventHandler(long id);

	[Signal]
	public delegate void ServerDisconnectedEventHandler();

	public override void _Ready()
	{
		Multiplayer.PeerConnected += OnPeerConnected;
		Multiplayer.PeerDisconnected += OnPeerDisconnected;
		Multiplayer.ServerDisconnected += OnServerDisconnected;
	}

	public Error HostGame(int port = DefaultPort)
	{
		Peer = new ENetMultiplayerPeer();
		Error error = Peer.CreateServer(port);
		
		if (error != Error.Ok)
		{
			GD.PrintErr($"Failed to start host: {error}");
			return error;
		}

		Multiplayer.MultiplayerPeer = Peer;
		GD.Print($"Host started successfully on port {port}. Local Peer ID: {Multiplayer.GetUniqueId()}");
		return Error.Ok;
	}

	public Error JoinGame(string address = DefaultAddress, int port = DefaultPort)
	{
		Peer = new ENetMultiplayerPeer();
		Error error = Peer.CreateClient(address, port);

		if (error != Error.Ok)
		{
			GD.PrintErr($"Failed to join server at {address}:{port}: {error}");
			return error;
		}

		Multiplayer.MultiplayerPeer = Peer;
		GD.Print($"Connecting to server at {address}:{port}...");
		return Error.Ok;
	}

	private void OnPeerConnected(long id)
	{
		GD.Print($"Peer connected: {id}");
		EmitSignal(SignalName.PlayerConnected, id);
	}

	private void OnPeerDisconnected(long id)
	{
		GD.Print($"Peer disconnected: {id}");
		EmitSignal(SignalName.PlayerDisconnected, id);
	}

	private void OnServerDisconnected()
	{
		GD.Print("Disconnected from server.");
		Multiplayer.MultiplayerPeer = null;
		EmitSignal(SignalName.ServerDisconnected);
	}
}
```

MainManager.cs
```csharp
using Godot;
using Godot.Collections;
using System.Collections.Generic;

public partial class MainManager : Node3D
{
	[Export] public PackedScene PlayerScene;
	[Export] public PackedScene LootItemScene;
	[Export] public NodePath SpawnPointsPath;

	private Control _uiRoot;
	private LineEdit _ipInput;
	private Button _hostButton;
	private Button _joinButton;
	private Node3D _spawnPointsNode;
	private MultiplayerSpawner _playerSpawner;

	private readonly List<Marker3D> _spawnPoints = new();

	public override void _Ready()
	{
		_uiRoot = GetNode<Control>("CanvasLayer/UIRoot");
		_ipInput = GetNode<LineEdit>("CanvasLayer/UIRoot/VBoxContainer/IPInput");
		_hostButton = GetNode<Button>("CanvasLayer/UIRoot/VBoxContainer/HostButton");
		_joinButton = GetNode<Button>("CanvasLayer/UIRoot/VBoxContainer/JoinButton");
		
		// ১. নির্দিষ্ট PlayerSpawner নোডটি খুঁজে নেওয়া
		_playerSpawner = GetNode<MultiplayerSpawner>("PlayerSpawner");

		// ২. কাস্টম স্পন ফাংশন সেট করা (নিশ্চিত করুন Inspector-এ PlayerSpawner-এর Auto Spawn List ফাঁকা আছে)
		_playerSpawner.SpawnFunction = Callable.From<Dictionary, Node>(CustomSpawnPlayer);

		if (SpawnPointsPath != null && !SpawnPointsPath.IsEmpty)
		{
			_spawnPointsNode = GetNode<Node3D>(SpawnPointsPath);

			foreach (Node child in _spawnPointsNode.GetChildren())
			{
				if (child is Marker3D marker)
					_spawnPoints.Add(marker);
			}
		}
		else
		{
			GD.PrintErr("SpawnPointsPath is not assigned in MainManager!");
		}

		_hostButton.Pressed += OnHostPressed;
		_joinButton.Pressed += OnJoinPressed;

		NetworkManager network = GetNode<NetworkManager>("/root/NetworkManager");
		network.PlayerConnected += OnPlayerConnected;
		network.PlayerDisconnected += OnPlayerDisconnected;
	}

	private void OnHostPressed()
	{
		NetworkManager network = GetNode<NetworkManager>("/root/NetworkManager");
		if (network.HostGame() == Error.Ok)
		{
			_uiRoot.Hide();
			_uiRoot.ProcessMode = ProcessModeEnum.Disabled;

			SpawnPlayer(Multiplayer.GetUniqueId());

			// টেস্ট করার জন্য দুটি লুট স্পন করা
			SpawnLoot(new Vector3(2, 1, 2));
			SpawnLoot(new Vector3(-2, 1, -2));
		}
	}

	private void OnJoinPressed()
	{
		NetworkManager network = GetNode<NetworkManager>("/root/NetworkManager");
		string ip = string.IsNullOrEmpty(_ipInput.Text) ? NetworkManager.DefaultAddress : _ipInput.Text;

		if (network.JoinGame(ip) == Error.Ok)
		{
			_uiRoot.Hide();
			_uiRoot.ProcessMode = ProcessModeEnum.Disabled;
		}
	}

	private void OnPlayerConnected(long peerId)
	{
		if (!Multiplayer.IsServer()) return;
		SpawnPlayer(peerId);
	}

	private void OnPlayerDisconnected(long peerId)
	{
		if (!Multiplayer.IsServer()) return;

		Node playerNode = GetNodeOrNull($"Player_{peerId}");
		if (IsInstanceValid(playerNode) && playerNode is Player player)
		{
			player.TakeDamage(player.MaxHealth);
		}
	}

	private void SpawnPlayer(long peerId)
	{
		if (PlayerScene == null)
		{
			GD.PrintErr("PlayerScene is not assigned in MainManager!");
			return;
		}

		Vector3 spawnPos = Vector3.Zero;
		if (_spawnPoints.Count > 0)
		{
			int idx = (int)(GD.Randi() % _spawnPoints.Count);
			spawnPos = _spawnPoints[idx].GlobalPosition;
		}

		var data = new Dictionary
		{
			{ "peer_id", peerId },
			{ "position", spawnPos }
		};

		_playerSpawner.Spawn(data);
	}

	private Node CustomSpawnPlayer(Dictionary data)
	{
		long peerId = (long)data["peer_id"];
		Vector3 position = (Vector3)data["position"];

		Player playerInstance = PlayerScene.Instantiate<Player>();
		playerInstance.Name = $"Player_{peerId}";
		playerInstance.Position = position;

		SetAuthorityRecursive(playerInstance, (int)peerId);

		return playerInstance;
	}

	private void SetAuthorityRecursive(Node node, int peerId)
	{
		node.SetMultiplayerAuthority(peerId);
		foreach (Node child in node.GetChildren())
		{
			SetAuthorityRecursive(child, peerId);
		}
	}

	private void SpawnLoot(Vector3 position)
	{
		if (!Multiplayer.IsServer()) return;
		if (LootItemScene == null)
		{
			GD.PrintErr("LootItemScene is not assigned in MainManager Inspector!");
			return;
		}

		var loot = LootItemScene.Instantiate<LootItem>();
		loot.Position = position;
		
		// LootSpawner অটোমেটিক এই নোডকে নেটওয়ার্কে সিঙ্ক করে পাঠাবে (Auto Spawn List অনুযায়ী)
		AddChild(loot, true); 
	}

	public void CheckVictoryCondition()
	{
		if (!Multiplayer.IsServer()) return;

		GetTree().CreateTimer(0.1f).Timeout += () =>
		{
			var alivePlayers = GetTree().GetNodesInGroup("Players");

			if (alivePlayers.Count == 1)
			{
				Player winner = alivePlayers[0] as Player;
				GD.Print($"🏆 [Server] GAME OVER! Winner is: {winner.Name}");

				var safeZone = GetNodeOrNull<SafeZone>("SafeZone");
				safeZone?.StopZoneTimers();

				Rpc(nameof(ShowVictoryScreenRpc), winner.Name);
			}
		};
	}

	[Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
	private void ShowVictoryScreenRpc(string winnerName)
	{
		GD.Print($"🎉 Winner Announced: {winnerName} won the match!");
	}
}


```
Player.cs

```csharp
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

		// Input.MouseMode = Input.MouseModeEnum.Captured; //lock mouse inside game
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

	// Player.cs

	// Player.cs

	// Player.cs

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


```


LootItem.cs
```csharp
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

```


SafeZone.cs
```csharp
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

        CurrentRadius = Mathf.Max(CurrentRadius * 0.8f, 5.0f);
        Rpc(nameof(SyncZoneRadiusRpc), CurrentRadius);

        GD.Print($"[Server] Safe Zone Shrinked! New Radius: {CurrentRadius}");
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void SyncZoneRadiusRpc(float newRadius)
    {
        CurrentRadius = newRadius;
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

```


আমি যা যা করতে পারতেচিঃ 

১। রান করলে, দুইটি windows দেকতে পাইতেচি।
২। একটিতে Host, আরেকতিতে Join করতে পারতেচি।
৩। দুইতি Window থেকে দুইতি ক্যারেক্টার নাড়াতে পারতেচি।
৪। মাউস লেফ ক্লিক করলে, হেলত করতেচে এবন ০ হলে, প্লেয়ার ব্যানিশ হয়ে যাচ্চে। 
৫। হেলত কমলে লোট কালেক্ট করতে পারচি এবন লাইফ বাড়চে। 
৬। একটি জোন তৈরি হচ্চে, জোনের বাইরে থাকলে আস্তে আস্তে লাইফ কমে, প্লেয়ার ব্যানিশ হচ্চে। 