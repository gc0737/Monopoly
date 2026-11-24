using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

//selects whether the game runs with human players taking turns one-by-one or 1 human vs 3 ai bots
public enum GameSetupMode
{
    Multiplayer, //2-4 people playing locally
    SinglePlayer //1 person vs 3 bots
}

//bridges gameManager (C# game rules) and boardController (2D visuals)
public partial class GameController : Node
{
    //active setup mode; defaults to SinglePlayer (1 human vs 3 bots)
    [Export] public GameSetupMode SetupMode = GameSetupMode.SinglePlayer;
    //# of human players (2-4) when used is set to multiplayer
    [Export(PropertyHint.Range, "2,4,1")] public int HumanPlayerCount = 2;
    //delay in seconds before a bot takes its next step so human players can follow the action
    [Export] public float BotActionDelaySeconds = 0.65f;
    //reference to BoardController (handles corner lerp, HopToken, and dice animation)
    [Export] public BoardController BoardView;

    //main turn action buttons in godot UI
    [Export] public Button EndTurnButton;
    //popup modal panels toggled by TurnPhase (godot UI: make these Control/PanelContainer nodes)
    [Export] public Control BuyPropertyModal;
    [Export] public Control JailChoiceModal;
    [Export] public Control AuctionModal;

    //authoritative rules engine
    private GameManager _game;

    //prevents overlapping timers if multiple events activate close together on a bots turn
    private bool _isBotActionScheduled = false;
    //tracks the player index whose hop animation is currently running in BoardView
    private int _animatingPlayerIndex = -1;

    //initializes players, creates GameManager, spawns tokens, wires events/buttons and syncs initial UI
    public override void _Ready()
    {
        var players = BuildPlayers();
        _game = new GameManager(players);

        //subscribe to GameManager events to upload modals, board visuals, & logs
        _game.OnAuctionStarted += HandleAuctionStarted;
        _game.OnPhaseChanged += HandlePhaseChanged;
        _game.OnPlayerMoved += HandlePlayerMoved;
        _game.OnUnownedPropertyLanded += HandleUnownedProperty;
        //NOTE: also display 'msg' in an on-screen richtextlabel/label log not just GD.Print
        _game.OnGameLog += msg => GD.Print(msg);

        //hook EndTurnButton to GameManager.EndTurn()
        if (EndTurnButton != null)
            EndTurnButton.Pressed += () => _game.EndTurn();

        //sync initial button/modal visibility with the starting turnPhase 
        HandlePhaseChanged(_game.CurrentPhase);
    }

    //builds the player roster according to SetupMode (1 human + 3 ai bots vs 2-4 humans)
    private List<Player> BuildPlayers()
    {
        var list = new List<Player>();

        if (SetupMode == GameSetupMode.SinglePlayer)
        {
            list.Add(new Player("p1", "Player 1", isBot: false));
            list.Add(new Player("bot1", "Bot 1", isBot: true));
            list.Add(new Player("bot2", "Bot 2", isBot: true));
            list.Add(new Player("bot3", "Bot 3", isBot: true));
        }
        else
        {
            //clamp human player count between 2 and 4 so turn rotation always has valid players 
            int count = Math.Clamp(HumanPlayerCount, 2, 4);
            for (int i = 1; i <= count; i++)
            {
                list.Add(new Player($"p{i}", $"Player {i}", isBot: false));
            }
        }

        return list;
    }

    //helper indicating whether the active player is an AI bot
    private bool IsCurrentPlayerBot => _game?.CurrentPlayer != null && _game.CurrentPlayer.IsBot;

    //shows/hides modals and toggles EndTurnButton based on TurnPhase & whether player is human or bot
    private void HandlePhaseChanged(TurnPhase phase)
    {
        bool humanTurn = !IsCurrentPlayerBot;

        if (EndTurnButton != null)
            EndTurnButton.Disabled = !humanTurn || phase != TurnPhase.TurnComplete;

        if (BuyPropertyModal != null)
            BuyPropertyModal.Visible = humanTurn && phase == TurnPhase.AwaitingPropertyDecision;

        if (JailChoiceModal != null)
            JailChoiceModal.Visible = humanTurn && phase == TurnPhase.AwaitingJailChoice;

        if (AuctionModal != null)
            AuctionModal.Visible = humanTurn && phase == TurnPhase.AwaitingAuction;

        //if a bot owns the current phase, schedule its next automated decision
        if (IsCurrentPlayerBot)
        {
            ScheduleBotStep();
        }
    }

    //moves the players token on the board and refreshes house/hotel markers whenever a player moves.
    private void HandlePlayerMoved(Player player, int boardIndex, Tile tile)
    {
        GD.Print($"{player.Name} moved to space {boardIndex} ({tile.Name}).");
    }

    //schedules bot decision if a bot landed on an unowned property; human UI reads _game.PendingProperty
    private void HandleUnownedProperty(Player player, PropertyTile property)
    {
        if (player.IsBot)
        {
            ScheduleBotStep();
        }
    }

    //schedules bot auction bid/pass if an auction starts during a bots turn
    private void HandleAuctionStarted(PropertyTile property)
    {
        if (IsCurrentPlayerBot)
        {
            ScheduleBotStep();
        }
    }

    //starts a short SceneTreeTimer before executing a bot action so movements & phase changes are readable
    private void ScheduleBotStep()
    {
        if (_isBotActionScheduled) return;
        _isBotActionScheduled = true;

        var timer = GetTree().CreateTimer(BotActionDelaySeconds);
        timer.Timeout += ExecuteBotStep;
    }

    //executes one automated decision for the current bot based on GameManager.CurrentPhase
    private void ExecuteBotStep()
    {
        _isBotActionScheduled = false;
        if (_game == null || !IsCurrentPlayerBot) return;

        Player bot = _game.CurrentPlayer;

        switch (_game.CurrentPhase)
        {
            case TurnPhase.WaitingForRoll:
                //triggers roll through GameManager; if you want the bot to press BoardViews RollButton in game.tscn call BoardView.RollButton?.EmitSignal(BaseButton.SignalName.Pressed)
                _game.RollAndMove();
                break;

            case TurnPhase.AwaitingJailChoice:
                //prefer free escape card first, pay bail if comfortably funded, or try rolling doubles
                if (bot.GetOutOfJailCards > 0)
                    _game.ProcessJailChoice(JailChoice.UseCard);
                else if (bot.Money > 300)
                    _game.ProcessJailChoice(JailChoice.PayBail);
                else
                    _game.ProcessJailChoice(JailChoice.RollForDoubles);
                break;

            case TurnPhase.AwaitingPropertyDecision:
                //keep  a smaller cash reserve if buying completes a color set, otherwise keep a $150 cushion 
                PropertyTile prop = _game.PendingProperty;
                bool completesSet = prop != null && WouldCompleteSet(bot, prop);
                int reserveNeeded = completesSet ? 75 : 150;
                bool shouldBuy = prop != null && (bot.Money - prop.Price) >= reserveNeeded;
                _game.ResolvePropertyDecision(shouldBuy);
                break;

            case TurnPhase.AwaitingAuction:
                //bid up to 85% of property price while keeping at least $100; otherwise pass
                PropertyTile auctionProp = _game.PendingProperty;
                if (auctionProp != null && bot.Money > 200)
                {
                    int maxBid = (int)(auctionProp.Price * 0.85);
                    int bid = Math.Min(maxBid, bot.Money - 100);
                    if (bid >= 10)
                    {
                        _game.FinalizeAuction(bot, auctionProp, bid);
                        return;
                    }
                }
                _game.FinalizeAuction(null, auctionProp, 0);
                break;

            case TurnPhase.TurnComplete:
                //build houses on owned monopolies when affordable, then end the bots turn
                TryBotBuildHouses(bot);
                _game.EndTurn();
                break;
        }
    }

    //returns true if buying the 'candidate' would give 'bot' every property in that color group
    private bool WouldCompleteSet(Player bot, PropertyTile candidate)
    {
        if (candidate.Type != TileType.Property) return false;
        var group = _game.Board.GetPropertiesByColor(candidate.Color);
        return group.All(p => p == candidate || p.Owner == bot);
    }

    //builds houses evenly across color groups where 'bot' holds a monopoly & maintains a $200 cash buffer
    private void TryBotBuildHouses(Player bot)
    {
        foreach (ColorGroup group in Enum.GetValues(typeof(ColorGroup)))
        {
            if (!_game.PlayerHasMonopoly(bot, group)) continue;

            var props = _game.Board.GetPropertiesByColor(group);
            foreach (var prop in props.OrderBy(p => p.Houses))
            {
                if (bot.Money - prop.HouseCost >= 200)
                {
                    _game.BuildHouse(bot, prop);
                }
            }
        }
    }
}