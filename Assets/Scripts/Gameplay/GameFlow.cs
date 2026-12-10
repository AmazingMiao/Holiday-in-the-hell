using System;
using UnityEngine;
using UnityEngine.SceneManagement;

public class GameFlow : MonoBehaviour
{
    public enum Phase { Title, Playing, Over }
    public enum Outcome { None, AllCaptured, HuntOver, Starved, TimeUp }

    [Serializable]
    public struct Level
    {
        public string name;
        public int imps;
        public float starveTime;
        public float impSpeed;
        public float impSight;
        public float captureTime;
        public int soulBonus;
        public float soulSpeed;
    }

    private const string DifficultyKey = "Difficulty";

    public static GameFlow Instance { get; private set; }

    [SerializeField] private PlayerController player;
    [SerializeField] private CaptureEncounter encounter;
    [SerializeField] private HunterLounge lounge;
    [SerializeField] private ImpController[] imps;
    [SerializeField] private float huntTime = 300f;
    [SerializeField] private Level[] levels;
    [SerializeField] private int defaultLevel = 1;
    [SerializeField] private int tiers = 3;
    [SerializeField] private float endDelay = 2.5f;

    private float endAt = -1f;
    private bool rising;

    public Phase State { get; private set; } = Phase.Title;
    public Outcome Result { get; private set; }
    public float Hunger { get; private set; } = 1f;
    public float TimeLeft { get; private set; }
    public float HuntTime => huntTime;
    public int Difficulty { get; private set; }
    public int Levels => levels.Length;
    public Level Current => levels[Difficulty];
    public int Tiers => tiers;
    public int Left => ImpController.Remaining - ImpController.Escaped;

    public event Action Rising;
    public event Action Began;
    public event Action Ended;
    public event Action Fed;
    public event Action DifficultyChanged;

    private void Awake()
    {
        Instance = this;
        Difficulty = Mathf.Clamp(PlayerPrefs.GetInt(DifficultyKey, defaultLevel), 0, levels.Length - 1);
        TimeLeft = HuntTime;
        Time.timeScale = 1f;
    }

    private void OnEnable()
    {
        encounter.Finished += OnCapture;
    }

    private void OnDisable()
    {
        encounter.Finished -= OnCapture;
    }

    private void Start()
    {
        player.SetInput(false);
    }

    public void SetDifficulty(int level)
    {
        if (State != Phase.Title || rising) return;
        Difficulty = (level % levels.Length + levels.Length) % levels.Length;
        PlayerPrefs.SetInt(DifficultyKey, Difficulty);
        DifficultyChanged?.Invoke();
    }

    public void Rise()
    {
        if (State != Phase.Title || rising) return;
        if (lounge == null || !lounge.Lounging)
        {
            Begin();
            return;
        }
        rising = true;
        lounge.Risen += OnRisen;
        lounge.Rise();
        Rising?.Invoke();
    }

    private void OnRisen()
    {
        lounge.Risen -= OnRisen;
        Begin();
    }

    public void Begin()
    {
        if (State != Phase.Title) return;
        if (lounge != null && lounge.Lounging) lounge.Skip();
        State = Phase.Playing;
        for (int i = Current.imps; i < imps.Length; i++)
            if (imps[i] != null) imps[i].Dismiss();
        Hunger = 1f;
        TimeLeft = HuntTime;
        player.SetInput(true);
        Began?.Invoke();
    }

    private void OnCapture(bool success)
    {
        if (!success || State != Phase.Playing) return;
        Hunger = Mathf.Min(1f, (Mathf.Floor(Hunger * tiers + 0.001f) + 1f) / tiers);
        Fed?.Invoke();
    }

    private void Update()
    {
        if (State != Phase.Playing) return;
        if (endAt >= 0f)
        {
            if (Time.time >= endAt) End(ImpController.Remaining == 0 ? Outcome.AllCaptured : Outcome.HuntOver);
            return;
        }
        Hunger = Mathf.Max(0f, Hunger - Time.deltaTime / Current.starveTime);
        TimeLeft = Mathf.Max(0f, TimeLeft - Time.deltaTime);
        if (Hunger <= 0f) End(Outcome.Starved);
        else if (TimeLeft <= 0f) End(Outcome.TimeUp);
        else if (ImpController.All.Count > 0 && Left == 0) endAt = Time.time + endDelay;
    }

    private void End(Outcome outcome)
    {
        State = Phase.Over;
        Result = outcome;
        player.SetInput(false);
        Ended?.Invoke();
    }

    public void Restart()
    {
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    public void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
