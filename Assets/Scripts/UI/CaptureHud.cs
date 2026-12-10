using System.Collections.Generic;
using MoreMountains.Feedbacks;
using UnityEngine;
using UnityEngine.UI;

public class CaptureHud : MonoBehaviour
{
    [SerializeField] private PlayerController player;
    [SerializeField] private CaptureEncounter encounter;
    [SerializeField] private RectTransform canvasRect;
    [SerializeField] private CameraCanvas cameraCanvas;

    [SerializeField] private MMF_Player crosshairShow;
    [SerializeField] private MMF_Player crosshairHide;
    [SerializeField] private MMF_Player fangsHot;
    [SerializeField] private MMF_Player fangsCold;

    [SerializeField] private RectTransform lockMarker;
    [SerializeField] private float lockLift = 6f;
    [SerializeField] private MMF_Player lockOpen;
    [SerializeField] private MMF_Player lockClose;
    [SerializeField] private MMF_Player lockChomp;

    [SerializeField] private Image timerFill;
    [SerializeField] private RectTransform timerCap;
    [SerializeField] private float barWidth = 420f;
    [SerializeField] private Vector2 fillSpan = new Vector2(7f, 413f);
    [SerializeField] private MMF_Player timerShow;
    [SerializeField] private MMF_Player timerHide;

    [SerializeField] private MMF_Player bannerShatter;
    [SerializeField] private MMF_Player bannerCaptured;
    [SerializeField] private MMF_Player bannerAllCaptured;
    [SerializeField] private MMF_Player bannerEscaped;

    [SerializeField] private GameFlow flow;
    [SerializeField] private Text remaining;
    [SerializeField] private Text clock;

    [SerializeField] private Image hungerFill;
    [SerializeField] private Image hungerGlow;
    [SerializeField] private Vector2 hungerSpan = new Vector2(0f, 1f);
    [SerializeField] private float hungerGlowWidth = 0.012f;
    [SerializeField] private float hungerRise = 0.8f;
    [SerializeField] private MMF_Player hungerFed;
    [SerializeField] private MMF_Player hungerStarving;

    [SerializeField] private Text[] hintTexts;
    [SerializeField] private Image[] hintIcons;
    [SerializeField] private Sprite mouseLeft;
    [SerializeField] private Sprite mouseRight;
    [SerializeField] private float hintGap = 10f;

    private readonly List<RectTransform> hintOrder = new List<RectTransform>();
    private bool crosshairShown;
    private bool fangsShown;
    private bool locked;
    private ImpController lockTarget;
    private MMF_Player lockPlaying;
    private MMF_Player bannerPlaying;
    private int remainingShown = -1;
    private int clockShown = -1;
    private float hungerShown = 1f;
    private bool starving;
    private string hintShown;

    private void OnEnable()
    {
        encounter.Started += OnStarted;
        encounter.Finished += OnFinished;
        flow.Fed += hungerFed.PlayFeedbacks;
    }

    private void OnDisable()
    {
        encounter.Started -= OnStarted;
        encounter.Finished -= OnFinished;
        flow.Fed -= hungerFed.PlayFeedbacks;
    }

    private void OnStarted()
    {
        timerHide.StopFeedbacks();
        timerShow.PlayFeedbacks();
        ShowBanner(bannerShatter);
    }

    private void OnFinished(bool success)
    {
        timerShow.StopFeedbacks();
        timerHide.PlayFeedbacks();
        ShowBanner(!success ? bannerEscaped : encounter.Captured == encounter.ImpsTotal ? bannerAllCaptured : bannerCaptured);
    }

    private void ShowBanner(MMF_Player banner)
    {
        if (bannerPlaying != null)
        {
            bannerPlaying.StopFeedbacks();
            bannerPlaying.RestoreInitialValues();
        }
        bannerPlaying = banner;
        banner.PlayFeedbacks();
    }

    private static void Toggle(ref bool shown, bool show, MMF_Player on, MMF_Player off)
    {
        if (shown == show) return;
        shown = show;
        (show ? off : on).StopFeedbacks();
        (show ? on : off).PlayFeedbacks();
    }

    private void Update()
    {
        UpdateLock();
        Toggle(ref crosshairShown, (player.IsAiming || player.IsSwinging) && !locked, crosshairShow, crosshairHide);
        Toggle(ref fangsShown, player.IsAiming && player.AimSoul != null, fangsHot, fangsCold);
        if (encounter.Active) UpdateTimer();
        UpdateHint();
        UpdateRemaining();
        UpdateClock();
        UpdateHunger();
    }

    private void UpdateClock()
    {
        int s = Mathf.CeilToInt(flow.TimeLeft);
        if (s == clockShown) return;
        clockShown = s;
        clock.text = s / 60 + ":" + (s % 60).ToString("00");
    }

    private void UpdateRemaining()
    {
        int n = flow.Left;
        if (n == remainingShown) return;
        remainingShown = n;
        remaining.text = n.ToString();
    }

    private void UpdateHunger()
    {
        float target = flow.Hunger;
        hungerShown = target > hungerShown ? Mathf.MoveTowards(hungerShown, target, hungerRise * Time.deltaTime) : target;
        float fill = Mathf.Lerp(hungerSpan.x, hungerSpan.y, hungerShown);
        hungerFill.fillAmount = fill;
        hungerGlow.fillAmount = hungerShown > 0f ? fill + hungerGlowWidth : 0f;
        bool low = flow.State == GameFlow.Phase.Playing && target < 1f / flow.Tiers;
        if (low == starving) return;
        starving = low;
        if (low)
        {
            hungerStarving.PlayFeedbacks();
            return;
        }
        hungerStarving.StopFeedbacks();
        hungerStarving.RestoreInitialValues();
    }

    private void PlayLock(MMF_Player next)
    {
        if (lockPlaying != null) lockPlaying.StopFeedbacks();
        lockPlaying = next;
        next.PlayFeedbacks();
    }

    private void UpdateLock()
    {
        ImpController target = player.IsSwinging ? player.LockTarget : null;
        if (target != null && (!locked || target != lockTarget))
        {
            locked = true;
            lockTarget = target;
            PlayLock(lockOpen);
        }
        else if (target == null && locked)
        {
            locked = false;
            PlayLock(player.IsThrowingTeethy ? lockChomp : lockClose);
        }
        if (lockTarget == null) return;
        Vector3 sp = player.Cam.WorldToScreenPoint(lockTarget.Center);
        if (sp.z > 0f && RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, sp, cameraCanvas.Target, out Vector2 local))
            lockMarker.anchoredPosition = local + Vector2.up * lockLift;
    }

    private void UpdateTimer()
    {
        float k = Mathf.Clamp01(encounter.TimeLeft / encounter.Duration);
        float x = Mathf.Lerp(fillSpan.x, fillSpan.y, k);
        timerFill.fillAmount = x / barWidth;
        bool moving = k > 0.002f && k < 0.998f;
        if (timerCap.gameObject.activeSelf != moving) timerCap.gameObject.SetActive(moving);
        timerCap.anchoredPosition = new Vector2(x, timerCap.anchoredPosition.y);
    }

    private string Hint()
    {
        if (player.IsSwinging) return "{L}Throw";
        if (player.IsAiming) return "{L}Fire";
        if (player.HasTeethy) return "{R}Swing";
        if (encounter.Active) return "{R}Aim";
        return "";
    }

    private void UpdateHint()
    {
        string hint = Hint();
        if (hint == hintShown) return;
        hintShown = hint;
        hintOrder.Clear();
        int texts = 0;
        int icons = 0;
        int i = 0;
        while (i < hint.Length)
        {
            if (hint[i] == '{')
            {
                int close = hint.IndexOf('}', i);
                if (icons < hintIcons.Length)
                {
                    Image icon = hintIcons[icons++];
                    icon.sprite = hint[i + 1] == 'L' ? mouseLeft : mouseRight;
                    hintOrder.Add(icon.rectTransform);
                }
                i = close + 1;
                continue;
            }
            int next = hint.IndexOf('{', i);
            if (next < 0) next = hint.Length;
            string part = hint.Substring(i, next - i).Trim();
            i = next;
            if (part.Length == 0 || texts >= hintTexts.Length) continue;
            Text text = hintTexts[texts++];
            text.text = part;
            RectTransform rt = text.rectTransform;
            rt.sizeDelta = new Vector2(Mathf.Ceil(text.preferredWidth), rt.sizeDelta.y);
            hintOrder.Add(rt);
        }
        float x = 0f;
        foreach (RectTransform rt in hintOrder)
        {
            rt.anchoredPosition = new Vector2(x, rt.anchoredPosition.y);
            x += rt.sizeDelta.x + hintGap;
        }
        for (int k = 0; k < hintTexts.Length; k++)
            if (hintTexts[k].gameObject.activeSelf != k < texts) hintTexts[k].gameObject.SetActive(k < texts);
        for (int k = 0; k < hintIcons.Length; k++)
            if (hintIcons[k].gameObject.activeSelf != k < icons) hintIcons[k].gameObject.SetActive(k < icons);
    }
}
