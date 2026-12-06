using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Supports exploration and world-state flow by handling camera main.
/// </summary>
public class Camera_Main : MonoBehaviour
{
    private Vector2 angle = new Vector2(0f, 0f);

    public bool IsInspectingCharacter =>
        Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt);

    [SerializeField] private Transform Follow;
    [SerializeField] private float Distance = 5f;
    [SerializeField] private float CameraAngleYPOS;
    [SerializeField] private float CameraAngleYNEG;

    [Header("Zoom Settings")]
    [SerializeField] private float zoomSpeed = 2f;
    [SerializeField] private float minZoomDist = 2f;
    [SerializeField] private float maxZoomDist = 15f;

    [Header("Over-The-Shoulder Aim Settings")]
    [SerializeField] private float aimDistance = 2.2f;
    [SerializeField] private float aimRightOffset = 0.65f;
    [SerializeField] private float aimUpOffset = 0.25f;
    [SerializeField] private float aimTransitionSpeed = 10f;
    [SerializeField] private float lockOnAlignSpeed = 8f;

    [Header("Collision")]
    [SerializeField] private LayerMask collisionMask;
    [SerializeField] private float cameraRadius = 0.3f;
    [SerializeField] private float minDistance = 1f;

    private ExplorationShootAim shootAim;
    private float currentDistance;
    private float currentRightOffset;
    private float currentUpOffset;

    private void Start()
    {
        Cursor.lockState = CursorLockMode.Locked;
        currentDistance = Distance;

        if (Follow != null)
        {
            shootAim = Follow.GetComponentInParent<ExplorationShootAim>();
        }

        if (shootAim == null)
        {
            shootAim = FindObjectOfType<ExplorationShootAim>();
        }
    }

    private void Update()
    {
        // Bloquear control de cámara durante diálogos
        if (DialogueManager.Instance != null && DialogueManager.Instance.IsDialogueActive)
            return;

        bool isAiming = shootAim != null && shootAim.IsAiming;
        bool hasLockedTarget = isAiming && shootAim.HasTarget;

        // Si hay un enemigo fijado, alinear la cámara detrás del jugador; si no, permitir rotación libre con el mouse
        if (hasLockedTarget && Follow != null)
        {
            Vector3 toCamera = Follow.position - shootAim.CurrentTarget.position;
            toCamera.y = 0f;

            if (toCamera.sqrMagnitude > 0.001f)
            {
                float targetAngleXDeg = Mathf.Atan2(-toCamera.z, toCamera.x) * Mathf.Rad2Deg;
                float currentAngleXDeg = angle.x * Mathf.Rad2Deg;
                angle.x = Mathf.LerpAngle(currentAngleXDeg, targetAngleXDeg, Time.deltaTime * lockOnAlignSpeed) * Mathf.Deg2Rad;
            }
        }
        else
        {
            float horizontal = Input.GetAxis("Mouse X");
            if (horizontal != 0f)
            {
                angle.x += horizontal * Mathf.Deg2Rad;
            }
        }

        float vertical = Input.GetAxis("Mouse Y");
        if (vertical != 0f)
        {
            angle.y += vertical * Mathf.Deg2Rad;
            angle.y = Mathf.Clamp(angle.y, -CameraAngleYPOS * Mathf.Deg2Rad, CameraAngleYNEG * Mathf.Deg2Rad);
        }

        // Solo permitir zoom con la rueda cuando no se está apuntando
        if (!isAiming)
        {
            float scroll = Input.GetAxis("Mouse ScrollWheel");
            if (scroll != 0f)
            {
                Distance -= scroll * zoomSpeed;
                Distance = Mathf.Clamp(Distance, minZoomDist, maxZoomDist);
            }
        }
    }

    private void LateUpdate()
    {
        if (Follow == null)
            return;

        // Mantener la cámara quieta si hay diálogo activo
        if (DialogueManager.Instance != null && DialogueManager.Instance.IsDialogueActive)
            return;

        bool isAiming = shootAim != null && shootAim.IsAiming;

        float targetDistance = isAiming ? aimDistance : Distance;
        float targetRight = isAiming ? aimRightOffset : 0f;
        float targetUp = isAiming ? aimUpOffset : 0f;

        float lerpFactor = Time.deltaTime * aimTransitionSpeed;
        currentDistance = Mathf.Lerp(currentDistance, targetDistance, lerpFactor);
        currentRightOffset = Mathf.Lerp(currentRightOffset, targetRight, lerpFactor);
        currentUpOffset = Mathf.Lerp(currentUpOffset, targetUp, lerpFactor);

        Vector3 orbit = new Vector3(
            Mathf.Cos(angle.x) * Mathf.Cos(angle.y),
            -Mathf.Sin(angle.y),
            -Mathf.Sin(angle.x) * Mathf.Cos(angle.y)
        );

        Vector3 lookForward = -orbit.normalized;
        Vector3 camRight = Vector3.Cross(Vector3.up, lookForward).normalized;
        if (camRight.sqrMagnitude < 0.001f)
        {
            camRight = transform.right;
        }

        Vector3 shoulderPivot = Follow.position + Vector3.up * currentUpOffset + camRight * currentRightOffset;
        Vector3 desiredPosition = shoulderPivot + orbit * currentDistance;

        // Comprobar colisiones desde Follow.position hasta la posición final sobre el hombro
        Vector3 toDesired = desiredPosition - Follow.position;
        float desiredMag = toDesired.magnitude;
        if (desiredMag > 0.001f)
        {
            Vector3 castDir = toDesired / desiredMag;
            if (Physics.SphereCast(Follow.position, cameraRadius, castDir, out RaycastHit hit, desiredMag, collisionMask, QueryTriggerInteraction.Ignore))
            {
                float safeDistance = Mathf.Clamp(hit.distance - 0.15f, minDistance * 0.5f, desiredMag);
                desiredPosition = Follow.position + castDir * safeDistance;
            }
        }

        transform.position = desiredPosition;

        // Mirar a un punto focal paralelo al hombro para que el personaje quede encuadrado a la izquierda
        Vector3 focalPoint = shoulderPivot + lookForward * 15f;
        Vector3 lookDirection = focalPoint - transform.position;
        if (lookDirection.sqrMagnitude > 0.001f)
        {
            transform.rotation = Quaternion.LookRotation(lookDirection);
        }
    }
}