using Unity.Netcode;
using UnityEngine;

// Al cerrar el juego (ALT+F4) el cliente cierra su conexión de forma limpia.
// El servidor recibe OnClientDisconnectCallback y NetworkDisconnectHandler lo saca del lobby,
// así que no hace falta RPC ni esperar con Thread.Sleep.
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
