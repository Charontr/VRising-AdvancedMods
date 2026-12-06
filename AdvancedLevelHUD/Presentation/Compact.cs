using System;
using System.Text;
using AdvancedLevelHUD.Customization;
using AdvancedLevelHUD.Snapshots;
using AdvancedLevelHUD.Triggers;
using AdvancedLevelHUD.Vocabulary;
using Unity.Entities;
using UnityEngine;

namespace AdvancedLevelHUD.Presentation;

public sealed partial class Tracker
{
    private World? _clientWorld;
    private bool _needsIconRefresh;

    // ZERO_ALLOC_FRAME_UPDATE
    public void Refresh(bool inWorld, World? clientWorld = null)
    {
        _clientWorld = clientWorld;
        bool shouldShow = inWorld && Layout.Current.ShowMiniTracker;
        if (_root.gameObject.activeSelf != shouldShow)
            _root.gameObject.SetActive(shouldShow);

        if (!shouldShow)
            return;

        if (_appliedSettingsRev != Layout.Revision || _appliedDataVer != Reader.DataVersion || _needsIconRefresh)
        {
            _appliedSettingsRev = Layout.Revision;
            _appliedDataVer = Reader.DataVersion;
            RebuildContent();
        }

        float rawDt = Time.unscaledDeltaTime;
        float lerpT = Mathf.Clamp(rawDt * 10f, 0.02f, 1f);
        int hoveredIdx = -1;

        for (int i = 0; i < _ribbons.Length; i++)
        {
            var rb = _ribbons[i];
            if (!rb.Root.gameObject.activeSelf || string.IsNullOrEmpty(rb.BoundKey))
                continue;

            float target = Reader.GetState(rb.BoundKey).FillRatio;
            if (Mathf.Abs(rb.AnimatedFill - target) > 0.0005f)
            {
                rb.AnimatedFill = Mathf.Lerp(rb.AnimatedFill, target, lerpT);
                ApplyBarProgress(rb, rb.AnimatedFill);
            }

            if (rb.PulseStrength > 0.001f)
            {
                rb.PulseStrength = Mathf.MoveTowards(rb.PulseStrength, 0f, rawDt * 1.35f);
                Color hi = Color.Lerp(rb.GroupColor, Color.white, 0.35f);
                rb.TopHairline.color = new Color(hi.r, hi.g, hi.b, Mathf.Lerp(0.16f, 0.85f, rb.PulseStrength));
                rb.LeftEdgeAccent.color = Color.Lerp(rb.GroupColor, Color.white, rb.PulseStrength * 0.45f);
            }

            if (!Conductor.IsModalOpen &&
                hoveredIdx < 0 &&
                RectTransformUtility.RectangleContainsScreenPoint(rb.Surface.rectTransform, Pointer.LastMousePosition, null))
            {
                hoveredIdx = i;
            }
        }

        UpdateHoverTooltip(hoveredIdx);
    }

    private static void ApplyBarProgress(TrackerRibbonView rb, float fill)
    {
        float clamped = Mathf.Clamp01(fill);
        rb.XpFill.rectTransform.anchorMax = new Vector2(clamped, 1f);
        rb.RadialFill.fillAmount = clamped;

        bool showSpark = clamped > 0.02f && clamped < 0.995f;
        if (rb.SparkGlow.gameObject.activeSelf != showSpark)
            rb.SparkGlow.gameObject.SetActive(showSpark);

        if (showSpark)
        {
            rb.SparkGlow.rectTransform.anchorMin = new Vector2(clamped, 0.5f);
            rb.SparkGlow.rectTransform.anchorMax = new Vector2(clamped, 0.5f);
        }
    }

    private void RebuildContent()
    {
        var cfg = Layout.Current;
        var pal = Layout.GetPalette();
        float fScale = Host.EffectiveFontScale(cfg.FontScale);
        float bgAlpha = Mathf.Clamp(cfg.TrackerOpacity, 0.08f, 0.92f);
        bool showSub = cfg.ShowTrackerSubskills;
        float rowH = showSub ? SubRibbonHeight : BaseRibbonHeight;
        _currentRowStep = rowH + RibbonGap;

        _root.localScale = Vector3.one * cfg.UiScale;
        _root.anchoredPosition = new Vector2(cfg.TrackerPosX, cfg.TrackerPosY);

        _displayKeys.Clear();
        if (cfg.AutoTrackRecentBranch && !string.IsNullOrEmpty(Reader.MostRecentBranchKey))
            _displayKeys.Add(Reader.MostRecentBranchKey!);

        for (int i = 0; i < cfg.PinnedBranches.Count && _displayKeys.Count < cfg.MaxTrackerRows; i++)
        {
            string pk = cfg.PinnedBranches[i];
            if (Taxonomy.TryGet(pk) == null)
                continue;

            bool exists = false;
            for (int j = 0; j < _displayKeys.Count; j++)
            {
                if (string.Equals(_displayKeys[j], pk, StringComparison.OrdinalIgnoreCase))
                {
                    exists = true;
                    break;
                }
            }

            if (!exists)
                _displayKeys.Add(pk);
        }

        if (_displayKeys.Count == 0)
        {
            string fallback = !string.IsNullOrEmpty(Reader.MostRecentBranchKey) ? Reader.MostRecentBranchKey! : "Sword";
            _displayKeys.Add(fallback);
        }

        int shown = Math.Min(_displayKeys.Count, cfg.MaxTrackerRows);
        for (int i = 0; i < _ribbons.Length; i++)
        {
            var rb = _ribbons[i];
            if (i >= shown)
            {
                rb.BoundKey = string.Empty;
                rb.LastLevel = -1;
                rb.Root.gameObject.SetActive(false);
                continue;
            }

            var st = Reader.GetState(_displayKeys[i]);
            Color grpColor = Taxonomy.GetGroupColor(st.Meta.Group);
            rb.GroupColor = grpColor;

            bool sameBranch = string.Equals(rb.BoundKey, st.Meta.Key, StringComparison.OrdinalIgnoreCase);
            if (!sameBranch)
            {
                rb.BoundKey = st.Meta.Key;
                rb.AnimatedFill = st.FillRatio;
                rb.PulseStrength = 0f;
            }
            else if (rb.LastLevel >= 0 && (st.Level > rb.LastLevel || st.CurrentXp > rb.LastXp + 0.05))
            {
                rb.PulseStrength = 1f;
            }

            rb.LastLevel = st.Level;
            rb.LastXp = st.CurrentXp;

            rb.RestSurfaceColor = new Color(0.032f, 0.036f, 0.054f, bgAlpha);
            rb.HoverSurfaceColor = new Color(0.088f, 0.078f, 0.128f, Mathf.Clamp(bgAlpha + 0.22f, 0.28f, 0.94f));

            rb.Root.gameObject.SetActive(true);
            rb.Root.anchoredPosition = new Vector2(0f, -i * _currentRowStep);
            rb.Root.sizeDelta = new Vector2(RibbonWidth, rowH);

            rb.ShadowBackdrop.color = new Color(0f, 0f, 0f, Mathf.Clamp(bgAlpha * 0.55f, 0.06f, 0.36f));
            rb.Surface.color = rb.RestSurfaceColor;
            rb.LeftEdgeAccent.color = new Color(grpColor.r, grpColor.g, grpColor.b, Mathf.Clamp(bgAlpha + 0.42f, 0.45f, 0.96f));
            rb.TopHairline.color = new Color(grpColor.r, grpColor.g, grpColor.b, 0.18f);

            rb.OrbWell.color = new Color(0.018f, 0.022f, 0.034f, Mathf.Clamp(bgAlpha + 0.34f, 0.40f, 0.92f));
            rb.RadialTrack.color = new Color(1f, 1f, 1f, 0.10f);
            Color brightFill = Color.Lerp(grpColor, Color.white, 0.16f);
            rb.RadialFill.color = new Color(brightFill.r, brightFill.g, brightFill.b, 0.95f);

            rb.BranchIcon.sprite = Icons.GetBranchIcon(_clientWorld, st.Meta.Key, st.Meta.Group);
            rb.BranchIcon.color = new Color(1f, 1f, 1f, 0.95f);

            Sprites.SetShadowedText(rb.NameLabel, st.Meta.DisplayName, 11.4f * fScale, pal.TextPrimary);

            rb.LevelPill.color = new Color(0.016f, 0.020f, 0.032f, Mathf.Clamp(bgAlpha + 0.28f, 0.36f, 0.86f));
            string lvlTxt = string.Format(Captions.Turkish, Captions.TrackerLevelFormat, st.Level);
            Color lvlCol = st.Level > 0 ? pal.GoldHighlight : pal.TextSecondary;
            Sprites.SetShadowedText(rb.LevelLabel, lvlTxt, 9.6f * fScale, lvlCol);

            rb.XpTrack.color = new Color(0.014f, 0.016f, 0.026f, Mathf.Clamp(bgAlpha + 0.30f, 0.36f, 0.86f));
            rb.XpFill.color = new Color(brightFill.r, brightFill.g, brightFill.b, 0.96f);
            rb.SparkGlow.color = Color.Lerp(grpColor, Color.white, 0.65f);
            ApplyBarProgress(rb, rb.AnimatedFill);

            string pctTxt = string.Format(Captions.Turkish, Captions.TrackerPercentFormat, st.FillRatio * 100f);
            Sprites.SetShadowedText(rb.PercentLabel, pctTxt, 9.5f * fScale, pal.TextSecondary);

            if (showSub)
            {
                string summary = st.BuildShortActiveSummary();
                rb.SubRowObj.SetActive(true);
                Sprites.SetShadowedText(
                    rb.SubSummaryLabel,
                    string.IsNullOrEmpty(summary) ? Captions.SubskillInactive : summary,
                    8.9f * fScale,
                    string.IsNullOrEmpty(summary) ? pal.TextMuted : Color.Lerp(grpColor, Color.white, 0.42f));
            }
            else
            {
                rb.SubRowObj.SetActive(false);
            }
        }

        float totalH = shown * rowH + Math.Max(0, shown - 1) * RibbonGap;
        _root.sizeDelta = new Vector2(RibbonWidth, totalH);
        _hoveredKey = string.Empty;
        _needsIconRefresh = _clientWorld == null;
    }

    private void UpdateHoverTooltip(int hoveredIdx)
    {
        if (hoveredIdx < 0 || hoveredIdx >= _ribbons.Length || string.IsNullOrEmpty(_ribbons[hoveredIdx].BoundKey))
        {
            if (_tooltipRoot.activeSelf)
                _tooltipRoot.SetActive(false);
            _hoveredKey = string.Empty;
            return;
        }

        var rb = _ribbons[hoveredIdx];
        if (!_tooltipRoot.activeSelf)
            _tooltipRoot.SetActive(true);

        bool openLeft = _root.position.x > Screen.width * 0.34f;
        _tooltipRect.anchorMin = new Vector2(openLeft ? 0f : 1f, 1f);
        _tooltipRect.anchorMax = new Vector2(openLeft ? 0f : 1f, 1f);
        _tooltipRect.pivot = new Vector2(openLeft ? 1f : 0f, 1f);
        _tooltipRect.anchoredPosition = new Vector2(openLeft ? -10f : 10f, -hoveredIdx * _currentRowStep);

        if (string.Equals(_hoveredKey, rb.BoundKey, StringComparison.OrdinalIgnoreCase))
            return;

        _hoveredKey = rb.BoundKey;
        var st = Reader.GetState(rb.BoundKey);
        var pal = Layout.GetPalette();
        float fScale = Host.EffectiveFontScale(Layout.Current.FontScale);
        Color grpColor = Taxonomy.GetGroupColor(st.Meta.Group);

        _tooltipAccentBar.color = grpColor;
        _tooltipSurface.color = new Color(0.032f, 0.036f, 0.054f, 0.94f);
        Sprites.SetShadowedText(_tooltipTitle, $"{st.Meta.DisplayName}   [{Layout.Current.ToggleKeyName}]", 11.8f * fScale, pal.GoldHighlight);

        var sb = new StringBuilder(192);
        sb.AppendFormat(Captions.Turkish, Captions.TrackerTooltipXpFormat, st.Level, st.CurrentXp, st.NextXp, st.FillRatio * 100f);
        for (int s = 0; s < 5; s++)
        {
            if (st.Subskills[s].Value <= 0.0001)
                continue;
            var sm = st.Meta.Subskills[s];
            sb.Append('\n').Append("· ").Append(sm.Name).Append(": ").Append(sm.FormatValue(st.Subskills[s].Value));
        }

        Sprites.SetShadowedText(_tooltipBody, sb.ToString(), 9.8f * fScale, pal.TextPrimary);
    }
}
