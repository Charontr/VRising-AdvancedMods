using TMPro;
using UnityEngine;

namespace AdvancedFollowers.Reliquary;

public sealed partial class Grimoire
{
    // LANGUAGE_SELECTION
    private void BuildLanguageSelector(Transform parent)
    {
        var button = Artistry.CreatePanel("LanguageSelector", parent, Artistry.PillSprite, Artistry.SlateButton,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(246f, -456f), new Vector2(196f, 32f));
        button.raycastTarget = true;
        var label = Artistry.CreateLabel("LanguageChoice", button.transform, LanguageLabel(), 8.8f, Artistry.TextBright,
            TextAlignmentOptions.Center, FontStyles.Bold);
        Keybinds.RegisterButton(button.rectTransform, button, () => _isOpen && _activeTab == 2,
            () => Artistry.SlateButton, () => Artistry.SurfaceHover,
            () =>
            {
                Locale.Cycle();
                label.text = LanguageLabel();
            });
    }

    private static string LanguageLabel()
    {
        return string.Format(Locale.Culture, Locale.Get("Dil / Language: {0}"), Locale.Choice)
            + "\n" + Locale.Get("Yeniden başlatınca uygulanır");
    }
}
