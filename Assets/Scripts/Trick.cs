using UnityEngine;

// 확률 판정 없음 — 닿은 개체를 GameFlow에 알려주기만 함
public class Trick : MonoBehaviour
{
    public static event System.Action<GameObject> OnPlayerTouched;

    void OnTriggerEnter2D(Collider2D other)
    {
        OnPlayerTouched?.Invoke(other.transform.root.gameObject);
    }
}
