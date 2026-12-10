using MoreMountains.Feedbacks;
using UnityEngine;

public class AnimationSounds : MonoBehaviour
{
    [SerializeField] private MMF_Player[] players;
    [SerializeField] private bool quietOnTitle;

    public void PlaySound(AnimationEvent e)
    {
        if (quietOnTitle && GameFlow.Instance != null && GameFlow.Instance.State == GameFlow.Phase.Title) return;
        if (e.animatorClipInfo.weight < e.floatParameter) return;
        if (e.intParameter > 0 && Random.Range(0, 100) >= e.intParameter) return;
        foreach (MMF_Player player in players)
        {
            if (player == null || player.name != e.stringParameter) continue;
            player.PlayFeedbacks();
            return;
        }
    }
}
