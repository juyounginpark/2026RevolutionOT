using UnityEngine;

public class DoorTrigger : MonoBehaviour
{
    public static event System.Action<GameObject> OnEntered;

    void OnTriggerEnter2D(Collider2D other)
    {
        OnEntered?.Invoke(other.transform.root.gameObject);
    }
}
