using System.Collections.Generic;
using UnityEngine;

namespace BlastBros
{
    // A pad that launches any grounded bro standing on it.
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class JumpPad : MonoBehaviour
    {
        static readonly List<JumpPad> pads = new List<JumpPad>();

        public Vector3 launchVelocity = new Vector3(0, 18, 0);
        public float radius = 1.4f;
        float squashT;
        Vector3 restScale;

        void Awake() => restScale = transform.localScale;

        void OnEnable() => pads.Add(this);
        void OnDisable() => pads.Remove(this);

        public static void Check(Bro bro)
        {
            if (!bro.Grounded) return;
            foreach (var pad in pads)
            {
                Vector3 d = bro.transform.position - pad.transform.position;
                if (Mathf.Abs(d.y) < 0.6f && new Vector2(d.x, d.z).magnitude < pad.radius)
                {
                    bro.velocity = pad.launchVelocity;
                    pad.squashT = 1f;
                    Sfx.Play(Cue.Pad, pad.transform.position, 0.8f);
                    return;
                }
            }
        }

        void Update()
        {
            squashT = Mathf.MoveTowards(squashT, 0, Time.deltaTime * 4f);
            float s = 1f + Mathf.Sin(squashT * Mathf.PI) * 0.35f;
            transform.localScale = Vector3.Scale(restScale, new Vector3(s, 1f / s, s));
        }
    }
}
