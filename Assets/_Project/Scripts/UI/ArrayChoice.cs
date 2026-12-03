using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// whose numbers the array turns by
public class ArrayChoice : MonoBehaviour
{
    public enum Numbers { Crew, Sonny }

    class Card
    {
        public RectTransform rect, fill;
        public CanvasGroup group;
        public Image edge;
        public Color color;
    }

    const int SortingOrder = 108;
    const float HoldSeconds = 0.9f;
    const float CardWidth = 660f, CardHeight = 520f;
    const int Dial = 45;
    const float GaugeWidth = 1100f;

    static readonly Color CrewColor = new Color(1f, 0.74f, 0.4f);
    static readonly Color SonnyColor = new Color(0.62f, 0.86f, 1f);

    static readonly string[] CrewFacts =
    {
        "Worked out by people, for Earth",
        "Checked twice, signed twice",
        "Filed 31 hours ago, before all this",
    };
    static readonly string[] SonnyFacts =
    {
        "Worked out by Sonny, for the station",
        "Checked by nobody, signed by nobody",
        "Filed 19 minutes ago",
    };

    private readonly Card[] cards = new Card[2];
    private readonly Texture2D[] dials = new Texture2D[2];
    private readonly MenuInput input = new MenuInput();
    private CanvasGroup group;
    private RectTransform gauge;
    private Image gaugeFill;
    private TextMeshProUGUI gaugeLabel, hint;
    private int selected = -1;
    private float held, openedAt;
    private bool keyFree, mouseFree;

    // autoPick answers by itself after a few seconds, for trying the endings out
    public static IEnumerator Ask(System.Action<Numbers> picked, Numbers? autoPick = null)
    {
        var choice = new GameObject("Array Choice", typeof(RectTransform)).AddComponent<ArrayChoice>();
        choice.Build();
        yield return choice.Run(picked, autoPick);
        Destroy(choice.gameObject);
    }

    void OnDestroy()
    {
        foreach (Texture2D dial in dials)
            if (dial != null) Destroy(dial);
    }

    IEnumerator Run(System.Action<Numbers> picked, Numbers? autoPick)
    {
        openedAt = Time.unscaledTime;
        input.Read(openedAt);
        while (held < HoldSeconds)
        {
            yield return null;
            if (Time.timeScale <= 0f) continue;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f), open = Time.unscaledTime - openedAt;
            group.alpha = Mathf.Clamp01(open / 0.4f);
            bool holding = autoPick.HasValue ? AutoPick((int)autoPick.Value, open) : ReadInput();
            held = holding && open > 0.5f ? held + dt : Mathf.Max(0f, held - dt * 3f);
            Show(dt, open);
        }
        Sfx.Play("Install Clunk", 1f, 0.8f);
        picked((Numbers)selected);
        for (float t = 0f; t < 0.5f; t += Time.unscaledDeltaTime)
        {
            cards[1 - selected].group.alpha = 0.3f * (1f - t / 0.5f);
            cards[selected].edge.color = Color.Lerp(Color.white, cards[selected].color, t / 0.5f);
            group.alpha = Mathf.Clamp01((0.5f - t) / 0.25f);
            yield return null;
        }
    }

    bool AutoPick(int pick, float open)
    {
        if (open > 2.5f) Select(pick);
        return open > 4f;
    }

    bool ReadInput()
    {
        input.Read(Time.unscaledTime);
        if (Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.Alpha1)) Select(0);
        if (Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.Alpha2)) Select(1);
        int over = MenuInput.Over(cards[0].rect) ? 0 : MenuInput.Over(cards[1].rect) ? 1 : -1;
        if (over >= 0 && (input.MouseMoved || input.Click) && !KeyHeld) Select(over);

        // a key still down from opening it doesn't count
        if (!KeyHeld) keyFree = true;
        if (!input.MouseHeld) mouseFree = true;
        return selected >= 0 && ((keyFree && KeyHeld) || (mouseFree && input.MouseHeld && over == selected));
    }

    static bool KeyHeld => Input.GetKey(KeyCode.E) || Input.GetKey(KeyCode.Return) || Input.GetKey(KeyCode.KeypadEnter);

    void Select(int card)
    {
        if (card == selected) return;
        selected = card;
        held = 0f;
        Sfx.Play("Dialogue Tick", 1f);
    }

    void Show(float dt, float open)
    {
        float ease = 1f - Mathf.Exp(-12f * dt);
        for (int i = 0; i < cards.Length; i++)
        {
            Card card = cards[i];
            bool mine = i == selected;
            card.group.alpha = Mathf.Lerp(card.group.alpha, mine ? 1f : selected < 0 ? 0.85f : 0.4f, ease);
            card.rect.localScale = Vector3.Lerp(card.rect.localScale, Vector3.one * (mine ? 1.04f : 1f), ease);
            card.edge.color = Color.Lerp(card.edge.color, mine ? card.color : TitleUI.Fade(card.color, 0.25f), ease);
            card.fill.anchorMax = new Vector2(mine ? Mathf.Clamp01(held / HoldSeconds) : 0f, 1f);
            card.rect.anchoredPosition = new Vector2(card.rect.anchoredPosition.x, 6f + (mine && held > 0f ? Random.Range(-2f, 2f) : 0f));
        }

        // closer and closer, never all the way: there's no time limit
        float level = 1f - 0.42f * Mathf.Exp(-open / 35f);
        float pulse = 0.5f + 0.5f * Mathf.Sin(open * Mathf.PI * 2f * Mathf.Lerp(0.8f, 2f, level));
        gaugeFill.rectTransform.anchorMax = new Vector2(Mathf.Min(level - 0.015f + 0.01f * pulse, 0.985f), 1f);
        gaugeFill.color = Color.Lerp(GameUI.Amber, GameUI.Red, 0.35f + 0.65f * pulse);
        gauge.anchoredPosition = new Vector2(Random.Range(-2f, 2f) * level, gauge.anchoredPosition.y);
        gaugeLabel.color = gaugeFill.color;
        hint.text = selected < 0 ? "[A]  [D]  OR THE MOUSE TO LOOK AT ONE" : "HOLD  [E]  OR THE MOUSE TO TURN THE ARRAY BY THESE";
    }

    void Build()
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = SortingOrder;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = GameUI.ReferenceResolution;
        scaler.matchWidthOrHeight = 0.5f;
        group = gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;

        Box("Dim", transform, new Color(0.01f, 0.015f, 0.025f, 0.82f), out RectTransform dim);
        GameUI.Fill(dim);

        TextMeshProUGUI title = GameUI.Label("Title", transform, "ARRAY HEADING", 66f, GameUI.Text, TextAlignmentOptions.Center, GameUI.Heading);
        title.characterSpacing = 16f;
        title.fontSharedMaterial = GameUI.Shadow(title.font);
        Place(title.rectTransform, 0f, 410f, 1400f, 80f);
        TextMeshProUGUI under = GameUI.Label("Under", transform, "TWO ON FILE    5.2 DEGREES APART    IT ONLY TURNS ONCE", 34f, GameUI.Dim, TextAlignmentOptions.Center, GameUI.Readout);
        under.characterSpacing = 6f;
        Place(under.rectTransform, 0f, 346f, 1400f, 44f);

        cards[0] = BuildCard(0, "THE CREW", "A", CrewColor, "214.6", "11.2", 214.6f, CrewFacts);
        cards[1] = BuildCard(1, "SONNY", "D", SonnyColor, "209.3817", "11.9042", 209.3817f, SonnyFacts);

        hint = GameUI.Label("Hint", transform, "", 36f, GameUI.Text, TextAlignmentOptions.Center, GameUI.Readout);
        hint.characterSpacing = 4f;
        Place(hint.rectTransform, 0f, -318f, 1500f, 46f);

        gauge = GameUI.NewRect("Flare", transform);
        Place(gauge, 0f, -418f, GaugeWidth, 30f);
        Image track = GameUI.Sliced("Track", gauge, GameUI.PanelSprite, Color.white);
        GameUI.Fill(track.rectTransform, -9f);
        gaugeFill = Box("Fill", gauge, GameUI.Amber, out RectTransform fillRect);
        GameUI.Anchor(fillRect, 0f, 0f, 0.6f, 1f);
        for (int i = 1; i < 20; i++)
        {
            Box("Tick", gauge, new Color(0f, 0f, 0f, 0.45f), out RectTransform tick);
            GameUI.Anchor(tick, i / 20f, 0f, i / 20f, 1f, -1.5f, 0f, -1.5f, 0f);
        }
        gaugeLabel = GameUI.Label("Label", gauge, "THE FLARE", 30f, GameUI.Amber, TextAlignmentOptions.Center, GameUI.Readout);
        gaugeLabel.characterSpacing = 10f;
        Place(gaugeLabel.rectTransform, 0f, -44f, 600f, 36f);
    }

    Card BuildCard(int index, string who, string key, Color color, string heading, string tilt, float angle, string[] facts)
    {
        var card = new Card { color = color };
        card.rect = GameUI.NewRect(who, transform);
        Place(card.rect, index == 0 ? -370f : 370f, 6f, CardWidth, CardHeight);
        card.group = card.rect.gameObject.AddComponent<CanvasGroup>();
        card.group.alpha = 0.85f;

        card.edge = Box("Edge", card.rect, TitleUI.Fade(color, 0.25f), out RectTransform edge);
        GameUI.Fill(edge);
        Box("Back", card.rect, new Color(0.035f, 0.05f, 0.07f, 1f), out RectTransform back);
        GameUI.Fill(back, 4f);

        TextMeshProUGUI name = GameUI.Label("Who", card.rect, who, 54f, color, TextAlignmentOptions.Left, GameUI.Heading);
        name.characterSpacing = 10f;
        Place(name.rectTransform, 0f, CardHeight * 0.5f - 56f, CardWidth - 72f, 64f);
        Image cap = GameUI.KeyCap(card.rect, key, 40f, out _);
        Place(cap.rectTransform, CardWidth * 0.5f - 62f, CardHeight * 0.5f - 56f, 54f, 54f);

        RawImage dial = GameUI.NewRect("Dial", card.rect).gameObject.AddComponent<RawImage>();
        dial.texture = dials[index] = DrawDial(angle, color);
        dial.raycastTarget = false;
        Place(dial.rectTransform, -CardWidth * 0.5f + 36f + Dial * 2f, 60f, Dial * 4f, Dial * 4f);
        Reading(card.rect, "HEADING", heading, color, 105f);
        Reading(card.rect, "TILT", tilt, color, 15f);

        Box("Line", card.rect, TitleUI.Fade(color, 0.3f), out RectTransform line);
        Place(line, 0f, -56f, CardWidth - 72f, 3f);
        for (int i = 0; i < facts.Length; i++)
        {
            TextMeshProUGUI fact = GameUI.Label("Fact", card.rect, facts[i], 36f, GameUI.Text, TextAlignmentOptions.Left);
            Place(fact.rectTransform, 0f, -94f - i * 48f, CardWidth - 72f, 44f);
        }

        Box("Hold", card.rect, new Color(1f, 1f, 1f, 0.06f), out RectTransform hold);
        GameUI.Anchor(hold, 0f, 0f, 1f, 0f, 4f, 4f, 4f, -18f);
        Box("Held", hold, color, out card.fill);
        GameUI.Anchor(card.fill, 0f, 0f, 0f, 1f);
        return card;
    }

    void Reading(Transform card, string label, string value, Color color, float y)
    {
        TextMeshProUGUI what = GameUI.Label(label, card, label, 28f, GameUI.Dim, TextAlignmentOptions.Left, GameUI.Readout);
        what.characterSpacing = 8f;
        Place(what.rectTransform, 120f, y + 34f, 350f, 30f);
        TextMeshProUGUI number = GameUI.Label("Value", card, value, 62f, color, TextAlignmentOptions.Left, GameUI.Readout);
        Place(number.rectTransform, 120f, y - 8f, 350f, 58f);
    }

    // the array from above, pointed where they'd have it
    static Texture2D DrawDial(float angle, Color color)
    {
        const float Middle = (Dial - 1) * 0.5f;
        float a = angle * Mathf.Deg2Rad;
        var to = new Vector2(Mathf.Sin(a), Mathf.Cos(a));
        return PixelArt.MakeTexture(Dial, Dial, (x, y) =>
        {
            var from = new Vector2(x - Middle, y - Middle);
            float away = from.magnitude;
            if (away > 22.4f) return default;
            if (away > 21.2f) return TitleUI.Fade(color, 0.75f);
            float turn = Mathf.Repeat(Mathf.Atan2(from.x, from.y) * Mathf.Rad2Deg + 7.5f, 15f) - 7.5f;
            if (away > 17.5f && Mathf.Abs(turn) * Mathf.Deg2Rad * away < 0.6f) return TitleUI.Fade(color, 0.5f);
            float along = Vector2.Dot(from, to), across = Mathf.Abs(from.x * to.y - from.y * to.x);
            if (along > 0f && along < 17f && across < 0.75f) return color;
            if (along > 12f && along < 18f && across < (18f - along) * 0.6f) return color;
            if (away < 2.6f) return color;
            return new Color(color.r * 0.08f, color.g * 0.1f, color.b * 0.12f, 1f);
        });
    }

    static Image Box(string boxName, Transform parent, Color color, out RectTransform rect)
    {
        rect = GameUI.NewRect(boxName, parent);
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    static void Place(RectTransform rect, float x, float y, float width, float height)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = new Vector2(x, y);
        rect.sizeDelta = new Vector2(width, height);
    }
}
