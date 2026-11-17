using Godot;

public partial class BoardController : Node2D
{
	[Export] public Marker2D GO { get; set; }
	[Export] public Marker2D TopLeft { get; set; }
	[Export] public Marker2D TopRight { get; set; }
	[Export] public Marker2D BottomRight { get; set; }

	[Export]
	public Godot.Collections.Array<Node2D> Tokens { get; set; } = new();

	[Export] public float MoveSpeed = 0.25f;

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

		// Place all players at GO.
		for (int i = 0; i < Tokens.Count; i++)
		{
			Tokens[i].GlobalPosition =
				GO.GlobalPosition + GetTokenOffset(i);
		}
	}

	private bool IsConfigured()
	{
		if (GO == null || TopLeft == null ||
			TopRight == null || BottomRight == null ||
			Tokens.Count == 0)
			return false;

		foreach (Node2D token in Tokens)
		{
			if (token == null)
				return false;
		}

		return true;
	}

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

		const float cornerGap = 1.5f;

		float fraction = step == 0
			? 0f
			: (cornerGap + step - 1) /
			  (8f + 2f * cornerGap);

		return start.GlobalPosition.Lerp(
			end.GlobalPosition, fraction);
	}

	public override void _UnhandledInput(InputEvent e)
	{
		if (e is InputEventKey key &&
			key.Pressed && !key.Echo &&
			key.Keycode == Key.R)
		{
			RollDice();
		}
	}

	private async void RollDice()
	{
		if (isMoving || playerPositions == null)
			return;

		isMoving = true;

		int roll = GD.RandRange(1, 6) +
				   GD.RandRange(1, 6);

		GD.Print($"Player {currentPlayer + 1} rolled {roll}");

		Node2D token = Tokens[currentPlayer];

		for (int i = 0; i < roll; i++)
		{
			playerPositions[currentPlayer] =
				(playerPositions[currentPlayer] + 1) % 40;

			int space = playerPositions[currentPlayer];

			Vector2 destination =
				GetSpacePosition(space) +
				GetTokenOffset(currentPlayer);

			Tween tween = CreateTween();

			tween.TweenProperty(
				token,
				"global_position",
				destination,
				MoveSpeed
			);

			await ToSignal(
				tween, Tween.SignalName.Finished);
		}

		int landedSpace = playerPositions[currentPlayer];

		GD.Print(
			$"Player {currentPlayer + 1} landed on space {landedSpace}");

		// Move to the next player's turn.
		currentPlayer = (currentPlayer + 1) % Tokens.Count;

		isMoving = false;
	}
}
