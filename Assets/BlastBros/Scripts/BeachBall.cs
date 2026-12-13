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

        void Update()
        {
            if (transform.position.y < -40f)
            {
                rb.position = home + Vector3.up * 8f;
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
        }
    }
}
