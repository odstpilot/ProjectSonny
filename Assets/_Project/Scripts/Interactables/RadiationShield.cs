using UnityEngine;
using UnityEngine.Rendering.Universal;

// lead wall to hide behind in a surge
[RequireComponent(typeof(BoxCollider2D))]
public class RadiationShield : MonoBehaviour
{
    const float PixelsPerUnit = 32f;
    const int Rise = 30;

    static readonly Color32 Outline = new Color32(20, 18, 22, 255);
    static readonly Color32 Lead = new Color32(70, 74, 86, 255);
    static readonly Color32 LeadLit = new Color32(108, 112, 124, 255);
    static readonly Color32 LeadDark = new Color32(42, 44, 54, 255);
    static readonly Color32 Hazard = new Color32(236, 176, 40, 255);
    static readonly Color32 HazardDark = new Color32(34, 28, 28, 255);
    static readonly Color32 Sign = new Color32(240, 200, 50, 255);

    [Tooltip("How many cells it runs, and whether across the screen (true) or away up it.")]
    public int cells = 3;
    public bool across = true;

    [Tooltip("How far behind it the floor lights up as safe while the core's about to surge.")]
    public float safeReach = 3f;

    private SpriteRenderer lamp, safe;
    private Light2D lampLight;

    void Awake()
    {
        float w = across ? cells : 1f, d = across ? 1f : cells;
        var solid = GetComponent<BoxCollider2D>();
        solid.size = new Vector2(w * 0.96f, d * 0.96f);
        solid.offset = new Vector2(0f, d * 0.5f);

        var art = new GameObject("Art").transform;
        art.SetParent(transform, false);
        art.localPosition = new Vector3(0f, DepthSort.FeetToCenter, 0f);
        DepthSort.Group(art.gameObject);
        int pw = Mathf.RoundToInt(w * PixelsPerUnit), pd = Mathf.RoundToInt(d * PixelsPerUnit);
        var slab = new GameObject("Slab").AddComponent<SpriteRenderer>();
        slab.transform.SetParent(art, false);
        slab.transform.localPosition = new Vector3(0f, -DepthSort.FeetToCenter, 0f);
        slab.sprite = PixelArt.ToSprite(Draw(pw, pd), PixelsPerUnit, new Vector2(0.5f, 0f));
        slab.sortingLayerName = DepthSort.Layer;

        Vector2 lampAt = new Vector2(0f, (pd + Rise - 3f) / PixelsPerUnit);
        lamp = new GameObject("Lamp").AddComponent<SpriteRenderer>();
        lamp.transform.SetParent(art, false);
        lamp.transform.localPosition = (Vector3)lampAt - new Vector3(0f, DepthSort.FeetToCenter, 0f);
        lamp.sprite = PixelArt.ToSprite(PixelArt.MakeTexture(4, 2, (x, y) => new Color32(255, 255, 255, 255)), PixelsPerUnit, new Vector2(0.5f, 0.5f));
        lamp.sortingLayerName = DepthSort.Layer;
        lamp.sortingOrder = 1;
        if (CombatSprites.EffectMaterial != null) lamp.sharedMaterial = CombatSprites.EffectMaterial;
        var holder = new GameObject("Lamp Light");
        holder.transform.SetParent(transform, false);
        holder.transform.localPosition = lampAt;
        lampLight = holder.AddComponent<Light2D>();
        lampLight.lightType = Light2D.LightType.Point;
        lampLight.color = new Color(0.4f, 1f, 0.5f);
        lampLight.pointLightOuterRadius = 2.4f;
        lampLight.falloffIntensity = 0.6f;
        lampLight.shadowsEnabled = false;
    }

    void Start()
    {
        var core = FindAnyObjectByType<ReactorCore>();
        if (core != null) MarkSafe(core.transform.position);
    }

    // the floor in its shadow from the core
    void MarkSafe(Vector2 core)
    {
        Bounds box = GetComponent<BoxCollider2D>().bounds;
        Vector2 toBox = (Vector2)box.center - core;
        Vector2 a = default, b = default;
        float most = float.MinValue, least = float.MaxValue;
        foreach (Vector2 corner in new[] { (Vector2)box.min, (Vector2)box.max, new Vector2(box.min.x, box.max.y), new Vector2(box.max.x, box.min.y) })
        {
            float angle = Vector2.SignedAngle(toBox, corner - core);
            if (angle > most) { most = angle; a = corner; }
            if (angle < least) { least = angle; b = corner; }
        }
        Vector2 farA = a + (a - core).normalized * safeReach, farB = b + (b - core).normalized * safeReach;
        Vector2[] shape = { a, farA, farB, b };
        Vector2 min = Vector2.Min(Vector2.Min(a, b), Vector2.Min(farA, farB)), max = Vector2.Max(Vector2.Max(a, b), Vector2.Max(farA, farB));

        int wide = Mathf.CeilToInt((max.x - min.x) * 16f) + 1, high = Mathf.CeilToInt((max.y - min.y) * 16f) + 1;
        bool Inside(float x, float y)
        {
            Vector2 p = min + new Vector2(x + 0.5f, y + 0.5f) / 16f;
            bool positive = false, negative = false;
            for (int i = 0; i < shape.Length; i++)
            {
                Vector2 side = shape[(i + 1) % shape.Length] - shape[i], to = p - shape[i];
                float cross = side.x * to.y - side.y * to.x;
                positive |= cross > 0f;
                negative |= cross < 0f;
            }
            return !(positive && negative);
        }
        safe = new GameObject("Safe Floor").AddComponent<SpriteRenderer>();
        safe.transform.SetParent(transform, false);
        safe.transform.position = new Vector3(min.x, min.y, 0f);
        safe.sprite = PixelArt.ToSprite(PixelArt.MakeTexture(wide, high, (x, y) =>
        {
            if (!Inside(x, y)) return default;
            bool rim = !Inside(x - 1, y) || !Inside(x + 1, y) || !Inside(x, y - 1) || !Inside(x, y + 1);
            return new Color32(255, 255, 255, (byte)(rim ? 255 : (x + y) % 10 < 5 ? 130 : 60));
        }), 16f, Vector2.zero);
        safe.sortingLayerName = "FloorObject";
        safe.sortingOrder = 10;
        if (CombatSprites.EffectMaterial != null) safe.sharedMaterial = CombatSprites.EffectMaterial;
        safe.enabled = false;
    }

    void Update()
    {
        bool warning = ReactorSurge.Warning > 0f;
        float pulse = warning ? 0.5f + 0.5f * Mathf.Sin(Time.time * Mathf.Lerp(7f, 16f, ReactorSurge.Warning)) : 0f;
        lamp.color = Color.Lerp(new Color(0.25f, 0.6f, 0.3f), new Color(0.6f, 1f, 0.6f), pulse);
        lampLight.pointLightOuterRadius = warning ? 4f : 2.4f;
        lampLight.intensity = warning ? 0.9f + 1.1f * pulse : 0.15f;
        if (safe == null) return;
        safe.enabled = warning;
        safe.color = new Color(0.35f, 1f, 0.5f, 0.55f + 0.4f * pulse);
    }

    static Texture2D Draw(int pw, int pd)
    {
        int h = pd + Rise;
        return PixelArt.MakeTexture(pw, h, (x, y) =>
        {
            if (x == 0 || x == pw - 1 || y == 0 || y == h - 1) return Outline;
            if (y >= Rise)
            {
                if (y == Rise) return Outline;
                if (y <= Rise + 4) return (x / 4 + y) % 2 == 0 ? Hazard : HazardDark;
                if ((y - Rise) % 32 == 0 || x % 32 == 0) return LeadDark;
                return x <= 2 ? LeadLit : Lead;
            }
            if (y <= 2) return LeadDark;
            float cx = pw * 0.5f, cy = Rise * 0.5f + 1f;
            float dx = x - cx, dy = y - cy, r = Mathf.Sqrt(dx * dx + dy * dy);
            if (r <= 9f)
            {
                if (r <= 2f) return Outline;
                float a = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg + 90f;
                bool blade = r >= 3.5f && r <= 8.5f && Mathf.Repeat(a, 120f) < 60f;
                return blade ? Outline : Sign;
            }
            return x <= 2 ? Lead : x >= pw - 3 ? LeadDark : (x + y) % 9 == 0 ? Lead : LeadDark;
        });
    }
}
