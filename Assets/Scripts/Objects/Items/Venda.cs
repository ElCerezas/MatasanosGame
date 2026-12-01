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
        // NetworkObject se obtiene aquí: en el servidor no se ha llamado a PonerVenda,
        // y varios peers pueden pedirlo a la vez.
        if (NetworkObject != null && NetworkObject.IsSpawned)
            NetworkObject.Despawn();
    }
}
