using System.Collections.Generic;
using UnityEngine;

// The measured-points file (Backdrop3/points.json) that the Desert, Ember, Tide and Verdant ambient catalogs read, shared:
// its JSON schema (the field names are the JSON's -- JsonUtility matches them by name), one lazily loaded, cached copy per
// catalog (Cache: loaded on first use through WorldArtPreload.Load, an empty or missing file reads as no pieces and no
// loops, a repeated piece name keeps the last one), and the scan of which run C loop atlases are installed (Desert and
// Tide: an atlas counts only when both its PNG and its JSON manifest load; its sprite names are kept as "<atlas>/<name>").
// The world catalogs stay the facades: they own their loop specs, Table, Present / Missing and Reload.
public static class AmbientPoints
{
    [System.Serializable] public class PEmit { public string loop; public float x, y, scale; }
    [System.Serializable] public class PEnd { public float x, y; }
    [System.Serializable] public class PPiece { public string name, atlas; public int[] box; public PEmit[] emit; public PEnd[] ends; }
    [System.Serializable] public class PLoop { public string name, kind; public float x, y, spread; }
    [System.Serializable] public class PFile { public PPiece[] pieces; public PLoop[] loops; }
    [System.Serializable] class JRect { public string n; }
    [System.Serializable] class JAtlas { public JRect[] sprites; }

    // One world's points file, loaded on first use and held until Reset().
    public sealed class Cache
    {
        readonly string world, file;
        PFile data;
        Dictionary<string, PPiece> byName;

        public Cache(string world, string file) { this.world = world; this.file = file; }

        void Load()
        {
            if (data != null) return;
            var t = WorldArtPreload.Load<TextAsset>(BackdropCatalog.Folder(world) + file);
            data = t != null ? JsonUtility.FromJson<PFile>(t.text) : null;
            if (data == null) data = new PFile { pieces = new PPiece[0], loops = new PLoop[0] };
            byName = new Dictionary<string, PPiece>();
            foreach (var p in data.pieces) byName[p.name] = p;
        }

        public PPiece Piece(string name)
        {
            Load();
            PPiece p;
            return name != null && byName.TryGetValue(name, out p) ? p : null;
        }

        public PLoop[] Loops { get { Load(); return data.loops; } }
        public PPiece[] Pieces { get { Load(); return data.pieces; } }

        public void Reset() { data = null; byName = null; }
    }

    // The run C atlases of `world` that are installed (each named atlas once, in the order given) and the sprite names in them.
    public static HashSet<string> ReadInstalledFrames(string world, IEnumerable<string> atlasNames)
    {
        var installed = new HashSet<string>();
        var seen = new HashSet<string>();
        foreach (var atlas in atlasNames)
        {
            if (!seen.Add(atlas)) continue;
            var t = WorldArtPreload.Load<TextAsset>(BackdropCatalog.Folder(world) + atlas);
            var tex = WorldArtPreload.Load<Texture2D>(BackdropCatalog.Folder(world) + atlas);
            if (t == null || tex == null) continue;
            var a = JsonUtility.FromJson<JAtlas>(t.text);
            if (a != null && a.sprites != null) foreach (var r in a.sprites) installed.Add(atlas + "/" + r.n);
        }
        return installed;
    }
}
