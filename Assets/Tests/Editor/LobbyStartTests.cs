using NUnit.Framework;

public class LobbyStartTests
{
    [Test]
    public void TodosLosConectadosListos_Arranca()
    {
        Assert.IsTrue(LobbyManager.AllConnectedPlayersReady(new ulong[] { 0, 1, 2 }, new ulong[] { 0, 1, 2 }));
    }

    [Test]
    public void FaltaUnoPorMarcarListo_NoArranca()
    {
        Assert.IsFalse(LobbyManager.AllConnectedPlayersReady(new ulong[] { 0, 1 }, new ulong[] { 0, 1, 2 }));
    }

    [Test]
    public void SeVaElUnicoQueNoEstabaListo_Arranca()
    {
        Assert.IsTrue(LobbyManager.AllConnectedPlayersReady(new ulong[] { 0, 1 }, new ulong[] { 0, 1 }));
    }

    [Test]
    public void UnListoQueYaSeDesconecto_NoCuentaPorOtro()
    {
        Assert.IsFalse(LobbyManager.AllConnectedPlayersReady(new ulong[] { 0, 1, 2 }, new ulong[] { 0, 1, 3 }));
    }

    [Test]
    public void ListosDuplicados_NoCuentanDosVeces()
    {
        Assert.IsFalse(LobbyManager.AllConnectedPlayersReady(new ulong[] { 0, 0 }, new ulong[] { 0, 1 }));
    }

    [Test]
    public void SinJugadoresConectados_NoArranca()
    {
        Assert.IsFalse(LobbyManager.AllConnectedPlayersReady(new ulong[] { 0 }, new ulong[0]));
        Assert.IsFalse(LobbyManager.AllConnectedPlayersReady(new ulong[0], null));
    }

    [Test]
    public void ListaDeListosNula_NoArranca()
    {
        Assert.IsFalse(LobbyManager.AllConnectedPlayersReady(null, new ulong[] { 0 }));
    }
}
