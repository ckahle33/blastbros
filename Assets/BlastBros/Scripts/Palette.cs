using UnityEngine;

namespace BlastBros
{
    // Art bible (the single source of every color in the game):
    //   Style:   Saturday-morning cel-shaded sky-island brawl: three hard toon bands, chunky ink
    //            outlines, candy colors on a sunny floating island.
    //   Palette: the named colors below, each named for its job.
    //   Mood:    High sun from the south-east; warm key light, cool violet shadows; the sky
    //            bounce keeps shade sides candy-bright, never gray.
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class Palette
    {
        static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out var c) ? c : Color.magenta;

        public static readonly Color Grass = Hex("#7ED957");      // island floor
        public static readonly Color Stone = Hex("#EADCC2");      // keep, towers, steps
        public static readonly Color Clay = Hex("#A0705C");       // rock under the island
        public static readonly Color Crate = Hex("#F2994A");      // props
        public static readonly Color Pad = Hex("#3FD0C9");        // jump pads
        public static readonly Color Shadow = Hex("#5B4B8A");     // toon shadow tint
        public static readonly Color Ink = Hex("#1A1030");        // outlines, UI ink
        public static readonly Color Accent = Hex("#FF3D7F");     // hot pink: rockets, highlights
        public static readonly Color Sun = Hex("#FFD23F");        // explosions, UI highlights
        public static readonly Color Paper = Hex("#FFFAF0");      // UI panels, smoke
        public static readonly Color SkyTop = Hex("#5CC8FF");
        public static readonly Color SkyHorizon = Hex("#CFF4FF");
        public static readonly Color SkyBottom = Hex("#FFE7B8");
        public static readonly Color KeyLight = Hex("#FFF2DC");
        public static readonly Color AmbientSky = Hex("#9FD8FF");
        public static readonly Color AmbientEquator = Hex("#D9D2E9");
        public static readonly Color AmbientGround = Hex("#7A5A4A");

        // Outfit colors a bro can wear.
        public static readonly Color[] Outfit =
        {
            Hex("#FF3D7F"), Hex("#3D8BFF"), Hex("#FFD23F"), Hex("#7ED957"), Hex("#B266FF"),
            Hex("#FF8A3D"), Hex("#3FD0C9"), Hex("#FFFAF0"), Hex("#2B2B48"), Hex("#FF6B6B"),
        };

        // Shadow tint for a toon material: the shadow color nudged toward the base so shade stays lively.
        public static Color ShadowFor(Color baseColor) => Color.Lerp(Shadow, baseColor, 0.25f) * 1.15f;
    }
}
