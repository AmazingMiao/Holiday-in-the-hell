using UnityEngine;

public class SoulRow : MonoBehaviour
{
    private static readonly int ShatterParam = Animator.StringToHash("Shatter");
    private static readonly int ReturnParam = Animator.StringToHash("Return");
    private static readonly int SpawnState = Animator.StringToHash("Spawn");

    [SerializeField] private CaptureEncounter encounter;
    [SerializeField] private Animator[] souls;
    [SerializeField] private Camera view;
    [SerializeField] private float spacing = 1f;

    private int shown;

    private void Awake()
    {
        foreach (Animator soul in souls)
        {
            soul.fireEvents = false;
            soul.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            soul.gameObject.SetActive(false);
        }
        view.enabled = false;
    }

    private void OnEnable()
    {
        encounter.Started += OnStarted;
        encounter.Finished += OnFinished;
    }

    private void OnDisable()
    {
        encounter.Started -= OnStarted;
        encounter.Finished -= OnFinished;
    }

    private void OnStarted()
    {
        shown = Mathf.Min(encounter.SoulsTotal, souls.Length);
        for (int i = 0; i < souls.Length; i++)
        {
            Animator soul = souls[i];
            bool on = i < shown;
            soul.gameObject.SetActive(on);
            if (!on) continue;
            Vector3 p = soul.transform.localPosition;
            soul.transform.localPosition = new Vector3((i - (shown - 1) * 0.5f) * spacing, p.y, p.z);
            soul.Rebind();
            soul.Play(SpawnState, 0, 0f);
        }
        view.enabled = true;
    }

    private void OnFinished(bool success)
    {
        if (!success)
            for (int i = 0; i < shown; i++) souls[i].SetTrigger(ReturnParam);
        Invoke(nameof(Sleep), 0.6f);
    }

    private void Sleep()
    {
        if (!encounter.Active) view.enabled = false;
    }

    private void Update()
    {
        while (shown > encounter.SoulsLeft && shown > 0)
        {
            shown--;
            souls[shown].SetTrigger(ShatterParam);
        }
    }
}
