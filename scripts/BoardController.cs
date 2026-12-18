using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

// Visual controller only. Never rolls the actual dice or changes game rules.
public partial class BoardController : Node2D
{
	private const int TotalSpaces = 40;

	[Export] public Godot.Collections.Array<Node2D> BoardSpaceMarkers = new();
	[Export] public Node2D GO;
	[Export] public Node2D TopLeft;
	[Export] public Node2D TopRight;
	[Export] public Node2D BottomRight;
	[Export] public Godot.Collections.Array<Node2D> Tokens = new();
	[Export] public Node2D DiceOne;
	[Export] public Node2D DiceTwo;
	[Export] public Label DiceOneResult;
	[Export] public Label DiceTwoResult;
	[Export] public Godot.Collections.Array<Texture2D> DiceFaces = new();
	[Export] public Button RollButton;
	[Export] public Label StatusLabel;
	[Export] public AcceptDialog ChancePopup;
	[Export] public Godot.Collections.Array<Label> MoneyLabels = new();
	[Export] public float HopDuration = 0.20f;
	[Export] public float HopHeight = 25f;
	[Export] public float HopPause = 0.05f;

	// Optional existing TextureRect inside the shared ChancePopup.
	[Export] public TextureRect CardImage;
	[Export] public float BotCardDisplaySeconds = 2.0f;
	// Match each description EXACTLY to GameManager.InitializeDecks().
	// The texture at each matching index is used for that card.
	[Export] public Godot.Collections.Array<string> ChanceCardDescriptions = new();
	[Export] public Godot.Collections.Array<Texture2D> ChanceCardTextures = new();
	[Export] public Godot.Collections.Array<string> CommunityCardDescriptions = new();
	[Export] public Godot.Collections.Array<Texture2D> CommunityCardTextures = new();

	[Export] public Label AmountLabel;
	[Export] public Label HousesLabel;
	[Export] public Label HotelsLabel;
	[Export] public Label PropertiesLabel;
	[Export] public TextureRect ChanceDeckNode;
	[Export] public TextureRect CommunityChestDeckNode;
	[Export] public Texture2D ChanceNormalTexture;
	[Export] public Texture2D ChanceOrangeTexture;
	[Export] public Texture2D CommunityChestNormalTexture;
	[Export] public Texture2D CommunityChestOrangeTexture;
	private DeckType? _pendingDeckClickType = null;
	private bool _deckClicked = false;
	private readonly RandomNumberGenerator _random = new();
	private readonly Dictionary<string, int> _slots = new();
	private readonly Dictionary<string, int> _visualPositions = new();
	private bool _useExactMarkers;

	public override void _Ready()
	{
		_random.Randomize();
		// Only GameController owns the Roll button and keyboard input.
		if (RollButton != null) RollButton.Disabled = true;
		if (ChancePopup != null) ChancePopup.Hide();
		ResetDeckColors();
		if (ChanceDeckNode != null) ChanceDeckNode.MoveToFront();
		if (CommunityChestDeckNode != null) CommunityChestDeckNode.MoveToFront();
	}
	private bool _singlePlayerTokenConfigured = false;
	private bool _multiplayerTokensConfigured = false;
	public bool InitializePlayers(IReadOnlyList<Player> players)
	{
		_useExactMarkers = BoardSpaceMarkers.Count == TotalSpaces;
		if (_useExactMarkers)
		{
			foreach (Node2D marker in BoardSpaceMarkers)
				if (marker == null) { _useExactMarkers = false; break; }
		}
		if (!_useExactMarkers &&
			(GO == null || TopLeft == null || TopRight == null || BottomRight == null))
		{
			GD.PushError("Assign the four corner markers or all 40 BoardSpaceMarkers.");
			return false;
		}
		if (Tokens.Count < players.Count)
		{
			GD.PushError("Assign one token in BoardController.Tokens for every player.");
			return false;
		}
		for (int i = 0; i < players.Count; i++)
		{
			if (Tokens[i] == null)
			{
				GD.PushError($"Token slot {i} is not assigned.");
				return false;
			}
		}
		if (!_singlePlayerTokenConfigured &&
	Multiplayer.MultiplayerPeer is not ENetMultiplayerPeer)
		{
			int selectedIndex = TitleController.SelectedTokenIndex;

			if (selectedIndex >= 0 && selectedIndex < Tokens.Count)
			{
				var defaultToken = Tokens[0];
				Tokens[0] = Tokens[selectedIndex];
				Tokens[selectedIndex] = defaultToken;

				_singlePlayerTokenConfigured = true;
			}
		}
		if (!_multiplayerTokensConfigured &&
	Multiplayer.MultiplayerPeer is ENetMultiplayerPeer)
		{
			var peerIds = new List<long>(
				TitleController.PlayerNames.Keys
			);

			peerIds.Sort();

			if (peerIds.Count != players.Count)
			{
				GD.PushError("Multiplayer player count mismatch.");
				return false;
			}

			var tokenOrder = new List<int>();

			foreach (long peerId in peerIds)
			{
				if (!TitleController.PlayerTokens.TryGetValue(
						peerId, out int tokenIndex) ||
					tokenIndex < 0 ||
					tokenIndex >= Tokens.Count ||
					tokenOrder.Contains(tokenIndex) ||
					Tokens[tokenIndex] == null)
				{
					GD.PushError("Invalid multiplayer token selection.");
					return false;
				}

				tokenOrder.Add(tokenIndex);

				GD.Print($"TOKEN ASSIGNMENT: " +
					$"{TitleController.PlayerNames[peerId]} " +
					$"-> Token {tokenIndex}");
			}

			for (int i = 0; i < Tokens.Count; i++)
			{
				if (!tokenOrder.Contains(i))
					tokenOrder.Add(i);
			}

			var originalTokens = Tokens.Duplicate();

			for (int i = 0; i < Tokens.Count; i++)
			{
				Tokens[i] = originalTokens[tokenOrder[i]];
			}

			_multiplayerTokensConfigured = true;
		}
		_slots.Clear();
		_visualPositions.Clear();
		for (int i = 0; i < Tokens.Count; i++)
		{
			if (Tokens[i] != null) Tokens[i].Visible = i < players.Count;
		}
		for (int i = 0; i < players.Count; i++)
		{
			Player player = players[i];
			_slots[player.Id] = i;
			_visualPositions[player.Id] = player.Position;
			Tokens[i].GlobalPosition = GetSpacePosition(player.Position);
			SetPlayerMoney(player.Id, player.Money);
		}
		for (int i = 0; i < MoneyLabels.Count; i++)
			if (MoneyLabels[i] != null) MoneyLabels[i].Visible = false;
		return true;
	}

	public void SetPlayerMoney(string playerId, int balance)
	{
		if (_slots.TryGetValue(playerId, out int slot) &&
			slot < MoneyLabels.Count && MoneyLabels[slot] != null)
			MoneyLabels[slot].Text = $"${balance}";
	}

	public void RefreshPlayerStats(Player player)
	{
		if (player == null) return;

		int houses = player.Properties.Where(p => p.Houses < 5).Sum(p => p.Houses);
		int hotels = player.Properties.Count(p => p.Houses == 5);
		int props = player.Properties.Count;

		if (AmountLabel != null)
		{
			string amountText = $"${player.Money}";
			AmountLabel.Text = amountText;

			//shrink font size when text length exceeds 5 characters (i.e., "$10000" or larger)
			int fontSize = amountText.Length > 5 ? 60 : 40;
			AmountLabel.AddThemeFontSizeOverride("font_size", fontSize);
		}
		if (HousesLabel != null) HousesLabel.Text = $"{houses}";
		if (HotelsLabel != null) HotelsLabel.Text = $"{hotels}";
		if (PropertiesLabel != null) PropertiesLabel.Text = $"{props}";
	}

	public void RemovePlayerToken(string playerId)
	{
		if (!_slots.TryGetValue(playerId, out int slot)) return;
		if (Tokens[slot] != null) Tokens[slot].Hide();
		if (slot < MoneyLabels.Count && MoneyLabels[slot] != null)
			MoneyLabels[slot].Text = "Bankrupt";
	}

	public void ShowStatus(string message)
	{
		if (StatusLabel == null) return;

		string safeMessage = message ?? "";
		StatusLabel.Text = safeMessage;
		StatusLabel.AutowrapMode = TextServer.AutowrapMode.WordSmart;
		StatusLabel.ClipContents = true;

		int fontSize = safeMessage.Length > 60 ? 11
			: safeMessage.Length > 35 ? 13
			: 15;
		StatusLabel.AddThemeFontSizeOverride("font_size", fontSize);
	}

	// A normal roll or a movement card arrives with its actual signed step count.
	// A jail transfer arrives with null, and moves directly to the destination.
	public async Task AnimatePlayerMovement(string playerId, int destination, int? steps)
	{
		if (!_slots.TryGetValue(playerId, out int slot) ||
			!_visualPositions.TryGetValue(playerId, out int current)) return;
		Node2D token = Tokens[slot];
		if (token == null) return;
		if (steps.HasValue && ((current + steps.Value) % 40 + 40) % 40 == destination)
		{
			int direction = steps.Value < 0 ? -1 : 1;
			for (int i = 0; i < Math.Abs(steps.Value); i++)
			{
				current = (current + direction + 40) % 40;
				await HopToken(token, GetSpacePosition(current));
				_visualPositions[playerId] = current;
				if (HopPause > 0)
					await ToSignal(GetTree().CreateTimer(HopPause), SceneTreeTimer.SignalName.Timeout);
			}
		}
		else
		{
			await HopToken(token, GetSpacePosition(destination));
		}
		_visualPositions[playerId] = destination;
		token.GlobalPosition = GetSpacePosition(destination);
	}

	// Only displays the card. GameManager already applied its actual effect.
	public async Task ShowCard(DeckType deckType, string description, bool isBot)
	{
		bool chance = deckType == DeckType.Chance;
		string title = chance ? "CHANCE" : "COMMUNITY CHEST";
		ShowStatus(title + ": " + description);
		SetDeckHighlight(deckType, true);
		
		await ToSignal(GetTree().CreateTimer(0.25), SceneTreeTimer.SignalName.Timeout);

		if (!isBot)
		{
			ShowStatus("Click the highlighted " + (chance ? "Chance" : "Community Chest") + " deck to draw!");
			await WaitForDeckClick(deckType);
		}
		if (ChancePopup == null)
		{
			await ToSignal(GetTree().CreateTimer(Math.Max(0.1, BotCardDisplaySeconds)), SceneTreeTimer.SignalName.Timeout);
			SetDeckHighlight(deckType, false);
			return;
		}
		if (CardImage != null)
		{
			var descriptions = chance ? ChanceCardDescriptions : CommunityCardDescriptions;
			var textures = chance ? ChanceCardTextures : CommunityCardTextures;
			CardImage.Texture = null;

			for (int i = 0; i < descriptions.Count && i < textures.Count; i++)
			{
				if (string.Equals(descriptions[i]?.Trim(), description?.Trim(), StringComparison.OrdinalIgnoreCase))
				{
					CardImage.Texture = textures[i];
					break;
				}
			}

			CardImage.Visible = CardImage.Texture != null;
		}
		ChancePopup.Title = title;
		ChancePopup.DialogText = "";
		ChancePopup.PopupCentered(new Vector2I(520, 220));
		if (isBot)
		{
			await ToSignal(GetTree().CreateTimer(Math.Max(0.1, BotCardDisplaySeconds)), SceneTreeTimer.SignalName.Timeout);
			if (ChancePopup.Visible) ChancePopup.Hide();
		}
		else
		{
			while (ChancePopup.Visible)
				await ToSignal(ChancePopup, Window.SignalName.VisibilityChanged);
		}
		SetDeckHighlight(deckType, false);
	}

	/*private Texture2D ResolveCardTexture(DeckType deckType, string description)
	{
		string path = deckType == DeckType.Chance
			? description switch
		{
			"Advance to GO (Collect $200)" => "res://assets/cards/chance cards/cards/advance_to_go.png",
			"Advance to Illinois Avenue" => "res://assets/cards/chance cards/cards/advance_to_illinois_ave.png",
			"Advance to St. Charles Place" => "res://assets/cards/chance cards/cards/st_charles_place.png",
			"Advance to Boardwalk" => "res://assets/cards/chance cards/cards/advance_to_boardwalk.png",
			"Take a trip to Reading Railroad" => "res://assets/cards/chance cards/cards/reading_railroad_pass_go.png",
			"Advance to nearest Railroad (Pay 2x rent)" => "res://assets/cards/chance cards/cards/nearest_railroad2.png",
			"Advance to nearest Railroad" => "res://assets/cards/chance cards/cards/railroad_buy_or_pay.png",
			"Advance to nearest Utility (Roll & pay 10x if owned)" => "res://assets/cards/chance cards/cards/nearest_utility.png",
			"Go Back 3 Spaces" => "res://assets/cards/chance cards/cards/back_three_spaces.png",
			"Go directly to Jail" => "res://assets/cards/chance cards/cards/jail.png",
			"Get Out of Jail Free" => "res://assets/cards/chance cards/cards/get_out_of_jail.png",
			"Bank pays you dividend of $50" => "res://assets/cards/chance cards/cards/bank_pays_you.png",
			"Your building loan matures. Collect $150" => "res://assets/cards/chance cards/cards/bulding_and_loan_matures.png",
			"Pay poor tax of $15" => "res://assets/cards/chance cards/cards/poor_tax.png",
			"You have been elected Chairman of the Board. Pay each player $50" => "res://assets/cards/chance cards/cards/pay_each_player_50.png",
			"General Repairs: $25/house, $100/hotel" => "res://assets/cards/chance cards/cards/general_repairs.png",
			_ => ""
		}
		: description switch
		{
			"Advance to GO (Collect $200)" => "res://assets/cards/community cards/cards/advance_to_go.png",
			"Bank error in your favor. Collect $200" => "res://assets/cards/community cards/cards/bank_error.png",
			"Doctor's fee. Pay $50" => "res://assets/cards/community cards/cards/doctor_fee.png",
			"From sale of stock you get $45" => "res://assets/cards/community cards/cards/sale_of_stock2.png",
			"Get Out of Jail Free" => "res://assets/cards/community cards/cards/get_out_of_jail.png",
			"Go directly to Jail" => "res://assets/cards/community cards/cards/go_to_jail.png",
			"Collect $50 from every player (Grand Opera Night)" => "res://assets/cards/community cards/cards/grand_opera.png",
			"Holiday fund matures. Receive $100" => "res://assets/cards/community cards/cards/xmas_fund.png",
			"Income tax refund. Collect $20" => "res://assets/cards/community cards/cards/tax_refund.png",
			"You get $45" => "res://assets/cards/community cards/cards/sale_of_stock.png",
			"Life insurance matures. Collect $100" => "res://assets/cards/community cards/cards/life_insurance.png",
			"Pay hospital fees of $100" => "res://assets/cards/community cards/cards/pay_hospital_bill.png",
			"Receive $25 consultancy fee" => "res://assets/cards/community cards/cards/recieve_for_services_25.png",
			"Street repairs: $40/house, $115/hotel" => "res://assets/cards/community cards/cards/street_repairs.png",
			"You have won second prize in a beauty contest. Collect $10" => "res://assets/cards/community cards/cards/beauty_contest_10.png",
			"You inherit $100" => "res://assets/cards/community cards/cards/you_inherit.png",
			_ => ""
		};

		if (string.IsNullOrEmpty(path))
			return null;

		bool exists = ResourceLoader.Exists(path);
		GD.Print($"[CardImageDebug] cardImgNull={CardImage == null}, texNull={CardImage?.Texture == null}, visible={CardImage?.Visible}, size={CardImage?.Size}, globalPos={CardImage?.GlobalPosition}");

		return exists ? GD.Load<Texture2D>(path) : null;
	} */
	// Animate the actual visible sprites, not just their parent nodes.
	// GameManager supplies the final dice values; random faces are visual only.
	public async Task AnimateDice(int die1, int die2)
	{
		GD.Print($"DICE ANIMATION STARTED: {die1} + {die2}");

		Sprite2D first = FindDiceSprite(DiceOne);
		Sprite2D second = FindDiceSprite(DiceTwo);

		if (first == null)
			GD.PushWarning("Dice One: assign its visible Sprite2D or its parent node.");
		if (second == null)
			GD.PushWarning("Dice Two: assign its visible Sprite2D or its parent node.");
		if (first != null && first == second)
		{
			GD.PushError("Dice One and Dice Two reference the same sprite. Assign two different dice.");
			second = null;
		}
		if (first == null && second == null)
		{
			UpdateDiceResults(die1, die2);
			return;
		}

		if (first != null)
			GD.Print($"Animating Dice One: {first.GetPath()} | Visible: {first.IsVisibleInTree()}");
		if (second != null)
			GD.Print($"Animating Dice Two: {second.GetPath()} | Visible: {second.IsVisibleInTree()}");

		Vector2 startOne = first?.GlobalPosition ?? Vector2.Zero;
		Vector2 startTwo = second?.GlobalPosition ?? Vector2.Zero;
		float rotationOne = first?.Rotation ?? 0f;
		float rotationTwo = second?.Rotation ?? 0f;

		// Restore the original 16-step spin, shake and face changes.
		for (int i = 0; i < 16; i++)
		{
			Tween tween = CreateTween().SetParallel(true);
			if (first != null)
			{
				SetDiceFace(DiceOne, _random.RandiRange(1, 6));
				tween.TweenProperty(first, "rotation", first.Rotation + Mathf.Pi / 3f, 0.07f);
				tween.TweenProperty(first, "global_position", startOne + new Vector2(
					_random.RandfRange(-18f, 18f), _random.RandfRange(-18f, 18f)), 0.07f);
			}
			if (second != null)
			{
				SetDiceFace(DiceTwo, _random.RandiRange(1, 6));
				tween.TweenProperty(second, "rotation", second.Rotation - Mathf.Pi / 3f, 0.07f);
				tween.TweenProperty(second, "global_position", startTwo + new Vector2(
					_random.RandfRange(-18f, 18f), _random.RandfRange(-18f, 18f)), 0.07f);
			}
			await ToSignal(tween, Tween.SignalName.Finished);
		}

		// Settle the dice back in their original positions and show the real roll.
		Tween finish = CreateTween().SetParallel(true);
		if (first != null)
		{
			finish.TweenProperty(first, "global_position", startOne, 0.15f);
			finish.TweenProperty(first, "rotation", rotationOne, 0.15f);
		}
		if (second != null)
		{
			finish.TweenProperty(second, "global_position", startTwo, 0.15f);
			finish.TweenProperty(second, "rotation", rotationTwo, 0.15f);
		}
		await ToSignal(finish, Tween.SignalName.Finished);

		SetDiceFace(DiceOne, die1);
		if (second != null) SetDiceFace(DiceTwo, die2);
		UpdateDiceResults(die1, die2);
		GD.Print($"DICE ANIMATION FINISHED: {die1} + {die2} = {die1 + die2}");
	}

	private Sprite2D FindDiceSprite(Node2D dieNode)
	{
		if (dieNode == null)
			return null;

		if (dieNode is Sprite2D direct && direct.Texture != null)
			return direct;

		// Your Sprite2D child is named "dice".
		Sprite2D sprite =
			dieNode.GetNodeOrNull<Sprite2D>("dice");

		if (sprite != null)
			return sprite;

		// Search for a child named dice.
		Node found = dieNode.FindChild(
			"dice",
			true,
			false
		);

		if (found is Sprite2D foundSprite)
			return foundSprite;

		// Prefer the same child sprite used by the original controller.
		// Only use the root sprite if no child sprite exists.
		return FindFirstSprite2D(dieNode) ?? dieNode as Sprite2D;
	}

	private Sprite2D FindFirstSprite2D(Node parent)
	{
		foreach (Node child in parent.GetChildren())
		{
			if (child is Sprite2D sprite)
				return sprite;

			Sprite2D nested =
				FindFirstSprite2D(child);

			if (nested != null)
				return nested;
		}

		return null;
	}

	private void SetDiceFace(Node2D dieNode, int value)
	{
		if (dieNode == null)
			return;

		Sprite2D sprite = FindDiceSprite(dieNode);

		if (sprite == null)
		{
			GD.PushWarning(
				"Could not find the Sprite2D inside " +
				dieNode.Name
			);
			return;
		}

		if (sprite.Texture == null)
		{
			GD.PushWarning(
				"The dice Sprite2D has no texture assigned."
			);
			return;
		}

		// Your image contains six horizontal frames.
		sprite.Hframes = 6;
		sprite.Vframes = 1;

		// Godot starts frames at zero.
		// Dice values start at one.
		sprite.Frame = Mathf.Clamp(value, 1, 6) - 1;
	}

	private void UpdateDiceResults(int die1, int die2)
	{
		if (DiceOneResult != null)
			DiceOneResult.Text = die1.ToString();

		if (DiceTwoResult != null)
			DiceTwoResult.Text = die2.ToString();
	}

	private async Task HopToken(
		Node2D token,
		Vector2 destination)
	{
		if (token == null)
			return;

		Vector2 start = token.GlobalPosition;
		Vector2 startScale = token.Scale;

		Tween tween = CreateTween();

		tween.TweenMethod(
			Callable.From<float>(progress =>
			{
				// Move between the two tile positions.
				Vector2 position =
					start.Lerp(destination, progress);

				// Create a small jumping effect.
				float arc = Mathf.Sin(progress * Mathf.Pi);
				float jump = arc * HopHeight;

				float stretch = 1f + (arc * 0.14f);
				float squash = 1f - (arc * 0.08f);
				token.Scale = new Vector2(
					startScale.X * squash,
					startScale.Y * stretch
				);

				token.GlobalPosition =
					position + Vector2.Up * jump;
			}),
			0.0f,
			1.0f,
			Math.Max(HopDuration, 0.01f)
		);

		await ToSignal(
			tween,
			Tween.SignalName.Finished
		);

		// Ensure the token finishes exactly on the tile.
		token.GlobalPosition = destination;
		token.Scale = startScale;
	}

	private Vector2 GetSpacePosition(int space)
	{
		space =
			((space % TotalSpaces) + TotalSpaces)
			% TotalSpaces;

		// Use individual markers if all 40 exist.
		if (_useExactMarkers)
		{
			return BoardSpaceMarkers[space].GlobalPosition;
		}

		// Otherwise use the four existing corners.
		//
		// Space 0  = GO
		// Space 10 = TopLeft
		// Space 20 = TopRight
		// Space 30 = BottomRight
		//
		// This preserves the existing board direction.

		if (space < 10)
		{
			return GO.GlobalPosition.Lerp(
				TopLeft.GlobalPosition,
				space / 10f
			);
		}

		if (space < 20)
		{
			return TopLeft.GlobalPosition.Lerp(
				TopRight.GlobalPosition,
				(space - 10) / 10f
			);
		}

		if (space < 30)
		{
			return TopRight.GlobalPosition.Lerp(
				BottomRight.GlobalPosition,
				(space - 20) / 10f
			);
		}

		return BottomRight.GlobalPosition.Lerp(
			GO.GlobalPosition,
			(space - 30) / 10f
		);
	}

	public void RefreshBuildings(Board board)
	{
		if (board == null) return;

		for (int i = 0; i < TotalSpaces; i++)
		{
			Tile tile = board.GetSquareAt(i);
			PropertyTile prop = tile as PropertyTile;

			if (!_useExactMarkers || i >= BoardSpaceMarkers.Count || BoardSpaceMarkers[i] == null)
				continue;

			Node2D marker = BoardSpaceMarkers[i];
			int houses = prop?.Houses ?? 0;
			bool hasHotel = houses >= 5;

			for (int h = 1; h <= 4; h++)
			{
				CanvasItem houseNode = marker.GetNodeOrNull<CanvasItem>($"House{h}");
				if (houseNode != null)
					houseNode.Visible = !hasHotel && houses >= h;
			}

			CanvasItem hotelNode = marker.GetNodeOrNull<CanvasItem>("Hotel");
			if (hotelNode != null)
				hotelNode.Visible = hasHotel;
		}
	}

	private void ResetDeckColors()
	{
		if (ChanceDeckNode != null && ChanceNormalTexture != null)
			ChanceDeckNode.Texture = ChanceNormalTexture;
		if (CommunityChestDeckNode != null && CommunityChestNormalTexture != null)
			CommunityChestDeckNode.Texture = CommunityChestNormalTexture;
	}

	private void SetDeckHighlight(DeckType deckType, bool active)
	{
		if (deckType == DeckType.Chance)
		{
			if (ChanceDeckNode != null)
			{
				Texture2D next = active ? ChanceOrangeTexture : ChanceNormalTexture;
				if (next != null) ChanceDeckNode.Texture = next;
				if (active) ChanceDeckNode.MoveToFront();
			}
		}
		else
		{
			if (CommunityChestDeckNode != null)
			{
				Texture2D next = active ? CommunityChestOrangeTexture : CommunityChestNormalTexture;
				if (next != null) CommunityChestDeckNode.Texture = next;
				if (active) CommunityChestDeckNode.MoveToFront();
			}
		}
	}

	private void OnDeckGuiInput(InputEvent @event, DeckType deckType)
	{
		if (@event is InputEventMouseButton mouseEvent &&
			mouseEvent.Pressed &&
			mouseEvent.ButtonIndex == MouseButton.Left)
		{
			GD.Print($"Clicked deck {deckType}. Pending={_pendingDeckClickType}");
			if (_pendingDeckClickType == deckType)
			{
				_deckClicked = true;
			}
		}
	}

	public override void _Input(InputEvent @event)
	{
		if (_pendingDeckClickType == null) return;

		if (@event is InputEventMouseButton mouseEvent &&
			mouseEvent.Pressed &&
			mouseEvent.ButtonIndex == MouseButton.Left)
		{
			TextureRect target = _pendingDeckClickType == DeckType.Chance
				? ChanceDeckNode
				: CommunityChestDeckNode;

			if (target != null && target.GetGlobalRect().HasPoint(mouseEvent.GlobalPosition))
			{
				GD.Print($"Clicked deck {_pendingDeckClickType} via _Input!");
				_deckClicked = true;
				GetViewport().SetInputAsHandled();
			}
		}
	}
	private async Task WaitForDeckClick(DeckType deckType)
	{
		_pendingDeckClickType = deckType;
		_deckClicked = false;

		while (!_deckClicked)
		{
			await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
		}

		_pendingDeckClickType = null;
		_deckClicked = false;
	}
}