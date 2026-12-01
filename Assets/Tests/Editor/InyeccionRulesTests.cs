using NUnit.Framework;

public class InyeccionRulesTests
{
    [Test]
    public void CanFill_JeringuillaVaciaYMatrazConLiquido_SeLlena()
    {
        Assert.IsTrue(InyeccionItem.CanFill(LiquidType.Empty, LiquidType.Calmante));
    }

    [Test]
    public void CanFill_JeringuillaYaLlena_NoSeLlena()
    {
        Assert.IsFalse(InyeccionItem.CanFill(LiquidType.Calmante, LiquidType.Estimulante));
    }

    [Test]
    public void CanFill_MatrazVacio_NoSeLlena()
    {
        Assert.IsFalse(InyeccionItem.CanFill(LiquidType.Empty, LiquidType.Empty));
    }

    [Test]
    public void CanInject_Vacia_NoInyecta()
    {
        Assert.IsFalse(InyeccionItem.CanInject(LiquidType.Empty));
    }

    [Test]
    public void CanInject_ConLiquido_Inyecta()
    {
        Assert.IsTrue(InyeccionItem.CanInject(LiquidType.Betadine));
    }

    [Test]
    public void TresPeticionesDeInyeccion_SoloSeAplicaUna()
    {
        LiquidType syringe = LiquidType.Calmante;
        int applied = 0;

        for (int peer = 0; peer < 3; peer++)
        {
            if (!InyeccionItem.CanInject(syringe)) continue;
            applied++;
            syringe = LiquidType.Empty;
        }

        Assert.AreEqual(1, applied);
    }
}
