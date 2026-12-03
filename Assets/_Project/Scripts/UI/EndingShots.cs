using System.Collections;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// the ending's drawn shots, full screen, with whoever's talking underneath
public class EndingShots : MonoBehaviour
{
    const int SortingOrder = 115;
    const float BarHeight = 120f;
    const float FrameSeconds = 1f / 24f;
    const float LettersPerSecond = 36f;
    const int PersonSize = 98 * 61, BoxSize = 148 * 106;

    public static readonly Color EarthColor = new Color(0.55f, 0.88f, 1f);
    static readonly Color LostColor = new Color(1f, 0.4f, 0.3f);

    static EndingShots instance;

    private readonly PixelFrame frame = new PixelFrame();
    private EndingScene scene;
    private Texture2D texture;
    private RawImage picture;
    private Image black;
    private TextMeshProUGUI speaker, words, readout;
    private AudioSource bed;
    private float time, sinceFrame, talking, drawnAt;
    private Task drawing;

    public static EndingShots Get()
    {
        if (instance == null)
        {
            instance = new GameObject("Ending Shots", typeof(RectTransform)).AddComponent<EndingShots>();
            instance.Build();
        }
        return instance;
    }

    public static void Close()
    {
        if (instance != null) Destroy(instance.gameObject);
        instance = null;
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
        if (texture != null) Destroy(texture);
    }

    void Update()
    {
        if (scene == null || Time.timeScale <= 0f) return;
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
        time += dt;
        sinceFrame += dt;
        talking = Mathf.MoveTowards(talking, 0f, dt * 4f);
        if (drawing != null && drawing.IsCompleted) Present();
        if (drawing != null || sinceFrame < FrameSeconds) return;
        sinceFrame %= FrameSeconds;
        Draw();
    }

    // off the main thread, since a frame can take longer than the game has
    void Draw()
    {
        if (scene is SignalShot signal) signal.Voice = talking * (0.55f + 0.45f * PixelFrame.Cloud(time * 230f, 60f));
        EndingScene now = scene;
        float at = drawnAt = time;
        if (Application.platform == RuntimePlatform.WebGLPlayer)
        {
            now.Draw(frame, at);
            Present();
        }
        else drawing = Task.Run(() => now.Draw(frame, at));
    }

    void Present()
    {
        FinishDrawing();
        texture.SetPixels32(frame.Pixels);
        texture.Apply(false);
        Vector2 shake = (Vector2)scene.Shake(drawnAt) * GameSettings.ScreenShake;
        picture.uvRect = new Rect(Mathf.Round(shake.x) / PixelFrame.Width, Mathf.Round(shake.y) / PixelFrame.Height, 1f, 1f);
    }

    void FinishDrawing()
    {
        try { drawing?.Wait(); }
        catch (System.Exception e) { Debug.LogException(e, this); }
        drawing = null;
    }

    void Open(EndingScene next, float blackness)
    {
        FinishDrawing();
        scene = next;
        time = sinceFrame = talking = 0f;
        Hush();
        readout.text = "";
        readout.color = EarthColor;
        SetBlack(blackness);
        Draw();
        Present();
    }

    // skipped: black, and nothing left running
    public void Cut()
    {
        StopAllCoroutines();
        foreach (AudioSource source in GetComponents<AudioSource>()) source.Stop();
        Hush();
        readout.text = "";
        SetBlack(1f);
    }

    // the flare going past earth, or through it. the white-out from the array fades into it
    public IEnumerator Earth(bool safe)
    {
        Open(new EarthShot(safe), 0f);
        StartCoroutine(EndScreen.Get().White(0f, 2.2f));
        yield return Until(EarthShot.ArriveAt - 0.8f);
        Sfx.Play("Core Surge", safe ? 0.45f : 0.9f, 0.5f);
        if (!safe)
        {
            yield return Until(EarthShot.ArriveAt + 2.2f);
            Sfx.Play("Core Surge", 1f, 0.4f);
            yield return Until(EarthShot.FlashAt - 0.1f);
            AudioSource tone = TutorialSetPieces.Speaker(gameObject, "", TutorialSetPieces.LowTone(), false);
            tone.volume = GameSettings.EffectsVolume;
            tone.Play();
        }
        yield return Until(scene.Length - 1.6f);
        yield return Fade(1f, 1.6f);
    }

    // a call with earth. "Earth: " lines are theirs, the rest the technician's. one ending in - is cut off, and so's the signal
    public IEnumerator Signal(bool safe, string[] lines)
    {
        var signal = new SignalShot(safe);
        Open(signal, 1f);
        Hiss(true);
        StartCoroutine(Fade(0f, 0.6f));
        yield return Wait(1.4f);
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i];
            bool earth = line.StartsWith("Earth:");
            if (earth) line = line.Substring(6).Trim();
            bool cut = line.EndsWith("-");
            float from = i / (float)lines.Length, to = (i + 1f) / lines.Length;
            yield return Say(earth ? "EARTH CONTROL" : "", earth ? EarthColor : GameUI.Text, line, cut ? 0f : TechnicianVoice.HoldFor(line), done =>
            {
                if (signal.Lost) return;
                signal.Received = Mathf.Lerp(from, to, done);
                string picture = $"PICTURE  {Mathf.FloorToInt(signal.Received * 100f):00}%";
                readout.text = safe ? $"EARTH CONTROL\n<size=70%>LIVE\n{picture}</size>" : $"EARTH CONTROL\n<size=70%>RECORDED 11 MIN AGO\n{picture}</size>";
            });
            if (!cut) continue;
            signal.Lost = true;
            talking = 0f;
            Hush();
            Sfx.Play("Pip Static", 1f, 0.6f);
            bed.volume *= 2.2f;
            readout.color = LostColor;
            readout.text = "EARTH CONTROL\n<size=70%>NO SIGNAL</size>";
            yield return Wait(2.6f);
            bed.volume /= 2.2f;
        }
        Hush();
        yield return Wait(safe ? 3.2f : 1.4f);
        yield return Fade(1f, 1.2f);
        Hiss(false);
    }

    // the technician at the window, and what comes on behind them
    public IEnumerator Window(bool safe, string[] lines)
    {
        const float Lead = 3.4f, Between = 0.9f, After = 1.8f;
        float seconds = Lead + After + WindowShot.WakeSeconds;
        foreach (string line in lines) seconds += line.Length / LettersPerSecond + TechnicianVoice.HoldFor(line) + Between;
        var window = new WindowShot(safe, Pixels("Ending/Technician", PersonSize), Pixels("Ending/Sonny", BoxSize), seconds);
        Open(window, 1f);
        StartCoroutine(Fade(0f, 1.8f));
        yield return Wait(Lead);
        foreach (string line in lines)
        {
            yield return Say("", GameUI.Text, line, TechnicianVoice.HoldFor(line));
            Hush();
            yield return Wait(Between);
        }
        yield return Until(window.WakeAt);
        Music.Stop(1.2f);
        Sfx.Play("Distant Rumble", 0.8f, 0.6f);
        Sfx.Play("Sonny Slip", 0.8f);
        yield return Until(window.WakeAt + 1f);
        Sfx.Play("Sonny Awaken", 0.9f, 0.7f);
        yield return Until(window.Length);
        SetBlack(1f);
    }

    IEnumerator Say(string who, Color color, string line, float hold, System.Action<float> progress = null)
    {
        speaker.text = who;
        speaker.color = color;
        words.color = who == "" ? color : Color.Lerp(color, Color.white, 0.55f);
        words.text = line;
        words.maxVisibleCharacters = 0;
        float typing = line.Length / LettersPerSecond;
        int blip = -1;
        for (float t = 0f; t < typing + hold; t += Time.unscaledDeltaTime)
        {
            int shown = Mathf.Min(Mathf.FloorToInt(t * LettersPerSecond), line.Length);
            words.maxVisibleCharacters = shown;
            progress?.Invoke(Mathf.Clamp01(t / (typing + hold)));
            if (shown < line.Length && who != "")
            {
                if (line[shown] != ' ' && line[shown] != '.') talking = 1f;
                if (shown / 3 != blip && talking >= 1f) Sfx.Play("Dialogue Blip", 0.8f, 0.8f);
                blip = shown / 3;
            }
            yield return null;
        }
        words.maxVisibleCharacters = line.Length;
        progress?.Invoke(1f);
    }

    void Hush() => speaker.text = words.text = "";

    void Hiss(bool on)
    {
        if (bed == null) bed = TutorialSetPieces.Speaker(gameObject, "", Sfx.Placeholder("Comms Static"), true);
        bed.volume = GameSettings.EffectsVolume * 0.16f;
        if (on && bed.clip != null) bed.Play();
        else bed.Stop();
    }

    IEnumerator Until(float moment)
    {
        while (time < moment) yield return null;
    }

    static IEnumerator Wait(float seconds) => GameUI.WaitUnscaled(seconds);

    IEnumerator Fade(float to, float seconds)
    {
        float from = black.color.a;
        for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
        {
            SetBlack(Mathf.Lerp(from, to, t / seconds));
            yield return null;
        }
        SetBlack(to);
    }

    void SetBlack(float alpha)
    {
        black.color = new Color(0f, 0f, 0f, alpha);
        black.enabled = alpha > 0f;
    }

    static Color32[] Pixels(string resource, int size)
    {
        var art = Resources.Load<Texture2D>(resource);
        if (art != null && art.isReadable && art.width * art.height == size) return art.GetPixels32();
        Debug.LogWarning($"EndingShots: {resource} is missing, the wrong size, or doesn't have Read/Write on, so it's left out of the shot.");
        return new Color32[size];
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

        Cover("Back");
        texture = new Texture2D(PixelFrame.Width, PixelFrame.Height, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        picture = GameUI.Fill(GameUI.NewRect("Picture", transform)).gameObject.AddComponent<RawImage>();
        picture.texture = texture;
        picture.raycastTarget = false;
        var fit = picture.gameObject.AddComponent<AspectRatioFitter>();
        fit.aspectRatio = PixelFrame.Width / (float)PixelFrame.Height;
        fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;

        // beside the picture on the comms screen
        readout = GameUI.Label("Readout", picture.transform, "", 52f, EarthColor, TextAlignmentOptions.TopLeft, GameUI.Readout);
        const float W = PixelFrame.Width, H = PixelFrame.Height;
        GameUI.Anchor(readout.rectTransform, (SignalShot.PictureX + SignalShot.PictureWidth + 12f) / W, (SignalShot.PictureY + 50f) / H, 284f / W, (SignalShot.PictureY + SignalShot.PictureHeight) / H);
        readout.lineSpacing = 12f;

        black = Cover("Black");
        foreach (float edge in new[] { 0f, 1f })
        {
            RectTransform bar = Cover("Bar").rectTransform;
            GameUI.Anchor(bar, 0f, edge, 1f, edge);
            bar.pivot = new Vector2(0.5f, edge);
            bar.sizeDelta = new Vector2(0f, BarHeight);
        }

        speaker = GameUI.Label("Speaker", transform, "", 26f, EarthColor, TextAlignmentOptions.Center, GameUI.Heading);
        speaker.characterSpacing = 10f;
        GameUI.Anchor(speaker.rectTransform, 0.5f, 0f, 0.5f, 0f, -580f, 88f, -580f, -118f);
        words = GameUI.Label("Words", transform, "", 38f, GameUI.Text, TextAlignmentOptions.Center);
        words.textWrappingMode = TextWrappingModes.Normal;
        words.lineSpacing = 4f;
        GameUI.Anchor(words.rectTransform, 0.5f, 0f, 0.5f, 0f, -580f, 4f, -580f, -88f);
    }

    Image Cover(string coverName)
    {
        Image cover = GameUI.Fill(GameUI.NewRect(coverName, transform)).gameObject.AddComponent<Image>();
        cover.color = Color.black;
        cover.raycastTarget = false;
        return cover;
    }
}
