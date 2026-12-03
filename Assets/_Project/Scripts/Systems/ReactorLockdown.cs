using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

// reactor lockdown fight
public class ReactorLockdown : MonoBehaviour
{
    public PlayerController player;
    public Stairway stairs;
    [Tooltip("Where the player sets it off, in the world.")]
    public Rect wakeArea;
    [Tooltip("Getting this near the stairs sets it off too, whichever way they came.")]
    public float stairsRange = 5f;
    [Tooltip("The blast gates that shut the player in.")]
    public ReactorGate[] blastGates = new ReactorGate[0];
    [Tooltip("The gates in the containment fence the bots come out of, and how far out in front of them they roll.")]
    public ReactorGate[] spawnGates = new ReactorGate[0];
    public Vector2 rollOut = new Vector2(0f, 1.5f);
    [Tooltip("The bots to beat, in the order they come out.")]
    public PlaceholderRobot[] bots = new PlaceholderRobot[0];
    [Tooltip("Seconds before the first bot, and between one coming out and the next.")]
    public float firstDelay = 2.8f;
    public float botGap = 1.4f;

    [Header("What it says")]
    public string surviveObjective = "Survive the lockdown";
    public string surviveStep = "Destroy the robots to open the stairs";
    public string lockdownCall = "Lockdown";
    public string liftedCall = "Lockdown lifted";
    public string liftedDetail = "The stairs are open";
    [TextArea] public string[] technicianOnLockdown = { "Damn, it sealed me in... okay, here they come" };
    [TextArea] public string[] technicianPipGone = { "Pip?... Pip, come on... damn it" };
    [TextArea] public string[] technicianCleared = { "Okay, stairs are open, go" };
    public string stairsLockedLine = "Damn, the stairs are sealed... gotta deal with these things first";
    [SoundName] public string alarmSound = "Alarm";
    [SoundName] public string liftedSound = "EMP Ready";
    [Header("Testing")]
    [Tooltip("Where the player stands for the Checkpoint Tester: a step short of setting it off, and by the stairs once it's beaten.")]
    public Vector2 standAt;
    public Vector2 clearedStandAt;

    // 0 to 1 while the room's locked down
    public static float Alert { get; private set; }

    private bool running, done;
    private string objectiveBefore;
    private Coroutine lockdown;
    private StairHatch hatch;
    private Health playerHealth;
    private readonly List<Light2D> beacons = new List<Light2D>();
    private readonly HashSet<PlaceholderRobot> released = new HashSet<PlaceholderRobot>();
    private readonly Dictionary<PlaceholderRobot, Vector3> startAt = new Dictionary<PlaceholderRobot, Vector3>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => Alert = 0f;

    void Start()
    {
        if (player == null) player = FindAnyObjectByType<PlayerController>();
        if (player != null && player.TryGetComponent(out playerHealth)) playerHealth.Died += OnPlayerDied;
        foreach (PlaceholderRobot bot in bots)
            if (bot != null)
            {
                startAt[bot] = bot.transform.position;
                bot.gameObject.SetActive(false);
            }
        if (stairs != null)
        {
            hatch = StairHatch.Over(stairs);
            stairs.locked = false;
            AddBeacon((Vector2)stairs.transform.position + new Vector2(0f, 2f), 9f);
        }
        AddBeacon(wakeArea.center, Mathf.Max(wakeArea.width, wakeArea.height) * 0.7f);
        foreach (ReactorGate gate in blastGates)
            if (gate != null) AddBeacon((Vector2)gate.transform.position + new Vector2(0f, 3f), 9f);

        if (SaveGame.ResumePending && SaveGame.Resuming.finishedObjective == surviveObjective) SkipToCleared();
    }

    void AddBeacon(Vector2 at, float radius)
    {
        var beacon = new GameObject("Alarm Beacon").AddComponent<Light2D>();
        beacon.transform.SetParent(transform, false);
        beacon.transform.position = at;
        beacon.lightType = Light2D.LightType.Point;
        beacon.color = new Color(1f, 0.15f, 0.08f);
        beacon.pointLightOuterRadius = radius;
        beacon.pointLightInnerAngle = 40f;
        beacon.pointLightOuterAngle = 90f;
        beacon.falloffIntensity = 0.45f;
        beacon.shadowsEnabled = false;
        beacon.intensity = 0f;
        beacons.Add(beacon);
    }

    void OnDestroy()
    {
        if (playerHealth != null) playerHealth.Died -= OnPlayerDied;
        Alert = 0f;
        if (running) ObjectiveHighlight.Hide();
        HazardBanner.Hide(HazardBanner.Slot.Lockdown);
    }

    void Update()
    {
        Alert = Mathf.MoveTowards(Alert, running ? 1f : 0f, Time.deltaTime * (running ? 4f : 1.2f));
        for (int i = 0; i < beacons.Count; i++)
        {
            beacons[i].intensity = Alert * 1.6f;
            beacons[i].transform.rotation = Quaternion.Euler(0f, 0f, Time.time * 240f + i * 120f);
        }
        if (running)
        {
            int left = Left();
            HazardBanner.Show(HazardBanner.Slot.Lockdown, lockdownCall, left == 1 ? "1 ROBOT LEFT" : $"{left} ROBOTS LEFT", GameUI.Red,
                left / (float)Mathf.Max(1, bots.Length));
        }
        if (done || running || player == null || (playerHealth != null && playerHealth.IsDead) || Teleporter.IsTravelling) return;
        Vector2 at = player.transform.position;
        if (wakeArea.Contains(at) || (stairs != null && Vector2.Distance(at, stairs.transform.position) <= stairsRange))
            lockdown = StartCoroutine(Lockdown());
    }

    // one that's never been out hasn't got its health yet
    bool Standing(PlaceholderRobot bot) => bot != null && !(released.Contains(bot) && bot.GetComponent<Health>().IsDead);

    int Left()
    {
        int left = 0;
        foreach (PlaceholderRobot bot in bots) if (Standing(bot)) left++;
        return left;
    }

    IEnumerator Lockdown()
    {
        running = true;
        ReactorSurge.HoldOff(10f);
        Music.Play(Music.Track.Fight, 1.5f);
        Sfx.Play(alarmSound);
        CameraShake.Shake(0.5f);
        foreach (ReactorGate gate in blastGates) if (gate != null) gate.Close();
        if (stairs != null)
        {
            stairs.lockedLine = stairsLockedLine;
            stairs.locked = true;
            hatch.Close();
        }
        HazardBanner.Call(lockdownCall, surviveStep, GameUI.Red, 3f);
        TutorialHud hud = TutorialHud.Get();
        objectiveBefore = hud.Objective;
        SetObjective(surviveObjective, false);
        ObjectiveHighlight.Show(new Teleporter[0]);
        TechnicianVoice.Hush();
        if (SuitHelper.Exists && PipManager.Lines.lockdownStarts.Length > 0)
        {
            SuitHelper.Get().Hush();
            SuitHelper.Get().Tell(PipManager.Lines.lockdownStarts);
        }
        yield return new WaitForSeconds(0.4f);
        hud.SetStep(surviveStep);
        yield return new WaitForSeconds(Mathf.Max(0f, firstDelay - 0.4f));
        StartCoroutine(TechnicianVoice.Think(technicianOnLockdown));

        int next = 0;
        foreach (PlaceholderRobot bot in bots)
        {
            if (bot == null || released.Contains(bot)) continue;
            yield return RollOut(bot, spawnGates.Length > 0 ? spawnGates[next++ % spawnGates.Length] : null);
            yield return new WaitForSeconds(botGap);
        }
        foreach (ReactorGate gate in spawnGates) if (gate != null) gate.Close();
        while (Left() > 0) yield return null;

        yield return new WaitForSeconds(0.5f);
        done = true;
        Music.Stop(3f);
        Unlock(true);
        ReactorSurge.HoldOff(25f);
        Sfx.Play(liftedSound);
        HazardBanner.Call(liftedCall, liftedDetail, GameUI.Green, 3.2f);
        yield return new WaitForSeconds(1.2f);
        while (ReactorSurge.Surging) yield return null;
        yield return SuitHelper.Get().Die(PipManager.Lines.lastWords);
        yield return new WaitForSeconds(0.8f);
        yield return TechnicianVoice.Think(technicianPipGone);
        yield return TechnicianVoice.Think(technicianCleared);
    }

    // opens everything up again, and puts the objective back
    void Unlock(bool save)
    {
        bool was = running;
        running = false;
        foreach (ReactorGate gate in blastGates) if (gate != null) gate.Open();
        if (stairs != null) stairs.locked = false;
        if (hatch != null) hatch.Open();
        HazardBanner.Hide(HazardBanner.Slot.Lockdown);
        if (!was) return;
        ObjectiveHighlight.Hide();
        if (TutorialHud.Get().Objective == surviveObjective) SetObjective(objectiveBefore, save);
    }

    static void SetObjective(string text, bool save)
    {
        bool saving = SaveGame.Enabled;
        SaveGame.Enabled = saving && save;
        TutorialHud.Get().SetObjective(text);
        SaveGame.Enabled = saving;
    }

    IEnumerator RollOut(PlaceholderRobot bot, ReactorGate gate)
    {
        Vector3 from = gate != null ? gate.transform.position : startAt[bot];
        Vector3 to = from + (Vector3)rollOut;
        if (gate != null)
        {
            gate.Open();
            while (!gate.IsOpen) yield return null;
        }
        released.Add(bot);
        bot.transform.position = new Vector3(from.x, from.y, startAt[bot].z);
        Collider2D[] solids = bot.GetComponentsInChildren<Collider2D>();
        foreach (Collider2D c in solids) c.enabled = false;
        bot.gameObject.SetActive(true);
        HitEffects.Sparks(from, Vector2.up, 8, 3f, 120f, Color.white, new Color(1f, 0.7f, 0.2f));
        for (float t = 0f; t < 0.5f; t += Time.deltaTime)
        {
            if (bot == null) yield break;
            Vector3 at = Vector3.Lerp(from, to, t / 0.5f);
            bot.transform.position = new Vector3(at.x, at.y, startAt[bot].z);
            if (bot.TryGetComponent(out Rigidbody2D body)) body.position = at;
            yield return null;
        }
        if (bot == null) yield break;
        foreach (Collider2D c in solids) if (c != null) c.enabled = true;
        if (player != null) bot.Alarm(player.transform.position);
    }

    public void SkipToCleared()
    {
        if (lockdown != null) StopCoroutine(lockdown);
        lockdown = null;
        done = true;
        foreach (PlaceholderRobot bot in bots)
            if (bot != null) Destroy(bot.gameObject);
        foreach (ReactorGate gate in spawnGates) if (gate != null) gate.Close();
        Unlock(false);
        HazardBanner.EndCall();
        SuitHelper.Wear = SuitHelper.Condition.Gone;
        if (SuitHelper.Exists) StartCoroutine(SuitHelper.Get().GoOffline(true));
    }

    void OnPlayerDied()
    {
        if (!running) return;
        if (lockdown != null) StopCoroutine(lockdown);
        lockdown = null;
        Music.Stop(1f);
        foreach (PlaceholderRobot bot in bots)
        {
            if (bot == null || !released.Contains(bot) || bot.GetComponent<Health>().IsDead) continue;
            released.Remove(bot);
            bot.gameObject.SetActive(false);
        }
        foreach (ReactorGate gate in spawnGates) if (gate != null) gate.Close();
        Unlock(false);
        HazardBanner.EndCall();
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.2f, 0.1f);
        Gizmos.DrawWireCube(wakeArea.center, wakeArea.size);
    }
}
