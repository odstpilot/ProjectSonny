using UnityEngine;

// a small picture drawn pixel by pixel, for the ending's shots
public class PixelFrame
{
    public const int Width = 320, Height = 180;

    static readonly int[] Bayer = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };

    public readonly Color32[] Pixels = new Color32[Width * Height];

    public static bool Inside(int x, int y) => x >= 0 && y >= 0 && x < Width && y < Height;
    public static float Dither(int x, int y) => (Bayer[(y & 3) * 4 + (x & 3)] + 0.5f) / 16f;

    public static Color32 Ramp(Color32[] ramp, float value, int x, int y)
    {
        int step = (int)(Mathf.Clamp01(value) * (ramp.Length - 1) + Dither(x, y));
        return ramp[step < ramp.Length ? step : ramp.Length - 1];
    }

    // brightness in flat steps, dithered between them
    public static float Steps(float value, int steps, int x, int y) => (int)(Mathf.Clamp01(value) * steps + Dither(x, y)) / (float)steps;

    public void Clear(Color32 color)
    {
        for (int i = 0; i < Pixels.Length; i++) Pixels[i] = color;
    }

    public void Set(int x, int y, Color32 color)
    {
        if (Inside(x, y)) Pixels[y * Width + x] = color;
    }

    public void Fill(int x0, int y0, int x1, int y1, Color32 color)
    {
        for (int y = Mathf.Max(0, y0); y <= y1 && y < Height; y++)
            for (int x = Mathf.Max(0, x0); x <= x1 && x < Width; x++)
                Pixels[y * Width + x] = color;
    }

    public void Add(int x, int y, Color32 color, float amount)
    {
        if (!Inside(x, y) || amount <= 0f) return;
        int i = y * Width + x;
        Color32 was = Pixels[i];
        Pixels[i] = new Color32(ToByte(was.r + color.r * amount), ToByte(was.g + color.g * amount), ToByte(was.b + color.b * amount), 255);
    }

    public void Mix(int x, int y, Color32 color, float amount)
    {
        if (!Inside(x, y) || amount <= 0f) return;
        int i = y * Width + x;
        Pixels[i] = Blend(Pixels[i], color, amount);
    }

    public void Glow(float cx, float cy, float radius, Color32 color, float strength)
    {
        for (int y = (int)(cy - radius); y <= cy + radius; y++)
            for (int x = (int)(cx - radius); x <= cx + radius; x++)
            {
                float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) / radius;
                if (d < 1f) Add(x, y, color, Steps((1f - d) * (1f - d) * strength, 10, x, y));
            }
    }

    public void Line(float x0, float y0, float x1, float y1, Color32 color, int thick = 1)
    {
        int steps = (int)Mathf.Max(Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0)) + 1;
        for (int i = 0; i <= steps; i++)
        {
            int x = (int)(x0 + (x1 - x0) * i / steps + 0.5f), y = (int)(y0 + (y1 - y0) * i / steps + 0.5f);
            for (int dy = 0; dy < thick; dy++)
                for (int dx = 0; dx < thick; dx++) Set(x + dx - thick / 2, y + dy - thick / 2, color);
        }
    }

    public static Color32 Blend(Color32 a, Color32 b, float t)
    {
        t = Mathf.Clamp01(t);
        return new Color32((byte)(a.r + (b.r - a.r) * t), (byte)(a.g + (b.g - a.g) * t), (byte)(a.b + (b.b - a.b) * t), 255);
    }

    public static Color32 Lit(Color32 color, Color light, float amount) =>
        new Color32(ToByte(color.r * light.r * amount), ToByte(color.g * light.g * amount), ToByte(color.b * light.b * amount), color.a);

    public static byte ToByte(float value) => value <= 0f ? (byte)0 : value >= 255f ? (byte)255 : (byte)value;

    // cloudy noise that tiles, worked out once
    const int CloudSize = 256;
    static float[] cloud;

    public static float Cloud(float x, float y)
    {
        if (cloud == null) MakeCloud();
        int ix = Mathf.FloorToInt(x) & (CloudSize - 1), iy = Mathf.FloorToInt(y) & (CloudSize - 1);
        return cloud[iy * CloudSize + ix];
    }

    static void MakeCloud()
    {
        var made = new float[CloudSize * CloudSize];
        float low = 1f, high = 0f;
        for (int y = 0; y < CloudSize; y++)
            for (int x = 0; x < CloudSize; x++)
            {
                float sum = 0f, weight = 0.5f;
                for (int cells = 4; cells <= 64; cells *= 2, weight *= 0.5f) sum += weight * Tiled(x, y, cells);
                made[y * CloudSize + x] = sum;
                low = Mathf.Min(low, sum);
                high = Mathf.Max(high, sum);
            }
        for (int i = 0; i < made.Length; i++) made[i] = (made[i] - low) / (high - low);
        cloud = made;
    }

    static float Tiled(int x, int y, int cells)
    {
        float u = x * cells / (float)CloudSize, v = y * cells / (float)CloudSize;
        int x0 = (int)u, y0 = (int)v;
        float fx = u - x0, fy = v - y0;
        fx = fx * fx * (3f - 2f * fx);
        fy = fy * fy * (3f - 2f * fy);
        float At(int cx, int cy) => TitleUI.Hash((cx & (cells - 1)) + (cy & (cells - 1)) * 131 + cells * 7919);
        return Mathf.Lerp(Mathf.Lerp(At(x0, y0), At(x0 + 1, y0), fx), Mathf.Lerp(At(x0, y0 + 1), At(x0 + 1, y0 + 1), fx), fy);
    }
}

// what every shot can do
public abstract class EndingScene
{
    public static readonly Color32[] Flame =
    {
        new Color32(34, 8, 12, 255), new Color32(88, 16, 18, 255), new Color32(160, 34, 20, 255), new Color32(226, 84, 26, 255),
        new Color32(255, 152, 52, 255), new Color32(255, 216, 124, 255), new Color32(255, 250, 228, 255),
    };
    protected static readonly Color32 Space = new Color32(5, 7, 14, 255);

    public abstract float Length { get; }
    public abstract void Draw(PixelFrame frame, float t);
    public virtual Vector2Int Shake(float t) => Vector2Int.zero;

    protected static float Over(float t, float from, float to) => TitleUI.Smooth(from, to, t);

    protected static void Stars(PixelFrame frame, int count, float drift, float t, int fromX, float dim)
    {
        for (int i = 0; i < count; i++)
        {
            float depth = 0.3f + 0.7f * TitleUI.Hash(i * 3 + 1);
            int span = PixelFrame.Width - fromX;
            int x = fromX + (int)Mathf.Repeat(TitleUI.Hash(i * 3 + 2) * span - drift * depth, span);
            int y = (int)(TitleUI.Hash(i * 3 + 3) * PixelFrame.Height);
            float twinkle = 0.75f + 0.25f * Mathf.Sin(t * (1f + depth * 2f) + i * 1.7f);
            float tint = TitleUI.Hash(i + 900);
            var color = tint < 0.2f ? new Color32(150, 200, 255, 255) : tint < 0.3f ? new Color32(255, 220, 170, 255) : new Color32(225, 232, 245, 255);
            frame.Add(x, y, color, depth * depth * twinkle * dim);
            if (depth > 0.96f)
            {
                frame.Add(x + 1, y, color, 0.3f * dim * twinkle);
                frame.Add(x - 1, y, color, 0.3f * dim * twinkle);
                frame.Add(x, y + 1, color, 0.3f * dim * twinkle);
                frame.Add(x, y - 1, color, 0.3f * dim * twinkle);
            }
        }
    }

    // a river of plasma, hot along the middle
    protected static float Plasma(float along, float across, float t)
    {
        float body = 1f - across * across;
        if (body <= 0f) return 0f;
        float fast = PixelFrame.Cloud(along * 0.9f - t * 95f, across * 34f + 40f + t * 4f);
        float slow = PixelFrame.Cloud(along * 0.45f - t * 48f + 90f, across * 22f + 170f);
        return Mathf.Clamp01(body * 0.75f + (fast * 0.65f + slow * 0.6f - 0.62f) * 1.15f * Mathf.Min(1f, body * 3f));
    }

    // a broken bit of rock, black with a hot edge
    protected static void Chunk(PixelFrame frame, float cx, float cy, float size, int seed, float turn, float ember)
    {
        if (size < 1.3f)
        {
            int x = (int)cx, y = (int)cy;
            frame.Set(x, y, PixelFrame.Ramp(Flame, 0.2f + 0.65f * ember, x, y));
            return;
        }
        const int Corners = 7;
        int reach = Mathf.CeilToInt(size * 1.3f);
        for (int dy = -reach; dy <= reach; dy++)
            for (int dx = -reach; dx <= reach; dx++)
            {
                float around = Mathf.Repeat(Mathf.Atan2(dy, dx) / (2f * Mathf.PI) + turn, 1f) * Corners;
                int corner = (int)around;
                float edge = size * Mathf.Lerp(0.45f + 0.8f * TitleUI.Hash(seed * 11 + corner), 0.45f + 0.8f * TitleUI.Hash(seed * 11 + (corner + 1) % Corners), around - corner);
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                int x = (int)cx + dx, y = (int)cy + dy;
                if (d > edge || !PixelFrame.Inside(x, y)) continue;
                float side = (-dx * 0.85f + dy * 0.4f) / size;
                bool rim = d > edge - 1.2f && side > 0.1f;
                float heat = rim ? 0.35f + 0.5f * ember : Mathf.Clamp01(0.12f + side * 0.2f) * (0.4f + 0.6f * ember);
                if (!rim && PixelFrame.Cloud((dx + seed * 17) * 7f, (dy + seed * 5) * 7f) > 0.66f) heat += 0.4f * ember;
                frame.Pixels[y * PixelFrame.Width + x] = PixelFrame.Ramp(Flame, heat, x, y);
            }
    }

    protected static void Burn(PixelFrame frame, int x, int y, float heat)
    {
        if (heat <= 0.03f) return;
        if (heat < 0.2f && PixelFrame.Dither(x, y) > heat * 5f) return;
        Color32 hot = PixelFrame.Ramp(Flame, heat, x, y);
        int i = y * PixelFrame.Width + x;
        Color32 was = frame.Pixels[i];
        frame.Pixels[i] = new Color32((byte)Mathf.Max(was.r, hot.r), (byte)Mathf.Max(was.g, hot.g), (byte)Mathf.Max(was.b, hot.b), 255);
    }
}

// earth as a ball of pixels that turns, and burns if it has to
public class EndingEarth
{
    const int MapWidth = 256, MapHeight = 128;
    const float Tilt = 0.3f;
    enum Ground : byte { Deep, Sea, Green, Dark, Sand, Ice }

    // where the land is, five degrees a row from the north pole down
    static readonly string[] Land =
    {
        "", "18-31", "12-20 22-32 39-40 55-56", "11-21 25-31 46-47 51-63", "0-1 3-7 8-22 25-29 31-33 38-41 42-71",
        "3-7 8-16 21 26-27 37-39 40-70", "4-5 9-16 21-23 35 37-39 40-63 67-68", "10-24 34-36 37-64 67", "11-24 35-63 64",
        "11-21 34-36 38-39 40-41 44-45 47-62 64", "12-20 34-35 37-38 40 41-47 48-60 61 63-64", "12-19 34-41 43-51 52-60 62",
        "13-16 19 33-42 43-45 46-48 49-59", "14-16 19-20 33-43 44-47 50-53 54-58 60", "15-18 21 33-43 44-46 50-52 55-57 60",
        "18-19 21 33-44 45 51 56-57 60", "20-24 34-45 52 56 59 61", "20-25 38-44 55-56 58-59 60", "20-27 38-43 56-57 58-59 60 62-64",
        "20-28 38-43 57-58 63-65", "21-28 39-43 45 62-63 64", "22-28 38-43 45 60-65", "22-27 39-42 45 59-65", "22-26 39-42 59-66",
        "22-25 40-41 59-62 63-66", "21-24 64-65 71", "21-23 65 70", "21-22", "21-22", "", "24", "22-24 43-67", "18-25 36-69",
        "8-27 33-71", "0-71", "0-71",
    };

    static readonly Color32[][] Shades =
    {
        Tones(14, 44, 92), Tones(26, 78, 138), Tones(74, 118, 62), Tones(52, 92, 66), Tones(186, 156, 98), Tones(224, 234, 242),
    };
    static readonly Color32 City = new Color32(255, 196, 96, 255);
    static readonly Color32 Air = new Color32(96, 176, 255, 255);
    static readonly Color32 AuroraGreen = new Color32(90, 255, 160, 255);

    static byte[] map;

    readonly int radius;
    readonly float[] east, level, height;

    public EndingEarth(int radius)
    {
        this.radius = radius;
        if (map == null) MakeMap();
        int size = radius * 2 + 1;
        east = new float[size * size];
        level = new float[size * size];
        height = new float[size * size];
        float sin = Mathf.Sin(Tilt), cos = Mathf.Cos(Tilt);
        for (int py = -radius; py <= radius; py++)
            for (int px = -radius; px <= radius; px++)
            {
                int i = (py + radius) * size + px + radius;
                float nx = px / (radius + 0.4f), ny = py / (radius + 0.4f);
                float flat = nx * nx + ny * ny;
                if (flat > 1f)
                {
                    height[i] = -1f;
                    continue;
                }
                float nz = Mathf.Sqrt(1f - flat);
                float ty = ny * cos + nz * sin, tz = nz * cos - ny * sin;
                height[i] = nz;
                east[i] = Mathf.Atan2(nx, tz) / (2f * Mathf.PI);
                level[i] = Mathf.Asin(Mathf.Clamp(ty, -1f, 1f)) / Mathf.PI + 0.5f;
            }
    }

    static Color32[] Tones(int r, int g, int b)
    {
        float[] lit = { 0.1f, 0.26f, 0.5f, 0.76f, 1f, 1.16f };
        var tones = new Color32[lit.Length];
        for (int i = 0; i < lit.Length; i++)
            tones[i] = new Color32(PixelFrame.ToByte(r * lit[i]), PixelFrame.ToByte(g * lit[i]), PixelFrame.ToByte(b * lit[i] + 6f * (1f - lit[i])), 255);
        return tones;
    }

    static void MakeMap()
    {
        const int Columns = 72;
        var land = new bool[Land.Length, Columns];
        for (int row = 0; row < Land.Length; row++)
            foreach (string part in Land[row].Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries))
            {
                string[] ends = part.Split('-');
                for (int c = int.Parse(ends[0]); c <= int.Parse(ends[ends.Length - 1]); c++) land[row, c] = true;
            }
        float At(int row, int column) => row >= 0 && row < Land.Length && land[row, (column + Columns) % Columns] ? 1f : 0f;

        map = new byte[MapWidth * MapHeight];
        for (int y = 0; y < MapHeight; y++)
            for (int x = 0; x < MapWidth; x++)
            {
                float u = x / (float)MapWidth, v = y / (float)MapHeight;
                float rough = PixelFrame.Cloud(x, y * 1.9f) - 0.5f;
                float c = u * Columns - 0.5f, r = (1f - v) * Land.Length - 0.5f;
                int c0 = Mathf.FloorToInt(c), r0 = Mathf.FloorToInt(r);
                float fc = c - c0, fr = r - r0;
                float shore = Mathf.Lerp(Mathf.Lerp(At(r0, c0), At(r0, c0 + 1), fc), Mathf.Lerp(At(r0 + 1, c0), At(r0 + 1, c0 + 1), fc), fr) + rough * 0.55f;
                float north = v * 180f - 90f, longitude = u * 360f - 180f;
                Ground ground;
                if (north > 79f + rough * 12f || north < -68f + rough * 8f || (shore > 0.5f && north > 60f && longitude > -56f && longitude < -20f)) ground = Ground.Ice;
                else if (shore <= 0.5f) ground = shore > 0.3f ? Ground.Sea : Ground.Deep;
                else if ((north > 14f + rough * 8f && north < 34f + rough * 8f && longitude > -18f && longitude < 62f)
                         || (north < -19f && north > -31f && longitude > 117f && longitude < 144f + rough * 14f)) ground = Ground.Sand;
                else ground = north > 50f + rough * 20f || Mathf.Abs(north) < 9f + rough * 10f ? Ground.Dark : Ground.Green;
                map[y * MapWidth + x] = (byte)ground;
            }
    }

    // burnt runs 0 to 1 as the fire crosses it, cooled 0 to 1 as the embers die
    public void Draw(PixelFrame frame, int cx, int cy, Vector3 sun, float turn, float burnt, float cooled, float aurora, float warm, float t)
    {
        sun.Normalize();
        int size = radius * 2 + 1;
        for (int py = -radius; py <= radius; py++)
            for (int px = -radius; px <= radius; px++)
            {
                int x = cx + px, y = cy + py;
                int i = (py + radius) * size + px + radius;
                float nz = height[i];
                if (nz < 0f || !PixelFrame.Inside(x, y)) continue;
                float nx = px / (float)radius, ny = py / (float)radius;
                float facing = nx * sun.x + ny * sun.y + nz * sun.z;
                float u = Mathf.Repeat(east[i] + 0.53f + turn, 1f), v = level[i];
                int mx = (int)(u * MapWidth) & (MapWidth - 1), my = Mathf.Min(MapHeight - 1, (int)(v * MapHeight));
                int ground = map[my * MapWidth + mx];
                float daylight = TitleUI.Smooth(-0.12f, 0.95f, facing);
                float clouds = PixelFrame.Cloud(mx * 2f + t * 1.1f + 96f, my * 5f + 40f) * 0.65f + PixelFrame.Cloud(mx * 5f + t * 1.6f, my * 8f + 150f) * 0.35f;
                bool cloudy = clouds > 0.585f && daylight > 0.1f;
                Color32 color = PixelFrame.Ramp(Shades[cloudy ? (int)Ground.Ice : ground], daylight, x, y);
                if (daylight < 0.16f && !cloudy && ground >= (int)Ground.Green && ground < (int)Ground.Ice && TitleUI.Hash(mx * 57 + my * 1013) > 1.12f - 0.42f * PixelFrame.Cloud(mx * 7f + 50f, my * 7f))
                    color = PixelFrame.Blend(color, City, 0.9f);
                float edge = Mathf.Pow(1f - nz, 2.4f) * TitleUI.Smooth(-0.35f, 0.6f, facing);
                color = PixelFrame.Blend(color, Air, PixelFrame.Steps(edge * 0.85f, 5, x, y));
                if (warm > 0f) color = PixelFrame.Blend(color, new Color32(255, 178, 96, 255), PixelFrame.Steps(warm * Mathf.Clamp01(ny * 1.2f - 0.1f) * (1.15f - nz * 0.7f), 6, x, y));
                if (aurora > 0f && Mathf.Abs(v - 0.87f) < 0.035f)
                    color = PixelFrame.Blend(color, AuroraGreen, aurora * Mathf.Clamp01(PixelFrame.Cloud(mx * 3f + t * 14f, 60f) * 1.7f - 0.35f));

                if (burnt > 0f)
                {
                    float rough = PixelFrame.Cloud(mx * 2.2f, my * 2.8f);
                    float since = burnt * 1.8f - ((nx + 1f) * 0.56f + rough * 0.34f);
                    if (since > 0f)
                    {
                        float crack = 1f - Mathf.Clamp01(Mathf.Abs(PixelFrame.Cloud(mx * 1.3f + 11f, my * 1.5f + 77f) - 0.5f) * 13f);
                        float fresh = Mathf.Clamp01(1f - since * 3.4f);
                        float heat = Mathf.Max(fresh, (0.14f + rough * 0.22f + crack * 0.62f) * (0.85f + 0.15f * Mathf.Sin(t * 6f + rough * 25f)) * (1f - cooled));
                        color = PixelFrame.Ramp(EndingScene.Flame, heat, x, y);
                        color = PixelFrame.Lit(color, Color.white, 0.45f + 0.55f * Mathf.Max(nz, fresh));
                    }
                }
                frame.Pixels[y * PixelFrame.Width + x] = color;
            }

        // the air around it
        float gone = Mathf.Clamp01(burnt * 2f);
        for (int y = cy - radius - 5; y <= cy + radius + 5; y++)
            for (int x = cx - radius - 5; x <= cx + radius + 5; x++)
            {
                float dx = x - cx, dy = y - cy;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                if (d <= radius + 0.4f || d > radius + 5f) continue;
                float side = TitleUI.Smooth(-0.5f, 0.7f, (dx * sun.x + dy * sun.y) / d);
                float thin = 1f - (d - radius) / 5f;
                frame.Add(x, y, Air, PixelFrame.Steps(thin * thin * (0.12f + 0.6f * side) * (1f - gone), 7, x, y));
                if (aurora > 0f && dy > radius * 0.72f) frame.Add(x, y, AuroraGreen, aurora * thin * 0.7f * PixelFrame.Cloud(x * 5f + t * 10f, 90f));
            }
    }
}

// the flare going past, or not
public class EarthShot : EndingScene
{
    const int Radius = 43;
    const int Chunks = 130;
    const float Arrive = 3.2f, Flash = 10.2f;

    readonly bool safe;
    readonly EndingEarth earth = new EndingEarth(Radius);

    public EarthShot(bool safe) => this.safe = safe;

    public override float Length => safe ? 15f : 17.5f;

    // seconds the flare first reaches it, and the moment it's gone, for the sounds
    public static float ArriveAt => Arrive;
    public static float FlashAt => Flash;

    public override Vector2Int Shake(float t)
    {
        if (safe) return Vector2Int.zero;
        float hard = t < Flash ? Over(t, Arrive, 8f) * 1.4f : 3f * (1f - Over(t, Flash, Flash + 2f));
        int beat = (int)(t * 24f);
        return new Vector2Int((int)((TitleUI.Hash(beat) - 0.5f) * 2f * hard), (int)((TitleUI.Hash(beat + 500) - 0.5f) * 2f * hard));
    }

    public override void Draw(PixelFrame frame, float t)
    {
        frame.Clear(Space);
        float rise = Over(t, 0f, 9f);
        int cx = 206 - (int)(t * 0.7f), cy = (int)Mathf.Lerp(62f, 76f, rise);
        float warmth = Over(t, 0.5f, 5f) * (1f - Over(t, safe ? 10f : Flash, safe ? 14.5f : Flash + 4f));
        Haze(frame, t, warmth);
        Stars(frame, 260, t * 5f, t, 0, 1f - 0.45f * warmth);

        if (safe)
        {
            float there = Over(t, 4f, 7f) * (1f - Over(t, 10.5f, 14f));
            earth.Draw(frame, cx, cy, new Vector3(-0.72f, 0.3f, 0.5f), t * 0.0045f, 0f, 0f, there, there * 0.8f, t);
            Stream(frame, t, Mathf.Lerp(-40f, 420f, TitleUI.Phase(t, 2.4f, 5.2f)), Over(t, 9.5f, 14f), 0f, cx, cy);
            return;
        }

        float burnt = TitleUI.Phase(t, Arrive + 0.6f, Flash - 0.4f);
        if (t < Flash)
        {
            float front = Mathf.Lerp(-40f, 420f, TitleUI.Phase(t, 2.4f, 5.6f));
            Stream(frame, t, front, 0f, 1f, cx, cy);
            earth.Draw(frame, cx, cy, new Vector3(-0.72f, 0.3f, 0.5f), t * 0.0045f, burnt, 0f, 0f, 0f, t);
            Sheath(frame, t, burnt, cx, cy);
        }
        else
        {
            Stream(frame, t, 420f, Over(t, Flash + 0.2f, Flash + 5f), 1f, cx, cy);
            Wreck(frame, t - Flash, cx, cy);
        }
        float white = t < Flash ? Over(t, Flash - 0.7f, Flash) : 1f - Over(t, Flash + 0.1f, Flash + 1.5f);
        if (white <= 0f) return;
        for (int y = 0; y < PixelFrame.Height; y++)
            for (int x = 0; x < PixelFrame.Width; x++)
            {
                float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
                float heat = Mathf.Clamp01(white * 2.1f - d / 240f);
                if (heat > 0f) frame.Mix(x, y, PixelFrame.Ramp(Flame, heat * 1.1f, x, y), PixelFrame.Steps(heat * 1.2f, 8, x, y));
            }
    }

    void Haze(PixelFrame frame, float t, float warmth)
    {
        var blue = new Color32(26, 48, 84, 255);
        var orange = new Color32(190, 70, 26, 255);
        for (int y = 0; y < PixelFrame.Height; y++)
            for (int x = 0; x < PixelFrame.Width; x++)
            {
                float smoke = PixelFrame.Cloud(x * 0.55f + t * 0.8f, y * 0.8f + 120f);
                frame.Add(x, y, blue, PixelFrame.Steps((smoke - 0.45f) * 0.7f, 8, x, y));
                float side = 1f - x / 250f;
                if (side > 0f && warmth > 0f) frame.Add(x, y, orange, PixelFrame.Steps(side * side * warmth * (0.35f + 0.4f * smoke), 10, x, y));
            }
    }

    // aim 0 goes over the top of it, 1 goes straight through
    void Stream(PixelFrame frame, float t, float front, float thinned, float aim, int cx, int cy)
    {
        if (thinned >= 1f) return;
        for (int x = 0; x < PixelFrame.Width; x++)
        {
            float lead = front - x;
            if (lead <= 0f) continue;
            float tip = Mathf.Clamp01(lead / 70f);
            float miss = 112f + x * 0.07f + 4f * Mathf.Sin(x * 0.022f + t * 0.5f) + 12f * Over(x, 100f, 190f);
            float hit = Mathf.Lerp(102f, cy, Mathf.Clamp01(x / (float)cx)) + 3f * Mathf.Sin(x * 0.03f + t * 0.7f);
            float middle = Mathf.Lerp(miss, hit, aim);
            float half = Mathf.Lerp(14f, 38f, aim) * Mathf.Sqrt(tip) * (1f - thinned * 0.7f);
            if (aim > 0f && x > cx) half *= 1f + (x - cx) * 0.004f;
            for (int y = Mathf.Max(0, (int)(middle - half * 1.6f)); y <= middle + half * 1.6f && y < PixelFrame.Height; y++)
            {
                float across = (y - middle) / half;
                float heat = Plasma(x, across, t) * (1f - thinned) * (0.55f + 0.45f * tip);
                float spill = Mathf.Clamp01(1.6f - Mathf.Abs(across)) * 0.14f * (1f - thinned);
                Burn(frame, x, y, Mathf.Max(heat, spill));
            }
        }
    }

    // fire wrapping round it and pulling the air off behind
    void Sheath(PixelFrame frame, float t, float burnt, int cx, int cy)
    {
        if (burnt <= 0f) return;
        float strength = Mathf.Min(1f, burnt * 3f);
        for (int x = cx - Radius - 12; x < PixelFrame.Width; x++)
        {
            float along = (x - cx) / (float)Radius;
            float half = along < 0f ? Mathf.Sqrt(Mathf.Max(0f, 1.36f - along * along)) * Radius : Radius * (1.17f + along * 0.14f);
            if (half < 1f) continue;
            for (int y = (int)(cy - half); y <= cy + half; y++)
            {
                if (!PixelFrame.Inside(x, y)) continue;
                float dx = (x - cx) / (float)Radius, dy = (y - cy) / (float)Radius;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                if (d < 1f) continue;
                float bow = Mathf.Clamp01(1f - (d - 1f) / 0.2f);
                float tail = Mathf.Clamp01(Mathf.Abs(dy) * 1.1f) * Mathf.Clamp01(1f - (Mathf.Abs(y - cy) / half - 0.75f) * 4f);
                float rim = Mathf.Lerp(bow, tail, Over(along, -0.5f, 0.6f));
                float rush = PixelFrame.Cloud(x * 0.8f - t * 130f, y * 1.7f + 33f);
                Burn(frame, x, y, Mathf.Clamp01(rim * 0.75f + (rush - 0.4f) * 0.8f) * strength);
            }
        }
    }

    void Wreck(PixelFrame frame, float since, int cx, int cy)
    {
        float spread = 1f - Mathf.Exp(-since * 0.55f);
        float cooled = Over(since, 1f, 7f);
        var dust = new Color32(150, 52, 24, 255);
        for (int y = cy - 90; y <= cy + 90; y++)
            for (int x = cx - 120; x <= cx + 130; x++)
            {
                float dx = (x - cx - spread * 10f) / (64f + spread * 52f), dy = (y - cy) / (46f + spread * 22f);
                float d = dx * dx + dy * dy;
                if (d >= 1f) continue;
                float smoke = PixelFrame.Cloud(x * 1.1f - since * 3f, y * 1.4f + 20f);
                frame.Add(x, y, dust, PixelFrame.Steps((1f - d) * (smoke - 0.28f) * (1.15f - 0.85f * cooled), 9, x, y));
            }
        for (int i = 0; i < Chunks; i++)
        {
            float angle = TitleUI.Hash(i * 5 + 1) * Mathf.PI * 2f, away = Mathf.Sqrt(TitleUI.Hash(i * 5 + 2));
            float speed = 0.3f + 1.5f * TitleUI.Hash(i * 5 + 3) * away;
            float px = cx + Mathf.Cos(angle) * away * Radius * (0.75f + spread * speed) + spread * 14f + since * 0.8f;
            float py = cy + Mathf.Sin(angle) * away * Radius * (0.75f + spread * speed * 0.72f);
            float size = 0.7f + 8.5f * Mathf.Pow(TitleUI.Hash(i * 5 + 4), 5f);
            float ember = (1f - cooled * 0.75f) * (0.5f + 0.5f * TitleUI.Hash(i * 5 + 5));
            Chunk(frame, px, py, size, i + 3, since * (TitleUI.Hash(i + 70) - 0.5f) * 0.12f, ember);
        }
    }
}

// the technician at the window, from the side, with sonny dead behind them
public class WindowShot : EndingScene
{
    public const float WakeSeconds = 5.5f;
    const int Floor = 46, Ceiling = 146, Glass = 197;
    const int FeetX = 173;
    const int ArtWidth = 49, ArtHeight = 61, BoxWidth = 74, BoxHeight = 106;
    const int BoxX = 20;

    static readonly Color32 Deck = new Color32(44, 48, 58, 255);
    static readonly Color32 DeckEdge = new Color32(96, 104, 118, 255);
    static readonly Color32 Under = new Color32(16, 18, 24, 255);
    static readonly Color32 Ink = new Color32(48, 63, 81, 255);
    static readonly Color32 Suit = new Color32(206, 222, 228, 255);
    static readonly Color32 Glove = new Color32(176, 71, 52, 255);
    static readonly Color32 Waking = new Color32(255, 42, 26, 255);

    readonly bool safe;
    readonly float length;
    readonly Color32[] person, box;
    readonly EndingEarth earth = new EndingEarth(13);
    readonly Color32[] wall = new Color32[PixelFrame.Width * PixelFrame.Height];
    readonly int[] front = new int[ArtHeight * 2], back = new int[ArtHeight * 2];

    public WindowShot(bool safe, Color32[] person, Color32[] box, float seconds)
    {
        this.safe = safe;
        this.person = person;
        this.box = box;
        length = seconds;
        BuildWall();
        for (int layer = 0; layer < 2; layer++)
            for (int y = 0; y < ArtHeight; y++)
            {
                int row = layer * ArtHeight + y;
                front[row] = -1;
                back[row] = ArtWidth;
                for (int x = 0; x < ArtWidth; x++)
                {
                    if (person[y * ArtWidth * 2 + layer * ArtWidth + x].a == 0) continue;
                    front[row] = x;
                    back[row] = Mathf.Min(back[row], x);
                }
            }
    }

    public override float Length => length;
    public float WakeAt => length - WakeSeconds;

    // how hard the station's shaking, 0 to 1
    float Rumble(float t)
    {
        if (safe) return 0f;
        float wave = Mathf.Max(0f, Mathf.Sin(t * 0.9f) * 0.6f + Mathf.Sin(t * 2.3f + 1f) * 0.4f);
        return 0.22f + 0.78f * wave;
    }

    public override Vector2Int Shake(float t)
    {
        float hard = Rumble(t) * 1.9f;
        int beat = (int)(t * 24f);
        return new Vector2Int((int)((TitleUI.Hash(beat) - 0.5f) * 2f * hard), (int)((TitleUI.Hash(beat + 700) - 0.5f) * 2f * hard));
    }

    void BuildWall()
    {
        for (int y = Floor; y < Ceiling; y++)
            for (int x = 0; x < Glass; x++)
            {
                int seam = x % 31;
                float shade = 0.8f + 0.2f * PixelFrame.Cloud(x * 2f, y * 2f);
                var color = new Color32(58, 64, 78, 255);
                if (seam == 0) color = new Color32(30, 34, 43, 255);
                else if (seam == 1) color = new Color32(76, 84, 100, 255);
                else if (y == 118 || y == 70) color = new Color32(36, 40, 50, 255);
                else if (y < Floor + 4) color = new Color32(34, 38, 46, 255);
                else if (y >= 128 && y <= 132) color = y == 132 ? new Color32(104, 112, 126, 255) : y == 128 ? new Color32(36, 40, 48, 255) : new Color32(72, 78, 90, 255);
                else if ((seam == 4 || seam == 27) && (y == 114 || y == 74 || y == 66)) color = new Color32(92, 100, 114, 255);
                wall[y * PixelFrame.Width + x] = PixelFrame.Lit(color, Color.white, shade);
            }
        // dead racks and a dead monitor
        Cabinet(100, 124, 100);
        Cabinet(2, 18, 92);
        for (int y = 84; y <= 106; y++)
            for (int x = 66; x <= 96; x++)
                wall[y * PixelFrame.Width + x] = x == 66 || x == 96 || y == 84 || y == 106 ? new Color32(84, 92, 106, 255) : new Color32(12, 14, 19, 255);
    }

    void Cabinet(int x0, int x1, int top)
    {
        for (int y = Floor; y <= top; y++)
            for (int x = x0; x <= x1; x++)
            {
                bool edge = x == x0 || x == x1 || y == top;
                bool slot = (y - Floor) % 7 < 2;
                wall[y * PixelFrame.Width + x] = edge ? new Color32(88, 96, 110, 255) : slot ? new Color32(16, 18, 24, 255) : new Color32(46, 51, 62, 255);
            }
    }

    public override void Draw(PixelFrame frame, float t)
    {
        float wake = Over(t, WakeAt, WakeAt + 1.6f);
        if (wake > 0f && wake < 1f && PixelFrame.Cloud(t * 260f, 8f) > 0.55f) wake *= 0.25f;
        // flare light crossing the room
        float sweep = Mathf.Lerp(250f, -60f, Mathf.Repeat(t / (safe ? 9f : 3.4f), 1f));
        float flicker = safe ? 0.94f + 0.06f * Mathf.Sin(t * 1.3f) : 0.62f + 0.38f * PixelFrame.Cloud(t * 120f, 200f);
        Color light = safe ? new Color(1f, 0.83f, 0.6f) : new Color(1f, 0.4f, 0.2f);

        Outside(frame, t);
        Inside(frame, t, light, flicker, sweep, wake);
        Hull(frame, light, flicker);
        Sonny(frame, t, light, flicker, wake);
        Person(frame, t, light, flicker, wake);
        Dust(frame, t, light, flicker);
        if (wake > 0f) Eyes(frame, t);
    }

    void Outside(PixelFrame frame, float t)
    {
        frame.Fill(Glass, 0, PixelFrame.Width - 1, PixelFrame.Height - 1, Space);
        float drift = t * 0.45f;
        int cx = 270 - (int)(drift * 0.8f), cy = 102 + (int)(t * 0.18f);
        for (int y = 0; y < PixelFrame.Height; y++)
            for (int x = Glass; x < PixelFrame.Width; x++)
            {
                float smoke = PixelFrame.Cloud((x + drift) * 0.9f, y * 1.1f + 60f);
                frame.Add(x, y, safe ? new Color32(34, 58, 96, 255) : new Color32(120, 26, 14, 255), PixelFrame.Steps((smoke - (safe ? 0.42f : 0.25f)) * 0.8f, 8, x, y));
            }
        Stars(frame, safe ? 130 : 60, t * 2.4f, t, Glass, safe ? 1f : 0.5f);

        if (safe)
        {
            frame.Glow(cx, cy, 34f, new Color32(70, 130, 220, 255), 0.5f);
            earth.Draw(frame, cx, cy, new Vector3(0.62f, 0.36f, 0.6f), t * 0.006f, 0f, 0f, 0.6f * (1f - Over(t, 2f, length * 0.7f)), 0f, t);
            River(frame, t, 1f - Over(t, length * 0.15f, length * 0.75f));
        }
        else
        {
            float blown = 0.5f + t * 0.035f;
            River(frame, t, 0.9f);
            frame.Glow(cx, cy, 44f, new Color32(255, 90, 30, 255), 0.5f + 0.12f * Mathf.Sin(t * 5f));
            for (int i = 0; i < 80; i++)
            {
                float angle = TitleUI.Hash(i * 4 + 11) * Mathf.PI * 2f, away = Mathf.Sqrt(TitleUI.Hash(i * 4 + 12)) * 30f * blown * (0.5f + TitleUI.Hash(i * 4 + 13));
                int x = (int)(cx + Mathf.Cos(angle) * away * 1.25f), y = (int)(cy + Mathf.Sin(angle) * away * 0.8f);
                if (x <= Glass + 8) continue;
                float ember = 0.35f + 0.6f * TitleUI.Hash(i * 4 + 14) * (0.8f + 0.2f * Mathf.Sin(t * 6f + i));
                frame.Set(x, y, PixelFrame.Ramp(Flame, ember, x, y));
                if (i % 7 == 0)
                {
                    frame.Set(x + 1, y, PixelFrame.Ramp(Flame, ember * 0.5f, x, y));
                    frame.Set(x, y - 1, PixelFrame.Ramp(Flame, ember * 0.3f, x, y));
                }
            }
            for (int i = 0; i < 9; i++)
            {
                float angle = i * 2.4f + 0.5f, away = (6f + 2.7f * i) * blown;
                float x = cx + Mathf.Cos(angle) * away * 1.2f, y = cy + Mathf.Sin(angle) * away * 0.75f;
                if (x > Glass + 14) Chunk(frame, x, y, 5.6f - i * 0.45f, i + 40, t * 0.01f * (i % 3 - 1), 0.8f);
            }
        }
        Wing(frame, t);
    }

    void River(PixelFrame frame, float t, float strength)
    {
        if (strength <= 0.02f) return;
        for (int x = Glass + 8; x < PixelFrame.Width; x++)
        {
            float middle = safe ? 139f + (x - Glass) * 0.1f + 2f * Mathf.Sin(x * 0.05f + t * 0.6f) : 96f + (x - Glass) * 0.06f + 4f * Mathf.Sin(x * 0.06f + t);
            float half = safe ? 7f : 26f;
            for (int y = (int)(middle - half); y <= middle + half; y++)
            {
                if (!PixelFrame.Inside(x, y)) continue;
                float heat = Plasma(-x, (y - middle) / half, t * (safe ? 0.5f : 1.1f)) * strength;
                Burn(frame, x, y, safe ? heat * 0.9f : heat * 0.62f - 0.12f);
            }
        }
    }

    // one wing of the solar array, square to the sun or wrenched out of line
    void Wing(PixelFrame frame, float t)
    {
        frame.Line(204, 24, 236, 38, PixelFrame.Lit(new Color32(88, 96, 112, 255), safe ? Color.white : new Color(1f, 0.5f, 0.4f), 1f), 2);
        float lean = safe ? 0.3f : 0.62f;
        float glintAt = Mathf.Repeat(t * 14f, 190f) - 40f;
        for (int y = 20; y < 110; y++)
            for (int x = 216; x < PixelFrame.Width; x++)
            {
                float along = (x - 232 + 0.45f * (y - 24)) / (1f + 0.45f * lean), row = y - 24 - along * lean;
                if (along < 0f || along >= 78f || row < 0f || row >= 26f) continue;
                if (!safe && along > 40f && PixelFrame.Cloud(along * 5f, row * 7f) > 0.55f - (along - 40f) * 0.008f) continue;
                bool grid = (int)along % 9 == 0 || (int)row % 8 == 0 || row >= 25f;
                float glint = Mathf.Clamp01(1f - Mathf.Abs(along - row - glintAt) / 7f);
                Color32 color = grid ? (safe ? new Color32(120, 150, 196, 255) : new Color32(150, 84, 62, 255)) : (safe ? new Color32(24, 44, 88, 255) : new Color32(18, 9, 15, 255));
                frame.Set(x, y, PixelFrame.Blend(color, safe ? new Color32(255, 226, 170, 255) : new Color32(255, 120, 50, 255), PixelFrame.Steps(glint * 0.8f, 5, x, y)));
            }
    }

    void Inside(PixelFrame frame, float t, Color light, float flicker, float sweep, float wake)
    {
        float ambient = safe ? 0.3f : 0.25f;
        float alarm = safe ? 0f : 0.5f + 0.5f * Mathf.Sin(t * 4.2f);
        float head = FeetX + 8f;
        var cold = new Color(0.62f, 0.74f, 1f);
        Color32 haze = PixelFrame.Lit(new Color32(255, 255, 255, 255), light, 1f);
        for (int x = 0; x < Glass; x++)
        {
            float from = Glass - x;
            float top = 140f - from * 0.34f, shadowTop = 104f - (head - x) * 0.34f;
            float reach = Mathf.Clamp01(1.12f - from / 225f) * flicker * (1f + 0.55f * Mathf.Exp(-(x - sweep) * (x - sweep) / 900f));
            float lamp = alarm * Mathf.Clamp01(1f - Mathf.Abs(x - 88f) / 70f) * 0.38f;
            for (int y = Floor; y < Ceiling; y++)
            {
                float beam = y < top ? Mathf.Min(1f, (top - y) * 0.2f) * reach : 0f;
                // the technician's own shadow down the beam
                if (x < FeetX - 12 && y < shadowTop && y > shadowTop - 32f) beam *= 0.35f;
                else if (x < FeetX - 4 && y <= shadowTop - 32f && y > shadowTop - 56f && x > FeetX - 100) beam *= 0.62f;
                float lit = PixelFrame.Steps(ambient + beam * 0.7f, 14, x, y);
                frame.Pixels[y * PixelFrame.Width + x] = PixelFrame.Lit(wall[y * PixelFrame.Width + x], Color.Lerp(cold, light, beam * 1.6f), lit * 1.45f);
                if (beam > 0f) frame.Add(x, y, haze, PixelFrame.Steps(beam * 0.15f, 28, x, y));
                if (lamp > 0f && y > 108) frame.Add(x, y, Waking, PixelFrame.Steps(lamp * (y - 108) / 38f, 10, x, y));
                if (wake <= 0f) continue;
                float d = Mathf.Sqrt((x - 57f) * (x - 57f) + (y - 98f) * (y - 98f));
                frame.Add(x, y, Waking, PixelFrame.Steps(wake * Mathf.Clamp01(1f - d / 135f) * 0.44f, 12, x, y));
            }
        }

        // the deck and what's under it, the ceiling and what's over it
        for (int x = 0; x < Glass + 8; x++)
        {
            float glare = Mathf.Clamp01(1.1f - (Glass - x) / 190f) * flicker * (1f + 0.5f * Mathf.Exp(-(x - sweep) * (x - sweep) / 900f));
            float shade = x < FeetX + 2 ? 1f - 0.7f * Mathf.Clamp01((x - FeetX + 92) / 26f) : 1f;
            for (int y = 0; y < Floor; y++)
            {
                bool plate = y >= Floor - 5;
                bool pipe = (y >= 31 && y <= 35) || (y >= 25 && y <= 27);
                Color32 color = y == Floor - 1 ? DeckEdge : plate ? Deck
                    : x % 40 < 3 ? new Color32(48, 53, 64, 255)
                    : pipe ? (y == 35 || y == 27 ? new Color32(84, 92, 106, 255) : new Color32(46, 51, 62, 255)) : Under;
                float k = plate ? ambient + glare * 0.9f * shade : 0.42f;
                frame.Pixels[y * PixelFrame.Width + x] = PixelFrame.Lit(color, plate ? Color.Lerp(Color.white, light, 0.8f) : cold, PixelFrame.Steps(k, 9, x, y) * 1.2f);
                if (wake > 0f && plate) frame.Add(x, y, Waking, wake * 0.4f * Mathf.Clamp01(1f - Mathf.Abs(x - 57f) / 125f));
            }
            for (int y = Ceiling; y < PixelFrame.Height; y++)
            {
                Color32 color = y == Ceiling ? new Color32(70, 76, 88, 255) : y < Ceiling + 4 ? Deck : x % 40 < 3 || y == 155 ? new Color32(48, 53, 64, 255) : Under;
                frame.Pixels[y * PixelFrame.Width + x] = PixelFrame.Lit(color, cold, 0.55f);
            }
        }
        if (safe) return;
        // the alarm lamp
        frame.Fill(84, Ceiling - 3, 92, Ceiling - 1, new Color32(40, 18, 18, 255));
        frame.Fill(86, Ceiling - 5, 90, Ceiling - 3, PixelFrame.Blend(new Color32(80, 16, 14, 255), new Color32(255, 120, 90, 255), alarm));
    }

    // the window itself, cut through
    void Hull(PixelFrame frame, Color light, float flicker)
    {
        var steel = new Color32(78, 86, 100, 255);
        var dark = new Color32(30, 34, 42, 255);
        for (int y = 0; y < PixelFrame.Height; y++)
        {
            bool solid = y < Floor + 7 || y > Ceiling - 7;
            if (solid)
            {
                for (int x = Glass - 2; x <= Glass + 9; x++)
                {
                    bool outer = x >= Glass + 8;
                    Color32 color = x == Glass - 2 || y == Floor + 6 || y == Ceiling - 6 ? steel : (x + y) % 6 == 0 ? steel : dark;
                    frame.Set(x, y, outer ? PixelFrame.Lit(new Color32(230, 235, 245, 255), light, 0.9f * flicker) : PixelFrame.Lit(color, light, 0.75f));
                }
                continue;
            }
            frame.Mix(Glass, y, new Color32(190, 225, 245, 255), 0.62f);
            frame.Mix(Glass + 1, y, new Color32(130, 170, 200, 255), 0.3f);
            frame.Mix(Glass + 2, y, new Color32(215, 240, 255, 255), (y / 9) % 3 == 0 ? 0.6f : 0.34f);
        }
    }

    void Sonny(PixelFrame frame, float t, Color light, float flicker, float wake)
    {
        float rise = Over(t, WakeAt + 1.1f, WakeAt + 2.6f);
        bool up = t > WakeAt + 1.1f;
        int lift = up ? (int)(Mathf.Sin(t * 2f) * rise * 1.4f) - (int)((1f - rise) * 33f) : 0;
        for (int y = 0; y < BoxHeight; y++)
            for (int x = 0; x < BoxWidth; x++)
            {
                Color32 color = box[y * BoxWidth * 2 + (up ? BoxWidth : 0) + x];
                if (color.a == 0) continue;
                bool cube = y >= 48;
                if (up && !cube && y >= 34 && (rise < 0.4f || TitleUI.Hash(x + y * 90 + (int)(t * 12f) * 17) > rise)) continue;
                int px = BoxX + x, py = Floor - 8 + y + (up && cube ? lift : 0);
                if (py < Floor - 3 || py >= Ceiling) continue;
                if (up)
                {
                    bool hot = color.r > 120 && color.r > color.b + 20;
                    frame.Set(px, py, PixelFrame.Lit(color, Color.white, (hot ? 1f : 0.55f) * (0.55f + 0.45f * wake)));
                    continue;
                }
                float side = Mathf.Clamp01((x - 12f) / 60f);
                Color32 dim = PixelFrame.Lit(color, Color.Lerp(new Color(0.6f, 0.72f, 1f), light, side), 0.3f + 0.42f * side * flicker);
                // the traces light first
                bool trace = color.r > 118;
                frame.Set(px, py, trace ? PixelFrame.Blend(dim, new Color32(255, 110, 84, 255), wake * 1.6f) : PixelFrame.Blend(dim, Waking, wake * 0.22f));
            }
        if (wake > 0f) frame.Glow(57, up ? 106 + lift : 74, 46f, Waking, wake * (0.42f + 0.1f * Mathf.Sin(t * 5f)));
    }

    void Person(PixelFrame frame, float t, Color light, float flicker, float wake)
    {
        // breathing, and the head up to look or down
        bool breath = Mathf.Sin(t * 1.75f) > 0.1f;
        int headDrop = breath ? 0 : 1;
        int headAhead = 0;
        if (!safe)
        {
            float bowed = Over(t, length * 0.3f, length * 0.3f + 1.2f) * (1f - Over(t, WakeAt + 1.2f, WakeAt + 1.6f));
            headDrop += (int)(bowed * 2.2f);
            headAhead = (int)(bowed * 2.2f);
        }
        else headAhead = (int)(Over(t, 2.5f, 4f) * 1.2f);
        if (wake > 0.5f)
        {
            headDrop = 0;
            headAhead = 0;
        }
        int x0 = FeetX - 22, y0 = Floor - 2;
        Layer(frame, 1, x0, y0, light, flicker, wake, t, false);
        Arm(frame, t, x0 + 23, y0 + 23 - (breath ? 0 : 1), light, flicker);
        // and then they look round
        Layer(frame, 0, x0 + headAhead, y0 - headDrop, light, flicker, wake, t, t > WakeAt + 3.7f);
    }

    void Layer(PixelFrame frame, int layer, int x0, int y0, Color light, float flicker, float wake, float t, bool turned)
    {
        for (int y = 0; y < ArtHeight; y++)
        {
            int row = layer * ArtHeight + y;
            for (int x = 0; x < ArtWidth; x++)
            {
                Color32 color = person[y * ArtWidth * 2 + layer * ArtWidth + x];
                if (color.a == 0) continue;
                int px = x0 + (turned ? ArtWidth - 1 - x : x), py = y0 + y;
                int toFront = turned ? x - back[row] : front[row] - x, toBack = turned ? front[row] - x : x - back[row];
                bool visor = layer == 0 && color.r < 160 && color.b > color.r + 8 && x >= 24 && x < 41 && y >= 35 && y <= 44;
                float near = Mathf.Clamp01(1f - toFront / (layer == 0 ? 30f : 17f));
                float lit = PixelFrame.Steps(0.3f + 0.9f * near * Mathf.Sqrt(near) * flicker, 9, px, py);
                Color32 shown = PixelFrame.Lit(color, Color.Lerp(new Color(0.6f, 0.72f, 1f), light, near * 1.3f), lit);
                if (visor) shown = turned ? PixelFrame.Blend(shown, Waking, 0.35f + 0.35f * PixelFrame.Cloud(x * 9f, y * 9f + t * 20f)) : Visor(shown, x, y, t, flicker);
                if (wake > 0f)
                {
                    float behind = Mathf.Clamp01(1f - toBack / 10f);
                    shown = PixelFrame.Blend(shown, PixelFrame.Lit(Waking, Color.white, color.r / 255f + 0.15f), PixelFrame.Steps(behind * wake * 0.85f, 6, px, py));
                }
                frame.Set(px, py, shown);
            }
        }
    }

    // what's out there, small, on the glass over their face
    Color32 Visor(Color32 color, int x, int y, float t, float flicker)
    {
        if (safe)
        {
            int dx = x - 36, dy = y - 40;
            int d = dx * dx + dy * dy;
            if (d <= 2) return dx + dy > 0 ? new Color32(170, 220, 255, 255) : new Color32(60, 120, 210, 255);
            return PixelFrame.Blend(color, new Color32(255, 206, 140, 255), y >= 43 ? 0.45f : d < 10 ? 0.16f : 0.05f);
        }
        float heat = PixelFrame.Cloud(x * 5f + t * 40f, y * 9f) * Mathf.Clamp01((x - 23f) / 14f) * flicker * 1.1f;
        return PixelFrame.Blend(color, PixelFrame.Ramp(Flame, heat, x, y), heat * 0.95f);
    }

    void Arm(PixelFrame frame, float t, int x, int y, Color light, float flicker)
    {
        // up to the glass if it's still there, off it if it isn't
        float raised = safe ? Over(t, 4.5f, 6f) * (1f - Over(t, WakeAt + 2.2f, WakeAt + 2.6f)) : 1f - Over(t, length * 0.28f, length * 0.28f + 1.2f);
        raised = (int)(raised * 5f + 0.5f) / 5f;
        Vector2 elbow = Vector2.Lerp(new Vector2(x, y - 6), new Vector2(x + 9, y - 7), raised);
        Vector2 hand = Vector2.Lerp(new Vector2(x, y - 12), new Vector2(Glass - 4, y - 2), raised);
        Color32 ink = PixelFrame.Lit(Ink, light, 0.55f);
        Color32 suit = PixelFrame.Lit(Suit, Color.Lerp(light, Color.white, 0.25f), 0.4f + 0.45f * flicker);
        Color32 glove = PixelFrame.Lit(Glove, Color.Lerp(light, Color.white, 0.3f), 0.5f + 0.5f * flicker);
        frame.Line(x, y, elbow.x, elbow.y, ink, 6);
        frame.Line(elbow.x, elbow.y, hand.x, hand.y, ink, 6);
        frame.Line(x, y, elbow.x, elbow.y, suit, 4);
        frame.Line(elbow.x, elbow.y, hand.x, hand.y, suit, 4);
        Vector2 wrist = Vector2.Lerp(hand, elbow, 4f / Mathf.Max(4f, Vector2.Distance(hand, elbow)));
        frame.Line(wrist.x, wrist.y, hand.x, hand.y, glove, 4);
    }

    void Dust(PixelFrame frame, float t, Color light, float flicker)
    {
        Color32 speck = PixelFrame.Lit(new Color32(255, 255, 255, 255), light, 1f);
        for (int i = 0; i < 34; i++)
        {
            float x = Mathf.Repeat(TitleUI.Hash(i + 40) * 190f - t * (1f + 2f * TitleUI.Hash(i + 80)), 190f);
            float y = Floor + 4 + Mathf.Repeat(TitleUI.Hash(i + 120) * 90f + Mathf.Sin(t * 0.5f + i) * 3f - t * 0.8f, 90f);
            if (y < 138f - (Glass - x) * 0.34f) frame.Add((int)x, (int)y, speck, (0.18f + 0.3f * TitleUI.Hash(i + 7)) * flicker);
        }
        if (safe) return;
        // grit shaken off the ceiling, and a cable spitting sparks
        for (int i = 0; i < 46; i++)
        {
            float cycle = t * 0.7f + TitleUI.Hash(i + 300);
            float fall = Mathf.Repeat(cycle, 1f);
            int round = (int)cycle;
            if (TitleUI.Hash(i * 31 + round) > Rumble(t - fall * 0.9f)) continue;
            float x = 8f + TitleUI.Hash(i * 13 + round * 7) * 182f + fall * 3f;
            frame.Set((int)x, (int)(Ceiling - 1 - fall * fall * 99f), i % 4 == 0 ? new Color32(150, 118, 96, 255) : new Color32(86, 76, 72, 255));
        }
        float spit = Mathf.Repeat(t, 2.7f);
        if (spit > 0.7f) return;
        for (int i = 0; i < 16; i++)
        {
            float vx = (TitleUI.Hash(i + 50) - 0.5f) * 46f, vy = 6f + TitleUI.Hash(i + 60) * 16f;
            int x = (int)(138f + vx * spit), y = (int)(Ceiling - 4 + vy * spit - 150f * spit * spit);
            if (y > Floor) frame.Set(x, y, PixelFrame.Ramp(Flame, 1f - spit, x, y));
        }
    }

    // not alone in there
    void Eyes(PixelFrame frame, float t)
    {
        var at = new[] { new Vector2Int(10, 78), new Vector2Int(112, 74), new Vector2Int(88, 62), new Vector2Int(132, 90) };
        for (int i = 0; i < at.Length; i++)
        {
            float since = t - (WakeAt + 1.9f + i * 0.55f);
            if (since <= 0f) continue;
            float open = Mathf.Min(1f, since * 8f);
            foreach (int side in new[] { -3, 3 })
            {
                frame.Glow(at[i].x + side, at[i].y, 6f, Waking, 0.7f * open);
                frame.Fill(at[i].x + side - 1, at[i].y, at[i].x + side, at[i].y + (open >= 1f ? 1 : 0), new Color32(255, 196, 170, 255));
            }
        }
    }
}

// the comms console up close: a picture coming in from earth, or the last of one
public class SignalShot : EndingScene
{
    public const int PictureX = 44, PictureY = 46, PictureWidth = 150, PictureHeight = 92;
    const int Left = 30, Right = 289, Bottom = 35, Top = 149;

    static readonly Color32 Phosphor = new Color32(110, 220, 255, 255);
    static readonly Color32[] Shell = { new Color32(13, 15, 20, 255), new Color32(27, 31, 40, 255), new Color32(44, 50, 62, 255), new Color32(74, 82, 98, 255) };

    readonly bool safe;
    readonly Color32[] picture = new Color32[PictureWidth * PictureHeight];

    // how loud the voice is right now, and how much of the picture's here
    public float Voice, Received;
    public bool Lost;

    public SignalShot(bool safe)
    {
        this.safe = safe;
        for (int y = 0; y < PictureHeight; y++)
            for (int x = 0; x < PictureWidth; x++) picture[y * PictureWidth + x] = safe ? Aurora(x, y) : Warning(x, y);
    }

    public override float Length => float.MaxValue;

    public override Vector2Int Shake(float t)
    {
        if (safe) return Vector2Int.zero;
        int beat = (int)(t * 24f);
        float hard = 1.3f * Mathf.Max(0f, Mathf.Sin(t * 1.1f));
        return new Vector2Int((int)((TitleUI.Hash(beat) - 0.5f) * 2f * hard), (int)((TitleUI.Hash(beat + 90) - 0.5f) * 2f * hard));
    }

    // people on a hill under a green sky
    static Color32 Aurora(int x, int y)
    {
        float v = y / (float)PictureHeight;
        Color32 sky = PixelFrame.Blend(new Color32(26, 62, 84, 255), new Color32(8, 12, 34, 255), PixelFrame.Steps(v * 1.15f, 6, x, y));
        if (TitleUI.Hash(x * 7 + y * 971) > 0.988f && v > 0.35f) sky = new Color32(206, 220, 240, 255);
        for (int band = 0; band < 3; band++)
        {
            float foot = 44f + band * 13f + 7f * Mathf.Sin(x * 0.05f + band * 2.1f) + 4f * Mathf.Sin(x * 0.13f + band);
            float up = (y - foot) / (30f - band * 4f);
            if (up < 0f || up > 1f) continue;
            float ray = 0.45f + 0.75f * PixelFrame.Cloud(x * 6f + band * 70f, 30f + band * 60f);
            float strength = PixelFrame.Steps((1f - up) * (1f - up * 0.4f) * ray * Mathf.Min(1f, up * 9f), 7, x, y);
            Color32 color = PixelFrame.Blend(new Color32(96, 255, 168, 255), new Color32(214, 96, 220, 255), up * 1.1f);
            sky = new Color32(PixelFrame.ToByte(sky.r + color.r * strength * 0.8f), PixelFrame.ToByte(sky.g + color.g * strength * 0.8f), PixelFrame.ToByte(sky.b + color.b * strength * 0.8f), 255);
        }
        if (y < 50) sky = PixelFrame.Blend(sky, new Color32(78, 190, 168, 255), PixelFrame.Steps((50f - y) / 26f * 0.62f, 7, x, y));
        float far = 33f + 5f * Mathf.Sin(x * 0.045f + 1f) + 4f * PixelFrame.Cloud(x * 2f, 5f);
        if (y < far) sky = PixelFrame.Blend(new Color32(24, 62, 74, 255), new Color32(14, 36, 48, 255), (far - y) / 20f);
        // a town down in the valley
        if (y < far - 5f && x > 78 && TitleUI.Hash((x / 2) * 13 + (y / 2) * 57) > 0.8f) sky = new Color32(255, 200, 112, 255);
        var dark = new Color32(5, 9, 14, 255);
        if (y < Hill(x)) return y > Hill(x) - 1.2f ? new Color32(20, 52, 50, 255) : dark;
        foreach ((int at, string[] art) in Crowd)
        {
            int row = art.Length - 1 - (y - (int)Hill(at + 2)), column = x - at;
            if (row < 0 || row >= art.Length || column < 0 || column >= art[row].Length || art[row][column] != '#') continue;
            bool lit = row == 0 || column >= art[row - 1].Length || art[row - 1][column] != '#';
            return lit ? new Color32(72, 176, 142, 255) : dark;
        }
        return sky;
    }

    static float Hill(int x) => 13f + 9f * Mathf.Sin(x * 0.021f + 0.4f);

    static readonly string[] Standing =
        { " ### ", " ### ", " ### ", "  #  ", " ### ", "#####", "#####", "#####", "#####", " ### ", " ### ", " # # ", " # # ", " # # ", " # # " };
    static readonly string[] Pointing =
        { " ###    #", " ###   # ", " ###  #  ", "  #  #   ", " #####   ", "####     ", "####     ", "####     ", "####     ", " ###     ", " ###     ", " # #     ", " # #     ", " # #     ", " # #     " };
    static readonly string[] Child = { " ## ", " ## ", " ## ", "####", "####", "####", " ## ", " ## ", " ## " };
    static readonly (int, string[])[] Crowd =
        { (10, Standing), (22, Standing), (28, Child), (33, Standing), (50, Pointing), (63, Child), (80, Standing), (86, Standing), (108, Pointing), (126, Child), (131, Standing) };

    // the same hill, and the sky coming down
    static Color32 Warning(int x, int y)
    {
        float v = y / (float)PictureHeight;
        float heat = v * 0.75f + 0.35f * PixelFrame.Cloud(x * 1.2f, y * 2.4f) - 0.05f;
        Color32 sky = PixelFrame.Ramp(Flame, heat, x, y);
        float far = 30f + 6f * Mathf.Sin(x * 0.045f + 1f) + 4f * PixelFrame.Cloud(x * 2f, 5f);
        if (y < far) sky = new Color32(52, 18, 18, 255);
        if (y < Hill(x)) sky = new Color32(12, 6, 8, 255);
        return sky;
    }

    public override void Draw(PixelFrame frame, float t)
    {
        for (int y = 0; y < PixelFrame.Height; y++)
            for (int x = 0; x < PixelFrame.Width; x++)
            {
                int edge = Mathf.Min(Mathf.Min(x - Left, Right - x), Mathf.Min(y - Bottom, Top - y));
                Color32 color;
                if (edge >= 0) color = Screen(x, y, t);
                else if (edge >= -2) color = Shell[0];
                else if (edge >= -9) color = edge == -9 || (y > 90 && edge == -3) ? Shell[3] : Shell[2];
                else color = (x / 40 + y / 60) % 2 == 0 ? Shell[1] : PixelFrame.Blend(Shell[1], Shell[0], 0.35f);
                frame.Pixels[y * PixelFrame.Width + x] = color;
            }
        foreach (int x in new[] { Left - 6, Right + 6 })
            foreach (int y in new[] { Bottom - 6, Top + 6 })
            {
                frame.Fill(x - 1, y - 1, x + 1, y + 1, Shell[0]);
                frame.Set(x, y, Shell[3]);
            }
        bool blink = Mathf.Repeat(t, 1f) < 0.5f;
        frame.Fill(Right - 12, Bottom - 6, Right - 9, Bottom - 5, Lost ? new Color32(255, 60, 40, 255) : blink ? new Color32(90, 255, 150, 255) : new Color32(20, 60, 36, 255));
    }

    Color32 Screen(int x, int y, float t)
    {
        Color32 color = new Color32(6, 14, 22, 255);
        int px = x - PictureX, py = y - PictureY;
        if (px >= -2 && py >= -2 && px < PictureWidth + 2 && py < PictureHeight + 2)
        {
            bool frameEdge = px < 0 || py < 0 || px >= PictureWidth || py >= PictureHeight;
            int line = PictureHeight - (int)(Received * PictureHeight);
            if (frameEdge) color = px == -2 || py == -2 || px == PictureWidth + 1 || py == PictureHeight + 1 ? new Color32(36, 92, 116, 255) : color;
            else if (Lost) color = Snow(x, y, t, 0.75f);
            else if (py >= line) color = picture[py * PictureWidth + px];
            else if (py >= line - 2) color = Received > 0f ? new Color32(210, 250, 255, 255) : color;
            else if (TitleUI.Hash(px * 3 + py * 611 + (int)(t * 16f) * 77) > 0.97f) color = new Color32(26, 60, 76, 255);
        }
        else if (x >= PictureX + PictureWidth + 12 && x <= Right - 12 && y >= PictureY && y <= PictureY + 44)
        {
            // the voice, as a line
            float middle = PictureY + 22f;
            float envelope = Mathf.Sin((x - PictureX - PictureWidth - 12f) / (Right - 24f - PictureX - PictureWidth) * Mathf.PI);
            float wave = Voice * envelope * 19f * Mathf.Sin(x * 0.9f + t * 31f) * (0.35f + 0.65f * PixelFrame.Cloud(x * 5f + t * 190f, 14f));
            float off = Mathf.Abs(y - middle - wave);
            if (off < 1f) color = Lost ? new Color32(255, 84, 60, 255) : Phosphor;
            else if (Voice > 0f && Mathf.Abs(y - middle) < Mathf.Abs(wave)) color = new Color32(22, 70, 92, 255);
            else if ((x - PictureX) % 12 == 0 || (y - PictureY) % 11 == 0) color = new Color32(12, 30, 42, 255);
        }
        if (Lost) color = PixelFrame.Blend(color, Snow(x, y, t, 0.5f), 0.22f);
        if (y % 2 == 0) color = PixelFrame.Blend(color, new Color32(0, 0, 0, 255), 0.18f);
        float roll = Mathf.Abs(y - Mathf.Repeat(-t * 26f, 190f));
        if (roll < 6f) color = PixelFrame.Blend(color, Phosphor, 0.05f);
        return color;
    }

    static Color32 Snow(int x, int y, float t, float bright)
    {
        byte shade = (byte)(255f * bright * Mathf.Pow(TitleUI.Hash(x * 13 + y * 1511 + (int)(t * 18f) * 331), 2.2f));
        return new Color32((byte)(shade * 0.82f), (byte)(shade * 0.92f), shade, 255);
    }
}
