using Godot;

public partial class BoardController : Node2D
{
	// Four corners of the Monopoly board
	[Export] public Marker2D GO { get; set; }
	[Export] public Marker2D TopLeft { get; set; }
	[Export] public Marker2D TopRight { get; set; }
	[Export] public Marker2D BottomRight { get; set; }

	// All four player tokens
	[Export]
	public Godot.Collections.Array<Node2D> Tokens { get; set; } = new();

	// Movement settings
	[Export] public float MoveSpeed = 0.4f;
	[Export] public float HopHeight = 20f;
	[Export] public float HopPause = 0.08f;

	// Track player positions and turns
	private int[] playerPositions;
	private int currentPlayer = 0;
	private bool isMoving = false;

	public override void _Ready()
	{
		if (!IsConfigured())
		{
			GD.PushError("Assign all corners and tokens!");
			return;
		}

		playerPositions = new int[Tokens.Count];

		// Start all players at GO
		for (int i = 0; i < Tokens.Count; i++)
		{
			playerPositions[i] = 0;

			Tokens[i].GlobalPosition =
				GO.GlobalPosition + GetTokenOffset(i);
		}

		GD.Print("Monopoly game ready!");
		GD.Print("Press R to roll the dice.");
	}

	// Check that all required nodes are assigned
	private bool IsConfigured()
	{
		if (GO == null ||
			TopLeft == null ||
			TopRight == null ||
			BottomRight == null ||
			Tokens.Count == 0)
		{
			return false;
		}

		foreach (Node2D token in Tokens)
		{
			if (token == null)
				return false;
		}

		return true;
	}

	// Offset tokens so they don't overlap
	private Vector2 GetTokenOffset(int player)
	{
		Vector2[] offsets =
		{
			new Vector2(-8, -8),
			new Vector2(8, -8),
			new Vector2(-8, 8),
			new Vector2(8, 8)
		};

		return offsets[player % 4];
	}

	// Calculate the position of each board tile
	private Vector2 GetSpacePosition(int space)
	{
		int side = space / 10;
		int step = space % 10;

		Marker2D start;
		Marker2D end;

		switch (side)
		{
			case 0:
				start = GO;
				end = TopLeft;
				break;

			case 1:
				start = TopLeft;
				end = TopRight;
				break;

			case 2:
				start = TopRight;
				end = BottomRight;
				break;

			default:
				start = BottomRight;
				end = GO;
				break;
		}

		// Account for larger corner tiles
		const float cornerGap = 1.5f;

		float fraction = step == 0
			? 0f
			: (cornerGap + step - 1) /
			  (8f + 2f * cornerGap);

		return start.GlobalPosition.Lerp(
			end.GlobalPosition,
			fraction
		);
	}

	// Press R to roll dice
	public override void _UnhandledInput(InputEvent e)
	{
		if (e is InputEventKey key &&
			key.Pressed &&
			!key.Echo &&
			key.Keycode == Key.R)
		{
			RollDice();
		}
	}

	// Roll dice and move the current player
	private async void RollDice()
	{
		if (isMoving || playerPositions == null)
			return;

		isMoving = true;

		// Roll two six-sided dice
		int dice1 = GD.RandRange(1, 6);
		int dice2 = GD.RandRange(1, 6);

		int total = dice1 + dice2;

		GD.Print("------------------------");
		GD.Print($"Player {currentPlayer + 1}'s turn");
		GD.Print($"Dice 1: {dice1}");
		GD.Print($"Dice 2: {dice2}");
		GD.Print($"Total rolled: {total}");

		Node2D token = Tokens[currentPlayer];

		// Move one tile at a time
		for (int i = 0; i < total; i++)
		{
			// Advance to the next tile
			playerPositions[currentPlayer] =
				(playerPositions[currentPlayer] + 1) % 40;

			int space = playerPositions[currentPlayer];

			Vector2 destination =
				GetSpacePosition(space) +
				GetTokenOffset(currentPlayer);

			// Remember the starting position
			Vector2 start = token.GlobalPosition;

			// Create the hopping animation
			Tween tween = CreateTween();

			tween.TweenMethod(
				Callable.From<float>((progress) =>
				{
					// Move toward the next tile
					Vector2 position =
						start.Lerp(destination, progress);

					// Make the token jump upward
					// and come back down
					float jump =
						Mathf.Sin(progress * Mathf.Pi) *
						HopHeight;

					token.GlobalPosition =
						position + new Vector2(0, -jump);
				}),
				0.0f,
				1.0f,
				MoveSpeed
			);

			// Small pause between each hop
			tween.TweenInterval(HopPause);

			// Wait until this hop finishes
			await ToSignal(
				tween,
				Tween.SignalName.Finished
			);

			// Make sure token lands exactly
			token.GlobalPosition = destination;

			GD.Print($"Hopped to tile {space}");
		}

		// Get final landing position
		int landedSpace = playerPositions[currentPlayer];

		GD.Print(
			$"Player {currentPlayer + 1} landed on tile {landedSpace}"
		);

		// Check which tile was landed on
		HandleLanding(landedSpace);

		// Switch to the next player
		currentPlayer =
			(currentPlayer + 1) % Tokens.Count;

		GD.Print(
			$"Next turn: Player {currentPlayer + 1}"
		);

		isMoving = false;
	}

	// Handle special Monopoly spaces
	private void HandleLanding(int tile)
	{
		switch (tile)
		{
			case 0:
				GD.Print("Landed on GO!");
				break;

			case 10:
				GD.Print("Jail / Just Visiting");
				break;

			case 20:
				GD.Print("Free Parking!");
				break;

			case 30:
				GD.Print("Go To Jail!");
				break;

			default:
				GD.Print($"Landed on property/tile {tile}");
				break;
		}
	}
}
