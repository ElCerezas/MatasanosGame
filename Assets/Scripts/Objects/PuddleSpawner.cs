using Unity.Netcode;
using UnityEngine;

public class PuddleSpawner : MonoBehaviour
{
    public static PuddleSpawner Instance;
    public GameObject puddleDecalPrefab;
    
    private void Awake() => Instance = this;
    
    public void SpawnPuddle(Vector3 position, Vector3 normal)
    {
        if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsServer) return;

        GameObject puddle = Instantiate(puddleDecalPrefab, position, Quaternion.FromToRotation(Vector3.up, normal));
        NetworkObject networkObject = puddle.GetComponent<NetworkObject>();
        networkObject.Spawn();
    }
}