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
