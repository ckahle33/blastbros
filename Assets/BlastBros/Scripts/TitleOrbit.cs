using Unity.Cinemachine;
using UnityEngine;

namespace BlastBros
{
    // Slow orbit around the selected arena for the title screen.
    [RequireComponent(typeof(CinemachineCamera))]
    public class TitleOrbit : MonoBehaviour
    {
        public Vector3 center = new Vector3(0, 1, 0);
        public float radius = 36f;
        public float height = 15f;
        public float degreesPerSecond = 5f;
        float angle = 35f;
        CinemachineCamera preview;

        void LateUpdate()
        {
            // A Play Mode script reload can invalidate the cached camera.
            if (!preview && !TryGetComponent(out preview)) return;

            angle += degreesPerSecond * Time.unscaledDeltaTime;
            float a = angle * Mathf.Deg2Rad;
            // Aim down from above so the paths and gaps are visible. Shift the camera
            // parallel to the image plane to leave the left side free for the picker.
            float aspect = Mathf.Max(1, Screen.width) / (float)Mathf.Max(1, Screen.height);
            float fit = Mathf.Min(aspect, 16f / 9f);
            float halfWidth = Mathf.Max(radius * 1.68f, 60f);
            if (GameLoop.Instance) halfWidth *= GameLoop.Instance.PreviewScale;
            float distance = halfWidth / (fit * Mathf.Tan(preview.Lens.FieldOfView * Mathf.Deg2Rad * 0.5f));
            var direction = new Vector3(Mathf.Sin(a) * radius, height * 2.15f, Mathf.Cos(a) * radius).normalized;
            transform.rotation = Quaternion.LookRotation(-direction);
            transform.position = center + direction * distance - transform.right * (halfWidth * 0.356f);
        }
    }
}
