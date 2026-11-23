public enum DeckType { Chance, CommunityChest }

public enum CardEffectType
{
    CollectMoney,
    PayMoney,
    MoveToIndex,
    MoveRelative,
    NearestRailroad,
    NearestUtility,
    GoToJail,
    GetOutOfJailFree,
    PropertyRepairs
}

public class Card
{
    public string Description { get; }
    public DeckType Deck { get; }
    public CardEffectType Effect { get; }
    public int Value { get; }
    public int SecondaryValue { get; }

    public Card(string description, DeckType deck, CardEffectType effect, int value = 0, int secondaryValue = 0)
    {
        Description = description;
        Deck = deck;
        Effect = effect;
        Value = value;
        SecondaryValue = secondaryValue;
    }
}