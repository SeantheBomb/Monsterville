using System.Collections;
using System.Collections.Generic;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.UI;

public class KittykatMove : MonoBehaviour
{

    public float speed = 1f;

    public float jumpForce = 100f;

    public float jumpMultiplier = 1f;

    public AudioClip meow;

    [SerializeField] ButtonControl leftButton, rightButton, upButton;

    Rigidbody2D rb;

    AudioSource audio;

    bool isGrounded = false;

    //-1 = looking left, 1 = looking right. Remembers the last direction we moved
    public int facing = 1;

    float moveX, forceY;
    int frames;


    // Start is called before the first frame update
    void Start()
    {
        rb = GetComponent<Rigidbody2D>();
        audio = GetComponent<AudioSource>();
    }

    // Update is called once per frame
    void Update()
    {
        if (Input.GetKey(KeyCode.LeftArrow) || leftButton.pressed || Input.GetKey(KeyCode.A))
        {
            moveX = speed;
            facing = -1;
            //transform.position += Vector3.left * speed * Time.deltaTime;
            //rb.MovePosition(rb.position + Vector2.left * speed * Time.deltaTime);
        }
        else if (Input.GetKey(KeyCode.RightArrow) || rightButton.pressed || Input.GetKey(KeyCode.D))
        {
            moveX = -speed;
            facing = 1;
            //transform.position += Vector3.right * speed * Time.deltaTime;
            //rb.MovePosition(rb.position + Vector2.right * speed * Time.deltaTime);
        }
        else
            moveX = 0;

        if ((Input.GetKeyDown(KeyCode.UpArrow) || upButton.pressedThisFrame || Input.GetKeyDown(KeyCode.Space)) && isGrounded)
        {
            //rb.AddForce(Vector2.up * jumpForce * jumpMultiplier);
            forceY = jumpForce * jumpMultiplier;
            if(meow)audio.PlayOneShot(meow);
        }

    }

    private void FixedUpdate()
    {
        RaycastHit2D[] hits = Physics2D.RaycastAll(transform.position, Vector2.down, 0.1f, LayerMask.NameToLayer("Floor"));
        isGrounded = hits.Length > 0;

        rb.velocity = new Vector2(-moveX, rb.velocity.y);

        if (forceY > 0)
            rb.AddForce(Vector2.up * forceY);


        if ((Input.GetKey(KeyCode.UpArrow) == false && upButton.pressed == false) && !isGrounded)
        {
            rb.AddForce(Physics2D.gravity);
        }

        forceY = 0;
    }
}
