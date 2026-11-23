using Godot;
using System;

//handles 2 six sided dice rolls for movement, doubles streaks, jail escape attempts and utility rent
//inherits from Node2D so it can optionally live in a Godot sceneor be instantiated directly from GameManager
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
	//combined sum of both dice-- used for board movement and utility rent multipliers
	public int Total => Die1 + Die2;

	//rolls 2 six sided dice (1-6 inclusive), updates die1/die2 & returns both values
	//GODOT UI: after GameManager rolls, read Dice.Die1 and Dice.Die2 to animate or display each die face
	public (int die1, int die2) Roll()
	{
		//_random.Next(minValue, maxValue) has an exclusive upper bound, so (1,7) yields 1...6
		Die1 = _random.Next(1, 7);
		Die2 = _random.Next(1, 7);

		return (Die1, Die2);
	}
}
