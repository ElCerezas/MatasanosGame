using System.Collections.Generic;
using NUnit.Framework;

public class ConnectionRulesTests
{
    private const ulong Server = 0;

    [Test]
    public void ShouldRejectConnection_EnElLobby_Acepta()
    {
        Assert.IsFalse(GameManager.ShouldRejectConnection(false, 5, Server));
    }

    [Test]
    public void ShouldRejectConnection_ConLaPartidaEmpezada_Rechaza()
    {
        Assert.IsTrue(GameManager.ShouldRejectConnection(true, 5, Server));
    }

    [Test]
    public void ShouldRejectConnection_AlPropioHost_NuncaLoRechaza()
    {
        Assert.IsFalse(GameManager.ShouldRejectConnection(true, Server, Server));
    }

    [Test]
    public void GetClientsToSpawn_IncluyeLosQueHicieronTimeoutYSiguenConectados()
    {
        var connected = new HashSet<ulong> { 0, 1, 2 };

        var result = GameManager.GetClientsToSpawn(new ulong[] { 0, 1 }, new ulong[] { 2, 3 }, connected.Contains);

        CollectionAssert.AreEqual(new ulong[] { 0, 1, 2 }, result);
    }

    [Test]
    public void GetClientsToSpawn_NoDuplica()
    {
        var result = GameManager.GetClientsToSpawn(new ulong[] { 0, 1, 1 }, new ulong[] { 1 }, _ => true);

        CollectionAssert.AreEqual(new ulong[] { 0, 1 }, result);
    }

    [Test]
    public void GetClientsToSpawn_SinTimeouts_DevuelveLosQueCompletaron()
    {
        var result = GameManager.GetClientsToSpawn(new ulong[] { 0, 1 }, null, _ => true);

        CollectionAssert.AreEqual(new ulong[] { 0, 1 }, result);
    }
}
