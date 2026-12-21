using System;
using System.Collections.Generic;
using BelowTheSurface.Inventory;
using UnityEditor;
using UnityEngine;

namespace BelowTheSurface.Editor
{
    [CustomEditor(typeof(EquipmentCatalog))]
    public sealed class EquipmentCatalogEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            var catalog = (EquipmentCatalog)target;
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Shop prices in purchase order", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Prices follow the best base catch at the required suit tier. Append tiers to preserve existing saves.", MessageType.Info);
            if (catalog != EquipmentCatalog.Current)
            {
                EditorGUILayout.HelpBox("The game loads Resources/ExpeditionGear.", MessageType.Warning);
                return;
            }

            var seen = new HashSet<Gear>();
            foreach (var track in catalog.tracks)
            {
                if (!seen.Add(track.kind) || track.Count == 0)
                {
                    EditorGUILayout.HelpBox($"Check duplicate or empty track for {track.kind}.", MessageType.Error);
                    continue;
                }

                var prices = new List<string>();
                bool whole = track.kind is Gear.Net or Gear.Pack or Gear.Tank or Gear.Hold;
                for (int i = 0; i < track.Count; i++)
                {
                    var next = track.tiers[i];
                    int cost = catalog.Cost(track.kind, i);
                    prices.Add($"${cost:N0}");
                    if (cost <= 0 || !next.icon || !next.model || string.IsNullOrWhiteSpace(next.label) ||
                        whole && next.value != Mathf.Round(next.value))
                        EditorGUILayout.HelpBox($"Check {track.kind} rank {i + 1}. Set a name, model, icon and increasing stat in the correct units.", MessageType.Error);
                }
                if (track.CanTrain) prices.Add($"Mastery from ${catalog.Cost(track.kind, track.Count):N0}");
                EditorGUILayout.LabelField(track.title, EditorStyles.boldLabel);
                EditorGUILayout.LabelField(string.Join("   /   ", prices), EditorStyles.wordWrappedLabel);
            }
            foreach (Gear kind in Enum.GetValues(typeof(Gear)))
                if (!seen.Contains(kind)) EditorGUILayout.HelpBox($"Restore missing {kind} track.", MessageType.Error);
        }
    }
}
