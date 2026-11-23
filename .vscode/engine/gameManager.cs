using System;
using System.Collections.Generic;
using System.Linq;

//represents each state a turn can be in
//NOTE FOR TEAMMATES: you should enable or disable buttons and show/hide modals based on OnPhaseChanged
public enum TurnPhase
{
    WaitingForRoll, //active player can roll the dice
    AwaitingJailChoice, //active player is in jail and must pay bail, use a card, or roll for doubles
    AwaitingPropertyDecision, //active player landed on an unowned property: Show buy versus pass/auction modal
    AwaitingAuction, //property was declined or player couldn't afford it; run auction UI then call FinalizeAuction(...)
    TurnComplete // movement/action was finished-- player can build/manage properties or click End Turn
}

//options available to the player who's in jail
public enum JailChoice
{
    PayBail, //pay $50 fine, leave jail and take normal roll
    UseCard, //consume a get out of jail free card, leave jail and take a normal roll
    RollForDoubles //roll dice, doubles escape immediately, 3 failed rolls forces $50 fine  + move
}

//core rules and state engine for monopoly
//kept free of godot ui nodes so gameController (in godot) can react to events cleanly
public class GameManager
{
    public Board Board { get; private set; } //the 40 tile monopoly board
    public List<Player> Players { get; private set; } //active players still in the game (bankrupt players are removed)
    public Dice Dice { get; private set; } //dice roller used for movement, double streaks, and utility rent calculation
    public int CurrentPlayerIndex { get; private set; } = 0; //index into players indicating whose turn is next
    public TurnPhase CurrentPhase { get; private set; } = TurnPhase.WaitingForRoll; // current turn state NOTE: read into sync HUD state
    public PropertyTile PendingProperty { get; private set; } //unowned property currently waiting for a buyer or an auction

    //NOTE: EVENTS FOR GODOT UI & BOARD CONTROLLERS!
    //TEAMMATES: SUBSCRIBE TO THESE IN GAMECONTROLLER TO UPDATE VISUALS AND POPUPS!!!

    public event Action<TurnPhase> OnPhaseChanged; //activates when current phase changes (show/hide modals, toggle roll/end turn buttons)
    public event Action<Player, int, Tile> OnPlayerMoved; //activates after a players position changes; board controller tweens the token to board index
    public event Action<Player, int> OnMoneyChanged; //activates when a players cash changes; update money in HUD labels for that player
    public event Action<Player, PropertyTile> OnUnownedPropertyLanded; //activates when landing on an unowned property; populate buy property modal with property info/ card art
    public event Action<PropertyTile> OnAuctionStarted; //activates when entering awaiting auction; open auction modal and call FinalizeAuction(...) when done
    public event Action<Card> OnCardDrawn; //activates when a chance or community chest card is drawn; display the card art/ text in a card popup.
    public event Action<string> OnGameLog; //activates for human readable turn/rule message; append to a scrollable game log/HUD banner
    public event Action<Player> OnPlayerSentToJail;//activates when a player is sent to jail (via go to jail tile, 3 doubles or a card)
    public event Action<Player> OnPlayerBankrupt; //activates when a players balance drops below $0; update UI/scoreboard to reflect the loss

    private Queue<Card> _chanceDeck;
    private Queue<Card> _communityChestDeck;
    private readonly Random _rng = new Random();
    private int _consecutiveDoublesCount = 0;
    private bool _rolledDoublesThisTurn = false;
    private const int JailBoardIndex = 10;

    public Player CurrentPlayer => Players.Count > 0 ? Players[CurrentPlayerIndex] : null;

    public GameManager(List<Player> players)
    {
        Board = new Board();
        Players = players;
        Dice = new Dice();
        InitializeDecks();
        StartTurn();
    }

    private void SetPhase(TurnPhase newPhase)
    {
        CurrentPhase = newPhase;
        OnPhaseChanged?.Invoke(newPhase);
    }

    public void StartTurn()
    {
        if (Players.Count <= 1) return;

        _rolledDoublesThisTurn = false;
        if (CurrentPlayer.IsInJail)
        {
            OnGameLog?.Invoke($"{CurrentPlayer.Name} is in Jail (Turns left: {CurrentPlayer.JailTurnsRemaining}).");
            SetPhase(TurnPhase.AwaitingJailChoice);
        }
        else
        {
            SetPhase(TurnPhase.WaitingForRoll);
        }
    }

    public void RollAndMove()
    {
        if (CurrentPhase != TurnPhase.WaitingForRoll) return;

        Player player = CurrentPlayer;
        var (d1, d2) = Dice.Roll();
        _rolledDoublesThisTurn = Dice.IsDoubles;

        if (Dice.IsDoubles)
        {
            _consecutiveDoublesCount++;
            OnGameLog?.Invoke($"{player.Name} rolled doubles ({d1}, {d2})! Streak: {_consecutiveDoublesCount}");

            if (_consecutiveDoublesCount >= 3)
            {
                OnGameLog?.Invoke($"{player.Name} rolled 3 consecutive doubles and goes straight to Jail!");
                SendPlayerToJail(player);
                EndTurn();
                return;
            }
        }
        else
        {
            _consecutiveDoublesCount = 0;
            OnGameLog?.Invoke($"{player.Name} rolled {d1} + {d2} = {Dice.Total}.");
        }

        ExecuteMovement(player, Dice.Total, awardGo: true);
    }

    public void ResolvePropertyDecision(bool buy)
    {
        if (CurrentPhase != TurnPhase.AwaitingPropertyDecision || PendingProperty == null) return;

        PropertyTile prop = PendingProperty;
        PendingProperty = null;

        if (buy && AttemptBuyProperty(CurrentPlayer, prop))
        {
            CompleteActionAndCheckTurn();
            return;
        }

        if (buy)
        {
            OnGameLog?.Invoke($"{CurrentPlayer.Name} could not afford {prop.Name}. Starting auction...");
        }
        else
        {
            OnGameLog?.Invoke($"{CurrentPlayer.Name} passed on {prop.Name}. Starting auction...");
        }

        PendingProperty = prop;
        SetPhase(TurnPhase.AwaitingAuction);
        OnAuctionStarted?.Invoke(prop);
    }

    public void FinalizeAuction(Player winner, PropertyTile property, int winningBid)
    {
        if (CurrentPhase != TurnPhase.AwaitingAuction) return;

        PendingProperty = null;

        if (winner != null && winningBid > 0 && winner.Money >= winningBid)
        {
            winner.AdjustMoney(-winningBid);
            property.Owner = winner;
            winner.Properties.Add(property);
            OnMoneyChanged?.Invoke(winner, winner.Money);
            OnGameLog?.Invoke($"{winner.Name} won {property.Name} at auction for ${winningBid}!");
        }
        else
        {
            OnGameLog?.Invoke($"{property.Name} went unsold at auction.");
        }

        CompleteActionAndCheckTurn();
    }

    private void CompleteActionAndCheckTurn()
    {
        if (Players.Count <= 1) return;

        if (CurrentPlayer == null || CurrentPlayer.IsInJail)
        {
            EndTurn();
            return;
        }

        if (_rolledDoublesThisTurn)
        {
            OnGameLog?.Invoke($"{CurrentPlayer.Name} rolled doubles and gets another roll!");
            SetPhase(TurnPhase.WaitingForRoll);
        }
        else
        {
            SetPhase(TurnPhase.TurnComplete);
        }
    }

    public void EndTurn()
    {
        if (Players.Count == 0) return;

        _consecutiveDoublesCount = 0;
        _rolledDoublesThisTurn = false;
        CurrentPlayerIndex = (CurrentPlayerIndex + 1) % Players.Count;
        StartTurn();
    }

    // --- MOVEMENT & TILE RESOLUTION ---

    private void ExecuteMovement(Player player, int spaces, bool awardGo)
    {
        bool passedGo = player.Move(spaces, 40);
        if (passedGo && awardGo)
        {
            player.AdjustMoney(200);
            OnMoneyChanged?.Invoke(player, player.Money);
            OnGameLog?.Invoke($"{player.Name} passed GO and collected $200!");
        }

        Tile landedTile = Board.GetSquareAt(player.Position);
        OnPlayerMoved?.Invoke(player, player.Position, landedTile);
        HandleTileAction(player, landedTile);
    }

    private void MovePlayerToIndex(Player player, int targetIndex, bool awardGo)
    {
        int spaces = (targetIndex - player.Position + 40) % 40;
        if (spaces == 0) spaces = 40;
        ExecuteMovement(player, spaces, awardGo);
    }

    private void SendPlayerToJail(Player player)
    {
        player.SendToJail(JailBoardIndex);
        _consecutiveDoublesCount = 0;
        _rolledDoublesThisTurn = false;
        OnPlayerSentToJail?.Invoke(player);
        OnPlayerMoved?.Invoke(player, JailBoardIndex, Board.GetSquareAt(JailBoardIndex));
    }

    private void HandleTileAction(Player player, Tile tile, int rentMultiplier = 1, int? forcedUtilityRollTotal = null)
    {
        switch (tile)
        {
            case PropertyTile prop:
                if (prop.Owner == null)
                {
                    PendingProperty = prop;
                    SetPhase(TurnPhase.AwaitingPropertyDecision);
                    OnUnownedPropertyLanded?.Invoke(player, prop);
                    return;
                }
                else if (prop.Owner != player && !prop.IsMortgaged)
                {
                    int rent = prop.Type == TileType.Utility && forcedUtilityRollTotal.HasValue
                        ? forcedUtilityRollTotal.Value * 10
                        : CalculateCurrentRent(prop) * rentMultiplier;

                    ChargePlayer(player, rent, prop.Owner, $"{prop.Name} rent");
                    if (player.Money < 0) return;
                }
                break;

            case ActionTile action:
                switch (action.Type)
                {
                    case TileType.GoToJail:
                        OnGameLog?.Invoke($"{player.Name} landed on Go To Jail!");
                        SendPlayerToJail(player);
                        break;

                    case TileType.Tax:
                        ChargePlayer(player, action.TaxAmount, creditor: null, reason: action.Name);
                        if (player.Money < 0) return;
                        break;

                    case TileType.Chance:
                        DrawAndExecuteCard(player, DeckType.Chance);
                        return;

                    case TileType.CommunityChest:
                        DrawAndExecuteCard(player, DeckType.CommunityChest);
                        return;
                }
                break;
        }

        CompleteActionAndCheckTurn();
    }

    public int CalculateCurrentRent(PropertyTile property)
    {
        if (property.IsMortgaged || property.Owner == null) return 0;

        if (property.Type == TileType.Railroad)
        {
            int ownedCount = property.Owner.Properties.Count(p => p.Type == TileType.Railroad && !p.IsMortgaged);
            return property.RentTiers[Math.Clamp(ownedCount - 1, 0, 3)];
        }

        if (property.Type == TileType.Utility)
        {
            int ownedCount = property.Owner.Properties.Count(p => p.Type == TileType.Utility && !p.IsMortgaged);
            int multiplier = ownedCount >= 2 ? 10 : 4;
            return Dice.Total * multiplier;
        }

        if (property.Houses > 0)
        {
            return property.RentTiers[Math.Clamp(property.Houses, 1, 5)];
        }

        bool hasMonopoly = PlayerHasMonopoly(property.Owner, property.Color);
        return hasMonopoly ? property.RentTiers[0] * 2 : property.RentTiers[0];
    }

    public bool PlayerHasMonopoly(Player player, ColorGroup colorGroup)
    {
        var groupProperties = Board.GetPropertiesByColor(colorGroup);
        return groupProperties.Count > 0 && groupProperties.All(p => p.Owner == player && !p.IsMortgaged);
    }

    public bool AttemptBuyProperty(Player player, PropertyTile property)
    {
        if (property.Owner != null || player.Money < property.Price) return false;

        player.AdjustMoney(-property.Price);
        property.Owner = player;
        player.Properties.Add(property);
        OnMoneyChanged?.Invoke(player, player.Money);
        OnGameLog?.Invoke($"{player.Name} bought {property.Name} for ${property.Price}.");
        return true;
    }

    public bool BuildHouse(Player player, PropertyTile property)
    {
        if (property.Type != TileType.Property || property.Owner != player) return false;
        if (property.Houses >= 5 || player.Money < property.HouseCost) return false;

        var group = Board.GetPropertiesByColor(property.Color);
        if (group.Any(p => p.Owner != player || p.IsMortgaged)) return false;

        int minHousesInGroup = group.Min(p => p.Houses);
        if (property.Houses > minHousesInGroup) return false;

        player.AdjustMoney(-property.HouseCost);
        property.Houses++;
        OnMoneyChanged?.Invoke(player, player.Money);
        string label = property.Houses == 5 ? "a Hotel" : $"House #{property.Houses}";
        OnGameLog?.Invoke($"{player.Name} built {label} on {property.Name}.");
        return true;
    }

    public bool MortgageProperty(Player player, PropertyTile property)
    {
        if (property.Owner != player || property.IsMortgaged) return false;

        var group = Board.GetPropertiesByColor(property.Color);
        if (group.Any(p => p.Houses > 0)) return false;

        property.IsMortgaged = true;
        player.AdjustMoney(property.MortgageValue);
        OnMoneyChanged?.Invoke(player, player.Money);
        OnGameLog?.Invoke($"{player.Name} mortgaged {property.Name} for ${property.MortgageValue}.");
        return true;
    }

    public bool UnmortgageProperty(Player player, PropertyTile property)
    {
        if (property.Owner != player || !property.IsMortgaged) return false;
        if (player.Money < property.UnmortgageCost) return false;

        property.IsMortgaged = false;
        player.AdjustMoney(-property.UnmortgageCost);
        OnMoneyChanged?.Invoke(player, player.Money);
        OnGameLog?.Invoke($"{player.Name} unmortgaged {property.Name} for ${property.UnmortgageCost}.");
        return true;
    }

    public void ProcessJailChoice(JailChoice choice)
    {
        if (CurrentPhase != TurnPhase.AwaitingJailChoice) return;
        Player player = CurrentPlayer;

        switch (choice)
        {
            case JailChoice.PayBail:
                if (player.Money < 50) return;
                ChargePlayer(player, 50, creditor: null, reason: "Jail bail");
                if (player.Money < 0) return;
                player.ReleaseFromJail();
                SetPhase(TurnPhase.WaitingForRoll);
                RollAndMove();
                break;

            case JailChoice.UseCard:
                if (player.GetOutOfJailCards <= 0) return;
                player.GetOutOfJailCards--;
                player.ReleaseFromJail();
                _chanceDeck.Enqueue(new Card("Get Out of Jail Free", DeckType.Chance, CardEffectType.GetOutOfJailFree));
                OnGameLog?.Invoke($"{player.Name} used a Get Out of Jail Free card.");
                SetPhase(TurnPhase.WaitingForRoll);
                RollAndMove();
                break;

            case JailChoice.RollForDoubles:
                var (d1, d2) = Dice.Roll();
                if (Dice.IsDoubles)
                {
                    player.ReleaseFromJail();
                    OnGameLog?.Invoke($"{player.Name} rolled doubles ({d1}, {d2}) to escape Jail!");
                    _rolledDoublesThisTurn = false;
                    ExecuteMovement(player, Dice.Total, awardGo: true);
                }
                else
                {
                    player.JailTurnsRemaining--;
                    if (player.JailTurnsRemaining <= 0)
                    {
                        OnGameLog?.Invoke($"{player.Name} failed 3 doubles rolls and must pay $50 fine to leave Jail.");
                        player.ReleaseFromJail();
                        _rolledDoublesThisTurn = false;
                        ChargePlayer(player, 50, creditor: null, reason: "3rd-turn Jail fine");
                        if (player.Money < 0) return;
                        ExecuteMovement(player, Dice.Total, awardGo: true);
                    }
                    else
                    {
                        OnGameLog?.Invoke($"{player.Name} stayed in Jail ({player.JailTurnsRemaining} turns left).");
                        SetPhase(TurnPhase.TurnComplete);
                    }
                }
                break;
        }
    }

    private void InitializeDecks()
    {
        var chanceCards = new List<Card>
        {
            new Card("Advance to GO (Collect $200)", DeckType.Chance, CardEffectType.MoveToIndex, 0),
            new Card("Advance to Illinois Avenue", DeckType.Chance, CardEffectType.MoveToIndex, 24),
            new Card("Advance to Boardwalk", DeckType.Chance, CardEffectType.MoveToIndex, 39),
            new Card("Advance to nearest Railroad (Pay 2x rent)", DeckType.Chance, CardEffectType.NearestRailroad),
            new Card("Advance to nearest Utility (Roll & pay 10x if owned)", DeckType.Chance, CardEffectType.NearestUtility),
            new Card("Go Back 3 Spaces", DeckType.Chance, CardEffectType.MoveRelative, -3),
            new Card("Go directly to Jail", DeckType.Chance, CardEffectType.GoToJail),
            new Card("Get Out of Jail Free", DeckType.Chance, CardEffectType.GetOutOfJailFree),
            new Card("Bank pays you dividend of $50", DeckType.Chance, CardEffectType.CollectMoney, 50),
            new Card("General Repairs: $25/house, $100/hotel", DeckType.Chance, CardEffectType.PropertyRepairs, 25, 100)
        };

        var ccCards = new List<Card>
        {
            new Card("Advance to GO (Collect $200)", DeckType.CommunityChest, CardEffectType.MoveToIndex, 0),
            new Card("Bank error in your favor. Collect $200", DeckType.CommunityChest, CardEffectType.CollectMoney, 200),
            new Card("Doctor's fee. Pay $50", DeckType.CommunityChest, CardEffectType.PayMoney, 50),
            new Card("Go directly to Jail", DeckType.CommunityChest, CardEffectType.GoToJail),
            new Card("Street repairs: $40/house, $115/hotel", DeckType.CommunityChest, CardEffectType.PropertyRepairs, 40, 115)
        };

        _chanceDeck = new Queue<Card>(chanceCards.OrderBy(_ => _rng.Next()));
        _communityChestDeck = new Queue<Card>(ccCards.OrderBy(_ => _rng.Next()));
    }

    private void DrawAndExecuteCard(Player player, DeckType deckType)
    {
        var deck = deckType == DeckType.Chance ? _chanceDeck : _communityChestDeck;
        Card card = deck.Dequeue();
        if (card.Effect != CardEffectType.GetOutOfJailFree)
        {
            deck.Enqueue(card);
        }

        OnCardDrawn?.Invoke(card);
        OnGameLog?.Invoke($"[{deckType}] {card.Description}");

        switch (card.Effect)
        {
            case CardEffectType.CollectMoney:
                player.AdjustMoney(card.Value);
                OnMoneyChanged?.Invoke(player, player.Money);
                CompleteActionAndCheckTurn();
                break;

            case CardEffectType.PayMoney:
                ChargePlayer(player, card.Value, creditor: null, reason: card.Description);
                if (player.Money >= 0) CompleteActionAndCheckTurn();
                break;

            case CardEffectType.MoveToIndex:
                MovePlayerToIndex(player, card.Value, awardGo: true);
                break;

            case CardEffectType.MoveRelative:
                int newPos = (player.Position + card.Value + 40) % 40;
                player.Position = newPos;
                Tile landed = Board.GetSquareAt(newPos);
                OnPlayerMoved?.Invoke(player, newPos, landed);
                HandleTileAction(player, landed);
                break;

            case CardEffectType.NearestRailroad:
                int[] railroads = { 5, 15, 25, 35 };
                int nextRr = railroads.FirstOrDefault(r => r > player.Position);
                if (nextRr == 0) nextRr = 5;
                int rrSpaces = (nextRr - player.Position + 40) % 40;
                bool passedGoRr = player.Move(rrSpaces, 40);
                if (passedGoRr)
                {
                    player.AdjustMoney(200);
                    OnMoneyChanged?.Invoke(player, player.Money);
                    OnGameLog?.Invoke($"{player.Name} passed GO and collected $200!");
                }
                Tile rrTile = Board.GetSquareAt(player.Position);
                OnPlayerMoved?.Invoke(player, player.Position, rrTile);
                HandleTileAction(player, rrTile, rentMultiplier: 2);
                break;

            case CardEffectType.NearestUtility:
                int[] utilities = { 12, 28 };
                int nextUtil = utilities.FirstOrDefault(u => u > player.Position);
                if (nextUtil == 0) nextUtil = 12;
                int utilSpaces = (nextUtil - player.Position + 40) % 40;
                bool passedGoUtil = player.Move(utilSpaces, 40);
                if (passedGoUtil)
                {
                    player.AdjustMoney(200);
                    OnMoneyChanged?.Invoke(player, player.Money);
                    OnGameLog?.Invoke($"{player.Name} passed GO and collected $200!");
                }
                var (u1, u2) = Dice.Roll();
                int utilityRollTotal = Dice.Total;
                OnGameLog?.Invoke($"{player.Name} rolled {u1} + {u2} = {utilityRollTotal} for utility rent.");
                Tile utilTile = Board.GetSquareAt(player.Position);
                OnPlayerMoved?.Invoke(player, player.Position, utilTile);
                HandleTileAction(player, utilTile, forcedUtilityRollTotal: utilityRollTotal);
                break;

            case CardEffectType.GoToJail:
                SendPlayerToJail(player);
                CompleteActionAndCheckTurn();
                break;

            case CardEffectType.GetOutOfJailFree:
                player.GetOutOfJailCards++;
                CompleteActionAndCheckTurn();
                break;

            case CardEffectType.PropertyRepairs:
                int totalHouses = player.Properties.Where(p => p.Houses < 5).Sum(p => p.Houses);
                int totalHotels = player.Properties.Count(p => p.Houses == 5);
                int cost = (totalHouses * card.Value) + (totalHotels * card.SecondaryValue);
                ChargePlayer(player, cost, creditor: null, reason: "property repairs");
                if (player.Money >= 0) CompleteActionAndCheckTurn();
                break;
        }
    }

    private void ChargePlayer(Player debtor, int amount, Player creditor, string reason)
    {
        if (amount <= 0) return;

        debtor.AdjustMoney(-amount);
        OnMoneyChanged?.Invoke(debtor, debtor.Money);

        if (creditor != null)
        {
            int paid = debtor.Money < 0 ? Math.Max(0, amount + debtor.Money) : amount;
            creditor.AdjustMoney(paid);
            OnMoneyChanged?.Invoke(creditor, creditor.Money);
            OnGameLog?.Invoke($"{debtor.Name} paid ${paid} to {creditor.Name} ({reason}).");
        }
        else
        {
            OnGameLog?.Invoke($"{debtor.Name} paid ${amount} ({reason}).");
        }

        if (debtor.Money < 0)
        {
            HandleBankruptcy(debtor, creditor);
        }
    }

    private void HandleBankruptcy(Player bankruptPlayer, Player creditor)
    {
        OnGameLog?.Invoke($"{bankruptPlayer.Name} is bankrupt!");

        foreach (var prop in bankruptPlayer.Properties)
        {
            prop.Houses = 0;
            prop.IsMortgaged = false;
            if (creditor != null)
            {
                prop.Owner = creditor;
                creditor.Properties.Add(prop);
            }
            else
            {
                prop.Owner = null;
            }
        }
        bankruptPlayer.Properties.Clear();

        while (bankruptPlayer.GetOutOfJailCards > 0)
        {
            bankruptPlayer.GetOutOfJailCards--;
            _chanceDeck.Enqueue(new Card("Get Out of Jail Free", DeckType.Chance, CardEffectType.GetOutOfJailFree));
        }

        OnPlayerBankrupt?.Invoke(bankruptPlayer);

        int removedIndex = Players.IndexOf(bankruptPlayer);
        if (removedIndex < 0) return;

        Players.RemoveAt(removedIndex);

        if (Players.Count <= 1)
        {
            if (Players.Count == 1)
            {
                OnGameLog?.Invoke($"{Players[0].Name} wins the game!");
            }
            return;
        }

        if (removedIndex < CurrentPlayerIndex)
        {
            CurrentPlayerIndex--;
        }
        else if (removedIndex == CurrentPlayerIndex)
        {
            CurrentPlayerIndex %= Players.Count;
        }

        _consecutiveDoublesCount = 0;
        _rolledDoublesThisTurn = false;
        StartTurn();
    }
}