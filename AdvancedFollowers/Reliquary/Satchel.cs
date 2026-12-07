using System;
using System.Collections.Generic;
using AdvancedFollowers.Lexicon;
using AdvancedFollowers.Roster;
using TMPro;
using Unity.Entities;
using UnityEngine;
using UnityEngine.UI;

namespace AdvancedFollowers.Reliquary;

public sealed partial class Satchel
{
    private const int BagCols = 4;
    private const int BagRows = 4;
    private const int BagPerPage = BagCols * BagRows;

    private static readonly Color GoldHighlight = new(0.88f, 0.71f, 0.37f, 0.98f);

    private sealed class BagNode
    {
        public GameObject Root = null!;
        public RectTransform Rect = null!;
        public Image Border = null!;
        public Image Icon = null!;
        public TextMeshProUGUI TagLbl = null!;
        public TextMeshProUGUI LvLbl = null!;
        public TextMeshProUGUI NameLbl = null!;
        public Image DurFill = null!;
        public HudBagItemView? Bound;
    }

    private readonly Func<bool> _isActiveTab;
    private readonly BagNode[] _bagNodes = new BagNode[BagPerPage];
    private readonly Image[] _filterBtns = new Image[5];
    private readonly List<HudBagItemView> _filteredBag = new(32);

    private TextMeshProUGUI _bagPageTxt = null!;
    private TextMeshProUGUI _bagEmptyTxt = null!;
    private TextMeshProUGUI _hoverTitleTxt = null!;
    private TextMeshProUGUI _hoverStatsTxt = null!;
    private TextMeshProUGUI _hoverActionTxt = null!;

    private HudSnapshotDocument _lastSnap = new();
    private World? _clientWorld;
    private int _activeFilter;
    private int _bagPage;

    public Satchel(Transform parent, Func<bool> isActiveTab)
    {
        _isActiveTab = isActiveTab;
        Build(parent);
    }

    // BUILD_BAG_PANE
    private void Build(Transform parent)
    {
        var paneRim = Artistry.CreatePanel("BagPane", parent, Artistry.FrameSprite, Artistry.BorderMuted, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(386f, -44f), new Vector2(-386f, -44f));
        var pane = Artistry.CreatePanel("Inner", paneRim.transform, Artistry.InnerSprite, Artistry.SurfaceAltar, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-4f, -4f));
        Artistry.CreatePanel("Trim", pane.transform, Artistry.PillSprite, Artistry.CrimsonTrim, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -1f), new Vector2(-6f, 2.5f));

        var title = Artistry.CreateLabel("Title", pane.transform, Phrases.InvBagTitle, 12.8f, Artistry.TextRoyalGold, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        title.rectTransform.anchorMin = new Vector2(0f, 1f); title.rectTransform.anchorMax = new Vector2(0f, 1f); title.rectTransform.pivot = new Vector2(0f, 1f);
        title.rectTransform.anchoredPosition = new Vector2(12f, -8f); title.rectTransform.sizeDelta = new Vector2(380f, 22f);

        string[] fLabels = { Phrases.InvFilterAll, Phrases.InvFilterWeapon, Phrases.InvFilterArmor, Phrases.InvFilterRing, Phrases.InvFilterOther };
        for (int f = 0; f < 5; f++)
        {
            int fIdx = f;
            var rim = Artistry.CreatePanel($"FilterRim_{f}", pane.transform, Artistry.FrameSprite, Artistry.BorderMuted, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(12f + f * 106f, -35f), new Vector2(101f, 25f));
            var fb = Artistry.CreatePanel($"Filter_{f}", rim.transform, Artistry.PillSprite, Artistry.SlateButton, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-4f, -4f));
            _filterBtns[f] = fb;
            Artistry.CreateLabel("Txt", fb.transform, fLabels[f], 10.2f, Artistry.TextBright, TextAlignmentOptions.Center, FontStyles.Bold);
            Keybinds.RegisterButton(rim.rectTransform, fb, () => _isActiveTab() && !_cargoMode,
                () => _activeFilter == fIdx ? Artistry.EmeraldButton : Artistry.SlateButton,
                () => Artistry.SurfaceHover,
                () => { _activeFilter = fIdx; _bagPage = 0; });
        }

        BuildPaginationControls(pane.transform);
        BuildCargoControls(pane.transform, title);

        _bagEmptyTxt = Artistry.CreateLabel("EmptyHint", pane.transform, Phrases.InvBagEmptyAll, 11.8f, Artistry.TextSoft, TextAlignmentOptions.Center, FontStyles.Normal, true);
        SetTopStretch(_bagEmptyTxt.rectTransform, 24f, -148f, -48f, 90f);

        for (int i = 0; i < BagPerPage; i++)
        {
            int col = i % BagCols, row = i / BagCols;
            _bagNodes[i] = BuildBagNode(pane.transform, i, new Vector2(12f + col * 132f, -68f - row * 71f));
        }

        var hoverRim = Artistry.CreatePanel("HoverRim", pane.transform, Artistry.FrameSprite, Artistry.BorderMuted, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 8f), new Vector2(-22f, 94f));
        var hoverCard = Artistry.CreatePanel("HoverCard", hoverRim.transform, Artistry.InnerSprite, Artistry.SurfaceCard, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-4f, -4f));

        _hoverTitleTxt = Artistry.CreateLabel("HTitle", hoverCard.transform, Phrases.InvHintClickEquip, 11.8f, Artistry.TextRoyalGold, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        SetTopStretch(_hoverTitleTxt.rectTransform, 10f, -6f, -20f, 20f);

        _hoverStatsTxt = Artistry.CreateLabel("HStats", hoverCard.transform, string.Empty, 10.4f, Artistry.TextBright, TextAlignmentOptions.TopLeft, FontStyles.Normal, true);
        SetTopStretch(_hoverStatsTxt.rectTransform, 10f, -28f, -20f, 36f);

        _hoverActionTxt = Artistry.CreateLabel("HAction", hoverCard.transform, string.Empty, 10.2f, Artistry.TextSoulCyan, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        _hoverActionTxt.rectTransform.anchorMin = new Vector2(0f, 0f); _hoverActionTxt.rectTransform.anchorMax = new Vector2(1f, 0f); _hoverActionTxt.rectTransform.pivot = new Vector2(0f, 0f);
        _hoverActionTxt.rectTransform.anchoredPosition = new Vector2(10f, 4f); _hoverActionTxt.rectTransform.sizeDelta = new Vector2(-20f, 18f);
    }

    private void BuildPaginationControls(Transform parent)
    {
        var prevBtn = Artistry.CreatePanel("PrevPage", parent, Artistry.PillSprite, Artistry.SlateButton, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-106f, -8f), new Vector2(26f, 22f));
        Artistry.CreateLabel("Txt", prevBtn.transform, "<", 11.5f, Artistry.TextBright, TextAlignmentOptions.Center, FontStyles.Bold);
        Keybinds.RegisterButton(prevBtn.rectTransform, prevBtn, _isActiveTab, () => Artistry.SlateButton, () => Artistry.SurfaceHover, () => { if (_bagPage > 0) _bagPage--; });

        _bagPageTxt = Artistry.CreateLabel("PageLbl", parent, "1 / 1", 10.6f, Artistry.TextSoft, TextAlignmentOptions.Center, FontStyles.Bold);
        _bagPageTxt.rectTransform.anchorMin = new Vector2(1f, 1f); _bagPageTxt.rectTransform.anchorMax = new Vector2(1f, 1f); _bagPageTxt.rectTransform.pivot = new Vector2(1f, 1f);
        _bagPageTxt.rectTransform.anchoredPosition = new Vector2(-40f, -8f); _bagPageTxt.rectTransform.sizeDelta = new Vector2(62f, 22f);

        var nextBtn = Artistry.CreatePanel("NextPage", parent, Artistry.PillSprite, Artistry.SlateButton, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-10f, -8f), new Vector2(26f, 22f));
        Artistry.CreateLabel("Txt", nextBtn.transform, ">", 11.5f, Artistry.TextBright, TextAlignmentOptions.Center, FontStyles.Bold);
        Keybinds.RegisterButton(nextBtn.rectTransform, nextBtn, _isActiveTab, () => Artistry.SlateButton, () => Artistry.SurfaceHover, () =>
        {
            int maxPage = Math.Max(0, (_filteredBag.Count - 1) / BagPerPage);
            if (_bagPage < maxPage) _bagPage++;
        });
    }

    private BagNode BuildBagNode(Transform parent, int index, Vector2 pos)
    {
        var border = Artistry.CreatePanel($"Bag_{index}", parent, Artistry.FrameSprite, Artistry.BorderMuted, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), pos, new Vector2(126f, 66f));
        var inner = Artistry.CreatePanel("Inner", border.transform, Artistry.InnerSprite, Artistry.SurfaceSlot, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-4f, -4f));

        var icon = Artistry.CreatePanel("Icon", inner.transform, Artistry.InnerSprite, Color.white, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(5f, -5f), new Vector2(36f, 36f));
        icon.preserveAspect = true;

        var tag = Artistry.CreateLabel("Tag", inner.transform, string.Empty, 9.0f, Artistry.TextSoft, TextAlignmentOptions.TopRight, FontStyles.Bold);
        tag.rectTransform.anchorMin = new Vector2(1f, 1f); tag.rectTransform.anchorMax = new Vector2(1f, 1f); tag.rectTransform.pivot = new Vector2(1f, 1f);
        tag.rectTransform.anchoredPosition = new Vector2(-5f, -4f); tag.rectTransform.sizeDelta = new Vector2(68f, 14f);

        var lv = Artistry.CreateLabel("Lv", inner.transform, string.Empty, 10.0f, Artistry.TextRoyalGold, TextAlignmentOptions.TopRight, FontStyles.Bold);
        lv.rectTransform.anchorMin = new Vector2(1f, 1f); lv.rectTransform.anchorMax = new Vector2(1f, 1f); lv.rectTransform.pivot = new Vector2(1f, 1f);
        lv.rectTransform.anchoredPosition = new Vector2(-5f, -19f); lv.rectTransform.sizeDelta = new Vector2(74f, 16f);

        var name = Artistry.CreateLabel("Name", inner.transform, string.Empty, 9.6f, Artistry.TextBright, TextAlignmentOptions.BottomLeft, FontStyles.Bold, false);
        name.enableWordWrapping = false; name.overflowMode = TextOverflowModes.Ellipsis;
        name.rectTransform.anchorMin = new Vector2(0f, 0f); name.rectTransform.anchorMax = new Vector2(1f, 0f); name.rectTransform.pivot = new Vector2(0.5f, 0f);
        name.rectTransform.anchoredPosition = new Vector2(0f, 6f); name.rectTransform.sizeDelta = new Vector2(-10f, 15f);

        var durTrack = Artistry.CreatePanel("DurTrack", inner.transform, Artistry.InnerSprite, Artistry.BarTrack, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 1.5f), new Vector2(-8f, 3f));
        var durFill = Artistry.CreatePanel("DurFill", durTrack.transform, Artistry.InnerSprite, Artistry.BarHpFill, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero);

        var node = new BagNode { Root = border.gameObject, Rect = border.rectTransform, Border = border, Icon = icon, TagLbl = tag, LvLbl = lv, NameLbl = name, DurFill = durFill };
        Keybinds.RegisterButton(border.rectTransform, border, () => _isActiveTab() && node.Root.activeSelf && node.Bound != null,
            () => node.Bound != null ? (node.Bound.IsBroken ? Artistry.CrimsonButton : (node.Bound.IsLegendary ? GoldHighlight : Artistry.BorderMuted)) : Artistry.BorderMuted,
            () => Artistry.BorderSelected,
            () => OnClickBagItem(node));
        return node;
    }

    // REFRESH_AND_INSPECT
    public void Refresh(HudSnapshotDocument snap, World? clientWorld)
    {
        _lastSnap = snap;
        _clientWorld = clientWorld;
        for (int f = 0; f < 5; f++)
            _filterBtns[f].color = _activeFilter == f ? Artistry.EmeraldButton : Artistry.SlateButton;

        _filteredBag.Clear();
        if (!PopulateCargo())
            for (int i = 0; i < snap.BagItems.Count; i++)
                if (MatchesFilter(snap.BagItems[i].TargetSlot, _activeFilter))
                    _filteredBag.Add(snap.BagItems[i]);

        int totalPages = Math.Max(1, (_filteredBag.Count + BagPerPage - 1) / BagPerPage);
        _bagPage = Math.Clamp(_bagPage, 0, totalPages - 1);
        _bagPageTxt.text = $"{_bagPage + 1} / {totalPages}";
        _bagEmptyTxt.text = _cargoMode ? Locale.Get("Bu ruhun görev çantası boş. Görevden gelen eşyalar burada birikir.") :
            _activeFilter == 0 ? Phrases.InvBagEmptyAll : Phrases.InvBagEmptyFiltered;
        _bagEmptyTxt.gameObject.SetActive(_filteredBag.Count == 0);

        int offset = _bagPage * BagPerPage;
        for (int i = 0; i < BagPerPage; i++)
        {
            int idx = offset + i;
            var node = _bagNodes[i];
            if (idx >= _filteredBag.Count) { node.Bound = null; node.Root.SetActive(false); continue; }

            var b = _filteredBag[idx];
            node.Bound = b;
            node.Root.SetActive(true);
            var sp = Artistry.ResolveItemSprite(clientWorld, b.PrefabGuid);
            node.Icon.sprite = Artistry.IsUnityAlive(sp) ? sp : Artistry.InnerSprite;
            node.Icon.color = b.IsBroken ? new Color(1f, 0.45f, 0.45f, 0.7f) : (Artistry.IsUnityAlive(sp) ? Color.white : new Color(0.62f, 0.48f, 0.28f, 0.65f));
            node.TagLbl.text = b.IsCargo ? (b.IsCargoPending ? Locale.Get("BEKLEYEN") : Locale.Get("GANİMET")) : SpiritRecord.GetEquipSlotShortTag(b.TargetSlot);
            node.LvLbl.text = b.IsCargo ? $"×{b.CargoAmount}" : b.GearLevel > 0.1f ? $"K.{b.GearLevel:0.#}" : string.Empty;
            node.DurFill.transform.parent.gameObject.SetActive(!b.IsCargo);
            node.NameLbl.text = b.DisplayName;
            float r = Math.Clamp(b.DurabilityPercent / 100f, 0f, 1f);
            node.DurFill.rectTransform.anchorMax = new Vector2(r, 1f);
            node.DurFill.color = b.IsBroken ? Artistry.TextDanger : (r > 0.45f ? Artistry.BarHpFill : Artistry.TextRoyalGold);
            Artistry.ApplySprite(node.Border, Host.GetSlotFrameSprite(b.IsLegendary));
            node.Border.color = b.IsBroken ? Artistry.CrimsonButton : (b.IsLegendary ? GoldHighlight : Artistry.BorderMuted);
        }
    }

    public bool TryUpdateBagHover(Vector2 mp)
    {
        for (int i = 0; i < BagPerPage; i++)
        {
            var b = _bagNodes[i];
            if (b.Root.activeSelf && b.Bound != null && Keybinds.IsPointInsideRect(b.Rect, mp))
            {
                if (b.Bound.IsCargo)
                {
                    ShowHover($"{b.Bound.DisplayName} ×{b.Bound.CargoAmount}", b.Bound.StatSummary,
                        b.Bound.IsCargoPending ? Locale.Get("Aktarım belirsiz; otomatik tekrar kapalı.") : Locale.Get("Almak için tıkla; sığmayan eşyalar çantada kalır."));
                    return true;
                }
                string durTxt = string.Format(Phrases.Turkish, Phrases.InvDurabilityLabel, b.Bound.DurabilityPercent);
                ShowHover(string.Format(global::AdvancedFollowers.Locale.Culture, global::AdvancedFollowers.Locale.Get("{0}  ({1} · Kademe {2:0.#})"), (object)(b.Bound.DisplayName), (object)(SpiritRecord.GetEquipSlotLabel(b.Bound.TargetSlot)), (object)(b.Bound.GearLevel)),
                    string.IsNullOrWhiteSpace(b.Bound.StatSummary) ? durTxt : $"{b.Bound.StatSummary}  ·  {durTxt}",
                    b.Bound.IsBroken ? Phrases.InvHintBroken : BuildSwapComparisonHint(b.Bound));
                return true;
            }
        }
        return false;
    }

    public void ShowHover(string title, string stats, string action)
    {
        _hoverTitleTxt.text = title;
        _hoverStatsTxt.text = stats;
        _hoverActionTxt.text = action;
    }

    private string BuildSwapComparisonHint(HudBagItemView bagItem)
    {
        int spIdx = _lastSnap.SelectedSlotIndex;
        if (spIdx >= 0 && spIdx < _lastSnap.Spirits.Count)
        {
            var sp = _lastSnap.Spirits[spIdx];
            for (int k = 0; k < sp.Equipment.Count; k++)
            {
                if (sp.Equipment[k].Slot == bagItem.TargetSlot)
                {
                    float diff = bagItem.GearLevel - sp.Equipment[k].GearLevel;
                    string sign = diff >= 0f ? "+" : string.Empty;
                    string swapTarget = string.Format(global::AdvancedFollowers.Locale.Culture, global::AdvancedFollowers.Locale.Get("{0} ({1}{2:0.#} Kademe)"), (object)(sp.Equipment[k].DisplayName), (object)(sign), (object)(diff));
                    return string.Format(Phrases.Turkish, Phrases.InvHintClickSwap, swapTarget);
                }
            }
        }
        return Phrases.InvHintClickEquip;
    }

    private void OnClickBagItem(BagNode node)
    {
        int spIdx = _lastSnap.SelectedSlotIndex;
        var w = _clientWorld;
        if (node.Bound?.IsCargo == true)
        {
            if (!node.Bound.IsCargoPending) SendCargoAction(node.Bound.CargoPrefab);
            return;
        }
        if (w != null && node.Bound != null && !node.Bound.IsBroken && spIdx >= 0 && spIdx < _lastSnap.Spirits.Count)
            Keybinds.SendServerAction(w, $"equip {spIdx + 1} {node.Bound.BagSlotIndex} {node.Bound.PrefabGuid}");
    }

    private static bool MatchesFilter(SpiritEquipSlot slot, int filter) => filter switch
    {
        1 => slot == SpiritEquipSlot.Weapon,
        2 => slot is SpiritEquipSlot.Chest or SpiritEquipSlot.Legs or SpiritEquipSlot.Footgear or SpiritEquipSlot.Gloves,
        3 => slot == SpiritEquipSlot.MagicSource,
        4 => slot is SpiritEquipSlot.Cloak or SpiritEquipSlot.Headgear,
        _ => true
    };

    private static void SetTopStretch(RectTransform rt, float x, float y, float wDelta, float h)
    {
        rt.anchorMin = new Vector2(0f, 1f); rt.anchorMax = new Vector2(1f, 1f); rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(x, y); rt.sizeDelta = new Vector2(wDelta, h);
    }
}
