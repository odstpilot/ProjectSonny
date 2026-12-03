using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore;
using UnityEngine.UI;

// big striped call across the screen, and the warning strips at the top
public class HazardBanner : MonoBehaviour
{
    const int SortingOrder = 88;
    const float StripeHeight = 22f;

    public enum Slot { Lockdown, Surge }

    class Strip
    {
        public CanvasGroup group;
        public RectTransform rect, fill;
        public TextMeshProUGUI title, detail;
        public Image edge, bar;
        public bool wanted;
        public Color color;
    }

    static HazardBanner instance;
    static Texture2D stripes;

    private readonly Strip[] strips = new Strip[2];
    private CanvasGroup all, callGroup;
    private RectTransform call;
    private TextMeshProUGUI callTitle, callDetail;
    private RawImage stripeTop, stripeBottom;
    private float callLeft, callAge;

    static HazardBanner Get()
    {
        if (instance == null) instance = new GameObject("Hazard Banner", typeof(RectTransform)).AddComponent<HazardBanner>();
        return instance;
    }

    public static void Call(string title, string detail, Color color, float seconds)
    {
        HazardBanner banner = Get();
        banner.callTitle.text = title;
        banner.callTitle.color = color;
        banner.callDetail.text = detail;
        banner.stripeTop.color = banner.stripeBottom.color = color;
        banner.callLeft = seconds;
        banner.callAge = 0f;
    }

    public static void EndCall()
    {
        if (instance != null) instance.callLeft = 0f;
    }

    public static void Show(Slot slot, string title, string detail, Color color, float fill)
    {
        Strip strip = Get().strips[(int)slot];
        strip.title.text = title;
        strip.detail.text = detail;
        strip.color = color;
        strip.wanted = true;
        strip.fill.anchorMax = new Vector2(Mathf.Clamp01(fill), 1f);
    }

    public static void Hide(Slot slot)
    {
        if (instance != null) instance.strips[(int)slot].wanted = false;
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
        all = gameObject.AddComponent<CanvasGroup>();
        all.interactable = all.blocksRaycasts = false;

        BuildCall();
        strips[(int)Slot.Lockdown] = BuildStrip("Lockdown", 22f, new Vector2(300f, 78f), 28f, 20f);
        strips[(int)Slot.Surge] = BuildStrip("Surge", 112f, new Vector2(520f, 96f), 38f, 24f);
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    void BuildCall()
    {
        call = GameUI.NewRect("Call", transform);
        call.anchorMin = new Vector2(0f, 0.74f);
        call.anchorMax = new Vector2(1f, 0.74f);
        call.sizeDelta = new Vector2(0f, 196f);
        callGroup = call.gameObject.AddComponent<CanvasGroup>();
        callGroup.alpha = 0f;
        var back = call.gameObject.AddComponent<Image>();
        back.color = new Color(0.04f, 0.02f, 0.03f, 0.82f);
        back.raycastTarget = false;
        stripeTop = Stripes(1f);
        stripeBottom = Stripes(0f);

        callTitle = GameUI.Label("Title", call, "", 96f, GameUI.Red, TextAlignmentOptions.Center, GameUI.Heading);
        Space(callTitle, 18f);
        callTitle.fontSharedMaterial = GameUI.Shadow(callTitle.font);
        GameUI.Anchor(callTitle.rectTransform, 0f, 0.34f, 1f, 0.92f);
        callDetail = GameUI.Label("Detail", call, "", 38f, GameUI.Text, TextAlignmentOptions.Center);
        callDetail.fontSharedMaterial = GameUI.Shadow(callDetail.font);
        GameUI.Anchor(callDetail.rectTransform, 0f, 0.12f, 1f, 0.38f);
    }

    // kerned pairs skip the spacing, so no kerning
    static void Space(TextMeshProUGUI label, float spacing)
    {
        label.characterSpacing = spacing;
        label.fontFeatures = new List<OTL_FeatureTag>();
    }

    RawImage Stripes(float edge)
    {
        if (stripes == null)
        {
            stripes = PixelArt.MakeTexture(16, 8, (x, y) => (x + y) % 16 < 8 ? new Color32(255, 255, 255, 255) : new Color32(20, 16, 18, 255));
            stripes.wrapMode = TextureWrapMode.Repeat;
        }
        RectTransform rect = GameUI.NewRect("Stripes", call);
        rect.anchorMin = new Vector2(0f, edge);
        rect.anchorMax = new Vector2(1f, edge);
        rect.sizeDelta = new Vector2(0f, StripeHeight);
        var image = rect.gameObject.AddComponent<RawImage>();
        image.texture = stripes;
        image.raycastTarget = false;
        return image;
    }

    Strip BuildStrip(string stripName, float top, Vector2 size, float titleSize, float detailSize)
    {
        var strip = new Strip { rect = GameUI.NewRect(stripName, transform) };
        strip.rect.anchorMin = strip.rect.anchorMax = strip.rect.pivot = new Vector2(0.5f, 1f);
        strip.rect.anchoredPosition = new Vector2(0f, -top);
        strip.rect.sizeDelta = size;
        strip.group = strip.rect.gameObject.AddComponent<CanvasGroup>();
        strip.group.alpha = 0f;
        strip.edge = strip.rect.gameObject.AddComponent<Image>();
        strip.edge.raycastTarget = false;
        RectTransform inside = GameUI.Fill(GameUI.NewRect("Back", strip.rect), 3f);
        var back = inside.gameObject.AddComponent<Image>();
        back.color = new Color(0.05f, 0.03f, 0.04f, 0.94f);
        back.raycastTarget = false;

        strip.title = GameUI.Label("Title", inside, "", titleSize, GameUI.Text, TextAlignmentOptions.Center, GameUI.Heading);
        Space(strip.title, 12f);
        GameUI.Anchor(strip.title.rectTransform, 0f, 0.46f, 1f, 1f);
        strip.detail = GameUI.Label("Detail", inside, "", detailSize, GameUI.Text, TextAlignmentOptions.Center);
        GameUI.Anchor(strip.detail.rectTransform, 0f, 0.12f, 1f, 0.5f);

        RectTransform track = GameUI.Anchor(GameUI.NewRect("Track", inside), 0f, 0f, 1f, 0.1f);
        strip.fill = GameUI.Fill(GameUI.NewRect("Bar", track));
        strip.bar = strip.fill.gameObject.AddComponent<Image>();
        strip.bar.raycastTarget = false;
        return strip;
    }

    void LateUpdate()
    {
        float dt = Time.deltaTime;
        bool hidden = TutorialHud.ScreenCovered || TutorialHud.Letterboxed || PlayerHealthHandler.AnyDying;
        all.alpha = hidden ? 0f : 1f;

        callAge += dt;
        callLeft -= dt;
        callGroup.alpha = Mathf.MoveTowards(callGroup.alpha, callLeft > 0f ? 1f : 0f, dt * 5f);
        float open = Mathf.Clamp01(callAge / 0.18f);
        call.localScale = new Vector3(1f, open * open, 1f);
        float blink = callAge < 1f && Mathf.Repeat(callAge, 0.25f) > 0.17f ? 0.35f : 1f;
        callTitle.alpha = blink;
        float wide = call.rect.width / (StripeHeight * 2f);
        stripeTop.uvRect = new Rect(Time.time * 0.8f, 0f, wide, 1f);
        stripeBottom.uvRect = new Rect(-Time.time * 0.8f, 0f, wide, 1f);

        foreach (Strip strip in strips)
        {
            strip.group.alpha = Mathf.MoveTowards(strip.group.alpha, strip.wanted ? 1f : 0f, dt * 6f);
            float pulse = 0.65f + 0.35f * Mathf.Sin(Time.time * 9f);
            strip.edge.color = Color.Lerp(strip.color * 0.5f, strip.color, pulse);
            strip.title.color = Color.Lerp(strip.color, Color.white, pulse * 0.35f);
            strip.bar.color = strip.color;
        }
    }
}
