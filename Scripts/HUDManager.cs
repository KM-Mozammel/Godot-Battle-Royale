using Godot;

public partial class HUDManager : Node
{
	private Control _deathPanel;
	private Control _victoryPanel;
	private Label _winnerText;
	private Button _restartBtn;

	private bool _isDead = false;

	public override void _Ready()
	{
		_deathPanel = GetNodeOrNull<Control>("DeathPanel");
		_victoryPanel = GetNodeOrNull<Control>("VictoryPanel");
		_winnerText = GetNodeOrNull<Label>("VictoryPanel/WinnerText");
		_restartBtn = GetNodeOrNull<Button>("VictoryPanel/RestartButton");

		// 🔍 DEBUG 1: Node Path & Initialization Checks
		GD.Print($"[HUD DEBUG] Init - Peer ID: {(Multiplayer.HasMultiplayerPeer() ? Multiplayer.GetUniqueId() : 0)}");
		GD.Print($"[HUD DEBUG] _deathPanel Found: {_deathPanel != null}");
		GD.Print($"[HUD DEBUG] _victoryPanel Found: {_victoryPanel != null}");
		GD.Print($"[HUD DEBUG] _restartBtn Found: {_restartBtn != null}");

		_deathPanel?.Hide();
		_victoryPanel?.Hide();

		if (_restartBtn != null)
		{
			_restartBtn.Pressed += OnRestartPressed;
			GD.Print("[HUD DEBUG] RestartButton Pressed event successfully bound.");
		}
		else
		{
			GD.PrintErr("❌ [HUD DEBUG] ERROR: RestartButton is NULL! Check Scene Tree Node Path.");
		}
	}

	public void ShowDeathScreen()
	{
		_isDead = true;
		GD.Print($"[HUD DEBUG] ShowDeathScreen triggered for Peer ID: {Multiplayer.GetUniqueId()}");
		_deathPanel?.Show();
		_victoryPanel?.Hide();
		Input.MouseMode = Input.MouseModeEnum.Visible;
	}

	public void ShowVictoryScreen(string winnerName)
	{
		bool isServer = Multiplayer.HasMultiplayerPeer() && Multiplayer.IsServer();
		int currentPeerId = Multiplayer.HasMultiplayerPeer() ? Multiplayer.GetUniqueId() : 0;

		GD.Print($"[HUD DEBUG] ShowVictoryScreen called for: {winnerName}. Peer ID: {currentPeerId}, IsServer: {isServer}");

		// 💡 FIX 1: Client মারা গেলে স্কিপ করবে, কিন্তু Host ডিভাইসে প্লেয়ার মারা গেলেও UI দেখাবে যেন রিস্টার্ট দিতে পারে
		if (_isDead && !isServer)
		{
			GD.Print($"[HUD DEBUG] Client Player (ID: {currentPeerId}) is dead, skipping Victory Screen.");
			return;
		}

		_victoryPanel?.Show();

		if (_winnerText != null)
		{
			_winnerText.Text = $"🏆 VICTORY!\n{winnerName} Won The Match!";
		}

		Input.MouseMode = Input.MouseModeEnum.Visible;

		if (_restartBtn != null)
		{
			_restartBtn.Visible = isServer;
			_restartBtn.Disabled = !isServer;

			if (isServer)
			{
				_restartBtn.MoveToFront();
			}

			GD.Print($"[HUD DEBUG] RestartBtn Configured - Visible: {_restartBtn.Visible}, Disabled: {_restartBtn.Disabled}, Position: {_restartBtn.GlobalPosition}");
		}
		else
		{
			GD.PrintErr("❌ [HUD DEBUG] Cannot configure RestartBtn because reference is NULL!");
		}
	}

	private void OnRestartPressed()
	{
		int peerId = Multiplayer.HasMultiplayerPeer() ? Multiplayer.GetUniqueId() : 0;
		bool isServer = Multiplayer.HasMultiplayerPeer() && Multiplayer.IsServer();

		GD.Print($"👆 [HUD DEBUG] Restart Match Button CLICKED by Peer ID: {peerId} (IsServer: {isServer})");

		if (isServer)
		{
			GD.Print("[HUD DEBUG] Broadcasting RestartMatchRpc to all connected peers...");

			// 💡 CallLocal = true দিয়ে RPC পাঠানো যেন Host এবং Client উভয়েই একই সাথে ট্রিগার পায়
			Rpc(nameof(RestartMatchRpc));
		}
		else
		{
			GD.PrintErr("⚠️ [HUD DEBUG] Restart pressed by Non-Server Peer! Ignored.");
		}
	}

	[Rpc(MultiplayerApi.RpcMode.AnyPeer, CallLocal = true, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
	private void RestartMatchRpc()
	{
		int currentPeerId = Multiplayer.HasMultiplayerPeer() ? Multiplayer.GetUniqueId() : 0;
		GD.Print($"📢 [HUD DEBUG] RestartMatchRpc Executing on Peer ID: {currentPeerId}");

		Input.MouseMode = Input.MouseModeEnum.Visible;

		// ১. ১টি ফ্রেম ডিলে দেওয়া যাতে নেটওয়ার্ক RPC সফলভাবে সম্পন্ন হয়
		GetTree().CreateTimer(0.05f).Timeout += () =>
		{
			NetworkManager network = GetNodeOrNull<NetworkManager>("/root/NetworkManager");
			network?.DisconnectAndCleanup();

			// ২. সেফলি মেইন লবি সীন রিলোড করা
			GetTree().ReloadCurrentScene();
		};
	}
}
