using System.Collections;
using Unity.Netcode;
using UnityEngine;

[RequireComponent(typeof(PlayerController))]
[RequireComponent(typeof(PlayerInteractor))]
[RequireComponent(typeof(Rigidbody))]
public class PlayerStateManager : NetworkBehaviour
{
    PlayerController controller;
    PlayerInteractor interactor;
    PlayerHUDEffects HUD;
    PlayerCamera playerCamera;
    Rigidbody rb;

    [Header("Sound Events (3D)")]
    [SerializeField] FMODUnity.EventReference slipSound;
    [SerializeField] FMODUnity.EventReference knockdownSound;

    [Header("Ragdoll Settings")]
    [SerializeField] Animator animator;
    [SerializeField] float stunDuration = 0f;
    [SerializeField] float invulnerableTime = 3f;
    [SerializeField] float minimumForceToRagdoll;
    [SerializeField] private ParticleSystem bloodSlipParticles;
    [SerializeField] private ParticleSystem hitParticles;
    float invulnerableCountdown;

    // Estado de ragdoll replicado: solo el dueño decide, todos los peers lo aplican.
    private NetworkVariable<bool> isRagdolled = new NetworkVariable<bool>(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
    private void Awake()
    {
        controller = GetComponent<PlayerController>();
        interactor = GetComponent<PlayerInteractor>();
        playerCamera = GetComponent<PlayerCamera>();
        HUD = GetComponent<PlayerHUDEffects>();
        rb = GetComponent<Rigidbody>();
    }
    public override void OnNetworkSpawn()
    {
        isRagdolled.OnValueChanged += OnRagdollStateChanged;
        if (!IsOwner && isRagdolled.Value) ApplyRagdollVisuals(true);

        if (!IsOwner) return;
        gameObject.GetComponent<PlayerInput>().OnJumpPressed += RecoverJump;
        EventBus.Subscribe<OnInject>(OnPlayerInjected);
        EventBus.Subscribe<OnInsectExplosion>(OnInsectExplosion);
    }
    public override void OnNetworkDespawn()
    {
        isRagdolled.OnValueChanged -= OnRagdollStateChanged;
        if (IsOwner)
        {
            var input = GetComponent<PlayerInput>();
            if (input != null) input.OnJumpPressed -= RecoverJump;
        }

        EventBus.Unsubscribe<OnInject>(OnPlayerInjected);
        EventBus.Unsubscribe<OnInsectExplosion>(OnInsectExplosion);
        base.OnNetworkDespawn();
    }
    private void OnPlayerInjected(OnInject data)
    {
        if (data.VictimID != NetworkObjectId) return;
        ApplyInyeccion(data.Type);
    }
    public void EnterRagdollPublic(float ragdollTime)
    {
        EnterRagdoll(ragdollTime, true);
    }
    private void Update()
    {
        if (stunDuration > 0f)
            stunDuration -= Time.deltaTime;

        if (invulnerableCountdown > 0f)
            invulnerableCountdown -= Time.deltaTime;
    }

    private void OnRagdollStateChanged(bool previousValue, bool newValue)
    {
        // El dueño ya lo aplicó localmente al cambiar el valor.
        if (IsOwner) return;
        ApplyRagdollVisuals(newValue);
    }

    bool EnterRagdoll(float ragdollTime, bool overrideInvulnerability = false)
    {
        // Solo el dueño decide si entra en ragdoll; el resto lo recibe por isRagdolled.
        if (!IsOwner) return false;

        if (!overrideInvulnerability)
        {
            if (invulnerableCountdown > 0) return false;
        }

        stunDuration = ragdollTime;
        isRagdolled.Value = true;
        ApplyRagdollVisuals(true);

        return true;
    }

    void ApplyRagdollVisuals(bool active)
    {
        controller.Ragdoll(active);
        interactor.Ragdoll(active);
        playerCamera.Ragdoll(active);
        HUD.Ragdoll(active);

        if (active)
        {
            rb.constraints = RigidbodyConstraints.None;
            rb.freezeRotation = false;
            animator.enabled = false;
        }
        else
        {
            animator.enabled = true;
            rb.constraints = RigidbodyConstraints.FreezeRotation;
            rb.freezeRotation = true;
        }
    }
    void RecoverJump()
    {
        if (stunDuration > 0f) return;
        rb.constraints = RigidbodyConstraints.FreezeRotation;
        rb.freezeRotation = true;
        invulnerableCountdown = invulnerableTime;
        animator.enabled = false;

        ExitRagdoll();
    }
    void ExitRagdoll()
    {
        if (IsOwner) isRagdolled.Value = false;
        ApplyRagdollVisuals(false);
    }

    public void ApplyInyeccion(LiquidType type)
    {
        switch (type)
        {
            case LiquidType.Calmante:
                GetComponent<PlayerHUDEffects>().TriggerSleep(5f);
                EnterRagdoll(5f, true);
                break;
            case LiquidType.Estimulante:
                break;
        }
    }
    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    public void ReceiveInjectionServerRpc(int liquidTypeInt)
    {
        ReceiveInjectionClientRpc(liquidTypeInt);
    }

    [ClientRpc]
    private void ReceiveInjectionClientRpc(int liquidTypeInt)
    {
        if (!IsOwner) return;
        ApplyInyeccion((LiquidType)liquidTypeInt);
    }

    public void OnInsectExplosion(OnInsectExplosion data)
    {
        if (data.VictimID != NetworkObjectId) return;
    }

    // Se envía al dueño del jugador: él decide (invulnerabilidad, stun) y aplica la fuerza.
    [Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Everyone)]
    public void TriggerKnockdownRpc(float ragdollTime, Vector3 pushForce, Vector3 impactPoint, bool spawnParticles, float impactSpeed)
    {
        if (stunDuration > 0f) return;
        if (impactSpeed < minimumForceToRagdoll) return;
        if (!EnterRagdoll(ragdollTime)) return;
        rb.AddForce(pushForce, ForceMode.Impulse);
        KnockdownFXRpc(impactPoint, spawnParticles);
    }

    [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Everyone)]
    private void KnockdownFXRpc(Vector3 impactPoint, bool spawnParticles)
    {
        if (!knockdownSound.IsNull)
        {
            AudioManager.instance.PlayOneShotAtPosition(knockdownSound, transform.position);
        }
        if (spawnParticles && hitParticles != null)
        {
            StartCoroutine(PlayHitParticles(impactPoint));
        }
    }
    private void OnCollisionEnter(Collision collision)
    {
        if (stunDuration > 0f) return;

        if (collision.gameObject.TryGetComponent(out PhysicalItem _)) return;
        if (!IsOwner) return;

        Vector3 relativeVelocity = collision.relativeVelocity;
        float impactSpeed = relativeVelocity.magnitude;

        Vector3 impactPoint = collision.GetContact(0).point;
        Vector3 pushForce = relativeVelocity / 2;
        TriggerKnockdownRpc(3f, pushForce, impactPoint, true, impactSpeed);
    }

    // Se envía al dueño del jugador, que es quien simula su Rigidbody.
    [Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Everyone)]
    public void SlipServerRpc(float stunTime)
    {
        Slip(stunTime);
    }

    public void Slip(float stunTime)
    {
        if (stunDuration > 0f) return;
        if (!EnterRagdoll(stunTime)) return;
        Vector3 feetPosition = transform.position + Vector3.down * 0.5f;

        rb.AddForce(Vector3.up * 120f, ForceMode.Impulse);
        rb.AddForceAtPosition(transform.forward * 250f, feetPosition, ForceMode.Impulse);
        SlipFXRpc();
    }

    [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Everyone)]
    private void SlipFXRpc()
    {
        if (!slipSound.IsNull)
        {
            AudioManager.instance.PlayOneShotAtPosition(slipSound, transform.position);
        }
        StartCoroutine(PlaySlipParticles());
    }

    private IEnumerator PlaySlipParticles()
    {
        Transform originalParent = bloodSlipParticles.transform.parent;

        bloodSlipParticles.transform.SetParent(null, worldPositionStays: true);
        bloodSlipParticles.Play();

        yield return new WaitForSeconds(bloodSlipParticles.main.duration + bloodSlipParticles.main.startLifetime.constantMax);

        bloodSlipParticles.transform.SetParent(originalParent, worldPositionStays: false);
    }
    [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Everyone)]
    public void HitVFXRpc(Vector3 position)
    {
        StartCoroutine(PlayHitParticles(position));
    }

    private IEnumerator PlayHitParticles(Vector3 position)
    {
        Transform originalParent = hitParticles.transform.parent;
        Vector3 originalLocalPosition = hitParticles.transform.localPosition;
        Quaternion originalLocalRotation = hitParticles.transform.localRotation;

        hitParticles.transform.SetParent(null, worldPositionStays: true);
        hitParticles.transform.position = position;
        hitParticles.Play();

        yield return new WaitForSeconds(hitParticles.main.duration + hitParticles.main.startLifetime.constantMax);

        hitParticles.transform.SetParent(originalParent, worldPositionStays: false);
        hitParticles.transform.localPosition = originalLocalPosition;
        hitParticles.transform.localRotation = originalLocalRotation;
    }
    #region Audio RPCs

    [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Everyone)]
    private void PlayKnockdownSoundRpc(Vector3 position)
    {
        if (!knockdownSound.IsNull)
        {
            AudioManager.instance.PlayOneShotAtPosition(knockdownSound, position);
        }
    }

    #endregion
}