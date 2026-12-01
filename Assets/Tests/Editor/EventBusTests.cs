using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public class EventBusTests
{
    private struct TestEvent : IEvent { public int value; }
    private struct OtherTestEvent : IEvent { }

    private readonly List<string> calls = new List<string>();
    private Action<TestEvent> first;
    private Action<TestEvent> broken;
    private Action<TestEvent> last;
    private Action<OtherTestEvent> other;

    [SetUp]
    public void SetUp()
    {
        calls.Clear();
        first = e => calls.Add("first:" + e.value);
        broken = e =>
        {
            calls.Add("broken");
            throw new InvalidOperationException("Handler roto a propósito (test)");
        };
        last = e => calls.Add("last:" + e.value);
        other = e => calls.Add("other");
    }

    [TearDown]
    public void TearDown()
    {
        EventBus.Unsubscribe(first);
        EventBus.Unsubscribe(broken);
        EventBus.Unsubscribe(last);
        EventBus.Unsubscribe(other);
        Debug.unityLogger.logEnabled = true;
    }

    [Test]
    public void Publish_LlamaATodosLosSuscriptoresEnOrden()
    {
        EventBus.Subscribe(first);
        EventBus.Subscribe(last);

        EventBus.Publish(new TestEvent { value = 7 });

        CollectionAssert.AreEqual(new[] { "first:7", "last:7" }, calls);
    }

    [Test]
    public void Publish_UnHandlerQueFallaNoCortaAlResto()
    {
        EventBus.Subscribe(first);
        EventBus.Subscribe(broken);
        EventBus.Subscribe(last);

        Debug.unityLogger.logEnabled = false;
        Assert.DoesNotThrow(() => EventBus.Publish(new TestEvent { value = 1 }));
        Debug.unityLogger.logEnabled = true;

        CollectionAssert.AreEqual(new[] { "first:1", "broken", "last:1" }, calls);
    }

    [Test]
    public void Subscribe_DosVecesElMismoHandler_SeLlamaUnaSolaVez()
    {
        EventBus.Subscribe(first);
        EventBus.Subscribe(first);

        EventBus.Publish(new TestEvent { value = 2 });

        CollectionAssert.AreEqual(new[] { "first:2" }, calls);
    }

    [Test]
    public void Unsubscribe_DejaDeRecibirEventos()
    {
        EventBus.Subscribe(first);
        EventBus.Subscribe(last);
        EventBus.Unsubscribe(first);

        EventBus.Publish(new TestEvent { value = 3 });

        CollectionAssert.AreEqual(new[] { "last:3" }, calls);
    }

    [Test]
    public void Publish_SinSuscriptores_NoFalla()
    {
        Assert.DoesNotThrow(() => EventBus.Publish(new TestEvent { value = 4 }));
        Assert.IsEmpty(calls);
    }

    [Test]
    public void Publish_SoloLlegaALosSuscriptoresDeEseTipo()
    {
        EventBus.Subscribe(first);
        EventBus.Subscribe(other);

        EventBus.Publish(new OtherTestEvent());

        CollectionAssert.AreEqual(new[] { "other" }, calls);
    }
}
