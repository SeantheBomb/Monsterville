using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;


[RequireComponent(typeof(TMP_Text))]
public class ShowGoldAmountText : MonoBehaviour
{

    TMP_Text text;

    MeowMeowMeow treasure;

    // Start is called before the first frame update
    void Start()
    {
        text = GetComponent<TMP_Text>();
        treasure = GetComponentInParent<MeowMeowMeow>();
        CollectGold.OnCollect += UpdateText;
        UpdateText(0);
    }

    private void OnDestroy()
    {
        CollectGold.OnCollect -= UpdateText;
    }

    void UpdateText(int goldAmount)
    {
        text.text = goldAmount.ToString();
        if(treasure != null)
        {
            text.text += " / " + treasure.coinsNeeded;
        }
    }
}
