//identifies which card deck a Card belongs to (chance or community chest)
//correlates with ActionTile.Type -- chance / community chest when BoardController.HandleLanding triggers card logic
public enum DeckType 
{
    Chance, //drawn when landing on a chance tile
    CommunityChest //drawn when landing on a community chest tile
}

//defines every gameplay action a drawn card can trigger inside GameManager.DrawAndExecuteCard
public enum CardEffectType
{
    CollectMoney, //player receieves value dollars from the bank
    PayMoney, //player pays value dollars to the bank via ChargePlayer
    MoveToIndex,// player moves clockwise to board index Value (awards $200 if they pass GO)
    MoveRelative, //player shift by 'value' spaces 
    NearestRailroad, //advances to the next railroad & pay 2x rent if tile is owned by another player
    NearestUtility, //advances to next utility, rolls dice and pays 10x roll if owned by another player
    GoToJail, // sends player directly to jail without collecting GO money
    GetOutOfJailFree, //adds 1 jail-free card to Player.GetOutOfJailCards until spent or lost to bankruptcy
    PropertyRepairs, //charges 'value' per house and 'secondaryValue' per hotels across owned properties
    PayEachPlayer, //pays 'value' dollars to every other active player
    CollectFromEachPlayer // collects 'value' dollars from every other active player
}

//data model representing a single chance or community chest card
//NOTE: subscribe to GameManager.OnCardDraw to show 'description' & matching card art in popup
public class Card
{
    //human readable card text shown in the game log and UI card modal
    public string Description { get; }
    //indicate whether this card came from the chance or community chest deck
    public DeckType Deck { get; }
    //gameplay behavior executed by GameManager when drawn
    public CardEffectType Effect { get; }
    //primary numeric parameter: dollar amount, target tile index (0-39) space offset, or house repair cost
    public int Value { get; }
    //secondary numeric parameter: used as the hotel repair cost when Effect is PropertyRepairs
    public int SecondaryValue { get; }

    //constructs a Card instance with optional numeric parameters defaulting to 0
    public Card(string description, DeckType deck, CardEffectType effect, int value = 0, int secondaryValue = 0)
    {
        Description = description;
        Deck = deck;
        Effect = effect;
        Value = value;
        SecondaryValue = secondaryValue;
    }
}