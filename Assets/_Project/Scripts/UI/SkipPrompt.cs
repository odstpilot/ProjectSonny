using TMPro;
using UnityEngine;
using UnityEngine.UI;

// hold space to skip
public class SkipPrompt : MonoBehaviour
{
    const int SortingOrder = 126;
    const float HoldSeconds = 0.7f;
    const float BarWidth = 210f;
    const float Margin = 44f, OverSaveIcon = 112f;
    static readonly Color Cyan = new Color(0.25f, 0.95f, 1f);

    static SkipPrompt instance;

    private CanvasGroup group, saveIcon;
    private RectTransform root, fill;
    private bool shown, armed, inMenu;
    private float held, shownAt;
    private int hiddenFrame = -1;

    public static bool Wanted => instance != null && instance.shown && instance.wanted;
    private bool wanted;

    // escape is the prompt's while it's up, so it doesn't pause as well
    public static bool TakesEscape => instance != null && (instance.shown || instance.hiddenFrame == Time.frameCount);

    public static void Show()
    {
        if (instance == null) instance = new GameObject("Skip Prompt", typeof(RectTransform)).AddComponent<SkipPrompt>();
        instance.shown = true;
        instance.wanted = false;
        instance.armed = !Input.GetKey(KeyCode.Space);
        instance.held = 0f;
        instance.shownAt = Time.unscaledTime;
    }

    public static void Hide()
    {
        if (instance == null) return;
        if (instance.shown) instance.hiddenFrame = Time.frameCount;
        instance.shown = false;
        instance.wanted = false;
    }

    void Awake()
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = SortingOrder;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = GameUI.ReferenceResolution;
        scaler.matchWidthOrHeight = 0.5f;

        root = GameUI.NewRect("Skip", transform);
        root.anchorMin = root.anchorMax = root.pivot = new Vector2(1f, 0f);
        root.anchoredPosition = new Vector2(-48f, Margin);
        root.sizeDelta = new Vector2(BarWidth, 46f);
        group = root.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.interactable = group.blocksRaycasts = false;

        TextMeshProUGUI label = GameUI.Label("Label", root, "HOLD [SPACE] TO SKIP", 26f, Cyan, TextAlignmentOptions.BottomRight, GameUI.Readout);
        GameUI.Anchor(label.rectTransform, 0f, 0f, 1f, 1f, 0f, 10f, 0f, 0f);
        label.characterSpacing = 4f;

        RectTransform track = GameUI.NewRect("Track", root);
        track.anchorMin = new Vector2(0f, 0f);
        track.anchorMax = new Vector2(1f, 0f);
        track.pivot = new Vector2(0.5f, 0f);
        track.sizeDelta = new Vector2(0f, 4f);
        Image back = track.gameObject.AddComponent<Image>();
        back.color = new Color(0f, 0.15f, 0.18f, 0.8f);
        back.raycastTarget = false;

        fill = GameUI.NewRect("Fill", track);
        fill.anchorMin = Vector2.zero;
        fill.anchorMax = new Vector2(0f, 1f);
        fill.offsetMin = fill.offsetMax = Vector2.zero;
        Image bar = fill.gameObject.AddComponent<Image>();
        bar.color = Cyan;
        bar.raycastTarget = false;
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        float target = shown && Time.unscaledTime - shownAt > 0.4f ? 1f : 0f;
        group.alpha = Mathf.MoveTowards(group.alpha, target, dt * 4f);
        if (group.alpha > 0f) MakeRoom(dt);
        if (!shown || wanted) return;
        if (inMenu || InMenu)
        {
            armed = false;
            held = 0f;
            fill.anchorMax = new Vector2(0f, 1f);
            return;
        }

        if (!Input.GetKey(KeyCode.Space)) armed = true;
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            wanted = true;
            return;
        }
        held = armed && Input.GetKey(KeyCode.Space) ? held + dt : Mathf.Max(0f, held - dt * 2f);
        fill.anchorMax = new Vector2(Mathf.Clamp01(held / HoldSeconds), 1f);
        if (held >= HoldSeconds) wanted = true;
    }

    // the save icon comes up in the same corner
    void MakeRoom(float dt)
    {
        if (saveIcon == null)
        {
            var icon = FindAnyObjectByType<SaveIcon>();
            if (icon != null) saveIcon = icon.GetComponentInChildren<CanvasGroup>();
        }
        float y = saveIcon != null && saveIcon.alpha > 0f ? OverSaveIcon : Margin;
        root.anchoredPosition = new Vector2(-48f, Mathf.MoveTowards(root.anchoredPosition.y, y, dt * 400f));
    }

    static bool InMenu => PauseMenu.IsPaused || Time.timeScale <= 0f;

    // remembered from last frame: the key that closes a menu doesn't skip too
    void LateUpdate() => inMenu = InMenu;
}
