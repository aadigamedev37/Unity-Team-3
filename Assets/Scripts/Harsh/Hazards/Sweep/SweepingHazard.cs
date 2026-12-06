using UnityEngine;

/// <summary>
/// Moves a hazard back and forth around its initial local rotation.
/// </summary>
public class SweepingHazard : MonoBehaviour
{
    [Header("Sweep Configuration")]
    [SerializeField]
    private bool sweepEnabled = true;

    [SerializeField]
    private Vector3 rotationAxis = Vector3.up;

    [SerializeField]
    private float sweepAngle = 45f;

    [SerializeField]
    private float sweepSpeed = 30f;

    private Quaternion initialRotation;
    private float currentAngle;
    private float elapsedTime;

    private void Awake()
    {
        initialRotation = transform.localRotation;
        ResetSweep();
    }

    private void OnEnable()
    {
        ResetSweep();
    }

    private void Update()
    {
        if (!sweepEnabled)
        {
            return;
        }

        elapsedTime += Time.deltaTime;
        currentAngle = Mathf.PingPong(
            elapsedTime * sweepSpeed,
            sweepAngle * 2f) - sweepAngle;

        transform.localRotation =
            initialRotation *
            Quaternion.AngleAxis(currentAngle, rotationAxis.normalized);
    }

    public void ResetSweep()
    {
        elapsedTime = 0f;
        currentAngle = -sweepAngle;
        transform.localRotation = initialRotation;
    }
}