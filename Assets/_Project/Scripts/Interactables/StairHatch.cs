using UnityEngine;
using UnityEngine.Rendering.Universal;

// striped hatch that slams shut over the stairs in a lockdown
public class StairHatch : MonoBehaviour
{
    const float PixelsPerUnit = 32f;
    const string Layer = "FloorObject";
    const int Order = 20;

    static readonly Color32 Outline = new Color32(16, 14, 18, 255);
    static readonly Color32 Yellow = new Color32(255, 200, 40, 255);
    static readonly Color32 Black = new Color32(30, 26, 30, 255);
    static readonly Color32 Rim = new Color32(150, 156, 170, 255);

    static readonly string[] Padlock =
    {
        "...######...",
        "..########..",
        ".###....###.",
        ".##......##.",
        ".##......##.",
        "############",
        "############",
        "#####..#####",
        "#####..#####",
        "######.#####",
        "############",
        "############",
    };

    private Transform left, right;
    private SpriteRenderer padlock, badge;
    private Light2D glow;
    private float shut;
    private bool wantShut;

    public static StairHatch Over(Stairway stairs)
    {
        Bounds over = stairs.GetComponent<Collider2D>().bounds;
        var hatch = new GameObject("Stairs Hatch").AddComponent<StairHatch>();
        hatch.transform.SetParent(stairs.transform, false);
        hatch.transform.position = new Vector3(over.center.x, over.center.y, 0f);
        hatch.Build(over.size);
        return hatch;
    }

    void Build(Vector2 size)
    {
        int half = Mathf.RoundToInt(size.x * 0.5f * PixelsPerUnit), high = Mathf.RoundToInt(size.y * PixelsPerUnit);
        left = Plate("Left Plate", half, high, 0f, -size.x * 0.5f);
        right = Plate("Right Plate", half, high, 1f, size.x * 0.5f);

        padlock = new GameObject("Padlock").AddComponent<SpriteRenderer>();
        padlock.transform.SetParent(transform, false);
        padlock.sprite = PixelArt.FromText(Padlock, new System.Collections.Generic.Dictionary<char, Color32> { { '#', new Color32(255, 255, 255, 255) } },
            12f, new Vector2(0.5f, 0.5f));
        padlock.sortingLayerName = Layer;
        padlock.sortingOrder = Order + 2;
        if (CombatSprites.EffectMaterial != null) padlock.sharedMaterial = CombatSprites.EffectMaterial;

        badge = new GameObject("Badge").AddComponent<SpriteRenderer>();
        badge.transform.SetParent(transform, false);
        badge.sprite = PixelArt.ToSprite(PixelArt.MakeTexture(20, 20, (px, py) =>
            (px < 2 || px > 17) && (py < 2 || py > 17) ? new Color32(0, 0, 0, 0) : Outline), 12f, new Vector2(0.5f, 0.5f));
        badge.sortingLayerName = Layer;
        badge.sortingOrder = Order + 1;
        if (CombatSprites.EffectMaterial != null) badge.sharedMaterial = CombatSprites.EffectMaterial;

        glow = gameObject.AddComponent<Light2D>();
        glow.lightType = Light2D.LightType.Point;
        glow.color = new Color(1f, 0.72f, 0.5f);
        glow.pointLightOuterRadius = 4.5f;
        glow.falloffIntensity = 0.5f;
        glow.shadowsEnabled = false;
        Apply();
    }

    Transform Plate(string plateName, int wide, int high, float pivot, float x)
    {
        var plate = new GameObject(plateName).AddComponent<SpriteRenderer>();
        plate.transform.SetParent(transform, false);
        plate.transform.localPosition = new Vector3(x, 0f, 0f);
        bool flip = pivot > 0.5f;
        plate.sprite = PixelArt.ToSprite(PixelArt.MakeTexture(wide, high, (px, py) =>
        {
            int d = flip ? wide - 1 - px : px;
            if (d == 0 || d == wide - 1 || py == 0 || py == high - 1) return Outline;
            if (d >= wide - 4 || py <= 3 || py >= high - 4) return Rim;
            return Mathf.Repeat(d + py, 28f) < 14f ? Yellow : Black;
        }), PixelsPerUnit, new Vector2(pivot, 0.5f));
        plate.sortingLayerName = Layer;
        plate.sortingOrder = Order;
        return plate.transform;
    }

    public void Close()
    {
        if (wantShut) return;
        wantShut = true;
        Sfx.At("Blast Door", transform.position, 1f, 0.85f);
    }

    public void Open(bool instant = false)
    {
        if (wantShut && !instant) Sfx.At("Blast Door", transform.position, 0.9f, 1.15f);
        wantShut = false;
        if (instant) shut = 0f;
        Apply();
    }

    void Update()
    {
        float was = shut;
        shut = Mathf.MoveTowards(shut, wantShut ? 1f : 0f, Time.deltaTime / (wantShut ? 0.35f : 0.9f));
        if (was < 1f && shut >= 1f)
        {
            HitEffects.Dust(transform.position, new Color(0.6f, 0.55f, 0.5f), 1.4f);
            LightFlash.Spawn(transform.position, new Color(1f, 0.4f, 0.2f), 4f, 2f, 0.25f);
        }
        Apply();
    }

    void Apply()
    {
        float k = shut * shut;
        left.localScale = right.localScale = new Vector3(Mathf.Max(0.001f, k), 1f, 1f);
        left.gameObject.SetActive(k > 0.01f);
        right.gameObject.SetActive(k > 0.01f);
        float pulse = 0.6f + 0.4f * Mathf.Sin(Time.time * 6f);
        padlock.enabled = badge.enabled = shut >= 1f;
        padlock.color = Color.Lerp(new Color(1f, 0.25f, 0.18f), new Color(1f, 0.8f, 0.7f), pulse);
        glow.intensity = shut * (0.7f + 0.8f * pulse);
    }
}
