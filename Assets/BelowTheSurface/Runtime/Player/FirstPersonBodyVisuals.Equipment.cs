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
                if (installed == rank)
                {
                    SetVisible(visible);
                    return;
                }
                var model = kind == Gear.Lamp && rank == 1 ? EquipmentCatalog.Current.starterLamp :
                    EquipmentCatalog.Get(kind).At(kind == Gear.Lamp ? rank - 1 : rank)?.model;
                WearModel(model, rank, joint, offset, rotation, scale, visible);
                if(kind==Gear.Fins && rank>5 && item)
                {
                    PressureTrim.Enhance(item,rank);
                    item.transform.localScale*=1+(rank-5)*.022f;
                }
            }

            public void WearModel(GameObject model, int rank, Transform joint, Vector3 offset,
                Quaternion rotation, float scale, bool visible = true)
            {
                if (installed != rank)
                {
                    if (item)
                    {
                        item.SetActive(false);
                        Destroy(item);
                    }
                    installed = rank;
                    if (!model) return;
                    item = Instantiate(model, joint, false);
                    var owner = joint.GetComponentInParent<FirstPersonBodyVisuals>();
                    if (owner && !owner.ThirdPerson) ShadeGear(item.transform);
                    item.transform.SetLocalPositionAndRotation(offset, rotation);
                    item.transform.localScale = Vector3.one * scale;
                }
                SetVisible(visible);
            }

            public void SetVisible(bool visible)
            {
                if (item && item.activeSelf != visible) item.SetActive(visible);
            }
        }

        private Attachment leftFin, rightFin, reserve, propeller, dial, headlamp;
        private Attachment belt, quietL, quietR, binoculars, lure;
        private int remoteFins, remoteTank, remoteDrive, remoteSonar, remoteFinish, remoteWeights, remoteQuiet;
        internal void RemoteGear(int fins, int tanks, int drive, int sonar, int finish, int weights, int quiet)
        {
            remoteFins = fins;
            remoteTank = tanks;
            remoteDrive = drive;
            remoteSonar = sonar;
            remoteFinish = finish;
            remoteWeights = weights;
            remoteQuiet = quiet;
        }

        private void UpdateEquipment()
        {
            bool remote = movement.RemoteAvatar;
            int fins = remote ? remoteFins : profile.FinLevel;
            bool floating = swim > .25f;
            var boot = new Vector3(0, -.111f, .048f);
            leftFin.Wear(Gear.Fins, fins, left.boot, boot, Quaternion.identity, 1.13f, floating);
            rightFin.Wear(Gear.Fins, fins, right.boot, boot, Quaternion.identity, 1.13f, floating);
            var kit = TackleCatalog.Current;
            int quiet = remote ? remoteQuiet : profile.ActiveSilent;
            var split = TackleCatalog.Tier(kit.stealth, quiet).model;
            // Seat the split web below the regular fins when both are fitted.
            if (fins > 0) boot.y -= .032f;
            int mount = quiet > 0 && fins > 0 ? -quiet : quiet;
            quietL.WearModel(split, mount, left.boot, boot, Quaternion.identity, 1.13f, floating);
            quietR.WearModel(split, mount, right.boot, boot, Quaternion.identity, 1.13f, floating);
            dial.Wear(Gear.Sonar, remote ? remoteSonar : profile.Expedition.sonar, left.forearm,
                new Vector3(-.096f, -.16f, 0), Quaternion.Euler(0,90,0), .52f);
            if (!ThirdPerson) return;
            var forward = Quaternion.Euler(0,180,0);
            int weights = remote ? remoteWeights : profile.ActiveWeights;
            belt.WearModel(TackleCatalog.Tier(kit.ballast, weights).model, weights, harness,
                chestCenter + new Vector3(0,-.31f,0), forward, 1.1f);
            int level = remote ? NetworkAttractor : profile.ActiveAttractor;
            lure.WearModel(TackleCatalog.Tier(kit.beacons, level).model, level, harness,
                chestCenter + new Vector3(.214f,-.23f,-.15f), forward, .68f);
            // The pressure suits already have integral bottles. Seat the reserve across the lower back.
            reserve.Wear(Gear.Tank, remote ? remoteTank : profile.TankLevel, harness,
                chestCenter + new Vector3(0,-.31f,-.218f), Quaternion.Euler(0, 0, 90), .75f);
            propeller.Wear(Gear.Drive, remote ? remoteDrive : profile.Expedition.drive, harness,
                chestCenter + new Vector3(0,-.08f,-.33f), Quaternion.identity, .78f, floating);
        }
    }
}
