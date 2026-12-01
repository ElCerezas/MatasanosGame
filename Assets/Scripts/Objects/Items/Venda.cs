using Unity.Netcode;
using UnityEngine;

public class Venda : NetworkBehaviour
{
    public void PonerVenda()
    {
        if (!IsSpawned) return;
        DespawnVendaServerRpc();
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    void DespawnVendaServerRpc()
    {
        if (NetworkObject != null && NetworkObject.IsSpawned)
            NetworkObject.Despawn();
    }
}
