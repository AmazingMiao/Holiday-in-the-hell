using MoreMountains.Feedbacks;
using UnityEngine;

public class GameScreens : MonoBehaviour
{
    [SerializeField] private GameFlow flow;
    [SerializeField] private CaptureEncounter encounter;
    [SerializeField] private MMF_Player risePlayer;
    [SerializeField] private MMF_Player beginPlayer;
    [SerializeField] private MMF_Player endPlayer;

    private void OnEnable()
    {
        if (risePlayer != null) flow.Rising += risePlayer.PlayFeedbacks;
        flow.Began += beginPlayer.PlayFeedbacks;
        flow.Ended += endPlayer.PlayFeedbacks;
    }

    private void OnDisable()
    {
        if (risePlayer != null) flow.Rising -= risePlayer.PlayFeedbacks;
        flow.Began -= beginPlayer.PlayFeedbacks;
        flow.Ended -= endPlayer.PlayFeedbacks;
    }

}
