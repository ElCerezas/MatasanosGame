using System;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using FMODUnity;
using Blocks.Sessions.Common;

public class AlienStateManager : NetworkBehaviour
{
    private StateMachine stateMachine;
    public NetworkVariable<AlienStateEnum> currentActiveState = new NetworkVariable<AlienStateEnum>();
    private bool matchFinished = false;

    [Header("Health Settings")]
    [SerializeField] private NetworkVariable<float> currentHealth = new NetworkVariable<float>(100f);
    [SerializeField] private float maxHealth = 100f;
    
    private NetworkVariable<ulong> bloodBagID = new NetworkVariable<ulong>(0);
    private NetworkVariable<bool> isBloodbagFull = new NetworkVariable<bool>(false);

    [Header("Damage Settings")]
    [SerializeField] private float damageAmount = 0.5f;
    [SerializeField] private float criticalDamageMultiplier = 2f;
    private float damageRate = 2f;
    private float damageTimer = 0f;

    [Header("State Settings")]
    public float timeBetweenAttacks = 3f;
    [SerializeField] private float DesangradoThreshold = 10f;
    public Estornudo estornudoComponent;

    [Header("Calmant Settings")]
    [SerializeField] private float calmantDuration = 5f;
    [SerializeField] private float maxCalmant = 100f;
    [SerializeField] private NetworkVariable<float> currentCalmant = new NetworkVariable<float>(100f);

    [Header("Animations (Networked)")]
    [SerializeField] private Animator alienAnimator;
    [SerializeField] private float calmantAnimationDuration = 1f;

    [Header("Audio Estados (FMOD)")]
    [SerializeField] private FMODUnity.EventReference sonidoEstadoNormal;
    [SerializeField] private FMODUnity.EventReference sonidoEstadoAlterado;
    [SerializeField] private FMODUnity.EventReference sonidoEstornudo;
    private FMOD.Studio.EventInstance instanciaSonidoEstado;

    private NetworkVariable<float> targetSleepPercent = new NetworkVariable<float>(0f);
    private NetworkVariable<bool> isAlterated = new NetworkVariable<bool>(true);

    
    private float visualCalmantPercent = 0f;

    [Header("Debug")]
    [TextArea(6, 12)]
    [SerializeField] private string _debugStatus = "No iniciado";
    
    private NetworkVariable<FixedString512Bytes> networkedDebugStatus = new NetworkVariable<FixedString512Bytes>("No iniciado");

    private void UpdateDebugStatus()
    {
        if (!IsServer) return;

        string statusText =
            $"=== ALIEN {NetworkObjectId} ===\n" +
            $"Rol:           {(IsServer ? "SERVER" : "CLIENT")}\n" +
            $"Estado:        {currentActiveState.Value}\n" +
            $"HP:            {currentHealth.Value:F1} / {maxHealth}\n" +
            $"Calmant:       {currentCalmant.Value:F1} / {maxCalmant}\n" +
            $"BloodBag:      {(isBloodbagFull.Value ? $"Conectada (ID {bloodBagID.Value})" : "Sin bloodbag")}\n" +
            $"Multiplicador: {(!isBloodbagFull.Value ? $"{criticalDamageMultiplier}x (crítico)" : "1x (normal)")}\n" +
            $"DmgTimer:      {damageTimer:F2} / {damageRate}";

        networkedDebugStatus.Value = new FixedString512Bytes(statusText);
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        isAlterated.OnValueChanged += OnAlteratedStateChanged;
        ActualizarAudioEstado(isAlterated.Value);

        if (IsServer) 
        {
            currentHealth.Value = maxHealth;
            isAlterated.Value = true;
        }
        else
        {
            visualCalmantPercent = targetSleepPercent.Value;
            _debugStatus = networkedDebugStatus.Value.ToString();
        }

        EventBus.Subscribe<OnInject>(OnInjectionReceived);

        networkedDebugStatus.OnValueChanged += (oldVal, newVal) =>
        {
            _debugStatus = newVal.ToString();
        };

        currentHealth.OnValueChanged += (oldVal, newVal) =>
        {
            EventBus.Publish(new OnAlienHealthChanged
            {
                AlienID = NetworkObjectId,
                CurrentHealth = newVal,
                MaxHealth = maxHealth
            });
        };

        currentCalmant.OnValueChanged += (oldVal, newVal) =>
        {
            EventBus.Publish(new OnCalmantChanged
            {
                AlienID = NetworkObjectId,
                CurrentCalmant = newVal,
                MaxCalmant = maxCalmant
            });
        };

        currentActiveState.OnValueChanged += (oldVal, newVal) =>
        {
            EventBus.Publish(new OnAlienStateChanged
            {
                AlienID = NetworkObjectId,
                NewState = newVal
            });

            if (newVal == AlienStateEnum.Desangrado)
            {
                FMODUnity.RuntimeManager.StudioSystem.setParameterByName("AlienCritic", 2);
                FMODUnity.RuntimeManager.StudioSystem.flushCommands();
            }

            if (newVal == AlienStateEnum.Inquieto)
            {
                FMODUnity.RuntimeManager.StudioSystem.setParameterByName("AlienCritic", 1);
                FMODUnity.RuntimeManager.StudioSystem.flushCommands();
            }

            if (newVal == AlienStateEnum.Calmado)
            {
                FMODUnity.RuntimeManager.StudioSystem.setParameterByName("AlienCritic", 0);
                FMODUnity.RuntimeManager.StudioSystem.flushCommands();
            }

        };

        EventBus.Subscribe<OnBloodBagEmpty>(OnBloodBagEmptyReceived);
        EventBus.Subscribe<OnBloodBagSnapped>(OnBloodBagConnected);
        EventBus.Subscribe<OnBloodBagDetached>(OnBloodBagDetachedReceived);
        EventBus.Subscribe<TaraHealedEvent>(OnTaraHealed);
        EventBus.Subscribe<OnWoundFocoHealStarted>(WoundIsBeingHealed);
        EventBus.Subscribe<OnWoundFocoHealEnded>(WoundHealingEnded);
        EventBus.Subscribe<OnDienteUnSnap>(OnDienteUnSnapped);
        EventBus.Subscribe<VictoryEvent>(OnVictoryEvent);

        UpdateDebugStatus();
    }

    private void OnVictoryEvent(VictoryEvent @event)
    {
        matchFinished = true;
        alienAnimator.SetBool("Healed", true);
    }

    private void OnDienteUnSnapped(OnDienteUnSnap e)
    {
        if (!IsServer) return;
        if (e.UnSnappedTooth.CompareTag("GoodTeeth"))
        {
            estornudoComponent.ExecuteEstornudo();
        }
    }

    public override void OnNetworkDespawn()
    {
        isAlterated.OnValueChanged -= OnAlteratedStateChanged;
        if (instanciaSonidoEstado.isValid())
        {
            instanciaSonidoEstado.stop(FMOD.Studio.STOP_MODE.IMMEDIATE);
            instanciaSonidoEstado.release();
        }

        EventBus.Unsubscribe<OnInject>(OnInjectionReceived);
        EventBus.Unsubscribe<OnBloodBagEmpty>(OnBloodBagEmptyReceived);
        EventBus.Unsubscribe<OnBloodBagSnapped>(OnBloodBagConnected);
        EventBus.Unsubscribe<OnBloodBagDetached>(OnBloodBagDetachedReceived);
        EventBus.Unsubscribe<TaraHealedEvent>(OnTaraHealed);
        EventBus.Unsubscribe<OnWoundFocoHealStarted>(WoundIsBeingHealed);
        EventBus.Unsubscribe<OnWoundFocoHealEnded>(WoundHealingEnded);
        EventBus.Unsubscribe<OnDienteUnSnap>(OnDienteUnSnapped);
        EventBus.Unsubscribe<VictoryEvent>(OnVictoryEvent);
        base.OnNetworkDespawn();
    }

    private void Awake()
    {
        stateMachine = new StateMachine();
        estornudoComponent = GetComponent<Estornudo>();
    }

    private void Update()
    {
        if (alienAnimator != null)
        {
            float healthPercent = maxHealth > 0 ? currentHealth.Value / maxHealth : 0f;
            
            visualCalmantPercent = Mathf.MoveTowards(visualCalmantPercent, targetSleepPercent.Value, Time.deltaTime / calmantAnimationDuration);

            alienAnimator.SetFloat("Sleep%", visualCalmantPercent);
            alienAnimator.SetFloat("Health", healthPercent);
            alienAnimator.SetBool("Alterated", isAlterated.Value);
        }

        if (instanciaSonidoEstado.isValid())
        {
            instanciaSonidoEstado.set3DAttributes(FMODUnity.RuntimeUtils.To3DAttributes(transform.position));
        }

        if (!IsServer || stateMachine == null) return;
        if (matchFinished || currentActiveState.Value == AlienStateEnum.Dead) return;

        if (stateMachine.CurrentState == null)
        {
            var initialState = new InquietoState(stateMachine);
            stateMachine.Initialize(initialState);
            currentActiveState.Value = AlienStateEnum.Inquieto;
        }

        HandleCalmant();
        HandleDamageOverTime();
        stateMachine.Update();
        UpdateDebugStatus();
    }

    private void HandleCalmant()
    {
        if (currentCalmant.Value > 0)
        {
            float decayPerSecond = maxCalmant / calmantDuration;
            currentCalmant.Value -= decayPerSecond * Time.deltaTime;

            if (currentCalmant.Value <= 0)
            {
                currentCalmant.Value = 0f;
                UpdateCalmantStatusClientRpc(false);
                
                isAlterated.Value = true;
                targetSleepPercent.Value = 0f; 
                
                ChangeState(new InquietoState(stateMachine));
            }
        }
    }

    private void ChangeState(State newState)
    {
        if (!IsServer) return;
        if (currentActiveState.Value == AlienStateEnum.Dead) return;

        stateMachine.ChangeState(newState);
        if (newState is CalmState) currentActiveState.Value = AlienStateEnum.Calmado;
        else if (newState is AlteredState) currentActiveState.Value = AlienStateEnum.Alterado;
        else if (newState is CriticalState) currentActiveState.Value = AlienStateEnum.Critico;
        else if (newState is InquietoState) currentActiveState.Value = AlienStateEnum.Inquieto;
        else if (newState is EstornudoState) currentActiveState.Value = AlienStateEnum.Estornudo;
        else if (newState is DesangradoState) currentActiveState.Value = AlienStateEnum.Desangrado;
        else if (newState is DeadState) currentActiveState.Value = AlienStateEnum.Dead;
    }

    private void HandleDamageOverTime()
    {
        damageTimer += Time.deltaTime;

        if (damageTimer >= damageRate)
        {
            damageTimer -= damageRate;
            TakeDamage(ScaleDamageByPlayers(damageAmount, NetworkManager.ConnectedClientsIds.Count));
        }
    }

    public static float ScaleDamageByPlayers(float damage, int connectedPlayers)
    {
        int players = Mathf.Clamp(connectedPlayers, 1, 4);
        return damage * (players / 4f);
    }

    public void TakeDamage(float damage)
    {
        if (!IsServer) return;
        if (currentActiveState.Value == AlienStateEnum.Dead) return;

        float multiplier = !isBloodbagFull.Value ? criticalDamageMultiplier : 1f;
        currentHealth.Value -= (damage * multiplier);

        if (currentHealth.Value <= DesangradoThreshold && currentActiveState.Value != AlienStateEnum.Desangrado)
        {
            ChangeState(new DesangradoState(stateMachine, this));
        }

        if (currentHealth.Value <= 0)
        {
            currentHealth.Value = 0;
            HandleDeathClientRpc();
            ChangeState(new DeadState(stateMachine, this));
        }
    }

    [ClientRpc]
    private void HandleDeathClientRpc()
    {
        EventBus.Publish(new OnAlienDeath { AlienID = NetworkObjectId });
    }

    private void OnInjectionReceived(OnInject inject)
    {
        if (inject.VictimID != NetworkObjectId) return;
        ApplyInyeccion(inject.Type);
    }

    public void ApplyInyeccion(LiquidType type)
    {
        if (!IsServer || currentActiveState.Value == AlienStateEnum.Desangrado) return;
        switch (type)
        {
            case LiquidType.Calmante:
                UpdateCalmantStatusClientRpc(true);
                currentCalmant.Value = maxCalmant;
                
                isAlterated.Value = false;
                targetSleepPercent.Value = 1f;
                
                if (!(stateMachine.CurrentState is CalmState))
                    ChangeState(new CalmState(this.stateMachine));
                break;
            default:
                ChangeState(new AlteredState(this.stateMachine, this));
                break;
        }
    }

    public void OnBloodBagConnected(OnBloodBagSnapped e)
    {
        if (!IsServer) return;
        bloodBagID.Value = e.BloodBagID;
        isBloodbagFull.Value = true;
    }

    private void OnBloodBagDetachedReceived(OnBloodBagDetached e)
    {
        if (!IsServer) return;
        if (e.BloodBagID != bloodBagID.Value) return;
        
        isBloodbagFull.Value = false;
        bloodBagID.Value = 0;
    }

    private void OnBloodBagEmptyReceived(OnBloodBagEmpty e)
    {
        if (!IsServer) return;
        if (e.BloodBagID != bloodBagID.Value) return;
        
        isBloodbagFull.Value = false;
        ChangeState(new InquietoState(this.stateMachine));
    }

    private void OnTaraHealed(TaraHealedEvent data)
    {
        if (!IsServer) return;
        if (currentActiveState.Value == AlienStateEnum.Inquieto)
        {
            ChangeState(new AlteredState(this.stateMachine, this));
        }
    }

    public void WoundCreated()
    {
        if (!IsServer) return;
        if (currentActiveState.Value == AlienStateEnum.Desangrado) return;
        ChangeState(new AlteredState(this.stateMachine, this));
    }

    private void WoundIsBeingHealed(OnWoundFocoHealStarted started)
    {
        if (!IsServer) return;
        if (currentActiveState.Value == AlienStateEnum.Desangrado) return;
        ChangeState(new QuejidoConstanteState(this.stateMachine));
    }

    private void WoundHealingEnded(OnWoundFocoHealEnded ended)
    {
        if (!IsServer) return;
        if (currentActiveState.Value == AlienStateEnum.Desangrado) return;
        if (currentCalmant.Value > 0)
        {
            ChangeState(new CalmState(this.stateMachine));
        }
        else
        {
            ChangeState(new AlteredState(this.stateMachine, this));
        }
    }

    public void NotifyParasiteAttack()
    {
        if (!IsServer) return;
        NotifyParasiteClientRpc();
    }

    [ClientRpc]
    private void NotifyParasiteClientRpc()
    {
        EventBus.Publish(new OnAlienParasiteAttack { AlienID = NetworkObjectId });
    }

    [ClientRpc]
    private void UpdateCalmantStatusClientRpc(bool isCalmantActive)
    {
        if (isCalmantActive)
        {
            EventBus.Publish(new OnAlienCalmantUsed { AlienID = NetworkObjectId });
        }
        else
        {
            EventBus.Publish(new OnCalmantEnded { AlienID = NetworkObjectId });
        }
    }

    //AUDIO
    private void OnAlteratedStateChanged(bool oldVal, bool newVal)
    {
        ActualizarAudioEstado(newVal);
    }

    private void ActualizarAudioEstado(bool alterado)
    {
        if (instanciaSonidoEstado.isValid())
        {
            instanciaSonidoEstado.stop(FMOD.Studio.STOP_MODE.ALLOWFADEOUT);
            instanciaSonidoEstado.release();
        }

        FMODUnity.EventReference eventoAEjecutar = alterado ? sonidoEstadoAlterado : sonidoEstadoNormal;

        if (!eventoAEjecutar.IsNull)
        {
            instanciaSonidoEstado = FMODUnity.RuntimeManager.CreateInstance(eventoAEjecutar);
            instanciaSonidoEstado.set3DAttributes(FMODUnity.RuntimeUtils.To3DAttributes(transform.position));
            instanciaSonidoEstado.start();
        }
    }

    
}