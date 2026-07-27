using UnityEngine;

namespace ParryRivals
{
    public sealed class PlayerFighter : Fighter
    {
        private ThirdPersonCamera _cameraRig;

        public void SetCamera(ThirdPersonCamera cameraRig)
        {
            _cameraRig = cameraRig;
        }

        protected override void TickActor(float deltaTime)
        {
            if (_cameraRig == null)
            {
                return;
            }

            if (Cursor.lockState != CursorLockMode.Locked)
            {
                if (Input.GetMouseButtonDown(0))
                {
                    Cursor.lockState = CursorLockMode.Locked;
                    Cursor.visible = false;
                }

                return;
            }

            Vector3 forward = _cameraRig.FlatForward;
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            Vector3 movement =
                (forward * Input.GetAxisRaw("Vertical")) +
                (right * Input.GetAxisRaw("Horizontal"));

            Move(movement, GameConfig.PlayerMoveSpeed, deltaTime);
            FaceDirection(forward, 20f, deltaTime);

            if (Input.GetMouseButtonDown(0))
            {
                TryAttack();
            }

            if (Input.GetMouseButtonDown(1) || Input.GetKeyDown(KeyCode.Space))
            {
                TryParry();
            }
        }
    }
}
