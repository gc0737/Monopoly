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
    public ActionTile(string name, TileType type) : base(name, type) { }
}

public class PropertyTile : Tile
{
    public int Price { get; set; }
    public int Rent { get; set; }
    public ColorGroup Color { get; set; }
    public Player Owner { get; set; } = null;
    public bool IsMortgaged { get; set; } = false;

    public PropertyTile(string name, int price, int rent, ColorGroup color) 
        : base(name, TileType.Property)
    {
        Price = price;
        Rent = rent;
        Color = color;
    }
}