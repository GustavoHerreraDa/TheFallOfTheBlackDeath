using System.Collections;
using UnityEngine;

/// <summary>
/// Maneja el apuntado y disparo en modo exploración para iniciar combate usando detección por Tag.
/// </summary>
public class ExplorationShootAim : MonoBehaviour
{
    [Header("Detección")]
    [SerializeField] private float detectionRadius = 12f;
    [SerializeField] private float detectionAngle = 60f;
    [SerializeField] private string enemyTag = "Enemy";
    [SerializeField] private LayerMask obstacleMask;

    [Header("Animación y Transición")]
    [SerializeField] private string aimBoolParameter = "IsAiming";
    [SerializeField] private string shootTriggerParameter = "Shoot";
    [SerializeField] private float preBattleShootDelay = 0.4f;

    [Header("Feedback Visual")]
    [SerializeField] private GameObject targetIndicator;
    [SerializeField] private float indicatorHeightOffset = 1.2f;

    public bool IsAiming { get; private set; }
    public Transform CurrentTarget { get; private set; }
    public bool HasTarget => CurrentTarget != null;

    private bool isShooting = false;
    private PlayerControl playerControl;
    private Camera_Main cameraMain;
    private Transform mainCameraTransform;

    private void Start()
    {
        playerControl = GetComponent<PlayerControl>();

        GameObject cam = GameObject.FindGameObjectWithTag("MainCamera");
        if (cam != null)
        {
            mainCameraTransform = cam.transform;
            cameraMain = cam.GetComponent<Camera_Main>();
        }

        if (cameraMain == null)
        {
            cameraMain = FindObjectOfType<Camera_Main>();
            if (cameraMain != null && mainCameraTransform == null)
                mainCameraTransform = cameraMain.transform;
        }

        if (targetIndicator != null)
        {
            if (!targetIndicator.scene.IsValid())
            {
                targetIndicator = Instantiate(targetIndicator);
            }
            targetIndicator.SetActive(false);
        }
    }

    private void Update()
    {
        if (isShooting)
            return;

        if (playerControl == null || playerControl.stop || (cameraMain != null && cameraMain.IsInspectingCharacter))
        {
            if (IsAiming || HasTarget)
            {
                ResetAimState();
            }
            return;
        }

        if (Input.GetMouseButton(1))
        {
            IsAiming = true;
            UpdateAimAnimation(true);
            DetectBestTarget();

            if (Input.GetMouseButtonDown(0) && HasTarget)
            {
                StartCoroutine(ShootAndStartBattleRoutine(CurrentTarget));
            }
        }
        else if (IsAiming)
        {
            ResetAimState();
        }
    }

    private void DetectBestTarget()
    {
        Vector3 playerPos = transform.position;
        Vector3 origin = playerPos + Vector3.up * 1.2f;

        Vector3 camForward = mainCameraTransform != null ? mainCameraTransform.forward : transform.forward;
        Vector3 forward = Vector3.ProjectOnPlane(camForward, Vector3.up).normalized;
        if (forward.sqrMagnitude < 0.001f)
        {
            forward = transform.forward;
        }

        // Escanea todas las capas sin importar en qué layer de renderizado esté el enemigo
        Collider[] hits = Physics.OverlapSphere(playerPos, detectionRadius);

        Transform bestCandidate = null;
        float closestDistanceSqr = Mathf.Infinity;

        foreach (var hit in hits)
        {
            if (hit == null || hit.transform == transform || hit.transform.IsChildOf(transform))
                continue;

            Scene_Change sceneChange = hit.GetComponent<Scene_Change>();
            if (sceneChange == null) sceneChange = hit.GetComponentInParent<Scene_Change>();
            if (sceneChange == null) sceneChange = hit.GetComponentInChildren<Scene_Change>();

            if (sceneChange == null)
                continue;

            Transform enemyTransform = sceneChange.transform;

            if (!HasValidEnemyTag(hit.transform, enemyTransform))
                continue;

            FollowPlayer followPlayer = sceneChange.GetComponent<FollowPlayer>();
            if (followPlayer == null) followPlayer = hit.GetComponentInParent<FollowPlayer>();
            if (followPlayer == null) followPlayer = hit.GetComponentInChildren<FollowPlayer>();

            if (followPlayer != null && followPlayer.currentState == FollowPlayer.EnemyState.Death)
                continue;

            EnemiesGroup enemiesGroup = sceneChange.GetComponentInParent<EnemiesGroup>();
            if (enemiesGroup == null) enemiesGroup = sceneChange.GetComponentInChildren<EnemiesGroup>();
            if (enemiesGroup == null) enemiesGroup = hit.GetComponentInParent<EnemiesGroup>();
            if (enemiesGroup == null) enemiesGroup = hit.GetComponentInChildren<EnemiesGroup>();

            if (enemiesGroup != null && enemiesGroup.IsStunned)
                continue;

            Vector3 toEnemy = enemyTransform.position - playerPos;
            Vector3 toEnemyFlat = Vector3.ProjectOnPlane(toEnemy, Vector3.up);
            if (toEnemyFlat.sqrMagnitude < 0.001f)
                continue;

            float angle = Vector3.Angle(forward, toEnemyFlat.normalized);
            if (angle > detectionAngle * 0.5f)
                continue;

            Vector3 targetCenter = enemyTransform.position + Vector3.up * 1.2f;
            if (obstacleMask.value != 0 && Physics.Linecast(origin, targetCenter, obstacleMask, QueryTriggerInteraction.Ignore))
                continue;

            float distSqr = toEnemy.sqrMagnitude;
            if (distSqr < closestDistanceSqr)
            {
                closestDistanceSqr = distSqr;
                bestCandidate = enemyTransform;
            }
        }

        CurrentTarget = bestCandidate;

        if (targetIndicator != null)
        {
            if (CurrentTarget != null)
            {
                targetIndicator.transform.position = CurrentTarget.position + Vector3.up * indicatorHeightOffset;
                targetIndicator.SetActive(true);
            }
            else
            {
                targetIndicator.SetActive(false);
            }
        }
    }

    private bool HasValidEnemyTag(Transform hitTransform, Transform sceneChangeTransform)
    {
        if (string.IsNullOrEmpty(enemyTag))
            return true;

        if (hitTransform.CompareTag(enemyTag) || sceneChangeTransform.CompareTag(enemyTag))
            return true;

        Transform current = hitTransform.parent;
        while (current != null)
        {
            if (current.CompareTag(enemyTag))
                return true;
            if (current == sceneChangeTransform)
                break;
            current = current.parent;
        }

        return false;
    }

    private void ResetAimState()
    {
        IsAiming = false;
        CurrentTarget = null;

        if (targetIndicator != null)
        {
            targetIndicator.SetActive(false);
        }

        UpdateAimAnimation(false);
    }

    private IEnumerator ShootAndStartBattleRoutine(Transform target)
    {
        isShooting = true;

        if (playerControl != null)
        {
            playerControl.ToggleDialogueState(true);
        }

        if (target != null)
        {
            Vector3 dir = target.position - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.001f)
            {
                transform.rotation = Quaternion.LookRotation(dir);
            }
        }

        TriggerShootAnimation();

        if (preBattleShootDelay > 0f)
        {
            yield return new WaitForSeconds(preBattleShootDelay);
        }

        Scene_Change sceneChange = null;
        if (target != null)
        {
            sceneChange = target.GetComponent<Scene_Change>();
            if (sceneChange == null) sceneChange = target.GetComponentInParent<Scene_Change>();
            if (sceneChange == null) sceneChange = target.GetComponentInChildren<Scene_Change>();
        }

        if (sceneChange != null)
        {
            if (targetIndicator != null)
                targetIndicator.SetActive(false);

            sceneChange.TriggerBattle(playerControl);
        }
        else if (playerControl != null)
        {
            playerControl.ToggleDialogueState(false);
            ResetAimState();
        }

        isShooting = false;
    }

    private void UpdateAimAnimation(bool aiming)
    {
        if (playerControl != null && playerControl.anim != null &&
            HasAnimatorParameter(playerControl.anim, aimBoolParameter, AnimatorControllerParameterType.Bool))
        {
            playerControl.anim.SetBool(aimBoolParameter, aiming);
        }
    }

    private void TriggerShootAnimation()
    {
        if (playerControl != null && playerControl.anim != null &&
            HasAnimatorParameter(playerControl.anim, shootTriggerParameter, AnimatorControllerParameterType.Trigger))
        {
            playerControl.anim.SetTrigger(shootTriggerParameter);
        }
    }

    private bool HasAnimatorParameter(Animator animator, string parameterName, AnimatorControllerParameterType type)
    {
        if (animator == null || string.IsNullOrEmpty(parameterName))
            return false;

        foreach (var parameter in animator.parameters)
        {
            if (parameter.name == parameterName && parameter.type == type)
                return true;
        }

        return false;
    }
}