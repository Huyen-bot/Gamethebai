using UnityEngine;

[CreateAssetMenu(menuName = "CardGame/Effect/Heal")]
public class HealEffect : CardEffect
{
    public override void Apply(GameManager gm, Player owner, Player enemy) => owner.hp = Mathf.Min(20, owner.hp + amount);
    public override string Describe() => "Hồi " + amount + " máu";
}
