using HouseFlippin.Core;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Three stars in a row, gold for earned and faint for not (the fonts have no star character). The earned
/// count is also given as text for anyone who can't tell the stars apart (<see cref="StageStars.Describe"/>).
/// </summary>
public sealed class StarRow : MonoBehaviour
{
    private static readonly Color Earned = new Color(1f, 0.82f, 0.2f);
    private static readonly Color Missing = new Color(1f, 1f, 1f, 0.18f);

    private Image[] stars;

    public static StarRow Create(Transform parent, float starSize)
    {
        var go = new GameObject("Stars", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rect = (RectTransform)go.transform;
        rect.sizeDelta = new Vector2(starSize * StageStars.Max + starSize * 0.2f * (StageStars.Max - 1), starSize);
        var layout = go.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = starSize * 0.2f;
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = layout.childControlHeight = false;
        layout.childForceExpandWidth = layout.childForceExpandHeight = false;
        var element = go.AddComponent<LayoutElement>();
        element.preferredHeight = starSize;
        element.preferredWidth = rect.sizeDelta.x;

        var row = go.AddComponent<StarRow>();
        row.stars = new Image[StageStars.Max];
        for (int i = 0; i < row.stars.Length; i++)
        {
            var star = new GameObject("Star " + (i + 1), typeof(RectTransform), typeof(Image));
            star.transform.SetParent(go.transform, false);
            ((RectTransform)star.transform).sizeDelta = new Vector2(starSize, starSize);
            var image = star.GetComponent<Image>();
            image.sprite = ProceduralSprites.Star;
            image.preserveAspect = true;
            image.raycastTarget = false;
            row.stars[i] = image;
        }
        row.Set(0);
        return row;
    }

    public void Set(int earned)
    {
        for (int i = 0; i < stars.Length; i++) stars[i].color = i < earned ? Earned : Missing;
    }
}
