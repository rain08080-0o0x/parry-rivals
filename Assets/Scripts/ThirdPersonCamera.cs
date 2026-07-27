using UnityEngine;

namespace ParryRivals
{
    [RequireComponent(typeof(Camera))]
    public sealed class ThirdPersonCamera : MonoBehaviour
    {
        private Transform _target;
        private float _yaw;
        private float _pitch = 18f;
        private Vector3 _velocity;

        public Vector3 FlatForward
        {
            get
            {
                Vector3 forward = Quaternion.Euler(0f, _yaw, 0f) * Vector3.forward;
                forward.y = 0f;
                return forward.normalized;
            }
        }

        public void Initialize(Transform target)
        {
            _target = target;
            _yaw = target.eulerAngles.y;
            transform.position = target.position - (FlatForward * 7f) + (Vector3.up * 3.4f);
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }

            if (_target == null || Cursor.lockState != CursorLockMode.Locked)
            {
                return;
            }

            _yaw += Input.GetAxis("Mouse X") * 2.4f;
            _pitch -= Input.GetAxis("Mouse Y") * 1.8f;
            _pitch = Mathf.Clamp(_pitch, 8f, 42f);
        }

        private void LateUpdate()
        {
            if (_target == null)
            {
                return;
            }

            Quaternion orbit = Quaternion.Euler(_pitch, _yaw, 0f);
            Vector3 pivot = _target.position + (Vector3.up * 1.45f);
            Vector3 desiredPosition = pivot - (orbit * Vector3.forward * 7.2f);
            transform.position = Vector3.SmoothDamp(
                transform.position,
                desiredPosition,
                ref _velocity,
                0.055f,
                Mathf.Infinity,
                Time.unscaledDeltaTime);
            transform.rotation = Quaternion.LookRotation(pivot - transform.position, Vector3.up);
        }
    }
}
