using System.Collections.Generic;

public class Player
{
    public string Id { get; set; }
    public string Name { get; set; }
    public bool IsBot { get; set; }
    public int Money { get; set; } = 1500;
    public int Position { get; set; } = 0;
    public bool IsInJail { get; set; } = false;
    public int JailTurnsRemaining { get; set; } = 0;
    public int GetOutOfJailCards { get; set; } = 0;
    public List<PropertyTile> Properties { get; } = new List<PropertyTile>();

    public Player(string id, string name, bool isBot = false)
    {
        Id = id;
        Name = name;
        IsBot = isBot;
    }

    public void AdjustMoney(int amount) => Money += amount;

    public bool Move(int spaces, int totalBoardSize = 40)
    {
        int totalSteps = Position + spaces;
        bool passedGo = totalSteps >= totalBoardSize;
        Position = totalSteps % totalBoardSize;
        return passedGo;
    }

    public void SendToJail(int jailIndex = 10)
    {
        Position = jailIndex;
        IsInJail = true;
        JailTurnsRemaining = 3;
    }

    public void ReleaseFromJail()
    {
        IsInJail = false;
        JailTurnsRemaining = 0;
    }
}