using UnityEngine;
using UnityEngine.Rendering;
using BelowTheSurface.Multiplayer;
using BelowTheSurface.Player;
using Hunt = BelowTheSurface.Multiplayer.CoopSession.Hunt;

namespace BelowTheSurface.Ocean
{
    // Only the hunted diver sees this. Apply rotation during rendering so mouse
    // look, interaction rays, collision and the replicated aim remain untouched.
    [RequireComponent(typeof(Camera)), DisallowMultipleComponent]
    internal sealed class AnglerScare : MonoBehaviour
    {
        private Camera eye;
        private Material veil;
        private Mesh quad;
        private float darkness, tremor, impact, shakeScale, nextBeat;
        private Hunt previous;
        private float flinch, blackout;
        internal Vector4 Perception { get; set; }
        internal float LunarDread { get; set; }
        private bool hitPlayed;
        internal void Startle(float amount) => flinch = Mathf.Clamp01(amount);
        private int updated = -1;
        private Quaternion rest;
        private bool displaced;

        private void Awake()
        {
            eye = GetComponent<Camera>();
            quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            veil = new Material(Resources.Load<Shader>("Abyss/AnglerWater"));
            veil.SetFloat("_Depth",(float)CompareFunction.Always);
            veil.SetFloat("_Dest",(float)BlendMode.OneMinusSrcAlpha);
        }

        internal void Track(bool target, CoopSession.DiveState state, FishSchool settings)
        {
            updated = Time.frameCount;
            Hunt phase = target ? state.phase : Hunt.Away;
            shakeScale = settings.anglerShake;
            if (!state.anglerHit || state.phase != Hunt.Retreat) hitPlayed = false;
            if (phase == Hunt.Retreat && state.anglerHit && !hitPlayed)
            {
                hitPlayed = true;
                blackout = 1.7f;
                impact = 1;
                darkness = 1;
                DiveAudio.Play("AnglerBite",.82f);
            }
            if (target && phase is Hunt.Circle or Hunt.Warn or Hunt.Rush)
            {
                float near = Mathf.InverseLerp(9f,1.55f,Vector3.Distance(eye.transform.position,state.shark));
                float tension = phase == Hunt.Circle ? .52f : phase == Hunt.Warn ? .81f : 1;
                darkness = Mathf.MoveTowards(darkness,settings.anglerDarkness*tension,Time.deltaTime*.68f);
                float vibration = phase == Hunt.Rush ? .36f+.73f*near : phase == Hunt.Warn ? .21f : .025f;
                tremor = Mathf.MoveTowards(tremor,vibration,Time.deltaTime*3.6f);
                if (phase == Hunt.Circle && Time.time >= nextBeat)
                {
                    DiveAudio.Play("Pulse",.28f);
                    nextBeat = Time.time+1.16f;
                }
            }
            previous = phase;
        }

        private void LateUpdate()
        {
            flinch = Mathf.MoveTowards(flinch, 0, Time.deltaTime*1.65f);
            if (updated != Time.frameCount) previous = Hunt.Away;
            if (previous is Hunt.Away or Hunt.Retreat)
            {
                float speed = previous == Hunt.Away ? 3.7f : 1.18f;
                blackout = previous == Hunt.Away ? 0 : Mathf.Max(0,blackout-Time.deltaTime);
                darkness = Mathf.MoveTowards(darkness,0,Time.deltaTime*speed);
                tremor = Mathf.MoveTowards(tremor,0,Time.deltaTime*speed*2);
                impact = Mathf.MoveTowards(impact,0,Time.deltaTime*speed);
            }
            if (darkness <= 0 && impact <= 0 && blackout <= 0 && LunarDread<=0 &&
                Perception.x<=0 && Perception.z<=0 && Perception.w<=0) return;
            veil.SetVector("_Perception",Perception);
            veil.SetFloat("_Dread",LunarDread);
            veil.SetFloat("_Blackout",Mathf.SmoothStep(0,1,blackout/1.1f));
            veil.SetFloat("_Veil",darkness);
            veil.SetFloat("_Impact",impact*impact);
            var draw = new RenderParams(veil) { camera=eye, shadowCastingMode=ShadowCastingMode.Off, receiveShadows=false };
            Graphics.RenderMesh(draw,quad,0,Matrix4x4.TRS(transform.position+transform.forward,transform.rotation,Vector3.one));
        }

        private void BeforeRender(ScriptableRenderContext context, Camera cam)
        {
            if (cam != eye || displaced || shakeScale <= 0 || tremor+impact+flinch <= 0) return;
            rest = transform.localRotation;
            float t = Time.time;
            float jolt = impact*impact;
            float amount = shakeScale*(.76f*tremor + 1.4f*jolt + 2.2f*flinch*flinch);
            var angles = new Vector3(
                amount*(.54f*Mathf.Sin(t*43)+.41f*Mathf.Cos(t*76)),
                amount*(.36f*Mathf.Sin(t*57)+.47f*Mathf.Cos(t*32)),
                amount*.58f*Mathf.Cos(t*35)+shakeScale*impact*2.55f*Mathf.Sin(impact*6));
            transform.localRotation = rest*Quaternion.Euler(angles);
            displaced = true;
        }

        private void AfterRender(ScriptableRenderContext context, Camera cam)
        {
            if (cam != eye || !displaced) return;
            transform.localRotation = rest;
            displaced = false;
        }

        private void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering += BeforeRender;
            RenderPipelineManager.endCameraRendering += AfterRender;
        }

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= BeforeRender;
            RenderPipelineManager.endCameraRendering -= AfterRender;
            AfterRender(default,eye);
            Perception=Vector4.zero;
            darkness = tremor = impact = flinch = blackout = LunarDread = 0;
            hitPlayed = false;
            previous = Hunt.Away;
        }

        private void OnDestroy() { if (veil) Destroy(veil); }
    }
}
