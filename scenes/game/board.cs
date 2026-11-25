using System;
using System.Collections.Generic;
using System.Linq;
//represents the 40 tile board in clockwise order starting at GO (index 0)
//matches BoardControllers corner lerp segments: 0-10 (GO->TopLeft), 10-20 (TopLeft->TopRight), 20-30 (TopRight->BottomRight) and 30-39 (BottomRight->GO)
public class Board 
{
    //ordered list of all 40 board tiles (0=GO through 39=boardwalk)
    private List<Tile> _squares = new List<Tile>();

    //constructs the board and populates all 40 spaces
    public Board() 
    {
        InitializeBoard();
    }

    //populates all 40 monopoly spaces; keep this 0...39 order aligned with BoardControllers four corner markers
    //PropertyTile signature: (name, price, houseCost, [base, 1H, 2H, 3H, 4H, hotel], colorgroup, optional tiletype)
    private void InitializeBoard() 
    {
        //side 1 - index 0 GO -> index 10 TopLeft
        //index 0: collect $200 when passing or landing on GO (handled in GameManager.ExecuteMovement)
        _squares.Add(new ActionTile("Go", TileType.Go));
        //index 1: brown set ($50 per house/hotel- base rent doubles if owner holds brown color group monopoly)
        _squares.Add(new PropertyTile("Mediterranean Avenue", 60, 50, new[] {2, 10, 30, 90, 160, 250}, ColorGroup.Brown));
        //index 2: draws from community chest deck when landed on 
        _squares.Add(new ActionTile("Community Chest", TileType.CommunityChest));
        //index 3: second brown property (complete brown set for house/hotel building)
        _squares.Add(new PropertyTile("Baltic Avenue", 60, 50, new[] {4, 20, 60, 180, 320, 450}, ColorGroup.Brown));
        //index 4: flat $200 payment to the bank
        _squares.Add(new ActionTile("Income Tax", TileType.Tax, 200));
        //index 5: railroad 1 (rent scales by count owned: 25/50/100/200; houseCost=0)
        _squares.Add(new PropertyTile("Reading Railroad", 200, 0, new[] {25, 50, 100, 200}, ColorGroup.Railroad, TileType.Railroad));
        //index 6: light blue set ($50 per house/hotel)
        _squares.Add(new PropertyTile("Oriental Avenue", 100, 50, new[] {6, 30, 90, 270, 400, 550}, ColorGroup.LightBlue));
        //index 7: draws from chance deck when landed on
        _squares.Add(new ActionTile("Chance", TileType.Chance));
        //index 8: light blue set
        _squares.Add(new PropertyTile("Vermont Avenue", 100, 50, new[] {6, 30, 90, 270, 400, 550}, ColorGroup.LightBlue));
        //index 9: light blue set
        _squares.Add(new PropertyTile("Connecticut Avenue", 120, 50, new[] {8, 40, 100, 300, 450, 600}, ColorGroup.LightBlue));
        //index 10: jail/just visiting corner (jailed participants are placed here with IsInJail = true)
        _squares.Add(new ActionTile("Jail / Just Visiting", TileType.Jail));

        //side 2 index 11 TopLeft - index 20 TopRight
        //index 11: pink set ($100 per house/hotel)
        _squares.Add(new PropertyTile("St. Charles Place", 140, 100, new[] {10, 50, 150, 450, 625, 750}, ColorGroup.Pink));
        //index 12: utility number 1 (rent uses dice total * 4 for 1 utility or *10 for both; referenced by NearestUtility card)
        _squares.Add(new PropertyTile("Electric Company", 150, 0, Array.Empty<int>(), ColorGroup.Utility, TileType.Utility));
        //index 13: pink set ($100 per house/hotel)
        _squares.Add(new PropertyTile("States Avenue", 140, 100, new[] {10, 50, 150, 450, 625, 750}, ColorGroup.Pink));
        //index 14: pink set ($100 per house/hotel)
        _squares.Add(new PropertyTile("Virginia Avenue", 160, 100, new[] {12, 60, 180, 500, 700, 900}, ColorGroup.Pink));
        //index 15: railroad #2
        _squares.Add(new PropertyTile("Pennsylvania Railroad", 200, 0, new[] {25, 50, 100, 200},  ColorGroup.Railroad, TileType.Railroad));
        //index 16: orange set ($100 per house or hotel)
        _squares.Add(new PropertyTile("St. James Place", 180, 100, new[] {14, 70, 200, 550, 750, 950}, ColorGroup.Orange));
        //index 17: draw from community chest
        _squares.Add(new ActionTile("Community Chest", TileType.CommunityChest));
        //index 18: orange set ($100 per house or hotel)
        _squares.Add(new PropertyTile("Tennessee Avenue", 180, 100, new[] {14, 70, 200, 550, 750, 950}, ColorGroup.Orange));
        //index 19: orange set ($100 per house or hotel)
        _squares.Add(new PropertyTile("New York Avenue", 200, 100, new[] {16, 80, 220, 600, 800, 1000}, ColorGroup.Orange));
        //index 20: free parking corner (no automatic payout in standard rules)
        _squares.Add(new ActionTile("Free Parking", TileType.FreeParking));

        //side 3: index 21 TopRight - index 30 BottomRight
        //index 21: red set ($150 per house or hotel)
        _squares.Add(new PropertyTile("Kentucky Avenue", 220, 150, new[] {18, 90, 250, 700, 875, 1050}, ColorGroup.Red));
        //index 22: draws from chance deck
        _squares.Add(new ActionTile("Chance", TileType.Chance));
        //index 23: red set ($150 per house or hotel)
        _squares.Add(new PropertyTile("Indiana Avenue", 220, 150, new[] {18, 90, 250, 700, 875, 1050}, ColorGroup.Red));
        //index 24: red set ($150 per house or hotel; also the target of chance 'advance to illonois ave' card)
        _squares.Add(new PropertyTile("Illinois Avenue", 240, 150, new[] {20, 100, 300, 750, 925, 1100}, ColorGroup.Red));
        //index 25: railroad #3
        _squares.Add(new PropertyTile("B. & O. Railroad", 200, 0, new[] {25, 50, 100, 200}, ColorGroup.Railroad, TileType.Railroad));
        //index 26: yellow set ($150 per house or hotel)
        _squares.Add(new PropertyTile("Atlantic Avenue", 260, 150, new[] {22, 110, 330, 800, 975, 1150}, ColorGroup.Yellow));
        //index 27: yellow set ($150 per house or hotel)
        _squares.Add(new PropertyTile("Ventnor Avenue", 260, 150, new[] {22, 110, 330, 800, 975, 1150}, ColorGroup.Yellow));
        //index 28: utility #2 (referenced by NearestUtility card)
        _squares.Add(new PropertyTile("Water Works", 150, 0, Array.Empty<int>(), ColorGroup.Utility, TileType.Utility));
        //index 29: yellow set ($150 per house or hotel)
        _squares.Add(new PropertyTile("Marvin Gardens", 280, 150, new[] {24, 120, 360, 850, 1025, 1200}, ColorGroup.Yellow));
        //index 30: go to jail corner (sends player directly to index 10 without awarding GO money)
        _squares.Add(new ActionTile("Go To Jail", TileType.GoToJail));

        //side 4: index 31 BottomRight - index 39 GO 
        //index 31: green set ($200 per house or hotel)
        _squares.Add(new PropertyTile("Pacific Avenue", 300, 200, new[] {26, 130, 390, 900, 1100, 1275}, ColorGroup.Green));
        //index 32: green set ($200 per house or hotel)
        _squares.Add(new PropertyTile("North Carolina Avenue", 300, 200, new[] {26, 130, 390, 900, 1100, 1275}, ColorGroup.Green));
        //index 33: draws from community chest deck
        _squares.Add(new ActionTile("Community Chest", TileType.CommunityChest));
        //index 34: green set ($200 per house or hotel)
        _squares.Add(new PropertyTile("Pennsylvania Avenue", 320, 200, new[] {28, 150, 450, 1000, 1200, 1400}, ColorGroup.Green));
        //index 35: railroad #4
        _squares.Add(new PropertyTile("Short Line", 200, 0, new[] {25, 50, 100, 200}, ColorGroup.Railroad, TileType.Railroad));
        //index 36: draws from chance deck
        _squares.Add(new ActionTile("Chance", TileType.Chance));
        //index 37: dark blue set ($200 per house or hotel)
        _squares.Add(new PropertyTile("Park Place", 350, 200, new[] {35, 175, 500, 1100, 1300, 1500}, ColorGroup.DarkBlue));
        //index 38: flat $100 tax payment to the bank
        _squares.Add(new ActionTile("Luxury Tax", TileType.Tax, 100));
        //index 39: dark blue set ($200 per house or hotel)
        _squares.Add(new PropertyTile("Boardwalk", 400, 200, new[] {50, 200, 600, 1400, 1700, 2000}, ColorGroup.DarkBlue));
    }

    //safely returns the tile at 'position' using positive modulo wrapping (handles negative offsets)
    public Tile GetSquareAt(int position) 
    {
        int wrapped = ((position % _squares.Count) + _squares.Count) % _squares.Count;
        return _squares[wrapped];
    }

    //returns all property tiles belonging to color group (used for monopolies, house building, & mortgages)
    public List<PropertyTile> GetPropertiesByColor(ColorGroup colorGroup)
    {
        return _squares
            .OfType<PropertyTile>()
            .Where(p => p.Color == colorGroup)
            .ToList();
    }
}