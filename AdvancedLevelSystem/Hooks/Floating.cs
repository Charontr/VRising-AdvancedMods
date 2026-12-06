using System;
using System.Collections.Generic;
using AdvancedLevelSystem.Language;
using AdvancedLevelSystem.Persistence;
using BepInEx.Logging;
using HarmonyLib;
using ProjectM;
using TMPro;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.UI;

namespace AdvancedLevelSystem.Hooks;

// CLIENT_INDEPENDENT_FLOATING_TELEMETRY
[HarmonyPatch(typeof(ClientBootstrapSystem), nameof(ClientBootstrapSystem.OnUpdate))]
public static partial class Floating
{
    private sealed class FloatingSlot
    {
        public GameObject Root = null!;
        public RectTransform Rect = null!;
        public Image Backdrop = null!;
        public Image AccentLine = null!;
        public Image Pip = null!;
        public TextMeshProUGUI ShadowLabel = null!;
        public TextMeshProUGUI MainLabel = null!;
        public bool Active;
        public bool IsMajorBanner;
        public bool UseWorldAnchor;
        public bool StrictWorldOnly;
        public Vector3 WorldAnchor;
        public Vector2 FallbackScreenAnchor;
        public Vector2 CurrentScreenPos;
        public float TargetStackOffsetY;
        public float CurrentStackOffsetY;
        public float HorizontalJitter;
        public float SpawnUnscaledTime;
        public float Duration;
        public float BaseFontSize;
        public Color BaseColor;
    }

    private const int PoolCapacity = 32;
    public static ManualLogSource? Log { get; set; }

    private static readonly List<FloatingPacket> Inbox = new(24);
    private static readonly Queue<FloatingPacket> PendingQueue = new(96);
    private static readonly FloatingSlot[] Slots = new FloatingSlot[PoolCapacity];

    private static int _spawnCounter;

    [HarmonyPostfix]
    public static void Postfix(ClientBootstrapSystem __instance)
    {
        var channel = Channel.Instance;
        if (channel == null)
            return;

        try
        {
            var world = __instance.World;
            if (world is not { IsCreated: true })
                return;

            var em = __instance.EntityManager;
            AdvancedLevelSystem.Engine.Metamorph.TickMovement(em, world);
            AdvancedLevelSystem.Engine.Haste.TickClientWeaponSpeed(world, em);
            EnsureClientQuery(world, em);

            if (!TryGetLocalCharacter(em, out ulong localPlatformId, out float3 playerPos))
            {
                if (IsUnityAlive(_canvasRoot) && _canvasRoot!.activeSelf)
                    _canvasRoot.SetActive(false);
                return;
            }

            Stations.SetLocalPlatformId(localPlatformId);
            Inbox.Clear();
            channel.ConsumeNew(Inbox);
            for (int i = 0; i < Inbox.Count; i++)
            {
                var pkt = Inbox[i];
                if (pkt.PlatformId != 0 && localPlatformId != 0 && pkt.PlatformId != localPlatformId)
                    continue;

                if (PendingQueue.Count < 128)
                    PendingQueue.Enqueue(pkt);
            }

            bool anyActive = HasAnyActiveSlot();
            if (!anyActive && PendingQueue.Count == 0)
                return;

            if (!EnsureOverlayCanvas())
                return;

            int spawnedThisFrame = 0;
            while (PendingQueue.Count > 0 && spawnedThisFrame < 5)
            {
                var packet = PendingQueue.Dequeue();
                SpawnIndependentPopup(in packet, playerPos);
                spawnedThisFrame++;
            }

            TickActiveSlots(playerPos);
        }
        catch (Exception ex)
        {
            Log?.LogWarning(string.Format(Texts.TurkishCulture, Texts.RuntimeWarning, nameof(Floating), ex.Message));
        }
    }

    // POPUP_SPAWNER_AND_ANTI_OVERLAP
    private static void SpawnIndependentPopup(in FloatingPacket packet, float3 playerPos)
    {
        if (packet.StrictWorldAnchor && !packet.HasWorldPosition)
            return;

        float now = Time.unscaledTime;
        int chosenIdx = FindAvailableSlotIndex(now);
        var slot = Slots[chosenIdx];

        bool isMajorBanner = packet.Text.StartsWith("[*]", StringComparison.Ordinal);
        string cleanText = isMajorBanner ? packet.Text[3..].TrimStart() : packet.Text;

        float heightLift = packet.StrictWorldAnchor
            ? (isMajorBanner ? 2.40f : 1.78f)
            : (isMajorBanner ? 2.70f : 1.98f);

        Vector3 worldAnchor = packet.HasWorldPosition
            ? new Vector3(packet.PosX, packet.PosY + heightLift, packet.PosZ)
            : new Vector3(playerPos.x, playerPos.y + heightLift, playerPos.z);

        int lane = _spawnCounter++ % 5;
        float jitterX = isMajorBanner ? 0f : (lane - 2) * 15f;

        bool visibleNow = TryProjectWorldToCanvas(worldAnchor, playerPos, packet.StrictWorldAnchor, out Vector2 initialScreen);
        initialScreen.x += jitterX;

        if (visibleNow)
            NudgeNearbyActiveSlotsUpward(initialScreen, isMajorBanner ? 34f : 27f);

        slot.Active = true;
        slot.IsMajorBanner = isMajorBanner;
        slot.UseWorldAnchor = true;
        slot.StrictWorldOnly = packet.StrictWorldAnchor;
        slot.WorldAnchor = worldAnchor;
        slot.FallbackScreenAnchor = new Vector2(0f, isMajorBanner ? 136f : 74f);
        slot.CurrentScreenPos = initialScreen;
        slot.TargetStackOffsetY = 0f;
        slot.CurrentStackOffsetY = 0f;
        slot.HorizontalJitter = jitterX;
        slot.SpawnUnscaledTime = now;
        slot.Duration = isMajorBanner ? 2.85f : (packet.StrictWorldAnchor ? 2.15f : 1.85f);

        float fScale = ResolveHostFontScale();
        slot.BaseFontSize = (isMajorBanner ? 15.8f : 13.0f) * fScale;
        slot.BaseColor = new Color(packet.ColorR, packet.ColorG, packet.ColorB, 1f);

        if (!IsUnityAlive(slot.MainLabel.font))
            ConfigureTmp(slot.MainLabel, ResolveGameFont());
        if (!IsUnityAlive(slot.ShadowLabel.font))
            ConfigureTmp(slot.ShadowLabel, ResolveGameFont());

        slot.MainLabel.text = cleanText;
        slot.MainLabel.fontSize = slot.BaseFontSize;
        slot.MainLabel.fontStyle = FontStyles.Bold;
        slot.MainLabel.color = slot.BaseColor;

        slot.ShadowLabel.text = cleanText;
        slot.ShadowLabel.fontSize = slot.BaseFontSize;
        slot.ShadowLabel.fontStyle = FontStyles.Bold;
        slot.ShadowLabel.color = new Color(0f, 0f, 0f, 0.90f);

        float leftInset = isMajorBanner ? 16f : 21f;
        slot.MainLabel.rectTransform.offsetMin = new Vector2(leftInset, 0f);
        slot.MainLabel.rectTransform.offsetMax = new Vector2(-14f, 0f);
        slot.ShadowLabel.rectTransform.offsetMin = new Vector2(leftInset + 1.1f, -1.1f);
        slot.ShadowLabel.rectTransform.offsetMax = new Vector2(-12.9f, -1.1f);
        slot.Pip.gameObject.SetActive(!isMajorBanner);

        float prefW = Mathf.Clamp(slot.MainLabel.GetPreferredValues(cleanText).x + (isMajorBanner ? 34f : 38f), isMajorBanner ? 170f : 96f, 520f);
        float pillH = (isMajorBanner ? 30f : 24f) * Mathf.Lerp(1f, fScale, 0.6f);
        slot.Rect.sizeDelta = new Vector2(prefW, pillH);

        slot.Rect.anchoredPosition = initialScreen;
        slot.Rect.localScale = Vector3.one;
        slot.Rect.SetAsLastSibling();
        if (slot.Root.activeSelf != visibleNow)
            slot.Root.SetActive(visibleNow);
    }

    private static void NudgeNearbyActiveSlotsUpward(Vector2 newPos, float stepY)
    {
        for (int i = 0; i < PoolCapacity; i++)
        {
            var existing = Slots[i];
            if (existing == null || !existing.Active || !existing.Root.activeSelf)
                continue;

            float dx = Mathf.Abs(existing.CurrentScreenPos.x - newPos.x);
            float dy = Mathf.Abs(existing.CurrentScreenPos.y - newPos.y);
            if (dx <= 190f && dy <= 34f)
                existing.TargetStackOffsetY += stepY;
        }
    }

    // ANIMATION_TICK
    private static void TickActiveSlots(float3 playerPos)
    {
        float now = Time.unscaledTime;
        float dt = Mathf.Clamp(Time.unscaledDeltaTime, 0.001f, 0.08f);

        for (int i = 0; i < PoolCapacity; i++)
        {
            var slot = Slots[i];
            if (slot == null || !slot.Active)
                continue;

            float elapsed = now - slot.SpawnUnscaledTime;
            if (elapsed >= slot.Duration)
            {
                slot.Active = false;
                if (slot.Root.activeSelf)
                    slot.Root.SetActive(false);
                continue;
            }

            Vector2 baseCanvasPos = slot.FallbackScreenAnchor;
            bool inView = true;
            if (slot.UseWorldAnchor)
                inView = TryProjectWorldToCanvas(slot.WorldAnchor, playerPos, slot.StrictWorldOnly, out baseCanvasPos);

            if (!inView)
            {
                if (slot.Root.activeSelf)
                    slot.Root.SetActive(false);
                continue;
            }

            if (!slot.Root.activeSelf)
                slot.Root.SetActive(true);

            float t = Mathf.Clamp01(elapsed / slot.Duration);
            slot.CurrentStackOffsetY = Mathf.Lerp(slot.CurrentStackOffsetY, slot.TargetStackOffsetY, 1f - Mathf.Exp(-14f * dt));

            float riseCurve = 1f - Mathf.Pow(1f - t, 2.0f);
            float floatRiseY = riseCurve * 48f + slot.CurrentStackOffsetY;

            Vector2 finalPos = new(baseCanvasPos.x + slot.HorizontalJitter, baseCanvasPos.y + floatRiseY);
            slot.CurrentScreenPos = finalPos;
            slot.Rect.anchoredPosition = finalPos;

            float scale = t < 0.09f
                ? Mathf.Lerp(0.88f, 1.04f, t / 0.09f)
                : t < 0.20f
                    ? Mathf.Lerp(1.04f, 1.0f, (t - 0.09f) / 0.11f)
                    : 1.0f;
            slot.Rect.localScale = new Vector3(scale, scale, 1f);

            float alpha = t < 0.07f
                ? Mathf.Clamp01(t / 0.07f)
                : t > 0.70f
                    ? Mathf.Clamp01(1f - (t - 0.70f) / 0.30f)
                    : 1.0f;

            var c = slot.BaseColor;
            Color textTint = Color.Lerp(c, Color.white, slot.IsMajorBanner ? 0.18f : 0.08f);
            slot.MainLabel.color = new Color(textTint.r, textTint.g, textTint.b, alpha);
            slot.ShadowLabel.color = new Color(0f, 0f, 0f, alpha * 0.88f);
            slot.Backdrop.color = new Color(0.032f, 0.038f, 0.056f, alpha * (slot.IsMajorBanner ? 0.82f : 0.56f));
            slot.AccentLine.color = new Color(c.r, c.g, c.b, alpha * (slot.IsMajorBanner ? 0.90f : 0.52f));
            if (!slot.IsMajorBanner)
                slot.Pip.color = new Color(c.r, c.g, c.b, alpha * 0.96f);
        }
    }

    private static bool TryProjectWorldToCanvas(Vector3 worldPos, float3 playerPos, bool strictWorldOnly, out Vector2 canvasPos)
    {
        var cam = ResolveActiveCamera();
        if (IsUnityAlive(cam) && IsUnityAlive(_canvasRect))
        {
            Vector3 sp = cam!.WorldToScreenPoint(worldPos);
            if (sp.z > 0.10f &&
                RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvasRect!, new Vector2(sp.x, sp.y), null, out Vector2 localPt))
            {
                if (strictWorldOnly)
                {
                    if (Mathf.Abs(localPt.x) > 980f || Mathf.Abs(localPt.y) > 560f)
                    {
                        canvasPos = localPt;
                        return false;
                    }

                    canvasPos = localPt;
                    return true;
                }

                localPt.x = Mathf.Clamp(localPt.x, -820f, 820f);
                localPt.y = Mathf.Clamp(localPt.y, -420f, 440f);
                canvasPos = localPt;
                return true;
            }

            if (strictWorldOnly)
            {
                canvasPos = Vector2.zero;
                return false;
            }
        }
        else if (strictWorldOnly)
        {
            canvasPos = Vector2.zero;
            return false;
        }

        float dx = Mathf.Clamp((worldPos.x - playerPos.x) * 28f, -260f, 260f);
        float dz = Mathf.Clamp((worldPos.z - playerPos.z) * 20f, -160f, 220f);
        canvasPos = new Vector2(dx, 78f + dz);
        return true;
    }
}
