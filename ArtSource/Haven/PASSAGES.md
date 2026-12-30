# Sailing the archipelagos

At the wheel, a north-up chart follows the boat. The driver can hide it for the current turn at the helm with F2 or the right stick button. Releasing the wheel dismisses the map. Chart and route choices are personal.

Away from the wheel, open the dive chart with F2 or the right stick button. In normal exploration, use Tab or Y to switch between local and ocean views. Select a mark with the arrows, D-pad or mouse. Keys 1–9 select local dives. Enter or A tracks the selected dive and closes the chart. Backspace or X clears the route. The chart gives the first bearing, distance along the planned legs, depth profile and suit recommendation.

The course avoids fixed shorelines. Watch for other boats and structures and steer by hand. The shore slows the keel according to hull size. Reverse out of shallow water, or leave the boat and swim ashore. The return current begins 7,488 m east, west, north or south of the origin. The warning comes 130 m before it. There is no perimeter buoy wall.

| Island group | Chart mark | Target | What to look for |
| --- | --- | ---: | --- |
| Mariana | The Mariana Rift | 2,400 m | Amber lights on the lander. The trench reaches 3,000 m farther north. |
| Northwind | Ice saddle | 1,260 m | The recorder between the crystal outcrops |
| Bell Deep | Drowned bell | 1,850 m | A bronze bell hanging inside the broken ring |
| Blackwater | The ember well | 2,200 m | Fossil ribs between smoker stacks |
| Southreach | The last watch | 1,450 m | A research sub with twin sonar dishes |

## Sources

The physical world and the chart share `Runtime/Ocean/PassageAtlas.cs` under `Assets/BelowTheSurface`. Positive Z is north. The five groups each contain ten new fixed islands. IDs 50–61 anchor the home coasts. IDs 62–73 are the landing aprons for the small skerries. Summit meshes are shared with the existing Blender kit. The seven editable `Shores-*.blend` scenes space out their terrace collections for inspection. The chart places them in the world.

The publisher stores contact occlusion in mesh colour alpha. The shore bake includes the matching summit at its in-game scale. The source collections also carry the summit ID and scale. If a summit or its scale changes, check the placement code in both `passages.py` and `PassageAtlas.cs` and rebake its group. The cliff and sand microrelief comes from two high-density sculpted surfaces baked onto flat receivers in Cycles. `PassageRelief.hlsl` projects the linear normal textures in metres. The Unity water shader stays independent.

The new diving landmarks use the original formation families for compatible seafloor lighting and collision, plus individual meshes and clearances for the new features. The instruments are scenery. The existing survey cache is the interaction.

## Rebuilding art

From this folder, use Blender 5.2 with the original Soundings library present. The generation commands regenerate the named sources and outputs. Run them in a clean working copy when reproducing the art. Use `--export` with `publish_soundings.py` to export an edited landmark scene instead of regenerating that source.

```powershell
blender --background --factory-startup --python-exit-code 1 -P passages.py -- 0 1 2 3 4 5 6
blender --background --factory-startup --python-exit-code 1 -P passage_relief.py
blender --background --factory-startup --python-exit-code 1 -P publish_soundings.py -- 48 49 50 51
blender --background --factory-startup --python-exit-code 1 -P check_passages.py
```

The last command reopens the saved scenes, checks packed bakes and validates the 78 mesh files, including normals, contact shading, indices, triangle area and shoreline samples. The game consumes the published assets via the Soundings importer. Blender is only needed for authoring.

## Repeating the checks

Use the disposable Unity QA projects, test company names and scratch slots. The fixtures in this folder are outside the shipping Assets tree.

- Run `HousingCheck.Run` with `-quayRoute -settleEditor -soundings -islandPhotos -diveStudy` for chart controls, all landings, 12 seeds, site clearances and fixed-camera captures. The helm proof combines the tested HUD with the same seed's pier view.
- Run it separately with `-settleEditor -mooringCrew -diveStudy` for hull stops, backing out, boarding, currents and saved positions. Add `-outerRevisit` on a separate run to check return visits, rewards and traffic.
- `Run-PassagePair.ps1 -Tidal` takes the editor, host project and guest project paths. This checks local two-player networking, both drivers, passive riders, turning, the chart and return currents for all 18 hulls.
- Build the separate Windows QA project with `BelowTheSurface.Editor.CoopBuild.WindowsCampaignStudy` and run its player with `-campaignProbe`. Check both logs for shader errors even when the gameplay checks pass.
