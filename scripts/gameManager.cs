using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;

//turn states managed by GameManager after a roll/ landing or during jail/property/auction decisions
public enum TurnPhase
{
	WaitingForRoll, //ready for roll via BoardController or _game.RollAndMove()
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

public class TradeOffer
{
	public Player Proposer { get; set; }
	public Player Recipient { get; set; }
	public int OfferedCash { get; set; }
	public int RequestedCash { get; set; }
	public List<PropertyTile> OfferedProperties { get; set; } = new();
	public List<PropertyTile> RequestedProperties { get; set; } = new();
	public int OfferedJailCards { get; set; }
	public int RequestedJailCards { get; set; }
}

//authoritative Monopoly state and rules engine; works alongside BoardController
public class GameManager
{
	public Board Board { get; private set; } //the 40 tile monopoly board
	public List<Player> Players { get; private set; } //active players in turn order 
	public Dice Dice { get; private set; } //shared dice instance (can be rolled directly or synced from BoardControllers roll)
	public int CurrentPlayerIndex { get; private set; } = 0; //index into players indicating whose turn is next
	public TurnPhase CurrentPhase { get; private set; } = TurnPhase.WaitingForRoll; // current turn state
	public PropertyTile PendingProperty { get; private set; } //unowned property currently waiting for a buyer or an auction

	public event Action<TurnPhase> OnPhaseChanged; //activates when current phase changes (show/hide modals, toggle roll/end turn buttons)
	public event Action<Player, int, Tile> OnPlayerMoved; //activates after a players position changes; board controller tweens the token to board index
	public event Action<Player, int> OnMoneyChanged; //activates when a players cash changes; update money in HUD labels for that player
	public event Action<Player, PropertyTile> OnUnownedPropertyLanded; //activates when landing on an unowned property; populate buy property modal with property info/ card art
	public event Action<PropertyTile> OnAuctionStarted; //activates when entering awaiting auction; open auction modal and call FinalizeAuction(...) when done
	public event Action<Card> OnCardDrawn; //activates when a chance or community chest card is drawn; display the card art/ text in a card popup.
	public event Action<string> OnGameLog; //activates for human readable turn/rule message; append to a scrollable game log/HUD banner
	public event Action<Player> OnPlayerSentToJail;//activates when a player is sent to jail (via go to jail tile, 3 doubles or a card)
	public event Action<Player> OnPlayerBankrupt; //activates when a players balance drops below $0; update UI/scoreboard to reflect the loss

	// Visual events: the rules engine still owns all gameplay state.
	// Signed steps preserve backward card moves. Null means direct transfer (jail).
	public event Action<int, int> OnDiceRolled;
	public event Action<Player, int, int?> OnTokenTravel;
	public event Action<DeckType, Card> OnCardPresented;

	//shuffled chance and community chest cards
	private Queue<Card> _chanceDeck;
	private Queue<Card> _communityChestDeck;

	//random generator for shuffling card decks
	private readonly Random _rng = new Random();
	//tracks back to back doubles rolls across a players turn (3 in a row = jail)
	private int _consecutiveDoublesCount = 0;
	//tracks whether current roll was doubles so the player gets a bonus roll if they aren't in jail
	private bool _rolledDoublesThisTurn = false;
	//standard monopoly board index for jail / just visiting
	private const int JailBoardIndex = 10;

	//convenience property returning the active player or null if no players exist
	public Player CurrentPlayer => Players.Count == 0 ? null : Players[Math.Clamp(CurrentPlayerIndex, 0, Players.Count - 1)];

	//initializes board, players, dice, card decks and puts the game into the first turns phase
	public GameManager(List<Player> players, int startingPlayerIndex = 0)
	{
		Board = new Board();
		Players = players;
		Dice = new Dice();

		if (startingPlayerIndex >= 0 &&
			startingPlayerIndex < Players.Count)
		{
			CurrentPlayerIndex = startingPlayerIndex;
		}

		InitializeDecks();
		StartTurn();
	}

	//updates currentPhase and notifies listeners (like gameController) so UI stays in sync
	private void SetPhase(TurnPhase newPhase)
	{
		CurrentPhase = newPhase;
		OnPhaseChanged?.Invoke(newPhase);
	}

	//begins a turn for current player; jail choice if they're in jail-- otherwise we're waiting for a dice roll
	public void StartTurn()
	{
		//need at least 2 players for an active turn loop
		if (Players.Count <= 1) return;

		//reset per turn doubles flag at the start of each turn
		_rolledDoublesThisTurn = false;
		if (CurrentPlayer.IsInJail)
		{
			OnGameLog?.Invoke($"{CurrentPlayer.Name} is in Jail (Turns left: {CurrentPlayer.JailTurnsRemaining}).");
			//NOTE: show JailChoiceModal with pay bill, use card and roll for doubles buttons
			SetPhase(TurnPhase.AwaitingJailChoice);
		}
		else
		{
			//NOTE: enable rollButton so the player (or the bot) can roll
			SetPhase(TurnPhase.WaitingForRoll);
		}
	}

	// Rolls the authoritative dice and uses the existing movement/rules pipeline.
	public void RollAndMove()
	{
		if (Players.Count <= 1 ||
			CurrentPhase != TurnPhase.WaitingForRoll)
		{
			return;
		}

		var (die1, die2) = Dice.Roll();

		ApplyRollAndMove(die1, die2);
	}

	//applies an already rolled (die1, die2) pair from BoardController so BoardController keeps its dice/hop animation
	//NOTE: if BoardController already hopped the token visually to 'expectedLandedSpace', pass it here so GameManager stays synced with BoardControllers visual position while still awarding GO/ resolving rules 
	public void ApplyRollAndMove(int die1, int die2, int? expectedLandedSpace = null)
	{
		if (Players.Count <= 1 || CurrentPhase != TurnPhase.WaitingForRoll) return;
		if (die1 < 1 || die1 > 6 || die2 < 1 || die2 > 6) return;

		Player player = CurrentPlayer;
		OnDiceRolled?.Invoke(die1, die2);
		bool isDoubles = die1 == die2;
		int total = die1 + die2;
		_rolledDoublesThisTurn = isDoubles;

		if (isDoubles)
		{
			_consecutiveDoublesCount++;
			OnGameLog?.Invoke($"{player.Name} rolled doubles ({die1}, {die2})! Streak: {_consecutiveDoublesCount}");

			// 3 consecutive doubles sends the player straight to Jail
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
			OnGameLog?.Invoke($"{player.Name} rolled {die1} + {die2} = {total}.");
		}

		// move player model (and award $200 if passing/landing on GO)
		bool passedGo = player.Move(total, 40);
		if (expectedLandedSpace.HasValue)
		{
			//keep player.Position aligned with BoardController's visual landing space if provided
			player.Position = ((expectedLandedSpace.Value % 40) + 40) % 40;
		}

		if (passedGo)
		{
			player.AdjustMoney(200);
			OnMoneyChanged?.Invoke(player, player.Money);
			OnGameLog?.Invoke($"{player.Name} passed GO and collected $200!");
		}

		Tile landedTile = Board.GetSquareAt(player.Position);
		//only emit OnPlayerMoved when GameManager moves the player independently (for example, cards or Go To Jail) so BoardController doesn't double-tween a normal dice hop it already animated
		if (!expectedLandedSpace.HasValue)
		{
			OnTokenTravel?.Invoke(player, player.Position, total);
			OnPlayerMoved?.Invoke(player, player.Position, landedTile);
		}

		HandleTileAction(player, landedTile);
	}

	//resolves whether the player buys PendingProperty or sends it to auction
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

		OnGameLog?.Invoke(buy
			? $"{CurrentPlayer.Name} could not afford {prop.Name}. Starting auction..."
			: $"{CurrentPlayer.Name} passed on {prop.Name}. Starting auction...");

		PendingProperty = prop;
		SetPhase(TurnPhase.AwaitingAuction);
		OnAuctionStarted?.Invoke(prop);
	}

	//completes an active auction and assigns the property if a valid winning bid was placed
	public void FinalizeAuction(Player winner, PropertyTile property, int winningBid)
	{
		if (CurrentPhase != TurnPhase.AwaitingAuction || property == null || property != PendingProperty) return;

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

	//decides whether the current player gets another roll (from doubles) or can end their turn
	private void CompleteActionAndCheckTurn()
	{
		if (Players.Count <= 1) return;

		//being sent to jail immediately ends the current turn
		if (CurrentPlayer == null || CurrentPlayer.IsInJail)
		{
			EndTurn();
			return;
		}

		if (_rolledDoublesThisTurn)
		{
			//reset flag for the upcoming bonus roll and return to WaitingForRoll
			OnGameLog?.Invoke($"{CurrentPlayer.Name} rolled doubles and gets another roll!");
			SetPhase(TurnPhase.WaitingForRoll);
		}
		else
		{
			//NOTE: enable EndTurnButton (and allow property building/mortgaging) in TurnComplete
			SetPhase(TurnPhase.TurnComplete);
		}
	}

	//advances CurrentPlayerIndex to the next active player and starts their turn
	//GODOT UI: hook EndTurnButton.Pressed to this method
	public void EndTurn()
	{
		if (Players.Count <= 1) return;

		_consecutiveDoublesCount = 0;
		_rolledDoublesThisTurn = false;
		CurrentPlayerIndex = (CurrentPlayerIndex + 1) % Players.Count;
		StartTurn();
	}

	//moves a player forward by 'spaces', optionally awards $200 for passing go, & resolves the tile
	private void ExecuteMovement(Player player, int spaces, bool awardGo)
	{
		bool passedGo = player.Move(spaces, 40);
		if (passedGo && awardGo)
		{
			player.AdjustMoney(200);
			OnMoneyChanged?.Invoke(player, player.Money);
			OnGameLog?.Invoke($"{player.Name} passed GO and collected $200!");
		}

		//BoardController listens to OnPlayerMoved to tween the players token on the board
		Tile landedTile = Board.GetSquareAt(player.Position);
		OnTokenTravel?.Invoke(player, player.Position, spaces);
		OnPlayerMoved?.Invoke(player, player.Position, landedTile);
		HandleTileAction(player, landedTile);
	}

	//computes clockwise steps from players current index to target index (0...39) and move there
	private void MovePlayerToIndex(Player player, int targetIndex, bool awardGo)
	{
		int spaces = (targetIndex - player.Position + 40) % 40;
		//if already on target index (for example, 'advance to go' while on go) take a full 40- space lap
		if (spaces == 0) spaces = 40;
		ExecuteMovement(player, spaces, awardGo);
	}

	//places a player on jail tile and notifies listeners so BoardController can move their token to 10
	private void SendPlayerToJail(Player player)
	{
		player.SendToJail(JailBoardIndex);
		_consecutiveDoublesCount = 0;
		_rolledDoublesThisTurn = false;
		OnPlayerSentToJail?.Invoke(player);
		OnTokenTravel?.Invoke(player, JailBoardIndex, null);
		OnPlayerMoved?.Invoke(player, JailBoardIndex, Board.GetSquareAt(JailBoardIndex));
	}

	//executes the rule for whatever tile the player landed on 
	//'rentMultiplier' and 'forcedUtilityRollTotal' support special chance card rules
	private void HandleTileAction(Player player, Tile tile, int rentMultiplier = 1, int? forcedUtilityRollTotal = null)
	{
		switch (tile)
		{
			case PropertyTile prop:
				if (prop.Owner == null)
				{
					//pause turn progression so UI can show BuyPropertyModal
					PendingProperty = prop;
					SetPhase(TurnPhase.AwaitingPropertyDecision);
					OnUnownedPropertyLanded?.Invoke(player, prop);
					return;
				}
				else if (prop.Owner != player && !prop.IsMortgaged)
				{
					//pay rent to the property owner-- if forcedUtilityRollTotal is set (nearest utility card), use 10x that roll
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
						//deduct fixed tax amount (for example $200 income tax or $100 luxury tax)
						ChargePlayer(player, action.TaxAmount, creditor: null, reason: action.Name);
						if (player.Money < 0) return;
						break;

					//card execution calls CompleteActionAndCheckTurn() once finished
					case TileType.Chance:
						DrawAndExecuteCard(player, DeckType.Chance);
						return;

					//card execution calls CompleteActionAndCheckTurn() once finished
					case TileType.CommunityChest:
						DrawAndExecuteCard(player, DeckType.CommunityChest);
						return;
				}
				break;
		}

		CompleteActionAndCheckTurn();
	}

	//computes rent for any owned, unmortgaged property tile based on its type and improvements
	public int CalculateCurrentRent(PropertyTile property)
	{
		if (property.IsMortgaged || property.Owner == null) return 0;

		//railroads pay $25, $50 $100 or $200 depending on how many unmortgaged railroads the owner holds
		if (property.Type == TileType.Railroad)
		{
			int ownedCount = property.Owner.Properties.Count(p => p.Type == TileType.Railroad && !p.IsMortgaged);
			return property.RentTiers[Math.Clamp(ownedCount - 1, 0, 3)];
		}

		//utilities pay 4x dice total for 1 utility or 10x dice total for both utilities
		if (property.Type == TileType.Utility)
		{
			int ownedCount = property.Owner.Properties.Count(p => p.Type == TileType.Utility && !p.IsMortgaged);
			int multiplier = ownedCount >= 2 ? 10 : 4;
			return Dice.Total * multiplier;
		}

		//street tiles with houses (1-4) or a hotel (5) use their improvement rent tier
		if (property.Houses > 0)
		{
			return property.RentTiers[Math.Clamp(property.Houses, 1, 5)];
		}

		//unimproved monopoly doubles base rent (index 0)
		bool hasMonopoly = PlayerHasMonopoly(property.Owner, property.Color);
		return hasMonopoly ? property.RentTiers[0] * 2 : property.RentTiers[0];
	}

	//returns true if 'player' owns every unmortgaged property in colorGroup
	public bool PlayerHasMonopoly(Player player, ColorGroup colorGroup)
	{
		var groupProperties = Board.GetPropertiesByColor(colorGroup);
		return groupProperties.Count > 0 && groupProperties.All(p => p.Owner == player && !p.IsMortgaged);
	}

	//attempts to purchase an unowned property for 'player': returns true on success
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

	//builds house (1-4) or hotel (5) on 'property' if monopoly and even-building rules are met
	//GODOT UI: call this from a build house/hotel button and call BoardController.RefreshBuildings(_game.Board)
	public bool BuildHouse(Player player, PropertyTile property)
	{
		if (property.Type != TileType.Property || property.Owner != player) return false;
		if (property.Houses >= 5 || player.Money < property.HouseCost) return false;

		var group = Board.GetPropertiesByColor(property.Color);
		//must own every property in a color group with no mortgaged properties in the set
		if (group.Any(p => p.Owner != player || p.IsMortgaged)) return false;

		//even-building rule: cannot build higher than the minimum house count in the color group
		int minHousesInGroup = group.Min(p => p.Houses);
		if (property.Houses > minHousesInGroup) return false;

		player.AdjustMoney(-property.HouseCost);
		property.Houses++;
		OnMoneyChanged?.Invoke(player, player.Money);
		string label = property.Houses == 5 ? "a Hotel" : $"House #{property.Houses}";
		OnGameLog?.Invoke($"{player.Name} built {label} on {property.Name}.");
		return true;
	}

	//sells one house for half the purchase price
	public bool SellHouse(Player player, PropertyTile property)
	{
		if (property.Type != TileType.Property || property.Owner != player) return false;
		if (property.Houses <= 0) return false;

		var group = Board.GetPropertiesByColor(property.Color);
		//cannot sell from a property that has fewer houses than another property in the color group
		int maxHousesInGroup = group.Max(p => p.Houses);
		if (property.Houses < maxHousesInGroup) return false;

		int refund = property.HouseCost / 2;
		property.Houses--;
		player.AdjustMoney(refund);
		OnMoneyChanged?.Invoke(player, player.Money);
		string label = property.Houses == 4 ? "a Hotel (downgraded to 4 houses)" : $"a house ({property.Houses} left)";
		OnGameLog?.Invoke($"{player.Name} sold {label} on {property.Name} for ${refund}.");
		return true;
	}

	//mortgages an unimproved owned property for half its purchase price 
	//GODOT UI: call this from a Mortgage button on a selected owned property
	public bool MortgageProperty(Player player, PropertyTile property)
	{
		if (property.Owner != player || property.IsMortgaged) return false;

		//monopoly rule - all houses/hotels in the color group must be sold before mortgaging
		var group = Board.GetPropertiesByColor(property.Color);
		if (group.Any(p => p.Houses > 0)) return false;

		property.IsMortgaged = true;
		player.AdjustMoney(property.MortgageValue);
		OnMoneyChanged?.Invoke(player, player.Money);
		OnGameLog?.Invoke($"{player.Name} mortgaged {property.Name} for ${property.MortgageValue}.");
		return true;
	}

	//lifts a mortgaged on an owned property by charging mortgage value + 10% interest 
	//GODOT UI: call this from an Unmortgage button when property.IsMortgaged is true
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

	public bool ExecuteTrade(TradeOffer offer)
	{
		if (offer == null || offer.Proposer == null || offer.Recipient == null || offer.Proposer == offer.Recipient)
			return false;
		if (offer.OfferedCash < 0 || offer.RequestedCash < 0 || offer.OfferedJailCards < 0 || offer.RequestedJailCards < 0)
			return false;
		if (offer.Proposer.Money < offer.OfferedCash || offer.Recipient.Money < offer.RequestedCash)
			return false;
		if (offer.Proposer.GetOutOfJailCards < offer.OfferedJailCards || offer.Recipient.GetOutOfJailCards < offer.RequestedJailCards)
			return false;

		// Verify ownership and ensure neither side is trading properties in a color group that still has buildings
		bool ValidProperties(Player owner, List<PropertyTile> props) =>
			props.All(p => p != null && p.Owner == owner &&
				!Board.GetPropertiesByColor(p.Color).Any(g => g.Houses > 0));

		if (!ValidProperties(offer.Proposer, offer.OfferedProperties) ||
			!ValidProperties(offer.Recipient, offer.RequestedProperties))
			return false;

		// Transfer cash
		if (offer.OfferedCash > 0)
		{
			offer.Proposer.AdjustMoney(-offer.OfferedCash);
			offer.Recipient.AdjustMoney(offer.OfferedCash);
		}
		if (offer.RequestedCash > 0)
		{
			offer.Recipient.AdjustMoney(-offer.RequestedCash);
			offer.Proposer.AdjustMoney(offer.RequestedCash);
		}

		// Transfer properties
		foreach (var prop in offer.OfferedProperties)
		{
			offer.Proposer.Properties.Remove(prop);
			prop.Owner = offer.Recipient;
			offer.Recipient.Properties.Add(prop);
		}
		foreach (var prop in offer.RequestedProperties)
		{
			offer.Recipient.Properties.Remove(prop);
			prop.Owner = offer.Proposer;
			offer.Proposer.Properties.Add(prop);
		}

		// Transfer Get Out of Jail Free cards
		offer.Proposer.GetOutOfJailCards -= offer.OfferedJailCards;
		offer.Recipient.GetOutOfJailCards += offer.OfferedJailCards;
		offer.Recipient.GetOutOfJailCards -= offer.RequestedJailCards;
		offer.Proposer.GetOutOfJailCards += offer.RequestedJailCards;

		OnMoneyChanged?.Invoke(offer.Proposer, offer.Proposer.Money);
		OnMoneyChanged?.Invoke(offer.Recipient, offer.Recipient.Money);
		OnGameLog?.Invoke($"Trade completed between {offer.Proposer.Name} and {offer.Recipient.Name}.");
		return true;
	}

	//resolves a jailed players choice from JailChoiceModal
	//GODOT UI: wire JailChoiceModal buttons to PayBail, UseCard, or RollForDoubles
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
				//paying bail transitions to a standard roll -- which allows a doubles bonus roll
				RollAndMove();
				break;

			case JailChoice.UseCard:
				if (player.GetOutOfJailCards <= 0) return;
				player.GetOutOfJailCards--;
				player.ReleaseFromJail();
				//return used get out of jail free card to the bottom of the chance deck
				_chanceDeck.Enqueue(new Card("Get Out of Jail Free", DeckType.Chance, CardEffectType.GetOutOfJailFree));
				OnGameLog?.Invoke($"{player.Name} used a Get Out of Jail Free card.");
				SetPhase(TurnPhase.WaitingForRoll);
				//using a card transitions to a standard roll, which allows a doubles bonus roll
				RollAndMove();
				break;

			case JailChoice.RollForDoubles:
				var (d1, d2) = Dice.Roll();
				OnDiceRolled?.Invoke(d1, d2);
				if (Dice.IsDoubles)
				{
					player.ReleaseFromJail();
					OnGameLog?.Invoke($"{player.Name} rolled doubles ({d1}, {d2}) to escape Jail!");
					//escaping jail via doubles moves immediately without granting an extra roll
					_rolledDoublesThisTurn = false;
					ExecuteMovement(player, Dice.Total, awardGo: true);
				}
				else
				{
					player.JailTurnsRemaining--;
					//after 3 failed attempts, player must pay $50 fine and move using that last roll
					if (player.JailTurnsRemaining <= 0)
					{
						OnGameLog?.Invoke($"{player.Name} failed 3 doubles rolls and must pay $50 fine to leave Jail.");
						player.ReleaseFromJail();
						_rolledDoublesThisTurn = false;
						ChargePlayer(player, 50, creditor: null, reason: "3rd-turn Jail fine");
						if (player.Money < 0 || !Players.Contains(player)) return;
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

	//populates and shuffles the chance and community chest decks
	//GODOT UI: you can expand these lists with the rest of your card PNGs in res://assets/cards/.
	private void InitializeDecks()
	{
		var chanceCards = new List<Card>
		{
			new Card("Advance to GO (Collect $200)", DeckType.Chance, CardEffectType.MoveToIndex, 0),
			new Card("Advance to Illinois Avenue", DeckType.Chance, CardEffectType.MoveToIndex, 24),
			new Card("Advance to St. Charles Place", DeckType.Chance, CardEffectType.MoveToIndex, 11),
			new Card("Advance to Boardwalk", DeckType.Chance, CardEffectType.MoveToIndex, 39),
			new Card("Take a trip to Reading Railroad", DeckType.Chance, CardEffectType.MoveToIndex, 5),
			new Card("Advance to nearest Railroad (Pay 2x rent)", DeckType.Chance, CardEffectType.NearestRailroad),
			new Card("Advance to nearest Railroad (Pay 2x rent)", DeckType.Chance, CardEffectType.NearestRailroad),
			new Card("Advance to nearest Utility (Roll & pay 10x if owned)", DeckType.Chance, CardEffectType.NearestUtility),
			new Card("Go Back 3 Spaces", DeckType.Chance, CardEffectType.MoveRelative, -3),
			new Card("Go directly to Jail", DeckType.Chance, CardEffectType.GoToJail),
			new Card("Get Out of Jail Free", DeckType.Chance, CardEffectType.GetOutOfJailFree),
			new Card("Bank pays you dividend of $50", DeckType.Chance, CardEffectType.CollectMoney, 50),
			new Card("Your building loan matures. Collect $150", DeckType.Chance, CardEffectType.CollectMoney, 150),
			new Card("Pay poor tax of $15", DeckType.Chance, CardEffectType.PayMoney, 15),
			new Card("You have been elected Chairman of the Board. Pay each player $50", DeckType.Chance, CardEffectType.PayEachPlayer, 50),
			new Card("General Repairs: $25/house, $100/hotel", DeckType.Chance, CardEffectType.PropertyRepairs, 25, 100)
		};

		var ccCards = new List<Card>
		{
			new Card("Advance to GO (Collect $200)", DeckType.CommunityChest, CardEffectType.MoveToIndex, 0),
			new Card("Bank error in your favor. Collect $200", DeckType.CommunityChest, CardEffectType.CollectMoney, 200),
			new Card("Doctor's fee. Pay $50", DeckType.CommunityChest, CardEffectType.PayMoney, 50),
			new Card("From sale of stock you get $45", DeckType.CommunityChest, CardEffectType.CollectMoney, 50),
			new Card("Get Out of Jail Free", DeckType.CommunityChest, CardEffectType.GetOutOfJailFree),
			new Card("Go directly to Jail", DeckType.CommunityChest, CardEffectType.GoToJail),
			new Card("Collect $50 from every player (Grand Opera Night)", DeckType.CommunityChest, CardEffectType.CollectFromEachPlayer, 50),
			new Card("Holiday fund matures. Receive $100", DeckType.CommunityChest, CardEffectType.CollectMoney, 100),
			new Card("Income tax refund. Collect $20", DeckType.CommunityChest, CardEffectType.CollectMoney, 20),
			new Card("From sale of stock you get $45", DeckType.CommunityChest, CardEffectType.CollectFromEachPlayer, 10),
			new Card("Life insurance matures. Collect $100", DeckType.CommunityChest, CardEffectType.CollectMoney, 100),
			new Card("Pay hospital fees of $100", DeckType.CommunityChest, CardEffectType.PayMoney, 100),
			new Card("Receive $25 consultancy fee", DeckType.CommunityChest, CardEffectType.CollectMoney, 25),
			new Card("Street repairs: $40/house, $115/hotel", DeckType.CommunityChest, CardEffectType.PropertyRepairs, 40, 115),
			new Card("You have won second prize in a beauty contest. Collect $10", DeckType.CommunityChest, CardEffectType.CollectMoney, 10),
			new Card("You inherit $100", DeckType.CommunityChest, CardEffectType.CollectMoney, 100)
		};

		//shuffle each deck at game start by using a random sort key
		_chanceDeck = new Queue<Card>(chanceCards.OrderBy(_ => _rng.Next()));
		_communityChestDeck = new Queue<Card>(ccCards.OrderBy(_ => _rng.Next()));
	}

	//draws the card from the specified deck -- activates OnCardDrawn for UI display and applies its effect
	private void DrawAndExecuteCard(Player player, DeckType deckType)
	{
		var deck = deckType == DeckType.Chance ? _chanceDeck : _communityChestDeck;
		Card card = deck.Dequeue();

		//get out of jail free card stays with the player until used or until the player goes bankrupt
		if (card.Effect != CardEffectType.GetOutOfJailFree)
		{
			deck.Enqueue(card);
		}

		OnCardPresented?.Invoke(deckType, card);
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

			//wrap backward movement safely around the 40 tile board - no go space money moving backward
			case CardEffectType.MoveRelative:
				int newPos = (player.Position + card.Value + 40) % 40;
				player.Position = newPos;
				Tile landed = Board.GetSquareAt(newPos);
				OnTokenTravel?.Invoke(player, newPos, card.Value);
				OnPlayerMoved?.Invoke(player, newPos, landed);
				HandleTileAction(player, landed);
				break;

			case CardEffectType.NearestRailroad:
				int[] railroads = { 5, 15, 25, 35 };
				int nextRr = railroads.FirstOrDefault(r => r > player.Position);
				if (nextRr == 0) nextRr = 5; //wrap past GO to reading railroad
				int rrSpaces = (nextRr - player.Position + 40) % 40;
				bool passedGoRr = player.Move(rrSpaces, 40);
				if (passedGoRr)
				{
					player.AdjustMoney(200);
					OnMoneyChanged?.Invoke(player, player.Money);
					OnGameLog?.Invoke($"{player.Name} passed GO and collected $200!");
				}
				Tile rrTile = Board.GetSquareAt(player.Position);
				OnTokenTravel?.Invoke(player, player.Position, rrSpaces);
				OnPlayerMoved?.Invoke(player, player.Position, rrTile);
				//card rule - if owned, pay twice the normal railroad rent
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
				OnTokenTravel?.Invoke(player, player.Position, utilSpaces);
				var (u1, u2) = Dice.Roll();
				OnDiceRolled?.Invoke(u1, u2);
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

			case CardEffectType.PayEachPlayer:
				foreach (var other in Players.Where(p => p != player).ToList())
				{
					if (player.Money < 0 || !Players.Contains(player)) break;
					ChargePlayer(player, card.Value, creditor: other, reason: card.Description);
				}
				if (player.Money >= 0 && Players.Contains(player)) CompleteActionAndCheckTurn();
				break;

			case CardEffectType.CollectFromEachPlayer:
				foreach (var other in Players.Where(p => p != player).ToList())
				{
					ChargePlayer(other, card.Value, creditor: player, reason: card.Description);
				}
				if (Players.Contains(player)) CompleteActionAndCheckTurn();
				break;
		}
	}

	//deducts amount from debtor, optionally pays creditor (null=bank), and triggers bankruptcy if below $0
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

	//transfer or unowns a bankrupt players properties, returns jail cards, removes the player and advances play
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
				//bankrupt to the bank: properties become unowned again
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

		//keep CurrentPlayerIndex pointing to the right player after removing an entry from Players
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
