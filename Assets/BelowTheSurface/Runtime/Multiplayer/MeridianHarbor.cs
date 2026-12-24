using BelowTheSurface.Ocean;
using UnityEngine;

namespace BelowTheSurface.Multiplayer
{
    // Artist bindings only. Do not instantiate a second simulation, boat controller or lobby.
    internal sealed class MeridianHarbor : ScriptableObject
    {
        public OceanSettings shelf;
        public Material sea;
        public GameObject tidefin;
    }
}
