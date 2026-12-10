using System.Collections.Generic;
using MoreMountains.Feedbacks;
using MoreMountains.Tools;
using UnityEngine;

public class DemonSoul : MonoBehaviour
{
    public static readonly List<DemonSoul> Active = new List<DemonSoul>();

    private static readonly int ShatterParam = Animator.StringToHash("Shatter");
    private static readonly int ReturnParam = Animator.StringToHash("Return");

    [SerializeField] private CaptureEncounter encounter;
    [SerializeField] private Animator animator;
    [SerializeField] private Collider hitCollider;
    [SerializeField] private Transform rig;
    [SerializeField] private MMF_Player burstFeedback;
    [SerializeField] private MMF_Player shatterFeedback;
    [SerializeField] private MMF_Player returnFeedback;

    public bool Alive { get; private set; }

    public static DemonSoul FindNear(Ray ray, float maxDistance)
    {
        DemonSoul best = null;
        float bestScore = 1f;
        foreach (DemonSoul soul in Active)
        {
            if (!soul.Alive) continue;
            Vector3 to = soul.transform.position - ray.origin;
            float dist = to.magnitude;
            if (dist > maxDistance + 0.5f) continue;
            float angle = Vector3.Angle(ray.direction, to);
            float allowed = Mathf.Atan2(0.32f, dist) * Mathf.Rad2Deg + 0.6f;
            float score = angle / allowed;
            if (score < bestScore)
            {
                bestScore = score;
                best = soul;
            }
        }
        return best;
    }

    public void Burst(float angle, float pace)
    {
        MMAutoRotate spin = rig.GetComponent<MMAutoRotate>();
        if (spin != null)
        {
            spin.RandomizeRotationSpeed = false;
            float sign = Mathf.Sign(spin.RotationSpeedMin.y);
            spin.RotationSpeed = new Vector3(0f, sign * Random.Range(Mathf.Abs(spin.RotationSpeedMin.y), Mathf.Abs(spin.RotationSpeedMax.y)) * pace, 0f);
        }
        rig.localRotation = Quaternion.Euler(0f, angle, 0f);
        rig.gameObject.SetActive(true);
        Alive = true;
        hitCollider.enabled = true;
        Active.Add(this);
        burstFeedback.PlayFeedbacks();
    }

    public void Shatter()
    {
        if (!Alive) return;
        Leave(ShatterParam, shatterFeedback);
        encounter.SoulShattered(transform.position);
    }

    public void ReturnHome()
    {
        if (Alive) Leave(ReturnParam, returnFeedback);
    }

    private void Leave(int trigger, MMF_Player feedback)
    {
        Alive = false;
        hitCollider.enabled = false;
        animator.SetTrigger(trigger);
        burstFeedback.StopFeedbacks();
        feedback.PlayFeedbacks();
    }

    public void Hide()
    {
        Alive = false;
        hitCollider.enabled = false;
        burstFeedback.StopFeedbacks();
        Active.Remove(this);
        rig.gameObject.SetActive(false);
    }

    public void Finish()
    {
        Active.Remove(this);
        rig.gameObject.SetActive(false);
        encounter.SoulGone();
    }
}
