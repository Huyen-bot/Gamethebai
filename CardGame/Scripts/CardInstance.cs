using System.Collections.Generic;

// GĐ2: dữ liệu động trong trận
public class CardInstance
{
    public CardData data;
    public int attack, health;
    public bool canAttack;
    public CardInstance(CardData d) { data = d; attack = d.attack; health = d.health; }
}

public class Player
{
    public int hp = 20, mana, maxMana, fatigue;
    public List<CardInstance> deck = new List<CardInstance>();
    public List<CardInstance> hand = new List<CardInstance>();
    public List<CardInstance> board = new List<CardInstance>();
    public List<CardInstance> graveyard = new List<CardInstance>();
}
