using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

// sonny's cube torn off its base: it roams, charges and sweeps, and drops when it hits a wall.
// bare, its core's open: it dashes in strings, stops to recover, and gets faster as it's hurt
public class SonnyCube : MonoBehaviour, IDamageable
{
    public enum Mode { Ripping, Chasing, Aiming, Charging, Lasering, Winded, Raging, Down, Returning, Home }

    // where the cube sits in its art, above the art's pivot
    const float ArtCenter = 7.23f;
    const float ArtHalfHeight = 2.73f;
    const float ChipHeight = 1.69f;
    const float DockedLift = ArtCenter - ChipHeight;
    const float LooseLift = 3.3f;
    const float LooseSize = 0.82f;
    const float DownLift = 0.75f;
    const float WindedLift = 1.5f;
    const float EyeBelow = 1.5f;
    const float Radius = 1f;
    const float Skin = 0.05f;
    const float MaxCharge = 16f;
    static readonly Vector2 RipTo = new Vector2(0f, -3.4f);
    const float Overshoot = 4f;
    static readonly Color Hot = new Color(1f, 0.2f, 0.1f);
    static readonly Color Warn = new Color(1f, 0.55f, 0.15f);

    [Tooltip("How fast it roams round the player, and how much faster each time it's rebooted.")]
    public float roamSpeed = 3.8f;
    public float roamSpeedUp = 0.6f;
    [Tooltip("The nearest and furthest from the player it likes to hang.")]
    public Vector2 rest = new Vector2(3.2f, 5.4f);
    public float aimSeconds = 1f;
    public float chargeSpeed = 18f;
    public float chargeDamage = 1f;
    public float chargeKnockback = 2.2f;
    public float downSeconds = 1.6f;
    public float returnSpeed = 7f;
    [Tooltip("Hangs where it is after tearing loose, until let go.")]
    public bool hold;

    [Header("Core open: above half, under half, under a quarter")]
    public float[] bareRoamSpeed = { 4.4f, 5.6f, 7f };
    public float[] bareRoamSeconds = { 1.5f, 1f, 0.7f };
    public int[] bareDashes = { 1, 2, 3 };
    [Tooltip("How long the lane shows before each dash.")]
    public float[] bareAim = { 0.85f, 0.7f, 0.58f };
    public float[] bareDashSpeed = { 18f, 20f, 22f };
    [Tooltip("Low and still after its dashes, and longer when it hits a wall: the openings.")]
    public float[] bareWinded = { 2.6f, 2f, 1.45f };
    public float[] bareCrashed = { 3.2f, 2.5f, 1.8f };
    public float[] bareLaserWindup = { 1.1f, 0.95f, 0.85f };
    public float[] bareLaserSweep = { 1.3f, 1.15f, 1f };

    public Mode Now { get; private set; } = Mode.Ripping;
    public bool IsDown => Now == Mode.Down || Now == Mode.Returning || Now == Mode.Home;
    public Vector2 Ground => ground;
    public Vector2 Body => ground + new Vector2(0f, lift);
    public Vector2 Eye => ground + new Vector2(0f, lift - EyeBelow * size);

    // knocked down: by a wall, or an emp
    public event System.Action<bool> KnockedDown;
    // a charge that hit nothing
    public event System.Action Missed;

    // its core's open
    public bool Bare { get; private set; }
    public int Fury { get; private set; }
    // times it's been put back on its base
    public int Reboots { get; set; }
    // floor the player can get to, to stop over
    public List<Vector2> Floor { get; set; }
    // calls lightning from its eye, false if it can't yet
    public System.Func<bool> Lightning { get; set; }

    private SonnyBox sonny;
    private Transform player;
    private Health playerHealth;
    private Rect room;
    private Vector2 ground, velocity, lean;
    private float lift = DockedLift, size = 1f, shake, heat, flashLeft, bobTime, seed;
    private Color flashColor;
    private Transform art;
    private SpriteRenderer body, flash, eyeGlow, shadow, lane, laneEdgeA, laneEdgeB, crashMark;
    private Light2D eyeLight;
    private BoxCollider2D hitBox;
    private GameObject marks;
    private SonnyLaser laser;
    private Sprite cubeSprite, glitchSprite;
    private bool glitching;
    private float nextGlitch;
    private int lastMove = -1, sameMoves;
    private readonly List<int> moves = new List<int>();
    private bool crashed;
    private float opening, trailSparks;

    public static SonnyCube Create(SonnyBox sonny, Transform player, Rect room)
    {
        var root = new GameObject("Sonny (loose)");
        root.transform.position = new Vector3(sonny.ChipCenter.x, sonny.ChipCenter.y + DepthSort.FeetToCenter, sonny.transform.position.z);
        var cube = root.AddComponent<SonnyCube>();
        cube.Build(sonny, player, room);
        return cube;
    }

    void Build(SonnyBox box, Transform target, Rect area)
    {
        sonny = box;
        player = target;
        playerHealth = target != null ? target.GetComponent<Health>() : null;
        room = area;
        ground = sonny.ChipCenter;
        seed = Random.value * 100f;
        cubeSprite = sonny.CubeSprite;
        glitchSprite = sonny.GlitchSprite;

        DepthSort.Group(gameObject);
        art = new GameObject("Art").transform;
        art.SetParent(transform, false);
        art.localPosition = new Vector3(0f, -DepthSort.FeetToCenter, 0f);
        body = Renderer("Cube", art, "Player", 2, cubeSprite, CombatSprites.EffectMaterial);
        body.spriteSortPoint = SpriteSortPoint.Pivot;
        flash = Renderer("Flash", body.transform, "Player", 3, cubeSprite, CombatSprites.FlashMaterial);
        flash.enabled = false;
        eyeGlow = Renderer("Eye", art, "Player", 4, CombatSprites.Glow, CombatSprites.EffectMaterial);
        eyeLight = new GameObject("Eye Light").AddComponent<Light2D>();
        eyeLight.transform.SetParent(eyeGlow.transform, false);
        eyeLight.lightType = Light2D.LightType.Point;
        eyeLight.color = Hot;
        eyeLight.pointLightOuterRadius = 4f;
        eyeLight.pointLightInnerRadius = 0.3f;

        hitBox = gameObject.AddComponent<BoxCollider2D>();
        hitBox.isTrigger = true;

        marks = new GameObject("Sonny (loose) Marks");
        shadow = Renderer("Shadow", marks.transform, "Floor", 25, CombatSprites.Glow, null);
        lane = Renderer("Lane", marks.transform, "FloorObject", 30, SonnyLaser.Line, CombatSprites.EffectMaterial);
        laneEdgeA = Renderer("Lane Edge", marks.transform, "FloorObject", 31, SonnyLaser.Line, CombatSprites.EffectMaterial);
        laneEdgeB = Renderer("Lane Edge", marks.transform, "FloorObject", 31, SonnyLaser.Line, CombatSprites.EffectMaterial);
        Sprite ring = PixelArt.ToSprite(CombatSprites.RingTexture, CombatSprites.RingTexture.width / 2f, new Vector2(0.5f, 0.5f), SpriteMeshType.FullRect);
        crashMark = Renderer("Crash Mark", marks.transform, "FloorObject", 32, ring, CombatSprites.EffectMaterial);
        HideLane();
        laser = SonnyLaser.Create(gameObject, () => ground, () => Eye);
        laser.transform.SetParent(marks.transform, false);

        EmpPulse.Swept += OnSwept;
        Place();
    }

    static SpriteRenderer Renderer(string childName, Transform parent, string sortingLayer, int order, Sprite sprite, Material material)
    {
        var made = new GameObject(childName).AddComponent<SpriteRenderer>();
        made.transform.SetParent(parent, false);
        made.sprite = sprite;
        made.sortingLayerName = sortingLayer;
        made.sortingOrder = order;
        if (material != null) made.sharedMaterial = material;
        return made;
    }

    void OnDestroy()
    {
        EmpPulse.Swept -= OnSwept;
        if (marks != null) Destroy(marks);
    }

    // ripped: already off its base and hanging in front of it
    public void Begin(bool ripped = false)
    {
        Halt();
        if (ripped)
        {
            ground = sonny.ChipCenter + RipTo;
            lift = LooseLift;
            size = LooseSize;
            heat = 0.3f;
            Place();
        }
        StartCoroutine(Brain(!ripped));
    }

    // core open, from its base
    public void BeginBare(int fury)
    {
        Halt();
        Bare = true;
        Fury = Mathf.Clamp(fury, 0, 2);
        laser.range = 9f;
        laser.halfAngle = 55f;
        laser.safeRadius = 2.4f;
        StartCoroutine(BareBrain(Rip()));
    }

    // stops where it is
    public void Halt()
    {
        StopAllCoroutines();
        laser.Cancel();
        HideLane();
        shake = opening = 0f;
        lean = velocity = Vector2.zero;
    }

    // gone at once, for a reset
    public void Vanish()
    {
        StopAllCoroutines();
        if (laser != null) laser.Cancel();
        Destroy(gameObject);
    }

    IEnumerator Brain(bool rip)
    {
        if (rip) yield return Rip();
        Now = Mode.Chasing;
        while (hold) yield return null;
        float speed = roamSpeed + roamSpeedUp * Mathf.Min(Reboots, 3);
        float aim = Mathf.Max(0.75f, aimSeconds - 0.1f * Reboots);
        yield return Roam(1.4f, speed);
        while (true)
        {
            while (PlayerGone()) yield return Roam(0.5f, speed);
            if (PickCharge())
            {
                yield return Charge(aim, chargeSpeed);
                if (crashed)
                {
                    KnockDown(true, chargeDir);
                    yield break;
                }
                Missed?.Invoke();
            }
            else yield return Sweep();
            yield return Roam(Random.Range(1.1f, 2f), speed);
        }
    }

    bool PlayerGone() => player == null || (playerHealth != null && playerHealth.IsDead);

    IEnumerator BareBrain(IEnumerator first)
    {
        yield return first;
        while (true)
        {
            yield return Roam(bareRoamSeconds[Fury], bareRoamSpeed[Fury]);
            while (PlayerGone()) yield return Roam(0.5f, bareRoamSpeed[0]);
            switch (NextMove())
            {
                case 0:
                    yield return Dashes();
                    break;
                case 1:
                    laser.windup = bareLaserWindup[Fury];
                    laser.sweep = bareLaserSweep[Fury];
                    yield return Sweep();
                    yield return Winded(bareWinded[Fury] * 0.65f);
                    break;
                default:
                    if (Lightning == null || !Lightning()) break;
                    Flash(Color.white);
                    yield return Roam(0.9f, bareRoamSpeed[Fury] * 0.6f);
                    break;
            }
        }
    }

    // two strings of dashes for each beam and each strike, never the beam or the strike twice running
    int NextMove()
    {
        if (moves.Count == 0) moves.AddRange(new[] { 0, 0, 1, 2 });
        int pick = Random.Range(0, moves.Count);
        if (moves[pick] != 0 && moves[pick] == lastMove) pick = Mathf.Max(0, moves.IndexOf(0));
        lastMove = moves[pick];
        moves.RemoveAt(pick);
        return lastMove;
    }

    IEnumerator Dashes()
    {
        int count = bareDashes[Fury];
        for (int i = 0; i < count; i++)
        {
            yield return Charge(bareAim[Fury], bareDashSpeed[Fury]);
            if (crashed)
            {
                Crash(chargeDir);
                yield return Winded(bareCrashed[Fury]);
                yield break;
            }
            if (PlayerGone()) yield break;
        }
        yield return Winded(bareWinded[Fury]);
    }

    // down low over open floor, with a ring under it: the time to hit it
    IEnumerator Winded(float seconds)
    {
        Now = Mode.Winded;
        velocity = lean = Vector2.zero;
        Vector2 from = ground, to = OpenSpot();
        float startLift = lift;
        Sfx.At("Robot Shorted", Body, 0.7f, 0.8f);
        for (float t = 0f; t < 0.4f; t += Time.deltaTime)
        {
            float k = t / 0.4f;
            ground = Vector2.Lerp(from, to, Mathf.SmoothStep(0f, 1f, k));
            lift = Mathf.Lerp(startLift, WindedLift, k * k);
            yield return null;
        }
        ground = to;
        lift = WindedLift;
        HitEffects.Dust(ground, new Color(0.35f, 0.33f, 0.32f), 1.4f);
        float sparks = 0f;
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            opening = Mathf.Clamp01((seconds - t) / 0.4f);
            heat = Random.value < 0.15f ? 0.5f : 0.1f;
            shake = seconds - t < 0.4f ? 0.06f : 0f;
            sparks -= Time.deltaTime;
            if (sparks <= 0f)
            {
                sparks = Random.Range(0.12f, 0.3f);
                HitEffects.Sparks(Body + Random.insideUnitCircle * 1.1f, Vector2.up, 4, 3f, 140f, Color.white, Warn);
            }
            yield return null;
        }
        opening = shake = 0f;
        yield return Rise(0.3f);
    }

    IEnumerator Rise(float seconds)
    {
        float from = lift;
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            lift = Mathf.Lerp(from, LooseLift, Mathf.SmoothStep(0f, 1f, t / seconds));
            yield return null;
        }
        lift = LooseLift;
    }

    // hurt badly enough to lose its temper: everything it does gets faster from here
    public void Enrage(int fury)
    {
        if (!Bare || fury <= Fury) return;
        Fury = Mathf.Min(fury, 2);
        Halt();
        moves.Clear();
        StartCoroutine(BareBrain(Rage()));
    }

    IEnumerator Rage()
    {
        Now = Mode.Raging;
        float from = lift, rings = 0f;
        for (float t = 0f; t < 1.3f; t += Time.deltaTime)
        {
            float k = t / 1.3f;
            lift = Mathf.Lerp(from, LooseLift + 0.5f, Mathf.SmoothStep(0f, 1f, k * 2f));
            shake = Mathf.Lerp(0.08f, 0.22f, k);
            heat = k;
            rings -= Time.deltaTime;
            if (rings <= 0f)
            {
                rings = 0.3f;
                HitEffects.Ring(Body, Hot, 3f + 4f * k);
                HitEffects.Sparks(Body, Vector2.up, 10, 5f, 360f, Color.white, Hot);
                Sfx.At("Grab Struggle", Body, 0.9f, 0.6f + 0.2f * k);
            }
            yield return null;
        }
        shake = 0f;
        CameraShake.Shake(0.5f);
        LightFlash.Spawn(Body, Hot, 6f, 2.5f, 0.4f);
        yield return Rise(0.15f);
        if (!PlayerGone()) yield return Dashes();
    }

    void Crash(Vector2 dir)
    {
        Vector2 at = ground + dir * Radius + new Vector2(0f, lift * 0.5f);
        HitStop.Freeze(0.08f);
        CameraShake.Shake(0.6f);
        StationRumble.Punch(0.4f);
        Sfx.At("Wall Breach", at, 1f);
        HitEffects.Explosion(at, -dir, new Color(0.35f, 0.33f, 0.34f), 10);
        HitEffects.Sparks(at, -dir, 18, 6f, 160f, Color.white, Warn);
        LightFlash.Spawn(at, Warn, 4f, 2f, 0.4f);
    }

    // the last hit: it drops, then drags itself back to its base
    public void Die()
    {
        Halt();
        Bare = false;
        Now = Mode.Down;
        StartCoroutine(Dying());
    }

    IEnumerator Dying()
    {
        yield return Drop();
        yield return Sputter(0.7f);
        yield return Return();
    }

    // off the base and down to where it hunts from
    IEnumerator Rip()
    {
        Now = Mode.Ripping;
        Vector2 from = ground;
        Vector2 to = from + RipTo;
        shake = 0.25f;
        for (float t = 0f; t < 0.9f; t += Time.deltaTime)
        {
            float k = 1f - (1f - t / 0.9f) * (1f - t / 0.9f);
            lift = Mathf.Lerp(DockedLift, LooseLift, k) + Mathf.Sin(k * Mathf.PI) * 1.2f;
            size = Mathf.Lerp(1f, LooseSize, k);
            ground = Vector2.Lerp(from, to, k);
            shake = Mathf.Lerp(0.25f, 0f, k);
            heat = k;
            yield return null;
        }
        lift = LooseLift;
        size = LooseSize;
        shake = 0f;
        heat = 0.3f;
    }

    bool PickCharge()
    {
        float d = Vector2.Distance(Feet(), ground);
        bool charge = d < 3f || Random.value < 0.6f;
        int move = charge ? 0 : 1;
        if (move == lastMove && sameMoves >= 2)
        {
            charge = !charge;
            move = 1 - move;
        }
        sameMoves = move == lastMove ? sameMoves + 1 : 1;
        lastMove = move;
        return charge;
    }

    // from one side of the player to another, picking a new way if something's in it
    IEnumerator Roam(float seconds, float speed)
    {
        Now = Mode.Chasing;
        Vector2 to = RoamSpot();
        float pickAgain = Time.time + 2f;
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            Vector2 off = to - ground;
            if (off.magnitude < 0.5f || Time.time >= pickAgain)
            {
                to = RoamSpot();
                off = to - ground;
                pickAgain = Time.time + 2f;
            }
            Vector2 want = off.sqrMagnitude > 0.01f ? off.normalized * speed : Vector2.zero;
            velocity = Vector2.MoveTowards(velocity, want, speed * 4f * Time.deltaTime);
            Move(velocity * Time.deltaTime, out bool blocked);
            if (blocked)
            {
                velocity *= -0.2f;
                to = RoamSpot();
            }
            lean = Vector2.MoveTowards(lean, velocity * 0.035f, 1.5f * Time.deltaTime);
            heat = Mathf.MoveTowards(heat, 0.3f + 0.15f * Fury, Time.deltaTime);
            yield return null;
        }
        velocity = lean = Vector2.zero;
    }

    // somewhere round the player, not too near, and away from where it is now
    Vector2 RoamSpot()
    {
        Vector2 feet = Feet();
        if (Floor != null && Floor.Count > 0)
        {
            Vector2? best = null;
            float bestScore = float.MinValue;
            for (int i = 0; i < 24; i++)
            {
                Vector2 at = Floor[Random.Range(0, Floor.Count)];
                float d = Vector2.Distance(at, feet);
                float off = d < rest.x ? rest.x - d : d > rest.y ? d - rest.y : 0f;
                float score = Mathf.Min(4f, Vector2.Distance(at, ground)) - off * 3f + Random.value;
                if (score <= bestScore) continue;
                bestScore = score;
                best = at;
            }
            return best.Value;
        }
        Vector2 from = ground - feet;
        float angle = Mathf.Atan2(from.y, from.x) + Random.Range(0.9f, 2.2f) * (Random.value < 0.5f ? -1f : 1f);
        return feet + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * Random.Range(rest.x, rest.y);
    }

    // the nearest floor the player can get to
    Vector2 OpenSpot()
    {
        if (Floor == null || Floor.Count == 0) return ground;
        Vector2 best = ground;
        float closest = float.MaxValue;
        foreach (Vector2 at in Floor)
        {
            float d = Vector2.Distance(at, ground);
            if (d >= closest) continue;
            closest = d;
            best = at;
        }
        return closest < 0.8f ? ground : best;
    }

    private Vector2 chargeDir;

    IEnumerator Charge(float aim, float speed)
    {
        Now = Mode.Aiming;
        crashed = false;
        Vector2 to = Feet() - ground;
        Vector2 dir = to.sqrMagnitude > 0.01f ? to.normalized : Vector2.down;
        chargeDir = dir;
        float length = Mathf.Min(MaxCharge, to.magnitude + Overshoot);
        float wall = WallAhead(ground, dir, length);
        bool crashes = wall >= 0f;
        if (crashes) length = Mathf.Max(0.5f, wall);
        Sfx.At("Robot Attack Windup", ground, 1f, 0.55f);
        Sfx.At("Arc Charge", ground, 0.6f, 1.3f);

        for (float t = 0f; t < aim; t += Time.deltaTime)
        {
            float k = t / aim;
            ShowLane(ground, dir, length, crashes, k, t);
            shake = Mathf.Lerp(0.02f, 0.12f, k);
            lean = -dir * 0.35f * k;
            heat = Mathf.Lerp(0.4f, 1f, k);
            yield return null;
        }
        shake = 0f;
        lean = Vector2.zero;
        Now = Mode.Charging;
        Sfx.At("Robot Attack Lunge", ground, 1f, 0.6f);
        CameraShake.ShakeAtLeast(0.2f);

        float gone = 0f, trail = 0f;
        bool hitPlayer = false, blocked = false;
        var flattened = new HashSet<PlaceholderRobot>();
        while (gone < length - 0.01f)
        {
            float stepLength = Mathf.Min(speed * Time.deltaTime, length - gone);
            Vector2 before = ground;
            Move(dir * stepLength, out blocked);
            float moved = Vector2.Distance(before, ground);
            gone += moved;
            ShowLane(ground, dir, Mathf.Max(0.01f, length - gone), crashes, 1f, gone);
            trail -= Time.deltaTime;
            if (trail <= 0f)
            {
                trail = 0.04f;
                HitEffects.Sparks(ground, -dir, 2, 3f, 50f, Color.white, Hot);
            }
            if (!hitPlayer) hitPlayer = HitPlayer(dir);
            HitRobots(dir, flattened);
            if (blocked || (stepLength > 0.0001f && moved < 0.0001f)) break;
            yield return null;
        }
        HideLane();
        crashed = blocked || crashes;
        if (crashed) yield break;

        for (float t = 0f; t < 0.3f; t += Time.deltaTime)
        {
            Move(dir * speed * 0.25f * (1f - t / 0.3f) * Time.deltaTime, out _);
            yield return null;
        }
    }

    IEnumerator Sweep()
    {
        Now = Mode.Lasering;
        laser.Fire(player);
        float t = 0f;
        while (laser.Busy)
        {
            t += Time.deltaTime;
            heat = t < laser.windup ? Mathf.Lerp(0.4f, 1f, t / laser.windup) : 1f;
            shake = t < laser.windup ? 0.04f : 0.02f;
            yield return null;
        }
        shake = 0f;
    }

    bool HitPlayer(Vector2 dir)
    {
        if (player == null || playerHealth == null || playerHealth.IsDead) return false;
        Vector2 feet = Feet();
        Vector2 off = feet - ground;
        if (off.magnitude > Radius + 0.5f) return false;
        float side = dir.x * off.y - dir.y * off.x >= 0f ? 1f : -1f;
        Vector2 push = (new Vector2(-dir.y, dir.x) * side + dir * 0.5f).normalized;
        playerHealth.TakeDamage(new DamageInfo(chargeDamage, push, chargeKnockback, gameObject, feet));
        CameraShake.Kick(push, 0.25f);
        return true;
    }

    void HitRobots(Vector2 dir, HashSet<PlaceholderRobot> flattened)
    {
        foreach (Collider2D near in Physics2D.OverlapCircleAll(ground, Radius + 0.4f))
        {
            PlaceholderRobot bot = near.GetComponentInParent<PlaceholderRobot>();
            if (bot == null || !flattened.Add(bot)) continue;
            if (bot.TryGetComponent(out Health health) && !health.IsDead)
                health.TakeDamage(new DamageInfo(4f, dir, 1.5f, gameObject, bot.transform.position));
        }
    }

    void KnockDown(bool wall, Vector2 dir)
    {
        if (IsDown) return;
        Halt();
        Now = Mode.Down;
        StartCoroutine(Down(wall, dir));
    }

    IEnumerator Down(bool wall, Vector2 dir)
    {
        if (wall) Crash(dir);
        else
        {
            CameraShake.Shake(0.4f);
            Sfx.At("Robot Shorted", Body, 1f, 0.7f);
            HitEffects.Sparks(Body, Vector2.up, 18, 4f, 360f, Color.white, new Color(0.45f, 0.75f, 1f));
        }
        KnockedDown?.Invoke(wall);
        yield return Drop();
        yield return Sputter(downSeconds);
        yield return Return();
    }

    IEnumerator Drop()
    {
        float from = lift;
        for (float t = 0f; t < 0.35f; t += Time.deltaTime)
        {
            float k = t / 0.35f;
            lift = Mathf.Lerp(from, DownLift, k * k);
            heat = Random.value < 0.5f ? 0f : 0.4f;
            yield return null;
        }
        lift = DownLift;
        Sfx.At("Docking Clunk", ground, 1f, 0.75f);
        CameraShake.Shake(0.45f);
        HitEffects.Dust(ground, new Color(0.35f, 0.33f, 0.32f), 2f);
        for (float t = 0f; t < 0.2f; t += Time.deltaTime)
        {
            lift = DownLift + Mathf.Sin(t / 0.2f * Mathf.PI) * 0.25f;
            yield return null;
        }
        lift = DownLift;
    }

    IEnumerator Sputter(float seconds)
    {
        float sparks = 0f;
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            heat = Random.value < 0.15f ? 0.5f : 0f;
            sparks -= Time.deltaTime;
            if (sparks <= 0f)
            {
                sparks = Random.Range(0.12f, 0.3f);
                HitEffects.Sparks(Body + Random.insideUnitCircle * 1.2f, Vector2.up, 4, 3f, 140f, Color.white, Warn);
            }
            yield return null;
        }
    }

    IEnumerator Return()
    {
        Now = Mode.Returning;
        Sfx.At("Robot Shorted", Body, 0.7f, 1.2f);
        for (float t = 0f; t < 0.5f; t += Time.deltaTime)
        {
            lift = Mathf.Lerp(DownLift, LooseLift + 0.6f, Mathf.SmoothStep(0f, 1f, t / 0.5f));
            heat = Mathf.Lerp(0f, 0.4f, t / 0.5f);
            shake = 0.05f;
            yield return null;
        }
        shake = 0f;

        Vector2 home = sonny.ChipCenter;
        float start = Mathf.Max(0.01f, Vector2.Distance(ground, home));
        float speed = 0f;
        float startLift = lift, startSize = size;
        while (Vector2.Distance(ground, home) > 0.02f)
        {
            speed = Mathf.MoveTowards(speed, returnSpeed, 10f * Time.deltaTime);
            ground = Vector2.MoveTowards(ground, home, speed * Time.deltaTime);
            float k = 1f - Vector2.Distance(ground, home) / start;
            lift = Mathf.Lerp(startLift, DockedLift + 0.6f, k);
            size = Mathf.Lerp(startSize, 1f, k);
            yield return null;
        }
        ground = home;
        for (float t = 0f; t < 0.25f; t += Time.deltaTime)
        {
            lift = Mathf.Lerp(DockedLift + 0.6f, DockedLift - 0.25f, t / 0.25f);
            yield return null;
        }
        Sfx.At("Docking Clunk", ground, 1f);
        Sfx.At("Docking Hiss", ground, 0.8f);
        CameraShake.Shake(0.5f);
        HitEffects.Dust(ground, new Color(0.35f, 0.33f, 0.32f), 2.5f);
        for (float t = 0f; t < 0.15f; t += Time.deltaTime)
        {
            lift = Mathf.Lerp(DockedLift - 0.25f, DockedLift, t / 0.15f);
            yield return null;
        }
        Now = Mode.Home;
        sonny.SetCubeAway(false);
        Destroy(gameObject);
    }

    void OnSwept(Vector2 origin, Vector2 direction, float radius, float halfAngle)
    {
        if (IsDown || Now == Mode.Ripping) return;
        if (!EmpPulse.InCone(ground, origin, direction, radius, halfAngle) && !EmpPulse.InCone(Body, origin, direction, radius, halfAngle)) return;
        if (!Bare)
        {
            KnockDown(false, direction);
            return;
        }
        if (Now == Mode.Winded || Now == Mode.Raging) return;
        Halt();
        CameraShake.Shake(0.4f);
        HitEffects.Sparks(Body, Vector2.up, 18, 4f, 360f, Color.white, new Color(0.45f, 0.75f, 1f));
        StartCoroutine(BareBrain(Winded(bareWinded[Fury])));
    }

    public void TakeDamage(DamageInfo info)
    {
        Vector2 at = info.point ?? Body;
        if (Bare)
        {
            Flash(Color.white);
            if (SonnyFight.Instance != null) SonnyFight.Instance.HurtCore(info);
            return;
        }
        if (IsDown)
        {
            Flash(Color.white);
            HitEffects.Sparks(at, -info.direction, 6, 3.5f, 120f, Color.white, Warn);
            Sfx.At("Robot Hit", at, 0.8f, 0.7f);
            return;
        }
        Flash(new Color(0.7f, 0.9f, 1f));
        if (SonnyFight.Instance != null) SonnyFight.Instance.DeflectCube(info);
    }

    public void Flash(Color color)
    {
        flashColor = color;
        flashLeft = 0.12f;
    }

    void Move(Vector2 delta, out bool blocked)
    {
        blocked = false;
        float distance = delta.magnitude;
        if (distance < 0.0001f) return;
        Vector2 dir = delta / distance;
        float allowed = distance;
        float wall = WallAhead(ground, dir, distance + Skin);
        if (wall >= 0f)
        {
            allowed = Mathf.Max(0f, wall - Skin);
            blocked = allowed < distance;
        }
        Vector2 next = ground + dir * allowed;
        Rect inside = new Rect(room.xMin + 1.2f, room.yMin + 1.2f, room.width - 2.4f, room.height - 2.4f);
        if (room.width > 2.4f && room.height > 2.4f && !inside.Contains(next))
        {
            next = new Vector2(Mathf.Clamp(next.x, inside.xMin, inside.xMax), Mathf.Clamp(next.y, inside.yMin, inside.yMax));
            blocked = true;
        }
        ground = next;
    }

    // how far to the first wall, or -1
    float WallAhead(Vector2 from, Vector2 dir, float reach)
    {
        foreach (RaycastHit2D hit in Physics2D.CircleCastAll(from, Radius, dir, reach))
        {
            if (hit.distance <= 0.01f || SonnyLaser.Ignored(hit.collider, gameObject, player)) continue;
            return hit.distance;
        }
        Rect inside = new Rect(room.xMin + 1.2f, room.yMin + 1.2f, room.width - 2.4f, room.height - 2.4f);
        if (room.width <= 2.4f || room.height <= 2.4f) return -1f;
        Vector2 end = from + dir * reach;
        if (inside.Contains(end)) return -1f;
        float t = reach;
        if (dir.x > 0.0001f) t = Mathf.Min(t, (inside.xMax - from.x) / dir.x);
        if (dir.x < -0.0001f) t = Mathf.Min(t, (inside.xMin - from.x) / dir.x);
        if (dir.y > 0.0001f) t = Mathf.Min(t, (inside.yMax - from.y) / dir.y);
        if (dir.y < -0.0001f) t = Mathf.Min(t, (inside.yMin - from.y) / dir.y);
        return Mathf.Max(0f, t);
    }

    void ShowLane(Vector2 from, Vector2 dir, float length, bool crashes, float k, float time)
    {
        float blink = Mathf.Sin(time * Mathf.Lerp(10f, 30f, k)) > 0f ? 1f : 0.6f;
        Vector2 side = new Vector2(-dir.y, dir.x) * Radius;
        lane.enabled = laneEdgeA.enabled = laneEdgeB.enabled = true;
        SonnyLaser.Stretch(lane, from, dir, length, Radius * 2f);
        SonnyLaser.Stretch(laneEdgeA, from + side, dir, length, 0.1f);
        SonnyLaser.Stretch(laneEdgeB, from - side, dir, length, 0.1f);
        lane.color = new Color(Hot.r, Hot.g, Hot.b, Mathf.Lerp(0.15f, 0.35f, k) * blink);
        laneEdgeA.color = laneEdgeB.color = new Color(1f, 0.5f, 0.4f, Mathf.Lerp(0.5f, 1f, k) * blink);
        crashMark.enabled = crashes;
        if (!crashes) return;
        Vector2 end = from + dir * length;
        crashMark.transform.position = end;
        float pulse = 1f + 0.15f * Mathf.Sin(time * 14f);
        crashMark.transform.localScale = new Vector3(2.4f * pulse, 2.4f * pulse * 0.62f, 1f);
        crashMark.color = new Color(Warn.r, Warn.g, Warn.b, Mathf.Lerp(0.5f, 1f, k) * blink);
    }

    void HideLane()
    {
        if (lane == null) return;
        lane.enabled = laneEdgeA.enabled = laneEdgeB.enabled = crashMark.enabled = false;
    }

    Vector2 Feet() => player != null ? (Vector2)player.position - new Vector2(0f, DepthSort.FeetToCenter) : ground;

    void Update()
    {
        bobTime += Time.deltaTime;
        if (flashLeft > 0f) flashLeft -= Time.deltaTime;
        if (Time.time >= nextGlitch)
        {
            bool restless = Now == Mode.Aiming || Now == Mode.Down || Now == Mode.Ripping || Now == Mode.Returning || Now == Mode.Raging;
            glitching = restless ? Random.value < 0.5f : Random.value < 0.12f + 0.15f * Fury;
            nextGlitch = Time.time + (glitching ? Random.Range(0.05f, 0.15f) : Random.Range(0.2f, 1.2f));
        }
        if (Now != Mode.Ripping && Now != Mode.Returning && Now != Mode.Home) size = Mathf.MoveTowards(size, LooseSize, Time.deltaTime);
        if (Bare && Fury > 0)
        {
            trailSparks -= Time.deltaTime;
            if (trailSparks <= 0f)
            {
                trailSparks = Random.Range(0.1f, 0.3f) / Fury;
                HitEffects.Sparks(Body + Random.insideUnitCircle, Vector2.down, 2, 2.5f, 100f, Color.white, Hot);
            }
        }
        Place();
        ShowOpening();
    }

    void ShowOpening()
    {
        if (Now != Mode.Winded) return;
        crashMark.enabled = opening > 0f;
        float pulse = 1f + 0.12f * Mathf.Sin(bobTime * 9f);
        crashMark.transform.position = ground;
        crashMark.transform.localScale = new Vector3(3.2f * pulse, 3.2f * pulse * 0.62f, 1f);
        crashMark.color = new Color(1f, 0.78f, 0.3f, 0.85f * opening);
    }

    void Place()
    {
        float bob = Now == Mode.Down || Now == Mode.Winded ? 0f : Mathf.Sin(bobTime * 2.2f) * 0.12f;
        Vector2 jitter = shake > 0f ? Random.insideUnitCircle * shake : Vector2.zero;
        transform.position = new Vector3(ground.x, ground.y + DepthSort.FeetToCenter, transform.position.z);
        art.localPosition = new Vector3(jitter.x + lean.x, jitter.y + lean.y - DepthSort.FeetToCenter, 0f);

        body.sprite = glitching && glitchSprite != null ? glitchSprite : cubeSprite;
        body.transform.localPosition = new Vector3(0f, lift + bob - ArtCenter * size, 0f);
        body.transform.localScale = new Vector3(size, size, 1f);
        flash.sprite = body.sprite;
        flash.enabled = flashLeft > 0f && CombatSprites.FlashMaterial != null;
        if (flash.enabled) flash.color = new Color(flashColor.r, flashColor.g, flashColor.b, Mathf.Clamp01(flashLeft / 0.12f) * 0.8f);

        float glowSize = Mathf.Lerp(1.2f, 2.6f, heat) * size;
        eyeGlow.transform.localPosition = new Vector3(0f, lift + bob - EyeBelow * size, 0f);
        eyeGlow.transform.localScale = new Vector3(glowSize, glowSize, 1f);
        Color eye = Color.Lerp(Hot, Color.white, Mathf.Clamp01(heat - 0.6f) * 1.5f);
        eyeGlow.color = new Color(eye.r, eye.g, eye.b, Mathf.Lerp(0.15f, 0.9f, heat));
        eyeLight.intensity = Mathf.Lerp(0.3f, 2.2f, heat);
        eyeLight.color = eye;

        float high = Mathf.Clamp01(lift / 6f);
        shadow.transform.position = new Vector3(ground.x, ground.y, 0f);
        shadow.transform.localScale = new Vector3(3.6f * size * Mathf.Lerp(1f, 0.7f, high), 1.4f * size * Mathf.Lerp(1f, 0.7f, high), 1f);
        shadow.color = new Color(0f, 0f, 0f, Mathf.Lerp(0.6f, 0.35f, high));

        float bottom = -DepthSort.FeetToCenter - 0.4f;
        float top = -DepthSort.FeetToCenter + lift + bob + ArtHalfHeight * size;
        hitBox.size = new Vector2(3f * size, top - bottom);
        hitBox.offset = new Vector2(0f, (top + bottom) * 0.5f);
    }
}
