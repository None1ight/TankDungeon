using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class NewBehaviourScript : MonoBehaviour
{
    // Start is called before the first frame update
    void Start()
    {
        Debug.Log("Hello World");
    }

    // Update is called once per frame
    void Update()
    {
             Debug.Log("World");

        //Debug.Log("Hello World");
    }

    void OnCollisionEnter(Collision collision)
    {
        Debug.Log("Collision detected");
    }
}
