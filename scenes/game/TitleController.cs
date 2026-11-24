using Godot;

public partial class TitleController : Node2D
{
    public override void _Ready()
    {
        BaseButton startButton =
            GetNodeOrNull<BaseButton>("Multiplayer/start");

        if (startButton == null)
        {
            GD.PushError("Could not find the Start button!");
            return;
        }

        startButton.Pressed += OnStartPressed;

        GD.Print("Start button connected successfully!");
    }

    private void OnStartPressed()
    {
        GD.Print("Starting Monopoly!");

        Error error = GetTree().ChangeSceneToFile(
            "res://scenes/game/game.tscn"
        );

        if (error != Error.Ok)
        {
            GD.PushError(
                $"Could not load game scene: {error}"
            );
        }
    }
}