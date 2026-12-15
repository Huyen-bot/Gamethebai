using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public enum TurnState { StartGame, PlayerTurnStart, PlayerAction, EnemyTurn, EndGame }

// GĐ5: State Machine điều khiển trận đấu. Gắn script này vào 1 GameObject trống.
public class GameManager : MonoBehaviour
{
    [Tooltip("Để trống sẽ dùng bộ bài mẫu")]
    public List<CardData> deckCards = new List<CardData>();

    public RectTransform Root { get; private set; }
    public RectTransform PlayZone { get; private set; }
    public bool PlayerCanAct => state == TurnState.PlayerAction;

    TurnState state;
    Player me, bot;
    CardInstance attacker;
    Font font;
    AudioSource audioSource;
    RectTransform handArea, myBoard, botBoard;
    Text myInfo, botInfo, message;
    GameObject endPanel;
    RectTransform myBar, botBar;
    GameObject menuPanel, helpPanel;
    Text titleText, endTitle, endSub;
    Text[] endVal = new Text[3];
    Image endCard;
    Outline endOutline;
    RectTransform confettiRoot;
    int turnCount;

    void Start()
    {
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        audioSource = gameObject.AddComponent<AudioSource>();
        if (deckCards.Count == 0) CreateSampleCards();
        BuildUI();
        ShowMenu();
    }

    void CreateSampleCards()
    {
        Minion("Lính mới", 1, 1, 2);
        Minion("Sói rừng", 2, 3, 2);
        Minion("Hiệp sĩ", 3, 3, 4);
        Minion("Người đá", 4, 3, 7);
        Minion("Rồng lửa", 6, 7, 6);
        Minion("Pháp sư", 3, 2, 3, Effect<DrawCardEffect>(1));
        Spell("Cầu lửa", 4, Effect<DamageEffect>(6));
        Spell("Tia sét", 1, Effect<DamageEffect>(2));
        Spell("Hồi phục", 2, Effect<HealEffect>(5));
        Spell("Tri thức", 3, Effect<DrawCardEffect>(2));
    }

    CardEffect Effect<T>(int amount) where T : CardEffect
    {
        var e = ScriptableObject.CreateInstance<T>();
        e.amount = amount;
        return e;
    }

    CardData Spell(string n, int cost, CardEffect effect)
    {
        var c = ScriptableObject.CreateInstance<CardData>();
        c.cardName = n; c.cost = cost; c.isMinion = false;
        c.effects.Add(effect);
        deckCards.Add(c);
        return c;
    }

    void Minion(string n, int cost, int atk, int hp, CardEffect effect = null)
    {
        var c = Spell(n, cost, effect);
        c.isMinion = true; c.attack = atk; c.health = hp;
        if (effect == null) c.effects.Clear();
    }

    // ---------- Vòng lặp trận đấu ----------
    void StartGame()
    {
        StopAllCoroutines();
        Root.anchoredPosition = Vector2.zero;
        endPanel.SetActive(false);
        menuPanel.SetActive(false);
        ClearConfetti();
        turnCount = 0;
        state = TurnState.StartGame;
        me = NewPlayer(); bot = NewPlayer();
        for (int i = 0; i < 3; i++) { Draw(me); Draw(bot); }
        BeginPlayerTurn();
    }

    Player NewPlayer()
    {
        var p = new Player();
        foreach (var d in deckCards) { p.deck.Add(new CardInstance(d)); p.deck.Add(new CardInstance(d)); }
        for (int i = p.deck.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (p.deck[i], p.deck[j]) = (p.deck[j], p.deck[i]);
        }
        return p;
    }

    void BeginTurn(Player p)
    {
        p.maxMana = Mathf.Min(10, p.maxMana + 1);
        p.mana = p.maxMana;
        foreach (var m in p.board) m.canAttack = true;
        Draw(p);
    }

    void BeginPlayerTurn()
    {
        state = TurnState.PlayerTurnStart;
        attacker = null;
        turnCount++;
        BeginTurn(me);
        if (state == TurnState.EndGame) return;
        state = TurnState.PlayerAction;
        message.text = "Lượt của bạn";
        Refresh();
    }

    void EndTurn()
    {
        if (!PlayerCanAct) return;
        attacker = null;
        StartCoroutine(EnemyTurn());
    }

    IEnumerator EnemyTurn()
    {
        state = TurnState.EnemyTurn;
        message.text = "Lượt của máy...";
        BeginTurn(bot);
        Refresh();
        yield return new WaitForSeconds(0.8f);

        // AI: đánh lá đắt nhất đủ mana
        while (state == TurnState.EnemyTurn)
        {
            CardInstance best = null;
            foreach (var c in bot.hand)
                if (CanPlay(bot, c) && (best == null || c.data.cost > best.data.cost)) best = c;
            if (best == null) break;
            message.text = "Máy đánh: " + best.data.cardName;
            Play(bot, me, best);
            yield return new WaitForSeconds(0.8f);
        }
        foreach (var m in bot.board.ToArray())
        {
            if (state != TurnState.EnemyTurn) yield break;
            if (!m.canAttack) continue;
            if (me.board.Count > 0 && Random.value < 0.5f) Fight(bot, m, me, me.board[Random.Range(0, me.board.Count)]);
            else { m.canAttack = false; DamageHero(me, m.attack); }
            Refresh();
            yield return new WaitForSeconds(0.6f);
        }
        if (state == TurnState.EnemyTurn) BeginPlayerTurn();
    }

    // ---------- Hành động ----------
    public void Draw(Player p)
    {
        if (p.deck.Count == 0) { DamageHero(p, ++p.fatigue); return; }
        var c = p.deck[0];
        p.deck.RemoveAt(0);
        if (p.hand.Count < 7) p.hand.Add(c); else p.graveyard.Add(c);
    }

    bool CanPlay(Player p, CardInstance c) => c.data.cost <= p.mana && (!c.data.isMinion || p.board.Count < 5);

    void Play(Player owner, Player enemy, CardInstance c)
    {
        owner.mana -= c.data.cost;
        owner.hand.Remove(c);
        if (c.data.isMinion) owner.board.Add(c); else owner.graveyard.Add(c);
        Beep(440);
        foreach (var e in c.data.effects) e.Apply(this, owner, enemy);
        Refresh();
    }

    public void PlayerPlay(CardInstance c)
    {
        if (PlayerCanAct && CanPlay(me, c)) Play(me, bot, c);
        else { message.text = "Không đủ Mana hoặc bàn đã đầy"; Refresh(); }
    }

    public void ClickMinion(CardInstance c)
    {
        if (!PlayerCanAct) return;
        if (me.board.Contains(c))
        {
            attacker = c.canAttack ? c : null;
            message.text = c.canAttack ? "Chọn mục tiêu: quái hoặc tướng địch" : "Quái này chưa thể tấn công";
        }
        else if (attacker != null && bot.board.Contains(c))
        {
            Fight(me, attacker, bot, c);
            attacker = null;
        }
        Refresh();
    }

    void AttackHero()
    {
        if (!PlayerCanAct || attacker == null) return;
        attacker.canAttack = false;
        DamageHero(bot, attacker.attack);
        attacker = null;
        Refresh();
    }

    void Fight(Player a, CardInstance x, Player b, CardInstance y)
    {
        x.canAttack = false;
        x.health -= y.attack;
        y.health -= x.attack;
        if (x.health <= 0) { a.board.Remove(x); a.graveyard.Add(x); }
        if (y.health <= 0) { b.board.Remove(y); b.graveyard.Add(y); }
        Beep(220);
    }

    public void DamageHero(Player p, int amount)
    {
        p.hp -= amount;
        Beep(150);
        if (p == me) StartCoroutine(Shake());
        if (p.hp > 0 || state == TurnState.EndGame) return;
        state = TurnState.EndGame;
        ShowResult(p == bot);
    }

    // ---------- GĐ7: hiệu ứng ----------
    IEnumerator Shake()
    {
        for (float t = 0; t < 0.25f; t += Time.deltaTime)
        {
            Root.anchoredPosition = Random.insideUnitCircle * 12;
            yield return null;
        }
        Root.anchoredPosition = Vector2.zero;
    }

    void Beep(float freq)
    {
        int n = 4410;
        var data = new float[n];
        for (int i = 0; i < n; i++) data[i] = Mathf.Sin(2 * Mathf.PI * freq * i / 44100) * 0.2f * (1 - (float)i / n);
        var clip = AudioClip.Create("beep", n, 1, 44100, false);
        clip.SetData(data, 0);
        audioSource.PlayOneShot(clip);
    }

    // ---------- GĐ3: giao diện ----------
    public Image Box(string name, Transform parent, Vector2 pos, Vector2 size, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        var img = go.GetComponent<Image>();
        img.color = color;
        img.sprite = UIArt.Rounded;
        img.type = Image.Type.Sliced;
        return img;
    }

    public Text Label(Transform parent, string content, Vector2 pos, Vector2 size, int fontSize)
    {
        var go = new GameObject("Text", typeof(RectTransform), typeof(Text), typeof(Shadow));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        var t = go.GetComponent<Text>();
        t.font = font; t.text = content; t.fontSize = fontSize;
        t.fontStyle = FontStyle.Bold;
        t.alignment = TextAnchor.MiddleCenter;
        t.color = Color.white;
        t.raycastTarget = false;
        return t;
    }

    public void Badge(Transform parent, Vector2 pos, int value, Color color)
    {
        var b = Box("Badge", parent, pos, new Vector2(50, 50), color);
        b.sprite = UIArt.Circle;
        b.type = Image.Type.Simple;
        b.gameObject.AddComponent<Outline>().effectDistance = new Vector2(2, -2);
        Label(b.transform, value.ToString(), Vector2.zero, new Vector2(50, 50), 28);
    }

    static void Anchor(Graphic g, float x, float y, Vector2 pos)
    {
        var rt = g.rectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(x, y);
        rt.anchoredPosition = pos;
    }

    RectTransform HealthBar(Transform parent, Vector2 pos, float width)
    {
        var back = Box("HpBack", parent, pos, new Vector2(width, 22), new Color(0, 0, 0, 0.6f));
        var fill = Box("HpFill", back.transform, Vector2.zero, new Vector2(width, 22), new Color(0.3f, 0.85f, 0.35f)).rectTransform;
        fill.anchorMin = fill.anchorMax = fill.pivot = new Vector2(0, 0.5f);
        fill.anchoredPosition = Vector2.zero;
        return fill;
    }

    Button MakeButton(Image img, UnityEngine.Events.UnityAction action)
    {
        var b = img.gameObject.AddComponent<Button>();
        b.onClick.AddListener(action);
        return b;
    }

    void BuildUI()
    {
        if (FindObjectOfType<EventSystem>() == null)
        {
            var es = new GameObject("EventSystem", typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
            es.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>().AssignDefaultActions();
#else
            es.AddComponent<StandaloneInputModule>();
#endif
        }
        var canvas = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvas.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

        // Nền phủ kín mọi tỉ lệ màn hình
        var bg = Box("Root", canvas.transform, Vector2.zero, Vector2.zero, new Color(0.16f, 0.32f, 0.36f));
        bg.sprite = UIArt.Gradient; bg.type = Image.Type.Simple;
        Root = bg.rectTransform;
        Root.anchorMin = Vector2.zero; Root.anchorMax = Vector2.one;

        var table = Box("PlayZone", Root, new Vector2(0, 60), new Vector2(1420, 600), new Color(0.55f, 0.38f, 0.2f, 0.45f));
        table.gameObject.AddComponent<Outline>().effectColor = new Color(1f, 0.8f, 0.4f);
        PlayZone = table.rectTransform;
        Box("Line", PlayZone, Vector2.zero, new Vector2(1340, 4), new Color(1f, 0.85f, 0.5f, 0.35f));

        botBoard = Box("BotBoard", Root, new Vector2(0, 210), Vector2.zero, Color.clear).rectTransform;
        myBoard = Box("MyBoard", Root, new Vector2(0, -85), Vector2.zero, Color.clear).rectTransform;

        var hero = Box("BotHero", Root, Vector2.zero, new Vector2(820, 120), new Color(0.55f, 0.14f, 0.18f));
        Anchor(hero, 0.5f, 1, new Vector2(0, -70));
        MakeButton(hero, AttackHero);
        botInfo = Label(hero.transform, "", new Vector2(0, 18), new Vector2(800, 70), 26);
        botBar = HealthBar(hero.transform, new Vector2(0, -35), 600);

        var mine = Box("MyPanel", Root, Vector2.zero, new Vector2(300, 250), new Color(0.08f, 0.2f, 0.42f, 0.95f));
        Anchor(mine, 0, 0, new Vector2(170, 145));
        myInfo = Label(mine.transform, "", new Vector2(0, 20), new Vector2(280, 190), 28);
        myBar = HealthBar(mine.transform, new Vector2(0, -95), 260);

        var back = Box("MenuBtn", Root, Vector2.zero, new Vector2(150, 60), new Color(0, 0, 0, 0.45f));
        Anchor(back, 0, 1, new Vector2(95, -50));
        MakeButton(back, ShowMenu);
        Label(back.transform, "MENU", Vector2.zero, new Vector2(150, 60), 24);

        message = Label(Root, "", new Vector2(0, 385), new Vector2(900, 40), 30);
        message.color = new Color(1f, 0.9f, 0.5f);

        var end = Box("EndTurn", Root, Vector2.zero, new Vector2(220, 100), new Color(0.95f, 0.6f, 0.1f));
        Anchor(end, 1, 0.5f, new Vector2(-135, 0));
        end.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(5, -7);
        MakeButton(end, EndTurn);
        Label(end.transform, "KẾT THÚC\nLƯỢT", Vector2.zero, new Vector2(220, 100), 28);

        // Tạo sau cùng để lá bài trên tay nằm trên bàn đấu
        var hand = Box("Hand", Root, Vector2.zero, Vector2.zero, Color.clear);
        Anchor(hand, 0.5f, 0, new Vector2(0, 125));
        handArea = hand.rectTransform;

        BuildResult();
        BuildMenu();
    }

    // ---------- Màn hình kết quả ----------
    void BuildResult()
    {
        var panel = Box("EndPanel", Root, Vector2.zero, Vector2.zero, new Color(0, 0, 0, 0.8f));
        panel.rectTransform.anchorMin = Vector2.zero; panel.rectTransform.anchorMax = Vector2.one;
        endPanel = panel.gameObject;

        var cf = new GameObject("Confetti", typeof(RectTransform));
        cf.transform.SetParent(panel.transform, false);
        confettiRoot = (RectTransform)cf.transform;
        confettiRoot.anchorMin = Vector2.zero; confettiRoot.anchorMax = Vector2.one;
        confettiRoot.offsetMin = confettiRoot.offsetMax = Vector2.zero;

        endCard = Box("Card", panel.transform, Vector2.zero, new Vector2(1000, 640), new Color(0.08f, 0.12f, 0.25f));
        endOutline = endCard.gameObject.AddComponent<Outline>();
        endOutline.effectDistance = new Vector2(5, -5);
        endCard.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(10, -14);
        Box("Strip", endCard.transform, new Vector2(0, 205), new Vector2(940, 130), new Color(1, 1, 1, 0.07f));

        endTitle = Label(endCard.transform, "", new Vector2(0, 225), new Vector2(940, 120), 100);
        endTitle.gameObject.AddComponent<Outline>().effectDistance = new Vector2(4, -4);
        endSub = Label(endCard.transform, "", new Vector2(0, 130), new Vector2(940, 50), 34);
        endSub.color = new Color(0.8f, 0.9f, 1f);

        string[] caps = { "SỐ LƯỢT", "MÁU CÒN LẠI", "QUÁI ĐÃ HẠ" };
        Color[] cols = { new Color(0.2f, 0.45f, 0.8f), new Color(0.8f, 0.25f, 0.25f), new Color(0.9f, 0.6f, 0.1f) };
        for (int i = 0; i < 3; i++)
        {
            var tile = Box("Tile", endCard.transform, new Vector2((i - 1) * 300, -5), new Vector2(270, 150), new Color(0, 0, 0, 0.35f));
            Box("Bar", tile.transform, new Vector2(0, 62), new Vector2(230, 8), cols[i]);
            endVal[i] = Label(tile.transform, "", new Vector2(0, 8), new Vector2(260, 80), 64);
            Label(tile.transform, caps[i], new Vector2(0, -50), new Vector2(260, 40), 24).color = new Color(0.8f, 0.85f, 0.95f);
        }

        MenuButton(endCard.transform, "CHƠI LẠI", new Vector2(-230, -215), new Color(0.2f, 0.65f, 0.3f), StartGame);
        MenuButton(endCard.transform, "VỀ MENU", new Vector2(230, -215), new Color(0.2f, 0.45f, 0.8f), ShowMenu);
        endPanel.SetActive(false);
    }

    void ClearConfetti()
    {
        foreach (Transform c in confettiRoot) Destroy(c.gameObject);
    }

    void ShowResult(bool win)
    {
        ClearConfetti();
        endPanel.SetActive(true);
        endPanel.transform.SetAsLastSibling();
        Color gold = new Color(1f, 0.85f, 0.4f), red = new Color(1f, 0.4f, 0.4f);
        endTitle.text = win ? "CHIẾN THẮNG!" : "THẤT BẠI";
        endTitle.color = win ? gold : red;
        endSub.text = win ? "Bạn đã hạ gục tướng địch!" : "Tướng của bạn đã gục ngã... thử lại nhé!";
        endOutline.effectColor = win ? gold : new Color(0.8f, 0.25f, 0.25f);
        int kills = 0;
        foreach (var c in bot.graveyard) if (c.data.isMinion) kills++;
        endVal[0].text = turnCount.ToString();
        endVal[1].text = Mathf.Max(0, me.hp).ToString();
        endVal[2].text = kills.ToString();
        StartCoroutine(ResultAnim(win));
    }

    IEnumerator ResultAnim(bool win)
    {
        float w = Mathf.Max(960, confettiRoot.rect.width / 2), h = Mathf.Max(540, confettiRoot.rect.height / 2);
        Color[] cols = { new Color(1f, 0.85f, 0.3f), new Color(0.4f, 0.8f, 1f), new Color(1f, 0.45f, 0.6f), new Color(0.5f, 1f, 0.5f) };
        int n = win ? 90 : 0;
        var pieces = new RectTransform[n];
        var speed = new float[n];
        var spin = new float[n];
        for (int i = 0; i < n; i++)
        {
            var p = Box("c", confettiRoot, new Vector2(Random.Range(-w, w), Random.Range(-h, h + 200)),
                new Vector2(Random.Range(10, 18), Random.Range(16, 28)), cols[Random.Range(0, cols.Length)]);
            p.sprite = null; p.raycastTarget = false;
            pieces[i] = p.rectTransform;
            speed[i] = Random.Range(120, 300);
            spin[i] = Random.Range(-240, 240);
        }
        float t = 0;
        while (endPanel.activeSelf)
        {
            t += Time.deltaTime;
            float k = Mathf.Min(1, t / 0.45f) - 1;
            float ease = 1 + 2.70158f * k * k * k + 1.70158f * k * k;
            endCard.transform.localScale = Vector3.one * Mathf.LerpUnclamped(0.5f, 1, ease);
            endTitle.transform.localScale = Vector3.one * (1f + (win ? 0.05f : 0.02f) * Mathf.Sin(t * 4f));
            for (int i = 0; i < n; i++)
            {
                var pos = pieces[i].anchoredPosition;
                pos.y -= speed[i] * Time.deltaTime;
                pos.x += Mathf.Sin(t * 2f + i) * 40f * Time.deltaTime;
                if (pos.y < -h - 40) pos.y = h + 40;
                pieces[i].anchoredPosition = pos;
                pieces[i].Rotate(0, 0, spin[i] * Time.deltaTime);
            }
            yield return null;
        }
    }

    // ---------- Màn hình mở đầu ----------
    void ShowMenu()
    {
        StopAllCoroutines();
        state = TurnState.EndGame;
        Root.anchoredPosition = Vector2.zero;
        helpPanel.SetActive(false);
        endPanel.SetActive(false);
        ClearConfetti();
        menuPanel.SetActive(true);
        menuPanel.transform.SetAsLastSibling();
    }

    Image MenuButton(Transform parent, string text, Vector2 pos, Color color, UnityEngine.Events.UnityAction action)
    {
        var b = Box(text, parent, pos, new Vector2(420, 90), color);
        b.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(5, -7);
        var btn = MakeButton(b, action);
        var cb = btn.colors;
        cb.highlightedColor = new Color(1.15f, 1.15f, 1.15f);
        cb.pressedColor = new Color(0.8f, 0.8f, 0.8f);
        btn.colors = cb;
        Label(b.transform, text, Vector2.zero, new Vector2(420, 90), 36);
        return b;
    }

    void BuildMenu()
    {
        var m = Box("MenuPanel", Root, Vector2.zero, Vector2.zero, new Color(0.07f, 0.1f, 0.2f));
        m.sprite = UIArt.Gradient; m.type = Image.Type.Simple;
        m.rectTransform.anchorMin = Vector2.zero; m.rectTransform.anchorMax = Vector2.one;
        menuPanel = m.gameObject;

        // Lá bài trang trí
        for (int i = 0; i < 3; i++)
        {
            float s = i - 1;
            var d = Box("Deco", m.transform, new Vector2(-520 + s * 150, -40 + Mathf.Abs(s) * -30), new Vector2(200, 290), new Color(0.82f, 0.65f, 0.3f));
            d.transform.localRotation = Quaternion.Euler(0, 0, -s * 14);
            Box("In", d.transform, Vector2.zero, new Vector2(186, 276), i == 1 ? new Color(0.38f, 0.16f, 0.48f) : new Color(0.16f, 0.27f, 0.48f));
            var e = Box("Gem", d.transform, new Vector2(0, 40), new Vector2(80, 80), new Color(1, 1, 1, 0.8f));
            e.sprite = UIArt.Circle; e.type = Image.Type.Simple;
            var d2 = Box("Deco2", m.transform, new Vector2(520 - s * 150, -40 + Mathf.Abs(s) * -30), new Vector2(200, 290), new Color(0.82f, 0.65f, 0.3f));
            d2.transform.localRotation = Quaternion.Euler(0, 0, s * 14);
            Box("In", d2.transform, Vector2.zero, new Vector2(186, 276), i == 1 ? new Color(0.16f, 0.27f, 0.48f) : new Color(0.38f, 0.16f, 0.48f));
            var e2 = Box("Gem", d2.transform, new Vector2(0, 40), new Vector2(80, 80), new Color(1, 1, 1, 0.8f));
            e2.transform.localRotation = Quaternion.Euler(0, 0, 45);
        }

        titleText = Label(m.transform, "ĐẤU TRƯỜNG THẺ BÀI", new Vector2(0, 330), new Vector2(1600, 160), 110);
        titleText.color = new Color(1f, 0.85f, 0.4f);
        titleText.gameObject.AddComponent<Outline>().effectDistance = new Vector2(4, -4);
        Label(m.transform, "Dùng chiến thuật, hạ gục tướng địch!", new Vector2(0, 230), new Vector2(1200, 60), 36).color = new Color(0.8f, 0.9f, 1f);

        MenuButton(m.transform, "BẮT ĐẦU", new Vector2(0, 90), new Color(0.2f, 0.65f, 0.3f), StartGame);
        MenuButton(m.transform, "HƯỚNG DẪN", new Vector2(0, -20), new Color(0.2f, 0.45f, 0.8f), () => helpPanel.SetActive(true));
        MenuButton(m.transform, "THOÁT", new Vector2(0, -130), new Color(0.7f, 0.2f, 0.2f), QuitGame);

        var h = Box("Help", m.transform, Vector2.zero, new Vector2(1100, 700), new Color(0.05f, 0.08f, 0.15f, 0.98f));
        h.gameObject.AddComponent<Outline>().effectColor = new Color(1f, 0.8f, 0.4f);
        Label(h.transform, "HƯỚNG DẪN", new Vector2(0, 290), new Vector2(900, 80), 56).color = new Color(1f, 0.85f, 0.4f);
        var t = Label(h.transform,
            "• Mỗi lượt bạn có thêm 1 Mana (tối đa 10) và rút 1 lá bài.\n" +
            "• Kéo lá bài từ tay thả vào giữa bàn để đánh (cần đủ Mana).\n" +
            "• Quái mới ra cần chờ 1 lượt mới tấn công được.\n" +
            "• Bấm quái xanh lá của bạn, rồi bấm quái địch hoặc ô tướng máy.\n" +
            "• Phép dùng xong sẽ vào mộ bài, hiệu ứng tự kích hoạt.\n" +
            "• Tay tối đa 7 lá, bàn tối đa 5 quái.\n" +
            "• Hết bài trong bộ sẽ bị trừ máu tăng dần.\n" +
            "• Đưa máu tướng địch về 0 để chiến thắng!",
            new Vector2(0, 40), new Vector2(1000, 460), 30);
        t.alignment = TextAnchor.MiddleLeft;
        MenuButton(h.transform, "QUAY LẠI", new Vector2(0, -280), new Color(0.2f, 0.45f, 0.8f), () => helpPanel.SetActive(false));
        helpPanel = h.gameObject;
        helpPanel.SetActive(false);
    }

    void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    void Update()
    {
        if (menuPanel != null && menuPanel.activeSelf)
            titleText.transform.localScale = Vector3.one * (1f + 0.04f * Mathf.Sin(Time.time * 2f));
    }

    public void Refresh()
    {
        botInfo.text = $"MÁY  •  Máu {Mathf.Max(0, bot.hp)}  •  Mana {bot.mana}/{bot.maxMana}\nTay {bot.hand.Count}  •  Bộ {bot.deck.Count}  •  Mộ {bot.graveyard.Count}";
        myInfo.text = $"BẠN\nMáu {Mathf.Max(0, me.hp)}\nMana {me.mana}/{me.maxMana}\nBộ bài {me.deck.Count}\nMộ bài {me.graveyard.Count}";
        botBar.sizeDelta = new Vector2(600 * Mathf.Clamp01(bot.hp / 20f), 22);
        myBar.sizeDelta = new Vector2(260 * Mathf.Clamp01(me.hp / 20f), 22);
        Show(botBoard, bot.board, false);
        Show(myBoard, me.board, false);
        Show(handArea, me.hand, true);
    }

    void Show(RectTransform area, List<CardInstance> cards, bool isHand)
    {
        foreach (Transform child in area) Destroy(child.gameObject);
        for (int i = 0; i < cards.Count; i++)
        {
            var c = cards[i];
            float x = i - (cards.Count - 1) / 2f;
            Color frame = new Color(0.82f, 0.65f, 0.3f);
            if (area == myBoard && c.canAttack) frame = new Color(0.3f, 1f, 0.45f);
            if (isHand && CanPlay(me, c)) frame = new Color(0.4f, 0.95f, 1f);
            if (c == attacker) frame = new Color(1f, 0.95f, 0.2f);
            var img = Box(c.data.cardName, area, new Vector2(x * (isHand ? 165 : 215), isHand ? -x * x * 4 : 0), Vector2.zero, frame);
            if (isHand) img.transform.localRotation = Quaternion.Euler(0, 0, -x * 3);
            img.gameObject.AddComponent<CardDisplay>().Setup(this, c, isHand, frame);
        }
    }
}
