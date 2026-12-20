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
        private string holdKey;
        internal void LoadHold(string key)
        {
            holdKey = key;
            HoldCount = PlayerPrefs.GetInt(key + ".count");
            HoldValue = PlayerPrefs.GetInt(key + ".value");
        }
        public int HoldCount { get; private set; }
        public int HoldValue { get; private set; }
        internal void SetHoldSummary(int count, int value)
        {
            HoldCount = count;
            HoldValue = value;
            if (holdKey == null) return;
            PlayerPrefs.SetInt(holdKey + ".count", count);
            PlayerPrefs.SetInt(holdKey + ".value", value);
            PlayerPrefs.Save();
        }

        internal bool Store(Inventory.ItemDefinition species, Inventory.FishCatch specimen)
        {
            if (HoldCount >= holdCapacity) return false;
            SetHoldSummary(HoldCount + 1, HoldValue + specimen.price);
            return true;
        }

        internal int Unload()
        {
            int value = HoldValue;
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
