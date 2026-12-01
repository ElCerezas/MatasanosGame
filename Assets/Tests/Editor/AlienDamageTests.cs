using NUnit.Framework;

public class AlienDamageTests
{
    [TestCase(1, 25f)]
    [TestCase(2, 50f)]
    [TestCase(3, 75f)]
    [TestCase(4, 100f)]
    public void ScaleDamageByPlayers_EscalaConLosJugadoresConectados(int players, float expected)
    {
        Assert.AreEqual(expected, AlienStateManager.ScaleDamageByPlayers(100f, players), 0.0001f);
    }

    [TestCase(1)]
    [TestCase(2)]
    [TestCase(3)]
    public void ScaleDamageByPlayers_ConMenosDe4Jugadores_NoEsCero(int players)
    {
        Assert.Greater(AlienStateManager.ScaleDamageByPlayers(10f, players), 0f);
    }

    [Test]
    public void ScaleDamageByPlayers_SinJugadores_CuentaComoUno()
    {
        Assert.AreEqual(25f, AlienStateManager.ScaleDamageByPlayers(100f, 0), 0.0001f);
    }

    [Test]
    public void ScaleDamageByPlayers_ConMasDe4_NoPasaDelDanoCompleto()
    {
        Assert.AreEqual(100f, AlienStateManager.ScaleDamageByPlayers(100f, 6), 0.0001f);
    }
}
