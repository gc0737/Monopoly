/*using Godot;
using System;

//2 die roller used by BoardController (for dice animation/display) and GameManager (for rules/rent)
public partial class Dice : Node2D
{
	//random number generator used to produce values 1-6
	private readonly Random _random = new Random();

	//most recent value rolled on the first die
	public int Die1 { get; private set; }
	//most recent value rolled on the second die
	public int Die2 { get; private set; }

	//true when both dice show the same face value (1-6) on the latest roll
	//used by GameManager for bonus rolls, 3-doubles jail penalties, & escaping jail
	public bool IsDoubles => Die1 == Die2;
	//combined roll sum (2-12) matches 'total = die1 + die2' in BoardController.RollAndMove()
	public int Total => Die1 + Die2;

	//rolls 2 six sided dice and return (die1, die2) for BoardController.AnimateDice & GameManager
	public (int die1, int die2) Roll()
	{
		//_random.Next(minValue, maxValue) has an exclusive upper bound, so (1,7) yields 1...6
		Die1 = _random.Next(1, 7);
		Die2 = _random.Next(1, 7);

		return (Die1, Die2);
	}
}
*/
