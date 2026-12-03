using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

// sonny's beam: a wedge on the floor first, then it rakes across it
public class SonnyLaser : MonoBehaviour
{
    const float WedgePixelsPerUnit = 16f;
    static readonly Color Hot = new Color(1f, 0.2f, 0.1f);
    static readonly Color White = new Color(1f, 0.9f, 0.82f);

    public float range = 8f;
    public float halfAngle = 50f;
    [Tooltip("Right up close it can't reach.")]
    public float safeRadius = 1.8f;
    public float windup = 1.1f;
    public float sweep = 1.3f;
    public float damage = 1f;

    public bool Busy => routine != null;

    private System.Func<Vector2> origin, eye;
    private GameObject owner;
    private Transform player;
    private Health playerHealth;
    private Coroutine routine;
    private SpriteRenderer wedge, edge, beam, beamGlow, drop, dropGlow;
    private Light2D endLight;

    static Sprite line;
    static readonly Dictionary<Vector3, Sprite> wedges = new Dictionary<Vector3, Sprite>();

    // a white bar with its pivot on the left middle, to stretch
    public static Sprite Line =>
        line != null ? line : (line = PixelArt.ToSprite(PixelArt.MakeTexture(4, 4, (x, y) => new Color32(255, 255, 255, 255)), 4f, new Vector2(0f, 0.5f), SpriteMeshType.FullRect));

    public static SonnyLaser Create(GameObject owner, System.Func<Vector2> origin, System.Func<Vector2> eye)
    {
        var laser = new GameObject($"{owner.name} Laser").AddComponent<SonnyLaser>();
        laser.owner = owner;
        laser.origin = origin;
        laser.eye = eye;
        laser.Build();
        return laser;
    }

    void Build()
    {
        wedge = Layer("Wedge", "FloorObject", 30);
        edge = Layer("Edge", "FloorObject", 32);
        beamGlow = Layer("Beam Glow", "FloorObject", 33);
        beam = Layer("Beam", "FloorObject", 34);
        dropGlow = Layer("Drop Glow", "Top", 2);
        drop = Layer("Drop", "Top", 3);
        endLight = new GameObject("Light").AddComponent<Light2D>();
        endLight.transform.SetParent(transform, false);
        endLight.lightType = Light2D.LightType.Point;
        endLight.color = Hot;
        endLight.pointLightOuterRadius = 2.6f;
        endLight.pointLightInnerRadius = 0.2f;
        endLight.intensity = 0f;
        Hide();
    }

    SpriteRenderer Layer(string childName, string sortingLayer, int order)
    {
        var layer = new GameObject(childName).AddComponent<SpriteRenderer>();
        layer.transform.SetParent(transform, false);
        layer.sprite = Line;
        layer.sortingLayerName = sortingLayer;
        layer.sortingOrder = order;
        if (CombatSprites.EffectMaterial != null) layer.sharedMaterial = CombatSprites.EffectMaterial;
        return layer;
    }

    public void Fire(Transform target)
    {
        if (target == null) return;
        player = target;
        if (playerHealth == null || playerHealth.transform != target) playerHealth = target.GetComponent<Health>();
        Cancel();
        routine = StartCoroutine(Run());
    }

    public void Cancel()
    {
        if (routine != null) StopCoroutine(routine);
        routine = null;
        Hide();
    }

    void Hide()
    {
        wedge.enabled = edge.enabled = beam.enabled = beamGlow.enabled = drop.enabled = dropGlow.enabled = false;
        endLight.intensity = 0f;
    }

    static Vector2 Feet(Transform who) => (Vector2)who.position - new Vector2(0f, DepthSort.FeetToCenter);

    IEnumerator Run()
    {
        Vector2 from = origin();
        Vector2 aim = Feet(player) - from;
        if (aim.sqrMagnitude < 0.01f) aim = Vector2.down;
        float middle = Mathf.Atan2(aim.y, aim.x) * Mathf.Rad2Deg;
        float side = Random.value < 0.5f ? -1f : 1f;
        float start = middle - side * halfAngle, end = middle + side * halfAngle;

        wedge.sprite = Wedge(range, halfAngle, safeRadius);
        wedge.transform.position = from;
        wedge.transform.rotation = Quaternion.Euler(0f, 0f, middle);
        wedge.transform.localScale = Vector3.one;
        wedge.enabled = edge.enabled = true;
        Vector2 startDir = Direction(start);
        Stretch(edge, from + startDir * safeRadius, startDir, range - safeRadius, 0.14f);
        Sfx.At("Sonny Laser Charge", from, 1f);

        for (float t = 0f; t < windup; t += Time.deltaTime)
        {
            float k = t / windup;
            float blink = Mathf.Sin(t * Mathf.Lerp(10f, 34f, k)) > 0f ? 1f : 0.55f;
            wedge.color = new Color(1f, 1f, 1f, Mathf.Lerp(0.35f, 0.85f, k) * blink);
            edge.color = new Color(White.r, White.g, White.b, Mathf.Lerp(0.4f, 1f, k) * blink);
            Vector2 top = eye();
            drop.enabled = Random.value < k;
            Stretch(drop, top, (from + startDir * safeRadius - top).normalized, Vector2.Distance(top, from + startDir * safeRadius), 0.05f + 0.06f * k);
            drop.color = new Color(Hot.r, Hot.g, Hot.b, 0.6f * k);
            yield return null;
        }
        wedge.enabled = edge.enabled = false;
        beam.enabled = beamGlow.enabled = drop.enabled = dropGlow.enabled = true;
        Sfx.At("Sonny Laser", from, 1f);
        CameraShake.ShakeAtLeast(0.15f);

        bool hit = false;
        float sparks = 0f;
        for (float t = 0f; t <= sweep; t += Time.deltaTime)
        {
            float angle = Mathf.Lerp(start, end, Mathf.SmoothStep(0f, 1f, t / sweep));
            Vector2 dir = Direction(angle);
            Vector2 near = from + dir * safeRadius;
            float length = Clip(near, dir, range - safeRadius);
            Vector2 far = near + dir * length;
            float flicker = Random.Range(0.85f, 1f);
            Stretch(beamGlow, near, dir, length, 0.75f * flicker);
            Stretch(beam, near, dir, length, 0.2f);
            beamGlow.color = new Color(Hot.r, Hot.g, Hot.b, 0.45f * flicker);
            beam.color = White;
            Vector2 top = eye();
            Stretch(dropGlow, top, (near - top).normalized, Vector2.Distance(top, near), 0.55f * flicker);
            Stretch(drop, top, (near - top).normalized, Vector2.Distance(top, near), 0.16f);
            dropGlow.color = new Color(Hot.r, Hot.g, Hot.b, 0.5f * flicker);
            drop.color = White;
            endLight.transform.position = far;
            endLight.intensity = 1.6f * flicker;

            sparks -= Time.deltaTime;
            if (sparks <= 0f)
            {
                sparks = 0.05f;
                HitEffects.Sparks(far, -dir, 2, 3.5f, 100f, White, Hot);
            }

            if (!hit && player != null && playerHealth != null && !playerHealth.IsDead)
            {
                Vector2 feet = Feet(player);
                Vector2 off = feet - near;
                float along = Vector2.Dot(off, dir);
                float across = Mathf.Abs(dir.x * off.y - dir.y * off.x);
                if (along > -0.2f && along < length + 0.3f && across < 0.5f)
                {
                    hit = true;
                    Vector2 push = new Vector2(-dir.y, dir.x) * side;
                    playerHealth.TakeDamage(new DamageInfo(damage, push, 1.4f, owner, feet));
                }
            }
            yield return null;
        }

        for (float t = 0f; t < 0.18f; t += Time.deltaTime)
        {
            float fade = 1f - t / 0.18f;
            beam.color = new Color(White.r, White.g, White.b, fade);
            drop.color = new Color(White.r, White.g, White.b, fade);
            beamGlow.color = new Color(Hot.r, Hot.g, Hot.b, 0.45f * fade);
            dropGlow.color = new Color(Hot.r, Hot.g, Hot.b, 0.5f * fade);
            endLight.intensity = 1.6f * fade;
            yield return null;
        }
        Hide();
        routine = null;
    }

    static Vector2 Direction(float degrees) => new Vector2(Mathf.Cos(degrees * Mathf.Deg2Rad), Mathf.Sin(degrees * Mathf.Deg2Rad));

    public static void Stretch(SpriteRenderer bar, Vector2 from, Vector2 dir, float length, float width)
    {
        bar.transform.position = new Vector3(from.x, from.y, bar.transform.position.z);
        bar.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
        bar.transform.localScale = new Vector3(Mathf.Max(0.01f, length), width, 1f);
    }

    // stops at walls
    float Clip(Vector2 from, Vector2 dir, float reach)
    {
        foreach (RaycastHit2D hit in Physics2D.RaycastAll(from, dir, reach))
        {
            if (Ignored(hit.collider, owner, player)) continue;
            return hit.distance;
        }
        return reach;
    }

    // what a beam or a charge goes through: people, robots, and sonny's own rig
    public static bool Ignored(Collider2D collider, GameObject owner, Transform player)
    {
        if (collider.isTrigger) return true;
        Transform t = collider.transform;
        if (player != null && t.IsChildOf(player)) return true;
        if (owner != null && t.IsChildOf(owner.transform)) return true;
        if (collider.GetComponentInParent<SonnyBox>() != null) return true;
        if (collider.GetComponentInParent<PlaceholderRobot>() != null) return true;
        return collider.GetComponentInParent<Health>() != null;
    }

    // the fan, pointing right, its tip on the pivot, with a hole up close
    static Sprite Wedge(float reach, float half, float inner)
    {
        var key = new Vector3(reach, half, inner);
        if (wedges.TryGetValue(key, out Sprite made) && made != null) return made;
        int r = Mathf.RoundToInt(reach * WedgePixelsPerUnit);
        int h = Mathf.CeilToInt(r * Mathf.Sin(half * Mathf.Deg2Rad)) + 1;
        float hole = inner * WedgePixelsPerUnit;
        Texture2D texture = PixelArt.MakeTexture(r + 1, h * 2 + 1, (x, y) =>
        {
            float dx = x, dy = y - h;
            float d = Mathf.Sqrt(dx * dx + dy * dy);
            float a = Mathf.Abs(Mathf.Atan2(dy, dx) * Mathf.Rad2Deg);
            if (d > r || d < hole || a > half) return default;
            bool rim = d > r - 2f || d < hole + 1.5f || (half - a) * Mathf.Deg2Rad * d < 1.5f;
            if (rim) return new Color32(255, 110, 80, 235);
            return new Color32(255, 60, 40, (byte)((int)(d / 6f) % 2 == 0 ? 80 : 50));
        });
        made = PixelArt.ToSprite(texture, WedgePixelsPerUnit, new Vector2(0.5f / (r + 1), 0.5f), SpriteMeshType.FullRect);
        wedges[key] = made;
        return made;
    }
}
