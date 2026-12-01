using Unity.Netcode;
using UnityEngine;

public partial class Carretilla : PoweredItem
{
    [SerializeField] private Transform elevadorCarretilla;
    [SerializeField] private float elevationSpeed = 2f;

    [Header("Límites de Movimiento")]
    [SerializeField] private float boostTime = 0.5f;
    [SerializeField] private Transform puntoSuperior;
    [SerializeField] private Transform puntoInferior;
    private float timer;


    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        isTurnedOn.OnValueChanged += OnTurnedOnChanged;
    }

    public override void OnNetworkDespawn()
    {
        isTurnedOn.OnValueChanged -= OnTurnedOnChanged;
        base.OnNetworkDespawn();
    }

    // El timer se reinicia en todos los peers al encenderse, así todos mueven el elevador igual.
    private void OnTurnedOnChanged(bool previous, bool current)
    {
        if (current) timer = boostTime;
    }

    public void Up()
    {
        if (!IsSpawned) return;

        if (IsServer)
            ApplyUp();
        else
            UpServerRpc();
    }

    [ServerRpc(RequireOwnership = false)]
    private void UpServerRpc()
    {
        ApplyUp();
    }

    private void ApplyUp()
    {
        timer = boostTime;
        isTurnedOn.Value = true;
    }

    void Update()
    {
        if (!IsSpawned) return;
        if (!isTurnedOn.Value) { ElevatorGoBack(); return; }
        MoveElevator();
    }

    private void ElevatorGoBack()
    {
        if (elevadorCarretilla.position == puntoInferior.position) return;
        timer -= Time.deltaTime;
        float speedMult = -timer / boostTime;

        float finalSpeed = ((elevationSpeed * speedMult) * Time.deltaTime);

        elevadorCarretilla.position = Vector3.MoveTowards(elevadorCarretilla.position, puntoInferior.position, finalSpeed);

        /*float minY = Mathf.Min(puntoInferior.position.y, puntoSuperior.position.y);
        float maxY = Mathf.Max(puntoInferior.position.y, puntoSuperior.position.y);

        float clampedY = Mathf.Clamp(targetY, minY, maxY);


        if (clampedY == minY || clampedY == maxY)
        {
            return;
        }*/
    }

    private void MoveElevator()
    {
        if (timer < 0)
        {
            // Solo el servidor puede escribir la NetworkVariable.
            if (IsServer) isTurnedOn.Value = false;
            return;
        }

        timer -= Time.deltaTime;
        float speedMult = timer / boostTime;

        float finalSpeed = ((elevationSpeed * speedMult) * Time.deltaTime);

        elevadorCarretilla.position = Vector3.MoveTowards(elevadorCarretilla.position, puntoSuperior.position, finalSpeed);
        /*
        timer -= Time.deltaTime;
        float speedMult = timer / boostTime;

        Vector3 currentPos = elevadorCarretilla.position;
        float targetY = currentPos.y + ((elevationSpeed * elevationSpeed) * Time.deltaTime);

        float minY = Mathf.Min(puntoInferior.position.y, puntoSuperior.position.y);
        float maxY = Mathf.Max(puntoInferior.position.y, puntoSuperior.position.y);

        float clampedY = Mathf.Clamp(targetY, minY, maxY);


        if (clampedY == minY || clampedY == maxY)
        {
            return;   
        }
        elevadorCarretilla.position = new Vector3(currentPos.x, clampedY, currentPos.z);*/
    }
}