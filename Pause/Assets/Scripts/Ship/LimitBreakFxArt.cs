using UnityEngine;

// The LIMIT BREAK effect art: three PixelLab VFX sprite sheets (Art/Resources/LimitBreakFx, crisp pixel art grids, frames
// row-major from the top-left cell):
//   BURST     the purchase's electricity: jagged cyan bolts blow out from the ship under a white flash, 12 frames of 96 px
//   CONFETTI  the purchase's celebration: cyan / white / gold / pink / violet pieces pop out and tumble down, 16 frames of 128 px
//   SWIRL     the in-run ring: three jagged arcs orbit an empty centre (radius SwirlRingPx), 8 looping frames of 64 px
// Each sheet is loaded and cut into sprites once (Sprite.Create on its cells: no pixel reads), then shared.
public static class LimitBreakFxArt
{
    public const string Folder = "LimitBreakFx/";

    public sealed class Sheet
    {
        public readonly string Path;
        public readonly int Cell, Columns, Count;
        public readonly float Fps;
        Sprite[] frames;
        bool missing;

        public Sheet(string path, int cell, int columns, int count, float fps)
        {
            Path = path; Cell = cell; Columns = columns; Count = count; Fps = fps;
        }

        public float Seconds { get { return Count / Fps; } }
        public bool Loaded { get { return Frames != null; } }

        // Every frame, cut once; null when the sheet is missing.
        public Sprite[] Frames
        {
            get
            {
                // A cut sprite is a runtime object, not an asset: the editor destroys it with the scene it was made under (and an
                // unload sweep may too), while this static cache would hand out the dead sprite. Cut again when that happened.
                if (frames != null && frames[0] == null) frames = null;
                if (frames != null || missing) return frames;
                var tex = Resources.Load<Texture2D>(Path);
                if (tex == null || tex.width < Cell * Columns || tex.height < Cell * ((Count + Columns - 1) / Columns)) { missing = true; return null; }
                tex.filterMode = FilterMode.Point;
                var cut = new Sprite[Count];
                for (int i = 0; i < Count; i++)
                {
                    int col = i % Columns, row = i / Columns;
                    var rect = new Rect(col * Cell, tex.height - (row + 1) * Cell, Cell, Cell);
                    cut[i] = Sprite.Create(tex, rect, new Vector2(.5f, .5f), 100f, 0, SpriteMeshType.FullRect);
                    cut[i].name = Path + "#" + i;
                }
                frames = cut;
                return frames;
            }
        }

        // The frame at `seconds` played at `fps` (once: -1 past the end; looped: wraps).
        public int FrameAt(float seconds, float fps, bool loop)
        {
            if (seconds < 0f) return -1;
            int f = Mathf.FloorToInt(seconds * fps);
            if (loop) return ((f % Count) + Count) % Count;
            return f < Count ? f : -1;
        }
    }

    public static readonly Sheet Burst = new Sheet(Folder + "limit_break_burst", 96, 4, 12, 16f);
    public static readonly Sheet Confetti = new Sheet(Folder + "limit_break_confetti", 128, 4, 16, 14f);
    public static readonly Sheet Swirl = new Sheet(Folder + "limit_break_swirl", 64, 3, 8, 12f);

    // Cuts every sheet now (a dock or a run builds its effects up front, not on the first frame that needs them).
    public static bool Warm() { return Burst.Frames != null & Confetti.Frames != null & Swirl.Frames != null; }

    // The swirl ring's radius in its own pixels (the arcs' middle line, out of its 32 px half-cell).
    public const float SwirlRingPx = 26f;
}
