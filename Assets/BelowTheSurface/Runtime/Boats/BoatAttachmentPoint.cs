using UnityEngine;

namespace BelowTheSurface.Boats
{
    public enum BoatAttachmentType
    {
        PlayerSpawn,
        Engine,
        Navigation,
        Equipment,
        Cargo,
        Upgrade
    }

    public sealed class BoatAttachmentPoint : MonoBehaviour
    {
        [SerializeField] private BoatAttachmentType attachmentType;
        [SerializeField] private string attachmentId;

        public BoatAttachmentType AttachmentType => attachmentType;
        public string AttachmentId => attachmentId;

        public void Configure(BoatAttachmentType type, string id)
        {
            attachmentType = type;
            attachmentId = id;
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = attachmentType == BoatAttachmentType.PlayerSpawn ? Color.green : Color.cyan;
            Gizmos.DrawWireSphere(transform.position, 0.18f);
            Gizmos.DrawRay(transform.position, transform.forward * 0.55f);
        }
    }
}
