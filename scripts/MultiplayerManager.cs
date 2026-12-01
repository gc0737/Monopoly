using Godot;
using System;

public partial class MultiplayerManager : Node
{
    // ==========================================
    // NETWORK SETTINGS
    // ==========================================

    [Export] public int Port = 7000;
    [Export] public int MaxClients = 3;

    // ==========================================
    // MENU CONNECTIONS
    // ==========================================

    [Export] public Button HostButton;
    [Export] public Button JoinButton;
    [Export] public Button DisconnectButton;

    [Export] public LineEdit IPAddress;
    [Export] public Label ConnectionStatus;

    private ENetMultiplayerPeer _peer;

    // ==========================================
    // INITIALIZATION
    // ==========================================

    public override void _Ready()
    {
        if (HostButton != null)
            HostButton.Pressed += HostGame;

        if (JoinButton != null)
            JoinButton.Pressed += JoinGame;

        if (DisconnectButton != null)
            DisconnectButton.Pressed += DisconnectGame;

        Multiplayer.PeerConnected += OnPeerConnected;

        Multiplayer.PeerDisconnected += OnPeerDisconnected;

        Multiplayer.ConnectedToServer += OnConnectedToServer;

        Multiplayer.ConnectionFailed += OnConnectionFailed;

        Multiplayer.ServerDisconnected += OnServerDisconnected;

        if (IPAddress != null &&
            string.IsNullOrWhiteSpace(IPAddress.Text))
        {
            IPAddress.Text = "127.0.0.1";
        }

        SetConnectedUI(false);

        UpdateStatus("Not connected.");

        GD.Print("MultiplayerManager is ready.");
    }

    // ==========================================
    // HOST GAME
    // ==========================================

    public void HostGame()
    {
        if (_peer != null)
            return;

        _peer = new ENetMultiplayerPeer();

        Error error = _peer.CreateServer(
            Port,
            MaxClients
        );

        if (error != Error.Ok)
        {
            UpdateStatus(
                $"Unable to host game: {error}"
            );

            _peer.Dispose();
            _peer = null;

            return;
        }

        Multiplayer.MultiplayerPeer = _peer;

        SetConnectedUI(true);

        UpdateStatus(
            $"Hosting on port {Port}. Waiting for players..."
        );

        GD.Print("HOST GAME SUCCESSFUL");
        GD.Print("Host player ID: " +
            Multiplayer.GetUniqueId());
    }

    // ==========================================
    // JOIN GAME
    // ==========================================

    public void JoinGame()
    {
        if (_peer != null)
            return;

        string address = IPAddress != null
            ? IPAddress.Text.Trim()
            : "127.0.0.1";

        if (string.IsNullOrWhiteSpace(address))
            address = "127.0.0.1";

        _peer = new ENetMultiplayerPeer();

        Error error = _peer.CreateClient(
            address,
            Port
        );

        if (error != Error.Ok)
        {
            UpdateStatus(
                $"Unable to join game: {error}"
            );

            _peer.Dispose();
            _peer = null;

            return;
        }

        Multiplayer.MultiplayerPeer = _peer;

        SetConnectedUI(true);

        UpdateStatus(
            $"Connecting to {address}:{Port}..."
        );
    }

    // ==========================================
    // PLAYER CONNECTED
    // ==========================================

    private void OnPeerConnected(long playerId)
    {
        if (Multiplayer.IsServer())
        {
            int playerCount =
                Multiplayer.GetPeers().Length + 1;

            UpdateStatus(
                $"Player joined! " +
                $"{playerCount}/{MaxClients + 1} players."
            );
        }

        GD.Print(
            $"PLAYER CONNECTED: {playerId}"
        );
    }

    // ==========================================
    // PLAYER DISCONNECTED
    // ==========================================

    private void OnPeerDisconnected(long playerId)
    {
        GD.Print(
            $"PLAYER DISCONNECTED: {playerId}"
        );

        if (Multiplayer.IsServer())
        {
            int playerCount =
                Multiplayer.GetPeers().Length + 1;

            UpdateStatus(
                $"Player left. " +
                $"{playerCount}/{MaxClients + 1} players."
            );
        }
    }

    // ==========================================
    // SUCCESSFULLY JOINED SERVER
    // ==========================================

    private void OnConnectedToServer()
    {
        UpdateStatus(
            "Successfully connected to host!"
        );

        GD.Print("JOIN GAME SUCCESSFUL");

        GD.Print(
            $"My player ID: {Multiplayer.GetUniqueId()}"
        );
    }

    // ==========================================
    // CONNECTION FAILED
    // ==========================================

    private void OnConnectionFailed()
    {
        DisconnectGame();

        UpdateStatus(
            "Connection failed. Check the host IP address."
        );
    }

    // ==========================================
    // HOST DISCONNECTED
    // ==========================================

    private void OnServerDisconnected()
    {
        DisconnectGame();

        UpdateStatus(
            "The host disconnected."
        );
    }

    // ==========================================
    // DISCONNECT
    // ==========================================

    public void DisconnectGame()
    {
        if (_peer != null)
        {
            Multiplayer.MultiplayerPeer = null;

            _peer.Close();
            _peer.Dispose();
            _peer = null;
        }

        SetConnectedUI(false);

        UpdateStatus("Disconnected.");
    }

    // ==========================================
    // UPDATE BUTTONS
    // ==========================================

    private void SetConnectedUI(bool connected)
    {
        if (HostButton != null)
            HostButton.Disabled = connected;

        if (JoinButton != null)
            JoinButton.Disabled = connected;

        if (IPAddress != null)
            IPAddress.Editable = !connected;

        if (DisconnectButton != null)
            DisconnectButton.Disabled = !connected;
    }

    // ==========================================
    // CONNECTION STATUS
    // ==========================================

    private void UpdateStatus(string message)
    {
        GD.Print(message);

        if (ConnectionStatus != null)
            ConnectionStatus.Text = message;
    }

    // ==========================================
    // CLEAN UP EVENT CONNECTIONS
    // ==========================================

    public override void _ExitTree()
    {
        Multiplayer.PeerConnected -= OnPeerConnected;
        Multiplayer.PeerDisconnected -= OnPeerDisconnected;
        Multiplayer.ConnectedToServer -= OnConnectedToServer;
        Multiplayer.ConnectionFailed -= OnConnectionFailed;
        Multiplayer.ServerDisconnected -= OnServerDisconnected;

        if (HostButton != null)
            HostButton.Pressed -= HostGame;

        if (JoinButton != null)
            JoinButton.Pressed -= JoinGame;

        if (DisconnectButton != null)
            DisconnectButton.Pressed -= DisconnectGame;

        if (_peer != null)
            DisconnectGame();
    }
}