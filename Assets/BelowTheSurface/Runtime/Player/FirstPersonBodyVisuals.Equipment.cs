using BelowTheSurface.Inventory;
using UnityEngine;

namespace BelowTheSurface.Player
{
    public sealed partial class FirstPersonBodyVisuals
    {
        private struct Attachment
        {
            private int installed;
            private GameObject item;

            public void Wear(Gear kind, int rank, Transform joint, Vector3 offset, Quaternion rotation,
                float scale, bool visible = true)
            {
                if (installed != rank)
                {
                    if (item)
                    {
                        item.SetActive(false);
                        Destroy(item);
                    }
                    installed = rank;
                    var model = kind == Gear.Lamp && rank == 1 ? EquipmentCatalog.Current.starterLamp :
                    EquipmentCatalog.Get(kind).At(kind == Gear.Lamp ? rank - 1 : rank)?.model;
                    if (!model) return;
                    item = Instantiate(model, joint, false);
                    item.transform.SetLocalPositionAndRotation(offset, rotation);
                    item.transform.localScale = Vector3.one * scale;
                }
                if (item && item.activeSelf != visible) item.SetActive(visible);
            }
        }

        private Attachment leftFin, rightFin, reserve, propeller, dial, headlamp;
        private int remoteFins, remoteTank, remoteDrive, remoteSonar;
        internal void RemoteGear(int fins, int tanks, int drive, int sonar)
        {
            remoteFins = fins;
            remoteTank = tanks;
            remoteDrive = drive;
            remoteSonar = sonar;
        }

        private void UpdateEquipment()
        {
            bool remote = movement.RemoteAvatar;
            int fins = remote ? remoteFins : profile.FinLevel;
            bool floating = swim > .25f;
            var boot = new Vector3(0, -.111f, .048f);
            leftFin.Wear(Gear.Fins, fins, left.boot, boot, Quaternion.identity, 1.13f, floating);
            rightFin.Wear(Gear.Fins, fins, right.boot, boot, Quaternion.identity, 1.13f, floating);
            dial.Wear(Gear.Sonar, remote ? remoteSonar : profile.Expedition.sonar, left.forearm,
                new Vector3(-.096f, -.16f, 0), Quaternion.Euler(0,90,0), .52f);
            if (!ThirdPerson) return;
            // The pressure suits already have integral bottles. Seat the reserve across the lower back.
            reserve.Wear(Gear.Tank, remote ? remoteTank : profile.TankLevel, harness,
                chestCenter + new Vector3(0,-.31f,-.218f), Quaternion.Euler(0, 0, 90), .75f);
            propeller.Wear(Gear.Drive, remote ? remoteDrive : profile.Expedition.drive, harness,
                chestCenter + new Vector3(0,-.08f,-.33f), Quaternion.identity, .78f, floating);
        }
    }
}
