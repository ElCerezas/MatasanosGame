using UnityEngine;

public class InyeccionCollider : MonoBehaviour
{
    [SerializeField] private InyeccionItem inyeccionItem;

    void OnTriggerEnter(Collider other)
    {
        // El trigger salta en todos los peers; solo el dueño de la jeringuilla actúa
        // para que la inyección o el llenado se envíen una sola vez.
        if (inyeccionItem == null || !inyeccionItem.IsSpawned || !inyeccionItem.IsOwner) return;

        if (other.CompareTag("Player"))
        {
            inyeccionItem.Inject(other.gameObject);
        }
        else if (other.CompareTag("Alien"))
        {
            inyeccionItem.Inject(other.gameObject);
        }
        else if (other.CompareTag("MixerFlask"))
        {
            inyeccionItem.FillFrom(other.GetComponent<MixerFlask>());
        }
    }
}
