using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

public enum GameSetupMode
{
	Multiplayer, // local hot-seat, not network multiplayer
	SinglePlayer
}

// The only controller allowed to start game actions and advance turns.
public partial class GameController : Node
{
	[Export] public GameSetupMode SetupMode = GameSetupMode.SinglePlayer;
	[Export(PropertyHint.Range, "2,4,1")] public int HumanPlayerCount = 2;
	[Export] public float BotActionDelaySeconds = 0.65f;
	[Export] public BoardController BoardView;

	// RollButton is optional here; by default uses BoardView.RollButton.
	[Export] public Button RollButton;
	[Export] public Button EndTurnButton;
	[Export] public Control BuyPropertyModal;
	[Export] public Control JailChoiceModal;
	[Export] public Control AuctionModal;

	// Optional references to the buttons inside your existing modals.
	[Export] public Button BuyPropertyButton;
	[Export] public Button DeclinePropertyButton;
	[Export] public Button PayBailButton;
	[Export] public Button UseJailCardButton;
	[Export] public Button RollForDoublesButton;
	[Export] public Label PendingPropertyLabel;
	[Export] public TextureRect PropertyCardImage;
	[Export] public Label SidebarMoneyLabel;
	[Export] public Label SidebarHousesLabel;
	[Export] public Label SidebarHotelsLabel;
	[Export] public Label SidebarPropertiesLabel;
	[Export] public Button AuctionPassButton;
	[Export] public Button AuctionConfirmButton;
	[Export] public OptionButton AuctionWinnerSelect;
	[Export] public SpinBox AuctionBidInput;
	[Export] public OptionButton PropertySelect;
	[Export] public Button BuildHouseButton;
	[Export] public Button SellHouseButton;
	[Export] public Button MortgageButton;
	[Export] public Button UnmortgageButton;
	[Export] public Button TradeButton;
	private readonly List<PropertyTile> _selectableProperties = new();
	private GameManager _game;
	private Button _activeRollButton;
	private bool _initialized;
	private bool _runningAction;
	private bool _isBotActionScheduled;
	private bool _failed;
	private bool _exiting;
	private string _lastLog = "";
	private readonly Queue<Func<Task>> _visualQueue = new();

	public override void _Ready()
	{
		if (Multiplayer.MultiplayerPeer is ENetMultiplayerPeer peer)
		{
			GD.Print($"MULTIPLAYER STATUS: {peer.GetConnectionStatus()}");
			GD.Print($"PLAYER ID: {Multiplayer.GetUniqueId()}");
			GD.Print($"CONNECTED PEERS: {Multiplayer.GetPeers().Length}");
		}
		else
		{
			GD.Print("OFFLINE GAME");
		}
		GD.Print("GameController _Ready reached.");
		// Allow all sibling/child scene nodes to finish _Ready first.
		Callable.From(InitializeGame).CallDeferred();
	}
	private readonly List<string> _startingRollResults = new();
	private bool _startingRollDialogOpen = false;

	private int RollForStartingPlayer(List<Player> players)
	{
		_startingRollResults.Clear();

		if (players.Count <= 1)
			return 0;

		var candidates = new List<int>();

		for (int i = 0; i < players.Count; i++)
			candidates.Add(i);

		GD.Print("ROLLING TO DETERMINE STARTING PLAYER");

		while (candidates.Count > 1)
		{
			int highestRoll = -1;
			var winners = new List<int>();

			foreach (int index in candidates)
			{
				int die1 = System.Random.Shared.Next(1, 7);
				int die2 = System.Random.Shared.Next(1, 7);
				int total = die1 + die2;

				string result =
					$"{players[index].Name}: " +
					$"{die1} + {die2} = {total}";

				_startingRollResults.Add(result);
				GD.Print(result);

				if (total > highestRoll)
				{
					highestRoll = total;
					winners.Clear();
				}

				if (total == highestRoll)
					winners.Add(index);
			}

			candidates = winners;

			if (candidates.Count > 1)
			{
				_startingRollResults.Add("\nTie! Rolling again...");
				GD.Print("Tie! Rolling again...");
			}
		}

		int winner = candidates[0];

		_startingRollResults.Add(
			$"\n{players[winner].Name} goes first!"
		);

		GD.Print($"{players[winner].Name} goes first!");

		return winner;
	}

	private async Task ShowStartingRollResults()
	{
		var dialog = new AcceptDialog();

		dialog.Title = "Roll for First Turn";
		dialog.DialogText = string.Join("\n", _startingRollResults);

		AddChild(dialog);

		dialog.GetOkButton().Text = "Continue";

		var completion = new TaskCompletionSource<bool>();

		dialog.Confirmed += () => completion.TrySetResult(true);
		dialog.Canceled += () => completion.TrySetResult(true);

		dialog.PopupCentered(new Vector2I(460, 320));

		await completion.Task;

		dialog.QueueFree();
	}

	private async void InitializeGame()
	{
		if (_initialized || _exiting || _startingRollDialogOpen)
			return;

		if (BoardView == null)
		{
			GD.PushError("Assign BoardView on GameController in the Inspector.");
			return;
		}

		var players = BuildPlayers();

		int startingPlayerIndex = 0;

		if (Multiplayer.MultiplayerPeer is not ENetMultiplayerPeer)
		{
			startingPlayerIndex = RollForStartingPlayer(players);

			_startingRollDialogOpen = true;

			await ShowStartingRollResults();

			_startingRollDialogOpen = false;

			if (_exiting)
				return;
		}

		_game = new GameManager(players, startingPlayerIndex);

		if (!BoardView.InitializePlayers(_game.Players))
		{
			GD.PushError("GameController initialization stopped. Check BoardController token and marker assignments.");
			return;
		}

		BoardView.RefreshBuildings(_game.Board);

		_activeRollButton = RollButton ?? BoardView.RollButton;
		if (_activeRollButton != null)
		{
			_activeRollButton.Pressed += RequestRoll;
			GD.Print($"Roll button connected: {_activeRollButton.GetPath()}");
		}
		else
		{
			GD.PushWarning("No Roll button assigned to GameController or BoardController. Press R to test rolling.");
		}
		if (EndTurnButton != null) EndTurnButton.Pressed += RequestEndTurn;
		if (BuyPropertyButton != null) BuyPropertyButton.Pressed += BuyProperty;
		if (DeclinePropertyButton != null) DeclinePropertyButton.Pressed += DeclineProperty;
		if (PayBailButton != null) PayBailButton.Pressed += PayBail;
		if (UseJailCardButton != null) UseJailCardButton.Pressed += UseJailCard;
		if (RollForDoublesButton != null) RollForDoublesButton.Pressed += RollForDoubles;
		if (AuctionPassButton != null) AuctionPassButton.Pressed += PassAuction;
		if (AuctionConfirmButton != null) AuctionConfirmButton.Pressed += ConfirmAuction;
		if (BuildHouseButton != null) BuildHouseButton.Pressed += OnBuildHousePressed;
		if (SellHouseButton != null) SellHouseButton.Pressed += OnSellHousePressed;
		if (MortgageButton != null) MortgageButton.Pressed += OnMortgagePressed;
		if (UnmortgageButton != null) UnmortgageButton.Pressed += OnUnmortgagePressed;
		if (TradeButton != null) TradeButton.Pressed += OnTradePressed;

		// Subscribe to actual game events, not a second copy of game rules.
		_game.OnDiceRolled += HandleDiceRolled;
		_game.OnTokenTravel += HandleTokenTravel;
		_game.OnMoneyChanged += HandleMoneyChanged;
		_game.OnCardPresented += HandleCardPresented;
		_game.OnGameLog += HandleGameLog;
		_game.OnPhaseChanged += HandlePhaseChanged;
		_game.OnPlayerBankrupt += HandleBankruptcy;

		_initialized = true;
		RefreshTurnUI();
		BoardView.RefreshPlayerStats(_game.CurrentPlayer);
		GD.Print("GameController and BoardController connected.");
	}

	private List<Player> BuildPlayers()
	{
		var players = new List<Player>();

		// Online multiplayer
		if (Multiplayer.MultiplayerPeer is ENetMultiplayerPeer &&
			TitleController.PlayerNames.Count >= 2)
		{
			var ids = new List<long>(
				TitleController.PlayerNames.Keys
			);

			ids.Sort();

			for (int i = 0; i < ids.Count; i++)
			{
				long id = ids[i];

				string playerName =
					TitleController.PlayerNames[id];

				players.Add(new Player(
					$"p{i + 1}",
					playerName,
					isBot: false
				));

				GD.Print($"Game player created: {playerName}");
			}

			return players;
		}

		// Single-player with AI bots
		if (SetupMode == GameSetupMode.SinglePlayer)
		{
			string playerName =
				TitleController.SelectedPlayerName;

			if (string.IsNullOrWhiteSpace(playerName))
				playerName = "Player 1";

			players.Add(new Player(
				"p1",
				playerName,
				isBot: false
			));

			for (int i = 1; i <= 3; i++)
			{
				players.Add(new Player(
					$"bot{i}",
					$"Bot {i}",
					isBot: true
				));
			}
		}
		else
		{
			int count = Math.Clamp(HumanPlayerCount, 2, 4);

			for (int i = 1; i <= count; i++)
			{
				players.Add(new Player(
					$"p{i}",
					$"Player {i}",
					isBot: false
				));
			}
		}

		return players;
	}

	private bool GameActive => _initialized && !_failed && !_exiting &&
		_game != null && _game.Players.Count > 1;

	private bool IsCurrentPlayerBot => GameActive && _game.CurrentPlayer.IsBot;

	private bool CanHumanAct(TurnPhase phase) => GameActive && !_runningAction &&
		!IsCurrentPlayerBot && _game.CurrentPhase == phase;

	public override void _UnhandledInput(InputEvent input)
	{
		if (input is not InputEventKey key || !key.Pressed || key.Echo) return;
		if (key.Keycode == Key.R && CanHumanAct(TurnPhase.WaitingForRoll))
		{
			RequestRoll();
			GetViewport().SetInputAsHandled();
		}
		else if (key.Keycode == Key.E && CanHumanAct(TurnPhase.TurnComplete))
		{
			RequestEndTurn();
			GetViewport().SetInputAsHandled();
		}
	}

	// These methods can also be connected to UI button signals.
	// Do not connect the same button both here and in the Godot Signals tab.
	public void RequestRoll()
	{
		if (Multiplayer.MultiplayerPeer is ENetMultiplayerPeer)
		{
			if (!CanHumanAct(TurnPhase.WaitingForRoll) ||
				!IsNetworkRollOwner(Multiplayer.GetUniqueId()))
			{
				GD.Print("Roll ignored: Not your turn.");
				return;
			}

			if (Multiplayer.IsServer())
				HandleNetworkRollRequest(Multiplayer.GetUniqueId());
			else
				RpcId(1, nameof(RequestNetworkRoll));

			return;
		}
		if (CanHumanAct(TurnPhase.WaitingForRoll))
		{
			GD.Print("ROLL REQUEST ACCEPTED");
			_ = RunGameAction(_game.RollAndMove);
		}
		else
		{
			GD.Print($"Roll ignored: initialized={_initialized}, busy={_runningAction}, phase={_game?.CurrentPhase}, bot={IsCurrentPlayerBot}");
		}
	}
	private bool IsNetworkRollOwner(long peerId)
	{
		if (!GameActive)
			return false;

		var peerIds = new List<long>(
			TitleController.PlayerNames.Keys
		);

		peerIds.Sort();

		int index = peerIds.IndexOf(peerId);

		return index >= 0 &&
			_game.CurrentPlayer.Id == $"p{index + 1}";
	}

	[Rpc(MultiplayerApi.RpcMode.AnyPeer,
		TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
	private void RequestNetworkRoll()
	{
		if (!Multiplayer.IsServer())
			return;

		HandleNetworkRollRequest(
			Multiplayer.GetRemoteSenderId()
		);
	}

	private void HandleNetworkRollRequest(long peerId)
	{
		if (!Multiplayer.IsServer() ||
			_runningAction ||
			!CanHumanAct(TurnPhase.WaitingForRoll) ||
			!IsNetworkRollOwner(peerId))
		{
			return;
		}

		int die1 = System.Random.Shared.Next(1, 7);
		int die2 = System.Random.Shared.Next(1, 7);

		Rpc(nameof(ApplyNetworkRoll), die1, die2);
	}

	[Rpc(MultiplayerApi.RpcMode.Authority,
		CallLocal = true,
		TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
	private void ApplyNetworkRoll(int die1, int die2)
	{
		if (!GameActive || _runningAction)
			return;

		GD.Print($"NETWORK DICE ROLL: {die1} + {die2}");

		_ = RunGameAction(() =>
			_game.ApplyRollAndMove(die1, die2));
	}
	public void RequestEndTurn()
	{
		if (CanHumanAct(TurnPhase.TurnComplete))
			_ = RunGameAction(_game.EndTurn);
	}

	public void BuyProperty() => SubmitPropertyDecision(true);
	public void DeclineProperty() => SubmitPropertyDecision(false);

	private void SubmitPropertyDecision(bool buy)
	{
		if (CanHumanAct(TurnPhase.AwaitingPropertyDecision))
			_ = RunGameAction(() => _game.ResolvePropertyDecision(buy));
	}

	public void PayBail() => SubmitJailChoice(JailChoice.PayBail);
	public void UseJailCard() => SubmitJailChoice(JailChoice.UseCard);
	public void RollForDoubles() => SubmitJailChoice(JailChoice.RollForDoubles);

	private void SubmitJailChoice(JailChoice choice)
	{
		if (CanHumanAct(TurnPhase.AwaitingJailChoice))
			_ = RunGameAction(() => _game.ProcessJailChoice(choice));
	}

	public void PassAuction()
	{
		if (CanHumanAct(TurnPhase.AwaitingAuction) && _game.PendingProperty != null)
			_ = RunGameAction(() => _game.FinalizeAuction(null, _game.PendingProperty, 0));
	}

	// Local UI can enter the already-agreed auction winner and amount.
	// This is not a full multi-bidder auction implementation.
	public void ConfirmAuction()
	{
		if (!CanHumanAct(TurnPhase.AwaitingAuction) || _game.PendingProperty == null ||
			AuctionWinnerSelect == null || AuctionBidInput == null) return;
		int index = AuctionWinnerSelect.GetSelectedId();
		int bid = (int)AuctionBidInput.Value;
		if (index < 0 || index >= _game.Players.Count || bid <= 0 ||
			bid > _game.Players[index].Money)
		{
			BoardView.ShowStatus("Select a valid auction winner and an affordable positive bid.");
			return;
		}
		Player winner = _game.Players[index];
		PropertyTile property = _game.PendingProperty;
		_ = RunGameAction(() => _game.FinalizeAuction(winner, property, bid));
	}

	// Run exactly one rules action. Its synchronous events enqueue visual work.
	// Never unlock inputs or schedule another bot until all visuals finish.
	private async Task RunGameAction(Action action)
	{
		if (!GameActive || _runningAction) return;
		_runningAction = true;
		RefreshTurnUI();
		try
		{
			action();
			BoardView.RefreshBuildings(_game.Board);
			BoardView.RefreshPlayerStats(_game.CurrentPlayer);
			while (_visualQueue.Count > 0 && !_exiting)
			{
				Func<Task> next = _visualQueue.Dequeue();
				await next();
			}
		}
		catch (Exception ex)
		{
			_failed = true;
			_visualQueue.Clear();
			GD.PushError("Game action failed: " + ex);
		}
		finally
		{
			_runningAction = false;
			if (!_exiting) RefreshTurnUI();
		}
	}

	private void HandleDiceRolled(int die1, int die2)
	{
		GD.Print($"GAME CONTROLLER RECEIVED DICE ROLL: {die1}, {die2}");
		_visualQueue.Enqueue(() => BoardView.AnimateDice(die1, die2));
	}

	private void HandleTokenTravel(Player player, int destination, int? steps)
	{
		string id = player.Id;
		_visualQueue.Enqueue(() => BoardView.AnimatePlayerMovement(id, destination, steps));
	}

	private void HandleMoneyChanged(Player player, int balance)
	{
		string id = player.Id;
		_visualQueue.Enqueue(() =>
		{
			BoardView.SetPlayerMoney(id, balance);
			return Task.CompletedTask;
		});
	}

	private void HandleCardPresented(DeckType deck, Card card)
	{
		string description = card.Description;
		bool isBot = _game.CurrentPlayer.IsBot;
		_visualQueue.Enqueue(() => BoardView.ShowCard(deck, description, isBot));
	}

	private void HandleGameLog(string message)
	{
		GD.Print(message);
		_visualQueue.Enqueue(() =>
		{
			_lastLog = message;
			BoardView.ShowStatus(message);
			return Task.CompletedTask;
		});
	}

	private void HandleBankruptcy(Player player)
	{
		string id = player.Id;
		_visualQueue.Enqueue(() =>
		{
			BoardView.RemovePlayerToken(id);
			return Task.CompletedTask;
		});
	}

	private void HandlePhaseChanged(TurnPhase phase)
	{
		// During a rules action this event may fire before animations finish.
		if (!_runningAction) RefreshTurnUI();
	}
	private void RefreshPropertyCard(bool propertyChoice)
	{
		if (PropertyCardImage == null)
			return;

		if (!propertyChoice || _game.PendingProperty == null)
		{
			PropertyCardImage.Texture = null;
			PropertyCardImage.Hide();
			return;
		}

		string propertyName = _game.PendingProperty.Name;

		string key = propertyName.ToLowerInvariant()
			.Replace("avenue", "ave")
			.Replace("railroad", "rr")
			.Replace("&", "and")
			.Replace(".", "")
			.Replace(" ", "")
			.Replace("_", "");

		string file = key switch
		{
			// Brown properties
			"balticave" => "brown/Baltic_ave.png",
			"mediterraneanave" => "brown/Mediterranean_Ave.png",

			// Pink properties
			"statesave" or "stateave" => "pink/state_ave.png",
			"stcharlesplace" or "saintcharlesplace" =>
				"pink/st_charles_place.png",
			"virginiaave" => "pink/virginia_ave.png",
			"boardwalk" => "dark blue/boardwalk.png",
			"parkplace" => "dark blue/park_place.png",

			"northcarolinaave" or "nocarolinaave" =>
				"green/no_carolina_ave.png",
			"pacificave" or "pacficave" =>
				"green/pacfic_ave.png",
			"pennsylvaniaave" =>
				"green/pennsylvania_ave.png",

			"connecticutave" => "light blue/Connecticut_Ave.png",
			"orientalave" => "light blue/Oriental_ave.png",
			"vermontave" => "light blue/Vermont_ave.png",

			"newyorkave" => "orange/new_york_ave.png",
			"stjamesplace" or "saintjamesplace" =>
				"orange/st_james_place.png",
			"tennesseeave" => "orange/tennessee_ave.png",

			"bandorr" or "borr" =>
				"railroad/b_&_o_railroad.png",
			"pennsylvaniarr" =>
				"railroad/pennsylvania_r_r.png",
			"readingrr" =>
				"railroad/reading_railroad.png",
			"shortlinerr" or "shortline" =>
				"railroad/short_line_r_r.png",

			"illinoisave" => "red/illinois_ave.png",
			"indianaave" => "red/indiana_ave.png",
			"kentuckyave" => "red/kentucky_ave.png",

			"electriccompany" =>
				"utilities/electric_company.png",
			"waterworks" =>
				"utilities/water_works.png",

			"atlanticave" => "yellow/atlantic_ave.png",
			"marvingardens" => "yellow/marvin_gardens.png",
			"ventnorave" or "ventorave" =>
				"yellow/ventor_ave.png",

			_ => ""
		};

		string path = "res://assets/cards/property cards/" + file;

		if (string.IsNullOrEmpty(file) || !ResourceLoader.Exists(path))
		{
			PropertyCardImage.Texture = null;
			PropertyCardImage.Hide();

			GD.Print($"No property card found for: {propertyName}");
			return;
		}

		PropertyCardImage.Texture = GD.Load<Texture2D>(path);
		PropertyCardImage.Show();

		GD.Print($"Property card loaded: {propertyName}");
	}
	private void RefreshTurnUI()
	{
		if (!_initialized || _exiting) return;
		bool human = GameActive && !_runningAction && !IsCurrentPlayerBot;
		TurnPhase phase = _game.CurrentPhase;
		string currentName = _game.CurrentPlayer?.Name ?? "none";
		if (_game.CurrentPlayer != null)
		{
			Player player = _game.CurrentPlayer;

			int houseCount = 0;
			int hotelCount = 0;

			foreach (PropertyTile property in player.Properties)
			{
				if (property.Type != TileType.Property)
					continue;

				if (property.Houses >= 5)
					hotelCount++;
				else
					houseCount += property.Houses;
			}

			if (SidebarMoneyLabel != null)
				SidebarMoneyLabel.Text = $"${player.Money:N0}";

			if (SidebarPropertiesLabel != null)
				SidebarPropertiesLabel.Text = player.Properties.Count.ToString();

			if (SidebarHousesLabel != null)
				SidebarHousesLabel.Text = houseCount.ToString();

			if (SidebarHotelsLabel != null)
				SidebarHotelsLabel.Text = hotelCount.ToString();
		}

		GD.Print(
			$"TURN DEBUG | Player: {currentName} | " +
			$"Phase: {phase} | Human: {human} | " +
			$"Running: {_runningAction} | " +
			$"Bot: {IsCurrentPlayerBot} | " +
			$"Failed: {_failed}"
		);
		if (_activeRollButton != null)
			_activeRollButton.Disabled = !human || phase != TurnPhase.WaitingForRoll;
		if (EndTurnButton != null)
			EndTurnButton.Disabled = !human || phase != TurnPhase.TurnComplete;
		if (BuyPropertyModal != null)
			BuyPropertyModal.Visible = human && phase == TurnPhase.AwaitingPropertyDecision;
		if (JailChoiceModal != null)
			JailChoiceModal.Visible = human && phase == TurnPhase.AwaitingJailChoice;
		if (AuctionModal != null)
			AuctionModal.Visible = human && phase == TurnPhase.AwaitingAuction;
		if (human &&
			phase == TurnPhase.AwaitingAuction &&
			AuctionModal is Control auctionModal)
		{
			auctionModal.Size = new Vector2(360, 340);

			auctionModal.Position =
				(auctionModal.GetViewportRect().Size - auctionModal.Size) / 2;

			auctionModal.ZIndex = 100;
			AuctionWinnerSelect?.Show();
			AuctionBidInput?.Show();

			var auctionContent = auctionModal.GetNodeOrNull<VBoxContainer>(
	"VBoxContainer"
);

			if (auctionContent != null)
			{
				auctionContent.SetAnchorsAndOffsetsPreset(
					Control.LayoutPreset.FullRect
				);

				auctionContent.OffsetLeft = 15;
				auctionContent.OffsetTop = 15;
				auctionContent.OffsetRight = -15;
				auctionContent.OffsetBottom = -15;

				auctionContent.AddThemeConstantOverride("separation", 10);
				auctionContent.Show();
			}
		}
		if (human &&
			phase == TurnPhase.AwaitingPropertyDecision &&
			BuyPropertyModal is Control modal)
		{
			modal.Size = new Vector2(360, 500);

			modal.Position =
				(modal.GetViewportRect().Size - modal.Size) / 2;

			modal.ZIndex = 100;
		}

		if (human &&
			phase == TurnPhase.AwaitingJailChoice &&
			JailChoiceModal is Control jailModal)
		{
			jailModal.Size = new Vector2(360, 220);

			jailModal.Position =
				(jailModal.GetViewportRect().Size - jailModal.Size) / 2;

			jailModal.ZIndex = 100;
		}
		bool propertyChoice = human && phase == TurnPhase.AwaitingPropertyDecision;
		RefreshPropertyCard(propertyChoice);
		bool jailChoice = human && phase == TurnPhase.AwaitingJailChoice;
		bool auctionChoice = human && phase == TurnPhase.AwaitingAuction;
		if (BuyPropertyButton != null) BuyPropertyButton.Disabled = !propertyChoice ||
			_game.PendingProperty == null || _game.CurrentPlayer.Money < _game.PendingProperty.Price;
		if (DeclinePropertyButton != null) DeclinePropertyButton.Disabled = !propertyChoice;
		if (PayBailButton != null) PayBailButton.Disabled = !jailChoice || _game.CurrentPlayer.Money < 50;
		if (UseJailCardButton != null) UseJailCardButton.Disabled = !jailChoice || _game.CurrentPlayer.GetOutOfJailCards <= 0;
		if (RollForDoublesButton != null) RollForDoublesButton.Disabled = !jailChoice;
		if (AuctionPassButton != null) AuctionPassButton.Disabled = !auctionChoice;
		if (AuctionConfirmButton != null) AuctionConfirmButton.Disabled = !auctionChoice;
		if (PendingPropertyLabel != null)
		{
			PendingPropertyLabel.Text = _game.PendingProperty != null
				? $"{_game.PendingProperty.Name} — ${_game.PendingProperty.Price}"
				: "";
		}


		if (_runningAction) return;
		if (_failed)
		{
			BoardView.ShowStatus("Game action failed. See Godot Output, then restart the scene.");
			return;
		}
		if (!GameActive)
		{
			BoardView.ShowStatus(_game.Players.Count == 1 ? $"{_game.Players[0].Name} wins!" : "Game over.");
			return;
		}
		if (auctionChoice && AuctionWinnerSelect != null)
		{
			AuctionWinnerSelect.Clear();
			for (int i = 0; i < _game.Players.Count; i++)
				AuctionWinnerSelect.AddItem(_game.Players[i].Name, i);
			AuctionWinnerSelect.Select(0);
			if (AuctionBidInput != null)
			{
				AuctionBidInput.MinValue = 0;
				AuctionBidInput.MaxValue = Math.Max(0, _game.Players.Max(p => p.Money));
				AuctionBidInput.Step = 1;
				AuctionBidInput.Value = 0;
			}
		}
		string instruction = phase switch
		{
			TurnPhase.WaitingForRoll => IsCurrentPlayerBot ? "Thinking..." : "Press Roll or R.",
			TurnPhase.TurnComplete => IsCurrentPlayerBot ? "Finishing turn..." : "Press End Turn or E.",
			TurnPhase.AwaitingPropertyDecision => "Choose whether to buy the property.",
			TurnPhase.AwaitingJailChoice => "Choose how to leave Jail.",
			TurnPhase.AwaitingAuction => "Resolve the auction.",
			_ => ""
		};
		BoardView.ShowStatus((_lastLog.Length > 0 ? _lastLog + "\n" : "") +
			$"{_game.CurrentPlayer.Name}'s turn. {instruction}");
		if (IsCurrentPlayerBot) ScheduleBotStep();

		RefreshPropertySelector(_game.CurrentPlayer);
	}

	private void ScheduleBotStep()
	{
		if (_isBotActionScheduled || _runningAction || !IsCurrentPlayerBot) return;
		_isBotActionScheduled = true;
		var timer = GetTree().CreateTimer(Math.Max(0.05, BotActionDelaySeconds));
		timer.Timeout += ExecuteBotStep;
	}

	private void ExecuteBotStep()
	{
		_isBotActionScheduled = false;
		if (_exiting || !IsCurrentPlayerBot || _runningAction) return;
		_ = RunGameAction(PerformBotDecision);
	}

	private void PerformBotDecision()
	{
		Player bot = _game.CurrentPlayer;
		switch (_game.CurrentPhase)
		{
			case TurnPhase.WaitingForRoll:
				_game.RollAndMove();
				break;
			case TurnPhase.AwaitingJailChoice:
				if (bot.GetOutOfJailCards > 0) _game.ProcessJailChoice(JailChoice.UseCard);
				else if (bot.Money > 300) _game.ProcessJailChoice(JailChoice.PayBail);
				else _game.ProcessJailChoice(JailChoice.RollForDoubles);
				break;
			case TurnPhase.AwaitingPropertyDecision:
				{
					PropertyTile prop = _game.PendingProperty;
					bool completesSet = prop != null && WouldCompleteSet(bot, prop);
					int reserve = completesSet ? 75 : 150;
					_game.ResolvePropertyDecision(prop != null && bot.Money - prop.Price >= reserve);
					break;
				}
			case TurnPhase.AwaitingAuction:
				{
					PropertyTile prop = _game.PendingProperty;
					if (prop == null) throw new InvalidOperationException("Auction has no pending property.");
					if (bot.Money > 200)
					{
						int bid = Math.Min((int)(prop.Price * 0.85), bot.Money - 100);
						if (bid >= 10) { _game.FinalizeAuction(bot, prop, bid); break; }
					}
					_game.FinalizeAuction(null, prop, 0);
					break;
				}
			case TurnPhase.TurnComplete:
				BotManageFinances(bot);
				TryBotBuildHouses(bot);
				_game.EndTurn();
				break;
		}
	}

	private bool WouldCompleteSet(Player bot, PropertyTile candidate)
	{
		if (candidate.Type != TileType.Property) return false;
		var group = _game.Board.GetPropertiesByColor(candidate.Color);
		return group.All(p => p == candidate || p.Owner == bot);
	}

	private void TryBotBuildHouses(Player bot)
	{
		foreach (ColorGroup group in Enum.GetValues(typeof(ColorGroup)))
		{
			if (!_game.PlayerHasMonopoly(bot, group)) continue;
			var props = _game.Board.GetPropertiesByColor(group);
			foreach (var prop in props.OrderBy(p => p.Houses))
				if (bot.Money - prop.HouseCost >= 200)
					_game.BuildHouse(bot, prop);
		}
	}

	private void RefreshPropertySelector(Player activePlayer)
	{
		if (PropertySelect == null) return;

		PropertyTile previouslySelected = GetSelectedProperty();
		PropertySelect.Clear();
		_selectableProperties.Clear();

		if (activePlayer == null) return;

		foreach (PropertyTile prop in activePlayer.Properties)
		{
			if (prop == null) continue;
			int idx = _selectableProperties.Count;
			_selectableProperties.Add(prop);

			string status = prop.IsMortgaged ? " [Mortgaged]" :
				prop.Houses >= 5 ? " [Hotel]" :
				prop.Houses > 0 ? $" [{prop.Houses}H]" : "";
			PropertySelect.AddItem($"{prop.Name}{status}", idx);
		}

		if (previouslySelected != null)
		{
			int prevIndex = _selectableProperties.IndexOf(previouslySelected);
			if (prevIndex >= 0)
				PropertySelect.Select(prevIndex);
		}
		else if (_selectableProperties.Count > 0)
		{
			PropertySelect.Select(0);
		}
	}

	private PropertyTile GetSelectedProperty()
	{
		if (PropertySelect == null || _selectableProperties.Count == 0)
			return null;

		int idx = PropertySelect.Selected;
		if (idx < 0 || idx >= _selectableProperties.Count)
			return null;

		return _selectableProperties[idx];
	}

	private void OnBuildHousePressed()
	{
		if (!CanHumanAct(TurnPhase.TurnComplete)) return;
		Player player = _game.CurrentPlayer;
		PropertyTile prop = GetSelectedProperty();
		if (player == null || prop == null) return;

		_ = RunGameAction(() => _game.BuildHouse(player, prop));
	}

	private void OnSellHousePressed()
	{
		if (IsCurrentPlayerBot || _runningAction || !GameActive) return;
		Player player = _game.CurrentPlayer;
		PropertyTile prop = GetSelectedProperty();
		if (player == null || prop == null) return;

		_ = RunGameAction(() => _game.SellHouse(player, prop));
	}

	private void OnMortgagePressed()
	{
		if (IsCurrentPlayerBot || _runningAction || !GameActive) return;
		Player player = _game.CurrentPlayer;
		PropertyTile prop = GetSelectedProperty();
		if (player == null || prop == null) return;

		_ = RunGameAction(() => _game.MortgageProperty(player, prop));
	}

	private void OnUnmortgagePressed()
	{
		if (!CanHumanAct(TurnPhase.TurnComplete)) return;
		Player player = _game.CurrentPlayer;
		PropertyTile prop = GetSelectedProperty();
		if (player == null || prop == null) return;

		_ = RunGameAction(() => _game.UnmortgageProperty(player, prop));
	}

	private void OnTradePressed()
	{
		if (!CanHumanAct(TurnPhase.TurnComplete)) return;
		Player proposer = _game.CurrentPlayer;
		if (proposer == null || _game.Players.Count < 2) return;

		Player recipient = _game.Players.FirstOrDefault(p => p != proposer);
		if (recipient == null) return;

		PropertyTile selectedProp = GetSelectedProperty();
		var offer = new TradeOffer
		{
			Proposer = proposer,
			Recipient = recipient
		};

		if (selectedProp != null && selectedProp.Owner == proposer)
			offer.OfferedProperties.Add(selectedProp);

		if (recipient.IsBot && !EvaluateBotTrade(recipient, offer))
		{
			HandleGameLog($"{recipient.Name} declined the trade offer from {proposer.Name}.");
			RefreshTurnUI();
			return;
		}

		_ = RunGameAction(() => _game.ExecuteTrade(offer));
	}

	private void BotManageFinances(Player bot)
	{
		if (bot == null || !bot.IsBot) return;

		foreach (PropertyTile prop in bot.Properties.ToList())
		{
			if (prop != null && prop.IsMortgaged && bot.Money - prop.UnmortgageCost >= 250)
			{
				_game.UnmortgageProperty(bot, prop);
			}
		}

		if (bot.Money < 100)
		{
			foreach (PropertyTile prop in bot.Properties
				.Where(p => p != null && !p.IsMortgaged && p.Houses == 0 && !_game.PlayerHasMonopoly(bot, p.Color))
				.OrderBy(p => p.Price)
				.ToList())
			{
				_game.MortgageProperty(bot, prop);
				if (bot.Money >= 100) break;
			}
		}

		while (bot.Money < 100)
		{
			PropertyTile houseTarget = bot.Properties
				.Where(p => p != null && p.Houses > 0)
				.OrderByDescending(p => p.Houses)
				.FirstOrDefault();

			if (houseTarget == null || !_game.SellHouse(bot, houseTarget))
				break;
		}
	}

	private float EstimatePropertyValue(Player evaluator, PropertyTile prop)
	{
		if (prop == null) return 0f;
		float baseVal = prop.Price;
		var group = _game.Board.GetPropertiesByColor(prop.Color);
		bool completesMonopoly = prop.Type == TileType.Property &&
			group.Count > 0 &&
			group.Count(p => p.Owner == evaluator) == group.Count - 1;

		return completesMonopoly ? baseVal * 2.0f : baseVal;
	}
	private bool EvaluateBotTrade(Player bot, TradeOffer offer)
	{
		float receivedValue = offer.OfferedCash
			+ (offer.OfferedJailCards * 75f)
			+ offer.OfferedProperties.Sum(p => EstimatePropertyValue(bot, p));

		float givenValue = offer.RequestedCash
			+ (offer.RequestedJailCards * 75f)
			+ offer.RequestedProperties.Sum(p => EstimatePropertyValue(offer.Proposer, p));

		if (givenValue <= 0f) return receivedValue > 0f;
		return receivedValue >= givenValue * 1.1f;
	}
	public override void _ExitTree()
	{
		_exiting = true;
		_visualQueue.Clear();
		if (_game != null)
		{
			_game.OnDiceRolled -= HandleDiceRolled;
			_game.OnTokenTravel -= HandleTokenTravel;
			_game.OnMoneyChanged -= HandleMoneyChanged;
			_game.OnCardPresented -= HandleCardPresented;
			_game.OnGameLog -= HandleGameLog;
			_game.OnPhaseChanged -= HandlePhaseChanged;
			_game.OnPlayerBankrupt -= HandleBankruptcy;
		}
		if (GodotObject.IsInstanceValid(_activeRollButton)) _activeRollButton.Pressed -= RequestRoll;
		if (GodotObject.IsInstanceValid(EndTurnButton)) EndTurnButton.Pressed -= RequestEndTurn;
		if (GodotObject.IsInstanceValid(BuyPropertyButton)) BuyPropertyButton.Pressed -= BuyProperty;
		if (GodotObject.IsInstanceValid(DeclinePropertyButton)) DeclinePropertyButton.Pressed -= DeclineProperty;
		if (GodotObject.IsInstanceValid(PayBailButton)) PayBailButton.Pressed -= PayBail;
		if (GodotObject.IsInstanceValid(UseJailCardButton)) UseJailCardButton.Pressed -= UseJailCard;
		if (GodotObject.IsInstanceValid(RollForDoublesButton)) RollForDoublesButton.Pressed -= RollForDoubles;
		if (GodotObject.IsInstanceValid(AuctionPassButton)) AuctionPassButton.Pressed -= PassAuction;
		if (GodotObject.IsInstanceValid(AuctionConfirmButton)) AuctionConfirmButton.Pressed -= ConfirmAuction;
		if (GodotObject.IsInstanceValid(BuildHouseButton)) BuildHouseButton.Pressed -= OnBuildHousePressed;
		if (GodotObject.IsInstanceValid(SellHouseButton)) SellHouseButton.Pressed -= OnSellHousePressed;
		if (GodotObject.IsInstanceValid(MortgageButton)) MortgageButton.Pressed -= OnMortgagePressed;
		if (GodotObject.IsInstanceValid(UnmortgageButton)) UnmortgageButton.Pressed -= OnUnmortgagePressed;
		if (GodotObject.IsInstanceValid(TradeButton)) TradeButton.Pressed -= OnTradePressed;
	}
}
