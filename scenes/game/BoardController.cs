using Godot;
using System;
using System.Threading.Tasks;

public partial class BoardController : Node2D
{
	// ====================================
	// BOARD SETTINGS
	// ====================================

	private const int TotalSpaces = 40;
	private const int StartingMoney = 1500;
	private const int PassGoMoney = 200;
	private const int JailSpace = 10;

	// Exact tile centers, in board order:
	// Space 0 = GO, Space 1 = next tile, etc.
	[Export]
	public Godot.Collections.Array<Node2D> BoardSpaceMarkers = new();

	// Fallback if exact markers are not assigned
	[Export] public Node2D GO;
	[Export] public Node2D TopLeft;
	[Export] public Node2D TopRight;
	[Export] public Node2D BottomRight;

	// ====================================
	// PLAYER TOKENS
	// ====================================

	[Export]
	public Godot.Collections.Array<Node2D> Tokens = new();

	private int[] _playerPositions;
	private int[] _playerMoney;
	private bool[] _hasJailFreeCard;
	private bool[] _inJail;

	private int _currentPlayer = 0;
	private bool _busy = false;
	private bool _readyToRoll = false;
	private bool _useExactMarkers = false;

	// ====================================
	// DICE
	// ====================================

	[Export] public Node2D DiceOne;
	[Export] public Node2D DiceTwo;

	[Export] public Label DiceOneResult;
	[Export] public Label DiceTwoResult;

	[Export]
	public Godot.Collections.Array<Texture2D> DiceFaces = new();

	private readonly Dice _dice = new Dice();
	private readonly RandomNumberGenerator _random = new();

	// ====================================
	// USER INTERFACE
	// ====================================

	[Export] public Button RollButton;
	[Export] public Label StatusLabel;
	[Export] public AcceptDialog ChancePopup;

	[Export]
	public Godot.Collections.Array<Label> MoneyLabels = new();

	// ====================================
	// ANIMATION
	// ====================================

	[Export] public float HopDuration = 0.20f;
	[Export] public float HopHeight = 25f;
	[Export] public float HopPause = 0.05f;

	// ====================================
	// CHANCE TILE LOCATIONS
	// ====================================

	[Export] public int ChanceSpace1 = 7;
	[Export] public int ChanceSpace2 = 22;
	[Export] public int ChanceSpace3 = 36;

	// ====================================
	// CHANCE CARDS
	// ====================================

	private readonly string[] _chanceCards =
	{
		"Advance to GO. Collect $200.",
		"The bank pays you $50.",
		"Pay a $15 service fee.",
		"Go directly to Jail.",
		"Pay $25 for property repairs.",
		"You found $20. Collect it.",
		"Get Out of Jail Free!",
		"Move forward 5 spaces.",
		"Collect $100 from the bank.",
		"Pay a $50 penalty.",
		"Receive a $25 reward.",
		"Pay $20 in fees.",
		"Collect a $75 bonus.",
		"Pay a $35 fine.",
		"Move back 3 spaces.",
        "Collect $150 from the bank."
	};

	// ====================================
	// READY
	// ====================================

	public override void _Ready()
	{
		// Check if all 40 exact tile markers exist
		_useExactMarkers =
			BoardSpaceMarkers.Count == TotalSpaces;

		if (_useExactMarkers)
		{
			for (int i = 0; i < TotalSpaces; i++)
			{
				if (BoardSpaceMarkers[i] == null)
				{
					_useExactMarkers = false;
					break;
				}
			}
		}

		if (!_useExactMarkers)
		{
			GD.PushWarning(
				"Using four-corner movement. " +
				"For accurate positioning, assign " +
                "all 40 BoardSpaceMarkers."
			);

			if (GO == null ||
				TopLeft == null ||
				TopRight == null ||
				BottomRight == null)
			{
				GD.PushError(
					"Assign all 40 tile markers OR " +
                    "the four board corner markers."
				);
				return;
			}
		}

		if (Tokens.Count == 0)
		{
			GD.PushError("No player tokens assigned.");
			return;
		}

		for (int i = 0; i < Tokens.Count; i++)
		{
			if (Tokens[i] == null)
			{
				GD.PushError(
					$"Token {i + 1} is missing."
				);
				return;
			}
		}

		_playerPositions = new int[Tokens.Count];
		_playerMoney = new int[Tokens.Count];
		_hasJailFreeCard = new bool[Tokens.Count];
		_inJail = new bool[Tokens.Count];

		// Start every token on GO
		for (int i = 0; i < Tokens.Count; i++)
		{
			_playerPositions[i] = 0;
			_playerMoney[i] = StartingMoney;

			Tokens[i].GlobalPosition =
				GetSpacePosition(0);
		}

		if (RollButton != null)
			RollButton.Pressed += OnRollButtonPressed;

		if (ChancePopup != null)
			ChancePopup.Title = "CHANCE";

		UpdateMoneyUI();

		_readyToRoll = true;

		ShowStatus(
            "Player 1's turn. Press R to roll!"
		);
	}

	// ====================================
	// KEYBOARD CONTROLS
	// ====================================

	public override void _UnhandledInput(InputEvent input)
	{
		if (input is InputEventKey key &&
			key.Pressed &&
			!key.Echo &&
			key.Keycode == Key.R)
		{
			_ = RollAndMove();

			GetViewport().SetInputAsHandled();
		}
	}

	private void OnRollButtonPressed()
	{
		_ = RollAndMove();
	}

	// ====================================
	// ROLL DICE
	// ====================================

	private async Task RollAndMove()
	{
		if (!_readyToRoll || _busy)
			return;

		_busy = true;

		if (RollButton != null)
			RollButton.Disabled = true;

		try
		{
			int movingPlayer = _currentPlayer;

			var result = _dice.Roll();

			int die1 = result.die1;
			int die2 = result.die2;
			int total = die1 + die2;

			ShowStatus(
				$"Player {movingPlayer + 1} is rolling..."
			);

			await AnimateDice(die1, die2);

			GD.Print(
				$"Player {movingPlayer + 1} " +
				$"rolled {die1} + {die2} = {total}"
			);

			// Move exactly the dice total
			await MoveTokenSteps(
				movingPlayer,
				total
			);

			int landedSpace =
				_playerPositions[movingPlayer];

			GD.Print(
				$"Player {movingPlayer + 1} " +
				$"landed on space {landedSpace}"
			);

			// Apply the correct landing event
			string landingMessage =
				await HandleLanding(
					movingPlayer,
					landedSpace
				);

			// Switch to the next player
			_currentPlayer =
				(_currentPlayer + 1) % Tokens.Count;

			ShowStatus(
				landingMessage + "\n" +
				$"Player {_currentPlayer + 1}'s turn."
			);
		}
		finally
		{
			_busy = false;

			if (RollButton != null)
				RollButton.Disabled = false;

			UpdateMoneyUI();
		}
	}

	// ====================================
	// DICE ANIMATION
	// ====================================

	private async Task AnimateDice(int die1, int die2)
	{
		if (DiceOne == null && DiceTwo == null)
		{
			UpdateDiceResults(die1, die2);
			return;
		}

		Vector2 startOne =
			DiceOne?.Position ?? Vector2.Zero;

		Vector2 startTwo =
			DiceTwo?.Position ?? Vector2.Zero;

		float rotationOne =
			DiceOne?.Rotation ?? 0f;

		float rotationTwo =
			DiceTwo?.Rotation ?? 0f;

		for (int i = 0; i < 16; i++)
		{
			Tween tween =
				CreateTween().SetParallel(true);

			if (DiceOne != null)
			{
				tween.TweenProperty(
					DiceOne,
					"rotation",
					DiceOne.Rotation + Mathf.Pi / 3f,
					0.07f
				);

				tween.TweenProperty(
					DiceOne,
					"position",
					startOne + new Vector2(
						_random.RandfRange(-10, 10),
						_random.RandfRange(-10, 10)
					),
					0.07f
				);

				SetDiceFace(
					DiceOne,
					_random.RandiRange(1, 6)
				);
			}

			if (DiceTwo != null)
			{
				tween.TweenProperty(
					DiceTwo,
					"rotation",
					DiceTwo.Rotation - Mathf.Pi / 3f,
					0.07f
				);

				tween.TweenProperty(
					DiceTwo,
					"position",
					startTwo + new Vector2(
						_random.RandfRange(-10, 10),
						_random.RandfRange(-10, 10)
					),
					0.07f
				);

				SetDiceFace(
					DiceTwo,
					_random.RandiRange(1, 6)
				);
			}

			await ToSignal(
				tween,
				Tween.SignalName.Finished
			);
		}

		Tween finish =
			CreateTween().SetParallel(true);

		if (DiceOne != null)
		{
			finish.TweenProperty(
				DiceOne, "position", startOne, 0.15f
			);

			finish.TweenProperty(
				DiceOne, "rotation", rotationOne, 0.15f
			);
		}

		if (DiceTwo != null)
		{
			finish.TweenProperty(
				DiceTwo, "position", startTwo, 0.15f
			);

			finish.TweenProperty(
				DiceTwo, "rotation", rotationTwo, 0.15f
			);
		}

		await ToSignal(
			finish,
			Tween.SignalName.Finished
		);

		SetDiceFace(DiceOne, die1);
		SetDiceFace(DiceTwo, die2);

		UpdateDiceResults(die1, die2);
	}

	private void SetDiceFace(Node2D dieNode, int value)
	{
		if (dieNode == null ||
			DiceFaces.Count != 6 ||
			value < 1 || value > 6)
			return;

		Sprite2D sprite = dieNode as Sprite2D;

		if (sprite == null)
		{
			sprite =
				dieNode.GetNodeOrNull<Sprite2D>(
                    "Sprite2D"
				);
		}

		if (sprite != null &&
			DiceFaces[value - 1] != null)
		{
			sprite.Texture = DiceFaces[value - 1];
		}
	}

	private void UpdateDiceResults(int die1, int die2)
	{
		if (DiceOneResult != null)
			DiceOneResult.Text = die1.ToString();

		if (DiceTwoResult != null)
			DiceTwoResult.Text = die2.ToString();
	}

	// ====================================
	// TILE-BY-TILE TOKEN MOVEMENT
	// ====================================

	private async Task MoveTokenSteps(
		int playerIndex,
		int steps)
	{
		int direction = steps >= 0 ? 1 : -1;

		for (int i = 0; i < Math.Abs(steps); i++)
		{
			int currentSpace =
				_playerPositions[playerIndex];

			int nextSpace =
				(currentSpace + direction + TotalSpaces)
				% TotalSpaces;

			GD.Print(
				$"Player {playerIndex + 1}: " +
				$"Space {currentSpace} -> Space {nextSpace}"
			);

			Vector2 destination =
				GetSpacePosition(nextSpace);

			await HopToken(
				Tokens[playerIndex],
				destination
			);

			// Only update after reaching the tile
			_playerPositions[playerIndex] =
				nextSpace;

			if (nextSpace == 0 && direction > 0)
			{
				_playerMoney[playerIndex] += PassGoMoney;

				GD.Print(
					$"Player {playerIndex + 1} " +
                    "collected $200 passing GO."
				);

				UpdateMoneyUI();
			}

			if (HopPause > 0)
			{
				await ToSignal(
					GetTree().CreateTimer(HopPause),
					SceneTreeTimer.SignalName.Timeout
				);
			}
		}
	}

	// ====================================
	// TOKEN HOP ANIMATION
	// ====================================

	private async Task HopToken(
		Node2D token,
		Vector2 destination)
	{
		Vector2 start = token.GlobalPosition;

		Tween tween = CreateTween();

		tween.TweenMethod(
			Callable.From<float>(progress =>
			{
				Vector2 position =
					start.Lerp(destination, progress);

				float jump =
					Mathf.Sin(progress * Mathf.Pi)
					* HopHeight;

				token.GlobalPosition =
					position + Vector2.Up * jump;
			}),
			0.0f,
			1.0f,
			Math.Max(HopDuration, 0.01f)
		);

		await ToSignal(
			tween,
			Tween.SignalName.Finished
		);

		token.GlobalPosition = destination;
	}

	// ====================================
	// FIND CORRECT BOARD TILE POSITION
	// ====================================

	private Vector2 GetSpacePosition(int space)
	{
		space =
			((space % TotalSpaces) + TotalSpaces)
			% TotalSpaces;

		// Preferred method:
		// Use the actual center of each tile.
		if (_useExactMarkers)
		{
			return BoardSpaceMarkers[space].GlobalPosition;
		}

		// Fallback for older scenes:
		// Assumes GO at bottom-left,
		// moving up, then right, then down,
		// and finally left back to GO.

		if (space <= 10)
		{
			return GO.GlobalPosition.Lerp(
				TopLeft.GlobalPosition,
				space / 10f
			);
		}

		if (space <= 20)
		{
			return TopLeft.GlobalPosition.Lerp(
				TopRight.GlobalPosition,
				(space - 10) / 10f
			);
		}

		if (space <= 30)
		{
			return TopRight.GlobalPosition.Lerp(
				BottomRight.GlobalPosition,
				(space - 20) / 10f
			);
		}

		return BottomRight.GlobalPosition.Lerp(
			GO.GlobalPosition,
			(space - 30) / 10f
		);
	}

	// ====================================
	// LANDING DETECTION
	// ====================================

	private async Task<string> HandleLanding(
		int playerIndex,
		int space)
	{
		// Chance ONLY on the three Chance spaces
		if (space == ChanceSpace1 ||
			space == ChanceSpace2 ||
			space == ChanceSpace3)
		{
			ShowStatus(
				$"Player {playerIndex + 1} " +
                "landed on Chance!"
			);

			string cardResult =
				await DrawChanceCard(playerIndex);

			return $"Chance: {cardResult}\n" +
				   $"Balance: ${_playerMoney[playerIndex]}";
		}

		// Normal spaces do NOT trigger Chance.
		if (space == 0)
		{
			return $"Player {playerIndex + 1} " +
				   "landed on GO.";
		}

		if (space == JailSpace)
		{
			return $"Player {playerIndex + 1} " +
				   "is just visiting Jail.";
		}

		// Other board spaces
		return $"Player {playerIndex + 1} " +
			   $"landed on space {space}.";
	}

	// ====================================
	// DRAW CHANCE CARD
	// ====================================

	private async Task<string> DrawChanceCard(
		int playerIndex)
	{
		int cardIndex =
			_random.RandiRange(
				0,
				_chanceCards.Length - 1
			);

		string cardText = _chanceCards[cardIndex];

		GD.Print("Chance card: " + cardText);

		if (ChancePopup != null)
		{
			ChancePopup.DialogText = cardText;

			ChancePopup.PopupCentered(
				new Vector2I(520, 220)
			);

			// Pause gameplay while popup is open
			while (ChancePopup.Visible)
			{
				await ToSignal(
					ChancePopup,
					Window.SignalName.VisibilityChanged
				);
			}
		}

		// Apply the effect after closing popup
		await ApplyChanceCard(
			playerIndex,
			cardIndex
		);

		UpdateMoneyUI();

		return cardText;
	}

	// ====================================
	// APPLY CHANCE EFFECT
	// ====================================

	private async Task ApplyChanceCard(
		int playerIndex,
		int cardIndex)
	{
		switch (cardIndex)
		{
			case 0:
				// Advance to GO
				int stepsToGo =
					(TotalSpaces -
					 _playerPositions[playerIndex])
					% TotalSpaces;

				if (stepsToGo > 0)
				{
					await MoveTokenSteps(
						playerIndex,
						stepsToGo
					);
				}
				else
				{
					_playerMoney[playerIndex] += 200;
				}
				break;

			case 1:
				_playerMoney[playerIndex] += 50;
				break;

			case 2:
				_playerMoney[playerIndex] -= 15;
				break;

			case 3:
				// Go directly to Jail
				_playerPositions[playerIndex] = JailSpace;
				_inJail[playerIndex] = true;

				await HopToken(
					Tokens[playerIndex],
					GetSpacePosition(JailSpace)
				);
				break;

			case 4:
				_playerMoney[playerIndex] -= 25;
				break;

			case 5:
				_playerMoney[playerIndex] += 20;
				break;

			case 6:
				// Keep Get Out of Jail Free
				_hasJailFreeCard[playerIndex] = true;
				break;

			case 7:
				await MoveTokenSteps(playerIndex, 5);
				break;

			case 8:
				_playerMoney[playerIndex] += 100;
				break;

			case 9:
				_playerMoney[playerIndex] -= 50;
				break;

			case 10:
				_playerMoney[playerIndex] += 25;
				break;

			case 11:
				_playerMoney[playerIndex] -= 20;
				break;

			case 12:
				_playerMoney[playerIndex] += 75;
				break;

			case 13:
				_playerMoney[playerIndex] -= 35;
				break;

			case 14:
				await MoveTokenSteps(playerIndex, -3);
				break;

			case 15:
				_playerMoney[playerIndex] += 150;
				break;
		}
	}

	// ====================================
	// MONEY UI
	// ====================================

	private void UpdateMoneyUI()
	{
		if (_playerMoney == null)
			return;

		for (int i = 0;
			 i < _playerMoney.Length &&
			 i < MoneyLabels.Count;
			 i++)
		{
			if (MoneyLabels[i] != null)
			{
				MoneyLabels[i].Text =
					$"${_playerMoney[i]}";
			}
		}
	}

	// ====================================
	// GAME MESSAGES
	// ====================================

	private void ShowStatus(string message)
	{
		GD.Print(message);

		if (StatusLabel != null)
			StatusLabel.Text = message;
	}
}
