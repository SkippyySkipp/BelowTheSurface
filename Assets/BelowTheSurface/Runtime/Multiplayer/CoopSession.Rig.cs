using BelowTheSurface.Boats;
using BelowTheSurface.Ocean;
using BelowTheSurface.Inventory;
using UnityEngine;
using System.Collections.Generic;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        // Each vessel owns its physics, lines, rescue queue, habitat and presentation.
        private sealed class Crew
        {
            internal readonly BoatPrefab boat;
            internal readonly Rigidbody hull;
            internal readonly BoatController controller;
            internal readonly float launchX;
            internal readonly Dictionary<int,Peer> members = new(4);
            internal int target, reserved, mooredAt, riderTier;
            internal readonly Ballot poll=new();
            internal Quaternion passageHeading, approachHeading;
            internal Vector3 approach, harborOrigin;
            internal BerthApproach docking;
            internal float approachTime, approachDuration, lastHelmInput;
            internal bool poweredWinch, castingOff;
            internal RescueLine foreSpring,aftSpring;
            internal Crew(BoatPrefab vessel)
            {
                boat = vessel;
                riderTier=vessel.HullTier;
                hull = vessel.GetComponent<Rigidbody>();
                launchX=hull.position.x;
                controller = vessel.GetComponent<BoatController>();
            }

            private Transform drum, anchorHead;
            private AnchorRope anchorRope;
            internal Vector3 anchorBottom;
            private Material bronze;
            internal float? playbackAnchor;
            internal void Moor()
            {
                boat.AnchorDown = BoatPrefab.AnchorsEnabled ? 1 : 0;
                playbackAnchor = null;
                boat.Underway = false;
                anchorBottom = BoatPrefab.AnchorsEnabled ? AnchorRope.Landing(boat) : Vector3.zero;
            }
            private Quaternion drumRest;

            private Transform Fitting(string label, Transform parent, Vector3 position, Vector3 scale, float angle)
            {
                var piece = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                piece.name = label;
                var hit = piece.GetComponent<Collider>();
                hit.enabled = false;
                Destroy(hit);
                piece.GetComponent<Renderer>().sharedMaterial = bronze;
                piece.transform.SetParent(parent, false);
                piece.transform.localPosition = position;
                piece.transform.localScale = scale;
                piece.transform.localRotation = Quaternion.Euler(0, 0, angle);
                return piece.transform;
            }

            private VacuumDock vacuumDock;
            private Transform rescueCoil;
            private RescueLine winchFeed;
            private int ropeGrade = -1, rigTier;
            private bool rigExpanded;

            private void UpdateRescueCoil()
            {
                int grade = RescueLine.Grade(boat);
                if (rescueCoil && ropeGrade == grade && rescueCoil.parent == boat.transform && rigTier == boat.HullTier && rigExpanded==boat.Expanded) return;
                if ((rigTier != boat.HullTier || rigExpanded!=boat.Expanded) && vacuumDock) vacuumDock.Style(boat);
                rigExpanded=boat.Expanded;
                rigTier = boat.HullTier;
                anchorRope?.Refit(boat.WinchOffset(false));
                if (rescueCoil) Destroy(rescueCoil.gameObject);
                ropeGrade = grade;
                var model = TackleCatalog.Current.coils[grade].model;
                rescueCoil = Instantiate(model, boat.transform, false).transform;
                rescueCoil.position = RescueLine.Mount(boat);
                rescueCoil.localRotation = Quaternion.Euler(0, 96, 0);
                var reel = boat.transform.Find("Starboard rescue winch/Windlass")?.GetComponent<Renderer>();
                winchFeed?.Dispose();
                winchFeed = reel ? new RescueLine(boat.transform) : null;
                winchFeed?.Windlass(boat, reel);
                if (boat.TryGetComponent<BoatLighting>(out var lights))
                    lights.Weather.BindTackle(drum,anchorHead,boat.transform.Find("Starboard rescue winch"),
                        rescueCoil,vacuumDock.transform,winchFeed?.LineTransform);
            }

            private void PrepareBowVisuals(Diver local)
            {
                vacuumDock = new GameObject("Vacuum docking station").AddComponent<VacuumDock>();
                vacuumDock.Fit(boat,local.Profile.OutletOn(boat));
                if (!BoatPrefab.AnchorsEnabled) return;
                bronze = new Material(local.Visuals.DeckMaterial);
                bronze.mainTexture = null;
                bronze.color = new Color(.68f, .38f, .14f);

                // Animate Tidefin's authored pivots instead of spawning a second winch.
                Transform rig = boat.transform.Find("Port anchor");
                if (rig)
                {
                    drum = rig.Find("Windlass");
                    anchorHead = rig.Find("Kedge");
                    if (!drum || !anchorHead) return;
                    drumRest = drum.localRotation;
                    boat.BindWindlass(drum, new Vector3(-.306f, .134f, 0));
                    anchorRope = new AnchorRope(boat, drum, anchorHead, bronze, true);
                    return;
                }
                drumRest = Quaternion.identity;
                drum = new GameObject("Bow winch").transform;
                drum.SetParent(boat.transform, false);
                drum.position = boat.Bow(false);
                Fitting("Spindle", drum, Vector3.zero, new Vector3(.16f,.14f,.16f), 90);
                foreach (int sign in new[] { -1, 1 })
                    Fitting("Flange", drum, Vector3.right * (.13f * sign), new Vector3(.26f,.018f,.26f), 90);
                Fitting("Crank arm", drum, new Vector3(.156f,.078f,0), new Vector3(.028f,.166f,.028f), 0);
                var grip = Fitting("Grip", drum, new Vector3(.206f,.151f,0), new Vector3(.039f,.115f,.039f), 90);
                boat.BindWindlass(drum, grip.localPosition);
                anchorHead = new GameObject("Anchor").transform;
                anchorHead.SetParent(boat.transform, false);
                anchorHead.localPosition = new Vector3(-.88f, .48f, 1.94f);
                Fitting("Shank", anchorHead, Vector3.down * .19f, new Vector3(.045f,.21f,.045f), 0);
                Fitting("Stock", anchorHead, Vector3.down * .08f, new Vector3(.04f,.15f,.04f), 90);
                foreach (int sign in new[] { -1, 1 })
                    Fitting("Fluke", anchorHead, new Vector3(.1f * sign,-.32f,0), new Vector3(.055f,.14f,.055f), -55 * sign);
                anchorRope = new AnchorRope(boat, drum, anchorHead, bronze, false);
            }

            // Let the hull upgrade and the network snapshot finish before posing the rig.
            internal void Display(Diver local, bool server, bool own)
            {
                if (!boat) return;
                boat.Bell.Display(boat);
                if (server) return;

                if (!vacuumDock) PrepareBowVisuals(local);
                UpdateRescueCoil();
                if (!drum || !anchorHead) return;
                float anchorVisual = playbackAnchor ?? boat.AnchorDown;
                drum.localRotation = drumRest * Quaternion.Euler(anchorVisual * 1440, 0, 0);
                anchorRope.Update(anchorVisual, OceanRenderer.Active ? OceanRenderer.Active.WaveTime : Time.time, anchorBottom);
            }

            internal void Dispose()
            {
                anchorRope?.Dispose();
                winchFeed?.Dispose();
                foreSpring?.Dispose();aftSpring?.Dispose();
                if (rescueCoil) Destroy(rescueCoil.gameObject);
                if (vacuumDock) Destroy(vacuumDock.gameObject);
                if (boat) boat.Bell.Dispose();
                if (bronze) Destroy(bronze);
            }
        }
    }
}
