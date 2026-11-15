using System;
using System.Collections.Generic;

public enum JailChoice
{
    PayBail,
    UseCard,
    RollForDoubles
}
public class GameManager
{
    public Board Board { get; private set; }
    public List<Player> Players { get; private set; }
    public Dice Dice { get; private set; }
    public int CurrentPlayerIndex { get; private set; } = 0;

    public event Action<Player, int, Tile> OnPlayerMoved;
    public event Action<Player, int> OnMoneyChanged;
    public event Action<Player, PropertyTile> OnUnownedPropertyLanded;
    public event Action<string> OnGameLog;
    public event Action<Player> OnPlayerSentToJail;
    private int _consecutiveDoublesCount = 0;
    private const int JailBoardIndex = 10;

    public GameManager(List<Player> players)
    {
        Board = new Board();
        Players = players;
        Dice = new Dice();
    }

    public void PlayTurn()
    {
        if (Players.Count == 0) return;

        Player currentPlayer = Players[CurrentPlayerIndex];
        
        if (currentPlayer.IsInJail)
        {
            OnGameLog?.Invoke($"{currentPlayer.Name} is currently in Jail and must resolve their jail status.");
            
            OnPlayerSentToJail?.Invoke(currentPlayer);
            return; 
        }
        var (d1, d2) = Dice.Roll();
        int rollTotal = Dice.Total;
        if (Dice.IsDoubles)
        {
            _consecutiveDoublesCount++;
            OnGameLog?.Invoke($"{currentPlayer.Name} rolled doubles ({d1}, {d2})! (Count: {_consecutiveDoublesCount})");

            if (_consecutiveDoublesCount >= 3)
            {
                OnGameLog?.Invoke($"{currentPlayer.Name} rolled doubles 3 times in a row and is sent to Jail!");
                currentPlayer.SendToJail(JailBoardIndex);
                _consecutiveDoublesCount = 0;
                CurrentPlayerIndex = (CurrentPlayerIndex + 1) % Players.Count;
                return;
            }
        }
        else
        {
            _consecutiveDoublesCount = 0;
        }

        int oldPosition = currentPlayer.Position;
        currentPlayer.Move(rollTotal, 40);
        Tile landedTile = Board.GetSquareAt(currentPlayer.Position);

        OnGameLog?.Invoke($"{currentPlayer.Name} moved from index {oldPosition} to {currentPlayer.Position} and landed on {landedTile.Name}.");
        
        OnPlayerMoved?.Invoke(currentPlayer, currentPlayer.Position, landedTile);

        HandleTileAction(currentPlayer, landedTile);

        CurrentPlayerIndex = (CurrentPlayerIndex + 1) % Players.Count;
    }

    private void HandleTileAction(Player player, Tile tile)
    {
        switch (tile)
        {
            case PropertyTile prop:
                if (prop.Owner == null)
                {
                    OnGameLog?.Invoke($"{prop.Name} is unowned and costs ${prop.Price}. Prompting player...");
                    OnUnownedPropertyLanded?.Invoke(player, prop);
                }
                else if (prop.Owner != player && !prop.IsMortgaged)
                {
                    int rent = prop.Rent;
                    player.AdjustMoney(-rent);
                    prop.Owner.AdjustMoney(rent);
                    OnGameLog?.Invoke($"{player.Name} paid ${rent} rent to {prop.Owner.Name}.");
                    
                    OnMoneyChanged?.Invoke(player, player.Money);
                    OnMoneyChanged?.Invoke(prop.Owner, prop.Owner.Money);
                }
                break;

            case ActionTile action:
                OnGameLog?.Invoke($"{player.Name} landed on action space: {action.Name}");
                break;
        }
    }

    public bool AttemptBuyProperty(Player player, PropertyTile property)
    {
        if (property.Owner != null)
        {
            OnGameLog?.Invoke($"{property.Name} is already owned by {property.Owner.Name}.");
            return false;
        }

        if (player.Money < property.Price)
        {
            OnGameLog?.Invoke($"{player.Name} does not have enough money to buy {property.Name} (Costs ${property.Price}, has ${player.Money}).");
            return false;
        }

        player.AdjustMoney(-property.Price);
        property.Owner = player;
        player.Properties.Add(property);

        OnGameLog?.Invoke($"{player.Name} successfully purchased {property.Name} for ${property.Price}! Remaining balance: ${player.Money}");
        
        OnMoneyChanged?.Invoke(player, player.Money);
        
        return true;
    }

    public bool PlayerHasMonopoly(Player player, ColorGroup colorGroup)
    {
        var groupProperties = Board.GetPropertiesByColor(colorGroup);
        
        if (groupProperties.Count == 0) return false;

        bool ownsAll = groupProperties.All(prop => prop.Owner == player && !prop.IsMortgaged);

        return ownsAll;
    }

    public int CalculateCurrentRent(PropertyTile property)
    {
        if (property.IsMortgaged) return 0;

        int baseRent = property.Rent;

        if (property.Owner != null && PlayerHasMonopoly(property.Owner, property.Color))
        {
            return baseRent * 2;
        }

        return baseRent;
    }

    public void ProcessJailTurn(Player player, JailChoice choice)
    {
        if (!player.IsInJail) return;

        switch (choice)
        {
            case JailChoice.PayBail:
                if (player.Money >= 50)
                {
                    player.AdjustMoney(-50);
                    player.ReleaseFromJail();
                    OnGameLog?.Invoke($"{player.Name} paid $50 bail and is released from Jail.");
                    OnMoneyChanged?.Invoke(player, player.Money);
                    
                    TakeNormalTurn(player);
                }
                else
                {
                    OnGameLog?.Invoke($"{player.Name} does not have enough money to pay bail!");
                }
                break;

            case JailChoice.UseCard:
                if (player.GetOutOfJailCards > 0)
                {
                    player.GetOutOfJailCards--;
                    player.ReleaseFromJail();
                    OnGameLog?.Invoke($"{player.Name} used a 'Get Out of Jail Free' card and is released.");
                    TakeNormalTurn(player);
                }
                else
                {
                    OnGameLog?.Invoke($"{player.Name} does not have a 'Get Out of Jail Free' card!");
                }
                break;

            case JailChoice.RollForDoubles:
                var (d1, d2) = Dice.Roll();
                OnGameLog?.Invoke($"{player.Name} tried rolling for doubles in jail and rolled ({d1}, {d2}).");

                if (Dice.IsDoubles)
                {
                    player.ReleaseFromJail();
                    OnGameLog?.Invoke($"{player.Name} rolled doubles and escapes Jail! Moving {Dice.Total} spaces.");
                    ExecuteMovement(player, Dice.Total);
                }
                else
                {
                    player.JailTurnsRemaining--;
                    OnGameLog?.Invoke($"{player.Name} failed to roll doubles. Turns remaining in jail: {player.JailTurnsRemaining}");

                    if (player.JailTurnsRemaining <= 0)
                    {
                        player.AdjustMoney(-50);
                        player.ReleaseFromJail();
                        OnGameLog?.Invoke($"{player.Name}'s 3 turns are up. Forced to pay $50 fine to leave Jail.");
                        OnMoneyChanged?.Invoke(player, player.Money);
                        ExecuteMovement(player, Dice.Total);
                    }
                }
                break;
        }

        CurrentPlayerIndex = (CurrentPlayerIndex + 1) % Players.Count;
    }

    private void TakeNormalTurn(Player player)
    {
        var (d1, d2) = Dice.Roll();
        ExecuteMovement(player, Dice.Total);
    }

    private void ExecuteMovement(Player player, int spaces)
    {
        int oldPosition = player.Position;
        player.Move(spaces, 40);
        Tile landedTile = Board.GetSquareAt(player.Position);
        
        OnGameLog?.Invoke($"{player.Name} moved to index {player.Position} ({landedTile.Name}).");
        OnPlayerMoved?.Invoke(player, player.Position, landedTile);
        HandleTileAction(player, landedTile);
    }
}