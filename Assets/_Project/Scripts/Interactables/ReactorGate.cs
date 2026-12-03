using UnityEngine;
using UnityEngine.Rendering.Universal;

// fences and gates around the reactor
public class ReactorGate : MonoBehaviour
{
    public enum Kind { Fence, SideFence, Gate }

    const float PixelsPerUnit = 32f;
    const int FenceHeight = 46;
    const int GateHeight = 70;
    const int Header = 12;
    const int Post = 6;
    const int Track = 14;
    const float LampEvery = 1.5f;
    const float ShakeRange = 14f;

    static readonly Color32 Outline = new Color32(16, 14, 18, 255);
    static readonly Color32 Steel = new Color32(128, 132, 146, 255);
    static readonly Color32 SteelLit = new Color32(190, 196, 210, 255);
    static readonly Color32 SteelDark = new Color32(66, 66, 78, 255);
    static readonly Color32 Mesh = new Color32(120, 112, 108, 255);
    static readonly Color32 Hazard = new Color32(255, 200, 40, 255);
    static readonly Color32 HazardDark = new Color32(30, 26, 30, 255);
    static readonly Color ShutLamp = new Color(1f, 0.2f, 0.12f);
    static readonly Color OpenLamp = new Color(0.35f, 1f, 0.45f);
    static readonly Color IdleLamp = new Color(0.85f, 0.5f, 0.12f);

    public Kind kind = Kind.Fence;
    [Tooltip("How long it runs, in cells: across for a fence or gate, up the screen for a side fence.")]
    public float length = 3f;
    [Tooltip("A gate: solid while it's shut.")]
    public bool solid;
    public bool startsOpen;
    [Tooltip("Seconds to open all the way, and to slam shut.")]
    public float moveTime = 0.6f;
    public float slamTime = 0.3f;
    [SoundName] public string moveSound = "Blast Door";
    [SoundName] public string slamSound = "Debris Impact";

    public bool IsOpen => progress >= 1f;
    public bool IsShut => progress <= 0f;

    private Transform art, player;
    private SpriteRenderer shutter, edge;
    private SpriteRenderer[] lamps = new SpriteRenderer[0];
    private Light2D[] lights = new Light2D[0];
    private BoxCollider2D block;
    private int shutterHeight;
    private float progress;
    private bool wantOpen;

    void Awake()
    {
        art = new GameObject("Art").transform;
        art.SetParent(transform, false);
        art.localPosition = new Vector3(0f, DepthSort.FeetToCenter, 0f);
        DepthSort.Group(art.gameObject);
        Vector3 foot = new Vector3(0f, -DepthSort.FeetToCenter, 0f);
        int width = Mathf.Max(4, Mathf.RoundToInt(length * PixelsPerUnit));

        switch (kind)
        {
            case Kind.Fence:
                Piece("Fence", PixelArt.ToSprite(DrawFence(width), PixelsPerUnit, new Vector2(0.5f, 0f)), 0).transform.localPosition = foot;
                AddLamps(foot, FenceHeight / PixelsPerUnit, 3f, 0f);
                break;
            case Kind.SideFence:
                Piece("Fence", PixelArt.ToSprite(DrawSide(width), PixelsPerUnit, new Vector2(0.5f, 0f)), 0).transform.localPosition = foot;
                break;
            default:
                Piece("Frame", PixelArt.ToSprite(DrawFrame(width), PixelsPerUnit, new Vector2(0.5f, 0f)), 0).transform.localPosition = foot;
                shutterHeight = GateHeight - Header;
                shutter = Piece("Shutter", PixelArt.ToSprite(DrawShutter(width - Post * 2, shutterHeight), PixelsPerUnit, new Vector2(0.5f, 1f)), 1);
                shutter.transform.localPosition = foot + new Vector3(0f, shutterHeight / PixelsPerUnit, 0f);
                edge = Piece("Edge", CombatSprites.Square, 2);
                if (CombatSprites.EffectMaterial != null) edge.sharedMaterial = CombatSprites.EffectMaterial;
                if (solid)
                {
                    SpriteRenderer track = Piece("Track", PixelArt.ToSprite(DrawTrack(width), PixelsPerUnit, new Vector2(0.5f, 0.5f)), 1);
                    track.transform.SetParent(transform, false);
                    track.transform.localPosition = new Vector3(0f, 0.1f, 0f);
                    track.sortingLayerName = "FloorObject";
                    block = gameObject.AddComponent<BoxCollider2D>();
                    block.size = new Vector2(length, 0.7f);
                    block.offset = new Vector2(0f, 0.35f);
                }
                AddLamps(foot, (GateHeight - Header * 0.5f) / PixelsPerUnit, LampEvery, 0.8f);
                break;
        }
        wantOpen = startsOpen;
        progress = startsOpen ? 1f : 0f;
        Apply();
    }

    void Start()
    {
        GameObject found = GameObject.FindWithTag("Player");
        if (found != null) player = found.transform;
    }

    SpriteRenderer Piece(string pieceName, Sprite sprite, int order)
    {
        var piece = new GameObject(pieceName).AddComponent<SpriteRenderer>();
        piece.transform.SetParent(art, false);
        piece.sprite = sprite;
        piece.sortingLayerName = DepthSort.Layer;
        piece.sortingOrder = order;
        return piece;
    }

    void AddLamps(Vector3 foot, float height, float every, float brightness)
    {
        int count = Mathf.Max(1, Mathf.RoundToInt(length / every));
        lamps = new SpriteRenderer[count];
        lights = new Light2D[brightness > 0f ? Mathf.Min(count, 3) : 0];
        Sprite bulb = PixelArt.ToSprite(PixelArt.MakeTexture(6, 4, (x, y) => new Color32(255, 255, 255, 255)), PixelsPerUnit, new Vector2(0.5f, 0.5f));
        for (int i = 0; i < count; i++)
        {
            lamps[i] = Piece("Lamp", bulb, 4);
            lamps[i].transform.localPosition = foot + new Vector3(((i + 0.5f) / count - 0.5f) * length, height, 0f);
            if (CombatSprites.EffectMaterial != null) lamps[i].sharedMaterial = CombatSprites.EffectMaterial;
        }
        for (int i = 0; i < lights.Length; i++)
        {
            var light = new GameObject("Lamp Light").AddComponent<Light2D>();
            light.transform.SetParent(transform, false);
            light.transform.localPosition = new Vector3(((i + 0.5f) / lights.Length - 0.5f) * length, 1.2f, 0f);
            light.lightType = Light2D.LightType.Point;
            light.pointLightOuterRadius = 2.6f;
            light.falloffIntensity = 0.5f;
            light.intensity = brightness;
            light.shadowsEnabled = false;
            lights[i] = light;
        }
    }

    public void Open()
    {
        if (kind != Kind.Gate || wantOpen) return;
        wantOpen = true;
        Sfx.At(moveSound, transform.position, 0.8f, 1.1f);
    }

    public void Close()
    {
        if (kind != Kind.Gate || !wantOpen) return;
        wantOpen = false;
        Sfx.At(moveSound, transform.position, 1f, 0.8f);
    }

    void Update()
    {
        if (kind == Kind.SideFence) return;
        if (kind == Kind.Gate)
        {
            float target = wantOpen ? 1f : 0f;
            if (progress != target && (wantOpen || !solid || !Occupied()))
            {
                progress = Mathf.MoveTowards(progress, target, Time.deltaTime / Mathf.Max(0.01f, wantOpen ? moveTime : slamTime));
                if (progress <= 0f) Slam();
            }
        }
        Apply();
    }

    void Slam()
    {
        Sfx.At(slamSound, transform.position, solid ? 1f : 0.5f, 0.8f);
        for (float x = -length * 0.5f + 0.5f; x < length * 0.5f; x += 1.2f)
            HitEffects.Dust(transform.position + new Vector3(x, 0.1f, 0f), new Color(0.65f, 0.6f, 0.55f), solid ? 1.1f : 0.7f);
        if (!solid) return;
        LightFlash.Spawn(transform.position + Vector3.up, new Color(1f, 0.45f, 0.2f), length * 0.8f, 2.4f, 0.3f);
        if (player != null && Vector2.Distance(player.position, transform.position) < ShakeRange) CameraShake.Shake(0.6f);
    }

    void Apply()
    {
        float alert = ReactorLockdown.Alert;
        float blink = 0.55f + 0.45f * Mathf.Sin(Time.time * 8f);
        if (kind == Kind.Fence)
        {
            Color calm = Color.Lerp(IdleLamp, ShutLamp, alert);
            foreach (SpriteRenderer lamp in lamps) lamp.color = Color.Lerp(calm * 0.6f, calm, alert > 0f ? blink : 0.6f) + new Color(0f, 0f, 0f, 1f);
            return;
        }
        if (kind != Kind.Gate) return;
        float fallen = (1f - progress) * (1f - progress);
        float showing = Mathf.Max(2f / shutterHeight, wantOpen ? 1f - progress : fallen);
        shutter.transform.localScale = new Vector3(1f, showing, 1f);
        Color color = progress >= 1f ? OpenLamp : ShutLamp;
        Color lit = Color.Lerp(color * 0.55f, color, progress >= 1f ? 1f : blink);
        lit.a = 1f;
        foreach (SpriteRenderer lamp in lamps) lamp.color = lit;
        foreach (Light2D light in lights)
        {
            light.color = color;
            light.intensity = progress >= 1f ? 0.7f : 0.6f + 1.2f * blink * Mathf.Max(0.4f, alert);
        }
        edge.transform.localScale = new Vector3(length - Post * 2f / PixelsPerUnit, 3f / PixelsPerUnit, 1f);
        edge.transform.localPosition = new Vector3(0f, -DepthSort.FeetToCenter + shutterHeight * (1f - showing) / PixelsPerUnit + 1.5f / PixelsPerUnit, 0f);
        edge.color = lit;
        if (block != null) block.enabled = progress < 0.85f;
    }

    bool Occupied()
    {
        Vector2 center = (Vector2)transform.position + new Vector2(0f, 0.35f);
        foreach (Collider2D hit in Physics2D.OverlapBoxAll(center, new Vector2(length - 0.2f, 0.7f), 0f))
            if (!hit.isTrigger && hit != block && hit.attachedRigidbody != null && hit.attachedRigidbody.bodyType != RigidbodyType2D.Static) return true;
        return false;
    }

    static bool Edge(int x, int y, int w, int h) => x == 0 || y == 0 || x == w - 1 || y == h - 1;

    static Color32 Stripe(int x, int y, int wide) => (x + y) % (wide * 2) < wide ? Hazard : HazardDark;

    static Texture2D DrawFence(int width)
    {
        int h = FenceHeight + 4;
        return PixelArt.MakeTexture(width, h, (x, y) =>
        {
            bool post = x % 32 < 5 || x >= width - 5;
            if (y >= h - 10) return Edge(x, y, width, h) || y == h - 10 ? Outline : Stripe(x, y, 8);
            if (post) return x % 32 == 0 || x % 32 == 4 || x == width - 1 ? Outline : x % 32 == 1 ? SteelLit : Steel;
            if (y <= 7) return y == 0 || y == 7 ? Outline : y == 6 ? SteelLit : Steel;
            return ((x + y) % 6 == 0 || (x - y + 120) % 6 == 0) ? Mesh : default;
        });
    }

    static Texture2D DrawSide(int run)
    {
        int w = 10, h = run + FenceHeight + 2;
        return PixelArt.MakeTexture(w, h, (x, y) =>
        {
            if (y >= FenceHeight - 4 && y <= FenceHeight + run)
            {
                if (x == 0 || x == w - 1) return Outline;
                return Stripe(x, y, 8);
            }
            if (y <= FenceHeight && x >= 3 && x <= 6) return x == 3 ? SteelLit : x == 6 ? Outline : Steel;
            return default;
        });
    }

    static Texture2D DrawFrame(int width)
    {
        return PixelArt.MakeTexture(width, GateHeight, (x, y) =>
        {
            bool post = x < Post || x >= width - Post;
            if (y >= GateHeight - Header) return Edge(x, y, width, GateHeight) || y == GateHeight - Header ? Outline : Stripe(x, y, 8);
            if (post)
            {
                int from = x < Post ? x : width - 1 - x;
                return from == 0 || from == Post - 1 ? Outline : from == 1 ? SteelLit : Steel;
            }
            if (y <= 2) return y == 0 ? Outline : SteelDark;
            return default;
        });
    }

    static Texture2D DrawShutter(int width, int height)
    {
        return PixelArt.MakeTexture(width, height, (x, y) =>
        {
            if (x == 0 || x == width - 1 || y == 0 || y == height - 1) return Outline;
            if (y <= 14 || (y >= 30 && y <= 44)) return y == 14 || y == 30 || y == 44 ? Outline : Stripe(x, y, 10);
            int slat = y % 8;
            return slat == 0 ? Outline : slat == 7 ? SteelLit : slat == 1 ? SteelDark : Steel;
        });
    }

    static Texture2D DrawTrack(int width) =>
        PixelArt.MakeTexture(width, Track, (x, y) => Edge(x, y, width, Track) ? Outline : Stripe(x, y, 8));
}
