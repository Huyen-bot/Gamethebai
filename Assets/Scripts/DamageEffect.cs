using UnityEngine;

[CreateAssetMenu(menuName = "CardGame/Effect/Damage")]
public class DamageEffect : CardEffect
{
    public override void Apply(GameManager gm, Player owner, Player enemy) => gm.DamageHero(enemy, amount);
    public override string Describe() => "Gây " + amount + " sát thương";
}
