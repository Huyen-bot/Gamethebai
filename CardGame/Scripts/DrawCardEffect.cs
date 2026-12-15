using UnityEngine;

[CreateAssetMenu(menuName = "CardGame/Effect/Draw")]
public class DrawCardEffect : CardEffect
{
    public override void Apply(GameManager gm, Player owner, Player enemy)
    {
        for (int i = 0; i < amount; i++) gm.Draw(owner);
    }
    public override string Describe() => "Rút " + amount + " lá";
}
