using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

public enum GameSetupMode
{
    Multiplayer,
    SinglePlayer
}

public partial class GameController : Node
{
    [Export] public GameSetupMode SetupMode = GameSetupMode.SinglePlayer;
    [Export(PropertyHint.Range, "2,4,1")] public int HumanPlayerCount = 2;
    [Export] public float BotActionDelaySeconds = 0.65f;

    [Export] public Button RollButton;
    [Export] public Button EndTurnButton;
    [Export] public Control BuyPropertyModal;
    [Export] public Control JailChoiceModal;
    [Export] public Control AuctionModal;
    [Export] public BoardController BoardView;
    [Export] public TextureRect PropertyCardPreview;

    private GameManager _game;
    private bool _isBotActionScheduled = false;

    public override void _Ready()
    {
        var players = BuildPlayers();
        _game = new GameManager(players);
        BoardView?.SpawnPlayerTokens(players);

        _game.OnAuctionStarted += HandleAuctionStarted;
        _game.OnPhaseChanged += HandlePhaseChanged;
        _game.OnPlayerMoved += HandlePlayerMoved;
        _game.OnUnownedPropertyLanded += HandleUnownedProperty;
        _game.OnGameLog += msg => GD.Print(msg);

        if (RollButton != null) RollButton.Pressed += () => _game.RollAndMove();
        if (EndTurnButton != null) EndTurnButton.Pressed += () => _game.EndTurn();

        HandlePhaseChanged(_game.CurrentPhase);
    }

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
            int count = Math.Clamp(HumanPlayerCount, 2, 4);
            for (int i = 1; i <= count; i++)
            {
                list.Add(new Player($"p{i}", $"Player {i}", isBot: false));
            }
        }

        return list;
    }

    private bool IsCurrentPlayerBot => _game?.CurrentPlayer != null && _game.CurrentPlayer.IsBot;

    private void HandlePhaseChanged(TurnPhase phase)
    {
        bool humanTurn = !IsCurrentPlayerBot;

        if (RollButton != null)
            RollButton.Disabled = !humanTurn || phase != TurnPhase.WaitingForRoll;

        if (EndTurnButton != null)
            EndTurnButton.Disabled = !humanTurn || phase != TurnPhase.TurnComplete;

        if (BuyPropertyModal != null)
            BuyPropertyModal.Visible = humanTurn && phase == TurnPhase.AwaitingPropertyDecision;

        if (JailChoiceModal != null)
            JailChoiceModal.Visible = humanTurn && phase == TurnPhase.AwaitingJailChoice;

        if (AuctionModal != null)
            AuctionModal.Visible = humanTurn && phase == TurnPhase.AwaitingAuction;

        if (IsCurrentPlayerBot)
        {
            ScheduleBotStep();
        }
    }

    private void HandlePlayerMoved(Player player, int boardIndex, Tile tile)
    {
        BoardView?.MovePlayerToken(player, boardIndex);
        BoardView?.RefreshBuildings(_game.Board);
    }

    private void HandleUnownedProperty(Player player, PropertyTile property)
    {
        if (PropertyCardPreview != null && BoardView != null)
        {
            PropertyCardPreview.Texture = BoardView.GetPropertyCardTexture(property);
        }

        if (player.IsBot)
        {
            ScheduleBotStep();
        }
    }

    private void HandleAuctionStarted(PropertyTile property)
    {
        if (PropertyCardPreview != null && BoardView != null)
        {
            PropertyCardPreview.Texture = BoardView.GetPropertyCardTexture(property);
        }

        if (IsCurrentPlayerBot)
        {
            ScheduleBotStep();
        }
    }

    private void ScheduleBotStep()
    {
        if (_isBotActionScheduled) return;
        _isBotActionScheduled = true;

        var timer = GetTree().CreateTimer(BotActionDelaySeconds);
        timer.Timeout += ExecuteBotStep;
    }

    private void ExecuteBotStep()
    {
        _isBotActionScheduled = false;
        if (_game == null || !IsCurrentPlayerBot) return;

        Player bot = _game.CurrentPlayer;

        switch (_game.CurrentPhase)
        {
            case TurnPhase.WaitingForRoll:
                _game.RollAndMove();
                break;

            case TurnPhase.AwaitingJailChoice:
                if (bot.GetOutOfJailCards > 0)
                    _game.ProcessJailChoice(JailChoice.UseCard);
                else if (bot.Money > 300)
                    _game.ProcessJailChoice(JailChoice.PayBail);
                else
                    _game.ProcessJailChoice(JailChoice.RollForDoubles);
                break;

            case TurnPhase.AwaitingPropertyDecision:
                PropertyTile prop = _game.PendingProperty;
                bool completesSet = prop != null && WouldCompleteSet(bot, prop);
                int reserveNeeded = completesSet ? 75 : 150;
                bool shouldBuy = prop != null && (bot.Money - prop.Price) >= reserveNeeded;
                _game.ResolvePropertyDecision(shouldBuy);
                break;

            case TurnPhase.AwaitingAuction:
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
                TryBotBuildHouses(bot);
                _game.EndTurn();
                break;
        }
    }

    private bool WouldCompleteSet(Player bot, PropertyTile candidate)
    {
        if (candidate.Type != TileType.Property) return false;
        var group = _game.Board.GetPropertiesByColor(candidate.Color);
        return group.All(p => p == candidate || p.Owner == bot);
    }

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