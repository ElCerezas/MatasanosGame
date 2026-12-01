using UnityEngine;

public class InyeccionCollider : MonoBehaviour
{
    [SerializeField] private InyeccionItem inyeccionItem;

    void OnTriggerEnter(Collider other)
    {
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
