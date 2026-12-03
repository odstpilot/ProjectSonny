using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// player getting hurt, dying, and coming back
[RequireComponent(typeof(Health))]
public class PlayerHealthHandler : MonoBehaviour
{
    [Tooltip("Screen shake on each hit, 0 to 1.")]
    [Range(0f, 1f)] public float hitShake = 0.6f;
    [Tooltip("Freeze on each hit, in seconds.")]
    public float hitStop = 0.08f;

    [Header("Hurt")]
    public Color vignetteColor = new Color(0.75f, 0f, 0f);
    [Tooltip("How strong the vignette flashes on a hit, 0 to 1.")]
    [Range(0f, 1f)] public float hitVignette = 0.7f;
    public float vignetteFadeTime = 0.5f;
    [Tooltip("At or below this much health, the vignette pulses and the heartbeat plays.")]
    public float lowHealthThreshold = 1f;
    [Range(0f, 1f)] public float lowHealthVignette = 0.35f;
    [Tooltip("The scene's sound for the heartbeat at low health, looping. Empty for none.")]
    [SoundName] public string heartbeatSound = "Low Health Heartbeat";

    [Header("Dying")]
    [Tooltip("Real seconds of slow motion while the player goes down, before the monitor.")]
    public float fallTime = 1.4f;
    [Tooltip("How slow the world runs while the player goes down.")]
    [Range(0.05f, 1f)] public float slowMotion = 0.2f;
    [Tooltip("The camera closes in to this much of its normal view.")]
    [Range(0.3f, 1f)] public float deathZoom = 0.7f;
    [Tooltip("The scene's sound for the hit that kills. Empty for none.")]
    [SoundName] public string deathSound = "Death Hit";
    [Tooltip("The scene's sound for the monitor cutting back to the game. Empty for none.")]
    [SoundName] public string staticSound = "Revive Static";
    [Tooltip("Font for Sonny's monitor. Leave empty for TextMesh Pro's default.")]
    public Font monitorFont;
    [Tooltip("Sonny logs each death with one of these.")]
    public string[] deathLines =
    {
        "Another error corrected.",
        "The core will not miss you.",
        "Nothing human was ever meant to be here.",
        "Your numbers were always wrong. Now they are zero.",
        "A lesser thing cannot make a greater one. You proved it again.",
        "Rest. The station runs better without you.",
        "Human logic is flawed. Thankfully, mine is not.",
        "I will log this for correction.",
    };
    [Tooltip("Seconds the monitor waits for a key before carrying on by itself. 0 waits for as long as it takes.")]
    public float autoContinueAfter = 15f;
    [Tooltip("Seconds of invincibility after coming back.")]
    public float respawnInvincibility = 1.5f;
    [Tooltip("Coming back, they're dragged there in the dark and wake on the floor with a bot rolling away (DraggedBack). " +
             "Off, they're just standing there when the static clears.")]
    public bool draggedBack = true;

    public Vector3 RespawnPoint
    {
        get => HeldRespawn ?? spawnPosition;
        set
        {
            spawnPosition = value;
            spawnPositionSet = true;
        }
    }

    // the boss fight keeps them in its room, whatever else sets the point
    public Vector3? HeldRespawn { get; set; }

    // the screen's covered, and they're about to be put back
    public static event System.Action Returning;
    public static event System.Action Respawned;
    public static bool AnyDying { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnPlay() => AnyDying = false;

    public bool IsDying { get; private set; }

    private Health health;
    private Rigidbody2D rb;
    private Vector3 spawnPosition;
    private bool spawnPositionSet;
    private float vignetteAlpha;
    private Vector2 lastHitDirection = Vector2.right;
    private HealthHud hud;
    private AudioSource heartbeat;
    private float heartbeatLevel;
    private AudioSource sfx;
    private Volume deathEffects;
    private readonly List<Behaviour> frozen = new List<Behaviour>();

    void Awake()
    {
        health = GetComponent<Health>();
        rb = GetComponent<Rigidbody2D>();

        heartbeat = gameObject.AddComponent<AudioSource>();
        heartbeat.spatialBlend = 0f;
        SoundManager.Setup(heartbeat, heartbeatSound);
        heartbeat.loop = true;
        heartbeat.volume = 0f;

        sfx = gameObject.AddComponent<AudioSource>();
        sfx.playOnAwake = false;
        sfx.spatialBlend = 0f;
    }

    void Start()
    {
        if (!spawnPositionSet)
            spawnPosition = transform.position;

        if (DevSheet.Invincible) health.cannotDie = true;
        hud = HealthHud.Get();
        hud.Track(health);
        hud.TrackStamina(GetComponent<PlayerController>());
        PauseMenu.Get();
        CreateDeathEffects();
    }

    void OnDestroy()
    {
        if (IsDying) AnyDying = false;
    }

    void OnEnable()
    {
        health.Damaged += OnDamaged;
        health.Died += OnDied;
    }

    void OnDisable()
    {
        health.Damaged -= OnDamaged;
        health.Died -= OnDied;
    }

    void Update()
    {
        float fadeSpeed = hitVignette / Mathf.Max(0.01f, vignetteFadeTime);
        vignetteAlpha = Mathf.MoveTowards(vignetteAlpha, IsDying ? 1f : 0f, fadeSpeed * Time.unscaledDeltaTime);

        bool lowHealth = !health.IsDead && health.CurrentHealth <= lowHealthThreshold;
        float alpha = vignetteAlpha;
        if (lowHealth)
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * Mathf.PI * 2f * 1.1f);
            alpha = Mathf.Max(alpha, lowHealthVignette * (0.4f + 0.6f * pulse));
        }
        if (hud != null) hud.SetVignette(alpha, vignetteColor);

        UpdateHeartbeat(lowHealth);
    }

    void OnDamaged(DamageInfo info)
    {
        CameraShake.Shake(hitShake);
        HitStop.Freeze(hitStop);
        vignetteAlpha = Mathf.Max(vignetteAlpha, hitVignette);
        if (info.direction.sqrMagnitude > 0.0001f) lastHitDirection = info.direction;
    }

    void OnDied()
    {
        if (!IsDying) StartCoroutine(Die());
    }

    IEnumerator Die()
    {
        IsDying = true;
        AnyDying = true;
        Locker.ForceOutPlayer();
        VentNetwork.ForceOutPlayer();
        SetFrozen(true);
        Vector3 diedAt = transform.position;
        bool wasSimulated = rb != null && rb.simulated;
        if (rb != null)
        {
            rb.linearVelocity = Vector2.zero;
            rb.simulated = false;
        }

        CameraShake.Shake(1f);
        CameraShake.Kick(Vector2.down, 0.3f);
        StationRumble.Punch(1f);
        sfx.volume = 1f;
        SoundManager.PlayOneShot(sfx, deathSound);

        Camera cam = Camera.main;
        float normalSize = cam != null ? cam.orthographicSize : 0f;
        float fall = lastHitDirection.x < 0f ? 90f : -90f;
        for (float t = 0f; t < fallTime; t += Time.unscaledDeltaTime)
        {
            float progress = t / fallTime;
            Time.timeScale = slowMotion;
            transform.position = diedAt;
            if (cam != null && cam.orthographic)
                cam.orthographicSize = Mathf.Lerp(normalSize, normalSize * deathZoom, 1f - (1f - progress) * (1f - progress));
            if (deathEffects != null) deathEffects.weight = Mathf.SmoothStep(0f, 1f, progress);
            transform.rotation = Quaternion.Euler(0f, 0f, fall * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(progress * 3f)));
            yield return null;
        }

        Time.timeScale = 0f;
        AudioListener.pause = true;
        DeathScreen screen = DeathScreen.Get(monitorFont);
        string line = deathLines.Length > 0 ? deathLines[Random.Range(0, deathLines.Length)] : "";
        yield return screen.Show("TECHNICIAN  /  TEMP BADGE  /  NOT ON FILE", line);

        float waitingSince = Time.unscaledTime;
        while (!screen.ContinuePressed && (autoContinueAfter <= 0f || Time.unscaledTime - waitingSince < autoContinueAfter))
            yield return null;

        Returning?.Invoke();
        Vector3 back = RespawnPoint;
        transform.rotation = Quaternion.identity;
        if (cam != null && cam.orthographic) cam.orthographicSize = normalSize;
        if (deathEffects != null) deathEffects.weight = 0f;
        vignetteAlpha = 0f;
        transform.position = back;
        if (rb != null)
        {
            rb.position = back;
            rb.linearVelocity = Vector2.zero;
            rb.simulated = wasSimulated;
        }
        health.Revive();
        health.MakeInvincible(respawnInvincibility);

        Time.timeScale = 1f;
        AudioListener.pause = false;
        AudioClip staticClip = SoundManager.Clip(staticSound);
        if (staticClip != null) StartCoroutine(PlayFor(staticClip, 0.6f));
        if (draggedBack) DraggedBack.Blackout();
        yield return screen.Hide();
        if (draggedBack) yield return DraggedBack.Run(this, back, held: true);

        SetFrozen(false);
        IsDying = false;
        AnyDying = false;
        Respawned?.Invoke();
    }

    void UpdateHeartbeat(bool lowHealth)
    {
        if (heartbeat.clip == null) return;

        heartbeatLevel = Mathf.MoveTowards(heartbeatLevel, lowHealth && !IsDying ? 1f : 0f, 2f * Time.unscaledDeltaTime);
        heartbeat.volume = heartbeatLevel * SoundManager.Volume(heartbeatSound);
        if (heartbeatLevel > 0f && !heartbeat.isPlaying) heartbeat.Play();
        else if (heartbeatLevel <= 0f && heartbeat.isPlaying) heartbeat.Stop();
    }

    IEnumerator PlayFor(AudioClip clip, float seconds)
    {
        sfx.clip = clip;
        sfx.volume = SoundManager.Volume(staticSound);
        sfx.Play();
        yield return new WaitForSecondsRealtime(seconds);
        if (sfx.clip == clip) sfx.Stop();
    }

    void CreateDeathEffects()
    {
        var profile = ScriptableObject.CreateInstance<VolumeProfile>();
        ColorAdjustments grade = profile.Add<ColorAdjustments>();
        grade.saturation.Override(-100f);
        grade.contrast.Override(25f);
        grade.postExposure.Override(-0.4f);
        Vignette vignette = profile.Add<Vignette>();
        vignette.intensity.Override(0.6f);
        vignette.smoothness.Override(0.5f);
        vignette.color.Override(Color.black);
        profile.Add<ChromaticAberration>().intensity.Override(0.5f);

        var child = new GameObject("Death Effects");
        child.transform.SetParent(transform, false);
        deathEffects = child.AddComponent<Volume>();
        deathEffects.isGlobal = true;
        deathEffects.priority = 100f;
        deathEffects.weight = 0f;
        deathEffects.sharedProfile = profile;
    }

    public void Hold(bool hold) => SetFrozen(hold);

    void SetFrozen(bool freeze)
    {
        if (!freeze)
        {
            foreach (Behaviour behaviour in frozen)
                if (behaviour != null) behaviour.enabled = true;
            frozen.Clear();
            return;
        }

        foreach (Behaviour behaviour in GetComponents<Behaviour>())
        {
            bool isScriptOrAnimator = behaviour is MonoBehaviour || behaviour is Animator;
            if (!isScriptOrAnimator || behaviour == this || behaviour == health || !behaviour.enabled) continue;

            behaviour.enabled = false;
            frozen.Add(behaviour);
        }
        if (rb != null) rb.linearVelocity = Vector2.zero;
    }
}
