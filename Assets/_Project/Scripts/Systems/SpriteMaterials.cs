using UnityEngine;

// builds don't give code-made sprites urp's lit material, so they'd draw fullbright
public static class SpriteMaterials
{
    static Material lit;

    public static Material Lit
    {
        get
        {
            if (lit == null) lit = Resources.Load<Material>("SpriteLit");
            return lit;
        }
    }

    public static SpriteRenderer AddSprite(this GameObject owner)
    {
        var sprite = owner.AddComponent<SpriteRenderer>();
        if (Lit != null) sprite.sharedMaterial = Lit;
        return sprite;
    }
}
