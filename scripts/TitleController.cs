using Godot;
using System.Collections.Generic;

public partial class TitleController : Node2D
{
	public static Dictionary<long, string> PlayerNames = new();
	public static Dictionary<long, int> PlayerTokens = new();
	[Export] public LineEdit PlayerNameInput;

	public static string SelectedPlayerName = "";
	public static int SelectedTokenIndex = -1;

	private TextureButton[] _tokenButtons;

	private readonly string[] _tokenNames =
	{
	"Wheelbarrow",
	"Iron",
	"Thimble",
	"Top Hat"
};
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
		SetupTokenSelection();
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
			if (!Multiplayer.IsServer())
			{
				ShowStatus("Waiting for the host to start.");
				return;
			}

			int playerCount = Multiplayer.GetPeers().Length + 1;

			if (playerCount < 2 || PlayerNames.Count != playerCount)
			{
				ShowStatus("Waiting for another player to join.");
				return;
			}

			GD.Print("STARTING MULTIPLAYER GAME!");

			var playerIds = new List<long>(PlayerNames.Keys);
			playerIds.Sort();

			long[] ids = playerIds.ToArray();
			string[] names = new string[ids.Length];
			int[] tokens = new int[ids.Length];

			for (int i = 0; i < ids.Length; i++)
			{
				names[i] = PlayerNames[ids[i]];
				tokens[i] = PlayerTokens[ids[i]];

				GD.Print($"Lobby player: {names[i]} | Token: {_tokenNames[tokens[i]]}");
			}

			Error result = Rpc(nameof(StartLobbyGame), ids, names, tokens);

			if (result != Error.Ok)
			{
				ShowStatus("Could not start multiplayer: " + result);
				return;
			}

			Callable.From(LoadGameScene).CallDeferred();
			return;
		}

		if (!ValidatePlayerSelection()) return;

		GD.Print("STARTING SINGLE PLAYER GAME!");

		Callable.From(LoadGameScene).CallDeferred();
	}

	// ==========================================
	// HOST MULTIPLAYER GAME
	// ==========================================

	private void OnHostPressed()
	{
		if (_peer != null)
			return;
		if (!ValidatePlayerSelection()) return;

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
		PlayerNames.Clear();
		PlayerTokens.Clear();

		PlayerNames[Multiplayer.GetUniqueId()] = SelectedPlayerName;
		PlayerTokens[Multiplayer.GetUniqueId()] = SelectedTokenIndex;

		GD.Print($"Host registered: {SelectedPlayerName}");
		GD.Print($"Host token: {_tokenNames[SelectedTokenIndex]}");
		RefreshButtons();
	}

	// ==========================================
	// JOIN MULTIPLAYER GAME
	// ==========================================

	private void OnJoinPressed()
	{
		if (_peer != null)
			return;
		if (!ValidatePlayerSelection()) return;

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
		RefreshButtons();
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
		if (Multiplayer.IsServer())
		{
			PlayerNames.Remove(playerId);
			PlayerTokens.Remove(playerId);
		}

		RefreshButtons();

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

		RefreshButtons();
		RpcId(
	1,
	nameof(RegisterLobbyPlayer),
	SelectedPlayerName,
	SelectedTokenIndex
);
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
	private void SetupTokenSelection()
	{
		SelectedTokenIndex = -1;

		_tokenButtons = new TextureButton[]
		{
		FindChild("token_1_btn", true, false) as TextureButton,
		FindChild("token_2_btn", true, false) as TextureButton,
		FindChild("token_3_btn", true, false) as TextureButton,
		FindChild("token_4_btn", true, false) as TextureButton
		};

		for (int i = 0; i < _tokenButtons.Length; i++)
		{
			int index = i;

			if (_tokenButtons[i] != null)
			{
				_tokenButtons[i].Modulate = Colors.White;
				_tokenButtons[i].Pressed += () => SelectToken(index);
			}
			else
			{
				GD.PushWarning($"Token button {i + 1} not found.");
			}
		}

		if (PlayerNameInput != null)
		{
			SelectedPlayerName = PlayerNameInput.Text.Trim();

			PlayerNameInput.TextChanged += text =>
			{
				SelectedPlayerName = text.Trim();
			};
		}
	}

	private void SelectToken(int index)
	{
		SelectedTokenIndex = index;

		for (int i = 0; i < _tokenButtons.Length; i++)
		{
			if (_tokenButtons[i] != null)
			{
				_tokenButtons[i].Modulate =
					i == index ? Colors.Gold : Colors.White;
			}
		}

		GD.Print($"Selected token: {_tokenNames[index]}");
	}
	private bool ValidatePlayerSelection()
	{
		if (PlayerNameInput == null)
		{
			ShowStatus("Player name input is not assigned.");
			return false;
		}

		SelectedPlayerName = PlayerNameInput.Text.Trim();

		if (string.IsNullOrWhiteSpace(SelectedPlayerName))
		{
			ShowStatus("Please enter your name.");
			return false;
		}

		if (SelectedTokenIndex < 0 || SelectedTokenIndex > 3)
		{
			ShowStatus("Please select a token.");
			return false;
		}

		GD.Print($"Player Name: {SelectedPlayerName}");
		GD.Print($"Selected Token: {_tokenNames[SelectedTokenIndex]}");

		return true;
	}
	private void RefreshButtons()
	{
		BaseButton startButton =
			FindChild("start", true, false) as BaseButton;

		if (startButton == null)
			return;

		if (_peer == null)
		{
			startButton.Disabled = false;
			return;
		}

		int playerCount = Multiplayer.GetPeers().Length + 1;

		startButton.Disabled =
			!Multiplayer.IsServer() ||
			playerCount < 2 ||
			PlayerNames.Count != playerCount;
	}
	[Rpc(
	MultiplayerApi.RpcMode.Authority,
	CallLocal = false,
	TransferMode = MultiplayerPeer.TransferModeEnum.Reliable
)]
	private void StartLobbyGame(long[] ids, string[] names, int[] tokens)
	{
		if (_peer == null) return;

		if (ids.Length != names.Length ||
			ids.Length != tokens.Length)
			return;

		PlayerNames.Clear();
		PlayerTokens.Clear();

		for (int i = 0; i < ids.Length; i++)
		{
			PlayerNames[ids[i]] = names[i];
			PlayerTokens[ids[i]] = tokens[i];

			GD.Print($"Received player: {names[i]} | Token: {_tokenNames[tokens[i]]}");
		}

		GD.Print("HOST HAS STARTED THE GAME!");

		Callable.From(LoadGameScene).CallDeferred();
	}
	
	[Rpc(
	MultiplayerApi.RpcMode.AnyPeer,
	CallLocal = false,
	TransferMode = MultiplayerPeer.TransferModeEnum.Reliable
)]
	private void RegisterLobbyPlayer(string playerName, int tokenIndex)
	{
		if (!Multiplayer.IsServer())
			return;

		long playerId = Multiplayer.GetRemoteSenderId();

		if (string.IsNullOrWhiteSpace(playerName))
			return;

		if (tokenIndex < 0 || tokenIndex > 3)
			return;

		if (PlayerTokens.ContainsKey(playerId))
			return;

		if (PlayerTokens.ContainsValue(tokenIndex))
		{
			GD.Print("That token is already taken.");

			RpcId(
				playerId,
				nameof(TokenAlreadyTaken)
			);

			return;
		}

		PlayerNames[playerId] = playerName.Trim();
		PlayerTokens[playerId] = tokenIndex;

		GD.Print($"Player registered: {playerName}");
		GD.Print($"Player ID: {playerId}");
		GD.Print($"Player token: {_tokenNames[tokenIndex]}");
		GD.Print($"Total registered players: {PlayerNames.Count}");

		RefreshButtons();
	}
	[Rpc(
	MultiplayerApi.RpcMode.Authority,
	CallLocal = false,
	TransferMode = MultiplayerPeer.TransferModeEnum.Reliable
)]
	private void TokenAlreadyTaken()
	{
		ShowStatus("That token is already taken. Select another token and reconnect.");
		GD.Print("TOKEN ALREADY TAKEN!");
	}
}
