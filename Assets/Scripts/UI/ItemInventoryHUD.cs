using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class ItemInventoryHUD : MonoBehaviour
{
    [Serializable]
    struct ItemIcon
    {
        public ItemId id;
        public Sprite sprite;
    }

    [Header("Frames")]
    [SerializeField] GameObject frame2;
    [SerializeField] GameObject frame3;

    [Header("Slot Icons")]
    [SerializeField] Image[] icons2 = new Image[2];
    [SerializeField] Image[] icons3 = new Image[3];

    [Header("Selection Highlights (optional)")]
    [SerializeField] GameObject[] highlights2 = new GameObject[2];
    [SerializeField] GameObject[] highlights3 = new GameObject[3];

    [Header("Icons")]
    [SerializeField] ItemIcon[] itemIcons;

    Dictionary<ItemId, Sprite> iconLookup;

    void Awake()
    {
        iconLookup = new Dictionary<ItemId, Sprite>(itemIcons.Length);
        foreach (ItemIcon entry in itemIcons)
        {
            if (entry.sprite == null) continue;
            iconLookup[entry.id] = entry.sprite;
        }
    }

    void OnEnable()
    {
        if (ItemInventory.Instance != null)
            ItemInventory.Instance.OnChanged += Refresh;
        if (RelicManager.Instance != null)
            RelicManager.Instance.OnChanged += Refresh;
        Refresh();
    }

    void OnDisable()
    {
        if (ItemInventory.Instance != null)
            ItemInventory.Instance.OnChanged -= Refresh;
        if (RelicManager.Instance != null)
            RelicManager.Instance.OnChanged -= Refresh;
    }

    void Start()
    {
        // Managers may awaken after this HUD; rebind once scenes settle.
        if (ItemInventory.Instance != null)
        {
            ItemInventory.Instance.OnChanged -= Refresh;
            ItemInventory.Instance.OnChanged += Refresh;
        }
        if (RelicManager.Instance != null)
        {
            RelicManager.Instance.OnChanged -= Refresh;
            RelicManager.Instance.OnChanged += Refresh;
        }
        Refresh();
    }

    public void Refresh()
    {
        ItemInventory inventory = ItemInventory.Instance;
        int capacity = inventory != null ? inventory.Capacity : 2;
        bool useThree = capacity >= 3;

        if (frame2 != null) frame2.SetActive(!useThree);
        if (frame3 != null) frame3.SetActive(useThree);

        Image[] icons = useThree ? icons3 : icons2;
        GameObject[] highlights = useThree ? highlights3 : highlights2;
        Image[] inactive = useThree ? icons2 : icons3;
        GameObject[] inactiveHighlights = useThree ? highlights2 : highlights3;

        // Clear inactive frame first. If icons2/icons3 accidentally share the same
        // Image refs, clearing after populate would wipe the sprites you just set.
        ClearFrame(inactive, inactiveHighlights);

        int selected = inventory != null ? inventory.SelectedIndex : 0;
        for (int i = 0; i < icons.Length; i++)
        {
            Image icon = icons[i];
            if (icon == null) continue;

            ItemId? item = inventory != null ? inventory.GetSlot(i) : null;
            if (item.HasValue && iconLookup.TryGetValue(item.Value, out Sprite sprite))
                ShowIcon(icon, sprite);
            else
                HideIcon(icon);

            if (highlights != null && i < highlights.Length && highlights[i] != null)
                highlights[i].SetActive(item.HasValue && i == selected);
        }
    }

    static void ShowIcon(Image icon, Sprite sprite)
    {
        icon.sprite = sprite;
        Color c = icon.color;
        c.a = 1f;
        icon.color = c;
        icon.enabled = true;
        icon.gameObject.SetActive(true);
    }

    static void HideIcon(Image icon)
    {
        icon.sprite = null;
        icon.enabled = false;
        // Prefer disabling the component; only deactivate if this GO is icon-only.
        // Keep GameObject active so layout/anchors stay stable — parent frame handles visibility.
    }

    static void ClearFrame(Image[] icons, GameObject[] highlights)
    {
        if (icons == null) return;
        for (int i = 0; i < icons.Length; i++)
        {
            if (icons[i] != null)
                HideIcon(icons[i]);
            if (highlights != null && i < highlights.Length && highlights[i] != null)
                highlights[i].SetActive(false);
        }
    }
}
