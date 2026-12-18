using System.Linq;
using UnityEngine;

namespace BelowTheSurface.Boats
{
    [DisallowMultipleComponent]
    public sealed class BoatPrefab : MonoBehaviour
    {
        [SerializeField] private BoatProfile profile;
        [SerializeField] private Transform[] playerSpawns;
        [SerializeField] private BoatAttachmentPoint[] attachmentPoints;

        public BoatProfile Profile => profile;
        public Transform[] PlayerSpawns => playerSpawns;
        public BoatAttachmentPoint[] AttachmentPoints => attachmentPoints;

        [SerializeField, Min(1)] private int holdCapacity = 100;
        private readonly System.Collections.Generic.List<(Inventory.ItemDefinition species, Inventory.FishCatch specimen)> hold = new();
        public int HoldCount { get; private set; }
        public int HoldValue { get; private set; }
        internal void SetHoldSummary(int count, int value) { HoldCount = count; HoldValue = value; }

        internal bool Store(Inventory.ItemDefinition species, Inventory.FishCatch specimen)
        {
            if (hold.Count >= holdCapacity) return false;
            hold.Add((species, specimen));
            SetHoldSummary(hold.Count, HoldValue + specimen.price);
            return true;
        }

        internal int Unload()
        {
            int value = HoldValue;
            hold.Clear();
            SetHoldSummary(0, 0);
            return value;
        }

        public void Configure(BoatProfile newProfile)
        {
            profile = newProfile;
            RefreshPoints();
        }

        [ContextMenu("Refresh Attachment Points")]
        public void RefreshPoints()
        {
            attachmentPoints = GetComponentsInChildren<BoatAttachmentPoint>(true);
            playerSpawns = attachmentPoints
                .Where(point => point.AttachmentType == BoatAttachmentType.PlayerSpawn)
                .OrderBy(point => point.AttachmentId)
                .Select(point => point.transform)
                .ToArray();
        }
    }
}
