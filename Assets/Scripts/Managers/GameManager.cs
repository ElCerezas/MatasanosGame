using UnityEngine;
using Unity.Netcode;
using UnityEngine.SceneManagement;
using System.Collections.Generic;

public class GameManager : NetworkBehaviour
{
    [SerializeField] private GameObject playerPrefab;
    [SerializeField] private List<GameObject> m_SpawnPositions = new List<GameObject>();
    private int currentSpawnIndex = 0;

    public static bool MatchInProgress = false;

    bool isCursorLocked = true;

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        if (!IsServer) return;

        NetworkManager.Singleton.ConnectionApprovalCallback = ApproveConnection;
        
        NetworkManager.Singleton.OnClientConnectedCallback += SpawnPlayerWithDefaultLogic;
        NetworkManager.Singleton.SceneManager.OnLoadEventCompleted += HandleSceneLoadCompleted;
    }
    private void HandleSceneLoadCompleted(string sceneName, LoadSceneMode loadSceneMode, List<ulong> clientsCompleted, List<ulong> clientsTimedOut)
    {
        GameObject[] spawnPoints = GameObject.FindGameObjectsWithTag("SpawnPoint");
        int spawnIndex = 0;

        var clientsToSpawn = GetClientsToSpawn(clientsCompleted, clientsTimedOut, id => NetworkManager.ConnectedClients.ContainsKey(id));

        foreach (ulong clientId in clientsToSpawn)
        {
            Vector3 spawnPos = Vector3.zero;
            Quaternion spawnRot = Quaternion.identity;

            if (spawnPoints != null && spawnPoints.Length > 0)
            {
                Transform selectedPoint = spawnPoints[spawnIndex % spawnPoints.Length].transform;
                spawnPos = selectedPoint.position;
                spawnRot = selectedPoint.rotation;
                spawnIndex++;
            }
            SpawnPlayer(clientId, spawnPos, spawnRot);
        }
    }

    public static bool ShouldRejectConnection(bool matchInProgress, ulong clientId, ulong serverClientId)
    {
        return matchInProgress && clientId != serverClientId;
    }

    public static List<ulong> GetClientsToSpawn(IEnumerable<ulong> clientsCompleted, IEnumerable<ulong> clientsTimedOut, System.Func<ulong, bool> isStillConnected)
    {
        var result = new List<ulong>();
        if (clientsCompleted != null)
        {
            foreach (ulong id in clientsCompleted)
                if (!result.Contains(id)) result.Add(id);
        }
        if (clientsTimedOut != null)
        {
            foreach (ulong id in clientsTimedOut)
            {
                if (result.Contains(id)) continue;
                if (isStillConnected == null || isStillConnected(id)) result.Add(id);
            }
        }
        return result;
    }

    private void ApproveConnection(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
    {
        if (ShouldRejectConnection(MatchInProgress, request.ClientNetworkId, NetworkManager.ServerClientId))
        {
            response.Approved = false;
            response.Reason = "La partida ya ha empezado.";
            return;
        }

        response.Approved = true;
        response.CreatePlayerObject = true;

        response.Position = GetNextSpawnPoint();
    }
    private Vector3 GetNextSpawnPoint()
    {
        if (m_SpawnPositions.Count == 0)
        {
            return new Vector3(UnityEngine.Random.Range(-3, 3), 2, UnityEngine.Random.Range(-3, 3));
        }

        Transform spawn = m_SpawnPositions[currentSpawnIndex].transform;
        currentSpawnIndex = (currentSpawnIndex + 1) % m_SpawnPositions.Count;
        return spawn.position;
    }
    private void SpawnPlayerWithDefaultLogic(ulong clientID)
    {
        if (ShouldRejectConnection(MatchInProgress, clientID, NetworkManager.ServerClientId))
        {
            NetworkManager.DisconnectClient(clientID, "La partida ya ha empezado.");
            return;
        }

        Vector3 spawnPos = Vector3.zero;
        Quaternion spawnRot = Quaternion.identity;

        GameObject[] spawnPoints = GameObject.FindGameObjectsWithTag("SpawnPoint");
        if (spawnPoints != null && spawnPoints.Length > 0)
        {
            Transform randomPoint = spawnPoints[Random.Range(0, spawnPoints.Length)].transform;
            spawnPos = randomPoint.position;
            spawnRot = randomPoint.rotation;
        }

        SpawnPlayer(clientID, spawnPos, spawnRot);
    }
    private void SpawnPlayer(ulong clientID, Vector3 position, Quaternion rotation)
    {
        if (!NetworkManager.ConnectedClients.TryGetValue(clientID, out var client)) return;
        if (client.PlayerObject != null) return;

        GameObject player = Instantiate(playerPrefab, position, rotation);
        player.GetComponent<NetworkObject>().SpawnAsPlayerObject(clientID, true);
    }

    public override void OnNetworkDespawn()
    {
        if (IsServer)
        {
            NetworkManager.ConnectionApprovalCallback -= ApproveConnection;
            NetworkManager.OnClientConnectedCallback -= SpawnPlayerWithDefaultLogic;
            NetworkManager.SceneManager.OnLoadEventCompleted -= HandleSceneLoadCompleted;
        }
        base.OnNetworkDespawn();
    }

    public void DisconnectClient()
    {
        NetworkManager.Shutdown();
    }

    public void StartClient()
    {
        NetworkManager.StartClient();
    }

    public void StartHost()
    {
        NetworkManager.StartHost();
    }

    public void Update()
    {
       
    }
}