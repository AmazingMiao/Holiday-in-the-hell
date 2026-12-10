using UnityEngine;

public class ForgeHammer : MonoBehaviour
{
    [SerializeField] private ScoreForge forge;
    [SerializeField] private float angle = 66f;
    [SerializeField] private float drop = 1.3f;

    private void LateUpdate()
    {
        transform.localRotation = Quaternion.AngleAxis(angle, Vector3.right);
        transform.localPosition = transform.parent != null ? transform.parent.InverseTransformDirection(Vector3.down) * drop : Vector3.down * drop;
    }

    public void Impact()
    {
        forge.Impact();
    }

    public void Dud()
    {
        forge.Dud();
    }
}
