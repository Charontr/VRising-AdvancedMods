using System;
using System.Text;
using AdvancedFollowers.Lexicon;
using AdvancedFollowers.Roster;
using TMPro;
using Unity.Entities;
using UnityEngine;
using UnityEngine.UI;

namespace AdvancedFollowers.Reliquary;

public sealed class Wardrobe
{
    private const int MaxSlots = 5;
    private static readonly Color GoldHighlight = new(0.88f, 0.71f, 0.37f, 0.98f);

    private static readonly SpiritEquipSlot[] SlotOrder =
    {
        SpiritEquipSlot.Headgear, SpiritEquipSlot.Chest, SpiritEquipSlot.Legs, SpiritEquipSlot.Footgear,
        SpiritEquipSlot.Cloak, SpiritEquipSlot.Gloves, SpiritEquipSlot.Weapon, SpiritEquipSlot.MagicSource
    };

    private static readonly Vector2[] PaperdollPos =
    {
        new(-124f, -42f), new(-124f, -106f), new(-124f, -170f), new(-124f, -234f),
        new(124f, -42f), new(124f, -106f), new(124f, -170f), new(124f, -234f)
    };

    private sealed class EquipNode
    {
        public SpiritEquipSlot Slot;
        public RectTransform Rect = null!;
        public Image Border = null!;
        public Image Icon = null!;
        public TextMeshProUGUI LvLbl = null!;
        public Image DurFill = null!;
        public HudEquippedItemView? Bound;
    }

    private readonly Func<bool> _isActiveTab;

    public GameObject RootObject { get; private set; } = null!;
    private readonly Image[] _spiritTabRims = new Image[MaxSlots];
    private readonly Image[] _spiritTabs = new Image[MaxSlots];
    private readonly TextMeshProUGUI[] _spiritTabTxt = new TextMeshProUGUI[MaxSlots];
    private readonly EquipNode[] _equipNodes = new EquipNode[8];

    private Satchel _satchel = null!;
    private Image _spiritArcaneSeal = null!;
    private Image _spiritPortrait = null!;
    private Image _spiritEmblemBg = null!;
    private TextMeshProUGUI _spiritEmblemTxt = null!;
    private TextMeshProUGUI _spiritTitle = null!;
    private TextMeshProUGUI _spiritSub = null!;
    private TextMeshProUGUI _gearScorePillTxt = null!;
    private TextMeshProUGUI _bonusHdr = null!;
    private TextMeshProUGUI _bonusText = null!;
    private TextMeshProUGUI _setBadgeTxt = null!;
    private HudSnapshotDocument _lastSnap = new();
    private World? _clientWorld;

    public Wardrobe(Transform parent, Func<bool> isActiveTab)
    {
        _isActiveTab = isActiveTab;
        Build(parent);
    }

    // BUILD_VIEW
    private void Build(Transform parent)
    {
        RootObject = new GameObject("AF_WardrobeView");
        RootObject.transform.SetParent(parent, false);
        var rt = RootObject.AddComponent<RectTransform>();
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(12f, 12f); rt.offsetMax = new Vector2(-12f, -62f);

        BuildSpiritSelectorStrip(RootObject.transform);
        BuildPaperdollPane(RootObject.transform);
        _satchel = new Satchel(RootObject.transform, _isActiveTab);
    }

    private void BuildSpiritSelectorStrip(Transform parent)
    {
        var stripRim = Artistry.CreatePanel("SpiritStrip", parent, Artistry.FrameSprite, Artistry.BorderMuted, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 38f));
        var strip = Artistry.CreatePanel("Inner", stripRim.transform, Artistry.InnerSprite, Artistry.SurfaceAltar, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-4f, -4f));
        float btnW = 178f;
        for (int i = 0; i < MaxSlots; i++)
        {
            int idx = i;
            var rim = Artistry.CreatePanel($"SpRim_{i}", strip.transform, Artistry.FrameSprite, Artistry.BorderMuted, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(8f + i * (btnW + 7.5f), 0f), new Vector2(btnW, 27f));
            var btn = Artistry.CreatePanel($"SpSel_{i}", rim.transform, Artistry.PillSprite, Artistry.SlateButton, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-4f, -4f));
            _spiritTabRims[i] = rim;
            _spiritTabs[i] = btn;
            _spiritTabTxt[i] = Artistry.CreateLabel("Txt", btn.transform, $"#{i + 1}", 10.8f, Artistry.TextBright, TextAlignmentOptions.Center, FontStyles.Bold);
            Keybinds.RegisterButton(rim.rectTransform, btn, _isActiveTab,
                () => _lastSnap.SelectedSlotIndex == idx ? Artistry.EmeraldButton : Artistry.SlateButton,
                () => Artistry.SurfaceHover,
                () => { var w = _clientWorld; if (w != null) Keybinds.SendServerAction(w, $"select {idx + 1}"); });
        }
    }

    private void BuildPaperdollPane(Transform parent)
    {
        var paneRim = Artistry.CreatePanel("PaperdollPane", parent, Artistry.FrameSprite, Artistry.BorderMuted, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, -44f), new Vector2(376f, -44f));
        var pane = Artistry.CreatePanel("Inner", paneRim.transform, Artistry.InnerSprite, Artistry.SurfaceAltar, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-4f, -4f));
        Artistry.CreatePanel("Trim", pane.transform, Artistry.PillSprite, Artistry.CrimsonTrim, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -1f), new Vector2(-6f, 2.5f));

        var title = Artistry.CreateLabel("Title", pane.transform, Phrases.InvPaperdollTitle, 12.8f, Artistry.TextRoyalGold, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        SetTopRect(title.rectTransform, 12f, -8f, 220f, 22f);

        var gsPill = Artistry.CreatePanel("GearScorePill", pane.transform, Artistry.InnerSprite, Artistry.SurfaceSlot, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-10f, -8f), new Vector2(132f, 22f));
        _gearScorePillTxt = Artistry.CreateLabel("Txt", gsPill.transform, string.Empty, 10.6f, Artistry.TextSoulCyan, TextAlignmentOptions.Center, FontStyles.Bold);

        var centerRim = Artistry.CreatePanel("SpiritCenterRim", pane.transform, Artistry.FrameSprite, Artistry.BorderMuted, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -42f), new Vector2(168f, 250f));
        var centerBox = Artistry.CreatePanel("SpiritCenter", centerRim.transform, Artistry.InnerSprite, Artistry.SurfaceCard, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-4f, -4f));

        _spiritArcaneSeal = Artistry.CreatePanel("ArcaneSeal", centerBox.transform, Artistry.DiamondSprite, new Color(0.88f, 0.72f, 0.44f, 0.14f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -51f), new Vector2(118f, 118f));
        _spiritArcaneSeal.type = Image.Type.Simple;
        _spiritArcaneSeal.preserveAspect = true;

        var portRim = Artistry.CreatePanel("PortRim", centerBox.transform, Artistry.FrameSprite, Artistry.BorderBrass, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -12f), new Vector2(78f, 78f));
        _spiritEmblemBg = Artistry.CreatePanel("EmblemBg", portRim.transform, Artistry.InnerSprite, Artistry.SurfaceSlot, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-4f, -4f));
        _spiritEmblemTxt = Artistry.CreateLabel("EmblemTxt", _spiritEmblemBg.transform, "R", 20f, Artistry.TextBright, TextAlignmentOptions.Center, FontStyles.Bold);
        _spiritPortrait = Artistry.CreatePanel("Portrait", portRim.transform, Artistry.InnerSprite, Color.white, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-6f, -6f));
        _spiritPortrait.preserveAspect = true;

        _spiritTitle = Artistry.CreateLabel("SpName", centerBox.transform, string.Empty, 12.6f, Artistry.TextBright, TextAlignmentOptions.Top, FontStyles.Bold, true);
        SetTopStretch(_spiritTitle.rectTransform, 8f, -98f, -16f, 34f);

        _spiritSub = Artistry.CreateLabel("SpSub", centerBox.transform, string.Empty, 10.6f, Artistry.TextSoulCyan, TextAlignmentOptions.Top);
        SetTopStretch(_spiritSub.rectTransform, 8f, -134f, -16f, 20f);

        var unequipRim = Artistry.CreatePanel("UnequipRim", centerBox.transform, Artistry.FrameSprite, Artistry.CrimsonTrim, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 10f), new Vector2(138f, 28f));
        var unequipAll = Artistry.CreatePanel("UnequipAllBtn", unequipRim.transform, Artistry.PillSprite, Artistry.CrimsonButton, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-4f, -4f));
        Artistry.CreateLabel("Txt", unequipAll.transform, Phrases.InvBtnUnequipAll, 10.4f, Artistry.TextBright, TextAlignmentOptions.Center, FontStyles.Bold);
        Keybinds.RegisterButton(unequipRim.rectTransform, unequipAll, _isActiveTab, () => Artistry.CrimsonButton, () => Artistry.SurfaceHover, () =>
        {
            int spIdx = _lastSnap.SelectedSlotIndex;
            var w = _clientWorld;
            if (w != null && spIdx >= 0 && spIdx < _lastSnap.Spirits.Count && _lastSnap.Spirits[spIdx].Equipment.Count > 0)
                Keybinds.SendServerAction(w, $"unequip_all {spIdx + 1}");
        });

        for (int i = 0; i < 8; i++)
            _equipNodes[i] = BuildEquipNode(pane.transform, SlotOrder[i], PaperdollPos[i]);

        _setBadgeTxt = Artistry.CreateLabel("SetBadge", pane.transform, string.Empty, 10.8f, Artistry.TextRoyalGold, TextAlignmentOptions.Top, FontStyles.Bold);
        SetTopStretch(_setBadgeTxt.rectTransform, 10f, -298f, -20f, 20f);

        var bonusCard = Artistry.CreatePanel("BonusCard", pane.transform, Artistry.InnerSprite, Artistry.SurfaceCard, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 8f), new Vector2(-18f, 130f));
        _bonusHdr = Artistry.CreateLabel("BonusHdr", bonusCard.transform, string.Format(Phrases.Turkish, Phrases.InvInspectorIdleTitle, 0), 11.0f, Artistry.TextRoyalGold, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        SetTopRect(_bonusHdr.rectTransform, 10f, -5f, 320f, 18f);

        _bonusText = Artistry.CreateLabel("BonusVals", bonusCard.transform, string.Empty, 10.4f, Artistry.TextBright, TextAlignmentOptions.TopLeft, FontStyles.Normal, true);
        SetTopStretch(_bonusText.rectTransform, 10f, -25f, -20f, 98f);
    }

    private EquipNode BuildEquipNode(Transform parent, SpiritEquipSlot slot, Vector2 pos)
    {
        var border = Artistry.CreatePanel($"Eq_{slot}", parent, Artistry.FrameSprite, Artistry.BorderMuted, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), pos, new Vector2(58f, 58f));
        var inner = Artistry.CreatePanel("Inner", border.transform, Artistry.InnerSprite, Artistry.SurfaceSlot, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-4f, -4f));

        var tag = Artistry.CreateLabel("Tag", inner.transform, SpiritRecord.GetEquipSlotShortTag(slot), 8.8f, Artistry.TextSoft, TextAlignmentOptions.TopLeft, FontStyles.Bold);
        SetTopRect(tag.rectTransform, 4f, -2f, 40f, 13f);

        var icon = Artistry.CreatePanel("Icon", inner.transform, Artistry.InnerSprite, new Color(1f, 1f, 1f, 0.06f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -1f), new Vector2(38f, 38f));
        icon.preserveAspect = true;

        var lv = Artistry.CreateLabel("Lv", inner.transform, string.Empty, 9.2f, Artistry.TextRoyalGold, TextAlignmentOptions.BottomRight, FontStyles.Bold);
        lv.rectTransform.anchorMin = new Vector2(1f, 0f); lv.rectTransform.anchorMax = new Vector2(1f, 0f); lv.rectTransform.pivot = new Vector2(1f, 0f);
        lv.rectTransform.anchoredPosition = new Vector2(-3f, 5f); lv.rectTransform.sizeDelta = new Vector2(44f, 13f);

        var durTrack = Artistry.CreatePanel("DurTrack", inner.transform, Artistry.InnerSprite, Artistry.BarTrack, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 2f), new Vector2(-6f, 3f));
        var durFill = Artistry.CreatePanel("DurFill", durTrack.transform, Artistry.InnerSprite, Artistry.BarHpFill, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero);

        var node = new EquipNode { Slot = slot, Rect = border.rectTransform, Border = border, Icon = icon, LvLbl = lv, DurFill = durFill };
        Keybinds.RegisterButton(border.rectTransform, border, _isActiveTab,
            () => node.Bound != null ? (node.Bound.IsLegendary ? GoldHighlight : Artistry.BorderSelected) : Artistry.BorderMuted,
            () => GoldHighlight,
            () => OnClickEquipSlot(node));
        return node;
    }

    // REFRESH_AND_HOVER
    public void Refresh(HudSnapshotDocument snap, World? clientWorld)
    {
        _lastSnap = snap;
        _clientWorld = clientWorld;
        if (!RootObject.activeSelf) return;

        int spIdx = snap.SelectedSlotIndex;
        for (int i = 0; i < MaxSlots; i++)
        {
            bool exists = i < snap.Spirits.Count;
            _spiritTabRims[i].gameObject.SetActive(exists);
            if (exists)
            {
                var sp = snap.Spirits[i];
                _spiritTabTxt[i].text = $"#{i + 1} {Truncate(sp.DisplayName, 12)} ({sp.Equipment.Count}/8)";
                _spiritTabRims[i].color = i == spIdx ? Artistry.BorderSelected : Artistry.BorderMuted;
                _spiritTabs[i].color = i == spIdx ? Artistry.EmeraldButton : Artistry.SlateButton;
            }
        }

        _spiritArcaneSeal.sprite = Host.GetArcaneCircleSprite();
        RefreshPaperdoll(spIdx >= 0 && spIdx < snap.Spirits.Count ? snap.Spirits[spIdx] : null, clientWorld);
        _satchel.Refresh(snap, clientWorld);
        UpdateHover();
    }

    private void RefreshPaperdoll(HudSpiritView? sp, World? clientWorld)
    {
        if (sp == null)
        {
            _spiritPortrait.gameObject.SetActive(false);
            _spiritEmblemBg.gameObject.SetActive(true);
            _spiritEmblemTxt.text = "-";
            _spiritTitle.text = Phrases.EmptySlotLabel;
            _spiritSub.text = string.Empty;
            _gearScorePillTxt.text = string.Format(Phrases.Turkish, Phrases.InvGearScoreBadge, "0");
            _setBadgeTxt.text = Phrases.InvSetNone;
            _bonusText.text = Phrases.InvSpiritEmpty;
            for (int i = 0; i < 8; i++) BindEquipNode(_equipNodes[i], null, clientWorld);
            return;
        }

        var port = Artistry.ResolvePortraitSprite(clientWorld, sp.PrefabGuid);
        if (Artistry.IsUnityAlive(port))
        {
            _spiritPortrait.sprite = port;
            _spiritPortrait.gameObject.SetActive(true);
            _spiritEmblemBg.gameObject.SetActive(false);
        }
        else
        {
            _spiritPortrait.gameObject.SetActive(false);
            _spiritEmblemBg.gameObject.SetActive(true);
            _spiritEmblemTxt.text = Nomenclature.BuildInitials(sp.DisplayName);
        }

        _spiritTitle.text = sp.DisplayName;
        _spiritSub.text = string.Format(global::AdvancedFollowers.Locale.Culture, global::AdvancedFollowers.Locale.Get("Sv.{0}  ·  {1}"), (object)(sp.Level), (object)(sp.ArchetypeName));
        _gearScorePillTxt.text = string.Format(Phrases.Turkish, Phrases.InvGearScoreBadge, sp.Gear.TotalGearLevel.ToString("0.#", Phrases.Turkish));
        _setBadgeTxt.text = sp.Gear.ActiveSetCount >= 2 && !string.IsNullOrWhiteSpace(sp.Gear.ActiveSetName)
            ? string.Format(Phrases.Turkish, Phrases.InvSetActive, sp.Gear.ActiveSetName, sp.Gear.ActiveSetCount)
            : Phrases.InvSetNone;

        _bonusHdr.text = string.Format(Phrases.Turkish, Phrases.InvInspectorIdleTitle, sp.Equipment.Count);
        if (sp.Equipment.Count == 0)
        {
            _bonusText.text = Phrases.InvInspectorEmptyGear;
        }
        else
        {
            var g = sp.Gear;
            var sb = new StringBuilder(300);
            sb.Append("<color=#e4c37a>").Append(g.EffectsSummary).Append("</color>\n");
            sb.Append(string.Format(global::AdvancedFollowers.Locale.Culture, global::AdvancedFollowers.Locale.Get("Hasar: +%{0:0.#}  ·  Direnç: +%{1:0.#}  ·  Can: +%{2:0.#}\n"), (object)(g.AttackPercent), (object)(g.DefensePercent), (object)(g.HealthPercent)));
            sb.Append(string.Format(global::AdvancedFollowers.Locale.Culture, global::AdvancedFollowers.Locale.Get("Hız: +%{0:0.#}  ·  Kritik: +%{1:0.#}  ·  Can Çalma: +%{2:0.#}"), (object)(g.AttackSpeedPercent), (object)(g.CritChancePercent), (object)(g.LifeLeechPercent)));
            _bonusText.text = sb.ToString();
        }

        for (int i = 0; i < 8; i++)
        {
            HudEquippedItemView? found = null;
            for (int k = 0; k < sp.Equipment.Count; k++)
                if (sp.Equipment[k].Slot == _equipNodes[i].Slot) { found = sp.Equipment[k]; break; }
            BindEquipNode(_equipNodes[i], found, clientWorld);
        }
    }

    private static void BindEquipNode(EquipNode node, HudEquippedItemView? item, World? clientWorld)
    {
        node.Bound = item;
        if (item == null)
        {
            var sil = Host.GetEquipSilhouette(node.Slot);
            node.Icon.sprite = sil != null ? sil : Artistry.InnerSprite;
            node.Icon.color = sil != null ? new Color(0.86f, 0.80f, 0.74f, 0.25f) : new Color(1f, 1f, 1f, 0.05f);
            node.LvLbl.text = string.Empty;
            node.DurFill.rectTransform.anchorMax = new Vector2(0f, 1f);
            Artistry.ApplySprite(node.Border, Host.GetSlotFrameSprite(false));
            node.Border.color = Artistry.BorderMuted;
            return;
        }

        var sp = Artistry.ResolveItemSprite(clientWorld, item.PrefabGuid);
        node.Icon.sprite = Artistry.IsUnityAlive(sp) ? sp! : Artistry.InnerSprite;
        node.Icon.color = Artistry.IsUnityAlive(sp) ? Color.white : new Color(0.62f, 0.48f, 0.28f, 0.65f);
        node.LvLbl.text = item.GearLevel > 0.1f ? $"S.{item.GearLevel:0.#}" : string.Empty;
        float ratio = Math.Clamp(item.DurabilityPercent / 100f, 0.05f, 1f);
        node.DurFill.rectTransform.anchorMax = new Vector2(ratio, 1f);
        Artistry.ApplySprite(node.Border, Host.GetSlotFrameSprite(true));
        node.DurFill.color = ratio > 0.45f ? Artistry.BarHpFill : (ratio > 0.2f ? Artistry.TextRoyalGold : Artistry.TextDanger);
        node.Border.color = item.IsLegendary ? GoldHighlight : Artistry.BorderSelected;
    }

    private void UpdateHover()
    {
        Vector2 mp = Keybinds.MousePositionGui;
        if (_satchel.TryUpdateBagHover(mp)) return;

        for (int i = 0; i < 8; i++)
        {
            var eq = _equipNodes[i];
            if (Keybinds.IsPointInsideRect(eq.Rect, mp))
            {
                if (eq.Bound == null)
                    _satchel.ShowHover($"{SpiritRecord.GetEquipSlotLabel(eq.Slot)} - {Phrases.EmptySlotLabel}", Phrases.InvHintClickEquip, string.Empty);
                else
                    _satchel.ShowHover(string.Format(global::AdvancedFollowers.Locale.Culture, global::AdvancedFollowers.Locale.Get("{0}  ({1} · Kademe {2:0.#})"), (object)(eq.Bound.DisplayName), (object)(SpiritRecord.GetEquipSlotLabel(eq.Slot)), (object)(eq.Bound.GearLevel)), $"{eq.Bound.StatSummary}  ·  {string.Format(Phrases.Turkish, Phrases.InvDurabilityLabel, eq.Bound.DurabilityPercent)}", Phrases.InvHintClickUnequip);
                return;
            }
        }
    }

    private void OnClickEquipSlot(EquipNode node)
    {
        int spIdx = _lastSnap.SelectedSlotIndex;
        var w = _clientWorld;
        if (w != null && node.Bound != null && spIdx >= 0 && spIdx < _lastSnap.Spirits.Count)
            Keybinds.SendServerAction(w, $"unequip {spIdx + 1} {(int)node.Slot}");
    }

    private static void SetTopRect(RectTransform rt, float x, float y, float w, float h)
    {
        rt.anchorMin = new Vector2(0f, 1f); rt.anchorMax = new Vector2(0f, 1f); rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(x, y); rt.sizeDelta = new Vector2(w, h);
    }

    private static void SetTopStretch(RectTransform rt, float x, float y, float wDelta, float h)
    {
        rt.anchorMin = new Vector2(0f, 1f); rt.anchorMax = new Vector2(1f, 1f); rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(x, y); rt.sizeDelta = new Vector2(wDelta, h);
    }

    private static string Truncate(string s, int max) => string.IsNullOrEmpty(s) || s.Length <= max ? s : s[..(max - 1)] + "..";
}
