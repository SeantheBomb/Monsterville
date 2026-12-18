using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class MeowMeowMeow : MonoBehaviour
{

    public int coinsNeeded = 0;

    public int unlockIndex = 0;

    public GameObject prize;

    public AudioClip successClip, failureClip;

    AudioSource audio;

    private void Start()
    {
        audio = GetComponent<AudioSource>();
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if(other.CompareTag("Player") == false)
        {
            return;
        }
        if(other.TryGetComponent(out CollectGold collect) && collect.goldAmount < coinsNeeded)
        {
            audio.PlayOneShot(failureClip);
            return;
        }
        if (prize != null)
        {
            GameObject spawn = Instantiate(prize, transform.position, transform.rotation);
            if(spawn.TryGetComponent(out UnlockEgg egg) )
            {
                egg.index = unlockIndex;
            }
        }
        //Destroy(gameObject);
        if(TryGetComponent(out SpriteRenderer view))
            view.enabled = false;
        other.GetComponent<KittykatHealth>().WinGame();
        audio.PlayOneShot(successClip);
        StartCoroutine(DelayShowWinScreen());
    }

    IEnumerator DelayShowWinScreen()
    {
        yield return new WaitForSeconds(1f);
        GameOverScreen.ShowWinScreen();
    }

}
