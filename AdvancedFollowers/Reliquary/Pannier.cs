using System;
using AdvancedFollowers.Lexicon;
using AdvancedFollowers.Roster;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AdvancedFollowers.Reliquary;

public sealed partial class Satchel
{
    private bool _cargoMode;
    private TextMeshProUGUI _cargoTitle = null!;
    private TextMeshProUGUI _cargoToggleText = null!;
    private Image _cargoTake = null!;
    private Image _cargoStop = null!;

    private HudSpiritView? SelectedCargoSpirit()
    {
        int index = _lastSnap.SelectedSlotIndex;
        return index >= 0 && index < _lastSnap.Spirits.Count ? _lastSnap.Spirits[index] : null;
    }

    private void BuildCargoControls(Transform parent, TextMeshProUGUI title)
    {
        _cargoTitle = title;
        title.rectTransform.sizeDelta = new Vector2(215f, 22f);
        var toggle = Artistry.CreatePanel("CargoToggle", parent, Artistry.PillSprite, Artistry.SlateButton,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(230f, -8f), new Vector2(170f, 22f));
        _cargoToggleText = Artistry.CreateLabel("Text", toggle.transform, Locale.Get("Görev çantası"), 10f, Artistry.TextBright, TextAlignmentOptions.Center, FontStyles.Bold);
        Keybinds.RegisterButton(toggle.rectTransform, toggle, _isActiveTab, () => Artistry.SlateButton, () => Artistry.SurfaceHover,
            () => { _cargoMode = !_cargoMode; _bagPage = 0; });
        _cargoTake = CargoButton(parent, "CargoTake", Locale.Get("Hepsini al"), 12f, () => SendCargoAction("all"));
        _cargoStop = CargoButton(parent, "CargoStop", Locale.Get("Görevi bitir"), 228f, () =>
        {
            var spirit = SelectedCargoSpirit();
            if (_clientWorld != null && spirit != null && spirit.Duty != SpiritDutyKind.None)
                Keybinds.SendServerAction(_clientWorld, $"duty_stop {spirit.Id}");
        });
    }

    private Image CargoButton(Transform parent, string name, string label, float x, Action action)
    {
        var button = Artistry.CreatePanel(name, parent, Artistry.PillSprite, Artistry.SlateButton,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x, -35f), new Vector2(205f, 25f));
        Artistry.CreateLabel("Text", button.transform, label, 10f, Artistry.TextBright, TextAlignmentOptions.Center, FontStyles.Bold);
        Keybinds.RegisterButton(button.rectTransform, button, () => _isActiveTab() && _cargoMode && button.gameObject.activeSelf,
            () => Artistry.SlateButton, () => Artistry.SurfaceHover, action);
        return button;
    }

    private bool PopulateCargo()
    {
        var spirit = SelectedCargoSpirit();
        _cargoTitle.text = _cargoMode ? Locale.Get("Ruhun görev çantası") : Locale.Get("Kuşanılabilir eşyalar");
        _cargoToggleText.text = _cargoMode ? Locale.Get("Kuşanılabilir eşyalar") : Locale.Get("Görev çantası");
        for (int f = 0; f < _filterBtns.Length; f++)
            _filterBtns[f].transform.parent.gameObject.SetActive(!_cargoMode);
        _cargoTake.gameObject.SetActive(_cargoMode && spirit != null);
        _cargoStop.gameObject.SetActive(_cargoMode && spirit != null && spirit.Duty != SpiritDutyKind.None);
        if (!_cargoMode) return false;
        if (spirit?.CargoItems != null) _filteredBag.AddRange(spirit.CargoItems);
        return true;
    }

    private void SendCargoAction(string name)
    {
        var spirit = SelectedCargoSpirit();
        if (_clientWorld != null && spirit != null)
            Keybinds.SendServerAction(_clientWorld, $"cargo {spirit.Id} {name}");
    }
}
