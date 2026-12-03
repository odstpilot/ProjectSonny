using UnityEngine;

// what the player is holding
[RequireComponent(typeof(PlayerController), typeof(MeleeCombat), typeof(RangedCombat))]
public class PlayerCombat : MonoBehaviour
{
    [Tooltip("In hand when the scene starts. Leave empty to start unarmed.")]
    public WeaponData startingWeapon;

    [Tooltip("Where attacks come from, relative to the player's pivot, in world units.")]
    public Vector2 aimOffset = new Vector2(0f, -0.1f);
    [Tooltip("Where the player's hand is for each direction and frame, so melee weapons sit in it.")]
    public HandPositions hand;

    public event System.Action<WeaponData> WeaponChanged;

    public WeaponData CurrentWeapon { get; private set; }
    public bool IsArmed => CurrentWeapon != null;
    public bool IsBusy => melee.IsBusy || ranged.IsBusy;

    public PlayerController Controller { get; private set; }
    public WeaponVisual Visual { get; private set; }
    public Vector2 AttackOrigin => (Vector2)transform.position + aimOffset;

    private MeleeCombat melee;
    private RangedCombat ranged;
    private bool hasEquipped;
    private SpriteRenderer barBack, barFill;
    private float barShown;

    public MeleeCombat Melee => melee;
    public RangedCombat Ranged => ranged;

    void Awake()
    {
        Initialize();
    }

    void Start()
    {
        if (!hasEquipped)
            Equip(startingWeapon);
    }

    public void Equip(WeaponData weapon)
    {
        Initialize();
        if (hasEquipped && weapon == CurrentWeapon) return;

        hasEquipped = true;
        CurrentWeapon = weapon;

        melee.enabled = false;
        ranged.enabled = false;
        melee.Weapon = weapon as MeleeWeaponData;
        ranged.Weapon = weapon as RangedWeaponData;
        melee.enabled = melee.Weapon != null;
        ranged.enabled = ranged.Weapon != null;

        Visual.Equip(weapon);
        Controller.heldWeaponType = weapon != null ? weapon.Type : WeaponType.None;
        WeaponChanged?.Invoke(weapon);
    }

    public void Unequip()
    {
        Equip(null);
    }

    // how long till the swing or the emp is ready again, as a little bar under the player's feet
    public float Readiness => CurrentWeapon is MeleeWeaponData ? melee.Readiness
        : CurrentWeapon is EmpWeaponData emp ? ranged.Readiness(emp) : 1f;

    void LateUpdate()
    {
        const float Width = 0.7f, Height = 0.07f;
        if (barBack == null)
        {
            barBack = BarPart("Cooldown", Color.black, 30);
            barFill = BarPart("Cooldown Fill", Color.white, 31);
        }
        float ready = Readiness;
        bool hidden = !Controller.enabled || Locker.IsPlayerHidden || VentNetwork.IsPlayerInside;
        barShown = ready < 1f && !hidden ? 1f : Mathf.MoveTowards(barShown, 0f, Time.deltaTime * 3f);
        bool on = barShown > 0.01f && !hidden;
        barBack.enabled = barFill.enabled = on;
        if (!on) return;

        Vector3 under = transform.position - new Vector3(0f, DepthSort.FeetToCenter + 0.2f, 0f);
        barBack.transform.position = under;
        barBack.transform.localScale = new Vector3(Width + 0.04f, Height + 0.04f, 1f);
        barFill.transform.position = under + new Vector3(-Width * 0.5f * (1f - ready), 0f, 0f);
        barFill.transform.localScale = new Vector3(Width * ready, Height, 1f);
        Color tint = ready >= 1f ? new Color(0.55f, 1f, 0.6f) : CurrentWeapon is EmpWeaponData ? new Color(0.45f, 0.82f, 1f) : new Color(1f, 0.75f, 0.35f);
        barFill.color = new Color(tint.r, tint.g, tint.b, barShown);
        barBack.color = new Color(0f, 0f, 0f, 0.6f * barShown);
    }

    SpriteRenderer BarPart(string partName, Color color, int order)
    {
        var part = new GameObject(partName).AddComponent<SpriteRenderer>();
        part.sprite = CombatSprites.Square;
        part.color = color;
        part.sortingLayerName = "Top";
        part.sortingOrder = order;
        part.enabled = false;
        return part;
    }

    void OnDisable()
    {
        if (barBack != null) barBack.enabled = false;
        if (barFill != null) barFill.enabled = false;
        barShown = 0f;
    }

    void OnDestroy()
    {
        if (barBack != null) Destroy(barBack.gameObject);
        if (barFill != null) Destroy(barFill.gameObject);
    }

    void Initialize()
    {
        if (Controller != null) return;

        Controller = GetComponent<PlayerController>();
        melee = GetComponent<MeleeCombat>();
        ranged = GetComponent<RangedCombat>();
        Visual = WeaponVisual.Create(transform, aimOffset, GetComponent<SpriteRenderer>(), hand);
    }
}
