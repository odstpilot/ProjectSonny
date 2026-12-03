using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

// reactor surge: hide behind lead walls
public class ReactorSurge : MonoBehaviour
{
    public ReactorCore core;
    [Tooltip("The room, by its marker in the layout. It only surges while the player's in it.")]
    public char room = 'r';
    [Tooltip("Seconds between surges, from and to, and before the first one after walking in.")]
    public Vector2 every = new Vector2(24f, 30f);
    public float firstAfter = 16f;
    [Tooltip("From the first klaxon to the surge: long enough to get behind a lead wall.")]
    public float warningSeconds = 6f;
    [Tooltip("How long before the surge the bots stop and bow.")]
    public float bowSeconds = 3.2f;
    [Tooltip("How fast the wave rolls out, and how far it goes, in world units.")]
    public float waveSpeed = 24f;
    public float reach = 45f;
    public float damage = 2f;
    public float knockback = 1.4f;
    [SoundName] public string klaxonSound = "Surge Klaxon";
    [Tooltip("Seconds between klaxons, over and over through the warning.")]
    public float klaxonEvery = 3f;
    [SoundName] public string surgeSound = "Core Surge";
    [Tooltip("What the bots chant, bowed to it, in capitals.")]
    public string[] chants = { "THE CORE KEEPS US", "GLORY TO THE CORE", "THE CORE PROVIDES", "WE ARE ITS HANDS", "IT MADE US" };
    public string technicianFirstHit = "Ahh... damn, I gotta get behind those lead walls";

    public static float Warning { get; private set; }
    public static float Flash { get; private set; }
    public static bool Surging => current != null && current.surging;

    static ReactorSurge current;

    private Transform player;
    private Health playerHealth;
    private float nextSurge = -1f, quietUntil;
    private Coroutine warned;
    private bool surging, warnedOnce, hitOnce;
    private int warnings;
    private SpriteRenderer wave;
    private readonly Dictionary<PlaceholderRobot, CrewSpeech> voices = new Dictionary<PlaceholderRobot, CrewSpeech>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        Warning = 0f;
        Flash = 0f;
        current = null;
    }

    // calls off a warning that's going, and keeps the next one at least this far off
    public static void HoldOff(float seconds)
    {
        if (current == null) return;
        current.quietUntil = Time.time + seconds;
        if (Warning <= 0f || current.warned == null) return;
        current.StopCoroutine(current.warned);
        current.warned = null;
        current.surging = false;
        Warning = 0f;
        HazardBanner.Hide(HazardBanner.Slot.Surge);
        if (SuitHelper.Exists) SuitHelper.Get().Hush();
    }

    void Start()
    {
        current = this;
        GameObject found = GameObject.FindWithTag("Player");
        if (found == null) return;
        player = found.transform;
        playerHealth = found.GetComponent<Health>();

        wave = new GameObject("Surge Wave").AddComponent<SpriteRenderer>();
        wave.transform.SetParent(transform, false);
        wave.sprite = CombatSprites.MakeSprite(CombatSprites.RingTexture);
        wave.sortingLayerName = "Top";
        wave.sortingOrder = 2;
        if (CombatSprites.EffectMaterial != null) wave.sharedMaterial = CombatSprites.EffectMaterial;
        wave.enabled = false;
    }

    void OnDisable()
    {
        Warning = 0f;
        Flash = 0f;
        surging = false;
        HazardBanner.Hide(HazardBanner.Slot.Surge);
    }

    void Update()
    {
        Flash = Mathf.MoveTowards(Flash, 0f, Time.deltaTime * 1.5f);
        if (player == null || core == null || surging) return;
        if (!InRoom(player.position) || (playerHealth != null && playerHealth.IsDead))
        {
            nextSurge = -1f;
            return;
        }
        if (nextSurge < 0f) nextSurge = Time.time + firstAfter;
        if (Time.time >= nextSurge && Time.time >= quietUntil) warned = StartCoroutine(Surge());
    }

    bool InRoom(Vector2 at)
    {
        StationMap map = StationMap.Current;
        return map != null && map.Locate(at, out _, out StationMap.Room here) && here.marker == room;
    }

    IEnumerator Surge()
    {
        surging = true;
        Vector2 origin = core.transform.position;
        float waveSeconds = reach / waveSpeed;
        string[] lines = PipManager.Lines.surgeWarning;
        if (SuitHelper.Exists && lines.Length > 0)
            SuitHelper.Get().Interrupt(lines[warnings < lines.Length ? warnings : Random.Range(0, lines.Length)], warningSeconds - 1.5f);
        warnings++;

        bool bowed = false;
        float nextKlaxon = 0f;
        for (float t = 0f; t < warningSeconds; t += Time.deltaTime)
        {
            Warning = Mathf.Max(0.001f, t / warningSeconds);
            if (t >= nextKlaxon)
            {
                Sfx.Play(klaxonSound);
                nextKlaxon += Mathf.Max(0.5f, klaxonEvery);
            }
            if (!bowed && t >= warningSeconds - bowSeconds)
            {
                bowed = true;
                Worship(origin, warningSeconds - t, waveSeconds);
            }
            bool here = player != null && InRoom(player.position) && (playerHealth == null || !playerHealth.IsDead);
            if (here) ShowWarning(origin, 1f - t / warningSeconds);
            else HazardBanner.Hide(HazardBanner.Slot.Surge);
            yield return null;
        }

        HazardBanner.Hide(HazardBanner.Slot.Surge);
        Warning = 0f;
        Flash = 1f;
        Sfx.Play(surgeSound);
        CameraShake.Shake(0.7f);
        LightFlash.Spawn(origin + new Vector2(0f, 8f), new Color(1f, 0.85f, 0.4f), 18f, 3f, 0.5f);
        bool hit = false;
        wave.enabled = true;
        wave.transform.position = new Vector3(origin.x, origin.y, 0f);
        for (float t = 0f; t < waveSeconds; t += Time.deltaTime)
        {
            float radius = waveSpeed * t;
            wave.transform.localScale = new Vector3(radius * 2f, radius * 2f * 0.62f, 1f);
            wave.color = new Color(1f, 0.8f, 0.35f, 0.8f * (1f - t / waveSeconds));
            if (!hit && player != null)
            {
                Vector2 feet = (Vector2)player.position - new Vector2(0f, DepthSort.FeetToCenter);
                Vector2 off = feet - origin;
                if (Teleporter.IsTravelling || !InRoom(player.position)) hit = true;
                else if (new Vector2(off.x, off.y / 0.62f).magnitude <= radius)
                {
                    hit = true;
                    if (!Shielded(origin, feet)) Burn(off);
                }
            }
            yield return null;
        }
        wave.enabled = false;

        if (!warnedOnce)
        {
            warnedOnce = true;
            SuitHelper.Worsen(SuitHelper.Condition.Failing);
        }
        nextSurge = Time.time + Random.Range(every.x, every.y);
        surging = false;
    }

    void Worship(Vector2 origin, float left, float waveSeconds)
    {
        int chanted = 0;
        foreach (PlaceholderRobot bot in PlaceholderRobot.All)
        {
            if (bot == null || !InRoom(bot.transform.position)) continue;
            bot.Bow(origin, left + waveSeconds + 0.8f);
            if (chants.Length == 0 || (chanted >= 3 && Random.value < 0.6f)) continue;
            if (!voices.TryGetValue(bot, out CrewSpeech voice) || voice == null) voices[bot] = voice = CrewSpeech.Create(bot.transform);
            voice.Show(chants[Random.Range(0, chants.Length)], left + 0.4f);
            chanted++;
        }
    }

    void ShowWarning(Vector2 origin, float left)
    {
        bool safe = Shielded(origin, (Vector2)player.position - new Vector2(0f, DepthSort.FeetToCenter));
        HazardBanner.Show(HazardBanner.Slot.Surge, safe ? "Stay there" : "Core surge", safe ? "YOU'RE COVERED" : "GET BEHIND A LEAD WALL",
            safe ? GameUI.Green : GameUI.Amber, left);
    }

    // lead walls and the station's own walls stop it
    static bool Shielded(Vector2 from, Vector2 to)
    {
        foreach (RaycastHit2D hit in Physics2D.LinecastAll(from, to))
        {
            if (hit.collider.isTrigger) continue;
            if (hit.collider is CompositeCollider2D || hit.collider is TilemapCollider2D) return true;
            if (hit.collider.GetComponentInParent<RadiationShield>() != null) return true;
        }
        return false;
    }

    void Burn(Vector2 away)
    {
        if (playerHealth == null || playerHealth.IsDead) return;
        Vector2 direction = away.sqrMagnitude > 0.001f ? away.normalized : Vector2.down;
        playerHealth.TakeDamage(new DamageInfo(damage, direction, knockback, gameObject, (Vector2)player.position));
        if (!hitOnce && !string.IsNullOrEmpty(technicianFirstHit))
        {
            hitOnce = true;
            TechnicianVoice.Say(technicianFirstHit);
        }
    }
}
