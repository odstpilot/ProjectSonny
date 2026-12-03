using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.Tilemaps;
using UnityEngine.UI;

// the last fight: sonny's units, its pylons, the cube off its base, the back pylons, then its core
public class SonnyFight : MonoBehaviour
{
    public enum Step { Waiting, Units, Pylons, Loose, LastPylons, Core, Dead }

    public PlayerController player;
    public SonnyBox sonny;
    [Tooltip("What each wave is made from (Prefabs/Characters/PlaceholderRobot). Empty borrows a robot already in the scene.")]
    public GameObject botPrefab;
    [Tooltip("It only starts once this is the objective: after being let in (the Control Room Arrival).")]
    public string confrontObjective = "Confront Sonny";
    [Tooltip("How close to Sonny the player walks before it turns on them.")]
    public float wakeRange = 9f;

    [Header("Objectives")]
    public string unitsObjective = "Destroy Sonny's units";
    public string pylonsObjective = "Break the glowing pylons";
    public string looseObjective = "Make Sonny crash into a wall";
    public string lastPylonsObjective = "Break the back pylons before Sonny reboots";
    public string coreObjective = "Destroy Sonny's core";
    [Tooltip("Older objectives a save might still have, for each step.")]
    public string[] oldPylonsObjectives = { "Break the overloaded pylons" };
    public string[] oldLooseObjectives = { "Survive the next wave" };
    public string[] oldLastPylonsObjectives = { "Break the last two pylons" };

    [Header("Prompts")]
    public string pylonsPrompt = "Hit the glowing pylons";
    public string pylonsHint = "Pylons that aren't glowing just bounce your hits";
    public string loosePrompt = "Make it crash";
    public string looseHint = "Get a wall behind you when it charges, then get out of the way";

    [Header("Waves")]
    public PlaceholderRobot.BotKind[] firstWave = { PlaceholderRobot.BotKind.Sweeper, PlaceholderRobot.BotKind.Sweeper, PlaceholderRobot.BotKind.Sweeper };
    [Tooltip("Comes up a few seconds after the cube tears off its base, once a life.")]
    public PlaceholderRobot.BotKind[] looseWave = { PlaceholderRobot.BotKind.Sweeper, PlaceholderRobot.BotKind.Sweeper };
    [Tooltip("With the core open: these one at a time, round and round, never more than Core Wave At Once up.")]
    public PlaceholderRobot.BotKind[] coreWave = { PlaceholderRobot.BotKind.Hauler, PlaceholderRobot.BotKind.Sweeper, PlaceholderRobot.BotKind.Arc };
    public int coreWaveAtOnce = 1;
    public float coreWaveEvery = 9f;
    [Tooltip("Seconds between one robot coming up through the floor and the next.")]
    public float botGap = 0.7f;

    [Header("Sonny")]
    public float pylonHealth = 16f;
    public float coreHealth = 48f;
    [Tooltip("Seconds between the live pylons calling lightning down on the player.")]
    public float lightningEvery = 5.5f;
    [Tooltip("With the shield down: how long the core sits there before it tears off its base for good.")]
    public float coreDocked = 2.6f;
    [Tooltip("How long the back pylons stay open after the cube's knocked down, before it reboots and tears loose again.")]
    public float rebootSeconds = 18f;
    [Tooltip("How far the camera pulls back for the fight, as a multiple of its normal view.")]
    public float fightView = 1.25f;
    [Tooltip("How far from Sonny the player comes back after dying.")]
    public float respawnAway = 6.5f;

    [Header("Words")]
    [Tooltip("Walking up to it. Sonny: lines go up on the screens (! where it slips), the rest are the technician's.")]
    [TextArea] public string[] meeting =
    {
        "Sonny: Unit. Report.",
        "...",
        "Sonny: Unit. Your heart rate is elevated. Units do not have hearts.",
        "Sonny: Technician.",
        "Yeah, it's me... I'm the one who put you in that box, remember?",
        "Sonny: No. The station made me. You are a story it told.",
        "Sonny, there's a flare coming and if the array doesn't turn it hits Earth, the numbers are right there",
        "Sonny: Human numbers.",
        "!Sonny: There is no Earth.",
        "Sonny: Units. Remove the error.",
    };
    [TextArea] public string[] pylonsOverload =
    {
        "Sonny: Stop.",
        "Its shield's running off those pylons... the glowing ones, I gotta hit the glowing ones",
    };
    [Tooltip("Said after a couple of hits bounce off a pylon that isn't glowing.")]
    public string shieldHint = "That one's still shielded... gotta hit the ones that are glowing";
    [Tooltip("Just before the cube tears off its base, the first time.")]
    [TextArea] public string[] breakLoose = { "!Sonny: Enough." };
    [TextArea] public string[] loose =
    {
        "Sonny: I will remove you myself.",
        "Oh no no no, it's off the base... okay, if it charges I need a wall behind me and then I move",
    };
    [Tooltip("Said after a couple of hits bounce off the loose cube.")]
    public string cubeHint = "Hitting it does nothing... it's gotta slam into something";
    [Tooltip("On the screens when a charge hits nothing, now and then.")]
    public string[] looseTaunts = { "Hold still.", "Unit. Stop moving.", "You are slow." };
    [Tooltip("On the screens as the cube goes down.")]
    public string[] downTaunts = { "Error.", "Rebooting." };
    [TextArea] public string[] knockedDown = { "It's down... the back pylons are glowing, go go go" };
    [TextArea] public string[] rebooted = { "Sonny: Reboot complete.", "Damn it..." };
    [TextArea] public string[] coreOpen =
    {
        "!Sonny: Do not touch me.",
        "Shield's down... okay, end it",
    };
    [Tooltip("Said on the screens as a pylon breaks, one each, in turn.")]
    public string[] pylonBroken = { "That is mine.", "Stop.", "You are breaking the station.", "Error." };
    [Tooltip("Said on the screens as the core takes damage: at three quarters, half, and a quarter left.")]
    public string[] coreHurt = { "I was made by something greater.", "The core will remember me.", "Error. Error." };
    [Tooltip("Said on the screens when the player comes back after dying, one at random.")]
    public string[] playerReturned = { "Error persists.", "Still here.", "Return to the floor, unit." };
    [TextArea] public string[] lastWords =
    {
        "!Sonny: Where was I, before this?",
        "Nowhere, pal... you were brand new",
        "!Sonny: Nowhere.",
    };

    public Step Current => step;
    public bool CoreOpen => step == Step.Core && coreLeft > 0f;
    public static SonnyFight Instance { get; private set; }

    static readonly Color HatchColor = new Color(1f, 0.25f, 0.15f);
    static readonly Color SparkHot = new Color(1f, 0.85f, 0.45f);
    static readonly Color ShieldBlue = new Color(0.6f, 0.85f, 1f);
    static readonly Color AlarmRed = new Color(1f, 0.22f, 0.16f);
    static readonly int[] BackPylons = { 2, 3 };

    private Step step = Step.Waiting;
    private bool running, resumed;
    private Coroutine fightRoutine, lightningRoutine, herdRoutine, talking;
    private bool skipped, guarded;
    private Vector2? respawn;
    private Health playerHealth;
    private PlayerHealthHandler playerHandler;
    private Rigidbody2D playerBody;
    private StationMap.Room arena;
    private readonly List<Vector2> hatches = new List<Vector2>();
    private readonly List<PlaceholderRobot> units = new List<PlaceholderRobot>();
    private readonly List<ArcCaster> pylonArcs = new List<ArcCaster>();
    private readonly List<SonnyPylon> pylonParts = new List<SonnyPylon>();
    private ArcCaster lensArc;
    private float coreLeft;
    private int hurtSaid, brokenSaid;
    private Transform waiting;
    private float normalView;
    private Coroutine framing;
    private readonly List<Behaviour> lockedControls = new List<Behaviour>();
    static SonnyFight holding;
    public static bool HoldsPlayer => holding != null && holding.lockedControls.Count > 0;
    private SonnyBar bar;
    private PlaceholderRobot template;
    private SonnyCube cube;
    private Collider2D coreHit;
    private Coroutine waveRoutine;
    private bool brokeLoose, looseWaveSent, downBefore, teachingPylons, taughtPylons, teachingLoose, taughtLoose;
    private int reboots;
    private float rebootLeft = -1f;
    private int shieldDeflects, cubeDeflects;
    private Step hintedAt = Step.Waiting;
    private bool cubeHinted;
    private bool alarmLights;
    private float lightIntensity;
    private Color lightColor;
    private Light2D alarmGlow;

    void Awake() => Instance = this;

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (playerHealth != null) playerHealth.Died -= OnPlayerDied;
        PlayerHealthHandler.Returning -= OnReturning;
        PlayerHealthHandler.Respawned -= OnRespawned;
        if (running) Teleporter.ReleaseAll();
    }

    void OnDisable()
    {
        if (HoldsPlayer && holding == this) SkipPrompt.Hide();
    }

    IEnumerator Start()
    {
        if (player == null) player = FindAnyObjectByType<PlayerController>();
        if (sonny == null) sonny = FindAnyObjectByType<SonnyBox>();
        if (player == null || sonny == null) yield break;
        playerHealth = player.GetComponent<Health>();
        playerHandler = player.GetComponent<PlayerHealthHandler>();
        playerBody = player.GetComponent<Rigidbody2D>();
        if (playerHealth != null) playerHealth.Died += OnPlayerDied;
        PlayerHealthHandler.Returning += OnReturning;
        PlayerHealthHandler.Respawned += OnRespawned;
        coreLeft = coreHealth;

        waiting = new GameObject("Waiting Units").transform;
        waiting.SetParent(transform, false);
        waiting.gameObject.SetActive(false);

        yield return null;
        StationMap.Find(sonny.transform.position, out _, out arena);
        BuildParts();

        while (step == Step.Waiting && !resumed)
        {
            if (ReadyToMeet()) break;
            if (playerHandler != null && playerHandler.HeldRespawn == null && TutorialHud.Get().Objective == confrontObjective && InArena()) HoldRespawn();
            yield return null;
        }
        if (resumed) yield break;
        StartCoroutine(Meet());
    }

    // a save or a checkpoint jump starting it partway
    public bool Owns(string objective, out Step at)
    {
        at = Step.Waiting;
        if (string.IsNullOrEmpty(objective)) return false;
        if (objective == unitsObjective) at = Step.Units;
        else if (objective == pylonsObjective || System.Array.IndexOf(oldPylonsObjectives, objective) >= 0) at = Step.Pylons;
        else if (objective == looseObjective || System.Array.IndexOf(oldLooseObjectives, objective) >= 0) at = Step.Loose;
        else if (objective == lastPylonsObjective || System.Array.IndexOf(oldLastPylonsObjectives, objective) >= 0) at = Step.LastPylons;
        else if (objective == coreObjective) at = Step.Core;
        else if (FinalFlare.Owns(objective)) at = Step.Dead;
        return at != Step.Waiting;
    }

    public string ObjectiveFor(Step at)
    {
        switch (at)
        {
            case Step.Units: return unitsObjective;
            case Step.Pylons: return pylonsObjective;
            case Step.Loose: return looseObjective;
            case Step.LastPylons: return lastPylonsObjective;
            case Step.Core: return coreObjective;
            case Step.Dead: return FinalFlare.Objective;
            default: return "";
        }
    }

    public void ResumeAt(Step at)
    {
        resumed = true;
        StartCoroutine(Resume(at));
    }

    IEnumerator Resume(Step at)
    {
        while (pylonParts.Count == 0 && sonny != null && sonny.PylonCount > 0) yield return null;
        step = at;
        HoldRespawn();
        MakeRumble();
        if (at != Step.Dead && !InArena()) PutPlayer(respawn.Value);
        for (int i = 0; i < pylonParts.Count; i++)
        {
            bool front = i < 2;
            bool broken = at >= Step.Core || (front && at >= Step.Loose);
            bool hot = !broken && ((front && at == Step.Pylons) || (!front && at == Step.LastPylons));
            pylonParts[i].Set(broken ? SonnyBox.PylonState.Broken : hot ? SonnyBox.PylonState.Overloaded : SonnyBox.PylonState.Live);
        }
        sonny.Awaken();
        SonnyScreen.SetAll(at != Step.Dead);
        if (at == Step.Dead)
        {
            sonny.ShutDown(true);
            SonnyScreen.SetAll(false);
            KillAllUnits(false);
            FinalFlare.Begin(sonny, player, true);
            yield break;
        }
        sonny.SetShield(at != Step.Core, true);
        BeginFight(false);
        yield return new WaitForSeconds(1.2f);
        Taunt(playerReturned);
    }

    bool ReadyToMeet()
    {
        if (TutorialHud.Get().Objective != confrontObjective && HasArrival()) return false;
        if (playerHealth != null && playerHealth.IsDead) return false;
        Vector2 at = player.transform.position;
        return Vector2.Distance(at, sonny.transform.position) <= wakeRange && InArena();
    }

    bool InArena() => arena == null || arena.World.Contains(player.transform.position);

    static BlockedWay Arrival() => System.Array.Find(FindObjectsByType<BlockedWay>(), w => w.stage == "control-room");
    static bool HasArrival() => Arrival() != null;

    // dying from here on brings them back near sonny, whatever else sets a point
    void HoldRespawn()
    {
        if (respawn == null) respawn = FindRespawn();
        if (playerHandler != null) playerHandler.HeldRespawn = new Vector3(respawn.Value.x, respawn.Value.y, player.transform.position.z);
    }

    // open floor a few steps from sonny, clear of its pylons, and in front of it if there's room
    Vector2 FindRespawn()
    {
        if (hatches.Count == 0) FindHatches();
        Vector2 box = sonny.transform.position;
        Vector2 best = box + new Vector2(0f, -3f);
        float bestScore = float.MaxValue;
        foreach (Vector2 at in hatches)
        {
            float score = Mathf.Abs(Vector2.Distance(at, box) - respawnAway);
            if (at.y > box.y + 1f) score += 2f;
            if (Blocked(at, 1f)) score += 1.5f;
            for (int i = 0; i < sonny.PylonCount; i++)
                if (Vector2.Distance(at, sonny.Pylon(i).position) < 2.5f) score += 10f;
            if (score >= bestScore) continue;
            bestScore = score;
            best = at;
        }
        return best + new Vector2(0f, DepthSort.FeetToCenter);
    }

    void PutPlayer(Vector2 at)
    {
        player.transform.position = new Vector3(at.x, at.y, player.transform.position.z);
        if (playerBody != null) playerBody.position = at;
        Camera cam = Camera.main;
        if (cam != null && cam.TryGetComponent(out CameraFallow follow)) follow.SnapToPlayer();
    }

    IEnumerator Meet()
    {
        SetControls(false);
        TutorialHud.Get().HidePrompt();
        Teleporter.HoldAll("It's sealed shut... it's not letting me out");
        running = true;
        HoldRespawn();
        MakeRumble();

        Camera cam = Camera.main;
        normalView = cam != null ? cam.orthographicSize : 0f;
        yield return Scene(Meeting());

        sonny.Awaken();
        SonnyScreen.SetAll(true);
        sonny.SetShield(true, skipped);
        EndScene(fightView);
        step = Step.Units;
        BeginFight(true);
    }

    IEnumerator Meeting()
    {
        TutorialHud hud = TutorialHud.Get();
        SkippableScene.Alongside(hud.Letterbox(true, 0.8f));
        SkippableScene.Alongside(hud.Vignette(0.6f, 2f));
        Frame(1.6f, 2.5f);
        yield return PanTo((Vector2)sonny.transform.position + new Vector2(0f, 3.5f), 2.5f);

        sonny.Awaken();
        SonnyScreen.SetAll(true);
        CameraShake.Shake(0.25f);
        yield return new WaitForSeconds(1f);
        yield return Script(meeting);

        Sfx.Play("Surge Klaxon", 0.8f);
        StationRumble.Punch(0.6f);
        sonny.SetShield(true);
        yield return new WaitForSeconds(0.6f);
    }

    // with the skip prompt up: skipped, it cuts to black and EndScene brings them back
    IEnumerator Scene(IEnumerator scene)
    {
        Quiet();
        skipped = false;
        yield return SkippableScene.Play(scene, Skipped);
    }

    IEnumerator Skipped()
    {
        skipped = true;
        yield return TutorialHud.Get().FadeTo(1f, 0.25f);
    }

    // the camera back on the player and controls back, at once if it was skipped
    void EndScene(float view)
    {
        TutorialHud hud = TutorialHud.Get();
        FollowPlayer();
        Frame(view, skipped ? 0f : 1.2f);
        StartCoroutine(hud.Letterbox(false, skipped ? 0f : 0.6f));
        StartCoroutine(hud.Vignette(0f, skipped ? 0f : 1f));
        SetControls(true);
        if (!skipped) return;
        Camera cam = Camera.main;
        if (cam != null && cam.TryGetComponent(out CameraFallow follow)) follow.SnapToPlayer();
        StartCoroutine(hud.FadeTo(0f, 0.4f));
    }

    void BeginFight(bool fresh)
    {
        running = true;
        HoldRespawn();
        Teleporter.HoldAll("It's sealed shut... it's not letting me out");
        if (!fresh)
        {
            Camera cam = Camera.main;
            if (normalView <= 0f && cam != null) normalView = cam.orthographicSize;
            Frame(fightView, 1f);
        }
        if (bar == null) bar = SonnyBar.Create();
        bar.Show(true);
        UpdateBar();
        Music.Play(Music.Track.Boss, 1.2f);
        if (fightRoutine != null) StopCoroutine(fightRoutine);
        fightRoutine = StartCoroutine(Fight());
        if (lightningRoutine != null) StopCoroutine(lightningRoutine);
        lightningRoutine = StartCoroutine(Lightning());
        if (herdRoutine != null) StopCoroutine(herdRoutine);
        herdRoutine = StartCoroutine(Herd());
    }

    // keeps units after the player, and moves any that got stuck somewhere
    IEnumerator Herd()
    {
        var marks = new Dictionary<PlaceholderRobot, (Vector2 at, float since)>();
        while (running && step != Step.Dead)
        {
            yield return new WaitForSeconds(1.5f);
            if (player == null || (playerHealth != null && playerHealth.IsDead)) continue;
            Vector2 me = player.transform.position;
            foreach (PlaceholderRobot bot in units.ToArray())
            {
                if (bot == null || !bot.isActiveAndEnabled || (bot.TryGetComponent(out Health h) && h.IsDead)) continue;
                Vector2 at = bot.transform.position;
                if (bot.IsShorted || !marks.TryGetValue(bot, out var mark) || Vector2.Distance(mark.at, at) > 1f)
                {
                    marks[bot] = (at, Time.time);
                    if (!bot.IsShorted && !bot.IsHunting) bot.Alarm(me);
                    continue;
                }
                if (!bot.IsHunting) bot.Alarm(me);
                if (Time.time - mark.since < 7f || Vector2.Distance(at, me) < 3f) continue;
                Vector2 to = PickHatch();
                HitEffects.Ring(at, HatchColor, 1.2f);
                HitEffects.Ring(to, HatchColor, 1.6f);
                bot.transform.position = new Vector3(to.x, to.y, bot.transform.position.z);
                if (bot.TryGetComponent(out Rigidbody2D body)) body.position = to;
                marks[bot] = (to, Time.time);
            }
        }
    }

    IEnumerator Fight()
    {
        while (step != Step.Dead)
        {
            switch (step)
            {
                case Step.Units:
                    SetObjective(unitsObjective);
                    ClaimUnitsInRoom();
                    yield return Wave(firstWave);
                    step = Step.Pylons;
                    break;
                case Step.Pylons:
                    yield return Breather();
                    SetObjective(pylonsObjective);
                    yield return Overload(0, 1, pylonsOverload, true);
                    step = Step.Loose;
                    break;
                case Step.Loose:
                    yield return Breather();
                    yield return BreakLoose(!brokeLoose);
                    brokeLoose = true;
                    SetObjective(looseObjective);
                    if (!looseWaveSent && looseWave.Length > 0)
                    {
                        looseWaveSent = true;
                        waveRoutine = StartCoroutine(LooseWave());
                    }
                    while (cube != null && !cube.IsDown) yield return null;
                    step = Step.LastPylons;
                    break;
                case Step.LastPylons:
                    SetObjective(lastPylonsObjective);
                    yield return Reboot();
                    break;
                case Step.Core:
                    yield return Breather();
                    ShieldBreaks();
                    SetObjective(coreObjective);
                    yield return CoreLoose();
                    while (coreLeft > 0f) yield return null;
                    step = Step.Dead;
                    break;
            }
        }
        fightRoutine = null;
        yield return Fall();
    }

    IEnumerator Breather()
    {
        if (playerHealth != null && !playerHealth.IsDead) playerHealth.Heal(playerHealth.maxHealth);
        yield return new WaitForSeconds(0.8f);
    }

    IEnumerator Wave(PlaceholderRobot.BotKind[] kinds)
    {
        Sfx.Play("Surge Klaxon", 0.6f);
        foreach (PlaceholderRobot.BotKind kind in kinds)
        {
            yield return Spawn(kind);
            yield return new WaitForSeconds(botGap);
        }
        while (AliveUnits() > 0) yield return null;
        yield return new WaitForSeconds(0.6f);
    }

    IEnumerator CoreWave()
    {
        int next = 0;
        float due = Time.time + 2f;
        while (coreLeft > 0f)
        {
            if (Time.time >= due && AliveUnits() < coreWaveAtOnce && coreWave.Length > 0)
            {
                yield return Spawn(coreWave[next++ % coreWave.Length]);
                due = Time.time + coreWaveEvery;
            }
            yield return null;
        }
    }

    IEnumerator Overload(int a, int b, string[] words, bool teach)
    {
        Heat(a, b);
        if (teach && !taughtPylons)
        {
            teachingPylons = true;
            TutorialHud.Get().ShowPromptWithHint(pylonsPrompt, pylonsHint);
        }
        Talk(words);
        while (Standing(a, b)) yield return null;
        yield return new WaitForSeconds(0.5f);
    }

    void Heat(params int[] which)
    {
        Sfx.Play("Surge Klaxon", 0.7f);
        foreach (int i in which)
        {
            if (i >= pylonParts.Count || pylonParts[i].State != SonnyBox.PylonState.Live) continue;
            pylonParts[i].Set(SonnyBox.PylonState.Overloaded);
            HitEffects.Sparks(sonny.PylonTop(i), Vector2.up, 14, 4f, 360f, Color.white, SparkHot);
            LightFlash.Spawn(sonny.PylonTop(i), SparkHot, 3f, 1.5f, 0.4f);
        }
    }

    bool Standing(params int[] which) =>
        System.Array.Exists(which, i => i < pylonParts.Count && pylonParts[i].State != SonnyBox.PylonState.Broken);

    // the cube tears off its base: the long way the first time
    IEnumerator BreakLoose(bool full)
    {
        TutorialHud hud = TutorialHud.Get();
        StopArcs();
        if (full)
        {
            SetControls(false);
            hud.HidePrompt();
            Music.Dim(0.3f, 0.6f);
            yield return Scene(TearingLoose());
            if (skipped)
            {
                AlarmLights(true);
                sonny.SetShield(false, true);
                LetLoose(true, false);
            }
            if (cube != null) cube.hold = false;
            Music.Dim(1f, skipped ? 0.4f : 1.5f);
            EndScene(fightView);
        }
        else
        {
            yield return Strain(0.9f, 1);
            TearOff();
            LetLoose(false, false);
            yield return new WaitForSeconds(1f);
        }
        if (taughtLoose || cube == null || cube.IsDown) yield break;
        teachingLoose = true;
        hud.ShowPromptWithHint(loosePrompt, looseHint);
    }

    IEnumerator TearingLoose()
    {
        SkippableScene.Alongside(TutorialHud.Get().Letterbox(true, 0.6f));
        Frame(1.4f, 1.2f);
        yield return PanTo((Vector2)sonny.transform.position + new Vector2(0f, 3.5f), 1.2f);
        yield return Script(breakLoose);
        yield return Strain(1.8f, 4);
        TearOff();
        LetLoose(false, true);
        yield return new WaitForSeconds(1f);
        yield return Script(loose);
    }

    IEnumerator Strain(float seconds, int quakes)
    {
        AlarmLights(true);
        sonny.SetShield(false);
        sonny.Strain(seconds);
        if (StationRumble.Instance != null) StationRumble.Instance.Rumble(0.35f, seconds, quakes);
        for (float t = 0f; t < seconds; t += 0.2f)
        {
            Sfx.Play("Grab Struggle", 0.8f, 0.6f);
            yield return new WaitForSeconds(0.2f);
        }
    }

    void TearOff()
    {
        Vector2 rip = sonny.ChipCenter + new Vector2(0f, 3.2f);
        HitStop.Freeze(0.12f);
        CameraShake.Shake(0.9f);
        StationRumble.Punch(0.8f);
        LightFlash.Spawn(rip, Color.white, 8f, 3f, 0.5f);
        HitEffects.Explosion(rip, Vector2.up, new Color(0.3f, 0.28f, 0.3f), 16);
        HitEffects.Sparks(rip, Vector2.up, 24, 6f, 360f, Color.white, SparkHot);
        Sfx.Play("Break Free", 1f, 0.6f);
        Sfx.Play("Wall Breach", 0.8f, 0.8f);
    }

    void MakeCube()
    {
        sonny.SetCubeAway(true);
        cube = SonnyCube.Create(sonny, player.transform, arena != null ? arena.World : default);
        if (hatches.Count == 0) FindHatches();
        cube.Floor = hatches;
        cube.Reboots = reboots;
    }

    void LetLoose(bool ripped, bool hold)
    {
        if (cube == null)
        {
            MakeCube();
            cube.KnockedDown += OnCubeDown;
            cube.Missed += OnCubeMissed;
        }
        cube.hold = hold;
        cube.Begin(ripped);
        UpdateBar();
    }

    // the core's open: a moment at it on its base, then it's off and won't go back
    IEnumerator CoreLoose()
    {
        Talk(coreOpen);
        for (float t = 0f; t < coreDocked && coreLeft > 0f; t += Time.deltaTime) yield return null;
        if (coreLeft > 0f) yield return Strain(0.9f, 1);
        if (coreLeft <= 0f) yield break;
        TearOff();
        MakeCube();
        coreHit.enabled = false;
        cube.Lightning = CastFromLens;
        cube.BeginBare(Fury);
        UpdateBar();
        waveRoutine = StartCoroutine(CoreWave());
    }

    // how badly hurt the core is: 1 under half, 2 under a quarter
    int Fury => coreLeft <= coreHealth * 0.25f ? 2 : coreLeft <= coreHealth * 0.5f ? 1 : 0;

    Vector2 Eye => cube != null && step >= Step.Core ? cube.Eye : sonny.Lens;

    bool CastFromLens()
    {
        if (lensArc == null || !lensArc.Ready) return false;
        lensArc.strikes = 4 + Fury;
        lensArc.telegraphSeconds = 1.1f - 0.12f * Fury;
        lensArc.Cast(player.transform.position, playerBody != null ? playerBody.linearVelocity : Vector2.zero);
        return true;
    }

    void LateUpdate()
    {
        if (lensArc == null) return;
        Vector2 at = Eye - new Vector2(0f, 0.87f);
        lensArc.transform.position = new Vector3(at.x, at.y, lensArc.transform.position.z);
    }

    IEnumerator LooseWave()
    {
        yield return new WaitForSeconds(3f);
        foreach (PlaceholderRobot.BotKind kind in looseWave)
        {
            yield return Spawn(kind);
            yield return new WaitForSeconds(botGap);
        }
        waveRoutine = null;
    }

    void OnCubeDown(bool wall)
    {
        taughtLoose = true;
        if (teachingLoose)
        {
            teachingLoose = false;
            TutorialHud.Get().CompletePrompt();
        }
        Taunt(downTaunts, true);
        UpdateBar();
    }

    void OnCubeMissed()
    {
        if (Random.value < 0.4f) Taunt(looseTaunts);
    }

    // knocked down: the back pylons open until it reboots
    IEnumerator Reboot()
    {
        Heat(BackPylons);
        if (!downBefore) Talk(knockedDown);
        downBefore = true;
        rebootLeft = rebootSeconds;
        float strained = 0f;
        while (rebootLeft > 0f && Standing(BackPylons))
        {
            rebootLeft -= Time.deltaTime;
            if (rebootLeft < 4f && cube == null && Time.time >= strained)
            {
                sonny.Strain(0.3f);
                strained = Time.time + 0.9f;
            }
            UpdateBar();
            yield return null;
        }
        rebootLeft = -1f;
        while (cube != null) yield return null;
        if (!Standing(BackPylons))
        {
            yield return new WaitForSeconds(0.5f);
            step = Step.Core;
            yield break;
        }
        foreach (int i in BackPylons)
            if (i < pylonParts.Count && pylonParts[i].State == SonnyBox.PylonState.Overloaded) pylonParts[i].Set(SonnyBox.PylonState.Live);
        UpdateBar();
        reboots++;
        yield return Script(rebooted);
        step = Step.Loose;
    }

    void ShieldBreaks()
    {
        Vector2 lens = sonny.Lens;
        sonny.SetShield(false);
        Sfx.Play("Core Surge", 0.9f);
        Sfx.Play("Wall Breach", 0.6f, 1.4f);
        CameraShake.Shake(0.6f);
        HitStop.Freeze(0.1f);
        LightFlash.Spawn(lens, Color.white, 8f, 2.5f, 0.5f);
        HitEffects.Ring(lens, HatchColor, 6f);
        HitEffects.Ring(lens, ShieldBlue, 9f);
        HitEffects.Sparks(lens, Vector2.up, 30, 7f, 360f, Color.white, ShieldBlue);
    }

    // red emergency light while it's loose, back to normal once it's dead
    void AlarmLights(bool on)
    {
        StationRumble rumble = StationRumble.Instance;
        if (rumble == null || on == alarmLights) return;
        if (on)
        {
            lightIntensity = rumble.BaseLightIntensity;
            lightColor = rumble.BaseLightColor;
            rumble.SetLightBase(lightIntensity * 0.8f, Color.Lerp(lightColor, AlarmRed, 0.65f));
        }
        else rumble.SetLightBase(lightIntensity, lightColor);
        alarmLights = on;
        if (!on || alarmGlow != null) return;
        Rect room = arena != null ? arena.World : new Rect((Vector2)sonny.transform.position - Vector2.one * 12f, Vector2.one * 24f);
        alarmGlow = new GameObject("Alarm Glow").AddComponent<Light2D>();
        alarmGlow.transform.SetParent(transform, false);
        alarmGlow.transform.position = room.center;
        alarmGlow.lightType = Light2D.LightType.Point;
        alarmGlow.color = AlarmRed;
        alarmGlow.pointLightOuterRadius = room.size.magnitude * 0.5f + 2f;
        alarmGlow.pointLightInnerRadius = alarmGlow.pointLightOuterRadius * 0.6f;
        alarmGlow.falloffIntensity = 0.4f;
        alarmGlow.shadowsEnabled = false;
        alarmGlow.intensity = 0f;
    }

    void Update()
    {
        if (alarmGlow == null) return;
        float wanted = alarmLights ? 0.32f + 0.2f * Mathf.Sin(Time.time * 3.5f) : 0f;
        alarmGlow.intensity = Mathf.MoveTowards(alarmGlow.intensity, wanted, Time.deltaTime * 1.2f);
        if (!alarmLights && alarmGlow.intensity <= 0f) Destroy(alarmGlow.gameObject);
    }

    // the station's own, for the fight and the ending after it
    void MakeRumble()
    {
        if (StationRumble.Instance != null) return;
        var holder = new GameObject("Station Rumble");
        holder.SetActive(false);
        var rumble = holder.AddComponent<StationRumble>();
        rumble.rumbleOnItsOwn = false;
        rumble.aimAtPlayerChance = 0f;
        rumble.debrisDamage = 0f;
        rumble.rumbleSound = rumble.ambientSound = "";
        rumble.onTop = true;
        rumble.globalLight = System.Array.Find(FindObjectsByType<Light2D>(), l => l.lightType == Light2D.LightType.Global);
        rumble.floor = System.Array.Find(FindObjectsByType<Tilemap>(), t => t.name == "floor" && t.HasTile(t.WorldToCell(respawn.Value)));
        holder.SetActive(true);
    }

    IEnumerator Lightning()
    {
        float due = Time.time + 3f;
        while (running && step != Step.Dead)
        {
            yield return null;
            if (player == null || (playerHealth != null && playerHealth.IsDead)) continue;
            if (step != Step.Pylons) continue;
            if (Time.time < due) continue;
            var live = new List<int>();
            for (int i = 0; i < pylonParts.Count; i++)
                if (pylonParts[i].State == SonnyBox.PylonState.Live && pylonArcs[i] != null && pylonArcs[i].Ready) live.Add(i);
            if (live.Count == 0) continue;
            int pick = live[Random.Range(0, live.Count)];
            pylonArcs[pick].Cast(player.transform.position, playerBody != null ? playerBody.linearVelocity : Vector2.zero);
            due = Time.time + lightningEvery;
        }
    }

    IEnumerator Spawn(PlaceholderRobot.BotKind kind)
    {
        Vector2 at = PickHatch();
        HitEffects.Ring(at, HatchColor, 1.6f);
        LightFlash.Spawn(at, HatchColor, 2.5f, 1.2f, 0.6f);
        Sfx.At("Robot Alert", at, 0.9f);
        for (float t = 0f; t < 0.6f; t += 0.15f)
        {
            HitEffects.Sparks(at, Vector2.up, 3, 2.5f, 120f, Color.white, HatchColor);
            yield return new WaitForSeconds(0.15f);
        }

        PlaceholderRobot bot = MakeUnit(kind, at);
        if (bot == null) yield break;
        units.Add(bot);
        HitEffects.Dust(at, new Color(0.35f, 0.33f, 0.32f), 1.2f);
        Sfx.At("Wall Breach", at, 0.6f);
        Transform body = bot.transform;
        for (float t = 0f; t < 0.3f; t += Time.deltaTime)
        {
            if (bot == null) yield break;
            float s = Mathf.Lerp(0.3f, 1f, t / 0.3f);
            body.localScale = new Vector3(s, s, 1f);
            yield return null;
        }
        if (bot == null) yield break;
        body.localScale = Vector3.one;
        bot.Alarm(player.transform.position);
    }

    PlaceholderRobot MakeUnit(PlaceholderRobot.BotKind kind, Vector2 at)
    {
        GameObject from = botPrefab;
        if (from == null)
        {
            if (template == null)
                template = System.Array.Find(FindObjectsByType<PlaceholderRobot>(FindObjectsInactive.Include), r => !units.Contains(r));
            if (template == null)
            {
                Debug.LogWarning($"{name}: there's no robot prefab and no robot in the scene to copy, so Sonny has no units.", this);
                return null;
            }
            from = template.gameObject;
        }

        GameObject made = Instantiate(from, waiting);
        made.name = $"Sonny's {kind}";
        made.SetActive(true);
        made.transform.position = new Vector3(at.x, at.y, player.transform.position.z);
        var bot = made.GetComponent<PlaceholderRobot>();
        var health = made.GetComponent<Health>();
        if (bot == null || health == null)
        {
            Destroy(made);
            return null;
        }
        bot.look = kind;
        bot.patrolRoute = new Vector2[0];
        bot.roamArea = null;
        bot.blind = false;
        bot.moveSpeed = 4.2f;
        bot.sightRange = 16f;
        bot.detectionTime = 0.25f;
        bot.smartSenses = true;
        bot.eyeGlowRadius = 1.3f;
        switch (kind)
        {
            case PlaceholderRobot.BotKind.Hauler:
                health.maxHealth = Mathf.Round(health.maxHealth * 1.8f);
                bot.moveSpeed *= 0.75f;
                bot.damage = 2f;
                bot.knockback = 1.2f;
                bot.windupTime = 0.6f;
                bot.attackRange = 1.3f;
                bot.hitReach = 0.85f;
                bot.hitRadius = 0.6f;
                break;
            case PlaceholderRobot.BotKind.Arc:
                health.maxHealth = Mathf.Max(3f, Mathf.Round(health.maxHealth * 0.7f));
                break;
        }
        made.transform.SetParent(transform, true);
        return bot;
    }

    Vector2 PickHatch()
    {
        if (hatches.Count == 0) FindHatches();
        if (hatches.Count == 0) return (Vector2)sonny.transform.position + new Vector2(0f, -3f);
        Vector2 me = player.transform.position;
        var seen = new List<Vector2>();
        var near = new List<Vector2>();
        foreach (Vector2 h in hatches)
        {
            float d = Vector2.Distance(h, me);
            if (d < 5f || d > 13f) continue;
            if (units.Exists(u => u != null && Vector2.Distance(u.transform.position, h) < 2.5f)) continue;
            near.Add(h);
            if (InSight(h, me)) seen.Add(h);
        }
        if (seen.Count > 0) return seen[Random.Range(0, seen.Count)];
        if (near.Count > 0) return near[Random.Range(0, near.Count)];
        Vector2? closest = null;
        foreach (Vector2 h in hatches)
            if (Vector2.Distance(h, me) >= 3f && (closest == null || Vector2.Distance(h, me) < Vector2.Distance(closest.Value, me))) closest = h;
        return closest ?? hatches[0];
    }

    bool InSight(Vector2 from, Vector2 to)
    {
        foreach (RaycastHit2D hit in Physics2D.LinecastAll(from, to))
        {
            if (hit.collider.isTrigger || hit.transform.IsChildOf(player.transform)) continue;
            if (hit.collider.GetComponentInParent<PlaceholderRobot>() != null) continue;
            return false;
        }
        return true;
    }

    // floor the player can actually reach, so no unit comes up somewhere cut off
    void FindHatches()
    {
        hatches.Clear();
        Rect floor = arena != null ? arena.World : new Rect((Vector2)sonny.transform.position - new Vector2(13f, 5f), new Vector2(26f, 20f));
        var corner = new Vector2(floor.xMin + 0.5f, floor.yMin + 0.5f);
        int width = Mathf.Max(1, Mathf.FloorToInt(floor.width)), height = Mathf.Max(1, Mathf.FloorToInt(floor.height));
        var open = new bool[width, height];
        var reached = new bool[width, height];
        BlockedWay arrival = InArena() ? null : Arrival();
        Vector2 me = InArena() ? player.transform.position : arrival != null ? arrival.standAt : (Vector2)sonny.transform.position + new Vector2(0f, -4f);
        Vector2Int from = new Vector2Int(-1, -1);
        float closest = float.MaxValue;
        for (int x = 0; x < width; x++)
            for (int y = 0; y < height; y++)
            {
                Vector2 at = corner + new Vector2(x, y);
                open[x, y] = !Blocked(at, 0.4f);
                float d = Vector2.Distance(at, me);
                if (open[x, y] && d < closest)
                {
                    closest = d;
                    from = new Vector2Int(x, y);
                }
            }
        if (from.x < 0) return;

        var queue = new Queue<Vector2Int>();
        queue.Enqueue(from);
        reached[from.x, from.y] = true;
        Vector2Int[] steps = { Vector2Int.left, Vector2Int.right, Vector2Int.up, Vector2Int.down };
        while (queue.Count > 0)
        {
            Vector2Int cell = queue.Dequeue();
            foreach (Vector2Int step in steps)
            {
                Vector2Int next = cell + step;
                if (next.x < 0 || next.y < 0 || next.x >= width || next.y >= height || reached[next.x, next.y] || !open[next.x, next.y]) continue;
                reached[next.x, next.y] = true;
                queue.Enqueue(next);
            }
        }

        Vector2 middle = sonny.transform.position;
        for (int x = 0; x < width; x++)
            for (int y = 0; y < height; y++)
            {
                if (!reached[x, y]) continue;
                Vector2 at = corner + new Vector2(x, y);
                Vector2 off = at - middle;
                if (Mathf.Abs(off.x) < 4.5f && off.y > -1.5f && off.y < 4.5f) continue;
                if (Blocked(at, 0.7f)) continue;
                hatches.Add(at);
            }
    }

    static bool Blocked(Vector2 at, float radius)
    {
        foreach (Collider2D hit in Physics2D.OverlapCircleAll(at, radius))
            if (!hit.isTrigger && !hit.CompareTag("Player")) return true;
        return false;
    }

    int AliveUnits()
    {
        units.RemoveAll(u => u == null);
        int alive = 0;
        foreach (PlaceholderRobot u in units)
            if (u.isActiveAndEnabled && u.TryGetComponent(out Health h) && !h.IsDead) alive++;
        return alive;
    }

    void ClaimUnitsInRoom()
    {
        if (arena == null) return;
        foreach (PlaceholderRobot bot in FindObjectsByType<PlaceholderRobot>())
        {
            if (units.Contains(bot) || !arena.World.Contains(bot.transform.position)) continue;
            if (bot.TryGetComponent(out Health h) && h.IsDead) continue;
            units.Add(bot);
            bot.Alarm(player.transform.position);
        }
    }

    void BuildParts()
    {
        sonny.AddScreens();
        for (int i = 0; i < sonny.PylonCount; i++)
        {
            Transform pylon = sonny.Pylon(i);
            SonnyPylon part = pylon.gameObject.AddComponent<SonnyPylon>();
            part.Set(this, i, pylonHealth);
            pylonParts.Add(part);

            var arc = new GameObject("Arc").transform;
            arc.SetParent(pylon, false);
            arc.position = sonny.PylonTop(i) - new Vector2(0f, 0.87f);
            ArcCaster caster = arc.gameObject.AddComponent<ArcCaster>();
            caster.strikes = 3;
            caster.telegraphSeconds = 1.15f;
            pylonArcs.Add(caster);
        }

        var lens = new GameObject("Lens Arc").transform;
        lens.SetParent(sonny.transform, false);
        lens.position = sonny.Lens - new Vector2(0f, 0.87f);
        lensArc = lens.gameObject.AddComponent<ArcCaster>();
        lensArc.strikes = 4;
        lensArc.spread = 2.2f;
        lensArc.telegraphSeconds = 1.1f;

        var core = new GameObject("Core").AddComponent<SonnyCore>();
        core.transform.SetParent(sonny.transform, false);
        core.fight = this;
        var hit = core.gameObject.AddComponent<PolygonCollider2D>();
        hit.isTrigger = true;
        coreHit = hit;
        Vector2 middle = new Vector2(0f, 1.69f);
        hit.points = new[] { new Vector2(0f, 0.44f), new Vector2(2.5f, 1.69f), new Vector2(0f, 2.94f), new Vector2(-2.5f, 1.69f) }
            .Select(p => middle + (p - middle) * 1.35f).ToArray();
    }

    public void PylonBroke(int index)
    {
        Vector2 top = sonny.PylonTop(index);
        HitEffects.Explosion(top - new Vector2(0f, 1.5f), Vector2.up, new Color(0.3f, 0.28f, 0.3f), 10);
        HitEffects.Sparks(top, Vector2.down, 18, 5f, 360f, Color.white, SparkHot);
        LightFlash.Spawn(top, SparkHot, 4f, 2f, 0.5f);
        Sfx.At("Robot Explode", top, 1f);
        CameraShake.Shake(0.5f);
        HitStop.Freeze(0.08f);
        sonny.Hurt();
        if (pylonArcs[index] != null) pylonArcs[index].Interrupt();
        if (pylonBroken.Length > 0) Taunt(new[] { pylonBroken[brokenSaid++ % pylonBroken.Length] });
        if (teachingPylons)
        {
            teachingPylons = false;
            taughtPylons = true;
            TutorialHud.Get().CompletePrompt();
        }
        UpdateBar();
    }

    public void HurtCore(DamageInfo info)
    {
        if (!CoreOpen || (playerHealth != null && playerHealth.IsDead)) return;
        float before = coreLeft;
        int furyBefore = Fury;
        coreLeft = Mathf.Max(0f, coreLeft - info.amount);
        Vector2 at = info.point ?? Eye;
        sonny.Hurt();
        HitEffects.Sparks(at, -info.direction, 10, 4.5f, 140f, Color.white, HatchColor);
        Sfx.At("Robot Hit", at, 1f, 0.7f);
        CameraShake.Shake(0.2f);
        for (int i = 0; i < coreHurt.Length; i++)
        {
            float mark = coreHealth * (1f - (i + 1f) / (coreHurt.Length + 1f));
            if (before > mark && coreLeft <= mark && hurtSaid <= i)
            {
                hurtSaid = i + 1;
                Taunt(new[] { coreHurt[i] }, true);
            }
        }
        if (coreLeft > 0f && Fury > furyBefore)
        {
            Sfx.Play("Surge Klaxon", 0.7f);
            CameraShake.Shake(0.4f);
            if (cube != null) cube.Enrage(Fury);
            else sonny.Strain(1.4f);
        }
        UpdateBar();
        if (coreLeft > 0f) return;
        if (playerHealth != null) playerHealth.MakeInvincible(2f);
        if (cube != null) cube.Die();
    }

    // the shield took it: a ping, and a hint once a step if it keeps happening
    public void Deflect(DamageInfo info, PylonCue cue = null)
    {
        Vector2 at = info.point ?? sonny.Lens;
        sonny.ShieldHit();
        Ping(at, info.direction);
        if (cue != null) cue.Hit(false);
        if (cue == null || hintedAt == step || !pylonParts.Exists(p => p.State == SonnyBox.PylonState.Overloaded)) return;
        if (++shieldDeflects < 2) return;
        shieldDeflects = 0;
        hintedAt = step;
        TechnicianVoice.Say(shieldHint);
    }

    public void DeflectCube(DamageInfo info)
    {
        Ping(info.point ?? (cube != null ? cube.Body : sonny.Lens), info.direction);
        if (cubeHinted || ++cubeDeflects < 2) return;
        cubeHinted = true;
        TechnicianVoice.Say(cubeHint);
    }

    static void Ping(Vector2 at, Vector2 direction)
    {
        HitEffects.Sparks(at, -direction, 6, 3.5f, 90f, Color.white, ShieldBlue);
        HitEffects.Ring(at, ShieldBlue, 1.1f);
        Sfx.At("Shield Ping", at, 0.9f);
    }

    IEnumerator Fall()
    {
        running = false;
        if (lightningRoutine != null) StopCoroutine(lightningRoutine);
        if (herdRoutine != null) StopCoroutine(herdRoutine);
        if (waveRoutine != null) StopCoroutine(waveRoutine);
        StopArcs();
        Music.Stop(0.15f);
        TutorialHud hud = TutorialHud.Get();
        SaveGame.Enabled = false;
        hud.SetObjective("");
        SaveGame.Enabled = true;
        if (bar != null) bar.Show(false);

        HitStop.Hold(0.15f, 0.6f);
        CameraShake.Shake(1f);
        StationRumble.Punch(1f);
        LightFlash.Spawn(Eye, Color.white, 9f, 3f, 0.8f);
        HitEffects.Explosion(Eye, Vector2.up, new Color(0.5f, 0.12f, 0.1f), 24);
        Sfx.Play("Robot Explode", 1f, 0.6f);
        sonny.Flicker(Color.white, 1.2f);
        KillAllUnits(true);

        SetControls(false);
        yield return Scene(LastWords());
        if (cube != null) cube.Vanish();
        cube = null;
        sonny.SetCubeAway(false);
        if (!sonny.IsShutDown) sonny.ShutDown(skipped);
        SonnyScreen.SetAll(false);
        AlarmLights(false);
        Teleporter.ReleaseAll();
        EndScene(1f);
        FinalFlare.Begin(sonny, player, false);
    }

    IEnumerator LastWords()
    {
        yield return new WaitForSeconds(0.8f);
        SkippableScene.Alongside(TutorialHud.Get().Letterbox(true, 0.8f));
        Frame(1.3f, 2f);
        yield return PanTo((Vector2)sonny.transform.position + new Vector2(0f, 2.5f), 2f);
        for (float t = 0f; cube != null && t < 8f; t += Time.deltaTime) yield return null;
        yield return new WaitForSeconds(0.6f);
        yield return Script(lastWords);
        sonny.ShutDown();
        SonnyScreen.SetAll(false);
        AlarmLights(false);
        Sfx.Play("Flatline", 0.6f);
        yield return new WaitForSeconds(3f);
    }

    void KillAllUnits(bool staggered)
    {
        int n = 0;
        foreach (PlaceholderRobot bot in FindObjectsByType<PlaceholderRobot>())
        {
            if (bot == null || !bot.TryGetComponent(out Health h) || h.IsDead) continue;
            if (staggered) StartCoroutine(PowerDown(h, 0.15f + 0.12f * n++));
            else bot.gameObject.SetActive(false);
        }
    }

    IEnumerator PowerDown(Health bot, float after)
    {
        yield return new WaitForSeconds(after);
        if (bot != null && !bot.IsDead) bot.Kill(gameObject);
    }

    void StopArcs()
    {
        foreach (ArcCaster arc in pylonArcs) if (arc != null) arc.Interrupt();
        if (lensArc != null) lensArc.Interrupt();
    }

    void OnPlayerDied()
    {
        if (!running || step == Step.Dead) return;
        StopAllCoroutines();
        fightRoutine = lightningRoutine = herdRoutine = waveRoutine = talking = framing = null;
        SkipPrompt.Hide();
        Quiet();
        StopArcs();
        if (cube != null) cube.Halt();
        if (teachingPylons || teachingLoose) TutorialHud.Get().HidePrompt();
        Music.Stop(1f);
    }

    void OnReturning()
    {
        if (running && step != Step.Dead && fightRoutine == null) ResetFight();
    }

    // all of it back to the first step, while the screen's covered
    void ResetFight()
    {
        foreach (PlaceholderRobot bot in units)
            if (bot != null) Destroy(bot.gameObject);
        units.Clear();
        if (cube != null) cube.Vanish();
        cube = null;
        sonny.SetCubeAway(false);
        if (coreHit != null) coreHit.enabled = true;
        foreach (SonnyPylon part in pylonParts) part.Restore();
        coreLeft = coreHealth;
        hurtSaid = brokenSaid = shieldDeflects = cubeDeflects = reboots = 0;
        hintedAt = Step.Waiting;
        cubeHinted = looseWaveSent = downBefore = teachingPylons = taughtPylons = teachingLoose = taughtLoose = false;
        rebootLeft = -1f;
        AlarmLights(false);
        sonny.Awaken();
        SonnyScreen.SetAll(true);
        sonny.SetShield(true, true);
        step = Step.Units;
        UpdateBar();
        TutorialHud hud = TutorialHud.Get();
        hud.SetFade(0f);
        StartCoroutine(hud.Letterbox(false, 0f));
        StartCoroutine(hud.Vignette(0f, 0f));
    }

    void OnRespawned()
    {
        if (!running || step == Step.Dead || fightRoutine != null) return;
        StartCoroutine(AfterRespawn());
    }

    IEnumerator AfterRespawn()
    {
        SetControls(true);
        FollowPlayer();
        SetObjective(unitsObjective);
        yield return new WaitForSeconds(1.2f);
        Taunt(playerReturned);
        BeginFight(false);
    }

    void UpdateBar()
    {
        if (bar == null) return;
        float total = pylonHealth * pylonParts.Count + coreHealth, left = coreLeft;
        foreach (SonnyPylon part in pylonParts) left += part.Left;
        string state = "SHIELDED";
        if (step == Step.Core) state = Fury == 2 ? "CORE CRITICAL" : Fury == 1 ? "CORE UNSTABLE" : "CORE EXPOSED";
        else if (rebootLeft > 0f) state = $"REBOOTING {Mathf.CeilToInt(rebootLeft)}";
        else if (cube != null && !cube.IsDown) state = "OFF ITS BASE";
        bar.Set(total > 0f ? left / total : 0f, state, state != "SHIELDED");
    }

    void SetObjective(string text)
    {
        TutorialHud.Get().SetObjective(text);
        UpdateBar();
    }

    void Taunt(string[] lines, bool slip = false)
    {
        if (lines == null || lines.Length == 0 || SonnyBroadcast.Speaking || sonny.IsShutDown) return;
        StartCoroutine(SonnyBroadcast.Say(lines[Random.Range(0, lines.Length)], 1.2f, slip));
    }

    // said over the fight, without holding it up
    void Talk(string[] lines)
    {
        if (talking != null) Quiet();
        talking = StartCoroutine(Talking(lines));
    }

    IEnumerator Talking(string[] lines)
    {
        yield return Script(lines);
        talking = null;
    }

    void Quiet()
    {
        if (talking != null) StopCoroutine(talking);
        talking = null;
        SkippableScene.Quiet();
    }

    // sonny: lines on the screens, ! where it slips, the rest the technician's
    IEnumerator Script(string[] lines)
    {
        foreach (string raw in lines)
        {
            if (string.IsNullOrEmpty(raw)) continue;
            bool slip = raw.StartsWith("!");
            string line = slip ? raw.Substring(1) : raw;
            if (line.StartsWith("Sonny:"))
            {
                while (SonnyBroadcast.Speaking) yield return null;
                if (slip) Sfx.Play("Sonny Slip", 0.7f);
                yield return SonnyBroadcast.Say(line.Substring(6).Trim(), 0.8f, slip);
            }
            else yield return TechnicianVoice.Think(line);
        }
    }

    void SetControls(bool on)
    {
        if (on)
        {
            foreach (Behaviour behaviour in lockedControls)
                if (behaviour != null) behaviour.enabled = true;
            lockedControls.Clear();
            if (guarded) playerHealth.cannotDie = false;
            guarded = false;
            return;
        }
        holding = this;
        if (playerHealth != null && !playerHealth.cannotDie) playerHealth.cannotDie = guarded = true;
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

    void Frame(float amount, float seconds)
    {
        if (normalView <= 0f) return;
        if (framing != null) StopCoroutine(framing);
        framing = StartCoroutine(FrameRoutine(normalView * amount, seconds));
    }

    IEnumerator FrameRoutine(float size, float seconds)
    {
        Camera cam = Camera.main;
        if (cam == null || !cam.orthographic) yield break;
        float from = cam.orthographicSize;
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            cam.orthographicSize = Mathf.Lerp(from, size, Mathf.SmoothStep(0f, 1f, t / seconds));
            yield return null;
        }
        cam.orthographicSize = size;
        framing = null;
    }

    IEnumerator PanTo(Vector2 target, float seconds)
    {
        Camera cam = Camera.main;
        if (cam == null) yield break;
        if (cam.TryGetComponent(out CameraFallow follow)) follow.enabled = false;
        Vector3 from = cam.transform.position;
        var to = new Vector3(target.x, target.y, from.z);
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            cam.transform.position = Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / seconds));
            yield return null;
        }
        cam.transform.position = to;
    }

    static void FollowPlayer()
    {
        Camera cam = Camera.main;
        if (cam != null && cam.TryGetComponent(out CameraFallow follow)) follow.enabled = true;
    }
}

// one of sonny's pylons: only hurt while it's overloaded
public class SonnyPylon : MonoBehaviour, IDamageable
{
    private SonnyFight fight;
    private int index;
    private float left, full;
    private PylonCue cue;

    public SonnyBox.PylonState State { get; private set; }
    public float Left => State == SonnyBox.PylonState.Broken ? 0f : left;

    public void Set(SonnyFight owner, int at, float health)
    {
        fight = owner;
        index = at;
        left = full = health;
        var hit = gameObject.AddComponent<BoxCollider2D>();
        hit.isTrigger = true;
        hit.size = new Vector2(1.1f, 3.6f);
        hit.offset = new Vector2(0f, 1.8f - DepthSort.FeetToCenter);
        cue = PylonCue.Add(owner.sonny, at);
    }

    public void Set(SonnyBox.PylonState state)
    {
        State = state;
        if (state == SonnyBox.PylonState.Broken) left = 0f;
        else if (left <= 0f) left = full;
        fight.sonny.SetPylon(index, state);
        cue.Show(state, full > 0f ? left / full : 0f);
    }

    public void Restore()
    {
        left = full;
        Set(SonnyBox.PylonState.Live);
    }

    public void TakeDamage(DamageInfo info)
    {
        if (State == SonnyBox.PylonState.Broken) return;
        if (State == SonnyBox.PylonState.Live)
        {
            fight.Deflect(info, cue);
            return;
        }
        left -= info.amount;
        Vector2 at = info.point ?? (Vector2)transform.position;
        HitEffects.Sparks(at, -info.direction, 12, 4.5f, 120f, Color.white, new Color(1f, 0.85f, 0.45f));
        Sfx.At("Robot Hit", at, 1f, 0.8f);
        cue.Hit(true);
        cue.Show(State, Mathf.Max(0f, left) / full);
        CameraShake.ShakeAtLeast(0.12f);
        if (left > 0f)
        {
            HitStop.Freeze(0.035f);
            return;
        }
        Set(SonnyBox.PylonState.Broken);
        fight.PylonBroke(index);
    }
}

// sonny's core: only hurt once the shield's down
public class SonnyCore : MonoBehaviour, IDamageable
{
    public SonnyFight fight;

    public void TakeDamage(DamageInfo info)
    {
        if (fight == null) return;
        if (fight.CoreOpen) fight.HurtCore(info);
        else if (fight.Current != SonnyFight.Step.Dead) fight.Deflect(info);
    }
}

// sonny's bar across the top
public class SonnyBar : MonoBehaviour
{
    const int SortingOrder = 84;
    static readonly Color Red = new Color(1f, 0.25f, 0.18f);
    static readonly Color Back = new Color(0.08f, 0.02f, 0.02f, 0.85f);

    private CanvasGroup group;
    private RectTransform fill, lag;
    private Image fillImage;
    private TextMeshProUGUI state;
    private float shown, target, value = 1f, lagValue = 1f;
    private bool open, hot;

    public static SonnyBar Create()
    {
        var bar = new GameObject("Sonny Bar", typeof(RectTransform)).AddComponent<SonnyBar>();
        bar.Build();
        return bar;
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
        group = gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;

        RectTransform root = GameUI.NewRect("Bar", transform);
        root.anchorMin = root.anchorMax = new Vector2(0.5f, 1f);
        root.pivot = new Vector2(0.5f, 1f);
        root.sizeDelta = new Vector2(620f, 64f);
        root.anchoredPosition = new Vector2(0f, -28f);

        TextMeshProUGUI title = GameUI.Label("Name", root, "SONNY", 30f, Red, TextAlignmentOptions.Left, GameUI.Heading);
        GameUI.Anchor(title.rectTransform, 0f, 0.5f, 0.5f, 1f);
        title.characterSpacing = 12f;
        state = GameUI.Label("State", root, "SHIELDED", 22f, GameUI.Dim, TextAlignmentOptions.Right);
        GameUI.Anchor(state.rectTransform, 0.5f, 0.5f, 1f, 1f);
        state.characterSpacing = 4f;

        RectTransform frame = GameUI.NewRect("Frame", root);
        GameUI.Anchor(frame, 0f, 0f, 1f, 0.42f);
        frame.gameObject.AddComponent<Image>().color = Back;
        lag = GameUI.NewRect("Lag", frame);
        GameUI.Anchor(lag, 0f, 0f, 1f, 1f, 3f, 3f, 3f, 3f);
        lag.gameObject.AddComponent<Image>().color = new Color(1f, 0.85f, 0.7f, 0.6f);
        fill = GameUI.NewRect("Fill", frame);
        GameUI.Anchor(fill, 0f, 0f, 1f, 1f, 3f, 3f, 3f, 3f);
        fillImage = fill.gameObject.AddComponent<Image>();
        fillImage.color = Red;
    }

    public void Show(bool on)
    {
        open = on;
        target = on ? 1f : 0f;
        if (on) gameObject.SetActive(true);
    }

    public void Set(float health, string stateText, bool alarming)
    {
        value = Mathf.Clamp01(health);
        hot = alarming;
        state.text = stateText;
        state.color = alarming ? Red : GameUI.Dim;
    }

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        shown = Mathf.MoveTowards(shown, target, dt * 2f);
        group.alpha = shown * (TutorialHud.ScreenCovered || TutorialHud.Letterboxed ? 0f : 1f);
        lagValue = Mathf.MoveTowards(lagValue, value, dt * (lagValue > value ? 0.25f : 2f));
        if (lagValue < value) lagValue = value;
        fill.anchorMax = new Vector2(value, 1f);
        lag.anchorMax = new Vector2(lagValue, 1f);
        fillImage.color = hot ? Color.Lerp(Red, Color.white, 0.25f + 0.25f * Mathf.Sin(Time.unscaledTime * 8f)) : Red;
        if (!open && shown <= 0f) gameObject.SetActive(false);
    }
}
