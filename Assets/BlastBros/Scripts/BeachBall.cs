using System.Collections.Generic;
using UnityEngine;

namespace BlastBros
{
    // Beach balls: big, light and bouncy, so blasts send them flying.
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class BeachBall : MonoBehaviour
    {
        public static readonly List<Rigidbody> All = new List<Rigidbody>();
        Rigidbody rb;
        Vector3 home;

        void Awake() { rb = GetComponent<Rigidbody>(); home = transform.position; }
        void OnEnable() { if (rb) All.Add(rb); }
        void OnDisable() { All.Remove(rb); }

        public void ResetPosition()
        {
            rb.position = home;
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }

        float nextBounce;
        void OnCollisionEnter(Collision collision)
        {
            float speed = collision.relativeVelocity.magnitude;
            if (speed < 3f || Time.time < nextBounce) return;
            nextBounce = Time.time + .12f;
            Sfx.Play(Cue.Ball, transform.position, Mathf.Clamp(speed * .035f, .12f, .52f));
        }

        void Update()
        {
            if (!rb.isKinematic && transform.position.y < -40f)
            {
                rb.position = home + Vector3.up * 8f;
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
        }
    }
}
