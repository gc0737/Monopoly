using Godot;

public partial class TitleController : Node2D
{
	// ==========================================
	// NETWORK SETTINGS
	// ==========================================

	[Export] public int Port = 7000;
	[Export] public int MaxClients = 3;

	// ==========================================
	// USER INTERFACE
	// ==========================================

	[Export] public LineEdit IPAddress;
	[Export] public Label ConnectionStatus;
	[Export] public BaseButton DisconnectButton;

	private BaseButton _startButton;
	private BaseButton _hostButton;
	private BaseButton _joinButton;

	private ENetMultiplayerPeer _peer;

	private bool _changingToGame = false;

	// ==========================================
	// INITIALIZATION
	// ==========================================

	public override void _Ready()
	{
		GD.Print("TitleController is running!");

		_startButton = FindMenuButton("start");
		_hostButton = FindMenuButton("host");
		_joinButton = FindMenuButton("join");

		if (_startButton == null ||
			_hostButton == null ||
			_joinButton == null)
		{
			GD.PushError("One or more menu buttons are missing.");
			return;
		}

		// Connect menu buttons.

		_startButton.Pressed += OnStartPressed;
		_hostButton.Pressed += OnHostPressed;
		_joinButton.Pressed += OnJoinPressed;

		if (DisconnectButton != null)
			DisconnectButton.Pressed += DisconnectGame;

		// Connect multiplayer events.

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

		ShowStatus("Not connected.");

		GD.Print("All three menu buttons connected!");
	}

	// ==========================================
	// FIND EXISTING MENU BUTTONS
	// ==========================================

	private BaseButton FindMenuButton(string buttonName)
	{
		Node found = FindChild(
			new StringName(buttonName),
			true,
			false
		);

		if (found is BaseButton button)
		{
			GD.Print("Found button: " + buttonName);
			return button;
		}

		GD.PushError(
			"Could not find button: " + buttonName
		);

		return null;
	}

	// ==========================================
	// START SINGLE PLAYER
	// ==========================================

	private void OnStartPressed()
	{
		if (_peer != null)
		{
			ShowStatus(
                "Disconnect before starting single player."
			);
			return;
		}

		GD.Print("START BUTTON PRESSED!");

		Error result = GetTree().ChangeSceneToFile(
            "res://scenes/game/game.tscn"
		);

		if (result != Error.Ok)
		{
			GD.PushError(
				"Could not load game scene: " + result
			);
		}
	}

	// ==========================================
	// HOST MULTIPLAYER GAME
	// ==========================================

	private void OnHostPressed()
	{
		if (_peer != null)
			return;

		GD.Print("HOST BUTTON PRESSED!");

		_peer = new ENetMultiplayerPeer();

		Error result = _peer.CreateServer(
			Port,
			MaxClients
		);

		if (result != Error.Ok)
		{
			ShowStatus(
				"Could not host game: " + result
			);

			_peer.Dispose();
			_peer = null;

			return;
		}

		Multiplayer.MultiplayerPeer = _peer;

		SetConnectedUI(true);

		ShowStatus(
			$"Hosting game on port {Port}. " +
			"Waiting for players... (1/4)"
		);

		GD.Print("HOST GAME SUCCESSFUL!");
		LoadGameScene();
	}

	// ==========================================
	// JOIN MULTIPLAYER GAME
	// ==========================================

	private void OnJoinPressed()
	{
		if (_peer != null)
			return;

		GD.Print("JOIN BUTTON PRESSED!");

		string address = IPAddress != null
			? IPAddress.Text.Trim()
			: "127.0.0.1";

		if (string.IsNullOrWhiteSpace(address))
			address = "127.0.0.1";

		_peer = new ENetMultiplayerPeer();

		Error result = _peer.CreateClient(
			address,
			Port
		);

		if (result != Error.Ok)
		{
			ShowStatus(
				"Could not join game: " + result
			);

			_peer.Dispose();
			_peer = null;

			return;
		}

		Multiplayer.MultiplayerPeer = _peer;

		SetConnectedUI(true);

		ShowStatus(
			$"Connecting to {address}:{Port}..."
		);
	}

	// ==========================================
	// PLAYER CONNECTED
	// ==========================================

	private void OnPeerConnected(long playerId)
	{
		GD.Print(
			$"PLAYER CONNECTED: {playerId}"
		);

		if (Multiplayer.IsServer())
		{
			int playerCount =
				Multiplayer.GetPeers().Length + 1;

			ShowStatus(
				$"Player joined! " +
				$"{playerCount}/{MaxClients + 1} players."
			);
		}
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

			ShowStatus(
				$"Player disconnected. " +
				$"{playerCount}/{MaxClients + 1} players."
			);
		}
	}

	// ==========================================
	// CONNECTION SUCCESSFUL
	// ==========================================

	private void OnConnectedToServer()
	{
		ShowStatus(
		"Successfully joined the game!");

		GD.Print("JOIN GAME SUCCESSFUL!");

		GD.Print(
			$"Player ID: {Multiplayer.GetUniqueId()}"
		);

		LoadGameScene();
	}

	// ==========================================
	// CONNECTION FAILED
	// ==========================================

	private void OnConnectionFailed()
	{
		DisconnectGame();

		ShowStatus(
            "Connection failed. Check the host IP address."
		);
	}

	// ==========================================
	// HOST DISCONNECTED
	// ==========================================

	private void OnServerDisconnected()
	{
		DisconnectGame();

		ShowStatus(
            "The host disconnected."
		);
	}

	// ==========================================
	// DISCONNECT
	// ==========================================

	private void DisconnectGame()
	{
		CloseConnection();

		SetConnectedUI(false);

		ShowStatus("Disconnected.");
	}

	private void CloseConnection()
	{
		if (_peer == null)
			return;

		ENetMultiplayerPeer oldPeer = _peer;
		_peer = null;

		Multiplayer.MultiplayerPeer = null;

		oldPeer.Close();
		oldPeer.Dispose();
	}

	// ==========================================
	// BUTTON AVAILABILITY
	// ==========================================

	private void SetConnectedUI(bool connected)
	{
		if (_hostButton != null)
			_hostButton.Disabled = connected;

		if (_joinButton != null)
			_joinButton.Disabled = connected;

		if (_startButton != null)
			_startButton.Disabled = connected;

		if (IPAddress != null)
			IPAddress.Editable = !connected;

		if (DisconnectButton != null)
			DisconnectButton.Disabled = !connected;
	}

	// ==========================================
	// CONNECTION STATUS
	// ==========================================

	private void ShowStatus(string message)
	{
		GD.Print(message);

		if (ConnectionStatus != null)
		{
			ConnectionStatus.Text = message;
			ConnectionStatus.Visible = true;
		}
	}

	// ==========================================
	// CLEANUP
	// ==========================================
	
	private void LoadGameScene()
	{
		_changingToGame = true;

		// Detach signal handlers before changing scenes so stale callbacks don't fire
		Multiplayer.PeerConnected -= OnPeerConnected;
		Multiplayer.PeerDisconnected -= OnPeerDisconnected;
		Multiplayer.ConnectedToServer -= OnConnectedToServer;
		Multiplayer.ConnectionFailed -= OnConnectionFailed;
		Multiplayer.ServerDisconnected -= OnServerDisconnected;

		Error result = GetTree().ChangeSceneToFile("res://scenes/game/game.tscn");
		if (result != Error.Ok)
		{
			_changingToGame = false;
			GD.PushError("Could not load game scene: " + result);
		}
	}

	public override void _ExitTree()
	{
		Multiplayer.PeerConnected -= OnPeerConnected;
		Multiplayer.PeerDisconnected -= OnPeerDisconnected;

		Multiplayer.ConnectedToServer -= OnConnectedToServer;
		Multiplayer.ConnectionFailed -= OnConnectionFailed;
		Multiplayer.ServerDisconnected -= OnServerDisconnected;

		if (_startButton != null)
			_startButton.Pressed -= OnStartPressed;

		if (_hostButton != null)
			_hostButton.Pressed -= OnHostPressed;

		if (_joinButton != null)
			_joinButton.Pressed -= OnJoinPressed;

		if (DisconnectButton != null)
			DisconnectButton.Pressed -= DisconnectGame;

		if (!_changingToGame)
		{
			CloseConnection();
		}
	}
}