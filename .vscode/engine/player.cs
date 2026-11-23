using System.Collections.Generic;

//represents a single participant (human or AI) in a monopoly game
//GODOT UI: use Id, Name, Money, IsInJail, and Properties to populate each players HUD panel
public class Player
{
    //unique identifier used to match players with spawned tokens in BoardController (for example, p1, bot1)
    public string Id { get; set; }
    //display name shown in the game log, turn indicator, and player HUD panels
    public string Name { get; set; }
    //true if controlled automatically by GameController's bot logic; false for human players
    public bool IsBot { get; set; }
    //current cash balance in dollars; players start with $1,500 and go bankrupt if Money drops below $0
    public int Money { get; set; } = 1500;
    //current board tile index (0-39), starting on GO at index 0
    public int Position { get; set; } = 0;
    //true while the player is serving a jail sentence (must resolve via JailChoice before rolling normally)
    public bool IsInJail { get; set; } = false;
    //number of failed doubles roll attempts remaining before a forced $50 fine (starts at 3 when jailed)
    public int JailTurnsRemaining { get; set; } = 0;
    //count of held 'get out of jail free' cards that can be spent instead of paying the $50 bill
    public int GetOutOfJailCards { get; set; } = 0;
    //collection of properties currently owned by this player (used for rent, monopolies, repairs and bankruptcy)
    public List<PropertyTile> Properties { get; } = new List<PropertyTile>();

    //initializes a new player with a starting balance of $1,500 at board index 0 (GO)
    public Player(string id, string name, bool isBot = false)
    {
        Id = id;
        Name = name;
        IsBot = isBot;
    }

    //adds or subtracts amount from the players cash balance
    //prefer GameManager.ChargePlayer for rent, taxes, bail and fines so bankruptcy checks run automatically
    public void AdjustMoney(int amount) => Money += amount;

    //advances the player clockwise by spaces around totalBoardSize (40) and returns true if GO was passed or landed on
    public bool Move(int spaces, int totalBoardSize = 40)
    {
        int totalSteps = Position + spaces;
        //crossing or landing on index 40 (wrapped to 0) means the player passed or landed on GO
        bool passedGo = totalSteps >= totalBoardSize;
        Position = totalSteps % totalBoardSize;
        return passedGo;
    }

    //moves the player directly to jailIndex (default 10) and sets up a 3 turn jail state
    public void SendToJail(int jailIndex = 10)
    {
        Position = jailIndex;
        IsInJail = true;
        JailTurnsRemaining = 3;
    }

    //clears jail flags and remaining jail turns once the player pays bail, uses a card or rolls doubles
    public void ReleaseFromJail()
    {
        IsInJail = false;
        JailTurnsRemaining = 0;
    }
}