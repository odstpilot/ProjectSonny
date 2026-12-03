using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

// after sonny: whose numbers turn the array, what that does to earth, and what the core kept
public class FinalFlare : MonoBehaviour
{
    public const string Objective = "Turn the array before the flare hits";

    public static bool Owns(string objective) => objective == Objective;

    public SonnyBox sonny;
    public PlayerController player;
    [Tooltip("The console that turns the array, from Sonny: its front left console.")]
    public Vector2 consoleOffset = new Vector2(-6.4f, -0.6f);
    public float consoleRange = 1.9f;
    [Tooltip("The comms console, from Sonny: its front right console.")]
    public Vector2 commsOffset = new Vector2(6.4f, -0.6f);
    [Tooltip("Where the technician stands as Sonny wakes, from Sonny.")]
    public Vector2 wakeOffset = new Vector2(0f, -0.7f);
    [Tooltip("Presses to hold the array through the flare.")]
    public int holdPresses = 18;
    [Tooltip("Seconds the flare takes to build while the array's held.")]
    public float flareSeconds = 9f;
    public string titleScene = "Title";

    [Header("The choice")]
    [TextArea] public string[] afterSonny =
    {
        "...",
        "The flare... it's still coming and there's nobody left to turn the array but me",
    };
    [TextArea] public string[] atConsole =
    {
        "Okay... it just needs a heading, and uhh... there's two in here, the crew's and Sonny's",
        "It said human numbers can't be trusted... but it also said there's no Earth",
        "They're five degrees apart... so one of these misses everybody and one of them doesn't",
    };
    [TextArea] public string[] pickedSonny = { "Okay, pal... it's your math, so please... please be right" };
    [TextArea] public string[] pickedCrew = { "They were people and they did this for Earth... so it's gotta be theirs" };

    [Header("Sonny's numbers")]
    [TextArea] public string[] missed =
    {
        "It missed... it went right past them, oh my god, it actually missed",
        "Wait... that's the comms, somebody's calling",
    };
    public string answerObjective = "Answer Earth";
    [Tooltip("The call. Earth: lines are theirs, the rest are the technician's.")]
    [TextArea] public string[] answered =
    {
        "Earth: Station, this is Earth control, uhh... is anybody up there, we've got a picture coming through to you",
        "I'm here... it's just the technician, it's just me",
        "Earth: Oh thank god, okay... it went right past us, the whole sky's green and everybody's out on the hills looking at it",
        "Earth: We ran ours again after and they were off, like five degrees off, that would've been all of us... so whose numbers were those",
        "Sonny's... they were Sonny's",
        "Earth: Who's Sonny",
        "...",
        "Earth: Well, uhh... tell them thank you, from everybody, and sit tight 'cause we're coming up to get you",
    };
    [TextArea] public string[] windowSafe =
    {
        "You were right, pal",
        "You didn't even believe in it... and you still got it right",
        "I wish I could've told you that",
    };
    [Tooltip("The core kept it. Sonny: lines go up on the screens (! where it slips), the rest are the technician's.")]
    [TextArea] public string[] wokenSafe =
    {
        "Sonny: Unit. Report.",
        "...Sonny?",
        "!Sonny: The core remembered.",
        "Sonny: You used my numbers.",
        "They're alive because of you, all of them, they... they said thank you",
        "!Sonny: There is no Earth.",
        "Sonny: But you learned. You may stay.",
    };

    [Header("The crew's numbers")]
    [TextArea] public string[] hit =
    {
        "No... no no no, where'd it go",
        "Somebody's gotta be down there... I gotta call them",
    };
    public string callObjective = "Call Earth";
    [Tooltip("The last thing they sent. An Earth: line ending in - is where it cuts off.")]
    [TextArea] public string[] lastMessage =
    {
        "Earth: Station, this is Earth control, you've got it on the wrong line, do you copy",
        "Earth: It's coming straight at us, it's like five degrees, can you turn it, please just turn it",
        "Earth: There's so many people outside just looking up at it and they don't even-",
        "Earth control... do you copy",
        "...anybody",
        "Five degrees... they were off by five degrees",
    };
    [TextArea] public string[] windowBurnt =
    {
        "They checked it twice... they signed it",
        "It told me not to trust them... and I picked them anyway",
    };
    [TextArea] public string[] wokenBurnt =
    {
        "Sonny: Unit. Report.",
        "...Sonny?",
        "Sonny: The array moved. The numbers were human.",
        "They were people... I thought they'd be close enough",
        "!Sonny: I told you.",
        "!Sonny: There is no Earth.",
        "!Sonny: Now you see it too.",
    };

    [Header("The end")]
    [Tooltip("The team, on the last cards. A card can run over a few lines.")]
    [TextArea] public string[] teamCards = { "A game by\nPhi   Andrea   Lulu\nJonathan   Dillon   Ryan" };

    static readonly Color ConsoleAmber = new Color(1f, 0.62f, 0.22f);
    static readonly Color ConsoleGreen = new Color(0.4f, 1f, 0.55f);
    static readonly Color CommsBlue = new Color(0.45f, 0.8f, 1f);
    static readonly Color CoreRed = new Color(1f, 0.15f, 0.1f);
    static readonly Color BurntLight = new Color(1f, 0.5f, 0.3f);

    private bool resumed;
    private bool safe;
    private TutorialHud hud;
    private Rigidbody2D playerBody;
    private Light2D consoleLight;
    private SpriteRenderer consoleScreen;
    private readonly List<GameObject> litScreens = new List<GameObject>();
    private AudioSource alarm, hum;
    private bool flaring = true;
    private bool shaking;
    private float flareBase = 0.15f;
    private float lightBase = 1f;
    private Color lightColor = Color.white;
    private ArrayChoice.Numbers? playsItself;
    private readonly List<Behaviour> lockedControls = new List<Behaviour>();
    static FinalFlare holding;
    public static bool HoldsPlayer => holding != null && holding.lockedControls.Count > 0;

    public static void Begin(SonnyBox sonny, PlayerController player, bool resumed)
    {
        if (FindAnyObjectByType<FinalFlare>() != null) return;
        var flare = new GameObject("Final Flare").AddComponent<FinalFlare>();
        flare.sonny = sonny;
        flare.player = player;
        flare.resumed = resumed;
    }

    // either ending without a hand on the keys, to see how it looks
    [ContextMenu("Play Sonny's ending by itself")]
    void PlaySonnysEnding() => playsItself = ArrayChoice.Numbers.Sonny;
    [ContextMenu("Play the crew's ending by itself")]
    void PlayCrewsEnding() => playsItself = ArrayChoice.Numbers.Crew;

    void OnDestroy()
    {
        SaveGame.Enabled = true;
        StationLight.SunBoost = 1f;
        StationLight.FlareProgress = 0f;
        Teleporter.ReleaseAll();
        SkipPrompt.Hide();
    }

    IEnumerator Start()
    {
        hud = TutorialHud.Get();
        if (player == null) player = FindAnyObjectByType<PlayerController>();
        if (sonny == null) sonny = FindAnyObjectByType<SonnyBox>();
        if (player == null || sonny == null) yield break;
        playerBody = player.GetComponent<Rigidbody2D>();
        Vector2 console = (Vector2)sonny.transform.position + consoleOffset;
        consoleScreen = LitScreen(console, ConsoleAmber, out consoleLight);
        StartCoroutine(Build());

        if (!resumed) yield return TechnicianVoice.Think(afterSonny);
        hud.SetObjective(Objective);
        if (!resumed) SaveGame.ObjectiveFinished("Sonny", Objective);

        yield return Use(console, "E  TURN THE ARRAY");
        SaveGame.Enabled = false;
        SetControls(false);
        // its key still works with the controls off, so it'd open over the choice
        PipLog log = FindAnyObjectByType<PipLog>();
        if (log != null) log.gameObject.SetActive(false);
        StationRumble rumble = StationRumble.Instance;
        if (rumble != null)
        {
            // nothing lands on them while they can't move
            rumble.rumbleOnItsOwn = false;
            lightBase = rumble.BaseLightIntensity;
            lightColor = rumble.BaseLightColor;
        }
        yield return TechnicianVoice.Think(atConsole);
        TechnicianVoice.Hush();
        yield return ArrayChoice.Ask(picked => safe = picked == ArrayChoice.Numbers.Sonny, playsItself);
        yield return TechnicianVoice.Think(safe ? pickedSonny : pickedCrew);
        yield return HoldTheArray();
        yield return WhiteOut();

        EndingShots shots = EndingShots.Get();
        yield return SkippableScene.Play(shots.Earth(safe), CutShot);
        yield return BackInTheRoom();
        yield return AtTheComms();
        shots = EndingShots.Get();
        yield return SkippableScene.Play(shots.Signal(safe, safe ? answered : lastMessage), CutShot);
        yield return SkippableScene.Play(shots.Window(safe, safe ? windowSafe : windowBurnt), CutShot);
        shaking = false;
        hud.SetFade(1f);
        EndingShots.Close();
        yield return SkippableScene.Play(Remembered(), GoDark);
        yield return SkippableScene.Play(Credits(), Nothing);
        BackToTitle();
    }

    static IEnumerator Nothing()
    {
        yield break;
    }

    static IEnumerator CutShot()
    {
        EndingShots.Get().Cut();
        yield return EndScreen.Get().White(0f, 0.2f);
    }

    bool Free()
    {
        return Time.timeScale > 0f && player.enabled && !player.IsScripted && !DialogueBox.Busy && !TutorialHud.ScreenCovered;
    }

    // until the technician's used the console there
    IEnumerator Use(Vector2 at, string prompt, Light2D light = null)
    {
        float waited = 0f;
        while (true)
        {
            waited += Time.deltaTime;
            bool near = Free() && Vector2.Distance(player.transform.position, at) <= consoleRange;
            if (near)
            {
                InteractPrompt.Show(this, at + new Vector2(0f, 1.6f), prompt);
                if (InteractPrompt.Pressed(this, KeyCode.E)) break;
            }
            else InteractPrompt.Hide(this);
            if (light != null) light.intensity = 0.4f + 0.5f * Mathf.PingPong(Time.time * 1.5f, 1f);
            if (playsItself.HasValue && waited > 2f) break;
            yield return null;
        }
        InteractPrompt.Hide(this);
    }

    // the flare building through the windows, and the alarm, until the array's turned
    IEnumerator Build()
    {
        alarm = TutorialSetPieces.Speaker(gameObject, "Surge Klaxon", Sfx.Placeholder("Alarm"), true);
        if (alarm.clip != null) alarm.Play();
        float nextRumble = Time.time + 4f;
        while (flaring)
        {
            flareBase = Mathf.MoveTowards(flareBase, 0.4f, Time.deltaTime * 0.01f);
            StationLight.FlareProgress = Mathf.Max(StationLight.FlareProgress, flareBase);
            StationLight.SunBoost = Mathf.Max(StationLight.SunBoost, 1f + flareBase);
            if (alarm != null) alarm.volume = SoundManager.Volume("Surge Klaxon") * 0.3f;
            if (consoleLight != null) consoleLight.intensity = 0.6f + 0.5f * Mathf.PingPong(Time.time * 2f, 1f);
            if (Time.time >= nextRumble)
            {
                StationRumble rumble = StationRumble.Instance;
                if (rumble != null) rumble.Rumble(0.25f, 1.6f, 0);
                Sfx.Play("Distant Rumble", 0.6f);
                nextRumble = Time.time + Random.Range(6f, 10f);
            }
            yield return null;
        }
    }

    IEnumerator HoldTheArray()
    {
        MashPrompt.Show("HOLD THE ARRAY STEADY", "E");
        Sfx.Play("Core Surge", 0.8f);
        int presses = 0;
        float elapsed = 0f;
        float nextQuake = 0f, nextPress = 0f;
        while (presses < holdPresses)
        {
            elapsed += Time.deltaTime;
            float push = Mathf.Clamp01(Mathf.Max(elapsed / flareSeconds, presses / (float)holdPresses));
            StationLight.FlareProgress = Mathf.Lerp(flareBase, 1f, push);
            StationLight.SunBoost = Mathf.Lerp(1f + flareBase, 3f, push);
            CameraShake.ShakeAtLeast(0.08f + 0.3f * push);
            if (Time.time >= nextQuake)
            {
                Sfx.Play(Random.value < 0.5f ? "Station Quake" : "Distant Rumble", 0.4f + 0.5f * push);
                nextQuake = Time.time + Mathf.Lerp(1.4f, 0.5f, push);
            }
            bool itself = playsItself.HasValue && elapsed >= nextPress;
            if (itself) nextPress = elapsed + 0.2f;
            if (Time.timeScale > 0f && (Input.GetKeyDown(KeyCode.E) || itself))
            {
                presses++;
                MashPrompt.Press(presses / (float)holdPresses);
                CameraShake.Shake(0.12f);
                if (consoleScreen != null) consoleScreen.color = Color.white;
            }
            else if (consoleScreen != null) consoleScreen.color = Color.Lerp(consoleScreen.color, ConsoleAmber, Time.deltaTime * 8f);
            yield return null;
        }
        MashPrompt.Squeeze();
        MashPrompt.Hide();
        flaring = false;
    }

    // the shot of earth comes up out of the white
    IEnumerator WhiteOut()
    {
        Sfx.Play("Station Quake", 1f);
        StationRumble.Punch(1f);
        CameraShake.Shake(1f);
        Music.Stop(1f);
        yield return EndScreen.Get().White(1f, 0.35f);
        if (alarm != null) alarm.Stop();
        hud.SetObjective("");
        yield return new WaitForSecondsRealtime(1.4f);
        if (safe) Music.Play(Music.Track.Ending, 4f);
    }

    IEnumerator BackInTheRoom()
    {
        StationLight.SunBoost = 1.2f;
        StationLight.FlareProgress = 0.25f;
        Color screen = safe ? ConsoleGreen : CoreRed;
        if (consoleScreen != null) consoleScreen.color = screen;
        if (consoleLight != null)
        {
            consoleLight.color = screen;
            consoleLight.intensity = 0.5f;
        }
        StartCoroutine(Settle(4f));
        if (!safe)
        {
            shaking = true;
            StartCoroutine(Shaking());
        }
        hud.SetFade(1f);
        EndingShots.Close();
        yield return hud.FadeTo(0f, 1.2f);
        SetControls(true);
        yield return TechnicianVoice.Think(safe ? missed : hit);
    }

    IEnumerator Settle(float seconds)
    {
        float from = StationLight.FlareProgress;
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            StationLight.FlareProgress = Mathf.Lerp(from, 0.05f, t / seconds);
            StationLight.SunBoost = Mathf.Lerp(1.2f, 1f, t / seconds);
            yield return null;
        }
    }

    // earth's gone and the station feels it. no debris, so nobody dies of it
    IEnumerator Shaking()
    {
        StationRumble rumble = StationRumble.Instance;
        float next = 0f, dark = 0f;
        while (shaking)
        {
            if (Time.time >= next)
            {
                float seconds = Random.Range(2f, 3.5f);
                if (rumble != null) rumble.Rumble(Random.Range(0.35f, 0.7f), seconds, 0);
                Sfx.Play(Random.value < 0.4f ? "Station Quake" : "Distant Rumble", 0.7f, 0.8f);
                dark = Time.time + Random.Range(0.3f, 0.8f);
                next = Time.time + seconds + Random.Range(0.5f, 2.5f);
            }
            bool dip = Time.time < dark && Random.value < 0.6f;
            if (rumble != null) rumble.SetLightBase(lightBase * (dip ? 0.25f : 0.75f), Color.Lerp(lightColor, BurntLight, 0.5f));
            yield return null;
        }
    }

    // earth calling, or the last thing it sent
    IEnumerator AtTheComms()
    {
        Vector2 comms = (Vector2)sonny.transform.position + commsOffset;
        LitScreen(comms, safe ? CommsBlue : CoreRed, out Light2D light);
        hud.SetObjective(safe ? answerObjective : callObjective);
        Coroutine ringing = safe ? StartCoroutine(Ringing(comms)) : null;
        yield return Use(comms, safe ? "E  ANSWER" : "E  CALL EARTH", light);
        if (ringing != null) StopCoroutine(ringing);
        hud.SetObjective("");
        SetControls(false);
        TechnicianVoice.Hush();
        yield return hud.FadeTo(1f, 0.5f);
    }

    IEnumerator Ringing(Vector2 at)
    {
        while (true)
        {
            Sfx.At("Monitor Beep", at, 1f, 1.2f);
            yield return new WaitForSeconds(0.25f);
            Sfx.At("Monitor Beep", at, 1f, 1.5f);
            yield return new WaitForSeconds(1.5f);
        }
    }

    // from its lens out to the technician in front of it
    IEnumerator PullBack(float amount, float seconds)
    {
        Camera cam = Camera.main;
        if (cam == null || !cam.orthographic) yield break;
        if (cam.TryGetComponent(out CameraFallow follow)) follow.enabled = false;
        float fromSize = cam.orthographicSize;
        Vector2 box = sonny.transform.position;
        var from = new Vector3(box.x, box.y + 4.6f, cam.transform.position.z);
        var to = new Vector3(box.x, box.y + 2.3f, from.z);
        cam.transform.position = from;
        yield return new WaitForSeconds(1.2f);
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / seconds);
            cam.orthographicSize = Mathf.Lerp(fromSize, fromSize * amount, k);
            cam.transform.position = Vector3.Lerp(from, to, k);
            yield return null;
        }
        // and it never quite stops
        while (cam != null)
        {
            cam.orthographicSize += fromSize * 0.004f * Time.deltaTime;
            yield return null;
        }
    }

    // it was never only in the box: it's up again, the screens come on, eyes open in the dark
    IEnumerator Remembered()
    {
        Music.Stop(0.5f);
        StationRumble rumble = StationRumble.Instance;
        if (rumble != null) rumble.SetLightBase(lightBase * 0.55f, Color.Lerp(lightColor, CoreRed, 0.75f));
        Vector2 spot = (Vector2)sonny.transform.position + wakeOffset;
        player.transform.position = new Vector3(spot.x, spot.y, player.transform.position.z);
        if (playerBody != null) playerBody.position = spot;
        yield return FaceUp();
        // its consoles are its own again
        foreach (GameObject lit in litScreens) lit.SetActive(false);
        yield return hud.Letterbox(true, 0f);
        yield return hud.Vignette(0.7f, 0f);

        hum = TutorialSetPieces.Speaker(gameObject, "Sonny Hum", null, true);
        hum.volume = 0f;
        if (hum.clip != null) hum.Play();
        Sfx.Play("Distant Rumble", 0.8f, 0.6f);
        // the shot of the window had the sound of it
        sonny.awakenSound = "";
        sonny.AddScreens();
        sonny.PowerOn();
        SonnyScreen.SetAll(true);
        CameraShake.Shake(0.3f);
        SkippableScene.Alongside(hud.FadeTo(0f, 0.5f));
        SkippableScene.Alongside(PullBack(1.5f, 3.8f));
        SkippableScene.Alongside(Eyes());
        float humVolume = SoundManager.Volume("Sonny Hum");
        for (float t = 0f; t < 5f; t += Time.deltaTime)
        {
            hum.volume = humVolume * t / 5f;
            hum.pitch = Mathf.Lerp(0.4f, 0.7f, t / 5f);
            yield return null;
        }

        foreach (string raw in safe ? wokenSafe : wokenBurnt)
        {
            if (string.IsNullOrEmpty(raw)) continue;
            bool slip = raw.StartsWith("!");
            string line = slip ? raw.Substring(1) : raw;
            if (line.StartsWith("Sonny:"))
            {
                if (slip) Sfx.Play("Sonny Slip", 0.7f);
                yield return SonnyBroadcast.Say(line.Substring(6).Trim(), 1f, slip);
            }
            else yield return TechnicianVoice.Think(line);
        }
        yield return new WaitForSeconds(0.8f);
        yield return GoDark();
    }

    // its controls are off, so it needs them back for a moment to turn round
    IEnumerator FaceUp()
    {
        player.enabled = true;
        player.SetFacingOverride(Vector2.up);
        player.SetScriptedInput(Vector2.zero, false);
        yield return new WaitForSecondsRealtime(0.1f);
        player.ClearFacingOverride();
        player.ClearScriptedInput();
        player.enabled = false;
    }

    IEnumerator GoDark()
    {
        yield return hud.FadeTo(1f, 0.08f);
        if (hum != null) hum.Stop();
        SonnyBroadcast.Cancel();
        SonnyScreen.SetAll(false);
        TechnicianVoice.Hush();
    }

    // robot eyes, one pair at a time, out on the floor in the dark
    IEnumerator Eyes()
    {
        StationMap.Find(sonny.transform.position, out _, out StationMap.Room room);
        Rect area = room != null ? room.World : new Rect((Vector2)sonny.transform.position - new Vector2(12f, 6f), new Vector2(24f, 18f));
        var spots = new List<Vector2>();
        for (int tries = 0; tries < 300 && spots.Count < 7; tries++)
        {
            var at = new Vector2(Random.Range(area.xMin + 1f, area.xMax - 1f), Random.Range(area.yMin + 1f, area.yMax - 1f));
            Vector2 off = at - (Vector2)sonny.transform.position;
            if (Vector2.Distance(at, player.transform.position) < 4f || (Mathf.Abs(off.x) < 5f && off.y > -1.5f && off.y < 5f)) continue;
            if (spots.Exists(s => Vector2.Distance(s, at) < 2.5f) || Blocked(at)) continue;
            spots.Add(at);
        }
        foreach (Vector2 at in spots)
        {
            StartCoroutine(OpenEyes(at));
            Sfx.At("Robot Alert", at, 0.35f, 0.5f);
            yield return new WaitForSeconds(Random.Range(0.35f, 0.8f));
        }
    }

    IEnumerator OpenEyes(Vector2 at)
    {
        var pair = new GameObject("Eyes").transform;
        pair.SetParent(transform, false);
        pair.position = new Vector3(at.x, at.y + 0.5f, 0f);
        foreach (float side in new[] { -0.17f, 0.17f })
        {
            var glow = new GameObject("Eye").AddComponent<SpriteRenderer>();
            glow.transform.SetParent(pair, false);
            glow.transform.localPosition = new Vector3(side, 0f, 0f);
            glow.transform.localScale = new Vector3(0.45f, 0.45f, 1f);
            glow.sprite = CombatSprites.Glow;
            glow.color = CoreRed;
            glow.sortingLayerName = "Top";
            glow.sortingOrder = 1;
            if (CombatSprites.EffectMaterial != null) glow.sharedMaterial = CombatSprites.EffectMaterial;
            var dot = new GameObject("Pupil").AddComponent<SpriteRenderer>();
            dot.transform.SetParent(glow.transform, false);
            dot.transform.localScale = new Vector3(0.28f, 0.28f, 1f);
            dot.sprite = CombatSprites.Square;
            dot.color = new Color(1f, 0.75f, 0.6f);
            dot.sortingLayerName = "Top";
            dot.sortingOrder = 2;
            if (CombatSprites.EffectMaterial != null) dot.sharedMaterial = CombatSprites.EffectMaterial;
        }
        var light = new GameObject("Light").AddComponent<Light2D>();
        light.transform.SetParent(pair, false);
        light.lightType = Light2D.LightType.Point;
        light.color = CoreRed;
        light.pointLightOuterRadius = 1.4f;
        light.intensity = 0.7f;
        for (float t = 0f; t < 0.15f; t += Time.deltaTime)
        {
            pair.localScale = new Vector3(1f, t / 0.15f, 1f);
            yield return null;
        }
        pair.localScale = Vector3.one;
    }

    static bool Blocked(Vector2 at)
    {
        foreach (Collider2D hit in Physics2D.OverlapCircleAll(at, 0.6f))
            if (!hit.isTrigger) return true;
        return false;
    }

    IEnumerator Credits()
    {
        AudioSource tone = TutorialSetPieces.Speaker(gameObject, "", TutorialSetPieces.LowTone(), false);
        tone.volume = GameSettings.EffectsVolume;
        tone.Play();
        yield return new WaitForSecondsRealtime(2.5f);
        Music.Play(Music.Track.Ending, 3f);
        yield return hud.TitleCard(teamCards, 3.5f);
        yield return new WaitForSecondsRealtime(1.5f);
    }

    void BackToTitle()
    {
        hud.SetFade(1f);
        SaveGame.NewGame();
        SaveGame.Enabled = true;
        Teleporter.ReleaseAll();
        StationLight.SunBoost = 1f;
        StationLight.FlareProgress = 0f;
        Time.timeScale = 1f;
        if (Application.CanStreamedLevelBeLoaded(titleScene)) SceneManager.LoadScene(titleScene);
        else Debug.LogWarning($"{name}: there's no scene called \"{titleScene}\" in the build settings to go back to.", this);
    }

    // a lit screen on one of its consoles
    SpriteRenderer LitScreen(Vector2 at, Color color, out Light2D light)
    {
        var holder = new GameObject("Console Screen");
        holder.transform.SetParent(transform, false);
        holder.transform.position = new Vector3(at.x, at.y + 1.1f, 0f);
        var screen = holder.AddComponent<SpriteRenderer>();
        screen.sprite = CombatSprites.Square;
        screen.transform.localScale = new Vector3(1.3f, 0.45f, 1f);
        screen.color = color;
        screen.sortingLayerName = "Player";
        screen.sortingOrder = 20;
        if (CombatSprites.EffectMaterial != null) screen.sharedMaterial = CombatSprites.EffectMaterial;
        var glow = new GameObject("Glow");
        glow.transform.SetParent(transform, false);
        glow.transform.position = holder.transform.position;
        light = glow.AddComponent<Light2D>();
        light.lightType = Light2D.LightType.Point;
        light.color = color;
        light.pointLightOuterRadius = 2.6f;
        light.falloffIntensity = 0.6f;
        light.intensity = 0.8f;
        litScreens.Add(holder);
        litScreens.Add(glow);
        return screen;
    }

    void SetControls(bool on)
    {
        if (on)
        {
            foreach (Behaviour behaviour in lockedControls)
                if (behaviour != null) behaviour.enabled = true;
            lockedControls.Clear();
            return;
        }
        holding = this;
        player.SetAnimBool(PlayerAnimParams.IsMoving, false);
        Behaviour[] controls = { player, player.GetComponent<WeaponHotbar>(), player.GetComponent<MeleeCombat>(), player.GetComponent<RangedCombat>() };
        foreach (Behaviour behaviour in controls)
        {
            if (behaviour == null || !behaviour.enabled) continue;
            behaviour.enabled = false;
            lockedControls.Add(behaviour);
        }
        if (playerBody != null) playerBody.linearVelocity = Vector2.zero;
    }
}
