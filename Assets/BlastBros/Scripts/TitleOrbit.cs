using UnityEngine;

namespace BlastBros
{
    // Slow orbit around the island for the title screen's backdrop camera.
    public class TitleOrbit : MonoBehaviour
    {
        public Vector3 center = new Vector3(0, 1, 0);
        public float radius = 36f;
        public float height = 15f;
        public float degreesPerSecond = 5f;
        float angle = 35f;

        void LateUpdate()
        {
            angle += degreesPerSecond * Time.unscaledDeltaTime;
            float a = angle * Mathf.Deg2Rad;
            transform.position = center + new Vector3(Mathf.Sin(a) * radius, height, Mathf.Cos(a) * radius);
            // Frame the island a little off-center (rule of thirds).
            transform.rotation = Quaternion.LookRotation(center + Vector3.up * 3f - transform.position) * Quaternion.Euler(0, -8f, 0);
        }
    }
}
