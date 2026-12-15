using System.Collections.Generic;
using UnityEngine;

// GĐ2: dữ liệu gốc của lá bài. Chuột phải > Create > CardGame > Card
[CreateAssetMenu(menuName = "CardGame/Card")]
public class CardData : ScriptableObject
{
    public string cardName;
    public Sprite artwork;
    public int cost = 1;
    public bool isMinion = true;   // false = phép
    public int attack, health;
    public List<CardEffect> effects = new List<CardEffect>();
}
