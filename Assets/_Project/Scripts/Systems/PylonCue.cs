using System.Collections.Generic;
using UnityEngine;

// what says which pylon to hit: an arrow over it, a ring under it, pips, cracks, and a flash on every hit
public class PylonCue : MonoBehaviour
{
    const float ArtPixelsPerUnit = 32f;
    const int ArtWidth = 32, ArtHeight = 120;
    const int Pips = 4;
    const float PipsHeight = 3.85f;
    const float ArrowHeight = 4.3f;
    static readonly Color Amber = new Color(1f, 0.78f, 0.3f);
    static readonly Color PipEmpty = new Color(0.3f, 0.07f, 0.05f, 0.75f);

    static Sprite arrowSprite, ringSprite;
    static readonly Dictionary<int, Sprite> crackSprites = new Dictionary<int, Sprite>();

    private SpriteRenderer body, flash, crack, arrow, ring;
    private readonly SpriteRenderer[] pips = new SpriteRenderer[Pips];
    private Vector2 ground;
    private int seed;
    private bool hot;
    private float flashLeft, flashStrength, phase;
    private Color flashColor;

    public static PylonCue Add(SonnyBox sonny, int index)
    {
        var cue = new GameObject($"Pylon Cue {index}").AddComponent<PylonCue>();
        cue.transform.SetParent(sonny.transform, false);
        cue.Build(sonny.Pylon(index), sonny.PylonArt(index), index);
        return cue;
    }

    void Build(Transform holder, SpriteRenderer art, int index)
    {
        body = art;
        seed = index;
        phase = index * 1.3f;
        ground = (Vector2)holder.position - new Vector2(0f, DepthSort.FeetToCenter);
        transform.position = new Vector3(ground.x, ground.y, holder.position.z);

        crack = Overlay("Cracks", art, 2, null);
        flash = Overlay("Flash", art, 3, CombatSprites.FlashMaterial);
        flash.enabled = false;

        ring = Make("Ring", transform, "FloorObject", 20, RingSprite);
        arrow = Make("Arrow", transform, "Top", 10, ArrowSprite);
        arrow.color = Amber;
        for (int i = 0; i < Pips; i++)
        {
            pips[i] = Make("Pip", transform, "Top", 10, CombatSprites.Square);
            pips[i].transform.localPosition = new Vector3((i - (Pips - 1) * 0.5f) * 0.3f, PipsHeight, 0f);
            pips[i].transform.localScale = new Vector3(0.22f, 0.13f, 1f);
        }
        Show(SonnyBox.PylonState.Live, 1f);
    }

    static SpriteRenderer Overlay(string childName, SpriteRenderer art, int order, Material material)
    {
        var layer = new GameObject(childName).AddComponent<SpriteRenderer>();
        layer.transform.SetParent(art.transform, false);
        layer.sortingLayerID = art.sortingLayerID;
        layer.sortingOrder = order;
        layer.spriteSortPoint = SpriteSortPoint.Pivot;
        if (material != null) layer.sharedMaterial = material;
        return layer;
    }

    static SpriteRenderer Make(string childName, Transform parent, string sortingLayer, int order, Sprite sprite)
    {
        var made = new GameObject(childName).AddComponent<SpriteRenderer>();
        made.transform.SetParent(parent, false);
        made.sprite = sprite;
        made.sortingLayerName = sortingLayer;
        made.sortingOrder = order;
        if (CombatSprites.EffectMaterial != null) made.sharedMaterial = CombatSprites.EffectMaterial;
        return made;
    }

    public void Show(SonnyBox.PylonState state, float left)
    {
        hot = state == SonnyBox.PylonState.Overloaded;
        bool broken = state == SonnyBox.PylonState.Broken;
        ring.enabled = arrow.enabled = hot;
        int full = Mathf.CeilToInt(Mathf.Clamp01(left) * Pips - 0.001f);
        for (int i = 0; i < Pips; i++)
        {
            pips[i].enabled = hot;
            pips[i].color = i < full ? Amber : PipEmpty;
        }
        float lost = 1f - Mathf.Clamp01(left);
        int stage = broken ? 0 : lost >= 0.75f ? 3 : lost >= 0.5f ? 2 : lost >= 0.25f ? 1 : 0;
        crack.sprite = stage > 0 ? Cracks(seed, stage) : null;
        crack.enabled = stage > 0;
    }

    // white when it hurts, blue when the shield takes it
    public void Hit(bool hurt)
    {
        flashColor = hurt ? Color.white : new Color(0.6f, 0.85f, 1f);
        flashStrength = hurt ? 0.9f : 0.6f;
        flashLeft = 0.12f;
    }

    void Update()
    {
        phase += Time.deltaTime;
        if (hot)
        {
            float bob = Mathf.Abs(Mathf.Sin(phase * 4f)) * 0.22f;
            arrow.transform.localPosition = new Vector3(0f, ArrowHeight + bob, 0f);
            float pulse = 0.5f + 0.5f * Mathf.Sin(phase * 6f);
            float grow = 1f + 0.25f * (phase * 1.5f % 1f);
            ring.transform.localScale = new Vector3(1.9f * grow, 1.9f * grow * 0.62f, 1f);
            ring.color = new Color(Amber.r, Amber.g, Amber.b, Mathf.Lerp(0.85f, 0.1f, phase * 1.5f % 1f));
            arrow.color = Color.Lerp(Amber, Color.white, pulse * 0.4f);
        }
        if (flashLeft > 0f) flashLeft -= Time.deltaTime;
        flash.enabled = flashLeft > 0f && flash.sharedMaterial != null && body != null;
        if (!flash.enabled) return;
        flash.sprite = body.sprite;
        flash.color = new Color(flashColor.r, flashColor.g, flashColor.b, flashStrength * Mathf.Clamp01(flashLeft / 0.12f));
    }

    static Sprite ArrowSprite
    {
        get
        {
            if (arrowSprite != null) return arrowSprite;
            string[] rows =
            {
                "ooooooooooo",
                "o#########o",
                ".o#######o.",
                "..o#####o..",
                "...o###o...",
                "....o#o....",
                ".....o.....",
            };
            var palette = new Dictionary<char, Color32>
            {
                { '#', new Color32(255, 255, 255, 255) },
                { 'o', new Color32(70, 30, 10, 255) },
            };
            return arrowSprite = PixelArt.FromText(rows, palette, 12f, new Vector2(0.5f, 0f));
        }
    }

    static Sprite RingSprite =>
        ringSprite != null ? ringSprite : (ringSprite = PixelArt.ToSprite(CombatSprites.RingTexture, CombatSprites.RingTexture.width, new Vector2(0.5f, 0.5f), SpriteMeshType.FullRect));

    // cracks down the column, more each stage, the last one glowing
    static Sprite Cracks(int seed, int stage)
    {
        int key = seed * 10 + stage;
        if (crackSprites.TryGetValue(key, out Sprite made) && made != null) return made;
        var pixels = new Color32[ArtWidth * ArtHeight];
        var dark = new Color32(28, 16, 14, 235);
        var glow = new Color32(255, 170, 70, 255);
        void Put(int x, int y, Color32 color)
        {
            if (x < 10 || x > 21 || y < 12 || y > 94) return;
            pixels[y * ArtWidth + x] = color;
        }
        for (int c = 0; c < stage; c++)
        {
            var rng = new System.Random(seed * 131 + c * 17 + 1);
            int x = rng.Next(11, 21), y = rng.Next(30 + c * 15, 92);
            int dx = rng.Next(2) == 0 ? -1 : 1;
            int length = rng.Next(16, 28);
            for (int i = 0; i < length; i++)
            {
                Put(x, y, dark);
                if (stage == 3 && (x * 31 + y * 17 + seed) % 4 == 0) Put(x + dx, y, glow);
                if (rng.NextDouble() < 0.12)
                    for (int b = 1; b <= 3; b++) Put(x - dx * b, y - b, dark);
                y -= rng.NextDouble() < 0.8 ? 1 : 0;
                if (rng.NextDouble() < 0.45) x += dx;
                if (x < 10 || x > 21)
                {
                    dx = -dx;
                    x = Mathf.Clamp(x, 10, 21);
                }
            }
        }
        var texture = new Texture2D(ArtWidth, ArtHeight, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        texture.SetPixels32(pixels);
        texture.Apply(false);
        made = PixelArt.ToSprite(texture, ArtPixelsPerUnit, new Vector2(0.5f, 0f), SpriteMeshType.FullRect);
        crackSprites[key] = made;
        return made;
    }
}
