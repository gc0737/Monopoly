using Godot;
using System.Threading.Tasks;

public partial class DiceRollAnimator : Node
{
    [Export]
    public Node2D DiceOne { get; set; }

    [Export]
    public Node2D DiceTwo { get; set; }

    [Export]
    public float RollDuration { get; set; } = 1.0f;

    private bool _isRolling = false;

    public async Task PlayRollAnimation()
    {
        if (_isRolling)
            return;

        if (DiceOne == null || DiceTwo == null)
        {
            GD.PrintErr("Dice nodes are not assigned!");
            return;
        }

        _isRolling = true;

        // Save original positions
        Vector2 startPosition1 = DiceOne.Position;
        Vector2 startPosition2 = DiceTwo.Position;

        // Save original rotations
        float startRotation1 = DiceOne.RotationDegrees;
        float startRotation2 = DiceTwo.RotationDegrees;

        // Create animation
        Tween tween = CreateTween();

        tween.TweenMethod(
            Callable.From<float>((progress) =>
            {
                // Spin dice in opposite directions
                DiceOne.RotationDegrees =
                    startRotation1 + (720f * progress);

                DiceTwo.RotationDegrees =
                    startRotation2 - (720f * progress);

                // Make dice bounce
                float bounce1 = Mathf.Abs(
                    Mathf.Sin(progress * Mathf.Pi * 4f)
                ) * 35f * (1f - progress);

                float bounce2 = Mathf.Abs(
                    Mathf.Sin(progress * Mathf.Pi * 4f)
                ) * 45f * (1f - progress);

                DiceOne.Position = startPosition1 +
                    new Vector2(0, -bounce1);

                DiceTwo.Position = startPosition2 +
                    new Vector2(0, -bounce2);
            }),
            0.0f,
            1.0f,
            RollDuration
        );

        // Wait until animation finishes
        await ToSignal(
            tween,
            Tween.SignalName.Finished
        );

        // Reset positions
        DiceOne.Position = startPosition1;
        DiceTwo.Position = startPosition2;

        // Reset rotations
        DiceOne.RotationDegrees = startRotation1;
        DiceTwo.RotationDegrees = startRotation2;

        _isRolling = false;
    }
}