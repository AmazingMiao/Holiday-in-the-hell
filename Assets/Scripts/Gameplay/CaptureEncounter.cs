using System;
using MoreMountains.Feedbacks;
using UnityEngine;

public class CaptureEncounter : MonoBehaviour
{
    public static CaptureEncounter Instance { get; private set; }

    [SerializeField] private DemonSoul[] souls;
    [SerializeField] private MMF_Player burstSound;
    [SerializeField] private MMF_Player shatterSound;
    [SerializeField] private MMF_Player returnSound;

    private TeethyController teethy;
    private bool failing;

    public bool Active { get; private set; }
    public float TimeLeft { get; private set; }
    public float Duration { get; private set; }
    public int SoulsTotal { get; private set; }
    public int SoulsLeft { get; private set; }
    public int Captured { get; private set; }
    public int ImpsTotal => ImpController.All.Count;

    public event Action Started;
    public event Action<bool> Finished;

    private void Awake()
    {
        Instance = this;
    }

    public void Begin(ImpController target, TeethyController owner)
    {
        teethy = owner;
        Active = true;
        failing = false;
        bool leveled = GameFlow.Instance != null;
        GameFlow.Level level = leveled ? GameFlow.Instance.Current : default;
        Duration = target.CaptureTime * (leveled ? level.captureTime : 1f);
        TimeLeft = Duration;
        SoulsTotal = Mathf.Clamp(target.SoulCount + (leveled ? level.soulBonus : 0), 1, souls.Length);
        float pace = leveled ? level.soulSpeed : 1f;
        SoulsLeft = SoulsTotal;
        transform.position = Ground.Snap(owner.transform.position);
        float start = UnityEngine.Random.value * 360f;
        for (int i = 0; i < SoulsTotal; i++) souls[i].Burst(start + i * 360f / SoulsTotal, pace);
        burstSound.PlayFeedbacks();
        Started?.Invoke();
    }

    public void SoulShattered(Vector3 position)
    {
        if (!Active) return;
        shatterSound.GetFeedbackOfType<MMF_MMSoundManagerSound>().SetSequentialIndex(SoulsTotal - SoulsLeft);
        shatterSound.PlayFeedbacks(position);
        SoulsLeft--;
        if (SoulsLeft > 0) return;
        Active = false;
        Captured++;
        teethy.CaptureSucceeded();
        Finished?.Invoke(true);
    }

    public void Abort()
    {
        Active = false;
        failing = false;
        foreach (DemonSoul soul in souls) soul.Hide();
    }

    public void SoulGone()
    {
        if (!failing || DemonSoul.Active.Count > 0) return;
        failing = false;
        teethy.CaptureFailed();
    }

    private void Update()
    {
        if (!Active) return;
        TimeLeft = Mathf.Max(0f, TimeLeft - Time.deltaTime);
        if (TimeLeft > 0f) return;
        Active = false;
        failing = true;
        for (int i = 0; i < SoulsTotal; i++) souls[i].ReturnHome();
        returnSound.PlayFeedbacks();
        Finished?.Invoke(false);
    }
}
