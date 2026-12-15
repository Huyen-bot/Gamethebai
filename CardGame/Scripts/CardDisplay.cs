using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// GĐ3 + GĐ4: hiển thị lá bài, hover, kéo thả, bấm chọn
public class CardDisplay : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler,
    IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
{
    GameManager gm;
    CardInstance card;
    bool inHand, dragging;
    Vector2 home;
    int index;

    public void Setup(GameManager g, CardInstance c, bool hand, Color frame)
    {
        gm = g; card = c; inHand = hand;
        ((RectTransform)transform).sizeDelta = new Vector2(180, 260);
        GetComponent<Image>().color = frame;
        gameObject.AddComponent<Shadow>().effectDistance = new Vector2(6, -8);
        bool minion = c.data.isMinion;
        Color main = minion ? new Color(0.16f, 0.27f, 0.48f) : new Color(0.38f, 0.16f, 0.48f);
        gm.Box("Body", transform, Vector2.zero, new Vector2(168, 248), main);

        var art = gm.Box("Art", transform, new Vector2(0, 35), new Vector2(156, 100), Color.white);
        if (c.data.artwork != null) art.sprite = c.data.artwork;
        else
        {
            art.sprite = UIArt.Gradient;
            art.color = minion ? new Color(0.35f, 0.75f, 0.9f) : new Color(1f, 0.5f, 0.8f);
            var icon = gm.Box("Icon", art.transform, Vector2.zero, new Vector2(54, 54), new Color(1, 1, 1, 0.85f));
            if (minion) icon.transform.localRotation = Quaternion.Euler(0, 0, 45);
            else icon.sprite = UIArt.Circle;
        }

        gm.Box("Banner", transform, new Vector2(10, 105), new Vector2(140, 34), new Color(0, 0, 0, 0.55f));
        gm.Label(transform, c.data.cardName, new Vector2(10, 105), new Vector2(140, 34), 21);
        string desc = "";
        foreach (var e in c.data.effects) desc += e.Describe() + "\n";
        gm.Label(transform, desc, new Vector2(0, -50), new Vector2(156, 60), 19);

        gm.Badge(transform, new Vector2(-80, 118), c.data.cost, new Color(0.1f, 0.5f, 0.95f));
        if (minion)
        {
            gm.Badge(transform, new Vector2(-70, -110), c.attack, new Color(0.9f, 0.6f, 0.1f));
            gm.Badge(transform, new Vector2(70, -110), c.health, new Color(0.85f, 0.2f, 0.2f));
        }
    }

    public void OnPointerEnter(PointerEventData e)
    {
        if (!inHand || dragging || e.dragging) return;
        home = ((RectTransform)transform).anchoredPosition;
        index = transform.GetSiblingIndex();
        transform.SetAsLastSibling();
        transform.localScale = Vector3.one * 1.25f;
        ((RectTransform)transform).anchoredPosition = home + Vector2.up * 60;
    }

    public void OnPointerExit(PointerEventData e)
    {
        if (!inHand || dragging || transform.localScale == Vector3.one) return;
        transform.localScale = Vector3.one;
        ((RectTransform)transform).anchoredPosition = home;
        transform.SetSiblingIndex(index);
    }

    public void OnBeginDrag(PointerEventData e)
    {
        if (!inHand || !gm.PlayerCanAct) return;
        dragging = true;
        transform.SetParent(gm.Root, true);
        transform.localRotation = Quaternion.identity;
        transform.localScale = Vector3.one;
    }

    public void OnDrag(PointerEventData e)
    {
        if (dragging) transform.position = e.position;
    }

    public void OnEndDrag(PointerEventData e)
    {
        if (!dragging) return;
        dragging = false;
        bool inZone = RectTransformUtility.RectangleContainsScreenPoint(gm.PlayZone, e.position, e.pressEventCamera);
        Destroy(gameObject);
        if (inZone) gm.PlayerPlay(card); else gm.Refresh();
    }

    public void OnPointerClick(PointerEventData e)
    {
        if (!inHand) gm.ClickMinion(card);
    }
}
