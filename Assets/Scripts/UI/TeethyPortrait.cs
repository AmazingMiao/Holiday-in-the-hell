using UnityEngine;

public class TeethyPortrait : MonoBehaviour
{
    [SerializeField] private Animator source;
    [SerializeField] private Animator mirror;

    private void Awake()
    {
        mirror.fireEvents = false;
        mirror.cullingMode = AnimatorCullingMode.AlwaysAnimate;
    }

    private void LateUpdate()
    {
        if (source == null || !source.isActiveAndEnabled) return;
        AnimatorStateInfo state = source.IsInTransition(0) ? source.GetNextAnimatorStateInfo(0) : source.GetCurrentAnimatorStateInfo(0);
        float time = state.loop ? Mathf.Repeat(state.normalizedTime, 1f) : Mathf.Min(state.normalizedTime, 1f);
        mirror.Play(state.fullPathHash, 0, time);
    }
}
