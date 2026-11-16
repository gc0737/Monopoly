public class Player
{
    public string Id { get; set; }
    public string Name { get; set; }
    public int Money { get; set; } = 1500;
    public int Position { get; set; } = 0; // Starts at GO (Index 0)
    public bool IsInJail { get; set; } = false;
    public int JailTurnsRemaining { get; set; } = 0;

    public Player(string id, string name)
    {
        Id = id;
        Name = name;
    }

    public void AdjustMoney(int amount)
    {
        Money += amount;
    }

    public void Move(int spaces, int totalBoardSize = 40)
    {
        Position = (Position + spaces) % totalBoardSize;
    }
} 
