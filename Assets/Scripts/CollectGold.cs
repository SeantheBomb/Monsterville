using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class CollectGold : MonoBehaviour
{
    public static System.Action<int> OnCollect;

    public int goldAmount = 0;

    bool hasCollected = false;


    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (hasCollected) return;
        if(collision.CompareTag("GoldCoin") == false) return;

        goldAmount++;
        Debug.Log($"CollectGold: Picked up coin {collision.name} with amount {goldAmount}");
        Destroy(collision.gameObject);
        OnCollect?.Invoke(goldAmount);
        hasCollected = true;
    }

    private void LateUpdate()
    {
        hasCollected = false;
    }
}
