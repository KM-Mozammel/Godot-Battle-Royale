using Godot;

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
        ResetNetwork();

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
        ResetNetwork();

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
        DisconnectAndCleanup();
        EmitSignal(SignalName.ServerDisconnected);
    }

    public void DisconnectAndCleanup()
    {
        if (Multiplayer != null && Multiplayer.MultiplayerPeer != null)
        {
            if (Multiplayer.MultiplayerPeer.GetConnectionStatus() != MultiplayerPeer.ConnectionStatus.Disconnected)
            {
                Multiplayer.MultiplayerPeer.Close();
            }
            Multiplayer.MultiplayerPeer = null;
        }

        Peer = null;
        GD.Print("[NetworkManager] Network session reset safely.");
    }

    public void ResetNetwork()
    {
        DisconnectAndCleanup();
    }
}