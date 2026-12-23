using BelowTheSurface.Ocean;
using BelowTheSurface.Inventory;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using static BelowTheSurface.Ocean.MarineFixture;

namespace BelowTheSurface.Player
{
    public sealed partial class FirstPersonBodyVisuals
    {
        [Header("Helmet lights")]
        [SerializeField] private BeamSettings basicLamp = new(12, 32, 24, new Color(1,.85f,.66f));
        [SerializeField] private BeamSettings powerLamp = new(25, 52, 105, new Color(1,.95f,.85f));
        [SerializeField] private BeamSettings suitLamp = new(40, 68, 295, new Color(.81f,.95f,1));
        [SerializeField] private BeamSettings chestLights = new(9, 132, 10, new Color(.69f,.89f,1));
        private MarineFixture goggles, breastplate;
        private DiveBeam mainBeam, fillBeam;
        private int installed;
        private BeamSettings mountedBeam;
        private Vector3 lensCenter, chestCenter;
        private Transform observer;
        private Camera lampCamera;
        private Light instrumentLight;
        private float beamPower = 1, requestedPower = 1, nextMeter;
        // Both URP presets support light layers. Keep the near suit and props
        // on sun + soft reflected light, outside the direct helmet/shoulder cones.
        internal const uint InstrumentLayer = 2;
        private static void ShadeGear(Transform root)
        {
            foreach (var piece in root.GetComponentsInChildren<Renderer>(true))
                piece.renderingLayerMask = InstrumentLayer;
        }

        private void SetInstrumentLight(bool on)
        {
            if (ThirdPerson) return;
            if (!instrumentLight && on)
            {
                var source = new GameObject("Reflected instrument light");
                source.transform.SetParent(body,false);
                instrumentLight = source.AddComponent<Light>();
                instrumentLight.type = LightType.Point;
                instrumentLight.shadows = LightShadows.None;
                instrumentLight.color = new Color(.76f,.89f,1);
                instrumentLight.intensity = .22f;
                instrumentLight.range = 2.2f;
                instrumentLight.GetUniversalAdditionalLightData().renderingLayers = InstrumentLayer;
            }
            if (!instrumentLight) return;
            instrumentLight.enabled = on;
            if (on) instrumentLight.transform.position = view.position - view.forward*.32f + view.up*.21f;
        }

        internal static float Exposure(float brightness,float metres)
        {
            // Inverse-square attenuation otherwise clips a painted surface at arm's length.
            return Mathf.Clamp01(1.65f * metres * metres / Mathf.Max(1,brightness));
        }

        private float Meter(BeamSettings settings,Vector3 origin,Vector3 direction)
        {
            if (Time.unscaledTime >= nextMeter)
            {
                nextMeter = Time.unscaledTime + .05f;
                int mask = Physics.DefaultRaycastLayers & BoatTestPlayer.EnvironmentMask;
                requestedPower = Physics.Raycast(origin,direction,out var hit,settings.range,mask,QueryTriggerInteraction.Ignore)
                    ? Exposure(settings.brightness,hit.distance) : 1;
            }
            // Suppress a close reflection immediately. Recover gradually when looking away.
            beamPower = Mathf.Min(requestedPower, Mathf.MoveTowards(beamPower,requestedPower,Time.deltaTime*2.8f));
            return beamPower;
        }

        private void MountOptic(int slot)
        {
            installed = slot;
            SetInstrumentLight(false);
            nextMeter = 0;
            beamPower = requestedPower = 1;
            if (goggles) Destroy(goggles.gameObject);
            if (breastplate) Destroy(breastplate.gameObject);
            if (mainBeam) Destroy(mainBeam.gameObject);
            if (fillBeam) Destroy(fillBeam.gameObject);
            if (ThirdPerson)
            {
                headlamp.Wear(Gear.Lamp, Mathf.Max(0, slot), hood, lensCenter + new Vector3(0,.145f,.147f),
                    Quaternion.Euler(0,180,0), .68f);
                binoculars.WearModel(TackleCatalog.Tier(TackleCatalog.Current.optics, -slot).model,
                    Mathf.Max(0, -slot), hood, lensCenter + new Vector3(0,0,.205f), Quaternion.Euler(0,180,0), 1);
            }
            if (slot <= 0) return;
            mainBeam = DiveBeam.Mount(body,"Helmet spot",ThirdPerson);
            var basis = slot == 1 ? basicLamp : slot == 2 ? powerLamp : suitLamp;
            float range = EquipmentCatalog.Get(Gear.Lamp).Value(slot - 1);
            float ratio = range / Mathf.Max(1, basis.range);
            mountedBeam = new BeamSettings(range, basis.angle, basis.brightness * ratio * ratio, basis.color);
            if (slot >= 3) fillBeam = DiveBeam.Mount(body,"Wide shoulder wash",false,false);
            if (!ThirdPerson) return;
            goggles = MarineFixture.At(hood, "Helmet lamp", lensCenter);
            goggles.Box(new(0,.112f,.13f),new(.078f,.053f,.105f),Rubber);
            goggles.Lamp(new(0,.145f,.23f),Mathf.Min(.03f,.016f + .003f * slot),Lens);
            goggles.Finish();
            if (slot < 3) return;
            breastplate = MarineFixture.At(harness,"Diver running lights",chestCenter);
            for (int side=-1;side<=1;side+=2)
                breastplate.Lamp(new(.14f*side,.028f,.187f),.035f,Lens);
            breastplate.Finish();
        }

        private void UpdateOptic()
        {
            if (installed != profile.Optic) MountOptic(profile.Optic);
            if (installed == 0) return;
            if (!observer && Camera.main) observer = Camera.main.transform;
            bool cheap = OceanRenderer.SceneryQuality == 0;
            float distance = ThirdPerson && observer ? (observer.position - hood.position).sqrMagnitude : 1;
            bool render = distance > .25f && distance < (cheap ? 2025 : 8100);
            binoculars.SetVisible(render);
            if (goggles) goggles.gameObject.SetActive(render);
            if (breastplate) breastplate.gameObject.SetActive(render);
            if (installed < 0) return;
            var settings = mountedBeam;
            bool lit = profile.OpticOn && render;
            if (goggles) goggles.Illuminate(settings.color, lit ? 3 : 0);
            if (breastplate) breastplate.Illuminate(settings.color, lit ? 2 : 0);
            var facing = view.rotation;
            Vector3 origin = ThirdPerson ? hood.TransformPoint(lensCenter + new Vector3(0,.138f,.212f)) :
                view.position + view.forward*.14f;
            if (!ThirdPerson && lit && mainBeam.gameObject.activeSelf)
            {
                // The lamp follows the helmet through turns, settling straight ahead.
                var follow = Quaternion.Slerp(mainBeam.transform.rotation, facing,
                    1f - Mathf.Exp(-16f * Time.deltaTime));
                facing = Quaternion.RotateTowards(facing, follow, 5f);
            }
            mainBeam.transform.SetPositionAndRotation(origin,facing);
            SetInstrumentLight(lit);
            float power = lit ? Meter(settings,origin,facing*Vector3.forward)*profile.BeamPower : 1;
            mainBeam.Aim(settings,lit,power);
            if (lit && !ThirdPerson)
            {
                if (!lampCamera) lampCamera = Camera.main;
                mainBeam.DrawShaft(lampCamera);
            }
            if (installed >= 3)
            {
                fillBeam.transform.SetPositionAndRotation(origin-view.up*.22f,facing);
                fillBeam.Aim(chestLights,lit && !cheap && distance < 625,Mathf.Min(.4f,power));
            }
        }
    }
}
