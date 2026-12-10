using UnityEngine;

public class ImpPortrait : MonoBehaviour
{
    [SerializeField] private Animator model;

    private void Awake()
    {
        model.fireEvents = false;
        model.cullingMode = AnimatorCullingMode.AlwaysAnimate;
    }
}
