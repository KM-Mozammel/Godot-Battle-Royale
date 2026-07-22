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
	private MultiplayerSpawner _lootSpawner;

	private readonly List<Marker3D> _spawnPoints = new();

	public override void _Ready()
	{
		// ১. UI প্যানেল বাধ্যতামূলক দৃশ্যমান রাখা
		_uiRoot = GetNodeOrNull<Control>("CanvasLayer/UIRoot");
		if (_uiRoot != null)
		{
			_uiRoot.Show();
			_uiRoot.ProcessMode = ProcessModeEnum.Inherit;
			GD.Print($"[MAIN DEBUG] Lobby UI Force Shown for Peer: {(Multiplayer.HasMultiplayerPeer() ? Multiplayer.GetUniqueId() : 0)}");
		}
		else
		{
			GD.PrintErr("❌ [MAIN DEBUG] ERROR: CanvasLayer/UIRoot NOT FOUND!");
		}

		Input.MouseMode = Input.MouseModeEnum.Visible;

		_ipInput = GetNodeOrNull<LineEdit>("CanvasLayer/UIRoot/VBoxContainer/IPInput");
		_hostButton = GetNodeOrNull<Button>("CanvasLayer/UIRoot/VBoxContainer/HostButton");
		_joinButton = GetNodeOrNull<Button>("CanvasLayer/UIRoot/VBoxContainer/JoinButton");

		// ২. স্পনার সেটআপ
		_playerSpawner = GetNode<MultiplayerSpawner>("PlayerSpawner");
		_lootSpawner = GetNodeOrNull<MultiplayerSpawner>("LootSpawner");

		_playerSpawner.SpawnFunction = Callable.From<Dictionary, Node>(CustomSpawnPlayer);

		// ৩. স্পন পয়েন্ট সংগ্রহ
		if (SpawnPointsPath != null && !SpawnPointsPath.IsEmpty)
		{
			_spawnPointsNode = GetNode<Node3D>(SpawnPointsPath);
			_spawnPoints.Clear();

			foreach (Node child in _spawnPointsNode.GetChildren())
			{
				if (child is Marker3D marker)
					_spawnPoints.Add(marker);
			}
		}
		else
		{
			GD.PrintErr("SpawnPointsPath is not assigned in MainManager Inspector!");
		}

		// ৪. বাটন ইভেন্ট বাইন্ডিং
		if (_hostButton != null) _hostButton.Pressed += OnHostPressed;
		if (_joinButton != null) _joinButton.Pressed += OnJoinPressed;

		// ৫. NetworkManager ইভেন্ট সেফ সাবস্ক্রিপশন
		NetworkManager network = GetNodeOrNull<NetworkManager>("/root/NetworkManager");
		if (network != null)
		{
			network.PlayerConnected -= OnPlayerConnected;
			network.PlayerDisconnected -= OnPlayerDisconnected;

			network.PlayerConnected += OnPlayerConnected;
			network.PlayerDisconnected += OnPlayerDisconnected;
		}

		// ৬. গেম ওভার হলে বা লবিতে ফিরলে HUD প্যানেল দুটি নিশ্চিত লুকিয়ে রাখা
		HUDManager hud = GetNodeOrNull<HUDManager>("CanvasLayer/HUDManager");
		if (hud == null)
		{
			hud = GetTree().Root.FindChild("HUDManager", recursive: true, owned: false) as HUDManager;
		}
		if (hud != null)
		{
			hud.GetNodeOrNull<Control>("DeathPanel")?.Hide();
			hud.GetNodeOrNull<Control>("VictoryPanel")?.Hide();
		}
	}

	public override void _ExitTree()
	{
		if (_hostButton != null) _hostButton.Pressed -= OnHostPressed;
		if (_joinButton != null) _joinButton.Pressed -= OnJoinPressed;

		NetworkManager network = GetNodeOrNull<NetworkManager>("/root/NetworkManager");
		if (network != null)
		{
			network.PlayerConnected -= OnPlayerConnected;
			network.PlayerDisconnected -= OnPlayerDisconnected;
		}
	}

	private void OnHostPressed()
	{
		NetworkManager network = GetNode<NetworkManager>("/root/NetworkManager");
		network.ResetNetwork();

		if (network.HostGame() == Error.Ok)
		{
			_uiRoot?.Hide();

			// Host করার সাথে সাথে SafeZone অন করা
			var safeZone = GetNodeOrNull<SafeZone>("MeshInstance3D") ?? GetNodeOrNull<SafeZone>("SafeZone");
			if (safeZone != null)
			{
				safeZone.Show();
				safeZone.SetProcess(true);
				safeZone.SetPhysicsProcess(true);
			}

			SpawnPlayer(Multiplayer.GetUniqueId());

			SpawnLoot(new Vector3(0, 0.5f, 3));
			SpawnLoot(new Vector3(0, 0.5f, -3));
		}
	}

	private void OnJoinPressed()
	{
		NetworkManager network = GetNode<NetworkManager>("/root/NetworkManager");
		network.ResetNetwork();

		string ip = string.IsNullOrEmpty(_ipInput?.Text) ? NetworkManager.DefaultAddress : _ipInput.Text;

		if (network.JoinGame(ip) == Error.Ok)
		{
			_uiRoot?.Hide();
		}
	}

	private void OnPlayerConnected(long peerId)
	{
		if (!Multiplayer.HasMultiplayerPeer() || !Multiplayer.IsServer()) return;
		GD.Print($"[MainManager] Spawning connected player with Peer ID: {peerId}");
		SpawnPlayer(peerId);
	}

	private void OnPlayerDisconnected(long peerId)
	{
		if (!Multiplayer.HasMultiplayerPeer() || !Multiplayer.IsServer()) return;

		Node playerNode = GetNodeOrNull($"Player_{peerId}");
		if (IsInstanceValid(playerNode) && playerNode is Player player)
		{
			player.TakeDamage(player.MaxHealth);
		}
	}

	private void SpawnPlayer(long peerId)
	{
		if (PlayerScene == null) return;

		Vector3 spawnPos = Vector3.Zero;

		if (_spawnPoints.Count > 0)
		{
			int idx = (int)(Mathf.Abs(peerId) % _spawnPoints.Count);
			spawnPos = _spawnPoints[idx].GlobalPosition;
		}
		else
		{
			float xOffset = (peerId == 1) ? 4.0f : -4.0f;
			spawnPos = new Vector3(xOffset, 1.0f, 0);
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
		if (!Multiplayer.HasMultiplayerPeer() || !Multiplayer.IsServer()) return;
		if (LootItemScene == null)
		{
			GD.PrintErr("LootItemScene is not assigned in MainManager Inspector!");
			return;
		}

		var loot = LootItemScene.Instantiate<LootItem>();
		loot.Name = $"Loot_{GD.Randi()}";
		loot.Position = position;

		AddChild(loot, true);
	}

	public void CheckVictoryCondition()
	{
		if (!Multiplayer.HasMultiplayerPeer() || !Multiplayer.IsServer()) return;

		GetTree().CreateTimer(0.1f).Timeout += () =>
		{
			var alivePlayers = GetTree().GetNodesInGroup("Players");

			if (alivePlayers.Count <= 1)
			{
				var safeZone = GetNodeOrNull<SafeZone>("MeshInstance3D") ?? GetNodeOrNull<SafeZone>("SafeZone");
				safeZone?.StopZoneTimers();

				if (alivePlayers.Count == 1)
				{
					Player winner = alivePlayers[0] as Player;
					GD.Print($"🏆 [Server] GAME OVER! Winner is: {winner.Name}");

					Rpc(nameof(ShowVictoryScreenRpc), winner.Name);
				}
			}
		};
	}

	[Rpc(MultiplayerApi.RpcMode.Authority, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
	private void ShowVictoryScreenRpc(string winnerName)
	{
		GD.Print($"🎉 Winner Announced: {winnerName} won the match!");

		var players = GetTree().GetNodesInGroup("Players");
		foreach (Node node in players)
		{
			if (node is Player player)
			{
				player.SetProcessInput(false);
				player.SetPhysicsProcess(false);
			}
		}

		Input.MouseMode = Input.MouseModeEnum.Visible;

		HUDManager hud = GetNodeOrNull<HUDManager>("CanvasLayer/HUDManager");
		if (hud == null)
		{
			hud = GetTree().Root.FindChild("HUDManager", recursive: true, owned: false) as HUDManager;
		}

		hud?.ShowVictoryScreen(winnerName);
	}
}
