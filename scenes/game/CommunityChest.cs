using Godot;
using System;
using System.Collections.Generic;

public partial class CommunityChest : Node
{
    private readonly Random _random = new Random();

    private readonly string[] _cards =
    {
        "Bank error in your favor. Collect $200.",
        "Doctor's fee. Pay $50.",
        "You inherit $100.",
        "Holiday fund matures. Collect $100.",
        "Pay hospital fees of $100.",
        "Receive $50 from a friend.",
        "Pay school fees of $150.",
        "Collect $20 from every player.",
        "Go directly to GO. Collect $200.",
        "Pay a $100 fine."
    };

    public string DrawCard()
    {
        int index = _random.Next(_cards.Length);

        return _cards[index];
    }
}