using System;

public enum TileType 
{ 
    Go, 
    Property, 
    Railroad, 
    Utility, 
    Tax, 
    Jail, 
    FreeParking, 
    GoToJail, 
    Chance, 
    CommunityChest 
}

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
    Railroad,
    Utility
}

public abstract class Tile
{
    public string Name { get; set; }
    public TileType Type { get; set; }

    protected Tile(string name, TileType type)
    {
        Name = name;
        Type = type;
    }
}

public class ActionTile : Tile
{
    public int TaxAmount { get; set; }

    public ActionTile(string name, TileType type, int taxAmount = 0) : base(name, type)
    {
        TaxAmount = taxAmount;
    }
}

public class PropertyTile : Tile
{
    public int Price { get; set; }
    public int[] RentTiers { get; set; }
    public int HouseCost { get; set; }
    public int Houses { get; set; } = 0;
    public ColorGroup Color { get; set; }
    public Player Owner { get; set; } = null;
    public bool IsMortgaged { get; set; } = false;

    public int MortgageValue => Price / 2;
    public int UnmortgageCost => (int)Math.Ceiling(MortgageValue * 1.1);

    public PropertyTile(string name, int price, int houseCost, int[] rentTiers, ColorGroup color, TileType type = TileType.Property) 
        : base(name, type)
    {
        Price = price;
        HouseCost = houseCost;
        RentTiers = rentTiers;
        Color = color;
    }
}