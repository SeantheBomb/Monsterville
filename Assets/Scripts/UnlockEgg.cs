using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class UnlockEgg : MonoBehaviour
{

    public AvatarCatalog avatars;
    public int index;

    public SpriteRenderer view;

    // Start is called before the first frame update
    void Start()
    {
        Avatar avatar = avatars.GetAvatar(index);
        view.sprite = avatar.eggSprite;
        PlayerPrefs.SetInt($"Unlocked_{avatar.name}", 1);
    }

}
