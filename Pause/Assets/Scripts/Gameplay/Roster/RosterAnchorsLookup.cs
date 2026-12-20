using System.Collections.Generic;

// The lookup over the generated anchor table (RosterAnchors.cs): sprite name ("picket_L3", "gatlingwing", "cryobreacher") -> the weapon mouth.
public static partial class RosterAnchors
{
    static Dictionary<string, int> index;

    static void Build()
    {
        index = new Dictionary<string, int>(names.Length);
        for (int i = 0; i < names.Length; i++) index[names[i]] = i;
    }

    // The mouth in the 128 px sprite (x, y from the top-left); false when the sprite has no anchor.
    public static bool Find(string sprite, out int x, out int y, out bool down, out bool baked)
    {
        if (index == null) Build();
        int i;
        if (sprite != null && index.TryGetValue(sprite, out i))
        {
            x = data[i * 4]; y = data[i * 4 + 1]; down = data[i * 4 + 2] != 0; baked = data[i * 4 + 3] != 0;
            return true;
        }
        x = 64; y = 8; down = false; baked = false;
        return false;
    }
}
