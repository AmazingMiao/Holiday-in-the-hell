using System.Collections;
using MoreMountains.Feedbacks;
using UnityEngine;
using UnityEngine.UI;

public class ScoreForge : MonoBehaviour
{
    private static readonly int EnterParam = Animator.StringToHash("Enter");
    private static readonly int StrikeParam = Animator.StringToHash("Strike");
    private static readonly int FinalParam = Animator.StringToHash("Final");
    private static readonly int DudParam = Animator.StringToHash("Dud");

    [SerializeField] private Image title;
    [SerializeField] private Sprite[] titles;
    [SerializeField] private float titleScale = 0.42f;
    [SerializeField] private RectTransform label;
    [SerializeField] private Image[] cold;
    [SerializeField] private Image[] hot;
    [SerializeField] private Image[] flash;
    [SerializeField] private Sprite[] coldDigits;
    [SerializeField] private Sprite[] hotDigits;
    [SerializeField] private Sprite[] flashDigits;
    [SerializeField] private Image glow;
    [SerializeField] private float glowStrength = 0.85f;
    [SerializeField] private float digitAdvance = 150f;
    [SerializeField] private Animator hammer;
    [SerializeField] private Camera forgeCamera;
    [SerializeField] private RawImage hammerView;
    [SerializeField] private ParticleSystem embers;
    [SerializeField] private MMF_Player scoreIn;
    [SerializeField] private MMF_Player hit;
    [SerializeField] private MMF_Player finalHit;
    [SerializeField] private MMF_Player dud;
    [SerializeField] private MMF_Player returnIn;
    [SerializeField] private float slamDelay = 0.45f;
    [SerializeField] private float enterTime = 0.35f;
    [SerializeField] private float strikeLength = 0.5f;
    [SerializeField] private float firstInterval = 0.5f;
    [SerializeField] private float acceleration = 0.7f;
    [SerializeField] private float minInterval = 0.08f;
    [SerializeField] private float returnDelay = 0.6f;
    [SerializeField] private float pitchStep = 0.06f;

    private int count;
    private int total;
    private int shown;
    private Vector2 labelHome;

    public int Shown => shown;
    public float Heat { get; private set; }

    private void Awake()
    {
        labelHome = label.anchoredPosition;
    }

    public void Play(int captured, int all, GameFlow.Outcome outcome)
    {
        count = Mathf.Clamp(captured, 0, 99);
        total = Mathf.Max(1, all);
        shown = 0;
        Sprite t = titles[Mathf.Clamp((int)outcome - 1, 0, titles.Length - 1)];
        title.sprite = t;
        title.rectTransform.sizeDelta = t.rect.size * titleScale;
        label.anchoredPosition = labelHome - new Vector2(count >= 10 ? digitAdvance : 0f, 0f);
        Show(0, 0f);
        forgeCamera.enabled = true;
        hammerView.enabled = true;
        scoreIn.PlayFeedbacks();
        StartCoroutine(Run());
    }

    private void Show(int value, float heat)
    {
        Heat = heat;
        Set(0, value % 10, true, heat);
        Set(1, value / 10 % 10, value >= 10, heat);
        Color g = glow.color;
        g.a = heat * glowStrength;
        glow.color = g;
    }

    private void Set(int slot, int digit, bool visible, float heat)
    {
        cold[slot].sprite = coldDigits[digit];
        hot[slot].sprite = hotDigits[digit];
        flash[slot].sprite = flashDigits[digit];
        cold[slot].enabled = visible;
        hot[slot].enabled = visible;
        flash[slot].enabled = visible;
        Color c = hot[slot].color;
        c.a = heat;
        hot[slot].color = c;
    }

    private IEnumerator Run()
    {
        yield return new WaitForSecondsRealtime(slamDelay);
        if (count == 0)
        {
            hammer.SetTrigger(DudParam);
            yield break;
        }
        hammer.SetTrigger(EnterParam);
        yield return new WaitForSecondsRealtime(enterTime);
        float interval = firstInterval;
        for (int k = 1; k < count; k++)
        {
            hammer.speed = strikeLength / interval;
            hammer.SetTrigger(StrikeParam);
            yield return new WaitForSecondsRealtime(interval);
            interval = Mathf.Max(minInterval, interval * acceleration);
        }
        hammer.speed = 1f;
        hammer.SetTrigger(FinalParam);
    }

    public void Impact()
    {
        if (shown >= count) return;
        shown++;
        bool last = shown >= count;
        Show(shown, (float)shown / total);
        MMF_Player player = last ? finalHit : hit;
        if (!last)
        {
            MMF_MMSoundManagerSound sound = player.GetFeedbackOfType<MMF_MMSoundManagerSound>();
            if (sound != null)
            {
                float p = 1f + pitchStep * (shown - 1);
                sound.MinPitch = p;
                sound.MaxPitch = p;
            }
        }
        player.PlayFeedbacks();
        if (last)
        {
            embers.Play();
            StartCoroutine(Reveal());
        }
    }

    public void Dud()
    {
        dud.PlayFeedbacks();
        StartCoroutine(Reveal());
    }

    private IEnumerator Reveal()
    {
        yield return new WaitForSecondsRealtime(returnDelay);
        returnIn.PlayFeedbacks();
    }
}
