using System;

//identifies gameplay category of each of the 40 spaces on the board
public enum TileType 
{ 
    Go, //index 0 - awards $200 when passed or landed on during normal movement
    Property, //street properties (22 tiles across 8 color groups)
    Railroad, //4 railroad tiles (indices 5, 15, 25, 35) with count-based rent tiers
    Utility, //2 utility tiles (electric company at tile 12 and water works at 28)
    Tax,  // tax tiles (income tax @ 4 for $200, luxury tax at 38 for $100)
    Jail, //index 10 - jail/just visiting 
    FreeParking, //index 20 - free parking corner
    GoToJail, //inedx 30 - sends player directly to jail 
    Chance, //draws from chance deck 
    CommunityChest //draws from community chest deck
}

//groups purchasable tiles into color groups (for monopolies/building) or special non-house sets
//NOTE: use this enum to color code property badges/panels or match asset subfolders
public enum ColorGroup 
{ 
    Brown, 
    LightBlue, 
    Pink, 
    Orange, 
    Red, 
    Yellow, 
    Green, 
    DarkBlue,
    Railroad, //no houses or hotels; rent depends on number of railroads owned
    Utility //no houses or hotels; rent depends on dice roll and number of utilities owned
}

//base class for every space on the board (non-purchasable ActionTiles and purchasable PropertyTiles)
public abstract class Tile
{
    //display the name of the tile shown in logs, modals, and property inspection UI 
    public string Name { get; set; }
    //gameplay role of this tile on the board
    public TileType Type { get; set; }
    //protected base constructor used by ActionTile and PropertyTile subclasses
    protected Tile(string name, TileType type)
    {
        Name = name;
        Type = type;
    }
}

//represents non property spaces like GO, jail, free parking, go to jail, tax, chance and community chest
public class ActionTile : Tile
{
    //fixed dollar amount for tax tiles (for example, 200 for income tax, 100 for luxury tax ) and 0 for other action tiles
    public int TaxAmount { get; set; }

    //constructs an action tile with an optional tax amount
    public ActionTile(string name, TileType type, int taxAmount = 0) : base(name, type)
    {
        TaxAmount = taxAmount;
    }
}

//represents any purchasable tile-- streets, railroads, utilities
//NOTE: read Price, RentTiers, HouseCost, Houses, Owner, and IsMortgaged to populate buy/manage UI
public class PropertyTile : Tile
{
    //purchase amount from bank (and baseline value used when calculating auctions & mortgages)
    public int Price { get; set; }
    //rent table - for streets, [base, 1h, 2h, 3h, 4h, hotel]; for railroads, [1rr, 2rr, 3rr, 4rr]
    public int[] RentTiers { get; set; }
    //cost to build a house or upgrade to a hotel (o for railroads and utilities)
    public int HouseCost { get; set; }
    //current number of houses built (0-4) or 5 for a hotel
    //BoardController.RefreshBuildings reads this value to render house/hotel markers on the board
    public int Houses { get; set; } = 0;
    //color group or  railroad/utility set this property belongs to 
    public ColorGroup Color { get; set; }
    //player who currently owns this property or null if unowned (available to buy or auction)
    public Player Owner { get; set; } = null;
    //true when mortgaged - collects no rent, blocks house building on the group & pays half the purchase price
    public bool IsMortgaged { get; set; } = false;

    //cash received when mortgaging this property (half price)
    public int MortgageValue => Price / 2;
    //cash required to lift the mortgage (MortgageValue plus 10% interest -- rounded up)
    public int UnmortgageCost => (int)Math.Ceiling(MortgageValue * 1.1);

    //constructs a PropertyTile; defaults 'type' to TileType.Property unless railroad or utility is passed
    public PropertyTile(string name, int price, int houseCost, int[] rentTiers, ColorGroup color, TileType type = TileType.Property) 
        : base(name, type)
    {
        Price = price;
        HouseCost = houseCost;
        RentTiers = rentTiers;
        Color = color;
    }
}