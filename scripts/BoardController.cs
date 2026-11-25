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

	[Export]
	public Godot.Collections.Array<Node2D> BoardSpaceMarkers = new();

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

	// Kept for compatibility with existing scene data.
	// The new dice code uses the spritesheet directly.
	[Export]
	public Godot.Collections.Array<Texture2D> DiceFaces = new();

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
	// TOKEN ANIMATION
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
		_random.Randomize();

		GD.Print("BoardController started.");

		// Check for 40 individual tile markers.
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

		// Use the four corner markers if
		// individual tile markers are not assigned.
		if (!_useExactMarkers)
		{
			GD.Print("Using four-corner board movement.");

			if (GO == null ||
				TopLeft == null ||
				TopRight == null ||
				BottomRight == null)
			{
				GD.PushError(
					"One or more board corner markers are missing."
				);
				return;
			}
		}

		// Verify player tokens.
		if (Tokens.Count == 0)
		{
			GD.PushError("No player tokens assigned!");
			return;
		}

		for (int i = 0; i < Tokens.Count; i++)
		{
			if (Tokens[i] == null)
			{
				GD.PushError(
					$"Player token {i + 1} is missing."
				);
				return;
			}
		}

		_playerPositions = new int[Tokens.Count];
		_playerMoney = new int[Tokens.Count];
		_hasJailFreeCard = new bool[Tokens.Count];
		_inJail = new bool[Tokens.Count];

		// Place every token on GO.
		for (int i = 0; i < Tokens.Count; i++)
		{
			_playerPositions[i] = 0;
			_playerMoney[i] = StartingMoney;

			Tokens[i].GlobalPosition =
				GetSpacePosition(0);
		}

		// Connect the Roll button.
		if (RollButton != null)
		{
			RollButton.Pressed += OnRollButtonPressed;
		}
		else
		{
			GD.PushWarning(
				"Roll Button is not assigned. " +
				"Press R on your keyboard to roll."
			);
		}

		if (DiceOne == null || DiceTwo == null)
		{
			GD.PushWarning(
				"One or both dice references are missing."
			);
		}

		if (ChancePopup != null)
			ChancePopup.Title = "CHANCE";

		UpdateMoneyUI();

		_readyToRoll = true;

		ShowStatus(
			"Player 1's turn. Press R or Roll!"
		);

		GD.Print("BoardController is ready!");
	}

	// ====================================
	// KEYBOARD INPUT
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
	// ROLL DICE AND MOVE PLAYER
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

			// Generate two random dice values.
			int die1 = (int)_random.RandiRange(1, 6);
			int die2 = (int)_random.RandiRange(1, 6);

			int total = die1 + die2;

			ShowStatus(
				$"Player {movingPlayer + 1} is rolling..."
			);

			GD.Print(
				$"Dice rolled: {die1} + {die2} = {total}"
			);

			// Animate both dice.
			await AnimateDice(die1, die2);

			// Move the token one tile at a time.
			await MoveTokenSteps(
				movingPlayer,
				total
			);

			int landedSpace =
				_playerPositions[movingPlayer];

			GD.Print(
				$"Player {movingPlayer + 1} landed on space {landedSpace}"
			);

			// Handle Chance and other landing events.
			string landingMessage =
				await HandleLanding(
					movingPlayer,
					landedSpace
				);

			// Switch to the next player.
			_currentPlayer =
				(_currentPlayer + 1) % Tokens.Count;

			ShowStatus(
				landingMessage + "\n" +
				$"Player {_currentPlayer + 1}'s turn."
			);
		}
		catch (Exception exception)
		{
			GD.PushError(
				"Error during player turn: " +
				exception.Message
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

		// Randomize the dice faces while rolling.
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
					(int)_random.RandiRange(1, 6)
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
					(int)_random.RandiRange(1, 6)
				);
			}

			await ToSignal(
				tween,
				Tween.SignalName.Finished
			);
		}

		// Return both dice to their original positions.
		Tween finish =
			CreateTween().SetParallel(true);

		if (DiceOne != null)
		{
			finish.TweenProperty(
				DiceOne,
				"position",
				startOne,
				0.15f
			);

			finish.TweenProperty(
				DiceOne,
				"rotation",
				rotationOne,
				0.15f
			);
		}

		if (DiceTwo != null)
		{
			finish.TweenProperty(
				DiceTwo,
				"position",
				startTwo,
				0.15f
			);

			finish.TweenProperty(
				DiceTwo,
				"rotation",
				rotationTwo,
				0.15f
			);
		}

		await ToSignal(
			finish,
			Tween.SignalName.Finished
		);

		// Display the actual rolled numbers.
		SetDiceFace(DiceOne, die1);
		SetDiceFace(DiceTwo, die2);

		UpdateDiceResults(die1, die2);
	}

	// ====================================
	// FIND DICE SPRITE
	// ====================================

	private Sprite2D FindDiceSprite(Node2D dieNode)
	{
		if (dieNode == null)
			return null;

		// Your Sprite2D child is named "dice".
		Sprite2D sprite =
			dieNode.GetNodeOrNull<Sprite2D>("dice");

		if (sprite != null)
			return sprite;

		// Search for a child named dice.
		Node found = dieNode.FindChild(
			"dice",
			true,
			false
		);

		if (found is Sprite2D foundSprite)
			return foundSprite;

		// Fallback: find the first Sprite2D child.
		return FindFirstSprite2D(dieNode);
	}

	private Sprite2D FindFirstSprite2D(Node parent)
	{
		foreach (Node child in parent.GetChildren())
		{
			if (child is Sprite2D sprite)
				return sprite;

			Sprite2D nested =
				FindFirstSprite2D(child);

			if (nested != null)
				return nested;
		}

		return null;
	}

	// ====================================
	// DISPLAY DICE SPRITESHEET FRAMES
	// ====================================

	private void SetDiceFace(Node2D dieNode, int value)
	{
		if (dieNode == null)
			return;

		Sprite2D sprite = FindDiceSprite(dieNode);

		if (sprite == null)
		{
			GD.PushWarning(
				"Could not find the Sprite2D inside " +
				dieNode.Name
			);
			return;
		}

		if (sprite.Texture == null)
		{
			GD.PushWarning(
				"The dice Sprite2D has no texture assigned."
			);
			return;
		}

		// Your image contains six horizontal frames.
		sprite.Hframes = 6;
		sprite.Vframes = 1;

		// Godot starts frames at zero.
		// Dice values start at one.
		sprite.Frame = Mathf.Clamp(value, 1, 6) - 1;
	}

	private void UpdateDiceResults(int die1, int die2)
	{
		if (DiceOneResult != null)
			DiceOneResult.Text = die1.ToString();

		if (DiceTwoResult != null)
			DiceTwoResult.Text = die2.ToString();
	}

	// ====================================
	// MOVE TOKEN TILE BY TILE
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

			// Animate one tile before continuing.
			await HopToken(
				Tokens[playerIndex],
				destination
			);

			// Update the position after the hop.
			_playerPositions[playerIndex] =
				nextSpace;

			// Collect money when passing GO.
			if (nextSpace == 0 && direction > 0)
			{
				_playerMoney[playerIndex] += PassGoMoney;

				GD.Print(
					$"Player {playerIndex + 1} collected $200."
				);

				UpdateMoneyUI();
			}

			// Small pause between tile movements.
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
		if (token == null)
			return;

		Vector2 start = token.GlobalPosition;

		Tween tween = CreateTween();

		tween.TweenMethod(
			Callable.From<float>(progress =>
			{
				// Move between the two tile positions.
				Vector2 position =
					start.Lerp(destination, progress);

				// Create a small jumping effect.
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

		// Ensure the token finishes exactly on the tile.
		token.GlobalPosition = destination;
	}

	// ====================================
	// CALCULATE BOARD SPACE POSITIONS
	// ====================================

	private Vector2 GetSpacePosition(int space)
	{
		space =
			((space % TotalSpaces) + TotalSpaces)
			% TotalSpaces;

		// Use individual markers if all 40 exist.
		if (_useExactMarkers)
		{
			return BoardSpaceMarkers[space].GlobalPosition;
		}

		// Otherwise use the four existing corners.
		//
		// Space 0  = GO
		// Space 10 = TopLeft
		// Space 20 = TopRight
		// Space 30 = BottomRight
		//
		// This preserves the existing board direction.

		if (space < 10)
		{
			return GO.GlobalPosition.Lerp(
				TopLeft.GlobalPosition,
				space / 10f
			);
		}

		if (space < 20)
		{
			return TopLeft.GlobalPosition.Lerp(
				TopRight.GlobalPosition,
				(space - 10) / 10f
			);
		}

		if (space < 30)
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
		// Only these three spaces trigger Chance.
		if (space == ChanceSpace1 ||
			space == ChanceSpace2 ||
			space == ChanceSpace3)
		{
			ShowStatus(
				$"Player {playerIndex + 1} landed on Chance!"
			);

			string cardResult =
				await DrawChanceCard(playerIndex);

			return $"Chance: {cardResult}\n" +
				   $"Balance: ${_playerMoney[playerIndex]}";
		}

		if (space == 0)
		{
			return $"Player {playerIndex + 1} landed on GO.";
		}

		if (space == JailSpace)
		{
			return $"Player {playerIndex + 1} is just visiting Jail.";
		}

		return $"Player {playerIndex + 1} landed on space {space}.";
	}

	// ====================================
	// DRAW CHANCE CARD
	// ====================================

	private async Task<string> DrawChanceCard(
		int playerIndex)
	{
		int cardIndex =
			(int)_random.RandiRange(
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

			while (ChancePopup.Visible)
			{
				await ToSignal(
					ChancePopup,
					Window.SignalName.VisibilityChanged
				);
			}
		}

		await ApplyChanceCard(
			playerIndex,
			cardIndex
		);

		UpdateMoneyUI();

		return cardText;
	}

	// ====================================
	// APPLY CHANCE CARD EFFECT
	// ====================================

	private async Task ApplyChanceCard(
		int playerIndex,
		int cardIndex)
	{
		switch (cardIndex)
		{
			case 0:
				{
					// Advance to GO.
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
						_playerMoney[playerIndex] += PassGoMoney;
					}

					break;
				}

			case 1:
				_playerMoney[playerIndex] += 50;
				break;

			case 2:
				_playerMoney[playerIndex] -= 15;
				break;

			case 3:
				{
					// Go directly to Jail.
					_playerPositions[playerIndex] = JailSpace;
					_inJail[playerIndex] = true;

					await HopToken(
						Tokens[playerIndex],
						GetSpacePosition(JailSpace)
					);

					break;
				}

			case 4:
				_playerMoney[playerIndex] -= 25;
				break;

			case 5:
				_playerMoney[playerIndex] += 20;
				break;

			case 6:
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
	// UPDATE PLAYER MONEY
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
	// GAME STATUS
	// ====================================

	private void ShowStatus(string message)
	{
		GD.Print(message);

		if (StatusLabel != null)
			StatusLabel.Text = message;
	}
}
