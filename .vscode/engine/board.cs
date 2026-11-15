using System.Collections.Generic;
using System.Linq;
public class Board 
{
    private List<Tile> _squares = new List<Tile>();

    public Board() 
    {
        InitializeBoard();
    }

    private void InitializeBoard() 
    {
        _squares.Add(new ActionTile("Go", TileType.Go));
        _squares.Add(new PropertyTile("Mediterranean Avenue", 60, 2, ColorGroup.Brown));
        _squares.Add(new ActionTile("Community Chest", TileType.CommunityChest));
        _squares.Add(new PropertyTile("Baltic Avenue", 60, 4, ColorGroup.Brown));
        _squares.Add(new ActionTile("Income Tax", TileType.Tax));
        _squares.Add(new PropertyTile("Reading Railroad", 200, 25, ColorGroup.Railroad));
        _squares.Add(new PropertyTile("Oriental Avenue", 100, 6, ColorGroup.LightBlue));
        _squares.Add(new ActionTile("Chance", TileType.Chance));
        _squares.Add(new PropertyTile("Vermont Avenue", 100, 6, ColorGroup.LightBlue));
        _squares.Add(new PropertyTile("Connecticut Avenue", 120, 8, ColorGroup.LightBlue));

        _squares.Add(new ActionTile("Jail / Just Visiting", TileType.Jail));
        _squares.Add(new PropertyTile("St. Charles Place", 140, 10, ColorGroup.Pink));
        _squares.Add(new PropertyTile("Electric Company", 150, 15, ColorGroup.Utility));
        _squares.Add(new PropertyTile("States Avenue", 140, 10, ColorGroup.Pink));
        _squares.Add(new PropertyTile("Virginia Avenue", 160, 12, ColorGroup.Pink));
        _squares.Add(new PropertyTile("Pennsylvania Railroad", 200, 25, ColorGroup.Railroad));
        _squares.Add(new PropertyTile("St. James Place", 180, 14, ColorGroup.Orange));
        _squares.Add(new ActionTile("Community Chest", TileType.CommunityChest));
        _squares.Add(new PropertyTile("Tennessee Avenue", 180, 14, ColorGroup.Orange));
        _squares.Add(new PropertyTile("New York Avenue", 200, 16, ColorGroup.Orange));

        _squares.Add(new ActionTile("Free Parking", TileType.FreeParking));
        _squares.Add(new PropertyTile("Kentucky Avenue", 220, 18, ColorGroup.Red));
        _squares.Add(new ActionTile("Chance", TileType.Chance));
        _squares.Add(new PropertyTile("Indiana Avenue", 220, 18, ColorGroup.Red));
        _squares.Add(new PropertyTile("Illinois Avenue", 240, 20, ColorGroup.Red));
        _squares.Add(new PropertyTile("B. & O. Railroad", 200, 25, ColorGroup.Railroad));
        _squares.Add(new PropertyTile("Atlantic Avenue", 260, 22, ColorGroup.Yellow));
        _squares.Add(new PropertyTile("Ventnor Avenue", 260, 22, ColorGroup.Yellow));
        _squares.Add(new PropertyTile("Water Works", 150, 15, ColorGroup.Utility));
        _squares.Add(new PropertyTile("Marvin Gardens", 280, 24, ColorGroup.Yellow));

        _squares.Add(new ActionTile("Go To Jail", TileType.GoToJail));
        _squares.Add(new PropertyTile("Pacific Avenue", 300, 26, ColorGroup.Green));
        _squares.Add(new PropertyTile("North Carolina Avenue", 300, 26, ColorGroup.Green));
        _squares.Add(new ActionTile("Community Chest", TileType.CommunityChest));
        _squares.Add(new PropertyTile("Pennsylvania Avenue", 320, 28, ColorGroup.Green));
        _squares.Add(new PropertyTile("Short Line", 200, 25, ColorGroup.Railroad));
        _squares.Add(new ActionTile("Chance", TileType.Chance));
        _squares.Add(new PropertyTile("Park Place", 350, 35, ColorGroup.DarkBlue));
        _squares.Add(new ActionTile("Luxury Tax", TileType.Tax));
        _squares.Add(new PropertyTile("Boardwalk", 400, 50, ColorGroup.DarkBlue));
    }

    public Tile GetSquareAt(int position) 
    {
        return _squares[position % _squares.Count];
    }

    public List<PropertyTile> GetPropertiesByColor(ColorGroup colorGroup)
    {
        return _squares
            .OfType<PropertyTile>()
            .Where(p => p.Color == colorGroup)
            .ToList();
    }
}