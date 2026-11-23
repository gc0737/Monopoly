using System;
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
        _squares.Add(new PropertyTile("Mediterranean Avenue", 60, 50, new[] {2, 10, 30, 90, 160, 250}, ColorGroup.Brown));
        _squares.Add(new ActionTile("Community Chest", TileType.CommunityChest));
        _squares.Add(new PropertyTile("Baltic Avenue", 60, 50, new[] {4, 20, 60, 180, 320, 450}, ColorGroup.Brown));
        _squares.Add(new ActionTile("Income Tax", TileType.Tax, 200));
        _squares.Add(new PropertyTile("Reading Railroad", 200, 0, new[] {25, 50, 100, 200}, ColorGroup.Railroad, TileType.Railroad));
        _squares.Add(new PropertyTile("Oriental Avenue", 100, 50, new[] {6, 30, 90, 270, 400, 550}, ColorGroup.LightBlue));
        _squares.Add(new ActionTile("Chance", TileType.Chance));
        _squares.Add(new PropertyTile("Vermont Avenue", 100, 50, new[] {6, 30, 90, 270, 400, 550}, ColorGroup.LightBlue));
        _squares.Add(new PropertyTile("Connecticut Avenue", 120, 50, new[] {8, 40, 100, 300, 450, 600}, ColorGroup.LightBlue));
        _squares.Add(new ActionTile("Jail / Just Visiting", TileType.Jail));

        _squares.Add(new PropertyTile("St. Charles Place", 140, 100, new[] {10, 50, 150, 450, 625, 750}, ColorGroup.Pink));
        _squares.Add(new PropertyTile("Electric Company", 150, 0, Array.Empty<int>(), ColorGroup.Utility, TileType.Utility));
        _squares.Add(new PropertyTile("States Avenue", 140, 100, new[] {10, 50, 150, 450, 625, 750}, ColorGroup.Pink));
        _squares.Add(new PropertyTile("Virginia Avenue", 160, 100, new[] {12, 60, 180, 500, 700, 900}, ColorGroup.Pink));
        _squares.Add(new PropertyTile("Pennsylvania Railroad", 200, 0, new[] {25, 50, 100, 200},  ColorGroup.Railroad, TileType.Railroad));
        _squares.Add(new PropertyTile("St. James Place", 180, 100, new[] {14, 70, 200, 550, 750, 950}, ColorGroup.Orange));
        _squares.Add(new ActionTile("Community Chest", TileType.CommunityChest));
        _squares.Add(new PropertyTile("Tennessee Avenue", 180, 100, new[] {14, 70, 200, 550, 750, 950}, ColorGroup.Orange));
        _squares.Add(new PropertyTile("New York Avenue", 200, 100, new[] {16, 80, 220, 600, 800, 1000}, ColorGroup.Orange));
        _squares.Add(new ActionTile("Free Parking", TileType.FreeParking));

        _squares.Add(new PropertyTile("Kentucky Avenue", 220, 150, new[] {18, 90, 250, 700, 875, 1050}, ColorGroup.Red));
        _squares.Add(new ActionTile("Chance", TileType.Chance));
        _squares.Add(new PropertyTile("Indiana Avenue", 220, 150, new[] {18, 90, 250, 700, 875, 1050}, ColorGroup.Red));
        _squares.Add(new PropertyTile("Illinois Avenue", 240, 150, new[] {20, 100, 300, 750, 925, 1100}, ColorGroup.Red));
        _squares.Add(new PropertyTile("B. & O. Railroad", 200, 0, new[] {25, 50, 100, 200}, ColorGroup.Railroad, TileType.Railroad));
        _squares.Add(new PropertyTile("Atlantic Avenue", 260, 150, new[] {22, 110, 330, 800, 975, 1150}, ColorGroup.Yellow));
        _squares.Add(new PropertyTile("Ventnor Avenue", 260, 150, new[] {22, 110, 330, 800, 975, 1150}, ColorGroup.Yellow));
        _squares.Add(new PropertyTile("Water Works", 150, 0, Array.Empty<int>(), ColorGroup.Utility, TileType.Utility));
        _squares.Add(new PropertyTile("Marvin Gardens", 280, 150, new[] {24, 120, 360, 850, 1025, 1200}, ColorGroup.Yellow));
        _squares.Add(new ActionTile("Go To Jail", TileType.GoToJail));

        _squares.Add(new PropertyTile("Pacific Avenue", 300, 200, new[] {26, 130, 390, 900, 1100, 1275}, ColorGroup.Green));
        _squares.Add(new PropertyTile("North Carolina Avenue", 300, 200, new[] {26, 130, 390, 900, 1100, 1275}, ColorGroup.Green));
        _squares.Add(new ActionTile("Community Chest", TileType.CommunityChest));
        _squares.Add(new PropertyTile("Pennsylvania Avenue", 320, 200, new[] {28, 150, 450, 1000, 1200, 1400}, ColorGroup.Green));
        _squares.Add(new PropertyTile("Short Line", 200, 0, new[] {25, 50, 100, 200}, ColorGroup.Railroad, TileType.Railroad));
        _squares.Add(new ActionTile("Chance", TileType.Chance));
        _squares.Add(new PropertyTile("Park Place", 350, 200, new[] {35, 175, 500, 1100, 1300, 1500}, ColorGroup.DarkBlue));
        _squares.Add(new ActionTile("Luxury Tax", TileType.Tax, 100));
        _squares.Add(new PropertyTile("Boardwalk", 400, 200, new[] {50, 200, 600, 1400, 1700, 2000}, ColorGroup.DarkBlue));
    }

    public Tile GetSquareAt(int position) 
    {
        int wrapped = ((position % _squares.Count) + _squares.Count) % _squares.Count;
        return _squares[wrapped];
    }

    public List<PropertyTile> GetPropertiesByColor(ColorGroup colorGroup)
    {
        return _squares
            .OfType<PropertyTile>()
            .Where(p => p.Color == colorGroup)
            .ToList();
    }
}