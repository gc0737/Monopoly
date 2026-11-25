/*using Godot;
using System.Collections.Generic;

//godot 2d visual controller for the monopoly board, player tokens, buildings and property art
//attach this script to a node2D in game.tscn and assign exported nodes/textures in the inspector
public partial class BoardController : Node2D
{
    //sprite 2d displaying the main monopoly board graphic
    [Export] public Sprite2D BoardSprite;
    //parent node holding 40 marker2d children in clockwise order
    //NOTE: add 40 Marker2D children here, one on each board space in index order
    [Export] public Node BoardSpacesContainer;
    //container node where houses and hotel marker sprites are dynamically spawned
    [Export] public Node BuildingsContainer;
    //optional override texture for the board; defaults to monopoly_board1.png if left unassigned
    [Export] public Texture2D BoardTexture;
    //sprite texture used for each house (1-4 on a property)
    [Export] public Texture2D HouseMarkerTexture;
    //sprite texture used for a hotel(5 on a property)
    [Export] public Texture2D HotelMarkerTexture;
    
    //up to 4 player token textures 
    [Export] public Texture2D[] PlayerTokenTextures = new Texture2D[4];
    //maps each Player.Id to its spawned Node2D token on the board
    private readonly Dictionary<string, Node2D> _playerTokens = new();
    //caches loaded property card Texture2Ds by property name so we don't reload from disk repeatedly
    private readonly Dictionary<string, Texture2D> _propertyCardCache = new();
    //tracks currently spawned house/hotel sprite nodes so RefreshBuildings can clear & redraw them
    private readonly List<Node2D> _spawnedBuildings = new();
    
    //loads default textures from res://assets/ if they were not explicitly assigned in the Inspector
    public override void _Ready()
    {
        //apply explicit BoardTexture if provided, otherwise fall back to the default board art
        if (BoardSprite != null && BoardTexture != null)
        {
            BoardSprite.Texture = BoardTexture;
        }
        else if (BoardSprite != null)
        {
            //uses monopoly_board1.png under res://assets/board/
            BoardSprite.Texture = ResourceLoader.Load<Texture2D>("res://assets/board/monopoly_board1.png");
        }

        //load house and hotel marker art if not set in the Inspector
        HouseMarkerTexture ??= ResourceLoader.Load<Texture2D>("res://assets/pieces/house/house_marker.png");
        HotelMarkerTexture ??= ResourceLoader.Load<Texture2D>("res://assets/pieces/hotel/hotel_marker.png");

        //load player from token sprite 1-4 if any slot is null
        for (int i = 0; i < 4; i++)
        {
            PlayerTokenTextures[i] ??= ResourceLoader.Load<Texture2D>($"res://assets/pieces/tokens/token_{i + 1}.png");
        }
    }

    //creates a visual token node for each player and places it at their starting board position
    //call this once after creating GameManager in GameController._Ready()
    public void SpawnPlayerTokens(IEnumerable<Player> players)
    {
        ClearPlayerTokens();

        int index = 0;
        foreach (var player in players)
        {
            //wrap sprite2d in a node2d root so global_position tweens smoothly without scaling issues
            var tokenRoot = new Node2D { Name = $"Token_{player.Id}" };
            var sprite = new Sprite2D();

            if (index < PlayerTokenTextures.Length && PlayerTokenTextures[index] != null)
            {
                sprite.Texture = PlayerTokenTextures[index];
            }

            tokenRoot.AddChild(sprite);
            AddChild(tokenRoot);

            //offset tokens slightly by player index so multiple pieces on the same tile remain visible
            Vector2 startPos = GetSpacePosition(player.Position) + GetTokenOffset(index);
            tokenRoot.GlobalPosition = startPos;

            _playerTokens[player.Id] = tokenRoot;
            index++;
        }
    }

    //remove all existing player token nodes from the scene tree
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

    //smoothly tweens 'player's token to the Marker2D position for boardIndex (0-39)
    //NOTE: adjust the 0.35f duration for easing if you want faster movement
    public void MovePlayerToken(Player player, int boardIndex)
    {
        if (!_playerTokens.TryGetValue(player.Id, out Node2D token)) return;

        //determine this players slot index so their token keeps its consistent corner offset on the tile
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

    //rebuilds house (1-4) and hotel (5) markers across all 40 board spaces from current Board state
    //call this after building houses/hotels or when bankruptcy clears bulidings
    public void RefreshBuildings(Board board)
    {
        //clear old markers before spawning new ones from the authoritative Board model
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

            //houses == 5 represents a single hotel marker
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
                //spawn individual house sprites side by side for 1-4 houses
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

    //resolves and caches the property card in texture2d for 'property' from res://assets/cards/property cards/
    //NOTE: assign the returned Texture2D to a TextureRect inside BuyPropertyModal or AuctionModal
    public Texture2D GetPropertyCardTexture(PropertyTile property)
    {
        if (property == null) return null;
        if (_propertyCardCache.TryGetValue(property.Name, out Texture2D cached)) return cached;

        //map color group enum to the matching subfolder under res://assets/cards/property cards/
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

        //match exact filenames in res://assets/cards/property cards/ (including mixed cases and typos in filename)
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

    //returns the global position of the Marker2D child at 'boardIndex' inside BoardSpacesContainer
    private Vector2 GetSpacePosition(int boardIndex)
    {
        if (BoardSpacesContainer == null || BoardSpacesContainer.GetChildCount() == 0)
            return Vector2.Zero;

        int clamped = System.Math.Clamp(boardIndex, 0, BoardSpacesContainer.GetChildCount() - 1);
        return BoardSpacesContainer.GetChild<Node2D>(clamped).GlobalPosition;
    }

    //provides small x/y offsets for up to 4 players so tokens don't sit directly on top of one another
    private static Vector2 GetTokenOffset(int slotIndex) => slotIndex switch
    {
        0 => new Vector2(-10, -10),
        1 => new Vector2(10, -10),
        2 => new Vector2(-10, 10),
        _ => new Vector2(10, 10)
    };
}
*/