using BelowTheSurface.Inventory;
using BelowTheSurface.Ocean;
using BelowTheSurface.Player;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    public sealed partial class CoopSession
    {
        // Fixed to the sleeper and deck, independent of the movable ram and
        // safe door. The world never loses a camera when one diver takes it.
        internal static readonly Vector3 GannetLens=new(7.81f,.221f,-.438f);
        internal static readonly Vector3 PetrelLens=new(.946f,.137f,-.478f);

        int FilmFocus(Diver d,HarborLog book,TideVault site)
        {
            if(site==null || book==null || !CanClean(d))return 0;
            var eye=d.Motor.View;
            bool Sees(Vector3 p)
            {
                var delta=p-eye.position;
                return delta.sqrMagnitude<2.12f*2.12f && Vector3.Dot(eye.forward,delta.normalized)>.972f &&
                    d.Profile.CanReach(p) && !school.Obstructed(eye,delta);
            }
            if((book.recoveredFilm&1)==0 && site.gannet is {revision:>0} mine && Sees(mine.crossing+GannetLens))return 1;
            if((book.recoveredFilm&2)==0 && Sees(site.origin+PetrelLens))return 2;
            return 0;
        }

        string FilmPrompt(bool pressed)
        {
            var site=Wreck;
            int reel=FilmFocus(local,OwnBerth?.book,site);
            if(reel==0 || (reel==1?cut?.HasCamera:wreckArt?.HasCamera)!=true)return null;
            if(pressed)
            {
                var input=new CoopInput{type="film",slot=reel,revision=site.seed};
                if(school.Replica)Send(input);
                else if(peers.TryGetValue(MyBerth,out var peer))RecoverFilm(MyBerth,peer,input);
                local.Interaction.PlayDiveAction(false);
            }
            return $"[{local.Interaction.InteractKey}]   Recover cracked dive camera";
        }

        void RecoverFilm(int id,Peer peer,CoopInput input)
        {
            var site=Wreck;
            if(site==null || input.revision!=site.seed || input.slot is <1 or >2 || !peer.Harbor.arrived ||
                Time.unscaledTime<peer.NextDiveAction)return;
            var d=peer.Diver;
            var book=d.Profile.Harbor;
            if(FilmFocus(d,book,site)!=input.slot)return;
            peer.NextDiveAction=Time.unscaledTime+.51f;
            book.recoveredFilm|=input.slot;
            d.Profile.SaveHarbor();
            nextHarbor=0;
            Tell(id,(input.slot==1?"Frame 08":"Frame 12")+" recovered   ·   J  /  Clues",null);
        }

        // All three cameras use the same handoff. Animate only an observed
        // recovery, never a loaded save or another diver's pickup.
        sealed class LostCamera
        {
            readonly Transform body;
            readonly Vector3 rest;
            readonly Transform receiver;
            bool shaded;
            internal bool Visible=>body.gameObject.activeInHierarchy;
            bool? recovered;
            float lift=-1;
            internal LostCamera(Transform root,Vector3 position,Vector3 tilt,Transform deck,Vector3 lamp)
            {
                receiver=deck;
                body=Haven("MarineMorrowCamera",root,position);
                body.localRotation=Quaternion.Euler(tilt);
                rest=body.position;
                var props=new MaterialPropertyBlock();
                Vector3 p=root.TransformPoint(lamp);
                foreach(var r in body.GetComponentsInChildren<MeshRenderer>(true))
                {
                    r.GetPropertyBlock(props);
                    props.SetVector("_Petrel",new Vector4(p.x,p.y,p.z,14.25f));
                    r.SetPropertyBlock(props);
                }
            }
            internal void Refresh(Transform view,bool claimed,float now)
            {
                float distance=view?(view.position-rest).sqrMagnitude:float.MaxValue;
                bool visible=distance<22*22;
                if(claimed && recovered==false && distance<9)
                {
                    lift=now;
                    DiveAudio.Play("Click",.38f,rest);
                }
                recovered=visible?claimed:null;
                if(!visible || !claimed)lift=-1;
                float u=lift<0?1:Mathf.SmoothStep(0,1,(now-lift)/.56f);
                bool show=visible && (!claimed || u<1);
                if(show && claimed)
                {
                    Vector3 hand=view.position+view.forward*.53f-view.up*.24f+view.right*.11f;
                    body.position=Vector3.Lerp(rest,hand,u);
                }
                else if(body.position!=rest)body.position=rest;
                bool shadow=visible && !claimed;
                if(shadow!=shaded)
                {
                    shaded=shadow;
                    var props=new MaterialPropertyBlock();
                    foreach(var r in receiver.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        r.GetPropertyBlock(props);
                        props.SetVector("_BTS_CameraSeat",shadow?
                            new Vector4(rest.x,rest.y-.113f,rest.z,5.46f):Vector4.zero);
                        r.SetPropertyBlock(props);
                    }
                }
                if(body.gameObject.activeSelf!=show)body.gameObject.SetActive(show);
            }
        }
    }
}
