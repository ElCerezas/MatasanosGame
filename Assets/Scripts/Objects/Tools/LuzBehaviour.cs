using System;
using Unity.Netcode;
using UnityEngine;

public class LuzBehaviour : PoweredItem
{
    [Header("Raycast Settings")]
    public Transform originPoint;
    public float rayDistance = 10f;
    public LayerMask alienLayer;
    public LayerMask playerLayer;
    public LayerMask woundLayer;

    [Header("Timing Settings")]
    public float timeToCreateWound = 2f;
    public float playerBlindDuration = 2f;

    [Header("Visuals")]
    [SerializeField] Light Light;
    [SerializeField] Light Light2;
    [SerializeField] GameObject Textura;
    [SerializeField] ParticleSystem lightParticles;

    [Header("Audio (FMOD)")]
    [SerializeField] private FMODUnity.EventReference sonidoFocoLoop;
    private FMOD.Studio.EventInstance instanciaFoco;
    private bool estaSonando = false;

    private float alienTimer = 0f;
    private WoundFocoBehaviour currentWoundTarget = null;
    private AlienWoundManager currentAlienTarget = null;
    private ulong currentPlayerTarget = 0;

    // Solo en el servidor: herida que esta luz está curando ahora mismo.
    private ulong serverHealingWoundId = ulong.MaxValue;

    public override void OnNetworkSpawn()
    {
        isTurnedOn.OnValueChanged += (_, newVal) => UpdateLightState();
        UpdateLightState();

        if (instanciaFoco.isValid())
        {
            instanciaFoco.stop(FMOD.Studio.STOP_MODE.IMMEDIATE);
            instanciaFoco.release();
        }
        base.OnNetworkSpawn();
    }

    private void UpdateLightState()
    {
        bool active = hasPower.Value && isTurnedOn.Value;
        Light.enabled = active;
        Light2.enabled = active;
        if (active)
        {
            lightParticles.Play();
        }
        else
        {
            lightParticles.Stop();
            lightParticles.Clear(); 
        }
        if (Textura != null) Textura.SetActive(active);

        if (!active) StopCurrentHealing();

        // Solo el servidor dispara el sonido: antes lo pedía cada peer y el loop se reiniciaba una vez por jugador.
        if (!IsServer) return;

        if (!active) ServerStopHealing();

        if (active && !estaSonando)
        {
            PlayFocoSFXClientRpc(true, originPoint.position);
        }
        else if (!active && estaSonando)
        {
            PlayFocoSFXClientRpc(false, Vector3.zero);
        }
    }

    protected override void OnOwnershipChanged(ulong previous, ulong current)
    {
        base.OnOwnershipChanged(previous, current);

        // El antiguo dueño deja de hacer el raycast sin avisar: se corta la curación en el servidor
        // y el nuevo dueño vuelve a empezar si sigue enfocando la herida.
        currentWoundTarget = null;
        ResetAllTargets();
        if (IsServer) ServerStopHealing();
    }

    private void ServerStopHealing()
    {
        if (!IsServer || serverHealingWoundId == ulong.MaxValue) return;

        if (NetworkManager.Singleton.SpawnManager.SpawnedObjects.TryGetValue(serverHealingWoundId, out var obj))
            obj.GetComponent<WoundFocoBehaviour>()?.StopHealing();

        serverHealingWoundId = ulong.MaxValue;
    }

    public override void Interact(ulong clientID)
    {
        base.Interact(clientID);
    }

    void Update()
    {
        if (!IsOwner) return;
        if (!isTurnedOn.Value) return;
        EmitLight();

       
    }

    void EmitLight()
    {
        Ray ray = new Ray(originPoint.position, originPoint.forward);
        Debug.DrawRay(originPoint.position, originPoint.forward * rayDistance, Color.cyan);

        LayerMask combinedMask = playerLayer | alienLayer | woundLayer;

        if (Physics.Raycast(ray, out RaycastHit hit, rayDistance, combinedMask))
        {
            if (IsLayerInMask(hit.collider.gameObject.layer, woundLayer) || hit.collider.GetComponent<WoundFocoBehaviour>() != null)
            {
                if (hit.collider.TryGetComponent<WoundFocoBehaviour>(out var herida))
                {
                    ResetAlienTargets(); 
                    currentPlayerTarget = 0;

                    if (currentWoundTarget != herida)
                    {
                        StopCurrentHealing();
                        currentWoundTarget = herida;
                        StartHealingServerRpc(herida.NetworkObjectId);
                    }
                    return;
                }
            }

            if (IsLayerInMask(hit.collider.gameObject.layer, playerLayer))
            {
                var playerNetObj = hit.collider.GetComponentInParent<NetworkObject>();
                if (playerNetObj != null)
                {
                    StopCurrentHealing();
                    ResetAlienTargets();
                    if (currentPlayerTarget != playerNetObj.NetworkObjectId)
                    {
                        currentPlayerTarget = playerNetObj.NetworkObjectId;
                        BlindPlayerServerRpc(playerNetObj.NetworkObjectId, playerBlindDuration);
                    }
                    return;
                }
            }

            if (IsLayerInMask(hit.collider.gameObject.layer, alienLayer))
            {
                var alien = hit.collider.GetComponentInParent<AlienWoundManager>();
                if (alien != null)
                {
                    StopCurrentHealing();
                    currentPlayerTarget = 0;
                    currentAlienTarget = alien;
                    
                    alienTimer += Time.deltaTime;
                    if (alienTimer >= timeToCreateWound)
                    {
                        alienTimer = 0f;
                        var netObj = alien.GetComponent<NetworkObject>();
                        if (netObj != null)
                            RequestNewWoundServerRpc(hit.point, hit.normal, netObj.NetworkObjectId);
                    }
                    return;
                }
            }
            
            StopCurrentHealing();
            ResetAllTargets();
        }
        else
        {
            StopCurrentHealing();
            ResetAllTargets();
        }
    }

    void StopCurrentHealing()
    {
        if (currentWoundTarget != null)
        {
            StopHealingServerRpc(currentWoundTarget.NetworkObjectId);
            currentWoundTarget = null;
        }
    }

    [ServerRpc]
    void BlindPlayerServerRpc(ulong victimNetObjId, float duration)
    {
        BlindPlayerClientRpc(victimNetObjId, duration);
    }

    [ClientRpc]
    void BlindPlayerClientRpc(ulong victimNetObjId, float duration)
    {
        EventBus.Publish(new OnPlayerBlinded
        {
            VictimID = victimNetObjId,
            Duration = duration
        });
    }

    void ResetAlienTargets()
    {
        currentAlienTarget = null;
        alienTimer = 0f;
    }

    void ResetAllTargets()
    {
        currentPlayerTarget = 0;
        ResetAlienTargets();
    }

    private bool IsLayerInMask(int layer, LayerMask mask)
    {
        return ((mask.value & (1 << layer)) > 0);
    }

    [ServerRpc]
    void StartHealingServerRpc(ulong woundNetId)
    {
        if (serverHealingWoundId != woundNetId) ServerStopHealing();

        if (NetworkManager.Singleton.SpawnManager.SpawnedObjects.TryGetValue(woundNetId, out var obj))
        {
            var wound = obj.GetComponent<WoundFocoBehaviour>();
            if (wound != null)
            {
                wound.StartHealing();
                serverHealingWoundId = woundNetId;
            }
        }
    }

    [ServerRpc(RequireOwnership = false)]
    void StopHealingServerRpc(ulong woundNetId)
    {
        if (NetworkManager.Singleton.SpawnManager.SpawnedObjects.TryGetValue(woundNetId, out var obj))
            obj.GetComponent<WoundFocoBehaviour>()?.StopHealing();

        if (serverHealingWoundId == woundNetId) serverHealingWoundId = ulong.MaxValue;
    }

    [ServerRpc]
    void RequestNewWoundServerRpc(Vector3 pos, Vector3 norm, ulong alienId)
    {
        if (NetworkManager.Singleton.SpawnManager.SpawnedObjects.TryGetValue(alienId, out var obj))
        {
            AlienWoundManager alien = obj.GetComponent<AlienWoundManager>();
            if (alien == null) alien = obj.GetComponentInChildren<AlienWoundManager>();

            if (alien != null)
            {
                alien.GenerateWound(pos, norm);
                alien.GetComponent<AlienStateManager>()?.WoundCreated();
            }
        }
    }


    [Rpc(SendTo.ClientsAndHost)]
    private void PlayFocoSFXClientRpc(bool encender, Vector3 posicion)
    {
        if (encender)
        {
            if (instanciaFoco.isValid())
            {
                instanciaFoco.stop(FMOD.Studio.STOP_MODE.IMMEDIATE);
                instanciaFoco.release();
            }

            instanciaFoco = FMODUnity.RuntimeManager.CreateInstance(sonidoFocoLoop);
            instanciaFoco.set3DAttributes(FMODUnity.RuntimeUtils.To3DAttributes(posicion));
            instanciaFoco.start();
            estaSonando = true;
        }
        else
        {
            if (instanciaFoco.isValid())
            {
                instanciaFoco.stop(FMOD.Studio.STOP_MODE.ALLOWFADEOUT);
                instanciaFoco.release();
            }
            estaSonando = false;
        }
    }
}