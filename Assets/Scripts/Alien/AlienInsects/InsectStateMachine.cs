using Unity.Netcode;
using UnityEngine;

public class InsectStateMachine : NetworkBehaviour
{
    [SerializeField] float minimumForceToExplode;
    [SerializeField] float speed = 1f;
    [SerializeField] float attackSpeed = 5f;
    [SerializeField] float detectionRadius = 5f;
    StateMachine stateMachine;
    public NetworkVariable<InsectStatesEnum> currentActiveState = new NetworkVariable<InsectStatesEnum>(InsectStatesEnum.Wander);

    [Header("Audio")]
    [SerializeField] private FMODUnity.EventReference sonidoParasitoAtaque;
    private FMOD.Studio.EventInstance instanciaSonidoAtaque;

    private Rigidbody rb;
    private Vector3 direction;
    private float timer;
    private GameObject detectedPlayer;

    private void PlayAtaqueSound()
    {
        if (sonidoParasitoAtaque.IsNull) return;

        StopAtaqueSound();

        instanciaSonidoAtaque = FMODUnity.RuntimeManager.CreateInstance(sonidoParasitoAtaque);
        instanciaSonidoAtaque.set3DAttributes(FMODUnity.RuntimeUtils.To3DAttributes(transform.position));
        instanciaSonidoAtaque.start();
    }

    private void StopAtaqueSound()
    {
        if (instanciaSonidoAtaque.isValid())
        {
            instanciaSonidoAtaque.stop(FMOD.Studio.STOP_MODE.ALLOWFADEOUT);
            instanciaSonidoAtaque.release();
        }
    }

    private void OnDestroy()
    {
        StopAtaqueSound();
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        currentActiveState.OnValueChanged += OnStateChanged;
        OnStateChanged(currentActiveState.Value, currentActiveState.Value);
    }

    public override void OnNetworkDespawn()
    {
        currentActiveState.OnValueChanged -= OnStateChanged;
        StopAtaqueSound();
        base.OnNetworkDespawn();
    }

    private void OnStateChanged(InsectStatesEnum oldState, InsectStatesEnum newState)
    {
        if (newState == InsectStatesEnum.Attack)
            PlayAtaqueSound();
        else
            StopAtaqueSound();
    }

    void Awake()
    {
        stateMachine = new StateMachine();
        rb = GetComponent<Rigidbody>();
    }
    
    private void Update()
    {
        if (!IsServer || stateMachine == null) return;
        if (stateMachine.CurrentState == null)
        {
            stateMachine.Initialize(new InsectWander(stateMachine, this));
        }
        stateMachine.Update();
    }
    
    private void ChangeState(State newState)
    {
        stateMachine.ChangeState(newState);
        if (newState is InsectWander) currentActiveState.Value = InsectStatesEnum.Wander;
        else if (newState is InsectAttack) currentActiveState.Value = InsectStatesEnum.Attack;
    }
    
    public void AttackPlayer()
    {
        // El jugador puede haberse desconectado o despawneado mientras le atacamos.
        if (detectedPlayer == null || !detectedPlayer.activeInHierarchy)
        {
            detectedPlayer = null;
            ChangeState(new InsectWander(stateMachine, this));
            return;
        }

        Vector3 direccionPlayer = (detectedPlayer.transform.position - transform.position).normalized;
        rb.linearVelocity = direccionPlayer * attackSpeed;
    }
    
    void CheckPlayer()
    {
        Collider[] hits = Physics.OverlapSphere(transform.position, detectionRadius);
        foreach(Collider hit in hits)
        {
            if (hit.CompareTag("Player"))
            {
                detectedPlayer = hit.gameObject;
                ChangeState(new InsectAttack(stateMachine, this));
                return;
            }
        }
    }
    
    public void WanderInsect()
    {
        // Se llama desde Update, así que el tiempo correcto es deltaTime.
        timer += Time.deltaTime;
        if (timer >= 2f)
        {
            NewWanderDirection();
            timer = 0f;
        }
        rb.linearVelocity = direction * speed;
        CheckPlayer();
    }
    
    void NewWanderDirection()
    {
        float angle = Random.Range(0f, 360f) * Mathf.Deg2Rad;
        direction = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
    }
    
    public Vector3 GetCurrentDirection()
    {
        return direction.normalized;
    }
    
    public void SetWanderDirection(Vector3 newDirection)
    {
        direction = newDirection.normalized;
    }
    
    public void ForceNewWanderDirection()
    {
        NewWanderDirection();
        timer = 0f;
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (!IsServer) return;

        if (collision.gameObject.CompareTag("Player"))
        {
            if (collision.gameObject.TryGetComponent<PlayerHUDEffects>(out var playerHUD))
                playerHUD.ParasiteHitClientRpc();
            if (NetworkObject != null && NetworkObject.IsSpawned)
                NetworkObject.Despawn();

            return;
        }

        Vector3 relativeVelocity = collision.relativeVelocity;
        if (relativeVelocity.magnitude > minimumForceToExplode)
        {
            if (NetworkObject != null && NetworkObject.IsSpawned)
                NetworkObject.Despawn();
        }
    }
}