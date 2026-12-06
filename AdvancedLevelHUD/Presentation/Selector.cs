using AdvancedLevelHUD.Customization;
using TMPro;
using UnityEngine;

namespace AdvancedLevelHUD.Presentation;

public sealed partial class Dashboard
{
    // LANGUAGE_SELECTION
    private void BuildLanguageSelector(Transform parent, ThemePalette palette)
    {
        var button = Sprites.CreatePanel("LanguageSelector", parent, Sprites.PillSprite, palette.CardBg,
            new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 46f), new Vector2(-32f, 26f), true);
        var label = Sprites.CreateText("LanguageChoice", button.transform, Label(), 10.0f, palette.TextPrimary, TextAlignmentOptions.Center, FontStyles.Bold);
        Pointer.RegisterButton(button.rectTransform, button, () => button.gameObject.activeInHierarchy,
            () => Layout.GetPalette().CardBg, () => Layout.GetPalette().CardHoverBg,
            () =>
            {
                Locale.Cycle();
                label.text = Label();
            });
    }

    private static string Label()
    {
        return string.Format(Locale.Culture, Locale.Get("Dil / Language: {0}"), Locale.Choice)
            + "  ·  " + Locale.Get("Yeniden başlatınca uygulanır");
    }
}
