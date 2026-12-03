using TMPro;
using UnityEngine;

// Displays the resource counters used by the MainGame canvas.
public class HudController : MonoBehaviour
{
    [SerializeField] private TMP_Text moneyCount;
    [SerializeField] private TMP_Text residentCount;
    [SerializeField] private TMP_Text electricityCount;
    [SerializeField] private TMP_Text waterCount;

    private readonly float[] columnWidths = { 0.24f, 0.24f, 0.16f, 0.36f };
    private TMP_Text[] counters;
    private RectTransform bar;
    private float lastWidth = -1f;
    private PlayerInfo playerInfo;

    private void Start()
    {
        playerInfo = PlayerInfo.Instance;
        counters = new[] { waterCount, electricityCount, residentCount, moneyCount };
        if (waterCount != null && waterCount.transform.parent != null)
            bar = waterCount.transform.parent.parent as RectTransform;
        LayoutCounters();
    }

    private void LateUpdate()
    {
        if (bar != null && !Mathf.Approximately(lastWidth, bar.rect.width))
            LayoutCounters();
    }

    private void LayoutCounters()
    {
        if (bar == null || counters == null || bar.rect.width <= 0f) return;
        lastWidth = bar.rect.width;
        float x = 0f;
        float padding = Mathf.Max(4f, lastWidth * 0.01f);
        // The source canvas scales the bar differently on each axis.
        float aspect = Mathf.Abs(bar.lossyScale.y) > 0.0001f
            ? Mathf.Abs(bar.lossyScale.x / bar.lossyScale.y) : 1f;
        float iconSize = Mathf.Min(42f, lastWidth * 0.055f, bar.rect.height * 0.85f / Mathf.Max(aspect, 0.0001f));
        for (int i = 0; i < counters.Length; i++)
        {
            TMP_Text counter = counters[i];
            if (counter == null || !(counter.transform.parent is RectTransform icon) || icon.parent != bar)
            {
                x += lastWidth * columnWidths[i];
                continue;
            }
            float width = lastWidth * columnWidths[i];
            icon.anchorMin = icon.anchorMax = new Vector2(0f, 0.5f);
            icon.pivot = new Vector2(0.5f, 0.5f);
            icon.sizeDelta = new Vector2(iconSize, iconSize);
            icon.localScale = new Vector3(1f, aspect, 1f);
            icon.anchoredPosition = new Vector2(x + padding + iconSize * 0.5f, 0f);

            RectTransform label = counter.rectTransform;
            label.anchorMin = label.anchorMax = new Vector2(0.5f, 0.5f);
            label.pivot = new Vector2(0f, 0.5f);
            label.localScale = Vector3.one;
            label.anchoredPosition = new Vector2(iconSize * 0.5f + padding, 0f);
            label.sizeDelta = new Vector2(Mathf.Max(1f, width - iconSize - padding * 3f), iconSize);
            counter.enableAutoSizing = true;
            counter.fontSizeMin = 10f;
            counter.fontSizeMax = 30f;
            counter.enableWordWrapping = false;
            counter.overflowMode = TextOverflowModes.Ellipsis;
            x += width;
        }
    }

    private void Update()
    {
        if (playerInfo == null) return;
        if (moneyCount != null) moneyCount.text = playerInfo.FormattedMoney + " $";
        if (residentCount != null) residentCount.text = playerInfo.getPopulation.ToString();
        if (electricityCount != null) electricityCount.text = playerInfo.getElectricityUsed + " / " + playerInfo.getElectricity;
        if (waterCount != null) waterCount.text = playerInfo.getWaterUsed + " / " + playerInfo.getWater;
    }
}
