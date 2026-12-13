using System.Collections.Generic;
using UnityEngine;

namespace BlastBros
{
    // Slow bob and spin for clouds and floating rocks.
    public class Drift : MonoBehaviour
    {
        public float bob = 0.4f, speed = 0.3f, spin;
        Vector3 start;
        float phase;

        void Start() { start = transform.position; phase = Random.value * 10f; }

        void Update()
        {
            transform.position = start + Vector3.up * Mathf.Sin((Time.time + phase) * speed) * bob;
            if (spin != 0) transform.Rotate(0, spin * Time.deltaTime, 0, Space.World);
        }
    }
}
