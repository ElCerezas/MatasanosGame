using Unity.Netcode;
using UnityEngine;

public class ClientDisconnectNotifier : MonoBehaviour
{
    private void OnApplicationQuit()
    {
        var nm = NetworkManager.Singleton;
        if (nm == null || nm.IsServer || !nm.IsConnectedClient) return;

        Debug.Log("[ClientDisconnectNotifier] Cerrando conexión antes de salir.");
        nm.Shutdown();
    }
}
