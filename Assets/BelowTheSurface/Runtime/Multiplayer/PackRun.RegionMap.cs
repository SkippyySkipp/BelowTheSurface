namespace BelowTheSurface.Multiplayer
{
    internal sealed partial class PackRun
    {
        // Six columns, five rows. Both docks, both errands and the hidden
        // site remain connected even if every optional gate stays shut.
        internal sealed class DistrictMap
        {
            internal readonly string Name,Amber,Blue,Discovery,Tiles;
            internal DistrictMap(string name,string amber,string blue,string discovery,
                string row1,string row2,string row3,string row4,string row5)
            {
                Name=name;Amber=amber;Blue=blue;Discovery=discovery;
                Tiles=row1+row2+row3+row4+row5;
            }
        }
        static readonly DistrictMap[] DistrictMaps={
            // 171
            new DistrictMap("The Porcelain Steps","Lift the kiln","Duck for potters","A fired-clay stair rises out of the fault.",
                "@..+#A",".##.~.","-..G..","B#~.#?","...-E."),
            new DistrictMap("Barnacle Court","Raise the clinic","Shelter the choir","A bell has grown a second bronze shell.",
                "?~.+.E",".##G#.","B-.@.+","..#~#.","-..A.."),
            new DistrictMap("Six Sisters","Lift the orchard","Board the millers","Seed trays sprout in the sixth footprint.",
                "B-#.E.",".~.G#.","@.#.+A","..~.#.","?+..-."),
            // 172
            new DistrictMap("Anemone Windows","Hide the brood","Stir the sand","Six tiny eyes stare through a keyhole.",
                "@.-.#A",".#.~+.",".G+##.","?#.~.B","..E-.."),
            new DistrictMap("Ribbon Shoals","Copy a ribbon","Fan the spawn","A frond uncurls and a pipefish swims off.",
                "A.~.?.","-#G#.+",".+.#.E","@#.-#.","..~..B"),
            new DistrictMap("The Listening Wall","Shadow the fry","Burrow with pups","A whale answers through an arch of bone.",
                ".?+.#E",".##.G.","A..~-B","-#.+#.","..@.~."),
            // 173
            new DistrictMap("Pinion Sound","Moor a kite","Drop the mail","A postcard from the next peak arrives by wind.",
                "@~.#.A",".#G#+.","-.?~..",".##.#-","B..E+."),
            new DistrictMap("Copper Rain","Catch a cloud","Collect rain","Oxidised rain gutters trace a vanished roof.",
                ".~A+.?","..#G#.","E-#..@","#..~#.","B..-+."),
            new DistrictMap("The Leeward Sea","Raise the beacon","Rescue a balloon","A warm spring feeds a pool above the clouds.",
                "E.~.B.",".#G#.-","+.?.#.","A#.~..","...-@+"),
            // 174
            new DistrictMap("The Brass Lock","Deliver the key","Dive the sluice","A child's boat waits beneath a brass gate.",
                "A..-?~","+#.#..",".G.@#B",".#~..-",".E.+#."),
            new DistrictMap("Widows' Arcade","Leave a letter","Read the reply","One door has two names, written centuries apart.",
                ".@+~#E","-#..G.","B.#.-.","..~##.","?#..+A"),
            new DistrictMap("The Inverted Quay","Save a blueprint","Open the vault","A vaulted roof is now a market square.",
                ".B-..A","~#.#+.","..G.#?","@##.~.","..+.E-"),
            // 175
            new DistrictMap("The Amber Gill","Ease the sieve","Rock the cradle","Each breath turns a forest of amber fibres.",
                "@.+~.B","##.G#.","A-..+.",".#.~#.","..?-E."),
            new DistrictMap("Pulse Orchard","Wake the fan","Match the calf","A tiny shoal taps in time with the calf.",
                "?.-@..",".#~#G+","B..#..","-#..#A","..+~E."),
            new DistrictMap("The Indigo Throat","Guide the calf","Open the spiral","An unlit fold carries the blue of the surface.",
                "E.#.+A",".~#G#.","-.B..@","..##~.","?+..-."),
            // 176
            new DistrictMap("The Lantern Grave","Find the trawler","Call the ferry","An old diver's mirror still catches the dawn.",
                ".~..#E","A#G+..","-.@.#?","..#~..","B+..-."),
            new DistrictMap("The Drowned Mile","Signal the yawl","Warn the cutter","A fog bell rings only on the ebb.",
                "?..B-.",".##.#+","E.G.~.","+#.@#A","..~..-"),
            new DistrictMap("Glass Squall","Guide the pilot","Rescue the divers","A hand-drawn star chart survives in a bottle.",
                "A.?.~.","+##.#B",".-G..-",".#@#~.","E..+.."),
            // 177
            new DistrictMap("The Kelp Atrium","Lead the fry","Guide the rays","Light comes through the roof in green columns.",
                "@.#+..","..~.G?","#.-##.","A.#..B","...E~."),
            new DistrictMap("Blue Nursery","School the wrasse","Escort the sharks","A nurse shark sleeps under the viewing bench.",
                "E.~.#A",".#+.G.",".?#@..","-..#~.","B#...-"),
            new DistrictMap("Low Tide Theater","Bring the eels","Invite the skates","A hatch gives children a view below the sand.",
                ".-?..B",".#G#..","A.~.#.",".##.+@","...E~-"),
            // 178
            new DistrictMap("Clockwork Hall","Lift the clock","Tow the chime","All four clock faces disagree by one minute.",
                "@.~#B.",".#..G-","+.#.?A","..~.#.","E.-..+"),
            new DistrictMap("The Ivory Stair","Salvage the rail","Sling the piano","A set of ivory keys opens a crew locker.",
                "?..#-A",".#~.+.","B.G#.@","-.#..#","..+E~."),
            new DistrictMap("Two Keels","Tow the launch","Crane the bow","Two sister ships share one keel plate.",
                "-~.A..",".#G#+.","@..#.?","+#..~.","B.-#.E"),
            // 179
            new DistrictMap("The Green Room","Film the dancer","Film the eel","A shrimp steps out of its shed costume.",
                "@.~..A","#+.##.","B.G..?","..#~-.",".E..+."),
            new DistrictMap("Weather Window","Film the wave","Film the petrel","The black petrel blinks through the spray.",
                "A+...E",".##~#.",".?.G.B",".#-..#",".~.@.."),
            new DistrictMap("The Last Reel","Film the breach","Film the diver","The whale turns to watch the audience.",
                "?.A~..","-#.#G.","..+..E","#..#~.","B-.@.."),
            // 180
            new DistrictMap("The Salt Viaduct","Meet the mason","Board the tailor","The mason has kept a ticket for fifty years.",
                "@..+.A",".#G#..","B-..#?","..#~..",".+..E."),
            new DistrictMap("The Midnight Loop","Take the post","Find the sleeper","A conductor's coat hangs in a locked tunnel.",
                "A.#..B","..G~#-","+@.#..","##..?.","E..-~."),
            new DistrictMap("Platform Zero","Collect the guide","Escort the cook","The last platform is dry beneath the sea.",
                "?..-E.",".#G#..","A..~#B","+#..-.",".~.@.+"),
        };
    }
}
