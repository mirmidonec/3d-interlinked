using System.Collections;
using UnityEngine;
using UnityEngine.AI;

public class NpcBehaviour : Interactable
{
    public Transform doorTarget;
    public Transform chairTarget;
    public Transform sitPoint;

    private NavMeshAgent agent;
    private Animator animator;

    private bool hasOpenedDoor = false;
    public bool hasSat = false;
    public bool isDead = false;

    [SerializeField] private float interactionDistance;
    [SerializeField] private Door doorScript;

    [Header("Audio Settings")]
    public AudioSource footSource;
    public AudioClip[] walkClips;
    public AudioClip sitClip;
    private float footstepTimer = 0f;
    private float baseStepSpeed = 0.5f;

    public Device device;

    public PlayerController player;

    public GameObject Dialogue;

    private BoxCollider _box;
    public string Condition;
    public bool IsReplicant;

    [Header("Attack")]
    [SerializeField] private float runSpeed = 4.5f;
    [SerializeField] private float strikeDistance = 1.6f;
    [SerializeField] private float shakeDuration = 1.7f;
    [SerializeField] private float lungeDuration = 0.12f;
    public AudioSource source2;
    public AudioClip chase;
    public AudioClip final;

    public bool IsAttacking { get; private set; }

    private Camera _cam;
    private Transform _head;
    private Quaternion _camRot;
    private Quaternion _headRot0;
    private Vector3 _headScale;
    private Vector3 _lungeFrom;
    private float _lungeK;
    private float _shakePower;
    private float _camShake;
    private bool _lookAtNpc;
    private bool _shaking;
    private bool _lunging;

    protected override void Awake()
    {
        base.Awake();
        _box = GetComponent<BoxCollider>();
    }

    void Start()
    {
        agent = GetComponent<NavMeshAgent>();
        animator = GetComponent<Animator>();

        if (!isDead)
        {
            agent.SetDestination(doorTarget.position);
        }
    }

    void Update()
    {
        if (isDead || IsAttacking) return;

        animator.SetBool("isWalking", agent.velocity.magnitude > 0.1f);
        HandleFootsteps();
        if (isGoingBack)
        {
            return;
        }
        if (!hasOpenedDoor && Vector3.Distance(transform.position, doorTarget.position) < interactionDistance)
        {
            hasOpenedDoor = true;
            agent.isStopped = true;
            if (!doorScript.IsOpen)
            {
                doorScript.OnInteract();
            }
            StartCoroutine(ContinueAfterDelay(1.0f, chairTarget.position));
        }

        if (hasOpenedDoor && !hasSat && Vector3.Distance(transform.position, chairTarget.position) < interactionDistance)
        {
            hasSat = true;
            agent.isStopped = true;
            HandleSit();
        }
    }

    private void HandleFootsteps()
    {
        if (agent.velocity.magnitude < 0.1f || isDead) return;

        footstepTimer -= Time.deltaTime;
        if (footstepTimer <= 0f)
        {
            if (footSource != null && walkClips != null && walkClips.Length > 0)
            {
                footSource.pitch = Random.Range(0.8f, 1.5f);
                footSource.PlayOneShot(walkClips[Random.Range(0, walkClips.Length)]);
                footstepTimer = baseStepSpeed;
            }
        }
    }

    private IEnumerator ContinueAfterDelay(float delay, Vector3 nextTarget)
    {
        yield return new WaitForSeconds(delay);
        if (!isDead)
        {
            agent.isStopped = false;
            agent.SetDestination(nextTarget);
        }
    }

    public override void OnFocus()
    {
        Message = PauseMenu.CurrentLanguage == PauseMenu.Language.English
      ? "Talk to suspect"
      : "Поговорить с подозреваемым";
        _outline.enabled = true;

    }
    public override void OnLoseFocus()
    {
        _outline.enabled = false;
    }

    public DialogueSystem dialogue;
    public override void OnInteractAlt()
    {
        if (hasSat && device.IsOn && player.isSitting && !dialogue.IsDone)
        {
            player.IsDialogue = true;
            Cursor.lockState = CursorLockMode.Confined;
            Cursor.visible = true;
            Dialogue.SetActive(true);
            Message = "";
        }
        else if (dialogue.IsDone && !DialogueSystem.instance.iScHOICErEPLICANT)
        {
            Message = PauseMenu.CurrentLanguage == PauseMenu.Language.English
                ? "You can go home now"
                : "Можешь идти домой";

            QuestManager.Instance.CompleteStep(0);
            StandUpAndLeave();
        }
        else if (dialogue.IsDone && DialogueSystem.instance.iScHOICErEPLICANT)
        {
            Message = PauseMenu.CurrentLanguage == PauseMenu.Language.English
               ? "I need to kill him before he realizes."
               : "Можешь идти домой";
        }
        else
        {
            Message = PauseMenu.CurrentLanguage == PauseMenu.Language.English
                ? "Can't do this now"
                : "Сейчас это сделать нельзя";
        }

    }

    public void CloseDialogue()
    {
        player.IsDialogue = false;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        Dialogue.SetActive(false);
    }
    public void StandUpAndLeave()
    {
        if (isDead) return;

        StopAllCoroutines();

        if (!agent.enabled)
            agent.enabled = true;

        hasSat = false;
        hasOpenedDoor = false;
        StartCoroutine(StandUpAndGoBackRoutine());
    }

    public Transform startPos;
    public bool isGoingBack = false;

    private IEnumerator StandUpAndGoBackRoutine()
    {
        isGoingBack = true;
        animator.SetBool("isWalking", true);
        transform.position = sitPoint.position + sitPoint.forward * 0.5f;

        agent.isStopped = false;
        agent.SetDestination(doorTarget.position);

        while (Vector3.Distance(transform.position, doorTarget.position) > interactionDistance)
        {
            animator.SetBool("isWalking", agent.velocity.magnitude > 0.1f);
            yield return null;
        }

        if (!doorScript.IsOpen)
        {
            doorScript.OnInteract();
            yield return new WaitForSeconds(1f);
        }

        agent.SetDestination(startPos.position);
        yield return new WaitForSeconds(0.5f);
        doorScript.OnInteract();
        while (Vector3.Distance(transform.position, startPos.position) > 0.1f)
        {
            animator.SetBool("isWalking", agent.velocity.magnitude > 0.1f);
            yield return null;
        }

        animator.SetBool("isWalking", false);
        if (DayUI.Instance != null) DayUI.Instance.FinishDay(0.3f);
        else CameraEffectManager.Instance.StartEnd();
        Destroy(gameObject);
    }

    public void BeginAttack(string reason)
    {
        if (IsAttacking || isDead) return;
        IsAttacking = true;
        StopAllCoroutines();
        StartCoroutine(AttackRoutine(reason));
    }

    private static Transform FindDeep(Transform root, string part)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            if (t.name.ToLowerInvariant().Contains(part)) return t;
        return null;
    }

    private void RunStep()
    {
        footstepTimer -= Time.deltaTime;
        if (footstepTimer > 0f || footSource == null || walkClips == null || walkClips.Length == 0) return;
        footSource.pitch = Random.Range(1f, 1.6f);
        footSource.PlayOneShot(walkClips[Random.Range(0, walkClips.Length)]);
        footstepTimer = 0.26f;
    }

    private IEnumerator AttackRoutine(string reason)
    {
        if (DayUI.Instance != null) DayUI.Instance.BeginCutscene();
        else player.enabled = false;

        _cam = player.playerCamera != null ? player.playerCamera : Camera.main;
        _camRot = _cam.transform.rotation;
        _head = animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Head) : null;
        if (_head == null) _head = FindDeep(transform, "head");
        if (_head == null) _head = transform;
        _headScale = _head.localScale;
        if (_box != null) _box.enabled = false;
        _lookAtNpc = true;

        yield return new WaitForSeconds(1.2f);

        animator.ResetTrigger("sit");
        animator.SetBool("isWalking", true);
        animator.speed = 1.6f;

        Vector3 start = sitPoint.position + sitPoint.forward * 0.5f;
        NavMeshHit nh;
        if (NavMesh.SamplePosition(start, out nh, 2f, NavMesh.AllAreas)) start = nh.position;
        transform.position = start;
        transform.rotation = sitPoint.rotation;

        bool manual = false;
        if (!agent.enabled) agent.enabled = true;
        if (!agent.isOnNavMesh)
        {
            agent.enabled = false;
            manual = true;
        }
        else
        {
            agent.speed = runSpeed;
            agent.acceleration = 40f;
            agent.angularSpeed = 720f;
            agent.stoppingDistance = 0f;
            agent.isStopped = false;
        }

        if (source2 != null && chase != null)
        {
            source2.clip = chase;
            source2.loop = true;
            source2.Play();
        }

        float t = 0f;
        while (true)
        {
            t += Time.deltaTime;
            Vector3 target = _cam.transform.position;
            Vector3 flat = target - transform.position;
            flat.y = 0f;
            if (flat.magnitude <= strikeDistance) break;

            if (!manual && (t > 5f || (!agent.pathPending && agent.hasPath && agent.remainingDistance < 0.3f)))
            {
                agent.enabled = false;
                manual = true;
            }

            if (manual)
            {
                Vector3 dir = flat.normalized;
                transform.position += dir * runSpeed * Time.deltaTime;
                if (dir.sqrMagnitude > 0.001f)
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), 10f * Time.deltaTime);
            }
            else
            {
                NavMeshHit th;
                Vector3 dest = NavMesh.SamplePosition(target, out th, 3f, NavMesh.AllAreas) ? th.position : target;
                agent.SetDestination(dest);
            }

            RunStep();
            yield return null;
        }

        if (agent.enabled && agent.isOnNavMesh)
        {
            agent.isStopped = true;
            agent.ResetPath();
        }
        animator.SetBool("isWalking", false);
        animator.speed = 1f;
        if (source2 != null)
        {
            source2.Stop();
            source2.loop = false;
        }

        float f = 0f;
        while (f < 0.3f)
        {
            f += Time.deltaTime;
            Vector3 d = _cam.transform.position - transform.position;
            d.y = 0f;
            if (d.sqrMagnitude > 0.001f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(d), 12f * Time.deltaTime);
            yield return null;
        }

        _headRot0 = _head.localRotation;
        _shaking = true;
        float s = 0f;
        while (s < shakeDuration)
        {
            s += Time.deltaTime;
            float k = Mathf.Clamp01(s / shakeDuration);
            _shakePower = Mathf.Lerp(0.25f, 1f, k * k);
            _camShake = 0.12f * _shakePower;
            yield return null;
        }

        _lookAtNpc = false;
        _lungeFrom = _head.position;
        _lungeK = 0f;
        _lunging = true;
        _shakePower = 0.6f;
        _camShake = 1f;
        if (source2 != null && final != null) source2.PlayOneShot(final);

        float fov0 = _cam.fieldOfView;
        float lk = 0f;
        while (lk < 1f)
        {
            lk += Time.deltaTime / lungeDuration;
            float e = 1f - Mathf.Pow(1f - Mathf.Clamp01(lk), 3f);
            _lungeK = e;
            _cam.fieldOfView = Mathf.Lerp(fov0, 100f, e);
            yield return null;
        }

        float hold = 0f;
        while (hold < 0.5f)
        {
            hold += Time.deltaTime;
            _camShake = Mathf.Lerp(1f, 0.3f, hold / 0.5f);
            yield return null;
        }

        if (DayUI.Instance != null) DayUI.Instance.ShowDeath(reason);
    }

    private void LateUpdate()
    {
        if (!IsAttacking || _head == null || _cam == null) return;

        if (_lookAtNpc)
        {
            Vector3 d = _head.position - _cam.transform.position;
            if (d.sqrMagnitude > 0.01f)
                _camRot = Quaternion.Slerp(_camRot, Quaternion.LookRotation(d.normalized, Vector3.up), 1f - Mathf.Exp(-5f * Time.deltaTime));
        }

        Quaternion noise = Quaternion.identity;
        if (_camShake > 0.001f)
            noise = Quaternion.Euler(Random.Range(-1f, 1f) * _camShake * 3f, Random.Range(-1f, 1f) * _camShake * 3f, Random.Range(-1f, 1f) * _camShake * 2f);
        _cam.transform.rotation = _camRot * noise;

        if (_shaking && _head != transform)
        {
            _head.localRotation = _headRot0 * Quaternion.Euler(
                Random.Range(-1f, 1f) * 20f * _shakePower,
                Random.Range(-1f, 1f) * 40f * _shakePower,
                Random.Range(-1f, 1f) * 20f * _shakePower);
        }

        if (_lunging && _head != transform)
        {
            Vector3 target = _cam.transform.position + _camRot * Vector3.forward * 0.3f;
            _head.position = Vector3.Lerp(_lungeFrom, target, _lungeK);
            _head.localScale = _headScale * Mathf.Lerp(1f, 1.5f, _lungeK);
        }
    }

    public AudioClip dying;
    public void TakeDamage()
    {
        if (isDead || IsAttacking) return;

        isDead = true;
        GameState.SuspectKilled = true;
        if (GameState.SuspectIsReplicant) Achievements.Add("hired_gun"); else Achievements.Unlock("wrong_man");
        animator.SetBool("isWalking", false);
        animator.SetTrigger("die");
        footSource.PlayOneShot(dying);
        QuestManager.Instance.CompleteStep(1);

        if (agent.isActiveAndEnabled && agent.isOnNavMesh)
        {
            agent.isStopped = true;
            agent.enabled = false;
        }
        if (DayUI.Instance != null) DayUI.Instance.FinishDay(1.6f);
        else CameraEffectManager.Instance.StartEnd();
        Destroy(gameObject, 5f);
    }

    private void HandleSit()
    {
        animator.SetBool("isWalking", false);
        animator.SetTrigger("sit");

        transform.position = sitPoint.position;
        transform.rotation = sitPoint.rotation;

        _box.size = new Vector3(2f, 7.3f, 2f);
        _box.center = new Vector3(-0.1f, 3f, 0.02f);

        if (footSource != null && sitClip != null)
        {
            footSource.PlayOneShot(sitClip);
        }

        agent.enabled = false;

        QuestManager.Instance.CompleteStep(0);
        PlayerEntity.Instance.InteractDistance = 4.5f;
    }
}