using UnityEngine;

namespace MiniJam.Parkour
{
    public class CameraFollow2D : MonoBehaviour
    {
        [SerializeField] private Transform target;
        [SerializeField] private Vector3 offset = new Vector3(2.5f, 1.5f, -10f);
        [SerializeField] private float smoothTime = 0.14f;
        [SerializeField] private float lookAheadDistance = 1.8f;
        [SerializeField] private float minY = -2f;

        private Vector3 currentVelocity;
        private PlayerParkourController playerController;

        private void Start()
        {
            if (target != null)
            {
                playerController = target.GetComponent<PlayerParkourController>();
            }
        }

        public void SetTarget(Transform newTarget)
        {
            target = newTarget;
            playerController = target != null ? target.GetComponent<PlayerParkourController>() : null;
        }

        private void LateUpdate()
        {
            if (target == null) return;

            float dir = playerController != null ? playerController.FacingDirection : 1f;
            Vector3 desiredPos = target.position + offset + new Vector3(dir * lookAheadDistance, 0f, 0f);
            desiredPos.y = Mathf.Max(minY, desiredPos.y);
            desiredPos.z = offset.z;

            transform.position = Vector3.SmoothDamp(transform.position, desiredPos, ref currentVelocity, smoothTime);
        }
    }
}
