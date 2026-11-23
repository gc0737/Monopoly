using Godot;
using System.Collections.Generic;

public partial class BoardController : Node2D
{
    [Export] public Sprite2D BoardSprite;
    [Export] public Node BoardSpacesContainer;
    [Export] public Node BuildingsContainer;

    [Export] public Texture2D BoardTexture;
    [Export] public Texture2D HouseMarkerTexture;
    [Export] public Texture2D HotelMarkerTexture;

    [Export] public Texture2D[] PlayerTokenTextures = new Texture2D[4];

    private readonly Dictionary<string, Node2D> _playerTokens = new();
    private readonly Dictionary<string, Texture2D> _propertyCardCache = new();
    private readonly List<Node2D> _spawnedBuildings = new();

    public override void _Ready()
    {
        if (BoardSprite != null && BoardTexture != null)
        {
            BoardSprite.Texture = BoardTexture;
        }
        else if (BoardSprite != null)
        {
            BoardSprite.Texture = ResourceLoader.Load<Texture2D>("res://assets/board/monopoly_board1.png");
        }

        HouseMarkerTexture ??= ResourceLoader.Load<Texture2D>("res://assets/pieces/house/house_marker.png");
        HotelMarkerTexture ??= ResourceLoader.Load<Texture2D>("res://assets/pieces/hotel/hotel_marker.png");

        for (int i = 0; i < 4; i++)
        {
            PlayerTokenTextures[i] ??= ResourceLoader.Load<Texture2D>($"res://assets/pieces/tokens/token_{i + 1}.png");
        }
    }

    public void SpawnPlayerTokens(IEnumerable<Player> players)
    {
        ClearPlayerTokens();

        int index = 0;
        foreach (var player in players)
        {
            var tokenRoot = new Node2D { Name = $"Token_{player.Id}" };
            var sprite = new Sprite2D();

            if (index < PlayerTokenTextures.Length && PlayerTokenTextures[index] != null)
            {
                sprite.Texture = PlayerTokenTextures[index];
            }

            tokenRoot.AddChild(sprite);
            AddChild(tokenRoot);

            Vector2 startPos = GetSpacePosition(player.Position) + GetTokenOffset(index);
            tokenRoot.GlobalPosition = startPos;

            _playerTokens[player.Id] = tokenRoot;
            index++;
        }
    }

    public void ClearPlayerTokens()
    {
        foreach (var token in _playerTokens.Values)
        {
            if (GodotObject.IsInstanceValid(token))
            {
                token.QueueFree();
            }
        }
        _playerTokens.Clear();
    }

    public void MovePlayerToken(Player player, int boardIndex)
    {
        if (!_playerTokens.TryGetValue(player.Id, out Node2D token)) return;

        int playerSlot = 0;
        int i = 0;
        foreach (var kvp in _playerTokens)
        {
            if (kvp.Key == player.Id)
            {
                playerSlot = i;
                break;
            }
            i++;
        }

        Vector2 targetPos = GetSpacePosition(boardIndex) + GetTokenOffset(playerSlot);
        var tween = CreateTween();
        tween.TweenProperty(token, "global_position", targetPos, 0.35f)
             .SetTrans(Tween.TransitionType.Quad)
             .SetEase(Tween.EaseType.Out);
    }

    public void RefreshBuildings(Board board)
    {
        foreach (var node in _spawnedBuildings)
        {
            if (GodotObject.IsInstanceValid(node))
            {
                node.QueueFree();
            }
        }
        _spawnedBuildings.Clear();

        if (BuildingsContainer == null || BoardSpacesContainer == null) return;

        for (int pos = 0; pos < 40; pos++)
        {
            if (board.GetSquareAt(pos) is not PropertyTile prop || prop.Houses <= 0) continue;

            Vector2 basePos = GetSpacePosition(pos);

            if (prop.Houses == 5)
            {
                var hotel = new Sprite2D
                {
                    Texture = HotelMarkerTexture,
                    GlobalPosition = basePos + new Vector2(0, -14)
                };
                BuildingsContainer.AddChild(hotel);
                _spawnedBuildings.Add(hotel);
            }
            else
            {
                for (int h = 0; h < prop.Houses; h++)
                {
                    var house = new Sprite2D
                    {
                        Texture = HouseMarkerTexture,
                        GlobalPosition = basePos + new Vector2(-12 + (h * 8), -14)
                    };
                    BuildingsContainer.AddChild(house);
                    _spawnedBuildings.Add(house);
                }
            }
        }
    }

    public Texture2D GetPropertyCardTexture(PropertyTile property)
    {
        if (property == null) return null;
        if (_propertyCardCache.TryGetValue(property.Name, out Texture2D cached)) return cached;

        string folder = property.Color switch
        {
            ColorGroup.DarkBlue => "dark blue",
            ColorGroup.Green => "green",
            ColorGroup.LightBlue => "light blue",
            ColorGroup.Orange => "orange",
            ColorGroup.Railroad => "railroad",
            ColorGroup.Red => "red",
            ColorGroup.Utility => "utilities",
            ColorGroup.Yellow => "yellow",
            _ => null
        };

        if (folder == null) return null;

        string fileName = property.Name switch
        {
            "North Carolina Avenue" => "no_carolina_ave.png",
            "Pacific Avenue" => "pacfic_ave.png",
            "Pennsylvania Avenue" => "pennsylvania_ave.png",
            "Connecticut Avenue" => "Connecticut_Ave.png",
            "Oriental Avenue" => "Oriental_ave.png",
            "Vermont Avenue" => "Vermont_ave.png",
            "New York Avenue" => "new_york_ave.png",
            "St. James Place" => "st_james_place.png",
            "Tennessee Avenue" => "tennessee_ave.png",
            "B. & O. Railroad" => "b_&_o_railroad.png",
            "Pennsylvania Railroad" => "pennsylvania_r_r.png",
            "Reading Railroad" => "reading_railroad.png",
            "Short Line" => "short_line_r_r.png",
            "Illinois Avenue" => "illinois_ave.png",
            "Indiana Avenue" => "indiana_ave.png",
            "Kentucky Avenue" => "kentucky_ave.png",
            "Electric Company" => "electric_company.png",
            "Water Works" => "water_works.png",
            "Atlantic Avenue" => "atlantic_ave.png",
            "Marvin Gardens" => "marvin_gardens.png",
            "Ventnor Avenue" => "ventor_ave.png",
            _ => property.Name.ToLower().Replace(" ", "_") + ".png"
        };

        string path = $"res://assets/cards/property cards/{folder}/{fileName}";
        var tex = ResourceLoader.Exists(path) ? ResourceLoader.Load<Texture2D>(path) : null;
        if (tex != null)
        {
            _propertyCardCache[property.Name] = tex;
        }
        return tex;
    }

    private Vector2 GetSpacePosition(int boardIndex)
    {
        if (BoardSpacesContainer == null || BoardSpacesContainer.GetChildCount() == 0)
            return Vector2.Zero;

        int clamped = System.Math.Clamp(boardIndex, 0, BoardSpacesContainer.GetChildCount() - 1);
        return BoardSpacesContainer.GetChild<Node2D>(clamped).GlobalPosition;
    }

    private static Vector2 GetTokenOffset(int slotIndex) => slotIndex switch
    {
        0 => new Vector2(-10, -10),
        1 => new Vector2(10, -10),
        2 => new Vector2(-10, 10),
        _ => new Vector2(10, 10)
    };
}