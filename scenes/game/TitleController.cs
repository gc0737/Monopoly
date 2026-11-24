using Godot;

public partial class TitleController : Node2D
{
	public override void _Ready()
	{
		GD.Print("TitleController is running!");

		// Find buttons anywhere in the title scene.
		BaseButton startButton = FindMenuButton("start");
		BaseButton hostButton = FindMenuButton("host");
		BaseButton joinButton = FindMenuButton("join");

		if (startButton == null ||
			hostButton == null ||
			joinButton == null)
		{
			GD.PushError(
                "One or more menu buttons could not be found."
			);
			return;
		}

		// Connect button signals.
		startButton.Pressed += OnStartPressed;
		hostButton.Pressed += OnHostPressed;
		joinButton.Pressed += OnJoinPressed;

		GD.Print("All three menu buttons connected!");
	}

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

	private void OnStartPressed()
	{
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

	private void OnHostPressed()
	{
		GD.Print("HOST BUTTON PRESSED!");
		GD.Print("Host functionality is not configured yet.");
	}

	private void OnJoinPressed()
	{
		GD.Print("JOIN BUTTON PRESSED!");
		GD.Print("Join functionality is not configured yet.");
	}
}
