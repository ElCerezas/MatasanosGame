using System.Collections.Generic;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using Unity.Services.Multiplayer;
using UnityEngine.Localization;

public class LobbyManager : InteractableItem
{
    private NetworkVariable<List<ulong>> playersReady = new NetworkVariable<List<ulong>>();
    private NetworkVariable<bool> isLobbyLocked = new NetworkVariable<bool>(false);
    private int numberOfPlayers = 1;
    private int numberOfPlayersText = 1;
    [SerializeField] private string m_GameSceneName = "MapaGold";
    [SerializeField] private TextMeshProUGUI m_TextMeshProUGUI;

    [Header("Audio (FMOD)")]
    [SerializeField] private FMODUnity.EventReference sonidoPartidaIniciada;

    [SerializeField] LocalizedString readyButtonText;
    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        if (IsServer)
        {
            playersReady.Value = new List<ulong>();
            GameManager.MatchInProgress = false;
        }
    }

    void LateUpdate()
    {
        // Solo el servidor conoce la lista de clientes y puede enviar ClientRpcs.
        if (!IsSpawned || !IsServer) return;

        numberOfPlayers = NetworkManager.ConnectedClientsIds.Count;
        if (numberOfPlayers == numberOfPlayersText) return;

        numberOfPlayersText = numberOfPlayers;
        UpdateTextClientRpc(playersReady.Value.Count, numberOfPlayers);

        // Si alguien se fue y los que quedan ya estaban listos, la partida debe arrancar.
        TryStartGame();
    }

    public override void Interact(ulong clientID)
    {
        base.Interact(clientID);
        CheckClientsReadyServerRpc(clientID);
    }

    [ServerRpc(RequireOwnership = false)]
    private void CheckClientsReadyServerRpc(ulong clientID, ServerRpcParams rpcParams = default)
    {
        if (isLobbyLocked.Value) return;

        List<ulong> updatedList = new List<ulong>(playersReady.Value);

        if (updatedList.Contains(clientID))
            updatedList.Remove(clientID);
        else
            updatedList.Add(clientID);

        playersReady.Value = updatedList;
        UpdateTextClientRpc(updatedList.Count, numberOfPlayers);

        TryStartGame();
    }

    private void TryStartGame()
    {
        if (!IsServer || isLobbyLocked.Value) return;

        int connected = NetworkManager.ConnectedClientsIds.Count;
        if (connected == 0) return;

        // Solo cuentan los listos que siguen conectados.
        int readyConnected = 0;
        foreach (ulong id in playersReady.Value)
        {
            if (NetworkManager.ConnectedClients.ContainsKey(id)) readyConnected++;
        }
        if (readyConnected < connected) return;

        isLobbyLocked.Value = true;
        GameManager.MatchInProgress = true;
        PlayStartGameSoundClientRpc();

        UpdateSessionStateToStarted();

        NetworkManager.Singleton.SceneManager.LoadScene(m_GameSceneName, UnityEngine.SceneManagement.LoadSceneMode.Single);
    }

    private async void UpdateSessionStateToStarted()
    {
        if (!IsServer || UIMultiplayerSessionManager.CurrentSession == null) return;

        try
        {
            var hostSession = UIMultiplayerSessionManager.CurrentSession.AsHost();
            hostSession.SetProperty("GameStarted", new SessionProperty("true", VisibilityPropertyOptions.Public));
            // Cierra la sesión para que nadie pueda unirse por ID a mitad de partida.
            hostSession.IsLocked = true;
            await hostSession.SavePropertiesAsync();
        }
        catch (System.Exception ex)
        {
            Debug.LogWarning($"[LobbyManager] Error al actualizar: {ex.Message}");
        }
    }

    [ClientRpc]
    private void UpdateTextClientRpc(int readyCount, int totalPlayers)
    {
        m_TextMeshProUGUI.text = $"{readyCount}/{totalPlayers} " + readyButtonText.GetLocalizedString();
    }

    public bool IsLobbyLocked()
    {
        return isLobbyLocked.Value;
    }

    public void RemovePlayerFromReady(ulong clientId)
    {
        if (!IsServer) return;

        List<ulong> updatedList = new List<ulong>(playersReady.Value);
        if (updatedList.Contains(clientId))
        {
            updatedList.Remove(clientId);
            playersReady.Value = updatedList;
            UpdateTextClientRpc(updatedList.Count, numberOfPlayers);
        }
    }

    [ClientRpc]
    private void PlayStartGameSoundClientRpc()
    {
        if (!sonidoPartidaIniciada.IsNull)
        {
            FMOD.Studio.EventInstance instInicio = FMODUnity.RuntimeManager.CreateInstance(sonidoPartidaIniciada);
            instInicio.start();
            instInicio.release();
        }
    }
}
