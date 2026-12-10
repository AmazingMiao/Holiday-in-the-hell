using UnityEngine;

[RequireComponent(typeof(Canvas))]
[DefaultExecutionOrder(10000)]
public class CameraCanvas : MonoBehaviour
{
    [SerializeField] private Camera targetCamera;
    [SerializeField] private float margin = 0.02f;

    private Canvas canvas;

    public Camera Target => canvas != null && canvas.worldCamera != null ? canvas.worldCamera : targetCamera;

    private void Awake()
    {
        canvas = GetComponent<Canvas>();
        Bind();
    }

    private void LateUpdate()
    {
        Bind();
    }

    private void Bind()
    {
        Camera cam = targetCamera != null ? targetCamera : Camera.main;
        if (cam == null) return;
        if (canvas.renderMode != RenderMode.ScreenSpaceCamera) canvas.renderMode = RenderMode.ScreenSpaceCamera;
        if (canvas.worldCamera != cam) canvas.worldCamera = cam;
        float distance = cam.nearClipPlane + margin;
        if (!Mathf.Approximately(canvas.planeDistance, distance)) canvas.planeDistance = distance;
    }
}
