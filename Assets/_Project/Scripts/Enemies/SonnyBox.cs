using UnityEngine;
using UnityEngine.Rendering.Universal;

// sonny's box and its rig
public class SonnyBox : MonoBehaviour
{
    public enum Look { Auto, Installed, Rogue, Shadow }
    public enum PylonState { Live, Overloaded, Broken }

    const float PixelsPerUnit = 20f;
    const float ArtPixelsPerUnit = 32f;
    const float WakeTime = 1.2f;
    const float BobPixels = 2f;
    const float BobSeconds = 3.2f;
    const float RestPixels = 100f;
    static readonly Vector2 ArtLens = new Vector2(0f, 3.9f);
    static readonly Vector2[] ChipFootprint = { new Vector2(0f, 0.44f), new Vector2(2.5f, 1.69f), new Vector2(0f, 2.94f), new Vector2(-2.5f, 1.69f) };
    const float ArtSortHeight = 1.69f + DepthSort.FeetToCenter;
    static readonly Vector2[] PylonSpots = { new Vector2(-4.6f, 0.6f), new Vector2(4.6f, 0.6f), new Vector2(-3.6f, 4.6f), new Vector2(3.6f, 4.6f) };
    static readonly Vector2[] ConsoleSpots = { new Vector2(-6.4f, -0.6f), new Vector2(6.4f, -0.6f), new Vector2(-8.8f, 1.8f), new Vector2(8.8f, 1.8f) };
    static readonly Vector2[] MonitorSpots = { new Vector2(-8.6f, 5f), new Vector2(8.6f, 5f) };
    static readonly Vector2[] RackSpots =
    {
        new Vector2(-6.9f, 7.6f), new Vector2(-5.6f, 7.6f), new Vector2(5.6f, 7.6f), new Vector2(6.9f, 7.6f),
        new Vector2(-9.9f, 7.9f), new Vector2(9.9f, 7.9f),
    };
    static readonly Vector2 PylonFootprint = new Vector2(0.8f, 0.4f);
    static readonly Vector2 ConsoleFootprint = new Vector2(2f, 0.7f);
    static readonly Vector2 MonitorFootprint = new Vector2(3.6f, 0.6f);
    static readonly Vector2 RackFootprint = new Vector2(1.1f, 0.5f);
    static readonly Vector2 FloorSpot = new Vector2(0f, -3f);
    const float PylonEmitterHeight = 3.3f;
    const float ShineIntensity = 2.4f;
    const float ShineRadius = 1.8f;
    const int Width = 30;
    const int Height = 40;
    static readonly Vector2Int LensCenter = new Vector2Int(15, 27);

    [Tooltip("Which art: Installed (blue), Rogue (red), Shadow (a dark shape). Auto: Shadow in the tutorial, Installed in Chapter 1, Rogue after.")]
    public Look look = Look.Auto;
    [Tooltip("Leave empty for Sonny's art (by look). A sprite here replaces it. Pivot at the bottom middle.")]
    public Sprite boxSprite;
    [Tooltip("Where the lens sits, relative to this object. Only needed with a custom sprite.")]
    public Vector2 lensOffset = new Vector2(0f, LensCenter.y / PixelsPerUnit);
    public Color lensColor = new Color(1f, 0.16f, 0.1f);
    [Tooltip("Optional light that pulses with the lens.")]
    public Light2D glow;
    [Tooltip("Pulses a second while dormant, then once awake.")]
    public float dormantPulseRate = 0.3f;
    public float awakePulseRate = 1.5f;
    [Tooltip("The scene's sound for the hum, looping while it's powered. Empty for none.")]
    [SoundName] public string humSound = "Sonny Hum";
    [Tooltip("The scene's sound for it powering on and waking. Empty for none.")]
    [SoundName] public string awakenSound = "Sonny Awaken";
    [Tooltip("Off leaves it dark and silent until PowerOn.")]
    public bool startPowered = true;

    public bool IsAwake { get; private set; }
    public bool IsPowered { get; private set; }
    public bool IsShutDown { get; private set; }
    public int PylonCount => pylons.Count;

    private SpriteRenderer lens;
    private SpriteRenderer halo;
    private AudioSource hum;
    private AudioSource voice;
    private float humPitch = 1f;
    private float glowIntensity;
    private float awake;
    private float phase;
    private float power;
    private Color flickerColor;
    private float flickerUntil = -1f;
    private SpriteRenderer artBase, artBeam, artCube;
    private Transform artRoot;
    private Sprite baseSprite, deadBaseSprite, deadCubeSprite;
    private Look resolvedLook;
    private bool shines;
    private readonly System.Collections.Generic.List<(SpriteRenderer rim, SpriteRenderer of)> rims =
        new System.Collections.Generic.List<(SpriteRenderer, SpriteRenderer)>();
    static readonly Color RimColor = new Color(1f, 0.16f, 0.1f, 0.55f);
    static readonly Color ShadowBody = new Color(0.05f, 0.04f, 0.05f);
    const float ShadowLights = 0.45f;
    static readonly Vector2[] RimSteps =
    {
        Vector2.left, Vector2.right, Vector2.up, Vector2.down,
        new Vector2(-1f, -1f), new Vector2(1f, -1f), new Vector2(-1f, 1f), new Vector2(1f, 1f),
    };
    private float bobTime;

    class RigPiece
    {
        public Transform holder;
        public string kind;
        public SpriteRenderer body, lights;
        public Sprite live, dead, lightsA, lightsB;
        public Light2D light;
        public float lightIntensity;
        public float flickerSeed;
        public float nextBlink;
        public PylonState state;
    }
    private readonly System.Collections.Generic.List<RigPiece> rig = new System.Collections.Generic.List<RigPiece>();
    private readonly System.Collections.Generic.List<RigPiece> pylons = new System.Collections.Generic.List<RigPiece>();
    static readonly Color OverloadColor = new Color(1f, 0.82f, 0.4f);
    static readonly Color ShieldColor = new Color(1f, 0.2f, 0.12f);
    const float ShieldMiddle = 5.2f;
    static readonly Vector2 ShieldSize = new Vector2(7.6f, 12.5f);
    private SpriteRenderer shieldRing, shieldFill;
    private float shield, shieldTarget, shieldHit;
    private float glitchUntil;
    private float humFade = 1f;
    private bool unhinged;
    private Sprite cubeSprite, glitchSprite;
    private float nextTwitch, twitchUntil;
    private Vector2 twitchOffset;
    private bool twitchGlitch;
    private bool cubeAway;
    private float strainUntil, coreLit = 1f;

    void Awake()
    {
        if (boxSprite != null || !BuildArt())
        {
            var body = new GameObject("Box").AddComponent<SpriteRenderer>();
            body.transform.SetParent(transform, false);
            body.sprite = boxSprite != null ? boxSprite : MakeBox();
            body.sortingLayerName = "Player";
            if (boxSprite == null) lensOffset = new Vector2((LensCenter.x + 0.5f - Width * 0.5f) / PixelsPerUnit, (LensCenter.y + 0.5f) / PixelsPerUnit);
        }

        halo = CreateGlowSprite("Halo", CombatSprites.SoftCircleTexture, shines ? 4.5f : 1.4f, -1);
        lens = CreateGlowSprite("Lens", CombatSprites.RingTexture, shines ? 0.7f : 0.38f, 12);

        if (glow != null) glowIntensity = glow.intensity;

        hum = gameObject.AddComponent<AudioSource>();
        hum.spatialBlend = 0f;
        SoundManager.Setup(hum, humSound);
        hum.loop = true;
        humPitch = hum.pitch;
        hum.volume = SoundManager.Volume(humSound);
        if (hum.clip != null) hum.Play();

        voice = gameObject.AddComponent<AudioSource>();
        voice.spatialBlend = 0f;
        voice.playOnAwake = false;

        IsPowered = startPowered;
        power = startPowered ? 1f : 0f;
        if (!startPowered) hum.Stop();
    }

    public void PowerOn()
    {
        if (IsPowered) return;
        IsPowered = true;
        if (hum.clip != null) hum.Play();
        SoundManager.PlayOneShot(voice, awakenSound);
    }

    public void Flicker(Color color, float seconds)
    {
        flickerColor = color;
        flickerUntil = Time.unscaledTime + seconds;
    }

    public void Awaken()
    {
        if (IsAwake) return;
        IsAwake = true;
        SoundManager.PlayOneShot(voice, awakenSound);
    }

    void Update()
    {
        if (IsAwake) awake = Mathf.MoveTowards(awake, 1f, Time.deltaTime / WakeTime);
        power = Mathf.MoveTowards(power, IsPowered ? 1f : 0f, Time.deltaTime / WakeTime);

        phase += Time.deltaTime * Mathf.PI * 2f * Mathf.Lerp(dormantPulseRate, awakePulseRate, awake);
        float pulse = 0.5f + 0.5f * Mathf.Sin(phase);
        float awakeness = shines ? Mathf.Max(awake, 0.65f) : awake;
        float brightness = Mathf.Lerp(0.35f, 1f, awakeness) * Mathf.Lerp(0.55f, 1f, pulse);
        float lit = power >= 1f ? 1f : power * (Mathf.PerlinNoise(Time.time * 18f, 0f) > 0.35f ? 1f : 0.2f);
        coreLit = cubeAway ? (Random.value < 0.3f ? 0.35f : 0.12f) : 1f;
        bool flickering = Time.unscaledTime < flickerUntil;
        Color color = flickering ? flickerColor : lensColor;
        if (flickering) brightness = 1f;

        lens.color = new Color(color.r, color.g, color.b, Mathf.Lerp(0.5f, 1f, brightness) * lit * coreLit);
        halo.color = new Color(color.r, color.g, color.b, 0.35f * brightness * lit * coreLit);
        halo.transform.localScale = Vector3.one * Mathf.Lerp(1f, 2.2f, awakeness) * Mathf.Lerp(0.9f, 1.1f, pulse);
        if (glow != null)
        {
            glow.intensity = glowIntensity * Mathf.Lerp(0.5f, 1.8f, awakeness) * Mathf.Lerp(0.6f, 1f, pulse) * lit * coreLit;
            glow.color = color;
        }
        if (hum.clip != null)
        {
            if (IsShutDown) humFade = Mathf.MoveTowards(humFade, 0f, Time.deltaTime / (WakeTime * 2.5f));
            hum.pitch = humPitch * Mathf.Lerp(0.8f, 1.1f, awake) * (flickering ? 0.7f : 1f) * Mathf.Lerp(0.35f, 1f, humFade);
            hum.volume = SoundManager.Volume(humSound) * humFade;
            if (IsShutDown && humFade <= 0f && hum.isPlaying) hum.Stop();
        }
        UpdateArt(lit, brightness, flickering ? flickerColor : (Color?)null);
        UpdateShield();
    }

    public PylonState PylonStateAt(int index) => pylons[index].state;
    public Transform Pylon(int index) => pylons[index].holder;
    public Vector2 PylonTop(int index) => (Vector2)pylons[index].holder.position + new Vector2(0f, PylonEmitterHeight - DepthSort.FeetToCenter);
    public Vector2 Lens => artRoot != null ? (Vector2)artRoot.position + lensOffset - new Vector2(0f, ArtSortHeight) : (Vector2)transform.position + lensOffset;
    public Vector2 ChipCenter => (Vector2)transform.position + new Vector2(0f, ArtSortHeight - DepthSort.FeetToCenter);
    public Sprite CubeSprite => cubeSprite;
    public Sprite GlitchSprite => glitchSprite;
    public SpriteRenderer PylonArt(int index) => pylons[index].body;
    public bool CubeAway => cubeAway;

    // the cube's off its base: the beam gutters with nothing to hold
    public void SetCubeAway(bool away) => cubeAway = away;

    // it tries to lift off and can't
    public void Strain(float seconds)
    {
        strainUntil = Mathf.Max(strainUntil, Time.time + seconds);
        nextTwitch = 0f;
    }

    public void SetPylon(int index, PylonState state)
    {
        RigPiece piece = pylons[index];
        if (piece.state == state) return;
        piece.state = state;
        if (state == PylonState.Broken && piece.dead == null) piece.dead = Art($"Installed_Dead{piece.kind}");
    }

    public void Hurt()
    {
        nextTwitch = 0f;
        glitchUntil = Time.time + 0.25f;
        Flicker(Color.white, 0.08f);
    }

    public void SetShield(bool up, bool instant = false)
    {
        shieldTarget = up ? 1f : 0f;
        if (instant) shield = shieldTarget;
    }

    public void ShieldHit() => shieldHit = 1f;

    // its own monitors, for its words
    public void AddScreens(bool calm = false)
    {
        foreach (RigPiece piece in rig)
        {
            if (piece.kind != "Monitor") continue;
            SonnyScreen had = piece.holder.GetComponentInChildren<SonnyScreen>(true);
            if (had != null)
            {
                had.calm = calm;
                if (calm) had.Set(true);
                continue;
            }
            Bounds art = piece.body.bounds;
            var holder = new GameObject("Screen");
            holder.SetActive(false);
            holder.transform.SetParent(piece.holder, false);
            holder.transform.position = new Vector3(art.center.x, art.center.y + art.extents.y * 0.3f, piece.holder.position.z);
            var screen = holder.AddComponent<SonnyScreen>();
            screen.screenSize = new Vector2(art.size.x * 0.8f, art.size.y * 0.4f);
            screen.calm = calm;
            holder.SetActive(true);
            if (calm) screen.Set(true);
        }
    }

    // the red drains out and it's the box that was installed, dead
    public void ShutDown(bool instant = false)
    {
        if (IsShutDown) return;
        IsShutDown = true;
        IsPowered = false;
        shieldTarget = 0f;
        if (deadCubeSprite == null) deadCubeSprite = Art("Installed_Dead");
        if (deadBaseSprite == null) deadBaseSprite = Art("Installed_DeadBase");
        foreach (RigPiece piece in rig)
            if (piece.dead == null) piece.dead = Art($"Installed_Dead{piece.kind}");
        if (!instant) return;
        power = 0f;
        shield = 0f;
        humFade = 0f;
        if (hum.isPlaying) hum.Stop();
    }

    void UpdateShield()
    {
        if (artRoot == null) return;
        shield = Mathf.MoveTowards(shield, shieldTarget, Time.deltaTime * 1.5f);
        shieldHit = Mathf.MoveTowards(shieldHit, 0f, Time.deltaTime * 4f);
        if (shield <= 0f && shieldRing == null) return;
        if (shieldRing == null)
        {
            shieldFill = CreateGlowSprite("Shield", CombatSprites.SoftCircleTexture, 1f, 13);
            shieldRing = CreateGlowSprite("Shield Edge", CombatSprites.RingTexture, 1f, 14);
            shieldFill.transform.localPosition = shieldRing.transform.localPosition = new Vector3(0f, ShieldMiddle - ArtSortHeight, 0f);
        }
        float wobble = Mathf.PerlinNoise(Time.time * 3f, 0.7f);
        float size = Mathf.Lerp(0.6f, 1f, shield);
        shieldFill.transform.localScale = shieldRing.transform.localScale = new Vector3(ShieldSize.x, ShieldSize.y, 1f) * size;
        Color tint = Color.Lerp(ShieldColor, Color.white, shieldHit);
        shieldFill.color = new Color(tint.r, tint.g, tint.b, shield * (0.12f + 0.05f * wobble + 0.25f * shieldHit));
        shieldRing.color = new Color(tint.r, tint.g, tint.b, shield * (0.35f + 0.25f * wobble + 0.4f * shieldHit) * (Random.value < 0.04f ? 0.3f : 1f));
        shieldFill.enabled = shieldRing.enabled = shield > 0.001f;
    }

    Look ResolvedLook()
    {
        if (look != Look.Auto) return look;
        if (FindAnyObjectByType<TutorialDirector>() != null) return Look.Shadow;
        if (FindAnyObjectByType<ChapterOneDirector>() != null) return Look.Installed;
        return Look.Rogue;
    }

    static Sprite Art(string name) => Resources.Load<Sprite>($"Sonny/Sonny_{name}");

    bool BuildArt()
    {
        resolvedLook = ResolvedLook();
        string name = (resolvedLook == Look.Shadow ? Look.Rogue : resolvedLook).ToString();
        baseSprite = Art($"{name}_Base");
        Sprite beamSprite = Art($"{name}_Beam");
        cubeSprite = Art($"{name}_Cube");
        if (baseSprite == null || beamSprite == null || cubeSprite == null) return false;
        unhinged = resolvedLook == Look.Rogue || resolvedLook == Look.Shadow;
        shines = resolvedLook != Look.Shadow;
        glitchSprite = Art($"{name}_Glitch");
        deadBaseSprite = Art($"{name}_DeadBase");
        deadCubeSprite = Art($"{name}_Dead");

        artRoot = new GameObject("Art").transform;
        artRoot.SetParent(transform, false);
        artRoot.localPosition = new Vector3(0f, ArtSortHeight, 0f);
        DepthSort.Group(artRoot.gameObject);
        artBase = ArtLayer("Base", baseSprite, 0, shines, artRoot);
        artBeam = ArtLayer("Beam", beamSprite, 1, true, artRoot);
        artCube = ArtLayer("Cube", cubeSprite, 2, shines, artRoot);
        artBase.transform.localPosition = artBeam.transform.localPosition = new Vector3(0f, -ArtSortHeight, 0f);
        lensOffset = ArtLens;
        if (glow != null)
        {
            if (glow.transform.parent == transform) glow.transform.localPosition = ArtLens;
            if (shines)
            {
                glow.intensity *= ShineIntensity;
                glow.pointLightOuterRadius *= ShineRadius;
            }
        }

        if (TryGetComponent(out BoxCollider2D box)) box.enabled = false;
        var chip = gameObject.AddComponent<PolygonCollider2D>();
        chip.points = ChipFootprint;

        if (resolvedLook == Look.Shadow)
        {
            AddRim(artCube);
            AddRim(artBase);
            AddShadowPool();
        }

        AddRigPiece("Floor", name, FloorSpot, Vector2.zero, false, "Floor");
        foreach (Vector2 spot in PylonSpots) AddRigPiece("Pylon", name, spot, PylonFootprint, true);
        foreach (Vector2 spot in ConsoleSpots) AddRigPiece("Console", name, spot, ConsoleFootprint, false);
        foreach (Vector2 spot in MonitorSpots) AddRigPiece("Monitor", name, spot, MonitorFootprint, false);
        foreach (Vector2 spot in RackSpots) AddRigPiece("Rack", name, spot, RackFootprint, false);
        return true;
    }

    void AddRim(SpriteRenderer of)
    {
        Material solid = CombatSprites.FlashMaterial != null ? CombatSprites.FlashMaterial : CombatSprites.EffectMaterial;
        foreach (Vector2 step in RimSteps)
        {
            var rim = new GameObject("Rim").AddComponent<SpriteRenderer>();
            rim.transform.SetParent(of.transform, false);
            rim.transform.localPosition = step * (2f / ArtPixelsPerUnit);
            rim.sortingLayerID = of.sortingLayerID;
            rim.sortingOrder = of.sortingOrder - 1;
            rim.spriteSortPoint = SpriteSortPoint.Pivot;
            if (solid != null) rim.sharedMaterial = solid;
            rims.Add((rim, of));
        }
    }

    void AddShadowPool()
    {
        var pool = new GameObject("Shadow Pool").AddComponent<SpriteRenderer>();
        pool.transform.SetParent(transform, false);
        pool.transform.localPosition = new Vector3(0f, 2f, 0f);
        pool.transform.localScale = new Vector3(18f, 11f, 1f);
        pool.sprite = CombatSprites.Glow;
        pool.color = new Color(0f, 0f, 0f, 0.85f);
        pool.sortingLayerName = "Floor";
        pool.sortingOrder = 20;
    }

    void LateUpdate()
    {
        foreach ((SpriteRenderer rim, SpriteRenderer of) in rims)
        {
            if (rim == null || of == null) continue;
            rim.sprite = of.sprite;
            rim.enabled = of.enabled && of.sprite != null;
            rim.color = new Color(RimColor.r, RimColor.g, RimColor.b, RimColor.a * Mathf.Lerp(0.55f, 1f, awake) * (0.8f + 0.2f * Mathf.Sin(phase)));
        }
    }

    SpriteRenderer ArtLayer(string childName, Sprite sprite, int order, bool glows, Transform parent = null)
    {
        var layer = new GameObject(childName).AddComponent<SpriteRenderer>();
        layer.transform.SetParent(parent != null ? parent : transform, false);
        layer.sprite = sprite;
        layer.sortingLayerName = "Player";
        layer.sortingOrder = order;
        layer.spriteSortPoint = SpriteSortPoint.Pivot;
        if (glows && CombatSprites.EffectMaterial != null) layer.sharedMaterial = CombatSprites.EffectMaterial;
        return layer;
    }

    void AddRigPiece(string kind, string look, Vector2 spot, Vector2 foot, bool throwsLight, string sortingLayer = null)
    {
        Sprite live = Art($"{look}_{kind}");
        if (live == null) return;
        bool stands = sortingLayer == null;
        float lift = stands ? DepthSort.FeetToCenter : 0f;
        var holder = new GameObject(kind).transform;
        holder.SetParent(transform, false);
        holder.localPosition = spot + new Vector2(0f, lift);
        if (stands) DepthSort.Group(holder.gameObject);

        var piece = new RigPiece
        {
            holder = holder,
            kind = kind,
            live = live,
            dead = Art($"{look}_Dead{kind}"),
            body = ArtLayer("Body", live, sortingLayer != null ? 6 : 0, false, holder),
            flickerSeed = Random.value * 100f,
            lightsA = Art($"{look}_{kind}Lights"),
            lightsB = Art($"{look}_{kind}Lights2"),
        };
        if (piece.lightsA != null) piece.lights = ArtLayer("Lights", piece.lightsA, sortingLayer != null ? 7 : 1, true, holder);
        piece.body.transform.localPosition = new Vector3(0f, -lift, 0f);
        if (piece.lights != null) piece.lights.transform.localPosition = new Vector3(0f, -lift, 0f);
        if (sortingLayer != null)
        {
            piece.body.sortingLayerName = sortingLayer;
            if (piece.lights != null) piece.lights.sortingLayerName = sortingLayer;
        }
        if (throwsLight)
        {
            var lightObject = new GameObject("Light");
            lightObject.transform.SetParent(holder, false);
            lightObject.transform.localPosition = new Vector3(0f, PylonEmitterHeight - lift, 0f);
            piece.light = lightObject.AddComponent<Light2D>();
            piece.light.lightType = Light2D.LightType.Point;
            piece.light.color = lensColor;
            piece.light.pointLightOuterRadius = 3f;
            piece.light.pointLightInnerRadius = 0.3f;
            piece.lightIntensity = 0.9f;
        }

        if (foot != Vector2.zero)
        {
            var solid = holder.gameObject.AddComponent<BoxCollider2D>();
            solid.size = foot;
            solid.offset = new Vector2(0f, foot.y * 0.5f - lift);
        }
        rig.Add(piece);
        if (kind == "Pylon") pylons.Add(piece);
    }

    void UpdateArt(float lit, float brightness, Color? slip)
    {
        if (artCube == null) return;
        bool dead = lit < 0.5f && deadCubeSprite != null;
        bool shadow = resolvedLook == Look.Shadow;
        Color body = shadow ? ShadowBody : dead ? new Color(0.85f, 0.85f, 0.9f) : Color.Lerp(new Color(0.42f, 0.42f, 0.46f), Color.white, lit);
        artBase.sprite = dead && deadBaseSprite != null ? deadBaseSprite : baseSprite;
        artBase.color = body;
        artCube.color = body;
        Color beam = slip ?? (shadow ? lensColor : Color.white);
        bool twitching = unhinged && lit > 0.5f && Twitching();
        float beamAlpha = lit * coreLit * Mathf.Lerp(0.6f, 1f, brightness) * (twitching && Random.value < 0.5f ? 0.2f : 1f);
        artBeam.color = new Color(beam.r, beam.g, beam.b, beamAlpha * (shadow ? ShadowLights : 1f));
        artCube.enabled = !cubeAway;

        if (lit > 0f) bobTime += Time.deltaTime;
        if (dead)
        {
            artCube.sprite = deadCubeSprite;
            artCube.transform.localPosition = new Vector3(0f, -ArtSortHeight, 0f);
        }
        else
        {
            bool glitch = twitching && (twitchGlitch || Time.time < glitchUntil);
            artCube.sprite = glitch && glitchSprite != null ? glitchSprite : cubeSprite;
            float wave = unhinged
                ? (Mathf.PerlinNoise(bobTime * 0.9f, 0.37f) - 0.5f) * 2.6f
                : Mathf.Sin(bobTime * Mathf.PI * 2f / BobSeconds);
            float bob = Mathf.Round(wave * BobPixels * lit);
            float rise = Mathf.Round(-RestPixels * (1f - power));
            Vector2 jerk = twitching ? twitchOffset : Vector2.zero;
            if (Time.time < strainUntil && lit > 0.5f)
            {
                jerk = new Vector2(Random.Range(-3, 4), Random.Range(4, 16));
                if (Random.value < 0.5f && glitchSprite != null) artCube.sprite = glitchSprite;
            }
            artCube.transform.localPosition = new Vector3(jerk.x / ArtPixelsPerUnit, (bob + rise + jerk.y) / ArtPixelsPerUnit - ArtSortHeight, 0f);
        }

        foreach (RigPiece piece in rig)
        {
            bool broken = dead || piece.state == PylonState.Broken;
            bool hot = !broken && piece.state == PylonState.Overloaded;
            float strobe = hot ? 0.5f + 0.5f * Mathf.Sin(Time.time * 18f + piece.flickerSeed) : 0f;
            piece.body.sprite = broken && piece.dead != null ? piece.dead : piece.live;
            piece.body.color = shadow ? ShadowBody : hot ? Color.Lerp(Color.white, OverloadColor, 0.4f + 0.6f * strobe) : Color.white;
            float sputter = unhinged && Mathf.PerlinNoise(Time.time * 7f, piece.flickerSeed) < 0.28f ? 0.15f : 1f;
            float on = broken ? 0f : hot ? Mathf.Lerp(0.5f, 1f, strobe) : lit * Mathf.Lerp(0.75f, 1f, brightness) * sputter;
            if (piece.lights != null)
            {
                piece.lights.color = shadow ? new Color(lensColor.r, lensColor.g, lensColor.b, on * ShadowLights)
                    : hot ? new Color(OverloadColor.r, OverloadColor.g, OverloadColor.b, on) : new Color(1f, 1f, 1f, on);
                if (piece.lightsB != null && Time.time >= piece.nextBlink)
                {
                    piece.lights.sprite = piece.lights.sprite == piece.lightsA ? piece.lightsB : piece.lightsA;
                    piece.nextBlink = Time.time + Random.Range(0.25f, 0.9f);
                }
            }
            if (piece.light != null)
            {
                piece.light.intensity = piece.lightIntensity * on * (shadow ? ShadowLights : 1f) * (hot ? 2.5f : 1f);
                piece.light.color = hot ? OverloadColor : slip ?? lensColor;
            }
        }
    }

    bool Twitching()
    {
        if (Time.time >= nextTwitch)
        {
            twitchUntil = Time.time + Random.Range(0.05f, 0.18f);
            twitchOffset = new Vector2(Random.Range(1, 5) * (Random.value < 0.5f ? -1f : 1f), Random.Range(-2, 3));
            twitchGlitch = Random.value < 0.6f;
            nextTwitch = twitchUntil + (Random.value < 0.25f ? Random.Range(0.05f, 0.2f) : Random.Range(0.6f, 2.8f));
        }
        return Time.time < twitchUntil;
    }

    void OnDrawGizmos()
    {
        if (Application.isPlaying) return;
        Gizmos.color = lensColor;
        Vector3 size = boxSprite != null ? new Vector3(Width, Height, 0f) / PixelsPerUnit : new Vector3(7f, 10f, 0f);
        if (boxSprite == null)
            foreach (Vector2 spot in PylonSpots) Gizmos.DrawWireCube(transform.position + (Vector3)spot + new Vector3(0f, 1.8f, 0f), new Vector3(1f, 3.6f, 0f));
        Gizmos.DrawWireCube(transform.position + new Vector3(0f, size.y * 0.5f, 0f), size);
    }

    SpriteRenderer CreateGlowSprite(string childName, Texture2D texture, float worldSize, int order)
    {
        var sprite = new GameObject(childName).AddComponent<SpriteRenderer>();
        sprite.transform.SetParent(artRoot != null ? artRoot : transform, false);
        sprite.transform.localPosition = artRoot != null ? lensOffset - new Vector2(0f, ArtSortHeight) : lensOffset;
        sprite.sprite = PixelArt.ToSprite(texture, texture.width / worldSize, new Vector2(0.5f, 0.5f));
        sprite.sortingLayerName = "Player";
        sprite.sortingOrder = order;
        if (CombatSprites.EffectMaterial != null) sprite.sharedMaterial = CombatSprites.EffectMaterial;
        return sprite;
    }

    static Sprite MakeBox()
    {
        var frame = new Color32(24, 26, 30, 255);
        var body = new Color32(50, 55, 62, 255);
        var bodyLit = new Color32(70, 76, 85, 255);
        var vent = new Color32(18, 19, 22, 255);
        var socket = new Color32(8, 8, 10, 255);
        var socketRim = new Color32(96, 102, 112, 255);
        var statusLight = new Color32(60, 200, 120, 255);

        Texture2D texture = PixelArt.MakeTexture(Width, Height, (x, y) =>
        {
            if (x == 0 || x == Width - 1 || y == 0 || y == Height - 1) return frame;
            float lensDistance = Vector2.Distance(new Vector2(x, y), LensCenter);
            if (lensDistance < 4.5f) return socket;
            if (lensDistance < 6f) return socketRim;
            if (y == Height - 2 || x == 1) return bodyLit;
            if (y >= 4 && y <= 14 && x >= 4 && x <= Width - 5 && y % 2 == 0) return vent;
            if (y == 18 && x >= 6 && x <= Width - 7 && x % 4 == 2) return statusLight;
            if (y == 2 || y == 20) return frame;
            return body;
        });
        return PixelArt.ToSprite(texture, PixelsPerUnit, new Vector2(0.5f, 0f));
    }
}
