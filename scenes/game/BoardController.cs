using Godot;
using System;
using System.Threading.Tasks;

public partial class BoardController : Node2D
{
	// Board corner markers
	[Export] public Node2D GO;
	[Export] public Node2D TopLeft;
	[Export] public Node2D TopRight;
	[Export] public Node2D BottomRight;

	// Player tokens
	[Export] public Godot.Collections.Array<Node2D> Tokens = new();

	// Existing dice nodes
	[Export] public Node2D DiceOne;
	[Export] public Node2D DiceTwo;

	// Optional dice number labels
	[Export] public Label DiceOneResult;
	[Export] public Label DiceTwoResult;

	// Optional roll button and status label
	[Export] public Button RollButton;
	[Export] public Label StatusLabel;

	// Optional textures for dice faces 1 through 6
	[Export] public Godot.Collections.Array<Texture2D> DiceFaces = new();

	// Movement settings
	[Export] public float HopDuration = 0.20f;
	[Export] public float HopHeight = 25f;
	[Export] public float HopPause = 0.05f;

	private const int TotalSpaces = 40;

	private readonly Dice _dice = new Dice();
	private readonly RandomNumberGenerator _random = new();

	private int[] _playerPositions;
	private int _currentPlayer = 0;
	private bool _busy = false;
	private bool _readyToRoll = false;

	public override void _Ready()
	{
		if (GO == null || TopLeft == null ||
			TopRight == null || BottomRight == null)
		{
			GD.PushError("Assign all four board corner markers.");
			return;
		}

		if (Tokens.Count == 0)
		{
			GD.PushError("Add your player tokens in the Inspector.");
			return;
		}

		_playerPositions = new int[Tokens.Count];

		// Start all players on GO
		for (int i = 0; i < Tokens.Count; i++)
		{
			if (Tokens[i] != null)
				Tokens[i].GlobalPosition = GetSpacePosition(0);
		}

		if (RollButton != null)
			RollButton.Pressed += OnRollButtonPressed;

		_readyToRoll = true;

		ShowStatus("Player 1's turn. Press R to roll!");
	}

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

	private async Task RollAndMove()
	{
		if (!_readyToRoll || _busy)
			return;

		if (Tokens[_currentPlayer] == null)
			return;

		_busy = true;

		if (RollButton != null)
			RollButton.Disabled = true;

		int movingPlayer = _currentPlayer;

		// Roll using your existing Dice.cs
		var result = _dice.Roll();

		int die1 = result.die1;
		int die2 = result.die2;
		int total = die1 + die2;

		ShowStatus($"Player {movingPlayer + 1} is rolling...");

		// Animate both dice before movement
		await AnimateDice(die1, die2);

		ShowStatus(
			$"Player {movingPlayer + 1} rolled " +
			$"{die1} + {die2} = {total}"
		);

		// Move exactly one board space per hop
		for (int step = 0; step < total; step++)
		{
			int nextSpace =
				(_playerPositions[movingPlayer] + 1) % TotalSpaces;

			Vector2 destination = GetSpacePosition(nextSpace);

			await HopToken(
				Tokens[movingPlayer],
				destination
			);

			_playerPositions[movingPlayer] = nextSpace;

			// Placeholder for passing GO rewards
			if (nextSpace == 0)
				GD.Print($"Player {movingPlayer + 1} passed GO.");

			if (HopPause > 0)
			{
				await ToSignal(
					GetTree().CreateTimer(HopPause),
					SceneTreeTimer.SignalName.Timeout
				);
			}
		}

		int landedSpace = _playerPositions[movingPlayer];

		HandleLanding(movingPlayer, landedSpace);

		// Advance to next player
		_currentPlayer =
			(_currentPlayer + 1) % Tokens.Count;

		_busy = false;

		if (RollButton != null)
			RollButton.Disabled = false;
	}

	// Animate the two existing dice nodes
	private async Task AnimateDice(int die1, int die2)
	{
		if (DiceOne == null && DiceTwo == null)
		{
			UpdateDiceResults(die1, die2);
			return;
		}

		Vector2 startOne = DiceOne?.Position ?? Vector2.Zero;
		Vector2 startTwo = DiceTwo?.Position ?? Vector2.Zero;

		float rotationOne = DiceOne?.Rotation ?? 0f;
		float rotationTwo = DiceTwo?.Rotation ?? 0f;

		// Shake, move, and rotate both dice
		for (int i = 0; i < 12; i++)
		{
			Tween tween = CreateTween().SetParallel(true);

			if (DiceOne != null)
			{
				Vector2 offset = new Vector2(
					_random.RandfRange(-15f, 15f),
					_random.RandfRange(-15f, 15f)
				);

				tween.TweenProperty(
					DiceOne,
					"position",
					startOne + offset,
					0.06f
				);

				tween.TweenProperty(
					DiceOne,
					"rotation",
					DiceOne.Rotation + 0.7f,
					0.06f
				);

				SetDiceFace(DiceOne, _random.RandiRange(1, 6));
			}

			if (DiceTwo != null)
			{
				Vector2 offset = new Vector2(
					_random.RandfRange(-15f, 15f),
					_random.RandfRange(-15f, 15f)
				);

				tween.TweenProperty(
					DiceTwo,
					"position",
					startTwo + offset,
					0.06f
				);

				tween.TweenProperty(
					DiceTwo,
					"rotation",
					DiceTwo.Rotation - 0.7f,
					0.06f
				);

				SetDiceFace(DiceTwo, _random.RandiRange(1, 6));
			}

			await ToSignal(tween, Tween.SignalName.Finished);
		}

		// Bring both dice back to their original spots
		Tween landing = CreateTween().SetParallel(true);

		if (DiceOne != null)
		{
			landing.TweenProperty(
				DiceOne, "position", startOne, 0.15f
			);

			landing.TweenProperty(
				DiceOne, "rotation",
				rotationOne + Mathf.Tau, 0.15f
			);
		}

		if (DiceTwo != null)
		{
			landing.TweenProperty(
				DiceTwo, "position", startTwo, 0.15f
			);

			landing.TweenProperty(
				DiceTwo, "rotation",
				rotationTwo - Mathf.Tau, 0.15f
			);
		}

		await ToSignal(landing, Tween.SignalName.Finished);

		if (DiceOne != null)
			DiceOne.Rotation = rotationOne;

		if (DiceTwo != null)
			DiceTwo.Rotation = rotationTwo;

		// Show the actual rolled values
		SetDiceFace(DiceOne, die1);
		SetDiceFace(DiceTwo, die2);
		UpdateDiceResults(die1, die2);
	}

	private void SetDiceFace(Node2D dieNode, int value)
	{
		if (dieNode == null || DiceFaces.Count != 6)
			return;

		Sprite2D sprite = dieNode as Sprite2D;

		if (sprite == null)
			sprite = dieNode.GetNodeOrNull<Sprite2D>("Sprite2D");

		if (sprite != null && DiceFaces[value - 1] != null)
			sprite.Texture = DiceFaces[value - 1];
	}

	private void UpdateDiceResults(int die1, int die2)
	{
		if (DiceOneResult != null)
			DiceOneResult.Text = die1.ToString();

		if (DiceTwoResult != null)
			DiceTwoResult.Text = die2.ToString();
	}

	// Hop the token from one tile to the next
	private async Task HopToken(Node2D token, Vector2 destination)
	{
		Vector2 startingPosition = token.GlobalPosition;

		Tween tween = CreateTween();

		tween.TweenMethod(
			Callable.From<float>(progress =>
			{
				Vector2 position =
					startingPosition.Lerp(destination, progress);

				float jump =
					Mathf.Sin(progress * Mathf.Pi) * HopHeight;

				token.GlobalPosition =
					position + Vector2.Up * jump;
			}),
			0.0f,
			1.0f,
			HopDuration
		);

		await ToSignal(tween, Tween.SignalName.Finished);

		token.GlobalPosition = destination;
	}

	// Get a space's position using four board corners
	private Vector2 GetSpacePosition(int space)
	{
		space = ((space % TotalSpaces) + TotalSpaces)
			% TotalSpaces;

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

	// Landing events can later connect to property and card logic
	private void HandleLanding(int playerIndex, int space)
	{
		GD.Print(
			$"Player {playerIndex + 1} landed on space {space}."
		);

		ShowStatus(
			$"Player {playerIndex + 1} landed on space {space}.\n" +
			$"Player {((_currentPlayer + 1) % Tokens.Count) + 1} is next."
		);
	}

	private void ShowStatus(string message)
	{
		GD.Print(message);

		if (StatusLabel != null)
			StatusLabel.Text = message;
	}
}
