using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

public class AimCamera : MonoBehaviour
{
    [SerializeField] private PlayerController player;
    [SerializeField] private CinemachineCamera freeLook;
    [SerializeField] private CinemachineCamera teethyAim;
    [SerializeField] private CinemachineCamera revolverAim;
    [SerializeField] private CinemachineOrbitalFollow orbit;
    [SerializeField] private CinemachineInputAxisController look;
    [SerializeField] private Transform aimTarget;
    [SerializeField] private float pivotHeight = 1.5f;
    [SerializeField] private float teethySensitivity = 0.85f;
    [SerializeField] private float revolverSensitivity = 0.6f;
    [SerializeField] private int livePriority = 20;
    [SerializeField] private float minRadius = 2.2f;
    [SerializeField] private float maxRadius = 7f;
    [SerializeField] private float zoomStep = 0.5f;
    [SerializeField] private float zoomSmoothTime = 0.12f;

    private float[] baseGains;
    private CinemachineCamera live;
    private float targetRadius;
    private float radiusVelocity;

    private void Start()
    {
        baseGains = new float[look.Controllers.Count];
        for (int i = 0; i < baseGains.Length; i++) baseGains[i] = look.Controllers[i].Input.Gain;
        targetRadius = orbit.Radius;
        Select(freeLook, 1f);
        Place();
    }

    private void LateUpdate()
    {
        if (player.IsAiming) Select(revolverAim, revolverSensitivity);
        else if (player.IsSwinging || player.IsThrowingTeethy) Select(teethyAim, teethySensitivity);
        else Select(freeLook, 1f);
        Zoom();
        Place();
    }

    private void Zoom()
    {
        if (live == freeLook && Mouse.current != null)
        {
            float scroll = Mouse.current.scroll.ReadValue().y;
            if (scroll != 0f) targetRadius = Mathf.Clamp(targetRadius - Mathf.Sign(scroll) * zoomStep, minRadius, maxRadius);
        }
        orbit.Radius = Mathf.SmoothDamp(orbit.Radius, targetRadius, ref radiusVelocity, zoomSmoothTime);
    }

    private void Select(CinemachineCamera cam, float sensitivity)
    {
        if (live != cam)
        {
            live = cam;
            freeLook.Priority = cam == freeLook ? livePriority : 0;
            teethyAim.Priority = cam == teethyAim ? livePriority : 0;
            revolverAim.Priority = cam == revolverAim ? livePriority : 0;
        }
        for (int i = 0; i < baseGains.Length; i++) look.Controllers[i].Input.Gain = baseGains[i] * sensitivity;
    }

    private void Place()
    {
        Vector3 pivot = player.transform.position + Vector3.up * pivotHeight;
        Quaternion view = Quaternion.Euler(orbit.VerticalAxis.Value, orbit.HorizontalAxis.Value, 0f);
        aimTarget.SetPositionAndRotation(pivot, view);
    }
}
