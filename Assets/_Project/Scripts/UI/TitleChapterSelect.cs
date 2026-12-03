using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// dev sheet: jump to any chapter, or any stage in one, for playtesting
public class TitleChapterSelect
{
    class Row
    {
        public CheckpointJump.Stage stage;
        public RectTransform rect;
        public TextMeshProUGUI number, label, id;
    }

    class Tab
    {
        public string scene, name;
        public RectTransform rect, tab, content;
        public CanvasGroup group;
        public HudShape fill, edge;
        public TextMeshProUGUI label;
        public readonly List<Row> rows = new List<Row>();
    }

    class Button
    {
        public RectTransform hit;
        public HudShape fill, edge;
        public TextMeshProUGUI label;
        public float pressedAt = -10f;
    }

    const float HalfWidth = 700f, HalfHeight = 430f, Chamfer = 60f;
    const float TabY = 258f, TabWidth = 250f, TabHeight = 56f, TabSpacing = 270f;
    const float ListCenterY = -6f, RowHeight = 50f, RowHalfWidth = 630f;
    const int VisibleRows = 8;
    const float HelpY = -262f, FooterY = -372f;

    static readonly Color Cyan = new Color(0.25f, 0.95f, 0.95f);
    static readonly Color Teal = new Color(0.22f, 0.62f, 0.6f);
    static readonly Color Bright = new Color(0.88f, 1f, 0.98f);
    static readonly Color Dim = new Color(0.45f, 0.68f, 0.68f);
    static readonly Color Glass = new Color(0.015f, 0.05f, 0.06f, 0.95f);
    static readonly Color TabIdle = new Color(0.03f, 0.1f, 0.11f, 0.9f);
    static readonly Color TabHover = new Color(0.06f, 0.2f, 0.21f, 0.95f);
    static readonly Color TabActive = new Color(0.12f, 0.5f, 0.48f, 0.95f);
    static readonly Color Warning = new Color(1f, 0.55f, 0.35f);

    readonly RectTransform root, panel, highlight, scrollThumb, tabUnderline;
    readonly CanvasGroup group, highlightGroup;
    readonly RawImage stripes;
    readonly TextMeshProUGUI header, subtitle, helpLabel;
    readonly HudShape chevron;
    readonly List<Tab> tabs = new List<Tab>();
    readonly Button godButton, backButton;
    readonly AudioSource sfx;
    readonly AudioClip moveClip, selectClip, backClip;

    int tabIndex, selected, tabDirection;
    float openedAt = -10f, closedAt = -10f, tabChangedAt = -10f, lastAnimated;
    float scroll, scrollShown, highlightY, underlineX;
    string lastHelp = "";
    float helpChangedAt;

    public bool IsOpen { get; private set; }
    public CheckpointJump.Stage Chosen { get; private set; }

    public TitleChapterSelect(RectTransform screen, TMP_FontAsset font, AudioSource sfx, AudioClip moveClip, AudioClip selectClip, AudioClip backClip)
    {
        this.sfx = sfx;
        this.moveClip = moveClip;
        this.selectClip = selectClip;
        this.backClip = backClip;

        root = TitleUI.Stretch(TitleUI.NewRect("Dev Sheet", screen));
        group = root.gameObject.AddComponent<CanvasGroup>();
        TitleUI.StretchedPicture("Dim", root, Texture2D.whiteTexture).color = new Color(0f, 0f, 0f, 0.72f);

        panel = TitleUI.Place(TitleUI.NewRect("Panel", root), Vector2.zero, new Vector2(HalfWidth * 2f, HalfHeight * 2f));
        Vector2[] outline =
        {
            new Vector2(-HalfWidth + Chamfer, HalfHeight), new Vector2(HalfWidth, HalfHeight), new Vector2(HalfWidth, -HalfHeight + Chamfer),
            new Vector2(HalfWidth - Chamfer, -HalfHeight), new Vector2(-HalfWidth, -HalfHeight), new Vector2(-HalfWidth, HalfHeight - Chamfer)
        };
        HudShape glass = TitleUI.Shape("Glass", panel, Glass, outline, filled: true);
        glass.gameObject.AddComponent<Mask>();
        RawImage grid = TitleUI.Picture("Grid", glass.rectTransform, TitleSettings.GridTexture(), Vector2.zero, new Vector2(HalfWidth * 2f, HalfHeight * 2f));
        grid.color = new Color(0.3f, 0.9f, 0.9f, 0.05f);
        grid.uvRect = new Rect(0f, 0f, HalfWidth * 2f / 40f, HalfHeight * 2f / 40f);
        TitleUI.Shape("Glow", panel, TitleUI.Fade(Warning, 0.18f), outline, thickness: 4f, feather: 20f);
        TitleUI.Shape("Edge", panel, Cyan, outline, thickness: 3f, feather: 2f);

        header = TitleUI.Label("Header", panel, font, 66f, Bright, new Vector2(-330f, 370f), new Vector2(600f, 90f), TextAlignmentOptions.Left);
        header.characterSpacing = 16f;
        header.fontSharedMaterial = TitleUI.GlowMaterial(font, TitleUI.Fade(Cyan, 0.55f), 0.85f, 0.4f);
        subtitle = TitleUI.Label("Subtitle", panel, font, 26f, Dim, new Vector2(-330f, 322f), new Vector2(600f, 36f), TextAlignmentOptions.Left);
        subtitle.characterSpacing = 4f;
        stripes = TitleUI.Picture("Stripes", panel, TitleSettings.StripeTexture(), new Vector2(440f, 372f), new Vector2(380f, 22f));
        stripes.color = TitleUI.Fade(Warning, 0.5f);

        TitleSettings.KeyCap(panel, font, "Q", -600f, TabY, true);
        TitleSettings.KeyCap(panel, font, "E", 600f, TabY, false);
        TitleUI.Shape("Tab Line", panel, TitleUI.Fade(Cyan, 0.3f), new[] { new Vector2(-650f, TabY - 44f), new Vector2(650f, TabY - 44f) }, thickness: 2f, feather: 2f, closed: false);
        tabUnderline = TitleUI.Shape("Tab Underline", panel, Cyan, new[] { new Vector2(-100f, 0f), new Vector2(100f, 0f) }, thickness: 4f, feather: 8f, closed: false).rectTransform;

        RectTransform viewport = TitleUI.Place(TitleUI.NewRect("List", panel), new Vector2(0f, ListCenterY), new Vector2(RowHalfWidth * 2f + 60f, VisibleRows * RowHeight));
        viewport.gameObject.AddComponent<RectMask2D>();

        highlight = TitleUI.Place(TitleUI.NewRect("Highlight", viewport), Vector2.zero, new Vector2(RowHalfWidth * 2f, RowHeight - 4f));
        highlightGroup = highlight.gameObject.AddComponent<CanvasGroup>();
        float half = (RowHeight - 6f) * 0.5f;
        TitleUI.Shape("Strip", highlight, TitleUI.Fade(Cyan, 0.1f), TitleUI.Box(-RowHalfWidth, RowHalfWidth, half, -half), filled: true);
        TitleUI.Shape("Accent", highlight, Cyan, TitleUI.Box(-RowHalfWidth, -RowHalfWidth + 8f, half, -half), filled: true);
        chevron = TitleUI.Shape("Chevron", highlight, Cyan,
            new[] { new Vector2(RowHalfWidth - 30f, 10f), new Vector2(RowHalfWidth - 18f, 0f), new Vector2(RowHalfWidth - 30f, -10f) },
            thickness: 3f, feather: 3f, closed: false);

        string scene = null;
        foreach (CheckpointJump.Stage stage in CheckpointJump.Stages)
        {
            if (stage.scene != scene)
            {
                scene = stage.scene;
                AddTab(font, viewport, scene);
            }
            AddRow(tabs[tabs.Count - 1], font, stage);
        }
        highlight.SetAsFirstSibling();

        TitleUI.Shape("Scroll Track", panel, TitleUI.Fade(Teal, 0.3f),
            new[] { new Vector2(RowHalfWidth + 40f, ListCenterY + VisibleRows * RowHeight * 0.5f), new Vector2(RowHalfWidth + 40f, ListCenterY - VisibleRows * RowHeight * 0.5f) },
            thickness: 2f, closed: false);
        scrollThumb = TitleUI.Shape("Scroll Thumb", panel, Cyan, TitleUI.Box(-3f, 3f, 30f, -30f), filled: true).rectTransform;

        TitleUI.Shape("Help Line", panel, TitleUI.Fade(Cyan, 0.3f), new[] { new Vector2(-650f, HelpY + 36f), new Vector2(650f, HelpY + 36f) }, thickness: 2f, feather: 2f, closed: false);
        TitleUI.Shape("Help Marker", panel, Warning, new[] { new Vector2(-650f, HelpY + 9f), new Vector2(-636f, HelpY), new Vector2(-650f, HelpY - 9f) }, filled: true);
        helpLabel = TitleUI.Label("Help", panel, font, 28f, Dim, new Vector2(-10f, HelpY), new Vector2(1240f, 44f), TextAlignmentOptions.Left);
        helpLabel.characterSpacing = 3f;

        BuildFooterHints(font);
        godButton = MakeButton(font, "INVINCIBLE: OFF", 300f, 340f);
        backButton = MakeButton(font, "BACK", 565f, 170f);

        root.gameObject.SetActive(false);
    }

    Tab Current => tabs[tabIndex];

    public void Open(float now)
    {
        IsOpen = true;
        Chosen = null;
        openedAt = now;
        ShowTab(Mathf.Clamp(tabIndex, 0, tabs.Count - 1), now, 0);
        underlineX = Current.tab.anchoredPosition.x;
        root.gameObject.SetActive(true);
    }

    void Close(float now)
    {
        IsOpen = false;
        closedAt = now;
        sfx.PlayOneShot(backClip, 0.4f * GameSettings.EffectsVolume);
    }

    // true once a stage is picked (Chosen)
    public bool Tick(float now, MenuInput input)
    {
        if (!IsOpen || now - openedAt < 0.2f) return false;

        int tabStep = TabStep();
        if (tabStep != 0) SwitchTab((tabIndex + tabStep + tabs.Count) % tabs.Count, tabStep, now);
        if (input.Click)
        {
            for (int i = 0; i < tabs.Count; i++)
                if (i != tabIndex && MenuInput.Over(tabs[i].tab)) SwitchTab(i, i > tabIndex ? 1 : -1, now);
        }

        int rowCount = Current.rows.Count;
        int godIndex = rowCount, backIndex = rowCount + 1;
        if (input.StepY != 0) Select(Vertical(selected, input.StepY, rowCount));
        float wheel = Input.mouseScrollDelta.y;
        if (wheel != 0f && rowCount > 0) Select(Mathf.Clamp(Mathf.Min(selected, rowCount - 1) - (int)Mathf.Sign(wheel), 0, rowCount - 1));
        if (input.MouseMoved)
        {
            for (int i = 0; i < rowCount; i++)
                if (i != selected && Visible(i) && MenuInput.Over(Current.rows[i].rect)) Select(i);
            if (selected != godIndex && MenuInput.Over(godButton.hit)) Select(godIndex);
            if (selected != backIndex && MenuInput.Over(backButton.hit)) Select(backIndex);
        }
        if (selected >= rowCount && input.StepX != 0) Select(selected == godIndex ? backIndex : godIndex);

        bool clickedRow = input.Click && selected < rowCount && Visible(selected) && MenuInput.Over(Current.rows[selected].rect);
        if ((input.Submit && selected < rowCount) || clickedRow)
        {
            Chosen = Current.rows[selected].stage;
            sfx.PlayOneShot(selectClip, 0.45f * GameSettings.EffectsVolume);
            IsOpen = false;
            closedAt = now;
            return true;
        }
        if ((input.Submit && selected == godIndex) || (input.Click && MenuInput.Over(godButton.hit)))
        {
            DevSheet.Invincible = !DevSheet.Invincible;
            godButton.pressedAt = now;
            sfx.PlayOneShot(selectClip, 0.35f * GameSettings.EffectsVolume);
        }
        if ((input.Submit && selected == backIndex) || (input.Click && MenuInput.Over(backButton.hit)) || input.Cancel) Close(now);
        return false;
    }

    bool Visible(int row) => row >= Mathf.RoundToInt(scroll) && row < Mathf.RoundToInt(scroll) + VisibleRows;

    static int Vertical(int from, int step, int rowCount)
    {
        bool onFooter = from >= rowCount;
        if (step > 0) return onFooter ? (rowCount > 0 ? 0 : from) : from + 1;
        return onFooter ? (rowCount > 0 ? rowCount - 1 : from) : from > 0 ? from - 1 : rowCount + 1;
    }

    void Select(int index)
    {
        if (index == selected) return;
        selected = index;
        int rowCount = Current.rows.Count;
        if (selected < rowCount)
        {
            if (selected < scroll) scroll = selected;
            if (selected > scroll + VisibleRows - 1) scroll = selected - VisibleRows + 1;
        }
        sfx.PlayOneShot(moveClip, 0.3f * GameSettings.EffectsVolume);
    }

    void SwitchTab(int index, int direction, float now)
    {
        sfx.PlayOneShot(selectClip, 0.35f * GameSettings.EffectsVolume);
        ShowTab(index, now, direction);
    }

    void ShowTab(int index, float now, int direction)
    {
        tabIndex = index;
        tabDirection = direction;
        tabChangedAt = now;
        selected = 0;
        scroll = scrollShown = 0f;
        highlightY = RowY(0);
        for (int i = 0; i < tabs.Count; i++)
            tabs[i].rect.gameObject.SetActive(i == index);
    }

    static int TabStep()
    {
        if (Input.GetKeyDown(KeyCode.Q) || Input.GetKeyDown(KeyCode.PageUp) || Input.GetKeyDown(KeyCode.JoystickButton4)) return -1;
        if (Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.PageDown) || Input.GetKeyDown(KeyCode.JoystickButton5)) return 1;
        return 0;
    }

    static float RowY(int index) => VisibleRows * RowHeight * 0.5f - RowHeight * (index + 0.5f);

    public void Animate(float now)
    {
        float dt = Mathf.Clamp(now - lastAnimated, 0f, 0.05f);
        lastAnimated = now;
        if (!root.gameObject.activeSelf) return;

        float opening = TitleUI.Phase(now, openedAt, openedAt + 0.3f);
        float closing = IsOpen ? 0f : TitleUI.Phase(now, closedAt, closedAt + 0.2f);
        if (!IsOpen && closing >= 1f)
        {
            root.gameObject.SetActive(false);
            return;
        }
        group.alpha = TitleUI.Phase(now, openedAt, openedAt + 0.15f) * (1f - closing);
        float width = TitleUI.EaseOut(TitleUI.Phase(opening, 0f, 0.4f)) * (1f - TitleUI.EaseIn(TitleUI.Phase(closing, 0.5f, 1f)));
        float height = TitleUI.EaseOut(TitleUI.Phase(opening, 0.25f, 1f)) * (1f - TitleUI.EaseIn(TitleUI.Phase(closing, 0f, 0.6f)));
        panel.localScale = new Vector3(Mathf.Lerp(0.04f, 1f, width), Mathf.Lerp(0.01f, 1f, height), 1f);

        header.text = TitleUI.Decode("DEV SHEET", TitleUI.Phase(now, openedAt + 0.2f, openedAt + 0.5f), now);
        subtitle.text = TitleUI.Decode("CHAPTER SELECT  //  FOR PLAYTESTERS", TitleUI.Phase(now, openedAt + 0.3f, openedAt + 0.8f), now);
        stripes.uvRect = new Rect(-now * 0.35f, 0f, 380f / 22f, 1f);
        float follow = 1f - Mathf.Exp(-dt * 18f);

        for (int i = 0; i < tabs.Count; i++)
        {
            Tab tab = tabs[i];
            bool active = i == tabIndex;
            bool hover = !active && MenuInput.Over(tab.tab);
            float start = openedAt + 0.2f + i * 0.05f;
            float appear = TitleUI.EaseOut(TitleUI.Phase(now, start, start + 0.3f));
            tab.tab.anchoredPosition = new Vector2(TabX(i), TabY + 20f * (1f - appear));
            tab.label.text = TitleUI.Decode(tab.name, appear, now);
            tab.fill.color = active ? TabActive : hover ? TabHover : TabIdle;
            tab.edge.color = active ? Cyan : TitleUI.Fade(Cyan, hover ? 0.8f : 0.4f);
            tab.label.color = active || hover ? Bright : Dim;
        }
        underlineX = Mathf.Lerp(underlineX, TabX(tabIndex), follow);
        tabUnderline.anchoredPosition = new Vector2(underlineX, TabY - 44f);

        Tab current = Current;
        int rowCount = current.rows.Count;
        float enter = TitleUI.EaseOut(TitleUI.Phase(now, tabChangedAt, tabChangedAt + 0.25f));
        float slide = tabDirection * 60f * (1f - enter);
        scrollShown = Mathf.Lerp(scrollShown, scroll, follow);
        current.content.anchoredPosition = new Vector2(slide, scrollShown * RowHeight);
        current.group.alpha = enter;

        bool onRow = selected < rowCount;
        highlightY = Mathf.Lerp(highlightY, RowY(Mathf.Min(selected, Mathf.Max(rowCount - 1, 0))) + scrollShown * RowHeight, follow);
        highlight.anchoredPosition = new Vector2(slide, highlightY);
        highlightGroup.alpha = Mathf.MoveTowards(highlightGroup.alpha, onRow ? 1f : 0f, dt * 8f);
        chevron.rectTransform.anchoredPosition = new Vector2(4f * Mathf.Sin(now * 6f), 0f);

        float rowsFrom = Mathf.Max(openedAt + 0.3f, tabChangedAt);
        for (int i = 0; i < rowCount; i++)
        {
            Row row = current.rows[i];
            bool isSelected = i == selected;
            float start = rowsFrom + Mathf.Max(0, i - Mathf.RoundToInt(scroll)) * 0.04f;
            row.label.text = TitleUI.Decode(row.stage.label.ToUpperInvariant(), TitleUI.Phase(now, start, start + 0.3f), now);
            row.label.color = isSelected ? Bright : Dim;
            row.number.color = isSelected ? Cyan : TitleUI.Fade(Dim, 0.6f);
            row.id.color = TitleUI.Fade(isSelected ? Cyan : Dim, isSelected ? 0.9f : 0.45f);
        }

        float travel = Mathf.Max(0, rowCount - VisibleRows);
        float trackHalf = VisibleRows * RowHeight * 0.5f - 30f;
        scrollThumb.gameObject.SetActive(travel > 0f);
        if (travel > 0f) scrollThumb.anchoredPosition = new Vector2(RowHalfWidth + 40f, ListCenterY + Mathf.Lerp(trackHalf, -trackHalf, scrollShown / travel));

        string help;
        if (onRow)
        {
            CheckpointJump.Stage stage = current.rows[selected].stage;
            help = stage.id == CheckpointJump.Start
                ? $"PLAY {SceneName(stage.scene)} FROM THE START."
                : $"LOAD {SceneName(stage.scene)} RIGHT AT THIS POINT. YOUR AUTOSAVE MOVES HERE TOO.";
        }
        else if (selected == rowCount) help = "TAKE NO DAMAGE, FOR SEEING THE STORY THROUGH. LASTS UNTIL THE GAME CLOSES.";
        else help = "BACK TO THE TITLE MENU.";
        if (help != lastHelp)
        {
            lastHelp = help;
            helpChangedAt = now;
        }
        helpLabel.text = TitleUI.Decode(help, TitleUI.Phase(now, helpChangedAt, helpChangedAt + 0.25f), now);

        AnimateButton(godButton, selected == rowCount, DevSheet.Invincible ? "INVINCIBLE: ON" : "INVINCIBLE: OFF", DevSheet.Invincible, now);
        AnimateButton(backButton, selected == rowCount + 1, "BACK", false, now);
    }

    float TabX(int i) => (i - (tabs.Count - 1) * 0.5f) * TabSpacing;

    static string SceneName(string scene) => scene.StartsWith("Chapter") ? "CHAPTER " + scene.Substring(7) : scene.ToUpperInvariant();

    static void AnimateButton(Button button, bool isSelected, string text, bool on, float now)
    {
        bool hover = MenuInput.Over(button.hit);
        float bump = Mathf.Exp(-(now - button.pressedAt) * 10f);
        Color accent = on ? Warning : Cyan;
        button.label.text = text;
        button.fill.color = Color.Lerp(isSelected ? TitleUI.Fade(on ? Warning * 0.45f : TabActive, 0.95f) : hover ? TabHover : TabIdle, Color.white, bump);
        button.edge.color = isSelected || hover || on ? accent : TitleUI.Fade(Cyan, 0.4f);
        button.label.color = isSelected || hover ? Bright : on ? accent : Dim;
    }

    void AddTab(TMP_FontAsset font, RectTransform viewport, string scene)
    {
        var tab = new Tab { scene = scene, name = SceneName(scene) };
        tab.rect = TitleUI.Place(TitleUI.NewRect(tab.name, viewport), Vector2.zero, viewport.sizeDelta);
        tab.group = tab.rect.gameObject.AddComponent<CanvasGroup>();
        tab.content = TitleUI.Place(TitleUI.NewRect("Rows", tab.rect), Vector2.zero, viewport.sizeDelta);

        tab.tab = TitleUI.Place(TitleUI.NewRect(tab.name + " Tab", panel), Vector2.zero, new Vector2(TabWidth, TabHeight));
        Vector2[] shape = TitleUI.Slant(Vector2.zero, TabWidth, TabHeight, 12f);
        tab.fill = TitleUI.Shape("Fill", tab.tab, TabIdle, shape, filled: true);
        tab.edge = TitleUI.Shape("Edge", tab.tab, TitleUI.Fade(Cyan, 0.4f), shape, thickness: 2f, feather: 2f);
        tab.label = TitleUI.Label("Label", tab.tab, font, 32f, Dim, new Vector2(0f, 2f), new Vector2(TabWidth, TabHeight));
        tab.label.characterSpacing = 5f;
        tabs.Add(tab);
    }

    void AddRow(Tab tab, TMP_FontAsset font, CheckpointJump.Stage stage)
    {
        int index = tab.rows.Count;
        var row = new Row { stage = stage };
        row.rect = TitleUI.Place(TitleUI.NewRect(stage.id, tab.content), new Vector2(0f, RowY(index)), new Vector2(RowHalfWidth * 2f, RowHeight));
        row.number = TitleUI.Label("Number", row.rect, font, 26f, Dim, new Vector2(-580f, 0f), new Vector2(60f, RowHeight));
        row.number.text = (index + 1).ToString("00");
        row.label = TitleUI.Label("Label", row.rect, font, 28f, Dim, new Vector2(-30f, 0f), new Vector2(1000f, RowHeight), TextAlignmentOptions.Left);
        row.label.characterSpacing = 2f;
        row.label.textWrappingMode = TextWrappingModes.NoWrap;
        row.label.overflowMode = TextOverflowModes.Ellipsis;
        row.id = TitleUI.Label("Id", row.rect, font, 20f, Dim, new Vector2(515f, 0f), new Vector2(150f, RowHeight), TextAlignmentOptions.Right);
        row.id.text = stage.id.ToUpperInvariant();
        TitleUI.Shape("Rule", row.rect, TitleUI.Fade(Teal, 0.15f), new[] { new Vector2(-RowHalfWidth, -RowHeight * 0.5f), new Vector2(RowHalfWidth, -RowHeight * 0.5f) }, thickness: 1.5f, closed: false);
        tab.rows.Add(row);
    }

    void BuildFooterHints(TMP_FontAsset font)
    {
        float x = -650f;
        x = TitleSettings.ArrowCap(panel, x, FooterY, Vector2.up) + 6f;
        x = TitleSettings.ArrowCap(panel, x, FooterY, Vector2.down) + 10f;
        x = Hint(font, "SELECT", x) + 24f;
        x = TitleSettings.KeyCap(panel, font, "Q", x, FooterY, false) + 6f;
        x = TitleSettings.KeyCap(panel, font, "E", x, FooterY, false) + 10f;
        x = Hint(font, "CHAPTER", x) + 24f;
        x = TitleSettings.KeyCap(panel, font, "ENTER", x, FooterY, false) + 10f;
        Hint(font, "LOAD", x);
    }

    float Hint(TMP_FontAsset font, string text, float left)
    {
        TextMeshProUGUI label = TitleUI.Label("Hint " + text, panel, font, 26f, Dim, Vector2.zero, new Vector2(300f, 40f), TextAlignmentOptions.Left);
        label.text = text;
        label.characterSpacing = 3f;
        float width = label.preferredWidth;
        label.rectTransform.sizeDelta = new Vector2(width + 4f, 40f);
        label.rectTransform.anchoredPosition = new Vector2(left + width * 0.5f + 2f, FooterY + 2f);
        return left + width + 4f;
    }

    Button MakeButton(TMP_FontAsset font, string text, float centerX, float width)
    {
        var center = new Vector2(centerX, FooterY);
        var button = new Button();
        button.hit = TitleUI.Place(TitleUI.NewRect(text + " Button", panel), center, new Vector2(width + 10f, 58f));
        Vector2[] shape = TitleUI.Slant(center, width, 50f, 10f);
        button.fill = TitleUI.Shape("Fill", panel, TabIdle, shape, filled: true);
        button.edge = TitleUI.Shape("Edge", panel, TitleUI.Fade(Cyan, 0.4f), shape, thickness: 2f, feather: 2f);
        button.label = TitleUI.Label("Label", panel, font, 30f, Dim, center + new Vector2(0f, 2f), new Vector2(width, 50f));
        button.label.characterSpacing = 4f;
        button.label.text = text;
        return button;
    }
}

// playtest switches set from the dev sheet, for this run of the game only
public static class DevSheet
{
    public static bool Invincible;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnPlay() => Invincible = false;
}
