using UnityEngine;

// GĐ6: Strategy Pattern, mỗi hiệu ứng là một module
public abstract class CardEffect : ScriptableObject
{
    public int amount = 1;
    public abstract void Apply(GameManager gm, Player owner, Player enemy);
    public abstract string Describe();
}
