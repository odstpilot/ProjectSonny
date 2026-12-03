using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// the flare's white-out
public class EndScreen : MonoBehaviour
{
    const int SortingOrder = 125;

    static EndScreen instance;

    private RawImage white;

    public static EndScreen Get()
    {
        if (instance == null)
        {
            instance = new GameObject("End Screen", typeof(RectTransform)).AddComponent<EndScreen>();
            instance.Build();
        }
        return instance;
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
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

        white = Cover("White", new Color(1f, 0.97f, 0.9f, 0f));
    }

    RawImage Cover(string coverName, Color color)
    {
        RawImage cover = GameUI.Fill(GameUI.NewRect(coverName, transform)).gameObject.AddComponent<RawImage>();
        cover.texture = Texture2D.whiteTexture;
        cover.color = color;
        cover.raycastTarget = false;
        cover.enabled = false;
        return cover;
    }

    public IEnumerator White(float alpha, float seconds)
    {
        white.enabled = true;
        float from = white.color.a;
        for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
        {
            SetAlpha(white, Mathf.Lerp(from, alpha, t / seconds));
            yield return null;
        }
        SetAlpha(white, alpha);
        white.enabled = alpha > 0f;
    }

    static void SetAlpha(RawImage image, float alpha)
    {
        Color c = image.color;
        image.color = new Color(c.r, c.g, c.b, alpha);
    }
}
