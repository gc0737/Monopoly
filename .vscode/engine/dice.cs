using System;

public class Dice
{
    private readonly Random _random = new Random();
    
    public int Die1 { get; private set; }
    public int Die2 { get; private set; }
    public bool IsDoubles => Die1 == Die2;
    public int Total => Die1 + Die2;

    public (int die1, int die2) Roll()
    {
        Die1 = _random.Next(1, 7);
        Die2 = _random.Next(1, 7);
        return (Die1, Die2);
    }
}