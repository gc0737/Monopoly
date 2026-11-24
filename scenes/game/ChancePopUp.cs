using Godot;
using Godot.Collections;

public partial class ChancePopup : AcceptDialog
{
	[Export]
	public TextureRect CardImage { get; set; }

	[Export]
	public Array<Texture2D> CardPictures { get; set; } = new();

	public void ShowCard(int cardIndex, string message)
	{
		if (CardImage == null)
		{
			GD.PrintErr("CardImage is not assigned!");
			return;
		}

		if (cardIndex < 0 || cardIndex >= CardPictures.Count)
		{
			GD.PrintErr("Invalid Chance card index!");
			return;
		}

		CardImage.Texture = CardPictures[cardIndex];
		DialogText = message;

		PopupCentered();
	}
}
